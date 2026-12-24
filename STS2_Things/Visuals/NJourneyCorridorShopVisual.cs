using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using STS2_Things.Audio;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure-presentation Sky-Bridge Curio Velvet Tapestry shopping overlay &amp; gilded astrolabe purchase-burst
/// controller for Act 3 Journey Corridor Line's exclusive merchant shop skin
/// (购物面板：《云端古玩绒毯陈列台》 + 星盘金环与金箔星尘轻演出).
/// Mounted inside <c>NMerchantInventory</c> strictly behind <c>%SlotsContainer</c> with
/// <c>MouseFilter = Ignore</c>:
/// <list type="bullet">
///   <item>Tints <c>Backstop</c> into a mood-harmonized twilight sky-bridge shadow and swaps <c>%SlotsContainer</c>
///     to the native 16:9 zero-warp <c>corridor_shop_rug.png</c> + antique-gold filigree shimmer shader.</item>
///   <item>Renders serene warm top-right corner lantern glow &amp; drifting golden sky-bridge motes strictly
///     along the outer perimeter so all 14 shop goods remain 100% crisp &amp; uncluttered.</item>
///   <item>Plays zero-GC expanding antique-gold astrolabe rings + starlight dust bursts + <c>corridor_shop_purchase</c>
///     QOA brass chime SFX on purchase while keeping vanilla <c>NCardFlyVfx</c>, pricing, stock, RNG,
///     <c>NMerchantHand</c>, and <c>NMerchantDialogue</c> 100% untouched.</item>
/// </list>
/// </summary>
public partial class NJourneyCorridorShopVisual : Control
{
    public const string NodeName = "JourneyCorridorShopVisual";
    public const string AssetDir = NJourneyCorridorShopRoomVisual.AssetDir;
    public const string ShopRugPath = AssetDir + "corridor_shop_rug.png";
    public const string RugShaderPath = "res://shaders/vfx/journey_corridor_shop_rug.gdshader";

    // Exact screen coords of the top-right painted brass hand-lantern & 4 brass corner plates on 1920x1080
    // (mapped from SlotsContainer at (118, 80) size (1747, 978))
    private static readonly Vector2 TrayLanternPos = new(1646.9f, 258.8f);
    private static readonly Vector2[] BrassCornerGlints =
    [
        new(278f, 218f),  // top-left antique brass armillary sphere
        new(1647f, 259f), // top-right glowing brass corridor lantern
        new(274f, 898f),  // bottom-left brass magnifying glass & crimson sealing wax
        new(1690f, 868f), // bottom-right brass pocket sundial & spectacles
    ];

    private const int PerimeterMoteCount = 26;
    private const int MaxSparks = 56;
    private const int MaxRings = 8;

    private struct PerimeterMote
    {
        public Vector2 BasePos;
        public float SpeedX;
        public float DriftAmp;
        public float Phase;
        public float Size;
        public float Alpha;
    }

    private struct GoldSpark
    {
        public bool Active;
        public Vector2 Pos;
        public Vector2 Vel;
        public float Rot;
        public float AngVel;
        public float Size;
        public float Age;
        public float Lifetime;
        public int Shade; // 0: bright starlight cream, 1: antique brass gold, 2: twilight rose-gold
    }

    private struct AstrolabeRingBurst
    {
        public bool Active;
        public Vector2 Pos;
        public float Age;
        public float Lifetime;
        public float MaxRadius;
        public float BaseAngle;
    }

    private readonly PerimeterMote[] _motes = new PerimeterMote[PerimeterMoteCount];
    private readonly GoldSpark[] _sparks = new GoldSpark[MaxSparks];
    private readonly AstrolabeRingBurst[] _rings = new AstrolabeRingBurst[MaxRings];
    private readonly Vector2[] _diamondScratch = new Vector2[4];

    private static GradientTexture2D? _sharedGlowTex;
    private static Shader? _sharedRugShader;

    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamGlintPos = new("glint_pos");
    private static readonly StringName ParamGlintWidth = new("glint_width");
    private static readonly StringName ParamGoldStrength = new("gold_strength");
    private static readonly StringName ParamMoodWeights = new("mood_weights");

