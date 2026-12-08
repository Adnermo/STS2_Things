# F2 玩家反馈全量排查、缺陷修复与 `v3.0.5` 发布验收报告（2026-12-08）

- **日期**：`2026-12-08`
- **发布版本**：`STS2_Things v3.0.5`（`v0.111.0 / v0.111.1` `514` 模型 + `v0.114.0` `524` 模型双版本统一包）
- **排查范围**：对 F2 反馈平台全部待处理报告（9 条 `v3.0.4.0` 新报 + 1 条 `v3.0.1.0` + 13 条历史遗留未关 `v3.0.0.0` + 4 条前序 `v3.0.3.0` `triaged`）逐一核查日志、存档快照、截图与反编译源码，完成代码修复、回归探针验收、版本发布与状态更新。

---

## 一、本轮新增修复的 F2 核心缺陷与防御加固

### 1. `#11891e91` — 《星坯盾》（`ThingsStarAegis`）非格挡技能浪费 `+6` 格挡充能
- **现象**：故障机器人携带《星坯盾》时，回合首张打出《电击》（`Zap`）/《冰冷》（`Chill`）等无格挡技能牌即消耗遗物充能并变灰，随后打出真正加格挡的技能牌无法获得 `+6` 格挡。
- **根因**：旧实现在 `BeforeCardPlayed` / `AfterCardPlayed` 仅按 `CardType.Skill` 消耗充能，未判断该牌是否实际触发格挡结算。
- **修复**：参照原版 `PaelsLegion` / `Vambrace` 模式重构 [`STS2_Things/Relics/ThingsStarAegis.cs`](../../STS2_Things/Relics/ThingsStarAegis.cs)——使用 `AfterModifyingBlockAmount`（仅当 `cardPlay != null` 且该牌实际产生格挡修饰时）才消耗充能并触发 `Flash()`，纯预览 `ModifyBlock(..., cardPlay: null)` 保持显示 `+6` 且不消耗；同步对齐 `localization/{zhs,eng}/relics.json` 描述并在 `tools/JourneyEventsProbe/DepthsProbeNode.cs` 增加非格挡技能不消耗回归。

### 2. `#37506b58` — 《瓦库之余孽》「本能反扑」绕过亡灵契约师奥斯提 `DieForYouPower`
- **现象**：亡灵契约师面对瓦库之余孽，触发「本能反扑」时直接扣主体血量，奥斯提的 `DieForYouPower`（代承伤）完全不生效。
- **根因**：`ThingsVakuuRemnant` 原来给「本能反扑」附加 `.Unpowered()`（`ValueProp.Unpowered`），旨在避免被力量/易伤放大；但原版 `DieForYouPower`、荆棘、火焰屏障、拦截器等钩子均要求 `!props.HasFlag(ValueProp.Unpowered)`。
- **修复**：[`STS2_Things/Monsters/ThingsVakuuRemnant.cs`](../../STS2_Things/Monsters/ThingsVakuuRemnant.cs) 移除 `.Unpowered()`（保留 `ValueProp.Move`），并在 [`STS2_Things/Hooks/VakuuRemnantPatches.cs`](../../STS2_Things/Hooks/VakuuRemnantPatches.cs) 新增 Android ARM64 安全（10 参无 `out` 参数）的 `[HarmonyPriority(Priority.First)]` `Hook.ModifyDamageInternal` 前缀，在反扑作用域内将 `modifyDamageHookType` 收窄为 `ModifyDamageHookType.Cap`（保留 `IntangiblePower` 压伤上限，阻断力量/易伤/虚弱缩放）；同步更新 `UnpoweredSingleAttackIntent` 与 `tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs`（亡灵契约师奥斯提承伤 + 力量/易伤不缩放 + 无实体压伤回归）。

