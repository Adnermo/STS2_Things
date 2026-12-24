# 《杀戮尖塔 2（v0.115.0）》原版 Buff 与卡牌描述准入与制作标准 6 轮闭环训练与泛化交付报告

- **交付日期**：2026-12-25
- **终版规范与双阶段提示词**：[docs/power-card-writing-guidelines.md](../power-card-writing-guidelines.md)（含 Pass 1 创作主提示词 + Pass 2 冷眼红笔审校暨四级准入闸门提示词 + 简报/准入 JSON 模板 + 原版 `v0.115.0` 引擎与词表速查）
- **作用域严格隔离**：本任务仅开展官方 `v0.115.0` 语料与源码取证、6 轮零泄漏闭环盲训、双盲图灵验证、全新零污染泛化盲测与文档归档，**未改动任何 C# 代码、游戏本地化 JSON、`dist/` 或 Steam `mods/`**。

---

## 一、 原版 `v0.115.0` vs 现役模组全量语料与引擎取证

从 `SlayTheSpire2.pck`（`v0.115.0`）提取全部 16 份中英本地化文件，交叉核验 `STS2-V115.0/src/` 引擎源码（`PowerModel.cs`、`CardModel.cs`、`CardKeywordOrder.cs`、`ShowIfUpgradedFormatter.cs`），并与当前 `STS2_Things` 全量 153 个 Buff、74 张卡牌逐条对照：

| 对比维度 | 原版 `v0.115.0` Buff（`n=307`） | 现役模组 Buff（`n=153`） | 原版 `v0.115.0` 卡牌（`n=737`） | 现役模组卡牌（`n=74`） |
| :--- | :---: | :---: | :---: | :---: |
| **ENG 中位词数 / `p90` / 上限** | `10.0–11.0w` / `15–16w` / `25w` | `16.0–18.0w` / `32–33w` / `50w` | `9.0w` / `16w` / `58w` | `11.0w` / `27w` / `109w` *(Status `27.5w` / Quest `24.0w`)* |
| **ZHS 中位字数 / `p90` / 上限** | `19.0c` / `27–29c` / `44–83c` | `31.0–35.0c` / `59–60c` / `127c` | `19.0c` / `34c` / `225c` | `20.5c` / `47c` / `378c` *(Status `48.0c` / Quest `44.0c`)* |
| **单句占比（`smartDescription`）** | `94.7%` 1 句（`0%` 3+ 句） | 中位 `2` 句，含大量 3–5 句长文 | 中位 `1` 行 / `1–2` 句 | 含大量超长复合状态/任务牌 |
| **说明性括号 / 分号** | 怪物能力仅 `3.6%` 括号、`0` 分号 | `26.8%–30.1%` 括号、`13` 处分号 | **`0/737` 说明性括号**（全部括号均为 `{InCombat}`/`{IsTargeting}` 实时行） | 大量 `(2)` 侵蚀尾巴、`(Ready this turn)`、`（不致死）` |
| **BBCode 域** | **仅 `[gold]` + `[blue]`** | 出现非法 `[green]`、假 `[gold]充能球栏位[/gold]` | **仅 `[gold]`**（`1` 张点名附魔用 `[purple]`，**零 `[blue]`**） | 卡牌倒计时误用 `[blue]` |
| **多余自定义本地化 Key** | `0` 个意图/状态派生 Key | **51/153 个能力发明了 134 个** `intent*`/`triggeredDescription`/`totalityDescription` | 仅标准 `title`/`description` + `selectionScreenPrompt` | 正常 |
| **引擎硬真相** | `IsVisibleInternal => false` **0 次**无条件隐藏；`OwnerName` 纯文本注入需手包 `[gold]`；`TEMPORARY_STRENGTH_POWER` **0 次**出现字面 `temporary`/`临时` | 多个能力把纯 AI 阶段塞进可见 Buff、写专招增伤公式或“原版机械敌人”穿帮词 | `CanonicalKeywords` 自动排版（上 5 下 2）；`{IfUpgraded:show:...}` 自动外包 `[green]`，内部禁嵌套 `:diff()` | 存在独立手写关键词、任务牌“完成后移除”与 `:diff()` 缺失 |

