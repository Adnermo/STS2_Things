# 全表本地化原版文风深度对齐交付（2026-12-06）

> **基线对照**：原版 *Slay the Spire 2* **`v0.114.0`** 解包本地化表（46 份中英对照 JSON，含 `potions.json`、`relics.json`、`cards.json`、`events.json`、`encounters.json`、`acts.json`、`ascension.json`、`rest_site_ui.json`、`merchant_room.json`、`static_hover_tips.json`）。
> **衔接上轮**：承接 [`buff-and-card-vanilla-style-polish-20261205.md`](buff-and-card-vanilla-style-polish-20261205.md)（首轮 Buff/卡牌/侵蚀/附魔 371 ZHS + 257 ENG 键精修），本轮完成药水、遗物、卡牌（二轮）、事件（81 个事件）及 5 张 UI/遭遇/章节/进阶小表的全量深度对齐，并顺手修复 8 个 C# 文件中的低风险悬停提示与本地化变量绑定问题。
> **硬边界**：零内部 ID 变更、零版本号递增、零数值/平衡改动、未覆盖 Steam `mods/`、未发布、完整保留脏工作树中并发会话的新增/修改键。

---

## 1. 成品清单与定量指标

### 1.1 修改文件总览（22 个本地化 JSON + 8 个 C# 文件）

本轮自身精确改动 **`260` ZHS + `213` ENG = `473` 键**（覆盖 13 对本地化表，全部保留原始 UTF-8 无 BOM 与精确 CRLF/LF 行尾）：

| 本地化表 | 总键数 | ZHS 改键 | ENG 改键 | 合计 | 行尾 | 说明 |
| --- | ---: | ---: | ---: | ---: | :---: | --- |
| `potions.json` | 82 | 26 | 21 | 47 | LF | 12 款特调去前缀、4 `与`→`和`、去 `ONLY`、3 处选牌提示变量化 |
| `relics.json` | 127 | 21 | 28 | 49 | CRLF | 金币改 `[blue]`、去数值 `[red]`、`陷入`/`；`/`阵亡` 对齐原版、6 处标签对齐 |
| `cards.json` | 126 | 13 | 17 | 30 | CRLF | 二轮精修：修撞名与 `Cream Gratin`、精炼涂鸦卡、消歧贤者之石 |
| `events.json` | 1,998 *(并发+8→2,006)* | 163 | 89 | 252 | CRLF | 选项全量对齐、53 处标签失衡清零、36 处 `*拟声词*` 与 16 处 `骤然` 清零、修 `Signal Smoke` 错引 |
| `encounters.json` | 112 | 16 | 29 | 45 | CRLF | 修 `:53` 语病、去 `Ironclad` 撞名、6 条列车阵亡文瘦身、6 处 `&`→`and` |
| `acts.json` | 16 | 9 | 10 | 19 | CRLF | 统一 `列车站点`/`铁道`/`长廊`、Boss 名 `[red]`→`[gold]`、去 `•` 列表与 `The ` |
| `ascension.json` | 10 | 4 | 4 | 8 | LF | 对齐原版 `DREAD.CEREMONIAL_BEAST` / `DREAD.KIN` 句式 |
| `rest_site_ui.json` | 8 | 4 | 1 | 5 | CRLF | 补齐 `[blue]1[/blue]`、`组装上弦/超频改弦`→`上弦/超频`（2 字原版动词） |
| `merchant_room.json` | 3 | 2 | 1 | 3 | LF | 去多余 `的`、商人台词去 `[gold]` 与 `"the Guild's"` 漂移 |
| `monsters.json` *(跨表同步)* | 546 | 0 | 1 | 1 | LF | `THINGS_CORSAIR_GALLEON.name` → `Ironsail Corsair` |
| `powers.json` *(跨表同步)* | 414 | 0 | 6 | 6 | LF | 6 处 `Ironclad Corsair` → `Ironsail Corsair` |
| `intentgraph.json` *(跨表同步)* | 356 | 0 | 6 | 6 | CRLF | 6 处 `Ironclad Corsair` → `Ironsail Corsair` *(并发另改 6 ZHS + 6 ENG，已完整保留)* |
| `settings_ui.json` *(跨表同步)* | 275 | 2 | 0 | 2 | CRLF | 2 处 `灵魂鱼子团` → `灵魂鱼卵团` *(并发另改 1 ZHS，已完整保留)* |
| **本轮合计** | **4,073** | **260** | **213** | **473** | — | 零 `card_reward_ui.json`（已与原版完全一致） |

