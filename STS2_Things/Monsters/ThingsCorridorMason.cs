using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Platform;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 残廊石匠 (Corridor Mason) — Act 3 "Journey" (征程) Normal/Strong duo artisan enemy.
/// Fights behind a <see cref="ThingsCrumblingPillar"/> that grants 50% Attack damage reduction while standing.
/// Alternates chisel strikes, iron-mallet flurries, and column reinforcement; whenever the pillar slot is vacant
/// (after the fractured column has crashed onto the player), spends a turn on <c>REBUILD_PILLAR_MOVE</c>
/// to crane-hoist a fresh (progressively lighter) marble column back into the corridor.
/// </summary>
public sealed class ThingsCorridorMason : ThingsSpineMonster
{
    public const string ChiselStrikeMoveId = "CHISEL_STRIKE_MOVE";
    public const string BolsterArchMoveId = "BOLSTER_ARCH_MOVE";
    public const string MalletFlurryMoveId = "MALLET_FLURRY_MOVE";
    public const string RebuildPillarMoveId = "REBUILD_PILLAR_MOVE";
    public const string PillarCheckBranchId = "PILLAR_CHECK_BRANCH";

    public const string BuildTrigger = "Build";

    public const float AttackContact = 0.46f;
    public const float AttackDuration = 1.10f;
    public const float CastHit = 0.46f;
    public const float CastDuration = 1.05f;
    public const float BuildLift = 0.58f;
    public const float BuildDuration = 1.30f;

    private int _rebuildCount;
    private int _cycleIndex;

