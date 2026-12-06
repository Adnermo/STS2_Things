# 第三幕「征程」低性能模式与零画损基础优化交付（`v3.0.0`）

> **交付日期**：2026-12-06 · **模组版本**：`3.0.0`（双版本统一包 `v0.114.0` + `v0.111.1`）  
> **范围约束**：严格聚焦第三幕「征程（Journey）」（长廊、列车、双火堆休整室、想象之兽、日与月/曀、第三幕苦痛手牌）；**未改动任何 Act 1 / Act 2 资产与着色器**；**未覆盖 Steam `mods/`、未改玩家存档、未改动 `STS2_Things-3.0.0-fixed.zip`、未推送远端或发布工坊**。

---

## 一、成品展示（Standard vs Low-Perf 实机对比）

> 全套对比图均由原生 Godot 4.5.1（`gl_compatibility` 后端）对正式导出 `STS2_Things.pck` 锁步采集，并经 `stderr = 0 B` 与逐像素 `isFinite` 门禁验收。

### 1. Boss 战场与休整室云海（想象之兽 / 日月全食 / 断廊悬空云海台）

![第三幕 Boss 与休整室 Standard vs Low-Perf 对比](../previews/act3_lowperf_boss_rest_compare.png)

### 2. 三类列车背景与苦痛手牌（燃蚀真实镂空洞 / 冰冻 Voronoi LUT）

![第三幕列车与苦痛手牌 Standard vs Low-Perf 对比](../previews/act3_lowperf_trains_cards_compare.png)

### 3. 逐项像素保真度量化指标（`MAE` / `PSNR`）

| 对比场景 | Standard 规格 | Low-Perf 规格 | MAE（`/255`） | MAE（`%`） | PSNR |
| --- | --- | --- | ---: | ---: | ---: |
| 列车 · 雪林车窗 | `492L` + `12/6` 步丁达尔 | `368L` + `6/3` 步丁达尔 | `1.57` | `0.61%` | **`31.02 dB`** |
| 断廊休整室 · 暮色云海 | `56` taps/px + 热浪折射 | `4` 带前向早退（~6–14 taps） | `2.08` | `0.82%` | **`32.00 dB`** |
| 列车 · 并行林海敞篷 | `366L` | `278L` | `2.41` | `0.95%` | **`27.35 dB`** |
| 列车 · 海岸碧波 | `658L` + `12/6` 步丁达尔 | `448L` + `6/3` 步丁达尔 | `2.60` | `1.02%` | **`28.65 dB`** |
| 日与月 · 日全食 + 涌浪 | `985L / 938L / 275L` | `643L / 762L / 178L` | `5.15` | `2.02%` | **`23.78 dB`** |
| 苦痛手牌 · 燃蚀 + 冰冻 | `570×750` + `2×3×3` Voronoi | `380×500`（真实镂空）+ `256px` LUT | `5.77` | `2.26%` | **`20.64 dB`** |
| 想象之兽 · 星夜 + 涂鸦鲸 | `3,229L / 1,918L` + `1,334L` 鲸 | `499L / 411L` + `289L` 鲸（`-82.5%`） | `6.97` | `2.73%` | **`26.53 dB`** |
| 想象之兽 · 现实主义 | `3,229L / 1,918L` | `499L / 411L` | `11.92` | `4.67%` | **`19.92 dB`** |

- **燃蚀牌透明烧孔像素实测**（纯青测试底 `(0.08, 0.72, 0.88)`，孔心 `(295, 210)`）：Standard 与 Low-Perf 均精确透出 **`(0.08, 0.72, 0.88)`**，`SubViewport` 分辨率由 `570×750`（`1.5×`）实时切换至 **`380×500`（`1.0×`，填充率/显存 `-55.6%`）**，且双方均使用 `UpdateMode.Once`。

---

## 二、动效对比预览（循环 GIF）

### 1. 日与月 · 日全食与潮汐动态（24 帧并排循环）

![日与月日全食 Standard vs Low-Perf 动效对比](../previews/act3_lowperf_sunmoon_compare.gif)

### 2. 燃蚀手牌（`UpdateMode.Once` 下 60 FPS 动态烧蚀孔）与冰冻 LUT（20 帧并排循环）

![燃蚀与冰冻手牌 Standard vs Low-Perf 动效对比](../previews/act3_lowperf_cards_compare.gif)

---

## 三、设计说明与规格