**核心定调（响应用户指导原则）**：放弃 `v1` 尝试过的机械字数死线，确立**「清晰第一 × 双层奥卡姆剃刀 × 原版直白语感」**：
1. **概念奥卡姆剃刀**：机制本身尽量归约为原版现成概念（如回合限定 `[gold]力量[/gold]`、常驻 `[gold]力量[/gold]`、`[gold]格挡[/gold]`），消灭专招增伤叠层公式与私有属性别名；
2. **信息奥卡姆剃刀**：凡玩家无法决策的 C# 护栏（`Fatal` 屏蔽、`CanBeGeneratedInCombat`、`cannot be interrupted`、任务牌“移除这张牌”）与 HoverTip 已展开的细则一律剃除；凡影响玩家决策的实时倒计时、触发频率与目标则完整清晰写明。

---

## 二、 6 轮闭环训练全景（`HO-12` + `OOD-14` + `GATE-18` · 零泄漏严格隔离）

构建三套严格零重叠基准集（每轮先过 `03_check_leakage.py` 强制 `HO ID / ENG 4-gram / ZHS 6-char` 三项全 `[]`）：
- **`HO-12`（Held-Out 原版盲测集）**：6 个原版 Buff（`SURPRISE_POWER`、`ADAPTABLE_POWER`、`FLUTTER_POWER`、`HARDENED_SHELL_POWER`、`GALVANIC_POWER`、`SHRINK_POWER`）+ 6 张原版卡牌（`ENTHRALLED`、`SPOILS_MAP`、`BECKON`、`BEAT_DOWN`、`FEED`、`BARRAGE`），全部脱敏改写为冗长 C# 真相简报，仅靠提示词从零盲写；
- **`OOD-14`（泛化测试集）**：8 个 Buff（含现役高难度模组 `THINGS_PROJECTOR_POWER`、`THINGS_ELECTROCUTED_POWER`、`THINGS_TRAIN_SPEED_POWER`、`THINGS_TIMEWARP_CLOCK_POWER`、`THINGS_CALCULATE_ATTACK_POWER`、原创反制能力 `Brittle Plating`、以及日月明双奥卡姆标杆 `THINGS_SYZYGY_CORONA_POWER` 与 `THINGS_SOLAR_ECLIPSE_POWER`）+ 6 张卡牌（含 `THINGS_DOODLE_CARD`、`THINGS_STAMP_BOOK_QUEST`、`THINGS_EXTRAVAGANCE`、`THINGS_GENE_REPROGRAMMING`、`THINGS_SUNSTROKE_CARD` 与原创多人技能 `Relay Battery`）；
- **`GATE-18`（四级准入闸门盲审集）**：9 个 `PASS`（4 原版 + 4 干净现役模组 + `DEMONIC_SHIELD` `{InCombat}`）、6 个 `REJECT_TEXT`、1 个 `REJECT_HUD`（纯怪物 AI 阶段追踪器）、2 个 `REFACTOR_OCCAM`（日月明钻石环 & 蚀日）。

### 全 6 轮演进总表

