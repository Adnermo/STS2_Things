using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// Custom modular card bound at the Rotating Bindery (<see cref="Events.ThingsRotatingBindery"/>).
/// Supports three base forms (Attack / Skill / Power) paired with one of twelve thematic
/// movable-type stamps, serialized robustly via integer <see cref="SavedPropertyAttribute"/> fields.
/// </summary>
public sealed class ThingsBoundFolio : ThingsCardModel
{
    public enum FolioStamp
    {
        None = 0,
        // Attack stamps
        TwinPress = 1,
        Blotter = 2,
        Bookmark = 3,
        GiltEdge = 4,
        // Skill stamps
        MarginNotes = 5,
        VellumFold = 6,
        QuickIndex = 7,
        BrassClasp = 8,
        // Power stamps
        MarginWard = 9,
        InkVolley = 10,
        LivingErrata = 11,
        PlatingSeal = 12,
    }

    public const int BaseAttackDamage = 12;
    public const int UpgradeAttackDamage = 4;
    public const int TwinPressHitDamage = 7;
    public const int UpgradeTwinPressHitDamage = 2;
    public const int TwinPressHits = 2;
    public const int BlotterWeakStacks = 2;
    public const int BlotterVulnerableStacks = 2;
    public const int BookmarkDrawCount = 2;
    public const int GiltVigorStacks = 6;

    public const int BaseSkillBlock = 11;
    public const int UpgradeSkillBlock = 4;
    public const int MarginNotesDrawCount = 2;
    public const int VellumFoldEnergy = 1;
    public const int QuickIndexTargets = 1;
    public const int BrassClaspBlurStacks = 2;

    public const int MarginWardBlockStacks = ThingsMarginWardPower.DefaultBlockAmount;
    public const int InkVolleyDamageStacks = ThingsInkVolleyPower.DefaultDamageAmount;
    public const int InkVolleyTriggerCount = ThingsInkVolleyPower.TriggerThreshold;
    public const int LivingErrataUpgradeStacks = 1;
    public const int PlatingSealStacks = 4;

    private int _savedTypeRaw = (int)CardType.Attack;
    private int _savedStampRaw = (int)FolioStamp.None;

    public ThingsBoundFolio()
        : base(1, CardType.Attack, CardRarity.Event, TargetType.AnyEnemy, shouldShowInCardLibrary: false)
    {
    }

    [SavedProperty(SerializationCondition.AlwaysSave, -1)]
    public int SavedTypeRaw
    {
        get => _savedTypeRaw;
        set
        {
            AssertMutable();
            _savedTypeRaw = value;
        }
    }

    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public int SavedStampRaw
    {
        get => _savedStampRaw;
        set
        {
            AssertMutable();
            _savedStampRaw = value;
        }
    }

    public CardType BoundType
    {
        get => Enum.IsDefined(typeof(CardType), _savedTypeRaw) && (CardType)_savedTypeRaw != CardType.None
            ? (CardType)_savedTypeRaw
            : CardType.Attack;
        set => SavedTypeRaw = (int)value;
    }

    public FolioStamp BoundStamp
    {
        get => Enum.IsDefined(typeof(FolioStamp), _savedStampRaw)
            ? (FolioStamp)_savedStampRaw
            : FolioStamp.None;
        set => SavedStampRaw = (int)value;
    }

    public override CardType Type => BoundType;

    public override TargetType TargetType =>
        Type == CardType.Attack ? TargetType.AnyEnemy : TargetType.Self;

    public override bool GainsBlock => Type == CardType.Skill;

    public override CardPoolModel Pool => ModelDb.CardPool<EventCardPool>();

    public override string PortraitPath => GetFolioPortraitPath(Type);

    protected override string PortraitPngPath => GetFolioPortraitPath(Type);

    public override IEnumerable<string> AllPortraitPaths =>
    [
        GetFolioPortraitPath(CardType.Attack),
        GetFolioPortraitPath(CardType.Skill),
        GetFolioPortraitPath(CardType.Power),
    ];

