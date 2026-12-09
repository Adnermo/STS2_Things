# 配置页三项新功能交付报告（配置共享码 · 一键开关全内容 · 遭遇总缩放）

- **日期**：`2026-12-08`
- **基线版本**：`STS2_Things v3.0.5`（未改版本号、未改 `SchemaVersion = "5"`、`381` 键与联机 `Protocol = 3`、未覆盖 `build/` / `dist/` / Steam `mods/`）
- **实机验证状态**：双版本（`v114.0` & `v111.1`）隔离构建 **`0` 警告 / `0` 错误**，原生探针 + 真实 Godot 4.5.1 GPU 1080p 中英文交互验证全部 **PASS**。

---

## 1. 成品文件与实机预览

### 核心源码与本地化改动（严格隔离，零新增配置键，零 `#if`）

| 文件 | 变更概述 |
| --- | --- |
| [`STS2_Things/Config/ThingsConfigShareCode.cs`](../../STS2_Things/Config/ThingsConfigShareCode.cs) | 新增配置共享码编解码器（`THINGS1:<base64url>`）：稀疏差异二进制 v1 载荷 + 自动 Deflate 压缩 + IEEE 802.3 CRC32 校验 + 聊天前后缀/多行粘贴回溯提取 + DoS 长度/解压上限 + 未知/未来键优雅跳过 + `LocalOnly` 强制隔离 + 联机锁校验 |
| [`STS2_Things/Config/ThingsModConfig.cs`](../../STS2_Things/Config/ThingsModConfig.cs) | 新增 `GetAllModContentToggleState()`、`SetAllModContentEnabled(bool)`、`GetUniformEncounterStatPercent(out int, out int)`、`SetAllEncounterStatPercent(int, bool)` 及内部安全批处理/解析接口 |
| [`STS2_Things/UI/Config/ThingsSettingsNavigator.cs`](../../STS2_Things/UI/Config/ThingsSettingsNavigator.cs) | 新增双参数本地化格式化 `LocFormatted`、headless 安全剪贴板 `TrySetClipboard`/`TryGetClipboard`、共享原生 `CreateVanillaSlider`（`volume_slider.tscn` + 键盘/手柄步进）、`CreateStyledLineEdit`（`NMegaLineEdit`，v111.1/v114.0 通用）与 `CreateCompactPresetPill` |
| [`STS2_Things/UI/Config/NThingsSettingsSubmenu.cs`](../../STS2_Things/UI/Config/NThingsSettingsSubmenu.cs) | Tab 0 新增 `QuickActionsAndShareCard`（配置共享码 + 一键全开/全关与实时计数徽章）；Tab 1（保持懒构建）新增 `GlobalStatScaleCard`（`50%–300%` 滑块 + 5 档快捷预设 + `恢复 100%` + `自定义 (min%–max%)` 混合态徽章）；全量支持联机锁定态与手机模式尺寸 |
| [`STS2_Things/localization/zhs/settings_ui.json`](../../STS2_Things/localization/zhs/settings_ui.json) | 新增 24 条简体中文配置页键（`THINGS_CFG_SHARE_*` / `THINGS_CFG_BULK_*` / `THINGS_CFG_GLOBAL_STAT_*`），总计 `341` 键 |
| [`STS2_Things/localization/eng/settings_ui.json`](../../STS2_Things/localization/eng/settings_ui.json) | 新增 24 条对应英文配置页键，与 `zhs` 100% 键/占位符对齐（`341/341` 零问题） |
| [`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`](../../tools/ThingsConfigProbe/ThingsConfigProbeNode.cs) | 新增 `VerifyConfigBulkActionsAndShareCode()` 自动化回归套件（覆盖一键全开关、全部 54 项总缩放、共享码全量往返/粘贴解析/损坏校验/前向兼容/联机权限隔离） |
| [`docs/CONFIGURATION.md`](../CONFIGURATION.md) | 同步记录三项新功能规则与 `Schema v5` 说明 |

### 实机 GPU 1080p 渲染总览（中英双语 + 核心状态）

![配置页三项新功能四联实机总览](../previews/config_new_features_overview_20261208.png)

---

## 2. 设计思路与规格约束

### 功能一：配置共享码（`THINGS1:<base64url>`）
- **范围边界**：仅导出/导入 `ThingsModConfig.SyncedEntries` 全部 `379` 项玩法与内容设置；严格排除 `LocalOnly` 硬件偏好（`FeatureMobileModeEnabled`、`FeatureLowPerfModeEnabled`），导入他人配置码绝不覆盖本机触屏或低性能设置。
- **紧凑与安全编码**：
  - 仅编码相对默认值的差异项（默认配置码短至 ~19 字符）；二进制格式为 `[version=1][flags=0][varuint count][keyLen+utf8Key+typeTag+(zigzag varint)]`。
  - 自动对比原始载荷与 `DeflateStream(CompressionLevel.SmallestSize)` 体积取更小者，并附加 4 字节小端 IEEE 802.3 CRC32，输出无 `=` 填充的 Base64URL。
  - 粘贴容错：大小写不敏感定位 `THINGS1:` 前缀，支持忽略换行与空白，并带 16 次空白边界回溯，兼容聊天群中附带前后说明文字的整段粘贴。
  - 安全防线：限制 token ≤ `32,768` 字符、解压 ≤ `256 KiB`、条目 ≤ `4,096`、键长 ≤ `256` 字节，任何校验/格式/版本错误零改动返回；未知未来键或伪造的 `LocalOnly` 键优雅跳过并汇报跳过数。
- **交互体验**：输入框支持回车直接导入；当输入框为空或内容等于刚刚导出的配置码时，点击「导入配置」自动读取剪贴板中的外部配置码，实现单键导入；联机队员仍可点击「生成配置码」导出当前房主生效配置，锁定态下自动禁用导入。