### 1. 配置入口与联机零漂移合同

- **新增配置键**：`FeatureLowPerfModeEnabled`（`bool`，默认 `false`，**`LocalOnly: true`**），复用设置页 Tab 0 原生 `NTickbox` 行，紧邻 `FeatureMobileModeEnabled`；支持**局内实时双向切换**（`false → true → false` 精确恢复原着色器与原始粒子 `Amount`）。
- **配置规模**：`380 → 381` 项，其中 **`SyncedEntries` 恒定 `379` 项**，`LocalOnly` 为 `2` 项；`ThingsConfigSnapshotMessage` **零新增字节**，与既有 `v3.0.0` 联机版本 **100% 协议兼容**，绝不触碰 RNG、战斗逻辑或校验和。
- **移动端自动启用**：统一收口至 [ThingsPerfProfile.cs](../../STS2_Things/Config/ThingsPerfProfile.cs)；Android / iOS 或 `Adreno / Mali / PowerVR / Xclipse / Immortalis` 移动 GPU 自动开启低性能模式，**绝不以 `gl_compatibility` 作为触发条件**（桌面端 OpenGL 预览默认保持 Standard 画质）。
- **双语本地化**：同步补齐 `localization/zhs/settings_ui.json` 与 `localization/eng/settings_ui.json`，并更新 [CONFIGURATION.md](../CONFIGURATION.md)。

### 2. Layer 0 零画损优化（所有档位默认受益，Standard 画质零变化）

| 模块 | 优化内容 | 收益 |
| --- | --- | --- |
| 列车背景 | [NJourneyTrainBackground.cs](../../STS2_Things/Visuals/NJourneyTrainBackground.cs) & `.ArmedTrain.cs` 全量缓存 **68** 个 `StringName` 常量 + `DirtyShaderCache` + 复用 `_actorScanBuffer` | 消除 `154` 处字面量 `SetShaderParameter("...")`（峰值 ~209 次/帧）与 `0.35s` 列表分配 |
| 燃蚀手牌 | [NMeltingCardOverlay.cs](../../STS2_Things/Visuals/NMeltingCardOverlay.cs) `SubViewport` 改 `UpdateMode.Once` + 脏帧计数 + `NCard.UpdateVisuals` / `UpdateEnergyCostVisuals` 轻量 Harmony 通知（`s_activeOverlayCount <= 0` 快路径）；完整保留 `SubtreeOwnerEntry` `%UniqueName` 子树 `Owner` 修复 | 静止手牌零离屏重绘，外层燃烧边缘仍 60 FPS 流畅；多人零 `StateDivergence` |
| 想象之兽舞台 | [NJourneyCorridorBackground.cs](../../STS2_Things/Visuals/NJourneyCorridorBackground.cs) 仅 `.Sync()` 已挂载舞台，并在 `moteTint.A <= 0.01f` 时冻结 `_dustMotes`（`ProcessMode.Disabled`） | 桌面端不再空转未挂载舞台与全屏水墨/写实下的隐形尘埃粒子 |
| `_Draw()` 数组池化 | 9 份想象之兽 VFX / 舞台 Props 文件（`NStarryBeastVfx` 等）消除 **`100`** 处热路径数组分配（91 `new Vector2[]` + 5 集合表达式 + 4 `Color[]/float[]`）+ 6 处持久化 Props 不可见守卫 | 消除高频 GC 抖动 |
| `SetPixel` 批化 | `NRealismTheatreStage`（`25,600`）+ `NAsciiTheatreStage`（`16,384`）+ `JourneyRestSiteLayoutPatch`（`12,288`）改 `byte[]` + `using Image.CreateFromData` | 消除 **`54,272`** 次 C#↔Godot `SetPixel` 跨界调用 |
| 道具血条补丁 | [JourneyDestructiblePropPatches.cs](../../STS2_Things/Hooks/JourneyDestructiblePropPatches.cs) `NHealthBar.RefreshValues` 反射 `FieldInfo.GetValue` 改编译期 `LinqExpression` 委托 | 消除所有生物血条刷新时的反射与装箱 |
| 设置页预览 | [NThingsSettingsSubmenu.cs](../../STS2_Things/UI/Config/NThingsSettingsSubmenu.cs) 5 枚 `320×444` 卡牌预览 `SubViewport` 改 `Disable3D = true` + `UpdateMode.Once` | 打开设置页时停止 5 路离屏空转 |
| 桌面端着色器/贴图 | 修复 10 份 Act 3 着色器负数底 `pow(expr, 2.0) → d * d`；4 份彩窗/车头遮罩 `.import` 开启 `mipmaps/generate=true` | 根除 GLSL ES 3.00 `NaN` 风险并改善远景/缩略采样带宽 |
| 冗余贴图去重排除 | `export_presets.cfg` 排除 7 张零引用 `imagination_beast/*_sky_panorama.png`；6 座重复 `journey_corridor/*_fg_a.tscn` 复指 `journey_corridor_01_fg.png` 并排除 6 份字节完全相同的 `*_fg.png`（源 PNG 保留在工作区） | PCK 净减 **`8.96 MiB`**（`819.99 MB → 810.59 MB`），消除 **`~45 MB`** 重复未压缩显存 |

