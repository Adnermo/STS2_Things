using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Config;
using STS2_Things.Core.Models;
using STS2_Things.Potions;

namespace STS2_Things.Hooks;

/// <summary>
/// 模组自制药水的可配置门控、多人限定过滤与职业药水池解锁补丁。
///
/// 设计约束：
///   - 保持 <see cref="PotionPoolModel.AllPotions"/> 与 <see cref="ModelDb.AllPotions"/> 完整，
///     避免影响已有存档加载、<c>ModelIdSerializationCache</c>、确定性排序与药水图鉴条目；
///   - 在 <see cref="PotionFactory.GetPotionOptions(Player)"/> 按 <c>player.RunState.Players.Count</c>
///     过滤多人限定药水（覆盖战斗奖励、商店、事件、炼药、熵酿等全部常规生成路径及探针测试）；
///   - 在共享池 <see cref="SharedPotionPool.GetUnlockedPotions"/> 过滤已禁用的自制药水，并在
///     进行中的单人局同样排除多人限定药水（覆盖 6 个直接读取 <c>SharedPotionPool</c> 的原版事件）；
///   - 原版 5 个职业药水池的 <c>GetUnlockedPotions</c> 直接返回 <c>GenerateAllPotions()</c>、
///     绕过了 <see cref="PotionPoolModel.AllPotions"/> 中的 Mod 注入项，因此通过窄 Postfix
///     将已启用的本模组职业药水补回（并在图鉴加载期间无条件放行）；
///   - 在药水实验室图鉴 <see cref="NPotionLab"/> 加载期间放行，使禁用与多人药水在图鉴中仍保持已解锁可见。
/// </summary>
public static class CustomPotionPoolPolicy
{
    [ThreadStatic]
    private static int _unfilteredCatalogDepth;

    private static readonly Assembly ModAssembly = typeof(STS2_ThingsInit).Assembly;

    private static readonly IReadOnlyDictionary<Type, string> ConfigurablePotionKeys =
        new Dictionary<Type, string>
        {
            [typeof(ThingsSealingWax)] = ThingsModConfig.PotionSealingWaxEnabled,
            [typeof(ThingsPorcelainSeal)] = ThingsModConfig.PotionPorcelainSealEnabled,
            [typeof(ThingsPrismPhial)] = ThingsModConfig.PotionPrismPhialEnabled,
            [typeof(ThingsHearthsideBrew)] = ThingsModConfig.PotionHearthsideBrewEnabled,
            [typeof(ThingsCinderJar)] = ThingsModConfig.PotionCinderJarEnabled,
            [typeof(ThingsSiftingTonic)] = ThingsModConfig.PotionSiftingTonicEnabled,
            [typeof(ThingsQuicksilverDrop)] = ThingsModConfig.PotionQuicksilverDropEnabled,
            [typeof(ThingsSharedKettle)] = ThingsModConfig.PotionSharedKettleEnabled,
            [typeof(ThingsNegentropy)] = ThingsModConfig.PotionNegentropyEnabled,
            [typeof(ThingsScaldingDraught)] = ThingsModConfig.PotionScaldingDraughtEnabled,
            [typeof(ThingsLancetVinegar)] = ThingsModConfig.PotionLancetVinegarEnabled,
            [typeof(ThingsSlickOil)] = ThingsModConfig.PotionSlickOilEnabled,
            [typeof(ThingsMiasmaSac)] = ThingsModConfig.PotionMiasmaSacEnabled,
            [typeof(ThingsSleightInk)] = ThingsModConfig.PotionSleightInkEnabled,
            [typeof(ThingsVitreousSerum)] = ThingsModConfig.PotionVitreousSerumEnabled,
            [typeof(ThingsSupercoolant)] = ThingsModConfig.PotionSupercoolantEnabled,
            [typeof(ThingsKnellOil)] = ThingsModConfig.PotionKnellOilEnabled,
            [typeof(ThingsTollAsh)] = ThingsModConfig.PotionTollAshEnabled,
            [typeof(ThingsSovereignPolish)] = ThingsModConfig.PotionSovereignPolishEnabled,
            [typeof(ThingsStarlightQuench)] = ThingsModConfig.PotionStarlightQuenchEnabled,
            [typeof(ThingsStarforgeGrit)] = ThingsModConfig.PotionStarforgeGritEnabled,
            [typeof(ThingsTetraCorePlasma)] = ThingsModConfig.PotionTetraCorePlasmaEnabled,
            [typeof(ThingsClarifyingTonic)] = ThingsModConfig.PotionClarifyingTonicEnabled,
            [typeof(ThingsVenomCatalyst)] = ThingsModConfig.PotionVenomCatalystEnabled,
            [typeof(ThingsMerchantsRebate)] = ThingsModConfig.PotionMerchantsRebateEnabled,
        };

