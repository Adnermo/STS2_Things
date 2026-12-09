using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Runs;

namespace STS2_Things.Map;

[GlobalClass]
public partial class NCrossroadLayer : Node2D
{
    private NMapScreen _screen = null!;
    private RunState _run = null!;
    private ActMap _map = null!;
    private CrossroadActPlan _plan = null!;
    private Dictionary<MapCoord, NMapPoint> _points = [];
    private readonly Dictionary<NCrossroadButton, CrossroadRecord> _buttons = [];
    private readonly List<RoadVisual> _roadVisuals = [];
    private Texture2D? _roadDot;

    private sealed class RoadVisual(NMapPoint a, NMapPoint b, NCrossroadButton button, bool isOpen)
    {
        public NMapPoint A { get; } = a;
        public NMapPoint B { get; } = b;
        public NCrossroadButton Button { get; } = button;
        public bool IsOpen { get; } = isOpen;
        public readonly List<TextureRect> Dots = [];
        public Vector2 LastStart = new(float.NaN, float.NaN);
        public Vector2 LastEnd = new(float.NaN, float.NaN);
    }
    private readonly Dictionary<NMapPoint, (NodePath Before, NodePath Road)> _focusLinks = [];
    private const float OpenPollIntervalSeconds = 0.10f;
    private NGenericPopup? _popup;
    private bool _asking;
    private bool _wasScreenOpen;
    private bool _signalsHooked;
    private float _pollAccum;
    private ActiveScreenContext? _screenContext;

    public static void Attach(NMapScreen screen, RunState run, ActMap map)
    {
        if (screen == null || !GodotObject.IsInstanceValid(screen) || screen.IsQueuedForDeletion())
            return;

        Control? container = screen.GetNodeOrNull<Control>("TheMap/Points");
        if (container == null || !GodotObject.IsInstanceValid(container) || container.IsQueuedForDeletion())
            return;

        // SetMap queues its old children for deletion at the end of the frame.
        // Detach the old layer now so it cannot keep handling changes or keep
        // the replacement's name occupied during the same frame.
        foreach (var previous in container.GetChildren().OfType<NCrossroadLayer>())
        {
            container.RemoveChild(previous);
            previous.QueueFree();
        }
        var plan = Crossroads.Ledger(run)?.EnsurePlan(run, map, run.CurrentActIndex);
        if (plan == null || plan.Roads.Count == 0) return;
        var layer = new NCrossroadLayer
        {
            Name = "ThingsCrossroads", _screen = screen, _run = run, _map = map, _plan = plan,
            // Retiring points still share this container and the new points'
            // coordinates until Godot flushes its deletion queue.
            _points = container.GetChildren().OfType<NMapPoint>()
                .Where(p => GodotObject.IsInstanceValid(p) && !p.IsQueuedForDeletion()).ToDictionary(p => p.Point.coord),
        };
        container.AddChild(layer);
    }

    public static Texture2D? LoadNativeMapDotTexture(Node? mapRoot = null)
    {
        static bool IsValidDot(Texture2D? tex) =>
            tex != null && !tex.ResourcePath.Contains("missing_", StringComparison.OrdinalIgnoreCase);

        if (mapRoot?.GetNodeOrNull<Control>("TheMap/Paths") is { } paths)
        {
            foreach (Node child in paths.GetChildren())
            {
                if (child is TextureRect { Texture: { } liveDot } && IsValidDot(liveDot))
                    return liveDot;
            }
        }

        if (GD.Load<PackedScene>("res://scenes/ui/map_dot.tscn") is { } dotScene)
        {
            TextureRect sample = dotScene.Instantiate<TextureRect>();
            Texture2D? sceneDot = sample.Texture;
            sample.Free();
            if (IsValidDot(sceneDot))
                return sceneDot;
        }

        foreach (string candidate in new[]
                 {
                     "res://images/atlases/compressed_atlas.sprites/map_dot.tres",
                     "res://images/atlases/compressed.sprites/map/map_dot.tres"
                 })
        {
            if (ResourceLoader.Exists(candidate) && GD.Load<Texture2D>(candidate) is { } tex && IsValidDot(tex))
                return tex;
        }

        return null;
    }

