using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 日食下的日晷 (Eclipsed Sundial) Option 2:
/// Every time you play 12 cards, gain 1 stack of Blur (残影). Counter persists across combats.
/// </summary>
public sealed class ThingsBlurSundial : ThingsRelicModel
{
    public const int CardThreshold = 12;
    public const int BlurStacks = 1;

    private int _cardsPlayed;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;

    public override int DisplayAmount => CardsPlayed;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", CardThreshold),
        new PowerVar<BlurPower>(BlurStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<BlurPower>()];

    [SavedProperty]
    public int CardsPlayed
    {
        get => _cardsPlayed;
        private set
        {
            AssertMutable();
            _cardsPlayed = value % CardThreshold;
            UpdateDisplay();
        }
    }

    private void UpdateDisplay()
    {
        Status = CardsPlayed == CardThreshold - 1
            ? RelicStatus.Active
            : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner || Owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;

        CardsPlayed++;
        if (CardsPlayed != 0)
            return;

        Flash();
        await PowerCmd.Apply<BlurPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["BlurPower"].BaseValue,
            Owner.Creature,
            null);
    }
}
