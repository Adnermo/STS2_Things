# 全模组事件无损离开整治、12 项审查修改落地与事件审查台升级交付

> **交付日期**：2026-12-14  
> **版本状态**：保持 `v3.2.3`（未改动版本号、`dist/` 统一包与 Steam `mods/` 目录，未触碰既有工作区无关脏改，完整保留 `build/event-review/feedback.json` 用户审阅记录）  
> **适用范围**：全模组 81 个事件（`STS2_Things/Events/`、双语 `events.json`、事件审查网页 `tools/EventReview/` 与 8 套原生事件探针）

---

## 1. 最终成品与原生 1080p 渲染总览

本次一次性收口全模组 **81 个事件** 中「不应存在的无损离开选项」、清理 **136 条死键 / 废弃键**、完整落地用户在审查网页写下的 **12 条修改意见（`#21`–`#45`）**，并同步升级事件审查网页以过滤未引用死键、默认折叠零软锁兜底选项。

![9 个核心修改事件 1080p 原生 Godot 渲染九宫格总览](../previews/event_leave_and_feedback_cleanup_20261214.png)

> **九宫格实机验收（`1920×1080` ZHS 原生 `NEventLayout`）**：
> - 上排：`退货柜台`（`60` 金币、去随机附魔、无默认离开）、`过载接线亭`（混接 `1` 张、铜芯改为玩家自选降级、无默认离开）、`漏墨的镀金印台`（移除刮金粉、仅留双核心项）
> - 中排：`裂纹琉璃火盆`（移除烤暖双手）、`过饱育婴室`（移除挥刀抽身）、`墙缝账房`（移除把本子推回墙缝）
> - 下排：`发条调速仪`（注能上调至 `150` 金币）、`歪掉的砝码秤`（移除 `+8` 回复）、`记仇的贩卖机`（移除抠退币槽）
> - **动态预览动图**：N/A（本次仅涉及事件逻辑、双语本地化、审查网页与探针回归，未改动骨骼动画、着色器或粒子特效）。

---

## 2. 设计与改动规格

### 2.1 全 81 事件「无损离开」审计与三类分级收口

审查网页截图（`#32 会咬人的宝箱 · 远离宝箱`）暴露了两个叠加根因：
1. **33 条历史死键幽灵渲染**：17 个事件（含 `#32 会咬人的宝箱`）在 C# `GenerateInitialOptions()` 中早已无 `LEAVE` 选项，但 `events.json` 中残留旧 `INITIAL.options.LEAVE.*` 键，被审查网页直接遍历展示；
2. **A/B 类常规无损离开残留**：共 10 个事件（A 类 3 个、B 类 7 个）仍在常规条件下提供无代价退出或无条件 `LEAVE`。

按确认方案对全 81 事件按 **A / B / C 三类**统一整治：

