using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Random;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// High-level phase of 想象之兽 (Beast of Imagination):
///   - <see cref="OpeningPaintOver"/>: Fixed opening form (Starry Night) paints the corridor 0% -&gt; 33% -&gt; 66% -&gt; 100%
///     across T1–T3, then switches directly into the next registered form at the end of T3.
///   - <see cref="FormCycle"/>: Repeating multi-form cycle where each form performs its 2–3 move cadence,
///     then switches via a deterministic non-repeating shuffle bag with card affliction handoff and a
///     radial wave scene replacement radiating outward from the Beast's center.
/// </summary>
public enum ImaginationBeastPhase
{
    OpeningPaintOver = 0,
    FormCycle = 1,
}

public enum ImaginationFormSwitchReason
{
    CombatStart = 0,
    CycleRotation = 1,
    ForcedSwitch = 2,
    StateMachineFallback = 3,
}

/// <summary>
/// Concrete move states owned by a single registered art-style form.
/// Opening moves are optional (used once at combat start by the opening form);
/// cycle moves define the repeating 2–3 move cadence executed whenever this form is active.
/// </summary>
public sealed class ImaginationFormMoveSet
{
    public string FormId { get; }
    public IReadOnlyList<MoveState> OpeningMoves { get; }
    public IReadOnlyList<MoveState> CycleMoves { get; }

    public MoveState FirstCycleMove => CycleMoves[0];
    public MoveState LastCycleMove => CycleMoves[^1];

    public ImaginationFormMoveSet(
        string formId,
        IReadOnlyList<MoveState> cycleMoves,
        IReadOnlyList<MoveState>? openingMoves = null)
    {
        if (string.IsNullOrWhiteSpace(formId))
            throw new ArgumentException("FormId cannot be null or whitespace.", nameof(formId));
        if (cycleMoves == null || cycleMoves.Count == 0)
            throw new ArgumentException($"Form '{formId}' must define at least one cycle move.", nameof(cycleMoves));

        FormId = formId;
        OpeningMoves = openingMoves ?? Array.Empty<MoveState>();
        CycleMoves = cycleMoves;
    }

    public IEnumerable<MoveState> AllMoves()
    {
        for (int i = 0; i < OpeningMoves.Count; i++)
            yield return OpeningMoves[i];
        for (int i = 0; i < CycleMoves.Count; i++)
            yield return CycleMoves[i];
    }
}

public sealed record ImaginationFormTransitionContext
{
    public required ThingsImaginationBeast Boss { get; init; }
    public ThingsFlowingScribblesPower? ScribblesPower { get; init; }
    public IImaginationBeastForm? PreviousForm { get; init; }
    public required IImaginationBeastForm TargetForm { get; init; }
    public required ImaginationFormSwitchReason Reason { get; init; }
    public required bool TriggerRadialWave { get; init; }
    public Vector2? WaveOriginCorridorUv { get; init; }
    public required int FormSwitchCount { get; init; }
}

/// <summary>
/// Extensible contract for a single painting-style form of <see cref="ThingsImaginationBeast"/>.
/// Adding a new painting style requires implementing this interface (typically via
/// <see cref="ImaginationBeastFormBase"/>) and adding it to <see cref="ImaginationBeastFormCatalog"/>.
/// </summary>
public interface IImaginationBeastForm
{
    string FormId { get; }
    string DisplayKey { get; }
    bool IsOpeningForm { get; }
    ImaginationCorridorStyleSpec CorridorStyle { get; }

    bool CanEnterForm(ThingsImaginationBeast boss);
    bool IsRetiredForCombat(ThingsImaginationBeast boss);
    IEnumerable<string> GetAssetPaths();
    ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss);

    Task OnEnterFormAsync(ImaginationFormTransitionContext context);
    Task OnExitFormAsync(ImaginationFormTransitionContext context);
    void OnEnterFormSync(ThingsImaginationBeast boss, ThingsFlowingScribblesPower? scribblesPower);
}

public abstract class ImaginationBeastFormBase : IImaginationBeastForm
{
    public abstract string FormId { get; }
    public virtual string DisplayKey => FormId;
    public virtual bool IsOpeningForm => false;
    public abstract ImaginationCorridorStyleSpec CorridorStyle { get; }

    public virtual bool CanEnterForm(ThingsImaginationBeast boss) => true;

    public virtual bool IsRetiredForCombat(ThingsImaginationBeast boss) => false;

    public virtual IEnumerable<string> GetAssetPaths() => CorridorStyle.GetAssetPaths();

    public abstract ImaginationFormMoveSet BuildMoveSet(ThingsImaginationBeast boss);

    public virtual Task OnEnterFormAsync(ImaginationFormTransitionContext context) => Task.CompletedTask;

    public virtual Task OnExitFormAsync(ImaginationFormTransitionContext context) => Task.CompletedTask;

    public virtual void OnEnterFormSync(ThingsImaginationBeast boss, ThingsFlowingScribblesPower? scribblesPower)
    {
    }
}

/// <summary>
/// Native <see cref="MonsterState"/> router node that participates directly inside STS2's
/// <see cref="MonsterMoveStateMachine"/>, receiving the official synchronized <see cref="Rng"/>
/// (<c>RunRng.MonsterAi</c>) while staying invisible in Bestiary and <c>StateLog</c>.
/// </summary>
public sealed class ImaginationFormRouterState : MonsterState
{
    private readonly Func<Creature, Rng, bool, string> _resolveNextStateId;

    public override string Id { get; }
    public override bool ShouldAppearInLogs => false;
    public override bool CanTransitionAway => true;
    public bool IsEntered { get; private set; }

    public ImaginationFormRouterState(
        string stateId,
        Func<Creature, Rng, bool, string> resolveNextStateId,
        bool initiallyEntered = false)
    {
        if (string.IsNullOrWhiteSpace(stateId))
            throw new ArgumentException("Router stateId cannot be empty.", nameof(stateId));
        Id = stateId;
        _resolveNextStateId = resolveNextStateId ?? throw new ArgumentNullException(nameof(resolveNextStateId));
        IsEntered = initiallyEntered;
    }

    public override void OnEnterState() => IsEntered = true;

    public override void OnExitState() => IsEntered = false;

    public override string GetNextState(Creature owner, Rng rng) => _resolveNextStateId(owner, rng, IsEntered);

    public override void RegisterStates(Dictionary<string, MonsterState> monsterStates)
    {
        monsterStates.Add(Id, this);
    }
}
