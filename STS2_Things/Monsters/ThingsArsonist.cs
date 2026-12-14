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
using MegaCrit.Sts2.Core.Models.Cards;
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
/// 纵火者 (Arsonist) — Act 3 Normal Enemy for the "Journey" (征程) corridor.
/// Deterministic 4-turn cycle:
///   Ignite Hand (15/18 dmg + Ember Countdown 3 ticks for next turn; consumes Pyromania) ->
///   Flame Sweep (20/23 dmg + 2/3 Burns to Discard) ->
///   Pressurize (14/18 Block + 2/3 Strength + 1 Burn to Discard) ->
///   Twin Flameburst (10x2 / 11x2 dmg + 2 Burns to Discard + regains Pyromania for next turn's Ignite Hand) -> repeat.
/// </summary>
public sealed class ThingsArsonist : ThingsSpineMonster
{
    public const int EmberTickCount = 3;

    public const string FlameBurstTrigger = "FlameBurst";

    public const float IgniteHandRelease = 0.64f;
    public const float FlameSweepContact = 0.56f;
    public const float PressurizeRelease = 0.66f;
    public static readonly float[] FlameBurstContacts = [0.46f, 0.94f];

    private const float IgniteHandDuration = 1.60f;
    private const float FlameSweepDuration = 1.45f;
    private const float PressurizeDuration = 1.35f;
    private const float FlameBurstDuration = 1.55f;

    private const int PressurizeBurnCount = 1;
    private const int FlameBurstBurnCount = 2;

    internal const string FlamethrowerSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_flamethrower";
    private const string BuffSfx = "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_buff";