### 1.2 核心定量对比（原版 `v0.114.0` vs 修改前 vs 修改后）

| 指标 | 原版 `v0.114.0` | 修改前 | 修改后 | 结论 |
| --- | :---: | :---: | :---: | --- |
| 药水中文标题平均字数（`potions.json`） | `4.10` | `5.42` | **`3.84`** | p90 从 9 字降至 5 字 |
| 药水描述书面 `与`（ZHS） | `0` | `4` | **`0`** | 清零 |
| 药水描述非惯例全大写 `ONLY`（ENG） | `0` | `1` | **`0`** | 保留原版惯例 `ALL` |
| 遗物 `[gold]{Gold}[/gold]` 误标 | `0` | `4` | **`0`** | 统一 `[blue]{Gold}[/blue][gold]金币[/gold]` |
| 遗物纯数值 `[red]{Var}[/red]` 误标 | `0` | `3` | **`0`** | `[red]` 仅留给诅咒 |
| 遗物 `陷入` / `；`（ZHS） | `0` / `0` | `4` / `3` | **`0` / `0`** | 对齐首轮侵蚀句式 |
| `THINGS_DOODLE_CARD` 净字数（ZHS） | `≤43` *(普通卡)* | `99` *(含标签 113)* | **`88`** | 补齐存活判定与主语，去括号 |
| `events.json` 中英 BBCode 标签数失衡 | `0` *(预期)* | `53` | **`0`** | 含 8 张小表同步清零 |
| 事件选项 `[red]移除[/red]` | `0` | `8` | **`0`** | 统一纯文本 `移除` / `Remove` |
| 事件选项 `[gold]{Gold}` / `[gold]120` | `0` | `9` | **`0`** | 统一 `[blue]...[/blue][gold]金币[/gold]` |
| 事件选项 `；` / `;` | `0` / `0` | `9` / `6` | **`0` / `0`** | 拆为原版短句 |
| 事件选项 `（` 括号（ZHS） | `0` | `15` | **`4`** | 仅留 4 处翻页 `（{Page}/{Pages}）` |
| 事件选项非战斗 `与`（ZHS） | `3` | `24` | **`2`** | 仅留 2 处 `POLITE_MAW` `与洞胃战斗！` |
| 事件选项标题 `「」`（ZHS） | `0` | `3` | **`0`** | 清零 |
| 事件正文/阵亡页 `*拟声词*` 星号（ZHS/ENG） | `3` / `4` | `36` / `36` | **`0` / `0`** | 统一 `[jitter]`/`[sine]` 原版拟声 |
| 事件正文/阵亡页高频 `骤然`（ZHS） | `0` | `16` | **`0`** | 替换为具体动作词 |
| 事件正文 `；`（ZHS） | `3` | `9` | **`0`** | 清零 |
| 跨表残留旧标题/错引（全 16 表扫描） | — | — | **`0`** | 含 `Signal Smoke` → `Signal Smoke Canister` ×2 |

---

## 2. 原版文风规则与 C# 悬停提示/本地化修复

### 2.1 从 `v0.114.0` 原版表实证确立的规则（避免误改）

- **回复/再生色标**：原版 `potions.json`（`AMBERGRIS`、`BLOOD_POTION`、`REGEN_POTION`）与 `relics.json`（13/13 处 `回复[green]`）**统一用 `[green]`**，因此保留蜂蜜特调与遗物回复的 `[green]`。
- **金币色标**：原版 `relics.json`（8/8）与 `events.json`（14/14 获得）一律用 **`[blue]{Gold}[/blue][gold]金币[/gold]`**，支付用 `[red]{Gold}[/red][gold]金币[/gold]`，**`[gold]{Gold}` 为 0**。
- **遗物 `[red]` 语义**：原版 14 处 `[red]` 仅用于诅咒、`混乱` 或警示短语（`[red]空的[/red]`），**绝不**用于纯数值惩罚（`THINGS_STUFFED_STOMACH`、`THINGS_WHISTLE_BRASS` 改为 `[blue]`）。
- **事件选项 `[red]` 语义**：原版 `移除` 为纯文本（0 处 `[red]移除[/red]`），`[red]降级[/red]` 保留红色，`[gold]升级[/gold]` 用金色（修正 `LENDING_VINE` 的 `[green]升级[/green]`）。
- **章节 Boss 悬停色标**：原版 `static_hover_tips.json` 中 Boss 名用 **`[gold]{BossName}[/gold]`**（非 `[red]`）。
- **ENG `ALL`**：原版药水/遗物/卡牌统一大写 `ALL`（`ALL enemies`），仅去除非惯例 `ONLY`。
- **小游戏 `.ui.*`（204 键）与换行分隔符**：均经纯文本 Godot 控件或 `string.Join` 读取，严禁注入 BBCode；`THINGS_VOLUNTEERS_BURDEN.ledger.SEPARATOR` 实为 `"\n"`（多人榜单逐行分隔），保持不动。

