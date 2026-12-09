# 第三幕「征程」全其余场景、Boss、休整处与手牌特效帧率优化交付

> 归档日期：2026-12-08｜适用版本：`STS2_Things v3.0.5`（兼容 `v0.114.0` & `v0.111.1`，未改版本号、未安装 Steam `mods/`、严格保留并发 WIP）

![第三幕「征程」全其余场景与手牌特效标准 vs 桌面低性能对比总览](../previews/act3-other-perf-20261208-overview.png)

## 1. 优化目标与硬件分级契约

继第三幕 Boss《想象之兽》专项全链路优化之后，本次对第三幕「征程」**全部其余场景、非想象之兽遭遇、双休整处、铁路地图/横路与手牌附魔 VFX** 实施全量 GPU / CPU / DrawCall / 纹理采样优化，同时严守以下原则：

1. **桌面低性能模式（`FeatureLowPerfModeEnabled = true`，默认开启）体验 100% 完整视觉内容**：
   - 通过独立 `ThingsPerfProfile.IsMobileHardware()` 与着色器 `uniform float mobile_mode` 区分真实移动瓦片 GPU 与桌面 GPU：桌面低性能仅以等价轻量化算子替换高 VGPR/多 tap 计算并削减冗余像素过绘，**完整保留**：
     - 海滨车站休整处 [`SteppedFireAdd1`](../../STS2_Things/STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs#L710-L714) 火焰叠加层与 `BrazierHeatHaze` 暖流微光；
     - 长廊/列车 全部 `TyndallShaftsBack` / `TyndallFrontVeil` / `TrainTyndallRaysBack` / `TrainTyndallRaysFront` 体积丁达尔光束；
     - 海滨列车 & 日与月 海面双层钻石级闪烁星芒（`sp2` / `ecl_sparkles`）、浪峰碎沫花边、月表 3-tap 陨石坑立体浮雕与方向云冠亮边；
     - 全套燃烧真镂空孔洞（`380×500` SubViewport 实时同步背景）与 per-card 独立溶解消散。
   - **真实移动硬件 / 探针显式移动端覆写**：启用 `mobile_mode >= 0.5` 进一步关闭次级碎斑/高次采样与 `SteppedFireAdd1`，保证移动端带宽安全。
2. **严守原版契约与联机确定性**：
   - 全部贴图维持 `compress/mode=0`（零 `.bptc.ctex` / VRAM 压缩回归）；
   - 海滨宝箱全部 7 张 [`trunk_*.png`](../../images/rooms/journey_rail_treasure/) 严格保持 `1218×804` 原样尺寸（由着色器外接局部矩形合批）；
   - 双休整处严禁添加 `BackBufferCopy`；全局禁止 `z_as_relative = false` 配 `z_index >= 0`；
   - `ThingsPerfProfile` 严格标定 `LocalOnly`，零改动 RNG、伤害、卡牌判定或联机校验和。

---

## 2. 四大领域全量优化方案落地

### 2.1 高速列车、海盗船与铁路宝箱
- **列车内室阴影 & 天空海景降采样**：
  - 新建 [`train_interior_lighting_lowperf.gdshader`](../../shaders/backgrounds/train_interior_lighting_lowperf.gdshader)，将室内地毯与窗框受光由 `9+9=18` 次 `textureLod` 精简为 3-tap 地面受光池 + 单次 `3.6` LOD 窗洞采样；同步更新标准版 [`train_interior_lighting.gdshader`](../../shaders/backgrounds/train_interior_lighting.gdshader)。
  - 优化 [`train_ocean_backdrop{,_lowperf}.gdshader`](../../shaders/backgrounds/train_ocean_backdrop_lowperf.gdshader)、[`train_snowy_forest_backdrop{,_lowperf}.gdshader`](../../shaders/backgrounds/train_snowy_forest_backdrop_lowperf.gdshader)、[`train_parallel_forest_backdrop{,_lowperf}.gdshader`](../../shaders/backgrounds/train_parallel_forest_backdrop_lowperf.gdshader) 与 [`train_tyndall_rays{,_lowperf}.gdshader`](../../shaders/backgrounds/train_tyndall_rays_lowperf.gdshader)：引入 `rect_uv_y_range` 裁切透传、像素重映射及桌面保留 `sp2` 菱形闪光。
- **源图零损失裁切 & `.tscn` 过绘消除**：
  - 无损裁切 [`journey_train_intact_fg.png`](../../images/rooms/journey_train/journey_train_intact_fg.png)（`2048×100`）、[`journey_train_ruined_fg.png`](../../images/rooms/journey_train/journey_train_ruined_fg.png)（`2048×120`）、[`journey_train_locomotive_fg.png`](../../images/rooms/journey_train/journey_train_locomotive_fg.png)（`2048×32`）与 [`journey_train_open_deck_interior.png`](../../images/rooms/journey_train/journey_train_open_deck_interior.png)（`2560×624`），并对齐 15 个对应 `.tscn` 层场景及 `BottomShadowLip`；启用 3 张列车内室图 Mipmaps。
- **C# 脏缓存 & 合批休眠**：[`NJourneyTrainBackground.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyTrainBackground.cs)、[`NJourneyTrainBackground.ArmedTrain.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyTrainBackground.ArmedTrain.cs)、[`NParallelTurret2D.cs`](../../STS2_Things/STS2_Things/Visuals/NParallelTurret2D.cs)、[`NBoilerSteamVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NBoilerSteamVfx.cs)、[`NCorsairBattleVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NCorsairBattleVfx.cs)、[`NCorsairZiplineCable.cs`](../../STS2_Things/STS2_Things/Visuals/NCorsairZiplineCable.cs)、[`NJourneyRailChestVisual.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyRailChestVisual.cs) 与 [`NParallelTrainCarTarget.cs`](../../STS2_Things/STS2_Things/Visuals/NParallelTrainCarTarget.cs)。

### 2.2 日与月 Boss 战与长廊道具群
- **日与月全套轻量化变体**：
  - 新建 [`sun_and_moon_train_lighting_lowperf.gdshader`](../../shaders/backgrounds/sun_and_moon_train_lighting_lowperf.gdshader)（`textureLod(..., 4.2)` + 霜冻前早退 `reach_dist`）。
  - 更新 [`sun_and_moon_sea_backdrop{,_lowperf}.gdshader`](../../shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader)、[`sun_and_moon_celestial_orb{,_lowperf}.gdshader`](../../shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader)、[`sun_and_moon_tidal_wave{,_lowperf}.gdshader`](../../shaders/backgrounds/sun_and_moon_tidal_wave_lowperf.gdshader)、[`sun_and_moon_train_lighting.gdshader`](../../shaders/backgrounds/sun_and_moon_train_lighting.gdshader) 与 [`sun_and_moon_solar_flare.gdshader`](../../shaders/backgrounds/sun_and_moon_solar_flare.gdshader)：对齐 `uv_x_range`/`uv_y_range` 与 `mobile_mode`；裁切 [`things_sun_and_moon_boss_encounter_background.tscn`](../../scenes/backgrounds/things_sun_and_moon_boss_encounter/things_sun_and_moon_boss_encounter_background.tscn) 天空与浪面填充面积 **41.8%–62.5%**。
- **三角合批、遮罩压缩 & 道具休眠**：
  - [`NSunAndMoonCelestialVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NSunAndMoonCelestialVfx.cs) 与 [`NSunAndMoonArchiveBanner.cs`](../../STS2_Things/STS2_Things/Visuals/NSunAndMoonArchiveBanner.cs) 改用批量 `RenderingServer.CanvasItemAddTriangleArray` 提交；
  - [`NJourneyPropNode.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyPropNode.cs) 增加 Uniform 脏缓存并在静态闲置时 `_Process` 彻底休眠；
  - 7 张 `journey_corridor/*_window_mask.png` 由 RGBA 转纯单通道灰度 `L8`（仍保留 `compress/mode=0`），为 `eclipse_devourer`、`sun_totem`、`moon_totem` Spine 图集开启 Mipmaps；同步优化 [`NSunAndMoonBossBackground.cs`](../../STS2_Things/STS2_Things/Visuals/NSunAndMoonBossBackground.cs)、[`ThingsSunAndMoonBossEncounter.cs`](../../STS2_Things/STS2_Things/Encounters/ThingsSunAndMoonBossEncounter.cs)、[`NBestiaryLayoutSunAndMoon.cs`](../../STS2_Things/STS2_Things/Visuals/NBestiaryLayoutSunAndMoon.cs) 与 [`NEclipseNameplateController.cs`](../../STS2_Things/STS2_Things/Visuals/NEclipseNameplateController.cs)。

### 2.3 同门长廊、无尽图书馆与遇敌 VFX
- **7 支新增轻量化着色器 + 顶点外提**：
  - 新增 [`journey_corridor_lighting_base_lowperf.gdshader`](../../shaders/backgrounds/journey_corridor_lighting_base_lowperf.gdshader)、[`journey_sky_backdrop_base_lowperf.gdshader`](../../shaders/backgrounds/journey_sky_backdrop_base_lowperf.gdshader)、[`journey_stained_glass_pane_lowperf.gdshader`](../../shaders/backgrounds/journey_stained_glass_pane_lowperf.gdshader)、[`journey_library_shaft_lowperf.gdshader`](../../shaders/backgrounds/journey_library_shaft_lowperf.gdshader)、[`journey_library_shaft_rays_lowperf.gdshader`](../../shaders/backgrounds/journey_library_shaft_rays_lowperf.gdshader)、[`prism_refraction_beam_lowperf.gdshader`](../../shaders/vfx/prism_refraction_beam_lowperf.gdshader) 与 [`prism_refraction_burst_lowperf.gdshader`](../../shaders/vfx/prism_refraction_burst_lowperf.gdshader)；
  - 移除射线行进循环内 `exp()`、外提 `vertex()` 不变量与前置早退丢弃，裁切 [`journey_library_fg.png`](../../images/rooms/journey_infinite_library/journey_library_fg.png)（`2048×84`）及 `stained_glass_pane_{01,02,worn_01}.png` 并为 **49 份** `.import` 资源开启 `mipmaps/generate=true`（35 件 `journey_props`、7 份长廊内景、3 份列车内景、`journey_library_dais` 及 3 套 Boss/精英 Spine 图集）；
  - 清理 14 个长廊/图书馆 `.tscn` 中零引用死云节点/资源；将 [`things_robbery_fake_merchant_encounter_background.tscn`](../../scenes/backgrounds/things_robbery_fake_merchant_encounter/things_robbery_fake_merchant_encounter_background.tscn) 切换至 [`NThingsCombatBackground.cs`](../../STS2_Things/STS2_Things/Visuals/NThingsCombatBackground.cs) 实现统一低性能粒子缩放（实测假商人 `stars 300→180→300`、`specks 30→18→30`）。
- **C# 同步扩展**：[`NJourneyCorridorBackground.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyCorridorBackground.cs)（补齐非想象之兽底座与彩窗热切及 `_frontVeilMaterials` 遮罩同步）、[`NJourneyLibraryBackground.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyLibraryBackground.cs)、[`NTimewarpPocketwatchClockSync.cs`](../../STS2_Things/STS2_Things/Visuals/NTimewarpPocketwatchClockSync.cs)、[`NGreedyTomeVisuals.cs`](../../STS2_Things/STS2_Things/Visuals/NGreedyTomeVisuals.cs)、[`NJourneyFloorPickupNode.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyFloorPickupNode.cs)、[`NPrismRefractionBeamVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NPrismRefractionBeamVfx.cs)、[`NMisprintStampVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NMisprintStampVfx.cs)、[`NMarbleCollapseVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NMarbleCollapseVfx.cs) 与 [`NArmorSiphonVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NArmorSiphonVfx.cs)。

### 2.4 双休整处、铁路地图与手牌附魔 VFX
- **10 支休整处 & 手牌低性能着色器 + 零 `clip_children=1` 合批**：
  - 新增 [`journey_rest_site_sea_lowperf.gdshader`](../../shaders/backgrounds/journey_rest_site_sea_lowperf.gdshader)、[`journey_rest_site_atmosphere_lowperf.gdshader`](../../shaders/backgrounds/journey_rest_site_atmosphere_lowperf.gdshader)、[`journey_rest_site_firelight_lowperf.gdshader`](../../shaders/backgrounds/journey_rest_site_firelight_lowperf.gdshader)、[`journey_corridor_rest_lightshafts_lowperf.gdshader`](../../shaders/backgrounds/journey_corridor_rest_lightshafts_lowperf.gdshader)、[`journey_corridor_rest_bg_grade_lowperf.gdshader`](../../shaders/backgrounds/journey_corridor_rest_bg_grade_lowperf.gdshader)、[`aflame_surface_lowperf.gdshader`](../../shaders/cards/aflame_surface_lowperf.gdshader)、[`aflame_rim_lowperf.gdshader`](../../shaders/cards/aflame_rim_lowperf.gdshader)、[`silk_binding_border_lowperf.gdshader`](../../shaders/cards/silk_binding_border_lowperf.gdshader)、[`abyssal_ink_blackout_lowperf.gdshader`](../../shaders/cards/abyssal_ink_blackout_lowperf.gdshader) 与 [`upstream_recall_lowperf.gdshader`](../../shaders/cards/upstream_recall_lowperf.gdshader)；
  - 为 [`aflame_card_effect.tscn`](../../scenes/vfx/ui/card/aflame/aflame_card_effect.tscn)、[`frozen_card_effect.tscn`](../../scenes/vfx/ui/card/frozen/frozen_card_effect.tscn) 与 [`silk_card_effect.tscn`](../../scenes/vfx/ui/card/silk/silk_card_effect.tscn) 使用预烘焙 [`scribbled_card_vignette_masked.png`](../../images/vfx/ui/card/scribbled/scribbled_card_vignette_masked.png) / [`scribbled_card_glow_masked.png`](../../images/vfx/ui/card/scribbled/scribbled_card_glow_masked.png) + 着色器边界遮罩彻底去除打断批处理的 `clip_children = 1`；
  - [`NSilkCardOverlay.cs`](../../STS2_Things/STS2_Things/Visuals/NSilkCardOverlay.cs) 保持每张卡牌独立 `ShaderMaterial`（因 `silk_card_effect.tscn` 的 `AnimationPlayer` `apply`/`release` 按卡驱动 `effect_amount`），既消除 `clip_children=1` 又零串扰；
  - [`JourneyRestSiteLayoutPatch.cs`](../../STS2_Things/STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs) 开放 `ApplyRestSitePerfProfile`，将低性能火堆粒子限频至 `FixedFps = 30`、覆盖层弹出暂停火焰动画/粒子并保留非覆盖层下桌面版 `BrazierHeatHaze` 与 `SteppedFireAdd1`；同步优化 [`NJourneyRailwayLayer.cs`](../../STS2_Things/STS2_Things/Map/NJourneyRailwayLayer.cs)、[`NCrossroadProposalHud.cs`](../../STS2_Things/STS2_Things/Map/NCrossroadProposalHud.cs)、[`NCrossroadLayer.cs`](../../STS2_Things/STS2_Things/Map/NCrossroadLayer.cs)、[`NBlindCardVeil.cs`](../../STS2_Things/STS2_Things/Visuals/NBlindCardVeil.cs)、[`NSilkUnbindVfx.cs`](../../STS2_Things/STS2_Things/Visuals/NSilkUnbindVfx.cs)、[`NInkBlackoutCardVeil.cs`](../../STS2_Things/STS2_Things/Visuals/NInkBlackoutCardVeil.cs)、`N{Aflame,Frozen,Melting}CardOverlay.cs`（含标准 [`upstream_recall.gdshader`](../../shaders/cards/upstream_recall.gdshader) 62% 内部早退）。

### 2.5 三路只读代码审核与闭环修复
由 3 位只读审核子代理（`Shader & Asset`、`C# Lifecycle & Batching`、`Determinism, LowPerf & WIP`）逐一核查全部改动文件，共定位 **0 BLOCKER / 7 MAJOR / 6 MINOR**，已当场全数修复并重新通过双版全量编译与探针验证：
1. **工具链 stderr 门禁修复（`MAJOR`，[`Invoke-GodotProcess.ps1`](../../scripts/Invoke-GodotProcess.ps1#L52)）**：修复 `$errTask = $proc.StandardError.ReadToEndAsync() | ForEach-Object { $errTask = $_ }` 覆盖为 `$null` 致 `stderr` 空文件的缺陷；同步修好 [`test-silk-moth.ps1`](../../scripts/test-silk-moth.ps1#L95-L119) 使用 `Start-HeadlessSafeProcess`。
2. **休整处材质实例隔离（`MAJOR`，[`things_journey_corridor_rest_site.tscn`](../../scenes/rest_site/things_journey_corridor_rest_site.tscn)、[`things_journey_rest_site.tscn`](../../scenes/rest_site/things_journey_rest_site.tscn)、[`JourneyRestSiteLayoutPatch.cs`](../../STS2_Things/STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs#L486)）**：为两套场景共 `12 + 15` 份 `ShaderMaterial` 子资源补全 `resource_local_to_scene = true`，并在进入休整处时调用 `SyncJourneyLightingState`，杜绝熄灯态或预览时间戳跨房间泄漏。
3. **`ThingsImaginationBeast` 退场解绑（`MAJOR`，[`ThingsImaginationBeast.cs`](../../STS2_Things/STS2_Things/Monsters/ThingsImaginationBeast.cs#L298-L307)）**：补充 `BeforeRemovedFromRoom()` 与 `AfterCombatEnd(CombatRoom)` 退订 `ThingsPerfProfile.Changed`，避免败北/撤退/中途重开时静态事件残留持有战斗对象。
4. **卡牌叠层 `VisibilityChanged` 重连（`MAJOR`，`NAflameCardOverlay.cs`、`NFrozenCardOverlay.cs`、`NMeltingCardOverlay.cs`）**：抽离幂等 `EnsureVisibilitySubscribed()` 在 `_EnterTree()` 与 `_Ready()` 同步挂接，避免卡牌跨牌堆切入树后隐藏再显时 `_Process` 永久停摆。
5. **着色器导数 / 零底数 `pow` / 零向量 `normalize` 安全加固（`MAJOR` 3 组 + `MINOR` 3 组）**：将 [`sun_and_moon_celestial_orb{,_lowperf}.gdshader`](../../shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader) 与 [`journey_library_shaft{,_lowperf}.gdshader`](../../shaders/backgrounds/journey_library_shaft_lowperf.gdshader) 的条件 `discard;` 均后移至 `dFdx()` / `dFdy()` 完成 2×2 Quad 求导之后；为 11 支着染与背景着色器的零风险 `pow()` 补充 `max(..., 1e-4)` 保护；为 3 支列车背景及 4 支天空/描边/光束着色器补全 `dot(v, v) > 1e-8` 显式归一化守卫；修正 5 份 `.tscn` 的 `load_steps` 并清除 `MoonOrbMat` 2 行重复键。
6. **其余 `MINOR` 收口**：清理 [`JourneyRestSiteLayoutPatch.cs`](../../STS2_Things/STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs#L581-L582) `OnTreeExiting` 中的 `MetaPerfProfileBound` 元数据；[`NParallelTurret2D.cs`](../../STS2_Things/STS2_Things/Visuals/NParallelTurret2D.cs#L769-L779) `EnsureCheekArrays()` 在重新入树时惰性重建数组；[`NAsciiTheatreStage.cs`](../../STS2_Things/STS2_Things/Visuals/NAsciiTheatreStage.cs#L1751-L1757) 在 `OnBakerAborted` 时清空 `PendingRedraws`；[`NJourneyTrainBackground.cs`](../../STS2_Things/STS2_Things/Visuals/NJourneyTrainBackground.cs#L719) `mobile_mode` 对齐 `IsLowPerfEnabled && IsMobileHardware()`。

---

## 3. 实测画质对比（MAE / PSNR）与帧耗验证

测试环境：NVIDIA GeForce RTX 5070 Laptop GPU，Godot v4.5.1.stable.mono（`--act3-lowperf-compare` 最终构建 `v114.0 Release` 实绘 1920×1080 采集）。

| 场景 / 特效分组 | 标准 vs 桌面低性能 `MAE (/255)` | 峰值信噪比 `PSNR` | 核心实测校验点 |
| --- | --- | --- | --- |
| 想象之兽 · 现实 / 星夜 (`imagination_realism` / `starry`) | **`0.12`** / **`0.40`** | **`43.26 dB`** / **`46.27 dB`** | 粒子 `motes 44->26->44` 双向恢复；`6/6` 拆桶着色器 PASS |
| 海滨车站休整处 (`rest_station`) | **`1.58`** | **`33.37 dB`** | `SteppedFireAdd1` 与 `BrazierHeatHaze` 桌面低性能均保留 |
| 高塔长廊休整处 (`rest_corridor`) | **`2.06`** | **`32.19 dB`** | 圣咏光柱/云天低开销切换 + `1,864` 断言 PASS |
| 兄弟长廊 02 (`corridor_base`) | **`2.08`** | **`35.62 dB`** | 底座着染 + 彩窗 + 丁达尔光柱全热切 |
| 列车 · 暮色雪林 (`train_snow`) | **`2.23`** | **`30.77 dB`** | `1920×1080` 4P 实测 **`3.30 ms/帧`**（毁坏态 **`3.25 ms/帧`**） |
| 炽焰 & 牵丝 & 渊墨 (`cards_extra`) | **`2.31`** | **`27.97 dB`** | 零 `clip_children=1`，Queen vs Mod 牵丝零串扰独立溶解 |
| 并行武装列车 (`train_parallel`) | **`2.45`** | **`27.34 dB`** | `2560×624` 裁切 + `3.32 ms/帧`，`open_deck` 完好 |
| 无尽图书馆 (`library`) | **`3.18`** | **`33.49 dB`** | **49 份**资源启用 Mipmap，`3.22 ms/帧` |
| 列车 · 湛蓝海湾 (`train_ocean`) | **`3.37`** | **`28.28 dB`** | 保留双层菱形闪光；完整 **`3.41 ms/帧`** / 毁坏 **`3.37 ms/帧`** |
| 日与月全食 (`sunmoon_eclipse`) | **`4.63`** | **`25.35 dB`** | 钻石环/海面闪光/月表浮雕保真，24 组动画帧对比 PASS |
| 燃烧 & 冻结手牌 (`cards`) | **`5.75`** | **`20.68 dB`** | `BurningCard 570×750↔380×500` 热切 + `(295,210)` 透空孔洞 `(0.08,0.72,0.88)` PASS |

### 循环动画验证实录

| 日与月全食循环对比（Standard 左 \| Desktop LowPerf 右） | 燃烧 & 冻结手牌循环对比（Standard 左 \| Desktop LowPerf 右） |
| --- | --- |
| ![日与月全食循环对比](../previews/act3-other-perf-20261208-sunmoon-loop.gif) | ![燃烧与冻结手牌循环对比](../previews/act3-other-perf-20261208-cards-loop.gif) |

---

## 4. 最终构建与验证门禁汇总（均基于最后一次代码/资源修改之后重跑）

| 验证项 | 范围与结论 |
| --- | --- |
| 静态资源审计 [`verify_project.py`](../../scripts/verify_project.py) | `STS2_Things source audit: PASS`（零 `ZAsRelative=false && ZIndex>=0`、零 `.bptc.ctex`、全部 `load_steps`/资源齐备） |
| 完整双版本 Release 构建 (`build.ps1`) | **`v114.0`**（`0w/0e`，`DLL 7,755,264 B`，全新完整 **`PCK 687,977,124 B`**，`verify_pck` / `verify_fmod` / `Unified SavedProperty 47 types` / `Harmony 3.0.5.0` 全 PASS）& **`v111.1`**（`0w/0e`，`DLL 7,707,136 B`，共用最新 PCK + `Harmony 3.0.5.0` PASS） |
| 低性能对照与着色器冒烟 (`--act3-lowperf-compare`) | **`PASS`（`38/38` 轻量化着色器 + `6/6` 拆桶想象着色器零 NaN**；13 组对照截图与 44 组动画帧全部实测复跑通过） |
| 休整处 / 长廊 / 列车预览基准（最终构建重跑） | `test-journey-rest-site.ps1` **1,864 断言 PASS**；`test-journey-corridor.ps1` **224 断言 PASS**（建筑师门 **3.26 ms** / 图书馆 **3.22 ms**）；`test-journey-train.ps1` **503 断言 PASS**（`intact 3.41 / ruined 3.37 / snow_intact 3.30 / snow_ruined 3.25 / parallel 3.32 ms`） |
| 核心受影响遇敌与手牌探针（最终构建重跑） | `test-silk-moth.ps1` 行为 **236** + 视觉/CardVfx **391**（`stderr 0B` 退出码 `0` PASS）；`test-misprint-type-imps.ps1` **214 断言**（真 `stderr 0B` PASS）；`test-sun-and-moon.ps1` PASS；`test-imagination-beast.ps1` PASS；`test-unframed-portrait.ps1` **371 断言 PASS**；`test-journey-events.ps1` **4,205 断言 PASS**；`test-crossroads.ps1` **360 地图 PASS**；`test-corsair-galleon.ps1` **722 断言 PASS**；`test-stained-glass-sparrows.ps1` **PASS** |
| 审核修复前已跑通的其余三幕遇敌（未涉及后续修改） | `test-dining-car-waiter.ps1`（232 checks）、`test-ticket-inspector.ps1`（73 checks）、`test-teapot-seagull.ps1`（107 checks）、`test-twin-astrolabe.ps1`、`test-brake-fiend.ps1`（106 checks）、`test-timewarp-pocketwatch.ps1`、`test-coalbelly-furnace.ps1`（397）、`test-greedy-tome.ps1`、`test-corridor-mason.ps1`、`test-eclipse-devourer.ps1`、`test-sun-moon-totems.ps1`、`test-arsonist.ps1`、`JourneyTreasureProbe`（124 断言） |
| 已知既有 WIP 边界（明确记录） | `test-journey-map.ps1` 在执行至前序 WIP `JourneyRailwayPlan.cs:1271`（`DoubleBossActIndicesByRun`）时失败，早于地图挂接流程；本轮 `NJourneyRailwayLayer.cs` 相关附着与 3 次重绘检查项（`1149–1160`）已于先序运行验证通过，严格遵守未改动他人 WIP |
