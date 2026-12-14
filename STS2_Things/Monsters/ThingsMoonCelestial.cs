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
/// “日与月” ("Sun and Moon") — Act 3 "Journey" (征程) Monumental Celestial Boss, Phase 1 (The Moon / 月之章).
/// Looms as a colossal 3D rotating Full Moon far out over the sparkling night ocean behind the blown-open
/// wrecked vintage train carriage (<see cref="NSunAndMoonBossBackground"/>).
///
/// 2-Beat Phase Transition into Phase 2 (<see cref="ThingsSunCelestial"/>):
///   1. When Moon HP reaches 0: combat stays open via <see cref="ThingsCelestialCyclePower"/>; Moon purges Block/other
///      powers, immediately sinks beneath the ocean horizon into pre-dawn twilight, hides its creature node
///      (0 visible/hittable monsters on field), and queues <see cref="DawnRestMoveId"/>.
///   2. Next Enemy Turn (<see cref="DawnRestMoveId"/>): finishes any in-progress Moonset cleanly if the player ended
///      their turn early, then raises an even more colossal 3D rotating Sun from beneath the sea, spawning
///      <see cref="ThingsSunCelestial"/> and cleanly removing the dormant Moon so the player fights Sun next turn!
/// </summary>
public sealed class ThingsMoonCelestial : ThingsMonsterModel
{
    public const string LunarPullMoveId = "LUNAR_PULL_MOVE";
    public const string TidalSurgeMoveId = "TIDAL_SURGE_MOVE";
    public const string FrostMoonMoveId = "FROST_MOON_MOVE";
    public const string BloodMoonMoveId = "BLOOD_MOON_MOVE";
    public const string WaningEbbMoveId = "WANING_EBB_MOVE";
    public const string MoonSetMoveId = "MOON_SET_MOVE";
    public const string DawnRestMoveId = "DAWN_REST_MOVE";

    public const int MaxTideStacks = 3;
    public const int InitialArtifact = 3;
    public const int BloodMoonDamagePerTide = 3;
    public const int AscensionBloodMoonDamagePerTide = 4;
    public const int BloodMoonHitCount = 2;
    public const int TidalDrenchCount = 2;
    public const int LunarFrostThawPlays = ThingsLunarFrostPower.DefaultThawPlays;