### 2.2 C# 低风险显示与悬停提示修复（8 个文件，零平衡/数值改动）

| C# 文件 | 修复内容 |
| --- | --- |
| `STS2_Things/Potions/ThingsStarlightCocktails.cs` | 为 4 款 `CocktailBase.SunRum` 朗姆特调补齐 `HoverTipFactory.ForEnergy(this)`（描述含 `{Energy:energyIcons()}`） |
| `STS2_Things/Cards/ThingsDoodleCard.cs` | 移除正文未提及的 `ThingsScribbled` 悬停提示，补齐正文提及的 `HoverTipFactory.FromPower<VigorPower>()` |
| `STS2_Things/Relics/ThingsLingeringStopper.cs` | 规范实例 `StringVar("Potion", "—")` 设默认值，防止遗物图鉴渲染空 `[gold][/gold]` |
| `STS2_Things/Relics/ThingsBottledEcho.cs` | 用原版 `IHoverTip.RemoveDupes(tips)` 去重，避免封存牌自带 `Exhaust`/`Ethereal` 时重复提示 |
| `STS2_Things/Events/ThingsRoadNotTaken.cs` | `{SkippedSummary}` 列表分隔符改为按 `LocManager.Instance?.Language` 区分（中文 `、` / 英文 `, `） |
| `STS2_Things/Potions/ThingsSlickOil.cs` | 为 `SelectionScreenPrompt` 与 `discardSelectionPrompt` 调用 `DynamicVars.AddTo(...)`，消除硬编码 `2` |
| `STS2_Things/Potions/ThingsSiftingTonic.cs` | 为 `SelectionScreenPrompt` 调用 `DynamicVars.AddTo(...)`，消除硬编码 `3` |
| `STS2_Things/Potions/ThingsSleightInk.cs` | 为 `SelectionScreenPrompt` 调用 `DynamicVars.AddTo(...)`，支持 `{Cards}` 单复数 |

> **并发避让记录**：审计期间曾计划将 `STS2_Things/Events/ThingsWeightlessScale.cs` 的 `Enchantment` 迁至 `LocalizedStringVar`；写盘前检测到并发会话刚将其改为 `CalculateVars()` 延迟刷新，已回退多余 `using` 并保持该文件零净改动。

---

## 3. 验证结果（诚实分层）

