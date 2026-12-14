using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;
using STS2_Things.Events.Minigames;

namespace STS2_Things.Events;

/// <summary>Shared menu choice, individual meals and rewards, synchronized curse combat.</summary>
public sealed class ThingsPoliteMaw : ThingsEventModel
{
    public const int SkillGold = 75;

    private const int DescriptionMinimumHeight = 72;
    private RelicModel? _offeredRelic;
    private bool _combatRequested;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _offeredRelic = null;
        _combatRequested = false;
    }

    public override bool IsShared => true;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new GoldVar(SkillGold),
         new LocalizedStringVar("Relic", static owner =>
             owner is ThingsPoliteMaw { _offeredRelic: { } r }
                 ? r.Title.GetFormattedText()
                 : new LocString("events", "THINGS_POLITE_MAW.uncommonRelic").GetFormattedText())];

    public override void OnRoomEnter()
    {
        base.OnRoomEnter();
        // Five native buttons plus the multiplayer label need less empty space
        // below this short description. Preserve native fonts and button sizes.
        if (Node?.GetNodeOrNull<Control>("%EventDescription") is { } description)
        {
            description.CustomMinimumSize = new Vector2(description.CustomMinimumSize.X, DescriptionMinimumHeight);
            if (description.GetParent() is Control box)
                box.OffsetTop = Mathf.Min(box.OffsetTop, 168f);
        }
    }

    private static bool HasFood(Player player, CardType type) => !player.Creature.IsDead &&
        player.Deck.Cards.Count > 1 && player.Deck.Cards.Any(card => card.IsRemovable && card.Type == type);

    private bool CanAnyoneFeed(CardType type) =>
        EventOwner.RunState.Players.Any(player => HasFood(player, type));

    private bool CanFeedCurse => CanAnyoneFeed(CardType.Curse);

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player =>
            !player.Creature.IsDead
            && (HasFood(player, CardType.Attack)
                || HasFood(player, CardType.Skill)
                || HasFood(player, CardType.Power)
                || HasFood(player, CardType.Curse)));

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        // Reserve once, like native Wongo's featured relic. Revisiting the menu
        // never rolls another relic or consumes another grab-bag entry.
        if (!isPreFinished && _offeredRelic == null && HasFood(EventOwner, CardType.Power))
        {
            _offeredRelic = RelicFactory.PullNextRelicFromFront(EventOwner, RelicRarity.Uncommon).ToMutable();
            _offeredRelic.Owner = EventOwner;
            ((StringVar)DynamicVars["Relic"]).StringValue = _offeredRelic.Title.GetFormattedText();
        }
        return Task.CompletedTask;
    }

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "ATTACK", "SKILL", "POWER", "CURSE");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool attack = CanAnyoneFeed(CardType.Attack);
        bool skill = CanAnyoneFeed(CardType.Skill);
        bool power = CanAnyoneFeed(CardType.Power);
        bool curse = CanFeedCurse;

        List<EventOption> options =
        [
            new EventOption(this, attack ? FeedAttack : null,
                InitialOptionKey(attack ? "ATTACK" : "ATTACK_LOCKED"),
                [HoverTipFactory.FromPotion<AttackPotion>()]),
            new EventOption(this, skill ? FeedSkill : null,
                InitialOptionKey(skill ? "SKILL" : "SKILL_LOCKED")),
            new EventOption(this, power ? FeedPower : null,
                InitialOptionKey(power ? "POWER" : "POWER_LOCKED"),
                _offeredRelic?.HoverTips ?? Array.Empty<IHoverTip>()),
            new EventOption(this, curse ? FeedCurse : null, InitialOptionKey(curse ? "CURSE" : "CURSE_LOCKED")),
        ];
        // Shared-safe zero-softlock fallback only when all 4 feeding options are locked party-wide.
        if (!attack && !skill && !power && !curse)
        {
            options.Add(new EventOption(this, Leave, InitialOptionKey("LEAVE")));
        }
        return options;
    }

    private async Task<bool> TakeFood(CardType type)
    {
        if (!HasFood(EventOwner, type)) return false;
        var prompt = L10NLookup($"THINGS_POLITE_MAW.selection.{type.ToString().ToUpperInvariant()}");
        DynamicVars.AddTo(prompt);
        var card = (await CardSelectCmd.FromDeckForRemoval(EventOwner,
            new CardSelectorPrefs(prompt, 1),
            card => card.Type == type)).FirstOrDefault();
        if (card == null || EventOwner.Creature.IsDead || EventOwner.Deck.Cards.Count <= 1 ||
            !EventOwner.Deck.Cards.Contains(card) || !card.IsRemovable || card.Type != type) return false;
        await CardPileCmd.RemoveFromDeck(card);
        return true;
    }

    private async Task FeedAttack()
    {
        if (!HasFood(EventOwner, CardType.Attack)) { Finish("NO_FOOD"); return; }
        if (!await TakeFood(CardType.Attack)) { Finish("ABORTED"); return; }
        Finish("ATTACK");
        // Native reward screen lets the player discard an old potion if full.
        await ThingsEventMinigameSync.TryOfferCustomRewardsAsync(EventOwner,
            [new PotionReward(ModelDb.Potion<AttackPotion>().ToMutable(), EventOwner)]);
    }

    private async Task FeedSkill()
    {
        if (!HasFood(EventOwner, CardType.Skill)) { Finish("NO_FOOD"); return; }
        if (!await TakeFood(CardType.Skill)) { Finish("ABORTED"); return; }
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, EventOwner);
        Finish("SKILL");
    }

    private async Task FeedPower()
    {
        if (!HasFood(EventOwner, CardType.Power) || _offeredRelic == null) { Finish("NO_FOOD"); return; }
        if (!await TakeFood(CardType.Power)) { Finish("ABORTED"); return; }
        await RelicCmd.Obtain(_offeredRelic, EventOwner);
        Finish("POWER");
    }

    private async Task FeedCurse()
    {
        if (_combatRequested) return;
        _combatRequested = true;
        await TakeFood(CardType.Curse);
        // Even players without a curse (and dead players) must report ready.
        // The native synchronizer waits for every event instance before entering.
        EnterCombatWithoutExitingEvent<ThingsCaveMawWeak>(Array.Empty<Reward>(), shouldResumeAfterCombat: false);
    }

    private Task Leave()
    {
        Finish("LEAVE");
        return Task.CompletedTask;
    }
    private void Finish(string page)
    {
        if (!IsFinished) SetEventFinished(L10NLookup($"THINGS_POLITE_MAW.pages.{page}.description"));
    }
}
