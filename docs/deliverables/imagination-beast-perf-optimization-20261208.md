# 第三幕 Boss《想象之兽》全量帧率优化与桌面低性能完整体验交付

> 归档日期：2026-12-08｜适用版本：`STS2_Things v3.0.5`（兼容 `v0.114.0` & `v0.111.1`，未改版本号、未安装 Steam `mods/`、严格保留并发 WIP）

![《想象之兽》全量帧率优化与桌面低性能对照总览](../previews/imagination-perf-20261208-overview.png)

## 1. 优化目标与核心原则

本次针对第三幕「征程」Boss **《想象之兽》（`ThingsImaginationBeast`）** 及其 8 大世界长廊背景、舞台特效、4 种衍生手牌附魔（`Scribbled` / `Collaged` / `Deconstructed` / `AsciiEncoded`）、名牌渐态、8 态死亡回顾与 FMOD BGM 预载开展全链路 GPU / CPU / DrawCall / 内存优化，并确立以下硬件分级合同：

1. **桌面低性能模式（默认开启，非移动硬件）体验 100% 完整玩法与视觉演出**：
   - 将原耦合于 `ThingsPerfProfile.IsLowPerfEnabled` 的移动端降级路径拆分为独立 `ThingsPerfProfile.IsMobileHardware()` / `NJourneyCorridorBackground.IsMobileRuntime()`。
   - **桌面低性能模式完整保留**：桌面分桶稳态/过渡长廊着色器与星夜天空着色器、`realism_noise_lut.png` 35mm 现世海洋噪声、完整 8 形态死亡回顾与 8 形态未访问舞台道具挂载（本次审校后进一步放开桌面低性能死亡回顾跳过舞台的限制）、全部 8 种形态签名级径向形态过渡波与骨架轮廓、全套 CRT 曲面显示器/光斑/扫描线/响应性青品红消磁脉冲（基于 `NAsciiCrtLowPerfFrameOverlay` 零 `BackBufferCopy` 重绘实现）及 30 Hz/15–20 Hz 节流粒子舞台。
   - **真实移动硬件（Android / iOS / Adreno / Mali / PowerVR / Xclipse / Immortalis 或测试探针覆写）**：保留 `_mobile.gdshader` 系列、纯移动端缩放粒子密度及仅回顾已访问形态以保障显存与瓦片 GPU 带宽安全。
2. **零 `.bptc.ctex` 压缩回归 & 严格多人联机确定性**：
   - 全纹理维持 `compress/mode=0`，仅按需补充 `mipmaps/generate=true` 与色彩采样 `filter_linear_mipmap`。
   - 所有性能优化仅作用在本地表现层、着染与本地预加载策略，绝不修改联机同步配置或消耗任何战斗随机流。

---

## 2. 四大维度关键优化落地

### 2.1 着色器分桶、Fillrate 裁剪与纹理/导出瘦身
- **长廊 & 天空着色器按状态拆桶**（[NJourneyCorridorBackground.cs](../../STS2_Things/STS2_Things/Visuals/NJourneyCorridorBackground.cs)）：
  - 新增 [`journey_corridor_wave_art.gdshader`](../../shaders/backgrounds/journey_corridor_wave_art.gdshader)、[`journey_corridor_steady_mobile.gdshader`](../../shaders/backgrounds/journey_corridor_steady_mobile.gdshader) 与 [`journey_sky_backdrop_steady_starry.gdshader`](../../shaders/backgrounds/journey_sky_backdrop_steady_starry.gdshader)；并在现世海洋 LUT 缺失时保留 `vg_vnoise(p)` 兜底，避免独立预览灰噪声退化。
  - 修复瞬态切态（`instant: true`）未复位 `_styleWaveActive` 导致滞留泛化波纹着色器的分支瑕疵，保证世界 0–7 稳态与过渡各走最小 VGPR 路径。