| 验证层 | 命令 / 工具 | 结果 | 说明 |
| --- | --- | :---: | --- |
| 自定义静态 Linter | `lint_t2.py` | **0 本轮错误** | 全 16 表 JSON / UTF-8 无 BOM / 精确 EOL / 括号与 BBCode 栈 / SmartFormat 变量集 / 零标签失衡 / 零残留旧名；33/34 断言通过（唯一失败为既有未改动项 `MerchantPairProbe` 第 116 行，见 §5） |
| Workbench MCP 审计 | `sts2_localization_audit` | **12/13 valid** | 12 张表 `issue_count = 0`；`events.json`（2,006 键）仅报预期的换行分隔符 `THINGS_VOLUNTEERS_BURDEN.ledger.SEPARATOR = "\n"` |
| 工程源码审计 | `verify_project.py` | 本地化全过 *(退出码 1)* | **全部本地化契约通过**；唯一报错为无关并发文件 `Powers/ThingsPrismRefractionPower.cs` 含 `#if`（未修改） |
| C# 编译（`v114.0`） | `dotnet build -c Release /p:Sts2TargetVersion=v114.0` | **PASS** | **`0` 警告，`0` 错误**（17.90s；另隔离输出至 scratch 14.50s） |
| C# 编译（`v111.1`） | `dotnet build -c Release /p:Sts2TargetVersion=v111.1` | **PASS** | **`0` 警告，`0` 错误**（15.55s） |
| PCK 导出与挂载校验 | Godot 4.5.1 `--export-pack` → `verify_pck.gd` | **PASS** | 隔离临时 PCK：`STS2_Things PCK runtime asset contract: PASS`（4 事件精确键数 14/30/18/18 与 8 条锁定子串全过） |
| 原生探针 `JourneyEventsProbe` | `test-journey-events.ps1` (`v114.0`) | **PASS** | **4,188 条断言**全过（含 `RoadNotTaken`、`LingeringStopper`、特调、休息处、近期 18 事件等） |
| 原生探针 `DepthsRiskEventsProbe` | `test-depths-risk-events.ps1` (`v114.0`) | **PASS** | **2,100 条断言**全过（含 `BottledEcho` 与 11 个深处/风险事件） |
| 原生探针 `VakuuRemnantProbe` | `test-vakuu-remnant.ps1` (`v114.0`) | **PASS** | **723 条断言**全过（含重命名指令牌 `Ink Mire`/`Bide`/`Feed Energy` 与 `AbruptDeck`） |
| 原生探针 `CorsairGalleon` | `test-corsair-galleon.ps1` (`v114.0`) | **PASS** | **722 条断言**全过（含 Suite 0 `Ironsail Corsair` 重命名与跨表本地化） |
| 原生探针 `DepthsReturnsWaxProbe` | `test-depths-returns-wax.ps1` (`v114.0`) | **PASS** | **513 条断言**全过 |
| 原生探针 `FiveEventsProbe` | `test-five-events.ps1` (`v114.0`) | **PASS** | **486 条断言**全过 |
| 原生探针 `FourEventsProbe` | `test-four-events.ps1` (`v114.0`) | **PASS** | **424 条断言**全过 |
| 原生探针 `HiveDepthsEventsProbe` | `test-hive-depths-events.ps1` (`v114.0`) | **PASS** | **291 条断言**全过 |
| 原生探针 `ThingsConfigProbe` | `test-things-config.ps1 -PotionsOnly` (`v114.0`) | **PASS** | 全药水与 `DynamicVars.AddTo` 选牌提示全过 |
| 原生探针 `ImaginationBeast` | `test-imagination-beast.ps1` (`v114.0`) | **PASS** | 含 `ThingsDoodleCard`、`VigorPower` 提示与 Boss 招式 `泼墨`/`Ink Splash` |
| 实机游戏运行 | 未启动 Steam 游戏 | 未测 | 本轮仅跑无头 Godot 4.5.1 原生探针，未安装到 Steam `mods/` |

> **受阻/未通过的既有外部项（均与本轮本地化无关）**：
> - `build.ps1` 停在 `verify_project.py` 的并发文件 `Powers/ThingsPrismRefractionPower.cs`（`#if` 预处理器指令）；待该文件清理后即可完整跑通 `build.ps1`。
> - `test-depths.ps1` 停在 `DepthsProbeNode.cs:316` 既有目录断言 `Depths never replaces act 1 or 3`（v3.0.0 新增 Act 3 征程所致）。
> - `test-act1-minigame-events.ps1` 在 `LocManager.Initialize()` 前未挂载原版 `res://localization/eng`（探针脚本既有挂载问题）。

---

## 4. 衍生产物与对照表

### 4.1 全部标题 / 名称精修对照（33 键）

