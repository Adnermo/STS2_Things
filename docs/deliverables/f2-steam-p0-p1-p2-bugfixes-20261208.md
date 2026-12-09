# F2 与 Steam 反馈 P0/P1/P2 全量 8 项缺陷修复交付（2026-12-08）

> 状态：本地源码、场景、双语文本与回归探针已全部完成并通过 `v114.0` / `v111.1` 双版本验证（零 `#if`、零警告、零错误）；未改动 `3.0.5` 版本号，未覆盖 `build/`、`dist/` 或 Steam `mods/`，亦未执行 `git commit`（保留同仓并发改动隔离）。

---

## 1. 成品展示

### 1.1 视觉修复四联实机总览（1920×1080 实机 GPU 渲染）

![F2 与 Steam 反馈视觉修复四联总览](../previews/f2_steam_fixes_visual_overview_20261208.png)

- **A / B · 燃煤胃炉（`ThingsCoalbellyFurnace`）构图回调**：将遭遇锚点由 `(1624, 864)` 上移至 `(1664, 788)` 并将视觉缩放由 `1.0` 收束至 `0.80×`，同时重标 `Bounds` / `IntentPos` / `CenterPos` / `OrbPos` / `TalkPos`——顶部意图完全避让第 1–2 行遗物栏，底部血条（`1386/1386`）、`79` 护盾及能力图标全部上收至「结束回合」按钮与手牌安全带之上，与四名玩家站位零重叠。
- **C / D · 活体巨岩（`ThingsCaveGod`）抓取血条分层修复**：抓取追踪期间将玩家 `%HealthBar`（`NCreatureStateDisplay`，含血条、护盾 `18` 与力量 `3` 等能力图标）抬升至全局 `Z = -5`（`ZAsRelative = false`），高于前拳石指遮罩 `FrontFistOverlay`（`Z = -16`）与巨岩手臂 UI（`Z = -6`）、低于 `CombatUi`（`Z = 0`）；同时保留角色本体（`Z = -17`）在石拳内的 2.5D 夹层抓握质感，并在释放/复原时无泄漏归位至相对 `Z = 0`。

### 1.2 燃煤胃炉实机完整招式循环动图（40 帧实解码复核）

![燃煤胃炉修复后完整招式循环动图](../previews/coalbelly_furnace_fix_loop_20261208.gif)

---

## 2. 8 项修复清单与实现方案