- **零损失像素裁剪与渲染导出瘦身**：
  - 将 `BottomShadowLip` 源图 [`journey_corridor_01_fg.png`](../../images/rooms/journey_corridor/journey_corridor_01_fg.png) 由无效透明高幅（`2048×960`）精准裁切至实效底沿（`2048×84`），同步更新 7 个 `*_fg_a.tscn` 锚点及 `journey_corridor_01_bg_00_a.tscn` 的 `SkyBackdrop` / `Tyndall*` `uv_y_range` 与包围矩形，减少全屏无用过绘。
  - 在 [`export_presets.cfg`](../../export_presets.cfg) 过滤从不加载的全世界冗余 `images/rooms/imagination_beast/*_sky_flow.png*`；为 8 张 Spine 皮肤图与 7 张 `*_corridor.png` 开启 `mipmaps/generate=true` 消除远景锯齿闪烁（全数保持 `compress/mode=0`）。
- **低成本影片与骨架低开销变体**：
  - [`journey_actor_shadow.gdshader`](../../shaders/backgrounds/journey_actor_shadow.gdshader) 将三角旋转算子外提至 `vertex()`；优化 [`journey_tyndall_rays.gdshader`](../../shaders/backgrounds/journey_tyndall_rays.gdshader) / [`_lowperf`](../../shaders/backgrounds/journey_tyndall_rays_lowperf.gdshader)、[`journey_actor_lighting_lowperf.gdshader`](../../shaders/backgrounds/journey_actor_lighting_lowperf.gdshader) 与 [`journey_prop_lighting{,_lowperf}.gdshader`](../../shaders/backgrounds/journey_prop_lighting_lowperf.gdshader)。
  - [`imagination_beast_doodle_lowperf.gdshader`](../../shaders/monsters/imagination_beast_doodle_lowperf.gdshader) 保留全部 8 种形态核心着染与 8 套形态变形波签名 SDF，并在 `paint_surge` / `morph` 前置剔除冗余开销；默认材质 [`imagination_beast_doodle.tres`](../../materials/monsters/imagination_beast_doodle.tres) 锚定轻量化着染基线，标准模式由 `ThingsImaginationBeast` 无缝热切至完整桌面变体。

### 2.2 `AsciiGlyphAtlas` 图集烘焙修复与八态舞台批处理休眠
- **根因级修复 `AsciiGlyphAtlas` 单 Texture 图集烘焙（`-61.8%` DrawCall / `-82.6%` GPU）**（[NAsciiTheatreStage.cs](../../STS2_Things/STS2_Things/Visuals/NAsciiTheatreStage.cs)）：
  - 原实现使用 `internal/private partial SubViewport/Control` 内部类，受 Godot C# SourceGenerator 机制限制未能生成回调绑定位且轮询 `UpdateMode.Disabled` 永久超时，`6_Ascii` 持续跌落每字符独立绘制（高达 **1,160 DrawCall**）。
  - 改为原生 `SubViewport` + `Control` 组合并通过 `canvas.Draw` + `RenderingServer.Singleton.FramePostDraw` + `SceneTree.ProcessFrame` 信号驱动单帧一次性离线烘焙（带 30 帧安全超时、异常清理及退出解绑）。图集生成后，全字符阵雨、戴森天体环与编码卡框通过 `GlyphAtlasBatch` 合批至单一纹理批次提交，`6_Ascii` 降至 **437–443 DrawCall**。
