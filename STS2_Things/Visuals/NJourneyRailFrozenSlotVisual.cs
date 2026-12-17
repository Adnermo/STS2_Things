using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace STS2_Things.Visuals;

public enum JourneyFrozenSlotKind
{
    Card = 0,
    Relic = 1,
    Potion = 2,
    CardRemoval = 3,
}

/// <summary>
/// Pure-presentation delicate translucent crystal-ice veil &amp; organic frost-cluster encasement
/// mounted directly inside any <see cref="NMerchantSlot"/> (card, relic, potion, or card removal)
/// in Act 3 Journey Railway's Theatrical Sapphire Ice-Cellar Pit shop:
/// <list type="bullet">
///   <item>3 distinct asymmetric translucent card frost veils (faceted crystal cluster, hanging icicles,
///     delicate frost ferns) keeping the top-left energy orb &amp; card text 100% clear.</item>
///   <item>2 distinct organic jewel-like hollow crystal shells for relics &amp; potions (zero boxy square tiles).</item>
///   <item>Tight sunken sapphire ice-seat shadow behind the item + pure <see cref="Node2D"/> foreground glaze
///     strictly behind <c>Cost</c> and <c>SaleVisual</c> (zero click stealing or focus interference).</item>
///   <item>Hover reveals delicate frost stress-cracks &amp; diagonal icy sheen; tracks vanilla failed-purchase
///     <c>WiggleAnimation</c> 1:1; hides cleanly on sold/used slots and shimmers on Courier restock.</item>
/// </list>
/// </summary>
public partial class NJourneyRailFrozenSlotVisual : Node2D
{
    public const string NodeName = "JourneyRailFrozenFront";
    public const string BackNodeName = "JourneyRailFrozenBack";

    public const string CardBackPath = NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_card_back.png";
    public const string ItemBackPath = NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_item_back.png";

    public static readonly string[] CardVeilPaths =
    [
        NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_card_01.png",
        NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_card_02.png",
        NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_card_03.png",
    ];

    public static readonly string[] ItemVeilPaths =
    [
        NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_item_01.png",
        NJourneyRailIceCellarRoomVisual.AssetDir + "ice_veil_item_02.png",
    ];

    public static readonly string[] AllVeilTexturePaths =
    [
        CardBackPath,
        ItemBackPath,
        CardVeilPaths[0],
        CardVeilPaths[1],
        CardVeilPaths[2],
        ItemVeilPaths[0],
        ItemVeilPaths[1],
    ];

    private static Texture2D? _cardBackTex;
    private static Texture2D? _itemBackTex;
    private static readonly Texture2D?[] _cardVeilTex = new Texture2D?[3];
    private static readonly Texture2D?[] _itemVeilTex = new Texture2D?[2];

    private NMerchantSlot? _slot;
    private CanvasItem? _visualRef;
    private Sprite2D? _backSprite;
    private Sprite2D? _frontSprite;

    private JourneyFrozenSlotKind _kind;
    private int _variantIdx;
    private Vector2 _baseOffset;
    private Vector2 _baseScale = Vector2.One;
    private float _baseRotation;
    private float _baseVisualX;
    private bool _hasBaseVisualX;
    private bool _flipH;
    private bool _hovered;
    private float _hoverWeight;
    private float _refreezeFlash;
    private float _time;
    private float _phase;
    private float _redrawAccum;
    private bool _probeMode;
    private bool _lastStocked = true;

    public static bool HasAllBlockTexturesLoaded()
    {
        EnsureTexturesLoaded();
        return HasValidCachedBlockTextures();
    }

    internal static bool HasValidCachedBlockTextures()
    {
        if (_cardBackTex == null || !GodotObject.IsInstanceValid(_cardBackTex) ||
            _itemBackTex == null || !GodotObject.IsInstanceValid(_itemBackTex))
        {
            return false;
        }
        for (int i = 0; i < _cardVeilTex.Length; i++)
        {
            if (_cardVeilTex[i] == null || !GodotObject.IsInstanceValid(_cardVeilTex[i]))
                return false;
        }
        for (int i = 0; i < _itemVeilTex.Length; i++)
        {
            if (_itemVeilTex[i] == null || !GodotObject.IsInstanceValid(_itemVeilTex[i]))
                return false;
        }
        return true;
    }

