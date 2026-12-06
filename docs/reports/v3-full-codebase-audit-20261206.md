# `STS2_Things` v3.0.0 全量只读代码与资产审查报告

- **审查日期**：`2026-12-06`（基线版本 `v3.0.0`，双版本目标 `v0.114.0` + `v0.111.1`）
- **审查方式**：严格**只读**（零生产代码改动），先执行 3 套全仓静态扫描脚本，再分 **7 个独立领域子代理**逐文件精读，对照反编译原版源码（`STS2-V114.0` / `STS2-V111.1`）并由主代理对全部 **P0 / P1** 及关键 P2 进行**源码逐行二次交叉核验**。
- **纳入同期专项排查**：合并纳入同日专项核验确认的活体巨岩 `EnrageMove` 漏清 `IsWeakPhase`（`P1-4`）及 `sts2(5).log` 排查发现的想象之兽死亡演出移动端峰值风险（`P1-26`）。

---

## 1. 严重度总览与覆盖范围

| 严重度 | 数量 | 定义 |
| --- | ---: | --- |
| **P0（致命 / 永久卡死）** | **5** | 事件无选项软锁或多人永久死锁 |
| **P1（高危 / 崩溃・不同步・核心机制失效・移动端黑块）** | **32** | 异常崩溃、联机状态/RNG/金币不同步、主机制损坏、Android/GLES NaN 或纹理失效、发布包过期 |
| **P2（中危 / 边界状态错乱・体验受损）** | **46** | 嵌套/克隆/边界状态遗漏、手柄不可用、反向 `smoothstep` UB、资源清理不完整 |
| **P3（低危 / 细节・防御性・性能微调）** | **51** | 极端边界守卫、轻微文案/本地化偏差、每帧微分配 |
| **合计** | **134** | 全量 0 项未核实猜测；另排除 1 项并行会话已修误报 |

### 7 大审计域覆盖统计

| # | 审计域 | 覆盖规模 | P0 | P1 | P2 | P3 |
| :-: | --- | --- | ---: | ---: | ---: | ---: |
| 1 | `Monsters/` `Encounters/` `Acts/` `Intents/` | 173 `.cs` + 46 遭遇 `.tscn` | 0 | 4 | 8 | 6 |
| 2 | `Powers/` `Modifiers/` `Core/Models/` | 132 `.cs` + `powers.json`（414×2） | 0 | 2 | 7 | 8 |
| 3 | `Cards/` `Relics/` `Potions/` `Afflictions/` `Enchantments/` `RestSite/` | 129 `.cs` + 6 组本地化表 | 0 | 3 | 5 | 2 |
| 4 | `Events/` `Events/Minigames/` | 96 `.cs`（31,492 行）+ `events.json`（1,998×2） | 5 | 6 | 8 | 10 |
| 5 | `Hooks/` `Map/` `Features/` `Platform/` `Compatibility/` `bootstrap/` `bridges/` | 91 `.cs`（28,292+ 行） | 0 | 4 | 6 | 9 |
| 6 | `Visuals/` `UI/Config/` `Config/` `Audio/` `Diagnostics/` `Core/Localization/` | 147 `.cs` | 0 | 7 | 11 | 10 |
| 7 | `shaders/` `scenes/` `materials/` `.import` `localization/` `export_presets.cfg` PCK | 83 着色器 + 420 `.tscn` + 14 `.tres` + 1,435 `.import` + 32 JSON + PCK（4,298 项） | 0 | 6 | 1 | 6 |
| — | **合计** | **768 `.cs`（含 bootstrap/bridge）+ 全部资产与本地化** | **5** | **32** | **46** | **51** |

> **并行改动说明**：审查期间检测到工作区存在并发会话（更新 `Audio/SunAndMoonBossMusicController.cs` `08:45:44`、重建 `build/{v114.0,v111.1}/STS2_Things.pck` `08:47:50`、重生成 `music/sun_and_moon/*.wav` `08:50:03`）。主代理二次核验已按 `08:54` 磁盘实时状态校正。

---

## 2. 推荐分批修复顺序

1. **Batch A — P0 软锁/死锁清零（5 项）**：2 个事件补离开兜底选项 + 3 个多人同步事件接入掉线/退局取消与 `try/finally`（含 `P1-11` 防丢牌与 `P1-13` `ThingsEventMinigameSync` 预掉线名单）。
2. **Batch B — 核心战斗与卡牌/遗物/药水 P1（9 项）**：`ThingsSunstrokeCard` / `ThingsTidalDrenchCard` 消耗弹回、`ThingsLingeringStopper` 补 `InvokeExecutionFinished`、`ThingsBrakeFiend` & `ThingsCorsairGalleon` 状态机 + `DeepCloneFields`、`ThingsCaveGodBody.EnrageMove` 漏清 `IsWeakPhase`、`ThingsCaveGodPendingTrialPower` 重连回退、`ThingsFlowingScribblesPower` + `ThingsNegentropy`（+ `P2` `ThingsPrismPhial`）解构碎片保护。
3. **Batch C — 联机一致性、事件与 Hook P1（8 项，另 `P1-11`/`P1-13` 已并入 Batch A）**：`ThingsRoadNotTaken` `DeepCloneFields`、`ThingsSpikedDoor` 共享事件死亡队友/双替罪羊、`ThingsEventHelpers` 附魔/变化选牌取消刷新、`ThingsFadedMilestone` 空药水兜底、`ThingsUnlockCrossroadAction` 商店并发锁、`MerchantBargain` 降价夹紧、`FoolArrowTargetabilityPatch` 空 `CombatState`/空 `ImpaledPower`、`Ascii/ScribbledCardPatches` 去除 `ModifyDamageInternal` 重入与 `int.MaxValue` 夹紧。
4. **Batch D — Android / GLES 着色器、纹理与视觉/音频生命周期 P1（13 项）**：`abyssal_ink_blackout` / `abyssal_ink_screen_drench` 7 处负数底 `pow(x, 2.0)` 改 `d * d`、两座第三幕休整室 3 处 mipmap 错配、7 张 `*_corridor.png` 桌面 shader `filter_linear`、120 张 BPTC-only 纹理策略（改 `compress/mode=0` 或启 `etc2_astc`）、`NImaginationDeathController` 移动端低性能死亡演出轻量化、3 处静态 shader/tex `IsInstanceValid`、`HangingAttackChoreography` / `NAbyssalInkmawBossBackground` / `DepthsActMusicController` & `CustomMusicHooks` `_ExitTree` 实例校验；最后统一 Godot `--import` 重导 PCK 纳入最新 `music/sun_and_moon/*.wav`（`P1-32`）。
5. **Batch E — P2 / P3 体验与健壮性收尾**：按优先级消化 46 项 P2（优先 19 份无 `_lowperf` 替换的反向 `smoothstep`、遗物克隆苦痛孤儿、小游戏手柄支持、`ThingsStampBookQuest` 铁路 Boss 盖章）与 51 项 P3。

---

