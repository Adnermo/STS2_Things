# 第二批 22 项事件审查修改与《错印的集章册》重构交付

> **交付日期**：2026-12-16  
> **版本状态**：保持 `v3.3.1`（未改动版本号、`dist/` 统一包与 Steam `mods/` 目录，零新增 `#if` 预编译指令，未触碰既有工作区并发无关改动，完整保留 `build/event-review/feedback.json` 全部 `34 / 81` 条审阅记录）  
> **适用范围**：`feedback.json` 新增审核的 **22 个事件（`#49`–`#77`）**、`#63 错印的集章册` 营火 + 商店 2 枚盖章系统重构与两套原版画风新图标、双语本地化（`events`/`cards`/`relics`/`rest_site_ui`）、事件审查网页及双版本原生事件探针

---

## 1. 最终成品与原生 1080p 渲染总览

本次一次性落实用户在事件审查网页新增的 **22 项审查修改（`#49`–`#77`）**，其中重点对 **`#63 错印的集章册（ThingsStampBookEvent）`** 实施完整玩法与美术重构——由旧「4 处问号房自动盖章」全面重做为第三幕「征程」专属的 **「营火原生盖章按钮 + 商店 3 号槽位 `150` 金币《商铺印章》」双轨收集流程**，配套生成并打包原版无描边干水粉遗物图标与撕边火堆按钮图标，并全线同步中英双语、审查网页与双版本探针。

![第二批 22 事件审查修改与错印的集章册重构验收总览](../previews/event_review_batch2_and_stamp_book_20261216.png)

> **总览图实机验收（原生 Godot `1920×1080` ZHS 渲染 + 美术打包资产 + 审查台实景）**：
> - **上排（`#63` 重构与全新原版风图标）**：`错印的集章册` 事件页、任务牌 `0/2` 初始态与 `1/2` 进度态（实时勾选营火/商铺两项）、新打包图标原件（`option_things_stamp_book.png` `256×169` 撕边火堆盖章按钮 + `things_shop_stamp.png` `256×256` 无描边干水粉《商铺印章》）。
> - **中/下排（核心修改事件 `NEventLayout` 与审查台复验）**：`行李架上的邮包`、`打烊的餐车后厨`、`海风吹开的窗`、`无人认领的货箱`（开箱页 `LEAVE_CURSED`）、`未冷的星坯` 及 `http://127.0.0.1:8765/` 审查台 `#63` 详情（`84/84` 图像零破损、新衍生关联含《商铺印章》）。
> - **动态预览动图**：N/A（本次仅涉及事件/遗物/营火/商店机制、静态图标、双语本地化、审查网页与探针回归，未改动骨骼动画、着色器或粒子特效）。

---

## 2. 设计与改动规格

### 2.1 第二批 22 个事件（`#49`–`#77`）逐条落地对照

全部 22 项均按用户 `feedback.json` 审查意见及确认的 5 项边界裁决实现（均保持零 `#if`）：

