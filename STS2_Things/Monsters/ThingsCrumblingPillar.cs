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
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Hooks;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 残破拱柱 (Crumbling Marble Pillar) — Frontline classical marble column guarding <see cref="ThingsCorridorMason"/>.
/// - While standing upright: protects Corridor Mason with 50% Attack damage reduction via <see cref="ThingsCrumblingPillarPower"/>.
/// - When defeated by the player: cracks along its bronze-clamped fault line into a teetering state (<c>teeter_loop</c>),
///   drops cover immediately, becomes untargetable at 0 HP, and telegraphs a massive 22-damage (A9+: 26) topple
///   (<c>COLLAPSE_CRUSH_MOVE</c>) crashing leftward onto the player on the next enemy turn!
/// - After crashing down, clears itself cleanly from combat so the Mason can hoist a replacement column.
/// </summary>
public sealed class ThingsCrumblingPillar : ThingsSpineMonster
{
    public const string StandGuardMoveId = "STAND_GUARD_MOVE";
    public const string CollapseCrushMoveId = "COLLAPSE_CRUSH_MOVE";

    public const string FractureTrigger = "Fracture";
    public const string CollapseTrigger = "Collapse";

    public const int BaseCollapseDamage = 22;
    public const float FractureDuration = 0.78f;
    public const float CollapseContact = 0.58f;
    public const float CollapseDuration = 1.35f;

    private const string FractureSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_stun";
    private const string CollapseCreakSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_attack";
    private const string CollapseCrashSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_die";

    private int? _customInitialHp;
    private bool _hadMasonPartner;
    private bool _isTeetering;
    private bool _hasCollapsed;
    private bool _allMasonsDefeated;
    private MoveState? _collapseState;

    public bool IsTeetering => _isTeetering;

    public bool HasCollapsed => _hasCollapsed;

    public bool HadMasonPartner => _hadMasonPartner;

    public bool ShouldTeeterOnDeath =>
        !_hasCollapsed && !_allMasonsDefeated && (HasLivingMason() || !_hadMasonPartner);

