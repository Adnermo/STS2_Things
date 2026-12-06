# 第三幕「征程」非 Boss 怪物 Buff 描述精简交付

- **日期**：2026-12-06
- **模组版本**：`v3.0.0`（未升版，未改动 Steam `mods/`，未发布）
- **变更性质**：纯双语本地化精简（`zhs` / `eng` `powers.json`），零 `.title` 改动、零内部 ID 改动、零 C# 逻辑/数值改动
- **关联前序**：[全表本地化原版文风深度对齐交付](full-localization-vanilla-style-polish-20261206.md) · [Buff/卡牌首轮原版文风精修交付](buff-and-card-vanilla-style-polish-20261205.md)

---

## 1. 成品清单与量化指标

响应玩家反馈「三层精英与遭遇战怪物 Buff 描述过长、阅读负担重」，按确认口径（**范围 A1**：第三幕全部 19 组非 Boss 遭遇——6 精英 + 10 常规 + 3 弱敌，共 **33 个**活跃怪物能力，排除 2 位三层 Boss `想象之兽` / `日月双星`；**深度 A2**：原版简洁档，砍重型条目约 40%–55%，目标纯文本约 25–55 字）完成以下精简：

### 修改文件

- [zhs/powers.json](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/powers.json)（修改 **84** 个键，LF 换行、UTF-8 无 BOM）
- [eng/powers.json](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/powers.json)（修改 **84** 个键，LF 换行、UTF-8 无 BOM）
- **合计**：**29 个能力 / 168 个键**（另有 **4 个**本已简短的能力原样保留：`THINGS_TOTAL_ECLIPSE_POWER` 食冕 `16` 字、`THINGS_MISPRINT_TEMP_STRENGTH_POWER` 拓印 `16` 字、`THINGS_BOILING_SHELL_POWER` 沸壳 `27` 字、`THINGS_GLOOM_POWER` 晦暗 `31` 字；以及 `THINGS_PRISM_REFRACTION_POWER.aloneDescription` 与 `THINGS_FROST_BIND_POWER.{description,smartDescription}` 原样保留）。

> [!NOTE]
> 并发说明：会话期间相邻任务同步修改了第二幕 `THINGS_RADIO_RECEPTION_POWER` 的 `description`/`smartDescription`（移除能力牌计数与频蚀），本轮脚本仅按键精确写入上述 84 个三层键，**完整保留该并发改动**，且下方统计已将其隔离，不混入本轮降幅。

### 字符分布对照（同口径去噪字符）

> 统计口径：剥离 BBCode 标签（`[tag]`/`[/tag]`），将每个 SmartFormat 占位符 `{...}` 替换为单字符 `0`，中文去除空白字符，英文合并连续空白。

| 指标集合 | 样本数 | p50 | p75 | p90 | p95 | max | 累计字符变化 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| 原版 `v0.114.0` `smartDescription`（ZHS 基准） | 301 | 19.0 | 24.0 | 27.0 | 30.0 | 44 | — |
| 三层 33 非 Boss `smartDescription` · 精简前 | 33 | 48.0 | 61.0 | 73.8 | — | 97 | — |
| **三层 33 非 Boss `smartDescription` · 精简后** | **33** | **33.0** (-31%) | **41.0** (-33%) | **46.6** (-37%) | — | **56** (-42%) | — |
| 三层 33 非 Boss 全描述键（不含 `.title`）· 精简前 | 98 | 42.5 | 56.0 | 73.3 | — | 105 | — |
| **三层 33 非 Boss 全描述键（不含 `.title`）· 精简后** | **98** | **30.0** (-29%) | **36.0** (-36%) | **45.0** (-39%) | — | **56** (-47%) | — |
| 全模组 `smartDescription`（隔离 `收音`）· 前 → 后 | 107 | 35.0 → **31.0** | 51.5 → **44.0** | 70.0 → **56.4** | 76.0 → **69.7** | 115 | — |
| 本轮改动 84 键累计 · **ZHS** | 84 | — | — | — | — | — | `4,188 → 2,674` (**-36.2%**) |
| 本轮改动 84 键累计 · **ENG** | 84 | — | — | — | — | — | `12,886 → 8,208` (**-36.3%**) |

