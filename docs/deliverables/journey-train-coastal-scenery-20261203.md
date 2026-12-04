# 第三幕「征程」列车海滨路段 · 杀戮尖塔 2 诡奇魔幻沧海风景重制（V2.1 单景稀有航程）

- **日期**：2026-12-03（V2 画风重制 + V2.1 单槽位稀有航程调度）
- **适用范围**：第三幕「征程（Journey）」列车海滨路段（`TrainBackdropTheme.SparklingBlueSea`）全部**完好车厢**（`journey_train_intact` 及所有继承海滨客车遭遇）与**破损车厢**（`journey_train_ruined`），含运行时 `NJourneyTrainBackground.SetTheme(TrainBackdropTheme.SparklingBlueSea)` 动态切换。
- **未改动范围**：`things_sun_and_moon_boss_encounter` 保持独立日月海景着色器不变；未改版本号、未覆盖 Steam `mods/` 目录。

---

## 一、成品预览（原生 Godot 4.5.1 · 1080p 4 人实机渲染）

### 1. 单景主视觉静帧（破损车厢 & 完好车厢，同屏仅 1 处奇观）

![破损车厢海滨主视觉](../previews/journey-train-coastal-hero.png)

![完好车厢海滨主视觉](../previews/journey-train-coastal-intact-hero.png)

### 2. 1:1 实速单景慢移循环预览（96 帧 / 20 FPS）

![破损车厢海景动态预览 GIF](../previews/journey-train-coastal-ruined.gif)

![完好车厢海景动态预览 GIF](../previews/journey-train-coastal-intact.gif)

### 3. 单景多路段与纯海面留白对照总览（完好 vs 破损车厢）

![单景多路段与纯海面留白总览](../previews/journey-train-coastal-stops-sheet.png)

---

## 二、V2.1 单槽位稀有航程调度与画风要点

1. **纯正《杀戮尖塔 2》诡奇魔幻画风**：
   - 全程对照原版 `STS2-V111` 场景与事件（`Glory`、`Underdocks`、`Drowning Beacon`、`Sunken Statue`、`Stone of All Time`、`Doors of Light and Dark`、`Ceremonial Beast`、`Vantom`）绘制 11 处**100% 无线哑光水粉硬切面**海上奇观，零黑描边、零蒸汽帆船/木桩/石桥。
   - 海天调性收束为与暗木/破损车厢融合的**深海星靛 → 雾霭天青 → 珠灰海雾**波光蓝海，辅以极微弱白昼幻星与淡日星环；幽绿裂纹火光、暗紫双界裂隙与苍白星辉可穿透海雾并在水面投下彩色波纹倒影。
2. **着色器级「单槽位稀有航程调度（Single-Slot Rare Voyage）」**：
   - 彻底取消三层独立并排循环，改由 `train_ocean_backdrop.gdshader` 中的 `composite_rare_coastal_wonder` 按 `179.6` 路程单位（`ScrollSpeed = 1.0` 下完整轮播 **10.69 分钟**）串行调度全部 11 处奇观（按「中海 → 远景 → 远海」交错排布）。
   - **数学级保证同屏至多出现 1 处奇观（0 或 1，绝不出现 2 个及以上）**：即使在 `21:9` / `32:15` 超宽屏下，每处奇观也必须从屏幕右侧外（`center_x = 1.08`）匀速缓移至左侧完全出屏（`-0.08`）并经历纯海面留白后，下一处奇观才会出现。
   - **每两处奇观之间自带充裕纯海面留白**：在 `16:9` 视口下每段空海间隔约 **`20.4–22.9` 秒**（破损车厢开阔窗口约 **`27.7–31.4` 秒**），保留大片宁静的波光蓝海与远距呼吸感。
   - **跨楼层联机确定性起始航段**：[NJourneyTrainBackground.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyTrainBackground.cs) 按 `RunState.Rng.Seed + TotalFloor` 确定性选取本场战斗的起始航段（开局先保留一段平静空海，再缓缓驶入该层对应的单处奇观），联机两端完全同步。

