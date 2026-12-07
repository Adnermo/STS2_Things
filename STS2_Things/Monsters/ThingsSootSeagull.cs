using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// 煤烟海鸥 (Soot Seagull) — Act 3 "Journey" Vintage Coastal Train regular encounter monster.
/// Hovering coastal train pest with innate <see cref="ThingsBeakSnatchPower"/> (衔牌窃贼):
/// - Turn 1 (<c>SNATCH_SWOOP_MOVE</c>): deals 7/9 damage and snatches 1 Hand card per target player
///   (immediately if they hold Retained cards, or deferred live at <c>AfterPlayerTurnStartLate</c> right
///   after they draw their Hand), clamping the live <see cref="NCard"/> right inside its beak
///   (<c>beak_card</c> -> <c>%StolenCardPos</c>).
/// - Knock-loose counterplay: hitting the Seagull with <c>max(2, livingPlayers)</c> Attack hits
///   (or killing it) forces it to squawk and drop every held card cleanly back into its owner's Hand.
/// - Smart move flow (<see cref="ConditionalBranchState"/>):
///   * Turn 1: <c>SNATCH_SWOOP_MOVE</c> -> Turn 2: <c>SOOT_GALE_MOVE</c> (5/7 dmg + 1 vanilla <see cref="Soot"/>
///     to Discard + 3/4 Block to all alive allies).
///   * After <c>SOOT_GALE_MOVE</c> or <c>BEAK_PECK_MOVE</c> (8/10 dmg): if any living player is not
///     currently having a card held in beak, loops back to <c>SNATCH_SWOOP_MOVE</c>; otherwise alternates
///     <c>SOOT_GALE_MOVE</c> <-> <c>BEAK_PECK_MOVE</c>.
/// </summary>
public sealed class ThingsSootSeagull : ThingsSpineMonster
{
    public const string SnatchSwoopMoveId = "SNATCH_SWOOP_MOVE";
    public const string SootGaleMoveId = "SOOT_GALE_MOVE";
    public const string BeakPeckMoveId = "BEAK_PECK_MOVE";

    public const string SwoopDiveTrigger = "SwoopDive";
    public const string FlyBackTrigger = "FlyBack";
    public const string SnatchTrigger = "Snatch";
    public const string SnatchHoldTrigger = "SnatchHold";
    public const string DropTrigger = "Drop";

    public const int BaseSnatchSwoopDamage = 7;
    public const int AscensionSnatchSwoopDamage = 9;

    public const int BaseSootGaleDamage = 5;
    public const int AscensionSootGaleDamage = 7;
    public const int SootGaleStatusCount = 1;
    public const int BaseSootGaleAllyBlock = 3;
    public const int AscensionSootGaleAllyBlock = 4;

    public const int BaseBeakPeckDamage = 8;
    public const int AscensionBeakPeckDamage = 10;

    internal const string SnatchSfx = "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_steal";
    internal const string DropSfx = "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_hurt_hover";
    private const string PeckSfx = "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_attack";
    private const string GaleSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_dash";

    private bool _isHoldingCard;

    public bool IsHoldingCard
    {
        get => _isHoldingCard;
        set
        {
            AssertMutable();
            _isHoldingCard = value;
        }
    }

    public bool HasHeldCardForAllAlivePlayers =>
        TryGetCreature()?.GetPower<ThingsBeakSnatchPower>()?.HasHeldCardForAllAlivePlayers(TryGetCombatState()) ?? false;