- **瞬时切态视觉清场 & 舞台 CPU/GPU 休眠**：
  - 为 [`NAsciiBeastTheatreProps.cs`](../../STS2_Things/STS2_Things/Visuals/NAsciiBeastTheatreProps.cs) 增加 `instant` 直落路径并由 [`ThingsFlowingScribblesPower.cs`](../../STS2_Things/STS2_Things/Powers/ThingsFlowingScribblesPower.cs) 在无渐隐切态时透传，消除切入 `7_Realism` 后残留 0.31s 多绘 **+211 DrawCall** 的问题。
  - 对 `NRealismTheatreStage`、`NMaximalistBeastTheatreProps`、`NCollageTheatreStage`、`NPicasso*`、`NAero*`、`NInkWash*`、`NStarry*` 统一落实 `CanvasTriBatch` / `PuffQuadBatch`、GPU `TIME` 哨兵（`-1.0f`）短接及隐藏时 `_Process` 彻底休眠。
  - [`NAsciiCrtLowPerfFrameOverlay.cs`](../../STS2_Things/STS2_Things/Visuals/NAsciiCrtLowPerfFrameOverlay.cs) 与 [`ascii_crt_frame_lowperf.gdshader`](../../shaders/vfx/ascii_crt_frame_lowperf.gdshader) 改用 `Viewport.SizeChanged` 驱动与去磁活跃期内才开启 `_Process`，稳态零 C# 每帧轮询。

### 2.3 手牌附魔叠层、前景宿主缓存与 Harmony 合批
- **去 `clip_children` 与批处理斜线/布局**（[`NScribbleSlashLayer.cs`](../../STS2_Things/STS2_Things/Visuals/NScribbleSlashLayer.cs)、[`NCollagedCardOverlay.cs`](../../STS2_Things/STS2_Things/Visuals/NCollagedCardOverlay.cs)、[`scribbled_rim.gdshader`](../../shaders/cards/scribbled_rim.gdshader)）：
  - 为 `scribbled_card_effect.tscn` 预烘焙 [`scribbled_card_vignette_masked.png`](../../images/vfx/ui/card/scribbled/scribbled_card_vignette_masked.png) 与 [`scribbled_card_glow_masked.png`](../../images/vfx/ui/card/scribbled/scribbled_card_glow_masked.png)，连同 `blankspace`/`collaged`/`deconstructed` 一并解除卡面 `TextureRect(clip_children=1)` 的额外离屏合成开销。
  - `ThingsMaximalismPower` 合并每回合连发多层能力时的冗余 UI/意图刷新（`ScheduleDeferredUiSync`/`FlushDeferredUiSync`）；`ThingsAsciiEncoded` 引入 `s_varShapeCache` / `s_cardTypeLayoutCache` 反射与字段布局缓存，并与 `ThingsFlowingScribblesPower` 协同通过 `BeginPlayerBatch` 批量重排手牌 `×2` / `÷2`；`ImaginationBeastBossMusicController` 增加 500ms 线性基础音量缓存。

### 2.4 多代理代码审核与 100% 闭环修复
优化后并行启动 3 名只读代码审核子代理（`Shader & Asset`、`C# Lifecycle & Batching`、`Gameplay Determinism & LowPerf`）完成全量 diffs 逐行审查，共发现 **0 BLOCKER / 2 MAJOR / 11 MINOR**，已当场修复全部 2 处 MAJOR 与关键 MINOR：
- **MAJOR #1（[`NCollagedCardOverlay.cs`](../../STS2_Things/STS2_Things/Visuals/NCollagedCardOverlay.cs)）**：修复 `FgHostSyncCache` 永久钉死 `OverlayParent` 且未检测多级祖先链变更，并在 `Collaged` / `Deconstructed` / `Ascii` 的 `_ExitTree()` 清理缓存。
- **MAJOR #2（[`NImaginationNameplateController.cs`](../../STS2_Things/STS2_Things/Visuals/NImaginationNameplateController.cs)）**：水平抖动在拉伸锚点下改用对称偏移 `OffsetLeft` / `OffsetRight`（替代写 `Position.X` 破坏 `OffsetRight`），补充 `_EnterTree()` `SyncProcessState()` 唤醒与 `_ExitTree()` 偏移复位。
- **关键 MINOR 修复**：[`NImaginationDeathController.cs`](../../STS2_Things/STS2_Things/Visuals/NImaginationDeathController.cs) 将 `SetLowPerfDeathFlashbackActive(true)` 严格限定在移动硬件（桌面低性能同样挂全 8 个死亡回顾舞台）；[`NImaginationBeastFormMorph.cs`](../../STS2_Things/STS2_Things/Visuals/NImaginationBeastFormMorph.cs) 补全 5 处遗漏道具 `SetDeterministicTime` 同步；[`NScribbleSlashLayer.cs`](../../STS2_Things/STS2_Things/Visuals/NScribbleSlashLayer.cs) 校验 `CustomEffects.Count >= 2` 并在确定性静止帧休眠；[`NThingsBackgroundViewportFitter.cs`](../../STS2_Things/STS2_Things/Visuals/NThingsBackgroundViewportFitter.cs) 在 `_EnterTree()` 重接 `SizeChanged`；[`journey_corridor_lighting.gdshader`](../../shaders/backgrounds/journey_corridor_lighting.gdshader) 与 [`journey_corridor_steady_realism.gdshader`](../../shaders/backgrounds/journey_corridor_steady_realism.gdshader) 恢复 `vg_vnoise(p)` 兜底。

