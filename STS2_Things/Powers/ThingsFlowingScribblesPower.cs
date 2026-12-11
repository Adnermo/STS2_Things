using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Audio;
using STS2_Things.Config;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 流笔星潮 (Flowing Scribbles) — Signature Boss power of 想象之兽 (Beast of Imagination).
/// Tracks the opening progressive corridor paint-over (0% -&gt; 33% -&gt; 66% -&gt; 100%) and subsequent
/// multi-form painting-style switches (one-shot radial brushstroke wave radiating from the Boss),
/// syncs <see cref="NJourneyCorridorBackground"/> and the Boss creature visuals/shader/skin,
/// applies &amp; scrambles <see cref="ThingsScribbled"/> cards at player turn start, clears
/// them cleanly when played, and harvests unplayed <see cref="ThingsScribbled"/> cards at
/// player turn end into Boss Block &amp; Strength.
/// </summary>
public sealed class ThingsFlowingScribblesPower : ThingsPowerModel
{
    public const int MaxPaintStage = 3;

    private static readonly StringName ParamStarryIntensity = "starry_intensity";
    private static readonly StringName ParamPaintSurge = "paint_surge";
    private static readonly StringName ParamStyleTint = "style_tint";
    private static readonly StringName ParamFlowSpeed = "flow_speed";
    private static readonly StringName ParamMotionMode = "style_motion_mode";

    public sealed class DeconstructedCardPair
    {
        public required int PairId { get; init; }
        public required Player Owner { get; init; }
        public required CardModel OriginalCard { get; init; }
        public required CardModel PortraitHalf { get; init; }
        public required CardModel DescriptionHalf { get; init; }
        public bool PortraitPlayed { get; set; }
        public bool DescriptionPlayed { get; set; }
        public bool Restored { get; set; }
    }

    private int _paintStage;
    private float _currentVanGoghProgress;
    private string _activeFormId = StarryNightImaginationForm.StarryNightFormId;
    private ImaginationCorridorStyleSpec _activeStyle = ImaginationCorridorStyleSpec.StarryNight;
    private int _formSwitchCount;
    public const int MaxMaximalistDoodleVigorPerRoundMultiplayer = 2;

    private bool _awardedStrengthThisRound;
    private int _pendingHarvestBlock;
    private int _maximalistDoodleVigorThisRound;
    private Dictionary<Player, int> _pendingScribblesByPlayer = new();
    private Dictionary<Player, int> _pendingCollagesByPlayer = new();
    private Dictionary<Player, int> _pendingDeconstructionsByPlayer = new();
    private Dictionary<Player, int> _pendingBlankSpacesByPlayer = new();
    private Dictionary<Player, int> _pendingAsciiEncodedByPlayer = new();
    private Dictionary<Player, int> _pendingAeroDoodleBlockByPlayer = new();
    private Dictionary<Player, int> _pendingMaximalistDoodleBlockByPlayer = new();
    private Dictionary<Player, int> _pendingRealismDoodleBlockByPlayer = new();
    private Dictionary<Player, int> _pendingDoodlePenaltyByPlayer = new();
    private Dictionary<int, DeconstructedCardPair> _deconstructedPairs = new();
    private int _nextDeconstructedPairId = 1;
    private Dictionary<Player, List<CollageScrapKind>> _collageScrapBagByPlayer = new();
    private Dictionary<Player, CollageScrapKind> _lastCollageScrapByPlayer = new();
    private HashSet<CardModel> _harvestedThisTurn = new();
    private bool _visualCleanupHandled;
    private Tween? _whalePaintSurgeTween;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    public int PaintStage => _paintStage;

    public bool IsStarryMaelstrom => _paintStage >= MaxPaintStage;

    public float CurrentVanGoghProgress => _currentVanGoghProgress;

    public string ActiveFormId => _activeFormId;

    public ImaginationCorridorStyleSpec ActiveStyle => _activeStyle;

    public int FormSwitchCount => _formSwitchCount;

    public IReadOnlyCollection<DeconstructedCardPair> ActiveDeconstructedPairs => _deconstructedPairs.Values;

    public int PendingHarvestBlock => _pendingHarvestBlock;

