using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Audio;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// “日与月” ("Sun and Moon") — Act 3 "Journey" (征程) Monumental Celestial Boss, Phase 2 (The Sun / 日之章).
/// Rises as an even more colossal 3D rotating radiant Sun (+34% wider diameter / +79% larger disc area than the Moon!)
/// from beneath the sunlit coastal sea after the 1-turn Dawn Rest Turn.
///
/// 2-Beat Urgent Phase Transition into Phase 3 (<see cref="ThingsEclipseCelestial"/>):
///   1. When Sun HP reaches 0: combat stays open via <see cref="ThingsCelestialCyclePower"/>; Sun strips Block/other
///      powers, stays unhittable at 0 HP, switches intent immediately to ? (<see cref="EclipseConvergenceMoveId"/>),
///      and triggers <see cref="NSunAndMoonBossBackground.BeginEclipseWarning"/> (Sun dips subtly while eerie
///      silver-blue lunar glow surfaces beneath the horizon).
///   2. Next Enemy Turn (<see cref="EclipseConvergenceMoveId"/>): the Sun descends slightly while the Moon rises back
///      out of the sea in front of it, slowly merging through Baily's Beads &amp; Diamond Ring into a Total Solar Eclipse,
///      spawning <see cref="ThingsEclipseCelestial"/> and cleanly removing the dormant Sun!
/// </summary>
public sealed class ThingsSunCelestial : ThingsMonsterModel
{
    public const string SolarRayMoveId = "SOLAR_RAY_MOVE";
    public const string SolarProminenceMoveId = "SOLAR_PROMINENCE_MOVE";
    public const string ScorchingHaloMoveId = "SCORCHING_HALO_MOVE";
    public const string ZenithBlazeMoveId = "ZENITH_BLAZE_MOVE";
    public const string SolarEclipseDuskMoveId = "SOLAR_ECLIPSE_DUSK_MOVE";
    public const string EclipseConvergenceMoveId = "ECLIPSE_CONVERGENCE_MOVE";

    public const int MaxCoronaStacks = 3;
    public const int InitialArtifact = 3;
    public const int ZenithBlazeDamagePerCorona = 4;
    public const int AscensionZenithBlazeDamagePerCorona = 5;
    public const int ZenithBlazeHitCount = 2;
    public const int SunstrokeCardCount = 2;
    public const int SolarScorchEmberPlays = ThingsSolarScorchPower.DefaultEmberPlays;

