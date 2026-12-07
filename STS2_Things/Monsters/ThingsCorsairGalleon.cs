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
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 铁帆海盗船 (Ironclad Corsair) — Act 3「征程」Train Elite #3 main hull floating outside
/// the ruined coastal carriage beyond the rear mahogany sill.
/// - Starts with two permanently severable zip-line anchors (<see cref="ThingsCorsairZipline"/>) tracked by
///   <see cref="ThingsCorsairLinesPower"/> (<c>2 -> 1 -> 0</c>, never auto-removed at <c>0</c>).
/// - Capped boarding waves: each surviving anchor dispatches 1 distinct automaton drawn from a
///   deterministic 5-variant shuffle bag (<see cref="RunRng"/> <c>MonsterAi</c>), up to
///   <see cref="MaxLivingBots"/> (3) living <see cref="ThingsCorsairBotBase"/> units simultaneously
///   (aligned with vanilla <c>Fabricator</c>). <see cref="SpawnDebugBotOnLaneAsync"/> remains uncapped
///   for debug/preview placement across <c>bot_1..bot_10</c> and overflow carpet fanning.
/// - Severing both anchors permanently strips ALL Block, applies <see cref="AllLinesSeveredVulnerable"/> (2)
///   stacks of native <see cref="VulnerablePower"/>, immediately interrupts current intent into
///   <c>ADRIFT_REEL</c> (<see cref="StunIntent"/>), and then transitions into Fury mode
///   (<c>FURY_BROADSIDE</c> &lt;-&gt; <c>CANNON_WALL</c>).
/// - Sinking the ship immediately force-kills every surviving anchor and pirate bot (with powderkeg
///   back-blast suppressed for a clean victory).
/// </summary>
public sealed class ThingsCorsairGalleon : ThingsSpineMonster
{
    public enum CorsairBotVariant
    {
        Cutlass = 0,
        Gunner = 1,
        Powderkeg = 2,
        Bulwark = 3,
        Bosun = 4,
    }

    public const string BoardingOrderMoveId = "BOARDING_ORDER";
    public const string BroadsideVolleyMoveId = "BROADSIDE_VOLLEY";
    public const string RiggingBoardMoveId = "RIGGING_BOARD";
    public const string AdriftReelMoveId = "ADRIFT_REEL";
    public const string FuryBroadsideMoveId = "FURY_BROADSIDE";
    public const string CannonWallMoveId = "CANNON_WALL";
    public const string PostBoardingBranchId = "POST_BOARDING_BRANCH";
    public const string PostBroadsideBranchId = "POST_BROADSIDE_BRANCH";

    public const string SummonTrigger = "Summon";
    public const string AttackRapidTrigger = "AttackRapid";
    public const string StunEnterTrigger = "StunEnter";
    public const string StunRecoverTrigger = "StunRecover";

    public const int InitialLineCount = 2;
    public const int MaxLivingBots = 3;
    public const int AllLinesSeveredVulnerable = 2;

    public const int BaseMinInitialHp = 268;
    public const int AscensionMinInitialHp = 290;
    public const int BaseMaxInitialHp = 284;
    public const int AscensionMaxInitialHp = 308;

    public const int BaseBoardingShotDamage = 20;
    public const int AscensionBoardingShotDamage = 23;

    public const int BaseBroadsideDamage = 8;
    public const int AscensionBroadsideDamage = 9;
    public const int BroadsideHits = 3;

    public const int BaseRiggingBlock = 16;
    public const int AscensionRiggingBlock = 20;

    public const int BaseFuryBroadsideDamage = 6;
    public const int AscensionFuryBroadsideDamage = 7;
    public const int FuryBroadsideHits = 4;
    public const int FuryBroadsideStrength = 2;

    public const int BaseCannonWallDamage = 24;
    public const int AscensionCannonWallDamage = 28;
    public const int BaseCannonWallBlock = 18;
    public const int AscensionCannonWallBlock = 22;

    // Exact V2 Spine clip cue timings (FinishMotion reads real track end when skeleton is mounted).
    private const float SummonWhistleCue = 0.36f;
    private const float SummonDuration = 1.20f;
    private const float AttackContact = 0.36f;
    private const float AttackDuration = 1.30f;
    private const float AttackRapidContact = 0.25f;
    private const float AttackRapidDuration = 1.55f;
    private const float StunEnterSnap = 0.32f;
    private const float StunEnterDuration = 0.78f;
    private const float StunRecoverSnap = 0.36f;
    private const float StunRecoverDuration = 0.75f;