| 轮次 | 架构与核心演进 | 机器硬门槛报错 | `GATE-18` 命中率 | 毒舌 6 轴总分 | 判定 | 双盲图灵独立均分（候选 vs 原版） | 骗过裁判 | 关键实证发现 |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| `v1` | 单阶段初版（含硬字数上限） | `2` | `16/16` (`9.30`) | `7.87` | `FAIL` | `8.73` vs `9.45` | `1/12` | 机械字数死线迫使写手砍碎标准句式（`if in Hand` / `若在手牌中`）并丢失随机目标——**证实硬字数上限有害** |
| `v2A` | 单阶段奥卡姆版（去字数硬限 + 增 `REFACTOR_OCCAM`） | **`0`** | **`18/18`** (`9.70`) | `8.65` | `PASS` | `8.95` vs `8.88` | **`5/12`** | 去字数硬限后一次清零硬门槛报错，图灵反超原版；但单阶段仍漏抓偶发语义与变量细节 |
| `v2B` | 双阶段对照试验（Pass 1 + Pass 2） | `0` | **`18/18`** (`9.50`) | `8.08` | `FAIL` | `9.07` vs `9.46` | `2/12` | Pass 2 显著提升卡面贴合度（`HOC4` 逐字节命中原版），但因红笔清单漏写 `[gold]{OwnerName}[/gold]` 触发裸变量回归 |
| `v3` | 双阶段融合版（补全 `[gold]{OwnerName}[/gold]` + 模式 A/B 整合） | **`0`** | **`18/18`** (`8.20`) | `8.54` | `PASS` | `8.83` vs `9.08` | `3/12` | 修复 `OwnerName` 后稳回 `PASS`，但暴露 Pass 2 把 `Stun` 误改为 `晕眩`、误读 `被侵蚀为` 禁令及模式 B 误报静态常量 |
| `v4` | 回合限定力量口径 + `击晕`/`晕眩` 硬门槛 + 侵蚀消歧 | **`0`** | **`18/18`** (`8.40`) | `8.88` | `PASS` | `9.19` vs `8.95` | `3/12` | 全面扫清 `temporary`/`临时` 与 `Stun`/`Dazed` 混淆，图灵 `10/12 >= 9.0`；暴露 `OODP3` 丢 `{CardsRemaining}` |
| `v5` | 实时倒计时强绑 + `<=3` 句结构上限 + 单数 `:plural:` | `1` *(4 句残片)* | **`18/18`** (`7.60`) | `8.84` *(HO-12 零缺陷)* | `PASS` | **`9.50` vs `9.13`** *(Buff `9.60`)* | `3/12` | `HO-12` 首次达成 `0` 缺陷、图灵创全系列独立均分新高 **`9.50`**；精准定位最后两处病灶：倒计时多切第 4 残片句 & 模式 B `suggested_fix` 与模式 A 口径漂移 |
| **`v6`** | **倒计时逗号并入首句 + 模式 A/B 100% 同口径自审铁律** | **`0`** | **`18/18`** (`8.90`) | **`9.04`** | **`NEAR_PERFECT`** | **`9.17` vs `9.23`** *(Buff **`9.33` > `9.05`**)* | **`4/12`** | **正式冲破 `9.00+ NEAR_PERFECT`（全 6 轴 `8.85–9.25`、`0` 硬报错、`18/18` 零误杀），`Adaptable` (`9.7 vs 7.2`) 与 `Barrage` (`9.7 vs 8.5`) 高置信反杀原版！** |
| **`终版`** | **吸收 `v6` 5 项通用微调 + 全新零污染 `SHOWCASE-8` & `SHOWCASE-4` 验证** | **`0/8` + `0/4`** | **`4/4` 精准定位** | 泛化全通 | **LOCKED** | 零过拟合确认 | — | 经原版 `JACKPOT`/`QUASAR`/`ABUNDANCE` 交叉核验：保留 `[gold]Upgraded[/gold]`、升级 `可以免费打出`、明确部分弃牌量词、锁定双力量“常驻在前、回合限定在后”与静态基础值放行口径 |

---

## 三、 奥卡姆剃刀核心标杆对照（日月明 × 经典现役模组）

### 3.1 日月明「合朔蚀冠 / 钻石环」（`THINGS_SYZYGY_CORONA_POWER` → `REFACTOR_OCCAM`）
- **原版前（现役臃肿稿）**：发明私有 `0..3` 层数栈与专招增伤公式（`Each stack adds +4 damage per hit to Diamond Ring` / `每层使[gold]钻石环[/gold]每击+4伤`），混用无主语英文与非法 `使……被侵蚀为`、并误将部分手牌写成整手牌。
- **概念奥卡姆归约后（`v6` 盲写实录，零字面 `temporary`/`临时`）**：
  - **ENG (`smartDescription`)**：`Each turn, [gold]{OwnerName}[/gold] afflicts [blue]{MeltCount}[/blue] {MeltCount:plural:card|cards} in your [gold]Hand[/gold] with [gold]Smoldering[/gold]. For each one [gold]Exhausted[/gold], it gains [blue]{MeltBlock}[/blue] [gold]Block[/gold] next turn, and [blue]{StrengthPerExhaust}[/blue] [gold]Strength[/gold] until the end of that turn.`
  - **ZHS (`smartDescription`)**：`每回合，[gold]{OwnerName}[/gold]会将你[gold]手牌[/gold]中的[blue]{MeltCount}[/blue]张牌侵蚀为[gold]燃蚀[/gold]。每当一张[gold]燃蚀[/gold]牌被[gold]消耗[/gold]时，它在下回合获得[blue]{MeltBlock}[/blue]点[gold]格挡[/gold]，并在该回合结束前获得[blue]{StrengthPerExhaust}[/blue]点[gold]力量[/gold]。`