### 3. `#10c621cd` — 第三幕「征程」长廊路线渗出列车专属怪（检票员 / 茶壶蟹等）
- **现象**：玩家在第三幕「征程」全程走拱窗走廊线，却在常规房遭遇列车专属怪物《检票员》（`ThingsTicketInspectorEncounter`）与《茶壶蟹与海鸥》（`ThingsTeapotCrabSeagullEncounter`）。
- **根因（双因叠加）**：
  1. 第三方 `STS2-RitsuLib` 启动期在 `UnfilteredCatalogScope` 作用域内对每个 `ActModel.GenerateAllEncounters()` 调用 `.ToArray()` 急切物化，永久将包含全部 6 组列车专属非 Boss 遭遇的 21 组遭遇冻结进 `ActModel._allEncounters`（同时也使 `ThingsDepths` 运行期配置开关失效）；
  2. `EncounterSelectionPolicy.DrawEncounter` 在候选袋抽空回退时曾重新进入 `UnfilteredCatalogScope`。
- **修复**：
  - [`STS2_Things/Acts/ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs) 与 [`STS2_Things/Acts/ThingsDepths.cs`](../../STS2_Things/Acts/ThingsDepths.cs) 配合 [`STS2_Things/Hooks/MonsterContentPatches.cs`](../../STS2_Things/Hooks/MonsterContentPatches.cs) 增加 `[HarmonyPriority(Priority.Last)]` 实时延迟 `IEnumerable<EncounterModel>` 封装，避免启动期急切物化污染；
  - [`STS2_Things/Hooks/EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs) 新增硬性隔离 `IsTrainExclusiveNonBossEncounter`，并在 `GenerateRooms` 与 `ValidateRoomsAfterLoad` 对已生成/读档 `RoomSet` 中的未访房间执行确定性清理（不触碰 `UpFront` `Rng`），兼容清理 `v3.0.4.0` 遗留污染存档；
  - 在 `tools/CaveGodProbe/JourneyMapRegression.cs` Step 5/5 补齐双版本（`v114.0` & `v111.1`）回归测试。

### 4. `#c695f0ac` — 第三幕联机 S/L 触发 `NMapScreen.SetMap` `ObjectDisposedException: Godot.Control`
- **现象**：第三幕联机使用快刷/重开 S/L 模组后报错「内部错误」，栈顶落于 `NMapScreen.SetMap` 访问已释放 `Godot.Control`。
- **根因**：外部模组 `QuickSlAndRerollStart` 销毁 `NRun` 时跳过了 `oldMapScreen.CleanUp()`，而原版 `NMapScreen._Notification(Predelete)` 漏解绑 `MapChanged -= OnMapChanged` 且 `PeerInputSynchronizer._cursorTranslator` 残留指向已释放地图节点。
- **修复**：新增 [`STS2_Things/Hooks/DefensiveGuards/MapScreenLifecycleGuard.cs`](../../STS2_Things/Hooks/DefensiveGuards/MapScreenLifecycleGuard.cs)（受 `FeatureDefensiveEngineGuardsEnabled` 开关控制）在 `NMapScreen` 退出/销毁与新地图挂载时清理过期监听与悬挂游标翻译器，并加固 `CrossroadPatches`、`NCrossroadLayer`、`JourneyMapVisualPatches` 的 `IsInstanceValid` 防护；在 `JourneyMapRegression.cs` Step 5/5 补齐回归。

### 5. 防御加固（来自 `#aaff058c` / `#7d55a0e9` / `#64302603` 伴生线索）
- [`STS2_Things/RestSite/ThingsWindFinchRestSiteOption.cs`](../../STS2_Things/RestSite/ThingsWindFinchRestSiteOption.cs) & [`STS2_Things/RestSite/ThingsForgeStarBlankRestSiteOption.cs`](../../STS2_Things/RestSite/ThingsForgeStarBlankRestSiteOption.cs)：先执行 `RelicCmd.Obtain`，再执行 `CardPileCmd.RemoveFromDeck(quest)`，防止外部卡面美化模组（`CardArtMod0.0.1` 等）在 `UpdateVisuals` 抛异常时吞掉任务牌却未发遗物。
- [`STS2_Things/Relics/ThingsHotWaxParcel.cs`](../../STS2_Things/Relics/ThingsHotWaxParcel.cs)：过期结算 `CreatureCmd.Damage` 时若 `NGame.Instance.ScreenshakeTarget == null`，挂接一个离树临时 `Control` 作为无副作用屏震接收器并在 `finally` 还原释放，消除 `Missing screenShake target!` 报错（完整保留 `BeforeRoomEntered` 时机与 `NGameOverScreen` 行为）。
- [`STS2_Things/Audio/DepthsActMusicController.cs`](../../STS2_Things/Audio/DepthsActMusicController.cs)：补齐 `&& IsInstanceValid(threadedStream)` 校验，与 `JourneyActMusicController` 保持一致。

