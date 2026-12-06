# 尖塔：琐事 3.0.2 / STS2 Things 3.0.2

> **发布日期**：2026-12-06  
> **版本范围**：`v3.0.1`（`7a11b97d`）→ **`v3.0.2`**  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版，`511` 模型）** 与 **`v0.114.0`（public-beta 恐惧 / 急速模式，`521` 模型）** —— 单一四文件统一包自动识别加载，**零 `RitsuLib` / `BaseLib` 前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.0.2`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.2) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.0.2/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

- **第三幕 Boss《想象之兽（鲸鱼）》全链路 GPU + CPU + 音频深度性能优化（响应玩家掉帧反馈 / F2 `#512ec1d6`）**：
  - **稳态着色器三拆降寄存器压力（默认高画质档零画损提速 `8.3×–14.0×`）**：将原 `3,247` 行巨型 `journey_corridor_lighting.gdshader` 仅保留给 `1.1s` 径向波转场，新增 3 套轻量稳态着色器（`steady_starry` `395` 行、`steady_art` `754` 行、`steady_realism` `941` 行）；1080p Vulkan 实测世界 1–6（拼贴/立体/水墨/千禧/极繁/字符+CRT）GPU 耗时 **`0.887–1.100 ms → 0.068–0.131 ms`（`-88.0% ~ -92.8%`，`MAE = 0.000%` / `PSNR = ∞ dB` 逐像素完全一致）**；
  - **《现实之兽》35mm 活海洋提速 `2.9×–3.2×`**：修复双浪列退潮期 `sw_end = 4` 重复计算 `100%` 的 Bug（改为精确仿射 Porter-Duff 2 趟合批），对悬崖浪柱/暗礁/雨雾加边界裁剪，并预烘焙精确 `vg_hash21` 无缝 `256×256` RGBA 噪声查表 `realism_noise_lut.png`（`compress/mode=0`），GPU 耗时 **`1.285/1.402 ms → 0.441/0.437 ms`（`-65.7% / -68.8%`）**；同步优化 `journey_tyndall_rays`（递推 `exp` + `8/4` 抖动采样）、星夜 T1–T2 未涂绘跳过、全世界天空/光柱 `Visible = false` 遮挡剔除、转场波纹领口带宽裁剪与 7 份未用 `*_sky_flow.png` 跳过预热（`-13.1 MiB` 显存），`wave_ascii_to_realism` **`1.621 → 1.415 ms`（`-12.7%`，`PSNR = 68.30 dB`）**、`wave_max_to_collage` **`1.537 → 0.984 ms`（`-36.0%`）**、星夜 T1–T3 **`-34.9% ~ -42.0%`**、低性能/移动端 `mobile_realism` **`-20.6%`**；
  - **CPU `_Draw()` / HarfBuzz / 场景舞台全面合批与休眠**：
    - **字符形态**：`NAsciiBeastTheatreProps` 量化至原生 CRT 节拍（闲置 `12 FPS` / 爆发 `24–28 FPS`）、`NAsciiWaveFrontLayer` 锁 `16 FPS`，新增有界字体度量缓存清零 `_Draw()` 内 HarfBuzz `GetStringSize`/`GetAscent` 调用，`DrawPhosphorString` 5 趟→2 趟，CRT 关闭时切换 `BackBufferCopy.CopyMode = Disabled` 并休眠；
    - **现实 & 极繁形态**：`NRealismAtmosphereLayer` 合并全部雾团/雨丝/涟漪并外提灯塔光柱三角函数（`~750–950 → ~28–36` icalls、`0 DrawSetTransform`），`GetSprayPlumeTexture` 消除入战约 `38` 万次 `MathF.Sin` 卡顿（改用 xxHash32 整数哈希）；极繁万花筒 576 道 AA 线段合批为 **1 次** `CanvasItemAddTriangleArray`；
    - **拼贴 / 立体 / 千禧 / 水墨 / 变形 / 铭牌**：修复拼贴（`7 FPS`）与立体（`9 FPS`，保留 3 只平滑白鸽）的 60–144 FPS 空刷与重复变换写入，千禧/水墨 64 段飘带各合为 **1 次**三角数组，铭牌缓存 `StringName` + 脏检查 + `stackalloc char`，全 8 态非活跃配饰与变形节点自动 `SetProcess(false)` 休眠并接入 `ThingsPerfProfile.IsLowPerfEnabled`（30 FPS 与密度缩放），7 座舞台改为按需懒挂载；
  - **手牌叠层、全局 Hook 与 Boss BGM 去卡顿**：`NAsciiCardOverlay` 锁 `10 FPS` 量化刷新并合并 `RefreshHandOverlays` 为单趟、消除 `ThingsAsciiEncoded` 抽/打牌 `O(N²–N³)` 级联重算、`NScribbleSlashLayer` 清除时停用 `_Process` 且清零每帧 `300` 个数组分配、`scribbled_rim.gdshader` 跳过稳态 `vnoise`、`ThingsDisenchantedPower` 改 `O(1)` 弱表快路径（避免非现实战斗全表扫描）、修复鲸鱼材质 `paint_surge` 未衰减问题；形态切换 BGM 改非阻塞轮询预载（消除切形态首帧阻塞读取 `5 MiB` QOA 导致的顿帧），≤50% 血提前预载现实轨、≤35% 血预载终结尾奏。
