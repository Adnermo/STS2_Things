using System.Collections.Generic;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Canonical opening painting-style form of 想象之兽 (Beast of Imagination):
/// Van Gogh "The Starry Night" swirling oil-paint style.
///
///   Opening Phase (2-move cadence, once at combat start, full 0% -&gt; 100% on Turn 1, T1–T2):
///     1. BRUSH_SWEEP_MOVE    (0% -&gt; 100% full Starry Night immediately on T1 impact; +2 Doodles to Draw, queues Scribbled)
///     2. STAR_TAIL_SLAM_MOVE (2-hit + Block + Strength + 1 Doodle to Discard; paint-surge pulse, triggers radial wave switch after T2)
///   Form Cycle (2-move cadence, entered when Starry Night is drawn in Round 2+ or when only 1 form is registered):
///     1. IMPASTO_TIDE_MOVE   (3-hit + Block + 1 Doodle to Draw + queues Scribbled)
///     2. STARRY_DELUGE_MOVE  (single torrent hit + Strength + 2 Doodles to Discard; cycle capstone -&gt; triggers radial wave switch)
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

        var starTailSlamMove = new MoveState(
            ThingsImaginationBeast.StarTailSlamMoveId,
            boss.ExecuteStarTailSlamMoveAsync,
            new MultiAttackIntent(boss.StarTailSlamDamage, ThingsImaginationBeast.TailSlamContacts.Length),
            new DefendIntent(),
            new BuffIntent(),
            new StatusIntent(1));

        var impastoTideMove = new MoveState(
            ThingsImaginationBeast.ImpastoTideMoveId,
            boss.ExecuteImpastoTideMoveAsync,
            new MultiAttackIntent(boss.ImpastoTideDamage, ThingsImaginationBeast.ImpastoTideContacts.Length),
            new DefendIntent(),
            new StatusIntent(1),
            new DebuffIntent());

        var starryDelugeMove = new MoveState(
            ThingsImaginationBeast.StarryDelugeMoveId,
            boss.ExecuteStarryDelugeMoveAsync,
            new SingleAttackIntent(boss.StarryDelugeDamage),
            new BuffIntent(),
            new StatusIntent(2));

        return new ImaginationFormMoveSet(
            FormId,
            cycleMoves: [impastoTideMove, starryDelugeMove],
            openingMoves: [brushSweepMove, starTailSlamMove]);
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