    // Verified vanilla FMOD event paths
    private const string WhistleSummonSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";
    private const string CannonFireSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_heavy_attack";
    private const string BroadsideBlastSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_flamethrower";
    private const string RiggingBlockSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";
    private const string CableSnapSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string ReelingStunSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_stun";

    private static readonly StringName MethodUpdateCreatureNavigation = "UpdateCreatureNavigation";

    private static readonly CorsairBotVariant[] AllBotVariants =
    [
        CorsairBotVariant.Cutlass,
        CorsairBotVariant.Gunner,
        CorsairBotVariant.Powderkeg,
        CorsairBotVariant.Bulwark,
        CorsairBotVariant.Bosun,
    ];

    private bool[] _laneSevered = new bool[InitialLineCount];
    private List<CorsairBotVariant> _variantBag = new(5);
    private CorsairBotVariant? _lastDrawnVariant;
    private bool _isReelingStunned;
    private bool _inFuryMode;
    private bool _allLinesSeveredTriggered;
    private bool _shipSinking;
    private bool _nextBoardingIsRigging = true;
    private int _overflowCount;

    private MoveState? _boardingOrderState;
    private MoveState? _broadsideVolleyState;
    private MoveState? _riggingBoardState;
    private MoveState? _adriftReelState;
    private MoveState? _furyBroadsideState;
    private MoveState? _cannonWallState;

    protected override string AssetSlug => "corsair_galleon";

    public bool IsReelingStunned => _isReelingStunned;

    public bool InFuryMode => _inFuryMode;

    public bool AllLinesSeveredTriggered => _allLinesSeveredTriggered;

    public int OverflowSpawnCount => _overflowCount;

    public int SurvivingLineCount => CountLivingAnchors();

    internal bool IgNextBoardingIsRigging => _nextBoardingIsRigging;

    public bool IsLaneSevered(int laneIndex)
        => (uint)laneIndex < InitialLineCount && _laneSevered[laneIndex];

    public override bool CanChangeScale => false;

    public override bool ShouldFadeAfterDeath => false;

    public override float HpBarSizeReduction => 12f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => CannonFireSfx;

