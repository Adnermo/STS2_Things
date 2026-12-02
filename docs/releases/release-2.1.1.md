# 尖塔：琐事 2.1.1 / STS2 Things 2.1.1

- **修复原生可视化模组配置页无法切换标签页**：
  - 修复 `NThingsSettingsSubmenu` 中全屏滚动容器（`ScrollContainer`）层级位于顶部 `TabBar` 之上导致拦截点击的问题，调整为与原版 `settings_screen.tscn` 一致的子节点层级并显式整理标签内部鼠标穿透，「常规 / 遭遇 / 遗物与药水 / 事件」四个分页现均可正常悬停与点击切换。
- **修复全部 21 瓶本模组自制药水贴图异常**：
  - 补全 `AtlasResourceLoader.GetFallbackPath` 对 `potion_atlas` 的回退路由（此前仅补丁了 `potion_outline_atlas`）：
    - 修复正式版 `v0.111.1` 下 `potion_atlas` 回退查无 `res://images/potions/<slug>.png` 导致全部 21 瓶自制药水显示红色 `NO PE` 缺图占位的问题；
    - 修复测试版 `v0.114.0` 下 `potion_atlas` 误回退到带描边 `256×256` 大图（`large/<slug>.png`）导致双层灰边、比例偏移及药水实验室职业轮廓发光发暗的问题。
  - 现正式版与测试版均统一精确加载 `80×80` 无黑线本体（`*_packed.png`）与 `80×80` 白色轮廓描边（`*_outline.png`），顶部药水栏、商店、奖励页、药水实验室图鉴与可视化配置页均与原版药水完全一致。
- **自动化与双版本回归加固**：
  - 在 `UnifiedStartupProbe` 与 `ThingsConfigProbe` 中新增真实 `AtlasResourceLoader` 挂载校验（覆盖全部 21 瓶药水在 `v0.111.1` / `v0.114.0` 下的 `Image`、`Outline`、`LargeImage` 与 `NPotion` 实例化）及真实 Godot 视口鼠标点击回归（自动点击全部 4 个配置分页）。

---

- **Fixed Unclickable Tabs in the Native Visual Mod Config Screen**:
  - Reordered `NThingsSettingsSubmenu` child layering to match vanilla `settings_screen.tscn` so the full-rect `ScrollContainer` sits behind `HeaderBar` and `TabBar` instead of intercepting mouse hover/clicks over `ThingsTab0..3`, and hardened internal tab child `MouseFilter` settings. All four tabs (*General*, *Encounters*, *Relics & Potions*, *Events*) now hover and switch cleanly.
- **Fixed Abnormal Textures on All 21 Mod Potions**:
  - Extended `AtlasResourceLoader.GetFallbackPath` patching from `potion_outline_atlas`-only to both `potion_atlas` and `potion_outline_atlas`:
    - Fixed `v0.111.1` (Stable) where missing `res://images/potions/<slug>.png` caused all 21 mod potions to fall back to the red `NO PE` (`missing_potion.png`) placeholder;
    - Fixed `v0.114.0` (Beta) where `potion_atlas` fell back to the pre-stroked 256×256 `large/<slug>.png`, causing double grey outlines and muted class-colored Potion Lab glows.
  - Both `v0.111.1` and `v0.114.0` now load the lineless 80×80 `*_packed.png` bottle art and 80×80 white `*_outline.png` silhouette identically to vanilla potions across the potion belt, shop, rewards, Potion Lab, and config screen.
- **Regression Coverage**:
  - Added real `AtlasResourceLoader` (`atFront: true`) verification across all 21 mod potions plus real Godot viewport mouse-click tab-switching tests in `UnifiedStartupProbe` and `ThingsConfigProbe` for both `v0.111.1` and `v0.114.0`.
