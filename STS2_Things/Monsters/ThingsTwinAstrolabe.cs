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
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 双面星盘卫 (Twin-Faced Astrolabe) — Act 3 "Journey" (征程) Normal encounter.
/// A hovering tidally-locked celestial satellite planetoid encased in antique astrolabe orbital rings,
/// rotating between its scorched Sun-Lit hemisphere (烈日面) and its frozen Moon-Lit hemisphere (静月面):
/// - Sun-Lit Side (烈日面):
///     * Heavy intent: 烈日焚斩 (Solar Sear, 23 / A9: 27 dmg), then rotates to Moon-Lit Side.
///     * Passive: First unblocked powered attack HP damage by each player per turn ignites 1 random Hand card (着火).
/// - Moon-Lit Side (静月面):
///     * Heavy intent: 静月障幕 (Lunar Veil, 14 / A9: 17 dmg + 17 / A8: 20 Block + 2 Weak), then rotates to Sun-Lit Side.
///     * Passive: Whenever any player plays a Skill card, gains 3 (A8: 4) Block.
/// - Forced Flip Counterplay (强行翻面):
///     * Dealing 28 (A9: 32, multiplayer-scaled) unblocked HP damage in a single player turn immediately rotates
///       the planetoid to the opposite hemisphere (once per player turn), cancelling its heavy intent into a lighter
///       recovery move (灼光掠影 14/17 dmg or 月影轻掠 12/14 dmg + 9/11 Block) and flipping the corridor sky!
/// </summary>
public sealed class ThingsTwinAstrolabe : ThingsSpineMonster
{
    public const int BaseFlipThreshold = 28;
    public const int DeadlyFlipThreshold = 32;
    public const int LunarVeilWeakAmount = 2;

    public const string SolarSearMoveId = "SOLAR_SEAR_MOVE";
    public const string SunGlanceMoveId = "SUN_GLANCE_MOVE";
    public const string LunarVeilMoveId = "LUNAR_VEIL_MOVE";
    public const string MoonGlanceMoveId = "MOON_GLANCE_MOVE";

    public const string FlipToMoonTrigger = "FlipToMoon";
    public const string FlipToSunTrigger = "FlipToSun";
    public const string AttackLightTrigger = "AttackLight";

    public const float FlipSnapMoment = 0.54f;
    public const float FlipDuration = 1.20f;
    public const float SunAttackContact = 0.50f;
    public const float SunAttackDuration = 1.30f;
    public const float LightAttackContact = 0.46f;
    public const float LightAttackDuration = 1.15f;
    public const float MoonCastContact = 0.54f;
    public const float MoonCastDuration = 1.35f;

    private const string SunAttackSfx = "event:/sfx/characters/attack_fire";
    private const string MoonCastSfx = "event:/sfx/characters/defect/defect_frost_channel";
    private const string FlipSfx = "event:/sfx/characters/regent/regent_guiding_star";
    private const string LightHitSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";

    private bool _isMoonFace;
    private bool _hasForceFlippedThisTurn;
    private MoveState? _solarSearState;
    private MoveState? _sunGlanceState;
    private MoveState? _lunarVeilState;
    private MoveState? _moonGlanceState;

    // Self-contained per-card ember countdown owned by the monster so mid-turn flips never orphan Aflame cards!
    private Dictionary<CardModel, int> _ignitedTicks = [];
    private Dictionary<CardModel, HashSet<CardModel>> _pendingExhaustByPlayed = [];
    private Dictionary<CardModel, HashSet<CardModel>> _skipDecrementOnCardPlay = [];

    protected override string AssetSlug => "twin_astrolabe";
    protected override string AttackSfx => _isMoonFace ? MoonCastSfx : SunAttackSfx;
    protected override string CastSfx => MoonCastSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;

