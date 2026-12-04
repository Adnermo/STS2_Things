using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Core.Models;
using STS2_Things.Map;

namespace STS2_Things.Events;

/// <summary>
/// Act 1B Underdocks-exclusive shared map-topology event: 「潮汐走私暗道 / The Tidal Smuggler's Tunnel」.
/// Pure map-edge freedom trade-off persisted natively via <see cref="MapPoint.Children"/>:
/// - OPEN_ALL_NEXT: Connect the current map node to EVERY node on the next row (row + 1), plus +25 Gold each.
/// - SEAL_FOR_CACHE: Collapse outgoing edges down to 1 deterministic previewed path (preserving quest nodes if any),
///   rewarding each alive player with 1 random Common Relic (fallback +100 Gold).
/// - LEAVE_SUPPLIES: Keep existing routes untouched and gain +40 Gold each.
/// </summary>
public sealed class ThingsTidalSmugglerTunnel : ThingsEventModel
{
    public const int OpenAllBonusGold = 25;
    public const int LeaveGold = 40;
    public const int RelicFallbackGold = 100;

    private bool _settling;

    public override bool IsShared => true;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("OpenGold", OpenAllBonusGold),
        new GoldVar("LeaveGold", LeaveGold),
        new IntVar("NextRowCount", 0),
        new IntVar("NewLinksCount", 0),
        new StringVar("KeptNodeType"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is Underdocks
        && runState.Players.Any(static player => !player.Creature.IsDead)
        && GetNextRowPoints(runState).Count > 1;

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "OPEN_ALL_NEXT", "SEAL_FOR_CACHE", "LEAVE_SUPPLIES");

    public static List<MapPoint> GetNextRowPoints(IRunState runState)
    {
        if (runState.Map is not { } map || runState.CurrentMapCoord is not { } currentCoord)
            return [];

        MapPoint? current = map.GetPoint(currentCoord);
        if (current == null || current.PointType == MapPointType.Boss)
            return [];

        int nextRow = current.coord.row + 1;
        return map.GetAllMapPoints()
            .Where(p => p.coord.row == nextRow && p.PointType != MapPointType.Boss)
            .OrderBy(static p => p.coord.col)
            .ToList();
    }

    public static List<MapPoint> GetUnconnectedNextRowPoints(IRunState runState)
    {
        if (runState.Map is not { } map || runState.CurrentMapCoord is not { } currentCoord)
            return [];

        MapPoint? current = map.GetPoint(currentCoord);
        if (current == null)
            return [];

        return GetNextRowPoints(runState)
            .Where(p => !current.Children.Contains(p))
            .ToList();
    }

    public static MapPoint? PreviewSurvivorChild(IRunState runState)
    {
        if (runState.Map is not { } map || runState.CurrentMapCoord is not { } currentCoord)
            return null;

        MapPoint? current = map.GetPoint(currentCoord);
        if (current == null)
            return null;

        // Exclude same-row paid Crossroads edges so sealing never keeps a lateral link
        // as the sole survivor and severs all forward map exits.
        List<MapPoint> ordered = current.Children
            .Where(c => c.coord.row > current.coord.row)
            .OrderBy(static c => c.coord.row)
            .ThenBy(static c => c.coord.col)
            .ToList();
        if (ordered.Count <= 1)
            return null;

        List<MapPoint> questChildren = ordered.Where(static c => c.Quests.Count > 0).ToList();
        List<MapPoint> pool = questChildren.Count > 0 ? questChildren : ordered;

        Rng sharedRng = CreateRoomRng(runState, "tidal_smuggler_tunnel_seal");
        return pool[sharedRng.NextInt(pool.Count)];
    }

    private static Rng CreateRoomRng(IRunState runState, string salt)
    {
        int row = runState.CurrentMapCoord?.row ?? -1;
        int col = runState.CurrentMapCoord?.col ?? -1;
        return new Rng(runState.Rng.Seed, $"{salt}_{runState.CurrentActIndex}_{runState.TotalFloor}_{row}_{col}");
    }