| 表 | 键 | ZHS 修改前 → 修改后 | ENG 修改前 → 修改后 |
|---|---|---|---|
| `potions.json` | `THINGS_COCKTAIL_RUM_CHILI.title` | `星海特调·炽烈朗姆` → **`炽烈朗姆`** | `Starlight Mix: Fiery Rum` → **`Fiery Rum`** |
| `potions.json` | `THINGS_COCKTAIL_RUM_ICE.title` | `星海特调·冰雾朗姆` → **`冰雾朗姆`** | `Starlight Mix: Frosted Rum` → **`Frosted Rum`** |
| `potions.json` | `THINGS_COCKTAIL_RUM_SUGAR.title` | `星海特调·星霜朗姆` → **`星霜朗姆`** | `Starlight Mix: Star-Rimmed Rum` → **`Star-Rimmed Rum`** |
| `potions.json` | `THINGS_COCKTAIL_RUM_HONEY.title` | `星海特调·琥珀朗姆` → **`琥珀朗姆`** | `Starlight Mix: Amber Rum` → **`Amber Rum`** |
| `potions.json` | `THINGS_COCKTAIL_GIN_CHILI.title` | `星海特调·炽烈金酒` → **`炽烈金酒`** | `Starlight Mix: Fiery Gin` → **`Fiery Gin`** |
| `potions.json` | `THINGS_COCKTAIL_GIN_ICE.title` | `星海特调·冰雾金酒` → **`冰雾金酒`** | `Starlight Mix: Frosted Gin` → **`Frosted Gin`** |
| `potions.json` | `THINGS_COCKTAIL_GIN_SUGAR.title` | `星海特调·星霜金酒` → **`星霜金酒`** | `Starlight Mix: Star-Rimmed Gin` → **`Star-Rimmed Gin`** |
| `potions.json` | `THINGS_COCKTAIL_GIN_HONEY.title` | `星海特调·琥珀金酒` → **`琥珀金酒`** | `Starlight Mix: Amber Gin` → **`Amber Gin`** |
| `potions.json` | `THINGS_COCKTAIL_ABSINTHE_CHILI.title` | `星海特调·炽烈苦艾` → **`炽烈苦艾`** | `Starlight Mix: Fiery Absinthe` → **`Fiery Absinthe`** |
| `potions.json` | `THINGS_COCKTAIL_ABSINTHE_ICE.title` | `星海特调·冰雾苦艾` → **`冰雾苦艾`** | `Starlight Mix: Frosted Absinthe` → **`Frosted Absinthe`** |
| `potions.json` | `THINGS_COCKTAIL_ABSINTHE_SUGAR.title` | `星海特调·星霜苦艾` → **`星霜苦艾`** | `Starlight Mix: Star-Rimmed Absinthe` → **`Star-Rimmed Absinthe`** |
| `potions.json` | `THINGS_COCKTAIL_ABSINTHE_HONEY.title` | `星海特调·琥珀苦艾` → **`琥珀苦艾`** | `Starlight Mix: Amber Absinthe` → **`Amber Absinthe`** |
| `cards.json` | `THINGS_VAKUU_INK_MIRE.title` | `泼墨` → **`墨泥`** | `Ink Splash` → **`Ink Mire`** |
| `cards.json` | `THINGS_VAKUU_FEED_VAKUU.title` | `能量支援`（不变） | `Fuel Ally` → **`Feed Energy`** |
| `cards.json` | `THINGS_VAKUU_COILED_RESTRAINT.title` | `蓄力`（不变） | `Wind Up` → **`Bide`** |
| `cards.json` | `THINGS_CONDUCTORS_BENTO.title` | `奶油焗饭`（不变） | `Conductor's Bento` → **`Cream Gratin`** |
| `encounters.json` | `THINGS_SOUL_ROES_ENCOUNTER.title` | `灵魂鱼子团` → **`灵魂鱼卵团`** | `Soul Roes`（不变） |
| `encounters.json` | `THINGS_TETRA_CONSTRUCT_WEAK.title` | `失败作#C1001 四体` → **`失败作 #C1001 四体`** | `Failed Subject #C1001: Tetra`（不变） |
| `encounters.json` | `THINGS_SUN_MOON_TOTEMS_ENCOUNTER.title` | `日之图腾与月之图腾`（不变） | `Sun & Moon Totems` → **`Sun and Moon Totems`** |
| `encounters.json` | `THINGS_CORRIDOR_MASON_ENCOUNTER.title` | `残廊石匠与拱柱`（不变） | `Corridor Mason & Pillar` → **`Corridor Mason and Pillar`** |
| `encounters.json` | `THINGS_SUN_AND_MOON_BOSS_ENCOUNTER.title` | `杰作 #A0002 日 · #A0003 月`（不变） | `Masterpieces #A0002 & #A0003` → **`Masterpieces #A0002 Sun and #A0003 Moon`** |
| `encounters.json` | `THINGS_TICKET_INSPECTOR_ENCOUNTER.title` | `列车检票员与售票员`（不变） | `Ticket Inspector & Seller` → **`Ticket Inspector and Seller`** |
| `encounters.json` | `THINGS_CORSAIR_GALLEON_ENCOUNTER.title` | `铁帆海盗船`（不变） | `Ironclad Corsair` → **`Ironsail Corsair`** |
| `encounters.json` | `THINGS_TEAPOT_CRAB_SEAGULL_ENCOUNTER.title` | `茶壶蟹与煤烟海鸥`（不变） | `Teapot Crabs & Soot Gull` → **`Teapot Crabs and Soot Gull`** |
| `encounters.json` | `THINGS_UNFRAMED_PORTRAIT_ENCOUNTER.title` | `越框肖像画与静物陪框`（不变） | `Unframed Portrait & Still-Life` → **`Unframed Portrait and Still-Life`** |
| `encounters.json` | `THINGS_GILDED_SCARAB_ENCOUNTER.title` | `逃跑的黄金甲虫`（不变） | `The Gilded Scarab` → **`Fleeing Gilded Scarab`** |
| `monsters.json` | `THINGS_CORSAIR_GALLEON.name` | `铁帆海盗船`（不变） | `Ironclad Corsair` → **`Ironsail Corsair`** |
| `acts.json` | `THINGS_JOURNEY.title` | `征程`（不变） | `The Journey` → **`Journey`** |
| `acts.json` | `THINGS_JOURNEY.railway_station.title` | `海滨铁道站台` → **`列车站点`** | `Coastal Railway Station` → **`Railway Station`** |
| `acts.json` | `THINGS_JOURNEY.topbar_dual_boss_a10.title` | `{CorridorBoss} & {RailBoss}` → **`{CorridorBoss} + {RailBoss}`** | `{CorridorBoss} & {RailBoss}` → **`{CorridorBoss} + {RailBoss}`** |
| `rest_site_ui.json` | `OPTION_THINGS_WIND_FINCH.name` | `组装上弦` → **`上弦`** | `Wind Up`（不变） |
| `rest_site_ui.json` | `OPTION_THINGS_OVERCLOCK_FINCH.name` | `超频改弦` → **`超频`** | `Overclock`（不变） |
| `events.json` | `THINGS_ROTATING_BINDERY.title` | `旋转书库的活字装订台` → **`旋转装订台`** | `The Rotating Bindery`（不变） |

