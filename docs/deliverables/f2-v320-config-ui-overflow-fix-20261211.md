# `v3.2.1` 配置页横向溢出修复与 Spine 日志降噪交付（2026-12-11）

> **交付状态**：已完成 F2 实机高优反馈 `dc0b9655`（`v3.2.0` 配置页「常规」开关与右侧按钮整体溢出屏幕右侧）的根因定位、四标签宽度边界加固（卡牌 `5` 列 / 遗物 `4` 列居中自动换行）、非标准 Spine 怪物入场误报警告降噪、`BugFixRegressions`（`groups=14`）与 `UnifiedStartupProbe` 双层宽界回归覆盖、双版本统一包（`v111.1 + v115.0`）构建验收与 `v0.115.0` 隔离实机四联视觉核验。

---

## 一、成品（Finished Artifacts）

![STS2_Things v3.2.1 在 Slay the Spire 2 v0.115.0 隔离实机配置页四联验证](../previews/v321_config_ui_wrap_verify_20261211.png)

> 本轮为原生配置页布局收敛与 Spine 初始化日志降噪，不涉及骨骼动画、着色器或粒子动效变更，采用实机 `1920×1080` 四联截屏定格验证（Tab 0 顶部开关与共享码/一键开关卡片、Tab 0 中部 `5+4` 居中换行模组卡牌、Tab 1 遭遇总缩放与 4 列 Boss 网格、Tab 2 遗物 4 列换行契约与 6 列药水图库）。

### 核心改动文件

