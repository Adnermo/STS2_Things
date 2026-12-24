# 全量非工厂 Buff（129 项）与卡牌（68 张）双阶段原版文风精修及 C# 奥卡姆归约候选清单交付报告

- **交付日期**：2026-12-25
- **采用规范**：[docs/power-card-writing-guidelines.md](../power-card-writing-guidelines.md)（`v0.115.0` 双阶段 `9.04 NEAR_PERFECT` 终版：**Pass 1 创作脑 + Pass 2 独立冷眼红笔审校暨四级准入闸门**）
- **改动文件（严格纯本地化 4 文件）**：
  - [`STS2_Things/localization/eng/powers.json`](../../STS2_Things/localization/eng/powers.json)（改动 `262` 键，全表 `583` 键零增删）
  - [`STS2_Things/localization/zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json)（改动 `272` 键，全表 `583` 键零增删）
  - [`STS2_Things/localization/eng/cards.json`](../../STS2_Things/localization/eng/cards.json)（改动 `50` 键，全表 `149` 键零增删）
  - [`STS2_Things/localization/zhs/cards.json`](../../STS2_Things/localization/zhs/cards.json)（改动 `50` 键，全表 `149` 键零增删）
- **严格隔离与冻结声明**：
  - **24 个构装工厂专属 Buff + 6 张构装工厂专属卡牌**（`THINGS_CALCULATE_*`、`THINGS_EXTRAVAGANCE`、`THINGS_FORGE_OVERCLOCK`、`THINGS_WANDERLUST` 及全部构装工厂怪物/核心/球类 Buff）**逐字节零改动**；
  - **全部 `.title` 与 `*Title` 键**逐字节锁定零改动；
  - **零 C# 代码改动、未动 `dist/` 与 Steam `mods/`**；全部文本 100% 忠于现行 C# 实装机制与动态变量合同（所有涉及机制归约或移除冗余 Key 的条目收归第四节「C# 奥卡姆/HUD 归约候选清单」待审批）。

---

## 一、 全量前后定量对比与构建验收

将全量 `129` 个非工厂 Buff 与 `68` 张非工厂卡牌拆为 **6 片（`P1–P4` + `C1–C2`）**，执行 **6 路并发 Pass 1 双语精修 + 6 路独立零上下文 Pass 2 冷眼红笔终审（共 12 次子代理闭环）**，随后经全量自动化硬门槛体检、`verify_project.py`、双版本 Release 构建与 PCK 挂载核验：

| 验收指标 | 改造前（Before） | 改造后（After） | 说明 |
| :--- | :---: | :---: | :--- |
| **总硬门槛报错（22 项引擎/词表/格式门禁）** | **`196`** | **`0`** | 全量 `197` 项 / `1,214` 条双语文本清零 |
| **实际精修范围** | — | **`104/129` Buff + `50/68` 卡牌** | `25` 个原已洁净/隐藏 Buff 与 `18` 张洁净卡牌零无效扰动 |
| **双语更新键数** | — | **ENG `312` 键 / ZHS `322` 键** | 共 `634` 条文本精修；全键集 100% 等价无增删 |
| **说明性括号（Buff / 卡牌）** | `64` / `5` | **`0` / `0`** | 卡牌保留合法 `{InCombat:\n(...)|}`，剔除侵蚀 `(2)/(3)` 与调试读数括号 |
| **禁用标点（分号 / 冒号 / 感叹号）** | `11` / `2` / `8` | **`0` / `0` / `0`** | 清除 `[gold]Brake![/gold]`、分号长句与阶段冒号 |
| **非法 BBCode（Buff `[green]`/`[red]`；卡牌 `[blue]`）** | `2` / `0` | **`0` / `0`** | 恢复 Buff 纯 `[gold]`+`[blue]`、卡牌纯 `[gold]` 域隔离 |
| **官中硬伤（敌人 `自身` / `减益` / 错侵蚀 / 字面 `临时`力量）** | `4` / `1` / `3` / `2` | **`0` / `0` / `0` / `0`** | 全量统一 `这个生物`/`[gold]{OwnerName}[/gold]`、`负面效果`、`被侵蚀为`/`将你[gold]手牌[/gold]中的……牌侵蚀为`、`在该/本回合结束前` |
| **C# 护栏与任务牌废话（`移除这张牌` / `不致死` / `无法打断`）** | `4` / `1` / 多处 | **`0` / `0` / `0`** | 剔除所有零决策增值底层护栏与招式名剧透 |
| **静态与双版构建核验** | — | **全绿（`0w/0e`）** | `verify_project.py: PASS`（含 `THINGS_QUIRK_POWER` 正则合同）；`v115.0` Release `0w/0e`（`BD19E326...`）+ `v111.1` Release `0w/0e`（`3205A1B1...`）+ 共享同 SHA256 PCK（`78B7BB00...`）+ `PCK runtime asset contract: PASS` + `SavedProperty (61 types)` + `Harmony (3.3.1.0)`（仅构建与静态/PCK 校验，未启实机客户端） |

---

## 二、 Pass 2 冷眼红笔拦截的高危缺陷实录

双阶段分离架构（Pass 1 创作脑 → 独立零上下文 Pass 2 红笔审校 + `STS2-V115.0` 引擎源码校验）直接拦截了多起单阶段极易漏过的运行时与机制硬伤：

1. **拦截 SmartFormat 运行时崩溃（`CardModel` 无内置 `IsMultiplayer`）**：核查 `STS2-V115.0/src/MegaCrit.Sts2.Core.Models/CardModel.cs:1560-1572` 证实 `IsMultiplayer` 仅内置于 `PowerModel`/`EventOption`/`AbstractIntent`，**并不注入 `CardModel.Description`**；Pass 2 立即清除了 `THINGS_VAKUU_FEED_VAKUU` 与 `THINGS_VAKUU_LEND_ENERGY` 中 Pass 1 尝试引入的 `{IsMultiplayer:...}` 分支，杜绝联机/单人读卡崩溃。
2. **拦截机制因果倒置与主语错位**：
   - `THINGS_NIGHTWATCH_POWER`：纠正 Pass 1 把“熄灭的壁灯提供力量”误写成“剩余亮着的壁灯提供力量”；
   - `THINGS_SOLAR_DOMINION_POWER`：纠正 Pass 1 把“此光环在星夜期间休眠”误写成“这个生物在星夜期间休眠”；
   - `THINGS_ABYSSAL_TIDE_LOCK_POWER` / `THINGS_CAVE_GOD_MAGMA_SEAL_POWER`：合并两句避免“下回合解除锁血并觉醒”脱离 50% 血量前提读作首回合无条件触发；
   - `THINGS_FLOWING_SCRIBBLES_POWER`：重排 ENG/ZHS 语序消除“每张涂鸦牌都加力量”的歧义（实际为每回合加 1 次力量、每张加格挡）；
   - `THINGS_CAVE_MAW_APPETITE_POWER`：修复多人分支丢弃人均力量上限逻辑；
   - `THINGS_PRISM_REFRACTION_POWER`：将联机下歧义的 `a random ally`/`一名随机队友` 明确为 `another random enemy`/`另一名随机敌人`；
   - `THINGS_BASTION_SEAL_POWER`：对照 `ShouldClearBlock` 修正为“插栓期间保留所有格挡”，而非仅保留入场 12 点；
   - `THINGS_ORIGIN_GAIN_ENERGY_POWER` & `THINGS_LAMENT_SORROW_POWER`：从 Pass 1 放行稿中抓出悬垂修饰 `When killed, ALL players...` 与漏写多人对象 `对你`。
3. **锁定原版 `v0.115.0` 官中量词**：对照官方 `TEMPORARY_THORNS_POWER` / `ABRASIVE` / `CHO_BARBS`，统一纠正 `THINGS_ABYSSAL_TEMP_THORNS_POWER` 与 `THINGS_VAKUU_THORNED_DECK` 为 **`点[gold]荆棘[/gold]`**（杜绝 `层[gold]荆棘[/gold]`）。

---

## 三、 代表性前后对照精选

| 条目 | 改造前（旧 ZHS / 关键旧伤） | 改造后（新 ENG & ZHS，100% 忠于现行 C#） |
| :--- | :--- | :--- |
| **`THINGS_CELESTIAL_CYCLE_POWER`**<br>（日月明 · 天象更迭） | `生命降至[blue]0[/blue]时不结束战斗，立即沉落并在下回合召唤[gold]杰作 #A0002 日[/gold]。`（剧透二阶段名号与底层防结束战斗护栏） | **ENG**: `When this creature falls, another will rise...`<br>**ZHS**: `这个生物陨落时，另一轮天象将会升起……`（对齐原版一级弱提示） |
| **`THINGS_RIPE_JAXFRUIT_POWER`**<br>（熟透的贾克斯果） | `枝头已结满丰硕的贾克斯果（不可震落）。下回合……回复[green]{HealAmount}[/green]点生命……`（非法 `[green]`、括号废话、散文腔） | **ENG**: `Next turn, [gold]{OwnerName}[/gold] heals [blue]{HealAmount}[/blue] HP and gains [blue]{StrengthAmount}[/blue] [gold]Strength[/gold].`<br>**ZHS**: `下回合，[gold]{OwnerName}[/gold]回复[blue]{HealAmount}[/blue]点生命并获得[blue]{StrengthAmount}[/blue]点[gold]力量[/gold]。` |
| **`THINGS_SYZYGY_CORONA_POWER`**<br>（日月明 · 合朔蚀冠） | `至多叠加至[blue]3[/blue]层，每层使[gold]钻石环[/gold]每击增加……使你的……[gold]手牌[/gold]被侵蚀为……自身获得……`（招式剧透、非法 `使……被侵蚀为`、`自身`、无主语） | **ENG**: `Each turn, [gold]{OwnerName}[/gold] Afflicts [blue]{MeltCount}[/blue] {MeltCount:plural:card\|cards} in your [gold]Hand[/gold] with [gold]Smoldering[/gold].\nFor each one [gold]Exhausted[/gold], it gains [blue]{MeltBlock}[/blue] [gold]Block[/gold] next turn and [blue]1[/blue] stack, up to [blue]3[/blue].\nIts burst attack deals [blue]{DamagePerStack}[/blue] additional damage per hit for each stack.`<br>**ZHS**: `每回合，[gold]{OwnerName}[/gold]将你[gold]手牌[/gold]中的[blue]{MeltCount}[/blue]张牌侵蚀为[gold]燃蚀[/gold]。\n每[gold]消耗[/gold][blue]1[/blue]张，它下回合获得[blue]{MeltBlock}[/blue]点[gold]格挡[/gold]并增加[blue]1[/blue]层，至多叠加[blue]3[/blue]层。\n每层使它的爆发攻击每击增加[blue]{DamagePerStack}[/blue]点伤害。` *(已列入 P0 C# 奥卡姆归约清单)* |
| **`THINGS_SOLAR_ECLIPSE_POWER`**<br>（日月明 · 蚀日） | `蓄蚀[blue]{ChargePct}%[/blue]。受到的攻击伤害增加[blue]{DamagePct}%[/blue]且无法打断。满[blue]100%[/blue]时……`（无主语、`无法打断`、括号） | **ENG**: `[gold]{OwnerName}[/gold] is at [blue]{ChargePct}%[/blue] charge and receives [blue]{DamagePct}%[/blue] more damage from Attacks while charging. At [blue]100%[/blue], it gains [gold]Strength[/gold] and [gold]Eclipse Crown[/gold], then resets next turn.`<br>**ZHS**: `[gold]{OwnerName}[/gold]当前蓄蚀进度为[blue]{ChargePct}%[/blue]，蓄蚀期间从攻击牌中受到的伤害增加[blue]{DamagePct}%[/blue]。蓄满[blue]100%[/blue]时，它获得[gold]力量[/gold]和[gold]食冕[/gold]，并在下回合重置。` *(已列入 P0 C# 奥卡姆归约清单)* |
| **`THINGS_TIMEWARP_CLOCK_POWER`**<br>（深处 · 时空之钟） | `当前[gold]{ClockTime}[/gold]（第[blue]{DayCount}[/blue]日，余…）…且不结束你的回合，自身负面效果减半（[gold]灾厄[/gold]除外）`（括号堆砌、C# 护栏） | **ENG**: `{CardsPerHour:plural:Whenever a card is played\|Every [blue]{}[/blue] cards played}, [gold]{OwnerName}[/gold]'s dial advances [blue]1[/blue] hour, with [blue]{HoursRemaining}[/blue] {HoursRemaining:plural:hour\|hours} remaining.\nAt [blue]24[/blue] hours, it resets, halves its debuffs, gains [blue]{StrengthGain}[/blue] [gold]Strength[/gold] and [blue]{BlockGain}[/blue] [gold]Block[/gold], and adds [blue]{StatusCount}[/blue] [gold]Dazed[/gold] into your [gold]Discard Pile[/gold].`<br>**ZHS**: `{CardsPerHour:choose(1):每打出一张牌\|每打出[blue]{}[/blue]张牌}，[gold]{OwnerName}[/gold]的指针前进[blue]1[/blue]小时，当前还剩[blue]{HoursRemaining}[/blue]小时。\n走满[blue]24[/blue]小时时，它重置指针并使负面效果减半，获得[blue]{StrengthGain}[/blue]点[gold]力量[/gold]和[blue]{BlockGain}[/blue]点[gold]格挡[/gold]，并将[blue]{StatusCount}[/blue]张[gold]晕眩[/gold]加入你的[gold]弃牌堆[/gold]。` |
| **`THINGS_TRAIN_SPEED_POWER`**<br>（旅途 · 车速） | `……发动[gold]急刹[/gold]……随后归[blue]0[/blue]……`（括号、招式剧透 `[gold]Brake![/gold]`、`归0`、漏随机弃牌） | **ENG**: `[gold]{OwnerName}[/gold] is at gear [blue]{Gear}[/blue] of [blue]{MaxGear}[/blue] and rises [blue]1[/blue] gear {CardsPerGear:plural:whenever a card is played\|every [blue]{}[/blue] cards played}, with [blue]{CardsRemaining}[/blue] {CardsRemaining:plural:card\|cards} remaining.\nAt gear [blue]3[/blue] or higher, you draw [blue]1[/blue] additional card each turn.\nAt max gear, you discard [blue]{RedlineDiscard}[/blue] random {RedlineDiscard:plural:card\|cards} and it brakes, gaining [blue]1[/blue] [gold]Strength[/gold] and [blue]1[/blue] [gold]Vulnerable[/gold], then resetting to [blue]0[/blue].`<br>**ZHS**: `[gold]{OwnerName}[/gold]当前为[blue]{Gear}[/blue]档，上限[blue]{MaxGear}[/blue]档，{CardsPerGear:choose(1):每打出一张牌\|每打出[blue]{}[/blue]张牌}提升[blue]1[/blue]档，当前还差[blue]{CardsRemaining}[/blue]张。\n达到[blue]3[/blue]档或更高时，你每回合额外抽[blue]1[/blue]张牌。\n满档时，你随机丢弃[blue]{RedlineDiscard}[/blue]张牌，它会紧急制动，获得[blue]1[/blue]点[gold]力量[/gold]和[blue]1[/blue]层[gold]易伤[/gold]，随后重置为[blue]0[/blue]。` |
| **`THINGS_STAMP_BOOK_QUEST`**<br>（旅途 · 错印的集章册） | `……使用[gold]盖章[/gold]……（{ShopStampCost}[gold]金币[/gold]）……集齐两章（{Stamps}/{Target}）。集齐后……并移除这张牌。`（假金标、括号、任务牌“移除这张牌”） | **ENG**: `Stamp this at a [gold]Rest Site[/gold] and buy Merchant's Stamp for {ShopStampCost:diff()} [gold]Gold[/gold] at a [gold]Shop[/gold] to obtain [gold]Gilded All-Line Pass[/gold].\nYou have collected {Stamps:diff()}/{Target:diff()} stamps.`<br>**ZHS**: `在[gold]休息处[/gold]盖章，并在[gold]商店[/gold]花费{ShopStampCost:diff()}[gold]金币[/gold]购买商铺印章，集齐后获得[gold]金边通票[/gold]。\n当前已收集{Stamps:diff()}/{Target:diff()}枚印章。` |
| **`THINGS_TIDAL_DRENCH_CARD`**<br>（日月明 · 潮汐浸没） | `使你[gold]手牌[/gold]中1张随机牌[gold]冻结[/gold]（2）。……如果这张牌仍在……`（非法侵蚀句式与 `(2)` 尾巴） | **ENG**: `Afflict a random card in your [gold]Hand[/gold] with [gold]Frozen[/gold].\nAt the end of your turn, if this is in your [gold]Hand[/gold], gain {FrailPower:diff()} [gold]Frail[/gold] and [gold]Exhaust[/gold] this card.`<br>**ZHS**: `将你[gold]手牌[/gold]中的1张随机牌侵蚀为[gold]冻结[/gold]。\n在你的回合结束时，如果这张牌在你的[gold]手牌[/gold]中，你获得{FrailPower:diff()}层[gold]脆弱[/gold]并将其[gold]消耗[/gold]。` |
| **`THINGS_GENE_REPROGRAMMING`**<br>（故障机器人 · 基因重编程） | 中文 3 处硬折行、`{IfUpgraded:show:已升级的\n\|}` 错位、`免费的普通牌` | **ENG**: `[gold]Transform[/gold] all Status cards in your [gold]Hand[/gold], [gold]Draw Pile[/gold], and [gold]Discard Pile[/gold] into random{IfUpgraded:show: [gold]Upgraded[/gold]} Common cards.\nThey're free to play and gain [gold]Exhaust[/gold].`<br>**ZHS**: `将你[gold]手牌[/gold]、[gold]抽牌堆[/gold]和[gold]弃牌堆[/gold]中的所有状态牌[gold]变化[/gold]为随机{IfUpgraded:show:[gold]升级过[/gold]的}普通牌。\n它们可以免费打出并获得[gold]消耗[/gold]。` |
| **`THINGS_VAKUU_SCORCHED_SURGE`**<br>（瓦库鬼手 · 灼热涌流） | `……在本回合获得……若本回合排入了攻击指令……`（重复 `本回合`、工程词 `排入了攻击指令`） | **ENG**: `The Hand gains {TempStrengthGain:diff()} [gold]Strength[/gold] until the end of this turn.\nAfter the Hand acts this turn, if it prepared an Attack, it loses {StrengthLoss:diff()} [gold]Strength[/gold]. Otherwise, it gains {IdleStrengthGain:diff()} [gold]Strength[/gold].`<br>**ZHS**: `使鬼手在本回合结束前获得{TempStrengthGain:diff()}点[gold]力量[/gold]。\n鬼手本回合行动后，如果准备了攻击，它失去{StrengthLoss:diff()}点[gold]力量[/gold]。否则，它获得{IdleStrengthGain:diff()}点[gold]力量[/gold]。` |

---

## 四、 C# 奥卡姆归约与 HUD / 冗余 Key 重构候选清单（共 `70` 项，供你拍板后分批动代码）

> 本次严格未动任何 C# 代码；下表按收益高低整理了全部 `70` 项在 12 路盲审中识别出的 C# 层面减法机会，方便你按优先级逐项批复。

### P0 · 高价值概念奥卡姆归约（`REFACTOR_OCCAM` — 11 项）

| 优先级 | 条目 ID | 现行 C# 症结 | 建议 C# 归约方案 |
| :---: | :--- | :--- | :--- |
| **高** | `THINGS_SYZYGY_CORONA_POWER`（合朔蚀冠） | 自造 `1..3` 叠层专招增伤公式（仅加给钻石环每击 `+4/+5` 伤） | 删去私有叠层与专招改伤钩子；改为每消耗 1 张燃蚀牌，下回合获得 `[blue]{MeltBlock}[/blue]` 格挡并在该回合结束前获得 `[blue]{StrengthGain}[/blue]` 点 `[gold]力量[/gold]` |
| **高** | `THINGS_SOLAR_ECLIPSE_POWER`（蚀日） | 私有 `_eclipseBonusStrength`（日食力量）+ 吐余光手写清力量脚本 + `totalityDescription` 冗余键 | 蓄满 100% 时直接施加原生 `+2` `[gold]力量[/gold]` + 回合限定 `[gold]力量[/gold]`（`until the end of its turn`）与 `[gold]食冕[/gold]`，删去 `totalityDescription` 与专招清理脚本 |
| **高** | `THINGS_SOLAR_CORONA_POWER`（日冕） | 自造 `1..3` 层仅增伤 `Zenith Blaze` 每击 `+4/+5`，无玩家反制交互 | 方案 A（`REJECT_HUD`）：把蓄热增伤收入 `ThingsSunCelestial`（意图已直显伤害）；方案 B：归约为爆发回合的回合限定 `[gold]力量[/gold]` |
| **高** | `THINGS_LUNAR_TIDE_POWER`（潮汐） | 自造专招每击 `+3` 伤叠层公式（仅加给血月） | 归约为血月回合直接获得回合限定 `[gold]力量[/gold]` 或标准力量缩放 |
| **中** | `THINGS_SIGNAL_VIOLATION_POWER`（违规信号） | 单独叠层 Buff（至多 4 层，每层本回合 `+4/+5` 伤，回合末清空）完全复刻回合限定力量 | 删除该独立 Power，由 `ThingsRedSignalPower` 直接给予有上限的回合限定 `[gold]力量[/gold]` |
| **中** | `THINGS_NIGHTWATCH_POWER`（守夜） | 3 个额外阶段键 + 私有 `NightStrength` 绑定 `Blind Thrash` 招式 | 收敛为单一 `smartDescription` 并改用原生力量或状态机管理 |
| **中** | `THINGS_ARMOR_SIPHON_POWER`（护甲虹吸） | 绑定 `Plated Slam` 专招增伤与失甲比例，并多维护 `toughSmartDescription` | 能力本身只保留“保留并夺取剩余格挡”核心规则，失甲比例收归怪物招式实现 |
| **中** | `THINGS_CAVE_MAW_APPETITE_POWER`（食欲） | 未用 `BlockCardCap` + 多人“按人均获得力量”导致描述分支复杂 | 清理未用变量；评估将多人力量规则简化为直接按上限缩放以去除 `{IsMultiplayer}` 分支 |
| **中** | `THINGS_COAL_FIRED_SKEWER` / `THINGS_COASTAL_OYSTERS` / `THINGS_COMPUTE_REALLOCATION`（3 张牌） | 分别自建独立 1 回合临时属性 Power（`SkewerSpice`/`OysterAgility`/`ComputeReallocation`） | 核查复用原版 `TemporaryStrengthPower` 及统一原生 1 回合临时敏捷/集中机制的可行性 |

### P1 · 可见/隐藏 HUD 存在性清理（`REJECT_HUD` & 隐藏状态载体 — 12 项）

- **建议直接从可见 HUD 移除（`2` 项）**：
  1. `THINGS_RIPE_JAXFRUIT_POWER`（熟透的贾克斯果）：零战斗钩子、不可打断的 1 回合过场状态壳，下回合回血+力量已由怪物意图与 Spine 视觉直接呈现，建议收入 `ThingsSnappingJaxtree` 并删去可见 Buff；
  2. `THINGS_ARSONIST_PYRO_POWER`（引火预告）：零数值/交互钩子的下回合出招预告壳（且删 `(3)` 尾巴后 `Ticks` 变量废弃），与怪物意图重叠，建议移除可见 Buff。
- **无条件隐藏 `IsVisibleInternal => false` 内部载体（`10` 项，原版 `v0.115.0` 为 0 次）**：
  - 全工程零引用可待旧存档窗口期后删除：`THINGS_ABYSSAL_SURGE_POWER`；
  - 纯内部事件/AI 调度壳可迁回 `MonsterModel`：`THINGS_BOWLBUG_SEQUENCE_POWER`、`THINGS_CAVE_GOD_PENDING_TRIAL_POWER`、`THINGS_GRAVETIDE_MINION_POWER`（可改原生 `MinionPower`）、`THINGS_LEECH_INFESTATION_POWER`、`THINGS_SHIFTY_PARTNERS_POWER`；
  - 联机校验和状态载体（如受联机快照强约束可保留隐藏，仅作架构备忘）：`THINGS_LEGACY_PROGRESS_POWER`、`THINGS_RADIO_RECEPTION_STATE_POWER`、`THINGS_REVERSE_SURGE_POWER`、`THINGS_SPONGE_DAMAGE_PROGRESS_POWER`（另 `THINGS_ROCK_CRAWL_STATE_POWER` 兼在 `powers.json` 挂了 `intentDescription`）。

### P2 · 多余本地化自定义 Key 收拢（`REDUNDANT_EXTRA_KEYS` — 35 项）

- **高冗余大户（每项含 4–8 个额外键，可大幅瘦身 `powers.json`）**：
  - `THINGS_FLOWING_SCRIBBLES_POWER`（8 个画风描述键，部分与独立画风 Power / 侵蚀 HoverTip 重复）；
  - `THINGS_VAKUU_PROXY_POWER`（8 个额外键，其中 7 个是按钮/快捷键 UI 文案，建议迁出 `powers.json`）；
  - `THINGS_TOWER_PIVOT_POWER`（6 个额外键含 2 个 `combo*IntentDescription`）；
  - `THINGS_RADIO_RECEPTION_POWER`（4 个复读 `smartDescription` 的自定义 HoverTip 键 + 11 个遥测变量）；
  - `THINGS_REVERSE_CURRENT_POWER`（4 个自定义 HoverTip 键：`Reflux` 应走原生 `FromAffliction<T>`，`Surging Flow` 为怪物招式名不应作能力 HoverTip）。
- **中等状态拆分键（可通过条件变量或直接复用 `smartDescription` 合并，30 项）**：
  `THINGS_CELESTIAL_CYCLE_POWER`（3 键，合并为单一一级弱提示）、`THINGS_TRAIN_SPEED_POWER`（3 键 + 未用 `BrakeDamage`/`ChainHits` + 缺 `StrengthPower` HoverTip）、`THINGS_SILK_THREAD_POWER`（3 键 + 侵蚀标题 `·` 符号）、`THINGS_BEAK_SNATCH_POWER`（3 键）、`THINGS_BOILER_PRESSURE_POWER`（2 键 + 4 未用变量）、`THINGS_HUMAN_FACE_COLUMN_POWER`（3 高度键可改单变量 `ReductionPercent`）、`THINGS_SNAIL_SHELL_POWER`（3 键）、`THINGS_BASTION_SEAL_POWER`、`THINGS_CHROMATIC_FISSION_POWER`、`THINGS_ABYSSAL_TIDE_LOCK_POWER`、`THINGS_CAVE_GOD_MAGMA_SEAL_POWER`、`THINGS_ARSONIST_EMBER_POWER`、`THINGS_ASTROLABE_MOON_FACE_POWER`、`THINGS_ASTROLABE_SUN_FACE_POWER`、`THINGS_CANVAS_RETREAT_POWER`、`THINGS_CORSAIR_LINES_POWER`、`THINGS_CRUMBLING_PILLAR_POWER`、`THINGS_INK_BLACKOUT_POWER`、`THINGS_MARGIN_WARD_POWER`（`triggeredDescription`）、`THINGS_LUNAR_FROST_POWER`、`THINGS_LUNAR_DOMINION_POWER`、`THINGS_MYCORRHIZAL_BOND_POWER`、`THINGS_RED_SIGNAL_POWER`（`multiplayerDescription` 可改内联 `{IsMultiplayer}`）、`THINGS_ROCK_CRAWL_STATE_POWER`、`THINGS_TABLE_MANNERS_POWER`、`THINGS_SOLAR_SCORCH_POWER`、`THINGS_SOLAR_DOMINION_POWER`、`THINGS_TETRA_REFOLD_POWER`（可选去 `revivingDescription` 回归原版 `Adaptable` 弱提示）、`THINGS_SPONGE_RESERVOIR_POWER`、`THINGS_VOLATILE_KEG_POWER`。

### P3 · HoverTip 补全、死变量清理与鬼手复合牌瘦身（12 项）

- **缺失 `ExtraHoverTips`（3 项）**：`THINGS_SERVICE_CART_POWER`（正文提 `[gold]易伤[/gold]` 未挂 `VulnerablePower`）、`THINGS_PHILOSOPHER_STONE_CARD`（提 `[gold]消耗[/gold]` 未挂 `CardKeyword.Exhaust`）、`THINGS_BROKEN_FINCH_QUEST`（提 `[gold]格挡[/gold]` 未挂 `StaticHoverTip.Block`）；
- **未用 `DynamicVar` 清理（6 项）**：`THINGS_TIMEWARP_CLOCK_POWER`（`ClockTime`/`DayCount`）、`THINGS_SOLAR_EMBER_CADENCE_POWER`（`EmberPlays`）、`THINGS_SOLUNAR_CADENCE_POWER`（`EmberPlays`/`ThawPlays`）、`THINGS_BOUND_FOLIO`（声明 27 个变量含多处重叠/未用 `PowerVar`）、`THINGS_DESTROY_EVIDENCE`（未用 `PowerVar`）、`THINGS_REUSE`（未用 `ReusePowerCount`）；
- **鬼手多条款指令牌瘦身评估（3 项）**：`THINGS_VAKUU_OVERDRAW_SURGE`（4 行 5 效果 5 变量）、`THINGS_VAKUU_SCORCHED_SURGE`（3 个力量变量 + 自定义攻击判定分支）、`THINGS_VAKUU_SHATTERED_PACT`（4 条款 4 变量）。
