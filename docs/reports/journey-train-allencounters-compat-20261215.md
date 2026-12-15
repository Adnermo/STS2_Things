# 2026-12-15 第三幕「征程」列车战斗 `Missing event source for combat` 兼容排查与 `AllEncounters` 暴露修复报告

- **日期**：2026-12-15
- **适用版本**：`v3.3.0`（未递增版本号、未改动统一包 `dist/`、未部署至 Steam `mods/`；纯 C# 遭遇目录与探针修复，零新增美术/动画/本地化资源）
- **双版本兼容**：`v0.115.0` & `v0.111.1`（`JourneyCorridorRoomGenerationScopePatch` 复用项目既有 `#if STS2_V113_1` `ActModel.GenerateRooms` 4 参 / 3 参签名分流）

---

## 1. 现象与玩家反馈

玩家在 `v0.115.0 + STS2_Things 3.2.3` 游玩第三幕「征程（`ACT.THINGS_JOURNEY`）」列车战斗节点时遇到黑屏崩溃：

1. **进列车战斗节点即崩**（地图坐标 `(2, 9)`）：
   ```text
   GameAction MoveToMapCoordAction 1 MapCoord (2, 9) completed with exception:
   System.AggregateException: (Missing event source for combat ENCOUNTER.THINGS_FOGHORN_SIGNALMAN_ENCOUNTER.)
   ```
2. **列车战斗内存档后点“继续”（`LoadRun`）同源崩溃**：
   ```text
   Missing event source for combat ENCOUNTER.THINGS_COALBELLY_FURNACE_ENCOUNTER
   ```
3. **关闭 `FeatureJourneyCombatPropsEnabled` 仍复现**，此前只能关闭 `ActJourneyEnabled` 规避。

---

## 2. 根因定位

### 2.1 异常抛出方确认（第三方模组）

全量检索以下来源均未命中 `"Missing event source for combat"` 字面量（`0` 命中）：
- 原版 `v0.115.0` 反编译源码全库（`3,949` 个 `.cs` 文件）及 Steam 运行时二进制 `sts2.dll`（UTF-8 / UTF-16LE 扫描）；
- `STS2_Things` 当前仓库与全部 Git 历史；
- 本机 Steam 创意工坊已订阅的 23 个第三方模组。

由此确认异常由玩家本地安装的第三方模组抛出（推测为统计/重放/战斗日志/路线追踪类模组）。

### 2.2 本模组侧实质缺陷（触发诱因）

对照原版 `v0.115.0` 契约（`ActModel.cs:141–169`、`ModelDb.cs:207`、`UnlockState.cs:34`）：
- `ActModel.AllEncounters` 明确声明为“该幕的全部遭遇集合”，同时也是 `ModelDb.AllEncounters` 与 `UnlockState.all` 的唯一汇总源；
- `AllWeakEncounters` / `AllRegularEncounters` / `AllEliteEncounters` 在原版全库中**仅被 `ActModel.GenerateRooms()` 消费**。

而修复前 [`ThingsJourney.GenerateOwnEncountersLive()`](../../STS2_Things/Acts/ThingsJourney.cs) 为了防止走廊线的 `ActModel.GenerateRooms()` 抽到铁路专属怪，把 7 组列车普通/精英遭遇（`AllTrainRegularEncounters` 4 组 + `AllTrainEliteEncounters` 3 组）全部锁在 `if (unfiltered)`（`MonsterEncounterCatalog.IsUnfilteredCatalogScope`）之后。这导致在**常规游戏运行态**下：
- `ThingsJourney.AllEncounters`、`ModelDb.AllEncounters` 与 `UnlockState.all` 均**不包含**这 7 组列车遭遇；
- 正好涵盖玩家报错的两组遭遇：`ENCOUNTER.THINGS_FOGHORN_SIGNALMAN_ENCOUNTER`（列车普通）与 `ENCOUNTER.THINGS_COALBELLY_FURNACE_ENCOUNTER`（列车精英）；
- 第三方模组在进入战斗或 `LoadRun` 恢复战斗时，若用 `ActModel.AllEncounters` / `ModelDb.AllEncounters` 判断一场战斗是否属于常规幕遭遇，找不到便误判为“事件触发的战斗”，继而查找对应事件源失败并抛出 `Missing event source for combat ...`。

---