> 精简后，**全模组最长 `smartDescription` Top 8 中已无任何三层非 Boss 怪物 Buff**（最长三层非 Boss 条目为 `THINGS_TIMEWARP_CLOCK_POWER.smartDescription`，`{var}→0` 口径 `56` 字、按 `18:00`/`24` 等典型渲染值计约 `60` 字，因原生探针锁死全部 6 个实时占位符）。

---

## 2. 精简原则、复核微调与合同守卫

### 精简裁剪原则（A2 原版简洁档）

1. **删除已被敌人意图栏直显的招式数值**：如 `餐桌礼仪` 中 `买单`/`掀桌！` 的伤害/格挡、`车速` 中 `急刹` 基础伤与 `甩链` 3 连击细节、`锅炉气压` 中 `溅火星` 3 连击细节等。
2. **删除已被 `ExtraHoverTips` 悬停提示覆盖的规则复述**：如 `着火`（`X` 张牌后消耗、仅在手牌倒数、跨回合保留）、`冻结`、`杂票`（未打出扣 `20` 金币）、`炉渣炭块` 等均保留核心触发与参数 `[blue]{Ticks}[/blue]` / `[blue]{ScrapCount}[/blue]`，去掉内联教学括号。
3. **收拢多人缩放括号与微规则尾注**：去除「（多人按存活人数调整）」「（向下取整，归零及无层数的移除，灾厄不受影响）」「（不影响牌组）」等长括号；实际实时阈值仍通过 `DynamicVars` 直接呈现在数字中。
4. **保留关键防误导信息与实时计数器**：
   - `时光回表` 保留 **「归零时不结束回合 / Resetting doesn't end your turn」**，防止一代时间吞噬者老玩家误判。
   - 全部 4 组分支状态描述（`车速`、`锅炉气压`、`跳帮滑索`、`餐桌礼仪`、`衔牌`、`余烬`、`蚀日`、`烈日面/静月面`、`入画`、`余孽手势`、`日/月轮主宰`、`危柱`）均保持实时剩余次数与状态提示。

### 全量 84 键逐条复核微调（3 处）

- `THINGS_BLADE_TYPE_STAMP_POWER` / `THINGS_SHIELD_TYPE_STAMP_POWER`（ZHS `.description` & `.smartDescription`）：`回合结束时翻转` → **`其回合结束时翻转`**，避免紧跟 `你的回合内` 后产生「玩家回合结束即翻面」的歧义（与英文 `after its turn` 一致）。
- `THINGS_NIGHTWATCH_POWER`（ENG `.description` & `.smartDescription`）：`gaining ... [gold]Vulnerable[/gold], [gold]Weak[/gold], and [gold]Stun[/gold]` → **`gaining ... [gold]Vulnerable[/gold] and [gold]Weak[/gold] and becoming [gold]Stunned[/gold]`**，避免把非叠加状态 `Stun` 并列到 `gaining 2`。
- `THINGS_BEAK_SNATCH_POWER`（ENG `.smartDescription` / `.armedDescription` / `.holdingDescription`）：`Hit ... times` → **`Hit with ... Attacks`**，明确仅攻击命中计数（与中文 `攻击命中` 及 `.description` 对齐）。

### 严格保留的探针与 C# 合同

| 探针 / 规则来源 | 约束内容 | 状态 |
| --- | --- | --- |
| `tools/TimewarpPocketwatchProbe/TimewarpPocketwatchProbeNode.cs:168-173` | `THINGS_TIMEWARP_CLOCK_POWER.smartDescription`（中英）必须含字面 `{ClockTime}` `{DayCount}` `{HoursRemaining}` `{StrengthGain}` `{BlockGain}` `{StatusCount}`（禁止内嵌 `:plural:`） | 已保留并实测通过 |
| `tools/CaveGodProbe/StainedGlassSparrowsActionRegression.cs:539-541` | `THINGS_PRISM_REFRACTION_POWER.aloneDescription` 须含 `"没有存活队友"` / `"No living allies"` | 未改动并实测通过 |
| `tools/CaveGodProbe/CorsairGalleonActionRegression.cs:1861-1863` | `THINGS_VOLATILE_KEG_POWER.smartDescription` 须渲染实时 `{ShipDamage}`（1P–4P：`24/58/86/115`） | 已保留并实测通过 |
| `CoalbellyFurnace` / `CorsairGalleon` 探针格式化 | 仅绑定 `DynamicVars`（不注入 `OwnerName`/`Amount`/`IsMultiplayer`） | 已遵守并实测通过 |
| `UnframedPortraitActionRegression.cs:469` | `THINGS_CANVAS_RETREAT_POWER.framedDescription` 零变量格式化 | 已遵守并实测通过 |
| `sts2_localization_audit` 占位符对称性 | 中英逐键 `{Placeholder}` 去重集合与 BBCode 标签计数完全一致 | `0` 偏差通过 |