### 3.2 日月明「蚀日」（`THINGS_SOLAR_ECLIPSE_POWER` → `REFACTOR_OCCAM`）
- **原版前（现役臃肿稿）**：堆砌“日食力量”“食冕”“无法打断”“使用[gold]吐余光[/gold]后移除”与多余 `totalityDescription` 键，并对单场战斗力量误写 `permanent`/`永久获得`。
- **概念奥卡姆归约后（`v6` `OODP8` 零缺陷盲写实录）**：
  - **ENG (`smartDescription`)**：`While charging, [gold]{OwnerName}[/gold] receives [blue]{DamagePct}%[/blue] more damage from Attacks. When fully charged, it gains [blue]{EclipseStrength}[/blue] [gold]Strength[/gold] until the end of its turn, then resets.`
  - **ZHS (`smartDescription`)**：`蓄蚀期间，[gold]{OwnerName}[/gold]从攻击牌中受到的伤害增加[blue]{DamagePct}%[/blue]。蓄满时，它在回合结束前获得[blue]{EclipseStrength}[/blue]点[gold]力量[/gold]，随后重置。`
  - *(若同时保留 `+2` 常驻战斗力量，按终版“常驻在前、回合限定在后”规则写作：`gains [blue]2[/blue] [gold]Strength[/gold] and an additional [blue]{EclipseStrength}[/blue] [gold]Strength[/gold] until the end of its turn, then resets.` ↔ `获得[blue]2[/blue]点[gold]力量[/gold]，并在回合结束前额外获得[blue]{EclipseStrength}[/blue]点[gold]力量[/gold]，随后重置。`)*

### 3.3 高光原版盲测对比（双盲图灵高置信反杀样本）
- **`HOP2` (`ADAPTABLE_POWER` — 候选 `9.7` vs 原版 `7.2` 高置信反杀)**：
  - **ENG**：`[gold]{OwnerName}[/gold] won't stay dead. It will revive stronger.`
  - **ZHS**：`[gold]{OwnerName}[/gold]不会就此倒下。它会复活并变得更强。`
- **`HOC6` (`BARRAGE` — 候选 `9.7` vs 原版 `8.5` 高置信反杀)**：
  - **ENG**：`Deal {Damage:diff()} damage for each [gold]Channeled[/gold] Orb.{InCombat:\n(Hits {CalculatedHits:diff()} {CalculatedHits:plural:time|times})|}`
  - **ZHS**：`你每有一个[gold]充能球[/gold]，造成{Damage:diff()}点伤害。{InCombat:\n（攻击{CalculatedHits:diff()}次）|}`

---

## 四、 全新零污染泛化盲测实录（`SHOWCASE-8` + `SHOWCASE-4`，全量 `0` 报错）

在训练与调参全部冻结后，抽取 **4 个从未进入任何训练/评估集的现役臃肿模组条目**（同时跑 Mode B 准入审核 `SG1–SG4` 与 Pass 1 → Pass 2 重写 `SC1–SC4`）以及 **4 个全新随机题材原创设计（`SC5–SC8`）**，均由零上下文子代理独立生成并经 `04_eval_metrics.py` 自动化核验，全量达成 **`0/8` + `0/4` 硬门槛错误**。

### 4.1 现役未触碰模组实测（Mode B 准入诊断 + Pass 1→Pass 2 重写对比）

