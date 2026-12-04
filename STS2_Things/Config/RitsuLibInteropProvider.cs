using System.Reflection;
using Godot;
using STS2_Things.UI.Config;

// RitsuLib（STS2-RitsuLib）的互操作镜像通过程序集级 AssemblyMetadata 自动发现配置页
// 提供器（见 RuntimeInteropMirrorSource.ReadProviderTypeNames），无需任何编译期引用。
// 同时显式禁用 RitsuLib 对 BaseLib 配置源的自动镜像与快捷入口，避免与本启动器页重复展示。
[assembly: AssemblyMetadata("RitsuLib.ModSettingsInterop.ProviderType", "STS2_Things.Config.RitsuLibInteropProvider")]
[assembly: AssemblyMetadata("RitsuLib.ModSettingsMirror.Mod.STS2_Things.DisableSources", "baselib")]
[assembly: AssemblyMetadata("RitsuLib.BaseLibShortcut.Mod.STS2_Things.Enabled", "false")]

namespace STS2_Things.Config;

/// <summary>
/// RitsuLib 配置页互操作提供器（零编译依赖）。
///
/// 契约（RitsuLib RuntimeInteropMirrorSource）：
///   - 静态 <c>CreateRitsuLibSettingsSchema()</c> 返回单页启动器 schema（<c>info-card</c> + <c>button</c>），
///     引导玩家点击按钮打开主模组统一可视化配置页；
///   - 静态动作入口 <c>InvokeRitsuLibSettingAction(string key)</c> 响应按钮点击，调用
///     <see cref="ThingsSettingsNavigator.OpenActive"/>；
///   - 保留静态值访问器与可见性谓词（全部委托 <see cref="ThingsModConfig"/>），以兼容既有反射调用方
///     及 RuntimeInteropMirrorSource 的绑定要求。
/// </summary>
public static class RitsuLibInteropProvider
{
    private const string OpenVisualConfigActionKey = "open_visual_config";

    public static IDictionary<string, object?> CreateRitsuLibSettingsSchema()
    {
        return new Dictionary<string, object?>
        {
            ["modId"] = "STS2_Things",
            ["pageId"] = "things",
            ["title"] = Text("STS2 Things Settings", "尖塔：琐事 设置"),
            ["description"] = Text(
                "Open the dedicated visual STS2 Things config screen for all toggles, spawn weights, and monster stat scaling.",
                "打开《尖塔：琐事》专属可视化配置页面，统一管理全部开关、出现权重与怪物整体数值。"),
            ["sortOrder"] = 10040,
            ["sections"] = new object[]
            {
                LauncherSection(),
            },
        };
    }

    public static void InvokeRitsuLibSettingAction(string key)
    {
        if (!string.Equals(key, OpenVisualConfigActionKey, StringComparison.Ordinal))
            return;

        // Defer until after RitsuLib finishes its own button click + RequestRefresh cycle so
        // dismissing RitsuLib's high-layer overlay submenu stack never mutates it mid-callback.
        if (Engine.GetMainLoop() is SceneTree)
        {
            Callable.From(static () => ThingsSettingsNavigator.OpenActive()).CallDeferred();
            return;
        }

        ThingsSettingsNavigator.OpenActive();
    }

    // ---- 值访问器与可见性谓词（RitsuLib 经反射定位；全部委托 ThingsModConfig）----

    public static object? GetRitsuLibSettingValue(string key) => ThingsModConfig.GetValue(key);

    public static void SetRitsuLibSettingValue(string key, object? value) => ThingsModConfig.SetValue(key, value);

    public static bool GetRitsuLibSettingBool(string key) => ThingsModConfig.GetBool(key);

    public static void SetRitsuLibSettingBool(string key, bool value) => ThingsModConfig.SetValue(key, value);

    public static int GetRitsuLibSettingInt(string key) => ThingsModConfig.GetInt(key);

    public static void SetRitsuLibSettingInt(string key, int value) => ThingsModConfig.SetValue(key, value);

    public static void SaveRitsuLibSettings() => ThingsModConfig.Save();

    public static bool IsSettingVisible(string key) => ThingsModConfig.CanEdit(key) &&
        (!key.EndsWith("Forced", StringComparison.Ordinal) || ThingsModConfig.CanForce(key)) &&
        (!ThingsModConfig.IsIndividualCardKey(key) || ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled)) &&
        (!ThingsModConfig.IsIndividualPotionKey(key) || ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled));

    /// <summary>强制开关的可见条件：同槽位没有其他强制 Boss（或强制者正是本键）。</summary>
    public static bool IsBossForceVisible(string key) => ThingsModConfig.CanForce(key);

    // ---- schema 构建 ----

    private static Dictionary<string, object?> LauncherSection()
    {
        return new Dictionary<string, object?>
        {
            ["id"] = "launcher",
            ["title"] = Text("Visual Configuration", "可视化配置"),
            ["entries"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["id"] = "visual_config_intro",
                    ["type"] = "info-card",
                    ["label"] = Text("STS2 Things Visual Config", "尖塔：琐事 可视化配置"),
                    ["description"] = Text(
                        "Unified visual settings screen",
                        "统一可视化配置入口"),
                    ["body"] = Text(
                        "All STS2 Things toggles, boss map icon grid, encounter spawn-weight & stat tuning, relic/potion toggles, and event art probability bars live in the dedicated visual config screen.\n\nMultiplayer settings follow the host. Gameplay locks when the run starts; the host can still change music. Leaving restores your preferences.",
                        "本模组的全部开关、Boss 地图图标网格、遭遇战概率与整体数值调节、药水与遗物开关、事件原画概率条均已整合至专属可视化配置页面。\n\n多人时配置由房主决定，玩法开局后锁定；音乐仍可由房主调整。退出房间恢复自己的设置。"),
                },
                new Dictionary<string, object?>
                {
                    ["id"] = OpenVisualConfigActionKey,
                    ["type"] = "button",
                    ["key"] = OpenVisualConfigActionKey,
                    ["tone"] = "accent",
                    ["label"] = Text("STS2 Things Visual Config", "尖塔：琐事 可视化配置"),
                    ["description"] = ThingsModConfig.IsMobileModeEnabled
                        ? Text(
                            "Open the visual STS2 Things config screen to toggle bosses, encounters, potions, relics, cards, and events, and adjust spawn weights and monster stats via each item's tuning button.",
                            "打开《尖塔：琐事》可视化配置页面：独立开关 Boss、遭遇战、药水、遗物、卡牌与事件，并可通过各项调节按钮设置出现权重与怪物整体数值。")
                        : Text(
                            "Open the visual STS2 Things config screen to toggle bosses, encounters, potions, relics, cards, and events, with right-click weight and monster stat tuning.",
                            "打开《尖塔：琐事》可视化配置页面：独立开关 Boss、遭遇战、药水、遗物、卡牌与事件，并支持右键调节出现权重与怪物整体数值。"),
                    ["buttonText"] = Text("Open STS2 Things Config", "打开琐事配置页面"),
                },
            },
        };
    }

    /// <summary>
    /// 语言映射文本：键为游戏本地化语言码（LocManager：eng/zhs/zht…）。
    /// RitsuLib 的 ResolveLangMap 按当前语言码精确/前缀匹配，最后回退 "en"；
    /// 简体与繁体中文均显示中文，其余语言回退英文。
    /// </summary>
    private static Dictionary<string, object?> Text(string en, string zh)
    {
        return new Dictionary<string, object?>
        {
            ["en"] = en,
            ["zhs"] = zh,
            ["zht"] = zh,
        };
    }
}