> [!TIP]
> 可选 C# 后续项（本次按纯本地化边界未改 C#）：`ThingsServiceCartPower.ExtraHoverTips` 当前挂载 `Block` 与 `ThingsTableMannersPower`，未挂载 `VulnerablePower` 悬停提示；若后续顺手改代码可补入。另 `THINGS_SKEWER_SPICE_POWER` / `THINGS_OYSTER_AGILITY_POWER` 继承原版 `TemporaryStrengthPower` / `TemporaryDexterityPower`，运行时读原版键，未触碰。

---

## 3. 衍生明细与验证矩阵

### 29 个精简能力逐项对比表（按精简前 ZHS 最长句降序）

| Buff (`powers.json`) | 中文名 | 改键数 | ZHS 最长句（前 → 后） | ZHS 累计（前 → 后 / 降幅） | ENG 累计降幅 |
| --- | --- | ---: | ---: | ---: | ---: |
| `THINGS_TIMEWARP_CLOCK_POWER` | 时光回表 | 2 | 105 → **56** | 202 → **105** (-48%) | -46% |
| `THINGS_CORSAIR_LINES_POWER` | 跳帮滑索 | 4 | 103 → **52** | 288 → **154** (-47%) | -45% |
| `THINGS_TRAIN_SPEED_POWER` | 车速 | 5 | 100 → **49** | 346 → **193** (-44%) | -47% |
| `THINGS_TABLE_MANNERS_POWER` | 餐桌礼仪 | 4 | 93 → **44** | 230 → **115** (-50%) | -50% |
| `THINGS_BOILER_PRESSURE_POWER` | 锅炉气压 | 4 | 86 → **51** | 237 → **149** (-37%) | -35% |
| `THINGS_NIGHTWATCH_POWER` | 巡夜 | 2 | 74 → **48** | 140 → **92** (-34%) | -36% |
| `THINGS_FARE_INSPECTION_POWER` | 验票 | 2 | 73 → **44** | 140 → **80** (-43%) | -48% |
| `THINGS_ASTROLABE_SUN_FACE_POWER` | 烈日面 | 3 | 72 → **48** | 191 → **131** (-31%) | -38% |
| `THINGS_SERVICE_CART_POWER` | 供膳 | 2 | 67 → **41** | 125 → **77** (-38%) | -36% |
| `THINGS_GREEDY_TOME_POWER` | 噬页 | 2 | 65 → **45** | 121 → **89** (-26%) | -29% |
| `THINGS_SOLAR_ECLIPSE_POWER` | 蚀日 | 3 | 63 → **43** | 154 → **108** (-30%) | -26% |
| `THINGS_VAKUU_PROXY_POWER` | 反客为主 | 3 | 58 → **44** | 142 → **94** (-34%) | -31% |
| `THINGS_BLADE_TYPE_STAMP_POWER` | 刃字印 | 2 | 56 → **40** | 111 → **78** (-30%) | -35% |
| `THINGS_CANVAS_RETREAT_POWER` | 入画 | 3 | 53 → **36** | 146 → **107** (-27%) | -37% |
| `THINGS_TETRA_REFOLD_POWER` | 重构 | 2 | 53 → **45** | 106 → **90** (-15%) | -24% |
| `THINGS_GREEDY_COUNT_POWER` | 书页印记 | 2 | 53 → **34** | 103 → **68** (-34%) | -32% |
| `THINGS_ARSONIST_PYRO_POWER` | 纵火狂 | 2 | 51 → **23** | 99 → **46** (-54%) | -49% |
| `THINGS_BEAK_SNATCH_POWER` | 衔牌 | 4 | 49 → **27** | 161 → **98** (-39%) | -30% |
| `THINGS_ASTROLABE_MOON_FACE_POWER` | 静月面 | 3 | 47 → **33** | 121 → **84** (-31%) | -22% |
| `THINGS_CRUMBLING_PILLAR_POWER` | 危柱 | 3 | 47 → **36** | 120 → **88** (-27%) | -20% |
| `THINGS_VOLATILE_KEG_POWER` | 殉爆 | 3 | 45 → **33** | 115 → **88** (-23%) | -10% |
| `THINGS_COMPOSITION_ANCHOR_POWER` | 锚点 | 2 | 45 → **32** | 89 → **64** (-28%) | -35% |
| `THINGS_ARSONIST_EMBER_POWER` | 余烬 | 4 | 43 → **20** | 152 → **75** (-51%) | -49% |
| `THINGS_LUNAR_DOMINION_POWER` | 月轮主宰 | 4 | 39 → **32** | 107 → **81** (-24%) | -25% |
| `THINGS_SOLAR_DOMINION_POWER` | 日轮主宰 | 4 | 39 → **32** | 107 → **81** (-24%) | -26% |
| `THINGS_FROST_BIND_POWER` | 霜缚 | 1 | 39 → **20** | 39 → **20** (-49%) | -60% |
| `THINGS_SHIELD_TYPE_STAMP_POWER` | 盾字印 | 2 | 38 → **32** | 75 → **62** (-17%) | -21% |
| `THINGS_PRISM_REFRACTION_POWER` | 彩窗折射 | 2 | 37 → **28** | 73 → **55** (-25%) | -31% |
| `THINGS_VAKUU_HAND_STANCE_POWER` | 余孽手势 | 5 | 36 → **25** | 148 → **102** (-31%) | -32% |