#### `SC1` / `SG1`：`THINGS_RADIO_RECEPTION_POWER`（`Reception` / `收音`）— 闸门判定 `REJECT_TEXT`
- **原稿硬伤**：缺 `[gold]{OwnerName}[/gold]` 与主语；括号内塞满调试读数 `({LivingPlayers} alive, cap {TeamCardLimit}, counted {CapturedCount})` 与 `(+{AttackBonus})`；泄露怪物招式 `[gold]Tune In[/gold]`/`[gold]调频[/gold]`；分号 + 4 个多余自定义 Key。
- **终版规范 Pass 1 → Pass 2 产出（`0` 报错，3 行对齐）**：
  - **ENG (`smartDescription`)**：`Each turn, [gold]{OwnerName}[/gold] records up to [blue]{CardLimit}[/blue] {CardLimit:plural:Attack or Skill|Attacks or Skills} played by each player, with [blue]{CapturedCount}[/blue]/[blue]{TeamCardLimit}[/blue] {TeamCardLimit:plural:card|cards} recorded this turn.\nEach recorded Attack increases its attack damage this turn by [blue]{AttackPerCard}[/blue].\nEach recorded Skill increases the [gold]Block[/gold] it gains this turn by [blue]{SkillPerCard}[/blue].`
  - **ZHS (`smartDescription`)**：`每回合，[gold]{OwnerName}[/gold]最多记录每名玩家打出的[blue]{CardLimit}[/blue]张攻击牌或技能牌，本回合已记录[blue]{CapturedCount}[/blue]/[blue]{TeamCardLimit}[/blue]张。\n每记录一张攻击牌，它本回合的攻击伤害增加[blue]{AttackPerCard}[/blue]点。\n每记录一张技能牌，它本回合获得的[gold]格挡[/gold]增加[blue]{SkillPerCard}[/blue]点。`

#### `SC2` / `SG2`：`THINGS_CHARGE_CAPACITOR_POWER`（`Charge Capacitor` / `蓄电电容`）— 闸门判定 `REJECT_TEXT`
- **原稿硬伤**：假金标 `[gold]Orb Slots[/gold]`/`[gold]充能球栏位[/gold]`；禁用分号与防御括号 `(scales with [gold]Focus[/gold], unaffected by [gold]Strength[/gold])`；非原版口语“电球”；7 个多余 `intent*` 自定义 Key。
- **终版规范 Pass 1 → Pass 2 产出（`0` 报错，中英 `[gold]` 5/5 严格对称）**：
  - **ENG (`smartDescription`)**：`[gold]{OwnerName}[/gold] has [blue]{Slots}[/blue] Orb {Slots:plural:Slot|Slots} and currently holds [blue]{Orbs}[/blue] [gold]Lightning[/gold] {Orbs:plural:Orb|Orbs}.\nAt the end of its turn, each [gold]Lightning[/gold] Orb deals [blue]{Passive}[/blue] damage.\n[gold]Evoking[/gold] a [gold]Lightning[/gold] Orb deals [blue]{Evoke}[/blue] damage, including when its Orb Slots overflow.`
  - **ZHS (`smartDescription`)**：`[gold]{OwnerName}[/gold]拥有[blue]{Slots}[/blue]个充能球栏位，当前持有[blue]{Orbs}[/blue]个[gold]闪电[/gold]充能球。\n在它的回合结束时，每个[gold]闪电[/gold]充能球造成[blue]{Passive}[/blue]点伤害。\n[gold]激发[/gold]一个[gold]闪电[/gold]充能球造成[blue]{Evoke}[/blue]点伤害，栏位已满溢出时也会触发。`

#### `SC3` / `SG3`：`THINGS_REVERSE_CURRENT_POWER`（`Reverse Current` / `逆流`）— 闸门判定 `REJECT_TEXT`
- **原稿硬伤**：缺 `[gold]{OwnerName}[/gold]` 与清晰主语；括号复读 `[gold]Reflux[/gold]` 悬浮提示 `(costs 1 less)`；`{IsMultiplayer:...}` 内嵌套括号；ENG 逗号粘连句 + 底层词 `eligible`；4 个多余自定义 Key。
- **终版规范 Pass 1 → Pass 2 产出（`0` 报错，零括号、无损联机分支）**：
  - **ENG (`smartDescription`)**：`Each turn after drawing, [gold]{OwnerName}[/gold] returns {IsMultiplayer:each player's|your} last played card to {IsMultiplayer:their|your} [gold]Hand[/gold], afflicted with [gold]Reflux[/gold].\nWhenever a [gold]Reflux[/gold] card is played, it gains {IsMultiplayer:[blue]1[/blue] [gold]Strength[/gold], up to [blue]{StrengthAmount}[/blue] per turn|[blue]{StrengthAmount}[/blue] [gold]Strength[/gold]}.\nIf no [gold]Reflux[/gold] card is played by the end of the turn, it gains [blue]{UnplayedBlock}[/blue] [gold]Block[/gold] that carries over to the next turn.`
  - **ZHS (`smartDescription`)**：`每回合抽牌后，[gold]{OwnerName}[/gold]将{IsMultiplayer:每名玩家|你}上一张打出的牌放回{IsMultiplayer:其|你的}[gold]手牌[/gold]，该牌会被侵蚀为[gold]回流[/gold]。\n每打出一张[gold]回流[/gold]牌，它获得{IsMultiplayer:[blue]1[/blue]点[gold]力量[/gold]，每回合最多[blue]{StrengthAmount}[/blue]点|[blue]{StrengthAmount}[/blue]点[gold]力量[/gold]}。\n如果回合结束时未打出[gold]回流[/gold]牌，它获得[blue]{UnplayedBlock}[/blue]点可保留至下回合的[gold]格挡[/gold]。`

