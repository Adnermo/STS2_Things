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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 月之图腾 (Moon Totem) — Rear totem of the Act 3 "Journey" (征程) duo encounter
/// <see cref="Encounters.ThingsSunMoonTotemsEncounter"/>.
/// Deterministic 4-turn cycle:
///   Starlight Ward (7/8 Block to ALL living enemies) ->
///   Lunar Gather (7/8 Block) ->
///   Lunar Nightfall (StarryNight + 7/8 Block + 2/3 Strength + Freeze 2 random Hand cards for 2 plays) ->
///   Lunar Cleave (25/29 base dmg [30/35 w/ Lunar Dominion +3 &amp; Strength] + 1 Weak) -> repeat.
/// When Sun Totem falls, immediately forces StarryNight and surges (+2/3 Strength, +10/12 Block).
/// </summary>
public sealed class ThingsMoonTotem : ThingsSpineMonster
{
    public const string DefendTrigger = "Defend";

    public const string StarlightWardMoveId = "STARLIGHT_WARD_MOVE";
    public const string LunarGatherMoveId = "LUNAR_GATHER_MOVE";
    public const string LunarNightfallMoveId = "LUNAR_NIGHTFALL_MOVE";
    public const string LunarCleaveMoveId = "LUNAR_CLEAVE_MOVE";

    public const int FreezeCardLimit = 2;
    public const int FrozenThawPlays = 2;
    public const int CleaveWeakAmount = 1;

    public const float CastRelease = 0.62f;
    public const float CastDuration = 1.45f;
    public const float AttackContact = 0.54f;
    public const float AttackDuration = 1.35f;
    public const float PowerUpRelease = 0.58f;
    public const float PowerUpDuration = 1.30f;
    public const float DefendRelease = 0.52f;
    public const float DefendDuration = 1.20f;

    private const string PowerUpSfx = "event:/sfx/characters/regent/regent_guiding_star";
    private const string DefendSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";
    internal const string ShatterSfx = "event:/sfx/characters/defect/defect_glass_channel";

    private bool _partnerFallenTriggered;

    protected override string CastSfx => "event:/sfx/characters/defect/defect_frost_channel";
    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_soul_beam";
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 104, 96);

    public override int MaxInitialHp => MinInitialHp;

    private int WardBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 7);

    private int GatherBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 7);

    private int NightfallBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 8, 7);

    private int NightfallStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int CleaveDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 29, 25);

    private int PartnerFallenStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int PartnerFallenBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 12, 10);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsLunarDominionPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsFrostBindPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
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

        if (!Creature.HasPower<ThingsLunarDominionPower>())
        {
            await PowerCmd.Apply<ThingsLunarDominionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                ThingsLunarDominionPower.DominionBonusDamage,
                Creature,
                null);
        }

        Creature.GetPower<ThingsLunarDominionPower>()?.NotifySkyChanged();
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
            creature.Monster is ThingsSunTotem &&
            Creature.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            !_partnerFallenTriggered)
        {
            _partnerFallenTriggered = true;
            ThingsTotemSkyState.SetMood(CombatState, JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.2f);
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
        var starlightWardMove = new MoveState(
            StarlightWardMoveId,
            StarlightWardMove,
            new DefendIntent());

        var lunarGatherMove = new MoveState(
            LunarGatherMoveId,
            LunarGatherMove,
            new DefendIntent());

        var lunarNightfallMove = new MoveState(
            LunarNightfallMoveId,
            LunarNightfallMove,
            new BuffIntent(),
            new DefendIntent(),
            new DebuffIntent(strong: true));

        var lunarCleaveMove = new MoveState(
            LunarCleaveMoveId,
            LunarCleaveMove,
            new SingleAttackIntent(CleaveDamage),
            new DebuffIntent());

        starlightWardMove.FollowUpState = lunarGatherMove;
        lunarGatherMove.FollowUpState = lunarNightfallMove;
        lunarNightfallMove.FollowUpState = lunarCleaveMove;
        lunarCleaveMove.FollowUpState = starlightWardMove;

        return new MonsterMoveStateMachine(
            [starlightWardMove, lunarGatherMove, lunarNightfallMove, lunarCleaveMove],
            starlightWardMove);
    }

    private async Task StarlightWardMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(DefendSfx);
        await BeginMotion(DefendTrigger, "defend", DefendRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && CombatState is { } combatState)
        {
            foreach (Creature ally in combatState.Enemies.Where(static e => e.IsAlive).ToArray())
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!ally.IsAlive)
                    continue;

                await CreatureCmd.GainBlock(ally, WardBlock, ValueProp.Move, null);
            }
        }

        await FinishMotion("defend", DefendDuration);
    }

    private async Task LunarGatherMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(DefendSfx);
        await BeginMotion(DefendTrigger, "defend", DefendRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, GatherBlock, ValueProp.Move, null);
        }

        await FinishMotion("defend", DefendDuration);
    }

    private async Task LunarNightfallMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", CastRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            ThingsTotemSkyState.SetMood(CombatState, JourneySkyMood.StarryNight, instant: false, fadeSeconds: 1.8f);
            await CreatureCmd.GainBlock(Creature, NightfallBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            await PowerCmd.Apply<StrengthPower>(
                choiceContext, Creature, NightfallStrength, Creature, null);

            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!playerCreature.IsAlive)
                    continue;

                await ThingsFrostBindPower.ApplyOrQueueAsync(
                    choiceContext, playerCreature, Creature, FreezeCardLimit, FrozenThawPlays);
            }
        }

        await FinishMotion("cast", CastDuration);
    }

    private async Task LunarCleaveMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(CleaveDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", AttackContact))
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var choiceContext = new ThrowingPlayerChoiceContext();
            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!playerCreature.IsAlive)
                    continue;

                await PowerCmd.Apply<WeakPower>(
                    choiceContext, playerCreature, CleaveWeakAmount, Creature, null);
            }
        }

        await FinishMotion("attack", AttackDuration);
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
