# 想象之兽（鲸鱼 Boss）全链路性能优化 & `v3.0.2` F2 缺陷修复交付（2026-12-06）

- **交付版本**：`STS2_Things v3.0.2`（`v0.111.1` + `v0.114.0` 统一四文件包，零前置依赖）
- **发布说明**：[release-3.0.2.md](../releases/release-3.0.2.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **解决范围**：响应玩家广泛反馈的《想象之兽》严重掉帧（含 F2 `#512ec1d6`），同步修复 F2 新上报的《日 · 月 · 明》P3 燃蚀耗尽崩溃 / `NCard` 重复释放（`#64302603` / `#82928353` / `#10d16007`）、`JourneyActMusicController.LoadStemStream` `SwapGCHandleForType` 异常（`#64302603`），并合入《旧货回收井》`FromChooseACardScreen` 升级与 `4659100a` 第三幕 13 个怪物能力动态上下文提示。

---

## 一、成品与实测基准（Finished Artifacts & Benchmarks）

### 1.1 1920×1080 Vulkan 1.4 实机 GPU 对比（NVIDIA GeForce RTX 5070 Laptop GPU）

| 场景 | 优化前 `gpu_med` | 优化后 `gpu_med` | 加速比 | 降幅 | 像素 `MAE` | `PSNR` |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `01_collage`（拼贴稳态） | `1.095 ms` | **`0.088 ms`** | **12.4×** | **`-92.0%`** | `0.000%` | **`∞ dB`** |
| `02_picasso`（立体稳态） | `0.949 ms` | **`0.068 ms`** | **14.0×** | **`-92.8%`** | — | — |
| `03_inkwash`（水墨稳态） | `1.023 ms` | **`0.103 ms`** | **9.9×** | **`-89.9%`** | `0.000%` | **`∞ dB`** |
| `04_aero`（千禧稳态） | `1.100 ms` | **`0.100 ms`** | **11.0×** | **`-90.9%`** | — | — |
| `05_maximalist`（极繁稳态） | `0.887 ms` | **`0.075 ms`** | **11.8×** | **`-91.5%`** | `0.000%` | **`∞ dB`** |
| `06_ascii_crt`（字符 + `BackBufferCopy` + CRT） | `1.093 ms` | **`0.131 ms`** | **8.3×** | **`-88.0%`** | `0.000%` | **`∞ dB`** |
| `07_realism_ocean`（现实 35mm `t=2.10`） | `1.285 ms` | **`0.441 ms`** | **2.9×** | **`-65.7%`** | `1.359%` | `26.88 dB` |
| `07_realism_t160`（现实双浪退潮 `t=1.60`） | `1.402 ms` | **`0.437 ms`** | **3.2×** | **`-68.8%`** | `1.312%` | `26.82 dB` |
| `00_starry_t1_33`（星夜 T1 33% + 2× 丁达尔） | `1.663 ms` | **`1.083 ms`** | **1.5×** | **`-34.9%`** | `0.229%` | `42.74 dB` |
| `00_starry_t2_66`（星夜 T2 66%） | `1.586 ms` | **`1.170 ms`** | **1.4×** | **`-26.2%`** | — | — |
| `00_starry_t3_100`（星夜 T3 100%） | `1.477 ms` | **`0.913 ms`** | **1.6×** | **`-38.2%`** | `0.089%` | `49.58 dB` |
| `wave_ascii_to_realism`（1.1s 径向快门波） | `1.621 ms` | **`1.415 ms`** | **1.15×** | **`-12.7%`** | `0.001%` | **`68.30 dB`** |
| `wave_max_to_collage`（1.1s 极繁→拼贴波） | `1.537 ms` | **`0.984 ms`** | **1.56×** | **`-36.0%`** | `0.000%` | **`∞ dB`** |
| `ref_mobile_realism`（低性能/移动端参考） | `0.097 ms` | **`0.077 ms`** | **1.26×** | **`-20.6%`** | — | — |
| `ref_plain_1tex`（单贴图裸 Quad 参考） | `0.041 ms` | `0.043 ms` | — | — | — | — |

*(注：首轮 `after` 测得 `00_starry_t1_33 = 0.964 ms (-42.0%)`、`t2_66 = 0.963 ms (-39.3%)`、`t3_100 = 0.886 ms (-40.0%)`；在将 `realism_noise_lut.png` 改为精确 `vg_hash21` 格点并去掉 `journey_corridor_lighting.gdshader` 内 50 处双分支膨胀后，上表第二轮完整复测使 `wave_ascii_to_realism` 从 `2.075 ms` 降至 **`1.415 ms`**、全表 13 项场景零回退。)*

### 1.2 优化前后 8× 误差放大对比板

![1080p Vulkan 优化前后与 8× 误差对比板](../previews/whale-perf-before-after-20261206.png)

### 1.3 四大重负载舞台实机离屏验收总览

![四大重负载舞台与手牌叠层实机验收](../previews/whale-perf-stages-verify-20261206.png)

---

## 二、设计方案与根因修复（Design & Specs）

1. **GPU 稳态三着色器拆分（W1，13 文件）**：
   - 分层隔离基准暴露 `3,247` 行 `journey_corridor_lighting.gdshader` 严重拉低 Warp 占用率（`collage_CORRIDOR_ONLY` 单层即 `0.717 ms` = 纯贴图 `17.5×`）。桌面档按桶切换 `journey_corridor_steady_starry.gdshader`（`395 L`）、`journey_corridor_steady_art.gdshader`（`754 L`）、`journey_corridor_steady_realism.gdshader`（`941 L`），仅 `1.1s` 径向波期间使用全量着色器；低性能/移动端继续锁定 `journey_corridor_lighting_mobile.gdshader`。
   - **现实海洋**：将退潮期 `49%` 时长触发 `sw_end = 4`（双浪列各算 2 遍）重构为精确仿射 Porter-Duff 2 趟公式 `T(c) = k·c + p`（`mix(over(B,A), over(A,B), b_on_top)`，`wave_ascii_to_realism` `PSNR = 68.30 dB` 验证数学等价）；悬崖浪柱/径流/暗礁/唇边泡沫/灯塔雨雾全加边界门控。
   - **丁达尔与遮挡剔除**：`SkyBackdrop` 与双层 `Tyndall` 在全画幅世界/零光强时直接 `Visible = false`；`journey_tyndall_rays.gdshader` 采样 `12/6 → 8/4` 并将循环内 `exp()` 改为乘法递推；`journey_actor_lighting.gdshader` 门控 6 路 `lantern_bounce`；`ascii_crt_screen_postfx.gdshader` 中心低色散区复用单次 `screen_texture`；`NJourneyPropNode` 全 24 项 uniform 脏缓存；跳过 7 份未用 `*_sky_flow.png` 预热（`-13.1 MiB` 显存）；7 座舞台改为按需懒挂载。
2. **CPU 舞台与配饰合批（W2 / W3 / W4，18 文件）**：
   - **ASCII / 星夜**：`NAsciiBeastTheatreProps` 量化 `12 FPS` 闲置 / `24–28 FPS` 爆发、`NAsciiWaveFrontLayer` 锁 `16 FPS`；`StringSizeCache` / `AscentCache` / `HasCharCache`（上限 `4096`）彻底清零 `_Draw()` 内 HarfBuzz 测量；`DrawPhosphorString` `5–7 → 2` icalls；`NAsciiCrtScreenOverlay` 隐藏时停用 `BackBufferCopy` 并 `SetProcess(false)`；`NStarryBeastAuraProps` `30 → 0` `Vector2[]` 分配/帧。
   - **现实 / 极繁**：新增零分配 `PuffQuadBatch` 与 `CanvasTriBatch`，`NRealismAtmosphereLayer` **`~750–950 → ~28–36` icalls（`0 DrawSetTransform`）**，外提 `LighthouseBeamFrameParams`，`GetSprayPlumeTexture` 以 xxHash32 替换 `~379,520` 次 `MathF.Sin` 消除入战卡顿；`NMaximalistKaleidoscopeFinaleVfx` Phase A **576 道 AA `DrawLine` → 1 次 `CanvasItemAddTriangleArray`**（`~825 → ~20` icalls）。
   - **拼贴 / 立体 / 千禧 / 水墨 / 变形 / 铭牌**：拼贴（`7 FPS`）与立体（`9 FPS`，3 只 `FullWorldDove` 保持流畅）脏检查去空刷；千禧/水墨 64 段飘带各合为 **1 次** `CanvasItemAddTriangleArray`；`NImaginationNameplateController` 缓存 `StringName`、脏检查颜色/抖动并以 `stackalloc char` 取代 `StringBuilder`；`NImaginationBeastFormMorph` 常量 uniform 仅在 `StartMorph` 上传一次并在结束时释放 `prev_skin_tex`；全 8 态非活跃节点自动 `SetProcess(false)` 并接入 `ThingsPerfProfile.IsLowPerfEnabled`。
3. **手牌叠层、全局 Hook 与音频（W5，13 文件）**：
   - `NAsciiCardOverlay` 锁 `10 FPS`、`NAsciiPillScanOverlay` 锁 `15/10 FPS`、`RefreshHandOverlays` 合并为单趟；`ThingsAsciiEncoded` 跳过未变模式重算；`NScribbleSlashLayer` `ClearSlashes()` 休眠且清零每帧 300 次数组分配；`scribbled_rim.gdshader` 门控稳态 `vnoise`；`ThingsDisenchantedPower` 改为 `Volatile` + `ConditionalWeakTable` `O(1)` 快路径（含 `AfterCloned` / `PowerModel.Removed` 零漏判保证）；修复 `paint_surge` 未衰减；`ImaginationBeastBossMusicController` 切形态改非阻塞轮询预载（消除 `5 MiB` QOA 阻塞顿帧），≤50%/≤35% 血提前预载现实轨与尾奏。
   - 补齐 5 个手牌叠层与 `NAsciiCrtScreenOverlay` `SyncProcessState()` 的 `IsInstanceValid(this)` 守卫（拦截 `-AsciiCardPreview` 检出的 `ObjectDisposedException`）。
4. **F2 新上报缺陷修复**：
   - **`NMeltingCardOverlay.cs`（`#64302603` / `#82928353` / `#10d16007`）**：全档统一零回读 `TryTransferFrozenViewportHost`（移除全仓唯一运行时 `ViewportTexture.GetImage()`），在 `PlayMeltAway` / `PlayStabilize` / `NCard.OnAfflictionChanged` Prefix 同步解包 `NCard.Body`，并在 `RestoreCardBodyStatic` / `AttachBurnViewport` 拦截活跃 `NCardExhaustQuickVfx`，彻底消除延迟 `RemoveChild(body)` 误触 `_ExitTree()` 导致的 `NodePool<NCard>` 二次释放与崩溃。
   - **`JourneyActMusicController.cs`（`#64302603`）**：补齐 `try/catch`、`LoadThreadedGetStatus` 预检、`IsInstanceValid` 与 `StopImmediate` 安全排空；4 套音乐控制器加入 `ResourceLoader.HasCached` 预检。

---

## 三、衍生物清单（Derivatives & Intermediate Assets）

| 产物 | 路径 | 规格 / 说明 |
| --- | --- | --- |
| `realism_noise_lut.png` | `images/rooms/imagination_beast/realism_noise_lut.png` | `256×256` RGBA8（`199,457 B`，`compress/mode=0`，`mipmaps=false`，Alpha 钳制 `[1,255]`），`R` 通道按原版 `vg_hash21` float32 精确烘焙 |
| `journey_corridor_steady_starry.gdshader` | `shaders/backgrounds/` | `395 L`，星夜 T0–T3 稳态低寄存器着色器 |
| `journey_corridor_steady_art.gdshader` | `shaders/backgrounds/` | `754 L`，世界 1–6 稳态低寄存器着色器 |
| `journey_corridor_steady_realism.gdshader` | `shaders/backgrounds/` | `941 L`，世界 7 现实海洋稳态着色器（含 Porter-Duff 2 趟 + LUT） |
| 对比板与验收拼图 | `docs/previews/whale-perf-{before-after,stages-verify}-20261206.png` | 1080p Vulkan 8× 误差对比板 + 4 重负载实机验收 2×2 拼图 |
| 循环动图 | `docs/previews/whale-perf-{realism-loop,ascii-cards}-20261206.gif` | 30 帧现实活海洋循环 GIF + 24 帧 ASCII 手牌动态换位 GIF |

![精确 vg_hash21 256×256 无缝噪声查表](../previews/realism-noise-lut-20261206.png)

---

## 四、动画渲染 GIF（已解码复核）

![现实主义 35mm 活海洋 30 帧循环验收 GIF](../previews/whale-perf-realism-loop-20261206.gif)

![字符化手牌叠层 24 帧首位切换验收 GIF](../previews/whale-perf-ascii-cards-20261206.gif)

---

## 五、全量验证记录

- **双渲染器着色器编译**：`83/83` `.gdshader` 在 **Vulkan 1.4 Forward+** 与 **OpenGL 3.3 Compatibility** 均 `loaded=83 failed=0`，`SHADERS_RENDERED_OK`。
- **本地化静态审计**：`sts2_localization_audit` `powers.json`（`432` 键）`missing_keys=0, issue_count=0`。
- **双版本 Release 构建**：`v114.0` 与 `v111.1` 均 `0` 警告 `0` 错误；`verify_project.py`、`verify_fmod.py`、`SavedProperty`（`47` 类）、`HarmonyTargetProbe`（`3.0.2.0`）全绿。
- **PCK 内容校验**：`savepack=4357`，**`0` `.bptc.ctex`**，`sun_moon=7`、`imagination=9`、`journey=8`、`steady=3`、`lut=2`。
- **原生 Godot/C# 探针**：双版 `ImaginationBeast` 动作回归 PASS、双版 `SunAndMoon` 动作回归（含新增 `NCardExhaustQuickVfx` 防二次释放断言）PASS、`JourneyEvents`（`4,189` 断言，含 `ThingsRoadNotTaken` `FromChooseACardScreen` + `DeprecatedCard` + `Swift` 附魔）PASS、`JourneyCorridor`（`224` 断言）PASS、`Ascii`（162 帧）/ `AsciiCard`（48 帧）/ `Maximalist`（195 帧）/ `RealismOcean`（60 帧）/ `Mobile` 离屏渲染 PASS、`Act3LowPerfCompareProbe`（17/17 轻量着色器 + 燃蚀透明孔洞）PASS。
- **统一包验收**：`UnifiedPackageProbe`（`v111.1` `511` / `v114.0` `521` 模型）PASS；`UnifiedStartupProbe`（`v114.0` `2388` 模型 Hash `3235850801` / `v111.1` `2171` 模型 Hash `259608082`）PASS；`STS2_Things-3.0.2-unified.zip`（`502,576,378 B`）`ZIP_CRC_OK`。