    public override int MinInitialHp => _customInitialHp ?? AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 64, 58);

    public override int MaxInitialHp => MinInitialHp;

    public int CollapseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, BaseCollapseDamage);

    public override float HpBarSizeReduction => 42f;

    public override bool CanChangeScale => false;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;

    protected override string AttackSfx => CollapseCreakSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_attack";

    public override string DeathSfx => ShouldTeeterOnDeath ? FractureSfx : CollapseCrashSfx;

    public override bool ShouldFadeAfterDeath => false;

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsCrumblingPillarPower>().ResolvedBigIconPath,
        ModelDb.Power<MinionPower>().ResolvedBigIconPath,
    ]);

    public void ConfigureInitialHp(int hp, bool hasMasonPartner = true)
    {
        AssertMutable();
        _customInitialHp = Math.Max(1, hp);
        _hadMasonPartner = hasMasonPartner;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _customInitialHp = null;
        _hadMasonPartner = false;
        _isTeetering = false;
        _hasCollapsed = false;
        _allMasonsDefeated = false;
        _collapseState = null;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var hurt = new AnimState("hurt") { NextState = idle };
        var summon = new AnimState("summon") { NextState = idle };
        var cast = new AnimState("cast") { NextState = idle };
        var powerUp = new AnimState("power_up") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };

        var teeter = new AnimState("teeter_loop", isLooping: true);
        var fracture = new AnimState("fracture") { NextState = teeter };
        var collapse = new AnimState("collapse");
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(FractureTrigger, fracture);
        animator.AddAnyState(CollapseTrigger, collapse);
        animator.AddAnyState(CreatureAnimator.attackTrigger, collapse);

        // Conditional death transition: fractures into teeter_loop when a Mason lives (or standalone);
        // crumbles cleanly straight down when the Mason has already been defeated!
        animator.AddAnyState(CreatureAnimator.deathTrigger, fracture, () => ShouldTeeterOnDeath);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die, () => !ShouldTeeterOnDeath);
        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        if (id is "fracture" or "teeter_loop" or "collapse")
            _allMasonsDefeated = false;
        else if (id == "die")
            _allMasonsDefeated = true;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsurePowersAppliedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsurePowersAppliedAsync();
    }

    private async Task EnsurePowersAppliedAsync()
    {
        if (Creature == null || !Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        bool hasMason = HasLivingMason();
        if (hasMason)
            _hadMasonPartner = true;

        // Apply MinionPower when paired with Corridor Mason so defeating the Mason ends combat cleanly in Victory!
        if (_hadMasonPartner && !Creature.HasPower<MinionPower>())
        {
            await PowerCmd.Apply<MinionPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        }

        if (!Creature.HasPower<ThingsCrumblingPillarPower>())
        {
            await PowerCmd.Apply<ThingsCrumblingPillarPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        }

        if (_hadMasonPartner && Creature.GetPower<ThingsCrumblingPillarPower>() is { } pillarPower)
        {
            pillarPower.RecordMasonPartnerPresence();
        }
    }

    internal async Task EnterTeeteringStateAsync(ThingsCrumblingPillarPower pillarPower)
    {
        AssertMutable();
        _isTeetering = true;

        // Strip temporary buffs/debuffs (Strength/Weak/Vulnerable/Block) while retaining Minion + Precarious Pillar
        // so the telegraphed collapse damage reads clean and exact (22 at A0 / 26 at A9+)!
        if (Creature.Block > 0)
        {
            if (Creature.IsAlive)
                await Sts2VersionSeam.LoseBlock(new ThrowingPlayerChoiceContext(), Creature, Creature.Block, Creature);
            if (Creature.Block > 0)
                Creature.LoseBlockInternal(Creature.Block);
        }

        // Leave ImpaledPower for its own AfterDeath listener (live Fool applier) or RemoveAllPowersAfterDeath
        // (dead Fool applier) so PowerRemoved never fires twice. When the applier is already dead in multiplayer,
        // release the arrow slot silently here so the arrow VFX does not remain stranded on the fractured pillar.
        Sts2VersionSeam.ReleaseDeadApplierImpaledArrows(Creature);

        foreach (TemporaryStrengthPower temporary in Creature.Powers
                     .OfType<TemporaryStrengthPower>()
                     .ToList())
        {
            temporary.SetAmount(0, silent: true);
            if (Creature.Powers.Contains(temporary))
                await PowerCmd.Remove(temporary);
        }

        var toRemove = Creature.Powers
            .Where(p => p != pillarPower
                && p is not MinionPower
                && !Sts2VersionSeam.IsImpaledPower(p))
            .ToList();
        foreach (PowerModel power in toRemove)
        {
            if (!Creature.Powers.Contains(power))
                continue;
            if (power is DoomPower)
                power.SetAmount(0, silent: true);
            await PowerCmd.Remove(power);
        }

        if (_collapseState != null)
        {
            SetMoveImmediate(_collapseState, forceTransition: true);
            NCreature? node = GetCreatureNode(Creature);
            if (node != null && CombatState != null && CombatState.IsLiveCombat())
                await node.RefreshIntents();
        }
    }

    internal void OnAllMasonsDefeated()
    {
        AssertMutable();
        _allMasonsDefeated = true;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var standGuardMove = new MoveState(
            StandGuardMoveId,
            StandGuardMove,
            new HiddenIntent());

        var collapseCrushMove = new MoveState(
            CollapseCrushMoveId,
            CollapseCrushMove,
            new SingleAttackIntent(CollapseDamage));

        standGuardMove.FollowUpState = standGuardMove;
        collapseCrushMove.FollowUpState = collapseCrushMove;
        _collapseState = collapseCrushMove;

        return new MonsterMoveStateMachine(
            [standGuardMove, collapseCrushMove],
            standGuardMove);
    }

    private Task StandGuardMove(IReadOnlyList<Creature> _)
    {
        // Silent monumental guard while upright — keeps Mason turns crisp and makes the sudden red "22" intent pop!
        return Task.CompletedTask;
    }

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        // A fractured pillar sits at 0 HP while teetering, which falsely triggers UndyingSigil's
        // `dealer.CurrentHp <= dealer.GetPowerAmount<DoomPower>()` (0 <= 0) even with 0 Doom.
        // Neutralize that false-positive reduction so the Collapse intent matches actual fall damage.
        if (_isTeetering &&
            dealer == Creature &&
            Creature.IsDead &&
            Creature.GetPowerAmount<DoomPower>() == 0 &&
            props.IsPoweredAttack() &&
            target?.Player is { } targetPlayer)
        {
            decimal undoFactor = 1m;
            foreach (UndyingSigil sigil in targetPlayer.Relics.OfType<UndyingSigil>())
            {
                decimal decrease = sigil.DynamicVars["DamageDecrease"].BaseValue;
                if (decrease > 0m)
                    undoFactor /= decrease;
            }
            return undoFactor;
        }

        return 1m;
    }

    private async Task CollapseCrushMove(IReadOnlyList<Creature> targets)
    {
        if (_hasCollapsed)
            return;

        IReadOnlyList<Creature> livingTargets = targets.Where(t => t.IsAlive).ToList();

        // 1. Trigger dramatic leftward topple animation + stone creak SFX
        SfxCmd.Play(CollapseCreakSfx);
        NCreature? liveNode = NCombatRoom.Instance?.GetCreatureNode(Creature);
        if (liveNode != null && GodotObject.IsInstanceValid(liveNode))
        {
            await CreatureCmd.TriggerAnim(Creature, CollapseTrigger, 0f);
        }
        else
        {
            NCreature? dyingNode = GetCreatureNode(Creature)
                ?? NCombatRoom.Instance?.RemovingCreatureNodes.FirstOrDefault(
                    c => c != null && GodotObject.IsInstanceValid(c) && c.Entity == Creature);
            if (dyingNode != null && GodotObject.IsInstanceValid(dyingNode) && !dyingNode.IsQueuedForDeletion() && dyingNode.IsInsideTree())
                dyingNode.SetAnimationTrigger(CollapseTrigger);
        }
        await WaitForCombatBeatAsync(CollapseContact);

        // 2. Impact frame: marble rubble & dust plume VFX + thunderous crash SFX + camera shake + 22 blockable damage!
        //    CRITICAL: Passing dealer: null avoids CreatureCmd.Damage's `dealer.IsDead` early return (Pillar is 0 HP),
        //    while applying the snapshotted combat stat multiplier keeps actual fall damage identical to SingleAttackIntent
        //    and ValueProp.Move still runs target-side Hook.ModifyDamage (Block, Vulnerable, Intangible, Buffer).
        SfxCmd.Play(CollapseCrashSfx);
        NMarbleCollapseVfx.PlayOnTargets(Creature, livingTargets);

        if (livingTargets.Count > 0 && !CombatManager.Instance.IsOverOrEnding)
        {
            decimal scaledCollapseDamage = CollapseDamage * MonsterStatScalingHooks.GetCombatStatMultiplier(CombatState);
            await CreatureCmd.Damage(
                new ThrowingPlayerChoiceContext(),
                livingTargets,
                scaledCollapseDamage,
                ValueProp.Move,
                dealer: null,
                cardSource: null,
                cardPlay: null);
        }

        await WaitForCombatBeatAsync(CollapseDuration - CollapseContact);

        await Sts2VersionSeam.DislodgeAndCleanupImpaledArrowsAsync(Creature, removeStragglerPowers: true);

        ICombatState? combatState = CombatState;

        // 3. Mark collapsed, strip remaining powers, remove visual node, and unconditionally detach Creature from
        //    both CombatManager and CombatState (do not rely on MonsterModel.PerformMove's `if (Creature.IsDead)`
        //    cleanup in case an external mod healed/revived the teetering pillar above 0 HP), freeing the "pillar" slot!
        _hasCollapsed = true;
        _isTeetering = false;
        Creature.GetPower<ThingsCrumblingPillarPower>()?.MarkCollapsed();

        List<PowerModel> removedPowers = Creature.RemoveAllPowersInternalExcept().ToList();
        foreach (PowerModel removedPower in removedPowers)
        {
            await removedPower.AfterRemoved(Creature);
        }

        NCreature? node = GetCreatureNode(Creature);
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            node.AnimHideIntent();
            NCombatRoom.Instance?.RemoveCreatureNode(node);
            node.Visible = false;
        }
        else
        {
            NCreature? dyingNode = NCombatRoom.Instance?.RemovingCreatureNodes.FirstOrDefault(
                c => c != null && GodotObject.IsInstanceValid(c) && c.Entity == Creature);
            if (dyingNode != null)
            {
                dyingNode.AnimHideIntent();
                dyingNode.Visible = false;
            }
        }

        if (combatState != null && combatState.ContainsCreature(Creature))
        {
            CombatManager.Instance.RemoveCreature(Creature);
            if (combatState.ContainsCreature(Creature))
            {
                combatState.RemoveCreature(Creature);
            }
        }
    }

    private bool HasLivingMason()
    {
        var self = TryGetCreature();
        return self?.CombatState?.Enemies.Any(e => e.IsAlive && e != self && e.Monster is ThingsCorridorMason) == true;
    }
}
