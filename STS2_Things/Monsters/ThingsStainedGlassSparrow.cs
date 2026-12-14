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
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 彩窗残翼 (Stained-Glass Sparrow) — Act 3 "Journey" (征程) Weak Trio Encounter monster.
/// Built from leaded European cathedral stained-glass panes and blessed with <see cref="ThingsPrismRefractionPower"/>
/// (every 3 times it takes damage, the next damage it takes is reduced by 50% and reflected to a living ally; removed when alone).
/// Staggered 3-turn cycle across the trio (phases 0 / 1 / 2):
///   - Shard Peck   (碎晶啄击): Single Attack 9 (A9+: 11)
///   - Glass Flurry (彩羽连掠): Multi Attack 3x2 (A9+: 4x2)
///   - Prism Chime  (折光共鸣): +1 Strength to all living allies + 5 (A8+: 6) Block to self
/// </summary>
public sealed class ThingsStainedGlassSparrow : ThingsSpineMonster
{
    public const string FlurryTrigger = "Flurry";

    public const string ShardPeckMoveId = "SHARD_PECK";
    public const string GlassFlurryMoveId = "GLASS_FLURRY";
    public const string PrismChimeMoveId = "PRISM_CHIME";

    public const float AttackContact = 0.48f;
    public const float AttackDuration = 1.05f;
    public const float FlurryFirstContact = 0.40f;
    public const float FlurryDuration = 1.30f;
    public const float CastRelease = 0.54f;
    public const float CastDuration = 1.15f;

    private const string FlurrySfx = "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_attack_spin";

    private int _openingPhase;

    public int OpeningPhase => _openingPhase;

    public void SetOpeningPhase(int phase)
    {
        AssertMutable();
        _openingPhase = Math.Clamp(phase, 0, 2);
    }

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 38, 34);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 42, 38);

    public override float HpBarSizeReduction => 90f;

    public int ShardPeckDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 11, 9);

    public int GlassFlurryDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 4, 3);

    public const int GlassFlurryHits = 2;

    public int PrismChimeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 6, 5);

    public const int PrismChimeStrength = 1;

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_attack";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_buff";
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_hurt_flying";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsPrismRefractionPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        "res://shaders/backgrounds/journey_stained_glass_pane.gdshader",
        "res://shaders/vfx/prism_refraction_beam.gdshader",
        "res://shaders/vfx/prism_refraction_burst.gdshader",
        "res://images/rooms/journey_corridor/stained_glass_pane_01.png",
        "res://images/rooms/journey_corridor/stained_glass_pane_02.png",
        "res://images/rooms/journey_corridor/stained_glass_pane_worn_01.png",
        "res://images/rooms/journey_corridor/stained_glass_light_01.png",
        "res://images/rooms/journey_corridor/stained_glass_light_02.png",
        "res://images/rooms/journey_corridor/stained_glass_light_worn_01.png",
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _openingPhase = 0;
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState(FlurryTrigger, new AnimState("flurry") { NextState = idle });
    }

    public override void SetupSkins(MegaSprite spine, MegaSkeleton skeleton)
    {
        base.SetupSkins(spine, skeleton);

        if (spine.BoundObject is Node2D spineNode && GodotObject.IsInstanceValid(spineNode))
        {
            // Nimble songbird proportions with subtle cathedral-window tint & scale variety across the 3 flock slots
            (float scaleMult, Color tint) = _openingPhase switch
            {
                0 => (0.96f, new Color(1.04f, 0.98f, 0.94f, 1f)), // front: warm ruby-amber pane
                2 => (0.91f, new Color(0.93f, 0.97f, 1.06f, 1f)), // rear: cool sapphire-opal pane
                _ => (1.00f, Colors.White),                       // mid: pure cathedral jewel clarity
            };
            spineNode.Scale = new Vector2(0.245f * scaleMult, 0.245f * scaleMult);
            spineNode.Modulate = tint;
        }
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();

        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg && GodotObject.IsInstanceValid(bg))
            bg.SetStainedGlassWindows(true, instant: true);

        // Stagger idle wingbeat phase (120° across the 1.68s 2-beat little-bird loop) so the trio hovers organically!
        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            using (TrackEntryScope(sprite.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track != null && track.GetAnimationName() == "idle_loop")
                {
                    track.SetTrackTime(_openingPhase * 0.56f);
                    sprite.BoundObject.Call("update_skeleton", 0f);
                }
            }
        }
    }

    public override async Task BeforeCombatStart()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (!Creature.HasPower<ThingsPrismRefractionPower>() &&
            CombatState != null &&
            CombatState.GetTeammatesOf(Creature).Any(c => c != Creature && c.IsAlive))
        {
            await PowerCmd.Apply<ThingsPrismRefractionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var shardPeck = new MoveState(
            ShardPeckMoveId,
            ShardPeckMove,
            new SingleAttackIntent(ShardPeckDamage));

        var glassFlurry = new MoveState(
            GlassFlurryMoveId,
            GlassFlurryMove,
            new MultiAttackIntent(GlassFlurryDamage, GlassFlurryHits));

        var prismChime = new MoveState(
            PrismChimeMoveId,
            PrismChimeMove,
            new BuffIntent(),
            new DefendIntent());

        shardPeck.FollowUpState = glassFlurry;
        glassFlurry.FollowUpState = prismChime;
        prismChime.FollowUpState = shardPeck;

        MoveState[] cycle = [shardPeck, glassFlurry, prismChime];
        return new MonsterMoveStateMachine(cycle, cycle[_openingPhase]);
    }

    private async Task ShardPeckMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(ShardPeckDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        await FinishMotion("attack", AttackDuration);
    }

    private async Task GlassFlurryMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(GlassFlurryDamage)
            .WithHitCount(GlassFlurryHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(FlurryTrigger, "flurry", FlurryFirstContact))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, FlurrySfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        await FinishMotion("flurry", FlurryDuration);
    }

    private async Task PrismChimeMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, PrismChimeBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && CombatState != null)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            var allies = CombatState.GetTeammatesOf(Creature)
                .Where(c => c.IsAlive)
                .ToList();

            foreach (Creature ally in allies)
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!ally.IsAlive)
                    continue;

                await PowerCmd.Apply<StrengthPower>(
                    choiceContext,
                    ally,
                    PrismChimeStrength,
                    Creature,
                    null);
            }
        }

        await FinishMotion("cast", CastDuration);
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