> **关键审图拦截记录（`BackBufferCopy(COPY_MODE_RECT)` 回退）**：首轮曾在两座休整室 `.tscn` 为 `BrazierHeatHaze` 添加 `BackBufferCopy(copy_mode = 1)`；经人工审图实测发现 Godot 4.5.1 在 Vulkan Forward+ 与 `gl_compatibility` 下均存在 `COPY_MODE_RECT` 忽略父 `Control`（`BgContainer`）锚点偏移的引擎缺陷（16:9 截断于 `y = 815` 出现黑碗、`21:9` 宽屏出现 `19,765` 黑像素）。已果断移除两处 `BrazierHeatHazeBackBufferCopy`：Standard 模式维持全画幅无瑕热浪（复验 `16:9 / 4:3 / 21:9` 黑像素清零），Low-Perf 模式直接 `BrazierHeatHaze.Visible = false` 免除 **100%** 回读拷贝开销。

### 3. Layer 1 低性能模式专项降载（开启开关或移动 GPU 时生效）

- **17 套轻量着色器运行期无缝切换**（15 套本轮新建 `*_lowperf.gdshader` + 2 套既有 `*_mobile.gdshader`）：全数 **0 `pow()`、0 反向 `smoothstep`、0 三元 `?:` 纹理采样、全 `atan` 安全守卫、100% Uniform 契约一致**；`ExtraAssetPaths` 按档位预载，避免低性能模式下编译重型桌面 Uber-Shader。
- **想象之兽按需加载**：`PrewarmAllImaginationStyleTextures()` 在低性能下直接返回，避免入战同步加载 25 张 `cm=0` PNG 造成 **`~97.5 MB`** 瞬时显存峰值；单舞台懒挂载 + 跳过 `NAsciiCrtScreenOverlay` 全屏拷贝；角色受光扫描节流至 `0.15s`。
- **燃蚀手牌零回读烧毁**：`1.5× (570×750) → 1.0× (380×500)` 保留真实透明燃烧洞；`PlayMeltAway()` 在低性能下冻结 `SubViewport`（`ClearMode.Never + UpdateMode.Disabled`）先同步还原 `NCard.Body` 与 `%UniqueName` 再迁移至 `CombatVfxContainer`，彻底省去 `1.71 MB` GPU→CPU `GetImage()` 同步停顿。
- **冰冻手牌查表化**：`NFrozenCardOverlay` 绑定预烘焙 `256×256` 无缝 `frozen_voronoi_lut.png`，将 `2×3×3`（36 单元/像素）实时 Voronoi 循环降为 2 次纹理采样。
- **统一环境粒子缩放**：长廊/日月/休整室（含 `room.Characters` 下 `SoulFireWisps`）缩放至 `0.45×`，列车（含武装列车按受损档位动态计算的 `WreckSmoke`）缩放至 `0.40×`，燃蚀/烈焰手牌粒子缩放至 `0.38×`；原始 `Amount` 缓存在元数据 `things_base_particle_amount` 中，关闭开关后精确复原（实测 `SunbeamDustMotes: 44 → 20 → 44`）。
- **未开启 `compress/mode=2` 的原因**：`export_presets.cfg` 当前仅启用 `s3tc_bptc=true, etc2_astc=false`，未贸然对 101 张 Act 3 房间底图启用 VRAM 压缩，以避免 Android GLES 设备软件解压/兼容风险。

---

## 四、衍生物与新建着色器盘点

### 1. 预烘焙无缝 Voronoi 查表贴图

