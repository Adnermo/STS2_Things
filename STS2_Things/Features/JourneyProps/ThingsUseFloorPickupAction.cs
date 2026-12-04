using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Visuals;

namespace STS2_Things.Features.JourneyProps;

/// <summary>
/// Deterministic multiplayer-synchronized action for consuming a floor pickup dropped by a broken Journey prop.
/// Enforces shared first-come-first-served ownership across co-op players and executes floor potions safely
/// without assuming membership in <c>Player.PotionSlots</c>.
/// </summary>
public sealed class ThingsUseFloorPickupAction(Player player, int pickupId, uint? targetCombatId) : GameAction
{
    private static readonly MethodInfo? PotionOnUseMethod =
        AccessTools.Method(typeof(PotionModel), "OnUse", [typeof(PlayerChoiceContext), typeof(Creature)]);

    private static readonly MethodInfo? PotionInvokeExecutionFinishedMethod =
        AccessTools.Method(typeof(PotionModel), "InvokeExecutionFinished");

    public override ulong OwnerId => player.NetId;

    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;

    internal static bool IsInPlayerPlayPhase(CombatState combatState, Player actor)
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsEnding)
            return false;

        if (combatState.CurrentSide != CombatSide.Player)
            return false;

        if (CombatManager.Instance.IsEnemyTurnStarted ||
            CombatManager.Instance.EndingPlayerTurnPhaseOne ||
            CombatManager.Instance.EndingPlayerTurnPhaseTwo ||
            CombatManager.Instance.IsPlayerReadyToEndTurn(actor) ||
            !CombatManager.Instance.IsPartOfPlayerTurn(actor))
        {
            return false;
        }

        ActionQueueSynchronizer? sync = RunManager.Instance?.ActionQueueSynchronizer;
        if (sync != null && sync.CombatState != ActionSynchronizerCombatState.PlayPhase)
            return false;

        return true;
    }

    protected override async Task ExecuteAction()
    {
        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsEnding)
            return;

        if (player.Creature.IsDead || player.Creature.CombatState is not CombatState combatState)
            return;

        if (!IsInPlayerPlayPhase(combatState, player))
            return;

        if (!ThingsJourneyPropRegistry.TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) ||
            session == null ||
            !session.TryGetPickup(pickupId, out ThingsFloorPickupInstance? pickup) ||
            pickup == null ||
            pickup.IsConsumed)
        {
            return;
        }

        // Capture pickup screen position BEFORE hiding/removing visual node so NItemThrowVfx launches from the floor!
        Vector2? floorScreenPos = null;
        if (pickup.BoundPickupNode != null &&
            pickup.BoundPickupNode.TryGetTarget(out NJourneyFloorPickupNode? pickupNode) &&
            GodotObject.IsInstanceValid(pickupNode))
        {
            floorScreenPos = pickupNode.GetThrowOriginGlobalPosition();
        }

        if (pickup.Kind == JourneyFloorPickupKind.RandomPotion)
        {
            if (pickup.CanonicalPotion == null)
                return;

            var potion = (PotionModel)pickup.CanonicalPotion.ToMutable();
            potion.Owner = player;

            Creature? target = ResolvePotionTarget(combatState, player, potion, targetCombatId);
            if (!IsValidFloorPotionTarget(potion, target))
            {
                Log.Warn($"STS2_Things: floor potion '{potion.Id.Entry}' target invalid (targetCombatId={targetCombatId}); cancelling pickup use.");
                return;
            }

            // Reserve synchronously BEFORE awaiting so simultaneous co-op clicks can never double-consume!
            pickup.IsConsumed = true;
            session.NotifyPickupConsumed(pickup, player);
            await ExecuteFloorPotionAsync(this, player, combatState, potion, target, floorScreenPos);
            return;
        }

        // Reserve synchronously BEFORE awaiting for all non-potion pickups.
        pickup.IsConsumed = true;
        session.NotifyPickupConsumed(pickup, player);

        switch (pickup.Kind)
        {
            case JourneyFloorPickupKind.GoldPouch:
                if (pickup.GoldAmount > 0)
                    await PlayerCmd.GainGold(pickup.GoldAmount, player);
                break;

            case JourneyFloorPickupKind.EnergyCore:
                SfxCmd.Play("event:/sfx/buff");
                await PlayerCmd.GainEnergy(ThingsJourneyPropCatalog.EnergyCoreGainAmount, player);
                break;

            case JourneyFloorPickupKind.TeaPot:
                SfxCmd.Play("event:/sfx/buff");
                await CreatureCmd.Heal(player.Creature, ThingsJourneyPropCatalog.TeaPotHealAmount);
                break;

            case JourneyFloorPickupKind.WaterPitcher:
                await CreatureCmd.GainBlock(
                    player.Creature,
                    ThingsJourneyPropCatalog.WaterPitcherBlockAmount,
                    ValueProp.Unpowered,
                    null);
                break;
        }
    }

    public override INetAction ToNetAction() => new ThingsNetUseFloorPickupAction
    {
        PickupId = pickupId,
        HasTarget = targetCombatId.HasValue,
        TargetCombatId = targetCombatId ?? 0u,
    };

    private static Creature? ResolvePotionTarget(
        CombatState combatState,
        Player actor,
        PotionModel potion,
        uint? targetCombatId)
    {
        if (targetCombatId.HasValue)
            return combatState.GetCreature(targetCombatId.Value);

        if (potion.TargetType == TargetType.Self)
            return actor.Creature;

        if (potion.TargetType == TargetType.AnyPlayer && combatState.Players.Count == 1)
            return actor.Creature;

        return null;
    }

    private static bool IsValidFloorPotionTarget(PotionModel potion, Creature? target)
    {
        // Floor potions may NEVER target background props.
        if (ThingsJourneyPropRegistry.IsPropCreature(target))
            return false;

        if (potion.TargetType is TargetType.AllEnemies or TargetType.AllAllies or TargetType.None or TargetType.RandomEnemy)
            return true;

        return target != null && target.IsAlive && potion.IsValidTarget(target);
    }

    /// <summary>
    /// Mirrors <see cref="PotionModel.OnUseWrapper"/> without calling <c>RemoveBeforeUse()</c>,
    /// because floor potions never reside in <c>Player.PotionSlots</c>.
    /// </summary>
    private static async Task ExecuteFloorPotionAsync(
        GameAction action,
        Player owner,
        CombatState combatState,
        PotionModel potion,
        Creature? target,
        Vector2? floorScreenPos)
    {
        if (PotionOnUseMethod == null)
        {
            Log.Error("STS2_Things: failed to reflect PotionModel.OnUse for floor potion execution.");
            return;
        }

        var choiceContext = new GameActionPlayerChoiceContext(action);
        choiceContext.PushModel(potion);
        await CombatManager.Instance.WaitForUnpause();
        await Hook.BeforePotionUsed(owner.RunState, combatState, potion, target);

        if (TestMode.IsOff && NCombatRoom.Instance != null)
        {
            NCreature? ownerNode = NCombatRoom.Instance.GetCreatureNode(owner.Creature);
            Vector2 targetPosition = Vector2.Zero;
            if (potion.TargetType.IsSingleTarget())
            {
                targetPosition = NCombatRoom.Instance.GetCreatureNode(target)?.GetBottomOfHitbox() ?? Vector2.Zero;
            }
            else
            {
                List<Creature> group = (potion.TargetType == TargetType.AllEnemies
                    ? combatState.GetCreaturesOnSide(CombatSide.Enemy)
                    : combatState.GetCreaturesOnSide(CombatSide.Player))
                    .Where(c => c.IsHittable)
                    .ToList();
                if (group.Count > 0)
                {
                    foreach (Creature c in group)
                        targetPosition += NCombatRoom.Instance.GetCreatureNode(c)?.VfxSpawnPosition ?? Vector2.Zero;
                    targetPosition /= group.Count;
                }
            }

            Vector2 sourcePosition = floorScreenPos ?? ownerNode?.VfxSpawnPosition ?? Vector2.Zero;
            NItemThrowVfx? throwVfx = NItemThrowVfx.Create(sourcePosition, targetPosition, potion.Image);
            if (throwVfx != null)
            {
                NCombatRoom.Instance.CombatVfxContainer.AddChildSafely(throwVfx);
                await Cmd.Wait(0.45f);
            }
        }

        ulong actorNetId = LocalContext.NetId ?? owner.NetId;
        CombatId? effectCombatId = CombatManager.Instance.BeginCardOrPotionEffect(owner);
        try
        {
#if STS2_V113_1
            var branching = new BranchingPlayerChoiceContext(potion, actorNetId, choiceContext);
#else
            var branching = new BranchingPlayerChoiceContext(potion, actorNetId, GameActionType.Combat, choiceContext);
#endif
            branching.PushModel(potion);
            Task useTask = (Task)PotionOnUseMethod.Invoke(potion, [branching, target])!;
            await branching.AssignTaskAndWaitForPauseOrCompletion(useTask);
        }
        finally
        {
            await CombatManager.Instance.EndCardOrPotionEffect(effectCombatId, owner);
        }

        if (!owner.Creature.IsDead)
        {
            PotionInvokeExecutionFinishedMethod?.Invoke(potion, null);
            if (CombatManager.Instance.IsCurrentLiveCombat(effectCombatId))
                CombatManager.Instance.History.PotionUsed(combatState, potion, target);
            await Hook.AfterPotionUsed(owner.RunState, combatState, potion, target);
            await CombatManager.Instance.CheckForEmptyHand(effectCombatId, choiceContext, owner);
            choiceContext.PopModel(potion);
        }
    }
}

public struct ThingsNetUseFloorPickupAction : INetAction, IPacketSerializable
{
    public int PickupId;
    public bool HasTarget;
    public uint TargetCombatId;

    public GameAction ToGameAction(Player player) =>
        new ThingsUseFloorPickupAction(player, PickupId, HasTarget ? TargetCombatId : null);

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(PickupId);
        writer.WriteBool(HasTarget);
        if (HasTarget)
            writer.WriteUInt(TargetCombatId);
    }

    public void Deserialize(PacketReader reader)
    {
        PickupId = reader.ReadInt();
        HasTarget = reader.ReadBool();
        TargetCombatId = HasTarget ? reader.ReadUInt() : 0u;
    }
}
