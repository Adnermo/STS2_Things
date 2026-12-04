# 原版风味六大新事件与《海上信号楼》文案精修交付

本交付归档对照《杀戮尖塔 2》原版 57 个常规事件（`HoverTip` 优先、极简短选项、实体预滚预览、高风险收益博弈与联机协作）全新落地的 **6 项原版风味事件**（含第三章列车与长廊双变体商店遗物暗拍），以及《海上信号楼与扳道闸》选项文案的原版化精简、6 幅 `3440×1616` 原版硬切水粉事件插画、`v111.1`/`v114.0` 双版本零警告编译、**3,708** 项原生行为探针与 **10 张 Godot 4.5.1 实机 1080p 渲染验收**。

---

## 一、总览矩阵

| 事件类 / 中文名 | 英文名 | 投放池 | 联机模式 | 选项结构与核心机制 |
| --- | --- | --- | --- | --- |
| `ThingsDivingBell`<br>**《潜水钟》** | The Diving Bell | 第一幕 `Underdocks` 专属 | `IsShared => false` | **2 选 1 递进冒险**：`拉绳上浮`（`+40` 金币）vs `下潜一程`（`-6` 生命锁定实体预滚药水）→ 深度 1 再决断 `上浮` 或 `再潜深处`（`-10` 生命，打包带走 `40` 金币 + 药水 + 实体预滚普通/罕见遗物） |
| `ThingsOneItemCurio`<br>**《只卖一件的古董亭》** | One-Item Curio | 全幕通用共享池 | `IsShared => false` | **3 选 1 同构付费买断 1 件实体预滚稀有遗物**：`付钱买走`（`220` 金币）/ `以牌抵债`（移除 1 张预滚已升级牌）/ `砸碎玻璃`（免费拿走并获得原版 `愧疚` + `受伤` 诅咒，永不死锁） |
| `ThingsSunkenPostbox`<br>**《漂流邮筒》** | The Sunken Postbox | `Underdocks` + 第三幕 `AllTrainEvents` | **`IsShared => true`** | **2 选 1 联机/单人自适应**：多人投票 `互寄漂流瓶`（原生 `CardSelectCmd` + 房间级同步栅栏，全员同时选 1 张牌顺时针传给队友，跨职业收到自动升级）；单人 `投入换瓶`（移 1 非初始牌换实体预滚跨职业稀有升级牌）；保底 `顺走防水包`（`+50` 金币 + 1 随机战斗外药水） |
| `ThingsWeightlessScale`<br>**《失重石秤》** | The Weightless Scale | 第三幕 `Glory` + `Journey` 长廊 | `IsShared => false` | **2 选 1 费用结构博弈**：`压沉左盘`（`-10` 最大生命 + 加入原版 `愚行` 诅咒 → 升级牌库全部耗能 `≥ 2` 的牌）vs `托起右盘`（随机为至多 `2` 张牌附魔原版 `迅速 2`） |
| `ThingsTrainAuction`<br>**《头等车厢暗拍》** | First-Class Silent Auction | 第三幕 `AllTrainEvents` 专属 | `IsShared => false` | 继承 `ThingsAuctionEventBase`；展出 1 件实体 `RelicRarity.Shop` 商店遗物，与礼帽乘客多轮举牌竞拍，`15g` 低门槛起拍、阶梯递增至封顶 `285g`、期望成交价 `138.47g`（显著优惠于商店 `200g`）、随时离场 `0g` 损失 |
| `ThingsCorridorAuction`<br>**《拱廊午夜竞拍》** | Midnight Arcade Auction | 第三幕 `Journey` 长廊专属 | `IsShared => false` | 继承 `ThingsAuctionEventBase`；独立石廊白瓷面具收藏家文案与独立哥特石廊插画，同款 `RelicRarity.Shop` 商店遗物动态竞拍博弈 |
| `ThingsSeaSignalSwitchbox`<br>**《海上信号楼与扳道闸》** | The Sea-Signal Switchbox | 第三幕 `AllTrainEvents` 专属（已有事件） | `IsShared => true` | 精简三闸选项文案：删除冗余括号长句遗物说明，严格对齐原版 `HoverTip` 悬停展示风格 |

> [!NOTE]
> `ThingsJourney.AllTrainEvents` 已由 **8** 项扩容至 **10** 项（新增 `ThingsSunkenPostbox`、`ThingsTrainAuction`）；全部 6 项新事件均已接入 `ThingsModConfig`（12 项开关与权重键）、`EventSelectionPolicy`、`ThingsSettingsCatalog` 以及中英双语本地化表（`zhs/events.json` & `eng/events.json`）。

---