    public static int GetZenithBlazeDamagePerCorona() => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionZenithBlazeDamagePerCorona, ZenithBlazeDamagePerCorona);

    // All FMOD SFX event paths verified in shipped v114.0 & v111.1 banks!
    public const string SunRiseSfx = "event:/sfx/characters/regent/regent_guiding_star";
    private const string SolarRaySfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string SolarProminenceSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string ScorchingHaloSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";
    private const string ZenithBlazeCastSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string ZenithBlazeHitSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string SolarDuskSfx = "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam";

    private bool _sunRiseTriggered;
    private bool _initialArtifactApplied;
    private bool _isExecutingZenithBlaze;
    private bool _deathHandled;
    private bool _eclipsePending;
    private bool _eclipseSpawned;

    private MoveState? _eclipseConvergenceState;
    private ThingsCelestialCyclePower? _cyclePower;

    /// <summary>
    /// Enables the 2-beat urgent Phase-3 transition (0 HP -> ? intent + warning -> Sun descends slightly &amp;
    /// rising Moon slowly merges into Total Solar Eclipse). Enabled by default for the complete 3-phase Boss!
    /// </summary>
    public bool EnableEclipsePhaseTransition { get; set; } = true;

    public bool IsEclipsePending => _eclipsePending;
    public bool HasSpawnedEclipse => _eclipseSpawned;

    public bool IsZenithBlazeIntentOrActive =>
        _isExecutingZenithBlaze || string.Equals(NextMove?.Id, ZenithBlazeMoveId, StringComparison.Ordinal);

    // Phase 2 tri-phase Boss HP budget (250 A0 / 270 A8 Tough / 282 Dread -> 750 / 810 / 845 total across Moon+Sun+Eclipse)
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 270, 250) + (Sts2VersionSeam.IsDread() ? 12 : 0);

    public override int MaxInitialHp => MinInitialHp;

    public int SolarRayDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22) + (Sts2VersionSeam.IsDread() ? 2 : 0);

    // Multi-hit fiery solar prominence barrage: 3x6 (18) A0 / 3x7 (21) A9+ / 3x8 (24) Dread
    public int SolarProminenceDamage => 3;

    public int SolarProminenceHitCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 7, 6) + (Sts2VersionSeam.IsDread() ? 1 : 0);

    public int ScorchingHaloBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 30, 25) + (Sts2VersionSeam.IsDread() ? 4 : 0);

    public int ScorchingHaloStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    // Base damage per hit BEFORE ThingsSolarCoronaPower (+4 A0 / +5 A9+ * Corona). At Corona 3 (+1/+2 Str) -> 21x2 (42) A0 / 26x2 (52) A9+ / 27x2 (54) Dread!
    public int ZenithBlazeBaseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 9, 8) + (Sts2VersionSeam.IsDread() ? 1 : 0);

    public int SolarDuskDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 31, 26) + (Sts2VersionSeam.IsDread() ? 3 : 0);

    public int SolarDuskBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 24, 20) + (Sts2VersionSeam.IsDread() ? 4 : 0);

    protected override string VisualsPath => "res://scenes/creature_visuals/things_sun_celestial.tscn";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";
    public override bool CanChangeScale => false;
    public override bool ShouldFadeAfterDeath => false;
    public override bool ShouldDisappearFromDoom => false;
    public override float DeathAnimLengthOverride => 2.1f;
    public override float HpBarSizeReduction => 90f;

    protected override bool ShouldShowMoveInBestiary(string moveStateId) =>
        moveStateId != EclipseConvergenceMoveId && base.ShouldShowMoveInBestiary(moveStateId);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsCelestialCyclePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarCoronaPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarEmberCadencePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarScorchPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsSunstrokeCard>().PortraitPath,
        ModelDb.Affliction<ThingsAflame>().OverlayPath,
        NAflameCardOverlay.EffectScenePath,
        "res://shaders/cards/aflame_surface.gdshader",
        "res://materials/vfx/ui/card/aflame/aflame_surface.tres",
        "res://shaders/cards/aflame_rim.gdshader",
        "res://materials/vfx/ui/card/aflame/aflame_rim.tres",
        "res://images/vfx/ui/card/aflame/aflame_card_rim.png",
        "res://images/vfx/ui/card/aflame/aflame_noise.png",
        "res://images/vfx/ui/card/aflame/aflame_ember_drop.png",
        "res://images/vfx/ui/card/aflame/aflame_smoke_wisp.png",
    ]).Distinct();

    public void MarkRiseAlreadyTriggered()
    {
        AssertMutable();
        _sunRiseTriggered = true;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _sunRiseTriggered = false;
        _initialArtifactApplied = false;
        _isExecutingZenithBlaze = false;
        _deathHandled = false;
        _eclipsePending = false;
        _eclipseSpawned = false;
        _cyclePower = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureSunInitializedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureSunInitializedAsync();
    }

    private async Task EnsureSunInitializedAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (EnableEclipsePhaseTransition && !Creature.HasPower<ThingsCelestialCyclePower>())
        {
            await PowerCmd.Apply<ThingsCelestialCyclePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!Creature.HasPower<ThingsSolarCoronaPower>())
        {
            await PowerCmd.Apply<ThingsSolarCoronaPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!Creature.HasPower<ThingsSolarEmberCadencePower>())
        {
            await PowerCmd.Apply<ThingsSolarEmberCadencePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                ThingsSolarEmberCadencePower.CardInterval,
                Creature,
                null);
        }

        if (!_initialArtifactApplied)
        {
            _initialArtifactApplied = true;
            await PowerCmd.Apply<ArtifactPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                InitialArtifact,
                Creature,
                null);
        }

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetSolarCoronaStacks(Creature.GetPower<ThingsSolarCoronaPower>()?.Amount ?? 1);
            bg.AlignStageAndPlayers();

            if (!_sunRiseTriggered)
            {
                _sunRiseTriggered = true;
                bg.BeginSunRise(durationSec: 2.6f);
                if (TestMode.IsOff && CombatState.IsLiveCombat())
                {
                    NSunAndMoonArchiveBanner.ShowSunReveal();
                    SfxCmd.Play(SunRiseSfx);
                }
                SunAndMoonBossMusicController.RequestPhase(
                    SunAndMoonBossMusicController.BossPhase.Sun,
                    immediate: true,
                    crossfadeSec: 0.42f,
                    useSunriseTransit: SunAndMoonBossMusicController.CurrentPhase == SunAndMoonBossMusicController.BossPhase.DawnHold);
                await WaitLiveAsync(1.85f);
            }
            else if (SunAndMoonBossMusicController.CurrentPhase != SunAndMoonBossMusicController.BossPhase.Sun &&
                     SunAndMoonBossMusicController.CurrentPhase != SunAndMoonBossMusicController.BossPhase.SyzygyHold)
            {
                SunAndMoonBossMusicController.RequestPhase(
                    SunAndMoonBossMusicController.BossPhase.Sun,
                    immediate: false,
                    crossfadeSec: 0.85f);
            }
        }
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature == Creature && !_eclipsePending && !_eclipseSpawned && delta < 0m && Creature.IsAlive)
        {
            NSunAndMoonBossBackground.Current?.PlaySunHurt();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && Creature.IsAlive && !_eclipsePending && !_eclipseSpawned && NSunAndMoonBossBackground.Current is { } bg)
        {
            if (string.Equals(NextMove?.Id, ZenithBlazeMoveId, StringComparison.Ordinal))
            {
                bg.SetScorchHaloActive(false);
                bg.SetZenithBlazeState(true, luminance: 1.72f, transitionSpeed: 1.25f);
            }
            else if (string.Equals(NextMove?.Id, ScorchingHaloMoveId, StringComparison.Ordinal))
            {
                bg.SetZenithBlazeState(false);
                bg.SetScorchHaloActive(true, burstEmbers: false);
            }
            else
            {
                bg.SetZenithBlazeState(false);
                bg.SetScorchHaloActive(false);
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Beat 1 (Sun HP hits 0): Hold Sun unhittable at 0 HP, strip Block &amp; other powers, switch intent
    /// immediately to ? (<see cref="EclipseConvergenceMoveId"/>), and play the ominous Eclipse Warning visual!
    /// </summary>
    internal async Task TriggerEclipsePendingAsync(ThingsCelestialCyclePower cyclePower)
    {
        AssertMutable();
        if (_eclipsePending || _eclipseSpawned)
            return;

        _eclipsePending = true;
        _isExecutingZenithBlaze = false;
        _cyclePower = cyclePower;

        if (Creature.Block > 0)
        {
            if (Creature.IsAlive)
                await Sts2VersionSeam.LoseBlock(new ThrowingPlayerChoiceContext(), Creature, Creature.Block, Creature);
            if (Creature.Block > 0)
                Creature.LoseBlockInternal(Creature.Block);
        }

        foreach (TemporaryStrengthPower temporary in Creature.Powers.OfType<TemporaryStrengthPower>().ToList())
        {
            temporary.SetAmount(0, silent: true);
            if (Creature.Powers.Contains(temporary))
                await PowerCmd.Remove(temporary);
        }

        foreach (PowerModel power in Creature.Powers.ToList())
        {
            if (ReferenceEquals(power, cyclePower) || !Creature.Powers.Contains(power))
                continue;
            if (Sts2VersionSeam.IsImpaledPower(power))
                continue;
            if (power is DoomPower)
                power.SetAmount(0, silent: true);
            await PowerCmd.Remove(power);
        }

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetZenithBlazeState(false, luminance: 0.96f, transitionSpeed: 1.8f);
            bg.SetScorchHaloActive(false);
            bg.BeginEclipseWarning(durationSec: 1.4f);
        }

        SunAndMoonBossMusicController.RequestPhase(
            SunAndMoonBossMusicController.BossPhase.SyzygyHold,
            immediate: false,
            crossfadeSec: 1.15f,
            mood: SunAndMoonBossMusicController.MoodTint.EclipseWarning);

        if (_eclipseConvergenceState != null)
        {
            SetMoveImmediate(_eclipseConvergenceState, forceTransition: true);
            NCreature? node = Sts2VersionSeam.GetCreatureNode(Creature);
            if (node != null && CombatState != null && CombatState.IsLiveCombat())
            {
                await node.RefreshIntents();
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
        if (creature != Creature || wasRemovalPrevented || _deathHandled)
            return;
        _deathHandled = true;
        _isExecutingZenithBlaze = false;

        // When Phase 3 is enabled, ThingsCelestialCyclePower holds Sun at 0 HP with ? intent until next enemy turn's convergence!
        if (EnableEclipsePhaseTransition && Creature.HasPower<ThingsCelestialCyclePower>())
            return;

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.BeginSunDeathFade(durationSec: 2.0f);
            await WaitLiveAsync(1.20f);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var solarRay = new MoveState(
            SolarRayMoveId,
            SolarRayMove,
            new SingleAttackIntent(SolarRayDamage),
            new DebuffIntent(),
            new BuffIntent());

        var solarProminence = new MoveState(
            SolarProminenceMoveId,
            SolarProminenceMove,
            new MultiAttackIntent(SolarProminenceDamage, SolarProminenceHitCount),
            new StatusIntent(SunstrokeCardCount),
            new BuffIntent());

        var scorchingHalo = new MoveState(
            ScorchingHaloMoveId,
            ScorchingHaloMove,
            new DefendIntent(),
            new DebuffIntent(),
            new BuffIntent());

        var zenithBlaze = new MoveState(
            ZenithBlazeMoveId,
            ZenithBlazeMove,
            new MultiAttackIntent(ZenithBlazeBaseDamage, ZenithBlazeHitCount));

        var solarDusk = new MoveState(
            SolarEclipseDuskMoveId,
            SolarEclipseDuskMove,
            new SingleAttackIntent(SolarDuskDamage),
            new DefendIntent(),
            new DebuffIntent(),
            new BuffIntent());

        var eclipseConvergence = new MoveState(
            EclipseConvergenceMoveId,
            EclipseConvergenceMove,
            new UnknownIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
        };

        solarRay.FollowUpState = solarProminence;
        solarProminence.FollowUpState = scorchingHalo;
        scorchingHalo.FollowUpState = zenithBlaze;
        zenithBlaze.FollowUpState = solarDusk;
        solarDusk.FollowUpState = solarProminence;

        eclipseConvergence.FollowUpState = eclipseConvergence;
        _eclipseConvergenceState = eclipseConvergence;

        return new MonsterMoveStateMachine(
            [solarRay, solarProminence, scorchingHalo, zenithBlaze, solarDusk, eclipseConvergence],
            solarRay);
    }

    /// <summary>
    /// Beat 2 (Next Enemy Turn): Sun descends slightly while the Moon rises back out of the sea in front of it,
    /// slowly merging through Baily's Beads &amp; Diamond Ring into a Total Solar Eclipse, then spawns
    /// <see cref="ThingsEclipseCelestial"/> and cleanly removes &amp; frees the dormant Sun!
    /// </summary>
    private async Task EclipseConvergenceMove(IReadOnlyList<Creature> _)
    {
        if (_eclipseSpawned || CombatState is not { } combatState)
            return;
        _eclipseSpawned = true;

        // Dislodge live-Fool arrows and clean up any straggler ImpaledPower before removing Sun.
        await Sts2VersionSeam.DislodgeAndCleanupImpaledArrowsAsync(Creature, removeStragglerPowers: true);

        NCreature? sunNode = Sts2VersionSeam.GetCreatureNode(Creature);
        if (sunNode != null)
        {
            sunNode.AnimHideIntent();
        }
        Sts2VersionSeam.SetCreatureNodeVisible(Creature, visible: false);

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.BeginEclipseConvergence(durationSec: 3.6f);
        }

        if (TestMode.IsOff && combatState.IsLiveCombat())
            SfxCmd.Play(ThingsEclipseCelestial.EclipseConvergeSfx);

        SunAndMoonBossMusicController.RequestPhase(
            SunAndMoonBossMusicController.BossPhase.SyzygyHold,
            immediate: true,
            crossfadeSec: 0.55f,
            mood: SunAndMoonBossMusicController.MoodTint.Normal);

        await WaitLiveAsync(2.30f);

        if (TestMode.IsOff && combatState.IsLiveCombat())
            NSunAndMoonBossBackground.Current?.TriggerConvergenceAudioDuck(0.26f);

        await WaitLiveAsync(0.25f);

        if (TestMode.IsOff && combatState.IsLiveCombat())
        {
            NSunAndMoonBossBackground.Current?.TriggerDiamondFlash(0.60f, 0.38f);
            SfxCmd.Play(ThingsEclipseCelestial.EclipseTotalitySfx);
        }

        SunAndMoonBossMusicController.RequestPhase(
            SunAndMoonBossMusicController.BossPhase.Eclipse,
            immediate: true,
            crossfadeSec: 0.045f);

        await WaitLiveAsync(0.95f);

        string? eclipseSlot = combatState.Encounter?.Slots.Contains(ThingsSunAndMoonBossEncounter.EclipseBossSlot) == true
            && combatState.Enemies.All(e => !string.Equals(e.SlotName, ThingsSunAndMoonBossEncounter.EclipseBossSlot, StringComparison.Ordinal))
            ? ThingsSunAndMoonBossEncounter.EclipseBossSlot
            : null;

        var eclipseModel = (ThingsEclipseCelestial)ModelDb.Monster<ThingsEclipseCelestial>().ToMutable();
        eclipseModel.MarkConvergenceAlreadyTriggered();
        await CreatureCmd.Add(eclipseModel, combatState, Creature.Side, eclipseSlot);

        // Release Sun's combat-end hold now that Total Solar Eclipse is live in CombatState.Enemies, strip all remaining
        // powers, and unconditionally detach Sun from both CombatManager and CombatState even if an external mod healed
        // dormant Sun above 0 HP (preventing MonsterModel.PerformMove's `if (Creature.IsDead)` cleanup from running).
        (_cyclePower ?? Creature.GetPower<ThingsCelestialCyclePower>())?.CompleteTransition();

        List<PowerModel> removedPowers = Creature.RemoveAllPowersInternalExcept().ToList();
        foreach (PowerModel removedPower in removedPowers)
        {
            await removedPower.AfterRemoved(Creature);
        }

        NCreature? node = sunNode != null && Godot.GodotObject.IsInstanceValid(sunNode)
            ? sunNode
            : Sts2VersionSeam.GetCreatureNode(Creature);
        if (node != null && Godot.GodotObject.IsInstanceValid(node))
        {
            node.AnimHideIntent();
            NCombatRoom.Instance?.RemoveCreatureNode(node);
            node.Visible = false;
            node.QueueFreeSafely();
        }

        if (combatState.ContainsCreature(Creature))
        {
            CombatManager.Instance.RemoveCreature(Creature);
            if (combatState.ContainsCreature(Creature))
            {
                combatState.RemoveCreature(Creature);
            }
        }

        NSunAndMoonBossBackground.Current?.AlignStageAndPlayers();
    }

    private async Task SolarRayMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetZenithBlazeState(false);
            bg.SetScorchHaloActive(false);
            bg.PulseSolarCast(1.42f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(SolarRaySfx);

        await WaitLiveAsync(0.35f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: true, isEclipse: false, targets, CelestialBeamStyle.SolarGold);

        await DamageCmd.Attack(SolarRayDamage)
            .FromMonster(this)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            foreach (Creature target in targets.Where(t => t.IsAlive))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<VulnerablePower>(new ThrowingPlayerChoiceContext(), target, 1m, Creature, null);
            }

            await AdvanceCoronaAsync(1);
        }
    }

    private async Task SolarProminenceMove(IReadOnlyList<Creature> targets)
    {
        int hitCount = SolarProminenceHitCount;
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetScorchHaloActive(false);
            bg.SetZenithBlazeState(false);
            bg.BeginSolarProminence(flareInDurationSec: 0.78f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(SolarProminenceSfx);

        try
        {
            await WaitLiveAsync(0.76f);

            int hitIdx = 0;
            await DamageCmd.Attack(SolarProminenceDamage)
                .WithHitCount(hitCount)
                .FromMonster(this)
                .WithNoAttackerAnim()
                .AfterAttackerAnim(async () =>
                {
                    int current = hitIdx++;
                    NSunAndMoonBossBackground.Current?.PulseSolarHit(current, hitCount);
                    if (current > 0 && current % 2 == 0 && TestMode.IsOff && CombatState.IsLiveCombat())
                        SfxCmd.Play(SolarProminenceSfx);
                    await WaitLiveAsync(current == 0 ? 0.05f : 0.14f);
                })
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                List<Creature> aliveTargets = targets.Where(t => t.IsAlive && t.Player != null).ToList();
                if (aliveTargets.Count > 0)
                {
                    await CardPileCmd.AddToCombatAndPreview<ThingsSunstrokeCard>(
                        aliveTargets,
                        PileType.Discard,
                        SunstrokeCardCount,
                        null,
                        CardPilePosition.Bottom);
                }

                await AdvanceCoronaAsync(1);
                await WaitLiveAsync(0.55f);
            }
        }
        finally
        {
            NSunAndMoonBossBackground.Current?.BeginSolarProminenceEnd(durationSec: 1.40f);
        }
    }

    private async Task ScorchingHaloMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetZenithBlazeState(false);
            bg.SetScorchHaloActive(true, burstEmbers: true);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(ScorchingHaloSfx);

        await WaitLiveAsync(0.42f);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.GainBlock(Creature, ScorchingHaloBlock, ValueProp.Move, null);
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, ScorchingHaloStrength, Creature, null);

        foreach (Creature target in targets.Where(t => t.IsAlive && t.Player != null))
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await ThingsSolarScorchPower.ApplyOrQueueAsync(
                new ThrowingPlayerChoiceContext(),
                target,
                Creature,
                SolarScorchEmberPlays);
        }

        await WaitLiveAsync(0.35f);
    }

    private async Task ZenithBlazeMove(IReadOnlyList<Creature> targets)
    {
        _isExecutingZenithBlaze = true;
        try
        {
            if (NSunAndMoonBossBackground.Current is { } bg)
            {
                bg.SetScorchHaloActive(false);
                bg.SetZenithBlazeState(true, luminance: 2.65f, transitionSpeed: 3.0f);
            }

            if (TestMode.IsOff && CombatState.IsLiveCombat())
                SfxCmd.Play(ZenithBlazeCastSfx);

            await WaitLiveAsync(0.55f);

            NSunAndMoonBossBackground.Current?.PulseZenithStrike(3.05f);
            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: true, isEclipse: false, targets, CelestialBeamStyle.SolarZenith);
                SfxCmd.Play(ZenithBlazeHitSfx);
            }

            await DamageCmd.Attack(ZenithBlazeBaseDamage)
                .WithHitCount(ZenithBlazeHitCount)
                .FromMonster(this)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                NSunAndMoonBossBackground.Current?.PulseZenithStrike(2.85f);
                await WaitLiveAsync(0.42f);

                if (Creature.GetPower<ThingsSolarCoronaPower>() is { } corona)
                {
                    corona.SetCoronaStacks(1, flash: true);
                }
                NSunAndMoonBossBackground.Current?.SetZenithBlazeState(false, luminance: 1.0f, transitionSpeed: 1.35f);
            }
        }
        finally
        {
            _isExecutingZenithBlaze = false;
        }
    }

    private async Task SolarEclipseDuskMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetZenithBlazeState(false);
            bg.SetScorchHaloActive(false);
            bg.PulseSolarCast(1.32f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(SolarDuskSfx);

        await WaitLiveAsync(0.35f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: true, isEclipse: false, targets, CelestialBeamStyle.SolarGold);

        await DamageCmd.Attack(SolarDuskDamage)
            .FromMonster(this)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, SolarDuskBlock, ValueProp.Move, null);

            foreach (Creature target in targets.Where(t => t.IsAlive))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), target, 1m, Creature, null);
            }

            await AdvanceCoronaAsync(1);
        }
    }

    private async Task AdvanceCoronaAsync(int delta)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (Creature.GetPower<ThingsSolarCoronaPower>() is { } corona)
        {
            int next = Math.Clamp(corona.Amount + delta, 1, MaxCoronaStacks);
            corona.SetCoronaStacks(next, flash: true);
        }
        else
        {
            await PowerCmd.Apply<ThingsSolarCoronaPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                Math.Clamp(delta, 1, MaxCoronaStacks),
                Creature,
                null);
        }
    }

    private async Task WaitLiveAsync(float seconds)
    {
        if (TestMode.IsOn || !CombatState.IsLiveCombat() || seconds <= 0f)
            return;
        await Cmd.Wait(seconds);
    }
}
