using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Random;

namespace STS2_Things.Monsters.ImaginationForms;

/// <summary>
/// Deterministic, multiplayer-safe, non-repeating shuffle bag (GrabBag) for rotating
/// 想象之兽 (Beast of Imagination) through its registered painting-style forms.
///
/// Guarantees:
///   - Starts on the fixed opening form (Starry Night).
///   - Consumes zero RNG calls when only 1 form is registered.
///   - For N &gt;= 2 forms: visits every registered form exactly once per shuffle round,
///     and strictly never repeats the same form back-to-back (including across round boundaries).
/// </summary>
public sealed class ImaginationFormRotationBag
{
    private string _activeFormId = string.Empty;
    private readonly List<string> _remainingBag = [];

    public string ActiveFormId => _activeFormId;
    public IReadOnlyList<string> RemainingBag => _remainingBag;

    public void Reset(string openingFormId, IReadOnlyList<string> orderedFormIds)
    {
        if (string.IsNullOrWhiteSpace(openingFormId))
            throw new ArgumentException("Opening form ID cannot be empty.", nameof(openingFormId));

        _activeFormId = openingFormId;
        _remainingBag.Clear();

        // Opening form is already visited for round 1; pre-populate the round-1 bag with all other forms.
        if (orderedFormIds != null && orderedFormIds.Count > 1)
        {
            for (int i = 0; i < orderedFormIds.Count; i++)
            {
                string id = orderedFormIds[i];
                if (!string.Equals(id, openingFormId, StringComparison.Ordinal))
                    _remainingBag.Add(id);
            }
        }
    }

    /// <summary>
    /// Force the active form (e.g. via dev command or special trigger) while keeping the bag coherent.
    /// </summary>
    public void ForceActiveForm(string formId)
    {
        if (string.IsNullOrWhiteSpace(formId))
            throw new ArgumentException("Form ID cannot be empty.", nameof(formId));

        _activeFormId = formId;
        for (int i = _remainingBag.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_remainingBag[i], formId, StringComparison.Ordinal))
                _remainingBag.RemoveAt(i);
        }
    }

    /// <summary>
    /// Deterministically draw the next eligible non-repeating form using the synchronized combat RNG.
    /// </summary>
    public string DrawNextForm(
        IReadOnlyList<string> orderedFormIds,
        Rng? rng,
        Func<string, bool>? isEligible = null)
    {
        if (orderedFormIds == null || orderedFormIds.Count == 0)
            return _activeFormId;

        if (orderedFormIds.Count == 1)
        {
            _activeFormId = orderedFormIds[0];
            _remainingBag.Clear();
            return _activeFormId;
        }

        // Remove any stale or currently ineligible IDs from the remaining bag.
        for (int i = _remainingBag.Count - 1; i >= 0; i--)
        {
            string id = _remainingBag[i];
            if (!ContainsId(orderedFormIds, id) || (isEligible != null && !isEligible(id)))
                _remainingBag.RemoveAt(i);
        }

        if (_remainingBag.Count == 0)
        {
            for (int i = 0; i < orderedFormIds.Count; i++)
            {
                string id = orderedFormIds[i];
                if (isEligible == null || isEligible(id))
                    _remainingBag.Add(id);
            }
        }

        // Collect all candidates in the remaining bag that differ from the current active form and are eligible.
        var eligibleIndices = new List<int>(_remainingBag.Count);
        for (int i = 0; i < _remainingBag.Count; i++)
        {
            string id = _remainingBag[i];
            if (!string.Equals(id, _activeFormId, StringComparison.Ordinal) &&
                (isEligible == null || isEligible(id)))
            {
                eligibleIndices.Add(i);
            }
        }

        // Edge safeguard (e.g., if only the current or ineligible forms remained in the bag): refill fresh bag.
        if (eligibleIndices.Count == 0)
        {
            _remainingBag.Clear();
            for (int i = 0; i < orderedFormIds.Count; i++)
            {
                string id = orderedFormIds[i];
                if (!string.Equals(id, _activeFormId, StringComparison.Ordinal) &&
                    (isEligible == null || isEligible(id)))
                {
                    _remainingBag.Add(id);
                }
            }
            for (int i = 0; i < _remainingBag.Count; i++)
                eligibleIndices.Add(i);
        }

        // If no other eligible form exists, stay on the active form without consuming RNG.
        if (eligibleIndices.Count == 0)
            return _activeFormId;

        int pickOffset = (rng != null && eligibleIndices.Count > 1)
            ? rng.NextInt(eligibleIndices.Count)
            : 0;
        int bagIndex = eligibleIndices[pickOffset];
        string chosen = _remainingBag[bagIndex];
        _remainingBag.RemoveAt(bagIndex);
        _activeFormId = chosen;
        return chosen;
    }

    public ImaginationFormRotationBag Clone()
    {
        var copy = new ImaginationFormRotationBag
        {
            _activeFormId = _activeFormId,
        };
        copy._remainingBag.AddRange(_remainingBag);
        return copy;
    }

    private static bool ContainsId(IReadOnlyList<string> list, string id)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], id, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
