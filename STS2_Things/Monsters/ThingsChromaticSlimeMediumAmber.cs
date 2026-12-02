using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

/// <summary>
/// Medium Amber Chromatic Slime. Enters combat armored with mineral Block and reinforces itself
/// while trading blows, splitting upon death into 2 Small Amber slimes each with one-third of its Max HP.
/// </summary>
public sealed class ThingsChromaticSlimeMediumAmber : ThingsChromaticSlimeMediumBase
{
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 25, 22);
    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 28, 25);

    public override ChromaticStrain? OwnStrain => ChromaticStrain.Amber;

    internal override int OpeningBlock => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 8, 6);
    protected override string? PreferredSkinName => "amber";
    protected override float? VariantBoundsTop => -178f;
    protected override Vector2? VariantCenterPos => new(0f, -88f);
    protected override Vector2? VariantIntentPos => new(-4f, -214f);
    protected override string? PreferredAttackAnimation => "attack_amber";
    protected override string? PreferredPowerUpAnimation => "power_amber";
    private int BashDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 9, 7);
    private int BashBlock => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 6, 4);
    private int ShellDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 8, 6);
    private int ShellBlock => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 8, 6);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var amberBash = new MoveState(
            "AMBER_BASH_MOVE",
            AmberBashMove,
            new SingleAttackIntent(BashDamage),
            new DefendIntent());
        var stoneShell = new MoveState(
            "STONE_SHELL_MOVE",
            StoneShellMove,
            new SingleAttackIntent(ShellDamage),
            new DefendIntent());

        amberBash.FollowUpState = stoneShell;
        stoneShell.FollowUpState = amberBash;
        var initial = StartMovePhase % 2 == 0 ? amberBash : stoneShell;
        return new MonsterMoveStateMachine([amberBash, stoneShell], initial);
    }

    private async Task AmberBashMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(BashDamage)
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.36f)
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_slime_impact")
            .Execute(null);
        if (!CanAct)
            return;

        await CreatureCmd.GainBlock(Creature, BashBlock, ValueProp.Move, null);
    }

    private async Task StoneShellMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, "PowerUp", 0.45f);
        if (!CanAct)
            return;

        await CreatureCmd.GainBlock(Creature, ShellBlock, ValueProp.Move, null);
        await DamageCmd.Attack(ShellDamage)
            .FromMonster(this)
            .OnlyPlayAnimOnce()
            .WithHitFx("vfx/vfx_slime_impact")
            .Execute(null);
    }
}