    public static NJourneyRailFrozenSlotVisual? AttachToSlot(NMerchantSlot slot, int slotIndex, ulong seedHash)
    {
        if (!GodotObject.IsInstanceValid(slot))
            return null;

        if (slot.GetNodeOrNull<NJourneyRailFrozenSlotVisual>(NodeName) is { } existing)
        {
            existing.RefreshStockState();
            return existing;
        }

        JourneyFrozenSlotKind kind = slot switch
        {
            NMerchantCard => JourneyFrozenSlotKind.Card,
            NMerchantRelic => JourneyFrozenSlotKind.Relic,
            NMerchantPotion => JourneyFrozenSlotKind.Potion,
            NMerchantCardRemoval => JourneyFrozenSlotKind.CardRemoval,
            _ => slot.CustomMinimumSize.Y > 250f ? JourneyFrozenSlotKind.Card : JourneyFrozenSlotKind.Relic,
        };

        CanvasItem? visualNode = kind switch
        {
            JourneyFrozenSlotKind.Card => slot.GetNodeOrNull<CanvasItem>("%CardHolder") ?? slot.GetNodeOrNull<CanvasItem>("CardHolder"),
            JourneyFrozenSlotKind.Relic => slot.GetNodeOrNull<CanvasItem>("%RelicHolder") ?? slot.GetNodeOrNull<CanvasItem>("RelicHolder"),
            JourneyFrozenSlotKind.Potion => slot.GetNodeOrNull<CanvasItem>("%PotionHolder") ?? slot.GetNodeOrNull<CanvasItem>("PotionHolder"),
            JourneyFrozenSlotKind.CardRemoval => slot.GetNodeOrNull<CanvasItem>("%Visual") ?? slot.GetNodeOrNull<CanvasItem>("Visual"),
            _ => null,
        };

        Vector2 offset;
        Vector2 scale;
        float maxRotDeg;
        switch (kind)
        {
            case JourneyFrozenSlotKind.Card:
                offset = new Vector2(0f, -2f);
                scale = new Vector2(1.00f, 1.00f);
                maxRotDeg = 0.75f;
                break;
            case JourneyFrozenSlotKind.Relic:
                offset = ComputeRelicOffset(slot);
                scale = new Vector2(0.94f, 0.94f);
                maxRotDeg = 4.2f;
                break;
            case JourneyFrozenSlotKind.Potion:
                offset = new Vector2(0f, -5f);
                scale = new Vector2(0.76f, 0.76f);
                maxRotDeg = 4.8f;
                break;
            default: // CardRemoval
                offset = new Vector2(1.5f, -2.0f);
                scale = new Vector2(0.84f, 0.76f);
                maxRotDeg = 0.8f;
                break;
        }

        ulong s = seedHash ^ (ulong)(slotIndex + 1) * 0x9E3779B97F4A7C15UL;
        float randA = NextFloat(ref s);
        float randB = NextFloat(ref s);
        bool useCardVeil = kind is JourneyFrozenSlotKind.Card or JourneyFrozenSlotKind.CardRemoval;
        int variantIdx = useCardVeil
            ? (slotIndex + (int)(seedHash % 3UL)) % 3
            : (slotIndex + (int)(seedHash & 1UL)) & 1;
        // Never horizontally flip card veils so the open top-left energy-orb corner stays strictly unobstructed!
        bool flipH = !useCardVeil && ((slotIndex >> 1) & 1) == 1;
        float rotRad = Mathf.DegToRad((randA * 2f - 1f) * maxRotDeg);

        var front = new NJourneyRailFrozenSlotVisual();
        front.Configure(slot, visualNode, kind, variantIdx, offset, scale, rotRad, flipH, randB * Mathf.Tau);

        EnsureTexturesLoaded();
        Texture2D? backTex = useCardVeil ? _cardBackTex : _itemBackTex;
        var back = new Sprite2D
        {
            Name = BackNodeName,
            Texture = backTex != null && GodotObject.IsInstanceValid(backTex) ? backTex : null,
            Centered = true,
            FlipH = flipH,
            Position = offset,
            Scale = scale,
            Rotation = rotRad,
        };
        front._backSprite = back;

        slot.AddChild(back);
        slot.MoveChild(back, 0);

        slot.AddChild(front);
        int targetFrontIdx = visualNode != null ? Math.Min(visualNode.GetIndex() + 1, slot.GetChildCount() - 1) : 1;
        slot.MoveChild(front, targetFrontIdx);

        slot.Connect(NMerchantSlot.SignalName.Hovered, Callable.From<NMerchantSlot>(front.OnSlotHovered));
        slot.Connect(NMerchantSlot.SignalName.Unhovered, Callable.From<NMerchantSlot>(front.OnSlotUnhovered));

        front.RefreshStockState();
        return front;
    }