| 分类 | 涉及事件 | 处置规则 | 具体改动 |
| --- | --- | --- | --- |
| **A 类（明确移除/改代价）** | `#26 礼貌的洞胃`、`#29 遗物修补摊`、`#36 过载接线亭` | 取消常规无损离开；可全锁事件改为零软锁兜底，或赋予专属代价 | `#26` 改为全类型无牌时才显兜底 `LEAVE`；`#29` 离开改为 **`-5` 生命值**（不可格挡/不受能力加成，致命时显示 `LEAVE.loss`）；`#36` 无已升级牌改为锁定态 `SALVAGE_NO_CARD`，仅三项全锁时显第 4 项兜底 `LEAVE` |
| **B 类（全量拔除无损离开）** | `#19 过饱育婴室`、`#27 菌根借贷所`、`#34 退货柜台`、`#35 发烫的蜡封匣`、`#43 墙缝账房`、`#55 日食下的日晷`、`#56 错页编目台` | 移除常规无损离开；存在资源锁定/致命门槛者改为**零软锁 / 非自杀兜底** | `#19` 移除 `SLASH_FLEE`（仅留 `[REACH_CORE, CLONE_SAC]`）；`#27` 仅 `!CanShort && !CanLong` 显兜底 `LEAVE`；`#34` 仅三项全锁显兜底 `LEAVE`；`#35` 仅两项全锁且 `CurrentHp <= PryDamage` 防自杀显兜底 `LEAVE`；`#43` 移除 `SHOVE_BACK`（仅留 `[SIGN_LOAN, PAWN_RELIC]`）；`#55` 移除 `LEAVE`（仅留 `[FACE_ECLIPSE, BLUR_DIAL]`）；`#56` 移除初页 `LEAVE`（保留战后 `VICTORY.options.LEAVE_AFTER`） |
| **C 类（合理保留）** | `#07 古林落籽盘`、`#12 蚌口夹珍`、`#66 拱廊竞拍`、`#75 车厢暗拍` | 拍卖与付费/掉血小游戏允许不参与或收手 | 保持不变（连同新增 `-5 HP` 代价的 `#29 遗物修补摊`，全模组仅剩 **5 个常规可见离开选项**） |
| **历史死键清理** | `#32 会咬人的宝箱` 等 17 个事件及废弃选项键 | 彻底删除未被引用的 `events.json` 键 | 中英双语同步删除 **136 个死键/废弃键**，更新 11 键，新增 6 键；全表维持 **`1,878 / 1,878`** 零漏译、零孤立 |

### 2.2 12 项 `feedback.json` 审查修改逐条对照

| 编号 | 事件 | 用户修改意见 | 落地实现 |
| --- | --- | --- | --- |
| `#21` | 黄金甲虫 (`THINGS_GILDED_SCARAB_EVENT`) | 截击选项改成根据伤害的不同获得不同奖励 | 精简 `AMBUSH_SCARAB.description` 为「非致命战斗。根据造成的伤害获得不同奖励。」/ `"Non-lethal fight. Gain different rewards based on damage dealt."`（保留原有 3 档伤害奖励结算） |
| `#23` | 对齐之屋 (`ThingsRealityAlignedHouses`) | 把走圈获得的金币少一点，把拨正门框选项去掉 | `InitialRoadGold` `55 → 35`（三圈 `35 / 70 / 140`）；清理 `events.json` 残留 `ALIGN`（拨正门框）与 `HOME` 死键 |
| `#25` | 收音井 (`ThingsEchoingWell`) | 在井壁刻涡旋改成 65 金币 | `SpiralCost` `45 → 65`；清理残留 `LEAVE` / `COINS` 死键 |
| `#29` | 遗物修补摊 (`ThingsRelicWorkshop`) | 把两个扶稳桌角选项去掉，离开选项添加上 -5 生命值的代价 | `LeaveDamage = 5`（`DamageVar` + `.ThatDoesDamage(5)`），`Leave()` 造成 5 点无视格挡与能力加成的生命伤害（致命切 `LEAVE.loss`）；清理死键 `COINS` 与 `REFORGE_REST`（「扶稳桌角」） |
| `#33` | 满员的病房 (`ThingsCrowdedWard`) | 把拿些绷带与空手离开去掉 | 删除 `BANDAGES` / `BandageHeal` / `TakeBandages` 及死键 `LEAVE`，精简为 `[TREAT, ANESTHETIZE]` 双选项 |
| `#34` | 退货柜台 (`ThingsReturnsCounter`) | 翻找退货栏改成 60 金币，把附带的附魔去掉，把离开选项去掉 | `RummageCost` `40 → 60`；翻找获得卡牌改为仅升级、移除随机附魔逻辑；移除无条件 `LEAVE`，仅在三项全锁时提供防软锁兜底 |
| `#36` | 过载接线亭 (`ThingsSpliceBooth`) | 混接两张牌改成一张，拆走桶芯改成降级一张已升级牌，不要随机 | `RewireCardCount` `2 → 1`；`SalvageCopper()` 改为玩家自选 `CardSelectCmd.FromDeckGeneric`（可取消，`salvagePrompt`）；0 张已升级牌显示锁定态 `SALVAGE_NO_CARD`；仅 3 项全锁时提供防软锁兜底 `LEAVE` |
| `#37` | 漏墨的镀金印台 (`ThingsGildedPress`) | 刮金粉选项去掉 | 移除 `SCRAPE_GOLD` / `ScrapeGold` / `ScrapeGoldDust`；仅留 `[SEAL, WAX_MOLD]`，两项均不可用时提供兜底 `LEAVE` |
| `#38` | 歪掉的砝码秤 (`ThingsCrookedCounterweight`) | 回复 8 点生命的取走选项去掉 | 移除 `SHIM_HEAL` / `ShimFallbackHeal` / `ShimHeal`；无符合条件基础/普通可升级牌时显示锁定态 `SHIM_NO_CARD`，仅 3 项全锁时提供兜底 `LEAVE` |
| `#39` | 记仇的贩卖机 (`ThingsGrudgeVendingMachine`) | 扣一下退币槽去掉 | 移除 `COIN_RETURN` / `ReturnSlotGold` / `TakeReturnCoin` 及死键 `LEAVE`，精简为 `[INSERT_COIN, KICK_ONCE]` 双选项 |
| `#40` | 裂纹琉璃火盆 (`ThingsCrackedBrazier`) | 烤暖双手去掉 | 移除 `WARM_HANDS` / `WarmHeal` / `WarmHands`；仅留 `[TEMPER, BURN_CARD]`，两项全锁时提供兜底 `LEAVE` |
| `#45` | 发条调速仪 (`ThingsChronometerRig`) | 注能改成 150 金币 | `GearGoldCost` `75 → 150`；清理残留 `LEAVE` 死键 |