    public override void _Ready()
    {
        Crossroads.Changed += OnChanged;
        CrossroadMultiplayerSync.DismissLocalConfirmPopupsRequested += OnDismissPopupRequested;
        _roadDot = LoadNativeMapDotTexture(_screen);
        string regionKey = CrossroadLockTheme.ResolveRegion(_run.Act, _run.CurrentActIndex);
        Color mapBgColor = _run.Act.MapBgColor;
        foreach (CrossroadRecord road in _plan.Roads)
        {
            if (!_points.TryGetValue(road.A, out var a) || !_points.TryGetValue(road.B, out var b)) continue;
            // Native map points can be re-anchored by the real map Control after
            // SetMap returns. Create the road here and follow the *live* point
            // transforms below, rather than freezing its icon over a room.
            // Keep ZIndex at 0 so the lock button strictly respects NMapScreen's
            // scene-tree layering behind NCapstoneContainer (Deck View / Pause /
            // Settings), NOverlayStack, and NTopBar. Road dots are moved to child
            // index 0 below so they still render beneath the lock button.
            var button = new NCrossroadButton
            {
                Name = $"Road_{road.Row}_{road.Left}_{road.Right}", Size = new Vector2(58, 58),
                FocusMode = Control.FocusModeEnum.All, MouseFilter = Control.MouseFilterEnum.Stop,
                IsOpenRoad = road.IsOpen, RegionKey = regionKey, MapBgColor = mapBgColor,
                Activate = () => Activate(road),
            };
            AddChild(button);
            _buttons.Add(button, road);
            button.FocusNeighborLeft = a.GetPath(); button.FocusNeighborRight = b.GetPath();
            var visuals = new RoadVisual(a, b, button, road.IsOpen);
            _roadVisuals.Add(visuals);
            UpdateRoadPlacement(visuals);
        }
        RefreshInteraction(refreshNavigation: true);
        _wasScreenOpen = _screen.IsOpen;
        HookSignals();
        SetProcess(_screen.IsOpen || _screen.Visible);
    }

    public override void _Process(double delta)
    {
        if (!GodotObject.IsInstanceValid(_screen) || (!_screen.IsOpen && !_screen.Visible))
        {
            if (_wasScreenOpen)
            {
                _wasScreenOpen = false;
                RefreshInteraction();
            }
            SetProcess(false);
            return;
        }

        if (!_screen.IsOpen)
        {
            if (_wasScreenOpen)
            {
                _wasScreenOpen = false;
                RefreshInteraction();
            }
            return;
        }

        if (!_wasScreenOpen)
        {
            _wasScreenOpen = true;
            _pollAccum = OpenPollIntervalSeconds;
        }

        _pollAccum += (float)delta;
        if (_pollAccum < OpenPollIntervalSeconds)
            return;
        _pollAccum = 0f;

        RefreshOpenStateNow();
    }

    private void RefreshOpenStateNow()
    {
        if (!GodotObject.IsInstanceValid(_screen) || !_screen.IsOpen)
            return;

        // NMapScreen sets native map point positions before the Control anchor
        // layout has necessarily settled. Reposition icons and dashed roads when
        // the endpoints move (including viewport resizes or map rebuilds).
        for (int i = 0; i < _roadVisuals.Count; i++)
            UpdateRoadPlacement(_roadVisuals[i]);
        RefreshInteraction();
    }

    private void HookSignals()
    {
        if (_signalsHooked || !GodotObject.IsInstanceValid(_screen))
            return;

        _signalsHooked = true;
        _screen.Opened += OnScreenOpened;
        _screen.Closed += OnScreenClosed;
        _screen.VisibilityChanged += OnScreenVisibilityChanged;
        _screen.ItemRectChanged += OnScreenItemRectChanged;
        _screenContext = ActiveScreenContext.Instance;
        if (_screenContext != null)
            _screenContext.Updated += OnScreenContextUpdated;
    }

