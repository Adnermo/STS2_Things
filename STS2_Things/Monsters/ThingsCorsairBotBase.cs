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
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// Shared base class for the five pirate automaton variants boarded by <see cref="ThingsCorsairGalleon"/>:
/// ensures native <see cref="MinionPower"/>, registers <c>zipline_slide</c>/<c>zipline_land</c> Spine
/// states, stores deterministic overflow coordinates, and animates smooth catenary zip-line slide
/// entrances (respecting <see cref="FastModeType"/>, <see cref="NonInteractiveMode"/>, and headless runs).
/// </summary>
public abstract class ThingsCorsairBotBase : ThingsSpineMonster
{
    public const string ZiplineSlideTrigger = "ZiplineSlide";
    public const string ZiplineLandTrigger = "ZiplineLand";

    private const float BaseSlideDuration = 0.42f;
    private const float BaseDropDuration = 0.20f;
    private const float DropArcLift = 14f;
    private const float FastSpeedScale = 1.45f;
    private const float MaxFrameStep = 0.05f;
    private const string LandThudSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";

    /// <summary>
    /// Encounter-space (<c>1920x1080</c>) burgundy-carpet fallback landing coordinate assigned when all ten
    /// primary <c>bot_1..bot_10</c> slots were occupied at summon time.
    /// </summary>
    public Vector2? OverflowLandingPos { get; set; }