    /// <summary>
    /// Attaches a standalone delicate crystal-ice veil sandwich around a mock shop slot visual in Vulkan probes.
    /// </summary>
    public static NJourneyRailFrozenSlotVisual AttachToMockContainer(
        Node parent,
        CanvasItem visualNode,
        JourneyFrozenSlotKind kind,
        int variantIndex,
        Vector2 offset,
        Vector2 scale,
        bool flipH,
        float rotDeg,
        float phase = 0f)
    {
        EnsureTexturesLoaded();
        bool useCardVeil = kind is JourneyFrozenSlotKind.Card or JourneyFrozenSlotKind.CardRemoval;
        int safeVariant = useCardVeil ? Math.Abs(variantIndex) % 3 : Math.Abs(variantIndex) % 2;
        bool safeFlip = !useCardVeil && flipH;
        float rotRad = Mathf.DegToRad(rotDeg);

        Texture2D? mockBackTex = useCardVeil ? _cardBackTex : _itemBackTex;
        var back = new Sprite2D
        {
            Name = BackNodeName,
            Texture = mockBackTex != null && GodotObject.IsInstanceValid(mockBackTex) ? mockBackTex : null,
            Centered = true,
            FlipH = safeFlip,
            Position = offset,
            Scale = scale,
            Rotation = rotRad,
        };
        parent.AddChild(back);
        parent.MoveChild(back, 0);

        var front = new NJourneyRailFrozenSlotVisual();
        front._backSprite = back;
        front._probeMode = true;
        front.Configure(null, visualNode, kind, safeVariant, offset, scale, rotRad, safeFlip, phase);
        parent.AddChild(front);
        int targetFrontIdx = Math.Min(visualNode.GetIndex() + 1, parent.GetChildCount() - 1);
        parent.MoveChild(front, targetFrontIdx);
        return front;
    }

    private void Configure(
        NMerchantSlot? slot,
        CanvasItem? visualRef,
        JourneyFrozenSlotKind kind,
        int variantIdx,
        Vector2 offset,
        Vector2 scale,
        float rotation,
        bool flipH,
        float phase)
    {
        Name = NodeName;
        _slot = slot;
        _visualRef = visualRef;
        _kind = kind;
        _variantIdx = variantIdx;
        _baseOffset = offset;
        _baseScale = scale;
        _baseRotation = rotation;
        _flipH = flipH;
        _phase = phase;
        Position = offset;
        Scale = scale;
        Rotation = rotation;

        if (visualRef is Node2D n2)
        {
            _baseVisualX = n2.Position.X;
            _hasBaseVisualX = true;
        }
        else if (visualRef is Control ctrl)
        {
            _baseVisualX = ctrl.Position.X;
            _hasBaseVisualX = true;
        }
    }

    public override void _Ready()
    {
        EnsureTexturesLoaded();
        bool useCardVeil = _kind is JourneyFrozenSlotKind.Card or JourneyFrozenSlotKind.CardRemoval;
        Texture2D? frontTex = useCardVeil
            ? _cardVeilTex[Math.Clamp(_variantIdx, 0, _cardVeilTex.Length - 1)]
            : _itemVeilTex[Math.Clamp(_variantIdx, 0, _itemVeilTex.Length - 1)];

        _frontSprite = new Sprite2D
        {
            Name = "IceFrontSprite",
            Texture = frontTex != null && GodotObject.IsInstanceValid(frontTex) ? frontTex : null,
            Centered = true,
            FlipH = _flipH,
        };
        AddChild(_frontSprite);
        _frontSprite.ShowBehindParent = true;
    }

