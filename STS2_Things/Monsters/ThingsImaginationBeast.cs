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
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Audio;
using STS2_Things.Cards;
using STS2_Things.Compatibility;
using STS2_Things.Compatibility.Mods;
using STS2_Things.Config;
using STS2_Things.Hooks;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 想象之兽 (Beast of Imagination) — Act 3 "Journey" (征程) Boss.
/// Colossal floating doodle-whale born from the Spire's timeline ("Scribbles" / "The Architect").
///
/// Multi-Form State Machine Architecture (2-move cadence, 18 active MoveStates across 8 forms + Starry Night opening):
///   - Opening Phase (<see cref="ImaginationBeastPhase.OpeningPaintOver"/>):
///       Fixed opening form (<see cref="StarryNightImaginationForm"/>) immediately paints the Journey corridor
///       0% -&gt; 100% on Turn 1 across a 2-move opening (T1–T2):
///         T1 BRUSH_SWEEP_MOVE    (0% -&gt; 100% immediate full Starry Night paint-over)
///         T2 STAR_TAIL_SLAM_MOVE (2-hit + Block + Strength + 1 Doodle; switches form after T2)
///   - Form Cycle Phase (<see cref="ImaginationBeastPhase.FormCycle"/>):
///       Immediately after T2 (<see cref="StarTailSlamMoveId"/>), <see cref="OpeningCompleteRouterId"/>
///       switches via <see cref="ImaginationFormRotationBag"/> into the next registered form (or falls back
///       into Starry Night's 2-move cycle IMPASTO_TIDE -&gt; STARRY_DELUGE when only 1 form is registered).
///       At the completion of each form's cycle, <see cref="ImaginationFormRotationBag"/> deterministically draws the
///       next non-repeating form using synchronized <c>RunRng.MonsterAi</c>, invoking <c>OnExitFormAsync</c> -&gt;
///       card affliction handoff -&gt; one-shot radial wave scene replacement radiating from the Beast's center -&gt;
///       <c>OnEnterFormAsync</c>, and <see cref="FormSwitchRouterId"/> routes cleanly into the new form's first cycle move.
/// </summary>
public sealed class ThingsImaginationBeast : ThingsSpineMonster
{
    public const string BrushSweepTrigger = "BrushSweep";
    public const string RewriteSurgeTrigger = "RewriteSurge";
    public const string TailSlamTrigger = "TailSlam";
    public const string TwinCleaveTrigger = "TwinCleave";
    public const string StarryDelugeTrigger = "StarryDeluge";
    public const string ImpastoTideTrigger = "ImpastoTide";
    public const string ManicDraftTrigger = "ManicDraft";

    public const string BrushSweepMoveId = "BRUSH_SWEEP_MOVE";
    public const string RewriteSurgeMoveId = "REWRITE_SURGE_MOVE";
    public const string StarTailSlamMoveId = "STAR_TAIL_SLAM_MOVE";
    public const string StarryDelugeMoveId = "STARRY_DELUGE_MOVE";
    public const string ImpastoTideMoveId = "IMPASTO_TIDE_MOVE";
    public const string ManicDraftMoveId = "MANIC_DRAFT_MOVE";

    public const string OpeningSelectRouterId = "IMAGINATION_OPENING_SELECT_ROUTER";
    public const string OpeningCompleteRouterId = "IMAGINATION_OPENING_COMPLETE_ROUTER";
    public const string FormSwitchRouterId = "IMAGINATION_FORM_SWITCH_ROUTER";

    public const float BrushSweepContact = 0.56f;
    public const float BrushSweepDuration = 1.45f;
    public const float RewriteSurgeRelease = 0.62f;
    public const float RewriteSurgeDuration = 1.55f;
    public static readonly float[] TailSlamContacts = [0.48f, 0.94f];
    public const float TailSlamDuration = 1.60f;
    public const float StarryDelugeCast = 0.42f;
    public const float StarryDelugeContact = 0.78f;
    public const float StarryDelugeDuration = 1.85f;
    public static readonly float[] ImpastoTideContacts = [0.42f, 0.74f, 1.06f];
    public const float ImpastoTideDuration = 1.65f;
    public const float ManicDraftRelease = 0.60f;
    public const float ManicDraftDuration = 1.50f;
    public const float DefaultStyleWaveDuration = 1.35f;

    // All FMOD event paths verified in both v114.0 and v111.1 shipped banks (unique per form).
    private const string BrushSweepSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_attack";
    private const string RewriteCastSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_buff";
    private const string TailSlamSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string StarryDelugeSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    private const string ImpastoTideSfx = "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_attack_dive";
    private const string ManicDraftSfx = "event:/sfx/enemy/enemy_attacks/obscura/obscura_summon";

    private bool _corridorInitialized;
    private IReadOnlyList<IImaginationBeastForm> _registeredForms = ImaginationBeastFormCatalog.CreateDefaultForms();
    private Dictionary<string, IImaginationBeastForm> _formsById = new(StringComparer.Ordinal);
    private Dictionary<string, ImaginationFormMoveSet> _moveSetsByFormId = new(StringComparer.Ordinal);
    private string[] _orderedFormIds = [];
    private string _openingFormId = StarryNightImaginationForm.StarryNightFormId;
    private ImaginationBeastPhase _phase = ImaginationBeastPhase.OpeningPaintOver;
    private ImaginationFormRotationBag _formBag = new();
    private int _formSwitchCount;
    private bool _switchedDuringCurrentCycle;
    private bool _openingEnteredForm;
    private string? _forcedOpeningFormIdForTest;
    private bool _realismTriggered;
    private bool _pendingRealismSwitch;
    public const int BestiaryFormPageCount = 9;

    private List<string> _visitedFormIds = new();
    private int _igBestiaryFormPage = -1;
    private const ulong HurtVfxCooldownMsec = 90;

    private bool _deathFlashbackStarted;
    private bool _defeatStingerPrewarmed;
    private bool _perfProfileSubscribed;
    private ulong _lastHurtVfxTickMsec;

    public ImaginationBeastPhase Phase => _phase;
    public string OpeningFormId => _openingFormId;
    public string ActiveFormId => string.IsNullOrWhiteSpace(_formBag.ActiveFormId) ? _openingFormId : _formBag.ActiveFormId;
    public IImaginationBeastForm ActiveForm => ResolveForm(ActiveFormId);

    // Safe read-only expression helpers for intentgraph2 live & Bestiary per-form state machines
    // (0 = Starry opening, 1 = Starry revisit, 2 = Collage, 3 = Cubism, 4 = InkWash, 5 = Aero, 6 = Maximalist, 7 = ASCII, 8 = Realism).
    internal int IgBestiaryFormPage => _igBestiaryFormPage;

    internal int IgActiveFormState
    {
        get
        {
            if (_igBestiaryFormPage >= 0)
            {
                return _igBestiaryFormPage switch
                {
                    0 => 0,
                    1 => 1,
                    2 => 2,
                    3 => 3,
                    4 => 4,
                    5 => 5,
                    6 => 6,
                    7 => 7,
                    8 => 8,
                    _ => 0,
                };
            }

            string formId = ActiveFormId;
            if (string.Equals(formId, StarryNightImaginationForm.StarryNightFormId, StringComparison.Ordinal))
            {
                return _phase == ImaginationBeastPhase.OpeningPaintOver && _formSwitchCount == 0 ? 0 : 1;
            }

            return formId switch
            {
                CollageImaginationForm.CollageFormId => 2,
                PicassoImaginationForm.PicassoFormId => 3,
                InkWashImaginationForm.InkWashFormId => 4,
                AeroImaginationForm.AeroFormId => 5,
                MaximalistImaginationForm.MaximalistFormId => 6,
                AsciiImaginationForm.AsciiFormId => 7,
                RealismImaginationForm.RealismFormId => 8,
                _ => _phase == ImaginationBeastPhase.OpeningPaintOver && _formSwitchCount == 0 ? 0 : 1,
            };
        }
    }

    /// <summary>
    /// Configures a mutable Bestiary/exporter preview instance to resolve one of the 9 split
    /// per-form IntentGraph pages (0 = Opening, 1 = Starry Revisit, 2 = Collage, 3 = Cubism,
    /// 4 = InkWash, 5 = Aero (One-Time), 6 = Maximalist, 7 = ASCII, 8 = Realism).
    /// Survives <see cref="MonsterModel.SetUpForCombat"/> without mutating combat RNG or state.
    /// </summary>
    internal void ConfigureIntentGraphPreviewState(int pageIndex)
    {
        AssertMutable();
        _igBestiaryFormPage = Math.Clamp(pageIndex, 0, BestiaryFormPageCount - 1);
    }

    public IReadOnlyList<IImaginationBeastForm> RegisteredForms => _registeredForms;
    public int FormSwitchCount => _formSwitchCount;
    public IReadOnlyList<string> RemainingFormBag => _formBag.RemainingBag;
    public IReadOnlyList<string> VisitedFormHistory => _visitedFormIds;
    public bool HasVisitedForm(string formId) =>
        !string.IsNullOrWhiteSpace(formId) &&
        _visitedFormIds.Contains(formId.Trim(), StringComparer.Ordinal);
    public bool HasTriggeredRealism => _realismTriggered;
    public bool HasPendingRealismSwitch => _pendingRealismSwitch;