---

## 二、F2 全量报告归因与状态更新台账（27 条）

| Report ID（前 8 位） | 上报版本 | 结论分类 | 目标状态 / 版本 | 实证归因摘要 |
| --- | --- | --- | --- | --- |
| `11891e91` | `3.0.4.0` | **本轮修复** | `fixed_in_version: 3.0.5` | 《星坯盾》非格挡技能误耗充能 → `AfterModifyingBlockAmount` |
| `37506b58` | `3.0.4.0` | **本轮修复** | `fixed_in_version: 3.0.5` | 《瓦库之余孽》「本能反扑」绕过奥斯提 `DieForYouPower` → `ValueProp.Move` + `ModifyDamageInternal(Cap)` |
| `10c621cd` | `3.0.4.0` | **本轮修复** | `fixed_in_version: 3.0.5` | `STS2-RitsuLib` 急切 `.ToArray()` + 空袋回退致征程长廊刷出列车怪 → 延迟实时池 + `RoomSet` 确定性清理 |
| `c695f0ac` | `3.0.4.0` | **本轮修复** | `fixed_in_version: 3.0.5` | `QuickSlAndRerollStart` 跳过 `NMapScreen.CleanUp()` 致 S/L 崩 `SetMap` → `MapScreenLifecycleGuard` 防护 |
| `429be25f` | `3.0.4.0` | **本轮修复** | `fixed_in_version: 3.0.5` | `NBilgeSweepScreen.RefreshCellVisual` 释放纹理异常已在 `3.0.5` 修复（注：5P 断线属网络/人数上限/快刷模组，`NMapScreen.Close_Patch1` 系 Act 3 尾钩误归因） |
| `87788902` / `01a88317` | `3.0.3.0` | **本轮修复（伴生）** | `fixed_in_version: 3.0.5` | 伴生的小游戏释放纹理与拱柱缺节点倒塌已于 `3.0.5` 修复（主因仍为 `CombatSolver v1.0.9` 兼容冲突） |
| `828a43a7` / `41f5f570` | `3.0.3.0` | **本轮修复** | `fixed_in_version: 3.0.5` | 《想象之兽》进场 2s / 死亡 20s 同步解码卡顿 → 异步预热、跳拍裁剪与 `Stopwatch` 真实时钟锚定 |
| `bbe18c31` | `3.0.4.0` | **外部模组** | `external_mod` | `HextechRunes` 敌方海克斯 #102 `GiantSlayer`（77 上限血 `1.38×` 增伤：`2×0.75×1.38=2.07→2`），零 `STS2_Things` 缺陷 |
| `aaff058c` | `3.0.4.0` | **外部模组（+容错）** | `external_mod` | `CardArtMod0.0.1` `PortraitPatch.RestoreDefaultState` 访问已释放纹理；`3.0.5` 同步加固休整室先发遗物再移任务牌 |
| `7d55a0e9` | `3.0.4.0` | **外部模组（+容错）** | `external_mod` | `cutenecrobinder0.3` `PortraitPatch.RestoreDefaultState` 访问已释放纹理；`3.0.5` 同步加固 `ThingsHotWaxParcel` 屏震目标 |
| `6ab2aef0` | `3.0.4.0` | **外部模组** | `external_mod` | `HextechRunes` `POWER.HEXTECH_NEXT_TURN_DAMAGE_POWER` 仅客户端生效且缺 `MultiplayerModSync.dll`；`ThingsMisprintTypeImp` 实证 100% 确定性 |
| `a97266ed` | `3.0.0.0` | **外部模组** | `external_mod` | 第三方卡面替换模组 `PortraitPatch.RestoreDefaultState` 访问已释放 `CompressedTexture2D` |
| `1cfe7f10` / `01f0901c` / `5629bc5f` / `ab26d399` / `65d5adb9` | `3.0.0.0` | **旧版已修** | `fixed_in_version: 3.0.1` | 《旧货回收井》`RecoverSkippedAsync` `NotImplementedException`（`3.0.1` 已改 `BlockingPlayerChoiceContext`） |
| `64302603` / `40dbe1c5` / `4495d0e2` / `9c36f37f` / `63663858` / `82928353` / `10d16007` / `512ec1d6` | `3.0.0.0` / `3.0.1.0` | **旧版已修** | `fixed_in_version: 3.0.2` | 日月 P3 燃蚀耗尽 `NCard` 重复释放 / 想象之兽 GPU 卡顿 / 第三幕音频异步异常（均已于 `3.0.2` 修复；`3.0.5` 另补 `DepthsActMusicController` 校验） |