## 3. 本模组侧修复方案（设计与变更清单）

### 3.1 核心改动（保持零多余副作用，严格不触碰 `ThingsJourney.AllEvents`）

1. **[`STS2_Things/Acts/ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs)**
   - 新增 `YieldTrainBucket(IReadOnlyList<EncounterModel> bucket, bool unfiltered)`：在 `unfiltered` 时全量返回，否则按 `EncounterSelectionPolicy.IsAvailable(encounter)` 动态尊重玩家对单组列车遭遇的启停配置；
   - 更新 `GenerateOwnEncountersLive()`：改由 `bool includeTrainEncounters = unfiltered || !MonsterEncounterCatalog.IsJourneyCorridorRoomGenScope;` 控制列车普通/精英遭遇是否并入输出——
     - **常规运行态**：`ThingsJourney.AllEncounters`、`ModelDb.AllEncounters`、`UnlockState.all` 与任意第三方模组均可完整看到全部已启用的列车遭遇；
     - **全量图鉴态（`IsUnfilteredCatalogScope`）**：包含全部 22 组征程遭遇（含配置禁用的遭遇）；
     - **仅在 `ActModel.GenerateRooms()` 执行走廊 `RoomSet` 生成期间（`IsJourneyCorridorRoomGenScope`）**：精准排除列车专属非 Boss 遭遇，确保走廊线绝不抽到铁路怪。
   - 保留原有 `EncounterSelectionPolicy` 过滤与 `ScrubTrainExclusiveCorridorEncounters` 存档清洗作为纵深防御；不改动 `ThingsJourney.AllEvents`（避免影响 `DepthsEventPoolPatch`、`ThingsSettingsCatalog` 事件占比估算与 `JourneyEventsProbe`）。

2. **[`STS2_Things/Hooks/MonsterContentPatches.cs`](../../STS2_Things/Hooks/MonsterContentPatches.cs)**
   - 在 `MonsterEncounterCatalog` 新增 `[ThreadStatic] _journeyCorridorRoomGenDepth` 计数器及 `IsJourneyCorridorRoomGenScope` / `EnterJourneyCorridorRoomGenScope()` / `ExitJourneyCorridorRoomGenScope()`；
   - 在 `LiveCustomActEncounterEnumerable<TAct>.Resolve()` 中为 `IsJourneyCorridorRoomGenScope && _act is ThingsJourney` 增设独立的 `_corridorFilteredResult` / `_corridorFilteredConfigVersion` 缓存，彻底杜绝 `GenerateRooms()` 污染常规运行态 `_filteredResult` 缓存；
   - 新增 `[HarmonyPatch] JourneyCorridorRoomGenerationScopePatch`：使用 `#if STS2_V113_1` 分别锁定 4 参（`v115.0`）与 3 参（`v111.1`）`ActModel.GenerateRooms(...)`，以 `Priority.First` Prefix 入栈、`Priority.Last` Finalizer 出栈（仅对 `__instance is ThingsJourney` 生效），即使发生异常也保证作用域归零不泄漏。

### 3.2 回归探针加固（8 个探针文件同步更新）

- [`tools/ThingsConfigProbe/BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)：新增 `VerifyJourneyTrainAllEncountersAndCorridorRoomGenScope()` 并纳入 `Run`（`groups=25`）与 `RunHeadlessCoreRegressions`（`groups=9`，供 `v115.0` `-BugfixOnly` 门禁直跑），逐项校验 `JourneyCorridorRoomGenerationScopePatch` 安装状态、7 组列车遭遇在 `ThingsJourney.AllEncounters`/`ModelDb.AllEncounters`/`UnlockState.all` 中的运行态可见性、`GenerateRooms()` 走廊零泄漏与作用域归零、生成后缓存不污染以及禁用/恢复信号灯守时的动态联动；
- [`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`](../../tools/ThingsConfigProbe/ThingsConfigProbeNode.cs)：在 `VerifyGuaranteedJourneyAndNewSystemToggles()` 新增 Check 7；
- [`tools/CaveGodProbe/JourneyMapRegression.cs`](../../tools/CaveGodProbe/JourneyMapRegression.cs)：更新 Suite 5（含模拟 RitsuLib 启动期 eager `ToArray()` 后仍全量暴露列车遭遇、走廊生成零泄漏与缓存隔离）；
- 同步更新 5 组列车专属遭遇单怪回归的 Suite 0 契约断言：
  - [`tools/CaveGodProbe/FoghornSignalmanActionRegression.cs`](../../tools/CaveGodProbe/FoghornSignalmanActionRegression.cs)
  - [`tools/CaveGodProbe/CoalbellyFurnaceActionRegression.cs`](../../tools/CaveGodProbe/CoalbellyFurnaceActionRegression.cs)
  - [`tools/CaveGodProbe/BrakeFiendActionRegression.cs`](../../tools/CaveGodProbe/BrakeFiendActionRegression.cs)
  - [`tools/CaveGodProbe/CorsairGalleonActionRegression.cs`](../../tools/CaveGodProbe/CorsairGalleonActionRegression.cs)
  - [`tools/CaveGodProbe/TeapotSeagullActionRegression.cs`](../../tools/CaveGodProbe/TeapotSeagullActionRegression.cs)

---

## 4. 双版本编译与原生探针核验结果

| 核验项 | 目标版本 | 结果 | 关键产出 / 断言明细 |
| --- | --- | --- | --- |
| `scripts/build.ps1 -TargetVersion v115.0 -SkipPck` | `v115.0` | **PASS** | `0w / 0e`；`source audit: PASS`；`FMOD audit: PASS`；`SavedProperty (48 types): PASS`；**`Harmony target probe: PASS (3.3.0.0)`**；DLL SHA256 `D25141C4AAD900051003BA68F2BD5C054458CD2CE8C7E42371F597F01CA51AAB` |
| `scripts/test-things-config.ps1 -TargetVersion v115.0 -BugfixOnly` | `v115.0` | **PASS** | `0w / 0e`；`GOD_BYRD_WEIGHTED_VERIFY: PASS`；**`BUGFIX_HEADLESS_CORE_PASS groups=9`**（含 `VerifyJourneyTrainAllEncountersAndCorridorRoomGenScope`）；`Things bugfix probe: PASS` |
| `CaveGodProbe --foghorn-signalman-actions` | `v115.0` | **PASS** | **179 checks PASS** |
| `scripts/build.ps1 -TargetVersion v111.1 -SkipPck` | `v111.1` | **PASS** | `0w / 0e`；`source audit: PASS`；`FMOD audit: PASS`；`SavedProperty (48 types): PASS`；**`Harmony target probe: PASS (3.3.0.0)`**；DLL SHA256 `8B5CB3AB2719FB550C74AD647106EE710A64D2412878A99F0883A0F1D13A3DF5` |
| `scripts/test-things-config.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | 全量 `ThingsConfigProbe` 零告警零报错通过：Neow `49 cases`、Check 7 征程列车池、Depths pity、Multiplayer config、Share code、**`BUGFIX_REGRESSIONS_PASS groups=25`** + **`ASYNC groups=1`** |
| `CaveGodProbe --journey-map-verify` | `v111.1` | **PASS** | **5/5 suites PASS**（含 Suite 5 RitsuLib 模拟、走廊零铁路怪泄漏、双缓存隔离与旧污染存档清洗） |
| `CaveGodProbe` 5 组列车单怪回归 | `v111.1` | **PASS** | `Signalman` (`179`)、`CoalbellyFurnace` (`398`, 4 suites)、`BrakeFiend` (`107`)、`CorsairGalleon` (4 suites)、`TeapotSeagull` (`108`) 全绿 |

> **说明**：本次为纯 C# 遭遇目录可见性与作用域修复，不涉及任何视觉资产、贴图、骨骼动画或着色器改动，故无静态预览图与循环 `.gif` 衍生物；亦未触碰工作区内并存的其他未提交文件。

---

## 5. 剩余边界与后续建议

- 本次修复已彻底消除本模组侧“常规运行态 `ThingsJourney.AllEncounters` / `ModelDb.AllEncounters` / `UnlockState.all` 缺失 7 组列车普通/精英遭遇”的结构缺陷；
- 若玩家后续仍能提供**完整异常堆栈与模组列表**，可进一步确认抛出 `Missing event source for combat` 的具体第三方模组是否还有除 `ActModel.AllEncounters` / `ModelDb.AllEncounters` 之外的其他前置假设（例如硬编码要求战斗遭遇必须出现在 `ActModel._rooms` 走廊列表中）。
