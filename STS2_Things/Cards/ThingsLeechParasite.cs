using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// A removable status that grants living Sanguine Leeches Regen and afflicts ONLY its holder with
/// <see cref="ThingsLeechTaintPower"/> (Blood Taint) if left in hand at Turn End.
/// </summary>
public sealed class ThingsLeechParasite : ThingsCardModel
{
    public const int FeedAmount = 2;
    public ThingsLeechParasite() : base(1, CardType.Status, CardRarity.Status, TargetType.None) { }
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();
    protected override string? CustomPortraitPath => "res://images/cards/things_leech_parasite.png";
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<RegenPower>(FeedAmount), new PowerVar<ThingsLeechTaintPower>(FeedAmount)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<RegenPower>(), HoverTipFactory.FromPower<ThingsLeechTaintPower>()];
    public override bool HasTurnEndInHandEffect => true;
    public Creature? OwnerLeech { get; private set; }
    public bool SuppressReinfestOnExhaust { get; set; }

    public void BindOwnerLeech(Creature? leech)
    {
        AssertMutable();
        OwnerLeech = leech;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        SuppressReinfestOnExhaust = false;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        // CombatManager selects cards that were in hand, then moves them to Play
        // before invoking this callback. Checking
        // Hand here would suppress the effect in an actual turn-end sequence.
        if (Owner.Creature.IsDead || CombatState == null)
            return;
        Creature[] livingLeeches = CombatState.Enemies
            .Where(c => c.IsAlive && c.Monster is ThingsSanguineLeech)
            .ToArray();
        if (livingLeeches.Length == 0)
            return;

        bool isExtendedParty = MultiplayerCompat.IsExtendedParty(CombatState);
        int roundNumber = CombatState.RoundNumber;
        foreach (var leech in livingLeeches)
        {
            if (isExtendedParty &&
                leech.Monster is ThingsSanguineLeech sanguineLeech &&
                !sanguineLeech.TryConsumeParasiteFeedThisRound(roundNumber))
            {
                continue;
            }
            decimal regeneration = DynamicVars["RegenPower"].BaseValue;
            // Native Regen multiplies its first application in multiplayer, while subsequent
            // stacks are unscaled. Each parasite already resolves per player: grant exactly
            // the displayed two stacks without multiplying that first application again.
            if (leech.GetPower<RegenPower>() == null && CombatState.Players.Count > 1)
            {
                decimal multiplier = ModelDb.Power<RegenPower>().GetScaledAmountForMultiplayer(
                    CombatState, Owner.Creature, 1m, leech, this);
                // ApplyInternal truncates to an integer. Round the inverse upward so a
                // repeating decimal cannot become 1.999... and silently lose a stack.
                if (multiplier > 0) regeneration = decimal.Ceiling(regeneration / multiplier * 1_000_000m) / 1_000_000m;
            }
            await PowerCmd.Apply<RegenPower>(choiceContext, leech, regeneration, Owner.Creature, this);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThingsLeechTaintPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["ThingsLeechTaintPower"].BaseValue,
                null,
                this);
        }
    }
}
