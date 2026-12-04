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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 沸水茶壳 (Boiling Shell) — Innate power on <see cref="ThingsTeapotHermitCrab"/> (paired with innate
/// vanilla <see cref="BarricadePower"/> so Block persists across turns unless broken).
/// Triggers at the start of the Enemy Turn (<see cref="BeforeSideTurnStart"/>) BEFORE enemy Block
/// clear check in <c>Creature.AfterTurnStart</c>:
/// - If the Teapot Hermit Crab still has remaining <c>Block &gt; 0</c>, its kettle boils over,
///   flashing this power and granting <c>+Amount</c> <see cref="StrengthPower"/> (<c>+2</c> on A0,
///   <c>+3</c> on A7+ <c>DeadlyEnemies</c>).
/// - Breaking the crab's Block during the Player Turn stops it from boiling over (<c>0</c> Strength)
///   and cools its idle animation back from <c>boiling_idle_loop</c> to <c>idle_loop</c>.
/// </summary>
public sealed class ThingsBoilingShellPower : ThingsPowerModel
{
    private const string KettleSteamSfx = "event:/sfx/enemy/enemy_attacks/turret_operator/turret_operator_buff";

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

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

        if (owner.Block <= 0 || Amount <= 0)
            return;

        Flash();
        SfxCmd.Play(KettleSteamSfx);
        await PowerCmd.Apply<StrengthPower>(choiceContext, owner, Amount, owner, null);
    }

    public override Task AfterBlockGained(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        if (IsMutable && creature == Owner && Owner is { IsAlive: true, Monster: ThingsTeapotHermitCrab crab })
        {
            crab.SyncBoilingIdleVisuals();
        }

        return Task.CompletedTask;
    }

    protected override Task OnBlockBrokenAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature? breaker)
    {
        if (IsMutable && target == Owner && Owner is { IsAlive: true, Monster: ThingsTeapotHermitCrab crab })
        {
            crab.SyncBoilingIdleVisuals();
        }

        return Task.CompletedTask;
    }

    public override Task AfterBlockCleared(Creature creature)
    {
        if (IsMutable && creature == Owner && Owner is { IsAlive: true, Monster: ThingsTeapotHermitCrab crab })
        {
            crab.SyncBoilingIdleVisuals();
        }

        return Task.CompletedTask;
    }
}
