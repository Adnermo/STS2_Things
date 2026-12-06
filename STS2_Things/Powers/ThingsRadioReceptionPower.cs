using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using ExternalCombatSimulationGuard = STS2_Things.Compatibility.ExternalCombatSimulationGuard;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Powers;

/// <summary>
/// Per-turn aggregate counts of Attacks, Skills, and Powers played by listening players,
/// paired with the living player divisor for exact 1/N inverse-proportional team scaling.
/// </summary>
public readonly record struct RadioTurnCounts(int Attacks, int Skills, int Powers, int LivingPlayers = 1)
{
    public int EffectiveDivisor => Math.Max(1, LivingPlayers);

    public int AttackMask => Attacks > 0 ? (Powers > 0 ? 3 : 1) : (Powers > 0 ? 3 : 0);
    public int SkillMask => Skills > 0 ? (Powers > 0 ? 3 : 2) : (Powers > 0 ? 3 : 0);

    public int ComputeAttackBonus(int soloDamagePerAttack) =>
        ThingsRadioReceptionPower.ComputeInverseScaledBonus(Attacks, soloDamagePerAttack, EffectiveDivisor);

    public int ComputeSkillBlockBonus(int soloBlockPerSkill) =>
        ThingsRadioReceptionPower.ComputeInverseScaledBonus(Skills, soloBlockPerSkill, EffectiveDivisor);
}

/// <summary>
/// 收音 (Reception) — 实时计数本回合玩家打出的攻击、技能与能力牌（每张 1:1 触发，回合初清零）：
/// 1. 攻击牌：强化本回合攻击伤害，单张收益与存活人数 N 成反比（Round(次数 × Solo / N)）。
/// 2. 技能牌：强化本回合基础格挡，单张收益与存活人数 N 成反比（经 ValueProp.Move 按原生联机缩放）。
/// 3. 能力牌：对打出该牌的个人立即施加持久减益 <see cref="ThingsRadioStaticPower"/>（频蚀）。
/// 调频回合同样响应出牌，并叠加本能力层数以永久提高基础伤害与调频基础格挡。
/// </summary>
public sealed class ThingsRadioReceptionPower : ThingsPowerModel
{
    public const int BonusPerStack = 2;

    private sealed class PlayerCounts
    {
        public int Attacks;
        public int Skills;
        public int Powers;
    }

    private sealed class Data
    {
        public readonly Dictionary<ulong, PlayerCounts> Records = [];
        public readonly HashSet<ulong> ListeningPlayers = [];
        public readonly Dictionary<CardPlay, Player> PendingPowerActors = new(ReferenceEqualityComparer.Instance);
        public int Revision;
        public CardType LastCapturedType = CardType.None;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public int ReplayBonus => Math.Max(0, Amount) * BonusPerStack;
    protected override object InitInternalData() => new Data();
    public int Revision => IsMutable ? GetInternalData<Data>().Revision : 0;
    public CardType LastCapturedType => IsMutable ? GetInternalData<Data>().LastCapturedType : CardType.None;

    private RadioTurnCounts VisibleCounts =>
        IsMutable && Owner?.Monster is ThingsRadioJellyfish { ActiveCounts: { } active }
            ? active
            : GetTurnCounts();

    public static int ComputeInverseScaledBonus(int cardCount, int soloPerCard, int livingPlayers)
    {
        if (cardCount <= 0 || soloPerCard <= 0)
            return 0;
        int divisor = Math.Max(1, livingPlayers);
        return (int)Math.Round(cardCount * (decimal)soloPerCard / divisor, MidpointRounding.AwayFromZero);
    }

    public static string FormatPerCardRate(int soloPerCard, int livingPlayers)
    {
        int divisor = Math.Max(1, livingPlayers);
        decimal rate = soloPerCard / (decimal)divisor;
        return Math.Round(rate, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("AttackPerCard", ThingsRadioJellyfish.SoloDamagePerAttack.ToString(CultureInfo.InvariantCulture)),
        new StringVar("SkillPerCard", ThingsRadioJellyfish.BaseSoloBlockPerSkill.ToString(CultureInfo.InvariantCulture)),
        new IntVar("StaticPerPower", ThingsRadioJellyfish.BaseStaticTaintPerPower),
        new IntVar("BonusPerStack", BonusPerStack),
        new IntVar("ReplayBonus", BonusPerStack),
        new IntVar("AttackCount", 0),
        new IntVar("AttackBonus", 0),
        new IntVar("SkillCount", 0),
        new IntVar("SkillBonus", 0),
        new IntVar("PowerCount", 0),
        new IntVar("LivingPlayers", 1),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            var attack = new LocString("powers", "THINGS_RADIO_RECEPTION_POWER.attackDescription");
            var skill = new LocString("powers", "THINGS_RADIO_RECEPTION_POWER.skillDescription");
            DynamicVars.AddTo(attack);
            DynamicVars.AddTo(skill);
            return
            [
                new HoverTip(new LocString("powers", "THINGS_RADIO_RECEPTION_POWER.attackTitle"), attack),
                new HoverTip(new LocString("powers", "THINGS_RADIO_RECEPTION_POWER.skillTitle"), skill),
                HoverTipFactory.FromPower<ThingsRadioStaticPower>(),
                HoverTipFactory.Static(StaticHoverTip.Block),
            ];
        }
    }