    internal static bool IsUnfilteredCatalogScope => _unfilteredCatalogDepth > 0;

    internal static void EnterUnfilteredCatalogScope() => _unfilteredCatalogDepth++;

    internal static void ExitUnfilteredCatalogScope()
    {
        _unfilteredCatalogDepth--;
        if (_unfilteredCatalogDepth < 0)
            _unfilteredCatalogDepth = 0;
    }

    public static bool AreAllConfigurablePotionsEnabled() => ThingsModConfig.AllCustomPotionsEnabled;

    public static bool IsMultiplayerOnlyPotion(PotionModel? potion) =>
        potion is ThingsPotionModel { IsMultiplayerOnly: true };

    internal static bool IsCurrentRunSinglePlayer() =>
        RunManager.Instance is { IsInProgress: true } runManager &&
        runManager.DebugOnlyGetState() is { Players.Count: <= 1 };

    public static bool IsPotionAllowed(PotionModel? potion) =>
        IsPotionAllowed(potion, excludeMultiplayerOnly: false);

    public static bool IsPotionAllowed(PotionModel? potion, bool excludeMultiplayerOnly)
    {
        if (potion is null)
            return true;
        if (excludeMultiplayerOnly && IsMultiplayerOnlyPotion(potion))
            return false;
        return !ConfigurablePotionKeys.TryGetValue(potion.GetType(), out string? configKey) ||
               ThingsModConfig.IsCustomPotionEnabled(configKey);
    }

    public static IEnumerable<PotionModel> FilterUnlockedPotions(
        IEnumerable<PotionModel> source,
        bool excludeMultiplayerOnly = false)
    {
        if (source is null || IsUnfilteredCatalogScope)
            return source!;
        if (ThingsModConfig.AllCustomPotionsEnabled && !excludeMultiplayerOnly)
            return source;
        return source.Where(potion => IsPotionAllowed(potion, excludeMultiplayerOnly)).ToList();
    }

    internal static IEnumerable<PotionModel> SyncCharacterPoolModPotions(
        PotionPoolModel pool,
        IEnumerable<PotionModel> source)
    {
        bool unfiltered = IsUnfilteredCatalogScope;
        bool excludeMultiplayerOnly = !unfiltered && IsCurrentRunSinglePlayer();
        List<PotionModel> list = source is null
            ? []
            : (unfiltered || (ThingsModConfig.AllCustomPotionsEnabled && !excludeMultiplayerOnly)
                ? source.ToList()
                : source.Where(potion => IsPotionAllowed(potion, excludeMultiplayerOnly)).ToList());

        HashSet<ModelId>? existingIds = null;
        foreach (PotionModel potion in pool.AllPotions)
        {
            if (potion.GetType().Assembly != ModAssembly)
                continue;
            if (!unfiltered && !IsPotionAllowed(potion, excludeMultiplayerOnly))
                continue;
            existingIds ??= list.Select(item => item.Id).ToHashSet();
            if (existingIds.Add(potion.Id))
                list.Add(potion);
        }

        return list;
    }
}

[HarmonyPatch(
    typeof(PotionFactory),
    nameof(PotionFactory.GetPotionOptions),
    typeof(Player))]