### 2.3 事件审查网页升级（`tools/EventReview/`）

- [`build_event_review.py`](../../tools/EventReview/build_event_review.py)：静态扫描每个事件 C# 源码中的实际引用键，自动过滤未被引用的 `INITIAL` 选项死键，避免历史残留本地化污染审查界面；同时将 13 个条件防软锁/防自杀兜底选项标注为 `isFallback: true`。
- [`web/index.html`](../../tools/EventReview/web/index.html) & [`web/app.js`](../../tools/EventReview/web/app.js)：新增工具栏勾选框 **`显示防软锁兜底`**（默认关闭），默认界面仅呈现玩家正常遇到的真实选项；开启后可随时审阅带角标的 13 个零软锁兜底项。
- 重建后静态产物：`81` 事件、`471` 页面、`56` 衍生关联；全站常规可见离开项严格收敛为 **5 个**（`#07`、`#12`、`#29 (-5 HP)`、`#66`、`#75`），隐藏防软锁兜底项 **13 个**（`#02`、`#26`、`#27`、`#31`、`#34`、`#35`、`#36`、`#37`、`#38`、`#40`、`#54`、`#62`、`#70`）。
- **本地网页实机复验（`http://127.0.0.1:8765/`，`1440×900`）**：`0` 控制台错误、`0` 破图；`#32 会咬人的宝箱` 已彻底清除 `远离宝箱`、`#29 遗物修补摊` 正确展示 `失去5点生命。离开。`、`#34 退货柜台` 正确展示 `支付60金币` 且默认无离开项、`显示防软锁兜底` 开关可即时展开/收起兜底项，用户既有的 `12 / 81` 条反馈记录完好保留。

---

## 3. 改动文件清单与构建 / 探针验证明细

### 3.1 改动文件一览