| 文件 | 变更内容 |
| --- | --- |
| [`STS2_Things/UI/Config/NThingsSettingsSubmenu.cs`](../../STS2_Things/UI/Config/NThingsSettingsSubmenu.cs) | 新增 `CardsPerRow = 5`、`RelicsPerRow = 4`；将 Tab 0 `CardsRow` 单行 `HBoxContainer` 改为 `VBoxContainer` (`CardsRows`) + 按 5 张分行的居中 `HBoxContainer`（最大行宽 `5×196 + 4×22 = 1,068px ≤ 1,120px`）；同步将 Tab 2 `RelicsGalleryRow` 改为 `RelicsGalleryRows` 按 4 件分行居中（最大行宽 `4×240 + 3×32 = 1,056px ≤ 1,120px`），杜绝未来增卡/增遗物再次撑破 `ContentWidth = 1120f` |
| [`STS2_Things/Visuals/NThingsSpineCreatureVisuals.cs`](../../STS2_Things/Visuals/NThingsSpineCreatureVisuals.cs) | `_Ready()` 仅在缺少必需 `idle_loop` 时触发 `GD.PushWarning`，对其余 7 项通用动作名改为统计 `standardAnimations={present}/8` 记入 `Log.Info`，消除 `TwinAstrolabe` / `EclipseDevourer` 等自定义动画命名怪物每次入场刷出 6–7 条 C# 堆栈警告 |
| [`tools/ThingsConfigProbe/BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs) | 新增第 14 组回归 `VerifyConfigGalleryWrappingBounds`：实例化 `NThingsSettingsSubmenu` 并构建全部 4 个页签，校验 `TabPanel0..3` `GetCombinedMinimumSize().X ≤ 1120f + 1f` 与 `CardsRows`/`RelicsGalleryRows` 行数、单行上限与总数契约 |
| [`tools/UnifiedStartupProbe/UnifiedStartupProbeNode.cs`](../../tools/UnifiedStartupProbe/UnifiedStartupProbeNode.cs) | 在真实 `1920×1080` 鼠标切换四标签回归循环内补充实时布局宽度门禁（`panel.Size.X ≤ 1121f && panel.GetCombinedMinimumSize().X ≤ 1121f`） |
| 版本与发布文件（10 处 + `CHANGELOG.md` + `docs/releases/release-3.2.1.md`） | 版本号同步由 `3.2.0 → 3.2.1`，复用已验证零 `.bptc.ctex` 的 `STS2_Things.pck`（`4,514` 项），输出双版本统一包至 `build/unified/` 与 `dist/v3.2.1/` |

---

## 二、设计、根因与核验（Design & Verification）

### 2.1 根因分析
1. **F2 `dc0b9655`（`v3.2.0` P0 真缺陷）**：`NThingsSettingsSubmenu` 滚动内容列宽约定为 `ContentWidth = 1120f`。`v3.2.0` 新增 4 张原创职业牌使 `ThingsSettingsCatalog.Cards` 由 5 张增至 **9 张**，但 `BuildTab0General()` 仍使用单一不换行 `HBoxContainer`，最小宽度达 `9×196 + 8×22 = 1,940px > 1,120px`，强行拉宽整个 `TabPanel0`，把顶部「配置共享码」「一键全开关」及所有「系统与全局」勾选框全部推至滚动条之外的右屏外部。同构巡检发现 Tab 2 `RelicsGalleryRow` 也为单一 `HBoxContainer`，虽当前 3 件未溢，但扩充遗物即会重演同类问题。
2. **选型原因**：采用 `VBoxContainer` + 居中分块 `HBoxContainer`（而非 `HFlowContainer`），保证 `VBoxContainer.ResetSize()` 在首帧与 `NScrollableContainer.SetContent()` 协同计算确定性最小宽高，并让末行余数（如 `5 + 4` 卡）严格水平居中对称。
3. **Spine 警告刷屏**：`NThingsSpineCreatureVisuals._Ready()` 此前对 8 项通用动画名逐一 `GD.PushWarning`，而 `ThingsTwinAstrolabe` / `ThingsEclipseDevourer` 使用自定义状态机动画名，导致正常战斗反复输出海量警告堆栈。

### 2.2 全链路验证结果

| 验证项 | 目标版本 | 结果 |
| --- | --- | --- |
| 静态源码 / PCK / FMOD 审计（`verify_project.py --pck` / `verify_fmod.py`） | 全仓 + `v115.0` / `v111.1` | **PASS**（零告警） |
| Release 构建 + `BaseLibBridge` + `HarmonyTargetProbe` + `SavedProperty` | `v115.0` & `v111.1` | **0w/0e**，双版 `HarmonyTargetProbe PASS (3.2.1.0)`、双版 `SavedProperty (48 types) PASS` |
| 统一包构建与双版本探测（`build-unified.ps1` / `UnifiedPackageProbe`） | `v111.1` + `v115.0` | **`v111.1` PASS (`529` 模型)** / **`v115.0` PASS (`539` 模型)** |
| `test-things-config.ps1`（含新增第 14 组 `VerifyConfigGalleryWrappingBounds`） | `v111.1` | **PASS**（`BUGFIX_REGRESSIONS_PASS groups=14`，0 错 0 警） |
| `test-unified-startup.ps1`（含真实 `1920×1080` 四标签 `Size.X ≤ 1121f` 校验） | `v111.1` 全量 / `v115.0 -LoadOnly` | **PASS**（`v111.1`: `models=2189`, `UNIFIED_STARTUP_SETTINGS_TABS_PASS`; `v115.0`: `models=2407`） |
| `test-twin-astrolabe.ps1` (`v115.0`) & `test-eclipse-devourer.ps1` (`v111.1`) | 双版本 | **PASS**（`[ThingsSpine] EclipseDevourer: native SpineSprite ready; standardAnimations=6/8`，`0` 条缺失动画警告） |
| `v0.115.0` 隔离实机配置页四联视觉与树几何验收（`effa8ccc93b9`，已关闭 `remaining_pids: []`） | `v0.115.0` (`5b7e59a8`) | **PASS**（`STS2_Things v3.2.1 (v115.0) - 加载成功!`；实测 `CardsRows` 宽 `1120px`、`CardsRow` 5 卡 `x=426..1494`、`CardsRow1` 4 卡居中 `x=535..1385`，全部开关稳居滚动条左侧，零模组报错） |

---

## 三、衍生物与实证留档（Derivatives）

- 四联实机配置页验收图：[`docs/previews/v321_config_ui_wrap_verify_20261211.png`](../previews/v321_config_ui_wrap_verify_20261211.png)
- 双版本统一发布包：`dist/v3.2.1/STS2_Things-3.2.1-unified.zip`、`dist/v3.2.1/SHA256SUMS.txt`
- 同步排查的非缺陷 F2 报告：`e479fbd0`（实为主菜单截屏 + 2 条原版 Godot 提示，零模组报错）、`cd87c64c` / `f947a07e`（均为旧版 `v3.1.1.0` 运行于 `v0.115.0`，已于 `v3.2.0` 解决；`things_lending_vine.png` 右半文本区像素实测 `max_rgb = 4/255` 零白斑）。