    public int RebuildCount => _rebuildCount;

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 174, 160);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 180, 166);

    public int ChiselStrikeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 22, 19);

    public const int ChiselWeakStacks = 1;

    public int MalletFlurryDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 11, 10);

    public const int MalletFlurryHits = 2;

    public int BolsterPillarBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 12, 10);

    public int BolsterSelfBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 10, 8);

    public int BolsterStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 2);

    public int RebuildSelfBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 10, 8);

    public override float HpBarSizeReduction => 48f;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_attack";

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/fabricator/fabricator_die";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<WeakPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsCrumblingPillarPower>().ResolvedBigIconPath,
        .. ModelDb.Monster<ThingsCrumblingPillar>().AssetPaths,
    ]);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _rebuildCount = 0;
        _cycleIndex = 0;
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        animator.AddAnyState(BuildTrigger, new AnimState("build") { NextState = idle });
    }

    public int ComputeRebuildPillarHp(int rebuildOrdinal)
    {
        // Progressively lighter rebuilt marble columns so combat has clear forward momentum!
        // 1st rebuild: 44 (A8+: 48), 2nd rebuild: 36 (A8+: 40), 3rd+: 30 (A8+: 34)
        int baseHp = rebuildOrdinal switch
        {
            <= 1 => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 48, 44),
            2 => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 40, 36),
            _ => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 34, 30),
        };
        return baseHp;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var chiselStrike = new MoveState(
            ChiselStrikeMoveId,
            ChiselStrikeMove,
            new SingleAttackIntent(ChiselStrikeDamage),
            new DebuffIntent());

        var bolsterArch = new MoveState(
            BolsterArchMoveId,
            BolsterArchMove,
            new DefendIntent(),
            new BuffIntent());

        var malletFlurry = new MoveState(
            MalletFlurryMoveId,
            MalletFlurryMove,
            new MultiAttackIntent(MalletFlurryDamage, MalletFlurryHits));

        var rebuildPillar = new MoveState(
            RebuildPillarMoveId,
            RebuildPillarMove,
            new SummonIntent(),
            new DefendIntent());

        var branch = new ConditionalBranchState(PillarCheckBranchId);
        branch.AddState(rebuildPillar, () => !HasAnyPillarInCombat());
        branch.AddState(chiselStrike, () => HasAnyPillarInCombat() && _cycleIndex % 3 == 0);
        branch.AddState(bolsterArch, () => HasAnyPillarInCombat() && _cycleIndex % 3 == 1);
        branch.AddState(malletFlurry, () => HasAnyPillarInCombat() && _cycleIndex % 3 == 2);

        chiselStrike.FollowUpState = branch;
        bolsterArch.FollowUpState = branch;
        malletFlurry.FollowUpState = branch;
        rebuildPillar.FollowUpState = branch;

        return new MonsterMoveStateMachine(
            [chiselStrike, bolsterArch, malletFlurry, rebuildPillar, branch],
            chiselStrike);
    }

    private bool HasAnyPillarInCombat()
    {
        if (CombatState == null)
            return false;

        // Wait until the teetering pillar has actually crashed & left combat before rebuilding!
        return CombatState.Enemies.Any(e =>
            e != Creature &&
            e.Monster is ThingsCrumblingPillar p &&
            !p.HasCollapsed &&
            (e.IsAlive || p.IsTeetering));
    }

    private Creature? FindStandingPillar()
    {
        return CombatState?.Enemies.FirstOrDefault(e =>
            e.IsAlive &&
            e != Creature &&
            e.Monster is ThingsCrumblingPillar p &&
            !p.IsTeetering &&
            !p.HasCollapsed);
    }

    private async Task ChiselStrikeMove(IReadOnlyList<Creature> targets)
    {
        _cycleIndex++;
        await DamageCmd.Attack(ChiselStrikeDamage)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, AttackContact)
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            IReadOnlyList<Creature> living = targets.Where(t => t.IsAlive && t.IsPlayer).ToList();
            if (living.Count > 0)
            {
                await PowerCmd.Apply<WeakPower>(
                    new ThrowingPlayerChoiceContext(),
                    living,
                    ChiselWeakStacks,
                    Creature,
                    null);
            }
        }

        await WaitForCombatBeatAsync(AttackDuration - AttackContact);
    }

    private async Task BolsterArchMove(IReadOnlyList<Creature> _)
    {
        _cycleIndex++;
        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.castTrigger, 0f);
        await WaitForCombatBeatAsync(CastHit);

        Creature? standingPillar = FindStandingPillar();
        if (standingPillar != null)
        {
            await CreatureCmd.GainBlock(standingPillar, BolsterPillarBlock, ValueProp.Move, null);
            await CreatureCmd.GainBlock(Creature, BolsterSelfBlock, ValueProp.Move, null);
        }
        else
        {
            // Pillar is currently teetering/gone — reinforce self slightly harder instead
            await CreatureCmd.GainBlock(Creature, BolsterSelfBlock + 4, ValueProp.Move, null);
        }

        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(),
            Creature,
            BolsterStrengthGain,
            Creature,
            null);

        await WaitForCombatBeatAsync(CastDuration - CastHit);
    }

    private async Task MalletFlurryMove(IReadOnlyList<Creature> _)
    {
        _cycleIndex++;
        await DamageCmd.Attack(MalletFlurryDamage)
            .WithHitCount(MalletFlurryHits)
            .FromMonster(this)
            .WithAttackerAnim(CreatureAnimator.attackTrigger, AttackContact)
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        await WaitForCombatBeatAsync(AttackDuration - AttackContact);
    }

    private async Task RebuildPillarMove(IReadOnlyList<Creature> _)
    {
        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, BuildTrigger, 0f);
        await WaitForCombatBeatAsync(BuildLift);

        await CreatureCmd.GainBlock(Creature, RebuildSelfBlock, ValueProp.Move, null);

        if (CombatState != null && !HasAnyPillarInCombat())
        {
            _rebuildCount++;
            var freshPillar = (ThingsCrumblingPillar)ModelDb.Monster<ThingsCrumblingPillar>().ToMutable();
            freshPillar.ConfigureInitialHp(ComputeRebuildPillarHp(_rebuildCount), hasMasonPartner: true);

            string? slot = ResolvePillarSlot();
            Creature spawned = await CreatureCmd.Add(freshPillar, CombatState, CombatSide.Enemy, slot);
            await CreatureCmd.TriggerAnim(spawned, "Summon", 0f);
            SfxCmd.Play("event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_attack");
        }

        await WaitForCombatBeatAsync(BuildDuration - BuildLift);
    }

    private string? ResolvePillarSlot()
    {
        if (CombatState?.Encounter == null)
            return null;

        if (CombatState.Encounter.Slots.Contains(ThingsCorridorMasonEncounter.PillarSlot) &&
            !CombatState.Enemies.Any(e => string.Equals(e.SlotName, ThingsCorridorMasonEncounter.PillarSlot, StringComparison.Ordinal)))
        {
            return ThingsCorridorMasonEncounter.PillarSlot;
        }

        string nextSlot = CombatState.Encounter.GetNextSlot(CombatState);
        return string.IsNullOrEmpty(nextSlot) ? null : nextSlot;
    }
}
