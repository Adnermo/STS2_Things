# 第二幕「深处」& 第三幕「征程」战斗文本全量精简与术语修正交付

- **日期**：`2026-12-07`
- **基线提交**：`3e4bae83`（`v3.0.3`；未改动 `<Version>`、未改动任何 `.cs` 源码、未覆盖 `build/v114.0/` / `build/v111.1/` 与 Steam `mods/`）
- **需求范围（经用户 3 项确认）**：
  1. **覆盖范围**：战斗内全套 5 张双语表（`powers.json`、`intentgraph.json`、`cards.json`、`afflictions.json`、`relics.json`），不改 `events.json` 叙事页。
  2. **精简力度与边界**：强力原版档、**纯双语本地化、零 C# 改动**（保留全部 SmartFormat 占位符、探针强断言标签与核心数值，去除重复 Buff 复述及 `ceil()/round()/max()/P×1.2` 等代码风多人公式）。
  3. **想象之兽与陈旧招式名一并精修**：同步精简 `潦草涂鸦`，并全量排查修正二/三幕 `intentgraph.json` 中 **19 处中文 + 29 处英文** 陈旧招式/怪物/能力术语及 **4 处** 第二幕 `powers.json` 精度瑕疵。

---

## 1. 成品清单与实机渲染预览

### 1.1 修改文件清单（`STS2_Things/localization/{zhs,eng}/`）

| 表文件 | 总键数 | 本次生效精简键数（每语种） | 同仓并发保留键数（未覆盖） | 文件换行 / 编码 |
| --- | ---: | ---: | ---: | --- |
| `powers.json` | `432` | **`81`**（双语 `162` 条） | `12`（`5` 重叠 + `7` 并发独占） | `LF` · UTF-8 无 BOM |
| `intentgraph.json` | `398` | **`241`**（双语 `482` 条） | `0` | `LF` · UTF-8 无 BOM |
| `cards.json` | `126` | **`14`**（双语 `28` 条） | `4`（`1` 重叠 + `3` 并发独占） | `LF`（并发写入由 CRLF 改为 LF）· UTF-8 无 BOM |
| `afflictions.json` | `63` | **`8`**（双语 `16` 条） | `0` | `LF` · UTF-8 无 BOM |
| `relics.json` | `127` | **`9`**（双语 `18` 条） | `0` | `CRLF` · UTF-8 无 BOM |
| **合计** | **`1,146`** | **`353` / 语种（`706` 条）** | **`16` / 语种** | **零 C# 改动** |

> 备份说明：修改前 10 份原始 JSON 完整备份于临时目录 `scratch/before_t6/{zhs,eng}/`。

### 1.2 原生 OpenGL 3 实机渲染总览（13 面板拼图）

> 本次改动属于**纯静态本地化文本与 `IntentGraph2` 面板注解 UI**，无新骨骼/粒子/着色器动态演出，因此以 `v114.0` 原生 OpenGL 3（RTX 5070 + `IntentGraph2 v1.7.1`）实机渲染拼图 [`docs/previews/act2-act3-text-condense-20261207.png`](../previews/act2-act3-text-condense-20261207.png)（`2400×2544`）替代动态 GIF。

![第二/三幕战斗文本全量精简 IntentGraph2 原生 OpenGL 3 实机渲染预览](../previews/act2-act3-text-condense-20261207.png)

*13 面板均经逐张原图与总览拼图人工视觉复核：零裁切、零文字重叠、零缺失图标，全部琥珀色角标对应的陈旧招式/能力名与上方 live 意图节点标签 100% 一致。*

---

## 2. 量化统计、精简原则与代表对照

### 2.1 分表字数降幅与长文本分布

统计口径（`split_sibling_stats_t6.py` `render_len`）：去除 BBCode 标签（`[gold]`、`[blue]` 等）与换行符，平衡括号解析 SmartFormat 条件分支（`{IsMultiplayer:多人|单人}` 取单人分支，普通占位符按 `1` 字符计），**仅统计本次实际生效的 353 键/语种**（不计入同仓并发改写的 16 键）。