#### `SC4` / `SG4`：`THINGS_TIDAL_DRENCH_CARD`（`Tidal Drench` / `潮汐浸没`）— 闸门判定 `REJECT_TEXT`
- **原稿硬伤**：侵蚀尾巴 `(2)`/`（2）` 违规括号；非法中文主动侵蚀 `使你手牌中1张随机牌[gold]冻结[/gold]（2）`；偏离冻结回合末手牌句式（`if this card is still in your Hand`）。
- **终版规范 Pass 1 → Pass 2 产出（`0` 报错，严守中英主语不对称）**：
  - **ENG**：`Afflict a random card in your [gold]Hand[/gold] with [gold]Frozen[/gold].\nAt the end of your turn, if this is in your [gold]Hand[/gold], gain {FrailPower:diff()} [gold]Frail[/gold] and [gold]Exhaust[/gold] this card.`
  - **ZHS**：`将你[gold]手牌[/gold]中的1张随机牌侵蚀为[gold]冻结[/gold]。\n在你的回合结束时，如果这张牌在你的[gold]手牌[/gold]中，你获得{FrailPower:diff()}层[gold]脆弱[/gold]并将其[gold]消耗[/gold]。`

---

### 4.2 全新随机原创设计盲写实录（`SC5`–`SC8`，零手改、`0` 报错）

| 编号 | 原型 | ENG 产出 | ZHS 产出 |
| :--- | :--- | :--- | :--- |
| **`SC5`** | 一级氛围弱提示 Buff（`Hollow Cocoon` / `空茧`，不剧透 40% 血量/3 回合/双蜂/传毒） | `Something stirs within the cocoon...` *(desc == smart)* | `茧中有什么正在蠢动……` *(desc == smart)* |
| **`SC6`** | 二级复合反制 Buff（`Glass Pendulum` / `玻璃摆锤`，常驻+回合限定双力量排序 + 实时倒计时并入首句） | `{HitsThreshold:plural:Whenever\|Every [blue]{}[/blue] times} [gold]{OwnerName}[/gold] receives attack damage, on its next turn it gains [blue]{LastingStrength}[/blue] [gold]Strength[/gold] and an additional [blue]{BurstStrength}[/blue] [gold]Strength[/gold] until the end of that turn, with [blue]{HitsRemaining}[/blue] {HitsRemaining:plural:hit\|hits} remaining. The counter then resets.` | `[gold]{OwnerName}[/gold]每受到[blue]{HitsThreshold}[/blue]次攻击伤害，就会在它的下回合获得[blue]{LastingStrength}[/blue]点[gold]力量[/gold]，并在该回合结束前额外获得[blue]{BurstStrength}[/blue]点[gold]力量[/gold]，当前还差[blue]{HitsRemaining}[/blue]次。计数随后重置。` |
| **`SC7`** | 多人升级分支技能牌（`Shared Lantern` / `共燃提灯`，省略 `Exhaust`，`{Energy}` 放 `show:` 外、内零 `:diff()`） | `ALL players gain {Energy:energyIcons()}{IfUpgraded:show: and draw {Cards} card}.` | `所有玩家获得{Energy:energyIcons()}{IfUpgraded:show:并抽{Cards}张牌}。` |
| **`SC8`** | 1 句原版任务牌（`Rusted Compass` / `生锈罗盘`，省略 `Unplayable` 与“移除此牌”） | `Can be repaired at a [gold]Rest Site[/gold] to obtain [gold]Northstar Compass[/gold].` | `可以在[gold]休息处[/gold]修复，获得[gold]北辰罗盘[/gold]。` |
