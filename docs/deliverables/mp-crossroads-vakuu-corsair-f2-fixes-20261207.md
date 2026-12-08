# 多人商店横路 2PC 投票、瓦库余孽能量/费用隔离、铁帆海盗船分层与 F2 修复交付（2026-12-07 · 待发 `v3.0.5`）

> **当前状态**：已完成 `v0.114.0` 与 `v0.111.1` 双版本 `Release` 构建、共用 PCK 导出、统一包封装及 **13/13 原生与视觉探针全绿**；**尚未**升级版本号、提交/推送 Git、修改本地 Steam `mods/` 或发布 `v3.0.5`（历史基线 `v3.0.4` / `b15c07f3` 与 `dist/v3.0.*` 未动）。

---

## 一、交付总览（4 项代码修复 + 1 项原版 RNG 核查 + 7 条 F2 分流）

| 主题 | 根因 | 修复内容 | 核心文件 |
| --- | --- | --- | --- |
| **1. `v0.114.0` / `v0.111.1` 多人横路零不同步重构** | ① `IsPurchaseBlockedInCurrentRoom` 在多人商店/假商人内静默禁点（含 Proceed 打开地图后）；② `v0.114.0` 战后 `SetTravelEnabled(true)` 早于 `SetCombatState(NotInCombat)`，`NonCombat` 动作被 `EnqueueOrHoldUntilCombatEnd` 延迟/取消；③ 断线队友留在 `run.Players` 永久卡住凑钱；④ 战后 `RewardsSetSynchronizer` 缓冲金币竞态；⑤ 拒绝仅 `Log.Warn` 无 UI 提示 | 新增 **4 个 `Reliable` / `ShouldBuffer` 位置缓冲 `INetMessage` 结构体** 的 **2PC 投票 + 本地临时锁店** 协议（支持 2P–32P 及 `>64P`，`AgreedPayerIds` 采用 1-bit 紧凑位图，32P 仅 ~285B `< 1024B` 零扩容告警）；保持 **`GameActionType.NonCombat`**（避免 `Any` 在开战边界触发 `SendPostActionChecksum` 偏移断连）；补齐 `CanEnqueueNow`（`CombatState == NotInCombat`、`!IsInProgress && !IsStarting`、`v114` `!IsChangingRooms && !IsPotionUseLocked`）；`v114` 拦截 `MerchantSynchronizer.PurchaseLocalEntry`，`v111.1` 同时拦截 2 参 `MerchantEntry.OnTryPurchaseWrapper` 与**被遮蔽的 3 参 `MerchantCardRemovalEntry.OnTryPurchaseWrapper`**，锁店期间禁止本地 `UsePotionAction`；Host 权威签发规范 `PayerIds`（自动豁免断线队友、剥离伪造标志）；同意后取消继续持锁直至 Host 确认或提交落地；战后 `CombatRoom` 等待 `RewardsSetSynchronizer` 缓冲奖励清空；新增纯 `Control`（`ZIndex = 0`、零 `CanvasLayer`）非侵入式 `NCrossroadProposalHud` 投票卡与自动消退提示条；`eng`/`zhs` 各增 42 键（`317/317` 零问题） | `Map/CrossroadMultiplayerSync.cs`, `Map/NCrossroadProposalHud.cs`, `Map/ThingsUnlockCrossroadAction.cs`, `Map/CrossroadPatches.cs`, `Map/NCrossroadLayer.cs`, `Map/NCrossroadButton.cs`, `Platform/Sts2VersionSeam.cs`, `localization/{eng,zhs}/settings_ui.json` |
| **2. 瓦库之余孽（环绕轨道）及全仓误加费排查** | `VakuuRemnantPatches` 仅隔离 5 个 `Hook`，漏掉 `Hook.AfterEnergySpent`（`OrbitPower` 累计怪物耗能并误加怪物费）、`ModifyEnergyCostInCombat`（`BorrowedTimePower` 误加费，`FreeAttack`/`FreeSkill`/`VoidForm`/`BrilliantScarf`/`Ensemble` 永久 0 费锁死）、`CardCostHelper`（绕过 `Hook.cs` 导致费用错染）、外部 `PlayerCmd.GainEnergy` 误灌怪物费、`CombatHistory` 污染与 5 处减益 `applier` 泄漏。**非瓦库全仓核查无活跃误加费 bug** | 新增 **30 个跨版本完全一致（零 `#if`）Harmony 补丁**：隔离 `Hook.AfterEnergySpent`、`ModifyEnergyCostInCombat`、`CardCostHelper.TryModify{Energy,Star}CostWithHooks`、`ShouldPlay`、`ModifyEnergyGain`、`ModifyCardPlayResultLocation`、`AfterShuffle`、`AfterHandEmptied`、`AfterCardDiscarded`、`GremlinHorn.AfterDeath`、8 项 `CombatHistory` 及 10 项 P2 防御性 `Hook.*`；将二阶段外部 `PlayerCmd.GainEnergy`（联机队友回费、药水、等离子球等）安全重定向至 `_stashedPlayerEnergy`（保留冰淇淋等效果），为 **6 张合法回费指令牌**（`ThrottleFlow`/`SlackGrip`/`ExposeFlaw`/`FeedVakuu`/`OverdrawSurge`/`LendEnergy`）保留每玩家引用计数作用域；将 **5 处减益 `applier`** 由 `Owner.Creature` 改为 `hand.Creature`（修复 `UnsettlingLamp` 永久卡死与 `ViciousPower` 误抽牌） | `Hooks/VakuuRemnantPatches.cs`, `Powers/ThingsVakuuProxyPower.cs`, `Cards/ThingsVakuuCommandCards.cs` |
| **3. 铁帆海盗船遭遇战图层修复** | ① `NCorsairZiplineCable` 在 `EnemyContainer (-10)` 内使用正相对 `ZIndex`（`0..5` -> 全局 `-10..-5`），而实机原版 `AllyContainer` 为 `ZIndex = 0 (-10)`（旧探针误硬编码为 `5`），导致多人靠右站位玩家（`x >= 740`）头部被窗台遮挡片横切、落地机器人越过玩家与 `CombatVfxContainer (-9)` / `Foreground (-7)`；② 窗台遮挡片盖住 `TrainTyndallRaysBack` 形成垂直暗矩形接缝。全仓排查确认无其他同类遭遇战 | `NJourneyTrainBackground` 新增 `SetCorsairWindowDepthActive(bool)`（离场复原）；将海盗船战改用严格负 Z 分层：`Layer_00 (-18)` → 船体 `(-17)` → 窗台遮挡片 `(-16)` → 背景丁达尔光束/灯晕/尘埃 `(-15，消除垂直接缝)` → 锚点 `(-14)` → 缆绳 `(-13)` → 滑行机器人 `(-12)` → 角色脚影 `(-11)` → **原版 `AllyContainer` 玩家 & 落地机器人 & 船体 `StateDisplay`/意图 `(-10)`** → `CombatVfxContainer (-9)` → `Foreground (-7)` → 战斗 VFX `(-2)` → `NCombatUi/HoverTips (0)`；`ElevateShipUi` 优先抬升 `StateDisplay` | `Visuals/NCorsairZiplineCable.cs`, `Visuals/NJourneyTrainBackground.cs`, `tools/CaveGodProbe/CorsairGalleonActionRegression.cs` |
| **4. 3 项 F2 实证缺陷修复** | ① `ReturnToMainMenu` -> `RunManager.CleanUp` 触发 `NBilgeSweepScreen.OnConfigChanged` 写入已释放 `CompressedTexture2D`（`ObjectDisposedException`）；② `ThingsCrumblingPillar.CollapseCrushMove` 对缺节点 0 血摇晃拱柱调用 `CreatureCmd.TriggerAnim` 报错；③ 想象之兽 `v3.0.3` 进场同步预热约 2s、死亡回放 `20.36s / 21.08s` 卡顿（同步解码 + 跳拍仍加载背景 + Godot `delta` 截断拉长真实时长） | ① 全 5 个小游戏界面 `_ExitTree` 无条件退订、`OnConfigChanged` 有效性守卫与隐藏期 `_configDirtyWhileHidden` 延迟刷新、退出/隐藏不回写缓存贴图、`ThingsMinigameUiTheme` 增加 `IsValidTexture` / `FirstValidTexture` / `TryEnsureValidTexture`；② 拱柱倒塌仅在有效活跃节点时调用 `CreatureCmd.TriggerAnim`，否则回退 `RemovingCreatureNodes` 直接触发或静默跳过；③ 想象之兽进场与死亡改为受控 `ResourceLoader.LoadThreadedRequest` 异步预热/前瞻（严格判定 `ThreadLoadStatus.Loaded` 零 `Invalid Task ID`）、`IsFullWorld` 全景去重、跳拍裁剪废弃中间拍背景波、`NImaginationDeathController._Process` 增加暂停感知 `Stopwatch` 真实时钟锚定（保留确定性探针模式不变） | `Events/Minigames/{ThingsMinigameUiTheme,NBilgeSweepScreen,NBronzeCauldronScreen,NClamClawScreen,NForestPlinkoScreen,NRuneLoomScreen}.cs`, `Monsters/ThingsCrumblingPillar.cs`, `Monsters/ThingsImaginationBeast.cs`, `Visuals/NImaginationDeathController.cs`, `Visuals/NJourneyCorridorBackground.cs` |
| **5. 随机数固定反馈核查** | 经 2 路只读审计确认本模组无任何重置/锁定/劫持 PRNG 代码。为 **原版 STS2 `Xoshiro256**` 确定性种子机制**（`RunRngSet` 12 条全队共享战斗流 + `PlayerRngSet` 4 条个人非战斗流）叠加 **`v0.114.0` `ListExtensions.UnstableShuffle` 改动**（由 `list.Count - 1` 次抽样改为仅 1 次 `rng.NextUnsignedLong()` 派生子 `Rng`） | 无需修改代码，已提供玩家答复文案 | — |