| 表文件 | 生效键数 | ZHS 精简前→后（降幅） | ENG 精简前→后（降幅） | 全表 ZHS `≥50` 字 | 全表 ZHS `≥80` 字 | 全表 ZHS `≥100` 字 | 全表 ZHS `≥120` 字 |
| --- | ---: | --- | --- | ---: | ---: | ---: | ---: |
| `powers.json` | `81` | `4,158 → 2,859`（**`-31.2%`**） | `13,054 → 8,694`（**`-33.4%`**） | `37 → 10` | `2 → 1`\* | `1 → 1`\* | `0 → 1`\* |
| `intentgraph.json` | `241` | `18,802 → 10,688`（**`-43.2%`**） | `41,383 → 25,031`（**`-39.5%`**） | `192 → 116` | `131 → 19` | `85 → 5`\*\* | `49 → 4`\*\* |
| `cards.json` | `14` | `653 → 452`（**`-30.8%`**） | `1,905 → 1,320`（**`-30.7%`**） | `4 → 3` | `2 → 1`\*\*\* | `1 → 1`\*\*\* | `0 → 0` |
| `afflictions.json` | `8` | `378 → 264`（**`-30.2%`**） | `1,272 → 874`（**`-31.3%`**） | **`4 → 0`** | `0 → 0` | `0 → 0` | `0 → 0` |
| `relics.json` | `9` | `460 → 290`（**`-37.0%`**） | `1,271 → 808`（**`-36.4%`**） | **`7 → 0`** | `0 → 0` | `0 → 0` | `0 → 0` |
| **合计** | **`353`** | **`24,451 → 14,553`（`-40.5%`）** | **`58,885 → 36,727`（`-37.6%`）** | **`244 → 129`** | **`135 → 21`** | **`87 → 7`** | **`49 → 5`** |

> \* `powers.json` 本次精简的 **81 键全部 ≤51 字**（最长为 `THINGS_RADIO_RECEPTION_POWER.smartDescription` `51` 字，因需保留 6 个探针强断言 `[blue]` 变量；次长 `47` 字）。全表新增的 1 条 `≥120` 字为同仓并发改写的 `THINGS_VAKUU_PROXY_POWER.description`（原文未覆盖）。  
> \*\* `intentgraph.json` **二/三幕 `≥100` 字 `80 → 0`、`≥120` 字 `45 → 0`**，二/三幕最长注解为 `things.moon_celestial.note_base` / `note_d`（`83` 字，2 行）。全表剩余 `5` 条 `≥100` 字与 `4` 条 `≥120` 字**全部为未触碰的第一幕怪物**（`gravetide`、`legacy`、`fogmog`），前 8 长条均为第一幕。  
> \*\*\* `cards.json` 唯一剩余 `≥80` 字为 `THINGS_BOUND_FOLIO.description` 多分支嵌套 SmartFormat 模板（实机仅渲染单分支约 `20–28` 字，非真实长文本，保留未改）。

### 2.2 13 张拼图面板精准字数变化（ZHS 去换行）

| 幕次 | 怪物 / 形态 | `intentgraph.json` 键 | 字数变化（降幅） | 附带术语修正 |
| --- | --- | --- | --- | --- |
| 第二幕 | 收音水母 `ThingsRadioJellyfish` | `things.radio.note_a0` | `148 → 64`（`-56.8%`） | 移除 `1/N` 双除冗余说明 |
| 第二幕 | 渊墨巨蛸 `ThingsAbyssalInkmaw` | `things.inkmaw.note` | `157 → 77`（`-51.0%`） | `墨浊 → 墨蔽` |
| 第二幕 | 缄默面 `ThingsTowerBastion` | `things.tower_bastion.note_base` | `112 → 76`（`-32.1%`） | `崩落 → 巨石砸落` |
| 第二幕 | 诡笑面 `ThingsTowerMockery` | `things.tower_mockery.note_base` | `132 → 73`（`-44.7%`） | — |
| 第二幕 | 菌根幼弟 `ThingsMycorrhizalBulwark` | `things.myco_bulwark.note_a0` | `125 → 74`（`-40.8%`） | — |
| 第二幕 | 活体巨岩 `ThingsCaveGod` | `things.cave_god_body.note_core_base` | `128 → 81`（`-36.7%`） | `擒拿→抓取`、`石爪→岩之手`、`前掠→夺牌`、`狂怒/苏醒→苏醒/复原` |
| 第三幕 | 餐车侍者 `ThingsDiningCarWaiter` | `things.dining_car_waiter.note_a0` | `159 → 73`（`-54.1%`） | `开餐/续菜/账单 → 上菜/加菜/买单`；移除 `ceil(P/2)` 公式 |
| 第三幕 | 铁帆海盗船 `ThingsCorsairGalleon` | `things.corsair_galleon.note_main_a0` | `133 → 68`（`-48.9%`） | — |
| 第三幕 | 未竟之作 `#A???? 明` | `things.eclipse_celestial.note_base` | `133 → 69`（`-48.1%`） | — |
| 第三幕 | 我（瓦库之余孽）`ThingsVakuuProxy` | `things.vakuu_remnant.note` | `123 → 59`（`-52.0%`） | 指令牌库数量 `29 → 36 张` |
| 第三幕 | 立体之兽（实机单形态） | `things.imagination_beast.lbl_picasso_base` | `46 → 31`（`-32.6%`） | `切分/透视→切面/错位斩`、`空碎片→残片` |
| 第三幕 | 水墨之兽（实机单形态） | `things.imagination_beast.lbl_inkwash_base` | `54 → 37`（`-31.5%`） | `飞瀑/云岚 → 墨瀑/云雾` |
| 第三幕 | 极繁之兽（实机单形态） | `things.imagination_beast.lbl_max_base` | `69 → 43`（`-37.7%`） | `每层 → 每种` 能力 |