- **修复《日 · 月 · 明》第三阶段燃蚀耗尽崩溃 / `NCard` 对象池二次释放（F2 `#64302603` / `#82928353` / `#10d16007`）**：
  - 解决「太阳 BOSS 烧毁储君《王权之剑》等手牌时崩溃 / 闪退 / `NodePool<NCard>` 重复释放」问题：`NMeltingCardOverlay.PlayMeltAway` 在桌面与低性能档统一改为零回读 GPU `TryTransferFrozenViewportHost`（保留 1.5× / 1.0× 超采样，彻底移除全仓唯一运行时 `ViewportTexture.GetImage()` 同步回读），在 `PlayMeltAway`、`PlayStabilize` 与 `NCard.OnAfflictionChanged` Prefix 同步解包 `NCard.Body`，并在 `RestoreCardBodyStatic` / `AttachBurnViewport` 增加 `NCardExhaustQuickVfx` 活跃守卫（防止延迟 `RemoveChild(body)` 误触 `NCardExhaustQuickVfx._ExitTree()` 提前释放手牌节点）。
- **修复第三幕章节音乐异步加载异常（F2 `#64302603`）**：
  - 修复 `JourneyActMusicController.LoadStemStream` 未捕获 Godot `ResourceLoader.LoadThreadedGet` 抛出 `InvalidOperationException (Handle is not initialized)` 及 `StopImmediate` 直接清空请求表引发 `Invalid Task ID` 的问题，并在全 4 套音乐控制器加入 `ResourceLoader.HasCached` 预检去重。
- **优化《旧货回收井》（`ThingsRoadNotTaken`）选项一选牌体验**：
  - 由 `FromSimpleGrid`（原版网格界面忽略取消按钮）切换为原生三卡横排 **`CardSelectCmd.FromChooseACardScreen(..., canSkip: true)`**，支持单击直选与真正跳过返回；过滤已卸载模组残留的 `DeprecatedCard`；完整保留被跳过卡牌的**附魔（`Enchantment`）**并补齐 `FinalizeUpgradeInternal()`。
