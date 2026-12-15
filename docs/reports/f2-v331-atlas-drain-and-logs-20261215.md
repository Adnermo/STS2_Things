# `v3.3.1` F2 队列全量排查、3 份玩家日志审计与图集僵死令牌 / 遥测对齐修复报告（2026-12-15）

- **日期**：2026-12-15
- **发布版本**：`v3.3.1`（`v0.111.0 / v0.111.1` 与 `v0.115.0` 双版本四文件统一包，生产 C# 零新增 `#if`）
- **覆盖范围**：6 条新增 F2 报告全量审计与 Worker v2 分流、3 份玩家日志排查、2 项新修缺陷（P0 敌方攻击意图丢失回归 + P1 `BugRunRecorder` 延迟状态不同步对比错位），并与 `v3.3.0` 之后已完成的 5 项交付统一打包发布。

---

## 一、3 份玩家上传日志审计结论（`0` 本模组缺陷）

| 日志文件 | 运行环境与版本 | 诊断结论 |
| --- | --- | --- |
| `godot (14).log` | Windows `v0.111.1` + 旧版 `STS2_Things 3.2.3`（Host） | 两处 `Checksum ID 0` 联机不同步均为外部模组 **`MpLib`**（`Mp.Neow.NeowOptionOutcomeMessage` 异步快进/回放原版涅奥选项导致 `Choice IDs 2,1 vs 3,1` 及 Host 缺 `ARCANE_SCROLL`）；`MoveToMapCoordAction` 空引用发生于房主退回主菜单 100 秒后；`Missing sprite 'token/things_*'` 为旧版 `v3.2.3` 遗留告警（已于 `v3.3.0` 清零）。 |
| `sts2 (4).log` & `sts2 (5).log` | Android `STS2Mobile v0.115.0`（同场 `pid=11340`，旧版 `STS2_Things 3.2.3.0`） | 两份为同一对局日志（`sts2 (4).log` 仅多出后续 `LogViewerActivity` 浏览记录）。3 次局域网 ENet 加入均为原版连接超时（`[ENetClient] Connection timed out!`，`ConfigFailedJoinCleanupPatch.ObserveJoin` 仅观测后原样重抛）；原版 `NPatchNotesScreen` 缺 `res://localization/eng/patch_notes` 告警及 `v3.2.3` 旧 `token/things_*` 告警均非崩溃原因；随后储君单人开局并正常放弃，**零本模组异常**。 |

---

## 二、6 条 F2 报告全量分流与根因分析

| 报告 ID（前 8 位） | 模组版本 | 玩家描述 / 症状 | 归因结论与 Worker 分流状态 |
| --- | --- | --- | --- |
| `dd17747a` | `3.3.0.0` | 敌方不显示攻击意图 | **本模组 `v3.3.0` 真实回归（P0）** → 已于 `v3.3.1` 根治，Worker 标记 `fixed_in_version = 3.3.1`。 |
| `4c3a87a4` | `3.3.0.0` | 联机，队友进阶之灾被冻结后数据不同步 | 完整解码 `replay.bin` 并反推 `Xoshiro256**` 确认 `ThingsLunarChillCadencePower` 与 `ThingsFrozen` 全程严格确定性执行；真正首次分歧为 Action 32 `PlayCardAction(CARD.OPTIMISM+)`（房主按 `v0.115.0` 正常抽 2 张、客户端仅抽 1 张，且跨 6 场战斗含无冻结场景 6/6 稳定复现）→ Worker 标记 `needs_info`（`external:ClientDrawDivergence`）。顺藤发现 `BugRunRecorder.HandleNativeStateDiverged` 延迟通知错抓最新校验和的遥测缺陷（P1），已于 `v3.3.1` 修复。 |
| `e38db28c` / `c5726f8e` / `abc54c2e` / `27d33bd3` | `3.3.0.0` | 联机回合结束异常 / 卡死 | 纯外部模组冲突：`TheShame` 的 `ShamePestilencePower.BeforeSideTurnEnd` 触发 `dealer == null` 伤害，传入 `HddsThingsMod.WallofPoisonPower.AfterDamageReceived` 引发 `NullReferenceException`（`ACT.SHAME_ACT`）→ 4 条全部标记 `external_mod`（`HddsThingsMod`）。 |

