# 第三批 7 项事件审查修改落地交付

> **交付日期**：2026-12-16  
> **版本状态**：保持 `v3.3.1`（未改动版本号、`dist/` 统一包与 Steam `mods/` 目录，零新增 `#if` 预编译指令，未触碰既有工作区无关改动，完整保留 `build/event-review/feedback.json` 全部 `41 / 81` 条审阅记录）  
> **适用范围**：`feedback.json` 新增审核的 **7 个事件**（`#17 温热的育王巢房`、`#18 兵蚁分拣台`、`#19 过饱育婴室`、`#24 影子寄存处`、`#28 还没烧起来的火`、`#30 药水试饮会`、`#32 会咬人的宝箱`）、双语 `events.json`、事件审查网页及 5 套原生事件探针

---

## 1. 最终成品与原生 1080p 渲染总览

本次一次性落实用户在事件审查台新增的 **7 条修改意见**，同步收紧对应事件的准入门槛（`IsAllowed`）与多人/极端场景零软锁兜底机制，更新中英双语文案与复数语法，重建事件审查台并通过 `v0.111.1` / `v0.115.0` 双版本构建、Harmony 校验与原生探针回归。

![第三批 7 项事件审查修改原生 1080p 渲染与审查台验收总览](../previews/event_review_batch3_7events_20261216.png)

> **八格实机验收（`1920×1080` ZHS 原生 `NEventLayout` + 事件审查台复验）**：
> - **上排**：`#17 温热的育王巢房`（工蜂重塑 `1` 张）、`#18 兵蚁分拣台`（去除甲粉，双选项）、`#19 过饱育婴室`（借肉囊复刻 `1` 张）、`#24 影子寄存处`（合并为 `60` 金币随机升级无色牌变化，双选项）
> - **下排**：`#28 还没烧起来的火`（去除拨开灰烬，双选项）、`#30 药水试饮会`（去除喝热汤与开篇热汤表述，三选项）、`#32 会咬人的宝箱`（去除捡金币与金币引开，动态双选项）及 `http://127.0.0.1:8765/` 审查台 `#24` 实机复验（`0` 错 `0` 破图、`41 / 81` 反馈完好）
> - **动态预览动图**：N/A（本次仅涉及事件逻辑、双语本地化、审查网页与探针回归，未改动骨骼动画、着色器或粒子特效）。

---

## 2. 设计与改动规格

### 2.1 第三批 7 项审查意见逐条落地对照

