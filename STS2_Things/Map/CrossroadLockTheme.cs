using Godot;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Map;

/// <summary>
/// Resolves per-Act / per-Region vanilla-map-node-style Gold Crossroad lock artwork
/// (2-color dry-brush stamp + white knockout outline + native `normal_map_point.gdshader`)
/// across all vanilla STS2 Acts (Overgrowth, Underdocks, Hive, Glory) and STS2_Things Acts
/// (ThingsDepths, ThingsJourney).
/// </summary>
public static class CrossroadLockTheme
{
    public const string Overgrowth = "overgrowth";
    public const string Underdocks = "underdocks";
    public const string Hive = "hive";
    public const string ThingsDepths = "things_depths";
    public const string Glory = "glory";
    public const string ThingsJourney = "things_journey";

    private const string LockDir = "res://images/packed/map/crossroad_locks";
    private const string VanillaLockedFallback = "res://images/packed/common_ui/locked_model.png";
    private const string VanillaUnlockedFallback = "res://images/packed/character_select/char_select_lock3_unlocked.png";
    private const string NativeMapPointShaderPath = "res://scenes/ui/normal_map_point.gdshader";

    private static readonly Color ShaderInitialColor = new(0.705882f, 0.615686f, 0.537255f, 1f);
    private static Shader? _inlineFallbackShader;

    public static string ResolveRegion(ActModel? act, int actIndex = 0)
    {
        if (act != null)
        {
            string entry = act.Id.Entry.Trim().ToLowerInvariant();
            string typeName = act.GetType().Name.Trim().ToLowerInvariant();
            if (Matches(entry, typeName, "overgrowth")) return Overgrowth;
            if (Matches(entry, typeName, "underdocks")) return Underdocks;
            if (Matches(entry, typeName, "hive")) return Hive;
            if (Matches(entry, typeName, "things_depths", "thingsdepths", "depths")) return ThingsDepths;
            if (Matches(entry, typeName, "glory")) return Glory;
            if (Matches(entry, typeName, "things_journey", "thingsjourney", "journey")) return ThingsJourney;
            actIndex = act.Index;
        }

        return actIndex switch
        {
            <= 0 => Overgrowth,
            1 => Hive,
            _ => Glory,
        };
    }

    public static string GetTexturePath(string regionKey, bool isOpenRoad)
    {
        string key = string.IsNullOrWhiteSpace(regionKey) ? Overgrowth : regionKey.Trim().ToLowerInvariant();
        string state = isOpenRoad ? "unlocked" : "locked";
        return $"{LockDir}/crossroad_lock_{key}_{state}.png";
    }

    public static string GetOutlinePath(string regionKey, bool isOpenRoad)
    {
        string key = string.IsNullOrWhiteSpace(regionKey) ? Overgrowth : regionKey.Trim().ToLowerInvariant();
        string state = isOpenRoad ? "unlocked" : "locked";
        return $"{LockDir}/crossroad_lock_{key}_{state}_outline.png";
    }

    public static bool TryLoadRegionalLock(
        string regionKey,
        bool isOpenRoad,
        out Texture2D? iconTexture,
        out Texture2D? outlineTexture)
    {
        iconTexture = LoadValidTexture(GetTexturePath(regionKey, isOpenRoad));
        outlineTexture = LoadValidTexture(GetOutlinePath(regionKey, isOpenRoad));
        if (iconTexture != null)
            return true;

        iconTexture = GD.Load<Texture2D>(isOpenRoad ? VanillaUnlockedFallback : VanillaLockedFallback);
        outlineTexture = null;
        return false;
    }

    /// <summary>
    /// Creates a `ShaderMaterial` matching native `NNormalMapPoint` (`normal_map_point.gdshader`)
    /// so interior cutout regions of each regional lock stamp adapt smoothly to `Act.MapBgColor`.
    /// </summary>
    public static ShaderMaterial CreateMapPointMaterial(Color mapBgColor)
    {
        Shader? shader = ResourceLoader.Exists(NativeMapPointShaderPath)
            ? GD.Load<Shader>(NativeMapPointShaderPath)
            : null;
        shader ??= GetInlineFallbackShader();

        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("initial_color", ShaderInitialColor);
        material.SetShaderParameter("map_color", mapBgColor.Lerp(Colors.Gray, 0.5f));
        return material;
    }

    private static Shader GetInlineFallbackShader()
    {
        if (_inlineFallbackShader != null && GodotObject.IsInstanceValid(_inlineFallbackShader))
            return _inlineFallbackShader;
        _inlineFallbackShader = new Shader
        {
            Code = """
                   shader_type canvas_item;
                   uniform vec3 initial_color : source_color;
                   uniform vec3 map_color : source_color;
                   void fragment() {
                       float diff = distance(COLOR.rgb, initial_color.rgb);
                       if (diff < 0.5) {
                           COLOR.rgb = map_color;
                       }
                   }
                   """,
        };
        return _inlineFallbackShader;
    }

    private static Texture2D? LoadValidTexture(string path)
    {
        if (!ResourceLoader.Exists(path))
            return null;
        return GD.Load<Texture2D>(path) is { } tex &&
               !tex.ResourcePath.Contains("missing_", StringComparison.OrdinalIgnoreCase)
            ? tex
            : null;
    }

    private static bool Matches(string entry, string typeName, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (entry == key || typeName == key)
                return true;
        }
        return false;
    }
}