    protected override IEnumerable<string> ExtraRunAssetPaths => AllPortraitPaths;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(BaseAttackDamage, ValueProp.Move),
        new DamageVar("SplitDamage", TwinPressHitDamage, ValueProp.Move),
        new IntVar("MultiHit", TwinPressHits),
        new BlockVar(BaseSkillBlock, ValueProp.Move),
        new PowerVar<WeakPower>("BlotterWeak", BlotterWeakStacks),
        new PowerVar<VulnerablePower>("BlotterVulnerable", BlotterVulnerableStacks),
        new CardsVar("BookmarkDraw", BookmarkDrawCount),
        new PowerVar<VigorPower>("GiltVigor", GiltVigorStacks),
        new CardsVar("MarginDraw", MarginNotesDrawCount),
        new EnergyVar("NextTurnEnergy", VellumFoldEnergy),
        new IntVar("DiscountCount", QuickIndexTargets),
        new PowerVar<BlurPower>("ClaspBlur", BrassClaspBlurStacks),
        new PowerVar<ThingsMarginWardPower>("MarginWardBlock", MarginWardBlockStacks),
        new PowerVar<ThingsInkVolleyPower>("InkVolleyDamage", InkVolleyDamageStacks),
        new IntVar("VolleyTrigger", InkVolleyTriggerCount),
        new PowerVar<ThingsLivingErrataPower>("ErrataUpgrades", LivingErrataUpgradeStacks),
        new PowerVar<PlatingPower>("PlatingStacks", PlatingSealStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        BoundStamp == FolioStamp.VellumFold
            ? [HoverTipFactory.ForEnergy(this), ..GetStampHoverTips(BoundStamp)]
            : GetStampHoverTips(BoundStamp);

    public static string GetFolioPortraitPath(CardType cardType)
    {
        string suffix = cardType switch
        {
            CardType.Skill => "skill",
            CardType.Power => "power",
            _ => "attack",
        };
        return ImageHelper.GetImagePath($"packed/card_portraits/event/things_bound_folio_{suffix}.png");
    }

    public static IReadOnlyList<FolioStamp> GetStampsForType(CardType cardType) => cardType switch
    {
        CardType.Attack =>
        [
            FolioStamp.TwinPress,
            FolioStamp.Blotter,
            FolioStamp.Bookmark,
            FolioStamp.GiltEdge,
        ],
        CardType.Skill =>
        [
            FolioStamp.MarginNotes,
            FolioStamp.VellumFold,
            FolioStamp.QuickIndex,
            FolioStamp.BrassClasp,
        ],
        CardType.Power =>
        [
            FolioStamp.MarginWard,
            FolioStamp.InkVolley,
            FolioStamp.LivingErrata,
            FolioStamp.PlatingSeal,
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(cardType), cardType, null),
    };

    public static IHoverTip[] GetStampHoverTips(FolioStamp stamp) => stamp switch
    {
        FolioStamp.Blotter =>
        [
            HoverTipFactory.FromPower<WeakPower>(),
            HoverTipFactory.FromPower<VulnerablePower>(),
        ],
        FolioStamp.GiltEdge => [HoverTipFactory.FromPower<VigorPower>()],
        FolioStamp.VellumFold => [HoverTipFactory.FromPower<EnergyNextTurnPower>()],
        FolioStamp.BrassClasp => [HoverTipFactory.FromPower<BlurPower>()],
        FolioStamp.MarginWard =>
        [
            HoverTipFactory.FromPower<ThingsMarginWardPower>(),
            HoverTipFactory.Static(StaticHoverTip.Block),
        ],
        FolioStamp.InkVolley => [HoverTipFactory.FromPower<ThingsInkVolleyPower>()],
        FolioStamp.LivingErrata => [HoverTipFactory.FromPower<ThingsLivingErrataPower>()],
        FolioStamp.PlatingSeal => [HoverTipFactory.FromPower<PlatingPower>()],
        _ => Array.Empty<IHoverTip>(),
    };

    protected override void AddExtraArgsToDescription(LocString description)
    {
        description.Add("CardType", Type.ToString());
        description.Add("HasStamp", BoundStamp != FolioStamp.None);
        description.Add("IsTwinPress", BoundStamp == FolioStamp.TwinPress);
        foreach (FolioStamp stamp in Enum.GetValues<FolioStamp>())
            description.Add(stamp.ToString(), BoundStamp == stamp);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        switch (Type)
        {
            case CardType.Attack:
                ArgumentNullException.ThrowIfNull(cardPlay.Target);
                await ExecuteAttackAsync(choiceContext, cardPlay.Target, cardPlay);
                break;

            case CardType.Skill:
                await ExecuteSkillAsync(choiceContext, cardPlay);
                break;

            case CardType.Power:
                await ExecutePowerAsync(choiceContext);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(Type), Type, null);
        }
    }