internal static class PotionFactoryOptionsPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(Player? player, ref IEnumerable<PotionModel> __result)
    {
        if (__result is null || CustomPotionPoolPolicy.IsUnfilteredCatalogScope)
            return;

        if (player?.RunState is { Players.Count: > 1 })
            return;

        __result = __result
            .Where(static potion => !CustomPotionPoolPolicy.IsMultiplayerOnlyPotion(potion))
            .ToList();
    }
}

[HarmonyPatch(
    typeof(SharedPotionPool),
    nameof(SharedPotionPool.GetUnlockedPotions),
    typeof(UnlockState))]
internal static class SharedPotionPoolUnlockedPotionsPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(ref IEnumerable<PotionModel> __result)
    {
        if (CustomPotionPoolPolicy.IsUnfilteredCatalogScope)
            return;

        bool excludeMultiplayerOnly = CustomPotionPoolPolicy.IsCurrentRunSinglePlayer();
        if (ThingsModConfig.AllCustomPotionsEnabled && !excludeMultiplayerOnly)
            return;

        __result = CustomPotionPoolPolicy.FilterUnlockedPotions(__result, excludeMultiplayerOnly);
    }
}

[HarmonyPatch]
internal static class CharacterPotionPoolUnlockedPotionsPatches
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        Type[] poolTypes =
        [
            typeof(IroncladPotionPool),
            typeof(SilentPotionPool),
            typeof(DefectPotionPool),
            typeof(NecrobinderPotionPool),
            typeof(RegentPotionPool),
        ];
        foreach (Type poolType in poolTypes)
        {
            MethodInfo? method = poolType.GetMethod(
                nameof(PotionPoolModel.GetUnlockedPotions),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly,
                binder: null,
                types: [typeof(UnlockState)],
                modifiers: null);
            if (method is not null)
                yield return method;
        }
    }

    // Run BEFORE downstream pool-filter mods (Priority.Normal, e.g. Sts2CardGuard) so
    // enabled STS2_Things class potions are appended into the unlocked pool first and
    // can still be excluded when the player filters/bans them in another mod.
    [HarmonyPriority(Priority.First)]
    private static void Postfix(PotionPoolModel __instance, ref IEnumerable<PotionModel> __result)
    {
        __result = CustomPotionPoolPolicy.SyncCharacterPoolModPotions(__instance, __result);
    }
}

[HarmonyPatch]
internal static class UnfilteredPotionLabScopePatches
{
    [HarmonyPatch(typeof(NPotionLab), "LoadPotions")]
    [HarmonyPrefix]
    private static void BeforeLoadPotions() => CustomPotionPoolPolicy.EnterUnfilteredCatalogScope();

    [HarmonyPatch(typeof(NPotionLab), "LoadPotions")]
    [HarmonyFinalizer]
    private static void AfterLoadPotions() => CustomPotionPoolPolicy.ExitUnfilteredCatalogScope();
}