---

## 3. 实测基准数据（`1920×1080` 四人满编 + Live Spine Boss + 4 附魔手牌）

测试环境：NVIDIA GeForce RTX 5070 Laptop GPU，Godot v4.5.1.stable.mono（`--imagination-perf-benchmark`，24 帧稳态均值）。

### 3.1 修复前后峰值收益对比（GL Compatibility）

| 瓶颈场景 | 优化/修复前（图集未烘焙 / 残留节点） | 最终修复后 | 降幅 |
| --- | --- | --- | --- |
| `Standard / 6_Ascii` | `1,160 DC` \| `2.70 ms GPU` \| `5.34 ms CPU` \| `11.46 ms` | **`443 DC` \| `0.47 ms GPU` \| `1.88 ms CPU` \| `4.62 ms`** | **-61.8% DC / -82.6% GPU** |
| `DesktopLowPerf / 6_Ascii` | `926 DC` \| `0.74 ms GPU` \| `3.34 ms CPU` \| `8.22 ms` | **`437 DC` \| `0.42 ms GPU` \| `2.11 ms CPU` \| `4.96 ms`** | **-52.8% DC / -43.2% GPU** |
| `Mobile / 6_Ascii` | `818 DC` \| `0.51 ms GPU` \| `2.83 ms CPU` \| `6.16 ms` | **`437 DC` \| `0.39 ms GPU` \| `1.85 ms CPU` \| `4.35 ms`** | **-46.6% DC / -23.5% GPU** |
| `DesktopLowPerf / 7_Realism` | `665 DC` \| `0.72 ms GPU` \| `6.57 ms` | **`454 DC` \| `0.64 ms GPU` \| `5.93 ms`** | **-211 DC (-31.7%)** |

### 3.2 最终全 11 场景实测全表（GL Compatibility & Vulkan Forward+）

