# 2026-12-12 玩家日志排查、F2 全量分流与六项缺陷修复交付报告

- **日期**：2026-12-12 ~ 2026-12-13
- **目标版本状态**：保持 `v3.2.3`（尚未变更版本号、未覆写 `dist/` 或 Steam `mods/`；F2 后台标记拟归入 `3.2.4`）
- **核心约束**：零 `#if` 条件编译、单套源码同时通过 `v115.0` 与 `v111.1` 双版本 Release `0w/0e` 与全套原生回归探针；完整保留工作区内同期其他功能/内容改动。

---

## 一、11 份玩家上传文件全量诊断结论

| # | 文件 | 环境/版本 | 根因诊断 | 是否本模组缺陷 |
| --- | --- | --- | --- | --- |
| 1 | `sts2.log (1) (1).txt` | Android `STS2Mobile` | 仅含 81 行启动期 logcat，尚未加载至模组阶段，0 报错 | 否 |
| 2 | `godot(3).log` & `godot(3) (1).log` | Windows（两份 SHA-256 完全一致 `7f88e89226f50712`） | Windows 智能应用控制（WDAC）拦截 `STS2-RitsuLib.dll` 与 `STS2_Things.dll`（`0x800711C7`） | 否（系统安全策略） |
| 3 | `godot2026-12-12T19.37.29.log` | `STS2_Things v3.2.3 (v115.0)` | 本模组 0 错；崩溃源于 `BaseLib.Config.UI.NModConfigSubmenu.InitializeModList()` 重复键异常（`Key: BaseLib`） | 否（`BaseLib`） |
| 4 | `godot2026-12-11T23.09.19.log` | `v0.115.0` | 设置中已关闭 `STS2_Things`（L156）；崩溃源于 `MpLib` 调用已移除的 `EventSynchronizer.get_Events()` | 否（`MpLib`） |
| 5 | `godot2026-12-12T18.15.29.log` | `STS2_Things v3.2.3 (v115.0)` | 战斗崩溃源于 `SpireTimeMachine` 调用已移除的 `MelodyCmd.PlayedKiThisTurn`（另含 `TurnRewindOverlay` Z 轴告警与 `Loadout` 报错）；**同时暴露本模组真问题**：角色预载期打印 16 条 `AtlasResourceLoader: Missing sprite 'token/things_*'` 告警（见修复 #2） | **暴露 1 项真告警（已修）** |
| 6 | `godot (13).log` | `STS2_Things v3.1.1 (v114.0)` 运行于 `v0.115.0` | 玩家未更新至 `v3.2.0+` 导致 `MerchantBargainSyncBindPatch` 失效（已于 `v3.2.0` 修复）；其余为 `BetterSlayTheSpire2`、`AxePortrait` 与原版退主界面错误 | 已于 `v3.2.0` 修复 |
| 7 | `godot (12).log` | `STS2_Things v3.2.3 (v115.0)` | 本模组 0 错；Intel Iris Xe（`128 MB` 专用显存）加载 50+ 重型模组在选人界面显存耗尽（`D3D12 0x8007000e → 0x887a0005`） | 否（显存 OOM） |
| 8 | `sts2(1).log` | Android `STS2Mobile` 双人联机 | 14 次 `Model was accessed before it was set` 来自 `WaterfallGiantMod`；校验和 ID 82 不同步发生在原版 1 层 `TOADPOLE` 战的 `WATERFALL_GIANT_STRIKE`（零本模组内容参与）；**同源复现 `token/things_vakuu_*` 图集缺失告警**（见修复 #2） | **复现告警（已修）** |
| 9 | `a72e405e23349f0a6e769ffbf7d4d23b.temp` | 截断下载文件（30.00 MiB） | 未下完的 iOS `.ipa` 安装包分片，非日志文件 | 否 |
| 10 | `sts2-logs-20261211-221600.zip` | Android `STS2Mobile` | 与上一轮已分析的同源压缩包 SHA-256 完全一致（`16d457960be5...`），已于 `v3.2.3` 补齐 `AtlasFallbackReentrancyGuardPatch` | 已于 `v3.2.3` 防护 |