---

## 三、本轮代码修复明细（零 `#if`）

### 1. P0 修复：Godot 4.5.1 `THREAD_LOAD_FAILED` 僵死令牌清理与主线程图集预热（`dd17747a`）

- **根因机制**：`v3.3.0` 引入的 `AtlasResourceLoaderLoadReentrancyGuardPatch` 在工作线程 `WorkerThreadPool::_wait_collaboratively()` 重入 `_Load` 时返回 `7L`（`Error.FileNotFound`）以防安卓线程栈溢出；但原版 `AssetLoadingSession.CheckLoadingStatus()`（`v115.0:225–238`、`v111.1:224–237`）在收到 `ResourceLoader.ThreadLoadStatus.Failed` 后从未调用 `ResourceLoader.LoadThreadedGet(path)` 释放该路径的失败令牌，致使 Godot 4.5.1 `core/io/resource_loader.cpp` 将失败的 `LoadToken` 永久滞留在 `thread_load_tasks` 中。此后原版回退执行同步 `ResourceLoader.Load(path, CacheMode.Reuse)` 时会永远复用该失败令牌，直接把 `intent_*.tres` 等资源写入 `AssetCache._failedAssets`，造成整局缺失敌方意图图标。
- **修复落点**：
  1. [`STS2_Things/Hooks/PotionContentPatches.cs`](../../STS2_Things/Hooks/PotionContentPatches.cs)：新增 `[HarmonyPatch(typeof(AssetLoadingSession), "CheckLoadingStatus")]` `AssetLoadingSessionCheckLoadingStatusTokenDrainPatch`（`[HarmonyPrefix, HarmonyPriority(Priority.First)]`，无 `out` 参数），在原版执行同步回退前先通过 `ResourceLoader.LoadThreadedGet(path)` 排空 `ThreadLoadStatus.Failed` 僵死令牌（最多 16 轮上限），使后续原版同步加载得以真正重新调用 `AtlasResourceLoader._Load` 并成功缓存 `AtlasTexture`。
  2. [`STS2_Things/Hooks/ThreadedScenePreloadGuardPatch.cs`](../../STS2_Things/Hooks/ThreadedScenePreloadGuardPatch.cs)：在 `AssetLoadingSession` 构造函数 `Postfix`（`OS.GetThreadCallerId() == OS.GetMainThreadId()`）中解析 `.sprites/` 路径对应的图集名，若 `!AtlasManager.IsAtlasLoaded(atlasName)` 且 `.tpsheet` 存在，则在提交工作线程前直接于主线程预热 `AtlasManager.LoadAtlas(atlasName)`，从源头消除懒加载图集在工作线程触发协同窃取重入的风暴。