- **事件 C# 源码（18 文件）**：
  - A/B 类无损离开整治（7）：[`ThingsOverstuffedBrood.cs`](../../STS2_Things/Events/ThingsOverstuffedBrood.cs)、[`ThingsPoliteMaw.cs`](../../STS2_Things/Events/ThingsPoliteMaw.cs)、[`ThingsMycelialBank.cs`](../../STS2_Things/Events/ThingsMycelialBank.cs)、[`ThingsHotWaxBox.cs`](../../STS2_Things/Events/ThingsHotWaxBox.cs)、[`ThingsWallCrackLedger.cs`](../../STS2_Things/Events/ThingsWallCrackLedger.cs)、[`ThingsEclipsedSundial.cs`](../../STS2_Things/Events/ThingsEclipsedSundial.cs)、[`ThingsMisfiledCatalog.cs`](../../STS2_Things/Events/ThingsMisfiledCatalog.cs)
  - 12 项审查修改与联动收口（11）：[`ThingsRealityAlignedHouses.cs`](../../STS2_Things/Events/ThingsRealityAlignedHouses.cs)、[`ThingsEchoingWell.cs`](../../STS2_Things/Events/ThingsEchoingWell.cs)、[`ThingsRelicWorkshop.cs`](../../STS2_Things/Events/ThingsRelicWorkshop.cs)、[`ThingsCrowdedWard.cs`](../../STS2_Things/Events/ThingsCrowdedWard.cs)、[`ThingsReturnsCounter.cs`](../../STS2_Things/Events/ThingsReturnsCounter.cs)、[`ThingsSpliceBooth.cs`](../../STS2_Things/Events/ThingsSpliceBooth.cs)、[`ThingsGildedPress.cs`](../../STS2_Things/Events/ThingsGildedPress.cs)、[`ThingsCrookedCounterweight.cs`](../../STS2_Things/Events/ThingsCrookedCounterweight.cs)、[`ThingsGrudgeVendingMachine.cs`](../../STS2_Things/Events/ThingsGrudgeVendingMachine.cs)、[`ThingsCrackedBrazier.cs`](../../STS2_Things/Events/ThingsCrackedBrazier.cs)、[`ThingsChronometerRig.cs`](../../STS2_Things/Events/ThingsChronometerRig.cs)
