using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Live combat multi-target subterranean vine ambush controller for <see cref="Monsters.ThingsSnappingJaxtree"/>'s
/// T4 move (<c>attack_heavy_slam</c>, 1.70s).
/// Reads exact hand-painted Overgrowth atlas regions from <c>snapping_jaxtree.atlas</c> / <c>snapping_jaxtree.png</c>
/// (zero extra texture duplication) and renders per-target:
/// 1) Subterranean earth fissure (<c>burrow_trail</c>) streaking from Jaxtree's entry pit to each target's feet (<c>0.48..0.74s</c>);
/// 2) Depth-sandwiched multi-vine upward eruption (rear crater + back spear in <c>BackCombatVfxContainer</c>,
///    foreground criss-cross crimson-sap spears + front crater lip + stone/dirt burst in <c>CombatVfxContainer</c>)
///    aligned via <see cref="NCreature.GetBottomOfHitbox"/> for 1P, Necrobinder (-150px Osty offset), and 2P-4P co-op.
/// </summary>
public partial class NThingsJaxtreeSubterraneanAmbushVfx : Node2D
{
    private const string AtlasPath = "res://STS2_Things/animations/monsters/snapping_jaxtree/snapping_jaxtree.atlas";
    private const string TexturePath = "res://STS2_Things/animations/monsters/snapping_jaxtree/snapping_jaxtree.png";
    private const float TotalDuration = 1.54f;
    private const float VineScale = 1.50f;

    // Exact native pixel top-left offsets relative to _EMERGE_PT (242, 536) in extract_parts.py
    private static readonly Vector2 SlitBackPivotOffset = new(-16f, -6f);
    private static readonly Vector2 SlitBackBLocalOffset = new(-80f, -26f);
    private static readonly Vector2 SlitBackFLocalOffset = new(-80f, -10f);
    private static readonly Vector2 SlitFrontPivotOffset = new(16.5f, 8f);
    private static readonly Vector2 SlitFrontBLocalOffset = new(-78.5f, -24f);
    private static readonly Vector2 SlitFrontFLocalOffset = new(-78.5f, -10f);
    private static readonly Vector2 DebrisOffset = new(-73f, -179f);

    private static readonly Vector2 BackClipRectPos = new(-260f, -456f);
    private static readonly Vector2 BackClipRectSize = new(520f, 454f); // bottom -2px aligns with canvas y=534
    private static readonly Vector2 FrontClipRectPos = new(-260f, -456f);
    private static readonly Vector2 FrontClipRectSize = new(520f, 468f); // bottom +12px aligns with canvas y=548

    private readonly record struct VineSpec(
        string VineRegion,
        string SapRegion,
        Vector2 VineOffset,
        Vector2 SapOffset,
        bool IsFront,
        float StartTime,
        float HitTime,
        float RetractStart,
        float RetractEnd,
        float Depth,
        float Overshoot);

    private static readonly VineSpec[] VineSpecs =
    [
        new("emerge_vine_1", "emerge_sap_1", new(-93f, -195f), new(-92f, -194f), false, 0.700f, 0.805f, 1.040f, 1.280f, 232f, 14f),
        new("emerge_vine_3", "emerge_sap_3", new(-20f, -244f), new(-20f, -243f), false, 0.725f, 0.820f, 1.080f, 1.335f, 286f, 18f),
        new("emerge_vine_2", "emerge_sap_2", new(-38f, -162f), new(-37f, -161f), true, 0.750f, 0.840f, 1.055f, 1.305f, 218f, 14f),
        new("emerge_vine_4", "emerge_sap_4", new(43f, -137f), new(43f, -137f), true, 0.775f, 0.855f, 1.015f, 1.255f, 192f, 12f),
    ];

    private static Texture2D? _cachedSheet;
    private static Dictionary<string, Rect2>? _cachedRegions;
    private static readonly Dictionary<string, AtlasTexture> CachedAtlasTextures = new(StringComparer.Ordinal);
    private static CanvasItemMaterial? _additiveMat;

    private sealed class TrailHandle
    {
        public required Control ClipBox;
        public required Sprite2D Sprite;
        public float FullLength;
    }

    private sealed class VineSpriteHandle
    {
        public required VineSpec Spec;
        public required Vector2 ClipOrigin;
        public required Sprite2D Vine;
        public required Sprite2D Sap;
    }

    private sealed class TargetAmbushHandle
    {
        public required Node2D SlitBackBackPivot;
        public required Sprite2D SlitBackBack;
        public required Node2D SlitBackFrontPivot;
        public required Sprite2D SlitBackFront;
        public required Node2D SlitFrontBackPivot;
        public required Sprite2D SlitFrontBack;
        public required Node2D SlitFrontFrontPivot;
        public required Sprite2D SlitFrontFront;
        public required Sprite2D Debris;
        public required VineSpriteHandle[] Vines;
    }

