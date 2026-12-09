# 第四幕模组（`Act4Heart`）兼容修复：第三幕「征程」进阶 10 双 Boss 提前进四层（2026-12-08）

> 状态：根因排查、通用两层修复与 `v114.0` / `v111.1` 双版本实机回归探针均已通过（`0w/0e`、`0 stderr`）；未改动 `3.0.5` 版本号、未覆盖 `build/` / `dist/` / Steam `mods/`，亦未执行 `git commit`。

---

## 1. 根因分析（实证反编译 `Act4Heart.dll` · 创意工坊 `3747537811`）

### 1.1 `Act4Heart` 如何调整第 3 / 4 幕双 Boss 规则
- `Act4Heart` 将 `TheEnding`（第四幕，唯一 Boss `CorruptHeartBoss`）追加至 `ModelDb.Acts` 与 `RunState.Acts`，使一局游戏共有 **4 幕**（`Acts.Count == 4`：Act 1=`0`、Act 2=`1`、Act 3=`2`、Act 4=`3`）。
- 其 `Act4Hooks.FixAct3Boss_IL_` 通过 `Dolso` IL Hook 改写原版 `RunManager.GenerateRooms`、`RewardsSet.WithRewardsFromRoom` 与 `AmethystAubergine.TryModifyRewards` 中的 `Acts.Count - 1` → **`Acts.Count - 2`**，使进阶 10 双 Boss 落在 **第 3 幕（索引 `2`）** 而非第 4 幕（索引 `3`）。
- 原版第三幕「荣耀（`Glory`）」因此能正常打完双 Boss 后再进入 `KeyDoor` / 第四幕。

### 1.2 为何「征程（`ThingsJourney`）」在进阶 10 打完 1 个 Boss 就直接进 4 层
1. **核心缺陷 — [`JourneyRailwayPlan.cs`](../../STS2_Things/Map/Journey/JourneyRailwayPlan.cs)**：`IsDualBossA10Active(IRunState?)` 原先硬编码了：
   ```csharp
   if (runState.CurrentActIndex != runState.Acts.Count - 1) return false;
   ```
   装有 `Act4Heart` 时，第三幕「征程」的 `CurrentActIndex == 2`，而 `Acts.Count - 1 == 3`，导致 `IsDualBossA10Active` **恒返回 `false`**，连锁引发：
   - [`JourneyRewardsProceedPatch`](../../STS2_Things/Map/Journey/JourneyMapPatches.cs)（`NRewardsScreen.OnProceedButtonPressed`）：打完第 1 个 Boss 后 `shouldProceedToSecondBoss == false`，点击继续直接触发 `ActChangeSynchronizer.SetLocalPlayerReady()` → `RunManager.EnterNextAct()` → **跳过第 2 个 Boss 直接进入钥匙门/第四幕**；
   - `JourneyMapTravelabilityPatch` / `JourneyHorizontalRailTravelPatch` / `NJourneyRailwayLayer` / 顶栏 Boss 图标 / 缩放器 / 羽靴等全部把征程误判为 A0–A9 单 Boss 模式。
