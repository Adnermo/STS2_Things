using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 贪婪巨著 (Greedy Tome) — Act 3 Elite.
/// Deterministic 4-turn cycle:
///   Page Bite (26/30 + 1 random Colorless card to each living player) ->
///   Spine Slam (20/23 + 20/24 Block + 1 random Colorless card) ->
///   Paper-Blade Flurry (9x3 / 10x3 + 1 random Colorless card) ->
///   Avaricious Index (+4/+5 Strength, 2 Frail to all players; no Colorless card) -> repeat.
/// Every 13th card played by a player is devoured for this combat only after resolving,
/// granting Greedy Tome +3 (A0) / +4 (A9+) Strength.
/// </summary>
public sealed class ThingsGreedyTome : ThingsSpineMonster
{
    public const int DevourCardThreshold = 13;
    public const int BaseDevourStrengthGain = 3;

    public const string DevourSnapTrigger = "DevourSnap";
    public const string SlamTrigger = "Slam";
    public const string FlurryTrigger = "Flurry";
    public const string HungryTrigger = "Hungry";

    public const float PageBiteContact = 0.52f;
    public const float SpineSlamContact = 0.56f;
    public static readonly float[] PaperFlurryContacts = [0.42f, 0.78f, 1.14f];
    public const float GreedyIndexRelease = 0.68f;
    public const float DevourSnapContact = 0.36f;

    private const float PageBiteDuration = 1.30f;
    private const float SpineSlamDuration = 1.45f;
    private const float PaperFlurryDuration = 1.65f;
    private const float GreedyIndexDuration = 1.50f;
    private const float DevourSnapDuration = 1.30f;

    private const int GreedyIndexFrail = 2;

    private const string DoubleBiteSfx = "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_bite_double";

    // CardModel.TransformIntoAfterPlay exists on v114.0+ with a protected setter (absent on v111.1).
    private static readonly MethodInfo? TransformIntoAfterPlayGetter =
        AccessTools.PropertyGetter(typeof(CardModel), "TransformIntoAfterPlay");

    private static readonly MethodInfo? TransformIntoAfterPlaySetter =
        AccessTools.PropertySetter(typeof(CardModel), "TransformIntoAfterPlay");

    internal static CardModel? GetPendingTransformAfterPlay(CardModel card)
        => TransformIntoAfterPlayGetter?.Invoke(card, null) as CardModel;

    internal static bool HasPendingTransformAfterPlay(CardModel card)
        => GetPendingTransformAfterPlay(card) != null;

    internal static void ClearTransformIntoAfterPlay(CardModel card)
    {
        if (!card.IsMutable)
            return;

        CardModel? pending = GetPendingTransformAfterPlay(card);
        if (pending == null)
            return;

        TransformIntoAfterPlaySetter?.Invoke(card, [null]);
        if (pending.Pile == null && !pending.HasBeenRemovedFromState)
        {
            pending.RemoveFromState();
        }
    }

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_bite";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_buff";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/scroll_of_biting/scroll_of_biting_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;