    private readonly List<TrailHandle> _trails = [];
    private readonly List<TargetAmbushHandle> _ambushes = [];
    private readonly List<Node> _ownedBackNodes = [];
    private float _elapsed;

    public static void PlayOnTargets(Creature monsterCreature, IReadOnlyList<Creature> targets)
    {
        if (TestMode.IsOn)
            return;

        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return;

        if (!EnsureAtlasLoaded())
            return;

        NCreature? monsterNode = GetCreatureNode(monsterCreature);
        Vector2 entryFeet;
        if (monsterNode?.Visuals is NThingsJaxtreeVisuals jaxVisuals)
            entryFeet = jaxVisuals.TryGetEntryFloorGlobalPosition();
        else if (monsterNode != null && GodotObject.IsInstanceValid(monsterNode))
            entryFeet = monsterNode.GlobalPosition + new Vector2(-524f * 1.5f, -32f * 1.5f);
        else
            entryFeet = new Vector2(1615f - 524f * 1.5f, 800f - 32f * 1.5f);

        var targetFeetList = new List<Vector2>();
        foreach (Creature t in targets)
        {
            if (!t.IsAlive)
                continue;
            NCreature? targetNode = GetCreatureNode(t);
            if (targetNode == null || !GodotObject.IsInstanceValid(targetNode))
                continue;
            targetFeetList.Add(targetNode.GetBottomOfHitbox());
        }

        if (targetFeetList.Count == 0)
            return;

        var frontRoot = new NThingsJaxtreeSubterraneanAmbushVfx();
        frontRoot.BuildInstances(room, entryFeet, targetFeetList);

        Node? frontContainer = room.CombatVfxContainer;
        if (frontContainer != null && GodotObject.IsInstanceValid(frontContainer))
        {
            frontRoot.ZAsRelative = true;
            frontRoot.ZIndex = 4;
            frontContainer.AddChildSafely(frontRoot);
        }
        else
        {
            frontRoot.ZAsRelative = false;
            frontRoot.ZIndex = -2;
            room.AddChildSafely(frontRoot);
        }
    }

    public override void _ExitTree()
    {
        foreach (Node node in _ownedBackNodes)
        {
            if (GodotObject.IsInstanceValid(node))
                node.QueueFree();
        }
        _ownedBackNodes.Clear();
        _trails.Clear();
        _ambushes.Clear();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        UpdateFrame(_elapsed);
        if (_elapsed >= TotalDuration)
            QueueFree();
    }

