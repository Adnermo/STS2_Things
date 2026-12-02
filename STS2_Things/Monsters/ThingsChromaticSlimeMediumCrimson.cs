using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using STS2_Things.Powers;

namespace STS2_Things.Monsters;

/// <summary>
/// Medium Crimson Chromatic Slime. Aggressive glass-cannon that multi-strikes and escalates Strength,
/// splitting upon death into 2 Small Crimson slimes each with one-third of its Max HP.
/// </summary>
public sealed class ThingsChromaticSlimeMediumCrimson : ThingsChromaticSlimeMediumBase
{
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 23, 20);
    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 26, 23);

    public override ChromaticStrain? OwnStrain => ChromaticStrain.Crimson;

    protected override string? PreferredSkinName => "crimson";
    protected override float? VariantBoundsTop => -198f;
    protected override Vector2? VariantCenterPos => new(0f, -96f);
    protected override Vector2? VariantIntentPos => new(-4f, -234f);

    protected override string? PreferredAttackAnimation => "attack_crimson";
    protected override string? PreferredPowerUpAnimation => "power_crimson";

    private int RendDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 7, 5);
    private const int RendHits = 2;
    private int SurgeStrength => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 3, 2);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var crimsonRend = new MoveState(
            "CRIMSON_REND_MOVE",
            CrimsonRendMove,
            new MultiAttackIntent(RendDamage, RendHits));
        var crystalSurge = new MoveState(
            "CRYSTAL_SURGE_MOVE",
            CrystalSurgeMove,
            new BuffIntent());

        crimsonRend.FollowUpState = crystalSurge;
        crystalSurge.FollowUpState = crimsonRend;
        var initial = StartMovePhase % 2 == 0 ? crimsonRend : crystalSurge;
        return new MonsterMoveStateMachine([crimsonRend, crystalSurge], initial);
    }

    private async Task CrimsonRendMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(RendDamage)
            .WithHitCount(RendHits)
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.36f)
            .OnlyPlayAnimOnce()
            .WithAttackerFx(null, AttackSfx)
            .WithHitFx("vfx/vfx_slime_impact")
            .Execute(null);
    }

    private async Task CrystalSurgeMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, "PowerUp", 0.45f);
        if (!CanAct)
            return;

        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), Creature, SurgeStrength, Creature, null);
    }
}
