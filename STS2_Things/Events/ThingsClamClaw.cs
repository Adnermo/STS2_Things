using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Audio;
using STS2_Things.Core.Models;
using STS2_Things.Events.Minigames;

namespace STS2_Things.Events;

/// <summary>
/// Underdocks (Act 1B) Sewer Clam Claw Machine event ("蚌口夹珍 / Clam Claw Crane").
/// Offers three Gold-priced tiers for 2, 4, or 6 grabs (15 / 30 / 45 Gold) plus a clean zero-reward Leave option.
/// Uses an animated Underdocks Sewer Clam whose upper and lower shells clamp prizes inside its shell cavity.
/// </summary>
public sealed class ThingsClamClaw : ThingsEventModel
{
    public const int Tier1GoldCost = ClamClawMinigame.Tier1GoldCost;
    public const int Tier1Grabs = ClamClawMinigame.Tier1Grabs;
    public const int Tier2GoldCost = ClamClawMinigame.Tier2GoldCost;
    public const int Tier2Grabs = ClamClawMinigame.Tier2Grabs;
    public const int Tier3GoldCost = ClamClawMinigame.Tier3GoldCost;
    public const int Tier3Grabs = ClamClawMinigame.Tier3Grabs;

    private bool _settling;
    private ThingsClamClawOutcome? _bufferedRemoteOutcome;
    private TaskCompletionSource<ThingsClamClawOutcome>? _remoteOutcomeWaiter;
    private Action? _remoteWaiterCancelRegistration;

    /// <summary>
    /// Optional driver used exclusively by headless probes/tests when NOverlayStack is absent.
    /// </summary>
    internal Func<ClamClawMinigame, Task>? MinigameTestDriver { get; set; }