| 编号 | 事件（类） | 审查意见与确认方案 | 落地实现 |
| --- | --- | --- | --- |
| `#17` | 温热的育王巢房 (`ThingsWarmRoyalCell`) | 工蜂重塑改成 1 张 | `ReforgeCount` `2 → 1`；同步更新中英双语 `REFORGE` 选项说明（英文改为单数）及结果页文案（`几张 → 一张`） |
| `#18` | 兵蚁分拣台 (`ThingsAntSortingTable`) | 去掉「挑走散落的甲粉」；准入标准改为全队至少有 45 金币 | 移除 `POWDER` / `ChitinMaxHpGain` / `TakeChitinPowder` 及相关文案；`IsAllowed` 改为校验**所有存活队员均满足 `Gold >= 45`**（`alive.All(p => p.Gold >= GlueGoldCost)`）且至少有人持重名牌或可附魔防御牌；两主项全锁时条件追加防软锁兜底 `LEAVE` |
| `#19` | 过饱育婴室 (`ThingsOverstuffedBrood`) | 借肉囊复刻改成复制 1 张 | `CloneCopies` `2 → 1`；同步更新 `clonePrompt`、英文 `CLONE_SAC.description` 与中英 `CLONE.description` 单数表述 |
| `#24` | 影子寄存处 (`ThingsShadowCloakroom`) | 「改一件新衣」与「拿走旧风衣」合并为 1 项：支付 60 金币变化 1 张牌为随机升级无色牌 | `SwapCost` `45 → 60`，移除 `CLAIM_LOST` / `FallbackHeal`；`SwapCoat()` 改为从 `ColorlessCardPool`（遵循已解锁、联机约束与非 `Token`，排除原牌并按 `Id.Entry` 确定性排序）抽取替换牌并静默升级后变化；`IsAllowed` 收紧为无寄存收据且至少能支付寄存（`>=25G`）或改衣（`>=60G`）；两项全锁时条件追加防软锁兜底 `LEAVE`；同步修订开篇与选项双语文案 |
| `#28` | 还没烧起来的火 (`ThingsUnlitFire`) | 去掉「拨开灰烬」 | 移除 `CHARCOAL` / `CharcoalHeal` / `TakeCharcoal` 及对应双语键，精简为 `[BORROW/REST/SMITH, FUEL]` 双选项；两项均锁定时条件追加防软锁兜底 `LEAVE` |
| `#30` | 药水试饮会 (`ThingsPotionTasting`) | 去掉「喝热汤」；确认满药水栏仍可选「拿一瓶免费试喝」 | 移除 `WATER` / `WarmWaterHeal` / `DrinkWater` 及开篇热汤表述；`canSample` 改为 `receivable > 0` 并移除 `Award()` 中的 `!HasOpenPotionSlots` 拦截（满栏时与「买两瓶」一致，打开原生 `RewardsCmd.OfferCustom` 奖励界面供丢旧换新或跳过）；无法获药水（如持添水）时锁定为 `SAMPLE_LOCKED`，全锁时条件追加防软锁兜底 `LEAVE`；`IsAllowed` 增加 `CanPlayerReceiveAnyPotion` 校验避免单人添水空房 |
| `#32` | 会咬人的宝箱 (`ThingsBitingChest`) | 去掉「捡起金币」与「塞一把金币引开它」；确认保留动态 2 选项结构 | 移除 `WEDGE_GOLD` / `WedgeGoldCost` / `WedgeWithGold` 与 `COINS` / `LooseGold` / `TakeCoins` 及对应双语键；2 号槽保持「有药水显示 `WEDGE_POTION`（弃 1 药水换普通遗物）、无药水自动切为 `WEDGE`（`-10` 血换普通遗物）」；`IsAllowed` 同步移除金币分支（`Potions.Any() || CurrentHp > 10`）；仅稀有+普通遗物袋全空时追加防软锁兜底 `LEAVE`；精简开篇删去散落金币表述 |

### 2.2 事件审查台复验（`http://127.0.0.1:8765/`）

- 重建静态产物：`81` 事件、`458` 页面、`57` 衍生关联（`build_event_review.py` 自动识别 5 个新增条件防软锁 `LEAVE` 为 `isFallback: true`，默认折叠）。
- 本地网页实机复验（`1440×900`，构建时间戳 `2026-12-16 03:28:42`）：**`0` 控制台错误、`0` 失败请求、`0` 破损图片（`80/80` 初始可见图与 7 事件插画/衍生图全部正常）**，7 项事件新结构与 `显示防软锁兜底` 开关切换全部命中预期，用户已存 **`41 / 81`** 条审阅记录完好保留。

---

## 3. 改动文件清单与构建 / 探针验证明细

### 3.1 改动文件一览

- **事件 C# 源码（7 文件，零 `#if`）**：
  - [`STS2_Things/Events/ThingsWarmRoyalCell.cs`](../../STS2_Things/Events/ThingsWarmRoyalCell.cs)
  - [`STS2_Things/Events/ThingsAntSortingTable.cs`](../../STS2_Things/Events/ThingsAntSortingTable.cs)
  - [`STS2_Things/Events/ThingsOverstuffedBrood.cs`](../../STS2_Things/Events/ThingsOverstuffedBrood.cs)
  - [`STS2_Things/Events/ThingsShadowCloakroom.cs`](../../STS2_Things/Events/ThingsShadowCloakroom.cs)
  - [`STS2_Things/Events/ThingsUnlitFire.cs`](../../STS2_Things/Events/ThingsUnlitFire.cs)
  - [`STS2_Things/Events/ThingsPotionTasting.cs`](../../STS2_Things/Events/ThingsPotionTasting.cs)
  - [`STS2_Things/Events/ThingsBitingChest.cs`](../../STS2_Things/Events/ThingsBitingChest.cs)
- **双语本地化（2 文件，`0` 键差）**：
  - [`STS2_Things/localization/zhs/events.json`](../../STS2_Things/localization/zhs/events.json)（`1,836` 键）
  - [`STS2_Things/localization/eng/events.json`](../../STS2_Things/localization/eng/events.json)（`1,836` 键）