/// <summary>
/// Vanilla <see cref="AtlasResourceLoader"/> is registered <c>atFront: true</c> and intercepts all
/// <c>res://images/atlases/*.sprites/*.tres</c> loads before Godot reads mod <c>.tres</c> files:
/// <list type="bullet">
///   <item><description>On <c>v111.1</c>, <see cref="AtlasResourceLoader.GetFallbackPath"/> probes
///   <c>res://images/potions/&lt;slug&gt;.png</c> for both <c>potion_atlas</c> and <c>potion_outline_atlas</c>;
///   since mod potions ship <c>_packed.png</c> and <c>large/&lt;slug&gt;.png</c>, unpatched <c>potion_atlas</c>
///   lookups miss and render the red <c>missing_potion.png</c> ("NO PE") placeholder.</description></item>
///   <item><description>On <c>v114.0</c>, <see cref="AtlasResourceLoader.GetFallbackPath"/> resolves
///   <c>potion_atlas</c> to the 256x256 pre-stroked <c>large/&lt;slug&gt;.png</c> (causing double outlines and
///   obscured Potion Lab class glows) and omits <c>potion_outline_atlas</c> altogether.</description></item>
/// </list>
/// Route <c>things_*</c> sprites in <c>potion_atlas</c> to their lineless 80x80 <c>_packed.png</c> textures
/// and in <c>potion_outline_atlas</c> to their 80x80 white silhouette <c>_outline.png</c> textures.
/// </summary>
[HarmonyPatch(typeof(AtlasResourceLoader), "GetFallbackPath", typeof(string), typeof(string))]
internal static class PotionAtlasFallbackPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(string atlasName, string spriteName, ref string? __result)
    {
        if (string.IsNullOrEmpty(spriteName) ||
            !spriteName.StartsWith("things_", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string? resolvedPath = atlasName switch
        {
            "potion_atlas" => $"res://images/potions/{spriteName}_packed.png",
            "potion_outline_atlas" => $"res://images/atlases/potion_outline_atlas.sprites/{spriteName}_outline.png",
            _ => null,
        };

        if (resolvedPath != null && ResourceLoader.Exists(resolvedPath))
            __result = resolvedPath;
    }
}

/// <summary>
/// Guards <see cref="AtlasResourceLoader.LoadFallback"/> against unbounded re-entrancy when a third-party
/// loader/mobile runtime redirects a fallback texture load back into <see cref="AtlasResourceLoader._Load"/>.
/// Normal loads have depth 0→1 with zero allocations; only genuine recursive loops short-circuit to <c>null</c>
/// so <see cref="AtlasResourceLoader._Load"/> falls back cleanly instead of overflowing the native stack.
/// </summary>
[HarmonyPatch(typeof(AtlasResourceLoader), "LoadFallback", typeof(string), typeof(string))]
internal static class AtlasFallbackReentrancyGuardPatch
{
    private const int MaxDepth = 2;

    [ThreadStatic]
    private static int _depth;

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(ref Texture2D? __result, out bool __state)
    {
        if (_depth >= MaxDepth)
        {
            __result = null;
            __state = false;
            return false;
        }

        _depth++;
        __state = true;
        return true;
    }

    [HarmonyFinalizer]
    private static void Finalizer(bool __state)
    {
        if (__state && _depth > 0)
            _depth--;
    }
}

/// <summary>
/// Guards <see cref="AtlasResourceLoader._Load"/> against collaborative work-stealing recursion
/// (e.g. Godot's <c>WorkerThreadPool::_wait_collaboratively()</c> executing queued <c>.tres</c> preloads on
/// the same thread stack while a nested <c>ResourceLoader.Load&lt;Texture2D&gt;()</c> is in flight).
/// When re-entered, serves already-loaded atlas sprites in O(1) without touching <see cref="ResourceLoader"/>;
/// otherwise returns <c>7L</c> (<see cref="Error.FileNotFound"/>) so
/// <see cref="AssetLoadingSessionCheckLoadingStatusTokenDrainPatch"/> + <see cref="AssetLoadingSession"/>
/// cleanly drain the failed threaded load token and retry on the main thread without spawning
/// fallback/missing-texture recursion or false warnings.
/// </summary>
[HarmonyPatch(
    typeof(AtlasResourceLoader),
    nameof(AtlasResourceLoader._Load),
    typeof(string),
    typeof(string),
    typeof(bool),
    typeof(int))]
internal static class AtlasResourceLoaderLoadReentrancyGuardPatch
{
    internal const int MaxLoadDepth = 1;

    [ThreadStatic]
    internal static int _loadDepth;

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(string? path, ref Variant __result, out bool __state)
    {
        if (_loadDepth >= MaxLoadDepth)
        {
            if (!string.IsNullOrEmpty(path))
            {
                (string? atlasName, string? spriteName) = AtlasResourceLoader.ParsePath(path);
                if (!string.IsNullOrEmpty(atlasName)
                    && !string.IsNullOrEmpty(spriteName)
                    && AtlasManager.IsAtlasLoaded(atlasName))
                {
                    AtlasTexture? spriteTexture = AtlasManager.GetSprite(atlasName, spriteName);
                    if (spriteTexture != null && GodotObject.IsInstanceValid(spriteTexture))
                    {
                        __result = Variant.From(spriteTexture);
                        __state = false;
                        return false;
                    }
                }
            }

            __result = Variant.From(7L);
            __state = false;
            return false;
        }

        _loadDepth++;
        __state = true;
        return true;
    }

    [HarmonyFinalizer]
    private static void Finalizer(bool __state)
    {
        if (__state && _loadDepth > 0)
            _loadDepth--;
    }
}

/// <summary>
/// Drains zombie <see cref="ResourceLoader.ThreadLoadStatus.Failed"/> tokens from Godot 4.5.1's
/// <c>ResourceLoader</c> before vanilla <see cref="AssetLoadingSession.CheckLoadingStatus"/> runs
/// its synchronous main-thread fallback.
/// </summary>
/// <remarks>
/// Vanilla <c>AssetLoadingSession.CheckLoadingStatus()</c> never calls <c>ResourceLoader.LoadThreadedGet(path)</c>
/// when status is <c>Failed</c>, leaving Godot's failed <c>LoadToken</c> pinned in <c>thread_load_tasks</c>.
/// Subsequent <c>ResourceLoader.Load(path, CacheMode.Reuse)</c> calls then replay the cached failure forever
/// without invoking <see cref="AtlasResourceLoader._Load"/> and poison <c>AssetCache._failedAssets</c>
/// (e.g. permanently breaking <c>intent_atlas</c> enemy intent icons or mod fallback sprites after worker-thread
/// work-stealing). Draining failed tokens via <c>LoadThreadedGet</c> clears <c>thread_load_tasks</c> so vanilla's
/// <c>InvalidResource</c> branch genuinely retries synchronously on the main thread.
/// </remarks>
[HarmonyPatch(typeof(AssetLoadingSession), "CheckLoadingStatus")]
internal static class AssetLoadingSessionCheckLoadingStatusTokenDrainPatch
{
    private const int MaxDrainIterations = 16;

    private static readonly FieldInfo? LoadingQueueField =
        AccessTools.Field(typeof(AssetLoadingSession), "_loading");

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static void Prefix(AssetLoadingSession __instance)
    {
        if (LoadingQueueField?.GetValue(__instance) is not Queue<string> loading || loading.Count == 0)
            return;

        foreach (string path in loading)
        {
            if (string.IsNullOrEmpty(path))
                continue;

            int attempts = 0;
            while (attempts < MaxDrainIterations
                && ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.Failed)
            {
                _ = ResourceLoader.LoadThreadedGet(path);
                attempts++;
            }
        }
    }
}

/// <summary>
/// Caches valid fallback placeholder textures returned by <see cref="AtlasResourceLoader.GetMissingTexture"/>
/// per atlas name and blocks recursive re-entry into <see cref="AtlasResourceLoader.GetMissingTexture"/> so
/// missing-sprite handling never triggers nested <c>ResourceLoader.Load&lt;Texture2D&gt;()</c> loops.
/// </summary>
[HarmonyPatch(typeof(AtlasResourceLoader), "GetMissingTexture", typeof(string))]
internal static class AtlasMissingTextureCacheAndGuardPatch
{
    private static readonly ConcurrentDictionary<string, Texture2D> CachedMissingTextures =
        new(StringComparer.Ordinal);

    [ThreadStatic]
    internal static int _missingDepth;

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(string? atlasName, ref Variant __result, out bool __state)
    {
        string key = atlasName ?? string.Empty;
        if (CachedMissingTextures.TryGetValue(key, out Texture2D? cached))
        {
            if (cached != null && GodotObject.IsInstanceValid(cached))
            {
                __result = Variant.From(cached);
                __state = false;
                return false;
            }

            CachedMissingTextures.TryRemove(key, out _);
        }

        if (_missingDepth >= 1
            || AtlasResourceLoaderLoadReentrancyGuardPatch._loadDepth > AtlasResourceLoaderLoadReentrancyGuardPatch.MaxLoadDepth)
        {
            __result = Variant.From(7L);
            __state = false;
            return false;
        }

        _missingDepth++;
        __state = true;
        return true;
    }

    [HarmonyPostfix]
    private static void Postfix(string? atlasName, ref Variant __result, bool __state)
    {
        if (!__state)
            return;

        if (__result.VariantType == Variant.Type.Object
            && __result.AsGodotObject() is Texture2D tex
            && GodotObject.IsInstanceValid(tex))
        {
            CachedMissingTextures[atlasName ?? string.Empty] = tex;
        }
    }

    [HarmonyFinalizer]
    private static void Finalizer(bool __state)
    {
        if (__state && _missingDepth > 0)
            _missingDepth--;
    }
}

/// <summary>
/// Protects small shared <c>STS2_Things</c> icon/portrait <see cref="CompressedTexture2D"/> assets from being
/// disposed by <see cref="AssetCache.UnloadAssets"/> and <see cref="AssetCache.UnloadMissedCacheAssets"/>.
/// Vanilla <see cref="AssetCache"/> only exempts <see cref="AtlasTexture"/> instances, whereas standalone mod
/// card portraits, relic/potion/power/enchantment icons are shared <see cref="CompressedTexture2D"/> handles
/// reused across rooms; disposing them when leaving an event or encounter triggers
/// <see cref="ObjectDisposedException"/> in subsequent <c>NCard.UpdateVisuals</c> / icon renders.
/// Large room-scoped art (combat backgrounds, 3440x1616 event illustrations, Spine monster atlases, audio,
/// scenes) is intentionally excluded and continues to unload normally.
/// </summary>
[HarmonyPatch]
internal static class ThingsAssetCacheIconProtectionPatch
{
    private static readonly FieldInfo? MissedCacheAssetsField =
        AccessTools.Field(typeof(AssetCache), "_missedCacheAssets");

    private static readonly string[] ProtectedSharedIconPrefixes =
    [
        "res://images/packed/card_portraits/",
        "res://images/cards/",
        "res://images/relics/",
        "res://images/potions/",
        "res://images/powers/",
        "res://images/enchantments/",
        "res://images/atlases/relic_outline_atlas.sprites/",
        "res://images/atlases/potion_outline_atlas.sprites/",
        "res://images/atlases/power_atlas.sprites/",
        "res://images/atlases/card_atlas.sprites/",
        "res://images/atlases/relic_atlas.sprites/",
        "res://images/atlases/potion_atlas.sprites/",
    ];

    internal static bool IsProtectedSharedIconPath(string? path)
    {
        if (string.IsNullOrEmpty(path)
            || !path.StartsWith("res://images/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int lastSlash = path.LastIndexOf('/');
        if (lastSlash < 0 || lastSlash + 1 >= path.Length)
            return false;

        if (!path.AsSpan(lastSlash + 1).StartsWith("things_", StringComparison.OrdinalIgnoreCase))
            return false;

        foreach (string prefix in ProtectedSharedIconPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static IEnumerable<string> FilterUnloadPaths(IEnumerable<string> source)
    {
        foreach (string path in source)
        {
            if (!IsProtectedSharedIconPath(path))
                yield return path;
        }
    }

    [HarmonyPatch(typeof(AssetCache), nameof(AssetCache.UnloadAssets), typeof(IEnumerable<string>))]
    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static void BeforeUnloadAssets(ref IEnumerable<string> assetsToUnloadSet)
    {
        if (assetsToUnloadSet is not null)
            assetsToUnloadSet = FilterUnloadPaths(assetsToUnloadSet);
    }

    [HarmonyPatch(typeof(AssetCache), nameof(AssetCache.UnloadMissedCacheAssets))]
    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static void BeforeUnloadMissedCacheAssets(AssetCache __instance)
    {
        if (MissedCacheAssetsField?.GetValue(__instance) is HashSet<string> missed && missed.Count > 0)
            missed.RemoveWhere(static path => IsProtectedSharedIconPath(path));
    }
}