    public override void _Process(double delta)
    {
        if (_probeMode)
            return;

        float dt = (float)Math.Clamp(delta, 0.0, 0.05);
        _time += dt;

        RefreshStockState();
        if (!Visible)
            return;

        float wiggleDx = 0f;
        if (_hasBaseVisualX && _visualRef != null && GodotObject.IsInstanceValid(_visualRef))
        {
            if (_visualRef is Node2D n2)
                wiggleDx = n2.Position.X - _baseVisualX;
            else if (_visualRef is Control ctrl)
                wiggleDx = ctrl.Position.X - _baseVisualX;
        }
        Vector2 syncedPos = new(_baseOffset.X + wiggleDx, _baseOffset.Y);
        Position = syncedPos;
        if (_backSprite != null && GodotObject.IsInstanceValid(_backSprite))
            _backSprite.Position = syncedPos;

        float targetHover = _hovered ? 1f : 0f;
        float prevHover = _hoverWeight;
        _hoverWeight = Mathf.MoveToward(_hoverWeight, targetHover, dt * 6.5f);

        float prevFlash = _refreezeFlash;
        if (_refreezeFlash > 0f)
            _refreezeFlash = Mathf.MoveToward(_refreezeFlash, 0f, dt * 3.8f);

        // Redraw briskly on hover/refreeze (~40fps) and gently (~15fps) for staggered idle crystal star glints
        _redrawAccum += dt;
        bool activeAnim = _hoverWeight > 0.005f || prevHover > 0.005f || _refreezeFlash > 0.005f || prevFlash > 0.005f;
        float interval = activeAnim ? 0.025f : 0.066f;
        if (_redrawAccum >= interval || MathF.Abs(_hoverWeight - prevHover) > 0.02f)
        {
            _redrawAccum = 0f;
            QueueRedraw();
        }
    }

    public void RefreshStockState()
    {
        if (_probeMode || _slot == null || !GodotObject.IsInstanceValid(_slot))
            return;

        bool stocked = IsSlotFrozenStocked(_slot);
        if (stocked && !_lastStocked)
        {
            _refreezeFlash = 1.0f;
            QueueRedraw();
        }
        _lastStocked = stocked;
        SetIceVisible(stocked);
    }

    public void TriggerRefreezeShimmer()
    {
        _refreezeFlash = 1.0f;
        QueueRedraw();
    }

    public void SetIceVisible(bool visible)
    {
        Visible = visible;
        if (_backSprite != null && GodotObject.IsInstanceValid(_backSprite))
            _backSprite.Visible = visible;
    }