    private void BuildInstances(NCombatRoom room, Vector2 entryFeet, List<Vector2> targetFeetList)
    {
        Control? backContainer = room.BackCombatVfxContainer;
        Node backParent = (backContainer != null && GodotObject.IsInstanceValid(backContainer))
            ? backContainer
            : this;

        AtlasTexture? trailTex = GetRegionTexture("burrow_trail");
        AtlasTexture? slitBackBTex = GetRegionTexture("emerge_slit_back_b");
        AtlasTexture? slitBackFTex = GetRegionTexture("emerge_slit_back_f");
        AtlasTexture? slitFrontBTex = GetRegionTexture("emerge_slit_front_b");
        AtlasTexture? slitFrontFTex = GetRegionTexture("emerge_slit_front_f");
        AtlasTexture? debrisTex = GetRegionTexture("emerge_debris");
        CanvasItemMaterial addMat = GetAdditiveMaterial();

        foreach (Vector2 targetFeet in targetFeetList)
        {
            // 1) Branching subterranean crack trail racing from Jaxtree's right entry pit to targetFeet
            if (trailTex != null)
            {
                Vector2 delta = targetFeet - entryFeet;
                float dist = Mathf.Max(80f, delta.Length());
                float trailH = trailTex.Region.Size.Y * VineScale;
                float usableLen = Mathf.Max(60f, dist - 72f);

                var trailRoot = new Node2D
                {
                    GlobalPosition = entryFeet.Lerp(targetFeet, 0.5f),
                    Rotation = delta.Angle() - MathF.PI, // orient cleanly right->left
                    ZAsRelative = true,
                    ZIndex = -1,
                };
                var trailClip = new Control
                {
                    ClipContents = true,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    Position = new Vector2(-usableLen * 0.5f, -trailH * 0.62f),
                    Size = new Vector2(usableLen, trailH * 1.15f),
                };
                var trailSprite = new Sprite2D
                {
                    Texture = trailTex,
                    Centered = false,
                    Position = Vector2.Zero,
                    Scale = new Vector2(usableLen / Mathf.Max(1f, trailTex.Region.Size.X), VineScale),
                    Modulate = new Color(1f, 1f, 1f, 0f),
                };
                trailClip.AddChild(trailSprite);
                trailRoot.AddChild(trailClip);
                backParent.AddChildSafely(trailRoot);
                if (backParent != this)
                    _ownedBackNodes.Add(trailRoot);

                _trails.Add(new TrailHandle
                {
                    ClipBox = trailClip,
                    Sprite = trailSprite,
                    FullLength = usableLen,
                });
            }

            // 2) Back eruption row (strictly behind creature): torn soil slits + v1 & v3 thorny spears
            var backCluster = new Node2D
            {
                GlobalPosition = targetFeet,
                Scale = new Vector2(VineScale, VineScale),
                ZAsRelative = true,
                ZIndex = 0,
            };
            (Node2D slitBackBPivot, Sprite2D slitBackBSprite) = CreateSlitLayer(slitBackBTex, SlitBackPivotOffset, SlitBackBLocalOffset);
            backCluster.AddChild(slitBackBPivot);

            var backClip = new Control
            {
                ClipContents = true,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = BackClipRectPos,
                Size = BackClipRectSize,
            };
            backCluster.AddChild(backClip);

            (Node2D slitBackFPivot, Sprite2D slitBackFSprite) = CreateSlitLayer(slitBackFTex, SlitBackPivotOffset, SlitBackFLocalOffset);
            backCluster.AddChild(slitBackFPivot);

            backParent.AddChildSafely(backCluster);
            if (backParent != this)
                _ownedBackNodes.Add(backCluster);

            // 3) Front eruption row (in front of creature): front soil slits + v2 & v4 independent spears + dirt burst
            var frontCluster = new Node2D
            {
                GlobalPosition = targetFeet,
                Scale = new Vector2(VineScale, VineScale),
            };
            (Node2D slitFrontBPivot, Sprite2D slitFrontBSprite) = CreateSlitLayer(slitFrontBTex, SlitFrontPivotOffset, SlitFrontBLocalOffset);
            frontCluster.AddChild(slitFrontBPivot);

            var frontClip = new Control
            {
                ClipContents = true,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = FrontClipRectPos,
                Size = FrontClipRectSize,
            };
            frontCluster.AddChild(frontClip);

            var vineHandles = new VineSpriteHandle[VineSpecs.Length];
            for (int vi = 0; vi < VineSpecs.Length; vi++)
            {
                VineSpec spec = VineSpecs[vi];
                Control clipTarget = spec.IsFront ? frontClip : backClip;
                Vector2 clipOrigin = spec.IsFront ? FrontClipRectPos : BackClipRectPos;
                var vineSprite = new Sprite2D
                {
                    Texture = GetRegionTexture(spec.VineRegion),
                    Centered = false,
                    Position = spec.VineOffset - clipOrigin + new Vector2(0f, spec.Depth),
                    Modulate = new Color(1f, 1f, 1f, 0f),
                };
                var sapSprite = new Sprite2D
                {
                    Texture = GetRegionTexture(spec.SapRegion),
                    Centered = false,
                    Position = spec.SapOffset - clipOrigin + new Vector2(0f, spec.Depth),
                    Material = addMat,
                    Modulate = new Color(1f, 1f, 1f, 0f),
                };
                clipTarget.AddChild(vineSprite);
                clipTarget.AddChild(sapSprite);
                vineHandles[vi] = new VineSpriteHandle
                {
                    Spec = spec,
                    ClipOrigin = clipOrigin,
                    Vine = vineSprite,
                    Sap = sapSprite,
                };
            }

            (Node2D slitFrontFPivot, Sprite2D slitFrontFSprite) = CreateSlitLayer(slitFrontFTex, SlitFrontPivotOffset, SlitFrontFLocalOffset);
            frontCluster.AddChild(slitFrontFPivot);

            var debrisSprite = new Sprite2D
            {
                Texture = debrisTex,
                Centered = false,
                Position = DebrisOffset,
                Modulate = new Color(1f, 1f, 1f, 0f),
            };
            frontCluster.AddChild(debrisSprite);
            AddChild(frontCluster);

            _ambushes.Add(new TargetAmbushHandle
            {
                SlitBackBackPivot = slitBackBPivot,
                SlitBackBack = slitBackBSprite,
                SlitBackFrontPivot = slitBackFPivot,
                SlitBackFront = slitBackFSprite,
                SlitFrontBackPivot = slitFrontBPivot,
                SlitFrontBack = slitFrontBSprite,
                SlitFrontFrontPivot = slitFrontFPivot,
                SlitFrontFront = slitFrontFSprite,
                Debris = debrisSprite,
                Vines = vineHandles,
            });
        }

        UpdateFrame(0f);
    }