---

## 二、11 条 2026-12-12 F2 报告全量分流结果

全部 11 条报告均已通过 `sts2_report_triage` 完成后台状态回写：

| Report ID | 玩家描述摘要 | 版本/模式 | 最终状态 | 归因 / 修复版本 |
| --- | --- | --- | --- | --- |
| `26625e53-9036-4950-ae6e-14d0f3f154ec` | 打想象之兽联机，第二回合多人联机不同步 | `3.2.3` / 房主 | `fixed_in_version` | `STS2_Things` / **`3.2.4`**（修复 #1） |
| `b7878477-a454-4d34-b40d-77714de25932` | 事件附魔加一费翻倍无法给进化后的异鸟猛击使用（并附旧局坩埚报错） | `3.2.3` / 房主 | `fixed_in_version` | `STS2_Things` / **`3.2.4`**（修复 #3 & #4） |
| `c1994232-0cf7-4d2b-b4f6-cda5737e1988` | 愚者傻瓜对瓦库之余孽奏效 | `3.2.3` / 单人 | `fixed_in_version` | `STS2_Things` / **`3.2.4`**（修复 #5，遥测未实触发但补强 3 处隔离防线） |
| `998544e3-3d06-467c-a04e-69317b16df05` | 不能横着走了呀 | `3.1.1` / 客机 | `fixed_in_version` | `STS2_Things` / `3.2.0`（旧版运行于 `v0.115.0`） |
| `bb887e77-16df-482b-ab0f-9945ad7fbffe` | 卡住在第一幕 Boss 关 | `3.2.3` / 单人 | `external_mod` | `SingleplayerCard`（`MidnightSolo.OnUpgrade` 调用已移除的 `CardModel.UpgradeInternal()`） |
| `6e2b3d9d-d68e-4a04-a106-44c33c52b19e` | 联机拿事件任务道具界面卡死 | `3.2.3` / 房主 | `needs_info` | 房主日志中 P1 已正常完成 `ThingsStarBlank.TAKE_BLANK` 且本模组 0 错，含 31 个外部模组且缺客机日志 |
| `b9d0b5f8-080b-4ef5-9514-e75b17082882` | 三层联机错误，朋友看不到画面 | `3.2.3` / 房主 | `needs_info` | 全程 31 层 0 不同步；`first byte 70` 来自客机仅客户端模组触发原版 `_warnedMessageTypes` 刷屏，三层 2 层仅 P1 卡在 `Start` 且缺客机日志 |
| `0424280a-0644-4640-915d-eebd739b710d` | 每次遇到敌人塞牌会卡住 | `3.2.3` / 单人 | `external_mod` | `No color cards lewd full feminization complete version`（`PortraitPatch.RestoreDefaultState` 释放纹理异常） |
| `69c15b2e-f6cc-4dd4-ae6f-706bbd1203d1` | 白昼和黑夜抽到时会卡住 | `3.2.3` / 单人 | `external_mod` | `No color cards lewd full feminization complete version`（同上） |
| `cc051ac3-0b0e-4f26-8975-226317038942` | 选角色开始后进不了涅奥 | `3.2.3` / 单人 | `external_mod` | `BetterExperience`（v1.5.5 破坏 `MutableClone` 与引用已移除 `Cards.Scare`；同步完成修复 #6 防护本模组设置页） |
| `71152576-1762-40a0-8b3d-a9d8a052ac72` | 愚者打牌悬在半空没效果 | `3.2.3` / 单人 | `external_mod` | `FoolRenaCombatSfx`（调用已移除的 `MelodyCmd.PlayedWahThisTurn`） |

---

## 三、六项缺陷修复与回归覆盖详情