| 编号 | 级别 | 来源 | 问题根因 | 修复方案与涉及文件 |
| --- | --- | --- | --- | --- |
| **A** | **P0 软锁** | F2 [`8b251f91`](https://sts2-things-reports) | `司闸鬼（ThingsBrakeFiend）` 敌方回合 `EmergencyBrakeMove` 对带 `Sly`（狡猾）词条的 `Survivor` 调用 `CardCmd.Discard` 传入 `ThrowingPlayerChoiceContext`，触发选牌弃牌时在 `SignalPlayerChoiceBegun` 抛 `NotImplementedException` 中断回合循环 | [`ThingsBrakeFiend.cs`](../../STS2_Things/Monsters/ThingsBrakeFiend.cs)：`EmergencyBrakeMove` 改用原版 `FlushPlayerHand` 等价的 `CardPileCmd.Add(remainingInHand, PileType.Discard)`；`OnGearChangedAsync` 在非玩家回合侧同样经由 `CardPileCmd.Add` 落入弃牌堆，并将 `ThrowingPlayerChoiceContext` 升级为 `BlockingPlayerChoiceContext`。新增 [`BrakeFiendActionRegression.cs`](../../tools/CaveGodProbe/BrakeFiendActionRegression.cs) Suite 6（6a/6b 实测空 `CardSelectorStack` + 零异常）。 |
| **B** | **P1 遗物冲突** | Steam `bananice` | `窄口取景器（ThingsNarrowViewfinder）` 在 `ModifyCardRewardOptionsLate` 末尾硬删最后一张牌，导致原版 `吃不完的糖（LastingCandy）` 追加在第 4 位的必出能力牌被误删，且浪费一次稀有度保底抽取 | [`NarrowViewfinderRareOddsPatch.cs`](../../STS2_Things/Hooks/NarrowViewfinderRareOddsPatch.cs)（去除 `#if`）+ [`ThingsNarrowViewfinder.cs`](../../STS2_Things/Relics/ThingsNarrowViewfinder.cs)：在 `CreateForReward` 抽牌前以 `AsyncLocal` 作用域先行缩减 `ref int cardCount = Math.Max(1, cardCount - count)`，使 `LastingCandy` 后续附加的奖励牌完整保留；作用域外（如 `CardReward.OnRelicObtained`）自动跳过 `IsRelicAddedBonusCard` 并移除末尾基础选项。新增 [`DepthsProbeNode.cs`](../../tools/DepthsReturnsWaxProbe/DepthsProbeNode.cs) 4 组 `LastingCandy × Viewfinder` 交叉回归（正反顺序、`Reroll`、`OnRelicObtained` + `FrozenEgg`）。 |
| **C** | **P1 存退黑屏 + Esc 无响应** | Steam `R_Start` | 5 个交互小游戏在 `Save & Quit` 期间存在四重隐患：① `RunManager.CleanUp` 触发时 `IsRunActive` 仍为 `true`；② `_ExitTree` 同步续跑 `TaskCompletionSource` 导致 `finally` 在 `RemoveChildSafely(NRun)` 中途重入 `NOverlayStack.Remove`；③ 奖励后缺少 `IsRunActive` 守卫且 `OnConfigChanged` 在退场界面上误触发；④ `_UnhandledInput` 吞掉 `Esc` 导致无法打开暂停菜单 | [`ThingsEventMinigameSync.cs`](../../STS2_Things/Events/Minigames/ThingsEventMinigameSync.cs)（`Priority.First` Prefix + Finalizer 维护 `_isRunCleaningUp`）、[`ThingsMinigameUiTheme.cs`](../../STS2_Things/Events/Minigames/ThingsMinigameUiTheme.cs)（`IsPauseOrEscapeEvent` 放行 `Esc`/`MegaInput.pauseAndBack`）、5 个小游戏模型与 4 处远端等待器全量启用 `TaskCreationOptions.RunContinuationsAsynchronously`、5 个界面（`NBilgeSweepScreen` / `NClamClawScreen` / `NForestPlinkoScreen` / `NRuneLoomScreen` / `NBronzeCauldronScreen`）增补 `WasClosedByOverlayStack`、`AfterOverlayClosed` 调 `_minigame?.ForceEnd()` 与 `OnConfigChanged` 活跃守卫，5 个事件（`ThingsBilgeMines` / `ThingsClamClaw` / `ThingsForestPlinko` / `ThingsMossRuneLoom` / `ThingsBronzeCauldron`）补全重入守卫与奖励后 `IsRunActive` 守卫。 |
| **D** | **P2 引擎树忙报错 ×35** | F2 `8b251f91` / `e3b8fda3` | 对象池复用的 `NCard` 虽 `body.IsNodeReady() == true`，但在 `_Ready()`/`_EnterTree()` 阶段 `body->data.blocked > 0`，同步 `body.AddChild(host)` + `body.MoveChild` 触发引擎报错 | [`NCollagedCardOverlay.cs`](../../STS2_Things/Visuals/NCollagedCardOverlay.cs)、[`NDeconstructedCardOverlay.cs`](../../STS2_Things/Visuals/NDeconstructedCardOverlay.cs)、[`NAsciiCardOverlay.cs`](../../STS2_Things/Visuals/NAsciiCardOverlay.cs)：从 `_Ready()`/`_EnterTree()` 调用时一律走去重延后挂载（`allowImmediateBodyMutation = false` + `_foregroundMountQueued`），挂载后校验 `ReferenceEquals(host.GetParent(), body)` 并在失败时安全释放，树忙期间禁止对 `oldHost` 执行同步 `MoveChild`/移除。在 [`ThingsConfigProbeNode.cs`](../../tools/ThingsConfigProbe/ThingsConfigProbeNode.cs) 新增 C & D 专项回归套件。 |
| **E** | **P2 怪物遮挡 HUD** | Steam `Hirsch''` / `wink` | `燃煤胃炉` 尺寸偏大且落点偏低，顶部意图贴近遗物第 1–2 行，底部血条/能力被「结束回合」与手牌盖住 | [`things_coalbelly_furnace_encounter.tscn`](../../scenes/encounters/things_coalbelly_furnace_encounter.tscn)（`furnace` `(1624, 864) → (1664, 788)`）+ [`coalbelly_furnace.tscn`](../../scenes/creature_visuals/coalbelly_furnace.tscn)（`Visuals` `scale (0.8, 0.8)`，重标 `Bounds (-310, -568, 122, 6)`、`CenterPos (-224, -270)`、`IntentPos (-270, -540)`、`OrbPos (-169, -454)`、`TalkPos (-344, -392)`）。 |
| **F** | **P2 休整室覆盖层模糊** | Steam `Atrli` / `Acym` | 高性能模式（`FeatureLowPerfModeEnabled == false`）下第三幕征程休整室 `BrazierHeatHaze`（`hint_screen_texture`）在升级牌/牌库等覆盖层打开时仍处于可见状态，污染 Godot 4 单帧屏幕采样快照 | [`JourneyRestSiteLayoutPatch.cs`](../../STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs)：新增 `IsRestSiteCoveredByOverlay()` 并订阅 `ActiveScreenContext.Instance.Updated`（离场自动退订），高性能模式下检测到覆盖层遮挡时自动隐藏 `RestSiteLighting/BrazierHeatHaze`，关闭覆盖层即恢复（保持原节点路径不变）。 |
| **G** | **P2 巨岩抓取挡血条/盾** | Steam `迪奥 布兰度` | `活体巨岩` 左/右手抓取期间 `FrontFistOverlay`（`Z = -16`）绘制在玩家（`Z = -17`）前方，顺带盖住挂载在玩家下的 `%HealthBar` 与护盾/能力图标 | [`NCaveGodBossBackground.cs`](../../STS2_Things/Visuals/NCaveGodBossBackground.cs)：新增 `CapturedPlayerUiZIndex = -5` 与 `SetCapturedPlayerStateDisplayZ`，在 `StartGrabTracking` 与 `_Process` 中抬升 `%HealthBar` 至全局 `Z = -5`，在 `RestoreCapturedPlayersInstantly` 中还原为 `ZAsRelative = true; ZIndex = 0`。 |
| **H** | **P2 文案精度与自然度** | Steam `Fgdfgfthgr` | 负熵药水缺 `50%` 升级率、`twin_astrolabe` 残留 `首破血攻击`、低性能模式说明冗长、`失败作 #C1001/#C1000` 缺空格、`时光回表` 句式略生硬且未明示灾厄豁免 | [`potions.json`](../../STS2_Things/localization/zhs/potions.json)（双语补 `50%`）、[`zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)（`首次未格挡攻击使1牌着火（3）`）、[`settings_ui.json`](../../STS2_Things/localization/zhs/settings_ui.json)（双语精简低性能说明）、[`zhs/monsters.json`](../../STS2_Things/localization/zhs/monsters.json) & [`zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json)（`失败作 #C1001 四体`/`#C1000 六体` + 同步更新 [`TetraConstructActionRegression.cs`](../../tools/CaveGodProbe/TetraConstructActionRegression.cs)）、双语 [`powers.json`](../../STS2_Things/localization/eng/powers.json)（`时光回表` 自然句式 + 灾厄豁免）。 |

### F2 同步分流记录

- `8b251f91-dcd6-4f8d-925c-57b78f8ddb2e` → `triaged`（`STS2_Things`，已记录 Bug A + Bug D 本地修复及双版验证结果，待下个版本随发布关闭）。
- `e3b8fda3-650f-4f24-ae31-af7bc2f5b84a` → 保持 `new`（已附注 Bug D `NCollagedCardOverlay` 树忙日志已修，接触网电线杆视觉取舍留待作者定夺）。
- 另 3 条先期已分流：`57ec5505`（`external_mod` · `CombatSolver`）、`0e60d2c7`（`not_a_bug` · 并行武装车厢正常机制）、`33b319c9`（`not_a_bug` · 征程可破坏道具正常机制）。

---

## 3. 验收结果矩阵

| 验证项目 | `v114.0` | `v111.1` | 关键指标 / 备注 |
| --- | --- | --- | --- |
| `verify_project.py` 源码审计 | **PASS** | — | 零 `#if` 违规、零硬编码/结构问题 |
| `sts2_localization_audit`（5 张表） | **5/5 PASS** | — | `potions` 82、`intentgraph` 400、`settings_ui` 341、`monsters` 546、`powers` 444，全部 `issue_count = 0` |
| 隔离 Release 编译 + PCK 导出 | **0w / 0e** | **0w / 0e** | 产物均写入隔离临时目录，未覆盖 `build/` / `dist/` / Steam `mods/` |
| `verify-harmony-targets.ps1` | **PASS (`3.0.5.0`)** | **PASS (`3.0.5.0`)** | 全部 Harmony 目标与签名双版匹配 |
| `BrakeFiendActionRegression`（Bug A） | **PASS（106 项）** | **PASS（106 项）** | 含新增 Suite 6a/6b `Sly Survivor` 零异常 + 空 `CardSelectorStack` |
| `DepthsReturnsWaxProbe`（Bug B） | **PASS（529 断言）** | **PASS（529 断言）** | 含新增 4 组 `LastingCandy × Viewfinder` 交叉用例 |
| `Act1MinigameEventsProbe`（Bug C） | **PASS（1,561 断言）** | **PASS（1,561 断言）** | 5 个小游戏事件 + 联机同步全绿 |
| `HiveDepthsEventsProbe`（Bug C） | **PASS（291 断言）** | **PASS（291 断言）** | 深处/蜂巢事件与小游戏契约全绿 |
| `ThingsConfigProbe`（Bugs C & D） | **PASS** | **PASS** | 含 `VerifyMinigameCleanupAndCardForegroundHostRegressionsAsync`，0 树忙报错 |
| `JourneyRestSiteProbe`（Issue F） | **PASS（1,864 断言）** | **PASS（1,733 断言）** | 高/低性能着色器与覆盖层逻辑零报错 |
| `CoalbellyFurnace` 动作 + 预览 + 动图（Issue E） | **PASS（397 断言）** | — | 5 张 1080p 静帧 + 160 帧 GPU 渲染 + 40 帧循环 `.gif` 全解码人工目视通过 |
| `CaveGod` 动作 + UI + 抓取血条 GPU 实测（Issue G） | **PASS（0 stderr）** | — | 左/右抓均实证 `captiveZ=-17, frontFistZ=-16, healthBarZ=-5 (rel=False)` 且释放归位 `Z=0 (rel=True)`，`18` 护盾 + `54/80` 血条 + 力量 `3` 完全清晰 |
| `TetraConstruct` / `TwinAstrolabe` / `TimewarpPocketwatch`（Issue H） | **PASS（0 stderr）** | **PASS（Timewarp 0 stderr）** | `#C1001`/`#C1000`、`TwinAstrolabe` 与 `TimewarpPocketwatch` 双版全绿 |

> 说明：因同仓另一并发会话正在编写 `tools/CaveGodProbe/LagavulinHatchlingActionRegression.cs`（存在未完工编译错误），本次未触碰任何并发文件，而是通过完全只读的临时隔离副本 `CaveGodProbeClean` 跑完 `CaveGodProbe` 全部相关回归与 GPU 渲染验收。

---

## 4. 变更文件范围

- 核心源码（25 文件）：`ThingsBrakeFiend.cs`、`NarrowViewfinderRareOddsPatch.cs`、`ThingsNarrowViewfinder.cs`、`Events/Minigames/*`（12 文件）、`Events/Things{BilgeMines,ClamClaw,ForestPlinko,MossRuneLoom,BronzeCauldron}.cs`（5 文件）、`Visuals/N{Collaged,Deconstructed,Ascii}CardOverlay.cs`（3 文件）、`Visuals/NCaveGodBossBackground.cs`、`Hooks/JourneyRestSiteLayoutPatch.cs`。
- 场景与双语文本（10 文件）：`coalbelly_furnace.tscn`、`things_coalbelly_furnace_encounter.tscn`、`{eng,zhs}/potions.json`、`zhs/intentgraph.json`、`{eng,zhs}/settings_ui.json`、`zhs/monsters.json`、`{eng,zhs}/powers.json`。
- 回归探针（4 文件）：`BrakeFiendActionRegression.cs`、`TetraConstructActionRegression.cs`、`DepthsProbeNode.cs`、`ThingsConfigProbeNode.cs`。
- 交付文档与预览资产：`docs/deliverables/f2-steam-p0-p1-p2-bugfixes-20261208.md`、`docs/previews/f2_steam_fixes_visual_overview_20261208.png`、`docs/previews/coalbelly_furnace_fix_loop_20261208.gif`、`docs/README.md`。
