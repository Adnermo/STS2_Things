using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Godot;
#if !STS2_V113_1
using MegaCrit.Sts2.Core.Entities.Cards;
#endif
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Platform;

namespace STS2_Things.Core.Models;

/// <summary>
/// Shared v2.0 base class for all <c>STS2_Things</c> relics.
/// </summary>
public abstract class ThingsRelicModel : RelicModel
{
    private static readonly ConcurrentDictionary<string, string> _resolvedPackedIconPaths =
        new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, string> _resolvedPackedIconOutlinePaths =
        new(StringComparer.Ordinal);

    private string? _cachedPackedIconPath;
    private string? _cachedPackedIconOutlinePath;

    public override string PackedIconPath
    {
        get
        {
            if (_cachedPackedIconPath != null)
                return _cachedPackedIconPath;

            string iconBaseName = IconBaseName;
            if (_resolvedPackedIconPaths.TryGetValue(iconBaseName, out string? cached))
            {
                _cachedPackedIconPath = cached;
                return cached;
            }

            // Probe standalone packed PNGs before base.PackedIconPath (.tres) so mod relics avoid
            // routing through virtual relic_atlas.sprites/*.tres loads in AtlasResourceLoader.
            string packedPngPath = ImageHelper.GetImagePath($"relics/{iconBaseName}_packed.png");
            if (ResourceLoader.Exists(packedPngPath))
            {
                _resolvedPackedIconPaths[iconBaseName] = packedPngPath;
                _cachedPackedIconPath = packedPngPath;
                return packedPngPath;
            }

            string directPngPath = ImageHelper.GetImagePath($"relics/{iconBaseName}.png");
            if (ResourceLoader.Exists(directPngPath))
            {
                _resolvedPackedIconPaths[iconBaseName] = directPngPath;
                _cachedPackedIconPath = directPngPath;
                return directPngPath;
            }

            string atlasPath = base.PackedIconPath;
            if (ResourceLoader.Exists(atlasPath))
            {
                _resolvedPackedIconPaths[iconBaseName] = atlasPath;
                _cachedPackedIconPath = atlasPath;
                return atlasPath;
            }

            return atlasPath;
        }
    }

    protected override string PackedIconOutlinePath
    {
        get
        {
            if (_cachedPackedIconOutlinePath != null)
                return _cachedPackedIconOutlinePath;

            string iconBaseName = IconBaseName;
            if (_resolvedPackedIconOutlinePaths.TryGetValue(iconBaseName, out string? cached))
            {
                _cachedPackedIconOutlinePath = cached;
                return cached;
            }

            string outlinePngPath = ImageHelper.GetImagePath(
                $"atlases/relic_outline_atlas.sprites/{iconBaseName}_outline.png");
            if (ResourceLoader.Exists(outlinePngPath))
            {
                _resolvedPackedIconOutlinePaths[iconBaseName] = outlinePngPath;
                _cachedPackedIconOutlinePath = outlinePngPath;
                return outlinePngPath;
            }

            string atlasPath = base.PackedIconOutlinePath;
            if (ResourceLoader.Exists(atlasPath))
            {
                _resolvedPackedIconOutlinePaths[iconBaseName] = atlasPath;
                _cachedPackedIconOutlinePath = atlasPath;
                return atlasPath;
            }

            return atlasPath;
        }
    }

    protected Task LoseOwnerMaxHpAsync(PlayerChoiceContext choiceContext, decimal amount)
        => Sts2VersionSeam.LoseMaxHp(choiceContext, Owner.Creature, amount);

    protected static bool IsCardAllowedInRun(CardModel card, IRunState runState)
    {
#if STS2_V113_1
        return card.IsAllowedInRun(runState);
#else
        return runState.Players.Count > 1
            ? card.MultiplayerConstraint != CardMultiplayerConstraint.SingleplayerOnly
            : card.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly;
#endif
    }
}