*(另 3 个事件选项标题去除 `「」`：`THINGS_LENDING_VINE...GIVE.title`、`THINGS_WALL_CRACK_LEDGER...PAWN_RELIC.title`、`THINGS_MOONPHASE_WELL...CONFIRM_TRADE.title`。)*

### 4.2 代表性描述精修摘录

- **药水 `THINGS_MERCHANTS_REBATE.description`**：
  - 前：`仅可在非战斗中投向[gold]商人[/gold]。使你于该商店购买的下一件商品立减[blue]{Discount}%[/blue]（[gold]5折[/gold]），完成一次购买或离开商店后失效。`
  - 后：`仅可在非战斗中投掷给[gold]商人[/gold]。你在该商店购买的下一件商品降价[blue]{Discount}%[/blue]，购买或离开后失效。`（ENG `Can ONLY` → `Can only`）
- **遗物 `THINGS_GILDED_PASS.description`**：
  - 前：`当你将要阵亡时，改为保留[blue]1[/blue]点生命并获得[gold]{Gold}[/gold][gold]金币[/gold]，随后消耗你的全部[gold]金币[/gold]……（仅生效一次）。`
  - 后：`当你的生命值将要降低至[blue]0[/blue]或以下时，改为保留[blue]1[/blue]点生命并获得[blue]{Gold}[/blue][gold]金币[/gold]，然后失去全部[gold]金币[/gold]……（仅能起效一次）。`（对齐原版 `LIZARD_TAIL`）
- **卡牌 `THINGS_PHILOSOPHER_STONE_CARD.description`**：
  - 前（ENG）：`While in your [gold]Draw[/gold], [gold]Hand[/gold], or [gold]Discard Pile[/gold], at the start of every {Turns} turns, [gold]Upgrade[/gold] {Cards} other random card there this combat.`
  - 后（ENG）：`While in your [gold]Draw Pile[/gold], [gold]Hand[/gold], or [gold]Discard Pile[/gold], every {Turns} turns at the start of your turn, [gold]Upgrade[/gold] {Cards} other random {Cards:plural:card|cards} across those piles for this combat.`（ZHS `其中` → `这些牌堆中的`）