    protected override string AssetSlug => "soot_seagull";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 62, 56);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 68, 62);

    public int SnatchSwoopDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionSnatchSwoopDamage, BaseSnatchSwoopDamage);

    public int SootGaleDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionSootGaleDamage, BaseSootGaleDamage);

    public int SootGaleAllyBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionSootGaleAllyBlock, BaseSootGaleAllyBlock);

    public int BeakPeckDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBeakPeckDamage, BaseBeakPeckDamage);

    public override float HpBarSizeReduction => 40f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Fur;

    protected override string AttackSfx => PeckSfx;

    protected override string CastSfx => GaleSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_hurt_hover";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsBeakSnatchPower>().ResolvedBigIconPath,
        ModelDb.Card<Soot>().PortraitPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isHoldingCard = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsBeakSnatchPower>())
        {
            await PowerCmd.Apply<ThingsBeakSnatchPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    public override void BeforeRemovedFromRoom()
    {
        base.BeforeRemovedFromRoom();
        ClearHeldCardVisual();
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var normalIdle = new AnimState("idle_loop", isLooping: true);
        var holdingIdle = new AnimState("holding_idle_loop", isLooping: true);

        var swoopDive = new AnimState("swoop_dive") { NextState = holdingIdle };
        var flyBack = new AnimState("fly_back") { NextState = holdingIdle };
        flyBack.AddNextState(holdingIdle, () => IsHoldingCard);
        flyBack.AddNextState(normalIdle, () => !IsHoldingCard);
        var snatchNormal = new AnimState("snatch") { NextState = normalIdle };
        var snatchHold = new AnimState("snatch") { NextState = holdingIdle };
        var drop = new AnimState("drop") { NextState = normalIdle };

        var attackNormal = new AnimState("attack") { NextState = normalIdle };
        var attackHolding = new AnimState("attack") { NextState = holdingIdle };
        var castNormal = new AnimState("cast") { NextState = normalIdle };
        var castHolding = new AnimState("cast") { NextState = holdingIdle };
        var powerUpNormal = new AnimState("power_up") { NextState = normalIdle };
        var powerUpHolding = new AnimState("power_up") { NextState = holdingIdle };
        var hurtNormal = new AnimState("hurt") { NextState = normalIdle };
        var hurtHolding = new AnimState("hurt") { NextState = holdingIdle };
        var summon = new AnimState("summon") { NextState = normalIdle };
        var revive = new AnimState("revive") { NextState = normalIdle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(normalIdle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, holdingIdle, () => IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.idleTrigger, normalIdle, () => !IsHoldingCard);
        animator.AddAnyState(SwoopDiveTrigger, swoopDive);
        animator.AddAnyState(FlyBackTrigger, flyBack);
        animator.AddAnyState(SnatchTrigger, snatchNormal);
        animator.AddAnyState(SnatchHoldTrigger, snatchHold);
        animator.AddAnyState(DropTrigger, drop);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackHolding, () => IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackNormal, () => !IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.castTrigger, castHolding, () => IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.castTrigger, castNormal, () => !IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpHolding, () => IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpNormal, () => !IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtHolding, () => IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtNormal, () => !IsHoldingCard);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        return animator;
    }

    /// <summary>
    /// Executes the live cross-carriage swoop flight (<c>swoop_dive</c> -> <c>snatch</c> right in front
    /// of <paramref name="targetPlayer"/> -> 180-degree bank-turn -> <c>fly_back</c> with un-mirrored
    /// clamped <see cref="NCard"/> -> settle back on perch), invoking <paramref name="onChompAsync"/>
    /// at the exact chomp moment (<see cref="SeagullSnatchFlightChoreography.ChompGlobalTime"/> = 0.62s).
    /// Immediately executes <paramref name="onChompAsync"/> without visual blocking in headless/test runs.
    /// </summary>
    public async Task ExecuteSnatchFlightAsync(Player? targetPlayer, Func<Task> onChompAsync)
    {
        if (TestMode.IsOn || NonInteractiveMode.IsActive ||
            string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase) ||
            Creature == null || Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
        {
            await onChompAsync();
            return;
        }

        NCombatRoom? combatRoom = NCombatRoom.Instance;
        if (combatRoom == null || !GodotObject.IsInstanceValid(combatRoom))
        {
            await onChompAsync();
            return;
        }

        NCreature? seagullNode = combatRoom.GetCreatureNode(Creature);
        Node2D? spriteNode = seagullNode?.Visuals?.Body
            ?? seagullNode?.Visuals?.GetNodeOrNull<Node2D>("Visuals");
        SceneTree? tree = seagullNode?.GetTree();
        if (seagullNode == null || !GodotObject.IsInstanceValid(seagullNode) || !seagullNode.IsInsideTree() ||
            spriteNode == null || !GodotObject.IsInstanceValid(spriteNode) ||
            tree == null)
        {
            await onChompAsync();
            return;
        }

        Creature? targetCreature = targetPlayer?.Creature
            ?? CombatState?.Players.FirstOrDefault(p => p.Creature.IsAlive)?.Creature;
        NCreature? targetPlayerNode = targetCreature != null
            ? combatRoom.GetCreatureNode(targetCreature)
            : null;
        Vector2 targetLocalOffset = SeagullSnatchFlightChoreography.ComputeTargetLocalOffset(
            seagullNode,
            targetPlayerNode);

        Marker2D? stolenCardMarker = ResolveStolenCardMarker();
        Vector2 baseSpritePos = spriteNode.Position;
        Vector2 baseSpriteScale = spriteNode.Scale;
        int baseZIndex = spriteNode.ZIndex;
        Vector2 baseCardScale = stolenCardMarker != null && GodotObject.IsInstanceValid(stolenCardMarker)
            ? stolenCardMarker.Scale
            : new Vector2(0.88f, 0.88f);
        float baseCardRot = stolenCardMarker != null && GodotObject.IsInstanceValid(stolenCardMarker)
            ? stolenCardMarker.Rotation
            : -0.1f;

        bool chompExecuted = false;
        bool snatchTriggered = false;
        bool flyBackTriggered = false;

        try
        {
            SfxCmd.Play(GaleSfx);
            await CreatureCmd.TriggerAnim(Creature, SwoopDiveTrigger, 0.0f);

            SeagullSnatchFlightChoreography.ApplyFlightSample(
                spriteNode,
                stolenCardMarker,
                baseSpritePos,
                baseSpriteScale,
                baseZIndex,
                baseCardScale,
                baseCardRot,
                SeagullSnatchFlightChoreography.Evaluate(0f, targetLocalOffset));

            float elapsed = 0f;
            int safetyFrames = 0;

            while (elapsed < SeagullSnatchFlightChoreography.TotalDuration && safetyFrames++ < 300)
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding ||
                    !GodotObject.IsInstanceValid(seagullNode) || !seagullNode.IsInsideTree() ||
                    !GodotObject.IsInstanceValid(spriteNode))
                {
                    break;
                }

                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding ||
                    !GodotObject.IsInstanceValid(seagullNode) || !seagullNode.IsInsideTree() ||
                    !GodotObject.IsInstanceValid(spriteNode))
                {
                    break;
                }

                double rawDt = seagullNode.GetProcessDeltaTime();
                float dt = rawDt > 0.0001 ? MathF.Min((float)rawDt, 0.05f) : (1f / 60f);
                elapsed = MathF.Min(SeagullSnatchFlightChoreography.TotalDuration, elapsed + dt);

                if (!snatchTriggered && elapsed >= SeagullSnatchFlightChoreography.SwoopDuration)
                {
                    snatchTriggered = true;
                    await CreatureCmd.TriggerAnim(Creature, SnatchHoldTrigger, 0.0f);
                }

                if (!chompExecuted && elapsed >= SeagullSnatchFlightChoreography.ChompGlobalTime)
                {
                    chompExecuted = true;
                    if (GodotObject.IsInstanceValid(spriteNode))
                    {
                        Marker2D? preChompMarker = stolenCardMarker != null && GodotObject.IsInstanceValid(stolenCardMarker)
                            ? stolenCardMarker
                            : null;
                        SeagullSnatchFlightChoreography.ApplyFlightSample(
                            spriteNode,
                            preChompMarker,
                            baseSpritePos,
                            baseSpriteScale,
                            baseZIndex,
                            baseCardScale,
                            baseCardRot,
                            SeagullSnatchFlightChoreography.Evaluate(elapsed, targetLocalOffset));
                    }

                    await onChompAsync();

                    if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding ||
                        !GodotObject.IsInstanceValid(seagullNode) || !seagullNode.IsInsideTree() ||
                        !GodotObject.IsInstanceValid(spriteNode))
                    {
                        break;
                    }

                    if (stolenCardMarker == null || !GodotObject.IsInstanceValid(stolenCardMarker))
                    {
                        stolenCardMarker = ResolveStolenCardMarker();
                    }
                }

                if (!flyBackTriggered && elapsed >= SeagullSnatchFlightChoreography.SnatchEndTime)
                {
                    flyBackTriggered = true;
                    await CreatureCmd.TriggerAnim(Creature, FlyBackTrigger, 0.0f);
                }

                if (GodotObject.IsInstanceValid(spriteNode))
                {
                    Marker2D? liveMarker = stolenCardMarker != null && GodotObject.IsInstanceValid(stolenCardMarker)
                        ? stolenCardMarker
                        : null;
                    SeagullSnatchFlightChoreography.ApplyFlightSample(
                        spriteNode,
                        liveMarker,
                        baseSpritePos,
                        baseSpriteScale,
                        baseZIndex,
                        baseCardScale,
                        baseCardRot,
                        SeagullSnatchFlightChoreography.Evaluate(elapsed, targetLocalOffset));
                }
            }

            if (!chompExecuted && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                chompExecuted = true;
                await onChompAsync();
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(spriteNode))
            {
                spriteNode.Position = baseSpritePos;
                spriteNode.Scale = baseSpriteScale;
                spriteNode.ZIndex = baseZIndex;
            }

            if (stolenCardMarker != null && GodotObject.IsInstanceValid(stolenCardMarker))
            {
                stolenCardMarker.Scale = baseCardScale;
                stolenCardMarker.Rotation = baseCardRot;
            }
        }
    }

    /// <summary>
    /// Mounts the live snatched <see cref="NCard"/> onto <c>%StolenCardPos</c> (bound to <c>beak_card</c>),
    /// prioritizing the local player's held card in multiplayer.
    /// </summary>
    public void RefreshHeldCardVisual(IReadOnlyList<CardModel> heldCards)
    {
        Marker2D? marker = ResolveStolenCardMarker();
        if (marker == null || !GodotObject.IsInstanceValid(marker))
            return;

        ClearMarkerChildren(marker);

        if (heldCards.Count == 0)
        {
            marker.Visible = false;
            return;
        }

        CardModel displayCard = heldCards.FirstOrDefault(c => c.Owner != null && LocalContext.IsMe(c.Owner))
            ?? heldCards[0];

        // Use PileType.Deck (matching vanilla ThievingHopper) because displayCard is detached/removed-from-state
        // and PileType.Hand triggers CanPlay / energy-cost hooks across third-party mods on a null-pile card.
        NCard? nCard = CardPreviewVisualFactory.TryAttachPreview(
            marker,
            displayCard,
            PileType.Deck,
            CardPreviewMode.Normal);
        if (nCard != null)
        {
            nCard.Position = Vector2.Zero;
            marker.Visible = true;
        }
    }

    /// <summary>
    /// Safely returns any pooled <see cref="NCard"/> clamped in <c>%StolenCardPos</c> and hides the marker.
    /// </summary>
    public void ClearHeldCardVisual()
    {
        Marker2D? marker = ResolveStolenCardMarker();
        if (marker == null || !GodotObject.IsInstanceValid(marker))
            return;

        ClearMarkerChildren(marker);
        marker.Visible = false;
    }

    private Marker2D? ResolveStolenCardMarker()
    {
        if (Creature == null)
            return null;

        NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(Creature);
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return null;

        return creatureNode.GetSpecialNode<Marker2D>("%StolenCardPos")
            ?? creatureNode.Visuals?.GetNodeOrNull<Marker2D>("Visuals/BeakCardBoneNode/StolenCardPos");
    }

    private static void ClearMarkerChildren(Marker2D marker)
    {
        foreach (Node child in marker.GetChildren().ToArray())
        {
            CardPreviewVisualFactory.ReturnPreviewSafely(child);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var snatchSwoop = new MoveState(
            SnatchSwoopMoveId,
            SnatchSwoopMove,
            new SingleAttackIntent(SnatchSwoopDamage),
            new CardDebuffIntent());

        var sootGale = new MoveState(
            SootGaleMoveId,
            SootGaleMove,
            new SingleAttackIntent(SootGaleDamage),
            new StatusIntent(SootGaleStatusCount),
            new DefendIntent());

        var beakPeck = new MoveState(
            BeakPeckMoveId,
            BeakPeckMove,
            new SingleAttackIntent(BeakPeckDamage));

        var postSootGaleBranch = new ConditionalBranchState("POST_SOOT_GALE_BRANCH");
        postSootGaleBranch.AddState(snatchSwoop, () => !HasHeldCardForAllAlivePlayers);
        postSootGaleBranch.AddState(beakPeck, () => HasHeldCardForAllAlivePlayers);

        var postBeakPeckBranch = new ConditionalBranchState("POST_BEAK_PECK_BRANCH");
        postBeakPeckBranch.AddState(snatchSwoop, () => !HasHeldCardForAllAlivePlayers);
        postBeakPeckBranch.AddState(sootGale, () => HasHeldCardForAllAlivePlayers);

        // Turn 1 Snatch Swoop -> Turn 2 Soot Gale (never rolls Snatch Swoop back-to-back);
        // afterwards, re-snatches whenever any living player is not held, else alternates Soot Gale <-> Beak Peck.
        snatchSwoop.FollowUpState = sootGale;
        sootGale.FollowUpState = postSootGaleBranch;
        beakPeck.FollowUpState = postBeakPeckBranch;

        return new MonsterMoveStateMachine(
            [snatchSwoop, sootGale, beakPeck, postSootGaleBranch, postBeakPeckBranch],
            snatchSwoop);
    }

    private List<Player> GetLivingTargetPlayers(IReadOnlyList<Creature> targets)
    {
        List<Player> resolved = targets
            .Where(t => t.IsAlive)
            .Select(t => t.Player ?? t.PetOwner)
            .OfType<Player>()
            .Where(p => p.Creature.IsAlive)
            .Distinct()
            .ToList();
        if (resolved.Count > 0)
            return resolved;

        return CombatState?.Players.Where(p => p.Creature.IsAlive).ToList() ?? [];
    }

    private async Task SnatchSwoopMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        ThingsBeakSnatchPower? beakPower = Creature.GetPower<ThingsBeakSnatchPower>();
        List<Player> targetPlayers = GetLivingTargetPlayers(targets);
        Player? retainedTarget = beakPower == null
            ? null
            : targetPlayers.FirstOrDefault(p =>
                !beakPower.HasHeldCardForPlayer(p) &&
                PileType.Hand.GetPile(p).Cards.Count > 0);

        if (retainedTarget != null && beakPower != null)
        {
            Player visualTarget = targetPlayers.FirstOrDefault(p =>
                LocalContext.IsMe(p) &&
                !beakPower.HasHeldCardForPlayer(p) &&
                PileType.Hand.GetPile(p).Cards.Count > 0) ?? retainedTarget;

            await ExecuteSnatchFlightAsync(visualTarget, async () =>
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    return;

                await DamageCmd.Attack(SnatchSwoopDamage)
                    .FromMonster(this)
                    .WithNoAttackerAnim()
                    .WithHitFx("vfx/vfx_attack_slash", PeckSfx)
                    .Execute(null);

                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    return;

                foreach (Player player in targetPlayers)
                {
                    if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                        break;

                    if (player.Creature.IsDead)
                        continue;

                    if (beakPower.HasHeldCardForPlayer(player))
                        continue;

                    if (PileType.Hand.GetPile(player).Cards.Count > 0)
                    {
                        await beakPower.SnatchFromPlayerHandAsync(player, playFlightAnim: false);
                    }
                    else
                    {
                        beakPower.ArmPendingSnatch(player);
                    }
                }
            });

            await WaitForCombatBeatAsync(0.20f);
            return;
        }

        await DamageCmd.Attack(SnatchSwoopDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.38f)
            .WithAttackerFx(null, SnatchSfx)
            .WithHitFx("vfx/vfx_attack_slash", PeckSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && beakPower != null)
        {
            foreach (Player player in targetPlayers)
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    break;

                if (player.Creature.IsDead)
                    continue;

                if (beakPower.HasHeldCardForPlayer(player))
                    continue;

                if (PileType.Hand.GetPile(player).Cards.Count > 0)
                {
                    await beakPower.SnatchFromPlayerHandAsync(player, playFlightAnim: true);
                }
                else
                {
                    beakPower.ArmPendingSnatch(player);
                }
            }
        }

        await WaitForCombatBeatAsync(0.24f);
    }

    private async Task SootGaleMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(SootGaleDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.castTrigger, 0.45f)
            .WithAttackerFx(null, GaleSfx)
            .WithHitFx("vfx/vfx_attack_blunt", GaleSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            foreach (Player player in GetLivingTargetPlayers(targets))
            {
                if (Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    break;

                await CardPileCmd.AddToCombatAndPreview<Soot>(
                    player.Creature,
                    PileType.Discard,
                    SootGaleStatusCount,
                    null);
            }

            if (Creature.IsAlive && CombatState != null && !CombatManager.Instance.IsOverOrEnding)
            {
                foreach (Creature ally in CombatState.Enemies.Where(e => e.IsAlive).ToList())
                {
                    if (ally.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    {
                        await CreatureCmd.GainBlock(ally, SootGaleAllyBlock, ValueProp.Move, null);
                    }
                }
            }
        }

        await WaitForCombatBeatAsync(0.22f);
    }

    private async Task BeakPeckMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(BeakPeckDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, 0.40f)
            .WithAttackerFx(null, PeckSfx)
            .WithHitFx("vfx/vfx_attack_slash", PeckSfx)
            .Execute(null);

        await WaitForCombatBeatAsync(0.20f);
    }
}