    private string FormatPointTypeLabel(MapPointType pointType)
    {
        string key = pointType switch
        {
            MapPointType.Monster => "MONSTER",
            MapPointType.Elite => "ELITE",
            MapPointType.RestSite => "REST",
            MapPointType.Shop => "SHOP",
            MapPointType.Treasure => "TREASURE",
            MapPointType.Unknown => "UNKNOWN",
            MapPointType.Boss => "BOSS",
            _ => "UNKNOWN",
        };
        return L10NLookup($"{Id.Entry}.nodeTypes.{key}").GetFormattedText();
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        IRunState runState = EventOwner.RunState;
        ((IntVar)DynamicVars["NextRowCount"]).BaseValue = GetNextRowPoints(runState).Count;
        ((IntVar)DynamicVars["NewLinksCount"]).BaseValue = GetUnconnectedNextRowPoints(runState).Count;
        MapPoint? survivor = PreviewSurvivorChild(runState);
        ((StringVar)DynamicVars["KeptNodeType"]).StringValue = survivor != null
            ? FormatPointTypeLabel(survivor.PointType)
            : FormatPointTypeLabel(MapPointType.Unknown);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        CalculateVars();
        IRunState runState = EventOwner.RunState;

        // Shared event invariant: lock states depend solely on shared ActMap topology,
        // never on per-player state, so every peer builds identical option lists.
        bool canOpenAll = GetUnconnectedNextRowPoints(runState).Count > 0;
        bool canSeal = PreviewSurvivorChild(runState) != null;

        return
        [
            new EventOption(
                this,
                canOpenAll ? OpenAllNextAsync : null,
                InitialOptionKey(canOpenAll ? "OPEN_ALL_NEXT" : "OPEN_ALL_NEXT_LOCKED")),
            new EventOption(
                this,
                canSeal ? SealForCacheAsync : null,
                InitialOptionKey(canSeal ? "SEAL_FOR_CACHE" : "SEAL_FOR_CACHE_LOCKED")),
            new EventOption(
                this,
                LeaveSuppliesAsync,
                InitialOptionKey("LEAVE_SUPPLIES")),
        ];
    }

    private bool IsPrimarySharedActor
    {
        get
        {
            IReadOnlyList<Player> players = EventOwner.RunState.Players;
            if (players.Count == 0)
                return true;
            Player primary = players.FirstOrDefault(static p => !p.Creature.IsDead) ?? players[0];
            return ReferenceEquals(EventOwner, primary);
        }
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private static void RebuildLiveMapPaths(IRunState runState)
    {
        if (runState is RunState concrete && concrete.Map != null)
            Crossroads.Ledger(concrete)?.EnsurePlan(concrete, concrete.Map, concrete.CurrentActIndex);

        if (!TestMode.IsOff || runState.Map == null || NMapScreen.Instance is not { } screen || !GodotObject.IsInstanceValid(screen))
            return;

        screen.SetMap(runState.Map, runState.Rng.Seed, clearDrawings: false);
        if (runState.CurrentMapCoord is { } coord &&
            screen.GetNodeOrNull<Node>("TheMap/MapMarker") != null &&
            runState.Map.GetPoint(coord) != null)
        {
            screen.InitMarker(coord);
        }
        screen.RefreshAllPointVisuals();
    }

    private async Task OpenAllNextAsync()
    {
        if (!BeginSettlement())
            return;

        IRunState runState = EventOwner.RunState;
        int added = GetUnconnectedNextRowPoints(runState).Count;
        int total = GetNextRowPoints(runState).Count;

        if (IsPrimarySharedActor
            && runState.Map is { } map
            && runState.CurrentMapCoord is { } currentCoord
            && map.GetPoint(currentCoord) is { } current)
        {
            foreach (MapPoint target in GetNextRowPoints(runState))
            {
                if (!current.Children.Contains(target))
                    current.AddChildPoint(target);
            }

            RebuildLiveMapPaths(runState);
        }

        ((IntVar)DynamicVars["NextRowCount"]).BaseValue = total;
        ((IntVar)DynamicVars["NewLinksCount"]).BaseValue = Math.Max(added, 0);

        if (!EventOwner.Creature.IsDead)
            await PlayerCmd.GainGold(OpenAllBonusGold, EventOwner);

        Finish("OPEN_ALL_NEXT");
    }

    private async Task SealForCacheAsync()
    {
        if (!BeginSettlement())
            return;

        IRunState runState = EventOwner.RunState;
        MapPoint? survivor = PreviewSurvivorChild(runState);
        ((StringVar)DynamicVars["KeptNodeType"]).StringValue = survivor != null
            ? FormatPointTypeLabel(survivor.PointType)
            : FormatPointTypeLabel(MapPointType.Unknown);

        if (IsPrimarySharedActor
            && survivor != null
            && runState.Map is { } map
            && runState.CurrentMapCoord is { } currentCoord
            && map.GetPoint(currentCoord) is { } current)
        {
            List<MapPoint> toRemove = current.Children
                .Where(c => c.coord.row > current.coord.row && !c.coord.Equals(survivor.coord))
                .ToList();
            foreach (MapPoint child in toRemove)
                current.RemoveChildPoint(child);

            RebuildLiveMapPaths(runState);
        }

        if (!EventOwner.Creature.IsDead)
        {
            RelicModel pulled = RelicFactory.PullNextRelicFromFront(
                EventOwner,
                RelicRarity.Common,
                candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
            if (pulled is Circlet)
                await PlayerCmd.GainGold(RelicFallbackGold, EventOwner);
            else
                await RelicCmd.Obtain(pulled.ToMutable(), EventOwner);
        }

        Finish("SEAL_FOR_CACHE");
    }

    private async Task LeaveSuppliesAsync()
    {
        if (!BeginSettlement())
            return;

        if (!EventOwner.Creature.IsDead)
            await PlayerCmd.GainGold(LeaveGold, EventOwner);

        Finish("LEAVE_SUPPLIES");
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
