using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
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
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Audio;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// “日与月” ("Sun and Moon") — Act 3 "Journey" (征程) Monumental Celestial Boss, Phase 3 (Total Solar Eclipse / 合朔之章).
/// Born when the defeated Colossal Sun descends slightly and slowly merges with the rising Moon in front of it,
/// plunging the coastal railway into star-studded midday Totality with a crimson chromosphere and pearlescent corona.
///
/// Innate Passive (<see cref="ThingsSyzygyCoronaPower"/>):
///   - Every Player Turn after drawing, warns 1 Hand card (expanded to 2/3 after 【日冕熔蚀】) with <see cref="ThingsMelting"/>;
///     unplayed warned cards melt and Exhaust at turn end, empowering the Eclipse (+1 Syzygy stack at most once/round &amp; +4/6 deferred Block each).
///
/// Deterministic 4-Move Climactic Eclipse Cycle:
///   T1 TOTALITY_DESCENT_MOVE   (【蚀暗初临】): 23/27 (+2D) dmg + 1 Weak + 1 Tidal Drench + 1 Sunstroke -> Discard + Syzygy 1->2
///   T2 CORONAL_MELT_MOVE       (【日冕熔蚀】): 24/28 (+4D) Block + +1 Strength + queues +1 (A0) / +2 (A9+) extra Melting warnings next turn!
///   T3 CORONAL_MAELSTROM_MOVE  (【日冕海啸】): Dual-shader Obsidian Tide + Eclipse Sun-Lance barrage: 2x16 A0 / 2x17 A9+ base (T3 after T2 +1 Str -> 3x16=48 A0 / 3x17=51 A9+) + 1 Tidal Drench + 1 Sunstroke + Syzygy 2->3
///   T4 DIAMOND_RING_MOVE       (【钻石环蚀】): (10 + 4*Syzygy)x2 A0 / (11 + 5*Syzygy)x2 A9+ (+1D/hit) -> 23x2 (46) / 27x2 (54) (+1 Str) at Syzygy 3; resets Syzygy -> 1 -> loops to T2!
/// </summary>
public sealed class ThingsEclipseCelestial : ThingsMonsterModel
{
    public const string TotalityDescentMoveId = "TOTALITY_DESCENT_MOVE";
    public const string CoronalMeltMoveId = "CORONAL_MELT_MOVE";
    public const string CoronalMaelstromMoveId = "CORONAL_MAELSTROM_MOVE";
    public const string DiamondRingMoveId = "DIAMOND_RING_MOVE";

    public const int MaxSyzygyStacks = 3;
    public const int InitialArtifact = 3;
    public const int DiamondRingDamagePerSyzygy = 4;
    public const int AscensionDiamondRingDamagePerSyzygy = 5;
    public const int DiamondRingHitCount = 2;

