using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 壳内蓄劲 (Shell Surge) — Single-turn guarded scaling buff applied by
/// <see cref="ThingsLagavulinHatchling"/> during <c>SHELL_RETREAT_MOVE</c>.
/// - If the player breaks the hatchling's <c>Block</c> during the Player Turn (<see cref="OnBlockBrokenAsync"/>),
///   this power immediately clears and cancels the pending Strength gain, dropping its visual out of
///   <c>molting_idle_loop</c>.
/// - If any <c>Block &gt; 0</c> survives until the start of the Enemy Turn (<see cref="BeforeSideTurnStart"/>,
///   before enemy Block expires), it flashes, grants <c>+Amount</c> permanent <see cref="StrengthPower"/>
///   (<c>+2</c> on A0, <c>+3</c> on A9+ <c>DeadlyEnemies</c>), refreshes intent UI immediately for
///   <c>FRANTIC_CLAW_MOVE</c>, and removes itself.
/// </summary>
public sealed class ThingsShellMoltingPower : ThingsPowerModel
{
    private const string MoltSurgeSfx = "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_cast";

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!IsMutable || side != CombatSide.Enemy)
            return;

        if (Owner is not { IsAlive: true } owner || CombatManager.Instance.IsOverOrEnding)
            return;

        int gain = Amount;
        bool survived = owner.Block > 0 && gain > 0;

        if (survived)
        {
            Flash();
            SfxCmd.Play(MoltSurgeSfx);
        }

        if (owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }

        if (survived && owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, owner, gain, owner, null);
            Sts2VersionSeam.RefreshMonsterIntentsUi(owner);
        }

        if (owner.IsAlive && owner.Monster is ThingsLagavulinHatchling hatchling)
        {
            hatchling.SyncIdleVisuals();
        }
    }

    protected override async Task OnBlockBrokenAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature? breaker)
    {
        if (!IsMutable || target != Owner || Owner is not { IsAlive: true } owner)
            return;

        Flash();
        if (owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }

        if (owner.IsAlive && owner.Monster is ThingsLagavulinHatchling hatchling)
        {
            hatchling.SyncIdleVisuals();
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (IsMutable && oldOwner is { IsAlive: true, Monster: ThingsLagavulinHatchling hatchling })
        {
            hatchling.SyncIdleVisuals();
        }

        return base.AfterRemoved(oldOwner);
    }
}