- **第三幕 14 个怪物能力按阶段动态说明与悬浮框裁剪**：
  - 为《想象之兽》「流笔星潮」（10 态动态 `SmartDescriptionLocKey` + `ExtraHoverTips` 从常驻 10 框裁剪至仅当前画风 `1–3` 框，原型 `0` 框）、「祛魅」（副框 `7→0`）、《日 · 月 · 明》「日月轮替」（去剧透 + 补齐 0 HP 过渡态）、「月霜」/「日灼」/「合朔蚀冠」，以及锅炉气压、入画、跳帮滑索、巡夜、蚀日、餐桌礼仪、重构、车速、反客为主等 **14 个**第三幕能力接入按当前形态/阶段动态切换的描述与悬停条（更新 17 键 `ZHS -39.6% / ENG -41.0%`，`sts2_localization_audit` `432` 键 `0` 问题）。

---

## English Release Notes

- **Comprehensive Act III Boss *Beast of Imagination* (Whale) Performance Optimization (F2 `#512ec1d6`)**:
  - **Steady-State Shader Split (`8.3×–14.0×` Faster on Default Quality, Zero Visual Loss)**: Split the monolithic `3,247`-line `journey_corridor_lighting.gdshader` into 3 low-VGPR steady-state shaders (`steady_starry` `395 L`, `steady_art` `754 L`, `steady_realism` `941 L`), keeping the full uber-shader only during `1.1s` radial wave transitions. On 1080p Vulkan, Worlds 1–6 dropped **`0.887–1.100 ms → 0.068–0.131 ms` (`-88.0% to -92.8%`, `MAE = 0.000%` / `PSNR = ∞ dB` bit-identical)**.
  - **Realism 35mm Live Ocean (`2.9×–3.2×` Faster)**: Fixed duplicate `4×` swash evaluation during retreat via exact affine Porter-Duff 2-pass blending, gated cliff/shelf/rain-mist noise, and baked an exact `vg_hash21` seamless `256×256` RGBA noise LUT (`realism_noise_lut.png`, `compress/mode=0`), cutting **`1.285/1.402 ms → 0.441/0.437 ms` (`-65.7% / -68.8%`)**. Also optimized `journey_tyndall_rays` (incremental `exp` + `8/4` dithered taps), Starry Night T1–T2 early skip, occluded sky/ray `Visible = false` culling, wave collar band guards, and skipped 7 unused `*_sky_flow.png` prewarms (`-13.1 MiB` VRAM). Transition waves dropped **`-12.7%`** (`PSNR = 68.30 dB`) / **`-36.0%`**, Starry T1–T3 **`-34.9% to -42.0%`**, and `mobile_realism` **`-20.6%`**.
  - **CPU `_Draw()` / HarfBuzz Batching & Idle Sleep**: Quantized ASCII props (`12 FPS` idle / `24–28 FPS` bursts) and wave front (`16 FPS`) with bounded font-metric caches (0 HarfBuzz metric calls in `_Draw()`), reduced `DrawPhosphorString` to 2 passes, disabled inactive CRT `BackBufferCopy`; batched `NRealismAtmosphereLayer` (`~750–950 → ~28–36` icalls, `0 DrawSetTransform`) and replaced ~380k `MathF.Sin` spawn calls in `GetSprayPlumeTexture` with xxHash32; batched Maximalist Kaleidoscope's 576 AA lines into **1** `CanvasItemAddTriangleArray` call; eliminated 60–144 FPS stop-motion rewrite leaks on Collage (`7 FPS`) and Picasso (`9 FPS`, keeping smooth doves); batched 64-quad ribbons on Aero & InkWash; cached `StringName` + `stackalloc` nameplate formatting; added `SetProcess(false)` sleep, lazy mounting for all 7 stages, and `ThingsPerfProfile.IsLowPerfEnabled` 30 FPS / density scaling.
  - **Card Overlays, Hooks & Non-Blocking BGM**: Quantized `NAsciiCardOverlay` (`10 FPS`) and collapsed `RefreshHandOverlays` to a single pass; removed `O(N²–N³)` `ThingsAsciiEncoded` draw/play sync cascades; put cleared `NScribbleSlashLayer` nodes to sleep with 0 per-frame allocations; skipped steady-state `vnoise` in `scribbled_rim.gdshader`; replaced global `ThingsDisenchantedPower` scans with an `O(1)` `ConditionalWeakTable` fast path; decayed `paint_surge` on the whale shader; made boss BGM form switches poll threaded loads non-blockingly (removing the `5 MiB` QOA frame-0 transition hitch) and prewarmed Realism/defeat stems early.