### 2.3 五表代表性精简对照（ZHS 原文摘录）

| 键名 | 字数 | 精简前（节选/全文） | 精简后 |
| --- | --- | --- | --- |
| `THINGS_RADIO_RECEPTION_POWER.smartDescription` | `115→51` (`-55.7%`) | 每回合仅计数每名玩家打出的前 `{CardLimit}` 张攻击或技能牌（当前 `{LivingPlayers}` 人存活，本回合已计 `{CapturedCount}/{TeamCardLimit}` 张，满额后停止计数，回合初重置）。攻击牌每张提高 `{AttackPerCard}` 点伤害（已计 `{AttackCount}` 张，当前 `{AttackBonus}` 点）。技能牌每张提高 `{SkillPerCard}` 点基础格挡…每次调频使上限提高 `{TuneGain}` 张。 | 每回合计每人前 `{CardLimit}` 张攻/技牌（`{LivingPlayers}` 人，已计 `{CapturedCount}/{TeamCardLimit}`）。<br>攻击+`{AttackPerCard}` 伤（+`{AttackBonus}`），技能+`{SkillPerCard}` 挡（+`{SkillBonus}`）。调频上限+`{TuneGain}`。 |
| `THINGS_CHROMATIC_FISSION_POWER.largeDescription` | `83→47` (`-43.4%`) | 死亡时，分裂为 `2` 只异色中型异彩史莱姆，各拥有 `{SplitHp}` 点生命。攻击超杀不少于 `{ExcessThreshold}` 点为炽红和苍碧…（含三色职责长括号） | 死亡时分裂为 `2` 只 `{SplitHp}` 生命中型史莱姆：超杀≥`{ExcessThreshold}` 出炽红/苍碧，不足出琥金/炽红，非攻击出苍碧/琥金。 |
| `THINGS_TOWER_PIVOT_POWER.smartDescription` | `76→44` (`-42.1%`) | 每 `2` 回合轮转至下一面石像，未居中时免疫伤害。四面存活时每 `8` 回合发动共鸣。每击碎一面，其余石面获得 `{ShatterStrength}` 点力量并改用转向连击… | 每 `2` 回合轮转，未居中免疫伤害。四面每 `8` 回合共鸣；碎面余面+`{ShatterStrength}` 力量，独存每 `2` 回合+`{FinalStandStrength}` 力量。 |
| `THINGS_REVERSE_CURRENT_POWER.description` | `73→41` (`-43.8%`) | 每回合抽牌后，将你上回合最后打出的可回流牌放回手牌，本回合耗能减少 `1`。打出回流牌使其获得 `2` 点力量。回合结束时未打出则获得 `10` 点格挡并保留至其回合。 | 抽牌后召回上回合最后打出的牌，耗能-`1`。打出使其+`2` 力量，未打出获 `10` 点保留格挡。 |
| `THINGS_DOODLE_CARD.description` | `87→50` (`-42.5%`) | 随机获得 `{Block:diff()}` 点格挡、抽 `{Cards:diff()}` 张牌，或对随机敌人造成 `{Damage:diff()}` 点伤害。在你的回合结束时，如果这张牌在你的手牌中且想象之兽存活，它下回合依画风额外侵蚀1张牌，或获得格挡，极繁形态额外获得活力。 | 随机获 `{Block:diff()}` 点格挡、抽 `{Cards:diff()}` 张牌或对随机敌人造成 `{Damage:diff()}` 点伤害。<br>回合末留手时，想象之兽下回合依画风额外侵蚀或增益。 |
| `THINGS_ASCII_ENCODED.description` | `61→37` (`-39.3%`) | 手牌最左侧的字符化牌所有数值和耗能翻倍（耗能至多为 `3`）。其余字符化牌数值减半（耗能不变）。打出、离开手牌或回合结束时消除。 | 最左字符化牌数值与耗能翻倍（耗能上限 `3`）；其余数值减半。离手或回合末消除。 |
| `THINGS_GILDED_PASS.description` | `60→33` (`-45.0%`) | 当你的生命值将要降低至 `0` 或以下时，改为保留 `1` 点生命并获得 `{Gold}` 金币，然后失去全部金币，每 `{GoldPerHp}` 金币回复 `1` 点生命（仅能起效一次）。 | 免死一次：保留 `1` 点生命并获 `{Gold}` 金币，随后耗尽金币，每 `{GoldPerHp}` 回复 `1` 点生命。 |
| `THINGS_MEDUSA_HAIR.description` | `53→30` (`-43.4%`) | 在每场战斗开始时，将一张岩石铠甲+和一张巨石+加入你的手牌。它们在本场战斗可以免费打出，且巨石+获得消耗。 | 每场战斗开始时，将免费的岩石铠甲+与巨石+（消耗）加入手牌。 |

