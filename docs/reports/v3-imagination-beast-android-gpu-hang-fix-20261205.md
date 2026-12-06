# 第三幕 Boss 想象之兽 Android / Adreno 642L GPU 挂起（`EDEADLK`）排查与轻量移动端着色器加固报告

- **日期**：`2026-12-05`
- **版本**：`STS2_Things 3.0.0`（双版本统一包：`v0.114.0` + `v0.111.1`）
- **输入日志**：`sts2(3).log`（2,458 行）、`godot(3).log`（2,644 行）
- **测试环境**：Android ARM64（`STS2Mobile`，`.NET 9.0.7` 上报 `Linux 5.4.254`）、Qualcomm Adreno 642L（`V@0530.57`）、OpenGL ES 3.2 Compatibility（`GLES shader cache: requested=off`）、11 个模组

---

## 1. 结论速览

1. **已确认为最新 Batch 1+ `v3.0.0` 构建，且普通长廊优化成效显著**：
   - `OnPlayWrapper` 告警 `0` 条、`SavedProperty` 告警 `0` 条。
   - 相比旧版进入彩窗麻雀时的 **`1,558,665,433 B`（~1,486 MiB）**，新版进入第三幕 Boss `THINGS_IMAGINATION_BEAST_BOSS_ENCOUNTER`（预载 135 项资产，`4,524 ms`）原生内存降至 **`1,040,447,313 B`（~992 MiB，下降约 500 MiB）**。
   - 玩家顺利通过前置第三幕遭遇，并在想象之兽第 1 回合流畅打出 **13 张牌**（`SCAVENGE`、`FERAL`、`CLAW` × 7、`THINGS_SURRENDER`、`HOLOGRAM`、`COOLHEADED`、`TRICK_MAGIC_CARD` × 4、`BEAM_CELL`，原生内存 `1,064,219,617 B`）。
2. **精确崩溃根因**：
   - 崩溃现场（`sts2(3).log:2336-2345`、`godot(3).log:2644`）：`Monster THINGS_IMAGINATION_BEAST performing move DEBUFF_WEAK` 后立即出现两次 `Adreno-GSL: IOCTL_KGSL_GPU_COMMAND failed: errno 35 Resource deadlock would occur`（KGSL GPU 超时复位/死锁，跳过 GPU snapshot），随后进程重启。
   - `DEBUFF_WEAK` 并非想象之兽原生招式，而是玩家打出 **`THINGS_SURRENDER`**（`Cards/ThingsSurrender.cs`）注入的纯虚弱动作（零 Mod VFX/Shader/音效）。
   - `CLAW` × 7 + `BEAM_CELL` + `HextechAttackReplayPower` 在第 1 回合极可能将 Boss 压至 **`HP ≤ 50%`**，在 `DEBUFF_WEAK` 结束进入第 2 回合初（`ThingsImaginationBeast.AfterSideTurnStart`）立即触发 **`SwitchToFormAsync("realism", triggerRadialWave: true, forceImmediateMove: true)`**。
   - 此时 `NJourneyCorridorBackground.EnsureImaginationStyleRuntimeReady()` 同时执行两项对移动 Tile-Based GPU 致命的操作：
     - 将基础长廊/天空着色器（`192 + 459 = 651` 行）热替换为 **5,147 行（268.5 KB）完整 Uber-Shader**（`journey_corridor_lighting.gdshader` 3,229 行 + `journey_sky_backdrop.gdshader` 1,918 行，含约 2,313 个局部变量、274 处 `if`、动态边界 `for` 循环 `pass_limit`/`sw_end`、三元 `?:` 采样器选择器与 104 处静态 `texture()` 展开），其中 `Realism`（`mode == 7`）单像素峰值可达 **~179 次 `vg_vnoise` ≈ 717 次哈希 × `2412×1080` ≈ 18.6 亿次哈希/帧**，直接触发 Adreno 642L KGSL TDR（`errno 35 EDEADLK`）。
     - `MountTheatreStages()` 在首帧同步一次性挂载 **全部 7 套剧场舞台**（257 个节点 + 9 张未预载 PNG 合计 2.54 MB + `NRealismTheatreStage` 25,600 次 `Image.SetPixel`），且 `DiscoverSceneBindings()` 存在无条件挂载 `NAsciiCrtScreenOverlay`（全屏 `BackBufferCopy`）泄漏。