    public override bool IsDeterministic => false;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
        _bufferedRemoteOutcome = null;
        _remoteOutcomeWaiter = null;
        _remoteWaiterCancelRegistration = null;
        MinigameTestDriver = null;
    }

    protected override void OnEventFinished()
    {
        base.OnEventFinished();
        CancelPendingRemoteWaiter();
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("Tier1Gold", Tier1GoldCost),
        new IntVar("Tier1Grabs", Tier1Grabs),
        new GoldVar("Tier2Gold", Tier2GoldCost),
        new IntVar("Tier2Grabs", Tier2Grabs),
        new GoldVar("Tier3Gold", Tier3GoldCost),
        new IntVar("Tier3Grabs", Tier3Grabs),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player =>
            !player.Creature.IsDead
            && player.Gold >= Tier1GoldCost);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "GRAB_1", "GRAB_2", "GRAB_3", "LEAVE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState).Concat(
        [
            "res://images/events/minigames/things_clam_claw_bg.png",
            "res://images/events/minigames/things_clam_shell_upper.png",
            "res://images/events/minigames/things_clam_shell_lower.png",
            "res://images/events/minigames/things_clam_mouth_back.png",
            "res://images/events/minigames/things_clam_hinge.png",
            "res://images/events/crystal_sphere/crystal_sphere_relic.png",
            "res://images/events/minigames/things_loot_relic_rare_box.png",
            "res://images/events/crystal_sphere/crystal_sphere_big_gold.png",
            "res://images/events/crystal_sphere/crystal_sphere_gold.png",
            "res://images/relics/old_coin.png",
            "res://images/events/crystal_sphere/crystal_sphere_rare_potion.png",
            "res://images/events/crystal_sphere/crystal_sphere_uncommon_card_reward.png",
            "res://images/events/minigames/things_loot_scrap_bauble.png",
            "res://shaders/things_bilge_water.gdshader",
            ThingsMinigameUiTheme.DivineButtonPath,
            ThingsMinigameUiTheme.DivineButtonOutlinePath,
            ThingsMinigameUiTheme.TinyNinePatchPath,
            ..ThingsSfx.ClamClawAssetPaths,
        ]).Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EventOption tier1 = EventOwner.Gold >= Tier1GoldCost
            ? new EventOption(this, Grab1Async, InitialOptionKey("GRAB_1"))
            : new EventOption(this, null, InitialOptionKey("GRAB_1_NO_GOLD"));
        EventOption tier2 = EventOwner.Gold >= Tier2GoldCost
            ? new EventOption(this, Grab2Async, InitialOptionKey("GRAB_2"))
            : new EventOption(this, null, InitialOptionKey("GRAB_2_NO_GOLD"));
        EventOption tier3 = EventOwner.Gold >= Tier3GoldCost
            ? new EventOption(this, Grab3Async, InitialOptionKey("GRAB_3"))
            : new EventOption(this, null, InitialOptionKey("GRAB_3_NO_GOLD"));
        EventOption leave = new(this, LeaveAsync, InitialOptionKey("LEAVE"));

        return [tier1, tier2, tier3, leave];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private void RecoverFromCancellation()
    {
        _settling = false;
        CancelPendingRemoteWaiter();
        if (!ThingsEventMinigameSync.IsRunActive || IsFinished)
            return;
        if (EventOwner.Creature.IsDead)
            SetEventFinished(L10NLookup("GENERIC.youAreDead.description"));
        else
            SetEventState(InitialDescription, GenerateInitialOptions());
    }

    internal void ReceiveRemoteOutcome(ThingsClamClawOutcome outcome)
    {
        TaskCompletionSource<ThingsClamClawOutcome>? waiter = _remoteOutcomeWaiter;
        _remoteOutcomeWaiter = null;
        if (waiter != null && waiter.TrySetResult(outcome))
            return;
        _bufferedRemoteOutcome = outcome;
    }

    private void CancelPendingRemoteWaiter()
    {
        Action? cancel = _remoteWaiterCancelRegistration;
        _remoteWaiterCancelRegistration = null;
        if (cancel != null)
            ThingsEventMinigameSync.UnregisterRemoteWaiter(cancel);

        TaskCompletionSource<ThingsClamClawOutcome>? waiter = _remoteOutcomeWaiter;
        _remoteOutcomeWaiter = null;
        waiter?.TrySetCanceled();
    }

    private Task Grab1Async() => RunClawTierAsync(Tier1GoldCost, Tier1Grabs);
    private Task Grab2Async() => RunClawTierAsync(Tier2GoldCost, Tier2Grabs);
    private Task Grab3Async() => RunClawTierAsync(Tier3GoldCost, Tier3Grabs);

    private async Task RunClawTierAsync(int goldCost, int grabs)
    {
        if (!BeginSettlement())
            return;

        try
        {
            Player player = EventOwner;
            if (player.Creature.IsDead)
            {
                SetEventFinished(L10NLookup("GENERIC.youAreDead.description"));
                return;
            }

            if (player.Gold < goldCost)
            {
                _settling = false;
                SetEventState(InitialDescription, GenerateInitialOptions());
                return;
            }

            ThingsClamClawOutcome outcome;
            if (LocalContext.IsMe(player))
            {
                // Use an isolated derived RNG for local-only claw physics/slip rolls so EventModel.Rng
                // is never mutated out of sync with remote peers.
                var minigame = new ClamClawMinigame(player, CreateLocalMinigameRng(player, grabs), grabs);
                NClamClawScreen? screen = null;
                try
                {
                    if (MinigameTestDriver != null)
                    {
                        await MinigameTestDriver(minigame);
                        minigame.ConfirmExit();
                        outcome = await minigame.CompletionTask;
                    }
                    else if (NOverlayStack.Instance != null)
                    {
                        screen = NClamClawScreen.Create(minigame);
                        NOverlayStack.Instance.Push(screen);
                        outcome = await minigame.CompletionTask;
                    }
                    else
                    {
                        outcome = minigame.BuildOutcome();
                    }
                }
                catch (OperationCanceledException)
                {
                    RecoverFromCancellation();
                    return;
                }
                finally
                {
                    if (screen != null &&
                        !screen.WasClosedByOverlayStack &&
                        Godot.GodotObject.IsInstanceValid(screen) &&
                        screen.IsInsideTree() &&
                        !screen.IsQueuedForDeletion() &&
                        ThingsEventMinigameSync.IsRunActive &&
                        NOverlayStack.Instance != null)
                    {
                        NOverlayStack.Instance.Remove(screen);
                    }
                }

                if (!ThingsEventMinigameSync.IsRunActive)
                    return;

                ThingsEventMinigameSync.SendClamClawResult(outcome);
            }
            else
            {
                try
                {
                    outcome = await WaitForRemoteOutcomeAsync();
                }
                catch (OperationCanceledException)
                {
                    RecoverFromCancellation();
                    return;
                }

                if (!ThingsEventMinigameSync.IsRunActive)
                    return;
            }

            if (player.Creature.IsDead)
            {
                SetEventFinished(L10NLookup("GENERIC.youAreDead.description"));
                return;
            }

            // Deduct gold after outcome arrives so remote disconnect cancellation never charges without settling.
            int actualGoldCost = Math.Min(goldCost, player.Gold);
            if (actualGoldCost > 0)
                await PlayerCmd.LoseGold(actualGoldCost, player, GoldLossType.Spent);

            await ApplyOutcomeAsync(player, outcome);
        }
        finally
        {
            if (!IsFinished)
                _settling = false;
        }
    }

    private async Task<ThingsClamClawOutcome> WaitForRemoteOutcomeAsync()
    {
        if (_bufferedRemoteOutcome != null)
        {
            ThingsClamClawOutcome buffered = _bufferedRemoteOutcome;
            _bufferedRemoteOutcome = null;
            return buffered;
        }

        var waiter = new TaskCompletionSource<ThingsClamClawOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        _remoteOutcomeWaiter = waiter;
        Action cancel = () =>
        {
            if (ReferenceEquals(_remoteOutcomeWaiter, waiter))
                _remoteOutcomeWaiter = null;
            waiter.TrySetCanceled();
        };
        _remoteWaiterCancelRegistration = cancel;
        ThingsEventMinigameSync.RegisterRemoteWaiter(EventOwner.NetId, cancel);
        try
        {
            return await waiter.Task;
        }
        finally
        {
            if (ReferenceEquals(_remoteOutcomeWaiter, waiter))
                _remoteOutcomeWaiter = null;
            if (ReferenceEquals(_remoteWaiterCancelRegistration, cancel))
            {
                _remoteWaiterCancelRegistration = null;
                ThingsEventMinigameSync.UnregisterRemoteWaiter(cancel);
            }
        }
    }

    internal async Task ApplyOutcomeAsync(Player player, ThingsClamClawOutcome outcome)
    {
        List<Reward> rewards = BuildRewards(player, outcome);
        if (rewards.Count > 0)
            await ThingsEventMinigameSync.TryOfferCustomRewardsAsync(player, rewards);

        if (!ThingsEventMinigameSync.IsRunActive)
            return;

        Finish(outcome.HasAnyLoot ? "CLAW_HAUL.description" : "CLAW_EMPTY.description");
    }

    private static List<Reward> BuildRewards(Player player, ThingsClamClawOutcome outcome)
    {
        var rewards = new List<Reward>();
        int goldTotal = outcome.GoldAmount;

        for (int i = 0; i < outcome.RareRelicCount; i++)
        {
            if (ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Rare))
                rewards.Add(new RelicReward(RelicRarity.Rare, player));
            else
                goldTotal += ClamClawMinigame.RareRelicFallbackGold;
        }

        for (int i = 0; i < outcome.CommonRelicCount; i++)
        {
            if (ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Common))
                rewards.Add(new RelicReward(RelicRarity.Common, player));
            else
                goldTotal += ClamClawMinigame.RelicFallbackGold;
        }

        if (goldTotal > 0)
            rewards.Add(new GoldReward(goldTotal, goldTotal, player));

        if (outcome.PotionCount > 0 && ThingsEventHelpers.HasUnlockedPotions(player))
        {
            for (int i = 0; i < outcome.PotionCount; i++)
                rewards.Add(new PotionReward(player));
        }

        for (int i = 0; i < outcome.CardCount; i++)
        {
            CardCreationOptions options = CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool]);
            rewards.Add(new CardReward(options, 3, player));
        }

        return rewards;
    }

    private Task LeaveAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        Finish("LEAVE.description");
        return Task.CompletedTask;
    }

    private static Rng CreateLocalMinigameRng(Player player, int grabs)
    {
        IRunState runState = player.RunState;
        unchecked
        {
            ulong h = 14695981039346656037UL;
            string seedStr = runState.Rng.StringSeed ?? "things_clam_claw";
            foreach (char ch in seedStr)
            {
                h ^= ch;
                h *= 1099511628211UL;
            }
            h ^= (ulong)(uint)runState.TotalFloor * 7919UL;
            h *= 1099511628211UL;
            h ^= (ulong)(uint)runState.CurrentActIndex * 313UL;
            h *= 1099511628211UL;
            h ^= player.NetId;
            h *= 1099511628211UL;
            h ^= (ulong)(uint)grabs * 131UL;
            return new Rng(h == 0UL ? 1337UL : h, "things_clam_claw");
        }
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
