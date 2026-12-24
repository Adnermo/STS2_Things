using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using STS2_Things.Core.Models;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Monsters;

/// <summary>
/// Canonical detached destructible background prop &amp; armed parallel train carriage entity
/// for Act 3 Journey Corridor &amp; Train scenes.
/// Never added to <c>CombatState.Enemies</c> so AoE attacks, random targeting, debuffs, enemy ally buffs,
/// Dread Dominions, turn loops, and win conditions remain 100% blind to it.
/// </summary>
public sealed class ThingsCombatPropMonster : ThingsMonsterModel
{
    public const string PropVisualsScenePath = "res://scenes/creature_visuals/things_combat_prop.tscn";

    private ThingsJourneyPropSpec? _propSpec;
    private bool _isBroken;
    private bool _isActiveTarget = true;
    private MoveState? _parallelVolleyState;

    public ThingsJourneyPropSpec? PropSpec => _propSpec;

    public bool IsBroken => _isBroken;

    public bool IsParallelTrainCar => _propSpec?.IsParallelTrainCar == true;

    public bool IsActiveTarget => _isActiveTarget && !_isBroken;

    public int MachineGunDamage => _propSpec?.MachineGunDamage ?? 0;

    public int MachineGunHitCount => !IsParallelTrainCar
        ? 0
        : AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies,
            _propSpec!.MachineGunAscensionHits,
            _propSpec!.MachineGunBaseHits);

    public override int MinInitialHp => 10;

    public override int MaxInitialHp => 50;

    protected override string AssetSlug => "things_combat_prop";

    protected override string VisualsPath => PropVisualsScenePath;

    public override bool CanChangeScale => false;

    public override bool ShouldShowInCompendium => false;

    protected override bool IsMonsterInteractable => !_isBroken && _isActiveTarget;

    public override DamageSfxType TakeDamageSfxType => _propSpec?.DamageSfxType ?? DamageSfxType.Stone;

    public override bool HasDeathSfx => false;

    public override LocString Title => _propSpec != null
        ? new LocString("monsters", _propSpec.LocKey + ".name")
        : new LocString("monsters", "THINGS_COMBAT_PROP.name");

    public IEnumerable<IHoverTip> GetInspectHoverTips()
    {
        if (!IsParallelTrainCar || !IsActiveTarget)
            return Array.Empty<IHoverTip>();

        var tips = new List<IHoverTip>();
        if (Creature?.CombatState != null && NextMove != null)
        {
            foreach (IHoverTip tip in Creature.HoverTips)
                tips.Add(tip);
        }

        tips.Add(new HoverTip(
            new LocString("monsters", "THINGS_PROP_PARALLEL_CAR_TOOLTIP.title"),
            new LocString("monsters", "THINGS_PROP_PARALLEL_CAR_TOOLTIP.description")));
        return tips;
    }

    public void ConfigureProp(ThingsJourneyPropSpec spec)
    {
        AssertMutable();
        _propSpec = spec;
        _isBroken = false;
        _isActiveTarget = true;
    }

    public void SetActiveTarget(bool active)
    {
        AssertMutable();
        _isActiveTarget = active;
    }

    public void MarkBroken()
    {
        AssertMutable();
        _isBroken = true;
        _isActiveTarget = false;
    }

    /// <summary>
    /// Initializes the repeating automatic machine-gun volley move &amp; native <see cref="MultiAttackIntent"/>
    /// without consuming any vanilla <c>RunRng.MonsterAi</c> state.
    /// </summary>
    public void InitializeParallelTrainMoveState()
    {
        AssertMutable();
        if (!IsParallelTrainCar)
            return;

        SetUpForCombat();
        if (_parallelVolleyState != null)
        {
            SetMoveImmediate(_parallelVolleyState, forceTransition: true);
        }
    }

    internal static bool IsPeacefulTicketInspection(CombatState combatState)
    {
        bool hasAliveInspector = false;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (!enemy.IsAlive)
                continue;

            if (enemy.Monster is ThingsTicketInspector inspector)
            {
                if (inspector.IsProvoked)
                    return false;

                hasAliveInspector = true;
            }
            else if (enemy.Monster is ThingsTicketSeller seller)
            {
                if (seller.IsProvoked)
                    return false;
            }
            else
            {
                return false;
            }
        }

        return hasAliveInspector;
    }

    public async Task PerformParallelVolleyAsync(CombatState combatState)
    {
        if (!IsParallelTrainCar || !IsActiveTarget || Creature == null || !Creature.IsAlive)
            return;

        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsEnding)
            return;

        if (IsPeacefulTicketInspection(combatState))
            return;

        int hitDamage = MachineGunDamage;
        int hitCount = MachineGunHitCount;
        if (hitDamage <= 0 || hitCount <= 0)
            return;

        // Crisp 3D cupola rotation & target lock-on beat so players clearly see the turret swing toward them!
        ThingsJourneyPropRegistry.NotifyParallelTurretAiming(Creature);
        await Cmd.CustomScaledWait(0.22f, 0.38f);

        if (!IsActiveTarget || Creature.IsDead || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsEnding)
            return;

        int shotIndex = 0;
        await DamageCmd.Attack(hitDamage)
            .WithHitCount(hitCount)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .BeforeDamage(async () =>
            {
                int currentShot = shotIndex++;
                ThingsJourneyPropRegistry.NotifyParallelTurretShot(Creature, currentShot, hitCount);
                await Cmd.CustomScaledWait(0.055f, 0.115f);
            })
            .Execute(null);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        if (IsParallelTrainCar)
        {
            var volley = new MoveState(
                "PARALLEL_MG_VOLLEY",
                ExecuteVolleyMoveAsync,
                new MultiAttackIntent(MachineGunDamage, () => MachineGunHitCount));
            volley.FollowUpState = volley;
            _parallelVolleyState = volley;
            return new MonsterMoveStateMachine([volley], volley);
        }

        var idle = new MoveState("PROP_IDLE", _ => Task.CompletedTask, Array.Empty<AbstractIntent>());
        idle.FollowUpState = idle;
        return new MonsterMoveStateMachine([idle], idle);
    }

    private Task ExecuteVolleyMoveAsync(IReadOnlyList<Creature> _) =>
        Creature?.CombatState is CombatState combatState
            ? PerformParallelVolleyAsync(combatState)
            : Task.CompletedTask;
}