### 2.4 同步修复的陈旧术语与规则精度问题

- **`intentgraph.json` 跨表审计（19 处 ZHS + 29 处 ENG 全部修正）**：
  - 餐车侍者：`开餐/续菜/账单 → 上菜/加菜/买单`
  - 活体巨岩：`狂怒/苏醒 → 苏醒/复原`、`石爪 → 岩之手`、`前掠 → 夺牌`、`擒拿 → 抓取`
  - 想象之兽：`飞瀑/云岚 → 墨瀑/云雾`、`切分/透视 → 切面/错位斩`、`碎屑 → 碎纸`、`空碎片 → 残片`、`每层 → 每种`、统一 `重绘` 措辞
  - 其他二/三幕怪物：`墨浊 → 墨蔽`、`护卫 → 收灯`、`重压 → 碾压`、`蜷缩 → 盘伏`、`喷墨 → 大墨柱`、`狂印 → 印杂票`、`崩落 → 巨石砸落`、`掠影 → 闪光/月影`、`瓦库 29 → 36 张`，及对应 **29 处**英文招式/能力名。
  - 全部 241 键均通过断言 `new.count("\n") <= old.count("\n")`，未增加任何面板行数。
- **`powers.json` 4 处精度修正**：
  1. `甲壳汲取`（`THINGS_ARMOR_SIPHON_POWER`）：多人分摊措辞对齐 3P+ 实际除数，去掉易误导的「按玩家数均分向上取整」。
  2. `巨口吞食`（`THINGS_CAVE_MAW_APPETITE_POWER`）：去掉易误导的每人格挡张数上限冗述。
  3. `收音`（`THINGS_RADIO_RECEPTION_POWER.{attack,skill}Description`）：移除易造成双重除法误解的 `1/N` 从句。
  4. `墨蔽`（`THINGS_INK_BLACKOUT_POWER`）：中英文同步补齐「回合末移除」衰减说明。

---

## 3. 探针断言约束与同仓并发隔离