### 代表性重型精英 / 遭遇前后对比节选（`.smartDescription`）

- **时光回表（`THINGS_TIMEWARP_CLOCK_POWER`）**
  - 前：`当前时刻[gold]{ClockTime}[/gold]（第[blue]{DayCount}[/blue]日，还差[blue]{HoursRemaining}[/blue]小时）。{CardsPerHour:choose(1):每打出一张牌|每累计打出[blue]{}[/blue]张牌}前进[blue]1[/blue]小时。归零时不结束你的回合，[gold]{OwnerName}[/gold]的负面效果层数减半（向下取整，归零及无层数的移除，[gold]灾厄[/gold]不受影响），获得[blue]{StrengthGain}[/blue]点[gold]力量[/gold]和[blue]{BlockGain}[/blue]点[gold]格挡[/gold]，并将[blue]{StatusCount}[/blue]张[gold]晕眩[/gold]加入{IsMultiplayer:每名存活玩家的|你的}[gold]弃牌堆[/gold]。`
  - 后：`[gold]{ClockTime}[/gold]（第[blue]{DayCount}[/blue]日，剩[blue]{HoursRemaining}[/blue]小时）。{CardsPerHour:choose(1):每打一张牌|每打[blue]{}[/blue]张牌}前进[blue]1[/blue]小时。归零时不结束回合，负面减半，获得[blue]{StrengthGain}[/blue][gold]力量[/gold]、[blue]{BlockGain}[/blue][gold]格挡[/gold]，向[gold]弃牌堆[/gold]加[blue]{StatusCount}[/blue]张[gold]晕眩[/gold]。`
- **跳帮滑索（`THINGS_CORSAIR_LINES_POWER`）**
  - 前：`存活[gold]滑索锚座[/gold][blue]{Lines}[/blue]条。跳帮回合每条召唤[blue]1[/blue]台不同的海盗机兵（场上至多同时存活[blue]3[/blue]台），斩断后无法复原。斩断所有滑索会移除所有[gold]格挡[/gold]、给予[blue]{Vulnerable}[/blue]层[gold]易伤[/gold]、使其[gold]击晕[/gold]进入[gold]断缆[/gold]，随后转入纯炮击循环。击沉船体即赢得战斗。`
  - 后：`存活[blue]{Lines}[/blue]条[gold]滑索锚座[/gold]，跳帮时各召[blue]1[/blue]台机兵（上限[blue]3[/blue]）。全断后清[gold]格挡[/gold]、获得[blue]{Vulnerable}[/blue]层[gold]易伤[/gold]并[gold]击晕[/gold]。击沉船体即胜。`