    public void SetStateForProbe(float timeSec, float hoverWeight, float refreezeFlash = 0f, bool visible = true)
    {
        _probeMode = true;
        _time = Math.Max(0f, timeSec);
        _hoverWeight = Mathf.Clamp(hoverWeight, 0f, 1f);
        _refreezeFlash = Mathf.Clamp(refreezeFlash, 0f, 1f);
        SetIceVisible(visible);
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool useCardVeil = _kind is JourneyFrozenSlotKind.Card or JourneyFrozenSlotKind.CardRemoval;
        float hw = useCardVeil ? 156f : 88f;
        float hh = useCardVeil ? 214f : 88f;

        // 0. Subtle staggered living idle 4-point crystal star glint on ONE icy corner cluster (strictly clear of energy orb!)
        float idleCyc = Mathf.PosMod(_time * 0.24f + _phase / Mathf.Tau, 1f);
        float idleSpark = idleCyc < 0.28f ? Mathf.Pow(Mathf.Sin((idleCyc / 0.28f) * Mathf.Pi), 3f) : 0f;
        float sparkBoost = Math.Max(idleSpark * 0.72f, _hoverWeight * 0.90f);
        if (sparkBoost > 0.04f)
        {
            Vector2 starPos = useCardVeil
                ? (_variantIdx == 0 ? new Vector2(-hw + 32f, hh - 34f)
                    : _variantIdx == 1 ? new Vector2(hw - 26f, -hh + 28f)
                    : new Vector2(hw - 24f, hh - 30f))
                : new Vector2(hw * 0.58f, -hh * 0.56f);
            DrawSlotCrystalStar(starPos, (useCardVeil ? 10.5f : 7.8f) + sparkBoost * 5.0f, sparkBoost);
        }

        if (_hoverWeight <= 0.005f && _refreezeFlash <= 0.005f)
            return;

        // 1. Silky dual-band crystalline diagonal sheen + soft icy rim aura on hover / Courier re-freeze
        float glow = Math.Max(_hoverWeight * 0.85f, _refreezeFlash);
        if (glow > 0.01f)
        {
            float sweep = Mathf.PosMod(_time * 0.58f + _phase * 0.16f, 1.55f) - 0.28f;
            float gx = Mathf.Lerp(-hw * 0.78f, hw * 0.78f, Mathf.Clamp(sweep, 0f, 1f));
            Vector2 sA = new(Mathf.Clamp(gx - 38f, -hw + 18f, hw - 18f), hh * 0.56f);
            Vector2 sB = new(Mathf.Clamp(gx + 46f, -hw + 18f, hw - 18f), -hh * 0.56f);
            DrawLine(sA, sB, new Color(0.84f, 0.96f, 1.0f, 0.12f * glow), 16.0f, true);
            DrawLine(sA + new Vector2(14f, 0f), sB + new Vector2(14f, 0f), new Color(0.96f, 1.0f, 1.0f, 0.22f * glow), 4.5f, true);

            if (useCardVeil && _hoverWeight > 0.04f)
            {
                DrawRect(new Rect2(-hw + 2f, -hh + 2f, (hw - 2f) * 2f, (hh - 2f) * 2f),
                    new Color(0.64f, 0.90f, 1.0f, 0.28f * _hoverWeight), false, 3.0f);
            }
        }

        // 2. Crisp branching crystalline stress fractures radiating organically from icy corners on hover
        if (_hoverWeight > 0.02f)
        {
            float pulse = 0.84f + 0.16f * Mathf.Sin(_time * 7.5f + _phase);
            Color crackCore = new(0.95f, 0.99f, 1.0f, 0.88f * _hoverWeight * pulse);
            Color crackShadow = new(0.18f, 0.54f, 0.78f, 0.50f * _hoverWeight);
            float reach = 0.35f + 0.65f * _hoverWeight;

            // Top-right crystal corner fracture network (stays strictly clear of top-left energy orb!)
            Vector2 p0 = new(hw - 5f, -hh + 20f);
            Vector2 p1 = p0.Lerp(new Vector2(hw - 38f, -hh + 48f), reach);
            Vector2 p2 = p1.Lerp(new Vector2(hw - 18f, -hh + 88f), reach);
            Vector2 p3 = p1.Lerp(new Vector2(hw - 72f, -hh + 58f), reach);
            Vector2 p4 = p2.Lerp(new Vector2(hw - 42f, -hh + 114f), reach);
            DrawCrackSegment(p0, p1, crackShadow, crackCore, 2.8f);
            DrawCrackSegment(p1, p2, crackShadow, crackCore, 2.0f);
            DrawCrackSegment(p1, p3, crackShadow, crackCore, 1.6f);
            DrawCrackSegment(p2, p4, crackShadow, crackCore, 1.2f);
            DrawCircle(p1, 2.6f * _hoverWeight, crackCore);

            // Bottom-left crystal cluster fracture network
            Vector2 q0 = new(-hw + 7f, hh - 24f);
            Vector2 q1 = q0.Lerp(new Vector2(-hw + 40f, hh - 54f), reach);
            Vector2 q2 = q1.Lerp(new Vector2(-hw + 22f, hh - 94f), reach);
            Vector2 q3 = q1.Lerp(new Vector2(-hw + 76f, hh - 38f), reach);
            Vector2 q4 = q3.Lerp(new Vector2(-hw + 104f, hh - 54f), reach);
            DrawCrackSegment(q0, q1, crackShadow, crackCore, 2.7f);
            DrawCrackSegment(q1, q2, crackShadow, crackCore, 1.9f);
            DrawCrackSegment(q1, q3, crackShadow, crackCore, 1.6f);
            DrawCrackSegment(q3, q4, crackShadow, crackCore, 1.2f);
            DrawCircle(q1, 2.4f * _hoverWeight, crackCore);
        }

        // 3. Brief pale glacier flash on Courier restock re-freeze
        if (_refreezeFlash > 0.02f)
        {
            Color flashCol = new(0.80f, 0.96f, 1.0f, 0.30f * _refreezeFlash * _refreezeFlash);
            DrawRect(new Rect2(-hw * 0.92f, -hh * 0.92f, hw * 1.84f, hh * 1.84f), flashCol, true);
        }
    }