    protected override string CastSfx => WhistleSummonSfx;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_die";

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public int BoardingShotDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBoardingShotDamage, BaseBoardingShotDamage);

    public int BroadsideDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionBroadsideDamage, BaseBroadsideDamage);

    public int RiggingBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionRiggingBlock, BaseRiggingBlock);

    public int FuryBroadsideDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionFuryBroadsideDamage, BaseFuryBroadsideDamage);

    public int CannonWallDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionCannonWallDamage, BaseCannonWallDamage);

    public int CannonWallBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionCannonWallBlock, BaseCannonWallBlock);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsCorsairLinesPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsVolatileKegPower>().ResolvedBigIconPath,
        ModelDb.Power<VulnerablePower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<MinionPower>().ResolvedBigIconPath,
    ]).Distinct();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _laneSevered = [.. _laneSevered];
        _variantBag = [.. _variantBag];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _laneSevered = new bool[InitialLineCount];
        _variantBag = new List<CorsairBotVariant>(5);
        _lastDrawnVariant = null;
        _isReelingStunned = false;
        _inFuryMode = false;
        _allLinesSeveredTriggered = false;
        _shipSinking = false;
        _nextBoardingIsRigging = true;
        _overflowCount = 0;
        _boardingOrderState = null;
        _broadsideVolleyState = null;
        _riggingBoardState = null;
        _adriftReelState = null;
        _furyBroadsideState = null;
        _cannonWallState = null;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<ThingsCorsairLinesPower>())
        {
            await PowerCmd.Apply<ThingsCorsairLinesPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                InitialLineCount,
                Creature,
                null);
        }

        if (Creature != null)
        {
            NCorsairZiplineCable? cable = NCorsairZiplineCable.EnsureAttached(Creature);
            if (cable != null)
            {
                for (int lane = 0; lane < InitialLineCount; lane++)
                {
                    if (_laneSevered[lane])
                        cable.SetLaneSnappedImmediate(lane);
                }
                cable.EnforceCombatZOrder();
            }
        }
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleLoop = new AnimState("idle_loop", isLooping: true);
        var idleReeling = new AnimState("idle_reeling", isLooping: true);

        var attack = new AnimState("attack") { NextState = idleLoop };
        var attackRapid = new AnimState("attack_rapid") { NextState = idleLoop };
        var summon = new AnimState("summon") { NextState = idleLoop };
        var cast = new AnimState("cast") { NextState = idleLoop };
        var powerUp = new AnimState("power_up") { NextState = idleLoop };
        var stunEnter = new AnimState("stun_enter") { NextState = idleReeling };
        var stunRecover = new AnimState("stun_recover") { NextState = idleLoop };
        var hurtNormal = new AnimState("hurt") { NextState = idleLoop };
        var hurtReeling = new AnimState("hurt") { NextState = idleReeling };
        var revive = new AnimState("revive") { NextState = idleLoop };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(_isReelingStunned ? idleReeling : idleLoop, controller);

        animator.AddAnyState(CreatureAnimator.idleTrigger, idleLoop, () => !_isReelingStunned);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleReeling, () => _isReelingStunned);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(AttackRapidTrigger, attackRapid);
        animator.AddAnyState(SummonTrigger, summon);
        animator.AddAnyState(CreatureAnimator.castTrigger, cast);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(StunEnterTrigger, stunEnter);
        animator.AddAnyState(StunRecoverTrigger, stunRecover);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtNormal, () => !_isReelingStunned);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtReeling, () => _isReelingStunned);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);

        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        _isReelingStunned = id is "idle_reeling" or "stun_enter";
    }

    public void RefreshDynamicIntents()
    {
        if (Creature != null && Creature.IsAlive && TestMode.IsOff)
        {
            RefreshMonsterIntentsUi(Creature);
        }
    }

    /// <summary>
    /// Draws <paramref name="count"/> guaranteed-distinct bot variants from the deterministic 5-variant
    /// shuffle bag (<see cref="RunRng"/> <c>MonsterAi</c>; fallback <c>0</c> when null).
    /// </summary>
    public List<CorsairBotVariant> DrawDistinctWaveVariants(int count)
    {
        int target = Math.Clamp(count, 0, AllBotVariants.Length);
        var picked = new List<CorsairBotVariant>(target);
        var seenInWave = new HashSet<CorsairBotVariant>();

        for (int i = 0; i < target; i++)
        {
            if (_variantBag.Count == 0)
            {
                RefillVariantBag(avoidFirst: seenInWave.Count > 0 ? picked[0] : _lastDrawnVariant);
            }

            int pickIdx = 0;
            while (pickIdx < _variantBag.Count && seenInWave.Contains(_variantBag[pickIdx]))
            {
                pickIdx++;
            }

            if (pickIdx >= _variantBag.Count)
            {
                // Safety fallback (unreachable for target <= 5 when bag refills with all 5 distinct values).
                RefillVariantBag(avoidFirst: picked[0]);
                pickIdx = _variantBag.FindIndex(v => !seenInWave.Contains(v));
                if (pickIdx < 0)
                    pickIdx = 0;
            }

            CorsairBotVariant chosen = _variantBag[pickIdx];
            _variantBag.RemoveAt(pickIdx);
            seenInWave.Add(chosen);
            picked.Add(chosen);
            _lastDrawnVariant = chosen;
        }

        return picked;
    }

    /// <summary>
    /// Dispatches one distinct pirate automaton per surviving <see cref="ThingsCorsairZipline"/> anchor,
    /// capped at <see cref="MaxLivingBots"/> (3) living <see cref="ThingsCorsairBotBase"/> units
    /// simultaneously, sliding them concurrently down their live catenary cables onto the burgundy carpet.
    /// Returns <c>0</c> immediately when no slots remain so <c>BOARDING_ORDER</c> damage and
    /// <c>RIGGING_BOARD</c> Block never stall.
    /// </summary>
    public async Task<int> SummonWaveAsync(PlayerChoiceContext choiceContext, bool skipSlideTween = false)
    {
        if (Creature == null || Creature.IsDead || CombatState == null || _shipSinking ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return 0;
        }

        List<(Creature Creature, int LaneIndex)> liveAnchors = GetLivingAnchorsOrdered();
        if (liveAnchors.Count == 0)
            return 0;

        int livingBots = CombatState.Enemies.Count(c => c.IsAlive && c.Monster is ThingsCorsairBotBase);
        int slotsAvailable = Math.Max(0, MaxLivingBots - livingBots);
        int spawnCount = Math.Min(liveAnchors.Count, slotsAvailable);
        if (spawnCount <= 0)
            return 0;

        NCorsairZiplineCable? cable = NCorsairZiplineCable.EnsureAttached(Creature) ?? NCorsairZiplineCable.Active;
        for (int i = 0; i < spawnCount; i++)
        {
            Creature anchorCreature = liveAnchors[i].Creature;
            if (anchorCreature.IsAlive)
                await CreatureCmd.TriggerAnim(anchorCreature, SummonTrigger, 0f);
        }

        List<CorsairBotVariant> variants = DrawDistinctWaveVariants(spawnCount);
        var slideQueue = new List<(ThingsCorsairBotBase Bot, int Lane, Vector2 LandingGlobal)>(variants.Count);

        for (int i = 0; i < spawnCount && i < variants.Count; i++)
        {
            if (!Creature.IsAlive || _shipSinking || CombatManager.Instance.IsOverOrEnding)
                break;

            int lane = liveAnchors[i].LaneIndex;
            ThingsCorsairBotBase bot = CreateBotInstance(variants[i]);
            (Creature? added, Vector2 landingGlobal) = await AddBotToBoardAsync(choiceContext, bot, cable, lane);
            if (added != null && added.IsAlive)
            {
                slideQueue.Add((bot, lane, landingGlobal));
            }
        }

        if (slideQueue.Count > 0)
        {
            if (slideQueue.Count == 1 || skipSlideTween)
            {
                for (int i = 0; i < slideQueue.Count; i++)
                {
                    await slideQueue[i].Bot.PlayZiplineSlideEntranceAsync(
                        cable,
                        slideQueue[i].Lane,
                        slideQueue[i].LandingGlobal,
                        skipSlideTween);
                }
            }
            else
            {
                var slideTasks = new List<Task>(slideQueue.Count);
                for (int i = 0; i < slideQueue.Count; i++)
                {
                    (ThingsCorsairBotBase bot, int lane, Vector2 landing) = slideQueue[i];
                    float stagger = i * 0.09f;
                    slideTasks.Add(PlayStaggeredSlideAsync(bot, cable, lane, landing, stagger));
                }
                await Task.WhenAll(slideTasks);
            }

            cable?.EnforceCombatZOrder();
            if (TestMode.IsOff && NCombatRoom.Instance is { } room && GodotObject.IsInstanceValid(room) &&
                room.HasMethod(MethodUpdateCreatureNavigation))
            {
                room.Call(MethodUpdateCreatureNavigation);
            }
        }

        return slideQueue.Count;
    }

    /// <summary>
    /// Deterministic single-bot spawn helper for behavior probes &amp; GIF renderers (supports overflow
    /// positioning and showcasing every concrete bot variant on a chosen zip-line lane).
    /// </summary>
    public async Task<Creature?> SpawnDebugBotOnLaneAsync(
        PlayerChoiceContext choiceContext,
        ThingsCorsairBotBase bot,
        int laneIndex,
        bool skipSlideTween = false)
    {
        if (Creature == null || Creature.IsDead || CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return null;

        int clampedLane = Math.Clamp(laneIndex, 0, InitialLineCount - 1);
        NCorsairZiplineCable? cable = NCorsairZiplineCable.EnsureAttached(Creature) ?? NCorsairZiplineCable.Active;
        (Creature? added, Vector2 landingGlobal) = await AddBotToBoardAsync(choiceContext, bot, cable, clampedLane);
        if (added == null)
            return null;

        if (added.IsAlive)
        {
            await bot.PlayZiplineSlideEntranceAsync(cable, clampedLane, landingGlobal, skipSlideTween);
        }

        cable?.EnforceCombatZOrder();
        if (TestMode.IsOff && NCombatRoom.Instance is { } room && GodotObject.IsInstanceValid(room) &&
            room.HasMethod(MethodUpdateCreatureNavigation))
        {
            room.Call(MethodUpdateCreatureNavigation);
        }

        return added;
    }

    /// <summary>
    /// Permanently severs <paramref name="laneIndex"/> when its <see cref="ThingsCorsairZipline"/>
    /// anchor dies. When the final surviving anchor snaps, immediately strips all Block, applies
    /// <see cref="AllLinesSeveredVulnerable"/> stacks of native <see cref="VulnerablePower"/>, plays
    /// <c>stun_enter -&gt; idle_reeling</c>, and flips overhead intent live to <c>ADRIFT_REEL</c>.
    /// </summary>
    public async Task OnZiplineAnchorDiedAsync(PlayerChoiceContext choiceContext, int laneIndex)
    {
        int clampedLane = Math.Clamp(laneIndex, 0, InitialLineCount - 1);
        _laneSevered[clampedLane] = true;

        NCorsairZiplineCable? cable = NCorsairZiplineCable.Active
            ?? (Creature != null ? NCorsairZiplineCable.EnsureAttached(Creature) : null);
        if (cable != null)
        {
            Vector2 snapGlobal = cable.SnapLane(clampedLane);
            NCorsairBattleVfx.PlayCableSnapBurst(snapGlobal);
        }

        SfxCmd.Play(CableSnapSfx);

        if (Creature == null || Creature.IsDead || CombatState == null || _shipSinking ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int remaining = CountLivingAnchors();
        if (Creature.GetPower<ThingsCorsairLinesPower>() is { } linesPower)
        {
            await linesPower.SyncLinesAsync(choiceContext, remaining);
        }

        if (remaining > 0 || _allLinesSeveredTriggered || !Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _allLinesSeveredTriggered = true;
        _isReelingStunned = true;
        _inFuryMode = true;

        if (Creature.Block > 0)
        {
            await LoseBlock(choiceContext, Creature, Creature.Block, Creature);
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        bool hadVulnerable = Creature.HasPower<VulnerablePower>();
        bool duringEnemyTurn = CombatState.CurrentSide == CombatSide.Enemy;
        VulnerablePower? selfVuln = await PowerCmd.Apply<VulnerablePower>(
            choiceContext,
            Creature,
            AllLinesSeveredVulnerable,
            Creature,
            null);
        if (duringEnemyTurn && !hadVulnerable && selfVuln != null)
        {
            selfVuln.SkipNextDurationTick = true;
        }

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        SfxCmd.Play(ReelingStunSfx);
        if (TestMode.IsOff)
        {
            NGame.Instance?.ScreenShake(ShakeStrength.Medium, ShakeDuration.Short);
        }

        await BeginMotion(StunEnterTrigger, "stun_enter", StunEnterSnap);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (_adriftReelState != null)
        {
            SetMoveImmediate(_adriftReelState, forceTransition: true);
            RefreshDynamicIntents();
        }

        Creature.GetPower<ThingsCorsairLinesPower>()?.RefreshDisplay();
        await FinishMotion("stun_enter", StunEnterDuration);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        _boardingOrderState = new MoveState(
            BoardingOrderMoveId,
            BoardingOrderMove,
            new SummonIntent(),
            new SingleAttackIntent(BoardingShotDamage));

        _broadsideVolleyState = new MoveState(
            BroadsideVolleyMoveId,
            BroadsideVolleyMove,
            new MultiAttackIntent(BroadsideDamage, BroadsideHits));

        _riggingBoardState = new MoveState(
            RiggingBoardMoveId,
            RiggingBoardMove,
            new SummonIntent(),
            new DefendIntent());

        _adriftReelState = new MoveState(
            AdriftReelMoveId,
            AdriftReelMove,
            new StunIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
        };

        _furyBroadsideState = new MoveState(
            FuryBroadsideMoveId,
            FuryBroadsideMove,
            new MultiAttackIntent(FuryBroadsideDamage, FuryBroadsideHits),
            new BuffIntent());

        _cannonWallState = new MoveState(
            CannonWallMoveId,
            CannonWallMove,
            new SingleAttackIntent(CannonWallDamage),
            new DefendIntent());

        var postBoardingBranch = new ConditionalBranchState(PostBoardingBranchId);
        postBoardingBranch.AddState(_broadsideVolleyState, () => SurvivingLineCount > 0);
        postBoardingBranch.AddState(_furyBroadsideState, () => SurvivingLineCount <= 0);

        var postBroadsideBranch = new ConditionalBranchState(PostBroadsideBranchId);
        postBroadsideBranch.AddState(_furyBroadsideState, () => SurvivingLineCount <= 0);
        postBroadsideBranch.AddState(_riggingBoardState, () => SurvivingLineCount > 0 && _nextBoardingIsRigging);
        postBroadsideBranch.AddState(_boardingOrderState, () => SurvivingLineCount > 0 && !_nextBoardingIsRigging);

        _boardingOrderState.FollowUpState = postBoardingBranch;
        _riggingBoardState.FollowUpState = postBoardingBranch;
        _broadsideVolleyState.FollowUpState = postBroadsideBranch;
        _adriftReelState.FollowUpState = _furyBroadsideState;
        _furyBroadsideState.FollowUpState = _cannonWallState;
        _cannonWallState.FollowUpState = _furyBroadsideState;

        return new MonsterMoveStateMachine(
            [
                _boardingOrderState,
                _broadsideVolleyState,
                _riggingBoardState,
                _adriftReelState,
                _furyBroadsideState,
                _cannonWallState,
                postBoardingBranch,
                postBroadsideBranch,
            ],
            _boardingOrderState);
    }

    private async Task BoardingOrderMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _nextBoardingIsRigging = true;
        SfxCmd.Play(WhistleSummonSfx);
        await BeginMotion(SummonTrigger, "summon", SummonWhistleCue);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && SurvivingLineCount > 0)
        {
            await SummonWaveAsync(new ThrowingPlayerChoiceContext());
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await DamageCmd.Attack(BoardingShotDamage)
                .FromMonster(this)
                .WithNoAttackerAnim()
                .WithAttackerFx(null, CannonFireSfx)
                .WithHitFx("vfx/vfx_attack_blunt", CannonFireSfx)
                .WithHitVfxNode(target =>
                {
                    FireBroadsideShotVfx(1, target);
                    return NCorsairBattleVfx.CreateCannonImpact(target);
                })
                .Execute(null);
        }

        await FinishMotion("summon", SummonDuration);
    }

    private async Task BroadsideVolleyMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        int shotCounter = 0;
        await DamageCmd.Attack(BroadsideDamage)
            .WithHitCount(BroadsideHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, BroadsideBlastSfx)
            .WithHitFx("vfx/vfx_attack_blunt", CannonFireSfx)
            .WithHitVfxNode(target =>
            {
                int muzzleIdx = shotCounter++ % 3;
                FireBroadsideShotVfx(muzzleIdx, target);
                return NCorsairBattleVfx.CreateCannonImpact(target);
            })
            .Execute(null);

        await FinishMotion("attack", AttackDuration);
    }

    private async Task RiggingBoardMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        _nextBoardingIsRigging = false;
        SfxCmd.Play(WhistleSummonSfx);
        await BeginMotion(SummonTrigger, "summon", SummonWhistleCue);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && SurvivingLineCount > 0)
        {
            await SummonWaveAsync(new ThrowingPlayerChoiceContext());
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(RiggingBlockSfx);
            await CreatureCmd.GainBlock(Creature, RiggingBlock, ValueProp.Move, null);
        }

        await FinishMotion("summon", SummonDuration);
    }

    private async Task AdriftReelMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        SfxCmd.Play(RiggingBlockSfx);
        await BeginMotion(StunRecoverTrigger, "stun_recover", StunRecoverSnap);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            _isReelingStunned = false;
            _inFuryMode = true;
            Creature.GetPower<ThingsCorsairLinesPower>()?.RefreshDisplay();
            RefreshDynamicIntents();
        }

        await FinishMotion("stun_recover", StunRecoverDuration);
        await WaitForCombatBeatAsync(0.14f);
    }

    private async Task FuryBroadsideMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        int shotCounter = 0;
        await DamageCmd.Attack(FuryBroadsideDamage)
            .WithHitCount(FuryBroadsideHits)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(AttackRapidTrigger, "attack_rapid", AttackRapidContact))
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, BroadsideBlastSfx)
            .WithHitFx("vfx/vfx_attack_blunt", CannonFireSfx)
            .WithHitVfxNode(target =>
            {
                int muzzleIdx = shotCounter++ % 3;
                FireBroadsideShotVfx(muzzleIdx, target);
                return NCorsairBattleVfx.CreateCannonImpact(target);
            })
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                FuryBroadsideStrength,
                Creature,
                null);
        }

        await FinishMotion("attack_rapid", AttackRapidDuration);
    }

    private async Task CannonWallMove(IReadOnlyList<Creature> targets)
    {
        if (Creature == null || Creature.IsDead)
            return;

        await DamageCmd.Attack(CannonWallDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, CannonFireSfx)
            .WithHitFx("vfx/vfx_attack_blunt", BroadsideBlastSfx)
            .WithHitVfxNode(target =>
            {
                FireBroadsideShotVfx(0, target);
                FireBroadsideShotVfx(2, target);
                return NCorsairBattleVfx.CreateCannonImpact(target);
            })
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(RiggingBlockSfx);
            await CreatureCmd.GainBlock(Creature, CannonWallBlock, ValueProp.Move, null);
        }

        await FinishMotion("attack", AttackDuration);
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (creature != Creature || wasRemovalPrevented || creature.IsAlive || _shipSinking)
            return;

        _shipSinking = true;

        NCorsairZiplineCable? cable = NCorsairZiplineCable.Active;
        if (cable != null)
        {
            for (int lane = 0; lane < InitialLineCount; lane++)
            {
                if (!cable.IsLaneSnapped(lane))
                {
                    _laneSevered[lane] = true;
                    cable.SnapLane(lane);
                }
            }
        }

        if (CombatState == null)
            return;

        List<Creature> survivors = CombatState.Enemies
            .Where(e => e.IsAlive && e != Creature &&
                        (e.Monster is ThingsCorsairZipline || e.Monster is ThingsCorsairBotBase))
            .ToList();

        // Suppress powderkeg back-blast on ALL surviving keg bots before executing kills
        // so sinking the ship triggers a crisp, immediate victory without post-mortem chains.
        foreach (Creature survivor in survivors)
        {
            if (survivor.Monster is ThingsCorsairPowderBot powderBot)
                powderBot.SuppressBackblast = true;
        }

        foreach (Creature survivor in survivors)
        {
            if (survivor.IsAlive)
                await CreatureCmd.Kill(survivor, force: true);
        }
    }

    private static readonly string[] Lane0PreferredSlots =
    [
        "bot_1", "bot_3", "bot_6", "bot_7", "bot_4", "bot_2", "bot_8", "bot_5", "bot_9", "bot_10",
    ];

    private static readonly string[] Lane1PreferredSlots =
    [
        "bot_2", "bot_5", "bot_9", "bot_8", "bot_10", "bot_4", "bot_1", "bot_7", "bot_3", "bot_6",
    ];

    private async Task<(Creature? Added, Vector2 LandingGlobal)> AddBotToBoardAsync(
        PlayerChoiceContext choiceContext,
        ThingsCorsairBotBase bot,
        NCorsairZiplineCable? cable,
        int laneIndex = 0)
    {
        if (CombatState == null || Creature == null || Creature.IsDead)
            return (null, Vector2.Zero);

        string? slot = ResolveNextBotSlot(laneIndex);
        Vector2 coord1920;
        if (slot != null && ThingsCorsairGalleonEncounter.SlotLandingPositions.TryGetValue(slot, out Vector2 slotCoord))
        {
            bot.OverflowLandingPos = null;
            coord1920 = slotCoord;
        }
        else
        {
            slot = null;
            coord1920 = ThingsCorsairGalleonEncounter.ComputeOverflowPosition(_overflowCount++);
            bot.OverflowLandingPos = coord1920;
        }

        Creature added = await CreatureCmd.Add(bot, CombatState, CombatSide.Enemy, slot);
        if (added.IsAlive && !added.HasPower<MinionPower>())
        {
            await PowerCmd.Apply<MinionPower>(choiceContext, added, 1m, Creature, null);
        }

        Vector2 landingGlobal = coord1920;
        {
            NCreature? botNode = GetCreatureNode(added)
                ?? (TestMode.IsOff ? added.GetCreatureNode() : null);
            if (slot != null && botNode != null && GodotObject.IsInstanceValid(botNode))
            {
                landingGlobal = botNode.GlobalPosition;
            }
            else if (cable != null)
            {
                landingGlobal = cable.ResolveEncounterCoordGlobal(coord1920);
            }
            else if (GetCreatureNode(Creature) is { } shipNode && GodotObject.IsInstanceValid(shipNode))
            {
                Vector2 shipRef = ThingsCorsairGalleonEncounter.SlotLandingPositions[ThingsCorsairGalleonEncounter.ShipSlot];
                landingGlobal = shipNode.GlobalPosition + (coord1920 - shipRef);
            }
        }

        return (added, landingGlobal);
    }

    private async Task PlayStaggeredSlideAsync(
        ThingsCorsairBotBase bot,
        NCorsairZiplineCable? cable,
        int lane,
        Vector2 landingGlobal,
        float staggerSeconds)
    {
        if (staggerSeconds > 0f && TestMode.IsOff)
        {
            await WaitForCombatBeatAsync(staggerSeconds);
        }

        await bot.PlayZiplineSlideEntranceAsync(cable, lane, landingGlobal, skipTween: false);
    }

    private string? ResolveNextBotSlot(int laneIndex = 0)
    {
        if (CombatState == null)
            return null;

        NCombatRoom? room = TestMode.IsOff ? NCombatRoom.Instance : null;
        Control? enemyContainer = room != null && GodotObject.IsInstanceValid(room)
            ? room.GetNodeOrNull<Control>("%EnemyContainer")
              ?? room.SceneContainer?.GetNodeOrNull<Control>("EnemyContainer")
            : null;

        IReadOnlyList<string> searchOrder = laneIndex == 1 ? Lane1PreferredSlots : Lane0PreferredSlots;
        foreach (string slot in searchOrder)
        {
            if (CombatState.Encounter?.Slots.Contains(slot) != true)
                continue;

            bool occupied = CombatState.Enemies.Any(e =>
                e.IsAlive && string.Equals(e.SlotName, slot, StringComparison.Ordinal));
            if (occupied)
                continue;

            if (enemyContainer != null &&
                enemyContainer.FindChild(slot, recursive: true, owned: false) is not Marker2D)
            {
                continue;
            }

            return slot;
        }

        return null;
    }

    private void RefillVariantBag(CorsairBotVariant? avoidFirst)
    {
        _variantBag.Clear();
        _variantBag.AddRange(AllBotVariants);

        // Deterministic Fisher-Yates shuffle using RunRng?.MonsterAi (fallback 0 when null).
        var rng = RunRng?.MonsterAi;
        for (int i = _variantBag.Count - 1; i > 0; i--)
        {
            int j = rng != null ? rng.NextInt(i + 1) : 0;
            (_variantBag[i], _variantBag[j]) = (_variantBag[j], _variantBag[i]);
        }

        if (avoidFirst.HasValue && _variantBag.Count > 1 && _variantBag[0] == avoidFirst.Value)
        {
            (_variantBag[0], _variantBag[1]) = (_variantBag[1], _variantBag[0]);
        }
    }

    private static ThingsCorsairBotBase CreateBotInstance(CorsairBotVariant variant) => variant switch
    {
        CorsairBotVariant.Cutlass => (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable(),
        CorsairBotVariant.Gunner => (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairGunnerBot>().ToMutable(),
        CorsairBotVariant.Powderkeg => (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable(),
        CorsairBotVariant.Bulwark => (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairBulwarkBot>().ToMutable(),
        _ => (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairBosunBot>().ToMutable(),
    };

    private int CountLivingAnchors()
    {
        var combatState = TryGetCombatState();
        if (combatState == null)
            return 0;

        int count = 0;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (enemy.IsAlive && enemy.Monster is ThingsCorsairZipline)
                count++;
        }
        return count;
    }

    private List<(Creature Creature, int LaneIndex)> GetLivingAnchorsOrdered()
    {
        var result = new List<(Creature Creature, int LaneIndex)>(InitialLineCount);
        if (CombatState == null)
            return result;

        foreach (Creature enemy in CombatState.Enemies)
        {
            if (enemy.IsAlive && enemy.Monster is ThingsCorsairZipline anchor)
            {
                result.Add((enemy, anchor.ResolvedLaneIndex));
            }
        }

        result.Sort(static (a, b) => a.LaneIndex.CompareTo(b.LaneIndex));
        return result;
    }

    private void FireBroadsideShotVfx(int muzzleIndex, Creature target)
    {
        if (TestMode.IsOn)
            return;

        NCorsairZiplineCable? cable = NCorsairZiplineCable.Active;
        Vector2 muzzle = cable != null
            ? cable.ResolveShipCannonMuzzleGlobal(muzzleIndex)
            : ((GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.VfxSpawnPosition ?? Vector2.Zero);
        NCorsairBattleVfx.PlayBroadsideShot(muzzle, target);
    }

    private async Task BeginMotion(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForSpineMomentAsync(animation, contact, contact);
    }

    private async Task FinishMotion(string animation, float fallbackEnd)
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
}