    public RadioTurnCounts GetTurnCounts()
    {
        if (!IsMutable || Owner?.CombatState is not { } combatState)
            return new RadioTurnCounts(0, 0, 0, 1);

        var data = GetInternalData<Data>();
        int attacks = 0;
        int skills = 0;
        int powers = 0;
        int alivePlayers = 0;

        foreach (Player player in combatState.Players.OrderBy(p => p.NetId))
        {
            if (!player.Creature.IsAlive)
                continue;
            alivePlayers++;
            if (!data.Records.TryGetValue(player.NetId, out PlayerCounts? entry))
                continue;
            attacks += entry.Attacks;
            skills += entry.Skills;
            powers += entry.Powers;
        }

        return new RadioTurnCounts(attacks, skills, powers, Math.Max(1, alivePlayers));
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Refresh(refreshIntents: true);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
            Refresh(refreshIntents: true);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner?.IsAlive != true)
            return Task.CompletedTask;

        var data = GetInternalData<Data>();
        data.ListeningPlayers.Clear();
        data.PendingPowerActors.Clear();
        // Extra turns reset only participating players, before opening draws and auto-plays.
        foreach (Creature creature in participants)
        {
            if (creature.Player is { } player)
            {
                data.Records.Remove(player.NetId);
                data.ListeningPlayers.Add(player.NetId);
            }
        }
        data.LastCapturedType = CardType.None;
        data.Revision++;
        Refresh(refreshIntents: true);
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && Owner?.IsAlive == true)
            Refresh(refreshIntents: true);
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (Owner?.IsAlive != true ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner) ||
            play.Card.Type is not (CardType.Attack or CardType.Skill or CardType.Power) ||
            !play.IsFirstInSeries ||
            play.Card.IsDupe)
        {
            return Task.CompletedTask;
        }

        // Capture actor before OnPlay so cards that change ownership stay credited to the caster.
        Player actor = GetCardPlayActor(play);
        var data = GetInternalData<Data>();
        if (!data.ListeningPlayers.Contains(actor.NetId) ||
            !actor.Creature.IsAlive ||
            actor.Creature.CombatState != CombatState)
        {
            return Task.CompletedTask;
        }

        if (!data.Records.TryGetValue(actor.NetId, out PlayerCounts? entry))
            data.Records[actor.NetId] = entry = new PlayerCounts();

        switch (play.Card.Type)
        {
            case CardType.Attack:
                entry.Attacks++;
                NRadioCaptureVfx.Play(play.Card, actor.Creature, Owner, chamber: 0);
                break;
            case CardType.Skill:
                entry.Skills++;
                NRadioCaptureVfx.Play(play.Card, actor.Creature, Owner, chamber: 1);
                break;
            case CardType.Power:
                entry.Powers++;
                data.PendingPowerActors[play] = actor;
                NRadioCaptureVfx.Play(play.Card, actor.Creature, Owner, chamber: 0);
                NRadioCaptureVfx.Play(play.Card, actor.Creature, Owner, chamber: 1);
                break;
        }

        data.LastCapturedType = play.Card.Type;
        data.Revision++;
        Flash();
        Refresh(refreshIntents: true);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var data = GetInternalData<Data>();
        if (!data.PendingPowerActors.Remove(cardPlay, out Player? actor))
            return;

        if (Owner?.IsAlive != true ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner) ||
            !actor.Creature.IsAlive ||
            actor.Creature.CombatState != CombatState)
        {
            return;
        }

        int staticStacks = Owner.Monster is ThingsRadioJellyfish jelly
            ? jelly.StaticTaintPerPower
            : ThingsRadioJellyfish.BaseStaticTaintPerPower;
        await PowerCmd.Apply<ThingsRadioStaticPower>(choiceContext, actor.Creature, staticStacks, Owner, null);
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            var data = GetInternalData<Data>();
            data.ListeningPlayers.Clear();
            data.PendingPowerActors.Clear();
            if (Owner?.IsAlive == true)
                Refresh(refreshIntents: true);
        }
        return Task.CompletedTask;
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!wasRemovalPrevented && !creature.IsAlive && creature.Player is { } player)
        {
            var data = GetInternalData<Data>();
            data.Records.Remove(player.NetId);
            data.ListeningPlayers.Remove(player.NetId);
            data.Revision++;
            if (Owner?.IsAlive == true)
                Refresh(refreshIntents: true);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        var data = GetInternalData<Data>();
        data.Records.Clear();
        data.ListeningPlayers.Clear();
        data.PendingPowerActors.Clear();
        oldOwner.GetPower<ThingsRadioReceptionStatePower>()?.Clear();
        if (oldOwner.Monster is ThingsRadioJellyfish jelly)
            jelly.RefreshMoveState(new RadioTurnCounts(0, 0, 0, 1), refreshIntents: true);

        if (oldOwner.CombatState is { } combatState &&
            !combatState.Enemies.Any(e => e != oldOwner && e.IsAlive && e.Monster is ThingsRadioJellyfish))
        {
            foreach (Player player in combatState.Players.ToList())
            {
                if (player.Creature.IsAlive && player.Creature.GetPower<ThingsRadioStaticPower>() is { } staticPower)
                    await PowerCmd.Remove(staticPower);
            }
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        var data = GetInternalData<Data>();
        data.Records.Clear();
        data.ListeningPlayers.Clear();
        data.PendingPowerActors.Clear();
        return Task.CompletedTask;
    }

    public void ShowReplay()
    {
        Flash();
        Refresh();
    }

    public void ActionFinished()
    {
        if (Owner?.IsAlive == true && !CombatManager.Instance.IsOverOrEnding)
            Refresh(refreshIntents: true);
    }

    private void Refresh(bool refreshIntents = false)
    {
        if (!IsMutable || Owner?.CombatState is not { } combatState)
            return;

        RadioTurnCounts counts = VisibleCounts;
        int soloAttack = ThingsRadioJellyfish.SoloDamagePerAttack;
        int soloSkill = Owner.Monster is ThingsRadioJellyfish owner
            ? owner.SoloBlockPerSkill
            : ThingsRadioJellyfish.BaseSoloBlockPerSkill;
        int staticPerPower = Owner.Monster is ThingsRadioJellyfish staticOwner
            ? staticOwner.StaticTaintPerPower
            : ThingsRadioJellyfish.BaseStaticTaintPerPower;

        ((StringVar)DynamicVars["AttackPerCard"]).StringValue = FormatPerCardRate(soloAttack, counts.EffectiveDivisor);
        ((StringVar)DynamicVars["SkillPerCard"]).StringValue = FormatPerCardRate(soloSkill, counts.EffectiveDivisor);
        DynamicVars["StaticPerPower"].BaseValue = staticPerPower;
        DynamicVars["ReplayBonus"].BaseValue = ReplayBonus;
        DynamicVars["AttackCount"].BaseValue = counts.Attacks;
        DynamicVars["AttackBonus"].BaseValue = counts.ComputeAttackBonus(soloAttack);
        DynamicVars["SkillCount"].BaseValue = counts.Skills;
        DynamicVars["SkillBonus"].BaseValue = counts.ComputeSkillBlockBonus(soloSkill);
        DynamicVars["PowerCount"].BaseValue = counts.Powers;
        DynamicVars["LivingPlayers"].BaseValue = counts.EffectiveDivisor;

        var data = GetInternalData<Data>();
        IEnumerable<uint> Codes()
        {
            foreach (Player player in combatState.Players)
            {
                uint code = data.ListeningPlayers.Contains(player.NetId) ? 1u : 0u;
                if (!player.Creature.IsAlive)
                    code |= 2u;
                if (data.Records.TryGetValue(player.NetId, out PlayerCounts? entry))
                {
                    code ^= (uint)entry.Attacks * 17u;
                    code ^= (uint)entry.Skills * 257u;
                    code ^= (uint)entry.Powers * 65537u;
                }
                yield return code;
            }
        }

        Owner.GetPower<ThingsRadioReceptionStatePower>()?.Synchronize(Codes(), counts);
        InvokeDisplayAmountChanged();
        if (Owner.Monster is ThingsRadioJellyfish jelly)
            jelly.RefreshMoveState(counts, refreshIntents);
    }
}