    public static int HarvestBlockPerCard => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 4, 3) + (Sts2VersionSeam.IsDread() ? 1 : 0);

    public static int HarvestStrengthGain => 1;

    public static int BaseAsciiEncodedPerTurn => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    public static int DoodleSelfBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 6);

    public static bool IsImaginationStyleAffliction(AfflictionModel? affliction) =>
        affliction is ThingsScribbled or ThingsCollaged or ThingsDeconstructed or ThingsBlankSpace or ThingsAsciiEncoded;

    public static bool HasAnyStyleAffliction(CardModel? card) =>
        card != null && IsImaginationStyleAffliction(card.Affliction);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PaintPct", 0),
        new IntVar("BlockGain", HarvestBlockPerCard),
        new IntVar("StrengthGain", HarvestStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (!IsMutable)
                return [];

            IEnumerable<IHoverTip> tips = _activeFormId switch
            {
                CollageImaginationForm.CollageFormId =>
                [
                    ..HoverTipFactory.FromAffliction<ThingsCollaged>(),
                    HoverTipFactory.Static(StaticHoverTip.Block),
                    HoverTipFactory.FromPower<StrengthPower>(),
                ],
                PicassoImaginationForm.PicassoFormId => HoverTipFactory.FromAffliction<ThingsDeconstructed>(),
                InkWashImaginationForm.InkWashFormId => HoverTipFactory.FromAffliction<ThingsBlankSpace>(),
                AeroImaginationForm.AeroFormId => Owner?.HasPower<ThingsPurityPower>() == true
                    ? [HoverTipFactory.FromPower<ThingsPurityPower>(), HoverTipFactory.FromPower<VigorPower>()]
                    : [HoverTipFactory.FromPower<ThingsPurityPower>()],
                MaximalistImaginationForm.MaximalistFormId =>
                [
                    HoverTipFactory.FromPower<ThingsMaximalismPower>(),
                    HoverTipFactory.FromPower<StrengthPower>(),
                ],
                AsciiImaginationForm.AsciiFormId => HoverTipFactory.FromAffliction<ThingsAsciiEncoded>(),
                RealismImaginationForm.RealismFormId => [HoverTipFactory.FromPower<ThingsDisenchantedPower>()],
                _ =>
                [
                    ..HoverTipFactory.FromAffliction<ThingsScribbled>(),
                    HoverTipFactory.Static(StaticHoverTip.Block),
                    HoverTipFactory.FromPower<StrengthPower>(),
                ],
            };

            return tips.DistinctBy(static tip => tip.Id);
        }
    }

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (!IsMutable)
                return base.SmartDescriptionLocKey;

            UpdateDynamicVars();
            return _activeFormId switch
            {
                CollageImaginationForm.CollageFormId => $"{Id.Entry}.collageDescription",
                PicassoImaginationForm.PicassoFormId => $"{Id.Entry}.picassoDescription",
                InkWashImaginationForm.InkWashFormId => $"{Id.Entry}.inkwashDescription",
                AeroImaginationForm.AeroFormId => Owner?.HasPower<ThingsPurityPower>() == true
                    ? $"{Id.Entry}.aeroRevisitDescription"
                    : $"{Id.Entry}.aeroDescription",
                MaximalistImaginationForm.MaximalistFormId => $"{Id.Entry}.maximalistDescription",
                AsciiImaginationForm.AsciiFormId => $"{Id.Entry}.asciiDescription",
                RealismImaginationForm.RealismFormId => $"{Id.Entry}.realismDescription",
                _ => _paintStage >= MaxPaintStage
                    ? $"{Id.Entry}.starryDescription"
                    : base.SmartDescriptionLocKey,
            };
        }
    }

    public static float GetStageProgress(int stage) => Math.Clamp(stage, 0, MaxPaintStage) switch
    {
        0 => 0.00f,
        1 => 0.33f,
        2 => 0.66f,
        _ => 1.00f,
    };

    public static int GetStagePercent(int stage) => Math.Clamp(stage, 0, MaxPaintStage) switch
    {
        0 => 0,
        1 => 33,
        2 => 66,
        _ => 100,
    };

    public static (Vector3 Weights, JourneySkyMood LogicalMood) GetStageSkyMood(int stage) =>
        Math.Clamp(stage, 0, MaxPaintStage) switch
        {
            0 => (new Vector3(1.00f, 0.00f, 0.00f), JourneySkyMood.Daylight),
            1 => (new Vector3(0.34f, 0.24f, 0.42f), JourneySkyMood.Dusk),
            2 => (new Vector3(0.06f, 0.12f, 0.82f), JourneySkyMood.StarryNight),
            _ => (new Vector3(0.00f, 0.06f, 0.94f), JourneySkyMood.StarryNight),
        };

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingScribblesByPlayer = new Dictionary<Player, int>(_pendingScribblesByPlayer);
        _pendingCollagesByPlayer = new Dictionary<Player, int>(_pendingCollagesByPlayer);
        _pendingDeconstructionsByPlayer = new Dictionary<Player, int>(_pendingDeconstructionsByPlayer);
        _pendingBlankSpacesByPlayer = new Dictionary<Player, int>(_pendingBlankSpacesByPlayer);
        _pendingAsciiEncodedByPlayer = new Dictionary<Player, int>(_pendingAsciiEncodedByPlayer);
        _pendingAeroDoodleBlockByPlayer = new Dictionary<Player, int>(_pendingAeroDoodleBlockByPlayer);
        _pendingMaximalistDoodleBlockByPlayer = new Dictionary<Player, int>(_pendingMaximalistDoodleBlockByPlayer);
        _pendingRealismDoodleBlockByPlayer = new Dictionary<Player, int>(_pendingRealismDoodleBlockByPlayer);
        _pendingDoodlePenaltyByPlayer = new Dictionary<Player, int>(_pendingDoodlePenaltyByPlayer);
        _deconstructedPairs = new Dictionary<int, DeconstructedCardPair>(_deconstructedPairs);
        _collageScrapBagByPlayer = _collageScrapBagByPlayer.ToDictionary(
            kvp => kvp.Key,
            kvp => new List<CollageScrapKind>(kvp.Value));
        _lastCollageScrapByPlayer = new Dictionary<Player, CollageScrapKind>(_lastCollageScrapByPlayer);
        _harvestedThisTurn = new HashSet<CardModel>(_harvestedThisTurn);
        _whalePaintSurgeTween = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _paintStage = 0;
        _currentVanGoghProgress = 0f;
        _activeFormId = StarryNightImaginationForm.StarryNightFormId;
        _activeStyle = ImaginationCorridorStyleSpec.StarryNight;
        _formSwitchCount = 0;
        _awardedStrengthThisRound = false;
        _pendingHarvestBlock = 0;
        _maximalistDoodleVigorThisRound = 0;
        _pendingScribblesByPlayer = new Dictionary<Player, int>();
        _pendingCollagesByPlayer = new Dictionary<Player, int>();
        _pendingDeconstructionsByPlayer = new Dictionary<Player, int>();
        _pendingBlankSpacesByPlayer = new Dictionary<Player, int>();
        _pendingAsciiEncodedByPlayer = new Dictionary<Player, int>();
        _pendingAeroDoodleBlockByPlayer = new Dictionary<Player, int>();
        _pendingMaximalistDoodleBlockByPlayer = new Dictionary<Player, int>();
        _pendingRealismDoodleBlockByPlayer = new Dictionary<Player, int>();
        _pendingDoodlePenaltyByPlayer = new Dictionary<Player, int>();
        _deconstructedPairs = new Dictionary<int, DeconstructedCardPair>();
        _nextDeconstructedPairId = 1;
        _collageScrapBagByPlayer = new Dictionary<Player, List<CollageScrapKind>>();
        _lastCollageScrapByPlayer = new Dictionary<Player, CollageScrapKind>();
        _harvestedThisTurn = new HashSet<CardModel>();
        _visualCleanupHandled = false;
        _whalePaintSurgeTween = null;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _paintStage = 0;
        _currentVanGoghProgress = 0f;
        _activeFormId = StarryNightImaginationForm.StarryNightFormId;
        _activeStyle = ImaginationCorridorStyleSpec.StarryNight;
        _formSwitchCount = 0;
        _awardedStrengthThisRound = false;
        _pendingHarvestBlock = 0;
        _maximalistDoodleVigorThisRound = 0;
        ClearAllPendingQueues();
        _deconstructedPairs.Clear();
        _nextDeconstructedPairId = 1;
        _collageScrapBagByPlayer.Clear();
        _lastCollageScrapByPlayer.Clear();
        _harvestedThisTurn.Clear();
        _visualCleanupHandled = false;
        UpdateDynamicVars();
        return Task.CompletedTask;
    }

    private void ClearAllPendingQueues(bool includeDoodlePenalties = true)
    {
        _pendingScribblesByPlayer.Clear();
        _pendingCollagesByPlayer.Clear();
        _pendingDeconstructionsByPlayer.Clear();
        _pendingBlankSpacesByPlayer.Clear();
        _pendingAsciiEncodedByPlayer.Clear();
        _pendingAeroDoodleBlockByPlayer.Clear();
        _pendingMaximalistDoodleBlockByPlayer.Clear();
        _pendingRealismDoodleBlockByPlayer.Clear();
        if (includeDoodlePenalties)
        {
            _pendingDoodlePenaltyByPlayer.Clear();
        }
    }

    public void SetOpeningFormStyle(string formId, ImaginationCorridorStyleSpec style)
    {
        AssertMutable();
        ArgumentNullException.ThrowIfNull(style);
        _activeFormId = string.IsNullOrWhiteSpace(formId) ? style.StyleId : formId;
        _activeStyle = style;
        _formSwitchCount = 0;
        UpdateDynamicVars();
        SyncMonsterVisuals(style, active: _paintStage > 0, progress: _currentVanGoghProgress, surge: 0f);
    }

    public void SetPaintStage(
        int stage,
        float surge = 0f,
        bool instant = false,
        float fadeSeconds = 1.8f)
    {
        AssertMutable();
        int clamped = Math.Clamp(stage, 0, MaxPaintStage);
        _paintStage = clamped;
        _currentVanGoghProgress = GetStageProgress(clamped);
        UpdateDynamicVars();

        SyncVisualAtmosphere(active: clamped > 0, _currentVanGoghProgress, surge, instant, fadeSeconds);
        ImaginationBeastBossMusicController.NotifyPaintStage(clamped, instant, fadeSeconds);

        if (!instant)
        {
            Flash();
        }
    }

    /// <summary>
    /// Transition the fully painted corridor &amp; Boss visuals to a new painting-style form using
    /// a one-shot radial brushstroke wave radiating outward from the Imagination Beast's center.
    /// </summary>
    public void TransitionToFormStyle(
        string targetFormId,
        ImaginationCorridorStyleSpec targetStyle,
        bool triggerRadialWave = true,
        Vector2? originCorridorUv = null,
        float waveDurationSeconds = 1.35f,
        float surge = 0.95f,
        bool instant = false)
    {
        AssertMutable();
        ArgumentNullException.ThrowIfNull(targetStyle);

        ImaginationCorridorStyleSpec previousStyle = _activeStyle;
        _activeFormId = string.IsNullOrWhiteSpace(targetFormId) ? targetStyle.StyleId : targetFormId;
        _activeStyle = targetStyle;
        _paintStage = MaxPaintStage;
        _currentVanGoghProgress = 1.0f;
        _formSwitchCount++;
        ImaginationBeastBossMusicController.NotifyFormChanged(_activeFormId, instant ? 0.04f : waveDurationSeconds);
        if (!string.Equals(previousStyle.StyleId, targetStyle.StyleId, StringComparison.Ordinal))
        {
            // Clear stale move-queued afflictions from the exited form, then re-route any unplayed
            // ThingsDoodleCard turn-end penalties into the newly entered form so Doodles are never wiped!
            ClearAllPendingQueues(includeDoodlePenalties: false);
            if (_pendingDoodlePenaltyByPlayer.Count > 0)
            {
                foreach ((Player player, int doodleCount) in _pendingDoodlePenaltyByPlayer)
                {
                    if (doodleCount > 0 && player.Creature.IsAlive)
                    {
                        RouteActiveFormAfflictionInternal(player, doodleCount, flash: false);
                    }
                }
            }
        }
        UpdateDynamicVars();

        NJourneyCorridorBackground? bg =
            NCombatRoom.Instance?.Background is NJourneyCorridorBackground corridorBg &&
            GodotObject.IsInstanceValid(corridorBg)
                ? corridorBg
                : null;
        bool useLowPerfLightweightTransition = ThingsPerfProfile.IsLowPerfEnabled &&
            !NonInteractiveMode.IsActive &&
            !instant &&
            (bg == null || !bg.IsDeterministicTimeActive);

        if (bg != null)
        {
            if (triggerRadialWave)
            {
                Vector2? resolvedOrigin = useLowPerfLightweightTransition
                    ? originCorridorUv
                    : (originCorridorUv ?? bg.ResolveCreatureCorridorUv(NCombatRoom.Instance?.GetCreatureNode(Owner)));
                bg.TriggerImaginationStyleWave(
                    targetStyle,
                    resolvedOrigin,
                    durationSeconds: waveDurationSeconds,
                    surge: surge,
                    instant: instant,
                    surgeDecaySeconds: useLowPerfLightweightTransition ? 1.4f : 1.6f);
            }
            else
            {
                bg.SetMoodWeights(targetStyle.FullMoodWeights, targetStyle.FullLogicalMood, instant, fadeSeconds: 0.45f, apply: false);
                bg.SetImaginationStyleProgress(
                    targetStyle,
                    active: true,
                    progress: 1.0f,
                    surge: surge,
                    instant: instant,
                    fadeSeconds: 0.45f,
                    surgeDecaySeconds: useLowPerfLightweightTransition ? 1.4f : 1.6f);
            }
        }

        SyncMonsterVisuals(
            targetStyle,
            active: true,
            progress: 1.0f,
            surge: surge,
            previousStyle: previousStyle,
            triggerRadialMorph: triggerRadialWave && !instant,
            morphWaveDurationSeconds: waveDurationSeconds,
            instant: instant,
            surgeDecaySeconds: useLowPerfLightweightTransition ? 1.4f : 1.6f);

        if (!instant)
        {
            Flash();
        }
    }

    public void TriggerPaintSurgePulse(float surge = 1.0f, float decaySeconds = 1.6f)
    {
        AssertMutable();
        SyncVisualAtmosphere(
            active: _paintStage > 0,
            _currentVanGoghProgress,
            surge,
            instant: false,
            fadeSeconds: 0.4f,
            surgeDecaySeconds: decaySeconds);
    }

    private void QueuePendingForPlayer(Dictionary<Player, int> map, Player player, int count, bool flash)
    {
        AssertMutable();
        if (count <= 0)
            return;

        map.TryGetValue(player, out int existing);
        map[player] = existing + count;
        if (flash)
        {
            Flash();
        }
    }

    private void QueuePendingForAllLivingPlayers(Action<Player, int> queueAction, int count)
    {
        AssertMutable();
        if (count <= 0 || CombatState == null)
            return;

        foreach (Player player in CombatState.Players)
        {
            if (player.Creature.IsAlive)
            {
                queueAction(player, count);
            }
        }
    }

    public void QueuePendingScribbles(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingScribblesByPlayer, player, count, flash);

    public void QueuePendingScribblesForAllLivingPlayers(int count) =>
        QueuePendingForAllLivingPlayers((p, c) => QueuePendingScribbles(p, c), count);

    public int GetPendingScribbles(Player player) =>
        _pendingScribblesByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingCollages(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingCollagesByPlayer, player, count, flash);

    public void QueuePendingCollagesForAllLivingPlayers(int count) =>
        QueuePendingForAllLivingPlayers((p, c) => QueuePendingCollages(p, c), count);

    public int GetPendingCollages(Player player) =>
        _pendingCollagesByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingDeconstructions(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingDeconstructionsByPlayer, player, count, flash);

    public void QueuePendingDeconstructionsForAllLivingPlayers(int count) =>
        QueuePendingForAllLivingPlayers((p, c) => QueuePendingDeconstructions(p, c), count);

    public int GetPendingDeconstructions(Player player) =>
        _pendingDeconstructionsByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingBlankSpaces(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingBlankSpacesByPlayer, player, count, flash);

    public void QueuePendingBlankSpacesForAllLivingPlayers(int count) =>
        QueuePendingForAllLivingPlayers((p, c) => QueuePendingBlankSpaces(p, c), count);

    public int GetPendingBlankSpaces(Player player) =>
        _pendingBlankSpacesByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingAsciiEncoded(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingAsciiEncodedByPlayer, player, count, flash);

    public void QueuePendingAsciiEncodedForAllLivingPlayers(int count) =>
        QueuePendingForAllLivingPlayers((p, c) => QueuePendingAsciiEncoded(p, c), count);

    public int GetPendingAsciiEncoded(Player player) =>
        _pendingAsciiEncodedByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingAeroDoodleBlock(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingAeroDoodleBlockByPlayer, player, count, flash);

    public int GetPendingAeroDoodleBlock(Player player) =>
        _pendingAeroDoodleBlockByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingMaximalistDoodleBlock(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingMaximalistDoodleBlockByPlayer, player, count, flash);

    public int GetPendingMaximalistDoodleBlock(Player player) =>
        _pendingMaximalistDoodleBlockByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingRealismDoodleBlock(Player player, int count, bool flash = false) =>
        QueuePendingForPlayer(_pendingRealismDoodleBlockByPlayer, player, count, flash);

    public int GetPendingRealismDoodleBlock(Player player) =>
        _pendingRealismDoodleBlockByPlayer.TryGetValue(player, out int count) ? count : 0;

    public void QueuePendingActiveFormAffliction(Player player, int count, bool flash = false)
    {
        if (count <= 0)
            return;

        _pendingDoodlePenaltyByPlayer.TryGetValue(player, out int existingDoodle);
        _pendingDoodlePenaltyByPlayer[player] = existingDoodle + count;
        RouteActiveFormAfflictionInternal(player, count, flash);
    }

    private void RouteActiveFormAfflictionInternal(Player player, int count, bool flash)
    {
        if (string.Equals(_activeFormId, AsciiImaginationForm.AsciiFormId, StringComparison.Ordinal))
        {
            QueuePendingAsciiEncoded(player, count, flash);
        }
        else if (string.Equals(_activeFormId, InkWashImaginationForm.InkWashFormId, StringComparison.Ordinal))
        {
            QueuePendingBlankSpaces(player, count, flash);
        }
        else if (string.Equals(_activeFormId, PicassoImaginationForm.PicassoFormId, StringComparison.Ordinal))
        {
            QueuePendingDeconstructions(player, count, flash);
        }
        else if (string.Equals(_activeFormId, CollageImaginationForm.CollageFormId, StringComparison.Ordinal))
        {
            QueuePendingCollages(player, count, flash);
        }
        else if (string.Equals(_activeFormId, AeroImaginationForm.AeroFormId, StringComparison.Ordinal))
        {
            QueuePendingAeroDoodleBlock(player, count, flash);
        }
        else if (string.Equals(_activeFormId, MaximalistImaginationForm.MaximalistFormId, StringComparison.Ordinal))
        {
            QueuePendingMaximalistDoodleBlock(player, count, flash);
        }
        else if (string.Equals(_activeFormId, RealismImaginationForm.RealismFormId, StringComparison.Ordinal))
        {
            QueuePendingRealismDoodleBlock(player, count, flash);
        }
        else
        {
            QueuePendingScribbles(player, count, flash);
        }
    }

    public async Task HandoffCardAfflictionsOnFormSwitchAsync(string targetFormId)
    {
        AssertMutable();
        if (!string.Equals(targetFormId, PicassoImaginationForm.PicassoFormId, StringComparison.Ordinal) &&
            _deconstructedPairs.Count > 0)
        {
            // Return unfinished Deconstructed cards to DiscardPile on form switch (prevents free Hand reassembly exploit!)
            await RestoreAllDeconstructedPairsAsync(toHand: false, playReassembleVfx: false);
        }

        await ClearStyleAfflictionsInCombatAsync(keepFormId: targetFormId);
    }

    internal void ClearStyleAfflictionsSyncOnFallback(string targetFormId)
    {
        AssertMutable();
        ClearNonDeconstructedStyleAfflictionsSync(keepFormId: targetFormId);
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation cardLocation)
    {
        // When a Power or Exhaust card's effect is temporarily overwritten by a Collage paper scrap,
        // redirect its result pile to Discard so playing the pasted scrap never destroys the player's card.
        if (card.Affliction is ThingsCollaged { IsInitialized: true } &&
            cardLocation.pileType is PileType.None or PileType.Exhaust)
        {
            return new CardLocation(cardLocation.player, PileType.Discard, CardPilePosition.Bottom);
        }

        return cardLocation;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _awardedStrengthThisRound = false;
            _pendingHarvestBlock = 0;
            _maximalistDoodleVigorThisRound = 0;
            _harvestedThisTurn.Clear();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Enemy || _pendingHarvestBlock <= 0)
            return;

        int pending = _pendingHarvestBlock;
        _pendingHarvestBlock = 0;
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        // Deferred from BeforeSideTurnEnd/BeforeFlush so enemy-turn ClearBlock() does not immediately wipe harvested Block.
        Flash();
        await CreatureCmd.GainBlock(Owner, pending, ValueProp.Unpowered, null);
    }

    private static List<CardModel> SelectStyleCandidates(PlayerCombatState pcs, AfflictionModel model) =>
        pcs.Hand.Cards
            .Where(card => !HasAnyStyleAffliction(card) && card.Affliction == null && model.CanAfflict(card))
            .ToList();

    public bool IsAsciiFormActive =>
        string.Equals(_activeFormId, AsciiImaginationForm.AsciiFormId, StringComparison.Ordinal) &&
        (_paintStage >= 1 || _formSwitchCount > 0);

    /// <summary>
    /// Afflicts every eligible playable card in <paramref name="player"/>'s Hand with
    /// <see cref="ThingsAsciiEncoded"/> and immediately synchronizes leftmost (<c>×2</c>, cost ≤ 3)
    /// vs trailing (<c>÷2</c>) scaling across the entire Hand.
    /// </summary>
    public Task<bool> ApplyAsciiEncodingToWholeHandAsync(Player player) =>
        ApplyAsciiEncodingToWholeHandInternalAsync(player, syncNow: true);

    private async Task<bool> ApplyAsciiEncodingToWholeHandInternalAsync(Player player, bool syncNow)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead || !IsAsciiFormActive)
            return false;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
            return false;

        List<CardModel> asciiCandidates = SelectStyleCandidates(pcs, ModelDb.Affliction<ThingsAsciiEncoded>());
        bool afflictedAny = false;
        if (asciiCandidates.Count > 0)
        {
            using (ThingsAsciiEncoded.BeginPlayerBatch(player))
            {
                await CardCmd.AfflictAndPreview<ThingsAsciiEncoded>(
                    asciiCandidates,
                    1,
                    CardPreviewStyle.None);
            }
            afflictedAny = true;
        }

        if (syncNow)
        {
            if (afflictedAny)
                NAsciiCardOverlay.RefreshHandOverlays(player);
            else
                ThingsAsciiEncoded.SyncHandScaling(player);
        }
        return afflictedAny;
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return;

        bool pendingRealismSwitch = Owner.Monster is ThingsImaginationBeast { HasPendingRealismSwitch: true };
        bool isAsciiFormActive = !pendingRealismSwitch && IsAsciiFormActive;
        _pendingScribblesByPlayer.TryGetValue(player, out int pendingScribbles);
        _pendingCollagesByPlayer.TryGetValue(player, out int pendingCollages);
        _pendingDeconstructionsByPlayer.TryGetValue(player, out int pendingDeconstructions);
        _pendingBlankSpacesByPlayer.TryGetValue(player, out int pendingBlankSpaces);
        _pendingAsciiEncodedByPlayer.TryGetValue(player, out int pendingAsciiDoodleBlock);
        _pendingAeroDoodleBlockByPlayer.TryGetValue(player, out int pendingAeroDoodleBlock);
        _pendingMaximalistDoodleBlockByPlayer.TryGetValue(player, out int pendingMaximalistDoodleBlock);
        _pendingRealismDoodleBlockByPlayer.TryGetValue(player, out int pendingRealismDoodleBlock);
        _pendingDoodlePenaltyByPlayer.TryGetValue(player, out int pendingDoodlePenalty);

        if (pendingRealismSwitch)
        {
            // Boss is about to morph into Realism in AfterSideTurnStart(CombatSide.Player) right after
            // SetupPlayerTurn: suppress outgoing-form hand afflictions and route any unplayed
            // ThingsDoodleCard turn-end penalty directly into Realism's Block gain.
            pendingScribbles = 0;
            pendingCollages = 0;
            pendingDeconstructions = 0;
            pendingBlankSpaces = 0;
            pendingAsciiDoodleBlock = 0;
            pendingAeroDoodleBlock = 0;
            pendingMaximalistDoodleBlock = 0;
            pendingRealismDoodleBlock = Math.Max(pendingRealismDoodleBlock, pendingDoodlePenalty);
        }

        if (!isAsciiFormActive &&
            pendingScribbles <= 0 &&
            pendingCollages <= 0 &&
            pendingDeconstructions <= 0 &&
            pendingBlankSpaces <= 0 &&
            pendingAeroDoodleBlock <= 0 &&
            pendingMaximalistDoodleBlock <= 0 &&
            pendingRealismDoodleBlock <= 0 &&
            pendingAsciiDoodleBlock <= 0)
            return;

        _pendingScribblesByPlayer.Remove(player);
        _pendingCollagesByPlayer.Remove(player);
        _pendingDeconstructionsByPlayer.Remove(player);
        _pendingBlankSpacesByPlayer.Remove(player);
        _pendingAsciiEncodedByPlayer.Remove(player);
        _pendingAeroDoodleBlockByPlayer.Remove(player);
        _pendingMaximalistDoodleBlockByPlayer.Remove(player);
        _pendingRealismDoodleBlockByPlayer.Remove(player);
        _pendingDoodlePenaltyByPlayer.Remove(player);

        bool anyAfflicted = false;
        bool afflictedAscii = false;
        bool anySelfBuffed = false;

        if (pendingAsciiDoodleBlock > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int blockGain = pendingAsciiDoodleBlock * DoodleSelfBlock;
            if (blockGain > 0)
            {
                await CreatureCmd.GainBlock(Owner, blockGain, ValueProp.Unpowered, null);
            }

            NAsciiBeastTheatreProps.Find(Owner)?.TriggerPulse(0.90f);
            anySelfBuffed = true;
        }

        if (pendingAeroDoodleBlock > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int blockGain = pendingAeroDoodleBlock * DoodleSelfBlock;
            if (blockGain > 0)
            {
                await CreatureCmd.GainBlock(Owner, blockGain, ValueProp.Unpowered, null);
            }

            if ((Sts2VersionSeam.GetCreatureNode(Owner) ?? Owner.GetCreatureNode()) is { } bossNode &&
                GodotObject.IsInstanceValid(bossNode))
            {
                NAeroBeastTheatreProps.EnsureAttached(bossNode);
                NAeroBeastTheatreProps.Find(bossNode)?.PlayAuroraBloomVfx();
            }

            anySelfBuffed = true;
        }

        if (pendingMaximalistDoodleBlock > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int blockGain = pendingMaximalistDoodleBlock * DoodleSelfBlock;
            if (blockGain > 0)
            {
                await CreatureCmd.GainBlock(Owner, blockGain, ValueProp.Unpowered, null);
            }

            int vigorToGrant = pendingMaximalistDoodleBlock;
            if (CombatState is { Players.Count: > 1 })
            {
                int remaining = Math.Max(0, MaxMaximalistDoodleVigorPerRoundMultiplayer - _maximalistDoodleVigorThisRound);
                vigorToGrant = Math.Min(vigorToGrant, remaining);
                _maximalistDoodleVigorThisRound += vigorToGrant;
            }
            if (vigorToGrant > 0)
            {
                await PowerCmd.Apply<VigorPower>(choiceContext, Owner, vigorToGrant, Owner, null);
            }

            if ((Sts2VersionSeam.GetCreatureNode(Owner) ?? Owner.GetCreatureNode()) is { } bossNode &&
                GodotObject.IsInstanceValid(bossNode))
            {
                NMaximalistBeastTheatreProps.EnsureAttached(bossNode)?.PlayHoardBloomVfx();
            }

            anySelfBuffed = true;
        }

        if (pendingRealismDoodleBlock > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int blockGain = pendingRealismDoodleBlock * DoodleSelfBlock;
            if (blockGain > 0)
            {
                await CreatureCmd.GainBlock(Owner, blockGain, ValueProp.Unpowered, null);
            }

            anySelfBuffed = true;
        }

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs != null)
        {
            Rng selectRng = player.RunState.Rng.CombatCardSelection;

            if (isAsciiFormActive)
            {
                if (await ApplyAsciiEncodingToWholeHandInternalAsync(player, syncNow: false))
                {
                    anyAfflicted = true;
                    afflictedAscii = true;
                }
            }

            if (pendingBlankSpaces > 0)
            {
                List<CardModel> blankCandidates = SelectStyleCandidates(pcs, ModelDb.Affliction<ThingsBlankSpace>());
                if (blankCandidates.Count > 0)
                {
                    List<CardModel> chosen = blankCandidates.Count > pendingBlankSpaces
                        ? PickDeterministicCards(blankCandidates, pendingBlankSpaces, selectRng)
                        : blankCandidates;

                    await CardCmd.AfflictAndPreview<ThingsBlankSpace>(chosen, 1, CardPreviewStyle.None);

                    foreach (CardModel card in chosen)
                    {
                        if (card.Affliction is ThingsBlankSpace blankSpace)
                        {
                            anyAfflicted = true;
                            blankSpace.InitializeBlankSpace(card);
                        }
                    }
                }
            }

            if (pendingDeconstructions > 0)
            {
                List<CardModel> deconstructCandidates = SelectStyleCandidates(pcs, ModelDb.Affliction<ThingsDeconstructed>());
                if (deconstructCandidates.Count > 0)
                {
                    List<CardModel> chosen = deconstructCandidates.Count > pendingDeconstructions
                        ? PickDeterministicCards(deconstructCandidates, pendingDeconstructions, selectRng)
                        : deconstructCandidates;

                    foreach (CardModel original in chosen)
                    {
                        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
                            break;
                        if (original.Pile?.Type != PileType.Hand)
                            continue;

                        DeconstructedCardPair? pair = await DeconstructCardInHandAsync(player, original);
                        if (pair != null)
                        {
                            anyAfflicted = true;
                        }
                    }
                }
            }

            if (pendingCollages > 0)
            {
                List<CardModel> collageCandidates = SelectStyleCandidates(pcs, ModelDb.Affliction<ThingsCollaged>());
                if (collageCandidates.Count > 0)
                {
                    List<CardModel> chosen = collageCandidates.Count > pendingCollages
                        ? PickDeterministicCards(collageCandidates, pendingCollages, selectRng)
                        : collageCandidates;

                    await CardCmd.AfflictAndPreview<ThingsCollaged>(chosen, 1, CardPreviewStyle.None);

                    HashSet<CollageScrapKind> activeInHand = new();
                    foreach (CardModel handCard in pcs.Hand.Cards)
                    {
                        if (handCard.Affliction is ThingsCollaged { IsInitialized: true } existingCollage)
                        {
                            activeInHand.Add(existingCollage.ScrapKind);
                        }
                    }

                    foreach (CardModel card in chosen)
                    {
                        if (card.Affliction is ThingsCollaged collaged)
                        {
                            anyAfflicted = true;
                            RandomizeCollagedCardCost(card, collaged, player);
                            CollageScrapKind scrapKind = DrawNextCollageScrapKind(player, activeInHand, selectRng);
                            collaged.InitializeCollage(card, selectRng, forcedKind: scrapKind);
                        }
                    }
                }
            }

            if (pendingScribbles > 0)
            {
                List<CardModel> candidates = SelectStyleCandidates(pcs, ModelDb.Affliction<ThingsScribbled>());
                if (candidates.Count > 0)
                {
                    // Prioritize cards that have at least one eligible positive numeric value > 1;
                    // fall back to remaining hand cards (e.g. 1-only or no-number cards) only if needed.
                    List<CardModel> preferred = [];
                    List<CardModel> fallback = [];
                    foreach (CardModel candidate in candidates)
                    {
                        if (ThingsScribbled.HasReducibleNumbers(candidate))
                            preferred.Add(candidate);
                        else
                            fallback.Add(candidate);
                    }

                    List<CardModel> chosen = preferred.Count > pendingScribbles
                        ? PickDeterministicCards(preferred, pendingScribbles, selectRng)
                        : [.. preferred];

                    int remainingSlots = pendingScribbles - chosen.Count;
                    if (remainingSlots > 0 && fallback.Count > 0)
                    {
                        chosen.AddRange(fallback.Count > remainingSlots
                            ? PickDeterministicCards(fallback, remainingSlots, selectRng)
                            : fallback);
                    }

                    await CardCmd.AfflictAndPreview<ThingsScribbled>(chosen, 1, CardPreviewStyle.None);

                    foreach (CardModel card in chosen)
                    {
                        if (card.Affliction is ThingsScribbled scribbled)
                        {
                            anyAfflicted = true;
                            RandomizeScribbledCardCost(card, player);
                            scribbled.InitializeScribbledNumbers(card, selectRng);
                        }
                    }
                }
            }

            if (anyAfflicted)
            {
                if (afflictedAscii)
                {
                    // RefreshHandOverlays already runs SyncHandScalingModesOnly + RecalculateCardValues + single preview/visual pass.
                    NAsciiCardOverlay.RefreshHandOverlays(player);
                }
                else
                {
                    pcs.RecalculateCardValues();
                }
            }
            else if (isAsciiFormActive)
            {
                ThingsAsciiEncoded.SyncHandScaling(player);
            }
        }

        if (anyAfflicted || anySelfBuffed)
        {
            Flash();
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        CardModel card = cardPlay.Card;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1;
        if (isLastPlay)
        {
            if (card.Affliction is ThingsDeconstructed { IsInitialized: true } deconstructed)
            {
                if (deconstructed.TryMarkConsumed())
                {
                    await HandleDeconstructedFragmentPlayedAsync(card, deconstructed);
                }
            }
            else if (card.Affliction is ThingsScribbled)
            {
                NScribbledCardOverlay.PlayWashOff(card);
                CardCmd.ClearAffliction(card);
            }
            else if (card.Affliction is ThingsCollaged)
            {
                NCollagedCardOverlay.PlayPeelOff(card);
                CardCmd.ClearAffliction(card);
            }
            else if (card.Affliction is ThingsBlankSpace)
            {
                NBlankSpaceCardOverlay.PlayInkLiftVfx(card);
                CardCmd.ClearAffliction(card);
            }
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Affliction is ThingsDeconstructed { IsInitialized: true, IsConsumed: false } deconstructed)
        {
            // Deconstructed fragments Retain in Hand and survive Discard/Draw untouched;
            // ONLY rescue the original card if a player effect permanently Exhausts a fragment!
            if (card.Pile?.Type == PileType.Exhaust)
            {
                await RescueExhaustedDeconstructedPairAsync(deconstructed.PairId, card);
            }

            return;
        }

        // Note: ThingsBlankSpace intentionally persists across turns and pile changes (Draw/Discard)
        // until played once (or cleared on Boss death), while Scribbled/Collaged/AsciiEncoded clear on leaving Hand.
        if (card.Affliction is ThingsAsciiEncoded)
        {
            if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
            {
                CardCmd.ClearAffliction(card);
                ThingsAsciiEncoded.SyncHandScaling(card.Owner);
            }
            else if (oldPileType == PileType.Hand)
            {
                ThingsAsciiEncoded.SyncHandScaling(card.Owner);
            }
            return;
        }

        if (IsAsciiFormActive &&
            Owner.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            card.Pile?.Type == PileType.Hand &&
            card.Owner is { Creature.IsDead: false } asciiOwner)
        {
            bool afflicted = false;
            if (!HasAnyStyleAffliction(card) &&
                card.Affliction == null &&
                ModelDb.Affliction<ThingsAsciiEncoded>().CanAfflict(card))
            {
                await CardCmd.Afflict<ThingsAsciiEncoded>(card, 1m);
                afflicted = true;
            }

            if (afflicted || ThingsAsciiEncoded.HasCalculatedEncodedCardInHand(asciiOwner))
            {
                ThingsAsciiEncoded.SyncHandScaling(asciiOwner);
            }
            return;
        }

        if (card.Affliction is ThingsScribbled or ThingsCollaged &&
            card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            CardCmd.ClearAffliction(card);
        }
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (Creature participant in participants)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            if (participant.IsDead || participant.Player is not { } player)
                continue;

            await HarvestUnplayedScribbledCardsAsync(
                choiceContext,
                player,
                onlyTurnEndLeavingCards: true);
        }
    }

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return;

        await HarvestUnplayedScribbledCardsAsync(
            choiceContext,
            player,
            onlyTurnEndLeavingCards: false);

        ClearAsciiEncodedCardsInHand(player);
    }

    private static void ClearAsciiEncodedCardsInHand(Player player)
    {
        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
            return;

        IReadOnlyList<CardModel> handCards = pcs.Hand.Cards;
        bool hasAny = false;
        for (int i = 0; i < handCards.Count; i++)
        {
            if (handCards[i].Affliction is ThingsAsciiEncoded)
            {
                hasAny = true;
                break;
            }
        }
        if (!hasAny)
            return;

        bool clearedAny = false;
        using (ThingsAsciiEncoded.BeginPlayerBatch(player))
        {
            foreach (CardModel card in handCards.ToArray())
            {
                if (card.Affliction is ThingsAsciiEncoded)
                {
                    CardCmd.ClearAffliction(card);
                    clearedAny = true;
                }
            }
        }

        if (clearedAny)
        {
            NAsciiCardOverlay.RefreshHandOverlays(player);
        }
    }

    private async Task HarvestUnplayedScribbledCardsAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        bool onlyTurnEndLeavingCards)
    {
        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
            return;

        CardModel[] unplayedScribbled = pcs.Hand.Cards
            .Where(c => c.Affliction is ThingsScribbled or ThingsCollaged &&
                        !_harvestedThisTurn.Contains(c) &&
                        (!onlyTurnEndLeavingCards ||
                         c.HasTurnEndInHandEffect ||
                         (c.Keywords.Contains(CardKeyword.Ethereal) &&
                          CombatState != null &&
                          Hook.ShouldEtherealTrigger(CombatState, c))))
            .ToArray();

        if (unplayedScribbled.Length == 0)
            return;

        foreach (CardModel card in unplayedScribbled)
        {
            _harvestedThisTurn.Add(card);
            if (card.Affliction is ThingsCollaged)
                NCollagedCardOverlay.PlayHarvest(card);
            else
                NScribbledCardOverlay.PlayHarvest(card);
            CardCmd.ClearAffliction(card);
        }

        Flash();

        int blockGain = unplayedScribbled.Length * HarvestBlockPerCard;
        if (blockGain > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            // Defer actual GainBlock to AfterSideTurnStart(CombatSide.Enemy) right after vanilla Creature.ClearBlock().
            _pendingHarvestBlock += blockGain;
        }

        if (!_awardedStrengthThisRound && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            _awardedStrengthThisRound = true;
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, HarvestStrengthGain, Owner, null);
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || wasRemovalPrevented)
            return;

        bool deferToDeathFlashback = Owner?.Monster is ThingsImaginationBeast imagBeast
            && imagBeast.WillPlayDeathFlashback(wasRemovalPrevented);
        await CleanupDoodleStateAsync(Owner, deferVisualReset: deferToDeathFlashback);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        await base.AfterRemoved(oldOwner);
        if (!IsMutable)
            return;

        bool deferToDeathFlashback = oldOwner?.IsDead == true
            && oldOwner.Monster is ThingsImaginationBeast imagBeast
            && imagBeast.WillPlayDeathFlashback(wasRemovalPrevented: false);
        await CleanupDoodleStateAsync(oldOwner, deferVisualReset: deferToDeathFlashback);
    }

    private async Task CleanupDoodleStateAsync(Creature? owner, bool deferVisualReset)
    {
        KillWhalePaintSurgeTween();
        _pendingHarvestBlock = 0;
        ClearAllPendingQueues();
        _collageScrapBagByPlayer.Clear();
        _lastCollageScrapByPlayer.Clear();
        _harvestedThisTurn.Clear();
        await RestoreAllDeconstructedPairsAsync(toHand: true, playReassembleVfx: !CombatManager.Instance.IsOverOrEnding);
        await ClearStyleAfflictionsInCombatAsync(keepFormId: null, combatStateOverride: owner?.CombatState);

        if (_visualCleanupHandled)
            return;

        _visualCleanupHandled = true;
        if (!deferVisualReset)
        {
            SyncVisualAtmosphere(active: false, progress: 0f, surge: 0f, instant: false, fadeSeconds: 2.2f, ownerOverride: owner);
        }
    }

    private async Task ClearStyleAfflictionsInCombatAsync(string? keepFormId, ICombatState? combatStateOverride = null)
    {
        ClearNonDeconstructedStyleAfflictionsSync(keepFormId, combatStateOverride);

        ICombatState? combatState = combatStateOverride ?? (IsMutable && Owner != null ? CombatState : null);
        if (combatState == null ||
            string.Equals(keepFormId, PicassoImaginationForm.PicassoFormId, StringComparison.Ordinal))
        {
            return;
        }

        // Also purge any orphaned cloned ThingsDeconstructed fragments (e.g. Dual Wield / Nightmare copies)
        // that are not tracked in _deconstructedPairs so no dead 1-cost blank halves linger in the deck!
        foreach (Player player in combatState.Players)
        {
            PlayerCombatState? pcs = player.PlayerCombatState;
            if (pcs == null)
                continue;

            bool removedOrphan = false;
            foreach (CardModel card in pcs.AllCards.ToArray())
            {
                if (card.Affliction is ThingsDeconstructed)
                {
                    await RemoveFragmentSilentlyAsync(card);
                    removedOrphan = true;
                }
            }

            if (removedOrphan)
            {
                pcs.RecalculateCardValues();
            }
        }
    }

    private void ClearNonDeconstructedStyleAfflictionsSync(string? keepFormId, ICombatState? combatStateOverride = null)
    {
        ICombatState? combatState = combatStateOverride ?? (IsMutable && Owner != null ? CombatState : null);
        if (combatState == null)
            return;

        bool keepScribbled = string.Equals(keepFormId, StarryNightImaginationForm.StarryNightFormId, StringComparison.Ordinal);
        bool keepCollaged = string.Equals(keepFormId, CollageImaginationForm.CollageFormId, StringComparison.Ordinal);
        bool keepBlankSpace = string.Equals(keepFormId, InkWashImaginationForm.InkWashFormId, StringComparison.Ordinal);
        bool keepAscii = string.Equals(keepFormId, AsciiImaginationForm.AsciiFormId, StringComparison.Ordinal);

        foreach (Player player in combatState.Players)
        {
            PlayerCombatState? pcs = player.PlayerCombatState;
            if (pcs == null)
                continue;

            bool clearedAnyForPlayer = false;
            bool clearedAsciiForPlayer = false;
            using (ThingsAsciiEncoded.BeginPlayerBatch(keepAscii ? null : player))
            {
                foreach (CardModel card in pcs.AllCards.ToArray())
                {
                    if (card.Pile?.Type == PileType.Play)
                        continue;

                    if (!keepScribbled && card.Affliction is ThingsScribbled)
                    {
                        NScribbledCardOverlay.PlayWashOff(card);
                        CardCmd.ClearAffliction(card);
                        clearedAnyForPlayer = true;
                    }
                    else if (!keepCollaged && card.Affliction is ThingsCollaged)
                    {
                        NCollagedCardOverlay.PlayPeelOff(card);
                        CardCmd.ClearAffliction(card);
                        clearedAnyForPlayer = true;
                    }
                    else if (!keepBlankSpace && card.Affliction is ThingsBlankSpace)
                    {
                        NBlankSpaceCardOverlay.PlayInkLiftVfx(card);
                        CardCmd.ClearAffliction(card);
                        clearedAnyForPlayer = true;
                    }
                    else if (!keepAscii && card.Affliction is ThingsAsciiEncoded)
                    {
                        CardCmd.ClearAffliction(card);
                        clearedAnyForPlayer = true;
                        clearedAsciiForPlayer = true;
                    }
                }
            }

            if (clearedAsciiForPlayer)
            {
                // RefreshHandOverlays already runs SyncHandScalingModesOnly + RecalculateCardValues + single preview/visual pass.
                NAsciiCardOverlay.RefreshHandOverlays(player);
            }
            else if (clearedAnyForPlayer)
            {
                pcs.RecalculateCardValues();
            }
        }
    }

    private void SyncVisualAtmosphere(
        bool active,
        float progress,
        float surge,
        bool instant,
        float fadeSeconds,
        float surgeDecaySeconds = 1.6f,
        Creature? ownerOverride = null)
    {
        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            if (active && _paintStage >= MaxPaintStage)
            {
                bg.SetMoodWeights(_activeStyle.FullMoodWeights, _activeStyle.FullLogicalMood, instant, fadeSeconds);
            }
            else if (active && _activeStyle.IsFullWorld)
            {
                float t = Math.Clamp(progress, 0f, 1f);
                Vector3 daylight = new(1.0f, 0.0f, 0.0f);
                Vector3 blended = daylight.Lerp(_activeStyle.FullMoodWeights, t);
                JourneySkyMood mood = t >= 0.60f ? _activeStyle.FullLogicalMood : JourneySkyMood.Daylight;
                bg.SetMoodWeights(blended, mood, instant, fadeSeconds);
            }
            else
            {
                int moodStage = active ? _paintStage : 0;
                var (weights, logicalMood) = GetStageSkyMood(moodStage);
                bg.SetMoodWeights(weights, logicalMood, instant, fadeSeconds);
            }

            bg.SetImaginationStyleProgress(_activeStyle, active, progress, surge, instant, fadeSeconds, surgeDecaySeconds);
        }

        SyncMonsterVisuals(
            _activeStyle,
            active,
            progress,
            surge,
            instant: instant,
            surgeDecaySeconds: surgeDecaySeconds,
            ownerOverride: ownerOverride);
    }

    private void KillWhalePaintSurgeTween()
    {
        if (_whalePaintSurgeTween != null && GodotObject.IsInstanceValid(_whalePaintSurgeTween))
        {
            _whalePaintSurgeTween.Kill();
        }
        _whalePaintSurgeTween = null;
    }

    private void SyncMonsterVisuals(
        ImaginationCorridorStyleSpec style,
        bool active,
        float progress,
        float surge,
        ImaginationCorridorStyleSpec? previousStyle = null,
        bool triggerRadialMorph = false,
        float morphWaveDurationSeconds = 1.35f,
        bool instant = false,
        float surgeDecaySeconds = 1.6f,
        Creature? ownerOverride = null)
    {
        Creature? targetOwner = ownerOverride ?? (IsMutable ? Owner : null);
        if (targetOwner == null ||
            NCombatRoom.Instance?.GetCreatureNode(targetOwner) is not { Visuals.SpineBody: { } spineBody } creatureNode ||
            !GodotObject.IsInstanceValid(creatureNode))
            return;

        string? desiredSkinName = active ? style.SpineSkinName : "default";
        if (!string.IsNullOrWhiteSpace(desiredSkinName))
        {
            var skeleton = spineBody.GetSkeleton();
            if (skeleton != null)
            {
                // Check skin presence before switching (guards third-party rig replacements) and dispose only the transient MegaSkin wrapper, never shared MegaSkeletonDataResource.
                var skin = skeleton.GetData()?.FindSkin(desiredSkinName);
                if (skin != null)
                {
                    try
                    {
                        skeleton.SetSkin(skin);
                        skeleton.SetSlotsToSetupPose();
                    }
                    finally
                    {
                        (skin as IDisposable)?.Dispose();
                    }
                }
            }
        }

        if (spineBody.GetNormalMaterial() is ShaderMaterial whaleMat &&
            GodotObject.IsInstanceValid(whaleMat))
        {
            KillWhalePaintSurgeTween();
            float clampedSurge = active ? Math.Clamp(surge, 0f, 1f) : 0f;
            ThingsImaginationBeast.SyncDoodleMaterialVariant(whaleMat);
            whaleMat.SetShaderParameter(ParamStarryIntensity, active ? progress : 0f);
            whaleMat.SetShaderParameter(ParamPaintSurge, clampedSurge);
            if (clampedSurge > 0.001f && !instant && surgeDecaySeconds > 0.001f && creatureNode.IsInsideTree())
            {
                Tween tween = creatureNode.CreateTween();
                tween.TweenMethod(
                    Callable.From<float>(u =>
                    {
                        if (GodotObject.IsInstanceValid(whaleMat))
                        {
                            float smooth = 1f - u * u * (3f - 2f * u);
                            whaleMat.SetShaderParameter(ParamPaintSurge, clampedSurge * smooth);
                        }
                    }),
                    0.0f,
                    1.0f,
                    surgeDecaySeconds);
                tween.Finished += () =>
                {
                    if (GodotObject.IsInstanceValid(whaleMat))
                    {
                        whaleMat.SetShaderParameter(ParamPaintSurge, 0f);
                    }
                    if (ReferenceEquals(_whalePaintSurgeTween, tween))
                    {
                        _whalePaintSurgeTween = null;
                    }
                };
                _whalePaintSurgeTween = tween;
            }
            whaleMat.SetShaderParameter(ParamStyleTint, active
                ? ImaginationCorridorStyleSpec.ColorToVec3(style.MonsterStyleTint)
                : Vector3.One);
            whaleMat.SetShaderParameter(ParamFlowSpeed, active
                ? Math.Clamp(style.MonsterFlowSpeed, 0.05f, 4.0f)
                : 1.0f);
            whaleMat.SetShaderParameter(ParamMotionMode, active ? style.MotionMode : 0.0f);
        }

        bool runBodyMorph = active &&
            triggerRadialMorph &&
            previousStyle != null &&
            !string.Equals(previousStyle.StyleId, style.StyleId, StringComparison.Ordinal);

        if (runBodyMorph)
        {
            NImaginationBeastFormMorph.EnsureOnCreature(creatureNode)?.StartMorph(
                creatureNode,
                previousStyle!,
                style,
                waveDurationSeconds: morphWaveDurationSeconds,
                instant: false);
        }
        else
        {
            creatureNode.GetNodeOrNull<NImaginationBeastFormMorph>(NImaginationBeastFormMorph.NodeName)
                ?.CancelMorph(creatureNode);
            bool collageActive = active && ImaginationCorridorStyleSpec.IsCollageMotionMode(style.MotionMode);
            bool picassoActive = active && ImaginationCorridorStyleSpec.IsPicassoMotionMode(style.MotionMode);
            bool inkWashActive = active && ImaginationCorridorStyleSpec.IsInkWashMotionMode(style.MotionMode);
            bool aeroActive = active && ImaginationCorridorStyleSpec.IsAeroMotionMode(style.MotionMode);
            bool maximalistActive = active && ImaginationCorridorStyleSpec.IsMaximalistMotionMode(style.MotionMode);
            bool realismActive = active && ImaginationCorridorStyleSpec.IsRealismMotionMode(style.MotionMode);
            bool asciiActive = active && !realismActive && ImaginationCorridorStyleSpec.IsAsciiMotionMode(style.MotionMode);
            bool starryActive = active && !collageActive && !picassoActive && !inkWashActive && !aeroActive && !maximalistActive && !asciiActive && !realismActive;
            NCollageBeastTheatreProps.SyncOnCreature(creatureNode, collageActive, progress);
            NPicassoBeastTheatreProps.SyncOnCreature(creatureNode, picassoActive, progress);
            NInkWashBeastTheatreProps.SyncOnCreature(creatureNode, inkWashActive, progress);
            if (aeroActive)
            {
                NAeroBeastTheatreProps.EnsureAttached(creatureNode);
            }
            NAeroBeastTheatreProps.SetActive(creatureNode, aeroActive, aeroActive ? 1f : 0f);
            if (maximalistActive)
            {
                NMaximalistBeastTheatreProps.EnsureAttached(creatureNode);
            }
            NMaximalistBeastTheatreProps.SetActive(creatureNode, maximalistActive, maximalistActive ? 1f : 0f);
            if (asciiActive)
            {
                NAsciiBeastTheatreProps.EnsureAttached(targetOwner);
            }
            NAsciiBeastTheatreProps.SyncOnCreature(targetOwner, asciiActive ? progress : 0.0f, instant: instant);
            NRealismBeastTheatreProps.SyncOnCreature(targetOwner, realismActive);
            NStarryBeastAuraProps.SyncOnCreature(
                creatureNode,
                starryActive,
                starryActive ? Math.Clamp(0.45f + 0.55f * progress, 0.45f, 1.0f) : 0.0f);
        }
    }

    /// <summary>
    /// Splits one eligible card in <paramref name="player"/>'s Hand into two paired 1-cost Retain
    /// <see cref="ThingsDeconstructed"/> fragments (Portrait Half + Description Half), removing the
    /// original card cleanly without Exhaust hooks and tracking the pair for exact reassembly.
    /// </summary>
    public async Task<DeconstructedCardPair?> DeconstructCardInHandAsync(Player player, CardModel originalCard)
    {
        AssertMutable();
        if (CombatState == null || player.PlayerCombatState is not { } pcs)
            return null;
        if (originalCard.Pile?.Type != PileType.Hand)
            return null;
        if (!ModelDb.Affliction<ThingsDeconstructed>().CanAfflict(originalCard))
            return null;

        Vector2? splitGlobalPos = null;
        if (NCard.FindOnTable(originalCard) is { } origNode &&
            GodotObject.IsInstanceValid(origNode) &&
            origNode.IsInsideTree())
        {
            splitGlobalPos = origNode.GlobalPosition;
        }

        // 1. Clone BOTH fragments BEFORE removing originalCard from Hand so CombatState registration & visual identity stay intact.
        CardModel portraitHalf = CloneCombatCard(originalCard);
        CardModel descriptionHalf = CloneCombatCard(originalCard);

        int pairId = _nextDeconstructedPairId++;
        PrepareDeconstructedFragment(portraitHalf);
        PrepareDeconstructedFragment(descriptionHalf);

        ThingsDeconstructed? portraitAff = await CardCmd.Afflict<ThingsDeconstructed>(portraitHalf, 1m);
        ThingsDeconstructed? descAff = await CardCmd.Afflict<ThingsDeconstructed>(descriptionHalf, 1m);
        if (portraitAff == null || descAff == null)
        {
            await CardPileCmd.RemoveFromCombat(portraitHalf, skipVisuals: true);
            await CardPileCmd.RemoveFromCombat(descriptionHalf, skipVisuals: true);
            return null;
        }

        portraitAff.InitializeFragment(pairId, DeconstructedFragmentKind.Portrait);
        descAff.InitializeFragment(pairId, DeconstructedFragmentKind.Description);

        // 2. Remove originalCard silently (no Exhaust hooks, no Exhaust smoke/sound, clean NPlayerHand teardown).
        RemoveTableCardVisualWithoutExhaustVfx(originalCard, out NCard? deferredQueueCard);
        await CardPileCmd.RemoveFromCombat(originalCard, skipVisuals: true);
        if (deferredQueueCard != null &&
            GodotObject.IsInstanceValid(deferredQueueCard) &&
            NCombatRoom.Instance?.Ui?.PlayQueue is { } playQueue &&
            GodotObject.IsInstanceValid(playQueue))
        {
            playQueue.RemoveCardFromQueueForCancellation(deferredQueueCard);
        }

        var pair = new DeconstructedCardPair
        {
            PairId = pairId,
            Owner = player,
            OriginalCard = originalCard,
            PortraitHalf = portraitHalf,
            DescriptionHalf = descriptionHalf,
        };
        _deconstructedPairs[pairId] = pair;

        // 3. Add both fragments into Hand with isChangingOwners: true so AfterCardEnteredCombat hooks do NOT falsely fire!
        await CardPileCmd.Add(
            [portraitHalf, descriptionHalf],
            pcs.Hand,
            CardPilePosition.Bottom,
            clonedBy: null,
            skipVisuals: false,
            isChangingOwners: true);

        NDeconstructedCardOverlay.PlaySplitCardVfx(splitGlobalPos);
        return pair;
    }

    private CardModel CloneCombatCard(CardModel original) =>
        CombatState is CombatState concreteCombatState
            ? concreteCombatState.CloneCard(original)
            : original.CreateClone();

    private static void PrepareDeconstructedFragment(CardModel fragment)
    {
        // Strip cloned enchantments & replay stacks so playing a no-effect fragment NEVER runs Enchantment.OnPlay!
        fragment.ClearEnchantmentInternal();
        fragment.ClearAfflictionInternal();
        fragment.BaseReplayCount = 0;
        STS2_Things.Platform.Sts2VersionSeam.ResetCardExtraReplayThisTurn(fragment);
        // Strip Ethereal/Sly/Exhaust/Unplayable because Ethereal runs BEFORE Retain and would exhaust the fragment!
        fragment.RemoveKeyword(CardKeyword.Ethereal);
        fragment.RemoveKeyword(CardKeyword.Sly);
        fragment.RemoveKeyword(CardKeyword.Exhaust);
        fragment.RemoveKeyword(CardKeyword.Unplayable);
        fragment.AddKeyword(CardKeyword.Retain);
        fragment.EnergyCost.SetThisCombat(ThingsDeconstructed.FragmentEnergyCost);
        fragment.InvokeEnergyCostChanged();
        fragment.SetStarCostThisCombat(0);
    }

    private async Task HandleDeconstructedFragmentPlayedAsync(CardModel fragment, ThingsDeconstructed deconstructed)
    {
        if (!_deconstructedPairs.TryGetValue(deconstructed.PairId, out DeconstructedCardPair? pair) || pair.Restored)
            return;

        bool isPortrait = ReferenceEquals(fragment, pair.PortraitHalf);
        bool isDesc = ReferenceEquals(fragment, pair.DescriptionHalf);
        if (!isPortrait && !isDesc)
            return;

        if (isPortrait)
        {
            pair.PortraitPlayed = true;
        }
        else
        {
            pair.DescriptionPlayed = true;
        }

        if (pair.PortraitPlayed && pair.DescriptionPlayed)
        {
            await RestoreDeconstructedPairAsync(pair, toHand: true, playReassembleVfx: true);
        }
    }

    private async Task RescueExhaustedDeconstructedPairAsync(int pairId, CardModel exhaustedFragment)
    {
        if (!_deconstructedPairs.TryGetValue(pairId, out DeconstructedCardPair? pair) || pair.Restored)
            return;

        bool isPortrait = ReferenceEquals(exhaustedFragment, pair.PortraitHalf);
        bool isDesc = ReferenceEquals(exhaustedFragment, pair.DescriptionHalf);
        if (!isPortrait && !isDesc)
            return;

        CardModel sibling = isPortrait
            ? pair.DescriptionHalf
            : pair.PortraitHalf;
        await RemoveFragmentSilentlyAsync(sibling);
        await RestoreDeconstructedPairAsync(pair, toHand: false, playReassembleVfx: false);
    }

    private async Task RestoreAllDeconstructedPairsAsync(bool toHand, bool playReassembleVfx)
    {
        if (_deconstructedPairs.Count == 0)
            return;

        DeconstructedCardPair[] pairs = _deconstructedPairs.Values.ToArray();
        foreach (DeconstructedCardPair pair in pairs)
        {
            await RemoveFragmentSilentlyAsync(pair.PortraitHalf);
            await RemoveFragmentSilentlyAsync(pair.DescriptionHalf);
            await RestoreDeconstructedPairAsync(pair, toHand: toHand, playReassembleVfx: playReassembleVfx);
        }
        _deconstructedPairs.Clear();
    }

    private async Task RestoreDeconstructedPairAsync(DeconstructedCardPair pair, bool toHand, bool playReassembleVfx)
    {
        if (pair.Restored)
            return;

        pair.Restored = true;
        _deconstructedPairs.Remove(pair.PairId);

        CardModel original = pair.OriginalCard;
        original.HasBeenRemovedFromState = false;

        PlayerCombatState? pcs = pair.Owner.PlayerCombatState;
        if (pcs == null)
            return;

        if (pair.Owner.Creature.IsDead)
        {
            // Vanilla CardPileCmd.Add skips dead creatures (returning success: false without
            // mutating the pile), so return the card straight to DiscardPile with no visuals
            // so co-op revival preserves the player's original card.
            if (original.Pile == null && !pcs.DiscardPile.Cards.Contains(original))
            {
                pcs.DiscardPile.AddInternal(original, -1, silent: true);
                pcs.DiscardPile.InvokeContentsChanged();
                pcs.RecalculateCardValues();
            }
            return;
        }

        // Native CardPileCmd.Add automatically overflows to Discard if Hand is already at 10 cards!
        CardPile targetPile = toHand ? pcs.Hand : pcs.DiscardPile;
        await CardPileCmd.Add(
            [original],
            targetPile,
            CardPilePosition.Bottom,
            clonedBy: null,
            skipVisuals: CombatManager.Instance.IsOverOrEnding,
            isChangingOwners: true);

        pcs.RecalculateCardValues();

        if (playReassembleVfx && !CombatManager.Instance.IsOverOrEnding)
        {
            NDeconstructedCardOverlay.PlayReassembleCompleteVfx(original);
            if (IsMutable && Owner != null && Owner.Powers.Contains(this))
            {
                Flash();
            }
        }
    }

    private static async Task RemoveFragmentSilentlyAsync(CardModel fragment)
    {
        if (fragment.Affliction is ThingsDeconstructed deconstructed)
        {
            deconstructed.TryMarkConsumed();
        }

        if (fragment.HasBeenRemovedFromState && fragment.Pile == null)
            return;

        RemoveTableCardVisualWithoutExhaustVfx(fragment, out NCard? deferredQueueCard);
        await CardPileCmd.RemoveFromCombat(fragment, skipVisuals: true);
        if (deferredQueueCard != null &&
            GodotObject.IsInstanceValid(deferredQueueCard) &&
            NCombatRoom.Instance?.Ui?.PlayQueue is { } playQueue &&
            GodotObject.IsInstanceValid(playQueue))
        {
            playQueue.RemoveCardFromQueueForCancellation(deferredQueueCard);
        }
    }

    internal static void RemoveTableCardVisualWithoutExhaustVfx(CardModel card, out NCard? deferredQueueCard)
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

    private static void RandomizeScribbledCardCost(CardModel card, Player player)
    {
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0)
            return;

        int rolled = player.RunState.Rng.CombatEnergyCosts.NextInt(
            ThingsScribbled.MinScrambledCost,
            ThingsScribbled.MaxScrambledCostInclusive + 1);
        card.EnergyCost.SetThisTurnOrUntilPlayed(rolled);
        card.InvokeEnergyCostChanged();
    }

    private static void RandomizeCollagedCardCost(CardModel card, ThingsCollaged collaged, Player player)
    {
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0)
            return;

        int rolled = player.RunState.Rng.CombatEnergyCosts.NextInt(
            ThingsCollaged.MinCollageCost,
            ThingsCollaged.MaxCollageCostInclusive + 1);
        collaged.ApplyScrambledCost(card, rolled);
    }

    private CollageScrapKind DrawNextCollageScrapKind(
        Player player,
        HashSet<CollageScrapKind> activeInHand,
        Rng rng)
    {
        if (!_collageScrapBagByPlayer.TryGetValue(player, out List<CollageScrapKind>? bag))
        {
            bag = new List<CollageScrapKind>(ThingsCollaged.ScrapKindCount);
            _collageScrapBagByPlayer[player] = bag;
        }

        // First look in the remaining un-drawn bag for a kind not already active in Hand.
        int pickIndex = -1;
        for (int i = 0; i < bag.Count; i++)
        {
            if (!activeInHand.Contains(bag[i]))
            {
                pickIndex = i;
                break;
            }
        }

        if (pickIndex < 0)
        {
            // Refill with all distinct collage scrap kinds and Fisher-Yates shuffle deterministically.
            bag.Clear();
            for (int k = 0; k < ThingsCollaged.ScrapKindCount; k++)
            {
                bag.Add((CollageScrapKind)k);
            }

            for (int i = bag.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (bag[i], bag[j]) = (bag[j], bag[i]);
            }

            // Avoid back-to-back repeats across shuffle-bag refill boundaries.
            if (_lastCollageScrapByPlayer.TryGetValue(player, out CollageScrapKind lastDrawn) &&
                bag.Count > 1 &&
                bag[0] == lastDrawn)
            {
                int swapIdx = 1 + rng.NextInt(bag.Count - 1);
                (bag[0], bag[swapIdx]) = (bag[swapIdx], bag[0]);
            }

            for (int i = 0; i < bag.Count; i++)
            {
                if (!activeInHand.Contains(bag[i]))
                {
                    pickIndex = i;
                    break;
                }
            }

            if (pickIndex < 0)
            {
                pickIndex = 0;
            }
        }

        CollageScrapKind drawn = bag[pickIndex];
        bag.RemoveAt(pickIndex);
        activeInHand.Add(drawn);
        _lastCollageScrapByPlayer[player] = drawn;
        return drawn;
    }

    private static List<CardModel> PickDeterministicCards(List<CardModel> pool, int count, Rng rng)
    {
        var remaining = new List<CardModel>(pool);
        var picked = new List<CardModel>(Math.Min(count, remaining.Count));
        while (picked.Count < count && remaining.Count > 0)
        {
            int idx = rng.NextInt(remaining.Count);
            picked.Add(remaining[idx]);
            remaining.RemoveAt(idx);
        }

        return picked;
    }

    private void UpdateDynamicVars()
    {
        DynamicVars["PaintPct"].BaseValue = GetStagePercent(_paintStage);
        DynamicVars["BlockGain"].BaseValue = HarvestBlockPerCard;
        DynamicVars["StrengthGain"].BaseValue = HarvestStrengthGain;
    }
}