### 修复 #1（P0）：想象之兽联机不同步 & 血翼蛾只读路由器防误触
- **根因**：房主端第三方意图预览/提示模组（`XiaoSpireHint` / `intentgraph2`）跨过 `MonsterMoveStateMachine.SetCurrentState`，直接对活体怪物调用 `FollowUpState.GetNextState(owner, clonedRng)`。想象之兽在回合 2（或任意形态第 2 回合）`_switchedDuringCurrentCycle == false` 时进入 `StateMachineFallback`，仅在房主端清空 `ThingsScribbled` 附魔/费用并切换形态与形态袋，造成校验和 ID 20 不同步；血翼蛾 `NoRepeatBagBranchState.GetNextState` 亦存在同源隐患。
- **改动文件**：
  - [`ImaginationFormModels.cs`](../../STS2_Things/Monsters/ImaginationForms/ImaginationFormModels.cs)（`L133-L164`）：`ImaginationFormRouterState` 新增 `IsEntered`、`OnEnterState()`、`OnExitState()` 与构造参数 `initiallyEntered`（覆盖状态机构造器直接赋值 `_currentState = _initialState` 而不调用 `OnEnterState()` 的边界），路由委托透传 `isEntered`。
  - [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs)（`L1051-L1100`, `L1129-L1219`, `L1297-L1355`）：新增 `IsCommittedRouterRoll(...)`（校验 `isEntered`、`IsMutable`、宿主匹配、`!ExternalCombatSimulationGuard.IsActive` 及 `ReferenceEquals(rng, RunRng.MonsterAi)`）与纯只读 `PeekNextFormCycleMoveId(...)`；非提交态下零字段改动、零侵蚀清理、克隆 `_formBag` 与 `Rng` 返回确定性下一招。
  - [`ThingsBloodwingMoth.cs`](../../STS2_Things/Monsters/ThingsBloodwingMoth.cs)（`L18`, `L285-L355`）：`NoRepeatBagBranchState` 接入同源 `OnEnterState/OnExitState` 与 `IsCommittedRoll`，非提交态克隆 `_remainingBag` 与 `Rng`，零修改 `_remainingBag` / `_isFirstBagDraw` / `_lastMoveId`。
- **新增回归**：
  - [`ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs)（`VerifyOutOfBandRouterPeekSafetyAsync`，覆盖 T2 `ThingsScribbled` 零修改、`_pendingRealismSwitch` 零提前翻转、`OpeningSelectRouterId`、`ExternalCombatSimulationGuard` 与血翼蛾跨袋边界）。
  - [`BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)（Group 21：`VerifyBloodwingMothOutOfBandPeekZeroMutation`）。

### 修复 #2（P1）：`ThingsCardModel.PortraitPath` 直读独立 PNG 消除图集缺失告警
- **根因**：`ThingsCardModel.PortraitPath` 先探测 `base.PortraitPath`（虚拟 `.tres`），而原版 `AtlasResourceLoader._Exists` 在存在回退 PNG 时返回 `true`，迫使全部模组卡牌（含 `things_tidal_drench_card` 与 28 张瓦库指令牌）走 `AtlasResourceLoader._Load -> LoadFallback` 嵌套同步加载并在预载期刷屏 `[WARN] AtlasResourceLoader: Missing sprite 'token/things_*'`。
- **改动文件**：
  - [`ThingsCardModel.cs`](../../STS2_Things/Core/Models/ThingsCardModel.cs)（`L52-L79`）：改为优先检测独立 `fallbackPath`（`res://images/packed/card_portraits/{pool}/{id}.png`），存在即直返 PNG，仅在无独立 PNG 时回落 `base.PortraitPath`。