    public bool IsMoonFace => _isMoonFace;
    public bool HasForceFlippedThisTurn => _hasForceFlippedThisTurn;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 210, 192);

    public override int MaxInitialHp => MinInitialHp;

    public int FlipThreshold => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyFlipThreshold, BaseFlipThreshold);

    public int SolarSearDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 27, 23);

    public int SunGlanceDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 17, 14);

    public int LunarVeilDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 17, 14);

    public int LunarVeilBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 20, 17);

    public int MoonGlanceDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 14, 12);

    public int MoonGlanceBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 11, 9);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsAstrolabeSunFacePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsAstrolabeMoonFacePower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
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

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitedTicks = new Dictionary<CardModel, int>(_ignitedTicks);
        _pendingExhaustByPlayed = _pendingExhaustByPlayed.ToDictionary(
            static kv => kv.Key,
            static kv => new HashSet<CardModel>(kv.Value));
        _skipDecrementOnCardPlay = _skipDecrementOnCardPlay.ToDictionary(
            static kv => kv.Key,
            static kv => new HashSet<CardModel>(kv.Value));
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isMoonFace = false;
        _hasForceFlippedThisTurn = false;
        _solarSearState = null;
        _sunGlanceState = null;
        _lunarVeilState = null;
        _moonGlanceState = null;
        _ignitedTicks = [];
        _pendingExhaustByPlayed = [];
        _skipDecrementOnCardPlay = [];
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleSun = new AnimState("idle_loop", isLooping: true);
        var idleMoon = new AnimState("idle_moon", isLooping: true);

        var flipToMoon = new AnimState("flip_to_moon") { NextState = idleMoon };
        var flipToSun = new AnimState("flip_to_sun") { NextState = idleSun };

        var attackSun = new AnimState("attack_sun") { NextState = idleSun };
        var attackSunLight = new AnimState("attack_sun_light") { NextState = idleSun };
        var castMoon = new AnimState("cast_moon") { NextState = idleMoon };
        var attackMoonLight = new AnimState("attack_moon_light") { NextState = idleMoon };

        var hurtSun = new AnimState("hurt_sun") { NextState = idleSun };
        var hurtMoon = new AnimState("hurt_moon") { NextState = idleMoon };
        var powerUp = new AnimState("power_up") { NextState = idleMoon };

        var dieSun = new AnimState("die_sun");
        var dieMoon = new AnimState("die_moon");

        var animator = new CreatureAnimator(idleSun, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleSun, () => !_isMoonFace);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleMoon, () => _isMoonFace);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attackSun, () => !_isMoonFace);
        animator.AddAnyState(CreatureAnimator.attackTrigger, castMoon, () => _isMoonFace);

        animator.AddAnyState(AttackLightTrigger, attackSunLight, () => !_isMoonFace);
        animator.AddAnyState(AttackLightTrigger, attackMoonLight, () => _isMoonFace);

        animator.AddAnyState(CreatureAnimator.castTrigger, attackSun, () => !_isMoonFace);
        animator.AddAnyState(CreatureAnimator.castTrigger, castMoon, () => _isMoonFace);

        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtSun, () => !_isMoonFace);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtMoon, () => _isMoonFace);

        animator.AddAnyState(FlipToMoonTrigger, flipToMoon);
        animator.AddAnyState(FlipToSunTrigger, flipToSun);

        animator.AddAnyState(CreatureAnimator.deathTrigger, dieSun, () => !_isMoonFace);
        animator.AddAnyState(CreatureAnimator.deathTrigger, dieMoon, () => _isMoonFace);
        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        if (id is "idle_moon" or "cast_moon" or "attack_moon_light" or "hurt_moon" or "die_moon" or "power_up")
            _isMoonFace = true;
        else if (id is "idle_loop" or "attack_sun" or "attack_sun_light" or "hurt_sun" or "die_sun")
            _isMoonFace = false;
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        _isMoonFace = false;
        _hasForceFlippedThisTurn = false;
        ThingsTotemSkyState.Initialize(CombatState, JourneySkyMood.Daylight);

        if (!Creature.HasPower<ThingsAstrolabeSunFacePower>())
        {
            await PowerCmd.Apply<ThingsAstrolabeSunFacePower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                FlipThreshold,
                Creature,
                null);
        }
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _hasForceFlippedThisTurn = false;
            _skipDecrementOnCardPlay.Clear();
            Creature.GetPower<ThingsAstrolabeSunFacePower>()?.RefreshDisplay();
            Creature.GetPower<ThingsAstrolabeMoonFacePower>()?.RefreshDisplay();
        }
        return Task.CompletedTask;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        _solarSearState = new MoveState(
            SolarSearMoveId,
            SolarSearMove,
            new SingleAttackIntent(SolarSearDamage));

        _sunGlanceState = new MoveState(
            SunGlanceMoveId,
            SunGlanceMove,
            new SingleAttackIntent(SunGlanceDamage));

        _lunarVeilState = new MoveState(
            LunarVeilMoveId,
            LunarVeilMove,
            new SingleAttackIntent(LunarVeilDamage),
            new DefendIntent(),
            new DebuffIntent());

        _moonGlanceState = new MoveState(
            MoonGlanceMoveId,
            MoonGlanceMove,
            new SingleAttackIntent(MoonGlanceDamage),
            new DefendIntent());

        _solarSearState.FollowUpState = _lunarVeilState;
        _lunarVeilState.FollowUpState = _solarSearState;
        _sunGlanceState.FollowUpState = _solarSearState;
        _moonGlanceState.FollowUpState = _lunarVeilState;

        return new MonsterMoveStateMachine(
            [_solarSearState, _sunGlanceState, _lunarVeilState, _moonGlanceState],
            _solarSearState);
    }

    private async Task SolarSearMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(SolarSearDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack_sun", SunAttackContact))
            .WithAttackerFx(null, SunAttackSfx)
            .WithHitVfxNode(static target => NFireBurstVfx.Create(target, 0.75f))
            .Execute(null);

        await FinishMotion("attack_sun", SunAttackDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && !_isMoonFace)
        {
            await RotateHemisphereAsync(new ThrowingPlayerChoiceContext(), toMoon: true, interruptIntent: false);
        }
    }

    private async Task SunGlanceMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(SunGlanceDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(AttackLightTrigger, "attack_sun_light", LightAttackContact))
            .WithAttackerFx(null, SunAttackSfx)
            .WithHitVfxNode(static target => NFireBurstVfx.Create(target, 0.55f))
            .Execute(null);

        await FinishMotion("attack_sun_light", LightAttackDuration);
    }

    private async Task LunarVeilMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(LunarVeilDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.castTrigger, "cast_moon", MoonCastContact))
            .WithAttackerFx(null, MoonCastSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, LunarVeilBlock, ValueProp.Move, null);

            var choiceContext = new ThrowingPlayerChoiceContext();
            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!playerCreature.IsAlive)
                    continue;

                await PowerCmd.Apply<WeakPower>(choiceContext, playerCreature, LunarVeilWeakAmount, Creature, null);
            }
        }

        await FinishMotion("cast_moon", MoonCastDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && _isMoonFace)
        {
            await RotateHemisphereAsync(new ThrowingPlayerChoiceContext(), toMoon: false, interruptIntent: false);
        }
    }

    private async Task MoonGlanceMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(MoonGlanceDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(AttackLightTrigger, "attack_moon_light", LightAttackContact))
            .WithAttackerFx(null, LightHitSfx)
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, MoonGlanceBlock, ValueProp.Move, null);
        }

        await FinishMotion("attack_moon_light", LightAttackDuration);
    }

    internal async Task ForceFlipFromDamageAsync(PlayerChoiceContext choiceContext, bool toMoon)
    {
        if (!Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            _hasForceFlippedThisTurn ||
            CombatState?.CurrentSide != CombatSide.Player ||
            IsPerformingMove)
        {
            return;
        }

        _hasForceFlippedThisTurn = true;
        await RotateHemisphereAsync(choiceContext, toMoon, interruptIntent: true);
    }

    private async Task RotateHemisphereAsync(PlayerChoiceContext choiceContext, bool toMoon, bool interruptIntent)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        _isMoonFace = toMoon;
        string trigger = toMoon ? FlipToMoonTrigger : FlipToSunTrigger;
        string clip = toMoon ? "flip_to_moon" : "flip_to_sun";

        SfxCmd.Play(FlipSfx);
        await BeginMotion(trigger, clip, FlipSnapMoment);

        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ThingsTotemSkyState.SetMood(
            CombatState,
            toMoon ? JourneySkyMood.StarryNight : JourneySkyMood.Daylight,
            instant: false,
            fadeSeconds: 1.15f);

        // Swap stance powers cleanly
        if (toMoon)
        {
            if (Creature.GetPower<ThingsAstrolabeSunFacePower>() is { } sunPow)
                await PowerCmd.Remove(sunPow);
            if (!Creature.HasPower<ThingsAstrolabeMoonFacePower>())
                await PowerCmd.Apply<ThingsAstrolabeMoonFacePower>(choiceContext, Creature, FlipThreshold, Creature, null);
        }
        else
        {
            if (Creature.GetPower<ThingsAstrolabeMoonFacePower>() is { } moonPow)
                await PowerCmd.Remove(moonPow);
            if (!Creature.HasPower<ThingsAstrolabeSunFacePower>())
                await PowerCmd.Apply<ThingsAstrolabeSunFacePower>(choiceContext, Creature, FlipThreshold, Creature, null);
        }

        if (interruptIntent && Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            if (NextMove != null && !NextMove.CanTransitionAway)
            {
                MoveState? nextHemisphereMove = toMoon ? _lunarVeilState : _solarSearState;
                if (nextHemisphereMove != null)
                    NextMove.FollowUpState = nextHemisphereMove;
            }
            else
            {
                MoveState? interruptedMove = toMoon ? _moonGlanceState : _sunGlanceState;
                if (interruptedMove != null)
                {
                    SetMoveImmediate(interruptedMove, forceTransition: false);
                    if (TestMode.IsOff && CombatState.IsLiveCombat())
                        RefreshMonsterIntentsUi(Creature);
                }
            }
        }

        await FinishMotion(clip, FlipDuration);
    }

    // =========================================================================
    // Self-contained Sun-Face retaliation Aflame (着火) lifecycle
    // =========================================================================
    private static bool HasActiveEnemyAflameController(Creature creature, CardModel card) =>
        creature.GetPower<ThingsArsonistEmberPower>()?.OwnsCard(card) == true ||
        creature.GetPower<ThingsSolarScorchPower>()?.OwnsCard(card) == true;

    internal async Task IgniteRandomHandCardAsync(Player attacker, CardModel? triggeringCard = null)
    {
        if (CombatManager.Instance.IsOverOrEnding || attacker.Creature.IsDead)
            return;

        PlayerCombatState? pcs = attacker.PlayerCombatState;
        if (pcs == null)
            return;

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        List<CardModel> candidates = pcs.Hand.Cards
            .Where(c => c.Affliction == null && aflameModel.CanAfflict(c))
            .ToList();
        if (candidates.Count == 0)
            return;

        CardModel chosen = candidates[attacker.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
        await CardCmd.AfflictAndPreview<ThingsAflame>([chosen], ThingsArsonist.EmberTickCount, CardPreviewStyle.None);
        if (chosen.Affliction is ThingsAflame)
        {
            _ignitedTicks[chosen] = ThingsArsonist.EmberTickCount;
            if (triggeringCard != null)
            {
                if (!_skipDecrementOnCardPlay.TryGetValue(triggeringCard, out HashSet<CardModel>? skipped))
                {
                    skipped = [];
                    _skipDecrementOnCardPlay[triggeringCard] = skipped;
                }
                skipped.Add(chosen);
            }
            NAflameCardOverlay.RefreshUrgency(chosen, ThingsAflame.GetUrgency(ThingsArsonist.EmberTickCount));
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_ignitedTicks.Count == 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Player actor = GetCardPlayActor(cardPlay);
        if (actor.Creature.IsDead)
            return;

        CardModel played = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            || ThingsGreedyTome.HasPendingTransformAfterPlay(played);

        HashSet<CardModel>? skippedForPlayed = null;
        if (isFirstPlay)
            _skipDecrementOnCardPlay.TryGetValue(played, out skippedForPlayed);
        if (isLastPlay)
            _skipDecrementOnCardPlay.Remove(played);

        if (_ignitedTicks.ContainsKey(played) && isLastPlay)
        {
            if (played.Affliction is ThingsAflame)
            {
                NAflameCardOverlay.PlayExtinguish(played);
                CardCmd.ClearAffliction(played);
            }
            _ignitedTicks.Remove(played);
        }

        List<CardModel> toExhaustNow = [];
        if (isFirstPlay)
        {
            foreach (CardModel burning in _ignitedTicks.Keys.ToArray())
            {
                if (burning.Owner != actor || ReferenceEquals(burning, played))
                    continue;

                if (skippedForPlayed != null && skippedForPlayed.Contains(burning))
                    continue;

                if (burning.Affliction is not ThingsAflame aflame || !ThingsAflame.IsInCombatCycle(burning))
                {
                    _ignitedTicks.Remove(burning);
                    continue;
                }

                if (burning.Pile?.Type != PileType.Hand)
                    continue;

                if (HasActiveEnemyAflameController(actor.Creature, burning))
                    continue;

                int next = Math.Max(0, aflame.Amount - 1);

                if (next > 0)
                {
                    _ignitedTicks[burning] = next;
                    aflame.Amount = next;
                    NAflameCardOverlay.RefreshUrgency(burning, ThingsAflame.GetUrgency(next));
                }
                else if (isLastPlay)
                {
                    _ignitedTicks[burning] = 0;
                    toExhaustNow.Add(burning);
                }
                else
                {
                    _ignitedTicks[burning] = 1;
                    aflame.Amount = 1;
                    NAflameCardOverlay.RefreshUrgency(burning, ThingsAflame.GetUrgency(1));
                    if (!_pendingExhaustByPlayed.TryGetValue(played, out HashSet<CardModel>? queued))
                    {
                        queued = [];
                        _pendingExhaustByPlayed[played] = queued;
                    }
                    queued.Add(burning);
                }
            }
        }
        else if (isLastPlay && _pendingExhaustByPlayed.Remove(played, out HashSet<CardModel>? deferred))
        {
            foreach (CardModel burning in deferred)
            {
                if (_ignitedTicks.ContainsKey(burning) &&
                    burning.Pile?.Type == PileType.Hand &&
                    burning.Affliction is ThingsAflame &&
                    !HasActiveEnemyAflameController(actor.Creature, burning))
                {
                    toExhaustNow.Add(burning);
                }
            }
        }

        if (isLastPlay)
            _pendingExhaustByPlayed.Remove(played);

        if (toExhaustNow.Count == 0)
            return;

        if (TestMode.IsOff && CombatState.IsLiveCombat())
        {
            SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
            NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(actor.Creature, 0.75f));
        }

        foreach (CardModel burning in toExhaustNow)
        {
            _ignitedTicks.Remove(burning);
            if (CombatManager.Instance.IsOverOrEnding || actor.Creature.IsDead)
                break;
            if (burning.Pile?.Type != PileType.Hand || burning.Affliction is not ThingsAflame)
                continue;

            NAflameCardOverlay.PlayBurnUp(burning);
            CardCmd.ClearAffliction(burning);
            await CardCmd.Exhaust(choiceContext, burning);
        }
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!_ignitedTicks.ContainsKey(card))
            return Task.CompletedTask;

        if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame)
        {
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
        }
        else if (!ThingsAflame.IsInCombatCycle(card))
        {
            _ignitedTicks.Remove(card);
            if (card.Affliction is ThingsAflame)
                CardCmd.ClearAffliction(card);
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
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (!wasRemovalPrevented && creature == Creature)
            ClearAllTrackedAflameCards();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearAllTrackedAflameCards();
        return Task.CompletedTask;
    }

    private void ClearAllTrackedAflameCards()
    {
        foreach (CardModel card in _ignitedTicks.Keys.ToArray())
        {
            if (card.Affliction is ThingsAflame)
                CardCmd.ClearAffliction(card);
        }
        _ignitedTicks.Clear();
        _pendingExhaustByPlayed.Clear();
        _skipDecrementOnCardPlay.Clear();
    }

    private List<Creature> GetLivingPlayerCreatures(IReadOnlyList<Creature> targets)
    {
        var seenNetIds = new HashSet<ulong>();
        var living = new List<Creature>();

        foreach (Creature target in targets)
        {
            if (target.IsAlive && target.Player is { } player && seenNetIds.Add(player.NetId))
                living.Add(player.Creature);
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                    living.Add(player.Creature);
            }
        }

        return living;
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