3. **顺带发现并修复的 GLSL ES 3.00 未定义行为与小防护**：
   - `shaders/cards/scribbled_rim.gdshader:153` 存在真实的 **`pow(负数, 2.0)`**（GLSL ES 3.00 规范下产生 NaN），`:114` 缺少 `max(..., 0.0)`，`:68` 存在反向 `smoothstep(0.32, 0.04, UV.y)`。
   - `ThingsImaginationBeast.cs:351`、`NStarryBeastVfx.cs:217-229` 补齐 `IsInsideTree()` 防护。
4. **PC 端零影响保证**：
   - **绝不按 `gl_compatibility` 分流**（所有 PC 预览探针均使用 `gl_compatibility` 运行于桌面显卡）；仅在真实移动 OS（Android/iOS，`OS.HasFeature` / `OS.GetName` / `OperatingSystem`）或移动 GPU 适配器（`Adreno`/`Mali`/`PowerVR`/`Xclipse`/`Immortalis`）或探针显式开关 `ForceLightweightImaginationShadersForProbe = true` 时启用移动端轻量路径。
   - 桌面 PC Forward+（D3D12/Vulkan）、桌面 `gl_compatibility` 视觉探针、联机战斗逻辑确定性 **100% 原样保留**。

---

## 2. 着色器体积与复杂度对比

| 着色器 | 桌面完整版 | 移动端轻量版 | 缩减幅度 | 关键优化 |
| --- | ---: | ---: | ---: | --- |
| `journey_corridor_lighting*.gdshader` | `3,229` 行 / `173,832 B` | **`499` 行 / `24,774 B`** | **-84.5% 行 / -85.7% 字节** | 零 `for` 循环、零 `pow()`、零 `vnoise` 风暴、零三元采样器、零反向 `smoothstep()`、非 mipmap 贴图改 `filter_linear` |
| `journey_sky_backdrop*.gdshader` | `1,918` 行 / `94,687 B` | **`411` 行 / `19,049 B`** | **-78.6% 行 / -79.9% 字节** | 零动态循环、零 `pow()`、零三元采样器、全画幅世界（`mode 1..7`）提前 `discard` 省 100% 天空 ALU |
| **合计** | **`5,147` 行 / `268,519 B`** | **`910` 行 / `43,823 B`** | **-82.3% 行 / -83.7% 字节** | 保持与桌面版 **100% 一致的 uniform 契约** 与 **全部 8 套 `2048×960` 原画 + 径向波过渡** |

*(参考：普通长廊基础版 `journey_corridor_lighting_base.gdshader` = 192 行 / 8,830 B，`journey_sky_backdrop_base.gdshader` = 459 行 / 19,680 B；移动端天空版甚至比普通基础版更小。)*

---

## 3. 改动文件清单