    private ColorRect? _backstopRef;
    private TextureRect? _rugRectRef;
    private NJourneyCorridorShopRoomVisual? _roomVisualRef;

    private Texture2D? _rugTex;
    private GradientTexture2D? _softGlowTex;
    private ShaderMaterial? _rugMat;
    private Node2D? _perimeterVfx;
    private Node2D? _burstVfx;

    private float _time;
    private float _backdropVis;
    private float _probeVisOverride = -1f;
    private float _rugGlintPos = -1.2f;
    private float _rugGlintTimer = 1.8f;
    private float _redrawAccum;
    private bool _sfxEnabled = true;
    private bool _hasActiveBurst;
    private ulong _visualHash = 0xC0445409UL;
    private ulong _burstRng = 0xA57401ABUL;
    private JourneySkyMood _mood = JourneySkyMood.Dusk;

    public bool HasAllAssetsLoaded => _rugTex != null && _rugMat != null;
    public float BackdropVisibility => _backdropVis;
    public int ActiveSparkCount => CountActiveSparks();

    private static Color BackstopColorForMood(JourneySkyMood mood) => mood switch
    {
        JourneySkyMood.Daylight => new Color(0.055f, 0.068f, 0.112f, 1.0f),
        JourneySkyMood.StarryNight => new Color(0.028f, 0.036f, 0.078f, 1.0f),
        _ => new Color(0.048f, 0.042f, 0.088f, 1.0f),
    };

    public void BindInventoryNodes(
        ColorRect? backstop,
        TextureRect? slotsContainerRug,
        NJourneyCorridorShopRoomVisual? roomVisual,
        ulong seedHash,
        JourneySkyMood mood = JourneySkyMood.Dusk,
        bool enableSfx = true)
    {
        _backstopRef = backstop;
        _rugRectRef = slotsContainerRug;
        _roomVisualRef = roomVisual;
        _visualHash = seedHash == 0 ? 0xC0445409UL : seedHash;
        _burstRng = _visualHash ^ 0xA57401ABUL;
        _mood = mood;
        _sfxEnabled = enableSfx;

        if (_backstopRef != null && GodotObject.IsInstanceValid(_backstopRef))
            _backstopRef.Color = BackstopColorForMood(_mood);

        InitParticles();
        ApplyRugSkin();
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    public void SetMood(JourneySkyMood mood)
    {
        _mood = mood;
        if (_backstopRef != null && GodotObject.IsInstanceValid(_backstopRef))
            _backstopRef.Color = BackstopColorForMood(_mood);
        ApplyVisualState(forceRedraw: true, dt: 0f);
    }

    public void OnInventoryOpened()
    {
        _rugGlintPos = -0.25f;
        _roomVisualRef?.SetInventoryOpenState(true);
        if (_sfxEnabled)
            ThingsSfx.PlayUi(ThingsSfx.CorridorShopRugOpen, volumeDb: 2.0f);
    }

    public void OnInventoryClosed()
    {
        _roomVisualRef?.SetInventoryOpenState(false);
        if (_sfxEnabled)
            ThingsSfx.PlayUi(ThingsSfx.CorridorShopRugClose, volumeDb: 1.6f);
    }

    public void OnSlotPurchased(NMerchantInventory inventory, PurchaseStatus status, MerchantEntry entry)
    {
        if (status != PurchaseStatus.Success)
            return;

        NMerchantSlot? slot = inventory.GetAllSlots().FirstOrDefault(s => s.Entry == entry);
        Vector2 burstPos = new(960f, 540f);
        bool isLarge = true;

        if (slot != null && GodotObject.IsInstanceValid(slot))
        {
            isLarge = slot is NMerchantCard or NMerchantCardRemoval;
            burstPos = ToBurstLocalPos(slot.GetGlobalTransformWithCanvas().Origin);
        }

        TriggerGildedBurst(burstPos, isLarge, playSfx: _sfxEnabled);
    }

    public void TriggerGildedBurst(Vector2 localPos1080, bool isLarge, bool playSfx = true)
    {
        int count = isLarge ? 26 : 16;
        float spreadX = isLarge ? 86f : 42f;
        float spreadY = isLarge ? 112f : 42f;

        for (int i = 0; i < count; i++)
        {
            int idx = FindFreeSparkSlot();
            float angle = NextFloat(ref _burstRng) * Mathf.Tau;
            float speed = Mathf.Lerp(isLarge ? 110f : 85f, isLarge ? 380f : 270f, NextFloat(ref _burstRng));
            Vector2 off = new(
                (NextFloat(ref _burstRng) * 2f - 1f) * spreadX,
                (NextFloat(ref _burstRng) * 2f - 1f) * spreadY);

            _sparks[idx] = new GoldSpark
            {
                Active = true,
                Pos = localPos1080 + off,
                Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed - Mathf.Lerp(55f, 150f, NextFloat(ref _burstRng))),
                Rot = NextFloat(ref _burstRng) * Mathf.Tau,
                AngVel = Mathf.Lerp(-7f, 7f, NextFloat(ref _burstRng)),
                Size = Mathf.Lerp(isLarge ? 5.0f : 4.0f, isLarge ? 12.5f : 9.2f, NextFloat(ref _burstRng)),
                Age = 0f,
                Lifetime = Mathf.Lerp(0.42f, 0.78f, NextFloat(ref _burstRng)),
                Shade = i % 3,
            };
        }

        int rIdx = FindFreeRingSlot();
        _rings[rIdx] = new AstrolabeRingBurst
        {
            Active = true,
            Pos = localPos1080,
            Age = 0f,
            Lifetime = 0.56f,
            MaxRadius = isLarge ? 182f : 114f,
            BaseAngle = NextFloat(ref _burstRng) * Mathf.Tau,
        };

        _hasActiveBurst = true;
        _burstVfx?.QueueRedraw();

        if (playSfx)
            ThingsSfx.PlayUi(ThingsSfx.CorridorShopPurchase, volumeDb: 2.2f);
    }

