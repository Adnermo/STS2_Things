using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Audio;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure-presentation Square Floor Ice-Cellar Pit shopping overlay controller for Act 3 Journey
/// Railway Line's exclusive merchant shop skin (购物面板：原版无描边地板方形冰窖洞 + 冰封商品 + 破冰特效).
/// Mounted inside <c>NMerchantInventory</c> strictly behind <c>%SlotsContainer</c> with
/// <c>MouseFilter = Ignore</c>:
/// <list type="bullet">
///   <item>Tints <c>Backstop</c> into a sub-zero carriage floor shadow and swaps <c>%SlotsContainer</c>
///     to the top-down lineless Mega Crit Square Floor Ice-Cellar Pit (<c>ice_cellar_rug.png</c>).</item>
///   <item>Wraps every stocked <see cref="NMerchantSlot"/> (cards, relics, potions, card removal) inside
///     carved glacier ice blocks via <see cref="NJourneyRailFrozenSlotVisual"/>.</item>
///   <item>Plays zero-GC lineless faceted ice-shard shatter explosions + <c>ice_cellar_ice_break</c> QOA SFX
///     when the player purchases a frozen item.</item>
///   <item>Zero modifications to pricing, stock, RNG, <c>NMerchantHand</c>, or <c>NMerchantDialogue</c>.</item>
/// </list>
/// </summary>
public partial class NJourneyRailIceCellarShopVisual : Control
{
    public const string NodeName = "JourneyRailIceCellarShopVisual";
    public const string AssetDir = NJourneyRailIceCellarRoomVisual.AssetDir;
    public const string ShopRugPath = AssetDir + "ice_cellar_rug.png";
    public const string RugShaderPath = "res://shaders/vfx/journey_rail_ice_cellar_rug.gdshader";

    private static readonly Color ColdBackstopColor = new(0.025f, 0.065f, 0.115f, 1.0f);

    private const int MistCount = 14;
    private const int InnerRimMistCount = 8;
    private const int FrostFlakeCount = 36;
    private const int MaxShards = 64;
    private const int MaxSparks = 48;
    private const int MaxBursts = 8;

    // Exact frost/ice/brass focal spots along the inner rim & right snowbank of ice_cellar_rug.png (1920x1080 screen coords)
    // Strictly outside the 14 slot hitboxes so sparkling glints enrich the ice-pit framing without obscuring any text!
    private static readonly Vector2[] PitRimSparkles =
    [
        new(272f, 206f),  // top-left frosted corner & ice cluster
        new(1352f, 286f), // floating ice cube between Card #4 and Card #5
        new(1692f, 386f), // frosty snow mound below oak beer barrel
        new(1668f, 646f), // ice bank beside foaming pewter mug & bottles
        new(1698f, 846f), // chunky crystal ice cubes beside iron ice-tongs
        new(294f, 898f),  // bottom-left snow drift by small amber bottle
        new(992f, 922f),  // warm brass pull-ring specular glint (warm amber!)
    ];