    private void DrawSlotCrystalStar(Vector2 center, float radius, float alpha)
    {
        Color core = new(0.96f, 1.0f, 1.0f, 0.86f * alpha);
        Color halo = new(0.62f, 0.92f, 1.0f, 0.34f * alpha);
        DrawCircle(center, radius * 0.55f, halo);
        DrawLine(center + new Vector2(-radius, 0f), center + new Vector2(radius, 0f), core, 1.8f, true);
        DrawLine(center + new Vector2(0f, -radius), center + new Vector2(0f, radius), core, 1.8f, true);
        float d = radius * 0.44f;
        DrawLine(center + new Vector2(-d, -d), center + new Vector2(d, d), new Color(core.R, core.G, core.B, core.A * 0.65f), 1.2f, true);
        DrawLine(center + new Vector2(-d, d), center + new Vector2(d, -d), new Color(core.R, core.G, core.B, core.A * 0.65f), 1.2f, true);
    }

    private void DrawCrackSegment(Vector2 a, Vector2 b, Color shadow, Color core, float width)
    {
        DrawLine(a + new Vector2(1.4f, 1.6f), b + new Vector2(1.4f, 1.6f), shadow, width + 1.2f, true);
        DrawLine(a, b, core, width, true);
    }

    private void OnSlotHovered(NMerchantSlot _)
    {
        _hovered = true;
        QueueRedraw();
    }

    private void OnSlotUnhovered(NMerchantSlot _)
    {
        _hovered = false;
        QueueRedraw();
    }

    private static bool IsSlotFrozenStocked(NMerchantSlot slot)
    {
        MerchantEntry? entry = slot.Entry;
        if (entry == null || !entry.IsStocked)
            return false;
        if (entry is MerchantCardRemovalEntry removal && removal.Used)
            return false;
        return true;
    }

    private static Vector2 ComputeRelicOffset(NMerchantSlot slot)
    {
        if (slot.Hitbox != null && GodotObject.IsInstanceValid(slot.Hitbox) && slot.Hitbox.Size.X > 10f)
        {
            Vector2 center = slot.Hitbox.Position + slot.Hitbox.Size * slot.Hitbox.Scale * 0.5f;
            return new Vector2(
                Mathf.Clamp(center.X, -32f, 32f),
                Mathf.Clamp(center.Y - 6f, -44f, 16f));
        }
        return new Vector2(0f, -14f);
    }

    private static Texture2D? LoadValidTexture(ref Texture2D? slot, string path)
    {
        if (slot != null && GodotObject.IsInstanceValid(slot))
            return slot;

        slot = null;
        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Ignore);

        slot = loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
        return slot;
    }

    private static void EnsureTexturesLoaded()
    {
        LoadValidTexture(ref _cardBackTex, CardBackPath);
        LoadValidTexture(ref _itemBackTex, ItemBackPath);

        for (int i = 0; i < CardVeilPaths.Length; i++)
            LoadValidTexture(ref _cardVeilTex[i], CardVeilPaths[i]);

        for (int i = 0; i < ItemVeilPaths.Length; i++)
            LoadValidTexture(ref _itemVeilTex[i], ItemVeilPaths[i]);
    }

    private static float NextFloat(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 40) / 16777216.0f;
    }
}
