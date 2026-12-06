# `v3.0.0` 首批试玩反馈全量排查、D3D12 崩溃根治与 A10 双 Boss 解锁加固报告（2026-12-05）

> **版本**：`STS2_Things v3.0.0`（未升版；未覆盖 Steam `mods/`；未修改玩家存档；未推送公开 `origin` 或发布至工坊 / GitHub Release / R2）  
> **覆盖输入**：
> - **F2 诊断上报（3 份 `v3.0.0.0`）**：`4495d0e2-8c10-4c98-ac42-b924d989fea4`、`811ddd1b-1b31-4a13-9cb4-70fad1a382df`、`455895aa-140d-4520-a4a8-4334a137ca50`
> - **玩家本地 Godot 日志（3 份）**：`godot (1).log`（GTX 1650 · D3D12）、`godot (2).log`（同机重启继续存档 · D3D12）、`godot2026-12-05T17.45.38.log`（RTX 4060 Laptop · D3D12，仅 4 个 Mod）
> - **专项需求**：A10（`DoubleBoss`）难度在第三幕「征程」击杀首位 Boss 后稳定解锁相邻 Boss，避免只打一个 Boss。

---

## 1. 根因总览与修复矩阵

| 优先级 | 来源 / 报告 ID | 现象 | 归因 | 根因摘要 | 状态 |
| :---: | --- | --- | --- | --- | :---: |
| **P0** | `godot (1).log` / `godot (2).log` / `godot2026-12-05T17.45.38.log` | 进入第三幕 `THINGS_JOURNEY` 1 层 `THINGS_TETRA_CONSTRUCT_WEAK` 首帧原生挂死/闪退（无 C# 堆栈），重启续档仍必崩 | **`STS2_Things`** | `journey_corridor_lighting.gdshader` 与 `journey_sky_backdrop.gdshader` 分别有 **33× / 35×** 八态世界采样调用（且 `realism_apply_swash_train` 展开 **264 份**），在 Windows 默认 `D3D12 Forward+`（无 PSO 缓存）经 `spirv2dxil` / `nir_inline_functions` 展开至 **208,928 语句（~376K 行）**，触发栈溢出 / OOM / TDR 超时 | **已根治** |
| **P0** | F2 `4495d0e2` | 日与月 Boss 战打出被「灼烧（`ThingsMelting`）」牌即卡死（附 `F[18]` 6 次三角化报错） | **`STS2_Things`**（自动分流误归因至 `Downfall`） | `NPlayerHand.StartCardPlay` 执行 `holder.Reparent(this)` 触发 `_ExitTree()` 时 `data.blocked > 0`，同步 `DetachBurnViewport()` 导致 `NCard.Body` 仍挂在被 `QueueFree` 的 `SubViewport` 下；`NSunAndMoonCelestialVfx.DrawTri` 在大坐标下触发 Godot `Triangulate::area()` float32 精度抵消 | **已修复** |
| **P1** | F2 `811ddd1b` | 多人模式《悬赏令》一次只能结算一个人的效果（同源《加急邮件》） | **`STS2_Things`** | `new Rng(Owner, Id, actIndex + 101)` 依赖玩家槽位导致 2P 标记不同精英；且 `BeforeCombatStart` 未去重，共享标记时重复强化 `1.20^N` 血 / `+2N` 力 | **已修复** |
| **P1** | F2 `455895aa` (`F[6]` + `F[7]–F[22]`) | 悬垂怪齐射 203 次三角化报错，死亡时 `SubViewport.SetSize` 超显卡上限 | **`STS2_Things`** | `ThingsScaleUpPower` 对 `ThingsBloodwingMoth` 缩放时，`NHangingCreatureVisuals._Process` 每帧复利 `_variantScale *= Scale`，6 轮补间膨胀至 `~1.35e4×`（坐标 `~2e6 px`、`SubViewport ~3.6e7 px`） | **已修复** |
| **P1** | 专项需求 | 第三幕 A10 打完首位 Boss 解锁旁边 Boss 的边界加固 | **`STS2_Things`** | 动态桥接已存在但存在 5 处边界缺口：终幕校验、`RoomType.Boss` 误计入 `MapPointHistory`、战斗中提前亮桥、`WingedBoots` 跨桥误扣次数、缺少双向隐藏 `_paths` 节拍点与专属悬浮提示；另补 `ActLikeIt2` 预交换双 Boss 无 RNG 原地归一化 | **已加固** |
| **P2** | `godot (1).log` / `godot (2).log` | `RitsuLib` 先加载时拼贴牌 `CollagedCardOnPlayPatch` 命中 0 处、部分自定义音效泄漏至 FMOD、`BaseLib` 2 条 `[SavedProperty]` 告警 | **`STS2_Things`** | 补丁优先级与外部 `OnPlay` 包装识别缺失；`SfxCmd.Play` 被提前 JIT 内联；死 `[SavedProperty]` 与挂载在 `EventModel` 上的占位属性触发不支持告警 | **已修复** |