2. **附带发现 — [`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)**：
   - `ConfiguredRunGenerateRoomsSecondBossFallbackPatch` 仅检查 `state.Acts[^1]`，四幕环境下会漏掉索引 `2` 的双 Boss 幕；
   - `ConfiguredSingleBossSecondEncounterPatch` 仅允许 `ReferenceEquals(__instance, state.Acts[^1])`，四幕环境下若配置使第三幕仅剩 1 位候选 Boss，会漏补第二 Boss。
3. **验证无误、保持不变**：
   - `JourneyBossWinTimePatch`（`JourneyMapPatches.cs`）校验 `CurrentActIndex != Acts.Count - 1` 与原版 `CombatManager.EndCombatInternal` 一致——四幕局第三幕不提前盖 `WinTime`，保持原逻辑。
   - **其余全部 `Act4Heart` 子系统已逐项核查兼容**：`ModelDb.Acts` 缓存失效、`GreenKey`（燃烧精英兼容 9 列 `ThingsJourneyActMap` 与悬赏通告共标）、`RedKey`（休整室回溯按钮与 `ThingsSpentEmberRestPolicy` 顺序确定）、`BlueKey`（宝箱钥匙与海风黄铜行李箱纯表现层无冲突）、`KeyDoor`（`EnterNextAct` 拦截）、`TheEndingMap`（与横路 `Crossroads` 无冲突）、`BossDominions`、音频控制器及第四幕跨幕遗物/任务均兼容正常。

---

## 2. 通用两层修复方案（零 `Act4Heart` 硬编码、零 `#if`）

因「征程」在 A0–A9 下也会为左右双路线同时填充 `Boss`（长廊 Boss）和 `SecondBoss`（铁路 Boss），不能简单靠 `act.HasSecondBoss` 判定 A10 双 Boss；同时 `Act4Heart` 的 `Dolso` IL Hook 不会出现在 Harmony `Transpilers` 列表中。因此采用**与具体第三方 Mod 解耦的两层混合判定**：

1. **Layer 1 · `RunManager.GenerateRooms` 精确运行时捕获**（[`JourneyMapPatches.cs`](../../STS2_Things/Map/Journey/JourneyMapPatches.cs) + [`JourneyRailwayPlan.cs`](../../STS2_Things/Map/Journey/JourneyRailwayPlan.cs)）：
   - `JourneyGenerateRoomsDoubleBossCapturePatch`（`Priority.First` Prefix + `Priority.First` Postfix + Finalizer）包裹 `RunManager.GenerateRooms`，仅在方法体执行期（含原版与任何第三方 IL Hook，但严格早于 `Priority.Low` 的 `JourneyGenerateRoomsPatch.Postfix`）开启线程局部捕获；
   - `JourneySetSecondBossCapturePatch`（`Priority.First` Prefix on `ActModel.SetSecondBossEncounter`）将本次 `GenerateRooms` 实际授予双 Boss 的幕索引记录进 `ConditionalWeakTable<RunState, HashSet<int>>`（按 `RunState` + 幕索引存储，兼容 `ActLikeIt2` 后续换幕）。
2. **Layer 2 · 存读档与升级存档结构回退**（[`JourneyRailwayPlan.cs`](../../STS2_Things/Map/Journey/JourneyRailwayPlan.cs)）：
   - 当未经过当前进程 `GenerateRooms`（如打完第 1 个 Boss 后存退读档、旧 3 幕存档经 `Act4Heart` 自动补齐第 4 幕、或单元测试夹具）时，通过安全 `FieldRef`（不触发未生成 `RoomSet.Boss` 异常）检查后续幕：
     - 若任意后续幕已带有 `HasSecondBoss == true`，返回 `false`（正确支持「征程被放在第 1/2 幕」或「第 4 幕才是双 Boss」的自定义 Mod）；
     - 若所有后续幕均为无双 Boss 的尾声幕（单 Boss 池如 `TheEnding`，或已生成且 `HasSecondBoss == false`），返回 `true`。
3. **同步修复 [`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)**：
   - `ConfiguredRunGenerateRoomsSecondBossFallbackPatch` 改为遍历 `state.Acts` 中所有非 `ThingsJourney` 且 `HasSecondBoss == true` 的幕；
   - `ConfiguredSingleBossSecondEncounterPatch` 放行处于 `JourneyRailwayPlan.IsRecordingGenerateRoomsFor(state)` 期间的任意幕（不再局限于 `state.Acts[^1]`）。

---

## 3. 验收结果矩阵

| 验证项目 | `v114.0` | `v111.1` | 详情 |
| --- | --- | --- | --- |
| `verify_project.py` 源码审计 | **PASS** | — | 零 `#if` 违规、结构与引用全绿 |
| 隔离 Release 编译 | **0w / 0e** | **0w / 0e** | 未覆盖仓库 `build/` / `dist/` |
| `verify-harmony-targets.ps1` | **PASS (`3.0.5.0`)** | **PASS (`3.0.5.0`)** | 含新增 `GenerateRooms` / `SetSecondBossEncounter` 捕获补丁 |
| `JourneyMapRegression`（Suites 1–5 + 新增 **4b**） | **PASS（0 stderr）** | **PASS（0 stderr）** | 实测 4 幕 A10 双顺序（先铁路 Boss / 先长廊 Boss）在原生 `NMapScreen` 解锁第 2 个 Boss、打完第 2 个 Boss 才允许进第 4 幕、`WinTime` 保持 `0`、Layer 1 活体 `RunManager.GenerateRooms` A9 零污染 / A10 捕获索引 `2`、4 幕 A9 仅打 1 个 Boss、第 4 幕带双 Boss 或征程在 Act 2 时负向守卫全绿 |

---

## 4. 改动文件清单

- [`STS2_Things/Map/Journey/JourneyRailwayPlan.cs`](../../STS2_Things/Map/Journey/JourneyRailwayPlan.cs)
- [`STS2_Things/Map/Journey/JourneyMapPatches.cs`](../../STS2_Things/Map/Journey/JourneyMapPatches.cs)
- [`STS2_Things/Hooks/EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)
- [`tools/CaveGodProbe/JourneyMapRegression.cs`](../../tools/CaveGodProbe/JourneyMapRegression.cs)
- [`docs/deliverables/act4-heart-journey-a10-double-boss-fix-20261208.md`](act4-heart-journey-a10-double-boss-fix-20261208.md) · [`docs/README.md`](../README.md)