    private void RecordVisitedForm(string? formId)
    {
        if (string.IsNullOrWhiteSpace(formId))
            return;

        string normalized = formId.Trim();
        if (_visitedFormIds.Count > 0 &&
            string.Equals(_visitedFormIds[^1], normalized, StringComparison.Ordinal))
        {
            return;
        }

        _visitedFormIds.Add(normalized);
    }

    internal void MarkRealismTriggered()
    {
        _realismTriggered = true;
        _pendingRealismSwitch = false;
    }

    public bool IsStyleNameActive
    {
        get
        {
            if (!IsMutable)
                return false;
            if (_phase == ImaginationBeastPhase.FormCycle || _formSwitchCount > 0)
                return true;
            ThingsFlowingScribblesPower? scribbles = TryGetCreature()?.GetPower<ThingsFlowingScribblesPower>();
            return scribbles != null && scribbles.PaintStage >= 1;
        }
    }

    public override LocString Title =>
        IsStyleNameActive ? GetFormTitleLocString(ActiveFormId) : base.Title;

    public LocString GetFormTitleLocString(string formId)
    {
        string normalized = string.IsNullOrWhiteSpace(formId)
            ? StarryNightImaginationForm.StarryNightFormId
            : formId;
        string key = $"THINGS_IMAGINATION_BEAST.formName.{normalized}";
        return LocString.Exists("monsters", key)
            ? L10NMonsterLookup(key)
            : base.Title;
    }

    public string GetBaseDisplayName() => base.Title.GetFormattedText();

    public string GetFormDisplayName(string formId) => GetFormTitleLocString(formId).GetFormattedText();

    public event Action<ImaginationFormTransitionContext>? FormSwitched;

