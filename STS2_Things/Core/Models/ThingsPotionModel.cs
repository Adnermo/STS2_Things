using System;
using System.Collections.Concurrent;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Core.Models;

/// <summary>
/// Shared v2.0 base class for all <c>STS2_Things</c> potions.
/// </summary>
public abstract class ThingsPotionModel : PotionModel
{
    private static readonly ConcurrentDictionary<string, string> _resolvedDirectPackedImagePaths =
        new(StringComparer.Ordinal);

    private string? _cachedDirectPackedImagePath;

    /// <summary>
    /// Whether this potion should only be generated in multiplayer runs (<c>Players.Count &gt; 1</c>),
    /// matching vanilla's <c>CardMultiplayerConstraint.MultiplayerOnly</c> convention for team-wide
    /// effects while keeping the potion unlocked and visible in the Potion Lab.
    /// </summary>
    public virtual bool IsMultiplayerOnly => false;

    /// <summary>
    /// Direct standalone packed PNG path (<c>res://images/potions/{id}_packed.png</c>), matching
    /// <c>PotionAtlasFallbackPatch</c> so room preloads avoid routing through virtual
    /// <c>potion_atlas.sprites/*.tres</c> paths. Falls back to <see cref="PotionModel.ImagePath"/>
    /// when no packed PNG exists.
    /// </summary>
    public string DirectPackedImagePath
    {
        get
        {
            if (_cachedDirectPackedImagePath != null)
                return _cachedDirectPackedImagePath;

            string entry = Id.Entry.ToLowerInvariant();
            if (_resolvedDirectPackedImagePaths.TryGetValue(entry, out string? cached))
            {
                _cachedDirectPackedImagePath = cached;
                return cached;
            }

            string packedPath = ImageHelper.GetImagePath($"potions/{entry}_packed.png");
            if (ResourceLoader.Exists(packedPath))
            {
                _resolvedDirectPackedImagePaths[entry] = packedPath;
                _cachedDirectPackedImagePath = packedPath;
                return packedPath;
            }

            string fallback = ImagePath;
            if (ResourceLoader.Exists(fallback))
            {
                _resolvedDirectPackedImagePaths[entry] = fallback;
                _cachedDirectPackedImagePath = fallback;
                return fallback;
            }

            return fallback;
        }
    }
}