---

## 二、F2 报告分流结果（7 条）

| Report ID | 版本 | 玩家描述 | 状态 | 归因与备注 |
| --- | --- | --- | --- | --- |
| `52c492ce-045d-4f1a-bad9-1c3a9c9b327e` | `3.0.4.0` | 点击开始游戏后按键消失不会进入游戏 | `external_mod` | `BetterExperience.MultiEnchantmentPatches..cctor` `TypeInitializationException` |
| `7feb82c0-ee16-4345-b90c-3c7b5823fe90` | `3.0.3.0` | 任务牌有bug | `external_mod` | `cutenecrobinder_nsfwv0_7.PortraitPatch.RestoreDefaultState` `ObjectDisposedException` |
| `811ddd1b-1b31-4a13-9cb4-70fad1a382df` | `3.0.0.0` | 悬赏令多人一次只能结算一个人的效果 | `fixed_in_version` (`3.0.0`) | `2026-12-05` 预发布旧包；`01c0b601` 已改共享精英标记与逐人结算 |
| `87788902-ea4a-4551-a36d-c39fc97118e6` | `3.0.3.0` | 好像是工具箱问题，会卡住 | `triaged` | 主因 `CombatSolver v1.0.9` 抛 `IncompatibleGameplayModException` 中断回合循环；同局暴露的小游戏释放纹理与拱柱缺节点 2 项日志错误已本地修复验证（待发 `v3.0.5`） |
| `01a88317-9812-487f-93fa-0c30afb2d665` | `3.0.3.0` | 我手牌呢 | `triaged` | 与 `87788902` 同局（3 分钟前），同上 |
| `828a43a7-5ac0-49fc-9d2a-fd06f3fbc617` | `3.0.3.0` | 想象之兽死亡时的动画很炫酷，但是会导致游戏卡死 | `triaged` | `20.36s` 死亡卡顿已本地修复验证（待发 `v3.0.5`） |
| `41f5f570-5bc0-469a-bc28-74c3e36584fb` | `3.0.3.0` | 想象之兽出来的时候会卡一下，然后死的时候游戏卡死一段时间 | `triaged` | ~2s 进场与 `21.08s` 死亡卡顿已本地修复验证（待发 `v3.0.5`） |

