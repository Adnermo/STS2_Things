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
using STS2_Things.Core.Models;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// Shared Spine animator, slime SFX damage typing, fission power setup, and split phase tracking
/// for all Chromatic Slime tiers.
/// </summary>
public abstract class ThingsChromaticSlimeBase : ThingsSpineMonster
{
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Slime;

    /// <summary>
    /// Large and Medium Chromatic Slimes split on death via <see cref="ThingsChromaticFissionPower"/>
    /// and must not vanish early under Doom; terminal Smalls override back to <c>true</c>.
    /// </summary>
    public override bool ShouldDisappearFromDoom => false;

    /// <summary>True while this slime is alive and combat is still running.</summary>
    protected bool CanAct => Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding;

    /// <summary>Determines staggered move cycle offset for pairs spawned from a split.</summary>
    public int StartMovePhase { get; set; }

    /// <summary>When true, hides the freshly created visual node immediately in <see cref="AfterAddedToRoom"/> until the parent's death-split reveal plays.</summary>
    internal bool StartHiddenUntilReveal { get; set; }

    /// <summary>Color strain of this slime (null on Large Prismatic Slime; Crimson/Amber/Azure on Medium &amp; Small).</summary>
    public virtual ChromaticStrain? OwnStrain => null;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        StartMovePhase = 0;
        StartHiddenUntilReveal = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (StartHiddenUntilReveal)
            Sts2VersionSeam.SetCreatureNodeVisible(Creature, visible: false);
    }

    /// <summary>Applies <see cref="ThingsChromaticFissionPower"/> idempotently with one-third of this slime's Max HP.</summary>
    internal async Task EnsureChromaticFissionPowerAsync(PlayerChoiceContext? choiceContext = null, bool silent = false)
    {
        if (!Creature.IsAlive || Creature.HasPower<ThingsChromaticFissionPower>())
            return;

        int splitHp = ThingsChromaticFissionPower.ComputeSplitHp(Creature.MaxHp);
        await PowerCmd.Apply<ThingsChromaticFissionPower>(
            choiceContext ?? new ThrowingPlayerChoiceContext(),
            Creature,
            splitHp,
            Creature,
            null,
            silent);
    }

    /// <summary>Optional initial Block granted immediately when spawned (used by Amber strains).</summary>
    internal virtual int OpeningBlock => 0;

    /// <summary>Optional Spine skin applied natively in <see cref="SetupSkins"/> when sharing a tier scene.</summary>
    protected virtual string? PreferredSkinName => null;
    protected virtual float? VariantBoundsTop => null;
    protected virtual Vector2? VariantCenterPos => null;
    protected virtual Vector2? VariantIntentPos => null;

    /// <summary>Optional strain-bespoke Spine animation overrides when present on the shared multi-skin skeleton.</summary>
    protected virtual string? PreferredAttackAnimation => null;
    protected virtual string? PreferredCastAnimation => null;
    protected virtual string? PreferredPowerUpAnimation => null;

    public override void SetupSkins(MegaSprite spine, MegaSkeleton skeleton)
    {
        base.SetupSkins(spine, skeleton);

        if (!string.IsNullOrEmpty(PreferredSkinName))
        {
            MegaSkin? skin = skeleton.GetData().FindSkin(PreferredSkinName);
            if (skin != null)
            {
                skeleton.SetSkin(skin);
                skeleton.SetSlotsToSetupPose();
            }
        }

        if (VariantBoundsTop is { } boundsTop
            && VariantCenterPos is { } centerPos
            && VariantIntentPos is { } intentPos
            && (spine.BoundObject as Node)?.GetParent() is NChromaticSlimeVisuals visuals)
        {
            visuals.SkinName = PreferredSkinName ?? "default";
            visuals.ApplyVariantLayout(boundsTop, centerPos, intentPos);
        }
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var attack = ReturnToIdle(ResolveAnimation(controller, PreferredAttackAnimation, "attack"), idle);
        var cast = ReturnToIdle(ResolveAnimation(controller, PreferredCastAnimation, "cast"), idle);
        var hurt = ReturnToIdle("hurt", idle);
        var powerUp = ReturnToIdle(ResolveAnimation(controller, PreferredPowerUpAnimation, "power_up"), idle);
        var revive = ReturnToIdle("revive", idle);
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);

        if (controller.HasAnimation("summon"))
            animator.AddAnyState("Summon", ReturnToIdle("summon", idle));
        if (controller.HasAnimation("spawn"))
            animator.AddAnyState("Spawn", ReturnToIdle("spawn", idle));

        AddExtraAnimationStates(animator, idle);
        return animator;
    }

    private static AnimState ReturnToIdle(string animationName, AnimState idle) =>
        new(animationName) { NextState = idle };

    private static string ResolveAnimation(MegaSprite controller, string? preferred, string fallback) =>
        !string.IsNullOrEmpty(preferred) && controller.HasAnimation(preferred) ? preferred : fallback;
}

/// <summary>Shared base for the three Medium Chromatic Slime split variants (<c>Crimson</c>, <c>Amber</c>, <c>Azure</c>).</summary>
public abstract class ThingsChromaticSlimeMediumBase : ThingsChromaticSlimeBase
{
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/chromatic_slime_medium");

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/leaf_slime_m/leaf_slime_m_attack";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/leaf_slime_m/leaf_slime_m_cast";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/leaf_slime_m/leaf_slime_m_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths
        .Concat(ModelDb.Monster<ThingsChromaticSlimeSmallCrimson>().AssetPaths)
        .Concat(ModelDb.Monster<ThingsChromaticSlimeSmallAmber>().AssetPaths)
        .Concat(ModelDb.Monster<ThingsChromaticSlimeSmallAzure>().AssetPaths)
        .Append(ModelDb.Power<ThingsChromaticFissionPower>().ResolvedBigIconPath)
        .Distinct();

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureChromaticFissionPowerAsync(silent: true);
    }
}

/// <summary>Shared base for the three terminal Small Chromatic Slimelets.</summary>
public abstract class ThingsChromaticSlimeSmallBase : ThingsChromaticSlimeBase
{
    public override bool ShouldDisappearFromDoom => true;

    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/chromatic_slime_small");

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/leaf_slime_s/leaf_slime_s_attack";
    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/twig_slime_m/twig_slime_m_cast";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/leaf_slime_s/leaf_slime_s_die";
}