- **全仓 166 份探针静态审计（`tools/` + `verify_project.py` + `verify_pck.gd`）**：
  - 完整保留 `THINGS_RADIO_RECEPTION_POWER.smartDescription` 6 枚 `[blue]` 变量（禁用词 `频蚀`/`Static Taint` 为 `0`）、`THINGS_CHROMATIC_FISSION_POWER`（`死亡时`/`炽红`/`SplitHp`）、`THINGS_TIMEWARP_CLOCK_POWER.smartDescription` 6 枚原始占位符、`THINGS_MOCKERY_ECHO_POWER`（禁 `临时`/`temporary`）、`THINGS_BASTION_SEAL_POWER`（`[blue]12[/blue]` / `{EntryBlock}`）、`THINGS_LAMENT_{SIGH,SORROW,TEAR}`、`THINGS_REVERSE_CURRENT_POWER`（`{StrengthAmount}`）、`THINGS_ABYSSAL_COVER_POWER`（`{SeverRecoil}`）、`THINGS_MYCORRHIZAL_BOND_POWER`（`25`）、`THINGS_ARMOR_SIPHON_POWER`（`格挡`/`Block`）、`THINGS_LEECH_PARASITE`（`吸血血蛭`）、`THINGS_MEDUSA_HAIR`（`巨石`+`消耗` / `Giant Rock`+`Exhaust`）、`THINGS_SLAG_COAL`（`{Damage:diff()}`）、`THINGS_FLOWING_SCRIBBLES_POWER`（禁 `50%`）。
- **同仓并发会话改动隔离（原样保留、零覆盖）**：
  - `powers.json`（**12 键**）：5 键与我方初稿重叠后已按并发版本保留（`THINGS_GREEDY_TOME_POWER.description`、`THINGS_TRAIN_SPEED_POWER.{description,smartDescription,highSpeedDescription}`、`THINGS_BOILER_PRESSURE_POWER.description`），7 键为并发独占（`THINGS_VAKUU_PROXY_POWER.{description,smartDescription,monsterPhaseDescription}`、`THINGS_VAKUU_HAND_STANCE_POWER.hexDescription`、`THINGS_GREEDY_COUNT_POWER.description`、`THINGS_SOLAR_ECLIPSE_POWER.totalityDescription`、`THINGS_TRAIN_SPEED_POWER.redlineDescription`）。
  - `cards.json`（**4 键**）：1 键重叠保留（`THINGS_VAKUU_OVERDRAW_SURGE.description`，占位符由 `{PermanentEnergyLoss}` 改为 `{EnergyLoss}`），3 键并发独占（`THINGS_VAKUU_{SCORCHED_SURGE,BRITTLE_BASTION,LEND_ENERGY}.description`）。
  - 未触碰并发会话修改的任何 `Monsters/*.cs`、`Powers/*.cs` 或 `tools/CaveGodProbe/CoalbellyFurnaceActionRegression.cs`。

---

## 4. 分层验证矩阵与诚实缺口

### 4.1 静态与打包验证

| 验证项 | 结果 | 关键指标 / 说明 |
| --- | :---: | --- |
| `sts2_localization_audit`（MCP，双语 5 表） | **PASS (5/5)** | `powers(432)` / `intentgraph(398)` / `cards(126)` / `afflictions(63)` / `relics(127)` 全部 `valid: true, issue_count: 0` |
| Godot 4.5.1 隔离 PCK 导出（`scratch/STS2_Things_t6.pck`） | **PASS** | `exit 0`，`[ DONE ] savepack`；日志仅含 2 条预期无害 `.NET Sdk 10.0.7` / `Microsoft.Build` 提示 |
| `verify_pck.gd`（加载 `STS2_Things_t6.pck`） | **PASS** | `STS2_Things PCK runtime asset contract: PASS`（`exit 0`） |
| `verify_project.py` & `--pck scratch/STS2_Things_t6.pck` | **本地化/PCK 全绿** | 全部本地化、`verify_intentgraph_contract` 与 PCK 门禁 **0 错误**；唯一报错为并发会话进行中的 `Powers/ThingsOriginPower.cs`（见 4.3） |

### 4.2 `IntentGraph2` 实机渲染 & 原生 `v114.0` 行为/本地化探针（均加载 `STS2_Things_t6.pck`）