- **事件 `THINGS_GILDED_SCARAB_EVENT...AMBUSH_SCARAB.description`**：
  - 前：`非致命战斗。伤害<[blue]{Tier2Dmg}[/blue]得[blue]{Tier1Gold}[/blue]金；≥[blue]{Tier2Dmg}[/blue]得[blue]{Tier2Gold}[/blue]金与[gold]药水[/gold]；≥[blue]{Tier3Dmg}[/blue]得[blue]{Tier3Gold}[/blue]金与[gold]稀有遗物[/gold]。`
  - 后：`非致命战斗。伤害<[blue]{Tier2Dmg}[/blue]得[blue]{Tier1Gold}[/blue][gold]金币[/gold]。≥[blue]{Tier2Dmg}[/blue]得[blue]{Tier2Gold}[/blue][gold]金币[/gold]和[gold]药水[/gold]。≥[blue]{Tier3Dmg}[/blue]得[blue]{Tier3Gold}[/blue][gold]金币[/gold]和[gold]稀有遗物[/gold]。`
- **事件 `THINGS_BITTER_QUARREL...BACK_UNDERDOG.description`（ENG）**：
  - 前：`Fight both ([blue]{FrontHpPct}%[/blue] HP + [green]{VulnAmt}[/green] Vuln, [blue]{BackHpPct}%[/blue] HP)...`
  - 后：`Fight both. Front at [blue]{FrontHpPct}%[/blue] HP with [blue]{VulnAmt}[/blue] [gold]Vulnerable[/gold], back at [blue]{BackHpPct}%[/blue] HP...`
- **遭遇 `THINGS_CORSAIR_GALLEON_ENCOUNTER.loss`**：
  - 前：`{character}在碧海拍岸的残破车厢里，倒在了[gold]{encounter}[/gold]的跳帮滑索与侧舷炮火之下。`（38 净字）
  - 后：`{character}倒在了[gold]{encounter}[/gold]的侧舷炮火下。`（17 净字，对齐原版遭遇阵亡句节奏）

### 4.3 临时脚本与基线留存（均位于会话 `scratch/`，未污染仓库）

- 基线备份：`before_loc_t2/{zhs,eng}/*.json`
- 画像与审计：`profile_t2.py`、`profile_t2_detail.py`、`profile_events_tags.py`、`dump_events_candidates.py`
- 补丁与校验：`polish_t2_tables.py`、`polish_t2_events.py`、`lint_t2.py`、`gen_t2_delivery.py`
- 隔离构建验证产物：`v114_bin/STS2_Things.dll`、`STS2_Things_t2.pck`

### 4.4 GIF / 视觉展示说明

本轮为**纯本地化文案对齐与 C# 悬停提示/变量绑定精修**，不涉及任何 Spine 动画、美术资产、场景排版或 VFX 改动，因此**无需录制 GIF**；全部文案与 SmartFormat 变量已通过 10 套无头 Godot 4.5.1 原生探针（9,447+ 断言）实测渲染。

---

## 5. 审计发现的后续待跟进项（超出本轮文风边界，未擅自修改）

1. **`Powers/ThingsPrismRefractionPower.cs`**（并发文件）：内容层含 `#if` 预处理器指令，阻塞 `verify_project.py` 与 `build.ps1`。
2. **`tools/MerchantPairProbe/DepthsProbeNode.cs:116`**：既有断言匹配 `"Two merchants"`，但 `eng/events.json:3` 为 `"two [purple]fake merchants[/purple]"`。
3. **`Modifiers/ThingsMerchantRebatePricePolicy.cs:37,104,107-117`**：半价状态存于 `ConditionalWeakTable`（读档丢失）、倍率硬编码 `0.5m` 未读 `Discount`、购买商人讨价还价覆盖项仍会消耗半价。
4. **`Relics/ThingsStarRailTimetable.cs:85-106` vs `Cards/ThingsStampBookQuest.cs:110-123`**：两者对 `Ancient` 与 `RailBossCoord` 的房间归类不一致（`StampBookQuest` 会把铁道 Boss 计入长廊印章）。
5. **`Relics/ThingsWetOilPaint.cs:49-50`**：在非想象之兽战斗中，`ThingsScribbled` 悬停提示仍提及 Boss 回合末增益。
6. **`Cards/ThingsPhilosopherStoneCard.cs:84-86`**：忽略 `DynamicVars.Cards.IntValue` 固定升 1 张（当前 `MaxUpgradeLevel => 0` 暂安全）。
7. **探针覆盖缺口**：`scripts/verify_pck.gd:485-539` 仅枚举前 21 瓶药水；`DepthsLocalizationSweep.cs:262-288` 漏扫 2 条新 `DREAD.*` 与商人半价台词；`DepthsProbeNode.cs:316` 需适配 Act 3；`test-act1-minigame-events.ps1` 需补原版 PCK 挂载。
