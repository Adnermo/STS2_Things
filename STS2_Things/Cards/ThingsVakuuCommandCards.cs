using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// Shared base for all 28 Monster Command token cards piloted by human players
/// during the 「我（瓦库之余孽）」 encounter (36 cards in deck: 14 Attacks + 22 unique Skills).
/// Party-wide offensive/debuff/status/Strength effects scale inversely with party size
/// (1/N, rounded away from zero, floor 1) so multiplayer totals stay balanced across N independent
/// Ghost Hands and N monster energy pools. Unpowered Block, Heal, and un-multiplied Plating stay
/// at 1x per card because they do not receive vanilla multiplayer scaling and N hands already scale
/// total defensive output linearly with party size.
/// </summary>
public abstract class ThingsVakuuCommandCard(
    int canonicalEnergyCost,
    CardType type)
    : ThingsCardModel(canonicalEnergyCost, type, CardRarity.Token, TargetType.None, shouldShowInCardLibrary: false)
{
    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();

    protected override IEnumerable<string> ExtraRunAssetPaths => [PortraitPath];

    protected virtual bool NeedsTargetHand => true;

    public override TargetType TargetType
    {
        get
        {
            if (!NeedsTargetHand || !IsMutable || Owner == null)
                return TargetType.None;
            if (FindBoundLivingHand() != null)
                return TargetType.None;
            return HasAnyControllableLivingHand() ? TargetType.AnyEnemy : TargetType.None;
        }
    }

    public static int ScaleInverseForPlayers(int soloValue, int playerCount, int minValue = 1)
    {
        if (soloValue <= 0)
            return soloValue;
        int n = Math.Max(1, playerCount);
        if (n <= 1)
            return soloValue;
        return Math.Max(minValue, (int)Math.Round(soloValue / (decimal)n, MidpointRounding.AwayFromZero));
    }

    public void ApplyAscensionScaling() => ApplyCombatScaling(1);

    public virtual void ApplyCombatScaling(int playerCount)
    {
    }

    protected ThingsVakuuRemnant? FindBoundLivingHand()
    {
        ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
        if (combatState == null || Owner == null)
            return null;

        ulong ownerNetId = Owner.NetId;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (enemy.IsAlive && enemy.Monster is ThingsVakuuRemnant hand && hand.BoundPlayerNetId == ownerNetId)
                return hand;
        }

        return null;
    }

    protected bool HasAnyControllableLivingHand()
    {
        ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
        if (combatState == null)
            return false;

        return combatState.Enemies.Any(static e =>
            e.IsAlive && e.Monster is ThingsVakuuRemnant hand && !hand.IsControlSkippedThisTurn);
    }

    protected ThingsVakuuRemnant? ResolveTargetHand(CardPlay cardPlay)
    {
        if (cardPlay.Target is { IsAlive: true, Monster: ThingsVakuuRemnant explicitHand } &&
            !explicitHand.IsControlSkippedThisTurn)
            return explicitHand;

        if (FindBoundLivingHand() is { } boundHand)
            return boundHand.IsControlSkippedThisTurn ? null : boundHand;

        ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
        return combatState?.Enemies
            .Where(static e => e.IsAlive)
            .Select(static e => e.Monster)
            .OfType<ThingsVakuuRemnant>()
            .FirstOrDefault(static h => !h.IsControlSkippedThisTurn);
    }

    protected ThingsVakuuProxyPower? ResolveOwnerProxyPower()
        => Owner?.Creature.GetPower<ThingsVakuuProxyPower>();

    protected void RefreshOwnerBacklashPreview(ThingsVakuuRemnant? alreadyRefreshedHand = null)
        => ResolveOwnerProxyPower()?.RefreshBoundOrFallbackHandIntent(alreadyRefreshedHand);

    protected static Task TriggerHandPlanAnimAsync(ThingsVakuuRemnant? hand)
    {
        if (hand == null || !hand.Creature.IsAlive || hand.IsControlSkippedThisTurn || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        return CreatureCmd.TriggerAnim(hand.Creature, ThingsVakuuRemnant.PlanCardTrigger, 0f);
    }

    protected async Task GainMonsterEnergyAsync(decimal amount)
    {
        if (amount <= 0m || Owner == null)
            return;

        using (ThingsVakuuProxyPower.BeginCommandEnergyGainScope(Owner))
        {
            await PlayerCmd.GainEnergy(amount, Owner);
        }
    }

    protected async Task ApplyHandVulnerableAsync(
        PlayerChoiceContext choiceContext,
        Creature handCreature,
        int amount)
    {
        if (amount <= 0 || !handCreature.IsAlive)
            return;

        bool hadVulnerable = handCreature.HasPower<VulnerablePower>();
        VulnerablePower? applied = await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            handCreature,
            amount,
            handCreature,
            this);
        if (!hadVulnerable && applied != null && applied.Amount > 0 && handCreature.Powers.Contains(applied))
        {
            // Command cards execute during Phase 2 (after the player's own play phase, while
            // CombatSide is still Player), so vanilla PowerCmd never sets SkipNextDurationTick
            // on enemy targets. Skipping the immediately following enemy turn-end tick ensures
            // newly applied Vulnerable (especially 1-stack in 2P-8P) covers a full player turn.
            applied.SkipNextDurationTick = true;
        }
    }
}