| 深度层级 | 贴图资源（`6144×384` · Mipmap） | 纵向区间（`UV.y`） | 单景穿屏耗时（`16:9` / 破损） | 1080p 移速 | 大气雾化（顶→底） |
| --- | --- | --- | --- | --- | --- |
| **Layer 0 · 远景巨构（4 处）** | `journey_train_coastal_horizon.png` | `0.056 .. 0.228` | ~49.5 秒 / ~39.3 秒 | `~44.0 px/s` | `0.36 .. 0.68`（+ 底座溶雾） |
| **Layer 1 · 中海奇观（4 处）** | `journey_train_coastal_mid.png` | `0.114 .. 0.292` | ~33.8 秒 / ~26.8 秒 | `~63.4 px/s` | `0.18 .. 0.38` |
| **Layer 2 · 远海孤遗（3 处）** | `journey_train_coastal_near.png` | `0.184 .. 0.348` | ~23.0 秒 / ~18.0 秒 | `~89.1 px/s` | `0.08 .. 0.20` |

---

## 三、11 处交错轮播航程顺序与衍生图板

![三层贴图条与 11 处原画衍生图板](../previews/journey-train-coastal-derivatives.png)

轮播顺序（`179.6` 路程单位 / `641.4s`）：
`[0] 倒悬黑曜石方尖碑 (中海)` → `[1] 沉海蒙面古神巨像 (远景)` → `[2] 破海古神石手 (远海)` → `[3] 海上双界裂隙之门 (中海)` → `[4] 断绝浮空尖塔与裂环 (远景)` → `[5] 沉海三眼幽火石龛 (远海)` → `[6] 倾沉空眼灯塔 (中海)` → `[7] 深渊孔洞骨穹巨塔 (远景)` → `[8] 浮空裂纹秘石多面体 (远海)` → `[9] 沉海螺旋符文石阵 (中海)` → `[10] 碎裂悬空星穹巨石 (远景)`。

---

## 四、修改文件与构建验证记录

- **核心修改文件**：
  - `shaders/backgrounds/train_ocean_backdrop.gdshader`（单槽位稀有航程调度、严格水平裁切防邻景串入、诡奇沧海氛围与彩色超自然倒影）
  - `STS2_Things/Visuals/NJourneyTrainBackground.cs`（`coastal_voyage_offset` 联机确定性跨楼层航段绑定）
  - `images/rooms/journey_train/journey_train_coastal_{horizon,mid,near}.png`（`6144×384` RGBA Mipmap 贴图条）
  - `source_assets/backgrounds/journey_train/coastal_v2_*_raw.jpg`（11 张双色幕原画归档）
  - `tools/JourneyTrainBuilder/build_coastal_scenery_assets.py` & `pack_coastal_deliverables.py`
  - `tools/JourneyCorridorPreviewProbe/DepthsProbeNode.cs`（单景四路段 + 纯海面留白帧 + 1:1 实速 96 帧动画）

| 验收项 | 命令 / 工具 | 结果 |
| --- | --- | --- |
| 源码审计 | `sts2_workflow_start(workflow="verify_source")` | **PASS**（exit code `0`，0 错误 0 警告） |
| v114.0 完整构建与 PCK 契约 | `scripts/build.ps1 -TargetVersion v114.0` | **PASS**（0 警告 0 错误，PCK 资产契约 PASS，Harmony 目标探测 PASS） |
| 原生 Godot 4.5.1 海滨探针 | `scripts/test-journey-train.ps1 -TargetVersion v114.0 -OnlyCoastal -OutputDir build/journey-train-coastal-v2-preview` | **PASS**（**255 项断言全部通过**，0 stderr；1080p 4 人实测：完好 `3.41 ms/frame`，破损 `3.28 ms/frame`） |
| 视觉与动图核验 | 人工逐张复核单景静帧、纯海面留白帧、多路段总览矩阵及 GIF 解码抽帧板 | **PASS**（确认同屏严格 ≤ 1 处奇观、空海间隔彻底无景、完好/破损构图与 4 人可读性俱佳） |

> **边界说明**：构建产物已更新于 `STS2_Things/build/v114.0/`（`STS2_Things.dll` 与 `STS2_Things.pck`）；本次未修改版本号，未覆盖写入 Steam `mods/` 目录，也未启动实机游戏客户端或执行联机对局测试。