    private struct PitEdgeMist
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float Width;
        public float Height;
        public float Phase;
        public float Alpha;
    }

    private struct FrostFlake
    {
        public Vector2 BasePos;
        public float SpeedY;
        public float DriftAmp;
        public float Phase;
        public float Size;
        public float Alpha;
    }

    private struct IceShard
    {
        public bool Active;
        public Vector2 Pos;
        public Vector2 Vel;
        public float Rot;
        public float AngVel;
        public float Size;
        public float Aspect;
        public float Age;
        public float Lifetime;
        public int Shade; // 0: bright frost-white, 1: glacier cyan, 2: cool steel-slate
        public int Shape; // 0: faceted diamond, 1: sharp icicle splinter, 2: chunky crystal pentagon
    }

    private struct FrostSpark
    {
        public bool Active;
        public Vector2 Pos;
        public Vector2 Vel;
        public float Size;
        public float Age;
        public float Lifetime;
        public float Phase;
    }

    private struct FrostBurst
    {
        public bool Active;
        public Vector2 Pos;
        public float Age;
        public float Lifetime;
        public float MaxRadius;
    }

    private readonly PitEdgeMist[] _mist = new PitEdgeMist[MistCount];
    private readonly PitEdgeMist[] _innerRimMist = new PitEdgeMist[InnerRimMistCount];
    private readonly FrostFlake[] _flakes = new FrostFlake[FrostFlakeCount];
    private readonly IceShard[] _shards = new IceShard[MaxShards];
    private readonly FrostSpark[] _sparks = new FrostSpark[MaxSparks];
    private readonly FrostBurst[] _bursts = new FrostBurst[MaxBursts];
    private readonly Vector2[] _shardPolyScratch = new Vector2[4];
    private readonly Vector2[] _shardPoly5Scratch = new Vector2[5];
    private readonly Vector2[] _shardFacetScratch = new Vector2[3];
    private readonly Vector2[] _shardShadowScratch = new Vector2[3];

    private static GradientTexture2D? _sharedGlowTex;
    private static Shader? _sharedRugShader;

    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamGlintPos = new("glint_pos");
    private static readonly StringName ParamGlintWidth = new("glint_width");
    private static readonly StringName ParamFrostStrength = new("frost_strength");

    private NMerchantInventory? _inventoryRef;
    private ColorRect? _backstopRef;
    private TextureRect? _rugRectRef;
    private NJourneyRailIceCellarRoomVisual? _roomVisualRef;
    private MerchantEntry? _lastCardShatteredEntry;

    private Texture2D? _rugTex;
    private GradientTexture2D? _softGlowTex;
    private ShaderMaterial? _rugMat;
    private Node2D? _perimeterVfx;
    private Node2D? _shatterVfx;

    private float _time;
    private float _backdropVis;
    private float _probeVisOverride = -1f;
    private float _rugGlintPos = -1.2f;
    private float _rugGlintTimer = 1.6f;
    private float _redrawAccum;
    private bool _sfxEnabled = true;
    private bool _hasActiveShatter;
    private ulong _visualHash = 0x1CE05409UL;
    private ulong _shatterRng = 0x54A77E41CEUL;

    public bool HasAllAssetsLoaded =>
        _rugTex != null
        && _rugMat != null
        && NJourneyRailFrozenSlotVisual.HasAllBlockTexturesLoaded();

    public float BackdropVisibility => _backdropVis;
    public int ActiveShatterShardCount => CountActiveShards();

    public void BindInventoryNodes(
        ColorRect? backstop,
        TextureRect? slotsContainerRug,
        NJourneyRailIceCellarRoomVisual? roomVisual,
        ulong seedHash,
        bool enableSfx = true,
        NMerchantInventory? inventory = null)
    {
        _inventoryRef = inventory;
        _backstopRef = backstop;
        _rugRectRef = slotsContainerRug;
        _roomVisualRef = roomVisual;
        _visualHash = seedHash == 0 ? 0x1CE05409UL : seedHash;
        _shatterRng = _visualHash ^ 0x54A77E41CEUL;
        _sfxEnabled = enableSfx;

        if (_backstopRef != null && GodotObject.IsInstanceValid(_backstopRef))
            _backstopRef.Color = ColdBackstopColor;

        InitParticles();
        ApplyRugSkin();
        if (inventory != null)
            WrapInventorySlots(inventory);
    }

    public void WrapInventorySlots(NMerchantInventory? inventory)
    {
        if (inventory == null || !GodotObject.IsInstanceValid(inventory))
            return;

        _inventoryRef = inventory;
        int idx = 0;
        foreach (NMerchantSlot slot in inventory.GetAllSlots())
        {
            if (GodotObject.IsInstanceValid(slot))
                NJourneyRailFrozenSlotVisual.AttachToSlot(slot, idx, _visualHash);
            idx++;
        }
    }

    /// <summary>
    /// 2-beat card purchase choreography for the Railway Ice-Cellar shop:
    /// Beat 1 (~0.22s): ice veil shatters into faceted glacier shards while the freed card
    /// pops crisp &amp; bright right where it was frozen;
    /// Beat 2: launches vanilla <see cref="NCardFlyVfx"/> along its curved trail into the top-right
    /// <see cref="PileType.Deck"/> pile!
    /// </summary>
    public void HandleCardPurchasedWithIceBreak(NMerchantCard cardSlot, NCard cardNode, MerchantEntry? entry)
    {
        _lastCardShatteredEntry = entry;

        Vector2 canvasPos = GodotObject.IsInstanceValid(cardSlot)
            ? cardSlot.GetGlobalTransformWithCanvas().Origin
            : cardNode.GlobalPosition;
        Vector2 shatterPos = ToShatterLocalPos(canvasPos);

        if (GodotObject.IsInstanceValid(cardSlot)
            && cardSlot.GetNodeOrNull<NJourneyRailFrozenSlotVisual>(NJourneyRailFrozenSlotVisual.NodeName) is { } frozen)
        {
            frozen.RefreshStockState();
            if (cardSlot.Visible && entry is { IsStocked: true })
                frozen.TriggerRefreezeShimmer();
        }

        TriggerIceShatter(shatterPos, isLarge: true, playSfx: _sfxEnabled);
        LaunchBreakFreeThenDeckFly(cardNode);
    }

    private static void LaunchBreakFreeThenDeckFly(NCard cardNode)
    {
        if (!GodotObject.IsInstanceValid(cardNode) || !cardNode.IsInsideTree())
            return;

        Vector2 startScale = cardNode.Scale;
        Vector2 startPos = cardNode.GlobalPosition;
        cardNode.Modulate = new Color(1.28f, 1.42f, 1.58f, 1.0f);

        Tween tween = cardNode.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(cardNode, "modulate", Colors.White, 0.21f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(cardNode, "global_position", startPos + new Vector2(0f, -24f), 0.20f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);

        Tween scaleChain = cardNode.CreateTween();
        scaleChain.TweenProperty(cardNode, "scale", startScale * 1.15f, 0.11f)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
        scaleChain.TweenProperty(cardNode, "scale", startScale * 1.04f, 0.11f)
            .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Sine);

        scaleChain.Finished += () =>
        {
            if (!GodotObject.IsInstanceValid(cardNode))
                return;

            string trailPath = cardNode.Model?.Owner?.Character?.TrailPath ?? string.Empty;
            Node? trailContainer = NRun.Instance?.GlobalUi?.TopBar?.TrailContainer;
            if (cardNode.IsInsideTree() && trailContainer != null && GodotObject.IsInstanceValid(trailContainer))
            {
                NCardFlyVfx? flyVfx = NCardFlyVfx.Create(cardNode, PileType.Deck, isAddingToPile: true, trailPath);
                if (flyVfx != null)
                {
                    trailContainer.AddChildSafely(flyVfx);
                    return;
                }
            }

            // Safe cleanup fallback if scene exited or headless TestMode returned null
            cardNode.Model?.Pile?.InvokeCardAddFinished();
            cardNode.QueueFreeSafely();
        };
    }

    private Vector2 ToShatterLocalPos(Vector2 canvasPos)
    {
        if (_shatterVfx != null && GodotObject.IsInstanceValid(_shatterVfx))
            return _shatterVfx.GetGlobalTransformWithCanvas().AffineInverse() * canvasPos;
        return canvasPos;
    }

    public void OnSlotPurchased(NMerchantInventory inventory, PurchaseStatus status, MerchantEntry entry)
    {
        if (status != PurchaseStatus.Success)
            return;

        // Avoid double-shattering cards whose 2-beat ice-break + deck-fly already ran in OnSuccessfulPurchase
        if (_lastCardShatteredEntry != null && ReferenceEquals(_lastCardShatteredEntry, entry))
        {
            _lastCardShatteredEntry = null;
            return;
        }

        NMerchantSlot? slot = inventory.GetAllSlots().FirstOrDefault(s => s.Entry == entry);
        Vector2 shatterPos = new(960f, 540f);
        bool isLarge = true;

        if (slot != null && GodotObject.IsInstanceValid(slot))
        {
            isLarge = slot is NMerchantCard or NMerchantCardRemoval;
            shatterPos = ToShatterLocalPos(slot.GetGlobalTransformWithCanvas().Origin);

            if (slot.GetNodeOrNull<NJourneyRailFrozenSlotVisual>(NJourneyRailFrozenSlotVisual.NodeName) is { } frozen)
            {
                frozen.RefreshStockState();
                if (slot.Visible && entry.IsStocked && entry is not MerchantCardRemovalEntry { Used: true })
                    frozen.TriggerRefreezeShimmer();
            }
        }

        TriggerIceShatter(shatterPos, isLarge, playSfx: _sfxEnabled);
    }

    public void TriggerIceShatter(Vector2 localPos1080, bool isLarge, bool playSfx = true)
    {
        int count = isLarge ? 24 : 16;
        float spreadX = isLarge ? 95f : 48f;
        float spreadY = isLarge ? 125f : 48f;

        for (int n = 0; n < count; n++)
        {
            int slotIdx = FindFreeShardSlot();
            float angle = NextFloat(ref _shatterRng) * Mathf.Tau;
            float speed = Mathf.Lerp(isLarge ? 210f : 165f, isLarge ? 590f : 440f, NextFloat(ref _shatterRng));
            Vector2 startOff = new(
                (NextFloat(ref _shatterRng) * 2f - 1f) * spreadX,
                (NextFloat(ref _shatterRng) * 2f - 1f) * spreadY);

            _shards[slotIdx] = new IceShard
            {
                Active = true,
                Pos = localPos1080 + startOff,
                Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed - Mathf.Lerp(95f, 235f, NextFloat(ref _shatterRng))),
                Rot = NextFloat(ref _shatterRng) * Mathf.Tau,
                AngVel = Mathf.Lerp(-12f, 12f, NextFloat(ref _shatterRng)),
                Size = Mathf.Lerp(isLarge ? 10f : 8f, isLarge ? 29f : 21f, NextFloat(ref _shatterRng)),
                Aspect = Mathf.Lerp(0.36f, 0.88f, NextFloat(ref _shatterRng)),
                Age = 0f,
                Lifetime = Mathf.Lerp(0.48f, 0.82f, NextFloat(ref _shatterRng)),
                Shade = n % 3,
                Shape = (n + (isLarge ? 0 : 1)) % 3,
            };
        }

        // Fine crystalline frost-powder micro-sparks bursting outward in a shimmering mist halo
        int sparkCount = isLarge ? 28 : 18;
        for (int k = 0; k < sparkCount; k++)
        {
            int spIdx = FindFreeSparkSlot();
            float angle = NextFloat(ref _shatterRng) * Mathf.Tau;
            float speed = Mathf.Lerp(90f, isLarge ? 420f : 290f, NextFloat(ref _shatterRng));
            Vector2 off = new(
                (NextFloat(ref _shatterRng) * 2f - 1f) * spreadX * 0.85f,
                (NextFloat(ref _shatterRng) * 2f - 1f) * spreadY * 0.85f);
            _sparks[spIdx] = new FrostSpark
            {
                Active = true,
                Pos = localPos1080 + off,
                Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed - Mathf.Lerp(45f, 140f, NextFloat(ref _shatterRng))),
                Size = Mathf.Lerp(1.6f, 4.2f, NextFloat(ref _shatterRng)),
                Age = 0f,
                Lifetime = Mathf.Lerp(0.36f, 0.72f, NextFloat(ref _shatterRng)),
                Phase = NextFloat(ref _shatterRng) * Mathf.Tau,
            };
        }

        int bIdx = FindFreeBurstSlot();
        _bursts[bIdx] = new FrostBurst
        {
            Active = true,
            Pos = localPos1080,
            Age = 0f,
            Lifetime = 0.46f,
            MaxRadius = isLarge ? 208f : 132f,
        };

        _hasActiveShatter = true;
        _shatterVfx?.QueueRedraw();

        if (playSfx)
            ThingsSfx.PlayUi(ThingsSfx.IceCellarIceBreak, volumeDb: 2.8f);
    }

    public void ClearShatterParticles()
    {
        for (int i = 0; i < MaxShards; i++)
            _shards[i].Active = false;
        for (int i = 0; i < MaxSparks; i++)
            _sparks[i].Active = false;
        for (int i = 0; i < MaxBursts; i++)
            _bursts[i].Active = false;
        _hasActiveShatter = false;
        _shatterVfx?.QueueRedraw();
    }

    public void TriggerShatterForProbe(Vector2 pos1080, bool isLarge, float elapsedSec, ulong deterministicSeed = 0x54A77E41CEUL)
    {
        ClearShatterParticles();
        _shatterRng = deterministicSeed;
        TriggerIceShatter(pos1080, isLarge, playSfx: false);
        const float step = 1f / 60f;
        float remaining = Math.Max(0f, elapsedSec);
        while (remaining > 0.0001f)
        {
            float dt = Math.Min(step, remaining);
            AdvanceShatter(dt);
            remaining -= dt;
        }
        _shatterVfx?.QueueRedraw();
    }

    public override void _Ready()
    {
        Name = NodeName;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        OffsetLeft = 0f;
        OffsetTop = 0f;
        OffsetRight = 0f;
        OffsetBottom = 0f;
        Modulate = new Color(1f, 1f, 1f, 0f);
        Visible = false;

        LoadResources();
        InitParticles();
        BuildNodes();
        ApplyRugSkin();
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    public override void _Process(double delta)
    {
        Step((float)Math.Clamp(delta, 0.0, 0.05));
    }

    public void Step(float dt)
    {
        _time += dt;

        if (_probeVisOverride >= 0f)
        {
            _backdropVis = Mathf.Clamp(_probeVisOverride, 0f, 1f);
        }
        else if (_backstopRef != null && GodotObject.IsInstanceValid(_backstopRef))
        {
            _backdropVis = Mathf.Clamp(_backstopRef.Modulate.A / 0.8f, 0f, 1f);
        }
        else
        {
            _backdropVis = 0f;
        }

        if (_rugGlintPos > -1.0f && _rugGlintPos < 2.2f)
        {
            _rugGlintPos += dt * 0.90f;
        }
        else
        {
            _rugGlintTimer -= dt;
            if (_rugGlintTimer <= 0f)
            {
                _rugGlintPos = -0.30f;
                _rugGlintTimer = 5.4f;
            }
        }

        if (_hasActiveShatter && dt > 0f)
        {
            AdvanceShatter(dt);
            _shatterVfx?.QueueRedraw();
        }

        ApplyVisualState(forceRedraw: false, dt: dt);
    }

    public void OnInventoryOpened()
    {
        _rugGlintPos = -0.25f;
        _roomVisualRef?.SetInventoryOpenState(true);
        if (_inventoryRef != null)
            WrapInventorySlots(_inventoryRef);
        if (_sfxEnabled)
            ThingsSfx.PlayUi(ThingsSfx.IceCellarRugOpen, volumeDb: 2.2f);
    }

    public void OnInventoryClosed()
    {
        _roomVisualRef?.SetInventoryOpenState(false);
        if (_sfxEnabled)
            ThingsSfx.PlayUi(ThingsSfx.IceCellarRugClose, volumeDb: 1.8f);
    }

    public void SetStateForProbe(float timeSec, float backdropVis, float rugGlintPos = 0.55f)
    {
        _sfxEnabled = false;
        _time = Math.Max(0f, timeSec);
        _probeVisOverride = Mathf.Clamp(backdropVis, 0f, 1f);
        _backdropVis = _probeVisOverride;
        _rugGlintPos = rugGlintPos;
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    private static Texture2D? LoadValidTexture(string path)
    {
        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Ignore);

        return loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
    }

    private static Shader? LoadValidShader(ref Shader? slot, string path)
    {
        if (slot != null && GodotObject.IsInstanceValid(slot))
            return slot;

        slot = null;
        if (!ResourceLoader.Exists(path))
            return null;

        Shader? loaded = ResourceLoader.Load<Shader>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded == null || !GodotObject.IsInstanceValid(loaded))
            loaded = ResourceLoader.Load<Shader>(path, null, ResourceLoader.CacheMode.Ignore);

        slot = loaded != null && GodotObject.IsInstanceValid(loaded) ? loaded : null;
        return slot;
    }

    private void LoadResources()
    {
        _rugTex = LoadValidTexture(ShopRugPath);

        if (LoadValidShader(ref _sharedRugShader, RugShaderPath) is { } rugShader)
        {
            _rugMat = new ShaderMaterial { Shader = rugShader };
            _rugMat.SetShaderParameter(ParamGlintPos, -1.2f);
            _rugMat.SetShaderParameter(ParamGlintWidth, 0.11f);
            _rugMat.SetShaderParameter(ParamFrostStrength, 0.52f);
            _rugMat.SetShaderParameter(ParamTimeSec, 0f);
        }

        if (_sharedGlowTex == null || !GodotObject.IsInstanceValid(_sharedGlowTex))
        {
            var grad = new Gradient();
            grad.SetOffsets([0.0f, 0.28f, 0.58f, 0.84f, 1.0f]);
            grad.SetColors([
                new Color(1f, 1f, 1f, 1.0f),
                new Color(1f, 1f, 1f, 0.62f),
                new Color(1f, 1f, 1f, 0.24f),
                new Color(1f, 1f, 1f, 0.05f),
                new Color(1f, 1f, 1f, 0.0f),
            ]);
            _sharedGlowTex = new GradientTexture2D
            {
                Gradient = grad,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1.0f, 0.5f),
                Width = 128,
                Height = 128,
            };
        }
        _softGlowTex = _sharedGlowTex;
    }

    private void BuildNodes()
    {
        var centerAnchor = new Control
        {
            Name = "IcePitCenterAnchor",
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.5f,
            AnchorTop = 0.5f,
            AnchorRight = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
        };
        AddChild(centerAnchor);

        _perimeterVfx = new DrawProxyNode(DrawIcePitPerimeter)
        {
            Name = "IcePitPerimeterVfx",
            Position = new Vector2(-960f, -540f),
        };
        centerAnchor.AddChild(_perimeterVfx);

        // Foreground shatter burst layer: ZIndex=25 draws cleanly ON TOP of %SlotsContainer & frozen items
        // while staying strictly MouseFilter-free (Node2D) and synced with inventory visibility!
        _shatterVfx = new DrawProxyNode(DrawIceShatterVfx)
        {
            Name = "IceShatterForegroundVfx",
            Position = new Vector2(-960f, -540f),
            ZIndex = 25,
        };
        centerAnchor.AddChild(_shatterVfx);
    }

    private void ApplyRugSkin()
    {
        if (_rugRectRef == null || !GodotObject.IsInstanceValid(_rugRectRef))
            return;
        if (_rugTex != null)
            _rugRectRef.Texture = _rugTex;
        if (_rugMat != null)
            _rugRectRef.Material = _rugMat;
    }

    private void InitParticles()
    {
        ulong s = _visualHash;

        for (int i = 0; i < MistCount; i++)
        {
            int edge = i % 4;
            float bx;
            float by;
            switch (edge)
            {
                case 0:
                    bx = Mathf.Lerp(20f, 175f, NextFloat(ref s));
                    by = Mathf.Lerp(140f, 940f, NextFloat(ref s));
                    break;
                case 1:
                    bx = Mathf.Lerp(1785f, 1940f, NextFloat(ref s));
                    by = Mathf.Lerp(140f, 940f, NextFloat(ref s));
                    break;
                case 2:
                    bx = Mathf.Lerp(220f, 1740f, NextFloat(ref s));
                    by = Mathf.Lerp(28f, 108f, NextFloat(ref s));
                    break;
                default:
                    bx = Mathf.Lerp(220f, 1740f, NextFloat(ref s));
                    by = Mathf.Lerp(980f, 1068f, NextFloat(ref s));
                    break;
            }

            _mist[i] = new PitEdgeMist
            {
                BasePos = new Vector2(bx, by),
                SpeedX = Mathf.Lerp(8f, 18f, NextFloat(ref s)) * ((i % 2 == 0) ? 1f : -0.8f),
                Width = Mathf.Lerp(220f, 400f, NextFloat(ref s)),
                Height = Mathf.Lerp(48f, 92f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.055f, 0.115f, NextFloat(ref s)),
            };
        }

        // Whisper-delicate inner-rim sub-zero cryo-mist curls hugging the pit collar walls & ice banks
        // (strictly placed along the perimeter wood/snow margins so all 14 shop items & prices remain 100% crisp!)
        Vector2[] rimAnchors =
        [
            new(260f, 250f), new(260f, 760f), new(1690f, 340f), new(1685f, 770f),
            new(560f, 182f), new(1320f, 182f), new(640f, 906f), new(1360f, 906f),
        ];
        for (int i = 0; i < InnerRimMistCount; i++)
        {
            Vector2 anc = rimAnchors[i % rimAnchors.Length];
            _innerRimMist[i] = new PitEdgeMist
            {
                BasePos = anc,
                SpeedX = Mathf.Lerp(6f, 14f, NextFloat(ref s)) * ((i % 2 == 0) ? 1f : -1f),
                Width = Mathf.Lerp(175f, 290f, NextFloat(ref s)),
                Height = Mathf.Lerp(38f, 68f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Alpha = Mathf.Lerp(0.032f, 0.062f, NextFloat(ref s)),
            };
        }

        for (int i = 0; i < FrostFlakeCount; i++)
        {
            int zone = i % 3;
            float bx;
            float by;
            if (zone == 0)
            {
                bx = Mathf.Lerp(-80f, 155f, NextFloat(ref s));
                by = Mathf.Lerp(20f, 1050f, NextFloat(ref s));
            }
            else if (zone == 1)
            {
                bx = Mathf.Lerp(1795f, 2000f, NextFloat(ref s));
                by = Mathf.Lerp(20f, 1050f, NextFloat(ref s));
            }
            else
            {
                bx = Mathf.Lerp(120f, 1820f, NextFloat(ref s));
                by = (i % 2 == 0) ? Mathf.Lerp(8f, 92f, NextFloat(ref s)) : Mathf.Lerp(995f, 1072f, NextFloat(ref s));
            }

            _flakes[i] = new FrostFlake
            {
                BasePos = new Vector2(bx, by),
                SpeedY = Mathf.Lerp(12f, 28f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(8f, 18f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Size = Mathf.Lerp(1.6f, 3.4f, NextFloat(ref s)),
                Alpha = Mathf.Lerp(0.24f, 0.56f, NextFloat(ref s)),
            };
        }
    }

    private void AdvanceShatter(float dt)
    {
        bool any = false;
        for (int i = 0; i < MaxShards; i++)
        {
            if (!_shards[i].Active)
                continue;
            ref IceShard s = ref _shards[i];
            s.Age += dt;
            if (s.Age >= s.Lifetime)
            {
                s.Active = false;
                continue;
            }
            s.Vel.Y += 980f * dt;
            s.Vel *= MathF.Max(0.86f, 1f - 1.35f * dt);
            s.Pos += s.Vel * dt;
            s.Rot += s.AngVel * dt;
            any = true;
        }

        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active)
                continue;
            ref FrostSpark sp = ref _sparks[i];
            sp.Age += dt;
            if (sp.Age >= sp.Lifetime)
            {
                sp.Active = false;
                continue;
            }
            sp.Vel.Y += 420f * dt;
            sp.Vel *= MathF.Max(0.84f, 1f - 2.6f * dt);
            sp.Pos += sp.Vel * dt;
            any = true;
        }

        for (int i = 0; i < MaxBursts; i++)
        {
            if (!_bursts[i].Active)
                continue;
            ref FrostBurst b = ref _bursts[i];
            b.Age += dt;
            if (b.Age >= b.Lifetime)
            {
                b.Active = false;
                continue;
            }
            any = true;
        }

        _hasActiveShatter = any;
    }

    private void ApplyVisualState(bool forceRedraw, float dt)
    {
        bool vis = _backdropVis > 0.005f;
        Visible = vis;
        if (vis)
        {
            float eased = _backdropVis * _backdropVis * (3f - 2f * _backdropVis);
            Modulate = new Color(1f, 1f, 1f, eased);
        }

        if (_rugMat != null && vis)
        {
            _rugMat.SetShaderParameter(ParamTimeSec, _time);
            _rugMat.SetShaderParameter(ParamGlintPos, _rugGlintPos);
        }

        if (!vis)
            return;

        if (forceRedraw)
        {
            _redrawAccum = 0f;
            _perimeterVfx?.QueueRedraw();
            _shatterVfx?.QueueRedraw();
        }
        else if (dt > 0f)
        {
            _redrawAccum += dt;
            if (_redrawAccum >= 0.033f)
            {
                _redrawAccum = 0f;
                _perimeterVfx?.QueueRedraw();
                if (!_hasActiveShatter)
                    _shatterVfx?.QueueRedraw();
            }
        }
    }

    private void DrawIcePitPerimeter(Node2D canvas)
    {
        float breath = 0.82f + 0.18f * Mathf.Sin(_time * 1.15f);
        // Subtle theatrical warm-amber lantern glow spilling softly from the carriage overhead
        // onto the upper walnut floor-cellar collar, contrasting with deep sapphire-cyan cold mist below!
        float warmFlick = 0.90f + 0.10f * Mathf.Sin(_time * 3.8f + 0.6f);
        DrawSoftEllipse(canvas, new Vector2(540f, 82f), 540f, 165f, new Color(1.0f, 0.68f, 0.28f, 0.10f * warmFlick));
        DrawSoftEllipse(canvas, new Vector2(1460f, 88f), 520f, 165f, new Color(1.0f, 0.66f, 0.26f, 0.11f * warmFlick));

        DrawSoftEllipse(canvas, new Vector2(990f, 565f), 1040f, 595f, new Color(0.18f, 0.66f, 0.92f, 0.17f * breath));
        DrawSoftEllipse(canvas, new Vector2(150f, 550f), 260f, 440f, new Color(0.36f, 0.80f, 1.0f, 0.08f * breath));
        DrawSoftEllipse(canvas, new Vector2(1830f, 550f), 260f, 440f, new Color(0.36f, 0.80f, 1.0f, 0.08f * breath));

        for (int i = 0; i < MistCount; i++)
        {
            ref readonly PitEdgeMist m = ref _mist[i];
            float wx = m.BasePos.X + Mathf.Sin(_time * 0.42f + m.Phase) * 38f;
            float wy = m.BasePos.Y + Mathf.Cos(_time * 0.56f + m.Phase) * 8f;
            float a = m.Alpha * (0.72f + 0.28f * Mathf.Sin(_time * 0.95f + m.Phase));
            DrawSoftEllipse(canvas, new Vector2(wx, wy), m.Width * 0.5f, m.Height * 0.5f, new Color(0.68f, 0.90f, 1.0f, a));
        }

        for (int i = 0; i < FrostFlakeCount; i++)
        {
            ref readonly FrostFlake f = ref _flakes[i];
            float y = f.BasePos.Y + Mathf.PosMod(_time * f.SpeedY, 160f) - 80f;
            float x = f.BasePos.X + Mathf.Sin(_time * 0.95f + f.Phase) * f.DriftAmp;
            float twinkle = 0.45f + 0.55f * Mathf.Sin(_time * 3.1f + f.Phase * 2.0f);
            float a = f.Alpha * twinkle;
            if (a > 0.015f)
            {
                Color c = new(0.76f, 0.94f, 1.0f, a);
                canvas.DrawCircle(new Vector2(x, y), f.Size * 1.8f, new Color(c.R, c.G, c.B, c.A * 0.24f));
                canvas.DrawCircle(new Vector2(x, y), f.Size, c);
            }
        }
    }

    private void DrawIceShatterVfx(Node2D canvas)
    {
        // 0. Subtle living foreground cryo-vapor curls hugging the snow-crusted inner pit rim & ice corners
        //    + staggered 4-point glacier-ice crystal glints on perimeter ice cubes & brass pull-ring!
        for (int i = 0; i < InnerRimMistCount; i++)
        {
            ref readonly PitEdgeMist m = ref _innerRimMist[i];
            float wx = m.BasePos.X + Mathf.Sin(_time * 0.48f + m.Phase) * 26f;
            float wy = m.BasePos.Y + Mathf.Cos(_time * 0.62f + m.Phase) * 7f;
            float a = m.Alpha * (0.68f + 0.32f * Mathf.Sin(_time * 0.90f + m.Phase));
            DrawSoftEllipse(canvas, new Vector2(wx, wy), m.Width * 0.5f, m.Height * 0.5f, new Color(0.74f, 0.93f, 1.0f, a));
        }

        for (int i = 0; i < PitRimSparkles.Length; i++)
        {
            float cyc = Mathf.PosMod(_time * 0.44f + i * 0.19f, 1f);
            float spark = Mathf.Pow(MathF.Max(0f, Mathf.Sin(cyc * Mathf.Pi)), 6f);
            if (spark > 0.04f)
            {
                bool isBrassRing = i == PitRimSparkles.Length - 1;
                Color starCol = isBrassRing
                    ? new Color(1.0f, 0.88f, 0.56f, 0.78f * spark)
                    : new Color(0.88f, 0.97f, 1.0f, 0.82f * spark);
                DrawCrystalStar(canvas, PitRimSparkles[i], 6.5f + spark * 5.0f, starCol, isBrassRing);
            }
        }

        if (!_hasActiveShatter)
            return;

        // 1. Expanding cold frost vapor puff, double concentric shock ring & initial 6-ray crystal starburst
        for (int i = 0; i < MaxBursts; i++)
        {
            if (!_bursts[i].Active)
                continue;
            ref readonly FrostBurst b = ref _bursts[i];
            float u = Mathf.Clamp(b.Age / b.Lifetime, 0f, 1f);
            float easeOut = 1f - (1f - u) * (1f - u);
            float fade = (1f - u) * (1f - u);
            float rad = b.MaxRadius * (0.26f + 0.74f * easeOut);

            DrawSoftEllipse(canvas, b.Pos, rad * 1.18f, rad * 1.08f, new Color(0.76f, 0.94f, 1.0f, 0.34f * fade));
            canvas.DrawArc(b.Pos, rad * 0.86f, 0f, Mathf.Tau, 30, new Color(0.92f, 0.98f, 1.0f, 0.52f * fade), 3.2f, true);
            canvas.DrawArc(b.Pos, rad * 0.56f, 0f, Mathf.Tau, 24, new Color(0.62f, 0.88f, 1.0f, 0.36f * fade), 1.8f, true);

            // Crisp 6-ray glacial star-flash at exact shatter impact (first ~0.18s)
            if (u < 0.38f)
            {
                float flashEnv = 1f - u / 0.38f;
                float rayLen = b.MaxRadius * (0.32f + 0.42f * (1f - flashEnv));
                Color rayCol = new(0.95f, 0.99f, 1.0f, 0.72f * flashEnv * flashEnv);
                for (int r = 0; r < 6; r++)
                {
                    float ang = r * (Mathf.Pi / 3f) + 0.25f;
                    Vector2 dir = new(Mathf.Cos(ang), Mathf.Sin(ang));
                    canvas.DrawLine(b.Pos + dir * 10f, b.Pos + dir * rayLen, rayCol, 2.4f * flashEnv + 0.8f, true);
                }
            }
        }

        // 2. Sculpted 3-tone lineless Mega Crit glacier ice shards (3 distinct crystal silhouettes + specular rim!)
        for (int i = 0; i < MaxShards; i++)
        {
            if (!_shards[i].Active)
                continue;
            ref readonly IceShard s = ref _shards[i];
            float u = Mathf.Clamp(s.Age / s.Lifetime, 0f, 1f);
            float alpha = u < 0.65f ? 0.94f : Mathf.Lerp(0.94f, 0f, (u - 0.65f) / 0.35f);
            if (alpha <= 0.01f)
                continue;

            float c = Mathf.Cos(s.Rot);
            float sn = Mathf.Sin(s.Rot);
            float rx = s.Size;
            float ry = s.Size * s.Aspect;

            Color body = s.Shade switch
            {
                0 => new Color(0.86f, 0.96f, 1.0f, alpha),
                1 => new Color(0.62f, 0.85f, 0.96f, alpha),
                _ => new Color(0.42f, 0.68f, 0.84f, alpha),
            };
            Color hiFacet = new(0.97f, 1.0f, 1.0f, alpha * 0.82f);
            Color deepFacet = new(0.16f, 0.40f, 0.60f, alpha * 0.52f);
            Color rimEdge = new(0.96f, 0.99f, 1.0f, alpha * 0.70f);

            if (s.Shape == 2)
            {
                // Chunky faceted crystal pentagon block
                _shardPoly5Scratch[0] = s.Pos + RotateVec(new Vector2(-rx * 0.92f, -ry * 0.18f), c, sn);
                _shardPoly5Scratch[1] = s.Pos + RotateVec(new Vector2(-rx * 0.12f, -ry * 0.98f), c, sn);
                _shardPoly5Scratch[2] = s.Pos + RotateVec(new Vector2(rx * 0.88f, -ry * 0.36f), c, sn);
                _shardPoly5Scratch[3] = s.Pos + RotateVec(new Vector2(rx * 0.68f, ry * 0.72f), c, sn);
                _shardPoly5Scratch[4] = s.Pos + RotateVec(new Vector2(-rx * 0.42f, ry * 0.86f), c, sn);
                canvas.DrawColoredPolygon(_shardPoly5Scratch, body);

                _shardFacetScratch[0] = _shardPoly5Scratch[0];
                _shardFacetScratch[1] = _shardPoly5Scratch[1];
                _shardFacetScratch[2] = _shardPoly5Scratch[2];
                canvas.DrawColoredPolygon(_shardFacetScratch, hiFacet);

                _shardShadowScratch[0] = _shardPoly5Scratch[2];
                _shardShadowScratch[1] = _shardPoly5Scratch[3];
                _shardShadowScratch[2] = _shardPoly5Scratch[4];
                canvas.DrawColoredPolygon(_shardShadowScratch, deepFacet);
                canvas.DrawLine(_shardPoly5Scratch[0], _shardPoly5Scratch[1], rimEdge, 1.4f, true);
            }
            else if (s.Shape == 1)
            {
                // Razor-sharp elongated icicle splinter
                float sx = rx * 1.32f;
                float sy = ry * 0.56f;
                _shardPolyScratch[0] = s.Pos + RotateVec(new Vector2(-sx, 0f), c, sn);
                _shardPolyScratch[1] = s.Pos + RotateVec(new Vector2(-sx * 0.12f, -sy), c, sn);
                _shardPolyScratch[2] = s.Pos + RotateVec(new Vector2(sx, sy * 0.18f), c, sn);
                _shardPolyScratch[3] = s.Pos + RotateVec(new Vector2(-sx * 0.08f, sy * 0.88f), c, sn);
                canvas.DrawColoredPolygon(_shardPolyScratch, body);

                _shardFacetScratch[0] = _shardPolyScratch[0];
                _shardFacetScratch[1] = _shardPolyScratch[1];
                _shardFacetScratch[2] = _shardPolyScratch[2];
                canvas.DrawColoredPolygon(_shardFacetScratch, hiFacet);
                canvas.DrawLine(_shardPolyScratch[0], _shardPolyScratch[1], rimEdge, 1.3f, true);
            }
            else
            {
                // Classic asymmetric sculpted glacier diamond with 3-tone bevels
                _shardPolyScratch[0] = s.Pos + RotateVec(new Vector2(-rx, -ry * 0.25f), c, sn);
                _shardPolyScratch[1] = s.Pos + RotateVec(new Vector2(rx * 0.22f, -ry), c, sn);
                _shardPolyScratch[2] = s.Pos + RotateVec(new Vector2(rx, ry * 0.30f), c, sn);
                _shardPolyScratch[3] = s.Pos + RotateVec(new Vector2(-rx * 0.18f, ry), c, sn);
                canvas.DrawColoredPolygon(_shardPolyScratch, body);

                Vector2 midPt = s.Pos + RotateVec(new Vector2(rx * 0.08f, ry * 0.12f), c, sn);
                _shardFacetScratch[0] = _shardPolyScratch[0];
                _shardFacetScratch[1] = _shardPolyScratch[1];
                _shardFacetScratch[2] = midPt;
                canvas.DrawColoredPolygon(_shardFacetScratch, hiFacet);

                _shardShadowScratch[0] = _shardPolyScratch[2];
                _shardShadowScratch[1] = _shardPolyScratch[3];
                _shardShadowScratch[2] = midPt;
                canvas.DrawColoredPolygon(_shardShadowScratch, deepFacet);
                canvas.DrawLine(_shardPolyScratch[0], _shardPolyScratch[1], rimEdge, 1.4f, true);
            }
        }

        // 3. Sparkling diamond-dust frost powder micro-flakes trailing outward from shatter impact!
        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active)
                continue;
            ref readonly FrostSpark sp = ref _sparks[i];
            float u = Mathf.Clamp(sp.Age / sp.Lifetime, 0f, 1f);
            float twinkle = 0.55f + 0.45f * Mathf.Sin(sp.Age * 26f + sp.Phase);
            float a = (1f - u) * (1f - u) * twinkle * 0.92f;
            if (a <= 0.02f)
                continue;
            Color sc = new(0.90f, 0.98f, 1.0f, a);
            canvas.DrawCircle(sp.Pos, sp.Size * 1.9f, new Color(0.55f, 0.88f, 1.0f, a * 0.28f));
            canvas.DrawCircle(sp.Pos, sp.Size, sc);
        }
    }

    private void DrawCrystalStar(Node2D canvas, Vector2 center, float radius, Color col, bool warm)
    {
        Color glow = warm ? new Color(1.0f, 0.78f, 0.34f, col.A * 0.36f) : new Color(0.60f, 0.90f, 1.0f, col.A * 0.36f);
        DrawSoftEllipse(canvas, center, radius * 1.7f, radius * 1.7f, glow);
        canvas.DrawLine(center + new Vector2(-radius, 0f), center + new Vector2(radius, 0f), col, 1.7f, true);
        canvas.DrawLine(center + new Vector2(0f, -radius), center + new Vector2(0f, radius), col, 1.7f, true);
        float d = radius * 0.45f;
        Color diagCol = new(col.R, col.G, col.B, col.A * 0.62f);
        canvas.DrawLine(center + new Vector2(-d, -d), center + new Vector2(d, d), diagCol, 1.2f, true);
        canvas.DrawLine(center + new Vector2(-d, d), center + new Vector2(d, -d), diagCol, 1.2f, true);
    }

    private int FindFreeSparkSlot()
    {
        int oldest = 0;
        float maxAge = -1f;
        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active)
                return i;
            if (_sparks[i].Age > maxAge)
            {
                maxAge = _sparks[i].Age;
                oldest = i;
            }
        }
        return oldest;
    }

    private static Vector2 RotateVec(Vector2 v, float c, float s) =>
        new(v.X * c - v.Y * s, v.X * s + v.Y * c);

    private int FindFreeShardSlot()
    {
        int oldest = 0;
        float maxAge = -1f;
        for (int i = 0; i < MaxShards; i++)
        {
            if (!_shards[i].Active)
                return i;
            if (_shards[i].Age > maxAge)
            {
                maxAge = _shards[i].Age;
                oldest = i;
            }
        }
        return oldest;
    }

    private int FindFreeBurstSlot()
    {
        int oldest = 0;
        float maxAge = -1f;
        for (int i = 0; i < MaxBursts; i++)
        {
            if (!_bursts[i].Active)
                return i;
            if (_bursts[i].Age > maxAge)
            {
                maxAge = _bursts[i].Age;
                oldest = i;
            }
        }
        return oldest;
    }

    private int CountActiveShards()
    {
        int n = 0;
        for (int i = 0; i < MaxShards; i++)
        {
            if (_shards[i].Active)
                n++;
        }
        return n;
    }

    private void DrawSoftEllipse(Node2D canvas, Vector2 center, float rx, float ry, Color col)
    {
        if (_softGlowTex == null || col.A <= 0.001f)
            return;
        canvas.DrawTextureRect(_softGlowTex, new Rect2(center.X - rx, center.Y - ry, rx * 2f, ry * 2f), false, col);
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

    internal sealed partial class DrawProxyNode : Node2D
    {
        private readonly Action<Node2D>? _drawCallback;

        public DrawProxyNode()
        {
        }

        public DrawProxyNode(Action<Node2D> drawCallback)
        {
            _drawCallback = drawCallback;
        }

        public override void _Draw()
        {
            _drawCallback?.Invoke(this);
        }
    }
}