| 探针 | 结果 | 断言数 / 输出 | `stderr` | 进程退出码备注 |
| --- | :---: | --- | ---: | --- |
| `Ig2Probe`（OpenGL 3 · RTX 5070 · `zhs`+`eng`） | **渲染与布局全绿** | `89/89` 图鉴 `blankIcons=0`、**`igErrors=0, layoutIssues=0`**；产出 `14` 张面板 PNG | — | `igWarns=6` / `failures=2` 均非本地化引起（见 4.3） |
| `test-depths.ps1 -BalanceOnly` | **PASS** | `8,329` assertions（含 `收音` 6 蓝标 & `逆流` `StrengthAmount`） | `0 B` | `exit 0` |
| `test-depths.ps1 -AbyssalInkmawOnly` | **PASS** | `415` assertions（含 `渊墨掩护` 反伤 & `墨蔽` 遮蔽/洗牌） | `0 B` | `exit 0` |
| `test-depths.ps1 -HumanFaceTowerOnly` | **PASS** | `267` assertions（含 `石栓`/`反讽`/`哀叹`/`石塔轮转`） | `0 B` | `exit 0` |
| `test-chromatic-slime.ps1` | **PASS** | `201` assertions（含双语 `异彩分裂` & `SplitHp` HoverTip） | `0 B` | `exit 0` |
| `test-timewarp-pocketwatch.ps1` | **PASS** | `8/8` `[PASS]` 回归组（含 6 枚原始占位符） | `0 B` | `exit 0` |
| `test-sanguine-leech.ps1` | **PASS（断言全绿）** | `279` assertions（含 `寄生血蛭`「吸血血蛭」断言） | `0 B` | stdout 已打 `PASS`，Godot 无头 teardown 非零退出 |
| `test-water-sponge.ps1` | **PASS（断言全绿）** | `278` assertions（含 `吸水`/`蓄水`） | `0 B` | stdout 已打 `PASS`，Godot 无头 teardown 非零退出 |
| `test-mycorrhizal-twins.ps1` | **PASS（断言全绿）** | `107` assertions（含 `同根共生` `25%`） | `0 B` | stdout 已打 `PASS`，Godot 无头 teardown 非零退出 |
| `test-scale-peeler.ps1` | **PASS（断言全绿）** | `54` assertions（含 `甲壳汲取` 本地化与 HoverTip） | `0 B` | stdout 已打 `PASS`，Godot 无头 teardown 非零退出 |
| **合计（9 项原生探针）** | **9/9 断言全绿** | **明示 `9,930` assertions + `Timewarp` `8/8` 组** | **全 `0 B`** | 零断言失败 |

### 4.3 诚实缺口与同仓并发说明

1. **`verify_project.py` 1 处并发源码门禁**：`Powers/ThingsOriginPower.cs` 缺少 `origin.NextMove.StateId == ThingsOriginFogmog.IllusionMoveId`，属同仓并发会话进行中修改，本任务恪守零 C# 边界未触碰。
2. **`test-imagination-beast.ps1` 未编译运行**：`tools/CaveGodProbe/CoalbellyFurnaceActionRegression.cs:1317-1417` 存在并发会话引入的编译错误（`CS0136` / `CS8602`），未触碰该文件。想象之兽的 `lbl_picasso_base` / `lbl_inkwash_base` / `lbl_max_base` 已通过 `Ig2Probe` OpenGL 3 实机渲染核验。
3. **`Ig2Probe` `igWarns=6, failures=2`（均与本地化无关）**：
   - `igWarns=6`：均为 `ThingsMoonCelestial` 状态 `MOON_SET_MOVE` 未包含在图中（`v3.0.3` / 并发即刻月落状态机重构）。
   - `failures=2`：`ThingsBrakeFiend`（司闸鬼）中英文图鉴中列显示 `未知条件` / `Unknown conditions`（因并发会话刚在 `ThingsBrakeFiend.cs:447` 新增 `POST_EMERGENCY_BRAKE_BRANCH` 并重编 `build/v114.0/STS2_Things.dll`，尚未补充对应 `branch.` 键；对比 `before_t6` 确认我方未删除任何 `branch.` 键）。
4. **数值与并发平衡改动对齐提示**：同仓并发会话正在调整 `BoilerPressure`（爆门易伤 `2 → 1`）与 `TrainSpeed`（`急刹` `+1 力量`）等数值；本次 `intentgraph.json` 仍严格对齐已提交基线 `v3.0.3`，待并发平衡改动定稿后可一并同步上述数值与 16 枚并发本地化键的精简。
5. **未执行项**：未跑 `v111.1` 双版重编/探针（零 C# 改动，且 PCK 本地化格式在 `v111.1`/`v114.0` 完全共用）、未覆盖 `build/` 发布包与 Steam `mods/` 目录。
