# `v3.2.3` 玩家日志排查、F2 全量分流与人面塔 / 瓷封药水 / 图集防护 / IntentGraph2 合并交付（2026-12-12）

- **日期**：2026-12-12
- **版本**：`STS2_Things v3.2.3`（`min_game_version: v0.111.0`，单包双目标 `v111.1 + v115.0`，零 `#if`，零前置依赖）
- **同步纳入**：本版本一并合入并发布已验收的 `IntentGraph2` 适配升级（[`imagination-beast-intentgraph-split-20261211.md`](../deliverables/imagination-beast-intentgraph-split-20261211.md)，含《想象之兽》10 形态独立状态机拆分、实时/图鉴/审核网页三端联动、极繁 A8 校准、开篇切态/千禧首至修复，以及 12 组怪物意图图解缠整理）。

---

## 一、玩家上传日志诊断（2 份）

| # | 文件 | 环境 | 归属结论 | 关键证据与处置 |
| :-: | --- | --- | --- | --- |
| 1 | `godot2026-12-11T23.09.19.log` | PC `v0.115.0` | **外部模组（本模组未启用）** | 第 156 行明确记录 `[INFO] Skipping loading mod STS2_Things, it is set to disabled in settings`；涅奥离开界面致命崩溃为外部模组 **`MpLib`** 调 `EventSynchronizer.get_Events()` 抛 `MissingMethodException`（`v0.115.0` 签名变更），另含 `DanmakuSpire`、`CharacterBosses` 与 `STS2-RitsuLib:0.6.19 [0.114.0 branch]` 报错。 |
| 2 | `sts2-logs-20261211-221600.zip` | 非官方 Android ARM64 移植版 `STS2Mobile`（`com.megacrit.sts2re`，GLES 3.2 Adreno 825，`v0.115.0`） | **移动端非官方移植 + 误放无关文件（已加本模组防御护栏）** | `/files/mods/` 中误混入桌面版 `release_info.json` 与 `data_sts2_windows_x86_64/`；在 `Preloading 'characters=DEFECT'`（`RunSerializedAndroidPreloadAsync`）期间，`AtlasResourceLoader._Load -> LoadFallback -> ResourceLoader.Load<Texture2D>` 连续 28+ 层自递归触发 Godot 250 帧堆栈截断。实查桌面端 `v0.115.0` 零 `invalid UID` 与零递归且本模组 `.import`/`.tres` 零回环；仍在本模组新增 `[ThreadStatic]` 深度守卫 `AtlasFallbackReentrancyGuardPatch` 预防移植端无限递归。 |

---

## 二、F2 队列全量排查与分流（5 条）

全部 5 条已在 Worker v2 Admin API 完成分流写回（`ok: true`）：

| # | 报告 ID | 版本 / 客户端 | 结论归属 | 分流状态 | 说明 |
| :-: | --- | --- | --- | --- | --- |
| 1 | `b318ff59-7386-4dab-90be-b9ab09b2422b` | `3.2.2.0` / `v0.111.1`（Host） | **本模组 P0 真缺陷** | `fixed_in_version` (`3.2.3`) | 「boss死了之后不结算」：嘲弄面（`Mockery`）碎裂后，活体壁垒面（`ThingsHumanFaceTowerBastion`，`301/762 HP`）因 `HumanFaceTowerController` 缺少无活体正面时的孤面自动恢复逻辑，停留在 `hittable=false`、`next_move=HIDDEN_MOVE` 长达 18 回合导致无法击杀结算。 |
| 2 | `8c8d6d2a-e59e-4402-9bfe-82feccede518` | `3.2.1.0` / `v0.115.0` | **外部模组主因（`Kafka`）+ 本模组 P1 次级冲突（已修）** | `external_mod` (`Kafka`, `fixed_in_version: 3.2.3`) | 建筑师卡死主因是 `Kafka:v0.12.11` 调 `CharacterStats.get_TotalWins()` 抛 `MissingMethodException`；十字路口报错属 `sess=previous`（`v3.2.0` 前旧日志）；**但 `sess=current` 中暴露出本模组真实 P1 兼容故障**：`figure_Saya` 的 `Priority.Normal` 转译器先替换了 `Hook.AfterModifyingDamageAmount`，致 `PorcelainSealCreatureCmdDamageMoveNextPatch` 报错 `found 0`。已在 `v3.2.3` 根治。 |
| 3 | `186c98f5-46d4-4f97-b20f-38e42f87be77` | `3.2.1.0` / `v0.115.0` | **外部模组** | `external_mod` (`No color cards lewd full feminization complete version`) | 战斗中 6 次打断结算的 `ObjectDisposedException ('Godot.CompressedTexture2D')` 均发生在 `cae_4d94eddc2677.PortraitPatch.RestoreDefaultState`；日志前段 `MerchantBargainSyncBindPatch` 报错属 `sess=previous`（升至 `v3.2.1+` 前）。 |
| 4 | `80dfd891-2bc2-4303-8319-aa4e60e2f21b` | `3.2.2.0` / `v0.115.0` | **外部模组** | `external_mod` (`CombatSolver`) | 外部求解器 `VanillaRootGate.CheckModel` 拒绝模组遭遇 `ThingsSunAndMoonBossEncounter`。 |
| 5 | `e2c278d8-fd80-4676-8eea-f45eb9dbde03` | `3.2.2.0` / `v0.115.0` | **外部模组** | `external_mod` (`CombatSolver`) | 外部求解器 `VanillaRootGate.CheckModel` 拒绝模组遭遇 `ThingsFoghornSignalmanEncounter`。 |

---

## 三、本轮代码修复与回归明细