- **车速（`THINGS_TRAIN_SPEED_POWER`）**
  - 前：`当前[blue]{Gear}[/blue]/[blue]{MaxGear}[/blue]档（再打出[blue]{CardsRemaining}[/blue]/[blue]{CardsPerGear}[/blue]张牌提速）。达[blue]3[/blue]档起所有玩家多抽[blue]1[/blue]张牌且[gold]甩链[/gold]增至[blue]3[/blue]次。达[blue]5[/blue]档时随机丢弃最多[blue]{RedlineDiscard}[/blue]张[gold]手牌[/gold]并改为[gold]急刹[/gold]（基础[blue]{BrakeDamage}[/blue]点伤害、丢弃剩余[gold]手牌[/gold]、归[blue]0[/blue]档并获得[blue]1[/blue]层[gold]易伤[/gold]）。`
  - 后：`当前[blue]{Gear}[/blue]/[blue]{MaxGear}[/blue]档（再打[blue]{CardsRemaining}[/blue]张升档）。[blue]3[/blue]档起多抽[blue]1[/blue]张牌，满档弃[blue]{RedlineDiscard}[/blue]张牌并触发[gold]急刹[/gold]，随后归[blue]0[/blue]并[gold]易伤[/gold]。`
- **餐桌礼仪（`THINGS_TABLE_MANNERS_POWER`）**
  - 前：`本回合已品尝[blue]{EatenThisTurn}[/blue]/[blue]{CalmRequired}[/blue]道菜品，还差[blue]{Remaining}[/blue]道触发[gold]买单[/gold]（[blue]{BillDamage}[/blue]点伤害和[blue]{BillBlock}[/blue]点[gold]格挡[/gold]）。未达[blue]{CalmRequired}[/blue]道时将使用[gold]掀桌！[/gold]（[blue]{OutrageDamage}[/blue]点伤害、[blue]2[/blue]层[gold]虚弱[/gold]和[blue]2[/blue]点[gold]力量[/gold]）。`
  - 后：`本回合已吃[blue]{EatenThisTurn}[/blue]/[blue]{CalmRequired}[/blue]道（未达则[gold]掀桌！[/gold]）。再吃[blue]{Remaining}[/blue]道触发[gold]买单[/gold]。`
- **锅炉气压（`THINGS_BOILER_PRESSURE_POWER`）**
  - 前：`当前气压[blue]{Pressure}[/blue]/[blue]{MaxPressure}[/blue]（再打出[blue]{Remaining}[/blue]张[gold]炉渣炭块[/gold]爆门）。达[blue]{RedlineThreshold}[/blue]时[gold]溅火星[/gold]增至[blue]3[/blue]次，自身加压止于此值。达[blue]{MaxPressure}[/blue]时移除所有[gold]格挡[/gold]、获得[blue]{Vulnerable}[/blue]层[gold]易伤[/gold]并转为[gold]泄压[/gold]。`
  - 后：`气压[blue]{Pressure}[/blue]/[blue]{MaxPressure}[/blue]（再打[blue]{Remaining}[/blue]张[gold]炉渣炭块[/gold]爆门）。满压时清[gold]格挡[/gold]、获得[blue]{Vulnerable}[/blue]层[gold]易伤[/gold]并[gold]击晕[/gold]，[gold]泄压[/gold]后归[blue]0[/blue]。`
- **验票（`THINGS_FARE_INSPECTION_POWER`）**
  - 前：`剩余[blue]{Amount}[/blue]个查验回合。若未攻击任一方，查验结束时合计扣除每名玩家[blue]{FareGold}[/blue][gold]金币[/gold]并结束战斗。攻击任一方会使其敌对，首轮将[blue]{ScrapCount}[/blue]张[gold]杂票[/gold]加入[gold]手牌[/gold]（未打出每张扣[blue]{ScrapGold}[/blue][gold]金币[/gold]）。`
  - 后：`剩余[blue]{Amount}[/blue]回合。未攻击时扣[blue]{FareGold}[/blue][gold]金币[/gold]并结束战斗。攻击会使其敌对，并加入[blue]{ScrapCount}[/blue]张[gold]杂票[/gold]。`
- **纵火狂（`THINGS_ARSONIST_PYRO_POWER`）**
  - 前：`[gold]烧手牌[/gold]会给予{IsMultiplayer:每名存活玩家|你}[gold]余烬[/gold]，下回合抽牌后使所有[gold]手牌[/gold][gold]着火[/gold]（[blue]{Ticks}[/blue]张牌后[gold]消耗[/gold]）。[gold]{OwnerName}[/gold]的其余招式会将[gold]灼伤[/gold]加入[gold]弃牌堆[/gold]。`
  - 后：`[gold]烧手牌[/gold]会给予[gold]余烬[/gold]，下回合使所有[gold]手牌[/gold][gold]着火[/gold]（[blue]{Ticks}[/blue]）。`