## 二、实机 `NEventLayout` 全界面展示（Godot 4.5.1 · 1920×1080）

### 2.1 《潜水钟》（深度 0 & 深度 1）与《只卖一件的古董亭》

````carousel
![潜水钟 · 初始页（深度 0）](../previews/events_vanilla_batch_20261204/diving-bell-initial-zhs.png)
<!-- slide -->
![潜水钟 · 深度 1（预览具体遗物并决断是否继续下潜）](../previews/events_vanilla_batch_20261204/diving-bell-depth1-zhs.png)
<!-- slide -->
![只卖一件的古董亭 · 初始页（三路同构买断单件稀有遗物）](../previews/events_vanilla_batch_20261204/one-item-curio-initial-zhs.png)
````

### 2.2 《漂流邮筒》（单人模式 & 双人联机共享投票）与《失重石秤》

````carousel
![漂流邮筒 · 单人模式（投入换瓶换取实体预滚跨职业稀有升级牌）](../previews/events_vanilla_batch_20261204/sunken-postbox-solo-zhs.png)
<!-- slide -->
![漂流邮筒 · 双人联机模式（原生共享事件横幅 + 顺时针互寄漂流瓶）](../previews/events_vanilla_batch_20261204/sunken-postbox-coop-zhs.png)
<!-- slide -->
![失重石秤 · 初始页（压沉左盘得愚行并升级全≥2费牌 vs 托起右盘迅速2附魔）](../previews/events_vanilla_batch_20261204/weightless-scale-initial-zhs.png)
````

### 2.3 双变体商店遗物拍卖：《头等车厢暗拍》与《拱廊午夜竞拍》

````carousel
![头等车厢暗拍 · 初始页（星海沙龙礼帽乘客竞拍商店遗物）](../previews/events_vanilla_batch_20261204/train-auction-initial-zhs.png)
<!-- slide -->
![头等车厢暗拍 · 竞拍加价页（对手加价至 30g，玩家选择 45g 跟进或零损离场）](../previews/events_vanilla_batch_20261204/train-auction-bidding-zhs.png)
<!-- slide -->
![拱廊午夜竞拍 · 初始页（哥特石廊白瓷半面具收藏家独立场景与独立文案）](../previews/events_vanilla_batch_20261204/corridor-auction-initial-zhs.png)
````

### 2.4 《海上信号楼与扳道闸》原版化文案精修对比

![海上信号楼与扳道闸 · 精修后三选项单行极简原版排版](../previews/events_vanilla_batch_20261204/switchbox-trimmed-initial-zhs.png)

---

## 三、双变体商店遗物拍卖数学曲线（`ThingsAuctionEventBase`）

- **展品来源**：严格抽取原生 `RelicRarity.Shop` 商店专属遗物池（跳过已持有遗物；仅在商店池耗尽产出 `Circlet` 时安全降级至可进商店的 `Uncommon` 池）。
- **入场条件**：`runState.Act is ThingsJourney` 且至少 1 名存活玩家持有 `≥ 15` 金币；两项事件均为 `IsShared => false`（每位玩家独立开拍）。
- **原版基线**：原版 `RelicRarity.Shop` 的 `MerchantCost = 200g`（商店 ±15% 波动区间 `170–230g`）。
- **竞拍参数**：超低起拍价 `StartingBid = 15g`，双方单次举牌阶梯加价（`+15 / +20 / +25 / +25 / +25 / +25g`），上限 `MaxRivalRaises = 6` 轮（封顶 `MaxBid = 285g`）；落锤前选择离场 **不扣任何金币**。

| 轮次 | 玩家出价 | 对手继续加价概率 | 本轮落锤（成交）概率 | 累计成交概率 | 对手反加价 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Round 0 | `15g` | `88%` | **12.00%**（天胡捡漏价） | `12.00%` | `30g`（`+15`） |
| Round 1 | `45g` | `85%` | **13.20%** | `25.20%` | `65g`（`+20`） |
| Round 2 | `85g` | `80%` | **14.96%** | `40.16%` | `110g`（`+25`） |
| Round 3 | `135g` | `72%` | **16.76%** | `56.92%` | `160g`（`+25`） |
| Round 4 | `185g` | `56%` | **18.96%** | **`75.87%`**（≤ 商店均价） | `210g`（`+25`） |
| Round 5 | `235g` | `30%` | **16.89%** | `92.76%` | `260g`（`+25`） |
| Round 6 | `285g` | `0%`（封顶） | `7.24%` | `100.00%` | — |