- **新增回归**：[`BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)（Group 18：`VerifyThingsCardDirectPngPortraits`，覆盖 `ThingsTidalDrenchCard`、`ThingsSurrender`、全部 28 张瓦库指令牌与全量 `ThingsCardModel` 子类）。

### 修复 #3（P1）：「配重（`ThingsWeighted`）」跨版本支持 `GOD_BYRD`（进化异鸟猛击）与 `CAPTURE_SPIRIT`（捉魂）
- **根因**：`v0.115.0` 的 `GodByrd`（技能牌、0 费、`DamageVar(30m, ValueProp.Unpowered)`）通过 `PowerCmd.Apply<GodByrdPower>(..., DynamicVars.Damage.BaseValue, ..., cardSource: this)` 结算，原本既被 `HasPoweredDamageVar` 拒之门外，又绕过了 `DamageCmd` 伤害倍率钩子。
- **改动文件**：
  - [`ThingsWeighted.cs`](../../STS2_Things/Enchantments/ThingsWeighted.cs)（`L3`, `L18-L66`）：通过 `Id.Entry`（零 `#if`）支持 `"GOD_BYRD"` 与 `"CAPTURE_SPIRIT"`；在 `CanEnchant` 放行、在 `EnchantDamageMultiplicative` 为两张牌翻倍非强化伤害与牌面预览，并重写双版本一致的 `ModifyPowerAmountGivenMultiplicative` 为 `GOD_BYRD` 施加的 `GOD_BYRD_POWER` 返回 `2m`（30→60 / 40→80，且不波及自身触发的无 `cardSource` 伤害或其他能力）。
  - [`localization/zhs/enchantments.json`](../../STS2_Things/localization/zhs/enchantments.json)、[`localization/eng/enchantments.json`](../../STS2_Things/localization/eng/enchantments.json)、[`localization/zhs/events.json`](../../STS2_Things/localization/zhs/events.json)、[`localization/eng/events.json`](../../STS2_Things/localization/eng/events.json)：将“攻击伤害 / 非X费攻击或格挡牌”微调为“伤害 / 非X费伤害或格挡牌”，消除与技能伤害牌的词条矛盾。
- **新增回归**：[`BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)（Group 20：`VerifyThingsWeightedUnpoweredDamageAndGodByrd`，在 `v115.0` 上实跑 `GOD_BYRD` + `GOD_BYRD_POWER` 并输出 `GOD_BYRD_WEIGHTED_VERIFY: PASS`）。

### 修复 #4（P1）：`ThingsCauldronHandMessage` 持久化 `INetGameService` 生命周期
- **根因**：不可靠高频消息 `ThingsCauldronHandMessage`（`Unreliable`, `ShouldBuffer => false`）原挂于 `RunLocationTargetedMessageBuffer` 并在 `RunManager.CleanUp` 立即注销，切房/重载期间在途 UDP 包触发 `NetMessageBus.SendMessageToAllHandlers` 无处理器报错（F2 `b7878477` 历史故障 `fault-1b1d70c5-2`）。
- **改动文件**：
  - [`ThingsEventMinigameSync.cs`](../../STS2_Things/Events/Minigames/ThingsEventMinigameSync.cs)（`L919-L1038`, `L1128-L1144`）：改用 `ConditionalWeakTable<INetGameService, CauldronHandTransportBinding>` 直接在 `INetGameService` 注册持久化处理器，仅在 `Disconnected` 时注销（对齐原版 `PeerInputSynchronizer`）；非活跃局或位置不匹配的过期包静默丢弃；`SendCauldronHandUpdate` 增加 `!IsRunActive` / 连接状态早退守卫。
- **新增回归**：[`BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)（Group 19：`VerifyCauldronHandPersistentHandlerLifecycle`）。

### 修复 #5（P1）：瓦库之余孽一阶段防御性隔离加固
- **背景**：F2 `c1994232` 遥测证实 13 层瓦库一阶段 `EndPlayerTurnAction` 耗时 13–20ms 未实际触发 `SimpletonPower`，但代码审计发现外部模组直接调 `PlayerCmd.EndTurn` / `CardCmd.AutoPlay` 或高优先级 `AfterAutoPostPlayPhaseEntered` 补丁存在绕过缺口。
- **改动文件**：
  - [`VakuuRemnantPatches.cs`](../../STS2_Things/Hooks/VakuuRemnantPatches.cs)（`L536-L566`, `L729-L743`, `L1314-L1340`）：① `RestoreVakuuPilesBeforeAutoPostPlayPatch` 设 `[HarmonyPriority(Priority.First)]`；② 新增 `PlayerCmdEndTurnGuardPatch`（`Priority.Last` + `__runOriginal`）拦截一阶段直接 `PlayerCmd.EndTurn` 并走规范一→二阶段切手；③ 新增 `BlockCommandCardsAutoPlayPatch`（`Priority.Last` + `__runOriginal`）阻断对 `ThingsVakuuCommandCard` 的 `CardCmd.AutoPlay`（对 `AutoPlayFromDrawPile` 已移入 `PlayPile` 的情况自动回弃防滞留）。
- **新增回归**：[`VakuuRemnantProbeNode.cs`](../../tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs)（更新 `auditedBoolPrefixes` 44→46，新增 `CheckPhase1EndTurnAndAutoPlayDefensiveGuards`，并将探针内 `PlayCommandCardAsync` 对齐真实手打路径）。

### 修复 #6（P2）：`NThingsSettingsSubmenu.CreateCardTile` `TrySafe` 防护
- **改动文件**：[`NThingsSettingsSubmenu.cs`](../../STS2_Things/UI/Config/NThingsSettingsSubmenu.cs)（`L1949-L1951`）：将 `canonical.ToMutable()` 与 `canonical?.Title` 纳入 `TrySafe(...)`，避免第三方损坏 `MutableClone` 的补丁（如 `BetterExperience v1.5.5`）波及本模组设置页渲染。

---

## 四、双版本构建与自动化验证清单

| 检查项 | 目标版本 | 结果 | 关键摘要 |
| --- | --- | --- | --- |
| `python scripts/verify_project.py` | 源码全量 | **PASS** | `STS2_Things source audit: PASS`（零 `#if`） |
| `sts2_localization_audit` | `enchantments.json` / `events.json` | **PASS** | `enchantments`: 23 键 0 问题；`events`: 2008 键 0 缺键/多余键 |
| `scripts/build.ps1 -TargetVersion v115.0` | `v115.0`（重导 PCK） | **PASS** | `0w/0e`，PCK 资产契约 PASS，SavedProperty 48 类 PASS，Harmony `3.2.3.0` PASS |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck ...` | `v111.1`（复用 PCK） | **PASS** | `0w/0e`，SavedProperty 48 类 PASS，Harmony `3.2.3.0` PASS |
| `scripts/test-things-config.ps1 -TargetVersion v115.0 -BugfixOnly` | `v115.0` | **PASS** | `GOD_BYRD_WEIGHTED_VERIFY: PASS`、`BUGFIX_HEADLESS_CORE_PASS groups=4`（0 错） |
| `scripts/test-things-config.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | `BUGFIX_REGRESSIONS_PASS groups=21` + `ASYNC_PASS groups=1` |
| `scripts/test-imagination-beast.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | 含 5 组 `VerifyOutOfBandRouterPeekSafetyAsync`（想象之兽 + 血翼蛾） |
| `scripts/test-vakuu-remnant.ps1` | `v115.0` & `v111.1` | **PASS** | `v115.0`: **1,392 assertions**；`v111.1`: **1,391 assertions** |
| `scripts/test-coalbelly-furnace.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | **397 assertions**（验证独立 PNG `PortraitPath` 无回归） |
| `scripts/test-five-events.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | 含歪斜砝码 / 配重事件，0 错误 |
| `scripts/test-act1-minigame-events.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | **1,561 assertions**（含 `THINGS_BRONZE_CAULDRON`） |