---

## 2. 详细改动说明

### 2.1 P0 — 第三幕长廊 `D3D12 Forward+` 首帧原生挂死/崩溃根治

- **全仓 61 枚 `.gdshader` 实时 `D3D12 12_0 - Forward+` 编译审计**（本机 RTX 5070 Laptop GPU，`Godot_v4.5.1-stable_mono_win64_console.exe`）：
  - 除长廊 2 枚着色器外，其余 **59 / 61** 枚全部在 `5 ms – 1,819 ms` 内编译通过。
  - 同时验证 `tetra_construct.spjson/.spatlas/.png`（59 骨 / 27 槽 / 25 网格 / 14 动作）、`NJourneyPropLayer`、音频与 `HumanFaceTower` 离场清理均 0 错误；历史 69 份 F2 报告中存活的 2 份 `v3.0.0` 第三幕报告（`4495d0e2`、`455895aa`）1 层遇到的均是 `NJourneyLibraryBackground`（`THINGS_MISPRINT_TYPE_IMPS_WEAK`），从未进入 `NJourneyCorridorBackground`。
  - 既有探针漏检原因：`CaveGodProbe` 默认走 Vulkan `mobile`，`JourneyCorridorPreviewProbe` 走 `gl_compatibility`，均绕过了 Windows 默认 D3D12 的 `spirv2dxil` / Mesa NIR 强制内联路径。
- **实测编译耗时对比（RTX 5070 Laptop · `D3D12 12_0 - Forward+`，`0` 报错）**：

| 着色器 | 优化前 | Pass 1（折叠波纹分支 `33×/35× → 2×`） | Pass 2（波前一致循环 `2× → 1×` + swash `8× → 1×`） | 常规长廊 `_base` 拆分 |
| --- | :---: | :---: | :---: | :---: |
| `journey_corridor_lighting.gdshader` | **`> 60,000 ms`（超时挂死）** | `27,650 ms` | **`6,914 ms`** | **`219 ms`**（`*_base.gdshader`） |
| `journey_sky_backdrop.gdshader` | **`41,293 ms`** | `3,801 ms` | **`2,567 ms`** | **`379 ms`**（`*_base.gdshader`） |

- **具体修改**：
  - [journey_corridor_lighting.gdshader](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_corridor_lighting.gdshader)：
    - `sample_corridor_with_radial_wave` 拆为 A（几何/遮罩/折射 UV）/ B（波前一致动态上界循环 `pass_limit = wave_on ? 2 : 1`，仅 1 处 `sample_style_corridor_flowing` 调用）/ C（边带与投影叠加）三阶段；
    - 用 `sample_corr_tex(bool use_prev, vec2 uv)` / `sample_corr_flow(bool use_prev, vec2 uv)` 移除全部 `sampler2D` 函数参数并统一 `next/prev` 采样器；
    - `realism_apply_swash_train` 8 处手动展开折叠为动态上界 `for (int sw_i = 0; sw_i < sw_end; sw_i++)`（264 份 → 1 份，数学 100% 等价）；
    - 为可选未绑定 `sampler2D` 补齐 `hint_default_black`。
  - [journey_sky_backdrop.gdshader](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_sky_backdrop.gdshader)：
    - 同构三阶段折叠并将 `fragment()` 的 2 处额外直接调用合并进 `sample_mode`（`0` 仅目标 / `1` 仅旧态 / `2` 径向波纹）；统一 `sample_style_sky_flowing` + `sample_sky_tex/flow`；补齐 `hint_default_black`。
  - 新增轻量常规长廊着色器 [journey_corridor_lighting_base.gdshader](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_corridor_lighting_base.gdshader) 与 [journey_sky_backdrop_base.gdshader](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_sky_backdrop_base.gdshader)，挂接至全部 7 个 `journey_corridor_*_bg_00_a.tscn`（`01/02/worn_01/worn_02/ruined_01/ruined_02/architect_gate`），覆盖 11 组常规长廊战斗（含 `THINGS_TETRA_CONSTRUCT_WEAK`）。
  - [NJourneyCorridorBackground.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyCorridorBackground.cs)：新增 `EnsureImaginationStyleRuntimeReady()` / `EnsureImaginationShadersUpgraded()` / `MountTheatreStages()`，仅在想象之兽激活画风变换（`needVgTex || (_styleWaveActive && vgEffectiveActive)`）时无缝升级材质 `Shader`（保留 `.tscn` 静态参数并重置缓存）、按需挂载 7 组 `TheatreStage` 与 `NAsciiCrtScreenOverlay`，常规房零额外贴图与 `BackBufferCopy` 开销。