- **双语本地化与包校验（3 文件）**：
  - [`STS2_Things/localization/zhs/events.json`](../../STS2_Things/localization/zhs/events.json)（`1,878` 键）
  - [`STS2_Things/localization/eng/events.json`](../../STS2_Things/localization/eng/events.json)（`1,878` 键）
  - [`scripts/verify_pck.gd`](../../scripts/verify_pck.gd#L587)（`THINGS_ROBBERY_FAKE_MERCHANT.` 预期键数随删除 3 条死 `LEAVE` 键更新为 `14 → 11`）
- **事件审查网页（3 文件）**：
  - [`tools/EventReview/build_event_review.py`](../../tools/EventReview/build_event_review.py)、[`tools/EventReview/web/index.html`](../../tools/EventReview/web/index.html)、[`tools/EventReview/web/app.js`](../../tools/EventReview/web/app.js)
- **原生事件探针（8 套 / 10 文件）**：
  - [`tools/Act1MinigameEventsProbe/DepthsProbeNode.cs`](../../tools/Act1MinigameEventsProbe/DepthsProbeNode.cs)
  - [`tools/DepthsReturnsWaxProbe/DepthsProbeNode.cs`](../../tools/DepthsReturnsWaxProbe/DepthsProbeNode.cs)
  - [`tools/DepthsRiskEventsProbe/DepthsOtherEventsVerify.cs`](../../tools/DepthsRiskEventsProbe/DepthsOtherEventsVerify.cs)、[`DepthsProbeNode.cs`](../../tools/DepthsRiskEventsProbe/DepthsProbeNode.cs)、[`DepthsEventRender.cs`](../../tools/DepthsRiskEventsProbe/DepthsEventRender.cs)
  - [`tools/DepthsProbe/DepthsEventRandomizationRegression.cs`](../../tools/DepthsProbe/DepthsEventRandomizationRegression.cs)
  - [`tools/FiveEventsProbe/DepthsProbeNode.cs`](../../tools/FiveEventsProbe/DepthsProbeNode.cs)
  - [`tools/FourEventsProbe/DepthsProbeNode.cs`](../../tools/FourEventsProbe/DepthsProbeNode.cs)
  - [`tools/HiveDepthsEventsProbe/DepthsProbeNode.cs`](../../tools/HiveDepthsEventsProbe/DepthsProbeNode.cs)
  - [`tools/JourneyEventsProbe/DepthsProbeNode.cs`](../../tools/JourneyEventsProbe/DepthsProbeNode.cs)

### 3.2 构建、校验与双版本原生探针结果

| 验证项目 | 目标版本 | 结果 | 关键产出 / 备注 |
| --- | --- | --- | --- |
| `verify_project.py` | 源码全量 | **PASS** | `STS2_Things source audit: PASS`（零孤立键、零缺失双语、零非法引用） |
| `v111.1` 编译 + 共享 PCK 导出 | `v0.111.1` | **PASS (`0w/0e`)** | `build/v111.1/STS2_Things.pck`（`695,856,068 B`, `SHA256 0522DAEE...`） |
| `scripts/build.ps1 -TargetVersion v115.0` | `v0.115.0` | **PASS (`0w/0e`)** | `STS2_Things.dll` (`SHA256 EFF7EDBD...`)、`BaseLibBridge 0w/0e`、`verify_fmod.py PASS`、`verify_pck.gd PASS`、`SavedProperty` 48 类 `PASS`、Harmony 探针 `PASS (3.2.3.0)` |
| `FourEventsProbe` | `v0.111.1` | **PASS** | **`427` 断言** + 1080p ZHS/ENG 实机事件渲染全绿 |
| `FiveEventsProbe` | `v0.111.1` | **PASS** | **`497` 断言** + 1080p ZHS/ENG 实机事件渲染全绿 |
| `HiveDepthsEventsProbe` | `v0.111.1` | **PASS** | **`315` 断言** + 1080p ZHS/ENG 实机事件渲染全绿 |
| `Act1MinigameEventsProbe` | `v0.111.1` | **PASS** | **`1,536` 断言** + 1080p ZHS/ENG 实机事件渲染全绿 |
| `DepthsRiskEventsProbe` | `v0.111.1` & `v0.115.0` | **双版 PASS** | 双版本各 **`2,024` 断言**全绿（含 1080p 渲染） |
| `JourneyEventsProbe` | `v0.111.1` & `v0.115.0` | **双版 PASS** | 双版本各 **`4,277` 断言**全绿（覆盖 `#43`/`#55`/`#56` 全部无损离开清理） |
| `DepthsReturnsWaxProbe` | `v0.111.1` | **事件全过 / 既有无关尾段失败** | `ReturnsCounter` 与 `HotWaxBox` 全量逻辑断言 + 双语 1080p 渲染均已通过；脚本第 `1338` 行因既有工作区未提交的 `ThingsRelicModel.cs` 直读 PNG 改动导致旧 `AtlasTexture` 断言失败（属既有无关改动，未触碰） |
| `DepthsProbe` | `v0.111.1` | **既有无关前置失败** | 在第 `418` 行 `BossHumanFaceTowerForced` / `BossAbyssalInkmawForced` 配置断言处中断（属既有工作区 Boss 池未提交改动，与本次事件修改无关；本次改动涉及的 `DepthsEventRandomizationRegression.cs` 已同步更新） |

> 注：较早期的 4 套事件 UI 探针（`FourEvents` / `FiveEvents` / `HiveDepthsEvents` / `DepthsReturnsWax`）在 `v0.115.0` 上因 `SlayTheSpire2.pck` 未打包 `.cs` 源码而在 `RenderLiveUiAsync` 强转 `NEventLayout` 处受限，但全部逻辑断言及 `v0.111.1` 完整 1080p UI 渲染均已验证通过；`DepthsRiskEventsProbe` 与 `JourneyEventsProbe` 已在 `v0.115.0` 与 `v0.111.1` 双版本完整通过。