---

## 三、构建产物与验证矩阵（13/13 探针全绿）

### 本地构建产物（未覆盖 `dist/` 与 Steam `mods/`）

| 文件 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `build/v114.0/STS2_Things.dll` | `7,417,856` | `5379B3C6BA6E7A4440439451B2E28FE3EB53A1C5CE4C40CAFA6ADD2EADEB2C7D` |
| `build/v111.1/STS2_Things.dll` | `7,369,728` | `5094E06DC275504DEC35C493ABD029DE9DC3C4BA56CD6D6C517973ECF2CC7AA9` |
| `build/unified/STS2_Things.dll` | `14,804,992` | `FA34FC6DD57CA0AC911CEBEE008EB78B215336EC869098D2D123024FA88B6A7A` |
| `build/unified/STS2_Things.pck` | `669,286,512` | `BE5F690BEB4019F93939409B68A6595D893915BD03194E99543AE8580F9524F9` |

### 静态审计与原生探针

| 检查项 | 版本 | 结果 | 关键指标 |
| --- | --- | --- | --- |
| `verify_project.py` | 全仓 | **PASS** | 零 `CanvasLayer`、零违规 `ZAsRelative=false`、零裸 `catch {}` |
| `verify_fmod.py` | 全仓 | **PASS** | `build-all.ps1` 门禁通过 |
| `sts2_localization_audit` (`settings_ui.json`) | `eng` vs `zhs` | **PASS** | `317` 键，`0` 缺失，`0` 多余，`0` 占位符问题 |
| `SavedProperty` + `HarmonyTargetProbe` | `v114.0` & `v111.1` | **PASS** | `47 types`；全部新增 40+ 横路/瓦库补丁双版解析通过 |
| `UnifiedPackageProbe` | `v114.0` & `v111.1` | **PASS** | `v114.0: 521` 模型 / `v111.1: 511` 模型 |
| `test-crossroads.ps1`（含新增 2P/3P FIFO `a–k`） | `v114.0` & `v111.1` | **PASS** | `CROSSROADS_RULES_PASS`（360 图、2P/32P 位图 `<1024B`、商店/假商人 2PC、在途 `GoldLost` FIFO、同意后取消持锁、超时/看门狗、`OnLocationChanged` 缓冲、断线豁免、伪造剥离、`CanEnqueueNow`、战后缓冲金币等待） |
| `test-crossroads.ps1 -Ui` | `v114.0` | **PASS** | `CROSSROADS_UI_PASS`（零 `CanvasLayer` / `ZIndex 0` / 1920×1080 & 1280×720 无重叠 / 遮挡测试） |
| `test-vakuu-remnant.ps1`（含新增 7 项隔离回归） | `v114.0` & `v111.1` | **PASS** | `v114.0: 1,045` 断言 / `v111.1: 1,044` 断言 |
| `test-corsair-galleon.ps1` + `-RenderPreview` | `v114.0` | **PASS** | Suite 0–3 严格 `-18..-10..-9..-7..0`（原版 `AllyContainer ZIndex=0`）+ 5 张 1080p 渲染 |
| `test-corridor-mason.ps1` | `v114.0` | **PASS** | 含 0 血缺节点 `CollapseCrushMove` 零报错 & 22 伤 |
| `test-imagination-beast.ps1` | `v114.0` | **PASS** | `ThingsImaginationBeast action regression: PASS` |
| `test-act1-minigame-events.ps1` | `v114.0` | **PASS** | `1,561` 断言（含 `NBilgeSweepScreen` 隐藏延迟刷新、已释放 `ImageTexture` 替换与 `_ExitTree` 退订） |
| `test-merchant-bargain-session.ps1` | `v114.0` | **PASS** | 与 `Priority.First` 锁店补丁无冲突 |
| `test-unified-startup.ps1` | `v114.0` & `v111.1` | **PASS** | `v114.0: 2,388` 模型 Hash `3235850801` / `v111.1: 2,171` 模型 Hash `259608082` |

### 视觉预览

- 多人商店横路投票 HUD（1920×1080）：[`crossroad_mp_proposal_hud_preview.png`](../previews/crossroad_mp_proposal_hud_preview.png)
- 铁帆海盗船负 Z 分层修复后（原版 `AllyContainer ZIndex = 0`、无垂直暗缝）：[`corsair-galleon-layer-fix-20261207.png`](../previews/corsair-galleon-layer-fix-20261207.png)
