# 社区贡献站首轮玩家建议采纳与《潦草涂鸦》预掷固定效果改造交付

- **交付日期**：`2026-12-10`
- **对应基线**：`STS2_Things` `v3.1.0` 源码工作区（未修改模组版本号、未触碰 `build/` / `dist/` / Steam `mods/`、未发布 Steam / GitHub / R2）
- **线上贡献站**：[`https://text.adnermo.online`](https://text.adnermo.online)（Worker 版本 `e81ad6a8-cd50-4e81-b034-aad6a98e9d6b`，35 条建议全部完成审核同步：`pending: 0, merged: 17, rejected: 18`）
- **实站四联验收图**：[`community-feedback-round1-20261210.png`](../previews/community-feedback-round1-20261210.png)

---

## 1. 背景与确认范围

首轮拉取 [`https://text.adnermo.online`](https://text.adnermo.online) 全部 **35 条** 社区提交（8 位贡献者、62 票投票、24 项条目认可、3 条评论），逐条对照 `STS2_Things` 与原版 `STS2-V114.0` / `STS2-V111.1` 反编译源码完成机制核查后，按用户确认的 **A1 + A2 + A3** 方案执行：

1. **A1（纯文案润色采纳）**：采纳全部 **17 条** 高质量纯文案精修（`abcccc` 的 **15 条** 事件叙事润色 + `FSK321` 的 **2 条** 日与月能力精修，顺手修正 3 处轻微笔误/标点并保留 C# 机制精确措辞），并附带 2 处邻接精修（`THINGS_PACK_UP.description` 奇巧规则澄清、`THINGS_CELESTIAL_CYCLE_POWER.sunTransitionDescription` 与月阶段语序对齐）；不采纳 5 条纯命名偏好改名。
2. **A2（仅改造《潦草涂鸦》实机逻辑）**：参考 `TokenKing`（+4 高赞）的交互思路，仅改造 [`ThingsDoodleCard.cs`](../../STS2_Things/Cards/ThingsDoodleCard.cs) —— 将原「打出时三选一随机」改为 **发牌创建入战前即确定性预掷固定效果并直接显示于卡面**，同时移除残留无关的 `VigorPower` 悬停提示；其他玩法/数值建议（《对撞》《超频发条雀》《星盾》《星坯》）本轮均保持原样。
3. **A3（贡献站闭环同步）**：通过 Admin API 将全部 35 条提案更新为 `merged`（17 条）与 `rejected`（18 条）并逐条附带具体致谢/机制说明回复，重建 `catalog.json` 并部署至 `https://text.adnermo.online`。

---

## 2. 变更清单

### 2.1 《潦草涂鸦（`ThingsDoodleCard`）》预掷固定效果改造（零 `#if`、双版本通用）

- **代码文件**：[`STS2_Things/Cards/ThingsDoodleCard.cs`](../../STS2_Things/Cards/ThingsDoodleCard.cs)
  - 新增 `DoodleOutcome` 枚举（`Unrolled = 0 / GainBlock = 1 / DrawCards = 2 / RandomDamage = 3`）及 `[SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]` 属性 `RolledOutcomeRaw`，满足统一包 `SavedProperty` 缓存契约。
  - 覆写原版双版本一致的原生生命周期 `AfterCreated()`（利用 `Owner?.Creature.CombatState != null` 在 `CombatState.CreateCard<T>` 阶段——即入堆与 `PreviewCardPileAdd` 飞牌预览之前——通过 `Owner.RunState.Rng.CombatCardSelection.NextInt(3)` 确定性预掷效果），并辅以 `AfterCardEnteredCombat(CardModel)` 与 `OnPlay` 兜底；非战斗原型（图鉴/卡牌库 `ModelDb.Card<ThingsDoodleCard>()`）维持 `Unrolled`，战斗内克隆（`CloneCard`）通过浅拷贝字段自动继承已掷结果。
  - 覆写 `AddExtraArgsToDescription(LocString)` 注入 `DoodleEffect`（`Unrolled` / `Block` / `Draw` / `Damage`），配合双语 `cards.json` 的 SmartFormat `{DoodleEffect:choose(Unrolled|Block|Draw|Damage):...}`：
    - 图鉴/原型卡面：`随机获得7点格挡、抽1张牌，或对一名随机敌人造成7点伤害。`
    - 战斗实机预掷后卡面：直接显示单一固定效果（`获得7点格挡。` / `抽1张牌。` / `对一名随机敌人造成7点伤害。`），保留第二行回合末留手触发想象之兽当前画风侵蚀/强化惩罚。
  - 修复 `ExtraHoverTips`：彻底移除此前残留无关的 `VigorPower` 悬停提示，且仅在 `Unrolled` 或 `GainBlock` 时附带 `StaticHoverTip.Block`（保持 `GainsBlock => false` 以免 `ValueProp.Unpowered` 状态牌被 `Nimble` / `ThingsWeighted` / `StretchPower` 误判）。
- **双语卡牌文件**：[`STS2_Things/localization/zhs/cards.json`](../../STS2_Things/localization/zhs/cards.json)、[`STS2_Things/localization/eng/cards.json`](../../STS2_Things/localization/eng/cards.json)
  - 更新 `THINGS_DOODLE_CARD.description` 为 `choose(Unrolled|Block|Draw|Damage)` 模板。
  - 结合 `SUB-c96062d88c` 社区讨论，将 `THINGS_PACK_UP.description` 末句澄清为「`若丢弃了[gold]奇巧[/gold]牌，同样触发其效果。`」（ENG 同步更新为 `still trigger it.`）。

### 2.2 采纳合入的 17 条玩家文案润色与 1 处邻接对齐

| 文件 | 键名 | 来源提案 | 说明 |
| --- | --- | --- | --- |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_ROBBERY_FAKE_MERCHANT.pages.INITIAL.description` | `SUB-6206fe868c` (`abcccc`) | 原样采纳（`可疑的商人`、`有样学样地`） |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_ROBBERY_FAKE_MERCHANT.pages.TAKEGOLDS.description` | `SUB-1e0b425dc5` (`abcccc`) | 原样采纳（`铜钱→金币`、更鲜活的对话） |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_BACKROOMS.pages.INITIAL.description` | `SUB-3ad52876f8` (`abcccc`) | 原样采纳（落空感与`滋滋作响的暖光灯`） |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_BACKROOMS.pages.SEARCH_FAIL.description` | `SUB-a6f2913262` (`abcccc`) | 采纳并修正笔误 `不安的→不安地` |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_MEDUSA.pages.INITIAL.description` | `SUB-18028242cb` (`abcccc`) | 采纳并去除 `[green]` 内多余引号 |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_MEDUSA.pages.RETURN_TO_OWNER.description` | `SUB-9dc8c2b2ab` (`abcccc`) | 原样采纳 |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_MEDUSA.pages.OFFER_GOLD.description` | `SUB-d61b8d8a35` (`abcccc`) | 采纳并修正 `小小翼翼→小心翼翼`、句号移出 `[blue]` |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_MEDUSA.pages.GREET.description` | `SUB-9792626342` (`abcccc`) | 原样采纳 |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_MEDUSA.pages.ABORTED.description` | `SUB-8120395afb` (`abcccc`) | 原样采纳 |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_OVERSTUFFED_BROOD.pages.CLONE.description` | `SUB-c0d7dce17f` (`abcccc`) | 采纳并精简 `随后再→随后` |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_OPEN_SEA_WINDOW.pages.INITIAL.description` | `SUB-5b789f3b82` (`abcccc`) | 原样采纳 |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_OPEN_SEA_WINDOW.pages.INITIAL.options.HOLD_CORNERS.title` | `SUB-564902f7d4` (`abcccc`) | 原样采纳（`用力搂住牌组，但有一张——`） |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_OPEN_SEA_WINDOW.pages.INITIAL.options.LEAVE.title` | `SUB-e7faf126c8` (`abcccc`) | 原样采纳（`把车窗合上`） |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_PHILOSOPHER_STONE_EVENT.pages.TAKE_STONE.description` | `SUB-80544f2e4a` (`abcccc`) | 原样采纳 |
| [`zhs/events.json`](../../STS2_Things/localization/zhs/events.json) | `THINGS_PHILOSOPHER_STONE_EVENT.pages.DEVOUR_CURSE.description` | `SUB-a350a6eb02` (`abcccc`) | 原样采纳（完整保留 `{RemovedCurse}`、`{MaxHp}`） |
| [`zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json) | `THINGS_CELESTIAL_CYCLE_POWER.moonTransitionDescription` | `SUB-54e783f40d` (`FSK321`) | 采纳「敌人的下个回合」与 `[gold]杰作 #A0003 月[/gold]`，保留精确的敌人行动回合召唤时机；同步对齐 `sunTransitionDescription` |
| [`zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json) | `THINGS_LUNAR_TIDE_POWER.description` | `SUB-0abf45e7ae` (`FSK321`) | 采纳先效果后上限语序，保留 2 连击实机精确的「每击增加」 |

### 2.3 未采纳的 18 条提案归类与逐条回复

- **机制核对与实机不符（4 条）**：`SUB-d23086c18a`/`SUB-82a134db0a`（潮汐浸没/中暑无 `Ethereal`，先结算负面再自行消耗）、`SUB-0d5c984b8b`（日与月中途召唤入场敌人亦触发人工制品与格挡）、`SUB-d7612f0d6c`（血月为 2 连击逐击加成）。
- **规则说明必要或错栏（2 条）**：`SUB-c96062d88c`（整顿从抽牌堆弃置触发奇巧为模组特判，已澄清末句）、`SUB-b7227444cb`（标题栏误填正文）。
- **原文/风味与命名偏好保留（7 条）**：`SUB-23794a0829`（英文原句 `It will not serve for free.`）、`SUB-63a61b7a41`（黄符道家意境）、`SUB-a4fdc8ed99`（随笔画）、`SUB-639e4dda82`（浸没）、`SUB-9b13d7fbf3`（热射病）、`SUB-23d0d1bae3`（日与月）、`SUB-51efa13dba`（点燃，全库「着火」关联 49 处）。
- **平衡/玩法重做留作后续评估（4 条）**：`SUB-d4534eb8e3`（对撞）、`SUB-95220cd557`（超频发条雀）、`SUB-cbd43ba9f1`（星盾）、`SUB-c5661449c5`（星坯）。
- **遭遇战标题栏提交的功能创意（1 条）**：`SUB-5d45293c92`（`TokenKing` +4 高赞）——因该栏位为 Boss 标题故标记 `rejected` 不改标题，已在审核回复中明确致谢并告知其《潦草涂鸦》改造已正式落地。

### 2.4 回归探针与线上贡献站同步

- **探针增强**：[`tools/CaveGodProbe/ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs#L1004-L1110) 新增完整断言：验证图鉴原型保持 `Unrolled` 且无 `{` / `}` 与 `VigorPower` 泄漏、战斗内生成立即预掷、克隆保留结果、三种固定效果（格挡/抽牌/随机伤害）在中英双语牌面与 `OnPlay` 执行结果严格逐一对应。
- **贡献站同步**：更新 [`services/text-contrib/public/app.js`](../../services/text-contrib/public/app.js)（补充 `DoodleEffect: "Unrolled"` 示例变量），重建 `catalog.json`（`4,338` 键 / `570` 视觉组 / `24` 分区），部署至 `https://text.adnermo.online`（`e81ad6a8-cd50-4e81-b034-aad6a98e9d6b`）。

---

## 3. 验证记录

| 验证项 | 结果 |
| --- | --- |
| 静态源审 `scripts/verify_project.py` | **PASS** |
| 本地化 JSON 键对等 / BBCode 标签闭合 / UTF-8 无 BOM 审计（`cards` 126、`events` 2008、`powers` 453 键） | **PASS** |
| `v0.114.0` 隔离 Release 编译（输出至临时 scratch，未触碰 `build/`） | **PASS（0 警告 0 错误）** |
| `v0.111.1` 隔离 Release 编译（输出至临时 scratch，未触碰 `build/`） | **PASS（0 警告 0 错误）** |
| `verify-harmony-targets.ps1`（`v0.114.0` & `v0.111.1`） | **PASS（`Unified SavedProperty cache contract: 48 types`，`Harmony 3.1.0.0`）** |
| `test-imagination-beast.ps1`（`v0.114.0` + 隔离重导 `.pck`） | **PASS（含新增《潦草涂鸦》3 态预掷/克隆/双语牌面/执行断言）** |
| `test-imagination-beast.ps1`（`v0.111.1` + 隔离重导 `.pck`） | **PASS（双版本实机运行期 100% 一致）** |
| `test-sun-and-moon.ps1`（`v0.114.0` + 隔离重导 `.pck`） | **PASS（日月过渡与盈月全量回归通过）** |
| 线上贡献站 Admin API 35 条审核同步 & `/api/health` | **PASS（`total: 35, pending: 0, merged: 17, rejected: 18`）** |
| 线上 `https://text.adnermo.online` Playwright 四深链实时验收 | **PASS（`0` 控制台错 / `0` 页错 / 4 组更新文案与审核标签实拍确认）** |
