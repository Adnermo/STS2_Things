using System.Reflection;
using BaseLib;
using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;

namespace STS2_Things.BaseLibBridge;

/// <summary>
/// BaseLib 桥接注册入口：由主模组（<c>STS2_Things.Config.LibraryIntegration</c>）在检测到 BaseLib
/// 后经反射调用。本桥仅提供 BaseLib 侧的启动器页与显式点击跳转，不持有任何配置持久化职责
/// （主模组 <c>ThingsModConfig</c> 独占 <c>user://mod_configs/STS2_Things.cfg</c>）。
/// </summary>
public static class BridgeEntry
{
    private const string ModId = "STS2_Things";
    private const string MainAssemblyName = "STS2_Things";
    private const string NavigatorTypeName = "STS2_Things.UI.Config.ThingsSettingsNavigator";
    private const string CatalogTypeName = "STS2_Things.Config.ThingsSettingsCatalog";
    private const string SaveHarmonyId = "Adnermo.STS2_Things.BaseLibConfigSave";
    private const string RedirectHarmonyId = "Adnermo.STS2_Things.BaseLibConfigRedirect";

    private static bool _registered;
    private static Type? _navigatorType;
    private static Type? _catalogType;

    public static void Register()
    {
        if (_registered)
            return;
        _registered = true;

        // 1) 在构造 ThingsBaseLibConfig 之前拦截 BaseLib 的本地文件读写，确保 BaseLib
        //    永远不会用 0 属性空对象覆盖或移动主模组独占的 user://mod_configs/STS2_Things.cfg。
        var saveHarmony = new Harmony(SaveHarmonyId);
        HarmonyMethod suppressPrefix = new(typeof(BridgeEntry), nameof(SuppressBaseLibFileIo));

        MethodInfo? saveInternal = AccessTools.Method(typeof(ModConfig), "SaveInternal");
        if (saveInternal is not null)
            saveHarmony.Patch(saveInternal, prefix: suppressPrefix);
        else
            BaseLibMain.Logger.Warn("STS2_Things.BaseLibBridge: ModConfig.SaveInternal was not found.");

        MethodInfo? loadInternal = AccessTools.Method(typeof(ModConfig), "LoadInternal");
        if (loadInternal is not null)
            saveHarmony.Patch(loadInternal, prefix: suppressPrefix);

        // 2) 仅拦截 BaseLib 左侧模组列表的显式点击（ModButtonClicked），不拦截 OnSubmenuShown 的
        //    自动恢复逻辑，从而点击即跳转可视化配置页，按返回键时可自然停留在启动器回退卡片。
        MethodInfo? modButtonClicked = AccessTools.Method(
            typeof(NModConfigSubmenu),
            "ModButtonClicked",
            [typeof(NModListButton), typeof(ModConfig)]);
        if (modButtonClicked is not null)
        {
            new Harmony(RedirectHarmonyId).Patch(
                modButtonClicked,
                postfix: new HarmonyMethod(typeof(BridgeEntry), nameof(OnModButtonClicked)));
        }
        else
        {
            BaseLibMain.Logger.Warn(
                "STS2_Things.BaseLibBridge: NModConfigSubmenu.ModButtonClicked was not found; " +
                "users can still open the visual config via the launcher button.");
        }

        // 3) 注册 0 属性的启动器配置对象。
        var config = new ThingsBaseLibConfig();
        ModConfigRegistry.Register(ModId, config);
    }

    /// <summary>
    /// 经反射调用主模组 <c>STS2_Things.UI.Config.ThingsSettingsNavigator.OpenActive()</c>，
    /// 在当前活跃的主菜单或局内 <c>NSubmenuStack</c> 中打开统一可视化配置页。
    /// </summary>
    public static bool OpenVisualConfig()
    {
        try
        {
            _navigatorType ??= FindMainType(NavigatorTypeName);
            MethodInfo? openActive = _navigatorType?.GetMethod(
                "OpenActive",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            if (openActive is null)
            {
                BaseLibMain.Logger.Warn(
                    $"STS2_Things.BaseLibBridge: {NavigatorTypeName}.OpenActive() is unavailable.");
                return false;
            }

            return openActive.Invoke(null, null) is true;
        }
        catch (Exception exception)
        {
            Exception root = exception is TargetInvocationException { InnerException: { } inner }
                ? inner
                : exception;
            BaseLibMain.Logger.Warn(
                $"STS2_Things.BaseLibBridge: failed to open visual config screen: {root.Message}");
            return false;
        }
    }

    /// <summary>
    /// 经反射调用主模组 <c>STS2_Things.Config.ThingsSettingsCatalog.BuildSummaryText(bool chinese)</c>，
    /// 返回实时配置计数摘要用于启动器卡片展示。
    /// </summary>
    public static string GetSummaryText()
    {
        try
        {
            _catalogType ??= FindMainType(CatalogTypeName);
            MethodInfo? buildSummary = _catalogType?.GetMethod(
                "BuildSummaryText",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: [typeof(bool)],
                modifiers: null);
            if (buildSummary is null)
                return string.Empty;

            string? language = LocManager.Instance?.Language;
            bool chinese = string.Equals(language, "zhs", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(language, "zht", StringComparison.OrdinalIgnoreCase);
            return buildSummary.Invoke(null, [chinese]) as string ?? string.Empty;
        }
        catch (Exception exception)
        {
            Exception root = exception is TargetInvocationException { InnerException: { } inner }
                ? inner
                : exception;
            BaseLibMain.Logger.Warn(
                $"STS2_Things.BaseLibBridge: failed to build config summary text: {root.Message}");
            return string.Empty;
        }
    }

    private static bool SuppressBaseLibFileIo(ModConfig __instance)
    {
        return __instance is not ThingsBaseLibConfig;
    }

    // Parameter 1 of NModConfigSubmenu.ModButtonClicked(NModListButton button, ModConfig modConfig)
    private static void OnModButtonClicked(ModConfig __1)
    {
        if (__1 is not ThingsBaseLibConfig)
            return;

        Callable.From(() =>
        {
            OpenVisualConfig();
        }).CallDeferred();
    }

    private static Type? FindMainType(string fullName)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => assembly.GetName().Name == MainAssemblyName)
            .Select(assembly => assembly.GetType(fullName, throwOnError: false))
            .FirstOrDefault(type => type is not null);
    }
}