    private static (Node2D Pivot, Sprite2D Sprite) CreateSlitLayer(AtlasTexture? tex, Vector2 pivotOffset, Vector2 spriteOffset)
    {
        var pivot = new Node2D { Position = pivotOffset };
        var sprite = new Sprite2D
        {
            Texture = tex,
            Centered = false,
            Position = spriteOffset,
            Modulate = new Color(1f, 1f, 1f, 0f),
        };
        pivot.AddChild(sprite);
        return (pivot, sprite);
    }

    private void UpdateFrame(float t)
    {
        float trailAlpha = Window(t, 0.485f, 0.54f, 0.90f, 1.18f);
        float trailProg = EaseOut(Seg(t, 0.485f, 0.72f));
        foreach (TrailHandle tr in _trails)
        {
            float revealW = tr.FullLength * Mathf.Clamp(trailProg, 0.02f, 1f);
            tr.ClipBox.Position = new Vector2(tr.FullLength * 0.5f - revealW, tr.ClipBox.Position.Y);
            tr.ClipBox.Size = new Vector2(revealW, tr.ClipBox.Size.Y);
            tr.Sprite.Position = new Vector2(-(tr.FullLength - revealW), 0f);
            tr.Sprite.Modulate = new Color(1f, 1f, 1f, trailAlpha);
        }

        float backSlitAlpha = Window(t, 0.688f, 0.742f, 1.240f, 1.440f);
        float backSlitScale = Mathf.Lerp(0.72f, 1.05f, EaseOut(Seg(t, 0.688f, 0.770f)))
                            * Mathf.Lerp(1.00f, 0.78f, Smooth(Seg(t, 1.240f, 1.440f)));
        float frontSlitAlpha = Window(t, 0.735f, 0.788f, 1.220f, 1.420f);
        float frontSlitScale = Mathf.Lerp(0.72f, 1.05f, EaseOut(Seg(t, 0.735f, 0.820f)))
                             * Mathf.Lerp(1.00f, 0.78f, Smooth(Seg(t, 1.220f, 1.420f)));
        float sapFlash = 0.56f + 0.44f * MathF.Exp(-MathF.Pow((t - 0.825f) / 0.11f, 2f));

        float uDeb = Mathf.Clamp(Seg(t, 0.765f, 1.10f), 0f, 1f);
        float aDeb = Window(t, 0.765f, 0.790f, 0.89f, 1.10f);
        float debRiseY = uDeb > 0f ? -56f * (4f * uDeb * (1f - uDeb)) : 0f;
        float debScale = Mathf.Lerp(0.74f, 1.30f, MathF.Pow(uDeb, 0.55f));

        var backSlitCol = new Color(1f, 1f, 1f, backSlitAlpha);
        var frontSlitCol = new Color(1f, 1f, 1f, frontSlitAlpha);

        foreach (TargetAmbushHandle h in _ambushes)
        {
            h.SlitBackBackPivot.Scale = new Vector2(backSlitScale, backSlitScale);
            h.SlitBackFrontPivot.Scale = new Vector2(backSlitScale, backSlitScale);
            h.SlitBackBack.Modulate = backSlitCol;
            h.SlitBackFront.Modulate = backSlitCol;

            h.SlitFrontBackPivot.Scale = new Vector2(frontSlitScale, frontSlitScale);
            h.SlitFrontFrontPivot.Scale = new Vector2(frontSlitScale, frontSlitScale);
            h.SlitFrontBack.Modulate = frontSlitCol;
            h.SlitFrontFront.Modulate = frontSlitCol;

            foreach (VineSpriteHandle vh in h.Vines)
            {
                VineSpec s = vh.Spec;
                float dy = -ThrustSpineY(t, s.StartTime, s.HitTime, s.RetractStart, s.RetractEnd, s.Depth, s.Overshoot);
                float av = Window(t, s.StartTime - 0.005f, s.StartTime + 0.015f, s.RetractEnd - 0.025f, s.RetractEnd);
                vh.Vine.Position = s.VineOffset - vh.ClipOrigin + new Vector2(0f, dy);
                vh.Sap.Position = s.SapOffset - vh.ClipOrigin + new Vector2(0f, dy);
                vh.Vine.Modulate = new Color(1f, 1f, 1f, av);
                vh.Sap.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(av * sapFlash, 0f, 1f));
            }

            h.Debris.Position = DebrisOffset + new Vector2(0f, debRiseY);
            h.Debris.Scale = new Vector2(debScale, debScale);
            h.Debris.Modulate = new Color(1f, 1f, 1f, aDeb);
        }
    }

    private static float ThrustSpineY(float t, float t0, float tHit, float tRet0, float tRet1, float depth, float overshoot)
    {
        if (t <= t0 || t >= tRet1)
            return -depth;
        if (t < tHit)
            return Mathf.Lerp(-depth, overshoot, EaseOut((t - t0) / (tHit - t0)));
        if (t < tHit + 0.065f)
            return Mathf.Lerp(overshoot, 0f, Smooth((t - tHit) / 0.065f));
        if (t < tRet0)
            return 0f;
        return Mathf.Lerp(0f, -depth, EaseIn((t - tRet0) / (tRet1 - tRet0)));
    }

    private static float Seg(float t, float a, float b) =>
        b > a ? Mathf.Clamp((t - a) / (b - a), 0f, 1f) : (t >= a ? 1f : 0f);

    private static float Smooth(float u)
    {
        u = Mathf.Clamp(u, 0f, 1f);
        return u * u * (3f - 2f * u);
    }

    private static float EaseOut(float u)
    {
        u = Mathf.Clamp(u, 0f, 1f);
        float inv = 1f - u;
        return 1f - inv * inv * inv;
    }

    private static float EaseIn(float u)
    {
        u = Mathf.Clamp(u, 0f, 1f);
        return u * u * u;
    }

    private static float Window(float t, float a0, float a1, float b0, float b1) =>
        Smooth(Seg(t, a0, a1)) * (1f - Smooth(Seg(t, b0, b1)));

    private static CanvasItemMaterial GetAdditiveMaterial()
    {
        if (_additiveMat != null && GodotObject.IsInstanceValid(_additiveMat))
            return _additiveMat;
        _additiveMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        return _additiveMat;
    }

    private static bool EnsureAtlasLoaded()
    {
        if (_cachedSheet != null && GodotObject.IsInstanceValid(_cachedSheet) && _cachedRegions != null)
            return true;

        _cachedSheet = null;
        _cachedRegions = null;
        CachedAtlasTextures.Clear();

        if (!ResourceLoader.Exists(TexturePath) || !Godot.FileAccess.FileExists(AtlasPath))
            return false;

        Texture2D? tex = ResourceLoader.Load<Texture2D>(TexturePath);
        if (tex == null || !GodotObject.IsInstanceValid(tex))
            return false;

        string atlasText = Godot.FileAccess.GetFileAsString(AtlasPath);
        if (string.IsNullOrWhiteSpace(atlasText))
            return false;

        var regions = new Dictionary<string, Rect2>(StringComparer.Ordinal);
        string? currentRegion = null;
        Vector2 curXy = Vector2.Zero;
        foreach (string rawLine in atlasText.Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.Contains(':') && !line.StartsWith("  "))
                continue;

            if (!line.StartsWith("  "))
            {
                currentRegion = line.Trim();
                continue;
            }

            if (currentRegion == null)
                continue;

            string trimmed = line.Trim();
            if (trimmed.StartsWith("xy:", StringComparison.Ordinal))
            {
                string[] parts = trimmed.Substring(3).Split(',');
                if (parts.Length == 2 && float.TryParse(parts[0], out float x) && float.TryParse(parts[1], out float y))
                    curXy = new Vector2(x, y);
            }
            else if (trimmed.StartsWith("size:", StringComparison.Ordinal))
            {
                string[] parts = trimmed.Substring(5).Split(',');
                if (parts.Length == 2 && float.TryParse(parts[0], out float w) && float.TryParse(parts[1], out float h))
                    regions[currentRegion] = new Rect2(curXy, new Vector2(w, h));
            }
        }

        _cachedSheet = tex;
        _cachedRegions = regions;
        return regions.Count > 0;
    }

    private static AtlasTexture? GetRegionTexture(string regionName)
    {
        if (_cachedSheet == null || _cachedRegions == null || !_cachedRegions.TryGetValue(regionName, out Rect2 rect))
            return null;

        if (CachedAtlasTextures.TryGetValue(regionName, out AtlasTexture? cached) && GodotObject.IsInstanceValid(cached))
            return cached;

        var atlasTex = new AtlasTexture
        {
            Atlas = _cachedSheet,
            Region = rect,
        };
        CachedAtlasTextures[regionName] = atlasTex;
        return atlasTex;
    }
}