### 2.2 P0 — F2 `4495d0e2`：灼烧牌打出卡死 + 霜风大坐标三角化报错

- [NMeltingCardOverlay.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NMeltingCardOverlay.cs)：`_ExitTree()` 改为独立 `Callable.From(ResolveDeferredExit).CallDeferred()`；跨 `Reparent()` 瞬态离树保留燃烧 `SubViewport`；新增同步 `EnsureUnwrapped` 处理同帧清除+重挂与对象池回收；`RestoreCardBodyStatic` 严禁在 `NCard.Body` 仍为子孙节点时调用 `viewportHost.QueueFree()`（最多延迟重试 8 帧）。
- [CardPoolCleanupGuard.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/DefensiveGuards/CardPoolCleanupGuard.cs)：回池前先调用 `NMeltingCardOverlay.EnsureUnwrapped(__instance)`。
- [NSunAndMoonCelestialVfx.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NSunAndMoonCelestialVfx.cs)：`DrawTri` 增加 `IsFiniteVec` + 面积下限 `< 0.05f` 校验并改用 `DrawPrimitive` 绕过 float32 未平移鞋带公式三角化；`DrawQuad` 委托双 `DrawTri`。
- [NEclipseNameplateController.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NEclipseNameplateController.cs)：`DisposeSplitLabel` 改为 `Visible = false; QueueFree();` 避免 `_ExitTree` 同步 `RemoveChild`。

### 2.3 P1 — F2 `811ddd1b`：多人《悬赏令》与《加急邮件》标记分叉

- [ThingsBountyNotice.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsBountyNotice.cs)：以点击顺序无关的 `CreateSharedActRng`（`runState.Rng.Seed` + `"{Id.Entry}:act{actIndex}"`）+ `FindExistingSharedMark`（按规范 `Players` 槽位顺序复用已有未结算标记）替换槽位 RNG；`BeforeCombatStart` 增加 `IsPrimaryActiveEmpowerer`（仅首个 `IsActiveForHooks` 持有者触发 `+20%` 最大生命 / `+2` 力量，阵亡自动回落下一位），多人共享击杀均可各自结算 `+150` 金币 + 稀有遗物并移除牌库卡片。
- [ThingsExpressMail.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsExpressMail.cs)：同步接入 `CreateSharedActRng` + `FindExistingSharedMark`。

### 2.4 P1 — F2 `455895aa`：悬垂怪指数级缩放爆炸

- [NHangingCreatureVisuals.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NHangingCreatureVisuals.cs)：移除每帧 `_variantScale *= Scale` 复利，分离一次性 `DefaultScale` 变体捕获（限幅 `[0.5, 1.6]`）与非复利绝对 `_dynamicScale` 赋值（限幅 `[0.35, 2.0]` + `IsFinite` 守卫）。
- [ThingsBloodwingMoth.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsBloodwingMoth.cs)、[ThingsHangingWorm.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsHangingWorm.cs)、[ThingsHangingCocoon.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsHangingCocoon.cs)：新增 `CanChangeScale => false`。
- [ThingsScaleUpPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsScaleUpPower.cs)：跳过 `CanChangeScale == false` 或已贴近目标缩放的 `ScaleTo`。
- [NHangingRangedAttackVfx.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NHangingRangedAttackVfx.cs)：`DrawSafeTriangle` 改用 `DrawPrimitive` + 复用缓存数组，并清理重复定义的 `IsFiniteVec`。
- [HangingAttackChoreography.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/HangingAttackChoreography.cs)：锚点距离平方上限守卫 `<= 2000^2`。

### 2.5 P1 — A10 第三幕「征程」相邻双 Boss 解锁加固