    protected override string AssetSlug => "imagination_beast";
    protected override string AttackSfx => BrushSweepSfx;
    protected override string CastSfx => RewriteCastSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/owl_magistrate/owl_magistrate_hurt_flying";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/obscura/obscura_buff";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Magic;
    public override bool CanChangeScale => false;
    public override bool ShouldFadeAfterDeath => false;
    public override bool ShouldDisappearFromDoom => false;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 645, 600) + (IsDread() ? 25 : 0);

    public override int MaxInitialHp => MinInitialHp;

    internal int BrushSweepDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 21, 17) + (IsDread() ? 2 : 0);

    internal int RewriteBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    internal int RewriteStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 2, 1);

    internal int HeavyScribbleCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    internal int StarTailSlamDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 12, 11) + (IsDread() ? 1 : 0);

    internal int StarTailSlamBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 22, 18) + (IsDread() ? 3 : 0);

    internal int StarryDelugeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 27, 23) + (IsDread() ? 2 : 0);

    internal int ImpastoTideDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 7, 6) + (IsDread() ? 1 : 0);

    internal int ImpastoTideBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 30, 26) + (IsDread() ? 4 : 0);

    internal int ManicDraftBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 28, 24) + (IsDread() ? 4 : 0);

    internal int ManicDraftStrength => 1 + (IsDread() ? 1 : 0);

    internal const string DoodleShaderPath = "res://shaders/monsters/imagination_beast_doodle.gdshader";
    internal const string DoodleLowPerfShaderPath = "res://shaders/monsters/imagination_beast_doodle_lowperf.gdshader";

    internal static bool SyncDoodleMaterialVariant(ShaderMaterial? mat) =>
        ThingsPerfProfile.SyncMaterialShaderVariant(mat, DoodleShaderPath, DoodleLowPerfShaderPath);

    internal static void SyncCreatureDoodleShader(NCreature? creatureNode)
    {
        if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode))
            return;

        if (creatureNode.Visuals?.SpineBody?.GetNormalMaterial() is ShaderMaterial mat &&
            GodotObject.IsInstanceValid(mat))
        {
            SyncDoodleMaterialVariant(mat);
        }
    }

    private void SubscribePerfProfile()
    {
        if (!IsMutable || _perfProfileSubscribed)
            return;

        ThingsPerfProfile.Changed += OnPerfProfileChanged;
        _perfProfileSubscribed = true;
    }

    private void UnsubscribePerfProfile()
    {
        if (!_perfProfileSubscribed)
            return;

        ThingsPerfProfile.Changed -= OnPerfProfileChanged;
        _perfProfileSubscribed = false;
    }

    public override void BeforeRemovedFromRoom()
    {
        UnsubscribePerfProfile();
        base.BeforeRemovedFromRoom();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        UnsubscribePerfProfile();
        return base.AfterCombatEnd(room);
    }

    private void OnPerfProfileChanged()
    {
        if (!IsMutable || Creature == null || !Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
        {
            UnsubscribePerfProfile();
            return;
        }

        SyncCreatureDoodleShader(ResolveSelfCreatureNode());
    }

    private IImaginationBeastForm ResolveOpeningForm()
    {
        if (!string.IsNullOrWhiteSpace(_forcedOpeningFormIdForTest))
        {
            for (int i = 0; i < _registeredForms.Count; i++)
            {
                if (string.Equals(_registeredForms[i].FormId, _forcedOpeningFormIdForTest, StringComparison.Ordinal))
                    return _registeredForms[i];
            }
        }

        for (int i = 0; i < _registeredForms.Count; i++)
        {
            if (_registeredForms[i].IsOpeningForm)
                return _registeredForms[i];
        }

        return _registeredForms.Count > 0 ? _registeredForms[0] : new StarryNightImaginationForm();
    }

    internal ImaginationCorridorStyleSpec ResolveOpeningFormSpec() => ResolveOpeningForm().CorridorStyle;

    public override IEnumerable<string> AssetPaths => BuildAssetPaths();

    private IEnumerable<string> BuildAssetPaths()
    {
        IEnumerable<string> shared = base.AssetPaths.Concat(
        [
            ThingsPerfProfile.IsLowPerfEnabled ? DoodleLowPerfShaderPath : DoodleShaderPath,
            "res://materials/monsters/imagination_beast_doodle.tres",
            ThingsPerfProfile.IsLowPerfEnabled
                ? NAsciiCrtLowPerfFrameOverlay.ShaderPath
                : NAsciiCrtScreenOverlay.ShaderPath,
            "res://images/vfx/imagination_beast/ascii/ascii_glyph_ramp.png",
            ModelDb.Power<ThingsFlowingScribblesPower>().ResolvedBigIconPath,
            ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsPurityPower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsMaximalismPower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsDisenchantedPower>().ResolvedBigIconPath,
            ModelDb.Card<ThingsDoodleCard>().PortraitPath,
            ModelDb.Affliction<ThingsScribbled>().OverlayPath,
            NScribbledCardOverlay.EffectScenePath,
            "res://shaders/cards/scribbled_rim.gdshader",
            "res://materials/vfx/ui/card/scribbled/scribbled_rim.tres",
            "res://images/vfx/ui/card/scribbled/scribbled_card_rim.png",
            "res://images/vfx/ui/card/scribbled/scribbled_card_flow.png",
            "res://images/vfx/ui/card/scribbled/scribbled_card_vignette_masked.png",
            "res://images/vfx/ui/card/scribbled/scribbled_card_glow_masked.png",
            "res://images/vfx/ui/card/scribbled/scribbled_star_a.png",
            "res://images/vfx/ui/card/scribbled/scribbled_star_b.png",
            "res://images/vfx/ui/card/scribbled/scribbled_crescent.png",
        ]);

        // Under LowPerf, only preload the opening form's heavy 2048x960 corridor/flow/Spine/theatre assets;
        // subsequent forms stream asynchronously via NJourneyCorridorBackground.SetLowPerfThreadedLookaheadStyles.
        IEnumerable<string> formAssets = ThingsPerfProfile.IsLowPerfEnabled
            ? ResolveOpeningForm().GetAssetPaths()
            : _registeredForms.SelectMany(static form => form.GetAssetPaths());

        return shared.Concat(formAssets).Distinct();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _registeredForms = _registeredForms.ToArray();
        _formsById = new Dictionary<string, IImaginationBeastForm>(_formsById, StringComparer.Ordinal);
        _moveSetsByFormId = new Dictionary<string, ImaginationFormMoveSet>(_moveSetsByFormId, StringComparer.Ordinal);
        _orderedFormIds = _orderedFormIds.ToArray();
        _formBag = _formBag.Clone();
        _visitedFormIds = new List<string>(_visitedFormIds);
        _igBestiaryFormPage = -1;
        _deathFlashbackStarted = false;
        _defeatStingerPrewarmed = false;
        _perfProfileSubscribed = false;
        FormSwitched = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _corridorInitialized = false;
        _registeredForms = ImaginationBeastFormCatalog.CreateDefaultForms();
        _formsById = new Dictionary<string, IImaginationBeastForm>(StringComparer.Ordinal);
        _moveSetsByFormId = new Dictionary<string, ImaginationFormMoveSet>(StringComparer.Ordinal);
        _orderedFormIds = [];
        _openingFormId = StarryNightImaginationForm.StarryNightFormId;
        _phase = ImaginationBeastPhase.OpeningPaintOver;
        _formBag = new ImaginationFormRotationBag();
        _formSwitchCount = 0;
        _switchedDuringCurrentCycle = false;
        _openingEnteredForm = false;
        _forcedOpeningFormIdForTest = null;
        _realismTriggered = false;
        _pendingRealismSwitch = false;
        _visitedFormIds = new List<string>();
        _igBestiaryFormPage = -1;
        _deathFlashbackStarted = false;
        _defeatStingerPrewarmed = false;
        _perfProfileSubscribed = false;
        FormSwitched = null;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idle = new AnimState("idle_loop", isLooping: true);
        var brushSweep = new AnimState("brush_sweep") { NextState = idle };
        var rewriteSurge = new AnimState("rewrite_surge") { NextState = idle };
        var tailSlam = new AnimState("tail_slam") { NextState = idle };
        var twinCleave = new AnimState("twin_cleave") { NextState = idle };
        var starryDeluge = new AnimState("starry_deluge") { NextState = idle };
        var impastoTide = new AnimState("impasto_tide") { NextState = idle };
        var manicDraft = new AnimState("manic_draft") { NextState = idle };
        var attack = new AnimState("attack") { NextState = idle };
        var hurt = new AnimState("hurt") { NextState = idle };
        var summon = new AnimState("summon") { NextState = idle };
        var revive = new AnimState("revive") { NextState = idle };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idle);
        animator.AddAnyState(BrushSweepTrigger, brushSweep);
        animator.AddAnyState(RewriteSurgeTrigger, rewriteSurge);
        animator.AddAnyState(TailSlamTrigger, tailSlam);
        animator.AddAnyState(TwinCleaveTrigger, twinCleave);
        animator.AddAnyState(StarryDelugeTrigger, starryDeluge);
        animator.AddAnyState(ImpastoTideTrigger, impastoTide);
        animator.AddAnyState(ManicDraftTrigger, manicDraft);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attack);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);
        animator.AddAnyState(CreatureAnimator.deathTrigger, die);
        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);
        return animator;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        SubscribePerfProfile();
        SyncCreatureDoodleShader(ResolveSelfCreatureNode());
        await EnsureScribblesInitializedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        SubscribePerfProfile();
        SyncCreatureDoodleShader(ResolveSelfCreatureNode());
        await EnsureScribblesInitializedAsync();
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Creature ||
            delta >= 0 ||
            !Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Creature))
        {
            return Task.CompletedTask;
        }

        if (!_realismTriggered &&
            !_pendingRealismSwitch &&
            Creature.CurrentHp <= Creature.MaxHp / 2 &&
            _formsById.ContainsKey(RealismImaginationForm.RealismFormId))
        {
            _pendingRealismSwitch = true;
            // Preload Realism BGM + LowPerf threaded lookahead textures immediately (a full turn before the shutter morph) without touching RNG.
            PreloadDeterministicNextFormMusic();
        }

        if (!_defeatStingerPrewarmed &&
            Creature.MaxHp > 0 &&
            Creature.CurrentHp * 100m <= Creature.MaxHp * 35m)
        {
            _defeatStingerPrewarmed = true;
            ImaginationBeastBossMusicController.PreloadDefeatStinger();
        }

        // Local visual-only throttle so massive multi-hit bursts (e.g. replayed MyShinies at 1000+ Gold)
        // never spawn dozens of hurt-splash Node2Ds + bone lookups + CRT degauss triggers in one burst (F2 c20a032c).
        ulong nowMsec = Time.GetTicksMsec();
        bool allowHurtVfx = _lastHurtVfxTickMsec == 0
            || nowMsec < _lastHurtVfxTickMsec
            || nowMsec - _lastHurtVfxTickMsec >= HurtVfxCooldownMsec;
        NCreature? bossNode = allowHurtVfx ? ResolveSelfCreatureNode() : null;
        if (bossNode != null && GodotObject.IsInstanceValid(bossNode) && bossNode.IsInsideTree())
        {
            _lastHurtVfxTickMsec = nowMsec;
            float mode = ActiveForm.CorridorStyle.MotionMode;
            if (ImaginationCorridorStyleSpec.IsRealismMotionMode(mode))
            {
                NRealismBeastTheatreProps.PlayRealismHurtVfx(Creature);
            }
            else if (ImaginationCorridorStyleSpec.IsAsciiMotionMode(mode))
            {
                NAsciiBeastTheatreProps.EnsureAttached(Creature);
                NAsciiBeastTheatreProps.Find(Creature)?.PlayHurtGlitchShatterVfx();
            }
            else if (ImaginationCorridorStyleSpec.IsMaximalistMotionMode(mode))
            {
                NMaximalistBeastTheatreProps.EnsureAttached(bossNode)?.PlayHurtJewelShatterVfx();
            }
            else if (ImaginationCorridorStyleSpec.IsAeroMotionMode(mode))
            {
                NAeroBeastTheatreProps.EnsureAttached(bossNode);
                NAeroBeastTheatreProps.Find(bossNode)?.PlayHurtBubbleSplashVfx();
            }
            else if (ImaginationCorridorStyleSpec.IsInkWashMotionMode(mode))
            {
                NInkWashBeastTheatreProps.PlayHurtInkSplashVfx(bossNode);
            }
            else if (ImaginationCorridorStyleSpec.IsPicassoMotionMode(mode))
            {
                NPicassoBeastTheatreProps.PlayHurtPrismSplashVfx(bossNode);
            }
            else if (ImaginationCorridorStyleSpec.IsCollageMotionMode(mode))
            {
                NCollageBeastTheatreProps.PlayHurtScrapSplashVfx(bossNode);
            }
            else
            {
                NStarryBeastVfx.PlayHurtPaintSplashVfx(bossNode);
            }
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        await base.AfterSideTurnStart(side, participants, combatState);

        if (side == CombatSide.Player &&
            _pendingRealismSwitch &&
            !_realismTriggered &&
            Creature != null &&
            Creature.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            !ExternalCombatSimulationGuard.IsActive(Creature) &&
            _formsById.ContainsKey(RealismImaginationForm.RealismFormId))
        {
            _pendingRealismSwitch = false;
            _realismTriggered = true;
            await SwitchToFormAsync(
                RealismImaginationForm.RealismFormId,
                triggerRadialWave: true,
                forceImmediateMove: true);
        }
        else if (Creature != null &&
                 Creature.IsAlive &&
                 !CombatManager.Instance.IsOverOrEnding &&
                 !ExternalCombatSimulationGuard.IsActive(Creature))
        {
            PreloadDeterministicNextFormMusic();
            if (side == CombatSide.Player)
            {
                IntentGraph2Compatibility.NotifyImaginationBeastFormChanged(this);
            }
        }
    }

    /// <summary>
    /// Pre-requests the upcoming form's BGM thread-load (and LowPerf threaded corridor lookahead textures)
    /// early whenever the next form is already uniquely determined (pending Realism climax, queued move of
    /// a different form, or a single remaining eligible candidate in the rotation bag).
    /// Pure presentation hint: never mutates <see cref="_formBag"/> and never touches RNG.
    /// </summary>
    private void PreloadDeterministicNextFormMusic()
    {
        string? nextFormId = ResolveDeterministicNextFormId();
        if (nextFormId == null)
            return;

        ImaginationBeastBossMusicController.PreloadForm(nextFormId);

        if (ThingsPerfProfile.IsLowPerfEnabled &&
            !NonInteractiveMode.IsActive &&
            _formsById.TryGetValue(nextFormId, out IImaginationBeastForm? nextForm) &&
            NCombatRoom.Instance?.Background is NJourneyCorridorBackground corridorBg &&
            GodotObject.IsInstanceValid(corridorBg))
        {
            corridorBg.SetLowPerfThreadedLookaheadStyles(nextForm.CorridorStyle.StyleId);
        }
    }

    private string? ResolveDeterministicNextFormId()
    {
        if (_orderedFormIds.Length <= 1)
            return null;

        if (_pendingRealismSwitch &&
            !_realismTriggered &&
            _formsById.ContainsKey(RealismImaginationForm.RealismFormId))
        {
            return RealismImaginationForm.RealismFormId;
        }

        string activeId = ActiveFormId;

        // If the move state machine has already selected a NextMove belonging to a different form
        // (e.g., via fallback transition without consuming extra RNG), prewarm that exact form now.
        if (NextMove?.Id is { Length: > 0 } nextMoveId)
        {
            foreach (KeyValuePair<string, ImaginationFormMoveSet> pair in _moveSetsByFormId)
            {
                if (string.Equals(pair.Key, activeId, StringComparison.Ordinal))
                    continue;

                if (MoveSetContainsMoveId(pair.Value, nextMoveId))
                    return pair.Key;
            }
        }

        IReadOnlyList<string> remaining = _formBag.RemainingBag;
        string? soleCandidate = remaining.Count > 0
            ? FindSoleNextCandidate(remaining, activeId)
            : FindSoleNextCandidate(_orderedFormIds, activeId);
        if (soleCandidate != null)
            return soleCandidate;

        // Pure read-only lookahead: snapshot RunRng.MonsterAi via ToSerializable() into a throwaway Rng
        // and simulate DrawNextForm on a cloned rotation bag so live LowPerf combat can thread-preload
        // the exact Turn 2+ target form's 2048x960 textures & BGM a full turn early.
        // Strictly presentation-only: NEVER mutates RunRng, _formBag, or any combat state.
        if (!NonInteractiveMode.IsActive && RunRng?.MonsterAi is { } monsterAi)
        {
            var peekRng = new Rng(monsterAi.ToSerializable());
            ImaginationFormRotationBag peekBag = _formBag.Clone();
            string peeked = peekBag.DrawNextForm(
                _orderedFormIds,
                peekRng,
                id => ResolveForm(id).CanEnterForm(this),
                id => ResolveForm(id).IsRetiredForCombat(this));
            if (!string.IsNullOrWhiteSpace(peeked) &&
                !string.Equals(peeked, activeId, StringComparison.Ordinal) &&
                _formsById.ContainsKey(peeked))
            {
                return peeked;
            }
        }

        return null;
    }

    private string? FindSoleNextCandidate(IReadOnlyList<string> candidates, string activeId)
    {
        string? soleEligible = null;
        int eligibleCount = 0;
        string? soleFallback = null;
        int fallbackCount = 0;

        for (int i = 0; i < candidates.Count; i++)
        {
            string id = candidates[i];
            if (string.Equals(id, activeId, StringComparison.Ordinal) ||
                !_formsById.TryGetValue(id, out IImaginationBeastForm? form) ||
                form.IsRetiredForCombat(this))
                continue;

            fallbackCount++;
            soleFallback = id;

            if (form.CanEnterForm(this))
            {
                eligibleCount++;
                soleEligible = id;
                if (eligibleCount > 1)
                    return null;
            }
        }

        if (eligibleCount == 1)
            return soleEligible;

        return eligibleCount == 0 && fallbackCount == 1 ? soleFallback : null;
    }

    private static bool MoveSetContainsMoveId(ImaginationFormMoveSet moveSet, string moveId)
    {
        for (int i = 0; i < moveSet.OpeningMoves.Count; i++)
        {
            if (string.Equals(moveSet.OpeningMoves[i].Id, moveId, StringComparison.Ordinal))
                return true;
        }

        for (int i = 0; i < moveSet.CycleMoves.Count; i++)
        {
            if (string.Equals(moveSet.CycleMoves[i].Id, moveId, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public static NCreature? ResolveCreatureNodeIncludingDying(Creature? creature)
    {
        if (creature == null)
            return null;

        NCreature? active = Sts2VersionSeam.GetCreatureNode(creature);
        if (active != null && GodotObject.IsInstanceValid(active))
            return active;

        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        return room.RemovingCreatureNodes.FirstOrDefault(
            n => GodotObject.IsInstanceValid(n) && n.Entity == creature);
    }

    public bool WillPlayDeathFlashback(bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented)
            return false;

        if (_deathFlashbackStarted)
            return true;

        if (NonInteractiveMode.IsActive)
            return false;

        FastModeType fastMode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
        if (fastMode == FastModeType.Instant)
            return false;

        return ResolveCreatureNodeIncludingDying(Creature) != null;
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Creature || wasRemovalPrevented)
            return;

        if (_deathFlashbackStarted)
            return;

        if (!WillPlayDeathFlashback(wasRemovalPrevented))
        {
            UnsubscribePerfProfile();
            ImaginationBeastBossMusicController.TriggerDeathFinale(fastMode: false, instantMode: true);
            return;
        }

        NCreature? nCreature = ResolveCreatureNodeIncludingDying(Creature);
        if (nCreature == null || !GodotObject.IsInstanceValid(nCreature))
        {
            UnsubscribePerfProfile();
            ImaginationBeastBossMusicController.TriggerDeathFinale(fastMode: false, instantMode: true);
            return;
        }

        _deathFlashbackStarted = true;
        UnsubscribePerfProfile();

        NJourneyCorridorBackground? bg = NCombatRoom.Instance?.Background as NJourneyCorridorBackground;
        if (bg != null && !GodotObject.IsInstanceValid(bg))
            bg = null;

        Node? vfxParent = NCombatRoom.Instance?.CombatVfxContainer;
        if (vfxParent != null && !GodotObject.IsInstanceValid(vfxParent))
            vfxParent = null;

        bool isFast = (SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal) == FastModeType.Fast;
        ImaginationBeastBossMusicController.TriggerDeathFinale(fastMode: isFast, instantMode: false);
        NImaginationDeathController? controller = null;
        bool wasCancelled = false;
        try
        {
            controller = NImaginationDeathController.Start(
                nCreature,
                bg,
                vfxParent,
                ActiveFormId,
                _visitedFormIds,
                fastMode: isFast,
                deterministicMode: false);
            await controller.CompletionTask.WaitAsync(nCreature.DeathAnimCancelToken.Token);
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }
        catch (ObjectDisposedException)
        {
            wasCancelled = true;
        }
        catch (Exception ex)
        {
            wasCancelled = true;
            MegaCrit.Sts2.Core.Logging.Log.Warn($"[ThingsImaginationBeast] Death flashback aborted cleanly after error: {ex.Message}");
        }
        finally
        {
            if (controller != null && GodotObject.IsInstanceValid(controller))
            {
                controller.FinishAndCleanup(snapBackgroundToCalm: wasCancelled);
            }
            else if (bg != null && GodotObject.IsInstanceValid(bg))
            {
                // Fallback only if the controller was freed before FinishAndCleanup could reset bg.
                bg.SetActorShadowAlphaOverride(Creature, null);
                bg.SetDeathFlashbackCrtCap(null);
                bg.SetMoodWeights(
                    new Vector3(1.0f, 0.0f, 0.0f),
                    JourneySkyMood.Daylight,
                    instant: wasCancelled,
                    fadeSeconds: 0.25f,
                    apply: false);
                bg.SetImaginationStyleProgress(
                    ImaginationCorridorStyleSpec.StarryNight,
                    active: false,
                    progress: 0f,
                    surge: 0f,
                    instant: wasCancelled,
                    fadeSeconds: 0.25f);
            }
        }
    }

    private NCreature? ResolveSelfCreatureNode()
    {
        if (Creature == null)
            return null;
        return Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode();
    }

    internal static List<NCreature> ResolveAllAliveTargetNodes(IReadOnlyList<Creature> targets)
    {
        var nodes = new List<NCreature>(targets.Count);
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].IsAlive)
            {
                NCreature? node = Sts2VersionSeam.GetCreatureNode(targets[i]) ?? targets[i].GetCreatureNode();
                if (node != null && GodotObject.IsInstanceValid(node))
                {
                    nodes.Add(node);
                }
            }
        }

        return nodes;
    }

    private static NCreature? ResolveFirstAliveTargetNode(IReadOnlyList<Creature> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].IsAlive)
            {
                return Sts2VersionSeam.GetCreatureNode(targets[i]) ?? targets[i].GetCreatureNode();
            }
        }

        return null;
    }

    private async Task EnsureScribblesInitializedAsync()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        if (scribbles == null)
        {
            scribbles = await PowerCmd.Apply<ThingsFlowingScribblesPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        SubscribePerfProfile();
        SyncCreatureDoodleShader(ResolveSelfCreatureNode());

        if (!_corridorInitialized && scribbles != null)
        {
            IImaginationBeastForm openingForm = ResolveForm(_openingFormId);
            RecordVisitedForm(openingForm.FormId);
            scribbles.SetOpeningFormStyle(openingForm.FormId, openingForm.CorridorStyle);
            scribbles.SetPaintStage(0, surge: 0f, instant: true, fadeSeconds: 0f);
            if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground corridorBg &&
                GodotObject.IsInstanceValid(corridorBg))
            {
                if (!NonInteractiveMode.IsActive)
                {
                    AsciiGlyphAtlas.EnsureBakeStarted(corridorBg, NAsciiTheatreStage.GetMonoFont());
                    if (ThingsPerfProfile.IsLowPerfEnabled)
                    {
                        PreloadDeterministicNextFormMusic();
                    }
                    else
                    {
                        corridorBg.RequestThreadedPrewarmAllImaginationStyles();
                        NImaginationDeathVfx.PrewarmTextures();
                    }
                }

                _corridorInitialized = true;
            }
        }
    }

    /// <summary>
    /// Isolated test/dev channel for registering a custom set of art-style forms on a single
    /// mutable <see cref="ThingsImaginationBeast"/> combat instance without mutating canonical
    /// <see cref="ModelDb"/> prototypes or static globals.
    /// </summary>
    public void ConfigureFormsForTest(
        IReadOnlyList<IImaginationBeastForm> forms,
        string? forcedOpeningFormId = null)
    {
        AssertMutable();
        if (forms == null || forms.Count == 0)
            throw new ArgumentException("At least one form must be registered.", nameof(forms));

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (IImaginationBeastForm form in forms)
        {
            if (form == null)
                throw new ArgumentException("Form entry cannot be null.", nameof(forms));
            if (string.IsNullOrWhiteSpace(form.FormId))
                throw new ArgumentException("FormId cannot be empty.", nameof(forms));
            if (!seenIds.Add(form.FormId))
                throw new ArgumentException($"Duplicate FormId '{form.FormId}'.", nameof(forms));
        }

        if (!string.IsNullOrWhiteSpace(forcedOpeningFormId) && !seenIds.Contains(forcedOpeningFormId))
            throw new ArgumentException($"Forced opening form '{forcedOpeningFormId}' is not registered.", nameof(forcedOpeningFormId));

        _registeredForms = forms.ToArray();
        _forcedOpeningFormIdForTest = string.IsNullOrWhiteSpace(forcedOpeningFormId) ? null : forcedOpeningFormId;
        _corridorInitialized = false;
        _openingEnteredForm = false;
        ResetStateMachine();
        SetUpForCombat();

        if (Creature?.CombatState is { } combatState)
        {
            RollMove(combatState.PlayerCreatures);
        }

        ThingsFlowingScribblesPower? scribbles = Creature?.GetPower<ThingsFlowingScribblesPower>();
        if (scribbles != null)
        {
            IImaginationBeastForm openingForm = ResolveForm(_openingFormId);
            scribbles.SetOpeningFormStyle(openingForm.FormId, openingForm.CorridorStyle);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        IReadOnlyList<IImaginationBeastForm> forms = _registeredForms.Count > 0
            ? _registeredForms
            : ImaginationBeastFormCatalog.CreateDefaultForms();

        IImaginationBeastForm? explicitOpeningForm = !string.IsNullOrWhiteSpace(_forcedOpeningFormIdForTest)
            ? forms.FirstOrDefault(f => string.Equals(f.FormId, _forcedOpeningFormIdForTest, StringComparison.Ordinal))
            : forms.FirstOrDefault(f => f.IsOpeningForm);
        IImaginationBeastForm defaultOpeningForm = explicitOpeningForm ?? forms[0];
        var formsById = new Dictionary<string, IImaginationBeastForm>(forms.Count, StringComparer.Ordinal);
        var moveSetsByFormId = new Dictionary<string, ImaginationFormMoveSet>(forms.Count, StringComparer.Ordinal);
        var orderedFormIds = new string[forms.Count];
        var allStates = new List<MonsterState>();

        // Use fixed canonical opening whenever a form declares IsOpeningForm (StarryNight 2-turn corridor paint-over)
        // or a test pins forcedOpeningFormId; after T2, FormSwitchRouter rotates directly via non-repeating GrabBag!
        bool useRandomOpeningRouter = explicitOpeningForm == null && forms.Count > 1;
        var openingSelectRouter = new ImaginationFormRouterState(
            OpeningSelectRouterId,
            ResolveOpeningFormMove,
            initiallyEntered: useRandomOpeningRouter);
        var openingCompleteRouter = new ImaginationFormRouterState(OpeningCompleteRouterId, ResolveAfterOpeningMove);
        var formSwitchRouter = new ImaginationFormRouterState(FormSwitchRouterId, ResolveAfterFormCycleMove);
        bool anyOpeningMoves = false;

        for (int f = 0; f < forms.Count; f++)
        {
            IImaginationBeastForm form = forms[f];
            formsById.Add(form.FormId, form);
            orderedFormIds[f] = form.FormId;

            ImaginationFormMoveSet moveSet = form.BuildMoveSet(this);
            moveSetsByFormId.Add(form.FormId, moveSet);

            // Wire optional opening sequence for ANY form that provides one (e.g. StarryNight's T1–T2 opening).
            if (moveSet.OpeningMoves.Count > 0)
            {
                anyOpeningMoves = true;
                for (int i = 0; i < moveSet.OpeningMoves.Count; i++)
                {
                    MoveState move = moveSet.OpeningMoves[i];
                    move.FollowUpState = i + 1 < moveSet.OpeningMoves.Count
                        ? moveSet.OpeningMoves[i + 1]
                        : openingCompleteRouter;
                    allStates.Add(move);
                }
            }

            // Wire this form's repeating 2-move cycle -> unified FormSwitchRouter.
            for (int i = 0; i < moveSet.CycleMoves.Count; i++)
            {
                MoveState move = moveSet.CycleMoves[i];
                move.FollowUpState = i + 1 < moveSet.CycleMoves.Count
                    ? moveSet.CycleMoves[i + 1]
                    : formSwitchRouter;
                allStates.Add(move);
            }
        }

        if (useRandomOpeningRouter)
            allStates.Add(openingSelectRouter);
        if (anyOpeningMoves)
            allStates.Add(openingCompleteRouter);
        allStates.Add(formSwitchRouter);

        // Preserve canonical ModelDb immutability when GetIntents() inspects the prototype.
        if (IsMutable)
        {
            _formsById = formsById;
            _moveSetsByFormId = moveSetsByFormId;
            _orderedFormIds = orderedFormIds;
            _openingFormId = defaultOpeningForm.FormId;
            _phase = ImaginationBeastPhase.OpeningPaintOver;
            _formBag.Reset(_openingFormId, _orderedFormIds);
            _formSwitchCount = 0;
            _switchedDuringCurrentCycle = false;
            _openingEnteredForm = false;
            _realismTriggered = false;
            _pendingRealismSwitch = false;
            _visitedFormIds.Clear();
            _deathFlashbackStarted = false;
            _defeatStingerPrewarmed = false;
            if (!useRandomOpeningRouter)
                RecordVisitedForm(_openingFormId);
        }

        ImaginationFormMoveSet defaultMoveSet = moveSetsByFormId[defaultOpeningForm.FormId];
        MonsterState initialState = useRandomOpeningRouter
            ? openingSelectRouter
            : (defaultMoveSet.OpeningMoves.Count > 0 ? defaultMoveSet.OpeningMoves[0] : defaultMoveSet.FirstCycleMove);
        return new MonsterMoveStateMachine(allStates, initialState);
    }

    private bool IsCommittedRouterRoll(Creature? owner, Rng? rng, bool isEntered)
    {
        if (!isEntered || !IsMutable)
            return false;

        Creature? selfCreature = TryGetCreature();
        if (selfCreature != null && !ReferenceEquals(owner, selfCreature))
            return false;

        if (ExternalCombatSimulationGuard.IsActive(owner ?? selfCreature))
            return false;

        if (RunRng?.MonsterAi is { } liveMonsterAi && !ReferenceEquals(rng, liveMonsterAi))
            return false;

        return true;
    }

    /// <summary>
    /// Uniformly &amp; deterministically picks the combat's opening form from ALL registered eligible forms
    /// using the synchronized combat RNG (<c>RunRng.MonsterAi</c>) — Van Gogh is treated identically to all
    /// other art styles and never forced as the sole opening or transit hub.
    /// Removes the drawn opening form from Round 1's shuffle bag so all 7 forms appear once before repeating.
    /// </summary>
    private string ResolveOpeningFormMove(Creature owner, Rng rng, bool isEntered)
    {
        if (!IsMutable || _orderedFormIds.Length == 0 || _moveSetsByFormId.Count == 0)
        {
            IReadOnlyList<IImaginationBeastForm> protoForms = _registeredForms.Count > 0
                ? _registeredForms
                : ImaginationBeastFormCatalog.CreateDefaultForms();
            ImaginationFormMoveSet protoSet = protoForms[0].BuildMoveSet(this);
            return protoSet.OpeningMoves.Count > 0 ? protoSet.OpeningMoves[0].Id : protoSet.FirstCycleMove.Id;
        }

        bool isCommittedRoll = IsCommittedRouterRoll(owner, rng, isEntered);
        Rng? effectiveRng = isCommittedRoll
            ? rng
            : (rng != null ? new Rng(rng.ToSerializable()) : null);

        string chosenId;
        if (!string.IsNullOrWhiteSpace(_forcedOpeningFormIdForTest) &&
            _formsById.ContainsKey(_forcedOpeningFormIdForTest))
        {
            chosenId = _forcedOpeningFormIdForTest;
        }
        else
        {
            var eligible = new List<string>(_orderedFormIds.Length);
            for (int i = 0; i < _orderedFormIds.Length; i++)
            {
                string id = _orderedFormIds[i];
                if (ResolveForm(id).CanEnterForm(this))
                    eligible.Add(id);
            }

            if (eligible.Count == 0)
                chosenId = _orderedFormIds[0];
            else if (eligible.Count == 1 || effectiveRng == null)
                chosenId = eligible[0];
            else
                chosenId = eligible[effectiveRng.NextInt(eligible.Count)];
        }

        IImaginationBeastForm chosenForm = ResolveForm(chosenId);
        ImaginationFormMoveSet moveSet = _moveSetsByFormId[chosenForm.FormId];
        string openingMoveId = moveSet.OpeningMoves.Count > 0 ? moveSet.OpeningMoves[0].Id : moveSet.FirstCycleMove.Id;
        if (!isCommittedRoll)
        {
            return openingMoveId;
        }

        _openingFormId = chosenForm.FormId;
        _phase = ImaginationBeastPhase.OpeningPaintOver;
        _openingEnteredForm = false;
        _switchedDuringCurrentCycle = false;
        _formSwitchCount = 0;
        _realismTriggered = false;
        _pendingRealismSwitch = false;
        _formBag.Reset(_openingFormId, _orderedFormIds);
        _visitedFormIds.Clear();
        RecordVisitedForm(chosenForm.FormId);

        ThingsFlowingScribblesPower? scribbles = TryGetCreature()?.GetPower<ThingsFlowingScribblesPower>();
        if (scribbles != null && scribbles.PaintStage == 0)
        {
            scribbles.SetOpeningFormStyle(chosenForm.FormId, chosenForm.CorridorStyle);
        }

        return openingMoveId;
    }

    /// <summary>
    /// Completes the opening corridor paint-over (<c>0% → 100%</c>) immediately on Turn 1 (or the
    /// first executed opening action if Turn 1 was skipped/stunned) when any randomly chosen
    /// non-Starry form opens combat. Keeps <see cref="ImaginationBeastPhase.OpeningPaintOver"/>
    /// active until <paramref name="targetStage"/> reaches <see cref="ThingsFlowingScribblesPower.MaxPaintStage"/>
    /// (Turn 2) so opening-cycle state queries stay accurate, and fires the opening form's
    /// <see cref="IImaginationBeastForm.OnEnterFormAsync"/> &amp; nameplate morph on Turn 1.
    /// </summary>
    internal async Task<bool> AdvanceOpeningPaintStageIfNeededAsync(
        int targetStage,
        float surge = 0.55f,
        float fadeSeconds = 1.8f)
    {
        if (!IsMutable ||
            _phase != ImaginationBeastPhase.OpeningPaintOver ||
            Creature == null ||
            !Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return false;
        }

        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        if (scribbles == null)
            return false;

        int requestedStage = Math.Clamp(targetStage, 1, ThingsFlowingScribblesPower.MaxPaintStage);
        IImaginationBeastForm activeForm = ActiveForm;
        if (!string.Equals(scribbles.ActiveFormId, activeForm.FormId, StringComparison.Ordinal))
        {
            scribbles.SetOpeningFormStyle(activeForm.FormId, activeForm.CorridorStyle);
        }

        bool startedFullPaint = false;
        if (scribbles.PaintStage < ThingsFlowingScribblesPower.MaxPaintStage)
        {
            float fullSurge = MathF.Max(surge, 0.95f);
            float fullFade = requestedStage >= ThingsFlowingScribblesPower.MaxPaintStage
                ? MathF.Min(fadeSeconds, 0.45f)
                : MathF.Min(fadeSeconds, 1.5f);
            scribbles.SetPaintStage(
                ThingsFlowingScribblesPower.MaxPaintStage,
                surge: fullSurge,
                instant: false,
                fadeSeconds: fullFade);
            startedFullPaint = true;
        }

        if (!_openingEnteredForm && requestedStage >= 1)
        {
            _openingEnteredForm = true;
            RecordVisitedForm(activeForm.FormId);
            var enterCtx = new ImaginationFormTransitionContext
            {
                Boss = this,
                ScribblesPower = scribbles,
                PreviousForm = null,
                TargetForm = activeForm,
                Reason = ImaginationFormSwitchReason.CombatStart,
                TriggerRadialWave = false,
                WaveOriginCorridorUv = null,
                FormSwitchCount = _formSwitchCount,
            };
            await activeForm.OnEnterFormAsync(enterCtx);
            NImaginationNameplateController.NotifyBossFormChanged(Creature, activeForm.FormId);
            IntentGraph2Compatibility.NotifyImaginationBeastFormChanged(this);
        }

        if (requestedStage >= ThingsFlowingScribblesPower.MaxPaintStage)
        {
            _phase = ImaginationBeastPhase.FormCycle;
        }

        return startedFullPaint;
    }

    private string ResolveAfterOpeningMove(Creature owner, Rng rng, bool isEntered) =>
        ResolveNextFormCycleMoveId(owner, rng, isEntered, isOpeningComplete: true);

    private string ResolveAfterFormCycleMove(Creature owner, Rng rng, bool isEntered) =>
        ResolveNextFormCycleMoveId(owner, rng, isEntered, isOpeningComplete: false);

    /// <summary>
    /// Pure read-only router peek used whenever a client-local preview/advisor mod (e.g. XiaoSpireHint,
    /// intentgraph2, damage-preview) invokes <c>FollowUpState.GetNextState</c> out-of-band without
    /// <see cref="MonsterMoveStateMachine"/> entering the router state. Mutates zero boss fields,
    /// card afflictions, visuals, or caller RNG state.
    /// </summary>
    private string PeekNextFormCycleMoveId(Rng? rng, bool isOpeningComplete)
    {
        if (_orderedFormIds.Length <= 1)
        {
            string singleFormId = isOpeningComplete ? _openingFormId : ActiveFormId;
            return _moveSetsByFormId[singleFormId].FirstCycleMove.Id;
        }

        if (_switchedDuringCurrentCycle)
        {
            return _moveSetsByFormId[ActiveFormId].FirstCycleMove.Id;
        }

        string nextFormId;
        if (_pendingRealismSwitch &&
            !_realismTriggered &&
            _formsById.ContainsKey(RealismImaginationForm.RealismFormId))
        {
            nextFormId = RealismImaginationForm.RealismFormId;
        }
        else
        {
            Rng? peekRng = rng != null ? new Rng(rng.ToSerializable()) : null;
            ImaginationFormRotationBag peekBag = _formBag.Clone();
            nextFormId = peekBag.DrawNextForm(
                _orderedFormIds,
                peekRng,
                id => ResolveForm(id).CanEnterForm(this),
                id => ResolveForm(id).IsRetiredForCombat(this));
        }

        IImaginationBeastForm targetForm = ResolveForm(nextFormId);
        return _moveSetsByFormId[targetForm.FormId].FirstCycleMove.Id;
    }

    private string ResolveNextFormCycleMoveId(Creature owner, Rng rng, bool isEntered, bool isOpeningComplete)
    {
        if (!IsMutable || _orderedFormIds.Length == 0 || _moveSetsByFormId.Count == 0)
        {
            IReadOnlyList<IImaginationBeastForm> protoForms = _registeredForms.Count > 0
                ? _registeredForms
                : ImaginationBeastFormCatalog.CreateDefaultForms();
            return protoForms[0].BuildMoveSet(this).FirstCycleMove.Id;
        }

        if (!IsCommittedRouterRoll(owner, rng, isEntered))
        {
            return PeekNextFormCycleMoveId(rng, isOpeningComplete);
        }

        _phase = ImaginationBeastPhase.FormCycle;

        // Single-form catalog: loop cleanly with zero RNG consumption.
        if (_orderedFormIds.Length <= 1)
        {
            _switchedDuringCurrentCycle = false;
            string singleFormId = isOpeningComplete ? _openingFormId : ActiveFormId;
            return _moveSetsByFormId[singleFormId].FirstCycleMove.Id;
        }

        // Normal live combat: the move ending this sequence already committed the form switch & radial wave.
        if (_switchedDuringCurrentCycle)
        {
            _switchedDuringCurrentCycle = false;
            return _moveSetsByFormId[ActiveFormId].FirstCycleMove.Id;
        }

        // Fallback for headless state-machine-only stepping (OnMovePerformed + RollMove without PerformMove),
        // or forms whose final move delegates switching directly to the router.
        IImaginationBeastForm previousForm = ResolveForm(ActiveFormId);
        string nextFormId;
        if (_pendingRealismSwitch &&
            !_realismTriggered &&
            _formsById.ContainsKey(RealismImaginationForm.RealismFormId))
        {
            _pendingRealismSwitch = false;
            _realismTriggered = true;
            _formBag.ForceActiveForm(RealismImaginationForm.RealismFormId);
            nextFormId = RealismImaginationForm.RealismFormId;
        }
        else
        {
            nextFormId = _formBag.DrawNextForm(
                _orderedFormIds,
                rng,
                id => ResolveForm(id).CanEnterForm(this),
                id => ResolveForm(id).IsRetiredForCombat(this));
        }
        IImaginationBeastForm targetForm = ResolveForm(nextFormId);

        _formSwitchCount++;
        RecordVisitedForm(targetForm.FormId);
        ImaginationBeastBossMusicController.PreloadForm(targetForm.FormId);
        ThingsFlowingScribblesPower? scribbles = Creature?.GetPower<ThingsFlowingScribblesPower>();
        Vector2? waveOrigin = ResolveLiveWaveOrigin();
        if (scribbles != null &&
            !string.Equals(previousForm.FormId, targetForm.FormId, StringComparison.Ordinal))
        {
            scribbles.ClearStyleAfflictionsSyncOnFallback(targetForm.FormId);
        }
        NJourneyCorridorBackground? lowPerfCorridorBg =
            ThingsPerfProfile.IsLowPerfEnabled &&
            !NonInteractiveMode.IsActive &&
            NCombatRoom.Instance?.Background is NJourneyCorridorBackground fallbackBg &&
            GodotObject.IsInstanceValid(fallbackBg)
                ? fallbackBg
                : null;
        lowPerfCorridorBg?.SetLowPerfThreadedLookaheadStyles(targetForm.CorridorStyle.StyleId);
        scribbles?.TransitionToFormStyle(
            targetForm.FormId,
            targetForm.CorridorStyle,
            triggerRadialWave: true,
            originCorridorUv: waveOrigin,
            waveDurationSeconds: DefaultStyleWaveDuration,
            surge: 0.95f,
            instant: false);
        lowPerfCorridorBg?.EvictLowPerfStyleTexturesExcept(targetForm.CorridorStyle.StyleId);
        targetForm.OnEnterFormSync(this, scribbles);
        NImaginationNameplateController.NotifyBossFormChanged(Creature, targetForm.FormId);

        FormSwitched?.Invoke(new ImaginationFormTransitionContext
        {
            Boss = this,
            ScribblesPower = scribbles,
            PreviousForm = previousForm,
            TargetForm = targetForm,
            Reason = ImaginationFormSwitchReason.StateMachineFallback,
            TriggerRadialWave = true,
            WaveOriginCorridorUv = waveOrigin,
            FormSwitchCount = _formSwitchCount,
        });

        IntentGraph2Compatibility.NotifyImaginationBeastFormChanged(this);

        return _moveSetsByFormId[targetForm.FormId].FirstCycleMove.Id;
    }

    /// <summary>
    /// Invoked at the climax beat of the T2 opening finale (<see cref="StarTailSlamMoveId"/>) and any
    /// form's final cycle move (e.g. Starry Deluge).
    /// When multiple forms are registered, draws the next non-repeating form via synchronized
    /// <c>RunRng.MonsterAi</c>, fires form exit/enter hooks and card affliction handoff, and emits a
    /// one-shot radial brushstroke wave from the Imagination Beast's center replacing the entire scene.
    /// When only 1 form is registered, plays the standard paint-surge resonance pulse.
    /// </summary>
    public async Task<bool> CompleteCurrentFormCycleAsync(
        float singleFormSurge = 0.72f,
        float waveDurationSeconds = DefaultStyleWaveDuration)
    {
        AssertMutable();
        _phase = ImaginationBeastPhase.FormCycle;

        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        if (scribbles != null && scribbles.PaintStage < ThingsFlowingScribblesPower.MaxPaintStage)
        {
            scribbles.SetPaintStage(ThingsFlowingScribblesPower.MaxPaintStage, surge: 0.85f, instant: true, fadeSeconds: 0f);
        }
        if (_orderedFormIds.Length <= 1)
        {
            scribbles?.TriggerPaintSurgePulse(surge: singleFormSurge, decaySeconds: 1.5f);
            return false;
        }

        IImaginationBeastForm previousForm = ResolveForm(ActiveFormId);
        string nextFormId;
        if (_pendingRealismSwitch &&
            !_realismTriggered &&
            _formsById.ContainsKey(RealismImaginationForm.RealismFormId))
        {
            _pendingRealismSwitch = false;
            _realismTriggered = true;
            _formBag.ForceActiveForm(RealismImaginationForm.RealismFormId);
            nextFormId = RealismImaginationForm.RealismFormId;
        }
        else
        {
            nextFormId = _formBag.DrawNextForm(
                _orderedFormIds,
                RunRng?.MonsterAi,
                id => ResolveForm(id).CanEnterForm(this),
                id => ResolveForm(id).IsRetiredForCombat(this));
        }
        IImaginationBeastForm targetForm = ResolveForm(nextFormId);

        await TransitionToFormCoreAsync(
            previousForm,
            targetForm,
            ImaginationFormSwitchReason.CycleRotation,
            triggerRadialWave: true,
            waveDurationSeconds: waveDurationSeconds,
            forceImmediateMove: false);

        _switchedDuringCurrentCycle = true;
        return true;
    }

    /// <summary>
    /// Explicit switching channel (for dev tools, regression probes, or special mechanics) to
    /// transition immediately to any registered form by ID with an optional radial scene wave
    /// and immediate intent update.
    /// </summary>
    public async Task<bool> SwitchToFormAsync(
        string targetFormId,
        bool triggerRadialWave = true,
        bool forceImmediateMove = false,
        float waveDurationSeconds = DefaultStyleWaveDuration)
    {
        AssertMutable();
        if (!_formsById.TryGetValue(targetFormId, out IImaginationBeastForm? targetForm))
            return false;

        IImaginationBeastForm previousForm = ResolveForm(ActiveFormId);
        _phase = ImaginationBeastPhase.FormCycle;
        _formBag.ForceActiveForm(targetForm.FormId);

        await TransitionToFormCoreAsync(
            previousForm,
            targetForm,
            ImaginationFormSwitchReason.ForcedSwitch,
            triggerRadialWave: triggerRadialWave,
            waveDurationSeconds: waveDurationSeconds,
            forceImmediateMove: forceImmediateMove);

        _switchedDuringCurrentCycle = false;
        return true;
    }

    private async Task TransitionToFormCoreAsync(
        IImaginationBeastForm? previousForm,
        IImaginationBeastForm targetForm,
        ImaginationFormSwitchReason reason,
        bool triggerRadialWave,
        float waveDurationSeconds,
        bool forceImmediateMove)
    {
        ThingsFlowingScribblesPower? scribbles = Creature?.GetPower<ThingsFlowingScribblesPower>();
        Vector2? waveOrigin = triggerRadialWave ? ResolveLiveWaveOrigin() : null;
        _formSwitchCount++;
        RecordVisitedForm(targetForm.FormId);
        ImaginationBeastBossMusicController.PreloadForm(targetForm.FormId);

        var ctx = new ImaginationFormTransitionContext
        {
            Boss = this,
            ScribblesPower = scribbles,
            PreviousForm = previousForm,
            TargetForm = targetForm,
            Reason = reason,
            TriggerRadialWave = triggerRadialWave,
            WaveOriginCorridorUv = waveOrigin,
            FormSwitchCount = _formSwitchCount,
        };

        if (previousForm != null)
        {
            await previousForm.OnExitFormAsync(ctx);
        }

        if (scribbles != null &&
            previousForm != null &&
            !string.Equals(previousForm.FormId, targetForm.FormId, StringComparison.Ordinal))
        {
            await scribbles.HandoffCardAfflictionsOnFormSwitchAsync(targetForm.FormId);
        }

        NJourneyCorridorBackground? lowPerfCorridorBg =
            ThingsPerfProfile.IsLowPerfEnabled &&
            !NonInteractiveMode.IsActive &&
            NCombatRoom.Instance?.Background is NJourneyCorridorBackground corridorBg &&
            GodotObject.IsInstanceValid(corridorBg)
                ? corridorBg
                : null;

        // Register & kick off worker-thread loads for targetForm BEFORE TransitionToFormStyle so
        // NJourneyCorridorBackground.ApplyAllParameters can consume preloaded textures or defer non-blockingly.
        lowPerfCorridorBg?.SetLowPerfThreadedLookaheadStyles(targetForm.CorridorStyle.StyleId);

        scribbles?.TransitionToFormStyle(
            targetForm.FormId,
            targetForm.CorridorStyle,
            triggerRadialWave: triggerRadialWave,
            originCorridorUv: waveOrigin,
            waveDurationSeconds: waveDurationSeconds,
            surge: 0.95f,
            instant: waveDurationSeconds <= 0.001f);

        // Once settled into targetForm, drop stale style cache entries so LowPerf VRAM stays bounded.
        lowPerfCorridorBg?.EvictLowPerfStyleTexturesExcept(targetForm.CorridorStyle.StyleId);

        await targetForm.OnEnterFormAsync(ctx);
        NImaginationNameplateController.NotifyBossFormChanged(Creature, targetForm.FormId);
        FormSwitched?.Invoke(ctx);

        // Redirect any pending transient override (DEBUFF_WEAK / STUNNED) to the new form's first cycle
        // move even when forceImmediateMove is false, so extra-turn or deferred switches never replay
        // the old form's move or wipe the unperformed override.
        if (MoveStateMachine != null &&
            _moveSetsByFormId.TryGetValue(targetForm.FormId, out ImaginationFormMoveSet? moveSet) &&
            !ThingsSurrender.TryDeferBehindTransientOverride(this, moveSet.FirstCycleMove) &&
            forceImmediateMove)
        {
            SetMoveImmediate(moveSet.FirstCycleMove, forceTransition: true);
        }

        IntentGraph2Compatibility.NotifyImaginationBeastFormChanged(this);
    }

    private IImaginationBeastForm ResolveForm(string formId)
    {
        if (!string.IsNullOrWhiteSpace(formId) && _formsById.TryGetValue(formId, out IImaginationBeastForm? found))
            return found;
        if (_registeredForms.Count > 0)
            return _registeredForms[0];
        return new StarryNightImaginationForm();
    }

    private Vector2? ResolveLiveWaveOrigin()
    {
        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            var creatureNode = Creature != null
                ? (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())
                : null;
            return bg.ResolveCreatureCorridorUv(creatureNode);
        }

        return new Vector2(0.65f, 0.50f);
    }

    // Legacy private entrypoints preserved for existing reflection-based action regressions.
    private Task BrushSweepMove(IReadOnlyList<Creature> targets) => ExecuteBrushSweepMoveAsync(targets);
    private Task RewriteSurgeMove(IReadOnlyList<Creature> targets) => ExecuteRewriteSurgeMoveAsync(targets);
    private Task StarTailSlamMove(IReadOnlyList<Creature> targets) => ExecuteStarTailSlamMoveAsync(targets);
    private Task StarryDelugeMove(IReadOnlyList<Creature> targets) => ExecuteStarryDelugeMoveAsync(targets);
    private Task ImpastoTideMove(IReadOnlyList<Creature> targets) => ExecuteImpastoTideMoveAsync(targets);
    private Task ManicDraftMove(IReadOnlyList<Creature> targets) => ExecuteManicDraftMoveAsync(targets);

    internal async Task ExecuteBrushSweepMoveAsync(IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveSelfCreatureNode();
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        await DamageCmd.Attack(BrushSweepDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                SfxCmd.Play(BrushSweepSfx);
                await BeginMotionAsync(BrushSweepTrigger, "brush_sweep", BrushSweepContact);
                NStarryBeastVfx.PlayBrushSweepSlashVfx(bossNode, firstTargetNode);
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 0, beat: 0, isFinaleCannon: false);
                if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding &&
                    scribbles != null && scribbles.PaintStage < ThingsFlowingScribblesPower.MaxPaintStage)
                {
                    scribbles.SetPaintStage(ThingsFlowingScribblesPower.MaxPaintStage, surge: 0.95f, instant: false, fadeSeconds: 1.5f);
                    NImaginationNameplateController.NotifyBossFormChanged(Creature, StarryNightImaginationForm.StarryNightFormId);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Creature[] aliveTargets = targets.Where(static c => c.IsAlive).ToArray();
            if (aliveTargets.Length > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>(
                    aliveTargets,
                    PileType.Draw,
                    2,
                    null,
                    CardPilePosition.Random);
            }
            scribbles?.QueuePendingScribblesForAllLivingPlayers(HeavyScribbleCount);
        }

        await FinishMotionAsync("brush_sweep", BrushSweepDuration);
    }

    internal async Task ExecuteRewriteSurgeMoveAsync(IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveSelfCreatureNode();

        SfxCmd.Play(RewriteCastSfx);
        await BeginMotionAsync(RewriteSurgeTrigger, "rewrite_surge", RewriteSurgeRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            NStarryBeastVfx.PlayRewriteSurgeVfx(bossNode);
            if (scribbles != null)
            {
                if (scribbles.PaintStage < ThingsFlowingScribblesPower.MaxPaintStage)
                {
                    scribbles.SetPaintStage(ThingsFlowingScribblesPower.MaxPaintStage, surge: 0.95f, instant: false, fadeSeconds: 1.4f);
                    NImaginationNameplateController.NotifyBossFormChanged(Creature, StarryNightImaginationForm.StarryNightFormId);
                }
                else
                {
                    scribbles.TriggerPaintSurgePulse(surge: 0.65f, decaySeconds: 1.5f);
                }
            }

            await CreatureCmd.GainBlock(Creature, RewriteBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, RewriteStrength, Creature, null);
            scribbles?.QueuePendingScribblesForAllLivingPlayers(HeavyScribbleCount);
        }

        await FinishMotionAsync("rewrite_surge", RewriteSurgeDuration);
    }

    internal async Task ExecuteStarTailSlamMoveAsync(IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveSelfCreatureNode();
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        int strike = 0;
        await DamageCmd.Attack(StarTailSlamDamage)
            .WithHitCount(TailSlamContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % TailSlamContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotionAsync("tail_slam", TailSlamDuration);
                    }
                    SfxCmd.Play(TailSlamSfx);
                    await CreatureCmd.TriggerAnim(Creature, TailSlamTrigger, 0f);
                }

                float previous = beat == 0 ? 0f : TailSlamContacts[beat - 1];
                float fallback = beat == 0
                    ? TailSlamContacts[0]
                    : MathF.Max(0.18f, TailSlamContacts[beat] - previous);
                await WaitForPoseAsync("tail_slam", TailSlamContacts[beat], fallback);
                NStarryBeastVfx.PlayStarTailSlamVfx(bossNode, firstTargetNode, beat);
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 0, beat: beat, isFinaleCannon: false);

                if (beat == 0)
                {
                    if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && scribbles != null)
                    {
                        if (scribbles.PaintStage < ThingsFlowingScribblesPower.MaxPaintStage)
                        {
                            // Fallback fast surge if T1 was skipped or stunned before reaching 100% Starry Night.
                            scribbles.SetPaintStage(ThingsFlowingScribblesPower.MaxPaintStage, surge: 1.0f, instant: false, fadeSeconds: 0.45f);
                            NImaginationNameplateController.NotifyBossFormChanged(Creature, StarryNightImaginationForm.StarryNightFormId);
                        }
                        else
                        {
                            scribbles.TriggerPaintSurgePulse(surge: 0.85f, decaySeconds: 1.2f);
                        }
                    }
                }
                else
                {
                    SfxCmd.Play(TailSlamSfx);
                }
            })
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, StarTailSlamBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, RewriteStrength, Creature, null);
            Creature[] aliveTargets = targets.Where(static c => c.IsAlive).ToArray();
            if (aliveTargets.Length > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>(
                    aliveTargets,
                    PileType.Discard,
                    1,
                    null,
                    CardPilePosition.Random);
            }
            // Let beat-2 impact & 100% Starry Night settle briefly before firing the radial morph wave!
            await WaitForPoseAsync("tail_slam", 1.28f, 0.34f);
            await CompleteCurrentFormCycleAsync(singleFormSurge: 0.78f);
        }

        await FinishMotionAsync("tail_slam", TailSlamDuration);
    }

    internal async Task ExecuteStarryDelugeMoveAsync(IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveSelfCreatureNode();
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        SfxCmd.Play(StarryDelugeSfx);
        await BeginMotionAsync(StarryDelugeTrigger, "starry_deluge", StarryDelugeCast);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            NStarryBeastVfx.PlayStarryDelugeChargeVfx(bossNode);
            NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 0, beat: 0, isFinaleCannon: true);
            if (scribbles != null)
            {
                if (scribbles.PaintStage < ThingsFlowingScribblesPower.MaxPaintStage)
                    scribbles.SetPaintStage(ThingsFlowingScribblesPower.MaxPaintStage, surge: 1.0f, instant: false, fadeSeconds: 1.2f);
                else
                    scribbles.TriggerPaintSurgePulse(surge: 1.0f, decaySeconds: 1.8f);
            }
        }

        await WaitForPoseAsync("starry_deluge", StarryDelugeContact, MathF.Max(0.18f, StarryDelugeContact - StarryDelugeCast));

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            NStarryBeastVfx.PlayStarryDelugeTorrentVfx(bossNode, firstTargetNode);
            await DamageCmd.Attack(StarryDelugeDamage)
                .FromMonster(this)
                .WithNoAttackerAnim()
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, ManicDraftStrength, Creature, null);
            Creature[] aliveTargets = targets.Where(static c => c.IsAlive).ToArray();
            if (aliveTargets.Length > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>(
                    aliveTargets,
                    PileType.Discard,
                    2,
                    null,
                    CardPilePosition.Random);
            }
            if (_orderedFormIds.Length <= 1)
                scribbles?.QueuePendingScribblesForAllLivingPlayers(2);
            await WaitForPoseAsync("starry_deluge", 1.45f, 0.34f);
            await CompleteCurrentFormCycleAsync(singleFormSurge: 0.72f);
        }

        await FinishMotionAsync("starry_deluge", StarryDelugeDuration);
    }

    internal async Task ExecuteImpastoTideMoveAsync(IReadOnlyList<Creature> targets)
    {
        NCreature? bossNode = ResolveSelfCreatureNode();
        NCreature? firstTargetNode = ResolveFirstAliveTargetNode(targets);

        int strike = 0;
        await DamageCmd.Attack(ImpastoTideDamage)
            .WithHitCount(ImpastoTideContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % ImpastoTideContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotionAsync("impasto_tide", ImpastoTideDuration);
                    }
                    SfxCmd.Play(ImpastoTideSfx);
                    await CreatureCmd.TriggerAnim(Creature, ImpastoTideTrigger, 0f);
                }

                float previous = beat == 0 ? 0f : ImpastoTideContacts[beat - 1];
                float fallback = beat == 0
                    ? ImpastoTideContacts[0]
                    : MathF.Max(0.16f, ImpastoTideContacts[beat] - previous);
                await WaitForPoseAsync("impasto_tide", ImpastoTideContacts[beat], fallback);
                NStarryBeastVfx.PlayImpastoTideBeatVfx(bossNode, firstTargetNode, beat);
                NStarryBeastVfx.PlaySonicWaveVfx(bossNode, firstTargetNode, styleMode: 0, beat: beat, isFinaleCannon: false);

                if (beat > 0)
                {
                    SfxCmd.Play(BrushSweepSfx);
                }
            })
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, ImpastoTideBlock, ValueProp.Move, null);
            Creature[] aliveTargets = targets.Where(static c => c.IsAlive).ToArray();
            if (aliveTargets.Length > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>(
                    aliveTargets,
                    PileType.Draw,
                    1,
                    null,
                    CardPilePosition.Random);
            }
            Creature.GetPower<ThingsFlowingScribblesPower>()?.QueuePendingScribblesForAllLivingPlayers(HeavyScribbleCount);
        }

        await FinishMotionAsync("impasto_tide", ImpastoTideDuration);
    }

    internal async Task ExecuteManicDraftMoveAsync(IReadOnlyList<Creature> targets)
    {
        ThingsFlowingScribblesPower? scribbles = Creature.GetPower<ThingsFlowingScribblesPower>();
        NCreature? bossNode = ResolveSelfCreatureNode();

        SfxCmd.Play(ManicDraftSfx);
        await BeginMotionAsync(ManicDraftTrigger, "manic_draft", ManicDraftRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            NStarryBeastVfx.PlayManicDraftShieldVfx(bossNode);
            await CreatureCmd.GainBlock(Creature, ManicDraftBlock, ValueProp.Move, null);
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, ManicDraftStrength, Creature, null);

            Creature[] aliveTargets = targets.Where(static c => c.IsAlive).ToArray();
            if (aliveTargets.Length > 0)
            {
                await CardPileCmd.AddToCombatAndPreview<ThingsDoodleCard>(
                    aliveTargets,
                    PileType.Discard,
                    2,
                    null,
                    CardPilePosition.Random);
            }

            if (_orderedFormIds.Length <= 1)
                scribbles?.QueuePendingScribblesForAllLivingPlayers(HeavyScribbleCount);

            await WaitForPoseAsync("manic_draft", 0.96f, 0.36f);
            await CompleteCurrentFormCycleAsync(singleFormSurge: 0.72f);
        }

        await FinishMotionAsync("manic_draft", ManicDraftDuration);
    }

    internal Task WaitForPoseAsync(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    internal async Task BeginMotionAsync(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForPoseAsync(animation, contact, contact);
    }

    internal async Task FinishMotionAsync(string animation, float fallbackEnd)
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

        await WaitForPoseAsync(animation, end, 0f);
    }
}