| 编号 | 事件（类） | 审查意见与裁决 | 落地实现 |
| --- | --- | --- | --- |
| `#49` | 陡坡上的废牌堆 (`ThingsAbruptDeck`) | `TWO_REWARDS` 改为仅给 1 次卡牌奖励 | `CardRewardCount = 1`（保留选项键 `TWO_REWARDS` 以维护兼容，更新双语标题/描述与 `VakuuRemnantProbe`） |
| `#50` | 裂开的浑天仪 (`ThingsCrackedArmillary`) | 取消移除卡牌与白拿指环，保留 2 项且走夜面固定扣 10 血 | 精简为 `[DAYLIGHT, NIGHTFALL]` 双选项；`NIGHTFALL` 改为固定 `10` 点不可格挡生命伤害（`.ThatDoesDamage(10)` + `NIGHTFALL.loss`）并给予《偏心星环》 |
| `#51` | 褪色的界碑 (`ThingsFadedMilestone`) | 移除常规干粮项，全锁时仅兜底给 1 瓶随机药水 | 移除 `TAKE_RATIONS`；仅在 `!canRepack && !hasUpgraded` 双锁时追加第 3 项兜底 `TAKE_POTION`（经 `TryCreateRandomPotionOutOfCombat` 兼容 Sozu 与内容过滤器） |
| `#52` | 画了一半的星空 (`ThingsHalfStarryNight`) | 移除刮掉重画分支 | 删除 `SCRAPE_REPAINT` / `SCRAPE_REPAINT_LOCKED` 及对应本地化，收敛为 `[OVERPAINT, TAKE_CANVAS]` 双选项 |
| `#53` | 廊灯尽头 (`ThingsCorridorLantern`) | `WARM_HANDS` 仅作两项全锁兜底 | `WARM_HANDS` 仅在两条主选项均锁定时追加，审查台自动归入 `isFallback` 隐藏兜底 |
| `#54` | 透风的窗台 (`ThingsDraftyWindow`) | 固定 `-12` 血；拓印改为复制并附魔《永冻》；封霜改为 `+120` 金；去空手离开 | `FrostDamage = 12`；`FROST_RUBBING` 克隆所选符合条件牌（`IsCloneableForPermafrost`）并为副本附魔 `ThingsPermafrost`；`SEAL_IN_FROST` 改为固定 `+120G`（去罕见遗物与 `_GOLD` 拆分）；移除 `LEAVE_EMPTY` 并收紧 `IsAllowed`（兼容联机兜底） |
| `#55` | 日食下的日晷 (`ThingsEclipsedSundial`) | 固定 `-12` 最大生命值 | `BlurMaxHpLoss = 12`（`.ThatDecreasesMaxHp(12)`），解锁共享选项并同步双语 |
| `#56` | 错页编目台 (`ThingsMisfiledCatalog`) | `SIGN_DEBT` 去掉升级牌 | `SIGN_DEBT` 仅保留 `+160G` + 获得《债务》诅咒 |
| `#57` | 星盘岔路 (`ThingsAstrolabeFork`) | 提灯路纯给 1 瓶随机药水（去 35% 回血与 45G 兜底）；工坊路固定 `-20` 血；书廊路纯 `+75G`（去删牌） | `LANTERN_ROAD` 纯给 1 瓶随机药水；`WORKSHOP_PASSAGE` 固定 `WorkshopDamage = 20`；`LIBRARY_GALLERY` 纯 `+75G` |
| `#58` | 昼夜交界线 (`ThingsDawnDuskLine`) | 站日/站月均固定 `-12` 最大生命；走中线去回血兜底改为锁定态 | `ThresholdMaxHpLoss = 12`（`.ThatDecreasesMaxHp(12)` + `LoseEventOwnerMaxHpAsync`）；`WALK_THRESHOLD` 移除回血回退并改为锁定态 `WALK_THRESHOLD_LOCKED` |
| `#59` | 月相石井 (`ThingsMoonphaseWell`) | 保留 3 主选项、删多余回退变体；满月换遗物仅限可交易罕见遗物 | `AWAIT_FULL_MOON` 严格限制为 `RelicRarity.Rare` 可交易遗物；`SCOOP_NEW_MOON` 无可附魔牌锁定为 `SCOOP_NEW_MOON_LOCKED`（删 `_HEAL_ONLY`）；`SHATTER_REFLECTION` 统一为任选 1 牌变化+升级（删基础 2 牌分支与 `_ANY` 拆分）；三项全锁时条件兜底 `LEAVE` |
| `#60` | 双生经台 (`ThingsTwinLecterns`) | 移除双拿分支 | 删除 `TAKE_BOTH` / `TAKE_BOTH_LOW_HP` / `loss`，收敛为 `[TAKE_DAYLIGHT, TAKE_NIGHTFALL]` 双选项 |
| `#61` | 晒干的月光 (`ThingsSunDriedMoonlight` & `ThingsSunscorched`) | 《日灼》默认层数 `1`；去杯中微光回血 | `ThingsSunscorched.DefaultTicks = 1`（与 `ThingsArsonist.EmberTickCount = 3` 解耦互不影响）；移除 `CUP_GLIMMER` 回血并收紧 `IsAllowed`，保留联机防软锁兜底 `LEAVE` |
| `#63` | 错印的集章册 (`ThingsStampBookEvent`) | 营火原生盖章 + 商店 `150G` 买印章，共 2 枚换《金边通票》 | 见 [2.2 节](#22-63-错印的集章册-重构架构) 全量重构说明 |
| `#64` | 旋转装订台 (`ThingsRotatingBindery`) | 裁掉诅咒去掉 `+40G`，改为纯代价随机降级 1 张已升级牌 | 移除 `CurseBonusGold`（`40`）；`GUILLOTINE` 裁除诅咒时随机降级 1 张已升级牌（0 张时安全跳过，无金币奖励） |
| `#65` | 失重的砝码秤 (`ThingsWeightlessScale`) | 重盘 `-40` 最大生命、费用门槛 `>=1`（保留愚昧）；轻盘附魔 `1` 张、去金币兜底 | `HeavyMaxHpLoss = 40`、`HeavyMinCost = 1`（保留 `Folly`）；`LightEnchantCount = 1`；删除 `LIGHT_PAN_GOLD`（改 `LIGHT_PAN_LOCKED` + 联机防软锁兜底 `LEAVE`） |
| `#67` | 行李架上的邮包 (`ThingsLuggageRack`) | 移除大衣选项与邮包金币回退；邮包改为 3 选 1 跨职业牌后自选降级 1 张已升级牌 | 移除 `OPEN_PARCEL_GOLD`、`CHECK_COAT` / `_GOLD`；`IsAllowed` 校验需有可交易普通/罕见遗物或已升级牌（且存在跨职业候选）；`OPEN_PARCEL` 重做为可取消两步选择（3 选 1 跨职业牌 → 自选降级 1 张已升级牌 `downgradePrompt`）；保留联机兜底 `LEAVE` |
| `#68` | 打烊的餐车后厨 (`ThingsAfterHoursGalley`) | 移除浓缩咖啡 / 回血分支 | 删除 `SIP_ESPRESSO` / `SIP_ESPRESSO_HEAL`，精简为 `[PACK_CLOCHE, STEAL_STEW]` 双选项 |
| `#70` | 海风吹开的窗 (`ThingsOpenSeaWindow`) | 变化牌上限改为 2 张 | `MaxTransformCards = 2` 并将 `TransformCount` 绑定至选牌提示 `windPrompt` |
| `#71` | 无人认领的货箱 (`ThingsUnclaimedFreight`) | 拿遗物不再塞诅咒；开箱后第 2 项改为无金币且带 1 张随机未锁定诅咒离开 | `TAKE_RELIC` 移除诅咒惩罚；`OPENED` 页第 2 项更名为 `LEAVE_CURSED`（移除 `55G`，添加 1 张随机未锁定诅咒） |
| `#73` | 星光餐车吧台 (`ThingsStarlightBarCar`) | 文案明确说明是特制药水 | 双语本地化更新为「调制1瓶特制的药水。」/ `"Mix 1 custom Potion."` |
| `#77` | 未冷的星坯 (`ThingsStarBlank`) | 移除 `+50G` 兜底（0 可升级牌锁定）；改为随机升级 2 张任意类型牌 | 移除 `SHATTER_SCRAP_GOLD`，改为 `SHATTER_SCRAP_LOCKED`；`SHATTER_SCRAP` 改为随机升级 2 张任意类型可升级牌 |

---

### 2.2 `#63 错印的集章册` 重构架构

1. **出现门控（[`ThingsStampBookEvent.cs`](../../STS2_Things/Events/ThingsStampBookEvent.cs)）**：
   - 保持第三幕「征程（`ThingsJourney`）」常规模式专属（`!Sts2VersionSeam.IsBlitz(runState)`），通过向前图可达性 BFS `CanReachRestAndShop(runState)` 校验 Boss 之前同时可达至少 1 个 `RestSite` 与 1 个 `Shop` 节点。
   - 预加载 `ThingsShopStamp` 图标资源与 `images/ui/rest_site/option_things_stamp_book.png`。
2. **双印章进度追踪与安全结算（[`ThingsStampBookQuest.cs`](../../STS2_Things/Cards/ThingsStampBookQuest.cs)）**：
   - 改为 `TargetStamps = 2`，新增 `[SavedProperty]` 字段 `HasRestStamp` 与 `HasShopStamp` 及 `GoldVar("ShopStampCost", 150)`，卡面描述实时展示两枚印章勾选状态（`[✓]` / `[ ]`）。
   - `TryModifyRestSiteOptions` 在 `!HasRestStamp` 时向营火菜单追加原生 `ThingsStampBookRestSiteOption`。
   - 任意顺序集齐两枚印章后，先调用 `RelicCmd.Obtain<ThingsGildedPass>(owner)` 授予《金边通票》，再移除任务牌 `ThingsStampBookQuest`（防止第三方卡面模组在删牌期间抛异常导致吞遗物）。
3. **营火原生盖章选项（[`ThingsStampBookRestSiteOption.cs`](../../STS2_Things/RestSite/ThingsStampBookRestSiteOption.cs)）**：
   - `OptionId => "THINGS_STAMP_BOOK"`，调用 `ThingsStampBookQuest.MarkRestStampAsync(Owner)` 并在远端联机触发完成时闪烁《金边通票》VFX。
   - 图标采用新制 `images/ui/rest_site/option_things_stamp_book.png`（`256×169` RGBA，锚定原版 `option_heal.png` 撕边剪影与 `4px` 暗边规范）。
4. **商店 3 号槽位《商铺印章》（[`ThingsShopStamp.cs`](../../STS2_Things/Relics/ThingsShopStamp.cs) + [`ThingsStampBookMerchantPatch.cs`](../../STS2_Things/Hooks/ThingsStampBookMerchantPatch.cs)）**：
   - `ThingsShopStamp` 设为 `ShopStampCost = 150`、`RelicRarity.Event`（右键检视显示「事件」标签，对齐原版 `FakeAnchor`）、`IsAllowedInShops => false`（绝不进入常规遗物池或《快递员》补货）、`IsStackable => true`。购买后在 `AfterObtained()` 立即记录商铺印章并调用 `RelicCmd.Remove(this)`，不占用顶栏遗物格。
   - 零 `#if` 跨版本反射 Harmony 补丁：
     - `ThingsStampBookV115RelicEntriesPatch`（目标 `MerchantInventory.GetDefaultRelicEntries(Player)`）与 `ThingsStampBookV111RelicEntriesPatch`（目标 `MerchantInventory.PopulateRelicEntries()`），各自以 `[HarmonyPrepare]` 自动适配对应游戏版本，在 `NeedsShopStamp(player)` 为真时直接替换 3 号槽位（`RelicEntries[2]`）且不额外从 `RelicGrabBag` 抽取/浪费真实商店遗物。
     - `ThingsShopStampCalcCostPatch`（`MerchantRelicEntry.CalcCost` Prefix）：锁定基础价 `_cost = 150` 屏蔽原版 `±15%` 随机浮动，同时完整保留 `Hook.ModifyMerchantPrice` 折扣链（会员卡/微笑面具等自然生效）。
     - `ThingsConsumedRelicAnimateGuardPatch`（`NRelicInventory.AnimateRelic` Prefix）：拦截原版 `NMerchantRelic.OnSuccessfulPurchase` 在 `AfterObtained()` 已立即移除自身时触发的 `_relicNodes.First(...)` `InvalidOperationException` 崩溃（双版通用）。

---

### 2.3 事件审查网页升级（`tools/EventReview/`）

- [`tools/EventReview/build_event_review.py`](../../tools/EventReview/build_event_review.py)：
  - 扩充 `fallback_keys` 检测集合（新增 `"TAKE_POTION"`、`"WARM_HANDS"`），准确折叠条件兜底项；
  - 修复 `LOCKED_PATTERNS` 误判缺陷：由 `suf in okey` 改为 `okey.endswith(suf)`，根治 `#59 月相石井` 正常选项 `AWAIT_FULL_MOON` 因包含 `_FULL` 子串被误标为锁定态的问题。
- 重建后静态产物：**`81` 事件、`459` 页面、`57` 衍生关联**（含新增《商铺印章》）。
- 本地服务 `http://127.0.0.1:8765/` 浏览器实机复验（`9/9` 项全通过）：**`0` 控制台错误、`0` 失败请求、`0` 破损图片（`#63` 页面 `84/84` 图像全部正常加载）**，用户已存 **`34 / 81`** 条审阅记录零丢失。

---

## 3. 衍生资源、改动文件清单与构建 / 探针验证明细

### 3.1 新增美术资产与源文件

- **《商铺印章》遗物 5 件套**（`100%` 原版无描边哑光干水粉，经 `scripts/build_relic_art.py` 打包）：
  - [`images/relics/things_shop_stamp.png`](../../images/relics/things_shop_stamp.png)（`256×256` RGBA）
  - [`images/relics/things_shop_stamp_packed.png`](../../images/relics/things_shop_stamp_packed.png)（`85×85` RGBA）
  - [`images/atlases/relic_outline_atlas.sprites/things_shop_stamp_outline.png`](../../images/atlases/relic_outline_atlas.sprites/things_shop_stamp_outline.png)
  - [`images/atlases/relic_atlas.sprites/things_shop_stamp.tres`](../../images/atlases/relic_atlas.sprites/things_shop_stamp.tres)
  - [`images/atlases/relic_outline_atlas.sprites/things_shop_stamp.tres`](../../images/atlases/relic_outline_atlas.sprites/things_shop_stamp.tres)
  - 源图与提示词归档：[`source_assets/relics/things_shop_stamp/`](../../source_assets/relics/things_shop_stamp/)
- **营火「盖章」按钮图标**：
  - [`images/ui/rest_site/option_things_stamp_book.png`](../../images/ui/rest_site/option_things_stamp_book.png)（`256×169` RGBA，原版撕边轮廓）

### 3.2 改动代码、本地化与探针文件

- **新增 C#（3 文件）**：
  - [`STS2_Things/Relics/ThingsShopStamp.cs`](../../STS2_Things/Relics/ThingsShopStamp.cs)
  - [`STS2_Things/RestSite/ThingsStampBookRestSiteOption.cs`](../../STS2_Things/RestSite/ThingsStampBookRestSiteOption.cs)
  - [`STS2_Things/Hooks/ThingsStampBookMerchantPatch.cs`](../../STS2_Things/Hooks/ThingsStampBookMerchantPatch.cs)
- **修改 C#（24 文件）**：
  - 核心/任务/附魔/注册（3）：[`STS2_Things/Cards/ThingsStampBookQuest.cs`](../../STS2_Things/Cards/ThingsStampBookQuest.cs)、[`STS2_Things/Enchantments/ThingsSunscorched.cs`](../../STS2_Things/Enchantments/ThingsSunscorched.cs)、[`STS2_Things/STS2_ThingsInit.cs`](../../STS2_Things/STS2_ThingsInit.cs)
  - 21 个事件（`#73` 为纯文案修改）：[`ThingsAbruptDeck.cs`](../../STS2_Things/Events/ThingsAbruptDeck.cs)、[`ThingsCrackedArmillary.cs`](../../STS2_Things/Events/ThingsCrackedArmillary.cs)、[`ThingsFadedMilestone.cs`](../../STS2_Things/Events/ThingsFadedMilestone.cs)、[`ThingsHalfStarryNight.cs`](../../STS2_Things/Events/ThingsHalfStarryNight.cs)、[`ThingsCorridorLantern.cs`](../../STS2_Things/Events/ThingsCorridorLantern.cs)、[`ThingsDraftyWindow.cs`](../../STS2_Things/Events/ThingsDraftyWindow.cs)、[`ThingsEclipsedSundial.cs`](../../STS2_Things/Events/ThingsEclipsedSundial.cs)、[`ThingsMisfiledCatalog.cs`](../../STS2_Things/Events/ThingsMisfiledCatalog.cs)、[`ThingsAstrolabeFork.cs`](../../STS2_Things/Events/ThingsAstrolabeFork.cs)、[`ThingsDawnDuskLine.cs`](../../STS2_Things/Events/ThingsDawnDuskLine.cs)、[`ThingsMoonphaseWell.cs`](../../STS2_Things/Events/ThingsMoonphaseWell.cs)、[`ThingsTwinLecterns.cs`](../../STS2_Things/Events/ThingsTwinLecterns.cs)、[`ThingsSunDriedMoonlight.cs`](../../STS2_Things/Events/ThingsSunDriedMoonlight.cs)、[`ThingsStampBookEvent.cs`](../../STS2_Things/Events/ThingsStampBookEvent.cs)、[`ThingsRotatingBindery.cs`](../../STS2_Things/Events/ThingsRotatingBindery.cs)、[`ThingsWeightlessScale.cs`](../../STS2_Things/Events/ThingsWeightlessScale.cs)、[`ThingsLuggageRack.cs`](../../STS2_Things/Events/ThingsLuggageRack.cs)、[`ThingsAfterHoursGalley.cs`](../../STS2_Things/Events/ThingsAfterHoursGalley.cs)、[`ThingsOpenSeaWindow.cs`](../../STS2_Things/Events/ThingsOpenSeaWindow.cs)、[`ThingsUnclaimedFreight.cs`](../../STS2_Things/Events/ThingsUnclaimedFreight.cs)、[`ThingsStarBlank.cs`](../../STS2_Things/Events/ThingsStarBlank.cs)
- **双语本地化（8 文件，`0` 键差）**：
  - `zhs`/`eng` [`events.json`](../../STS2_Things/localization/zhs/events.json)（`1,839 / 1,839`）、[`cards.json`](../../STS2_Things/localization/zhs/cards.json)（`134 / 134`）、[`relics.json`](../../STS2_Things/localization/zhs/relics.json)（`132 / 132`）、[`rest_site_ui.json`](../../STS2_Things/localization/zhs/rest_site_ui.json)（`11 / 11`）
- **审查网页与原生探针（3 文件）**：
  - [`tools/EventReview/build_event_review.py`](../../tools/EventReview/build_event_review.py)
  - [`tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs`](../../tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs)
  - [`tools/JourneyEventsProbe/DepthsProbeNode.cs`](../../tools/JourneyEventsProbe/DepthsProbeNode.cs)（新增 `#63` Order A 营火→商店 & Order B 商店→营火完整流程、价格锁 `150G`、即时消耗不占遗物栏、图标与本地化断言及 1080p 渲染）

### 3.3 双版本构建、静态校验与原生探针结果

| 验证项 | 目标版本 | 结果 | 关键指标 / 说明 |
| --- | --- | --- | --- |
| `sts2_localization_audit` | 双语 | **PASS** | `cards`/`relics`/`rest_site_ui` 零问题；`events.json` 仅存刻意留空的 `THINGS_VOLUNTEERS_BURDEN.ledger.SEPARATOR`；中英键数 `0` 差 |
| `scripts/build.ps1 -TargetVersion v111.1` | `v0.111.1` | **PASS (`0w/0e`)** | `STS2_Things.dll` (`8,050,688 B`, `SHA256 5D31D8DF...`)、`STS2_Things.pck` (`716,500,452 B`, `SHA256 BCBB155C...`)、`BaseLibBridge 0w/0e`、`verify_project.py PASS`、`verify_fmod.py PASS`、`verify_pck.gd PASS`、`SavedProperty` 49 类 `PASS`、Harmony `3.3.1.0 PASS` |
| `v0.115.0` Release 编译 + `HarmonyTargetProbe` | `v0.115.0` | **PASS (`0w/0e`*)** | 本次全部代码 `0w/0e`；`SavedProperty` 49 类 `PASS`、Harmony `3.3.1.0 PASS`（*注：工作区存在另一并发会话新增的未跟踪文件 `STS2_Things/Diagnostics/BugReportFeedbackInbox.cs` 第 58 行触发 `CA2255`，未触碰该无关文件，使用 `/p:NoWarn=CA2255` 编译验证） |
| `VakuuRemnantProbe` | `v0.111.1` / `v0.115.0` | **双版 PASS** | `v0.111.1`: **`1,393`** 断言；`v0.115.0`: **`1,394`** 断言（含 `#49 陡坡上的废牌堆` 单次奖励验证） |
| `JourneyEventsProbe` 全量逻辑 | `v0.111.1` / `v0.115.0` | **双版 PASS** | `v0.111.1`: **`4,291`** 断言；`v0.115.0`: **`4,291`** 断言（覆盖 `#50`–`#77` 全部机制及 `#63` 双顺序营火/商店/150G/通票/防崩守卫） |
| `JourneyEventsProbe` 原生 1080p 渲染 | `v0.111.1` | **PASS** | **`195`** 断言 + `51` 张 1080p 渲染图视觉复检通过（零截断/零越界） |
| 事件审查台 `http://127.0.0.1:8765/` | 本地服务 | **PASS** | `9/9` 项实机复验全绿、`0` 控制台错、`0` 破图、`34 / 81` 审阅记录完好 |