    private decimal _devourStrengthAccum;
    private int _devourStrengthGranted;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _devourStrengthAccum = 0m;
        _devourStrengthGranted = 0;
    }

    public static int DevourStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 4, BaseDevourStrengthGain);

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 302, 280);

    public override int MaxInitialHp => MinInitialHp;

    private int PageBiteDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 30, 26);

    private int SpineSlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 23, 20);

    private int SpineSlamBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 24, 20);

    private int PaperFlurryDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 10, 9);

    private int GreedyIndexStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 5, 4);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsGreedyTomePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsGreedyCountPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState(DevourSnapTrigger, new AnimState("devour_snap") { NextState = idle });
        animator.AddAnyState(SlamTrigger, new AnimState("slam") { NextState = idle });
        animator.AddAnyState(FlurryTrigger, new AnimState("flurry") { NextState = idle });
        animator.AddAnyState(HungryTrigger, new AnimState("hungry_loop", isLooping: true));
    }

    public override async Task BeforeCombatStart()
    {
        if (!Creature.IsAlive)
            return;

        await EnsureInnatePowersAsync();
    }

    public async Task EnsureInnatePowersAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        var choiceContext = new ThrowingPlayerChoiceContext();
        if (!Creature.HasPower<ThingsGreedyTomePower>())
        {
            await PowerCmd.Apply<ThingsGreedyTomePower>(choiceContext, Creature, 1m, Creature, null);
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && !player.Creature.HasPower<ThingsGreedyCountPower>())
                {
                    await PowerCmd.Apply<ThingsGreedyCountPower>(choiceContext, player.Creature, 1m, Creature, null);
                }
            }
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (creature != Creature || wasRemovalPrevented)
            return;

        if (CombatState is not { } combatState)
            return;

        bool anyLivingTome = combatState.Enemies.Any(e => e.IsAlive && e != Creature && e.Monster is ThingsGreedyTome);
        if (anyLivingTome)
            return;

        foreach (Player player in combatState.Players)
        {
            if (player.Creature.GetPower<ThingsGreedyCountPower>() is { } counter)
            {
                await PowerCmd.Remove(counter);
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var pageBiteMove = new MoveState("PAGE_BITE_MOVE", PageBiteMove,
            new SingleAttackIntent(PageBiteDamage));

        var spineSlamMove = new MoveState("SPINE_SLAM_MOVE", SpineSlamMove,
            new SingleAttackIntent(SpineSlamDamage), new DefendIntent());

        var paperFlurryMove = new MoveState("PAPER_FLURRY_MOVE", PaperFlurryMove,
            new MultiAttackIntent(PaperFlurryDamage, PaperFlurryContacts.Length));

        var greedyIndexMove = new MoveState("GREEDY_INDEX_MOVE", GreedyIndexMove,
            new BuffIntent(), new DebuffIntent());

        pageBiteMove.FollowUpState = spineSlamMove;
        spineSlamMove.FollowUpState = paperFlurryMove;
        paperFlurryMove.FollowUpState = greedyIndexMove;
        greedyIndexMove.FollowUpState = pageBiteMove;

        return new MonsterMoveStateMachine(
            [pageBiteMove, spineSlamMove, paperFlurryMove, greedyIndexMove],
            pageBiteMove);
    }

    private async Task PageBiteMove(IReadOnlyList<Creature> targets)
    {
        await StrikeAsync(
            PageBiteDamage,
            CreatureAnimator.attackTrigger,
            "attack",
            [PageBiteContact],
            PageBiteDuration,
            AttackSfx);

        await GrantRandomColorlessCardToAllPlayersAsync(targets);
    }

    private async Task SpineSlamMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(SpineSlamDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(SlamTrigger, "slam", SpineSlamContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_bite")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, SpineSlamBlock, ValueProp.Move, null);
        }

        await FinishMotion("slam", SpineSlamDuration);
        await GrantRandomColorlessCardToAllPlayersAsync(targets);
    }

    private async Task PaperFlurryMove(IReadOnlyList<Creature> targets)
    {
        int strike = 0;
        await DamageCmd.Attack(PaperFlurryDamage)
            .WithHitCount(PaperFlurryContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % PaperFlurryContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotion("flurry", PaperFlurryDuration);
                    }
                    SfxCmd.Play(DoubleBiteSfx);
                    await CreatureCmd.TriggerAnim(Creature, FlurryTrigger, 0f);
                }
                else if (beat == PaperFlurryContacts.Length - 1)
                {
                    SfxCmd.Play(AttackSfx);
                }

                float previous = beat == 0 ? 0f : PaperFlurryContacts[beat - 1];
                float fallback = beat == 0
                    ? PaperFlurryContacts[0]
                    : Math.Max(0.18f, PaperFlurryContacts[beat] - previous);
                await WaitForPose("flurry", PaperFlurryContacts[beat], fallback);
            })
            .WithHitFx("vfx/vfx_bite")
            .Execute(null);

        await FinishMotion("flurry", PaperFlurryDuration);
        await GrantRandomColorlessCardToAllPlayersAsync(targets);
    }

    private async Task GreedyIndexMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", GreedyIndexRelease);

        var choiceContext = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, GreedyIndexStrength, Creature, null);
        await PowerCmd.Apply<FrailPower>(choiceContext, targets.Where(static c => c.IsAlive && c.IsPlayer), GreedyIndexFrail, Creature, null);

        await FinishMotion("cast", GreedyIndexDuration);
    }

    internal async Task EnterHungryLoopIfIdleAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            using (TrackEntryScope(sprite.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? current))
            {
                if (current != null && current.GetAnimationName() != "idle_loop")
                    return;
            }
        }

        await CreatureCmd.TriggerAnim(Creature, HungryTrigger, 0f);
    }

    internal async Task DevourCardAsync(
        PlayerChoiceContext choiceContext,
        CardModel card,
        Vector2 cardOrigin,
        bool shouldRemoveCard)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        SfxCmd.Play(AttackSfx);
        await CreatureCmd.TriggerAnim(Creature, DevourSnapTrigger, 0f);
        NGreedyTomeDevourVfx.Play(card, Creature, cardOrigin);
        await WaitForPose("devour_snap", DevourSnapContact, DevourSnapContact);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (shouldRemoveCard && card.Pile is { IsCombatPile: true } && !card.HasBeenRemovedFromState)
        {
            ClearTransformIntoAfterPlay(card);
            RemoveTableCardVisualWithoutExhaustVfx(card, out NCard? deferredQueueCard);
            await CardPileCmd.RemoveFromCombat(card, skipVisuals: true);
            if (deferredQueueCard != null && GodotObject.IsInstanceValid(deferredQueueCard))
            {
                NCombatRoom.Instance?.Ui.PlayQueue?.RemoveCardFromQueueForCancellation(deferredQueueCard);
            }
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Creature.GetPower<ThingsGreedyTomePower>()?.ShowDevour();
        int strengthDelta = ConsumeDevourStrengthDelta();
        if (strengthDelta > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Creature, strengthDelta, Creature, null);
        }
        await FinishMotion("devour_snap", DevourSnapDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && AnyLivingPlayerHungry())
        {
            await EnterHungryLoopIfIdleAsync();
        }
    }

    private int ConsumeDevourStrengthDelta()
    {
        int partySize = CombatState == null
            ? 1
            : Math.Max(1, CombatState.Players.Count(static p => p.Creature.IsAlive));
        if (partySize <= 1)
        {
            int soloGain = DevourStrengthGain;
            _devourStrengthAccum += soloGain;
            _devourStrengthGranted += soloGain;
            return soloGain;
        }

        // Incrementally accumulate prorated devour Strength at each devour's living party size
        // so 1 full cycle of per-player devours (partySize cards) grants exactly 1x solo
        // DevourStrengthGain (+3/+4), immune to simultaneous bursts, staggered devours, and
        // retroactive Strength spikes when a teammate dies in 2P-4P or 5P+.
        _devourStrengthAccum += (decimal)DevourStrengthGain / partySize;
        int targetCumulative = (int)Math.Ceiling(Math.Round(_devourStrengthAccum, 12));
        int delta = Math.Max(0, targetCumulative - _devourStrengthGranted);
        _devourStrengthGranted += delta;
        return delta;
    }

    private static void RemoveTableCardVisualWithoutExhaustVfx(CardModel card, out NCard? deferredQueueCard)
    {
        deferredQueueCard = null;
        if (card.Pile is { Type: PileType.Play } && card.Type == CardType.Power)
            return;

        NCard? tableCard = NCard.FindOnTable(card);
        if (tableCard == null || !GodotObject.IsInstanceValid(tableCard))
            return;

        NCombatUi? ui = NCombatRoom.Instance?.Ui;
        NCardPlayQueue? playQueue = ui?.PlayQueue;
        bool isInPlayQueue = playQueue != null && GodotObject.IsInstanceValid(playQueue) && playQueue.IsAncestorOf(tableCard);
        if (isInPlayQueue)
        {
            // Defer queue removal until card.Pile is cleared by RemoveFromCombat so
            // RemoveCardFromQueueForCancellation never returns a Hand-pile card to Hand.
            deferredQueueCard = tableCard;
            return;
        }

        NPlayerHand? hand = ui?.Hand;
        if (hand != null && GodotObject.IsInstanceValid(hand) && hand.IsAncestorOf(tableCard))
        {
            hand.Remove(card);
        }

        if (GodotObject.IsInstanceValid(tableCard))
        {
            tableCard.GetParent()?.RemoveChildSafely(tableCard);
            tableCard.QueueFreeSafely();
        }
    }

    private bool AnyLivingPlayerHungry()
    {
        if (CombatState is not { } combatState)
            return false;

        return combatState.Players.Any(static p =>
            p.Creature.IsAlive &&
            p.Creature.GetPower<ThingsGreedyCountPower>() is { IsHungryWarning: true });
    }

    private async Task GrantRandomColorlessCardToAllPlayersAsync(IReadOnlyList<Creature> targets)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var seenNetIds = new HashSet<ulong>();
        var livingPlayers = new List<Player>();

        foreach (Creature target in targets)
        {
            if (target.IsAlive && target.Player is { } player && seenNetIds.Add(player.NetId))
                livingPlayers.Add(player);
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                    livingPlayers.Add(player);
            }
        }

        foreach (Player player in livingPlayers)
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;
            if (!player.Creature.IsAlive || player.PlayerCombatState == null)
                continue;

            IEnumerable<CardModel> unlocked = ModelDb.CardPool<ColorlessCardPool>()
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint);
            CardModel? generated = CardFactory.GetDistinctForCombat(
                player, unlocked, 1, player.RunState.Rng.CombatCardGeneration).FirstOrDefault();
            if (generated != null)
            {
                await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, null);
            }
        }
    }

    private async Task StrikeAsync(
        int damage,
        string trigger,
        string animation,
        float[] contacts,
        float duration,
        string attackerSfx)
    {
        int strike = 0;
        await DamageCmd.Attack(damage)
            .WithHitCount(contacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % contacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotion(animation, duration);
                    }
                    await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
                }

                float previous = beat == 0 ? 0f : contacts[beat - 1];
                float fallback = beat == 0
                    ? contacts[0]
                    : Math.Max(0.18f, contacts[beat] - previous);
                await WaitForPose(animation, contacts[beat], fallback);
            })
            .WithAttackerFx(null, attackerSfx)
            .WithHitFx("vfx/vfx_bite")
            .Execute(null);

        await FinishMotion(animation, duration);
    }

    private Task WaitForPose(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    private async Task BeginMotion(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForPose(animation, contact, contact);
    }

    private async Task FinishMotion(string animation, float fallbackEnd)
    {
        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        float end = fallbackEnd;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            using (TrackEntryScope(sprite.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track == null || track.GetAnimationName() != animation)
                    return;
                end = track.GetAnimationEnd();
            }
        }

        await WaitForPose(animation, end, 0f);
    }
}