1. **人面塔（`HumanFaceTower`）孤面复活与活体正面自动恢复（F2 `b318ff59`）**：
   - [`STS2_Things/Monsters/HumanFaceTowerController.cs`](../../STS2_Things/Monsters/HumanFaceTowerController.cs)：新增 `IsFaceLiveInCombat`、`HasLiveActiveFace`、`OnSideTurnStartAsync`、`RecoverOrphanActiveFaceAsync`、`RecoverOrphanActiveFaceImmediateIfNoLiveActive`；在 `HandleFaceDeathAsync` 跨 `await` 后重新解析存活的下一张脸；通过 `deadFace.TryBeginDeathHandling()` 阻断重入；晋升已复活槽位时清理 `_shatteredSlots` 与 `_deathHandled`；在 `OnEnemySideTurnEndedAsync` 补全孤面恢复兜底。
   - [`STS2_Things/Monsters/ThingsHumanFaceTowerFace.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerFace.cs)：新增 `TryBeginDeathHandling`、`ResetDeathHandledForRevivedFace`、`ForceRerollActiveMoveIfHidden`；在 `PrimaryLivingFace` 上补挂同僚 `AfterDeath` 兜底；在 `MoveRouter` 返回 `HIDDEN_MOVE` 前执行即时孤面恢复。
   - [`STS2_Things/Powers/ThingsTowerPivotPower.cs`](../../STS2_Things/Powers/ThingsTowerPivotPower.cs)：新增 `BeforeSideTurnStart` 调用 `ctrl.OnSideTurnStartAsync`。
   - [`STS2_Things/Visuals/NHumanFaceTowerBossBackground.cs`](../../STS2_Things/Visuals/NHumanFaceTowerBossBackground.cs)：转回复活槽位时经 `AddEmptyAnimation` 清理对应 `ShatterTrackBase + clampedTo` 碎裂轨道。
2. **瓷封药水（`PorcelainSeal`）伤害转译共存与安全回退（F2 `8c8d6d2a` / `figure_Saya`）**：
   - [`STS2_Things/Hooks/PorcelainSealDamagePatch.cs`](../../STS2_Things/Hooks/PorcelainSealDamagePatch.cs)：保持 `[HarmonyPriority(Priority.Last)]` 不干扰第三方 `Priority.Normal` 转译器；当 `Hook.AfterModifyingDamageAmount` 被第三方替换时自动回退至次级 IL 锚点 `Hook.BeforeDamageReceived`；仍无锚点时改为非抛出 `Log.Warn` 降级，并新增 `PorcelainSealBeforeDamageReceivedFallbackPatch` Postfix（转译成功时为 O(1) 空操作，降级时完整保持瓷封护盾与联机一致性）。
3. **图集回退加载防递归守卫（Android `STS2Mobile` 报告）**：
   - [`STS2_Things/Hooks/PotionContentPatches.cs`](../../STS2_Things/Hooks/PotionContentPatches.cs)：新增 `AtlasFallbackReentrancyGuardPatch`（拦截 `AtlasResourceLoader.LoadFallback(string, string)`，`[ThreadStatic]` `_depth` 上限 `MaxDepth = 4`，`Prefix` + `Finalizer` 严格配对归零）。
4. **自动化回归用例扩充**：
   - [`tools/ThingsConfigProbe/BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs) 与 [`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`](../../tools/ThingsConfigProbe/ThingsConfigProbeNode.cs)：新增第 16 组 `VerifyPorcelainSealTranspilerCoexistenceAndFallback`、第 17 组 `VerifyAtlasFallbackReentrancyGuard` 与异步回归 `VerifyHumanFaceTowerOrphanActiveFaceRecoveryAsync`（覆盖 4 种孤面/复活场景）。

---

## 四、双版本构建、探针与 `v0.115.0` 隔离实机验证

- **静态与打包门禁**：
  - `verify_project.py --pck build/unified/STS2_Things.pck`：**`PASS`**
  - `v115.0` Release：`0w/0e` · 全新导出 `STS2_Things.pck`（`691,711,392 B`，`verify_pck.gd PASS`）· `Merchant bargain presence: PASS` · `Unified SavedProperty cache contract: PASS (48 types)` · `Harmony target probe: PASS (3.2.3.0)`
  - `v111.1` Release（复用共用 PCK）：`0w/0e` · `Harmony target probe: PASS (3.2.3.0)`
  - `build-unified.ps1`：`0w/0e` · `UnifiedPackageProbe PASS (v111.1=529 models / v115.0=539 models)`
- **行为与启动探针**：
  - `ThingsConfigProbe`（`v111.1`）：**`BUGFIX_REGRESSIONS_PASS groups=17`** + **`BUGFIX_REGRESSIONS_ASYNC_PASS groups=1`**
  - `test-imagination-beast.ps1`（`v111.1`）：**`ThingsImaginationBeast action regression: PASS`**
  - `UnifiedStartupProbe`：`v111.1` 全量 **`PASS`** + `v115.0 -LoadOnly` **`PASS`**（`models=2407`）
- **隔离实机 `v0.115.0` 验证（实例 `02c5524c0aad`，已干净关闭 `remaining_pids: []`）**：
  - 实机启动确认 `STS2_Things v3.2.3 (v115.0) - 加载成功!`，零本模组报错。
  - `sts2_game_diagnose` 确认 `PorcelainSealCreatureCmdDamageMoveNextPatch.Transpiler`（`CreatureCmd+<Damage>d__13.MoveNext()`）、`PorcelainSealBeforeDamageReceivedFallbackPatch.Postfix`（`Hook.BeforeDamageReceived`）与 `AtlasFallbackReentrancyGuardPatch.Prefix/Finalizer`（`AtlasResourceLoader.LoadFallback`）全部无错挂载。

![v3.2.3 v0.115.0 隔离实机启动与补丁核验截图](../previews/v323_live_v0115_verify_20261212.png)
