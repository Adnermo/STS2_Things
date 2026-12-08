using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// Permanent Phase-3 Eclipse Boss dual card-play cadence passive on “日与月” ("Sun and Moon").
/// Maintains two independent per-player cross-turn counters (neither resets on turn end):
/// every <see cref="IgniteInterval"/> cards ignites 1 unafflicted card in Hand with
/// <see cref="ThingsAflame"/> (<see cref="EmberPlays"/>), and every <see cref="FreezeInterval"/>
/// cards freezes 1 unafflicted card in Hand with <see cref="ThingsFrozen"/> (<see cref="ThawPlays"/>).
/// On dual-trigger plays (every 6th card), ignite resolves first and freeze picks a distinct card
/// with <c>Affliction == null</c>, respecting the last-playable-card anti-softlock safeguard.
/// </summary>
public sealed class ThingsSolunarCadencePower : ThingsPowerModel, IThingsCustomBadgeTextPower
{
    public const int IgniteInterval = 2;
    public const int FreezeInterval = 3;
    public const int EmberPlays = ThingsSolarScorchPower.DefaultEmberPlays;
    public const int ThawPlays = ThingsLunarFrostPower.DefaultThawPlays;

    private Dictionary<Player, int> _ignitePlayedByPlayer = [];
    private Dictionary<Player, int> _freezePlayedByPlayer = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public int GetIgnitePlayed(Player player) =>
        _ignitePlayedByPlayer.TryGetValue(player, out int count) ? Math.Clamp(count, 0, IgniteInterval - 1) : 0;

    public int GetIgniteRemaining(Player player) =>
        Math.Clamp(IgniteInterval - GetIgnitePlayed(player), 1, IgniteInterval);

    public int GetFreezePlayed(Player player) =>
        _freezePlayedByPlayer.TryGetValue(player, out int count) ? Math.Clamp(count, 0, FreezeInterval - 1) : 0;

    public int GetFreezeRemaining(Player player) =>
        Math.Clamp(FreezeInterval - GetFreezePlayed(player), 1, FreezeInterval);

    public override int DisplayAmount
    {
        get
        {
            if (!IsMutable)
                return IgniteInterval;
            GetLocalRemaining(out int igniteRem, out int freezeRem);
            return Math.Min(igniteRem, freezeRem);
        }
    }

    public string CustomBadgeText
    {
        get
        {
            if (!IsMutable)
                return $"{IgniteInterval}/{FreezeInterval}";
            GetLocalRemaining(out int igniteRem, out int freezeRem);
            return $"{igniteRem}/{freezeRem}";
        }
    }

    public override Color AmountLabelColor
    {
        get
        {
            if (!IsMutable)
                return _normalAmountLabelColor;
            GetLocalRemaining(out int igniteRem, out int freezeRem);
            if (igniteRem <= 1 && freezeRem <= 1)
                return StsColors.gold;
            if (igniteRem <= 1)
                return _debuffAmountLabelColor;
            if (freezeRem <= 1)
                return StsColors.blue;
            return _normalAmountLabelColor;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("IgniteInterval", IgniteInterval),
        new IntVar("IgniteRemaining", IgniteInterval),
        new IntVar("EmberPlays", EmberPlays),
        new IntVar("FreezeInterval", FreezeInterval),
        new IntVar("FreezeRemaining", FreezeInterval),
        new IntVar("ThawPlays", ThawPlays),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(EmberPlays)
            .Concat(HoverTipFactory.FromAffliction<ThingsFrozen>(ThawPlays))
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .DistinctBy(static tip => tip.Id);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return base.SmartDescriptionLocKey;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitePlayedByPlayer = new Dictionary<Player, int>(_ignitePlayedByPlayer);
        _freezePlayedByPlayer = new Dictionary<Player, int>(_freezePlayedByPlayer);
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _ignitePlayedByPlayer = [];
        _freezePlayedByPlayer = [];
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _ignitePlayedByPlayer.Clear();
        _freezePlayedByPlayer.Clear();
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
        {
            return;
        }

        if (cardPlay.PlayIndex != 0)
            return;

        Player? actor = GetCardPlayActor(cardPlay);
        if (actor == null || actor.Creature.IsDead)
            return;

        int igniteNext = GetIgnitePlayed(actor) + 1;
        int freezeNext = GetFreezePlayed(actor) + 1;
        bool triggerIgnite = igniteNext >= IgniteInterval;
        bool triggerFreeze = freezeNext >= FreezeInterval;

        _ignitePlayedByPlayer[actor] = triggerIgnite ? 0 : igniteNext;
        _freezePlayedByPlayer[actor] = triggerFreeze ? 0 : freezeNext;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();

        if (triggerIgnite)
            await ThingsCelestialCadenceHelper.TryIgniteRandomHandCardAsync(choiceContext, actor, cardPlay, EmberPlays);

        if (triggerFreeze && Owner.IsAlive)
            await ThingsCelestialCadenceHelper.TryFreezeRandomHandCardAsync(choiceContext, actor, cardPlay, ThawPlays);

        if (triggerIgnite || triggerFreeze)
            Flash();
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _ignitePlayedByPlayer.Clear();
        _freezePlayedByPlayer.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _ignitePlayedByPlayer.Clear();
        _freezePlayedByPlayer.Clear();
        return Task.CompletedTask;
    }

    private void GetLocalRemaining(out int igniteRem, out int freezeRem)
    {
        if (!IsMutable)
        {
            igniteRem = IgniteInterval;
            freezeRem = FreezeInterval;
            return;
        }

        Player? displayPlayer = ThingsCelestialCadenceHelper.ResolveDisplayPlayer(Owner?.CombatState);
        if (displayPlayer == null)
        {
            igniteRem = IgniteInterval;
            freezeRem = FreezeInterval;
            return;
        }

        igniteRem = GetIgniteRemaining(displayPlayer);
        freezeRem = GetFreezeRemaining(displayPlayer);
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;
        GetLocalRemaining(out int igniteRem, out int freezeRem);
        DynamicVars["IgniteInterval"].BaseValue = IgniteInterval;
        DynamicVars["IgniteRemaining"].BaseValue = igniteRem;
        DynamicVars["EmberPlays"].BaseValue = EmberPlays;
        DynamicVars["FreezeInterval"].BaseValue = FreezeInterval;
        DynamicVars["FreezeRemaining"].BaseValue = freezeRem;
        DynamicVars["ThawPlays"].BaseValue = ThawPlays;
    }
}