| 衍生物 | 路径 | 规格 | 通道含义 |
| --- | --- | --- | --- |
| `frozen_voronoi_lut.png` | `images/vfx/ui/card/frozen/frozen_voronoi_lut.png` | `256×256` RGBA8（`106,747 B`；PCK `.ctex` `79,312 B`） | `R`=6×6 环面 `f1`；`G`=6×6 `f2-f1` 主裂纹；`B`=6×6 确定性单元哈希；`A`=11×11 细裂纹（钳制 `[1,255]` 防止 Godot `fix_alpha_border` 污染 `RGB`） |

![frozen_voronoi_lut.png 256×256 无缝查表贴图](../previews/frozen_voronoi_lut.png)

### 2. 新增 15 套 Act 3 `*_lowperf.gdshader` 明细（+ 2 套既有 `*_mobile.gdshader`）

| 着色器 | 桌面行数 | 轻量行数 | 桌面字节 | 轻量字节 | 体积变化 | 核心算法降载 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| `monsters/imagination_beast_doodle` | 1,334 | 289 | 76,495 | 13,399 | `-82.5%` | 统一 8 肤着色，`tex` 16→3、`noise` 35→2 |
| `backgrounds/sun_and_moon_sea_backdrop` | 985 | 643 | 50,975 | 34,510 | `-32.3%` | `fbm3→fbm2`，1 倍频波浪，单层星空，`noise` 17→7 |
| `backgrounds/sun_and_moon_celestial_orb` | 938 | 762 | 50,038 | 38,965 | `-22.1%` | 去除 5-tap 月面法线差分，`pow` 33→0、`noise` 28→6 |
| `backgrounds/sun_and_moon_tidal_wave` | 275 | 178 | 13,037 | 9,144 | `-29.9%` | 3×3 Voronoi+FBM → 解析双谐波正弦浪（19→0） |
| `backgrounds/train_ocean_backdrop` | 658 | 448 | 31,018 | 20,443 | `-34.1%` | `fbm3→fbm2`，单层波光，零三元采样（`tex` 6→4） |
| `backgrounds/train_snowy_forest_backdrop` | 492 | 368 | 24,940 | 17,706 | `-29.0%` | 保留 5 视差层，`fbm3→fbm2`，3-tap 光束（`tex` 9→5） |
| `backgrounds/train_parallel_forest_backdrop` | 366 | 278 | 17,006 | 11,837 | `-30.4%` | `fbm3→fbm2`，2-tap 光束（`tex` 8→4） |
| `backgrounds/journey_actor_lighting` | 242 | 236 | 9,685 | 9,329 | `-3.7%` | 光线步进 `STEPS 8→4` + IGN 抖动 |
| `backgrounds/journey_prop_lighting` | 434 | 398 | 20,594 | 18,293 | `-11.2%` | `STEPS 8→4` + 5-tap 模糊改单次 `textureLod(..., 4.5)` |
| `backgrounds/journey_tyndall_rays` | 210 | 185 | 9,723 | 8,485 | `-12.7%` | 前后步进 `12/6 → 6/3` + IGN 抖动 |
| `backgrounds/train_tyndall_rays` | 149 | 136 | 7,195 | 6,313 | `-12.3%` | 前后步进 `12/6 → 6/3` + IGN 抖动 |
| `backgrounds/journey_corridor_rest_sky` | 345 | 311 | 17,936 | 14,144 | `-21.1%` | 7 层后向 → 4 带前向早退（56→~6–14 taps/px） |
| `cards/melting_paper_burn` | 295 | 220 | 14,413 | 10,285 | `-28.6%` | 10 次 FBM → 1 `fbm2` + 3 `vnoise` + 谐波 |
| `cards/frozen_glaze` | 185 | 130 | 8,603 | 5,999 | `-30.3%` | 2× 3×3 Voronoi → 2 次 `voronoi_lut` 采样 |
| `cards/frozen_rim` | 115 | 74 | 4,390 | 3,016 | `-31.3%` | 2× 3×3 Voronoi → 2 次 `voronoi_lut` 采样 |
| **合计（15 套新建）** | **7,023** | **4,656** | **356,048** | **221,868** | **`-37.7%`** | **0 `pow()` / 0 反向 `smoothstep` / 0 `?:` 采样** |
| *复用既有* `journey_corridor_lighting_mobile` | 3,229 | 499 | — | 24,774 | `-84.5%` | 零循环 / 零 `pow()` / 零三元采样 |
| *复用既有* `journey_sky_backdrop_mobile` | 1,918 | 411 | — | 19,049 | `-78.6%` | 零循环 / 零 `pow()` / 零三元采样 |