## 3. P0 — 致命（软锁 / 永久死锁，共 5 项）

| ID | 位置 | 根因 | 触发场景 | 建议修复 |
| --- | --- | --- | --- | --- |
| **P0-1** | [ThingsBackwardClock.cs:47-51](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsBackwardClock.cs#L47-L51), [L74-L90](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsBackwardClock.cs#L74-L90) | `IsAllowed` 用 `runState.Players.Any(...)` 判断是否有已升级/可升级牌，但 `GenerateInitialOptions()` 在 `upgradedCount == 0 && upgradableCount == 0` 时仅返回两个 `null` 回调锁定按钮，**无离开兜底**（对比 `ThingsNarrowGate.cs:105-108`）。 | 联机队友 A 满足条件进入，队友 B 牌组全是诅咒/任务/不可升级牌或为空（或强制刷出该事件），B 卡死在事件房无法推进。 | 双计数均为 0 时提供可点击的离开/兜底选项（必要时同步收紧 `IsAllowed`）。 |
| **P0-2** | [ThingsOpenSeaWindow.cs:43-47](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsOpenSeaWindow.cs#L43-L47), [L68-L91](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsOpenSeaWindow.cs#L68-L91) | 同上：`IsAllowed` 用 `Any(...)`，`nonBasicTransformableCount == 0 && !hasRemovable` 时仅返回两个 `null` 回调锁定按钮且无离开兜底。 | 联机中某名队友无非基础可变化牌且无可移除牌，永久软锁。 | 两个选项均不可用时追加可点击离开兜底选项。 |
| **P0-3** | [ThingsSilentBanquet.cs:125-140](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSilentBanquet.cs#L125-L140), [L262-L291](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSilentBanquet.cs#L262-L291) | `BanquetRound._allSubmitted`（`TaskCompletionSource`）仅在 `_participants.All(_choices.ContainsKey)` 时完成，未订阅队友掉线（`RunLobby.RemotePlayerDisconnected` / `ThingsEventMinigameSync`）或退局清理（`RunManager.CleanUp`）。 | 2+ 存活玩家联机时，玩家 A 提交后玩家 B 掉线或离局，A 永久卡在 `WAIT_LOCKED`。 | 接入掉线与退局清理回调，移除掉线 `netId` 或代填确定性默认选择并释放 `_allSubmitted`。 |
| **P0-4** | [ThingsVolunteersBurden.cs:233-244](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsVolunteersBurden.cs#L233-L244), [L462-L494](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsVolunteersBurden.cs#L462-L494) | `BurdenRound._allSubmitted` 同类无掉线/无清理取消屏障。 | 任一存活队友在盲选前掉线，其余队友永久卡在 `WAIT_LOCKED`。 | 接入掉线与 Run 清理通知，剔除/默认化掉线参与者并释放屏障。 |
| **P0-5** | [ThingsSunkenPostbox.cs:228-246](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSunkenPostbox.cs#L228-L246), [L333-L374](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSunkenPostbox.cs#L333-L374) | `ExchangeRound._allSubmitted` 无掉线/清理取消；且 `CardSelectCmd.FromDeckForRemoval`（等待原版 `PlayerChoiceSynchronizer.WaitForRemoteChoice`）无掉线竞争取消，外层无 `try/finally` 提交 `null`。 | 联机选 `EXCHANGE_BOTTLES` 换牌时任一合格队友掉线，全队永久挂起。 | 对远端选牌与 `_allSubmitted` 挂接掉线/清理取消，并在 `finally` 提交 `null`（配合 `P1-11` 避免白丢牌）。 |

---

## 4. P1 — 高危（共 32 项，全部已逐行二次复核）

### 4.1 怪物与遭遇（4 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-1** | [ThingsCorsairGalleon.cs:134-135](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsCorsairGalleon.cs#L134-L135), [L218-L237](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsCorsairGalleon.cs#L218-L237) | `readonly bool[] _laneSevered` 与 `readonly List<CorsairBotVariant> _variantBag` 未在 `DeepCloneFields()` 重分配，`AfterCloned()` 原地清空共享堆对象。战斗中**任一玩家打开图鉴**（`NBestiaryLayoutDefault.cs:89` 调 `ToMutable()`）即清空该端实时状态，下次刷怪触发 `RunRng.MonsterAi.NextInt` ×4 导致**联机 RNG 不同步**。 | 去掉 `readonly`，覆写 `DeepCloneFields()` 拷贝数组/列表，并在 `AfterCloned()` 分配新实例。 |
| **P1-2** | [ThingsBrakeFiend.cs:300-340](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsBrakeFiend.cs#L300-L340), [L399-L426](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsBrakeFiend.cs#L399-L426), [L459-L509](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsBrakeFiend.cs#L459-L509) | 敌方回合 `ThrottleSurgeMove`/`PressureStrokeMove` 升档 4→5 时在 `IsPerformingMove == true` 期间调用 `SetMoveImmediate(_emergencyBrakeState, forceTransition: true)`，但 `emergencyBrake` 未设 `MustPerformOnceBeforeTransitioning = true`，回合末 `RollMove()` 直接按 `FollowUpState = repressurize` **跳过 `EMERGENCY_BRAKE_MOVE`**（1P 首回合出 6 张牌即稳定复现）。且 `L336-339` 未守卫 `Creature.IsStunned`，升至 5 档会取消原生击晕。 | 设 `emergencyBrake.MustPerformOnceBeforeTransitioning = true`；在 `OnGearChangedAsync`/`OnGearReachedRedlineFromEnemyAsync` 守卫 `!IsPerformingMove`，若处于 `IsStunned` 则仅更新 `NextMove.FollowUpState`。 |
| **P1-3** | [ThingsCorsairGalleon.cs:521-563](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsCorsairGalleon.cs#L521-L563), [L588-L618](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsCorsairGalleon.cs#L588-L618) | 敌方回合最后一根 `ThingsCorsairZipline` 死亡（火药桶反噬/毒/灾厄）时设 `_isReelingStunned = true` 并 `SetMoveImmediate(_adriftReelState, true)`，但 `_adriftReelState` 缺 `MustPerformOnceBeforeTransitioning = true`，`RollMove()` 直接跳过击晕进入 `FURY_BROADSIDE`，且 `_isReelingStunned` 永久卡在 `true`。 | 为 `_adriftReelState` 设置 `MustPerformOnceBeforeTransitioning = true`。 |
| **P1-4** | [ThingsCaveGodBody.cs:680-701](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsCaveGodBody.cs#L680-L701) | `EnrageMove()` 复原双臂时**漏设 `IsWeakPhase = false;`**（对比 `AwakenAsync()` L653）。若 `ReleaseCaptives` 击杀 `CaptiveClaw` 触发死亡 AOE 打断手臂且当时 `IsPerformingMove == true`，倒地态 `IsWeakPhase` 与 `磐岩护体`（-75% 全伤害减伤，含攻击与技能）会永久残留。 | 在 `EnrageMove()` 复原双臂后补写 `IsWeakPhase = false;`（与 `AwakenAsync` 对齐）。 |

### 4.2 能力与核心模型（2 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-5** | [ThingsFlowingScribblesPower.cs:1427-1457](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsFlowingScribblesPower.cs#L1427-L1457)（配 `Afflictions/ThingsDeconstructed.cs:91-106`） | 克隆 `ThingsDeconstructed` 碎片会保留 `_pairId`/`_fragmentKind`。`HandleDeconstructedFragmentPlayedAsync`（L1432/1436）用 `FragmentKind` 回退匹配，`RescueExhaustedDeconstructedPairAsync`（L1452）对克隆体 `ReferenceEquals` 为 `false` 从而误删真 `PortraitHalf`、提前免费拼回原牌并把真 `DescriptionHalf` 遗留为死卡。 | 两处均严格校验 `ReferenceEquals(card, pair.PortraitHalf)` / `ReferenceEquals(card, pair.DescriptionHalf)`，移除 `FragmentKind` 回退。 |
| **P1-6** | [ThingsCaveGodPendingTrialPower.cs:23-35](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsCaveGodPendingTrialPower.cs#L23-L35) | `AfterPlayerTurnStartLate` 仅通过 `Applier?.Monster as ThingsCaveGodHand` 查找抓人手并立即移除自身；联机快照重连后 `Applier == null`，导致重连端跳过必选试炼（断刃/碎盾），与房主产生**联机选择不同步**。 | 当 `Applier?.Monster` 非 `ThingsCaveGodHand` 时，确定性扫描 `owner.CombatState?.Enemies` 中正在抓取 `owner` 的手部，并补 `!CombatManager.Instance.IsOverOrEnding`。 |

### 4.3 卡牌、遗物与药水（3 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-7** | [ThingsLingeringStopper.cs:157-167](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Relics/ThingsLingeringStopper.cs#L157-L167) | 反射调用 `PotionModel.OnUse` 绕过原版 `OnUseWrapper`，未调 `transient.InvokeExecutionFinished()`（也未 `PushModel`/`PopModel` 与 `BeginCardOrPotionEffect`/`EndCardOrPotionEffect`）。蒸馏选牌后牌仍留在手牌中的药水（如 `TouchOfInsanity`、`ThingsPrismPhial`）时，选中牌的 `NCard` **永久卡在屏幕中央 `_selectedHandCardContainer` 无法打出**且泄漏事件订阅；自伤致死药水在联机中还会提前移牌。 | 用 `choiceContext.PushModel/PopModel`、`Begin/EndCardOrPotionEffect`（经 `Sts2VersionSeam`）包裹执行，并在 `finally` 中调用 `transient.InvokeExecutionFinished()`。 |
| **P1-8** | [ThingsSunstrokeCard.cs:38](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsSunstrokeCard.cs#L38), [L77-L90](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsSunstrokeCard.cs#L77-L90) & [ThingsTidalDrenchCard.cs:38](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsTidalDrenchCard.cs#L38), [L78-L90](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsTidalDrenchCard.cs#L78-L90) | 两张状态牌仅有 `CardKeyword.Exhaust`（**无 `Ethereal`**），在 `OnTurnEndInHand` 内手动调 `await CardCmd.Exhaust(...)`。返回后原版 `CombatManager.ResolveTurnEndCardEffects`（[CombatManager.cs:1773-1774](file:///d:/Things/Things-Workspace/STS2-V114.0/src/MegaCrit.Sts2.Core.Combat/CombatManager.cs#L1773-L1774)）检查 `!Keywords.Contains(Ethereal)`，立即把已消耗的牌**从消耗堆拖回弃牌堆**（消耗钩子如无惧疼痛/黑暗之拥却已触发），与双语牌面描述直接矛盾。 | 给两张牌加 `CardKeyword.Ethereal` 并删去手动 `CardCmd.Exhaust`（或给 `ResolveTurnEndCardEffects` 加补丁跳过已在 `Exhaust` 堆的牌）。 |
| **P1-9** | [ThingsNegentropy.cs:52-56](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Potions/ThingsNegentropy.cs#L52-L56) | 仅过滤 `card is { IsTransformable: true }`（战斗中恒为 `true`），会变化 `ThingsDeconstructed` 碎片。原版 `CardCmd.Transform` 不对原牌触发 `AfterCardChangedPiles`，导致原牌滞留战斗外、另一半成为 1 费保留空白死牌（对比 `ThingsClarifyingTonic.cs:89-92`）。 | 过滤条件追加 `&& card.Affliction is not ThingsDeconstructed`。 |

### 4.4 事件与小游戏（6 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-10** | [ThingsRoadNotTaken.cs:37](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsRoadNotTaken.cs#L37), [L56-L65](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsRoadNotTaken.cs#L56-L65) | `readonly List<CardModel> _recoveryPreviews` 缺 `DeepCloneFields()`，多人逐个 `ToMutable()` 时 `AfterCloned()` 清空共享列表，前序玩家看到最后一名队友的跳过牌（且原型实例跨局持有可变 `CardModel`）。 | 去掉 `readonly`，在 `DeepCloneFields()` / `AfterCloned()` 重新 `new` 列表。 |
| **P1-11** | [ThingsSunkenPostbox.cs:254-258](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSunkenPostbox.cs#L254-L258), [L360-L373](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSunkenPostbox.cs#L360-L373) | `await CardPileCmd.RemoveFromDeck(donated)` 在检查 `round.ResolveIncomingFor(...) != null` 之前执行；若有效提交 `< 2`（如另一队友提交 `null`），玩家白白永久丢失捐出卡牌。 | 先取 `incoming`，仅当 `incoming != null` 时移除 `donated`。 |
| **P1-12** | [ThingsEventHelpers.cs:215-226](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsEventHelpers.cs#L215-L226)（影响 `ThingsStackedDeck:219-224`、`ThingsHalfStarryNight:203-208`） | `DeckCardSelectCancelRefreshPatch` 仅补丁 `NDeckCardSelectScreen.CancelSelection`，漏掉 `NDeckEnchantSelectScreen`（取消预览后确认按钮仍高亮，点击打开空预览再点取消于 `_selectedCards.Last()` 抛 **`InvalidOperationException`**）与 `NDeckTransformSelectScreen`（取消预览后确认按钮假高亮）。 | 为两个选牌界面的 `CancelSelection` 补齐 `RefreshConfirmButtonVisibility()` Postfix（并对 `NDeckEnchantSelectScreen.PreviewSelection` 加 `MinSelect` 前置守卫）。 |
| **P1-13** | [ThingsEventMinigameSync.cs:681-696](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/Minigames/ThingsEventMinigameSync.cs#L681-L696), [L932-L944](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/Minigames/ThingsEventMinigameSync.cs#L932-L944) | `EnsureRunLobbySubscribed()` 仅从 `DisconnectedPeers` 移除已连接玩家，未将在订阅前**已经离线**的 `PlayerCollection.Players` 成员加入 `DisconnectedPeers`，导致小游戏（扫雷/抓蛤/弹珠/符文织机）`RegisterRemoteWaiter` 永久挂起。 | 订阅时将不在 `lobby.Players` 中的非本地玩家 ID 立即加入 `DisconnectedPeers`。 |
| **P1-14** | [ThingsSpikedDoor.cs:85-120](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSpikedDoor.cs#L85-L120), [L141-L156](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsSpikedDoor.cs#L141-L156) | ① 14 个 `IsShared => true` 事件中唯一在 `BeginSettlement()` 拦截 `EventOwner.Creature.IsDead` 且不调 `SetEventFinished` 的事件，导致已死队友永远 `IsFinished == false`；② `DrawLotsAsync` 逐人重算 `!IsDead` 替罪羊列表，若首个替罪羊 `<= 22` HP 致死，后续玩家会重抽**第二个替罪羊**。 | 移除 `BeginSettlement()` 的 `IsDead` 拦截并在各选项内干净结束已死队友；按 `(runState, floor)` 缓存唯一替罪羊 `NetId`。 |
| **P1-15** | [ThingsFadedMilestone.cs:138-143](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/ThingsFadedMilestone.cs#L138-L143) | 原版 `PotionFactory.CreateRandomPotionOutOfCombat` 在掷出稀有度的已解锁药水全部在 `procured` 黑名单中时返回 `null`，`next.ToMutable()` 抛 **`NullReferenceException`**（此时原有药水已在 L115-118 全部弃除）。 | 判空 `next`，为 `null` 时去掉黑名单重试或回退到 `PotionFactory.GetPotionOptions(player)`。 |

### 4.5 Hooks、地图与联机系统（4 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-16** | [ThingsUnlockCrossroadAction.cs:159-185](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/ThingsUnlockCrossroadAction.cs#L159-L185) | `Crossroads.Purchase` 通过 `ActionQueueSynchronizer` 扣全员金币；原版商店允许直接打开地图旅行，而 `MerchantSynchronizer.PurchaseLocalEntry` 本地立即扣费并走另一条无全序消息通道。联机中一人买商品同时另一人开岔路，两端执行顺序相反导致**金币/商品/地图连边永久不同步**。 | 联机处于 `MerchantRoom`/`FakeMerchant` 时禁用或延迟解锁岔路（或改为仅扣发起者金币 / 统一全序队列）。 |
| **P1-17** | [MerchantBargainSync.cs:69-71](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Features/MerchantBargain/MerchantBargainSync.cs#L69-L71) + `MerchantBargainManager.cs:88-97, 240-268` + `ThingsMerchantBargainPricePolicy.cs:46-48` | 猜拳砍价赢后因药水栏满等原因重试期间，若商品降价（如半价酿/会员卡使 `entry.Cost < WinningPrice`），本地不夹紧到 `entry.Cost`（单人多扣钱），远端因 `message.Price > entry.Cost` 拒绝覆盖，导致**联机金币不同步**。 | 在 `MerchantBargainManager` 与 `ThingsMerchantBargainPricePolicy` 均夹紧 `Math.Min(negotiatedPrice, cost)`。 |
| **P1-18** | [FoolArrowTargetabilityPatch.cs:718-733](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/FoolArrowTargetabilityPatch.cs#L718-L733) | ① L722 虽回退 `combatState`，但 L730 调 `ArrowCmd.DislodgeArrow(target, ...)` 仍传入可能为 `null` 的 `target.CombatState` → **`NRE`**；② 若目标残留 0 箭 `ImpaledPower`（`Arrows.Count == 0`），`RemoveFirstArrow()` 抛 **`InvalidOperationException`**。 | 遍历 `target.GetPowerInstances<ImpaledPower>()`，在 `power.Arrows.Count > 0` 时调用 4 参 `DislodgeArrow(combatState, power, ...)` 再 `RemoveIfNoArrows()`。 |
| **P1-19** | [AsciiCardPatches.cs:136](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/AsciiCardPatches.cs#L136), [L142-L160](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/AsciiCardPatches.cs#L142-L160) & [ScribbledCardPatches.cs:179](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/ScribbledCardPatches.cs#L179), [L185-L203](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/ScribbledCardPatches.cs#L185-L203) | 在 `Hook.ModifyDamageInternal` Postfix 中通过 `InvokeModifyDamageInternal(..., Cap, out ...)` **重入** Harmony 补丁方法（含 `decimal` + `out` 签名），在 Android ARM64 Mono 解释器存在原生崩溃风险（见 `Sts2VersionSeam.cs:182-186`）；且 `(int)Math.Max(0m, __result)` 缺 `int.MaxValue` 夹紧（极端倍率 `OverflowException`）。 | 直接遍历 `ModifyDamageCap` 监听器计算上限避免重入，并使用 `Math.Clamp(__result, 0m, int.MaxValue)`。 |

### 4.6 视觉与音频生命周期（7 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-20** | [NParallelTurret2D.cs:1042-1056](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NParallelTurret2D.cs#L1042-L1056) | 12 个静态 `Shader`/`Texture2D` 字段仅用 `??=` 缓存，无 `GodotObject.IsInstanceValid` 检查；QuickSL / `PreloadManager` 清理后抛 `ObjectDisposedException`（F2 `40dbe1c5` 同类）。 | 封装 `EnsureValidResource<T>(ref field, path)`，无效时置空重载。 |
| **P1-21** | [NPrismRefractionBeamVfx.cs:199-200](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NPrismRefractionBeamVfx.cs#L199-L200) | 静态 `_beamShader` 与 `_burstShader` 用 `??= GD.Load` 缓存且缺 `IsInstanceValid`。 | 同上，加载前校验 `IsInstanceValid`。 |
| **P1-22** | [NJourneyPropNode.cs:617-622](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyPropNode.cs#L617-L622) | 静态 `_sharedActorShadowShader` 缺 `IsInstanceValid`（同文件 L662/668 兄弟字段已有校验）。 | 加载前校验 `IsInstanceValid`，失效则置空重载。 |
| **P1-23** | [HangingAttackChoreography.cs:669-678](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/HangingAttackChoreography.cs#L669-L678) | `await CreatureCmd.TriggerAnim` 返回后未检查 `GodotObject.IsInstanceValid(visuals)` 即读取 `visuals.SpineBody`。 | `await` 后先校验 `IsInstanceValid(visuals)` 再访问。 |
| **P1-24** | [NAbyssalInkmawBossBackground.cs:488](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAbyssalInkmawBossBackground.cs#L488)（及 L722、L863） | 未检查 `IsInsideTree()` 或 `GetTree() != null` 即调用 `GetTree().CreateTimer(...)`，节点离树时抛 `NRE`。 | 3 处均改为 `if (IsInsideTree() && GetTree() is { } tree)`。 |
| **P1-25** | [DepthsActMusicController.cs:307-325](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/DepthsActMusicController.cs#L307-L325), [L1041-L1049](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/DepthsActMusicController.cs#L1041-L1049) & [CustomMusicHooks.cs:295-303](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/CustomMusicHooks.cs#L295-L303) | `NRunMusicController._ExitTree` 补丁无条件停播当前 BGM（未检查 `ReferenceEquals(__instance, NRunMusicController.Instance)`、代数令牌或 `IsInstanceValid(_instance)`）；QuickSL/场景替换时旧节点晚退出会掐死新局音乐。 | 仅在 `ReferenceEquals(__instance, NRunMusicController.Instance)` 且代数匹配时停播，延迟回调内补 `IsInstanceValid`。 |
| **P1-26** | [NImaginationDeathController.cs:659](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationDeathController.cs#L659), [L1359-L1410](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationDeathController.cs#L1359-L1410), [L1999-L2025](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationDeathController.cs#L1999-L2025) | `PreloadAllSkinTextures()` 未判断 `ThingsPerfProfile.IsLowPerfEnabled`，击杀帧同步 `GD.Load` 全部 8 张 Spine 皮肤贴图；且死亡走马灯在 ~2.5s 内连续触发 7–8 次 `TriggerImaginationStyleWave`，仍会短时拉起全部 8 世界贴图与 7 套剧场舞台（在 Android 1.1 GB native 内存基线上易引发卡顿/OOM/GPU watchdog，见 `sts2(5).log`）。 | 低性能模式下死亡演出按需加载皮肤、跳过非当前形态的剧场舞台挂载或精简闪回节拍（仅在当前态↔星夜间过渡并释放过渡贴图）。 |

### 4.7 着色器、导入配置与 PCK 打包（6 项）

| ID | 位置 | 根因与触发 | 建议修复 |
| --- | --- | --- | --- |
| **P1-27** | [abyssal_ink_blackout.gdshader:91-114](file:///d:/Things/Things-Workspace/STS2_Things/shaders/cards/abyssal_ink_blackout.gdshader#L91-L114) | 3 处 `pow(expr, 2.0)` 传入严格负数底（L91 约 50% 像素、L101 全浸润区、L111 全洗净区），GLSL ES 3.00 / SPIR-V 下产生 `NaN` 卡面坏块，且无 `_lowperf` 替代。 | 全部替换为 `float d = expr; d * d;`（并改 L90 `smoothstep(0.14, 0.04, ...)`）。 |
| **P1-28** | [abyssal_ink_screen_drench.gdshader:56-113](file:///d:/Things/Things-Workspace/STS2_Things/shaders/vfx/abyssal_ink_screen_drench.gdshader#L56-L113) | 4 处 `pow(expr, 2.0)` 传入负数底（L56/80/97/111），墨颚喷墨/持续边框/洗墨时在 Adreno/Mali/Vulkan 上产生全屏 `NaN` 坏块，无 `_lowperf` 替代。 | 全部替换为 `float d = expr; d * d;`。 |
| **P1-29** | `scenes/rest_site/things_journey_corridor_rest_site.tscn` + [cloud_billow_tile.png.import:26](file:///d:/Things/Things-Workspace/STS2_Things/images/rooms/journey_corridor_rest_site/cloud_billow_tile.png.import#L26) & `things_journey_rest_site.tscn`（`journey_rest_site_ocean_mask.png`, `sea_wave_tile.png`） | 3 张 `mipmaps/generate=false` 纹理绑定到 `filter_linear_mipmap`（含 `journey_corridor_rest_sky_lowperf.gdshader:10`）；严格 GLES 3.2 下纹理不完整变纯黑。 | 将 3 份 `.import` 设为 `mipmaps/generate=true` 重导，或将 4 处采样器改为 `filter_linear`。 |
| **P1-30** | [journey_corridor_lighting.gdshader:28-31](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_corridor_lighting.gdshader#L28-L31) & `journey_sky_backdrop.gdshader:42,45` | 除星夜外其余 7 张 `images/rooms/imagination_beast/*_corridor.png` 均为 `mipmaps/generate=false`，运行时绑定到桌面版 `filter_linear_mipmap` 采样器（`_mobile` 版已改 `filter_linear`）。 | 将上述 4 处桌面采样器改为 `filter_linear`（或给 7 张图开启 mipmap）。 |
| **P1-31** | [export_presets.cfg:28-29](file:///d:/Things/Things-Workspace/STS2_Things/export_presets.cfg#L28-L29) + 120 份 `images/**/*.png.import` | `s3tc_bptc=true`、`etc2_astc=false`，120 张旧贴图（`events` 37 + `minigames` 20 + `hollow_grotto*` 20 + `cave_*` 11 + `depths_camp` 6 + `human_face_tower` 4 + `abyssal_inkmaw` 3 + `sunken_bell_vault` 2 + `backgrounds` 7 + `gravetide_slug` 4 + `scale_beetle_remake` 3 + `map_bgs` 3）为 `compress/mode=2` 仅含 BPTC；**无 BC7 支持的 Android/iOS GPU 将无法加载**（若以 Android 原生为主要目标可视作 P0）。 | 统一改为 `compress/mode=0`（与其余 1,222 张一致），或在 `project.godot` + `export_presets.cfg` 启用 `etc2_astc` 并重导。 |
| **P1-32** | `music/sun_and_moon/*.wav`（7 轨，~29.7 MB，`mtime 08:50:03`）vs `build/*/STS2_Things.pck` | 并行会话在 `08:50:03` 更新了 7 轨日月 Boss 音乐，晚于 `build/{v114.0,v111.1}/STS2_Things.pck`（`08:47:50`，`816.6 MB`）与 `build/unified/STS2_Things.pck`（`00:03:40`，`810.6 MB`）。直接发包将导致日月 Boss 缺失/旧版 BGM。 | 最终打包前执行 Godot `--import` 并重新导出 `v114.0` / `v111.1` / `unified` PCK。 |

---

## 5. P2 — 中危汇总（共 46 项）

### Monsters（8 项）
- **P2-1** `Monsters/ThingsDiningCarWaiter.cs:319-323, 353-357, 400-405`：`cartShattered` 缺 `MustPerformOnceBeforeTransitioning = true`（敌方回合餐车死亡跳过 `CART_SHATTERED_MOVE`），且 `OnBillReadyAsync`/`OnDiningCartDestroyedAsync` 不守卫 `Creature.IsStunned`。
- **P2-2** `Monsters/ThingsSootSeagull.cs:516, 544-560, 576-592`：`SnatchSwoopMove` 攻击后循环未检查 `player.Creature.IsDead`，会向被本击击杀的联机队友叼牌/挂待叼标记。
- **P2-3** `Monsters/ThingsAbyssalInkmaw.cs:445-452, 599-610, 623-634, 694-705`：`EnterPhase2LockAsync` 漏判 `_inkSequenceStage == StunNext` 会吞掉 `POST_SPRAY_STUN`；`AbyssalUndertowMove` 第 1 击锁二阶段后仍打第 2 击与叠甲；`TidalCrashMove`/`InkSprayMove` 死于荆棘后仍上减益/重挂 `ThingsInkBlackoutPower`。
- **P2-4** `Monsters/ThingsAbyssal{Ink,Spike,Shell,Gland}Tentacle.cs`（`Ink:204-221`, `Spike:78-89`, `Shell:91-99`, `Gland:94-102`）：4 种触手死于荆棘后仍给玩家上弱/脆或给 Boss 叠甲/加力量。
- **P2-5** `Monsters/ThingsOriginEyeWithTeeth.cs:145-154`：`DistractMove` 死于荆棘后仍塞 `Dazed` 进弃牌堆。
- **P2-6** `Monsters/ThingsTicketInspector.cs:200-203, 280-304` & `ThingsTicketSeller.cs:181-184, 264-283`：T2 非伤害击晕检票员时售票员先收 150G 逃跑，T3 检票员醒来再收 150G（共 300G）；`OnProvokedAsync` 取消原生 Stun。
- **P2-7** `Monsters/ThingsCorsairBotBase.cs:185-207, 221-249`：`await ToSignal(ProcessFrame)` 与 `TriggerAnim` 返回后未重新校验 `IsInstanceValid(botNode)` / `cable` / `IsInsideTree()`。
- **P2-8** `Monsters/ThingsCrumblingPillar.cs:208-222`：0 HP 摇晃倒塌时调 `CreatureCmd.LoseBlock`（原版跳过已死目标）清不掉格挡，且移除 `TemporaryStrengthPower`/`DoomPower` 前未清零。

### Powers（7 项）
- **P2-9** `Powers/ThingsPrismRefractionPower.cs:38, 102-120, 252-259, 375-394`：单槽 `RefractionState` 会被嵌套 `AttackCommand`（如地精角+Hellraiser）清空；`MatchesActiveAttack` 未拒绝悬停预览传入非空 `cardSource`；`_refractionDepth` 非 `AsyncLocal<int>`。
- **P2-10** `Powers/ThingsPrismRefractionPower.cs:292-342`：`ComputeProjectedDamage` 漏掉 `v113.1+` `ModifyDamageMultiplicativeLate` 及 `ThingsScribbled`/`ThingsAsciiEncoded` 伤害缩放。
- **P2-11** `Powers/ThingsVakuuProxyPower.cs:444, 483`：调用 `CloseOpenCombatCardPileScreen()` 缺 `LocalContext.IsMe(player)`，队友切怪物阶段会强关本地玩家的牌堆查看页。
- **P2-12** `Powers/ThingsCelestialCyclePower.cs:64-90, 99-108`：关闭转阶段开关时死亡不会置 `_transitionComplete = true`，却仍返回 `ShouldStopCombatFromEnding => true` 导致战斗永不结束。
- **P2-13** `Powers/ThingsVolatileKegPower.cs:67`（及 `ThingsBeakSnatchPower:38`、`ThingsBoilerPressurePower:58`、`ThingsTimewarpClockPower:75`、`ThingsTableMannersPower:60`、`ThingsTrainSpeedPower:67`）：原型/未挂载实例访问 `CombatState` 抛 `CanonicalModelException` / `NRE`。
- **P2-14** `Powers/ThingsSoulRoesPower.cs:41-87`：`OnCreatureDeathAsync` 缺 `!IsInProgress || IsOverOrEnding || !AnyAlivePlayer` 守卫（对比 `ThingsChromaticFissionPower`）。
- **P2-15** `Powers/ThingsFlowingScribblesPower.cs:1459-1495`：切形态时若联机队友已倒地（`IsDead`），两片碎片被删而 `OriginalCard` 因 `L1486` 早退被丢弃（复活后失牌）；另缺 `AfterRemoved` 清理。

### Cards / Relics / Potions（5 项）
- **P2-16** `Relics/ThingsLunarMark.cs:150, 216-237`、`ThingsSolarMark.cs:175, 305-336`、`ThingsEmberLampOil.cs:189-194, 339-380`：被克隆的 `ThingsFrozen`/`ThingsAflame` 卡牌不在追踪集合中，成为永久冻结/永久燃烧孤儿牌。
- **P2-17** `Relics/ThingsAlmondWater.cs:33-53`：仅判 `RoundNumber == 1`，漏判 `participants.Contains(Owner.Creature)` 与 `TurnNumber == 1`，首回合额外回合（含联机队友额外回合）会双倍触发再生。
- **P2-18** [Cards/ThingsStampBookQuest.cs:115-123](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Cards/ThingsStampBookQuest.cs#L115-L123)：未把 `plan.RailBossCoord` 计入铁路站（对比 `ThingsStarRailTimetable.cs:92-94`），进入铁路 Boss 节点误盖走廊章。
- **P2-19** `Cards/ThingsSurrender.cs:101-107`：`ResolveOriginalStateId` 回退 `stateLog` 末尾项未校验 `moveStateMachine.States.ContainsKey(id)`，异常状态 ID 会使 `RollMove` 抛 `InvalidOperationException`。
- **P2-20** `Potions/ThingsPrismPhial.cs:55-60`：`CardSelectCmd.FromHand` 未过滤 `ThingsDeconstructed` 碎片，允许复制出死碎片（配合 `P1-5` 一并修复）。

### Events & Minigames（8 项）
- **P2-21** `Events/ThingsBitterQuarrel.cs:79, 169-230, 258-275`：`PendingModifiers` 仅存 `ConditionalWeakTable` 未持久化，入战后 SL 丢失残血/力量/易伤修正。
- **P2-22** `Events/ThingsGildedScarabEvent.cs:234-237`：`Resume()` 中先 `Finish(pageKey)` 再 `await RewardsCmd.OfferCustom(...)`，且原版 `ResumeEvents` 为非追踪 `RunSafely`，提前放行退出房间。
- **P2-23** `Events/ThingsTidalSmugglerTunnel.cs:257-296`（及 L231/249）：共享事件 P1 删掉兄弟地图边后，P2+ 重算 `PreviewSurvivorChild` 拿到 `null`，结算页显示“未知”。
- **P2-24** `Events/ThingsScalesOfVanity.cs:138-148` + `events.json`：双语文案写“移除**至多** 2 张”，代码用单参构造强迫选满 2 张。
- **P2-25** `Events/Minigames/NBronzeCauldronScreen.cs:537-542`：非房主客户端切出查看地图/牌组（`!Visible`）时暂停 `OrbitAngle` 推进，导致渲染转盘与房主权威判定永久错相。
- **P2-26** `Events/Minigames/ForestPlinkoMinigame.cs:513-522` & `ClamClawMinigame.cs:1009-1018`：`ForceEnd()` 未像 `ConfirmExit()` 那样先调 `FinishEarly()`，强制退层时吞掉在途弹珠/抓钩奖励。
- **P2-27** `Events/Minigames/ThingsMinigameUiTheme.cs:643, 785-841, 1114-1178` & 全部 5 个 `N*Screen.cs`：按钮 `FocusMode = None` 且仅响应鼠标左键，5 个小游戏均不支持手柄/Steam Deck 操控与退出。
- **P2-28** `Events/Minigames/ThingsEventMinigameSync.cs:853-878`：`HandleCauldronGrabAck`/`HandleCauldronFinal` 未校验 `senderId == hostNetId`。

### Hooks / Map / Features（6 项）
- **P2-29** `Hooks/MerchantRebatePatches.cs:79-90, 148-163`：`[ThreadStatic] _targetingMerchantsRebate` 缺 `[HarmonyFinalizer]`，同步抛错后永久污染所有指向药水目标过滤。
- **P2-30** `Hooks/VakuuRemnantPatches.cs:469-526`：`VoidFormEnterMonsterPhasePatch` 缺 `Finalizer` 且 `Owner == null` 时早退未减引用计数。
- **P2-31** `Hooks/PurityTurnEndPatches.cs:15-63` & `Powers/ThingsPurityPower.cs:20-46`：静态 `_turnEndHookDepth` 未在 `CombatManager.Reset()` 清零，且 `Postfix` 与 `Finalizer` 无所有权标记存在双重递减风险。
- **P2-32** `Hooks/DeterministicPoolOrderPatches.cs:125-132`：`GetFastCount` 返回 `-1` 时 `-1 == -1` 误命中缓存，可变延迟 `IEnumerable<T>` 池会永久返回旧排序。
- **P2-33** `Map/Journey/ThingsJourneyActMap.cs:97, 215`：`_mapLength` 落在 `8..12`（受外部 Mod 改房间数影响）时 `Math.Clamp(7, 2..6)` 抛 `ArgumentException`。
- **P2-34** `STS2_ThingsInit.cs:46-49` & `Compatibility/Mods/ActLikeIt2Compatibility.cs:73-88`：`ModCompatibility.Initialize()` 早于 `ThingsModConfig.Load()`，且未读取 `IsActDepthsEnabled`/`IsActJourneyEnabled` 开关。

### Visuals / UI / Audio / Diagnostics（11 项）
- **P2-35** `Diagnostics/BugReportStore.cs:571-582`：最旧超大待传报告队头阻塞后续所有上报。
- **P2-36** `Diagnostics/BugReportStore.cs:246-287`：`WritePending()` 缺 `finally` 重置 `_writing = false`。
- **P2-37** `Diagnostics/BugReportStore.cs:88-103, 397-407`：`ReadObject` 漏捕 `IOException`/`UnauthorizedAccessException`，跳过 `.backup` 回退。
- **P2-38** [Audio/SunAndMoonBossMusicController.cs:147-157](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/SunAndMoonBossMusicController.cs#L147-L157), [L1030-L1036](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/SunAndMoonBossMusicController.cs#L1030-L1036)：`ReleaseAllStreams()` 清空 `_threadedRequestedPaths` 未消费已 `Loaded` 路径；`_ExitTree()` 在 `ReferenceEquals(_instance, this)` 之外重置静态 `_active` 等状态。
- **P2-39** `UI/Config/NThingsSettingsSubmenu.cs:1436-1438, 3605-3652`：池化 `NCard` 绑定 `Ready += UpdateLiveCardVisuals` 后归还池时未解绑。
- **P2-40** `Visuals/N{Collaged,BlankSpace,Deconstructed}CardOverlay.cs`（`114-121`, `94-102`, `106-123`）：`_ExitTree()` 立即恢复隐藏标签/立绘且无 `_EnterTree()`，拖拽/瞬时换父后遮罩穿帮。
- **P2-41** `Visuals/NMeltingCardOverlay.cs:229-234, 1208, 1378-1382`：排队 `UpdateMode.Once` 时即置 `_viewportRenderedOnce = true`，低性能同帧触发 `PlayMeltAway` 可能烧出空白卡面。
- **P2-42** `Visuals/NJourneyFloorPickupNode.cs:378-390`：`await SelectionFinished()` 后仅判 `chosen == null` 未判 `IsInstanceValid(chosen)`。
- **P2-43** `Config/ThingsModConfig.cs:1203-1227`：`Save()` 使用固定 `.things-new` 临时文件，无锁且缺 `finally` 清理。
- **P2-44** `Audio/ModMusicPolicy.cs:54-56`：延迟 `RefreshCurrentCombat()` 缺 `IsInstanceValid(controller)`。
- **P2-45** `Visuals/NSilkUnbindVfx.cs:14`：`PreloadManager.Cache.GetScene(...).Instantiate<Control>()` 缺判空与 `GD.Load` 回退。

### Shaders（1 项，跨 33 文件）
- **P2-46** 33 份 `.gdshader` 存在 **反向 `smoothstep(edge0 >= edge1)` UB**（176 处常量 + 13 处非常量/uniform 默认值）。全部 15 份 `*_lowperf` 与 2 份 `*_mobile` 为 **0 命中**；**但有 19 份无 `_lowperf`/`_mobile` 替换的着色器（共 63 处）在 Android 低性能模式下仍会直接运行**：
  - 2 处 uniform 默认值必反：`journey_rest_site_soulfire.gdshader:98`（`0.90 > 0.56`）、`journey_rest_site_actor.gdshader:76`（`0.462 > 0.390`）。
  - 17 份常量反转：`journey_rest_site_sea` (12)、`journey_sky_backdrop_base` (9，**全部非 Boss 第三幕走廊**)、`journey_corridor_rest_lightshafts` (8)、`journey_rest_site_atmosphere` (7)、`journey_rest_site_bg_grade` (5)、`ascii_crt_screen_postfx` (4)、`journey_rest_site_heat_haze` (3)、`journey_rest_site_beacon` (2)、`train_parallel_car_lighting` (2)、`things_abyssal_lake_water` (2)、`journey_corridor_lighting_base` (1)、`journey_library_shaft` (1)、`journey_rest_site_firelight` (1，直连 `pow`)、`sun_and_moon_solar_flare` (1)、`sun_and_moon_train_lighting` (1)、`train_parallel_turret_2d` (1)、`abyssal_ink_blackout` (1)。
  - 其余 14 份桌面版（115 常量 + 11 非常量）在桌面/非低性能模式运行。统一改写为 `1.0 - smoothstep(lo, hi, x)`。

---

## 6. P3 — 低危清单（共 51 项）

- **Monsters（6）**：`ThingsBrakeFiend:534-548` 死于荆棘仍弃保留牌；`ThingsVakuuRemnant:837,847,857,868` `!target.IsAlive` 误用 `break` 应改 `continue`；`ThingsSunCelestial:490-495` 3.5s 等待后 `sunNode` 缺 `IsInstanceValid`；`ThingsUnframedPortrait:279-284,350-355` 入画取消 Stun 且敌方回合破框易伤漏设 `SkipNextDurationTick`；`ThingsCaveGodBody:795-799` 漏 `!IsPerformingMove` / `ThingsCaveGodHand:769` 漏等待后 `!CanAct || body.IsWeakPhase`；`ThingsHumanFaceColumn:37-41` `AfterCloned()` 漏重置 `_group/Level/_opening/IsReplacement`。
- **Powers（8）**：`ThingsMerchantRebatePricePolicy:92-117` 未享折扣的砍价覆写购买仍消耗半价酿 buff；`ThingsFrostBindPower` × `ThingsLunarFrostPower` 共存时新冻牌立减 1 层且移除时误解冻对方；`ThingsPurityPower:77-85` 1 层能力无加速仍闪烁；`ThingsInkVolley/MarginWard/SharedKettle/TrainSpeed` 4 处直读 `cardPlay.Card.Owner` 且漏 `IsOverOrEnding`/`participants`；`ThingsArsonistEmber/FrostBind/Gloom` 判战终漏 `ShouldStopCombatFromEnding()`；`ThingsAbyssalTempStrength/MisprintTempStrength` 敌方回合叠层提前回退；`ThingsArsonistEmber:318,352` / `ThingsSolarScorch:385` 遍历 `HashSet` 消耗顺序可能不按手牌从左到右；`ThingsTimewarpClockPower` / `ThingsMonsterModel.ClearDebuffsSafelyAsync` 仅适配 `TemporaryStrengthPower` 未涵盖 Dex/Focus。
- **Cards（2）**：`ThingsVakuuCommandCards:491,509` `ThingsVakuuGildedBinding` 用了 `ToughEnemies`(A8) 而非注释与同类的 `DeadlyEnemies`(A9)；`ThingsLeechParasite:25-27` 漏 `CanBeGeneratedInCombat => false`。
- **Events（10）**：`ThingsVolunteersBurden:225-231` 单存活分支未填 `HeroName`/`Ledger`；`ThingsSunkenPostbox:199-200` 单人取消后死亡误用 `TAKE_SATCHEL` 文案；`ThingsUnlitFire:50` `CalculateVars()` 缺 `Owner == null` 守卫；`ThingsAfterHoursGalley:119,201-202` 先涨上限再算治疗比预览多回 ~2 HP；`ThingsLingeringAlembic:103-111,170-180` 局内弃掉目标药水未重掷；`ThingsWeightlessScale:57` `CanonicalVars` 固化启动语言；`ThingsRobberyFakeMerchant:112` `TakeGolds()` 未跳过已死队友；`ThingsPhilosopherStoneEvent:73-79,139-154` `MaxHp <= 7` 未锁且未判死；`ThingsSunDriedMoonlight:183` 漏 `GoldLossType.Spent`；5 个事件（`MycelialBank/NarrowGate/Backrooms/UnlitFire/RealityAlignedHouses`）陈旧状态静默 `return` 未重置按钮状态。
- **Hooks/Map/Platform（9）**：`JourneyDestructiblePropPatches` 瞄准态未在退战清空且缺 `ExternalCombatSimulationGuard`；`MobilePauseBugReportPatch:136,248-274` 3 帧截图等待后缺 `IsInsideTree()` 且 `TreeExited` 重复订阅；`NCrossroadLayer:322-338` `_asking = true` 在 `try` 外；`JourneyRestSiteLayoutPatch:1234,1267` 失效 shader `??=` 死锁；`ThreadedScenePreloadGuardPatch:68-80` 漏列 `journey_*` 15 个背景目录前缀；`MonsterHoverTipLayoutPatch:39-40` `__instance.Hitbox` 判空；`Ascii/ScribbledCardPatches` `SuppressHooks` 非可重入切换；`ThingsBossDominions:133,259` 克隆清零回合内计数；`Sts2VersionSeam:498-504` 缺 `IsInstanceValid(node)`。
- **Visuals/Audio/Diag（10）**：`NativeSfxPlayer:649-686` 有符号 `Int32` `chunkSize`；`NativeSfxPlayer:424-527,847-856` 顺序循环缺代数令牌且 `_overflowPlayers` 无上限；`SunAndMoonBossMusicController:721,805` vs `NSunAndMoonBossBackground:1020-1065` 退战后活跃 `_audioDuckTween` 覆写 `-9 dB`；`NParallelTurret2D:1024-1040`（等）每帧字符串 `SetShaderParameter`；`NSilkCastThreads:52` / `NSpongeWaterJet:65` 空目标时每帧 `FindChildren` + LINQ；`NMarbleCollapseVfx:21,52` 静态 `_softDustTex` 缺 `IsInstanceValid`；4 个牌面 overlay `_Process` 未判 `IsVisibleInTree()`；`NThingsArrowBoneAnchor:67,102` 延迟挂载后立即 `MoveChild`；`BugRuntimeFaults:457-463` 淘汰漏删 `UnresolvedHarmonyFrames`；`BugRunRecorder.Core:1131` `catch` 内未守卫 `PendingCount` 与 `reports/` 无限增长。
- **Shaders/Assets/Loc（6）**：动态循环界与三元纹理采样（`journey_corridor_lighting`/`journey_sky_backdrop`/`train_parallel_turret_2d`/`scribbled_rim`）；8 份非低性能着色器无守卫 `atan(0, 0)`；4 份走廊光效着色器无守卫 `normalize(vec2(mood_ray...))`；5 张列车视差宽图 `> 4096 px`（`5120`/`6144`）；20 处 `filter_linear_mipmap` 缺 `hint_default_black/white`；[zhs/settings_ui.json:105](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/settings_ui.json#L105) 残留旧名 `"日月曀"`（规范名为 `"日月明"`）。

---

## 7. 已排除误报与全仓核验安全项

- **已排除原候选 P0**：`Audio/SunAndMoonBossMusicController.cs:492` 子代理初报 `FilterDb` 拼写错，主代理于 `08:52` 复核源码为 `AudioEffectFilter.FilterDB.Filter12Db`（文件 `mtime 08:45:44`，并行会话已修复），**无 `CS0117` 编译阻断**。
- **静态扫描核验安全**：全仓 `0` `async void`、`0` 空/裸 `catch`、`0` `UpdateMode.Always`、`0` `TODO/FIXME`；4 处 `[SavedProperty]` `private set`（`ThingsBorrowedEmber`/`MycelialDeposit`/`ShadowClaimTicket`）经核验双版本 `SavedProperties.cs` 均带 `BindingFlags.NonPublic` 反射读写安全；`Powers/ThingsBeakSnatchPower.cs:97` / `ThingsInkBlackoutPower` / `ThingsQuirkPower` / `ThingsBorrowedEmber.cs:133` 的 `LocalContext.IsMe` 均为纯视觉；`JourneyEncounterRouter:326` `while(true)` 确定性终止；`upstream_recall:10`、`train_ocean_backdrop:195,416` 及余下 80 处 `pow()` 均为非负底；420 `.tscn` + 14 `.tres` 零断链；32 份本地化 JSON 100% 键/SmartFormat/BBCode 平衡（`THINGS_BOUND_FOLIO.description` `zhs 32/32`、`eng 37/37`）；全部 17 份 `*_lowperf`/`*_mobile` 着色器 0 缺失 uniform、0 反向 `smoothstep`、0 负数底 `pow()`。