- **全程跟拍期望成交价**：**`138.47g`**（约原版商店 `200g` 的 7 折，平均举牌 `3.97` 次）；**75.87%** 概率不高于 `185g` 成交，**56.92%** 概率不高于 `135g` 捡漏，**12.00%** 概率首轮 **`15g`** 直接带走；若被抬价超出心理预算可随时 `0g` 止损离场。

---

## 四、6 幅原版硬切水粉事件插画质检总表（`3440×1616` RGBA）

全部 6 幅事件插画均采用原生无黑线硬切水粉（Lineless Angular Gouache）绘制，严格执行 `sts2-event-art` 前景剪影自然消隐与 `1920×1080` `DefaultEventLayout` UI 安全区零侵入规范（`x >= 48.6%` 区域 `ui_leak = 0.0%`）：

![六幅原版风味新事件插画安全区与构图总览（contact_zones_6pack）](../previews/events_vanilla_batch_20261204/contact_zones_6pack.jpg)

| 资产文件 (`images/events/`) | 对应事件 | 主体重心 `cx` | 主体右缘 `x_right` | `FullSol` | `16:9Act` | UI 区渗入 `ui_leak` |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `things_diving_bell.png` | 《潜水钟》 | `30.87%` | `46.05%` | `89.59%` | `16.59%` | **`0.0%`** |
| `things_one_item_curio.png` | 《只卖一件的古董亭》 | `30.79%` | `45.78%` | `89.36%` | `17.06%` | **`0.0%`** |
| `things_sunken_postbox.png` | 《漂流邮筒》 | `30.86%` | `45.09%` | `86.90%` | `20.66%` | **`0.0%`** |
| `things_weightless_scale.png` | 《失重石秤》 | `30.81%` | `46.28%` | `88.36%` | `18.66%` | **`0.0%`** |
| `things_train_auction.png` | 《头等车厢暗拍》 | `30.80%` | `46.25%` | `89.06%` | `17.53%` | **`0.0%`** |
| `things_corridor_auction.png` | 《拱廊午夜竞拍》 | `30.84%` | `44.53%` | `87.80%` | `19.55%` | **`0.0%`** |

---

## 五、关键实现文件与验证矩阵

- **新增 C# 源码（零 `#if` 条件编译，原生跨 `v111.1` & `v114.0`）**：
  - `STS2_Things/Events/ThingsDivingBell.cs`
  - `STS2_Things/Events/ThingsOneItemCurio.cs`
  - `STS2_Things/Events/ThingsSunkenPostbox.cs`
  - `STS2_Things/Events/ThingsWeightlessScale.cs`
  - `STS2_Things/Events/ThingsAuctionEventBase.cs`
  - `STS2_Things/Events/ThingsTrainAuction.cs`
  - `STS2_Things/Events/ThingsCorridorAuction.cs`
- **接入、配置、本地化与打包源资产**：
  - `STS2_Things/Acts/ThingsJourney.cs`、`Hooks/ActEventCatalogPatches.cs`、`Hooks/EventSelectionPolicy.cs`、`Config/ThingsModConfig.cs`、`Config/ThingsSettingsCatalog.cs`
  - `STS2_Things/localization/zhs/events.json` & `STS2_Things/localization/eng/events.json`
  - `source_assets/events_vanilla_batch_20261204/pack_assets.py` & `manifest.json`
  - `tools/JourneyEventsProbe/DepthsProbeNode.cs` & `scripts/test-journey-events.ps1`（新增 `-RenderVanillaBatch`）

| 验证项 | 命令 / 场景 | 结果 |
| --- | --- | --- |
| **`v111.1` Release 编译** | `dotnet build STS2_Things.csproj -c Release -p:TargetGameVersion=v111.1` | **0 警告 / 0 错误** |
| **`v114.0` Release 编译** | `dotnet build STS2_Things.csproj -c Release -p:TargetGameVersion=v114.0` | **0 警告 / 0 错误** |
| **Godot 4.5.1 资源导入与 PCK 导出** | `godot --headless --import` + `--export-pack 'STS2 PCK' build/v114.0/STS2_Things.pck` | **EXIT 0 (`[ DONE ] savepack`)** |
| **源码/资源/本地化全景审计** | `python scripts/verify_project.py` | **`STS2_Things source audit: PASS`** |
| **原生全事件行为回归探针** | `scripts/test-journey-events.ps1 -TargetVersion v114.0`（含 6 项新事件全分支与双人联机漂流邮筒交换栅栏） | **PASS（3,708 项断言全绿）** |
| **Godot 4.5.1 实机 1080p 渲染验收** | `scripts/test-journey-events.ps1 -TargetVersion v114.0 -RenderVanillaBatch` | **PASS（42 项渲染断言，10 张实机截图全量人工像素复检无遮挡/无截断/无占位符泄漏）** |