    public void ClearBurstParticles()
    {
        for (int i = 0; i < MaxSparks; i++)
            _sparks[i].Active = false;
        for (int i = 0; i < MaxRings; i++)
            _rings[i].Active = false;
        _hasActiveBurst = false;
        _burstVfx?.QueueRedraw();
    }

    public void TriggerBurstForProbe(Vector2 pos1080, bool isLarge, float elapsedSec, ulong deterministicSeed = 0xA57401ABUL)
    {
        ClearBurstParticles();
        _burstRng = deterministicSeed;
        TriggerGildedBurst(pos1080, isLarge, playSfx: false);
        const float step = 1f / 60f;
        float remaining = Math.Max(0f, elapsedSec);
        while (remaining > 0.0001f)
        {
            float dt = Math.Min(step, remaining);
            AdvanceBursts(dt);
            remaining -= dt;
        }
        _burstVfx?.QueueRedraw();
    }

    public void SetStateForProbe(float timeSec, float backdropVis, JourneySkyMood mood, float rugGlintPos = 0.55f)
    {
        _sfxEnabled = false;
        _time = Math.Max(0f, timeSec);
        _mood = mood;
        _probeVisOverride = Mathf.Clamp(backdropVis, 0f, 1f);
        _backdropVis = _probeVisOverride;
        _rugGlintPos = rugGlintPos;
        if (_backstopRef != null && GodotObject.IsInstanceValid(_backstopRef))
            _backstopRef.Color = BackstopColorForMood(_mood);
        ApplyVisualState(forceRedraw: true, dt: 0f);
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
            _rugGlintPos += dt * 0.82f;
        }
        else
        {
            _rugGlintTimer -= dt;
            if (_rugGlintTimer <= 0f)
            {
                _rugGlintPos = -0.30f;
                _rugGlintTimer = 5.8f;
            }
        }

        if (_hasActiveBurst && dt > 0f)
        {
            AdvanceBursts(dt);
            _burstVfx?.QueueRedraw();
        }