- **Fixed *Sun & Moon* Phase 3 Melting Exhaust Crash / `NCard` Pool Double-Free (F2 `#64302603` / `#82928353` / `#10d16007`)**:
  - Unified `NMeltingCardOverlay.PlayMeltAway` onto zero-readback GPU `TryTransferFrozenViewportHost` across both Desktop (`1.5×`) and Low-Perf (`1.0×`), eliminating the mod's only runtime `ViewportTexture.GetImage()` readback. Unwraps `NCard.Body` synchronously in `PlayMeltAway`, `PlayStabilize`, and `NCard.OnAfflictionChanged`, and guards `RestoreCardBodyStatic` / `AttachBurnViewport` whenever a live `NCardExhaustQuickVfx` is attached (preventing premature `_ExitTree()` pool double-free when exhausting *Sovereign Blade* or other smoldering cards).
- **Fixed Act III Adaptive Music `LoadThreadedGet` Exception (F2 `#64302603`)**:
  - Added `try/catch`, `LoadThreadedGetStatus` pre-checks, `IsInstanceValid` checks, and safe `StopImmediate` preload draining in `JourneyActMusicController`, plus `ResourceLoader.HasCached` deduplication across all 4 music controllers.
- **Improved *The Road Not Taken* (`ThingsRoadNotTaken`) Option 1 Picker**:
  - Switched from `FromSimpleGrid` to native 3-card horizontal `CardSelectCmd.FromChooseACardScreen(..., canSkip: true)` (real Skip/Cancel support), filtered out `DeprecatedCard` from uninstalled mods, and preserved card **Enchantments** + `FinalizeUpgradeInternal()`.
- **Dynamic Phase-Scoped Tooltips for 14 Act III Monster Powers**:
  - Updated *Flowing Scribbles* (10-state dynamic `SmartDescriptionLocKey`, trimming `ExtraHoverTips` from 10 permanent tips to `1–3` active-style tips / `0` base), *Disenchanted* (`7 → 0` sub-tips), *Celestial Cycle* (spoiler-free static text + 0 HP transition state), *Lunar Frost* / *Solar Scorch*, and 9 other Act III enemy powers to display only currently relevant descriptions and hover tips (`ZHS -39.6% / ENG -41.0%` across 17 updated keys; `sts2_localization_audit`: 432 keys, 0 issues).

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.0.2-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`706,554,421` B**（`673.82 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.2-unified.zip` | `502,576,378` | `479.29 MiB` | `7df90726c4450b891972bbc40c3f4332e734a138b77c46b5ac5f4bc661c8e8a1` |
| `STS2_Things.json` | `297` | `297 B` | `abaeb6040c28df1aeaf66bb80bc20c23068e4be57eaa3406472607eb4d1ff809` |
| `STS2_Things.dll` | `14,320,128` | `13.66 MiB` | `8ed1ec2f11f603675a3e72f4e5822a8878dc95d7cedbc510695d6d4f7a7c4ce2` |
| `STS2_Things.pck` | `692,215,564` | `660.15 MiB` | `b4a73b5997d36399c19682629e18730a8655f795145500814d01eef0dbb57184` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `dafefe29e95360d2ed6d6131f3d5fea03a0cd66be7e30f57f69f337d54f8eb70` |

> 嵌入式目标载荷校验：`v111.1`（`511` 模型，`7,127,040 B`，`0876c31d04b15f6e60d95b4a54bd0dc72dcbaa109d06c7acc4dbecb269234823`） · `v114.0`（`521` 模型，`7,175,680 B`，`4ff2965b4d448cb796282f4ba8f8ef50eca452f52a5cf8c5c897384d7e1128a0`）。