- **新增** `shaders/backgrounds/journey_corridor_lighting_mobile.gdshader`（499 行）：
  - 支持全部 8 种想象之兽形态的真实 `2048×960` 手绘原画与低开销 `sin/cos/exp` 签名动效：
    - `0: StarryNight`（单采样流动油画 + 普鲁士蓝冷静地板 + 渐进 0%→33%→66%→100% 涂绘）
    - `1: Collage`（7 FPS 呼吸 + 暖黄铜微光）
    - `2: Picasso`（9 FPS 画廊暖光）
    - `3: InkWash`（`y=0.515` 河谷薄雾微漂，无 `pow()`）
    - `4: Aero`（`y>0.542` 浅滩水波与焦散）
    - `5: Maximalist`（鎏金光泽扫过）
    - `6: Ascii`（12 FPS **内联 CRT 扫描线**与滚扫，替代高开销全屏 `BackBufferCopy`）
    - `7: Realism`（`y=0.373..0.540` 远海轻涌 + `(0.2907, 0.1120)` 旋转灯塔光晕/光锥 + 湿玄武岩微反光，零 FBM）
  - 保留 `Realism` 六叶快门光学波纹（含前缘冷灰去饱和 + 银白闪边）与通用画笔径向波纹，直接展开 `if (target_mask > 0.002)` / `if (wave_on && target_mask < 0.998)` 采样。
- **新增** `shaders/backgrounds/journey_sky_backdrop_mobile.gdshader`（411 行）：
  - 保留日/暮/夜/日食程序天空（修复全部反向 `smoothstep` 并保护 `atan` 零向量）、星夜全景精确拱窗构图（3 号拱窗居中金月）、全画幅世界提前 `discard` 与无循环径向波交叉渐变。
- **修改** `STS2_Things/Visuals/NJourneyCorridorBackground.cs`：
  - 新增 `MobileCorridorLightingShaderPath`、`MobileSkyBackdropShaderPath`、`public static bool ForceLightweightImaginationShadersForProbe`、`public static bool IsMobileRuntime()`（兼容 `STS2Mobile` `.NET` 报 Linux 的场景，带类型化 `catch (Exception ex)` 与 `Log.Debug`）。
  - `EnsureImaginationShadersUpgraded()` 在移动端自动切换至 `*_mobile.gdshader` 并仅输出一次 `[INFO]` 日志。
  - `MountTheatreStages()` / `ApplyAllParameters()` 在移动端按需单舞台懒挂载（星夜 `0/7`、切入现实主义 `1/7`）且仅对 `IsMounted == true` 舞台执行 `.Sync()`；桌面端保持一次性挂载全 7 舞台不变。
  - 修复 `DiscoverSceneBindings()` 无条件调用 `EnsureAsciiCrtOverlayMounted()` 的 `BackBufferCopy` 泄漏；`SyncAsciiCrtScreenOverlay()` 在移动端跳过挂载全屏 `BackBufferCopy`。
- **修改** `STS2_Things/Encounters/ThingsImaginationBeastBossEncounter.cs`：
  - `ExtraAssetPaths` 在移动端改为预载 `*_mobile.gdshader`，避免入战预载 5,147 行完整着色器。
- **修改** `shaders/cards/scribbled_rim.gdshader`：
  - 修复 L153 `pow((coord - (front - 0.03)) * 13.0, 2.0)` 负数底数 NaN、L114 `max(..., 0.0)`、L119-120 `pow(..., 2.0)` 改平方乘法、L68 反向 `smoothstep`。
- **修改** `STS2_Things/Monsters/ThingsImaginationBeast.cs`（L351）与 `STS2_Things/Visuals/NStarryBeastVfx.cs`（L217-229）：
  - 补齐 `IsInsideTree()` 防护。
- **新增** `tools/CaveGodProbe/ImaginationMobileShaderProbe.cs`（并接入 `CaveGodProbeNode.cs` `--imagination-mobile-preview` 与 `scripts/test-imagination-beast.ps1 -MobilePreview`）：
  - 端到端断言桌面基线不变、移动端 `ExtraAssetPaths` 与材质热升级命中 `*_mobile.gdshader`、星夜 `0/7` 舞台 / 现实主义 `1/7` 舞台懒挂载、`Ascii` 模式下 `NAsciiCrtScreenOverlay` 不挂载、渲染全部 8 世界 + 33% 渐进涂绘 + `Starry -> Realism` 快门波纹 + `scribbled_rim`（`dissolve_mode=0, effect_amount=0.45`）零 NaN 零黑屏零 `stderr`。