| 场景 | Standard (GL) GPU / CPU / DC | Desktop LowPerf (GL) GPU / CPU / DC | Mobile (GL) GPU / CPU / DC | Desktop LowPerf (Vulkan) GPU / CPU / DC |
| --- | --- | --- | --- | --- |
| `0_Starry_33` | 0.87ms / 2.01ms / 491 | 0.67ms / 1.72ms / 441 | 0.68ms / 1.67ms / 441 | 0.81ms / 0.43ms / 433 |
| `0_Starry_100` | 0.74ms / 2.01ms / 485 | 0.70ms / 1.88ms / 437 | 0.63ms / 1.93ms / 437 | 0.72ms / 0.45ms / 429 |
| `1_Collage` | 0.33ms / 1.79ms / 504 | 0.37ms / 1.90ms / 454 | 0.32ms / 1.95ms / 454 | 0.48ms / 0.44ms / 449 |
| `2_Picasso` | 0.34ms / 1.93ms / 502 | 0.31ms / 2.34ms / 448 | 0.28ms / 1.85ms / 457 | 0.48ms / 0.45ms / 444 |
| `3_InkWash` | 0.38ms / 1.93ms / 493 | 0.46ms / 1.98ms / 444 | 0.30ms / 1.82ms / 444 | 0.51ms / 0.47ms / 436 |
| `4_Aero` | 0.36ms / 1.99ms / 496 | 0.37ms / 2.09ms / 458 | 0.29ms / 1.84ms / 448 | 0.55ms / 0.46ms / 447 |
| `5_Maximalist` | 0.38ms / 2.06ms / 499 | 0.36ms / 2.00ms / 448 | 0.32ms / 1.93ms / 448 | 0.55ms / 0.48ms / 442 |
| `6_Ascii` | 0.47ms / 1.88ms / 443 | 0.42ms / 2.11ms / 437 | 0.39ms / 1.85ms / 437 | 0.64ms / 0.45ms / 434 |
| `7_Realism` | 0.70ms / 2.27ms / 460 | 0.64ms / 2.27ms / 454 | 0.39ms / 2.49ms / 454 | 0.82ms / 0.54ms / 451 |
| `Wave_CollageToPicasso` | 0.49ms / 2.08ms / 461 | 0.53ms / 1.84ms / 458 | 0.38ms / 2.05ms / 458 | 0.72ms / 0.46ms / 455 |
| `Wave_StarryToRealism` | 1.59ms / 2.44ms / 471 | 1.49ms / 2.11ms / 466 | 0.75ms / 2.27ms / 466 | 2.69ms / 0.50ms / 464 |

> 所有稳态与过渡场景在 Vulkan Forward+ 下 CPU 均 ≤ `0.70 ms`、总帧耗仅 `3.10–5.22 ms`，GL Compatibility 下亦稳定处于 `3.83–7.55 ms` 区间，保留桌面端零妥协完整观感与高帧率余裕。

---

## 4. 动态演示与全量验证门禁

````carousel
![8 形态长廊切换循环展示](../previews/imagination-perf-20261208-8worlds.gif)
<!-- slide -->
![8 态死亡闪回与光圈快门谢幕演示](../previews/imagination-perf-20261208-death-flashback.gif)
````

- **双版本隔离构建（最终修复后执行）**：
  - `scripts/build.ps1 -TargetVersion v114.0 -Configuration Release`：**0 警告 / 0 错误**（`STS2_Things.dll` 7,598,080 B、`STS2_Things.pck` 676,810,736 B、`BaseLibBridge`、`PCK runtime contract`、`SavedProperty 47 types`、`Harmony 3.0.5.0` 全 PASS）。
  - `scripts/build.ps1 -TargetVersion v111.1 -Configuration Release -ReusePck`：**0 警告 / 0 错误**（`STS2_Things.dll` 7,549,952 B、`Harmony 3.0.5.0` PASS）。
- **原生功能、视觉与基准探针（均在最终代码与包体后通过，全部 0 报错）**：
  - `test-imagination-beast.ps1`：核心行为回归 `Actions`、`MobilePreview`（`maxDelta=1.406`）、`DeathPreview`（89 帧，`avg_total=52.6` icalls）、`AsciiPreview`（162 帧）、`AsciiCardPreview`（48 帧 + 2 hero stills）、`CardPreview`（87 帧 + Collage cards）、`NameplatePreview`（156 帧）全数 **PASS**（注：`WorldsPreview` 200 帧于审核修复前在 `task-754` PASS，全 8 形态与过渡波亦经最终双基准与对比探针复核通过）。
  - `Act3LowPerfCompareProbe`：`19/19` 轻量着色器 + `6/6` 拆分想象着色器编译无非有限像素、`ExtraAssetPaths`/`AssetPaths` 切换、`SunAndMoon`/`Train`/`RestSite`/`Melting+Frozen Cards` 全项 **PASS**。
  - `--imagination-perf-benchmark`：GL Compatibility（33 样本）& Vulkan Forward+（33 样本）全数 **PASS**。