---

## 五、构建、探针验证矩阵与统一发布包校验

| 验证项 | 版本 / 后端 | 结果 | 关键指标 |
| --- | --- | --- | --- |
| `scripts/build-all.ps1 -Configuration Release`（全新 PCK 导出） | `v114.0` + `v111.1` | **PASS** | `0` 警告 `0` 错误；`source audit` / `FMOD audit` / `SavedProperty (47 types)` / `HarmonyTargetProbe` 双版全绿；`UnifiedPackageProbe` `511 / 521` 模型 |
| PCK 结构审计（`inspect_pck.py`） | Godot 4.5.1 PCK v3 | **PASS** | `4,297` 文件；`17/17` 轻量着色器齐全；`frozen_voronoi_lut` `.ctex` 已打包；`0` 份 `*_sky_panorama`；仅 `1` 份 `journey_corridor_01_fg` |
| `Act3LowPerfCompare`（`tools/CaveGodProbe/Act3LowPerfCompareProbe.cs`） | `v114.0` / `gl_compatibility` | **PASS** | **`stderr = 0 B`**；`17/17` 着色器编译渲染零 `NaN`；配置 `381`（`379` 同步）；`SunbeamDustMotes 44→20→44`；燃蚀 `570×750 ↔ 380×500` 透明孔精确 `(0.08,0.72,0.88)`；`44` 对动效帧 |
| `test-journey-rest-site.ps1`（修复后复验） | `v114.0` / Vulkan Forward+ | **PASS** | **`1,593` 断言**；`journey_empty_lit` / `4:3` / `21:9` 黑像素 **`0`**（原 `4,682 / 9,514 / 19,765`）；`corridor_empty_dusk` `8`（原 `4,709`） |
| `test-journey-train.ps1 -SkipAnimations` | `v114.0` / `gl_compatibility` | **PASS** | **`111` 断言**（`3.17–4.13 ms/frame` @ 1080p 4P） |
| `test-sun-and-moon.ps1` | `v114.0` & `v111.1` | **PASS** | 双版通过（含 7 阶段嵌套 `SubViewport` `%UniqueName` 回归） |
| `test-imagination-beast.ps1`（常规 & `-MobilePreview`） | `v114.0` / `gl_compatibility` | **PASS** | 全 8 世界 + 径向波纹 + 懒挂载 + CRT 跳过 + `scribbled_rim`（`maxDelta=1.388`） |
| `test-stained-glass-sparrows.ps1` | `v114.0` / `gl_compatibility` | **PASS** | `refract=19/40`，`animations=8` |
| `test-unified-startup.ps1` | `v114.0` & `v111.1` | **PASS** | 双版通过（含 Tab 0–3 切页 `1,2,3,0,2` 与 `UpdateMode.Once` 预览） |
| `test-things-config.ps1` | `v114.0` | **PASS\*** | `Things config probe: PASS`、`Multiplayer config: PASS`、`BUGFIX_REGRESSIONS_PASS groups=11`（\*仅触发脚本 L145 既有原版 `Packet writer is growing` WARN 匹配） |

### 统一发布包与 SHA-256（`dist/v3.0.0/`）

- **`STS2_Things-3.0.0-unified.zip`**：**`420,977,795 B`（`401.48 MiB`，较前版 `410.56 MiB` 净减 `9.09 MiB`）**，`zipfile.testzip()` CRC 校验通过，已同步写入 `dist/v3.0.0/SHA256SUMS.txt`；用户另存的 `STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）未改动。
  - **ZIP SHA-256**：`73C9C0298A60F60A95FFCC31EC15DB571A7AD1A6F7EF35DCF28870D5F5E68CE1`

| 扁平包内文件 | 字节数 | SHA-256 |
| --- | ---: | --- |
| `STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` |
| `STS2_Things.dll`（双版引导，`v114.0`/`v111.1`） | `13,522,432` | `DC147D233C1FE1BE5CFE63D5870E49A6B6C80059D4AAE87736D56F02D359DEBD` |
| `STS2_Things.pck`（净减 `8.96 MiB`） | `810,591,348` | `72EB536552C604FADF28E651EB4CF09E57371C6022AF18F1EDFDCEEB0C3A0334` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0` |