    public static int GetDiamondRingDamagePerSyzygy() => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionDiamondRingDamagePerSyzygy, DiamondRingDamagePerSyzygy);

    // All FMOD SFX event paths verified in shipped v114.0 & v111.1 banks!
    public const string EclipseConvergeSfx = "event:/sfx/characters/regent/regent_guiding_star";
    public const string EclipseTotalitySfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string TotalityDescentSfx = "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam";
    private const string CoronalMeltSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";
    private const string CoronalMaelstromSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string DiamondRingCastSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string DiamondRingHitSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";

    private bool _convergenceAlreadyPlayed;
    private bool _initialArtifactApplied;
    private bool _isExecutingDiamondRing;
    private bool _deathHandled;

    public bool IsDiamondRingIntentOrActive =>
        _isExecutingDiamondRing || string.Equals(NextMove?.Id, DiamondRingMoveId, StringComparison.Ordinal);

    // Phase 3 Boss HP budget (3-Phase total: 220 + 250 + 280 = 750 A0 / 238 + 270 + 302 = 810 A8 / 845 Dread)
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 302, 280) + (Sts2VersionSeam.IsDread() ? 13 : 0);

    public override int MaxInitialHp => MinInitialHp;

    public int TotalityDescentDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 27, 23) + (Sts2VersionSeam.IsDread() ? 2 : 0);

    public int CoronalMeltBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (Sts2VersionSeam.IsDread() ? 4 : 0);

    // Fixed +1 Strength across all difficulties (matching Moon FrostMoonStrength = 1) so 2x16 / 2x17 Coronal Maelstrom
    // scales smoothly (T3 -> 3x16=48 A0 / 3x17=51 A9+, T6 -> 4x16=64 A0 / 4x17=68 A9+) instead of spiking on A9+.
    public int CoronalMeltStrength => 1;

    // Bonus melting warnings on top of the constant 1/turn passive (total: 2 on A0, 3 on A9+!)
    public int CoronalMeltBonusCards => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    // Dual-element eclipse maelstrom: 16 hits A0 / 17 hits A9+, base 2 dmg (first cast T3 follows T2 +1 Str -> 3x16=48 A0 / 3x17=51 A9+)
    public int CoronalMaelstromDamage => 2;

    public int CoronalMaelstromHitCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 17, 16);

    // Base per-hit BEFORE ThingsSyzygyCoronaPower (+4 A0 / +5 A9+ * Syzygy). At Syzygy 3 + 1 Str -> 23x2 (46) A0 / 27x2 (54) A9+ / 28x2 (56) Dread!
    public int DiamondRingBaseDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 11, 10) + (Sts2VersionSeam.IsDread() ? 1 : 0);

    protected override string VisualsPath => "res://scenes/creature_visuals/things_eclipse_celestial.tscn";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";
    public override bool CanChangeScale => false;
    public override bool ShouldFadeAfterDeath => false;
    public override bool ShouldDisappearFromDoom => true;
    // Keep the proxy NCreature alive past NEclipseNameplateController.DeathDissolveDuration (1.65s)
    // while removing it from NCombatRoom.RemovingCreatureNodes before OnCreatureDeathAsync finishes
    // at 3.85s, so NCombatUi.ShowRewards sees num = 0f instead of double-waiting another full override.
    public override float DeathAnimLengthOverride => 1.85f;
    public override float HpBarSizeReduction => 90f;

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsSyzygyCoronaPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolunarCadencePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarFrostPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarScorchPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsTidalDrenchCard>().PortraitPath,
        ModelDb.Card<ThingsSunstrokeCard>().PortraitPath,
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
        ModelDb.Affliction<ThingsMelting>().OverlayPath,
        NMeltingCardOverlay.EffectScenePath,
    ]).Concat(NMeltingCardOverlay.RequiredAssetPaths).Distinct();

    public void MarkConvergenceAlreadyTriggered()
    {
        AssertMutable();
        _convergenceAlreadyPlayed = true;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _convergenceAlreadyPlayed = false;
        _initialArtifactApplied = false;
        _isExecutingDiamondRing = false;
        _deathHandled = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureEclipseInitializedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureEclipseInitializedAsync();
    }

    private async Task EnsureEclipseInitializedAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (!Creature.HasPower<ThingsSyzygyCoronaPower>())
        {
            await PowerCmd.Apply<ThingsSyzygyCoronaPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (!Creature.HasPower<ThingsSolunarCadencePower>())
        {
            await PowerCmd.Apply<ThingsSolunarCadencePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                ThingsSolunarCadencePower.IgniteInterval,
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
            bg.SetSyzygyCoronaStacks(Creature.GetPower<ThingsSyzygyCoronaPower>()?.Amount ?? 1);
            bg.AlignStageAndPlayers();

            if (!_convergenceAlreadyPlayed)
            {
                _convergenceAlreadyPlayed = true;
                bg.BeginEclipseConvergence(durationSec: 2.8f);
                if (TestMode.IsOff && CombatState.IsLiveCombat())
                    SfxCmd.Play(EclipseConvergeSfx);
                SunAndMoonBossMusicController.RequestPhase(
                    SunAndMoonBossMusicController.BossPhase.SyzygyHold,
                    immediate: true,
                    crossfadeSec: 0.50f);
                await WaitLiveAsync(1.85f);
                if (TestMode.IsOff && CombatState.IsLiveCombat())
                    bg.TriggerConvergenceAudioDuck(0.24f);
                await WaitLiveAsync(0.25f);
                if (TestMode.IsOff && CombatState.IsLiveCombat())
                {
                    bg.TriggerDiamondFlash(0.55f, 0.34f);
                }
                SunAndMoonBossMusicController.RequestPhase(
                    SunAndMoonBossMusicController.BossPhase.Eclipse,
                    immediate: true,
                    crossfadeSec: 0.045f);
            }
            else if (SunAndMoonBossMusicController.CurrentPhase != SunAndMoonBossMusicController.BossPhase.Eclipse)
            {
                SunAndMoonBossMusicController.RequestPhase(
                    SunAndMoonBossMusicController.BossPhase.Eclipse,
                    immediate: true,
                    crossfadeSec: 0.25f);
            }
        }
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature == Creature && delta < 0m && Creature.IsAlive)
        {
            float hitScale = Math.Clamp(0.76f + MathF.Sqrt((float)Math.Abs(delta)) * 0.10f, 0.80f, 1.35f);
            NSunAndMoonBossBackground.Current?.PlayEclipseHurt(hitScale);
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && Creature.IsAlive && NSunAndMoonBossBackground.Current is { } bg)
        {
            if (string.Equals(NextMove?.Id, DiamondRingMoveId, StringComparison.Ordinal))
            {
                bg.SetEclipseMeltActive(false);
                bg.SetDiamondRingState(true, luminance: 1.85f, transitionSpeed: 1.30f);
            }
            else if (string.Equals(NextMove?.Id, CoronalMeltMoveId, StringComparison.Ordinal))
            {
                bg.SetDiamondRingState(false);
                bg.SetEclipseMeltActive(true, burstParticles: false);
            }
            else
            {
                bg.SetDiamondRingState(false);
                bg.SetEclipseMeltActive(false);
            }
        }
        return Task.CompletedTask;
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
        _isExecutingDiamondRing = false;

        NEclipseNameplateController.NotifyBossDying(Creature);
        ModMusicPolicy.UpdateParameter(SunAndMoonBossMusicController.ProgressParameter, 5f);

        bool isLive = TestMode.IsOff && CombatState != null && CombatState.IsLiveCombat();
        bool skipChoreographyWaits = !isLive
            || NonInteractiveMode.IsActive
            || SaveManager.Instance?.PrefsSave?.FastMode == FastModeType.Instant;

        if (NSunAndMoonBossBackground.Current is { } bg && GodotObject.IsInstanceValid(bg))
        {
            // Beat 1 (0.00s): Begin 4.2s death finale shudder & resonant crack.
            bg.BeginEclipseDeathBurst(durationSec: 4.2f);

            if (skipChoreographyWaits)
            {
                // Instant / non-interactive mode: skip waits cleanly without stacking all 4 beat SFX on frame 0.
                if (isLive)
                    SfxCmd.Play(DeathSfx);
                return;
            }

            SfxCmd.Play(TotalityDescentSfx);

            // CombatManager.Instance.IsEnding is already true when the final living boss dies, so death
            // choreography waits must pass ignoreCombatEnd: true (while still respecting Instant/TestMode).
            await WaitLiveAsync(0.55f, ignoreCombatEnd: true);
            if (!GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
                return;

            // Beat 2 (0.55s): Unbinding tear — blazing beam burst + celestial chime.
            SfxCmd.Play(EclipseTotalitySfx);
            SfxCmd.Play(EclipseConvergeSfx);

            await WaitLiveAsync(1.75f, ignoreCombatEnd: true);
            if (!GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
                return;

            // Beat 4 (2.30s): Serene twin sinking into the ocean — deep descending release.
            SfxCmd.Play(DeathSfx);

            // Hand off into Victory/Rewards at 3.85s as the sky resolves into Beat 5 morning dawn.
            await WaitLiveAsync(1.55f, ignoreCombatEnd: true);
        }
        else if (isLive)
        {
            SfxCmd.Play(DeathSfx);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var totalityDescent = new MoveState(
            TotalityDescentMoveId,
            TotalityDescentMove,
            new SingleAttackIntent(TotalityDescentDamage),
            new DebuffIntent(),
            new StatusIntent(2),
            new BuffIntent());

        var coronalMelt = new MoveState(
            CoronalMeltMoveId,
            CoronalMeltMove,
            new DefendIntent(),
            new DebuffIntent(),
            new BuffIntent());

        var coronalMaelstrom = new MoveState(
            CoronalMaelstromMoveId,
            CoronalMaelstromMove,
            new MultiAttackIntent(CoronalMaelstromDamage, CoronalMaelstromHitCount),
            new StatusIntent(2),
            new BuffIntent());

        var diamondRing = new MoveState(
            DiamondRingMoveId,
            DiamondRingMove,
            new MultiAttackIntent(DiamondRingBaseDamage, DiamondRingHitCount));

        totalityDescent.FollowUpState = coronalMelt;
        coronalMelt.FollowUpState = coronalMaelstrom;
        coronalMaelstrom.FollowUpState = diamondRing;
        diamondRing.FollowUpState = coronalMelt;

        return new MonsterMoveStateMachine(
            [totalityDescent, coronalMelt, coronalMaelstrom, diamondRing],
            totalityDescent);
    }

    private async Task TotalityDescentMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetDiamondRingState(false);
            bg.SetEclipseMeltActive(false);
            bg.PulseEclipseCast(1.58f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(TotalityDescentSfx);

        await WaitLiveAsync(0.35f);

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            NSunAndMoonCelestialVfx.SpawnBeamToTargets(isSun: false, isEclipse: true, targets, CelestialBeamStyle.EclipseUmbral);

        await DamageCmd.Attack(TotalityDescentDamage)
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

            List<Creature> alivePlayers = targets.Where(t => t.IsAlive && t.Player != null).ToList();
            if (alivePlayers.Count > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsTidalDrenchCard>(
                    alivePlayers, PileType.Discard, 1, null, CardPilePosition.Bottom);
                await CardPileCmd.AddToCombatAndPreview<ThingsSunstrokeCard>(
                    alivePlayers, PileType.Discard, 1, null, CardPilePosition.Bottom);
            }

            await AdvanceSyzygyAsync(1);
        }
    }

    private async Task CoronalMeltMove(IReadOnlyList<Creature> targets)
    {
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetDiamondRingState(false);
            bg.SetEclipseMeltActive(true, burstParticles: true);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(CoronalMeltSfx);

        await WaitLiveAsync(0.42f);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.GainBlock(Creature, CoronalMeltBlock, ValueProp.Move, null);
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, CoronalMeltStrength, Creature, null);

        if (Creature.GetPower<ThingsSyzygyCoronaPower>() is { } syzygy)
        {
            syzygy.QueueBonusMelt(CoronalMeltBonusCards);
        }

        await WaitLiveAsync(0.35f);
    }

    private async Task CoronalMaelstromMove(IReadOnlyList<Creature> targets)
    {
        int hitCount = CoronalMaelstromHitCount;
        if (NSunAndMoonBossBackground.Current is { } bg)
        {
            bg.SetEclipseMeltActive(false);
            bg.SetDiamondRingState(false);
            bg.BeginEclipseMaelstrom(surgeInDurationSec: 0.85f);
        }

        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(CoronalMaelstromSfx);

        try
        {
            await WaitLiveAsync(0.82f);

            int hitIdx = 0;
            await DamageCmd.Attack(CoronalMaelstromDamage)
                .WithHitCount(hitCount)
                .FromMonster(this)
                .WithNoAttackerAnim()
                .AfterAttackerAnim(async () =>
                {
                    int current = hitIdx++;
                    NSunAndMoonBossBackground.Current?.PulseEclipseMaelstromHit(current, hitCount);
                    if (current > 0 && current % 4 == 0 && TestMode.IsOff && CombatState.IsLiveCombat())
                        SfxCmd.Play(CoronalMaelstromSfx);
                    await WaitLiveAsync(current == 0 ? 0.04f : 0.095f);
                })
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                List<Creature> alivePlayers = targets.Where(t => t.IsAlive && t.Player != null).ToList();
                if (alivePlayers.Count > 0)
                {
                    await CardPileCmd.AddToCombatAndPreview<ThingsTidalDrenchCard>(
                        alivePlayers, PileType.Discard, 1, null, CardPilePosition.Bottom);
                    await CardPileCmd.AddToCombatAndPreview<ThingsSunstrokeCard>(
                        alivePlayers, PileType.Discard, 1, null, CardPilePosition.Bottom);
                }

                await AdvanceSyzygyAsync(1);
                await WaitLiveAsync(0.55f);
            }
        }
        finally
        {
            NSunAndMoonBossBackground.Current?.BeginEclipseMaelstromEnd(durationSec: 1.45f);
        }
    }

    private async Task DiamondRingMove(IReadOnlyList<Creature> targets)
    {
        _isExecutingDiamondRing = true;
        try
        {
            if (NSunAndMoonBossBackground.Current is { } bg)
            {
                bg.SetEclipseMeltActive(false);
                bg.SetDiamondRingState(true, luminance: 2.75f, transitionSpeed: 3.1f);
            }

            if (TestMode.IsOff && CombatState.IsLiveCombat())
                SfxCmd.Play(DiamondRingCastSfx);

            await WaitLiveAsync(0.55f);

            NSunAndMoonBossBackground.Current?.PulseDiamondRingStrike(3.15f);
            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                NSunAndMoonBossBackground.Current?.TriggerDiamondFlash(0.46f, 0.28f);
                NSunAndMoonCelestialVfx.SpawnBeamToTargets(
                    isSun: false,
                    isEclipse: true,
                    targets,
                    CelestialBeamStyle.DiamondRingSlash,
                    useDiamondJewelOrigin: true);
                SfxCmd.Play(DiamondRingHitSfx);
                await WaitLiveAsync(0.06f);
            }

            await DamageCmd.Attack(DiamondRingBaseDamage)
                .WithHitCount(DiamondRingHitCount)
                .FromMonster(this)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(null);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                NSunAndMoonBossBackground.Current?.PulseDiamondRingStrike(2.90f);
                await WaitLiveAsync(0.42f);

                if (Creature.GetPower<ThingsSyzygyCoronaPower>() is { } syzygy)
                {
                    syzygy.SetSyzygyStacks(1, flash: true);
                }
                NSunAndMoonBossBackground.Current?.SetDiamondRingState(false, luminance: 1.0f, transitionSpeed: 1.35f);
            }
        }
        finally
        {
            _isExecutingDiamondRing = false;
        }
    }

    private async Task AdvanceSyzygyAsync(int delta)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (Creature.GetPower<ThingsSyzygyCoronaPower>() is { } syzygy)
        {
            int next = Math.Clamp(syzygy.Amount + delta, 1, MaxSyzygyStacks);
            syzygy.SetSyzygyStacks(next, flash: true);
        }
        else
        {
            await PowerCmd.Apply<ThingsSyzygyCoronaPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                Math.Clamp(delta, 1, MaxSyzygyStacks),
                Creature,
                null);
        }
    }

    private async Task WaitLiveAsync(float seconds, bool ignoreCombatEnd = false)
    {
        if (TestMode.IsOn || CombatState == null || !CombatState.IsLiveCombat() || seconds <= 0f)
            return;
        await Cmd.Wait(seconds, ignoreCombatEnd);
    }
}
