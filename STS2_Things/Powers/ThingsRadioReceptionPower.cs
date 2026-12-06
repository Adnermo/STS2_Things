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
    public int Total => Attacks + Skills + Powers;
    public int EffectiveDivisor => Math.Max(1, LivingPlayers);

    public int AttackMask => Attacks > 0 ? (Powers > 0 ? 3 : 1) : (Powers > 0 ? 3 : 0);
    public int SkillMask => Skills > 0 ? (Powers > 0 ? 3 : 2) : (Powers > 0 ? 3 : 0);

    public int ComputeAttackBonus(int soloDamagePerAttack) =>
        ThingsRadioReceptionPower.ComputeInverseScaledBonus(Attacks, soloDamagePerAttack, EffectiveDivisor);

    public int ComputeSkillBlockBonus(int soloBlockPerSkill) =>
        ThingsRadioReceptionPower.ComputeInverseScaledBonus(Skills, soloBlockPerSkill, EffectiveDivisor);
}

/// <summary>
/// 收音 (Reception) — 每回合仅计数每名玩家打出的前 <see cref="CardLimit"/> 张攻击或技能牌（合计，不计能力牌，回合初清零；满额后停止计数）：
/// 1. 攻击牌：强化本回合攻击伤害，单张收益与存活人数 N 成反比（Round(次数 × Solo / N)）。
/// 2. 技能牌：强化本回合基础格挡，单张收益与存活人数 N 成反比（经 ValueProp.Move 按原生联机缩放）。
/// 能力牌、状态牌与诅咒牌均不计入上限也不触发任何效果。
/// 调频回合同样响应出牌，并叠加本能力层数以提高每名玩家每回合的计数上限（不再提高基础伤害或基础格挡）。
/// </summary>
public sealed class ThingsRadioReceptionPower : ThingsPowerModel
{
    private sealed class PlayerCounts
    {
        public int Attacks;
        public int Skills;
        public int Total => Attacks + Skills;
    }

    private sealed class Data
    {
        public readonly Dictionary<ulong, PlayerCounts> Records = [];
        public readonly HashSet<ulong> ListeningPlayers = [];
        public int Revision;
        public CardType LastCapturedType = CardType.None;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public int CardLimit => Math.Max(0, Amount);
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
        new IntVar("CardLimit", ThingsRadioJellyfish.InitialCardLimit),
        new IntVar("TuneGain", ThingsRadioJellyfish.TuneCardLimitGain),
        new IntVar("CapturedCount", 0),
        new IntVar("TeamCardLimit", ThingsRadioJellyfish.InitialCardLimit),
        new StringVar("AttackPerCard", ThingsRadioJellyfish.SoloDamagePerAttack.ToString(CultureInfo.InvariantCulture)),
        new StringVar("SkillPerCard", ThingsRadioJellyfish.BaseSoloBlockPerSkill.ToString(CultureInfo.InvariantCulture)),
        new IntVar("AttackCount", 0),
        new IntVar("AttackBonus", 0),
        new IntVar("SkillCount", 0),
        new IntVar("SkillBonus", 0),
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
        }

        return new RadioTurnCounts(attacks, skills, 0, Math.Max(1, alivePlayers));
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
            play.Card.Type is not (CardType.Attack or CardType.Skill) ||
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

        int cardLimit = CardLimit;
        if (cardLimit <= 0)
            return Task.CompletedTask;

        if (!data.Records.TryGetValue(actor.NetId, out PlayerCounts? entry))
        {
            entry = new PlayerCounts();
            data.Records[actor.NetId] = entry;
        }
        else if (entry.Total >= cardLimit)
        {
            return Task.CompletedTask;
        }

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
        }

        data.LastCapturedType = play.Card.Type;
        data.Revision++;
        Flash();
        Refresh(refreshIntents: true);
        return Task.CompletedTask;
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
        oldOwner.GetPower<ThingsRadioReceptionStatePower>()?.Clear();
        if (oldOwner.Monster is ThingsRadioJellyfish jelly)
            jelly.RefreshMoveState(new RadioTurnCounts(0, 0, 0, 1), refreshIntents: true);

        // Keep legacy cleanup so mid-combat saves with existing Static Taint clear cleanly on kill.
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

        int cardLimit = CardLimit;
        DynamicVars["CardLimit"].BaseValue = cardLimit;
        DynamicVars["TuneGain"].BaseValue = ThingsRadioJellyfish.TuneCardLimitGain;
        DynamicVars["CapturedCount"].BaseValue = counts.Total;
        DynamicVars["TeamCardLimit"].BaseValue = cardLimit * counts.EffectiveDivisor;
        ((StringVar)DynamicVars["AttackPerCard"]).StringValue = FormatPerCardRate(soloAttack, counts.EffectiveDivisor);
        ((StringVar)DynamicVars["SkillPerCard"]).StringValue = FormatPerCardRate(soloSkill, counts.EffectiveDivisor);
        DynamicVars["AttackCount"].BaseValue = counts.Attacks;
        DynamicVars["AttackBonus"].BaseValue = counts.ComputeAttackBonus(soloAttack);
        DynamicVars["SkillCount"].BaseValue = counts.Skills;
        DynamicVars["SkillBonus"].BaseValue = counts.ComputeSkillBlockBonus(soloSkill);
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
