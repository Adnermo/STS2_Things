using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Platform;

namespace STS2_Things.Core.Models;

/// <summary>
/// Shared v2.0 base class for all <c>STS2_Things</c> events.
/// Centralizes owner validation, combat-layout state lookup, potion belt permissions,
/// and dual-version max-HP loss commands.
/// </summary>
public abstract class ThingsEventModel : EventModel
{
    protected Player EventOwner => Owner ?? throw new InvalidOperationException($"Event {Id} has no owner.");

    protected CombatState CombatLayoutState => EngineAccess.GetEventCombatLayoutState(this);

    protected bool PlayerCanModifyPotions
    {
        get => Sts2VersionSeam.GetPlayerCanModifyPotions(EventOwner);
        set => Sts2VersionSeam.SetPlayerCanModifyPotions(EventOwner, value);
    }

    protected IEnumerable<PotionModel> GetPlayerPotionOptions()
        => Sts2VersionSeam.GetPlayerPotionOptions(EventOwner);

    protected Task LoseEventOwnerMaxHpAsync(PlayerChoiceContext choiceContext, decimal amount)
        => Sts2VersionSeam.LoseMaxHp(choiceContext, EventOwner.Creature, amount);

    /// <summary>
    /// Ensures continuations after multiplayer barrier awaits resume on Godot's main thread so
    /// <c>NEventLayout.AddOptions</c> adds the <c>PROCEED</c> button synchronously before calling
    /// <c>NEventOptionButton.RefreshVotes()</c> (which dereferences <c>_Ready()</c>-initialized children).
    /// </summary>
    protected static Task EnsureMainThreadAsync()
    {
        if (NGame.IsMainThread() || Engine.GetMainLoop() is not SceneTree)
            return Task.CompletedTask;

        // Deliberately omit RunContinuationsAsynchronously so the continuation runs inline inside the
        // deferred main-thread callback rather than bouncing back onto the ThreadPool.
        var tcs = new TaskCompletionSource();
        Callable.From(() => tcs.TrySetResult()).CallDeferred();
        return tcs.Task;
    }

    protected bool IsActiveInEventSynchronizer() =>
        RunManager.Instance?.EventSynchronizer is { Events: { } events } && events.Contains(this);
}