/// <summary>1. 挥抓 / Swipe — 1 Energy Attack: prepare 10 (A9: 12) damage to ALL players.</summary>
public sealed class ThingsVakuuCasualSwipe : ThingsVakuuCommandCard
{
    public const int BasePrepareDamage = 10;
    public const int AscensionPrepareDamage = 12;

    public ThingsVakuuCasualSwipe() : base(1, CardType.Attack) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("PrepareDamage", BasePrepareDamage)];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPrepareDamage, BasePrepareDamage);
        DynamicVars["PrepareDamage"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueAttack(DynamicVars["PrepareDamage"].IntValue, 1);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>2. 飞牌连击 / Card Flurry — 1 Energy Attack: prepare 6x2 (A9: 7x2) damage to ALL players.</summary>
public sealed class ThingsVakuuCardFlurry : ThingsVakuuCommandCard
{
    public const int BasePrepareDamage = 6;
    public const int AscensionPrepareDamage = 7;
    public const int HitCount = 2;

    public ThingsVakuuCardFlurry() : base(1, CardType.Attack) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareDamage", BasePrepareDamage),
        new IntVar("Hits", HitCount),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPrepareDamage, BasePrepareDamage);
        DynamicVars["PrepareDamage"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueAttack(
            DynamicVars["PrepareDamage"].IntValue,
            DynamicVars["Hits"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>3. 护身打击 / Guarded Strike — 2 Energy Attack: prepare 16 (A9: 19) damage + 12 (A8: 14) Block.</summary>
public sealed class ThingsVakuuGuardedStrike : ThingsVakuuCommandCard
{
    public const int BasePrepareDamage = 16;
    public const int AscensionPrepareDamage = 19;
    public const int BasePrepareBlock = 12;
    public const int AscensionPrepareBlock = 14;

    public ThingsVakuuGuardedStrike() : base(2, CardType.Attack) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareDamage", BasePrepareDamage),
        new IntVar("PrepareBlock", BasePrepareBlock),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloDmg = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPrepareDamage, BasePrepareDamage);
        int soloBlock = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareBlock, BasePrepareBlock);
        DynamicVars["PrepareDamage"].BaseValue = ScaleInverseForPlayers(soloDmg, playerCount);
        DynamicVars["PrepareBlock"].BaseValue = soloBlock;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand)
        {
            hand.QueueAttack(DynamicVars["PrepareDamage"].IntValue, 1);
            hand.QueueBlock(DynamicVars["PrepareBlock"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            return TriggerHandPlanAnimAsync(hand);
        }

        RefreshOwnerBacklashPreview();
        return Task.CompletedTask;
    }
}

/// <summary>4. 猛拍 / Deck Slam — 2 Energy Attack: prepare 24 (A9: 28) damage to ALL players.</summary>
public sealed class ThingsVakuuDeckSlam : ThingsVakuuCommandCard
{
    public const int BasePrepareDamage = 24;
    public const int AscensionPrepareDamage = 28;

    public ThingsVakuuDeckSlam() : base(2, CardType.Attack) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("PrepareDamage", BasePrepareDamage)];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPrepareDamage, BasePrepareDamage);
        DynamicVars["PrepareDamage"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueAttack(DynamicVars["PrepareDamage"].IntValue, 1);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>5. 牌墙 / Card Wall — 1 Energy Skill: prepare 12 (A8: 14) Block for the Hand.</summary>
public sealed class ThingsVakuuStackedWall : ThingsVakuuCommandCard
{
    public const int BasePrepareBlock = 12;
    public const int AscensionPrepareBlock = 14;

    public ThingsVakuuStackedWall() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("PrepareBlock", BasePrepareBlock)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloBlock = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareBlock, BasePrepareBlock);
        DynamicVars["PrepareBlock"].BaseValue = soloBlock;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueBlock(DynamicVars["PrepareBlock"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>6. 聚力 / Empower — 1 Energy Skill: prepare +2 (A9: +3) Strength for the Hand.</summary>
public sealed class ThingsVakuuDrawPower : ThingsVakuuCommandCard
{
    public const int BaseStrengthGain = 2;
    public const int AscensionStrengthGain = 3;

    public ThingsVakuuDrawPower() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("StrengthGain", BaseStrengthGain)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionStrengthGain, BaseStrengthGain);
        DynamicVars["StrengthGain"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueStrength(DynamicVars["StrengthGain"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>7. 恶魔低语 / Demon Whisper — 1 Energy Skill: prepare 2 Weak and 1 Vulnerable to ALL players.</summary>
public sealed class ThingsVakuuDemonWhisper : ThingsVakuuCommandCard
{
    public const int BaseWeak = 2;
    public const int BaseVulnerable = 1;

    public ThingsVakuuDemonWhisper() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("WeakAmount", BaseWeak),
        new IntVar("VulnerableAmount", BaseVulnerable),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["WeakAmount"].BaseValue = ScaleInverseForPlayers(BaseWeak, playerCount);
        DynamicVars["VulnerableAmount"].BaseValue = ScaleInverseForPlayers(BaseVulnerable, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueDebuffPlayers(
            DynamicVars["WeakAmount"].IntValue,
            DynamicVars["VulnerableAmount"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>8. 偷塞灼伤 / Slip Burns — 1 Energy Skill: prepare 2 Burns into ALL players' real Discard Piles.</summary>
public sealed class ThingsVakuuSlipBurns : ThingsVakuuCommandCard
{
    public const int BaseBurnCount = 2;

    public ThingsVakuuSlipBurns() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("BurnCount", BaseBurnCount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<Burn>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["BurnCount"].BaseValue = ScaleInverseForPlayers(BaseBurnCount, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueBurnsToVakuu(DynamicVars["BurnCount"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>9. 卡牌风暴 / Card Storm — 2 Energy Attack: prepare 7x3 (A9: 8x3) damage to ALL players.</summary>
public sealed class ThingsVakuuCardStorm : ThingsVakuuCommandCard
{
    public const int BasePrepareDamage = 7;
    public const int AscensionPrepareDamage = 8;
    public const int HitCount = 3;

    public ThingsVakuuCardStorm() : base(2, CardType.Attack) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareDamage", BasePrepareDamage),
        new IntVar("Hits", HitCount),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPrepareDamage, BasePrepareDamage);
        DynamicVars["PrepareDamage"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueAttack(
            DynamicVars["PrepareDamage"].IntValue,
            DynamicVars["Hits"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>10. 愈合 / Mend — 2 Energy Exhaust Skill: prepare 22 (A8: 26) HP heal for the Hand.</summary>
public sealed class ThingsVakuuSiphonVitality : ThingsVakuuCommandCard
{
    public const int BasePrepareHeal = 22;
    public const int AscensionPrepareHeal = 26;

    public ThingsVakuuSiphonVitality() : base(2, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("PrepareHeal", BasePrepareHeal)];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareHeal, BasePrepareHeal);
        DynamicVars["PrepareHeal"].BaseValue = solo;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueHeal(DynamicVars["PrepareHeal"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>11. 倒刺 / Barbs — 1 Energy Exhaust Skill: prepare 3 (A9: 4) Thorns for the Hand.</summary>
public sealed class ThingsVakuuThornedDeck : ThingsVakuuCommandCard
{
    public const int BaseThornsAmount = 3;
    public const int AscensionThornsAmount = 4;

    public ThingsVakuuThornedDeck() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("ThornsAmount", BaseThornsAmount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<ThornsPower>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionThornsAmount, BaseThornsAmount);
        DynamicVars["ThornsAmount"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueThorns(DynamicVars["ThornsAmount"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>12. 护身符 / Ward — 1 Energy Exhaust Skill: prepare 8 (A8: 10) Block and 1 Artifact for the Hand.</summary>
public sealed class ThingsVakuuSealedWard : ThingsVakuuCommandCard
{
    public const int BasePrepareBlock = 8;
    public const int AscensionPrepareBlock = 10;
    public const int BaseArtifactAmount = 1;

    public ThingsVakuuSealedWard() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareBlock", BasePrepareBlock),
        new IntVar("ArtifactAmount", BaseArtifactAmount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<ArtifactPower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloBlock = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareBlock, BasePrepareBlock);
        DynamicVars["PrepareBlock"].BaseValue = soloBlock;
        DynamicVars["ArtifactAmount"].BaseValue = ScaleInverseForPlayers(BaseArtifactAmount, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand)
        {
            hand.QueueBlock(DynamicVars["PrepareBlock"].IntValue);
            hand.QueueArtifact(DynamicVars["ArtifactAmount"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            return TriggerHandPlanAnimAsync(hand);
        }

        RefreshOwnerBacklashPreview();
        return Task.CompletedTask;
    }
}

/// <summary>13. 镀金护甲 / Gilded Armor — 2 Energy Exhaust Skill: prepare 6 (A8: 8) Plating for the Hand.</summary>
public sealed class ThingsVakuuGildedBinding : ThingsVakuuCommandCard
{
    public const int BasePlatingAmount = 6;
    public const int AscensionPlatingAmount = 8;

    public ThingsVakuuGildedBinding() : base(2, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("PlatingAmount", BasePlatingAmount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<PlatingPower>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPlatingAmount, BasePlatingAmount);
        DynamicVars["PlatingAmount"].BaseValue = solo;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueuePlating(DynamicVars["PlatingAmount"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>14. 黑暗仪式 / Dark Ritual — 2 Energy Exhaust Skill: prepare 1 (A9: 2) Ritual for the Hand.</summary>
public sealed class ThingsVakuuForbiddenRitual : ThingsVakuuCommandCard
{
    public const int BaseRitualAmount = 1;
    public const int AscensionRitualAmount = 2;

    public ThingsVakuuForbiddenRitual() : base(2, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("RitualAmount", BaseRitualAmount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<RitualPower>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionRitualAmount, BaseRitualAmount);
        DynamicVars["RitualAmount"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueRitual(DynamicVars["RitualAmount"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>15. 泼墨 / Ink Splash — 1 Energy Skill: prepare 2 Frail and 2 Slimed into ALL players' real Discard Piles.</summary>
public sealed class ThingsVakuuInkMire : ThingsVakuuCommandCard
{
    public const int BaseFrailAmount = 2;
    public const int BaseSlimedCount = 2;

    public ThingsVakuuInkMire() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("FrailAmount", BaseFrailAmount),
        new IntVar("SlimedCount", BaseSlimedCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FrailPower>(),
        HoverTipFactory.FromCard<Slimed>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["FrailAmount"].BaseValue = ScaleInverseForPlayers(BaseFrailAmount, playerCount);
        DynamicVars["SlimedCount"].BaseValue = ScaleInverseForPlayers(BaseSlimedCount, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand)
        {
            hand.QueueDebuffPlayers(0, 0, DynamicVars["FrailAmount"].IntValue);
            hand.QueueSlimedToVakuu(DynamicVars["SlimedCount"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            return TriggerHandPlanAnimAsync(hand);
        }

        RefreshOwnerBacklashPreview();
        return Task.CompletedTask;
    }
}

/// <summary>16. 震慑打击 / Dazing Strike — 1 Energy Attack: prepare 9 (A9: 11) damage and shuffle 2 Dazed into ALL players' real Draw Piles.</summary>
public sealed class ThingsVakuuDazeCascade : ThingsVakuuCommandCard
{
    public const int BasePrepareDamage = 9;
    public const int AscensionPrepareDamage = 11;
    public const int BaseDazedCount = 2;

    public ThingsVakuuDazeCascade() : base(1, CardType.Attack) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareDamage", BasePrepareDamage),
        new IntVar("DazedCount", BaseDazedCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<Dazed>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionPrepareDamage, BasePrepareDamage);
        DynamicVars["PrepareDamage"].BaseValue = ScaleInverseForPlayers(solo, playerCount);
        DynamicVars["DazedCount"].BaseValue = ScaleInverseForPlayers(BaseDazedCount, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand)
        {
            hand.QueueAttack(DynamicVars["PrepareDamage"].IntValue, 1);
            hand.QueueDazedToVakuu(DynamicVars["DazedCount"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            return TriggerHandPlanAnimAsync(hand);
        }

        RefreshOwnerBacklashPreview();
        return Task.CompletedTask;
    }
}

/// <summary>17. 限流 / Throttle — 0 Energy Exhaust Skill: next turn base Monster Energy -1, gain 1 Energy now.</summary>
public sealed class ThingsVakuuThrottleFlow : ThingsVakuuCommandCard
{
    public const int BaseEnergyLoss = 1;
    public const int ImmediateEnergyGain = 1;

    public ThingsVakuuThrottleFlow() : base(0, CardType.Skill) { }

    protected override bool NeedsTargetHand => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("EnergyLoss", BaseEnergyLoss),
        new EnergyVar(ImmediateEnergyGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ResolveOwnerProxyPower()?.AddNextTurnMonsterEnergyPenalty(DynamicVars["EnergyLoss"].IntValue);
        ResolveTargetHand(cardPlay)?.MarkSabotageTouched();
        await GainMonsterEnergyAsync(DynamicVars.Energy.BaseValue);
        RefreshOwnerBacklashPreview();
    }
}

/// <summary>18. 松手 / Loose Grip — 1 Energy Exhaust Skill: target Hand loses 4 Strength this turn, gain 1 Energy now.</summary>
public sealed class ThingsVakuuSlackGrip : ThingsVakuuCommandCard
{
    public const int BaseTempStrengthLoss = 4;
    public const int ImmediateEnergyGain = 1;

    public ThingsVakuuSlackGrip() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempStrengthLoss", BaseTempStrengthLoss),
        new EnergyVar(ImmediateEnergyGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        EnergyHoverTip,
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["TempStrengthLoss"].BaseValue = ScaleInverseForPlayers(BaseTempStrengthLoss, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            int loss = DynamicVars["TempStrengthLoss"].IntValue;
            await PowerCmd.Apply<ShacklingPotionPower>(choiceContext, hand.Creature, loss, hand.Creature, this);
            hand.MarkSabotageTouched();
            Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
        }

        await GainMonsterEnergyAsync(DynamicVars.Energy.BaseValue);
        RefreshOwnerBacklashPreview();
    }
}

/// <summary>19. 卖破绽 / Expose Flaw — 1 Energy Exhaust Skill: target Hand permanently loses 1 Strength and gains 1 Vulnerable, gain 1 Energy now.</summary>
public sealed class ThingsVakuuExposeFlaw : ThingsVakuuCommandCard
{
    public const int BaseStrengthLoss = 1;
    public const int BaseVulnerable = 1;
    public const int ImmediateEnergyGain = 1;

    public ThingsVakuuExposeFlaw() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("StrengthLoss", BaseStrengthLoss),
        new IntVar("VulnerableAmount", BaseVulnerable),
        new EnergyVar(ImmediateEnergyGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        EnergyHoverTip,
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["StrengthLoss"].BaseValue = ScaleInverseForPlayers(BaseStrengthLoss, playerCount);
        DynamicVars["VulnerableAmount"].BaseValue = ScaleInverseForPlayers(BaseVulnerable, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(
                choiceContext,
                hand.Creature,
                -DynamicVars["StrengthLoss"].IntValue,
                hand.Creature,
                this);
            if (hand.Creature.IsAlive)
            {
                await ApplyHandVulnerableAsync(
                    choiceContext,
                    hand.Creature,
                    DynamicVars["VulnerableAmount"].IntValue);
            }

            hand.MarkSabotageTouched();
            Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
        }

        await GainMonsterEnergyAsync(DynamicVars.Energy.BaseValue);
        RefreshOwnerBacklashPreview();
    }
}

/// <summary>
/// 20. 支援瓦库 / Fuel Vakuu — 1 Energy Exhaust Skill: next turn Vakuu (self in 1P, any living player in MP)
/// gains +1 extra Energy (fixed); gain 1 Energy now.
/// </summary>
public sealed class ThingsVakuuFeedVakuu : ThingsVakuuCommandCard
{
    public const int BaseEnergyGain = 1;
    public const int ImmediateEnergyGain = 1;

    public ThingsVakuuFeedVakuu() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool NeedsTargetHand => false;

    public override TargetType TargetType
    {
        get
        {
            if (!IsMutable || Owner == null)
                return TargetType.None;

            ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
            if (combatState == null)
                return TargetType.None;

            int livingPlayers = combatState.PlayerCreatures.Count(static c => c.IsAlive);
            // Uses AnyAlly in multiplayer paired with VakuuRemnantPatches so both self and teammates are targetable.
            return livingPlayers > 1 ? TargetType.AnyAlly : TargetType.None;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("EnergyGain", BaseEnergyGain),
        new EnergyVar(ImmediateEnergyGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EnergyHoverTip];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["EnergyGain"].BaseValue = BaseEnergyGain;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Player targetPlayer = cardPlay.Target is { IsAlive: true, Player: { } explicitPlayer }
            ? explicitPlayer
            : Owner;

        targetPlayer.Creature.GetPower<ThingsVakuuProxyPower>()
            ?.AddPendingVakuuBonusEnergy(DynamicVars["EnergyGain"].IntValue);
        ResolveTargetHand(cardPlay)?.MarkSabotageTouched();
        await GainMonsterEnergyAsync(DynamicVars.Energy.BaseValue);
        RefreshOwnerBacklashPreview();
    }
}

/// <summary>21. 残影盾 / Blur Guard — 1 Energy Skill: prepare 10 (A8: 12) Block and 1 Blur for the Hand.</summary>
public sealed class ThingsVakuuFoldedBulwark : ThingsVakuuCommandCard
{
    public const int BasePrepareBlock = 10;
    public const int AscensionPrepareBlock = 12;
    public const int BaseBlurAmount = 1;

    public ThingsVakuuFoldedBulwark() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareBlock", BasePrepareBlock),
        new IntVar("BlurAmount", BaseBlurAmount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<BlurPower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareBlock, BasePrepareBlock);
        DynamicVars["PrepareBlock"].BaseValue = solo;
        DynamicVars["BlurAmount"].BaseValue = ScaleInverseForPlayers(BaseBlurAmount, playerCount);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand)
        {
            hand.QueueBlock(DynamicVars["PrepareBlock"].IntValue);
            hand.QueueBlur(DynamicVars["BlurAmount"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            return TriggerHandPlanAnimAsync(hand);
        }

        RefreshOwnerBacklashPreview();
        return Task.CompletedTask;
    }
}

/// <summary>22. 铁壁 / Iron Wall — 2 Energy Skill: prepare 22 (A8: 26) Block for the Hand.</summary>
public sealed class ThingsVakuuIronboundStack : ThingsVakuuCommandCard
{
    public const int BasePrepareBlock = 22;
    public const int AscensionPrepareBlock = 26;

    public ThingsVakuuIronboundStack() : base(2, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("PrepareBlock", BasePrepareBlock)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override void ApplyCombatScaling(int playerCount)
    {
        int solo = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareBlock, BasePrepareBlock);
        DynamicVars["PrepareBlock"].BaseValue = solo;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ThingsVakuuRemnant? hand = ResolveTargetHand(cardPlay);
        hand?.QueueBlock(DynamicVars["PrepareBlock"].IntValue);
        RefreshOwnerBacklashPreview(hand);
        return TriggerHandPlanAnimAsync(hand);
    }
}

/// <summary>
/// 23. 燃尽 / Burnout — 1 Energy Exhaust Skill (Short-term buff / Long-term trade-off):
/// Hand immediately gains +4 (A9: +5) temporary Strength this turn. After acting, if at least 1 card
/// Attack was queued on this Hand, it permanently loses 2 Strength (1/N in MP); otherwise it gains +1 permanent Strength.
/// </summary>
public sealed class ThingsVakuuScorchedSurge : ThingsVakuuCommandCard
{
    public const int BaseTempStrengthGain = 4;
    public const int AscensionTempStrengthGain = 5;
    public const int BaseStrengthLoss = 2;
    public const int BaseIdleStrengthGain = 1;

    public ThingsVakuuScorchedSurge() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempStrengthGain", BaseTempStrengthGain),
        new IntVar("StrengthLoss", BaseStrengthLoss),
        new IntVar("IdleStrengthGain", BaseIdleStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloTemp = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionTempStrengthGain, BaseTempStrengthGain);
        DynamicVars["TempStrengthGain"].BaseValue = ScaleInverseForPlayers(soloTemp, playerCount);
        DynamicVars["StrengthLoss"].BaseValue = ScaleInverseForPlayers(BaseStrengthLoss, playerCount);
        DynamicVars["IdleStrengthGain"].BaseValue = ScaleInverseForPlayers(BaseIdleStrengthGain, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            await PowerCmd.Apply<FlexPotionPower>(
                choiceContext,
                hand.Creature,
                DynamicVars["TempStrengthGain"].IntValue,
                hand.Creature,
                this);
            hand.QueueBurnout(
                DynamicVars["StrengthLoss"].IntValue,
                DynamicVars["IdleStrengthGain"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
            await TriggerHandPlanAnimAsync(hand);
        }
        else
        {
            RefreshOwnerBacklashPreview();
        }
    }
}

/// <summary>
/// 24. 死守 / Last Stand — 2 Energy Exhaust Skill (Short-term buff / Long-term nerf):
/// Prepare 20 (A8: 24) Block for the Hand; Hand immediately gains 1 Vulnerable.
/// </summary>
public sealed class ThingsVakuuBrittleBastion : ThingsVakuuCommandCard
{
    public const int BasePrepareBlock = 20;
    public const int AscensionPrepareBlock = 24;
    public const int BaseVulnerable = 1;

    public ThingsVakuuBrittleBastion() : base(2, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PrepareBlock", BasePrepareBlock),
        new IntVar("VulnerableAmount", BaseVulnerable),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<VulnerablePower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloBlock = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionPrepareBlock, BasePrepareBlock);
        DynamicVars["PrepareBlock"].BaseValue = soloBlock;
        DynamicVars["VulnerableAmount"].BaseValue = ScaleInverseForPlayers(BaseVulnerable, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            hand.QueueBlock(DynamicVars["PrepareBlock"].IntValue);
            if (hand.Creature.IsAlive)
            {
                await ApplyHandVulnerableAsync(
                    choiceContext,
                    hand.Creature,
                    DynamicVars["VulnerableAmount"].IntValue);
            }

            RefreshOwnerBacklashPreview(hand);
            Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
            await TriggerHandPlanAnimAsync(hand);
        }
        else
        {
            RefreshOwnerBacklashPreview();
        }
    }
}

/// <summary>
/// 25. 透支 / Overdraw — 1 Energy Exhaust Skill (Short-term buff / Long-term trade-off):
/// Gain 2 immediate Monster Energy, draw 2 cards, give the Hand 1 Artifact, and prepare +1 Strength;
/// reduce next turn's Monster Energy by 1.
/// </summary>
public sealed class ThingsVakuuOverdrawSurge : ThingsVakuuCommandCard
{
    public const int ImmediateEnergyGain = 2;
    public const int BaseDrawCount = 2;
    public const int BaseArtifactAmount = 1;
    public const int BaseStrengthGain = 1;
    public const int BaseNextTurnEnergyLoss = 1;

    public ThingsVakuuOverdrawSurge() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(ImmediateEnergyGain),
        new IntVar("DrawCount", BaseDrawCount),
        new IntVar("ArtifactAmount", BaseArtifactAmount),
        new IntVar("StrengthGain", BaseStrengthGain),
        new IntVar("EnergyLoss", BaseNextTurnEnergyLoss),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EnergyHoverTip,
        HoverTipFactory.FromPower<ArtifactPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["StrengthGain"].BaseValue = ScaleInverseForPlayers(BaseStrengthGain, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ResolveOwnerProxyPower()?.AddNextTurnMonsterEnergyPenalty(DynamicVars["EnergyLoss"].IntValue);

        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            int exactArtifact = DynamicVars["ArtifactAmount"].IntValue;
            int beforeArtifact = hand.Creature.GetPowerAmount<ArtifactPower>();
            ArtifactPower? appliedArtifact = await PowerCmd.Apply<ArtifactPower>(
                choiceContext,
                hand.Creature,
                exactArtifact,
                hand.Creature,
                this);
            if (appliedArtifact != null && appliedArtifact.Amount != beforeArtifact + exactArtifact)
            {
                appliedArtifact.SetAmount(beforeArtifact + exactArtifact, silent: true);
            }

            hand.QueueStrength(DynamicVars["StrengthGain"].IntValue);
            Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
            await TriggerHandPlanAnimAsync(hand);
        }

        await GainMonsterEnergyAsync(DynamicVars.Energy.BaseValue);
        await CardPileCmd.Draw(choiceContext, DynamicVars["DrawCount"].IntValue, Owner, fromHandDraw: true);
        RefreshOwnerBacklashPreview();
    }
}

/// <summary>
/// 26. 蓄力 / Wind Up — 1 Energy Skill (Long-term buff / Short-term nerf):
/// Hand immediately loses 4 (A9: 3) Strength this turn and gains 1 Weak;
/// prepare +1 (A9: +2) permanent Strength for the Hand.
/// </summary>
public sealed class ThingsVakuuCoiledRestraint : ThingsVakuuCommandCard
{
    public const int BaseTempStrengthLoss = 4;
    public const int AscensionTempStrengthLoss = 3;
    public const int BaseWeakAmount = 1;
    public const int BaseStrengthGain = 1;
    public const int AscensionStrengthGain = 2;

    public ThingsVakuuCoiledRestraint() : base(1, CardType.Skill) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempStrengthLoss", BaseTempStrengthLoss),
        new IntVar("WeakAmount", BaseWeakAmount),
        new IntVar("StrengthGain", BaseStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<WeakPower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloLoss = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionTempStrengthLoss, BaseTempStrengthLoss);
        int soloGain = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionStrengthGain, BaseStrengthGain);
        DynamicVars["TempStrengthLoss"].BaseValue = ScaleInverseForPlayers(soloLoss, playerCount);
        DynamicVars["WeakAmount"].BaseValue = ScaleInverseForPlayers(BaseWeakAmount, playerCount);
        DynamicVars["StrengthGain"].BaseValue = ScaleInverseForPlayers(soloGain, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            await PowerCmd.Apply<ShacklingPotionPower>(
                choiceContext,
                hand.Creature,
                DynamicVars["TempStrengthLoss"].IntValue,
                hand.Creature,
                this);
            if (hand.Creature.IsAlive)
            {
                await PowerCmd.Apply<WeakPower>(
                    choiceContext,
                    hand.Creature,
                    DynamicVars["WeakAmount"].IntValue,
                    hand.Creature,
                    this);
            }

            hand.QueueStrength(DynamicVars["StrengthGain"].IntValue);
            RefreshOwnerBacklashPreview(hand);
            Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
            await TriggerHandPlanAnimAsync(hand);
        }
        else
        {
            RefreshOwnerBacklashPreview();
        }
    }
}

/// <summary>
/// 27. 撕毁契约 / Broken Pact — 1 Energy Exhaust Skill (Long-term buff / Short-term nerf):
/// Hand immediately loses 10 (A8: 8) HP (non-lethal, min 1 HP) and gains 1 Vulnerable;
/// next turn your base Monster Energy increases by 1, and prepare +1 (A9: +2) permanent Strength for the Hand.
/// </summary>
public sealed class ThingsVakuuShatteredPact : ThingsVakuuCommandCard
{
    public const int BaseHpLoss = 10;
    public const int AscensionHpLoss = 8;
    public const int BaseVulnerableAmount = 1;
    public const int BaseNextTurnEnergyGain = 1;
    public const int BaseStrengthGain = 1;
    public const int AscensionStrengthGain = 2;

    public ThingsVakuuShatteredPact() : base(1, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HpLoss", BaseHpLoss),
        new IntVar("VulnerableAmount", BaseVulnerableAmount),
        new IntVar("NextTurnEnergyGain", BaseNextTurnEnergyGain),
        new IntVar("StrengthGain", BaseStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        int soloHpLoss = AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionHpLoss, BaseHpLoss);
        int soloStrGain = AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, AscensionStrengthGain, BaseStrengthGain);
        DynamicVars["HpLoss"].BaseValue = ScaleInverseForPlayers(soloHpLoss, playerCount);
        DynamicVars["VulnerableAmount"].BaseValue = ScaleInverseForPlayers(BaseVulnerableAmount, playerCount);
        DynamicVars["StrengthGain"].BaseValue = ScaleInverseForPlayers(soloStrGain, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ResolveOwnerProxyPower()?.AddNextTurnMonsterEnergyBonus(DynamicVars["NextTurnEnergyGain"].IntValue);

        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            int actualLoss = Math.Min(DynamicVars["HpLoss"].IntValue, Math.Max(0, hand.Creature.CurrentHp - 1));
            if (actualLoss > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    hand.Creature,
                    actualLoss,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    this,
                    cardPlay);
            }

            if (hand.Creature.IsAlive)
            {
                await ApplyHandVulnerableAsync(
                    choiceContext,
                    hand.Creature,
                    DynamicVars["VulnerableAmount"].IntValue);
                hand.QueueStrength(DynamicVars["StrengthGain"].IntValue);
                RefreshOwnerBacklashPreview(hand);
                Sts2VersionSeam.RefreshMonsterIntentsUi(hand.Creature);
                await TriggerHandPlanAnimAsync(hand);
            }
            else
            {
                RefreshOwnerBacklashPreview();
            }
        }
        else
        {
            RefreshOwnerBacklashPreview();
        }
    }
}

/// <summary>
/// 28. 加码 / Up the Ante — 0 Energy Exhaust Skill:
/// Monster gains 1 immediate Energy now; next turn Vakuu (self in 1P, any living player in MP) gains +1 extra Energy (fixed),
/// and prepares +1 Strength (1/N, min 1) for your Ghost Hand.
/// </summary>
public sealed class ThingsVakuuLendEnergy : ThingsVakuuCommandCard
{
    public const int ImmediateEnergyGain = 1;
    public const int BaseVakuuEnergyGain = 1;
    public const int BaseStrengthGain = 1;

    public ThingsVakuuLendEnergy() : base(0, CardType.Skill) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool NeedsTargetHand => false;

    public override TargetType TargetType
    {
        get
        {
            if (!IsMutable || Owner == null)
                return TargetType.None;

            ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
            if (combatState == null)
                return TargetType.None;

            int livingPlayers = combatState.PlayerCreatures.Count(static c => c.IsAlive);
            return livingPlayers > 1 ? TargetType.AnyAlly : TargetType.None;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(ImmediateEnergyGain),
        new IntVar("EnergyGain", BaseVakuuEnergyGain),
        new IntVar("StrengthGain", BaseStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EnergyHoverTip,
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    public override void ApplyCombatScaling(int playerCount)
    {
        DynamicVars["EnergyGain"].BaseValue = BaseVakuuEnergyGain;
        DynamicVars["StrengthGain"].BaseValue = ScaleInverseForPlayers(BaseStrengthGain, playerCount);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Player targetPlayer = cardPlay.Target is { IsAlive: true, Player: { } explicitPlayer }
            ? explicitPlayer
            : Owner;

        targetPlayer.Creature.GetPower<ThingsVakuuProxyPower>()
            ?.AddPendingVakuuBonusEnergy(DynamicVars["EnergyGain"].IntValue);
        if (ResolveTargetHand(cardPlay) is { } hand && hand.Creature.IsAlive)
        {
            hand.QueueStrength(DynamicVars["StrengthGain"].IntValue);
            await TriggerHandPlanAnimAsync(hand);
        }

        await GainMonsterEnergyAsync(DynamicVars.Energy.BaseValue);
        RefreshOwnerBacklashPreview();
    }
}
