using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Features.MerchantBargain;
using STS2_Things.Platform;

namespace STS2_Things.Modifiers;

/// <summary>
/// Deterministic RunState hook subscriber applying the 50% one-purchase discount from
/// <see cref="Potions.ThingsMerchantsRebate"/>.
/// <para>
/// Must sort lexicographically before <see cref="ThingsMerchantBargainPricePolicy.SubscriptionId"/>
/// (<c>"STS2_Things.DiscountPotionPrice"</c> &lt; <c>"STS2_Things.MerchantBargainPrice"</c>)
/// and never re-discounts entries already overridden by a won Merchant Bargain fight.
/// </para>
/// </summary>
public sealed class ThingsMerchantRebatePricePolicy : ThingsModifierModel
{
    public const string SubscriptionId = "STS2_Things.DiscountPotionPrice";

    private sealed class RunDiscountState
    {
        public MerchantRoom? ActiveRoom;
        public readonly HashSet<Player> DiscountedPlayers = [];
        public readonly Dictionary<Player, int> PlayerDiscountGenerations = [];
        public int NextGeneration;
    }

    private static readonly ConditionalWeakTable<IRunState, RunDiscountState> RunStates = new();
    private static bool _subscribed;
    private static AbstractModel[]? _cachedPolicy;

    public override LocString Title => new("potions", "THINGS_MERCHANTS_REBATE.title");

    public override LocString Description => new("potions", "THINGS_MERCHANTS_REBATE.description");

    public static void EnsureSubscribed()
    {
        if (_subscribed)
            return;

        ModHelper.SubscribeForRunStateHooks(
            SubscriptionId,
            static runState => runState.CurrentRoom is MerchantRoom
                ? _cachedPolicy ??= [ModelDb.Modifier<ThingsMerchantRebatePricePolicy>()]
                : Array.Empty<AbstractModel>());
        _subscribed = true;
    }

    internal static void ActivateDiscount(IRunState runState, MerchantRoom room, Player player)
    {
        RunDiscountState state = RunStates.GetOrCreateValue(runState);
        if (!ReferenceEquals(state.ActiveRoom, room))
        {
            state.ActiveRoom = room;
            state.DiscountedPlayers.Clear();
            state.PlayerDiscountGenerations.Clear();
        }

        state.DiscountedPlayers.Add(player);
        state.PlayerDiscountGenerations[player] = ++state.NextGeneration;
    }

    internal static bool TryGetActiveDiscountGeneration(IRunState? runState, Player? player, out int generation)
    {
        generation = 0;
        if (runState is null || player is null || runState.CurrentRoom is not MerchantRoom room)
            return false;

        if (!RunStates.TryGetValue(runState, out RunDiscountState? state))
            return false;

        if (!ReferenceEquals(state.ActiveRoom, room) || !state.DiscountedPlayers.Contains(player))
            return false;

        return state.PlayerDiscountGenerations.TryGetValue(player, out generation);
    }

    internal static bool HasActiveDiscount(IRunState? runState, Player? player)
    {
        if (runState is null || player is null || runState.CurrentRoom is not MerchantRoom room)
            return false;

        if (!RunStates.TryGetValue(runState, out RunDiscountState? state))
            return false;

        return ReferenceEquals(state.ActiveRoom, room) && state.DiscountedPlayers.Contains(player);
    }

    internal static bool IsEntryDiscounted(MerchantEntry? entry)
    {
        if (entry is not { IsStocked: true })
            return false;

        Player? entryPlayer = Sts2VersionSeam.GetMerchantEntryPlayer(entry);
        return entryPlayer != null &&
               !MerchantBargainManager.TryGetPriceOverride(entry, out _) &&
               HasActiveDiscount(entryPlayer.RunState, entryPlayer);
    }

    public override decimal ModifyMerchantPrice(Player player, MerchantEntry entry, decimal cost)
    {
        if (player?.RunState is not { } runState || Sts2VersionSeam.IsBlitz(runState))
            return cost;

        if (!HasActiveDiscount(runState, player))
            return cost;

        // Preserve exact negotiated Merchant Bargain gold price without doubling the discount.
        if (MerchantBargainManager.TryGetPriceOverride(entry, out _))
            return cost;

        return cost * 0.5m;
    }

    public override Task AfterItemPurchased(Player player, MerchantEntry itemPurchased, int goldSpent)
    {
        if (player?.RunState is { } runState &&
            RunStates.TryGetValue(runState, out RunDiscountState? state) &&
            ReferenceEquals(state.ActiveRoom, runState.CurrentRoom as MerchantRoom))
        {
            // A pre-rebate Merchant Bargain PriceOverride bypassed the 50% discount in ModifyMerchantPrice,
            // so keep the player's rebate active when the purchased item received 0% discount from it.
            if (MerchantBargainManager.TryGetPriceOverrideDetails(itemPurchased, out _, out bool negotiatedUnderRebate) &&
                !negotiatedUnderRebate)
            {
                return Task.CompletedTask;
            }

            state.DiscountedPlayers.Remove(player);
            state.PlayerDiscountGenerations.Remove(player);
        }

        return Task.CompletedTask;
    }
}