        ApplyVisualState(forceRedraw: false, dt: dt);
    }

    private Vector2 ToBurstLocalPos(Vector2 canvasPos)
    {
        if (_burstVfx != null && GodotObject.IsInstanceValid(_burstVfx))
            return _burstVfx.GetGlobalTransformWithCanvas().AffineInverse() * canvasPos;
        return canvasPos;
    }

    private void LoadResources()
    {
        if (ResourceLoader.Exists(ShopRugPath))
            _rugTex = ResourceLoader.Load<Texture2D>(ShopRugPath, null, ResourceLoader.CacheMode.Reuse);

        if ((_sharedRugShader == null || !GodotObject.IsInstanceValid(_sharedRugShader)) && ResourceLoader.Exists(RugShaderPath))
            _sharedRugShader = ResourceLoader.Load<Shader>(RugShaderPath, null, ResourceLoader.CacheMode.Reuse);

        if (_sharedRugShader != null && GodotObject.IsInstanceValid(_sharedRugShader))
        {
            _rugMat = new ShaderMaterial { Shader = _sharedRugShader };
            _rugMat.SetShaderParameter(ParamTimeSec, 0f);
            _rugMat.SetShaderParameter(ParamGlintPos, -1.2f);
            _rugMat.SetShaderParameter(ParamGlintWidth, 0.13f);
            _rugMat.SetShaderParameter(ParamGoldStrength, 0.58f);
            _rugMat.SetShaderParameter(ParamMoodWeights, NJourneyCorridorShopRoomVisual.MoodToWeights(_mood));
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
            Name = "CorridorTrayCenterAnchor",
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

        _perimeterVfx = new DrawProxyNode(DrawTrayPerimeterVfx)
        {
            Name = "CorridorTrayPerimeterVfx",
            Position = new Vector2(-960f, -540f),
        };
        centerAnchor.AddChild(_perimeterVfx);

        _burstVfx = new DrawProxyNode(DrawGildedPurchaseBurstVfx)
        {
            Name = "CorridorGildedBurstForegroundVfx",
            Position = new Vector2(-960f, -540f),
            ZIndex = 25,
        };
        centerAnchor.AddChild(_burstVfx);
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
        for (int i = 0; i < PerimeterMoteCount; i++)
        {
            // Keep drifting golden dust motes strictly along the outer frame edges (never cluttering center slots!)
            int edge = i % 4;
            float bx = edge switch
            {
                0 => Mathf.Lerp(140f, 1820f, NextFloat(ref s)),
                1 => Mathf.Lerp(140f, 1820f, NextFloat(ref s)),
                2 => Mathf.Lerp(130f, 275f, NextFloat(ref s)),
                _ => Mathf.Lerp(1665f, 1830f, NextFloat(ref s)),
            };
            float by = edge switch
            {
                0 => Mathf.Lerp(95f, 215f, NextFloat(ref s)),
                1 => Mathf.Lerp(925f, 1025f, NextFloat(ref s)),
                _ => Mathf.Lerp(175f, 945f, NextFloat(ref s)),
            };

            _motes[i] = new PerimeterMote
            {
                BasePos = new Vector2(bx, by),
                SpeedX = Mathf.Lerp(8f, 22f, NextFloat(ref s)),
                DriftAmp = Mathf.Lerp(5f, 14f, NextFloat(ref s)),
                Phase = NextFloat(ref s) * Mathf.Tau,
                Size = Mathf.Lerp(2.0f, 4.2f, NextFloat(ref s)),
                Alpha = Mathf.Lerp(0.18f, 0.42f, NextFloat(ref s)),
            };
        }
    }

    private void ApplyVisualState(bool forceRedraw, float dt)
    {
        bool shouldShow = _backdropVis > 0.005f || _hasActiveBurst;
        Visible = shouldShow;
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_backdropVis, 0f, 1f));

        if (_rugMat != null)
        {
            _rugMat.SetShaderParameter(ParamTimeSec, _time);
            _rugMat.SetShaderParameter(ParamGlintPos, _rugGlintPos);
            _rugMat.SetShaderParameter(ParamMoodWeights, NJourneyCorridorShopRoomVisual.MoodToWeights(_mood));
        }

        if (!shouldShow)
            return;

        _redrawAccum += dt;
        if (forceRedraw || _redrawAccum >= 1f / 30f)
        {
            _redrawAccum = 0f;
            _perimeterVfx?.QueueRedraw();
            if (_hasActiveBurst)
                _burstVfx?.QueueRedraw();
        }
    }

    private void AdvanceBursts(float dt)
    {
        bool any = false;
        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active)
                continue;
            _sparks[i].Age += dt;
            if (_sparks[i].Age >= _sparks[i].Lifetime)
            {
                _sparks[i].Active = false;
                continue;
            }
            _sparks[i].Vel.X *= MathF.Exp(-2.6f * dt);
            _sparks[i].Vel.Y = _sparks[i].Vel.Y * MathF.Exp(-1.8f * dt) + 210f * dt;
            _sparks[i].Pos += _sparks[i].Vel * dt;
            _sparks[i].Rot += _sparks[i].AngVel * dt;
            any = true;
        }

        for (int i = 0; i < MaxRings; i++)
        {
            if (!_rings[i].Active)
                continue;
            _rings[i].Age += dt;
            if (_rings[i].Age >= _rings[i].Lifetime)
            {
                _rings[i].Active = false;
                continue;
            }
            any = true;
        }

        _hasActiveBurst = any;
    }

    private void DrawTrayPerimeterVfx(Node2D canvas)
    {
        if (_softGlowTex == null || _backdropVis <= 0.005f)
            return;

        // Warm cozy glow halo at top-right brass corridor lantern on the tray rim
        float flick = 0.88f + 0.08f * MathF.Sin(_time * 4.4f + 0.6f) + 0.04f * MathF.Cos(_time * 7.9f - 1.2f);
        DrawGlow(canvas, TrayLanternPos, 290f, 260f, new Color(1.0f, 0.72f, 0.30f, 0.14f * flick));
        DrawGlow(canvas, TrayLanternPos, 118f, 118f, new Color(1.0f, 0.88f, 0.56f, 0.22f * flick));

        // Subtle antique-brass corner specular starlight glints strictly outside the 14 shop slots
        for (int i = 0; i < BrassCornerGlints.Length; i++)
        {
            float pulse = MathF.Pow(MathF.Max(0f, MathF.Sin(_time * 1.45f + i * 1.75f)), 4f);
            if (pulse <= 0.05f)
                continue;
            Vector2 p = BrassCornerGlints[i];
            Color glintCol = new(1.0f, 0.90f, 0.58f, 0.36f * pulse);
            float arm = 9f + 7f * pulse;
            canvas.DrawLine(p + new Vector2(-arm, 0f), p + new Vector2(arm, 0f), glintCol, 1.8f, true);
            canvas.DrawLine(p + new Vector2(0f, -arm), p + new Vector2(0f, arm), glintCol, 1.8f, true);
            DrawGlow(canvas, p, 38f, 38f, new Color(1.0f, 0.86f, 0.48f, 0.22f * pulse));
        }

        // Calm drifting gilded sky-bridge dust motes around outer frame margin
        for (int i = 0; i < PerimeterMoteCount; i++)
        {
            ref readonly PerimeterMote m = ref _motes[i];
            float dx = MathF.Sin(_time * 0.72f + m.Phase) * m.DriftAmp;
            float dy = MathF.Cos(_time * 0.58f + m.Phase * 1.3f) * (m.DriftAmp * 0.65f);
            float tw = 0.40f + 0.60f * MathF.Sin(_time * 2.0f + m.Phase * 1.9f);
            Vector2 pos = new(m.BasePos.X + dx, m.BasePos.Y + dy);
            float a = m.Alpha * tw;
            DrawGlow(canvas, pos, m.Size * 4.8f, m.Size * 4.8f, new Color(1.0f, 0.86f, 0.52f, a * 0.30f));
            canvas.DrawCircle(pos, m.Size * 0.52f, new Color(1.0f, 0.95f, 0.78f, a * 0.82f));
        }
    }

    private void DrawGildedPurchaseBurstVfx(Node2D canvas)
    {
        if (!_hasActiveBurst)
            return;

        // 1. Expanding antique-gold astrolabe rings with 4 rotating celestial cardinal ticks
        for (int i = 0; i < MaxRings; i++)
        {
            ref readonly AstrolabeRingBurst r = ref _rings[i];
            if (!r.Active)
                continue;

            float u = Mathf.Clamp(r.Age / r.Lifetime, 0f, 1f);
            float ease = 1f - (1f - u) * (1f - u) * (1f - u);
            float fade = (1f - u) * (1f - u * 0.35f);
            float rad = Mathf.Lerp(26f, r.MaxRadius, ease);
            float innerRad = rad * 0.74f;
            float rot = r.BaseAngle + u * 1.15f;

            DrawGlow(canvas, r.Pos, rad * 2.1f, rad * 2.1f, new Color(1.0f, 0.80f, 0.38f, 0.24f * fade));
            canvas.DrawArc(r.Pos, rad, 0f, Mathf.Tau, 40, new Color(1.0f, 0.88f, 0.50f, 0.82f * fade), Mathf.Lerp(4.2f, 1.4f, u), true);
            canvas.DrawArc(r.Pos, innerRad, rot, rot + Mathf.Pi * 1.55f, 28, new Color(1.0f, 0.95f, 0.76f, 0.55f * fade), 2.0f, true);

            // 4 tiny rotating astrolabe compass ticks along the expanding ring
            for (int k = 0; k < 4; k++)
            {
                float a = rot + k * (Mathf.Pi * 0.5f);
                Vector2 dir = new(MathF.Cos(a), MathF.Sin(a));
                canvas.DrawLine(r.Pos + dir * (rad - 10f), r.Pos + dir * (rad + 10f), new Color(1.0f, 0.94f, 0.72f, 0.88f * fade), 2.6f, true);
            }
        }

        // 2. Faceted 4-point gilded starlight & brass-leaf flakes fluttering outward
        for (int i = 0; i < MaxSparks; i++)
        {
            ref readonly GoldSpark sp = ref _sparks[i];
            if (!sp.Active)
                continue;

            float u = Mathf.Clamp(sp.Age / sp.Lifetime, 0f, 1f);
            float alpha = (1f - u) * (1f - u * 0.3f);
            float sz = sp.Size * (1f - u * 0.38f);
            float c = MathF.Cos(sp.Rot);
            float s = MathF.Sin(sp.Rot);

            Color col = sp.Shade switch
            {
                0 => new Color(1.00f, 0.96f, 0.82f, 0.94f * alpha),
                1 => new Color(0.98f, 0.80f, 0.36f, 0.90f * alpha),
                _ => new Color(0.96f, 0.68f, 0.52f, 0.84f * alpha),
            };

            _diamondScratch[0] = sp.Pos + new Vector2(c * sz, s * sz);
            _diamondScratch[1] = sp.Pos + new Vector2(-s * sz * 0.45f, c * sz * 0.45f);
            _diamondScratch[2] = sp.Pos + new Vector2(-c * sz, -s * sz);
            _diamondScratch[3] = sp.Pos + new Vector2(s * sz * 0.45f, -c * sz * 0.45f);
            canvas.DrawColoredPolygon(_diamondScratch, col);
            DrawGlow(canvas, sp.Pos, sz * 3.2f, sz * 3.2f, new Color(1.0f, 0.84f, 0.42f, 0.22f * alpha));
        }
    }

    private void DrawGlow(Node2D canvas, Vector2 center, float w, float h, Color tint)
    {
        if (_softGlowTex == null || tint.A <= 0.002f)
            return;
        canvas.DrawTextureRect(_softGlowTex, new Rect2(center.X - w * 0.5f, center.Y - h * 0.5f, w, h), false, tint);
    }

    private int FindFreeSparkSlot()
    {
        int oldestIdx = 0;
        float oldestAge = -1f;
        for (int i = 0; i < MaxSparks; i++)
        {
            if (!_sparks[i].Active)
                return i;
            if (_sparks[i].Age > oldestAge)
            {
                oldestAge = _sparks[i].Age;
                oldestIdx = i;
            }
        }
        return oldestIdx;
    }

    private int FindFreeRingSlot()
    {
        int oldestIdx = 0;
        float oldestAge = -1f;
        for (int i = 0; i < MaxRings; i++)
        {
            if (!_rings[i].Active)
                return i;
            if (_rings[i].Age > oldestAge)
            {
                oldestAge = _rings[i].Age;
                oldestIdx = i;
            }
        }
        return oldestIdx;
    }

    private int CountActiveSparks()
    {
        int c = 0;
        for (int i = 0; i < MaxSparks; i++)
        {
            if (_sparks[i].Active)
                c++;
        }
        return c;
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
