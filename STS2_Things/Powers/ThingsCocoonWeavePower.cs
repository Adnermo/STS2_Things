using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 织茧 (Cocoon Weave) — delayed sustain/defense buff used by Bloodwing Moth.
/// At the start of its next turn (in <see cref="AfterBlockCleared"/> so gained Block
/// is not immediately wiped by turn-start block clearing), removes itself, heals
/// <see cref="HealPerStack"/> HP per stack (scaled by player count on enemies), and
/// grants <see cref="BlockPerStack"/> Block per stack via <see cref="ValueProp.Move"/>
/// (which natively applies multiplayer enemy Block scaling).
/// </summary>
public sealed class ThingsCocoonWeavePower : ThingsPowerModel
{
    public const int HealPerStack = 7;
    public const int BlockPerStack = 10;

    private const string HealKey = "Heal";
    private const string BlockKey = "Block";

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(HealKey, HealPerStack),
        new DynamicVar(BlockKey, BlockPerStack),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable && Owner != null)
            {
                int stacks = Math.Max(1, Amount);
                DynamicVars[HealKey].BaseValue = ComputeHealAmount(stacks);
                DynamicVars[BlockKey].BaseValue = PreviewBlockAmount(stacks);
            }

            return base.SmartDescriptionLocKey;
        }
    }

    public override async Task AfterBlockCleared(Creature creature)
    {
        if (creature != Owner || Owner.IsDead || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Creature owner = Owner;
        int stacks = Amount;
        decimal healAmount = ComputeHealAmount(stacks);
        decimal blockAmount = BlockPerStack * stacks;

        Flash();
        await PowerCmd.Remove(this);

        if (owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.Heal(owner, healAmount);
        }

        if (owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(owner, blockAmount, ValueProp.Move, null);
        }
    }

    private decimal ComputeHealAmount(int stacks)
    {
        int playerScale = Owner.Side == CombatSide.Enemy
            ? Math.Max(1, CombatState?.Players.Count ?? 1)
            : 1;
        return (decimal)HealPerStack * stacks * playerScale;
    }

    private decimal PreviewBlockAmount(int stacks)
    {
        decimal baseBlock = (decimal)BlockPerStack * stacks;
        if (Owner == null || CombatState == null)
            return baseBlock;

        decimal modified = Hook.ModifyBlock(
            CombatState,
            Owner,
            baseBlock,
            ValueProp.Move,
            null,
            null,
            out _);
        return (int)Math.Max(0m, modified);
    }
}