- [JourneyRailwayPlan.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/Journey/JourneyRailwayPlan.cs)：`IsDualBossA10Active` 限定终幕；新增 `IsInActiveBossCombat` 与 `IsA10SecondBossUnlocked`；`GetBossesDefeatedInCurrentAct` 仅统计 `MapPointType == MapPointType.Boss` 与去重终局 Boss 坐标（防止前置未知房 `RoomType.Boss` 误计导致跳过第 2 个 Boss）。
- [JourneyMapPatches.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/Journey/JourneyMapPatches.cs)：`JourneyHorizontalRailTravelPatch` 在任一终局 Boss 处（`<= 1` 击败）稳定产出另一未访问 Boss；新增 `JourneyWingedBootsDualBossPatch` 避免跨动态桥误扣飞翼靴次数。
- [JourneyMapVisualPatches.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/Journey/JourneyMapVisualPatches.cs) & [NJourneyRailwayLayer.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/Journey/NJourneyRailwayLayer.cs)：注入双向隐藏 `_paths` 节拍点保持 `TravelToMapCoord` 节奏；桥接光效严格绑定 `IsA10SecondBossUnlocked`（避免战中提前亮桥），新增已击败暗环与待挑战金色脉冲光环；悬停已解锁对侧 Boss 显示专属 `THINGS_JOURNEY.a10_boss_unlocked.{title,description}` 提示（已同步中英 [zhs/acts.json](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/acts.json) 与 [eng/acts.json](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/acts.json)，`sts2_localization_audit` `0` 问题）。
- [ThingsJourney.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Acts/ThingsJourney.cs)：`EnsureDualBossesAssigned` 内新增 `NormalizeSwappedDualBosses`，原地修正预交换的双 Boss 顺序且不消耗任何 RNG。

### 2.6 P2 — 跨 Mod 互操作与日志告警清理

- [CollagedCardPatches.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/CollagedCardPatches.cs)：标记 `[HarmonyPriority(Priority.Last)]`，同时兼容原生 `CardModel.OnPlay` 与外部静态 `*OnPlay*(CardModel, PlayerChoiceContext, CardPlay)` 包装器，普通牌回落委托至 `_wrappedExternalOnPlay`。
- [SfxHooks.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/SfxHooks.cs)：在 `NAudioManager.PlayOneShot(string, Dictionary<string, float>, float)` 增加 `[HarmonyPriority(Priority.First)]` 兜底拦截，防止 `SfxCmd.Play` 被提前 JIT 内联或图鉴直调导致自定义音效泄漏至 FMOD。
- [ThingsGravetideSlugCorpse.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsGravetideSlugCorpse.cs)：移除无效 `[SavedProperty]`（`DelayDigestionUntilNextEnemyTurn`），同步更新 `verify_project.py` 与 `GravetideSlugProbeNode.cs`。
- [ThingsCrackedBrazier.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsCrackedBrazier.cs) → [ThingsDisperse.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Enchantments/ThingsDisperse.cs)：将占位 `[SavedProperty]` `ThingsEternalKeyword` 迁至 `EnchantmentModel` 保持序列化缓存注册且消除不支持宿主告警。

---

## 3. 已确认非本 Mod 缺陷（留档）

1. **`455895aa` `F[23]–F[30]`（`PlayCardAction ... state Canceled!`）**：**原版 STS2 缺陷**（`PlayCardAction.cs:85-89` 同步 `Cancel()` 而 `GameAction.Execute` `finally` 未排除 `Canceled`），本 Mod 无任何补丁触及 `PlayCardAction`。
2. **`811ddd1b` `F[29]`（`first byte 68` ×13）**：外部联机包/读档 Mod（`STS2-RitsuLib` + `QuickSlAndRerollStart`）所致。
3. **`godot (1).log` `things_clockwork_finch.png` 缓存未命中**：原版 `RelicModel.BigIcon` 机制默认不预载。
4. **`godot (1).log` `CARD.THINGS_PACK_UP` 重复统计条目**：旧 `THINGS_RECALL` 迁移记录，原版 `ProgressState` 自动合并。

---

## 4. 构建、探针与产物校验记录