    protected override string AttackSfx => FlamethrowerSfx;
    protected override string CastSfx => FlamethrowerSfx;
    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";
    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_die";
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 212, 196);

    public override int MaxInitialHp => MinInitialHp;

    private int IgniteHandDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 18, 15);

    private int FlameSweepDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 23, 20);

    private int FlameSweepBurnCount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int PressurizeBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 18, 14);

    private int PressurizeStrength => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    private int FlameBurstDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 11, 10);

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsArsonistPyroPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsArsonistEmberPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Card<Burn>().PortraitPath,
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

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState(FlameBurstTrigger, new AnimState("flame_burst") { NextState = idle });
    }

    public override async Task BeforeCombatStart()
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (!Creature.HasPower<ThingsArsonistPyroPower>())
        {
            await PowerCmd.Apply<ThingsArsonistPyroPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (creature != Creature || wasRemovalPrevented || CombatState is not { } combatState)
            return;

        bool anyLivingIgniteSource = combatState.Enemies.Any(
            e => e.IsAlive && e != Creature && e.Monster is ThingsArsonist or ThingsSunTotem);
        if (anyLivingIgniteSource)
            return;

        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            !combatState.Enemies.Any(e => e.IsAlive && e != Creature);

        foreach (Player player in combatState.Players)
        {
            if (player.Creature.GetPower<ThingsArsonistEmberPower>() is { } ember &&
                (combatEnding || (ember.Pending && !ember.Active)))
            {
                await PowerCmd.Remove(ember);
            }

            if (combatEnding && player.PlayerCombatState is { } pcs)
            {
                foreach (CardModel card in pcs.AllCards.ToArray())
                {
                    if (card.Affliction is ThingsAflame)
                    {
                        CardCmd.ClearAffliction(card);
                    }
                }
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var igniteHandMove = new MoveState("IGNITE_HAND_MOVE", IgniteHandMove,
            new SingleAttackIntent(IgniteHandDamage), new DebuffIntent(strong: true));

        var flameSweepMove = new MoveState("FLAME_SWEEP_MOVE", FlameSweepMove,
            new SingleAttackIntent(FlameSweepDamage), new StatusIntent(FlameSweepBurnCount));

        var pressurizeMove = new MoveState("PRESSURIZE_MOVE", PressurizeMove,
            new DefendIntent(), new BuffIntent(), new StatusIntent(PressurizeBurnCount));

        var flameBurstMove = new MoveState("FLAME_BURST_MOVE", FlameBurstMove,
            new MultiAttackIntent(FlameBurstDamage, FlameBurstContacts.Length), new StatusIntent(FlameBurstBurnCount));

        igniteHandMove.FollowUpState = flameSweepMove;
        flameSweepMove.FollowUpState = pressurizeMove;
        pressurizeMove.FollowUpState = flameBurstMove;
        flameBurstMove.FollowUpState = igniteHandMove;

        return new MonsterMoveStateMachine(
            [igniteHandMove, flameSweepMove, pressurizeMove, flameBurstMove],
            igniteHandMove);
    }

    private async Task IgniteHandMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(IgniteHandDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.castTrigger, "cast", IgniteHandRelease))
            .WithAttackerFx(null, FlamethrowerSfx)
            .WithHitVfxNode(static target => NFireBurstVfx.Create(target, 0.75f))
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            Creature.GetPower<ThingsArsonistPyroPower>()?.ShowIgnite();

            var choiceContext = new ThrowingPlayerChoiceContext();
            foreach (Creature playerCreature in GetLivingPlayerCreatures(targets))
            {
                if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!playerCreature.IsAlive)
                    continue;

                await ThingsArsonistEmberPower.ApplyOrQueueAsync(
                    choiceContext, playerCreature, Creature, igniteCardLimit: 0);
            }

            if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding &&
                Creature.GetPower<ThingsArsonistPyroPower>() is { } activePyro)
            {
                await PowerCmd.Remove(activePyro);
            }
        }

        await FinishMotion("cast", IgniteHandDuration);
    }

    private async Task FlameSweepMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(FlameSweepDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", FlameSweepContact))
            .WithAttackerFx(null, FlamethrowerSfx)
            .WithHitVfxNode(static target => NFireBurstVfx.Create(target, 0.75f))
            .Execute(null);

        await FinishMotion("attack", FlameSweepDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddBurnsToLivingPlayersAsync(targets, FlameSweepBurnCount);
        }
    }

    private async Task PressurizeMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(BuffSfx);
        await BeginMotion(CreatureAnimator.powerUpTrigger, "power_up", PressurizeRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, PressurizeBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(), Creature, PressurizeStrength, Creature, null);
        }

        await FinishMotion("power_up", PressurizeDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddBurnsToLivingPlayersAsync(targets, PressurizeBurnCount);
        }
    }

    private async Task FlameBurstMove(IReadOnlyList<Creature> targets)
    {
        int strike = 0;
        await DamageCmd.Attack(FlameBurstDamage)
            .WithHitCount(FlameBurstContacts.Length)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(async () =>
            {
                int beat = strike++ % FlameBurstContacts.Length;
                if (beat == 0)
                {
                    if (strike > 1)
                    {
                        await FinishMotion("flame_burst", FlameBurstDuration);
                    }
                    SfxCmd.Play(FlamethrowerSfx);
                    await CreatureCmd.TriggerAnim(Creature, FlameBurstTrigger, 0f);
                }
                else
                {
                    SfxCmd.Play(FlamethrowerSfx);
                }

                float previous = beat == 0 ? 0f : FlameBurstContacts[beat - 1];
                float fallback = beat == 0
                    ? FlameBurstContacts[0]
                    : Math.Max(0.18f, FlameBurstContacts[beat] - previous);
                await WaitForPose("flame_burst", FlameBurstContacts[beat], fallback);
            })
            .WithHitVfxNode(static target => NFireBurstVfx.Create(target, 0.75f))
            .Execute(null);

        await FinishMotion("flame_burst", FlameBurstDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddBurnsToLivingPlayersAsync(targets, FlameBurstBurnCount);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding && !Creature.HasPower<ThingsArsonistPyroPower>())
        {
            await PowerCmd.Apply<ThingsArsonistPyroPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        }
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

    private async Task AddBurnsToLivingPlayersAsync(IReadOnlyList<Creature> targets, int count)
    {
        List<Creature> livingPlayers = GetLivingPlayerCreatures(targets);
        if (livingPlayers.Count == 0)
            return;

        await CardPileCmd.AddToCombatAndPreview<Burn>(livingPlayers, PileType.Discard, count, null);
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
