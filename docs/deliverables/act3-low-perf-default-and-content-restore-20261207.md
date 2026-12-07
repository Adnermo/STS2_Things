# 第三幕「低性能模式」默认开启与零回读演出补回交付（`v3.0.4`）

- **日期**：2026-12-07
- **版本**：`STS2_Things v3.0.4`（`SchemaVersion 4 → 5`，`LocalOnly: true` / `SyncedEntries = 379` / `Protocol = 3` 零联机开销）
- **预览对照板**：![低性能模式实机对照](../previews/act3-lowperf-v304-compare-20261207.png)

## 1. 核心变更总览

1. **默认开启 + `SchemaVersion 4 → 5` 一次性迁移**（`ThingsModConfig.cs`、`NThingsSettingsSubmenu.cs`、`localization/{zhs,eng}/settings_ui.json`、`docs/CONFIGURATION.md`）：
   - `FeatureLowPerfModeEnabled` 默认值 `false → true`，热缓存 `_lowPerfModeEnabled = true`；
   - `Load()` 读取旧档版本号 `< 5`（含 `v3.0.0–v3.0.3` 已落盘 `"FeatureLowPerfModeEnabled": "False"`）时一次性迁移为 `true` 并落盘 `"SchemaVersion": "5"`；
   - `SchemaVersion >= 5` 下玩家手动保存的 `"False"` 严格保留（含完整重读验证）。
2. **零 `BackBufferCopy` ASCII CRT 外框与消磁冲击波**（`NAsciiCrtLowPerfFrameOverlay.cs`、`shaders/vfx/ascii_crt_frame_lowperf.gdshader`、`NAsciiTheatreStage.cs`、`NJourneyCorridorBackground.cs`）：
   - 普通 `Control` + 顶左锚点 `ColorRect`（零 `BackBufferCopy`、零 `CanvasLayer`、零 `hint_screen_texture`、零 `pow()` / 反向 `smoothstep`、零 Godot 锚点警告），层级 `ZAsRelative=true, ZIndex=-2`（独立预览 `20`），对齐 `v3.0.3` 单层合同；
   - 保留 Trinitron 曜石双倒角圆弧外框、青/金切边、玻璃反光、柔暗角、扫描线、滚动刷新带与响应式青/品红双色径向消磁波纹（`NAsciiCrtScreenOverlay.TriggerActiveDegauss` 自动转发）；
   - 修复 `AsciiImaginationForm.cs`、`ThingsImaginationBeast.cs` 与 `ThingsImaginationBeastBossEncounter.cs` 在低性能下预载 `ascii_crt_screen_postfx.gdshader` 的泄漏。
3. **桌面低性能 8 态完整死亡闪回 + 流式贴图淘汰**（`NImaginationDeathController.cs`、`NJourneyCorridorBackground.cs`）：
   - 非移动硬件（`!IsMobileHardware()`）低性能模式恢复完整 8 态（星夜击杀 9 态）死亡闪回，每拍与收尾调用 `EvictLowPerfStyleTexturesExcept(...)`（不释放共享 Godot 贴图）叠加骨骼贴图流式淘汰；
   - 真实移动硬件使用 `BuildLowPerfFlashbackSequence` 按已访形态逆序闪回（`2..9` 态，零额外显存），配套 `BuildLowPerfBeatDurations(beatCount)` 精确归一化至 `FlashbackEndSec - HitstopEndSec`（`2.22s`）。
4. **休整室零回读暖流微光**（`shaders/vfx/journey_rest_site_heat_haze_lowperf.gdshader`、`JourneyRestSiteLayoutPatch.cs`）：
   - 保留 `heat_strength` / `time_sec` uniform，4.0s 无缝循环 `blend_add` 暖流微光，替代原直接隐藏 `BrazierHeatHaze`。
5. **ASCII 舞台细节、施法涌动高光与粒子密度回调**：
   - 桌面低性能恢复吊灯/壁灯冠羽光晕、踢脚线波纹（低 bloom 禁用 `DrawStringOutline`）、旋转星盘 `'·'` 刻度点、双色青/品红受击残影；代码雨 `12→16 Hz`、攻击 VFX `15→20 Hz`（移动硬件维持 `12/15 Hz`）；
   - `imagination_beast_doodle_lowperf.gdshader` 为模式 `1/2/4/5` 增加零额外采样 `paint_surge` 高光；
   - 桌面低性能粒子保留率抬升至 `0.52–0.65×`（长廊微尘 `44→26→44`、`JourneyRestSite 0.65×`、`SunAndMoon 0.60×`、`JourneyTrain 0.55×`、`NMeltingCardOverlay 0.52×` 保持 `380×500` 透明烧孔、`NAflameCardOverlay 0.52×`、`NScribbledCardOverlay 0.55×`）。

## 2. 验证结果

- `verify_project.py` / `verify_fmod.py` / `verify_pck.gd`：`PASS`（PCK `4,400` 项 `savepack`、`0` `.bptc.ctex`、`17 *_lowperf + 2 *_mobile` 着色器）。
- 双版本编译：`v114.0`（`0w/0e`，`7,290,368 B`）、`v111.1`（`0w/0e`，`7,241,728 B`）、统一引导 `STS2_Things.dll`（`0w/0e`，`14,549,504 B`），双版 `SavedProperty (47)` / `Harmony (3.0.4.0)` / `UnifiedPackageProbe` 全绿。
- 探针矩阵：
  - `ThingsConfigProbe`（含 `v4→v5` 迁移与 `v5` 手动 `"False"` 保留）：`PASS`（`Multiplayer config: PASS`、`BUGFIX_REGRESSIONS_PASS groups=11`）
  - `BaseLibBridgeProbe`（含 `SchemaVersion=5` 与更新 `10/10 · 44/44 · 81/81` 计数）：`PASS`
  - `RitsuLibInteropProbe`：`PASS`
  - `JourneyRestSiteProbe`（`v114.0` Vulkan 1.4 Forward+）：`PASS (1864 assertions)`
  - `ImaginationBeast` 动作回归（`v114.0` & `v111.1`）：双 `PASS`
  - `ImaginationBeast -MobilePreview`：`PASS`（8 世界 + 径向波 + 零 `BackBufferCopy` `NAsciiCrtLowPerfFrameOverlay` + `scribbled_rim`）
  - `CaveGodProbe --act3-lowperf-compare`：`PASS`（**`19/19` 轻量着色器** `0` 非有限像素、`motes=44→26→44`、`0` 错误、`0` 锚点警告，燃蚀透明洞 `(0.08,0.72,0.88)` 保留）
  - `ImaginationBeast -DeathPreview`：`PASS`（`89` 帧标准 + 桌面低性能完整 8 态/7 拍流式淘汰）
  - `SunAndMoon`：`PASS`；`JourneyTrain -SkipAnimations`：`PASS (111 assertions)`；`UnifiedStartupProbe`（`v114.0` & `v111.1`）：双 `PASS`。