### 功能二：一键开关本模组全内容
- **精准范围（`176` 项内容/玩法开关）**：2 幕（`ActDepthsEnabled`、`ActJourneyEnabled`）+ 10 位 Boss + 44 组遭遇 + 81 个事件 + 6 项卡牌开关（总开关 + 5 职业牌）+ 26 项药水开关（总开关 + 25 药水）+ 3 件涅奥起始遗物 + 3 项扩展玩法（商人猜拳、金币横路、征程战场物件）+ 1 项自定义音乐。
- **防冲突拉起与保留规则**：
  - 点击「一键全关」时，同步清空 `BossOnlyModBosses`、`FeatureGuaranteedDepthsEnabled`、`FeatureGuaranteedJourneyEnabled` 及全部 10 项 `Boss*Forced`，防止 `ResolveConflicts` Pass 2/3 将 Boss 或章节强行重新启用；点击「一键全开」时不篡改这批强制/独占项。
  - 严格保留 `FeatureDefensiveEngineGuardsEnabled`（稳定防崩保护）、2 项 `LocalOnly` 设备模式以及全部 `135` 项 `*WeightPercent` 与 `54` 项 `*StatPercent`。
- **界面状态**：实时显示 `已开启 X / 176` 色彩徽章（全开绿 / 部分金 / 全关红），并在全开/全关或联机锁定时自动置灰对应按钮。

### 功能三：遭遇页全部遭遇总缩放（Tab 1）
- **批量覆盖 + 单卡可微调**：滑块范围 `50%–300%`（步进 `5%`，底层按原版 `NSlider` 要求映射为 `MinValue = 0, MaxValue = 250` 并加 `+50` 偏移），配 `75% / 100% / 125% / 150% / 200%` 快捷预设与 `恢复 100%` 按钮。
- **无新增配置键**：直接批量原子写入现有全部 `54` 项 `*StatPercent`（10 Boss + 44 遭遇），与既有 `MonsterStatScalingHooks`、单卡右键弹窗 `NThingsTuningPopup` 及联机快照无缝协同。
- **混合态反馈**：统一数值时显示对应色标（`100%` 中性、`>100%` 珊瑚红、`<100%` 翠绿）并高亮匹配预设；玩家单独微调某张遭遇卡后自动切换为金色 `自定义 (min%–max%)` / `Custom (min%–max%)` 徽章。
- **零磁盘抖动与延迟存盘**：鼠标拖拽期间仅更新预览，松开时一次性写盘并刷新全部卡片；键盘/手柄微调在失焦、切页、隐藏或关闭时统一落盘。

---

## 3. 自动化测试与验证记录

| 检查项 | 目标版本 | 结果 |
| --- | --- | --- |
| `sts2_localization_audit` (`zhs/settings_ui.json` ↔ `eng/settings_ui.json`) | 双语 `341/341` | **PASS**（`missing=0, extra=0, issues=0`） |
| `python STS2_Things/scripts/verify_project.py` | 全仓源码审计 | **PASS**（零 `CanvasLayer`、零非零 `ZIndex`、零外部库依赖、零 `#if`） |
| 隔离 Release 编译 (`STS2_Things.csproj`) | `v114.0` & `v111.1` | **PASS**（双版均 **`0` 警告 / `0` 错误**） |
| `ThingsConfigProbe`（含新增 `VerifyConfigBulkActionsAndShareCode`） | `v114.0` & `v111.1` | **PASS**（双版均输出 `Config bulk actions & share code: PASS` 与 `Things config probe: PASS`；仅含原版 `PacketWriter` 1024→2048 既有扩容信息日志） |
| `BaseLibBridgeProbe` | `v114.0` | **PASS**（`0w/0e`） |
| `RitsuLibInteropProbe` (`STS2-RitsuLib.Settings.dll`) | `v114.0` | **PASS**（`0w/0e`） |
| 隔离统一包 `UnifiedStartupProbe`（含 `ModManager` + 4 页签真实鼠标点击与懒构建校验） | `v114.0` & `v111.1` | **PASS**（双版 `UNIFIED_STARTUP_SETTINGS_TABS_PASS clicked=1,2,3,0,2`，`0` 错误） |
| 真实 GPU 1920×1080 交互探针（`zhs` 12 步 + `eng` 4 步真实点击与截图） | `v114.0` (`RTX 5070`) | **PASS**（`CONFIG_UI_VERIFY_PASS lang=zhs` & `lang=eng`） |

---

## 4. 动态交互流程预览（12 步实机渲染循环动图）

以下 `.gif` 由真实 Godot 4.5.1 Mono GPU 窗口（`1920×1080`）逐帧点击捕获合成，并已完成解码拼版全 12 帧人工视觉核验（零黑帧、零文字截断/重叠、零调色板残影）：

1. Tab 0 默认态（`176/176`）→ 2. 点击「一键全关」（`0/176`）→ 3. 点击「生成配置码」（`THINGS1:...` + `已生成并复制`）→ 4. 点击「一键全开」（`176/176`）→ 5. 导入 5 项自定义码（`已导入 5 项自定义` + `174/176`）→ 6. 损坏配置码拦截（`配置码校验失败` + 零改动）→ 7. Tab 1 总缩放 `100%` → 8. 预设 `150%` 全 Boss 卡片联动 → 9. 预设 `75%` 全员翠绿联动 → 10. 单卡微调 `自定义 (75%–150%)` → 11. 点击「恢复 100%」→ 12. 联机锁定态（导出仍可用、写操作禁用）。

![配置页三项新功能 12 步实机交互循环动图](../previews/config_new_features_flow_20261208.gif)