    public bool IsSlidingOnZipline { get; private set; }

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<MinionPower>().ResolvedBigIconPath,
    ]);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        OverflowLandingPos = null;
        IsSlidingOnZipline = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<MinionPower>())
        {
            await PowerCmd.Apply<MinionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (Creature != null)
        {
            NCorsairZiplineCable? cable = NCorsairZiplineCable.Active;
            if (OverflowLandingPos.HasValue && !IsSlidingOnZipline)
            {
                NCreature? node = GetCreatureNode(Creature)
                    ?? (TestMode.IsOff ? Creature.GetCreatureNode() : null);
                if (node != null && GodotObject.IsInstanceValid(node))
                {
                    node.GlobalPosition = cable != null
                        ? cable.ResolveEncounterCoordGlobal(OverflowLandingPos.Value)
                        : OverflowLandingPos.Value;
                }
            }

            cable?.EnforceCombatZOrder();
        }
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        RegisterZiplineStates(animator, idle);
    }

    protected static void RegisterZiplineStates(CreatureAnimator animator, AnimState idle)
    {
        var slide = new AnimState("zipline_slide", isLooping: true);
        var land = new AnimState("zipline_land") { NextState = idle };
        animator.AddAnyState(ZiplineSlideTrigger, slide);
        animator.AddAnyState(ZiplineLandTrigger, land);
    }

    /// <summary>
    /// Animates this automaton sliding down <paramref name="cable"/>'s catenary lane (<c>t = 0.05..0.95</c>)
    /// with active load-dip and golden friction sparks, followed by a crisp parabolic drop-hop onto
    /// <paramref name="landingGlobalPos"/> and <c>zipline_land -&gt; idle_loop</c>.
    /// Completes instantaneously in <see cref="TestMode"/>, <see cref="NonInteractiveMode"/>,
    /// <see cref="FastModeType.Instant"/>, or headless runs.
    /// </summary>
    public async Task PlayZiplineSlideEntranceAsync(
        NCorsairZiplineCable? cable,
        int laneIndex,
        Vector2 landingGlobalPos,
        bool skipTween = false)
    {
        if (Creature == null)
            return;

        NCreature? botNode = GetCreatureNode(Creature)
            ?? (TestMode.IsOff ? Creature.GetCreatureNode() : null);

        FastModeType fastMode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
        bool instant = skipTween ||
            TestMode.IsOn ||
            NonInteractiveMode.IsActive ||
            fastMode == FastModeType.Instant ||
            string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase) ||
            cable == null ||
            !GodotObject.IsInstanceValid(cable) ||
            botNode == null ||
            !GodotObject.IsInstanceValid(botNode) ||
            !botNode.IsInsideTree();

        if (instant)
        {
            if (botNode != null && GodotObject.IsInstanceValid(botNode))
            {
                botNode.GlobalPosition = landingGlobalPos;
                cable?.ClearRider(botNode);
            }
            cable?.EnforceCombatZOrder();
            return;
        }

        SceneTree? tree = botNode!.GetTree();
        if (tree == null)
        {
            botNode.GlobalPosition = landingGlobalPos;
            cable!.ClearRider(botNode);
            cable.EnforceCombatZOrder();
            return;
        }

        float speedScale = fastMode == FastModeType.Fast ? FastSpeedScale : 1.0f;
        float slideDuration = BaseSlideDuration / speedScale;
        float dropDuration = BaseDropDuration / speedScale;
        float loadDip = NCorsairZiplineCable.DefaultLoadDip;

        IsSlidingOnZipline = true;
        try
        {
            await CreatureCmd.TriggerAnim(Creature, ZiplineSlideTrigger, 0f);
            if (!GodotObject.IsInstanceValid(botNode) || !botNode.IsInsideTree() ||
                !GodotObject.IsInstanceValid(cable) || Creature.IsDead ||
                CombatManager.Instance.IsOverOrEnding)
            {
                return;
            }

            const float startT = 0.05f;
            float endT = cable!.ComputeNaturalReleaseT(laneIndex, landingGlobalPos);
            float effectiveSlideDur = slideDuration * Mathf.Clamp((endT - startT) / 0.72f, 0.65f, 1.15f);
            cable.RegisterRider(laneIndex, botNode, startT, loadDip);
            PositionBotOnCable(cable, laneIndex, botNode, startT, loadDip);

            // Phase 1: gravity-accelerated zip-line glide along dipped catenary to natural release point
            float elapsed = 0f;
            int safetyFrames = 0;
            ulong prevTicksUsec = Time.GetTicksUsec();
            while (elapsed < effectiveSlideDur && safetyFrames < 180)
            {
                if (!GodotObject.IsInstanceValid(botNode) || !botNode.IsInsideTree() ||
                    !GodotObject.IsInstanceValid(cable) || Creature.IsDead ||
                    CombatManager.Instance.IsOverOrEnding)
                {
                    break;
                }

                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                safetyFrames++;

                if (!GodotObject.IsInstanceValid(botNode) || !botNode.IsInsideTree() ||
                    !GodotObject.IsInstanceValid(cable) || Creature.IsDead ||
                    CombatManager.Instance.IsOverOrEnding)
                {
                    break;
                }

                ulong nowTicks = Time.GetTicksUsec();
                float dt = MathF.Min(MaxFrameStep, MathF.Max(1f / 120f, (nowTicks - prevTicksUsec) / 1_000_000f));
                prevTicksUsec = nowTicks;
                elapsed += dt;

                float u = Mathf.Clamp(elapsed / effectiveSlideDur, 0f, 1f);
                float eased = Mathf.Lerp(u, u * u, 0.42f);
                float t = Mathf.Lerp(startT, endT, eased);
                cable.UpdateRiderProgress(botNode, t);
                PositionBotOnCable(cable, laneIndex, botNode, t, loadDip);
            }

            if (GodotObject.IsInstanceValid(cable) && GodotObject.IsInstanceValid(botNode))
                cable.ClearRider(botNode);

            // Phase 2: steep gravity-driven dismount drop synchronized to touchdown compression
            bool triggeredLand = false;
            if (GodotObject.IsInstanceValid(botNode) && botNode.IsInsideTree() &&
                Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                Vector2 dropStart = botNode.GlobalPosition;
                float dropElapsed = 0f;
                int dropFrames = 0;
                prevTicksUsec = Time.GetTicksUsec();
                while (dropElapsed < dropDuration && dropFrames < 90)
                {
                    if (!GodotObject.IsInstanceValid(botNode) || !botNode.IsInsideTree() ||
                        Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    {
                        break;
                    }

                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    dropFrames++;

                    if (!GodotObject.IsInstanceValid(botNode) || !botNode.IsInsideTree() ||
                        Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                    {
                        break;
                    }

                    ulong nowTicks = Time.GetTicksUsec();
                    float dt = MathF.Min(MaxFrameStep, MathF.Max(1f / 120f, (nowTicks - prevTicksUsec) / 1_000_000f));
                    prevTicksUsec = nowTicks;
                    dropElapsed += dt;

                    float u = Mathf.Clamp(dropElapsed / dropDuration, 0f, 1f);
                    if (!triggeredLand && u >= 0.62f)
                    {
                        triggeredLand = true;
                        await CreatureCmd.TriggerAnim(Creature, ZiplineLandTrigger, 0f);
                        if (!GodotObject.IsInstanceValid(botNode) || !botNode.IsInsideTree() ||
                            Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
                        {
                            break;
                        }
                    }

                    float xEased = Mathf.Lerp(u, 1f - (1f - u) * (1f - u), 0.35f);
                    float yEased = u * u;
                    botNode.GlobalPosition = new Vector2(
                        Mathf.Lerp(dropStart.X, landingGlobalPos.X, xEased),
                        Mathf.Lerp(dropStart.Y, landingGlobalPos.Y, yEased) - MathF.Sin(u * MathF.PI) * DropArcLift);
                }
            }

            if (GodotObject.IsInstanceValid(botNode) && botNode.IsInsideTree())
            {
                botNode.GlobalPosition = landingGlobalPos;
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                SfxCmd.Play(LandThudSfx);
                if (!triggeredLand)
                    await CreatureCmd.TriggerAnim(Creature, ZiplineLandTrigger, 0f);
            }
        }
        finally
        {
            IsSlidingOnZipline = false;
            if (GodotObject.IsInstanceValid(botNode))
            {
                if (botNode.IsInsideTree())
                    botNode.GlobalPosition = landingGlobalPos;
                if (GodotObject.IsInstanceValid(cable))
                    cable!.ClearRider(botNode);
            }
            if (GodotObject.IsInstanceValid(cable))
                cable!.EnforceCombatZOrder();
        }
    }

    protected Creature? FindLivingShipCreature()
    {
        return CombatState?.Enemies.FirstOrDefault(e => e.IsAlive && e.Monster is ThingsCorsairGalleon);
    }

    protected async Task BeginMotion(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForSpineMomentAsync(animation, contact, contact);
    }

    protected async Task FinishMotion(string animation, float fallbackEnd)
    {
        MegaSprite? sprite = (GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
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

        await WaitForSpineMomentAsync(animation, end, 0f);
    }

    private static void PositionBotOnCable(
        NCorsairZiplineCable cable,
        int laneIndex,
        NCreature botNode,
        float t,
        float loadDip)
    {
        Vector2 cablePoint = cable.EvaluateCablePoint(laneIndex, t, loadDip);
        Vector2 hookOffset = NCorsairZiplineCable.TryGetBotTrolleyHookOffset(botNode);
        botNode.GlobalPosition = cablePoint - hookOffset;
    }
}