---

## 4. 实机渲染预览（`gl_compatibility`、`stderr = 0 B`）

![关键过渡序列](../previews/mobile_imagination_transition_strip.png)

![移动端八大世界总览](../previews/mobile_imagination_8_worlds_sheet.png)

---

## 5. 构建与探针验证矩阵

| 验证项 | 目标版本 | 结果 | 关键指标 |
| --- | --- | :---: | --- |
| `scripts/build-all.ps1 -Configuration Release -SkipBehaviorProbe -SkipVisualProbe`（含全新 PCK 导出） | `v114.0` + `v111.1` | **PASS** | `source audit` / `FMOD audit` PASS；`0` `CS*` 编译告警（`v114.0` 仅 3 条 `VBCSCompiler` 瞬时清理锁 `MSB3061`）；`SavedProperty` 47 类 PASS；`HarmonyTargetProbe` PASS；两枚 `*_mobile.gdshader` 已打入 PCK |
| `UnifiedPackageProbe` | `v111.1` / `v114.0` | **PASS** | `v111.1`: `models=511`；`v114.0`: `models=521` |
| `scripts/test-imagination-beast.ps1 -MobilePreview` | `v114.0` | **PASS** | `stderr = 0 B`；全 8 世界 + 33% + 径向波 + `scribbled_rim`（`opaque=559`, `0` NaN）；`maxDelta=1.388`；`0/7` → `1/7` 懒挂载与 CRT 跳过断言全绿 |
| `scripts/test-imagination-beast.ps1 -MobilePreview` | `v111.1` | **PASS** | `0` 警告 `0` 错误；全断言与像素签名一致（`maxDelta=1.388`） |
| `scripts/test-imagination-beast.ps1`（桌面完整着色器基线） | `v114.0` | **PASS** | `ThingsImaginationBeast action regression: PASS` |
| `scripts/test-stained-glass-sparrows.ps1`（含 `TEST 11` 释放恢复） | `v114.0` | **PASS** | `refract=19/40`，原生 Spine `animations=8` |
| 统一 ZIP 打包 + `testzip()` CRC + 流式 SHA-256 | `v3.0.0` | **PASS** | 4 项扁平文件逐一匹配，`SHA256SUMS.txt` 已同步 |

---

## 6. 交付产物与校验和

- **发布包**：`dist/v3.0.0/STS2_Things-3.0.0-unified.zip`
  - **大小**：`430,505,130 B`（`410.56 MiB`）
  - **SHA-256**：`4B9BC473C5E042E64A148F4F3B358CBA5AE055F781E2339C040AB0FDB004F537`
- **包内 4 文件**：
  - `STS2_Things.json` — `297 B` — `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972`
  - `STS2_Things.dll` — `13,421,056 B` — `7DFA939817B32405E56AB40CC1E5EA2AF606F914A6B0D9DDE92760AAD40F34A6`
  - `STS2_Things.pck` — `819,989,648 B` — `64A0B9930844A6E4A5AFC013CD68FCF8715B19A2CB1510554AC310199BA5A1A8`
  - `STS2_Things.BaseLibBridge.dll` — `18,432 B` — `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0`
- **校验清单**：`dist/v3.0.0/SHA256SUMS.txt`（已更新）；`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）未改动。
- **未执行动作**：未安装到 Steam `mods/`，未修改玩家存档，未写入 F2 后台分流，未推送远端或发布至工坊/GitHub/R2。

> **备注**：`godot(3).log:2616, 2626` 在连续打出 `CLAW` 时的两条 `ERROR: Condition "!is_inside_tree()" is true at: can_process` 并非 `STS2_Things` 直接调用 `CanProcess()` 所致（全仓 0 调用，疑似原版 `NScratchVfx` 粒子或离树骨骼查询），本次已补齐相关 `IsInsideTree()` 防护，且该日志本身不导致崩溃。