### 验证矩阵（分层如实记录）

| 层级 | 检查项 | 结果 | 备注 |
| --- | --- | --- | --- |
| 静态 / MCP | `sts2_localization_audit` (`zhs/powers.json` vs `eng/powers.json`) | **PASS** | `entries: 414`, `missing_keys: []`, `extra_keys: []`, `issue_count: 0`, `valid: true`（3 处微调后已复跑） |
| 静态 / 编码 | LF / UTF-8 无 BOM / `.title` 零变更 / `[n]` 零残留 / 中英 BBCode 标签逐键对称 | **PASS** | `CRLF=False`, `BOM=False`, `Hard errors: 0`, `TAG PARITY WARN: 0` |
| 静态 / 仓库 | `python STS2_Things/scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS` |
| 整包构建 | `build.ps1 -TargetVersion v114.0` | **阻塞于无关文件** | `prepare_act2_boss_music.py` 写 `music/cave_god/cave_god_boss_theme.wav.import` 时遇 `PermissionError: [Errno 13]`（无关音轨导入文件）；未污染 `build/v114.0/` |
| 隔离编译 | `dotnet build STS2_Things.csproj -c Release` (`v114.0`) → `scratch/v114_bin_t3/` | **PASS** | `0` 错误 `0` 警告（2.26s）；本轮零 C# 改动 |
| 隔离 PCK | Godot 4.5.1 `--headless --editor --export-pack "STS2 PCK"` → `scratch/STS2_Things_t3.pck` | **PASS** | `[ DONE ] savepack`（`659.84 MB`），零违禁目录，仅 2 条既有无害 `.NET Sdk 10.0.7` 编辑器插件 stderr；微调后已重导 |
| PCK 校验 | `verify_project.py --pck` + `verify_pck.gd` | **PASS** | `source audit: PASS` & `PCK runtime asset contract: PASS`（均针对最终 PCK） |
| 原生探针 · 首波（4 套） | `timewarp-pocketwatch` / `vakuu-remnant` (**753**) / `journey-events` (**4,189**) / `corsair-galleon` (**722**) | **4/4 PASS** | 跑于微调前首版 `t3.pck`；3 处微调均不涉及此 4 套探针覆盖的能力 |
| 原生探针 · 顺序波（16 套） | `coalbelly-furnace` (**372**) · `brake-fiend` (**93**) · `dining-car-waiter` (**232**) · `stained-glass-sparrows` · `unframed-portrait` (**371**) · `ticket-inspector` (**73**) · `teapot-seagull` (**107**) · `misprint-type-imps` (**214**) · `greedy-tome` · `eclipse-devourer` · `lantern-snuffer` · `arsonist` · `twin-astrolabe` · `tetra-construct` · `corridor-mason` · `sun-moon-totems` | **16/16 PASS** | **全部跑于最终 `t3.pck`**（含全部 3 处微调对应的 `lantern-snuffer`、`teapot-seagull`、`misprint-type-imps`） |
| 探针合计 | 覆盖全部 **29/29** 改动能力 | **20/20 PASS** | 明示计数 **7,126** 项断言/检查 + 10 套无计数 `PASS` |
| Steam 实机 | 客户端局内悬停框目视与双语切换 | **未测** | 需下次全量出包安装至 Steam `mods/` 后实机复核 |

### 临时脚本与备份位置（未写入仓库）

- 改前快照：`scratch/before_loc_t3/{zhs,eng}/powers.json`
- 批处理与差异产物：[condense_act3_powers.py](file:///C:/Users/adner/.gemini/antigravity/brain/4659100a-6751-42f8-a107-c749abb7598f/scratch/condense_act3_powers.py) · [all_84_diff_review.txt](file:///C:/Users/adner/.gemini/antigravity/brain/4659100a-6751-42f8-a107-c749abb7598f/scratch/all_84_diff_review.txt) · [run_cavegod_act3_t3.ps1](file:///C:/Users/adner/.gemini/antigravity/brain/4659100a-6751-42f8-a107-c749abb7598f/scratch/run_cavegod_act3_t3.ps1)

---

## 4. 视觉与 GIF 说明

本轮为纯文本本地化精简，未改动任何立绘、Spine 骨骼、动画、着色器、UI 场景或音频资源，故无需录制 GIF。