- **双版本与统一包构建（全部 `0` 警告 / `0` 错误）**：
  - `build.ps1 -TargetVersion v114.0`：`PASS`（`STS2_Things.dll` `6,659,584 B` · `SHA256 15DA78E9084DC381840E0079B54F069C2ABF17473C28D41DA2563CC82EFAC46B`；共用 `STS2_Things.pck` `819,928,392 B` · `SHA256 1CD144848B917F6A0A51034FF65393E7BFCC306BF970FF64957544B53BF446A1`；`verify_project.py` / FMOD / PCK 合同 / `SavedProperty` 47 类 / `HarmonyTargetProbe` 全绿）。
  - `build.ps1 -TargetVersion v111.1 -ReusePck`：`PASS`（`STS2_Things.dll` `6,611,968 B` · `SHA256 2B20A790671AC4F1EB11B5D77EF6B7CDA32A2698D1E4910016CB44669204EE0B`；`SavedProperty` 47 类 / `HarmonyTargetProbe` 全绿）。
  - `build-unified.ps1`：`PASS`（`UnifiedPackageProbe`: `v111.1` `511` 模型 + `v114.0` `521` 模型 SHA-256 精确一致；`STS2_Things.dll` `13,288,960 B` · `SHA256 85E9BE42D79B405193443E64EEB72D096A709D5BE7EEE8DF0C8D6B4599F496F0`）。
  - **已刷新统一成品 ZIP**：[STS2_Things-3.0.0-unified.zip](file:///d:/Things/Things-Workspace/STS2_Things/dist/v3.0.0/STS2_Things-3.0.0-unified.zip)（`430,431,318 B` / `410.49 MiB`，CRC 与 4 文件 SHA-256 校验通过；新 `SHA256: 904F549B371E510F4BB5145B2BA5EB986A95ED8EFD57B3DE9FD2FDB045E509CE`，原包 `7CE08E7F9990B772503DA890EA442FC37FD92E3A2F3345EF2713D72F7D707B70`）。
- **原生回归与视觉验证矩阵**：
  - `D3D12 Forward+` 着色器与 7 座长廊场景实测：`PASS`（`0` 着色器报错）
  - `test-sun-and-moon.ps1 (v114.0)`：`PASS`（含新增 `NMeltingCardOverlay` Reparent/Clear+Reload/同帧重挂/回池 `EnsureUnwrapped`、霜风大坐标、悬垂怪 `CanChangeScale` 与 12 步非复利缩放、`DrawSafeTriangle` `(1e6, 1e6)`）
  - `test-journey-events.ps1 (v114.0 & v111.1)`：**各 `PASS`（4,148 断言）**（含新增 2P `ThingsBountyNotice` / `ThingsExpressMail` 双点击顺序与阵亡回落断言）
  - `test-journey-map.ps1 (v114.0)`：**`PASS`（`0` stderr 错误）**（含新增 A10 战中锁桥、前置 `RoomType.Boss` 防误计、双 Boss 击败防循环、双向隐藏 `_paths`、`SavedActMap` 往返、A9 双向不解锁、预交换无 RNG 归一化）
  - `test-imagination-beast.ps1 (v114.0)`：`PASS`（动作回归 + `-RenderPreview` **247 帧** + `-RealismOceanPreview` **60 帧**目视验收，验证 `_base → full` 懒升级与 `realism_apply_swash_train` 循环像素等价）
  - `test-journey-corridor.ps1 (v114.0)`：**`PASS`（224 断言，`3.25 ms/frame` @ 1080p 4P）**
  - `test-tetra-construct.ps1 (v114.0)`：`PASS`
  - `test-overgrowth-hanging.ps1 (v114.0)`：**`PASS`（393 断言，原生 `SpineSprite`）**
  - `test-scale-beetle-actions.ps1 (v114.0)`：**`PASS`（45 场景 + 9 限幅检查）**
  - `test-gravetide-slug.ps1 (v114.0 & v111.1)`：`PASS`
  - `test-four-events.ps1 (v114.0 & v111.1)`：`PASS`（验证 `ThingsEternalKeyword` 迁移至 `ThingsDisperse` 后持久化正常）
  - `test-unified-startup.ps1 (v114.0 & v111.1)`：`PASS`
  - `test-actlikeit2-compatibility.ps1 (v114.0)`：**`PASS`（3 模式合计 81 项全绿）**
- **既有无关探针脚本说明**（非本次回归、未触及 Mod 逻辑）：
  - `BaseLibBridgeProbeNode.cs:212` 仍硬编码旧版 `8/8` Boss 计数（`v3.0.0` 实际为 `10/10`）。
  - `JourneyMapRegression.cs:206` 的 `v111.1` 无头 `CreateHeadlessBossMapPoint` mock 使用了 `v114.0` 参数名 `bossEncounter`（实机 `HarmonyTargetProbe v111.1` 已通过）。
  - 顺带为 `ImaginationBeastActionRegression.cs:8971` 补齐 `#if STS2_V113_1` 以解除 `v111.1` `CaveGodProbe` 编译阻塞，并在 `JourneyMapRegression.cs:1058` 释放 `screenA9` 后恢复 `ActiveProbeMapScreen = screen`。
