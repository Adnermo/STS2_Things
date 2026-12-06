using System.Collections.Generic;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Canonical opening painting-style form of 想象之兽 (Beast of Imagination):
/// Van Gogh "The Starry Night" swirling oil-paint style.
///
///   Opening Phase (once at combat start, full 0% -&gt; 100% on Turn 1):
///     1. BRUSH_SWEEP_MOVE    (0% -&gt; 100% full Starry Night immediately on T1 impact)
///     2. REWRITE_SURGE_MOVE  (paint-surge pulse; fallback 100% if T1 was skipped)
///     3. STAR_TAIL_SLAM_MOVE (paint-surge pulse, immediately triggers radial wave switch to next form after T3)
///   Form Cycle (entered when Starry Night is drawn in Round 2+ or when only 1 form is registered):
///     1. STARRY_DELUGE_MOVE
///     2. IMPASTO_TIDE_MOVE
///     3. MANIC_DRAFT_MOVE    (cycle capstone -&gt; triggers radial wave switch to next form)
/// </summary>
public sealed class StarryNightImaginationForm : ImaginationBeastFormBase
{
    public const string StarryNightFormId = ImaginationCorridorStyleSpec.StarryNightStyleId;

    public override string FormId => StarryNightFormId;
    public override string DisplayKey => "STARRY_NIGHT";
    public override bool IsOpeningForm => true;
    public override ImaginationCorridorStyleSpec CorridorStyle => ImaginationCorridorStyleSpec.StarryNight;

    public override ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss)
    {
        var brushSweepMove = new MoveState(
            ThingsImaginationBeast.BrushSweepMoveId,
            boss.ExecuteBrushSweepMoveAsync,
            new SingleAttackIntent(boss.BrushSweepDamage),
            new StatusIntent(2),
            new DebuffIntent());

        var rewriteSurgeMove = new MoveState(
            ThingsImaginationBeast.RewriteSurgeMoveId,
            boss.ExecuteRewriteSurgeMoveAsync,
            new DefendIntent(),
            new BuffIntent(),
            new DebuffIntent());

        var starTailSlamMove = new MoveState(
            ThingsImaginationBeast.StarTailSlamMoveId,
            boss.ExecuteStarTailSlamMoveAsync,
            new MultiAttackIntent(boss.StarTailSlamDamage, ThingsImaginationBeast.TailSlamContacts.Length),
            new StatusIntent(2));

        var starryDelugeMove = new MoveState(
            ThingsImaginationBeast.StarryDelugeMoveId,
            boss.ExecuteStarryDelugeMoveAsync,
            new SingleAttackIntent(boss.StarryDelugeDamage),
            new StatusIntent(2),
            new DebuffIntent());

        var impastoTideMove = new MoveState(
            ThingsImaginationBeast.ImpastoTideMoveId,
            boss.ExecuteImpastoTideMoveAsync,
            new MultiAttackIntent(boss.ImpastoTideDamage, ThingsImaginationBeast.ImpastoTideContacts.Length),
            new DefendIntent(),
            new DebuffIntent());

        var manicDraftMove = new MoveState(
            ThingsImaginationBeast.ManicDraftMoveId,
            boss.ExecuteManicDraftMoveAsync,
            new DefendIntent(),
            new BuffIntent(),
            new StatusIntent(2));

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [starryDelugeMove, impastoTideMove, manicDraftMove],
            openingMoves: [brushSweepMove, rewriteSurgeMove, starTailSlamMove]);
    }
}

/// <summary>
/// Central catalog of production art-style forms registered on <see cref="ThingsImaginationBeast"/>.
/// Adding a new painting style later only requires registering a new <see cref="IImaginationBeastForm"/>
/// entry here (and adding its localization keys &amp; art assets).
/// </summary>
public static class ImaginationBeastFormCatalog
{
    public static IReadOnlyList<IImaginationBeastForm> CreateDefaultForms() =>
    [
        new StarryNightImaginationForm(),
        new CollageImaginationForm(),
        new PicassoImaginationForm(),
        new InkWashImaginationForm(),
        new AeroImaginationForm(),
        new MaximalistImaginationForm(),
        new AsciiImaginationForm(),
        new RealismImaginationForm(),
    ];
}