- **原生事件探针（5 套 / 6 文件）**：
  - [`tools/HiveDepthsEventsProbe/DepthsProbeNode.cs`](../../tools/HiveDepthsEventsProbe/DepthsProbeNode.cs)
  - [`tools/FiveEventsProbe/DepthsProbeNode.cs`](../../tools/FiveEventsProbe/DepthsProbeNode.cs)
  - [`tools/Act1MinigameEventsProbe/DepthsProbeNode.cs`](../../tools/Act1MinigameEventsProbe/DepthsProbeNode.cs)
  - [`tools/DepthsRiskEventsProbe/DepthsProbeNode.cs`](../../tools/DepthsRiskEventsProbe/DepthsProbeNode.cs)、[`DepthsOtherEventsVerify.cs`](../../tools/DepthsRiskEventsProbe/DepthsOtherEventsVerify.cs)
  - [`tools/DepthsProbe/DepthsEventRandomizationRegression.cs`](../../tools/DepthsProbe/DepthsEventRandomizationRegression.cs)

### 3.2 双版本构建、静态校验与原生探针结果

| 验证项 | 目标版本 | 结果 | 关键指标 / 说明 |
| --- | --- | --- | --- |
| `sts2_localization_audit` | 双语 | **PASS** | `1,836 / 1,836` 零缺失/零多余键/零占位符失配（仅保留刻意留空的 `THINGS_VOLUNTEERS_BURDEN.ledger.SEPARATOR`） |
| `scripts/build.ps1` (`v0.111.1`) | `v0.111.1` | **PASS (`0w/0e`)** | `STS2_Things.dll` (`8,117,760 B`, `SHA256 CF6483F0...`)、共享 `STS2_Things.pck` (`718,895,024 B`, `SHA256 F720266B...`)、`BaseLibBridge 0w/0e`、`verify_project.py PASS`、`verify_fmod.py PASS`、`verify_pck.gd PASS`、`SavedProperty` 49 类 `PASS`、Harmony `3.3.1.0 PASS` |
| `scripts/build.ps1` (`v0.115.0`) | `v0.115.0` | **PASS (`0w/0e`)** | `STS2_Things.dll` (`8,167,424 B`, `SHA256 F71307B3...`)、复用共享 `STS2_Things.pck` (`SHA256 F720266B...`)、`BaseLibBridge 0w/0e`、`SavedProperty` 49 类 `PASS`、Harmony `3.3.1.0 PASS` |
| `HiveDepthsEventsProbe` | `v0.111.1` / `v0.115.0` | **PASS** | `v0.111.1`: **`315`** 断言 + 1080p 渲染全绿；`v0.115.0`: 目录/双语/逻辑/战斗全通过（末步 `RenderLiveUiAndAssetsAsync` 因 `v0.115.0` 原版 PCK 剥离 `NEventLayout.cs` 属已知外部约束） |
| `FiveEventsProbe` | `v0.111.1` / `v0.115.0` | **PASS** | `v0.111.1`: **`499`** 断言 + 1080p 渲染全绿（含全队 `>=45G` 门控与防软锁 `LEAVE`）；`v0.115.0`: 全量逻辑与双语全通过（末步 `RenderLiveUiAsync` 同上） |
| `Act1MinigameEventsProbe` | `v0.111.1` / `v0.115.0` | **PASS** | `v0.111.1`: **`1,536`** 断言 + 1080p 渲染全绿（含 `CloneCopies == 1` 与 `ShadowCloakroom`/`PotionTasting` 准入测试）；`v0.115.0`: 全量逻辑/联机/准入全通过（末步 `RenderLiveUiAndOverlaysAsync` 同上） |
| `DepthsRiskEventsProbe` | `v0.111.1` / `v0.115.0` | **双版 PASS** | `v0.111.1`: **`2,066`** 断言 + 1080p 渲染全绿；`v0.115.0`: **`1,872`** 断言全绿（exit 0，完整覆盖 `#24`/`#28`/`#30`/`#32` 新机制、满栏试喝、添水兜底与防软锁 `LEAVE`） |
| 事件审查台 `http://127.0.0.1:8765/` | 本地服务 | **PASS** | `0` 控制台错、`0` 破图、`7/7` 事件变更与兜底开关复验通过、`41 / 81` 审阅记录完好 |