    private async Task ExecuteAttackAsync(PlayerChoiceContext choiceContext, Creature target, CardPlay cardPlay)
    {
        if (BoundStamp == FolioStamp.TwinPress)
        {
            await AttackFromCard(DynamicVars["SplitDamage"].BaseValue, cardPlay)
                .WithHitCount(DynamicVars["MultiHit"].IntValue)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
            return;
        }

        await AttackFromCard(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        switch (BoundStamp)
        {
            case FolioStamp.Blotter:
                await PowerCmd.Apply<WeakPower>(
                    choiceContext, target, DynamicVars["BlotterWeak"].BaseValue, Owner.Creature, this);
                await PowerCmd.Apply<VulnerablePower>(
                    choiceContext, target, DynamicVars["BlotterVulnerable"].BaseValue, Owner.Creature, this);
                break;

            case FolioStamp.Bookmark:
                await CardPileCmd.Draw(choiceContext, DynamicVars["BookmarkDraw"].IntValue, Owner);
                break;

            case FolioStamp.GiltEdge:
                if (Owner.Creature.IsAlive)
                {
                    await PowerCmd.Apply<VigorPower>(
                        choiceContext, Owner.Creature, DynamicVars["GiltVigor"].BaseValue, Owner.Creature, this);
                }
                break;
        }
    }

    private async Task ExecuteSkillAsync(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        switch (BoundStamp)
        {
            case FolioStamp.MarginNotes:
                await CardPileCmd.Draw(choiceContext, DynamicVars["MarginDraw"].IntValue, Owner);
                break;

            case FolioStamp.VellumFold:
                if (Owner.Creature.IsAlive)
                {
                    await PowerCmd.Apply<EnergyNextTurnPower>(
                        choiceContext, Owner.Creature, DynamicVars["NextTurnEnergy"].IntValue, Owner.Creature, this);
                }
                break;

            case FolioStamp.QuickIndex:
                ApplyQuickIndexFreeThisTurn();
                break;

            case FolioStamp.BrassClasp:
                if (Owner.Creature.IsAlive)
                {
                    await PowerCmd.Apply<BlurPower>(
                        choiceContext, Owner.Creature, DynamicVars["ClaspBlur"].BaseValue, Owner.Creature, this);
                }
                break;
        }
    }

    private void ApplyQuickIndexFreeThisTurn()
    {
        List<CardModel> candidates = PileType.Hand.GetPile(Owner).Cards
            .Where(c => c != this && !c.EnergyCost.CostsX && c.EnergyCost.Canonical >= 0)
            .ToList();
        if (candidates.Count == 0)
            return;

        List<CardModel> nonFree = candidates
            .Where(static c => c.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
            .ToList();
        List<CardModel> pool = nonFree.Count > 0 ? nonFree : candidates;

        int picks = DynamicVars["DiscountCount"].IntValue;
        for (int i = 0; i < picks && pool.Count > 0; i++)
        {
            CardModel picked = Owner.RunState.Rng.CombatEnergyCosts.NextItem(pool)!;
            pool.Remove(picked);
            picked.SetToFreeThisTurn();
            Sts2VersionSeam.PlayCardCostFeedback(picked);
        }
    }

    private async Task ExecutePowerAsync(PlayerChoiceContext choiceContext)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        if (!Owner.Creature.IsAlive)
            return;

        switch (BoundStamp)
        {
            case FolioStamp.MarginWard:
                await PowerCmd.Apply<ThingsMarginWardPower>(
                    choiceContext, Owner.Creature, DynamicVars["MarginWardBlock"].BaseValue, Owner.Creature, this);
                break;

            case FolioStamp.InkVolley:
                await PowerCmd.Apply<ThingsInkVolleyPower>(
                    choiceContext, Owner.Creature, DynamicVars["InkVolleyDamage"].BaseValue, Owner.Creature, this);
                break;

            case FolioStamp.LivingErrata:
                await PowerCmd.Apply<ThingsLivingErrataPower>(
                    choiceContext, Owner.Creature, DynamicVars["ErrataUpgrades"].BaseValue, Owner.Creature, this);
                break;

            case FolioStamp.PlatingSeal:
                await PowerCmd.Apply<PlatingPower>(
                    choiceContext, Owner.Creature, DynamicVars["PlatingStacks"].BaseValue, Owner.Creature, this);
                break;
        }
    }

    protected override void OnUpgrade()
    {
        switch (Type)
        {
            case CardType.Attack:
                DynamicVars.Damage.UpgradeValueBy(UpgradeAttackDamage);
                DynamicVars["SplitDamage"].UpgradeValueBy(UpgradeTwinPressHitDamage);
                break;

            case CardType.Skill:
                DynamicVars.Block.UpgradeValueBy(UpgradeSkillBlock);
                break;

            case CardType.Power:
                EnergyCost.UpgradeBy(-1);
                break;
        }
    }
}