---

## 三、`v3.0.5` 终版构建与 19/19 原生回归探针矩阵

- **双版本与统一包构建**：`scripts/build-all.ps1 -SkipBehaviorProbe -SkipVisualProbe` 全绿（`0` 警告 / `0` 错误）：
  - `v114.0`：`524` 模型，`7,450,112 B`，`SavedProperty (47)`，`HarmonyTargetProbe PASS (3.0.5.0)`
  - `v111.1`：`514` 模型，`7,402,496 B`，`SavedProperty (47)`，`HarmonyTargetProbe PASS (3.0.5.0)`
  - 共用 `STS2_Things.pck`：`669,453,056 B`（`4,422` 项 `savepack`、`0` 个 `.bptc.ctex`、`verify_pck.gd PASS`）
  - 静态与本地化门禁：`verify_project.py PASS`、`verify_fmod.py PASS`、`sts2_localization_audit` 6/6 表 `0` 问题（`relics 127` / `powers 441` / `cards 126` / `settings_ui 317` / `afflictions 63` / `intentgraph 400`）
- **19/19 原生探针全绿**：
  1. `test-journey-map.ps1`（`v114.0` & `v111.1`）：**5/5 PASS**（含 RitsuLib 急切 `.ToArray()` 长廊隔离、`ThingsDepths` 动态配置、`v3.0.4.0` 污染存档清理与 `MapScreenLifecycleGuard`）
  2. `test-vakuu-remnant.ps1`（`v114.0` & `v111.1`）：**PASS**（`1,056` / `1,055` 断言，含亡灵契约师奥斯提承伤、力量/易伤隔离、无实体压伤与 30 项 `OrbitPower`/费用/能量/`CombatHistory`/`applier` 隔离）
  3. `test-journey-events.ps1`（`v114.0`）：**PASS**（`4,205` 断言，含《星坯盾》非格挡技能回归）
  4. `test-depths-returns-wax.ps1`（`v114.0`）：**PASS**（含 `ThingsHotWaxParcel` 无屏震目标过期回归）
  5. `test-crossroads.ps1`（`v114.0` / `v111.1` / `v114.0 -Ui`）：**PASS**（`360` 图 + 2P/3P/32P FIFO 2PC + `CROSSROADS_UI_PASS`）
  6. `test-sun-and-moon.ps1`（`v114.0`）：**PASS**（三阶段 + 潮汐锁定 / 太阳风暴 / 日全食）
  7. `test-imagination-beast.ps1`（`v114.0`）：**PASS**（全 9 序列 2 回合循环 + 异步预热与死亡闪回）
  8. `test-corsair-galleon.ps1`（`v114.0`）：**PASS**（`722` 断言，负 Z 分层与 7 具 Spine 骨架）
  9. `test-corridor-mason.ps1`（`v114.0`）：**PASS**（缺节点 0 血拱柱倒塌零报错）
  10. `test-act1-minigame-events.ps1`（`v114.0`）：**PASS**（`1,561` 断言，5 小游戏释放纹理与退订守卫）
  11. `test-unified-startup.ps1`（`v114.0` & `v111.1`）：**PASS**（`v114.0: 2,391` 模型 Hash `165057318`；`v111.1: 2,174` 模型 Hash `1032726767`）
  12. `test-baselib-bridge.ps1`（`v114.0`）：**PASS**
  13. `test-ritsulib-interop.ps1`（`v114.0`，直连工坊实装 `STS2-RitsuLib.Settings.dll`）：**PASS**
  14. `test-merchant-bargain-session.ps1`：**PASS**（`115` 状态 / `1,040` 转移）