    public static int GetBloodMoonDamagePerTide() => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBloodMoonDamagePerTide, BloodMoonDamagePerTide);

    // All FMOD SFX event paths verified in shipped v114.0 & v111.1 banks!
    private const string MoonRiseSfx = "event:/sfx/characters/regent/regent_guiding_star";
    private const string MoonSetSfx = "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";
    private const string LunarPullSfx = "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam";
    private const string TidalSurgeSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string FrostMoonSfx = "event:/sfx/characters/defect/defect_frost_channel";
    private const string BloodMoonCastSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string BloodMoonHitSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string WaningEbbSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";

    private bool _moonRisePlayed;
    private bool _initialArtifactApplied;
    private bool _isExecutingBloodMoon;
    private bool _deathHandled;
    private bool _inDawnIntermission;
    private bool _sunSpawned;

    private MoveState? _dawnRestState;
    private ThingsCelestialCyclePower? _cyclePower;

    /// <summary>
    /// Enables the 2-beat Phase-2 transition (0 HP -> immediate Moonset into dawn twilight -> next turn Colossal Sun Rise).
    /// Enabled by default for the complete three-phase “日与月” Boss encounter.
    /// </summary>
    public bool EnableSunPhaseTransition { get; set; } = true;

    /// <summary>
    /// Retained for compatibility (e.g. external IntentGraph expressions). Always <c>false</c> now that Moon
    /// sets immediately upon defeat into <see cref="IsInDawnIntermission"/>.
    /// </summary>
    public bool IsMoonSetPending => false;
    public bool IsInDawnIntermission => _inDawnIntermission;
    public bool HasSpawnedSun => _sunSpawned;

    public bool IsBloodMoonIntentOrActive =>
        _isExecutingBloodMoon || string.Equals(NextMove?.Id, BloodMoonMoveId, StringComparison.Ordinal);

    // Phase 1 tri-phase Boss HP budget (220 A0 / 238 A8 Tough / 248 Dread -> 750 / 810 / 845 total across Moon+Sun+Eclipse)
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 238, 220) + (Sts2VersionSeam.IsDread() ? 10 : 0);

    public override int MaxInitialHp => MinInitialHp;

    public int LunarPullDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 24, 20) + (Sts2VersionSeam.IsDread() ? 2 : 0);

    // Relentless multi-hit crashing wave barrage: 12 hits A0 / 13 hits A9+ — starts at 2x12 (24) / 2x13 (26), scales via Frost Moon Strength!
    public int TidalSurgeDamage => 2;

    public int TidalSurgeHitCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 13, 12);

    public int FrostMoonBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 22, 18) + (Sts2VersionSeam.IsDread() ? 4 : 0);

    // Fixed +1 Strength across all difficulties so 2x12 / 2x13 Tidal Surge scales smoothly (T6 -> 3x12=36 A0 / 3x13=39 A9+).
    public int FrostMoonStrength => 1;

    // Base damage per hit BEFORE ThingsLunarTidePower (+3 A0 / +4 A9+ * Tide stacks). At Tide 3 + 1 Str -> 19x2 (38) A0 / 23x2 (46) A9+ / 24x2 (48) Dread!
    public int BloodMoonBaseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 10, 9) + (Sts2VersionSeam.IsDread() ? 1 : 0);

    public int WaningEbbDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 28, 24) + (Sts2VersionSeam.IsDread() ? 2 : 0);

    public int WaningEbbBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 18, 14) + (Sts2VersionSeam.IsDread() ? 4 : 0);

    protected override string VisualsPath => "res://scenes/creature_visuals/things_moon_celestial.tscn";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";
    public override bool CanChangeScale => false;
    public override bool ShouldFadeAfterDeath => false;
    public override bool ShouldDisappearFromDoom => false;
    public override float DeathAnimLengthOverride => 2.1f;
    public override float HpBarSizeReduction => 90f;

    protected override bool ShouldShowMoveInBestiary(string moveStateId) =>
        moveStateId is not (MoonSetMoveId or DawnRestMoveId) && base.ShouldShowMoveInBestiary(moveStateId);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsCelestialCyclePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarTidePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarChillCadencePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarFrostPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<FrailPower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsTidalDrenchCard>().PortraitPath,
        ModelDb.Affliction<ThingsFrozen>().OverlayPath,
        NFrozenCardOverlay.EffectScenePath,
        "res://shaders/cards/frozen_glaze.gdshader",
        "res://materials/vfx/ui/card/frozen/frozen_glaze.tres",
        "res://shaders/cards/frozen_rim.gdshader",
        "res://materials/vfx/ui/card/frozen/frozen_rim.tres",
        "res://images/vfx/ui/card/frozen/frozen_card_rim.png",
        "res://images/vfx/ui/card/frozen/frozen_frost_noise.png",
        "res://images/vfx/ui/card/frozen/frozen_shard_single.png",
        "res://images/vfx/ui/card/frozen/frozen_shards.png",
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _moonRisePlayed = false;
        _initialArtifactApplied = false;
        _isExecutingBloodMoon = false;
        _deathHandled = false;
        _inDawnIntermission = false;
        _sunSpawned = false;
        _cyclePower = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureMoonInitializedAndRiseAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureMoonInitializedAndRiseAsync();
    }

    private async Task EnsureMoonInitializedAndRiseAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (EnableSunPhaseTransition && !Creature.HasPower<ThingsCelestialCyclePower>())
        {
            await PowerCmd.Apply<ThingsCelestialCyclePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!Creature.HasPower<ThingsLunarTidePower>())
        {
            await PowerCmd.Apply<ThingsLunarTidePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!Creature.HasPower<ThingsLunarChillCadencePower>())
        {
            await PowerCmd.Apply<ThingsLunarChillCadencePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                ThingsLunarChillCadencePower.CardInterval,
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

        if (!_moonRisePlayed)
        {
            _moonRisePlayed = true;
            if (NSunAndMoonBossBackground.Current is { } bg)
            {
                bg.SetTideStacks(Creature.GetPower<ThingsLunarTidePower>()?.Amount ?? 1);
                bg.BeginMoonRise(durationSec: 2.0f);
                if (TestMode.IsOff && CombatState.IsLiveCombat())
                {
                    NSunAndMoonArchiveBanner.ShowMoonReveal();
                    SfxCmd.Play(MoonRiseSfx);
                }
                await WaitLiveAsync(1.55f);
            }
        }
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature == Creature)
        {
            if (_inDawnIntermission || _sunSpawned)
            {
                if (delta > 0m)
                    Sts2VersionSeam.SetCreatureNodeVisible(Creature, visible: false);
                return Task.CompletedTask;
            }

            if (delta < 0m && Creature.IsAlive)
            {
                float hitScale = Math.Clamp(0.76f + MathF.Sqrt((float)Math.Abs(delta)) * 0.10f, 0.80f, 1.35f);
                NSunAndMoonBossBackground.Current?.PlayMoonHurt(hitScale);
            }
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && NSunAndMoonBossBackground.Current is { } bg)
        {
            if (_inDawnIntermission && !_sunSpawned)
            {
                // Reached if Moon fell during the enemy turn itself (e.g. Thorns / Flame Barrier):
                // keep creature node hidden and warm the horizon into golden dawn rays until next enemy turn's Sunrise.
                Sts2VersionSeam.HideDeadCreatureNodeAfterArrowVfx(Creature);
                bg.AdvanceDawnGlow(durationSec: 1.8f);
                return Task.CompletedTask;
            }

            if (_sunSpawned)
                return Task.CompletedTask;

            if (Creature.IsAlive)
            {
                if (string.Equals(NextMove?.Id, BloodMoonMoveId, StringComparison.Ordinal))
                {
                    bg.SetFrostMoonActive(false);
                    bg.SetBloodMoonState(true, luminance: 1.55f, transitionSpeed: 1.25f);
                }
                else if (string.Equals(NextMove?.Id, FrostMoonMoveId, StringComparison.Ordinal))
                {
                    bg.SetBloodMoonState(false);
                    bg.SetFrostMoonActive(true, burstParticles: false);
                }
                else
                {
                    bg.SetBloodMoonState(false);
                    bg.SetFrostMoonActive(false);
                }
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Beat 1 (Moon HP hits 0): Immediately strip Block &amp; other powers, sink the Moon beneath the ocean
    /// horizon into pre-dawn twilight, hide its creature node (keeping any live-Fool impaled-arrow retrieval VFX
    /// visible until it exits), and queue <see cref="DawnRestMoveId"/> so the next enemy turn summons Sun!
    /// </summary>
    internal async Task TriggerImmediateMoonSetAsync(ThingsCelestialCyclePower cyclePower)
    {
        AssertMutable();
        if (_inDawnIntermission || _sunSpawned)
            return;

        _inDawnIntermission = true;
        _isExecutingBloodMoon = false;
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
            // Leave ImpaledPower for its own AfterDeath listener (live Fool) or DawnRestMove cleanup (dead Fool)
            // so we never double-remove it inside the same Hook.AfterDeath snapshot.
            if (Sts2VersionSeam.IsImpaledPower(power))
                continue;
            if (power is DoomPower)
                power.SetAmount(0, silent: true);
            await PowerCmd.Remove(power);
        }

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetBloodMoonState(false, luminance: 0.92f, transitionSpeed: 1.8f);
            bg.SetFrostMoonActive(false);
            bg.BeginMoonSetToDawn(durationSec: 1.95f);
        }

        if (TestMode.IsOff && CombatState != null && CombatState.IsLiveCombat())
            SfxCmd.Play(MoonSetSfx);

        SunAndMoonBossMusicController.RequestPhase(
            SunAndMoonBossMusicController.BossPhase.DawnHold,
            immediate: false,
            crossfadeSec: 1.35f);

        if (_dawnRestState != null)
        {
            SetMoveImmediate(_dawnRestState, forceTransition: true);
        }

        NCreature? node = Sts2VersionSeam.GetCreatureNode(Creature);
        if (node != null)
        {
            node.AnimHideIntent();
        }
        Sts2VersionSeam.HideDeadCreatureNodeAfterArrowVfx(Creature);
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
        _isExecutingBloodMoon = false;

        // When Phase 2 is enabled, ThingsCelestialCyclePower immediately runs TriggerImmediateMoonSetAsync and holds combat open until Sunrise!
        if (EnableSunPhaseTransition && Creature.HasPower<ThingsCelestialCyclePower>())
            return;

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.BeginMoonSinkDeath(durationSec: 2.0f);
            await WaitLiveAsync(1.20f);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var lunarPull = new MoveState(
            LunarPullMoveId,
            LunarPullMove,
            new SingleAttackIntent(LunarPullDamage),
            new DebuffIntent(),
            new BuffIntent());

        var tidalSurge = new MoveState(
            TidalSurgeMoveId,
            TidalSurgeMove,
            new MultiAttackIntent(TidalSurgeDamage, TidalSurgeHitCount),
            new StatusIntent(TidalDrenchCount),
            new BuffIntent());

        var frostMoon = new MoveState(
            FrostMoonMoveId,
            FrostMoonMove,
            new DefendIntent(),
            new DebuffIntent(),
            new BuffIntent());

        var bloodMoon = new MoveState(
            BloodMoonMoveId,
            BloodMoonMove,
            new MultiAttackIntent(BloodMoonBaseDamage, BloodMoonHitCount));

        var waningEbb = new MoveState(
            WaningEbbMoveId,
            WaningEbbMove,
            new SingleAttackIntent(WaningEbbDamage),
            new DefendIntent(),
            new DebuffIntent(),
            new BuffIntent());

        var moonSet = new MoveState(
            MoonSetMoveId,
            MoonSetMove,
            new UnknownIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
        };

        var dawnRest = new MoveState(
            DawnRestMoveId,
            DawnRestMove,
            new HiddenIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
        };

        lunarPull.FollowUpState = tidalSurge;
        tidalSurge.FollowUpState = frostMoon;
        frostMoon.FollowUpState = bloodMoon;
        bloodMoon.FollowUpState = waningEbb;
        waningEbb.FollowUpState = tidalSurge;

        moonSet.FollowUpState = dawnRest;
        dawnRest.FollowUpState = dawnRest;

        _dawnRestState = dawnRest;

        return new MonsterMoveStateMachine(
            [lunarPull, tidalSurge, frostMoon, bloodMoon, waningEbb, moonSet, dawnRest],
            lunarPull);
    }

    /// <summary>
    /// Legacy fallback move state retained in the state machine for compatibility: if ever executed,
    /// ensures Moonset has started and delegates directly into <see cref="DawnRestMove"/> so Sun spawns cleanly.
    /// </summary>
    private async Task MoonSetMove(IReadOnlyList<Creature> targets)
    {
        if (!_inDawnIntermission && !_sunSpawned)
        {
            _inDawnIntermission = true;
            if (NSunAndMoonBossBackground.Current is { } bg && bg.MoonRiseProgress > 0.02f)
                bg.BeginMoonSetToDawn(durationSec: 1.4f);

            if (TestMode.IsOff && CombatState != null && CombatState.IsLiveCombat())
                SfxCmd.Play(MoonSetSfx);

            SunAndMoonBossMusicController.RequestPhase(
                SunAndMoonBossMusicController.BossPhase.DawnHold,
                immediate: false,
                crossfadeSec: 0.90f);
        }

        await DawnRestMove(targets);
    }

    /// <summary>
    /// Beat 2 (Next Enemy Turn after Moon's immediate Moonset):
    /// Smoothly finishes any in-progress Moonset descent if the player ended turn early, raises the even more
    /// colossal 3D rotating Sun slowly from beneath the sunlit ocean horizon, spawns
    /// <see cref="ThingsSunCelestial"/>, and cleanly removes the dormant hidden Moon!
    /// </summary>
    private async Task DawnRestMove(IReadOnlyList<Creature> _)
    {
        if (_sunSpawned || CombatState is not { } combatState)
            return;
        _sunSpawned = true;

        // Dislodge live-Fool arrows and clean up any straggler ImpaledPower from a Fool who died earlier in multiplayer.
        await Sts2VersionSeam.DislodgeAndCleanupImpaledArrowsAsync(Creature, removeStragglerPowers: true);

        NCreature? existingNode = Sts2VersionSeam.GetCreatureNode(Creature);
        if (existingNode != null)
        {
            existingNode.AnimHideIntent();
        }
        Sts2VersionSeam.SetCreatureNodeVisible(Creature, visible: false);

        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            if (TestMode.IsOff && combatState.IsLiveCombat() && bg.MoonRiseProgress > 0.02f)
            {
                float sinkWait = bg.AccelerateMoonSetToHorizon(maxDurationSec: 1.05f);
                await WaitLiveAsync(sinkWait + 0.12f);
            }
            bg.BeginSunRise(durationSec: 2.8f);
        }

        if (TestMode.IsOff && combatState.IsLiveCombat())
        {
            NSunAndMoonArchiveBanner.ShowSunReveal();
            SfxCmd.Play(ThingsSunCelestial.SunRiseSfx);
        }

        SunAndMoonBossMusicController.RequestPhase(
            SunAndMoonBossMusicController.BossPhase.Sun,
            immediate: true,
            crossfadeSec: 0.42f,
            useSunriseTransit: true);

        await WaitLiveAsync(1.85f);

        string? sunSlot = combatState.Encounter?.Slots.Contains(ThingsSunAndMoonBossEncounter.SunBossSlot) == true
            && combatState.Enemies.All(e => !string.Equals(e.SlotName, ThingsSunAndMoonBossEncounter.SunBossSlot, StringComparison.Ordinal))
            ? ThingsSunAndMoonBossEncounter.SunBossSlot
            : null;

        var sunModel = (ThingsSunCelestial)ModelDb.Monster<ThingsSunCelestial>().ToMutable();
        sunModel.MarkRiseAlreadyTriggered();
        await CreatureCmd.Add(sunModel, combatState, Creature.Side, sunSlot);

        // Release Moon's combat-end hold now that Sun is live in CombatState.Enemies, strip all remaining powers,
        // and unconditionally detach Moon from both CombatManager and CombatState even if an external mod healed
        // dormant Moon above 0 HP (preventing MonsterModel.PerformMove's `if (Creature.IsDead)` cleanup from running).
        (_cyclePower ?? Creature.GetPower<ThingsCelestialCyclePower>())?.CompleteTransition();

        List<PowerModel> removedPowers = Creature.RemoveAllPowersInternalExcept().ToList();
        foreach (PowerModel removedPower in removedPowers)
        {
            await removedPower.AfterRemoved(Creature);
        }

        NCreature? node = Sts2VersionSeam.GetCreatureNode(Creature);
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

    private async Task LunarPullMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetBloodMoonState(false);
            bg.SetFrostMoonActive(false);
            bg.PulseLunarCast(1.38f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(LunarPullSfx);

        await WaitLiveAsync(0.35f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: false, isEclipse: false, targets, CelestialBeamStyle.LunarSilver);

        await DamageCmd.Attack(LunarPullDamage)
            .FromMonster(this)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            foreach (Creature target in targets.Where(t => t.IsAlive))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), target, 1m, Creature, null);
            }

            await AdvanceTideAsync(1);
        }
    }

    private async Task TidalSurgeMove(IReadOnlyList<Creature> targets)
    {
        int hitCount = TidalSurgeHitCount;
        var bg = NSunAndMoonBossBackground.Current;
        if (bg != null)
        {
            bg.SetFrostMoonActive(false);
            bg.SetBloodMoonState(false);
            bg.BeginTidalSurge(surgeInDurationSec: 0.90f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(TidalSurgeSfx);

        try
        {
            await WaitLiveAsync(0.88f);

            int hitIdx = 0;
            await DamageCmd.Attack(TidalSurgeDamage)
                .WithHitCount(hitCount)
                .FromMonster(this)
                .WithNoAttackerAnim()
                .AfterAttackerAnim(async () =>
                {
                    int current = hitIdx++;
                    NSunAndMoonBossBackground.Current?.PulseTidalHit(current, hitCount);
                    if (current > 0 && current % 4 == 0 && TestMode.IsOff && CombatState.IsLiveCombat())
                        SfxCmd.Play(TidalSurgeSfx);
                    await WaitLiveAsync(current == 0 ? 0.04f : 0.095f);
                })
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                List<Creature> aliveTargets = targets.Where(t => t.IsAlive && t.Player != null).ToList();
                if (aliveTargets.Count > 0)
                {
                    await CardPileCmd.AddToCombatAndPreview<ThingsTidalDrenchCard>(
                        aliveTargets,
                        PileType.Discard,
                        TidalDrenchCount,
                        null,
                        CardPilePosition.Bottom);
                }

                await AdvanceTideAsync(1);
                await WaitLiveAsync(0.65f);
            }
        }
        finally
        {
            NSunAndMoonBossBackground.Current?.BeginTidalRecede(durationSec: 1.60f);
        }
    }

    private async Task FrostMoonMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetBloodMoonState(false);
            bg.SetFrostMoonActive(true, burstParticles: true);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(FrostMoonSfx);

        await WaitLiveAsync(0.42f);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: false, isEclipse: false, targets, CelestialBeamStyle.LunarFrost);

        await CreatureCmd.GainBlock(Creature, FrostMoonBlock, ValueProp.Move, null);
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, FrostMoonStrength, Creature, null);

        foreach (Creature target in targets.Where(t => t.IsAlive && t.Player != null))
        {
            if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            await ThingsLunarFrostPower.ApplyOrQueueAsync(
                new ThrowingPlayerChoiceContext(),
                target,
                Creature,
                LunarFrostThawPlays);
        }

        await WaitLiveAsync(0.35f);
    }

    private async Task BloodMoonMove(IReadOnlyList<Creature> targets)
    {
        _isExecutingBloodMoon = true;
        try
        {
            if (NSunAndMoonBossBackground.Current is { } bg)
            {
                bg.SetFrostMoonActive(false);
                bg.SetBloodMoonState(true, luminance: 2.48f, transitionSpeed: 3.0f);
            }

            if (TestMode.IsOff && CombatState.IsLiveCombat())
                SfxCmd.Play(BloodMoonCastSfx);

            await WaitLiveAsync(0.55f);

            NSunAndMoonBossBackground.Current?.PulseBloodMoonStrike(2.80f);
            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: false, isEclipse: false, targets, CelestialBeamStyle.LunarBlood);
                SfxCmd.Play(BloodMoonHitSfx);
            }

            await DamageCmd.Attack(BloodMoonBaseDamage)
                .WithHitCount(BloodMoonHitCount)
                .FromMonster(this)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                NSunAndMoonBossBackground.Current?.PulseBloodMoonStrike(2.65f);
                await WaitLiveAsync(0.42f);

                if (Creature.GetPower<ThingsLunarTidePower>() is { } tide)
                {
                    tide.SetTideStacks(1, flash: true);
                }
                NSunAndMoonBossBackground.Current?.SetBloodMoonState(false, luminance: 1.0f, transitionSpeed: 1.35f);
            }
        }
        finally
        {
            _isExecutingBloodMoon = false;
        }
    }

    private async Task WaningEbbMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetBloodMoonState(false);
            bg.SetFrostMoonActive(false);
            bg.PulseLunarCast(1.26f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(WaningEbbSfx);

        await WaitLiveAsync(0.35f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: false, isEclipse: false, targets, CelestialBeamStyle.LunarSilver);

        await DamageCmd.Attack(WaningEbbDamage)
            .FromMonster(this)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, WaningEbbBlock, ValueProp.Move, null);

            foreach (Creature target in targets.Where(t => t.IsAlive))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                await PowerCmd.Apply<VulnerablePower>(new ThrowingPlayerChoiceContext(), target, 1m, Creature, null);
            }

            await AdvanceTideAsync(1);
        }
    }

    private async Task AdvanceTideAsync(int delta)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (Creature.GetPower<ThingsLunarTidePower>() is { } tide)
        {
            int next = Math.Clamp(tide.Amount + delta, 1, MaxTideStacks);
            tide.SetTideStacks(next, flash: true);
        }
        else
        {
            await PowerCmd.Apply<ThingsLunarTidePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                Math.Clamp(delta, 1, MaxTideStacks),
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