    private void UnhookSignals()
    {
        if (!_signalsHooked)
            return;

        _signalsHooked = false;
        if (GodotObject.IsInstanceValid(_screen))
        {
            _screen.Opened -= OnScreenOpened;
            _screen.Closed -= OnScreenClosed;
            _screen.VisibilityChanged -= OnScreenVisibilityChanged;
            _screen.ItemRectChanged -= OnScreenItemRectChanged;
        }
        if (_screenContext != null)
        {
            _screenContext.Updated -= OnScreenContextUpdated;
            _screenContext = null;
        }
    }

    private void OnScreenOpened()
    {
        _wasScreenOpen = true;
        _pollAccum = 0f;
        SetProcess(true);
        RefreshOpenStateNow();
    }

    private void OnScreenClosed()
    {
        _wasScreenOpen = false;
        RefreshInteraction();
        SetProcess(_screen.Visible);
    }

    private void OnScreenVisibilityChanged()
    {
        bool active = GodotObject.IsInstanceValid(_screen) && (_screen.IsOpen || _screen.Visible);
        SetProcess(active);
        if (_screen.IsOpen)
        {
            _pollAccum = 0f;
            RefreshOpenStateNow();
        }
    }

    private void OnScreenItemRectChanged()
    {
        if (GodotObject.IsInstanceValid(_screen) && _screen.IsOpen)
            RefreshOpenStateNow();
    }

    private void OnScreenContextUpdated()
    {
        if (GodotObject.IsInstanceValid(_screen) && _screen.IsOpen)
        {
            _pollAccum = 0f;
            RefreshInteraction();
        }
    }

