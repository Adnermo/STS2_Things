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
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 日之图腾 (Sun Totem) — Front totem of the Act 3 "Journey" (征程) duo encounter
/// <see cref="Encounters.ThingsSunMoonTotemsEncounter"/>.
/// Deterministic 4-turn cycle:
///   Solar Dawn (Daylight + 7/8 Block + 2/3 Strength + Ignite 2 random Hand cards) ->
///   Solar Flare (25/29 base dmg; 30/35 w/ Solar Dominion +3 &amp; Strength) ->
///   Ember Recede (7/8 Block) ->
///   Solar Charge (6/7 Block) -> repeat.
/// When Moon Totem falls, immediately forces Daylight and surges (+2/3 Strength, +10/12 Block).
/// </summary>
public sealed class ThingsSunTotem : ThingsSpineMonster
{
    public const string DefendTrigger = "Defend";

    public const string SolarDawnMoveId = "SOLAR_DAWN_MOVE";
    public const string SolarFlareMoveId = "SOLAR_FLARE_MOVE";
    public const string EmberRecedeMoveId = "EMBER_RECEDE_MOVE";
    public const string SolarChargeMoveId = "SOLAR_CHARGE_MOVE";

    public const int IgniteCardLimit = 2;

    public const float CastRelease = 0.62f;
    public const float CastDuration = 1.45f;
    public const float AttackContact = 0.54f;
    public const float AttackDuration = 1.35f;
    public const float PowerUpRelease = 0.58f;
    public const float PowerUpDuration = 1.30f;
    public const float DefendRelease = 0.52f;
    public const float DefendDuration = 1.20f;

    private const string PowerUpSfx = "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_rally";
    private const string DefendSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";

    private bool _partnerFallenTriggered;

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";
    protected override string AttackSfx => "event:/sfx/characters/attack_fire";
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 104, 96);

    public override int MaxInitialHp => MinInitialHp;

    private int DawnBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 7);

    private int DawnStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int FlareDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 29, 25);

    private int RecedeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 7);

    private int ChargeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 7, 6);

    private int PartnerFallenStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int PartnerFallenBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 12, 10);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsSolarDominionPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsArsonistEmberPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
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

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _partnerFallenTriggered = false;
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState(DefendTrigger, new AnimState("defend") { NextState = idle });
    }

    public override async Task BeforeCombatStart()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        ThingsTotemSkyState.Initialize(CombatState, JourneySkyMood.StarryNight);

        if (!Creature.HasPower<ThingsSolarDominionPower>())
        {
            await PowerCmd.Apply<ThingsSolarDominionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                ThingsSolarDominionPower.DominionBonusDamage,
                Creature,
                null);
        }

        Creature.GetPower<ThingsSolarDominionPower>()?.NotifySkyChanged();
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (wasRemovalPrevented)
            return;

        if (creature != Creature &&
            creature.Monster is ThingsMoonTotem &&
            Creature.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            !_partnerFallenTriggered)
        {
            _partnerFallenTriggered = true;
            ThingsTotemSkyState.SetMood(CombatState, JourneySkyMood.Daylight, instant: false, fadeSeconds: 1.2f);
            SfxCmd.Play(PowerUpSfx);
            await BeginMotion(CreatureAnimator.powerUpTrigger, "power_up", PowerUpRelease);

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await PowerCmd.Apply<StrengthPower>(
                    choiceContext, Creature, PartnerFallenStrength, Creature, null);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(Creature, PartnerFallenBlock, ValueProp.Move, null);
            }

            await FinishMotion("power_up", PowerUpDuration);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var solarDawnMove = new MoveState(
            SolarDawnMoveId,
            SolarDawnMove,
            new BuffIntent(),
            new DefendIntent(),
            new DebuffIntent(strong: true));

        var solarFlareMove = new MoveState(
            SolarFlareMoveId,
            SolarFlareMove,
            new SingleAttackIntent(FlareDamage));

        var emberRecedeMove = new MoveState(
            EmberRecedeMoveId,
            EmberRecedeMove,
            new DefendIntent());

        var solarChargeMove = new MoveState(
            SolarChargeMoveId,
            SolarChargeMove,
            new DefendIntent());

        solarDawnMove.FollowUpState = solarFlareMove;
        solarFlareMove.FollowUpState = emberRecedeMove;
        emberRecedeMove.FollowUpState = solarChargeMove;
        solarChargeMove.FollowUpState = solarDawnMove;

        return new MonsterMoveStateMachine(
            [solarDawnMove, solarFlareMove, emberRecedeMove, solarChargeMove],
            solarDawnMove);
    }

    private async Task SolarDawnMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            ThingsTotemSkyState.SetMood(CombatState, JourneySkyMood.Daylight, instant: false, fadeSeconds: 1.8f);
            await CreatureCmd.GainBlock(Creature, DawnBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await PowerCmd.Apply<StrengthPower>(
                choiceContext, Creature, DawnStrength, Creature, null);

            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!playerCreature.IsAlive)
                    continue;

                await ThingsArsonistEmberPower.ApplyOrQueueAsync(
                    choiceContext, playerCreature, Creature, IgniteCardLimit);
            }
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task SolarFlareMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(FlareDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitVfxNode(static target => NFireBurstVfx.Create(target, 0.75f))
            .Execute(null);

        await FinishMotion("attack", AttackDuration);
    }

    private async Task EmberRecedeMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(DefendSfx);
        await BeginMotion(DefendTrigger, "defend", DefendRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, RecedeBlock, ValueProp.Move, null);
        }

        await FinishMotion("defend", DefendDuration);
    }

    private async Task SolarChargeMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(DefendSfx);
        await BeginMotion(DefendTrigger, "defend", DefendRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, ChargeBlock, ValueProp.Move, null);
        }

        await FinishMotion("defend", DefendDuration);
    }

    private List<Creature> GetLivingPlayerCreatures(IReadOnlyList<Creature> targets)
    {
        var seenNetIds = new HashSet<ulong>();
        var living = new List<Creature>();

        foreach (Creature target in targets)
        {
            if (target.IsAlive && target.Player is { } player && seenNetIds.Add(player.NetId))
            {
                living.Add(player.Creature);
            }
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                {
                    living.Add(player.Creature);
                }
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