- **回归探针**：[`tools/ThingsConfigProbe/BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs) 扩展 `VerifyAtlasFallbackReentrancyGuard()` Check 4，覆盖 `Priority.First` / 无 `out` 签名契约、主线程 `intent_atlas`（`310 sprites`）预热与 `intent_defend_00.tres` `CheckLoadingStatus` 恢复且零 `_failedAssets` 污染断言。

### 2. P1 修复：F2 状态不同步上报本地校验和精准对齐（`4c3a87a4` 衍生发现）

- **根因机制**：`BugRunRecorder.HandleNativeStateDiverged` 原本固定取 `RecentChecksums[^1]` 作为本地状态与远端状态比对；在联机异步广播存在延迟时，本地已推进到后续行动/回合，导致上报载荷中的本地快照与远端快照发生错位。
- **修复落点**：[`STS2_Things/Diagnostics/BugRunRecorder.Core.cs`](../../STS2_Things/Diagnostics/BugRunRecorder.Core.cs) 将 `MaxRecentChecksums` 从 `24` 提升至 `32`，并新增 `FindMatchingLocalChecksumLocked(remoteState)` 三级回退对齐策略：① 优先按 `(lastExecutedActionId, lastExecutedHookId)` 精确匹配；② 当动作 ID 为 `null` 时按各玩家 `(turnNumber, phase)` 匹配；③ 仅当历史缓冲无命中时兜底回退至 `RecentChecksums[^1]`。
- **回归探针**：[`tools/BugReportProbe/BugReportProbeNode.cs`](../../tools/BugReportProbe/BugReportProbeNode.cs) 新增 3 组延迟 `HandleNativeStateDiverged` 对齐断言（动作级 `id=27 CARD.OPTIMISM` vs `id=28 CARD.BRACE`、回合/阶段边界 `PlayerTurnPhase.Play`、缓冲溢出回退）。

---

## 四、`v3.3.1` 全量构建、双版本探针与 `v0.115.0` 实机验收矩阵

| 验收项 | 目标版本 | 结果与关键数据 |
| --- | --- | --- |
| `scripts/build.ps1` + `verify_project.py --pck` + `verify_pck.gd` + `verify_fmod.py` | `v115.0` & `v111.1` | 双版 `0w / 0e`，`SavedProperty (48 types) PASS`，双版 `Harmony target probe: PASS (3.3.1.0)`，共享 `STS2_Things.pck`（`708,903,592` B，`AF0A4C76...`） |
| `scripts/build-unified.ps1` + `UnifiedPackageProbe` + `validate_mod.py --strict` | Unified (`v111.1 + v115.0`) | `PASS`（`v111.1 models=532`、`v115.0 models=543`），ZIP 4 条目逐字节 SHA-256 校验通过 |
| `scripts/test-things-config.ps1` | `v115.0` (`-BugfixOnly`) & `v111.1`（全量） | `v115.0`: `PASS (groups=9, GOD_BYRD_WEIGHTED_VERIFY: PASS)`；`v111.1`: `PASS (groups=25 + async=1, Neow 49 cases, MP, Share code)` |
| `scripts/test-bug-reports.ps1` | `v115.0` & `v111.1` | 双版 `PASS`（各 **`67` 断言**，含延迟不同步对齐 3 用例） |
| `scripts/test-unified-startup.ps1` | `v111.1`（全量）& `v115.0`（加载/事件） | `v111.1`: `PASS`（`models=2192`、深处 28 事件、涅奥 3 选、38 药水图集、4 标签配置页全绿）；`v115.0`: `UNIFIED_STARTUP_LOAD_PASS (models=2411)` & `DEPTHS_EVENTS_PASS (count=28)` 通过（后续 `NPotion.Create` 为已知独立控制台 `v115.0` PCK 无 `.cs` 存根边界，由实机验收覆盖） |
| `scripts/test-journey-map.ps1` | `v111.1` | **5/5 PASS**（含 9 列铁路图、列车/长廊隔离与 `Act4Heart` A10 双 Boss 兼容） |
| `scripts/test-snapping-jaxtree.ps1` | `v115.0` & `v111.1` | `v115.0`: `PASS (180 checks)`；`v111.1`: `PASS (171 checks)` |
| **`v0.115.0` 隔离实机客户端验收**（实例 `317e761d4e94`） | `v0.115.0` (`build/unified/` 4 文件) | `STS2_Things v3.3.1 (v115.0)` 零报错启动，全部 13 组图集（含 `intent_atlas 310 sprites`）零缺图告警加载；实机切入《闪光贾克斯树》新战斗背景（攻击 `14` + 虚弱意图图标清晰、古藤残碑林隙与 80/225 血条布局完好）及第三幕列车遭遇《雾号信号守》均 `player_ready` 零异常，验收后实例已干净关闭。实拍见 [`v331_live_v0115_verify_20261215.png`](../previews/v331_live_v0115_verify_20261215.png)。 |

![v3.3.1 v0.115.0 隔离实机验收截图（闪光贾克斯树新战斗背景与敌方攻击/虚弱意图图标）](../previews/v331_live_v0115_verify_20261215.png)