    private void UpdateRoadPlacement(RoadVisual visuals)
    {
        if (!GodotObject.IsInstanceValid(visuals.A) || !GodotObject.IsInstanceValid(visuals.B) ||
            visuals.A.IsQueuedForDeletion() || visuals.B.IsQueuedForDeletion()) return;
        Vector2 start = ToLocal(visuals.A.GetGlobalTransform() * (visuals.A.Size / 2));
        Vector2 end = ToLocal(visuals.B.GetGlobalTransform() * (visuals.B.Size / 2));
        if (start.IsEqualApprox(visuals.LastStart) && end.IsEqualApprox(visuals.LastEnd)) return;
        float length = start.DistanceTo(end);
        if (length < 1f) return;
        visuals.LastStart = start; visuals.LastEnd = end;
        Vector2 mid = (start + end) / 2;
        var hitSize = new Vector2(Math.Max(58f, length - 100f), 58f);
        visuals.Button.Position = mid - hitSize / 2;
        visuals.Button.Size = hitSize;
        visuals.Button.CenterIcon();
        visuals.Button.QueueRedraw();

        if (visuals.IsOpen) return;
        Vector2 direction = (end - start) / length;
        int count = (int)MathF.Ceiling(Math.Max(0, length - 76f) / 22f);
        for (int i = visuals.Dots.Count; i < count; i++)
        {
            var dot = new TextureRect
            {
                Texture = _roadDot,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = Vector2.One * 14, PivotOffset = Vector2.One * 7,
                Modulate = new Color(_run.Act.MapUntraveledColor, .7f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            AddChild(dot);
            MoveChild(dot, 0);
            visuals.Dots.Add(dot);
        }
        for (int i = 0; i < visuals.Dots.Count; i++)
        {
            float distance = 38f + i * 22f;
            var dot = visuals.Dots[i];
            dot.Visible = distance < length - 38f && MathF.Abs(distance - length / 2f) >= 29f;
            if (!dot.Visible) continue;
            dot.Position = start + direction * distance - Vector2.One * 7;
            dot.Rotation = direction.Angle() + Mathf.Pi / 2;
        }
    }

    private bool CanInteract(CrossroadRecord road) =>
        _screen.IsOpen && _screen.IsTravelEnabled && !_screen.IsTraveling &&
        !(NCapstoneContainer.Instance?.InUse ?? false) &&
        _run.CurrentMapCoord is { } current && road.Touches(current) &&
        !_run.VisitedMapCoords.Contains(road.Other(current)) && (!road.IsOpen || road.From == current) &&
        (road.IsOpen || (Crossroads.CanPurchase(_run) && Crossroads.CanEnqueueNow(_run, out _))) &&
        _screen.Drawings.GetLocalDrawingMode() == DrawingMode.None;

    private void RefreshInteraction(bool refreshNavigation = false)
    {
        foreach (var (button, road) in _buttons)
        {
            bool enabled = CanInteract(road);
            bool proposalActive = !road.IsOpen &&
                CrossroadMultiplayerSync.IsRoadActiveProposal(_run.CurrentActIndex, road.A, road.B);
            bool visualChanged = false;
            if (button.IsEnabled != enabled)
            {
                if (enabled) button.Enable(); else button.Disable();
                visualChanged = true;
                refreshNavigation = true;
            }
            if (button.IsProposalActive != proposalActive)
            {
                button.IsProposalActive = proposalActive;
                visualChanged = true;
            }
            if (visualChanged)
                button.RefreshVisualState();
            // Disabled locks must also let map scrolling/drawing pass through.
            Control.MouseFilterEnum desiredFilter = enabled
                ? Control.MouseFilterEnum.Stop
                : Control.MouseFilterEnum.Ignore;
            if (button.MouseFilter != desiredFilter)
                button.MouseFilter = desiredFilter;
        }
        if (!refreshNavigation) return;
        RestoreFocusLinks();
        if (_run.CurrentMapPoint is not { } curPoint)
            return;

        foreach (var (button, _) in _buttons)
        {
            if (!button.IsEnabled)
                continue;
            foreach (MapPoint child in curPoint.Children)
            {
                if (!_points.TryGetValue(child.coord, out var node)) continue;
                NodePath path = button.GetPath();
                _focusLinks[node] = (node.FocusNeighborBottom, path);
                node.FocusNeighborBottom = path;
            }
        }
    }

    private void RestoreFocusLinks()
    {
        foreach (var (node, paths) in _focusLinks)
            if (GodotObject.IsInstanceValid(node) && node.FocusNeighborBottom == paths.Road)
                node.FocusNeighborBottom = paths.Before;
        _focusLinks.Clear();
    }

    public override void _ExitTree()
    {
        UnhookSignals();
        Crossroads.Changed -= OnChanged;
        CrossroadMultiplayerSync.DismissLocalConfirmPopupsRequested -= OnDismissPopupRequested;
        RestoreFocusLinks();
        DismissActivePopupImmediate();
    }

    private void OnDismissPopupRequested()
    {
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion())
                DismissActivePopupImmediate();
        }).CallDeferred();
    }

    private void DismissActivePopupImmediate()
    {
        if (_popup == null)
            return;
        NGenericPopup popup = _popup;
        _popup = null;
        if (!GodotObject.IsInstanceValid(popup) || popup.IsQueuedForDeletion())
            return;
        if (NModalContainer.Instance is { } modal &&
            GodotObject.IsInstanceValid(modal) &&
            modal.OpenModal == popup)
        {
            modal.Clear();
        }
        else
        {
            popup.QueueFree();
        }
    }

    private void OnChanged(IRunState run)
    {
        if (!ReferenceEquals(run, _run) ||
            !GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() ||
            !GodotObject.IsInstanceValid(_screen) || _screen.IsQueuedForDeletion())
            return;
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() || !IsInsideTree() ||
                !GodotObject.IsInstanceValid(_screen) || _screen.IsQueuedForDeletion() || !_screen.IsInsideTree() ||
                _screen.IsTraveling || !ReferenceEquals(_run.Map, _map))
                return;
            _screen.SetMap(_map, _run.Rng.Seed, clearDrawings: false);
            if (!GodotObject.IsInstanceValid(_screen) || _screen.IsQueuedForDeletion())
                return;
            if (_run.CurrentMapCoord is { } coord &&
                _screen.GetNodeOrNull<Node>("TheMap/MapMarker") is { } marker &&
                GodotObject.IsInstanceValid(marker) && !marker.IsQueuedForDeletion() &&
                _map.GetPoint(coord) != null)
            {
                _screen.InitMarker(coord);
            }
        }).CallDeferred();
    }

    private async Task Activate(CrossroadRecord road)
    {
        if (_asking || !_screen.IsOpen || !_screen.IsTravelEnabled || _screen.IsTraveling ||
            (NCapstoneContainer.Instance?.InUse ?? false) ||
            _screen.Drawings.GetLocalDrawingMode() != DrawingMode.None)
        {
            return;
        }

        if (_run.CurrentMapCoord is not { } current || !road.Touches(current) ||
            _run.VisitedMapCoords.Contains(road.Other(current)))
        {
            return;
        }

        MapCoord target = road.Other(current);
        if (road.IsOpen)
        {
            if (road.From == current && _points.TryGetValue(target, out var destination))
                _screen.OnMapPointSelectedLocally(destination);
            return;
        }

        if (!Crossroads.CanPurchase(_run))
        {
            if (Crossroads.IsFakeMerchantFightStarted(_run))
                CrossroadMultiplayerSync.ShowRejectToast(CrossroadRejectReason.CombatStarted, _run, 0UL);
            return;
        }

        if (!Crossroads.CanEnqueueNow(_run, out CrossroadRejectReason preBlockReason))
        {
            CrossroadMultiplayerSync.ShowRejectToast(preBlockReason, _run, 0UL);
            return;
        }

        bool isMultiplayer = _run.Players.Count > 1;
        bool isShopVote = Crossroads.RequiresMultiplayerShopVote(_run);
        if (isShopVote)
        {
            if (CrossroadMultiplayerSync.HasActiveProposal)
            {
                NCrossroadProposalHud.PulseActiveCard();
                CrossroadMultiplayerSync.ShowRejectToast(CrossroadRejectReason.ProposalAlreadyActive, _run, 0UL);
                return;
            }
            if (CrossroadMultiplayerSync.IsLocalShopBusy())
            {
                CrossroadMultiplayerSync.ShowRejectToast(CrossroadRejectReason.LocalBusy, _run, LocalContext.NetId ?? 0UL);
                return;
            }
        }

        if (NModalContainer.Instance is not { OpenModal: null } modal)
            return;

        Player? payer = LocalContext.NetId is { } localId ? _run.GetPlayer(localId) : null;
        if (payer == null)
            return;

        int act = _run.CurrentActIndex;
        int price = CrossroadPlan.PriceForAct(act);
        List<Player> activePayers = isMultiplayer
            ? Crossroads.ResolveConnectedPayers(_run)
            : [.. _run.Players];
        int exemptedCount = isMultiplayer ? Math.Max(0, _run.Players.Count - activePayers.Count) : 0;
        List<Player> shortPlayers = activePayers.Where(p => p.Gold < price).ToList();
        bool canPay = activePayers.Count > 0 && shortPlayers.Count == 0;

        string headerKey = isShopVote ? "THINGS_CROSSROAD_SHOP_HEADER" : "THINGS_CROSSROAD_HEADER";
        string bodyKey = (isMultiplayer, isShopVote, canPay, exemptedCount > 0) switch
        {
            (false, _, true, _) => "THINGS_CROSSROAD_ASK",
            (false, _, false, _) => "THINGS_CROSSROAD_POOR",
            (true, true, true, false) => "THINGS_CROSSROAD_SHOP_ASK_MP",
            (true, true, true, true) => "THINGS_CROSSROAD_SHOP_ASK_MP_EXEMPT",
            (true, false, true, false) => "THINGS_CROSSROAD_ASK_MP",
            (true, false, true, true) => "THINGS_CROSSROAD_ASK_MP_EXEMPT",
            (true, _, false, false) => "THINGS_CROSSROAD_POOR_MP",
            (true, _, false, true) => "THINGS_CROSSROAD_POOR_MP_EXEMPT",
        };
        var body = Text(bodyKey);
        body.Add("Price", price);
        body.Add("Gold", payer.Gold);
        body.Add("Room", RoomName(_map.GetPoint(target)!.PointType));
        body.Add("GoldIcon", "[img=top]res://images/packed/sprite_fonts/gold_icon.png[/img]");
        if (exemptedCount > 0)
            body.Add("ExemptCount", exemptedCount);
        if (isMultiplayer && !canPay)
        {
            string sep = Text("THINGS_CROSSROAD_PLAYER_SEP").GetFormattedText();
            body.Add("ShortPlayers", string.Join(sep, shortPlayers.Select(p => FormatPlayerLabel(_run, p))));
        }

        string buttonKey = isShopVote
            ? "THINGS_CROSSROAD_SHOP_PROPOSE_BTN"
            : (isMultiplayer ? "THINGS_CROSSROAD_BUY_MP" : "THINGS_CROSSROAD_BUY");
        var buyButton = Text(buttonKey);
        buyButton.Add("Price", price);

        NGenericPopup? popup = NGenericPopup.Create();
        if (popup == null) return;
        _asking = true; _popup = popup;
        Task<bool>? answer = null;
        try
        {
            var closed = new TaskCompletionSource<bool>();
            popup.TreeExiting += () => closed.TrySetResult(false);
            modal.Add(popup);
            answer = popup.WaitForConfirmation(body, Text(headerKey),
                Text("THINGS_CROSSROAD_CANCEL"), buyButton);
            if (!canPay) popup.GetNode<NVerticalPopup>("VerticalPopup").YesButton.Disable();
            ulong fingerprint = _plan.Fingerprint;
            await Task.WhenAny(answer, closed.Task);
            if (!canPay || !answer.IsCompletedSuccessfully || !answer.Result || !GodotObject.IsInstanceValid(this) ||
                !GodotObject.IsInstanceValid(_screen) || _run.CurrentMapCoord != current || road.IsOpen)
            {
                return;
            }

            if (!Crossroads.CanPurchase(_run))
            {
                if (Crossroads.IsFakeMerchantFightStarted(_run))
                    CrossroadMultiplayerSync.ShowRejectToast(CrossroadRejectReason.CombatStarted, _run, 0UL);
                return;
            }

            if (!Crossroads.CanEnqueueNow(_run, out CrossroadRejectReason postBlockReason))
            {
                CrossroadMultiplayerSync.ShowRejectToast(postBlockReason, _run, 0UL);
                return;
            }

            if (Crossroads.RequiresMultiplayerShopVote(_run))
            {
                CrossroadMultiplayerSync.TryStartLocalProposal(act, fingerprint, current, target, price);
                NCrossroadProposalHud.NotifyActiveSessionWatch();
                return;
            }

            RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new ThingsUnlockCrossroadAction(payer, act, fingerprint,
                current, target, price));
        }
        finally
        {
            _asking = false;
            if (ReferenceEquals(_popup, popup))
            {
                if (answer == null || !answer.IsCompleted)
                    DismissActivePopupImmediate();
                else
                    _popup = null;
            }
        }
    }

    private static string FormatPlayerLabel(IRunState run, Player player) =>
        $"{Crossroads.ResolvePlayerDisplayName(run, player.NetId)} ({player.Gold})";

    private static LocString Text(string key) => new("settings_ui", key);
    private static string RoomName(MapPointType type) => Text("THINGS_CROSSROAD_ROOM_" + type.ToString().ToUpperInvariant()).GetFormattedText();
}
