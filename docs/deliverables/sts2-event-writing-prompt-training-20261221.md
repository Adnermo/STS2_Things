# 《杀戮尖塔 2（v0.115.0）》原版事件文案提示词 20 轮闭环训练、双阶段突破与随机主题样例交付报告

- **交付日期**：2026-12-22（20 轮收官升级，接续 2026-12-21 `v1–v12` 归档）
- **终版提示词**：[docs/event-writing-prompt.md](../event-writing-prompt.md)（含 Pass 1 创作主提示词 + Pass 2 独立冷眼红笔编辑提示词 + 简报模板）
- **作用域严格隔离**：本任务仅做原版文风分析、闭环提示词训练、独立双盲评审与文档交付，**未改动任何 C# 代码、游戏本地化文件、`dist/` 或 Steam `mods/`**。

---

## 一、 20 轮闭环训练全景（22 次全量盲写 + 10 篇随机样例 = 274 篇双语事件 · 46 次独立盲评）

延续 `bf193d24` 闭环实证迭代法，基于 `v0.115.0` 全量 62 个事件（剔除 6 个 WIP 占位后为 **56 个纯净成品原版事件**：**Train-50** 基线 + **Held-Out 6** 盲测集 + **OOD 6** 原创泛化集），每轮执行**零泄露校验（`05_check_leakage.py` 强制 `[]`）→ 严格隔离零上下文盲写 → 升级版 10 项机器硬门禁评估（`03_eval_metrics.py`）→ 独立严苛文学评审（最严 6 轴标尺）+ 双盲图灵盲测官（洗牌匿名对照）**。

### 全 20 轮演进总表

| 轮次 | 架构与核心变革 | 严苛文学总分 | 判定 | Voice / Struct / ZHS / ENG / BBCode / OOD | 双盲图灵隔离均分 | 关键实证发现 |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| `v1` | 初版直写提示词 | `6.20` | `FAIL` | 早期标尺 | — | 严重 AI 奇幻腔、超长堆砌、`[shake]` 幻觉 |
| `v2` | 暴力极简压缩 | `7.06` | `FAIL` | 早期标尺 | — | 脱水僵硬、丢失怪诞松紧反差 |
| `v3A / v3B` | 多频谱范例双臂对照 | `7.97 / 8.31` | `FAIL` | 早期标尺 | — | 证实正向原版多频谱锚点显著胜于纯禁令 |
| `v4` | 精简多频谱整合 | `9.04`* | *(早期宽松口径)* | 早期 15% ZHS 权重 | — | 随后新增 7 项官中/门禁硬尺，口径大幅收紧 |
| `v5 → v8` | 单段持续堆叠规则（147L→167L） | `8.49 → 7.46` | `FAIL` | 单调衰减 | — | **实证定律 1**：规则膨胀衰减律 + 配额凑数陷阱 + 删黑名单立刻反弹 |
| `v9 → v10` | **103L 三步认知分离** | `8.10 → 8.19` | `FAIL` | BBCode `9.4` 突破 | — | 认知分离扭转衰减，BBCode/公式率先登顶 |
| **`v11`** | **三步认知分离 + 精炼黑名单** | **`8.54`** | **`PASS`** | `8.7 / 7.8 / 8.5 / 8.6 / 9.2 / 8.9` | `7.95` | 单轮形态下首次以最严标尺通关，全 8 项硬门禁 `0` 报错 |
| **`v12`** | 微调开场张力与英文全大写分工 | `8.13` | `FAIL` | `8.1 / 8.1 / 7.8 / 8.5 / 8.9 / 8.3` | **`8.02`** | 图灵独立通过度首次破 `8.0`；产出首套随机样例 `R1–R5`（`0` 报错） |
| `v13A / v13B` | 去文学腔直白开发味 vs 显式 4 步红笔 | `7.77 / 7.91` | `FAIL` | `v13B` OOD `8.6` | `7.77 / 7.27` | **实证定律 2**：去黑名单/七色表立刻导致 `[blue]=0` 与陈词暴涨，但红笔自审显著提升 OOD 喜剧感 |
| `v14` | 融合 `v11` 底盘 + `v13B` 4 步红笔（78L） | `8.54` | `PASS` | `8.6 / 8.4 / 8.0 / 8.9 / 9.1 / 9.1` | `7.30` | 追平单轮高点、OOD 冲至 `9.1`，但单轮压平了 `!`/`...` 与微结局方差 |
| `v15` | 强补爆发力与原生官中排雷 | `8.62 / 8.18` *(双审均 `8.40`)* | `PASS / FAIL` | Voice `9.0` / OOD `9.3` / ZHS `7.8` | `6.42` | 爆发力破 `9.0`，但单轮诱发 8 次独立音效模板与 `loss` 漏冠词 |
| `v16` | 封顶音效模板 + 补冠词 + 守呼吸感 | `8.34` | `FAIL` | `8.4 / 7.9 / 8.1 / 8.3 / 9.2 / 8.8` | `7.90` | 全 10 项机器门禁清零、图灵暴涨 `+1.48`，但单轮过度谨慎压扁开场 `?`/`!`——**证实单轮认知上限约为 `8.5–8.6`** |
| **`v17`** | **架构跃迁：Pass 1 创作 + Pass 2 独立冷眼编辑** | **`8.66`** | **`PASS`** | `8.8 / 8.4 / 8.1 / 9.0 / 9.4 / 9.1` | **`8.08`** *(全系列最高)* | 双阶段首测即双破纪录（文学 `8.66` + 图灵 **`8.08`**），抓出“叠标清一色 `[color][effect]`”图灵破绽 |
| `v18` | 补满编辑黑名单 + 混序叠标 + 官中词义/量词专审 | `8.68` | `PASS` | `8.9 / 8.1 / 8.6 / 8.9 / 9.1 / 8.8` | `7.82` | 官中暴涨 `+0.5` 至 `8.6`，定位最后短板：全员 3 段开场、推进局账目、`[b]` 滥用与 `[blue]` 饥饿 |
| `v19` | 强控 `1/2/3/4` 段开场方差 + 推进局账目 + `[b]`/`[blue]` 再平衡 | **`8.89`** | **`PASS`** | `9.1 / 8.6 / 8.4 / 9.0 / 9.6 / 9.3` | `7.93` | 四项核心维度全面破 `9.0`（BBCode **`9.6`**），距 `NEAR_PERFECT` 仅差 `0.11` |
| **`v20`** | **终局登顶：选项-结局动作 1:1 咬合 + 几何画图自检 + 官中五大语法排雷** | **`9.11`** | **`NEAR_PERFECT`** | **`9.3 / 9.1 / 8.6 / 9.2 / 9.4 / 9.5`** | `7.75` | **正式突破 `9.0+ NEAR_PERFECT`！五轴齐破 `9.1–9.5`，全 10 项机器门禁与 AI 陈词清零** |

---

## 二、 `v20` 冠军版定量分布 vs 原版 `v0.115.0` Train-50 精确对照

| 定量指标 | 原版 Train-50（ENG / ZHS） | **`v20` 12 题盲测（ENG / ZHS）** | **`v20` 全新随机 5 题 `R6–R10`（ENG / ZHS）** |
| :--- | :---: | :---: | :---: |
| **硬门禁报错**（`bb_err` / `opt_err` / `inv` / `straightPrep` / `jianta` / `strQ`） | 基线参考 | **`0 / 0 / 0 / 0 / 0 / 0`** | **`0 / 0 / 0 / 0 / 0 / 0`** |
| **AI 拐杖陈词密度**（每万字） | `0.8 / 5.8` | **`0.0 / 0.0`** | **`0.0 / 0.0`** |
| **标题中位长度 / `The` 占比** | `2.0w / 4.0c` (`12.0%`) | **`2.0w / 4.0c` (`16.7%`)** | **`2.0w / 4.0c` (`20.0%`)** |
| **开场 `INITIAL` 中位长度 & 段落方差** | `41.5w / 89.0c` (`1–4p`) | **`42.5w / 85.0c` (`1p/2p/3p/4p = 2/4/4/2`)** | **`50w / 101c` (`1p/2p/3p/3p/4p`)** |
| **结局中位长度 / 中位段数** | `25w / 52c / 2 段` | **`26w / 50c / 2 段`** | **`27w / 58c / 2 段`** |
| **1 段结局占比 / 微结局占比** | `37.4% / 36.7%` | **`35.1% / 32.4%`** | **`35.3% / 29.4%`** |
| **结局 `!` / `...` 情绪活气** | `42.9% / 35.4%` | **`40.5% / 37.8%`** | **`35.3% / 11.8%`** *(开场 `?`/`!`/`...` 全 `40%`)* |
| **BBCode 密度 / 0 标留白 / 色彩数** | `2.80 / 16.2% / 8 色` | **`2.67 / 18.4% / 8 色`** | **`2.86 / 18.2% / 8 色`** |
| **动效占比 / `[gold]` 占比 / `[blue]` 频次** | `32.6% / 15.8% / 12.7*(等比)` | **`32.1% / 18.3% / 13`** | **`30.2% / 15.9% / 5`** |
| **混序叠标（`[effect][color] : [color][effect]`）** | 有机混用 | **`15 : 19`** | **有机混用（16 处叠标）** |

---

## 三、 `v20` 双阶段盲写全新随机主题样例展示（`R6`–`R10`，零手工修改、全 10 项硬门禁 `0` 报错）

> 以下 5 篇由严格零上下文隔离的 **Pass 1 创作代理 + Pass 2 冷眼红笔编辑代理** 仅依据终版提示词与随机简报直接产出，完整覆盖工业构装喜剧、零标极简陷阱、七臂怪商+战斗、三页推进局与 `{IsMultiplayer}` 联机有机地标五大原型。

### 样例 `R6`：工业构装喜剧 + 锁定项 —— `Quality Control` / `品控检查`
- **开场 (`INITIAL`)**
  - **ENG**：`A [jitter]rattling[/jitter] conveyor belt carries you through a [blue]half-flooded[/blue] brass workshop right up to a tiny tin inspector beside a reject bin. It holds giant calipers and a heavy ink stamp.\n\nIt measures your stance and [jitter]clicks angrily[/jitter]. “Unacceptable! You're way out of spec.”\n\nIt raises the stamp, ready to brand you [b][red]DEFECTIVE[/red][/b].`
  - **ZHS**：`一条[jitter]哐当作响[/jitter]的传送带载着你穿过[blue]半淹在水里[/blue]的黄铜工坊，直通一个小锡皮质检员面前。它身旁摆着废品箱，手里拿着一副大卡尺和一枚沉重的印章。\n\n它量了量你的架势，[jitter]气恼地哒哒直响[/jitter]。“不合格！你这规格差远了。”\n\n它举起印章，眼看就要给你盖上[b][red]次品[/red][/b]。`
- **选项**
  - `Re-Inspect` (`Pay [red]{FeeGold}[/red] [gold]Gold[/gold]. Choose a card to [gold]Upgrade[/gold].`) ↔ `付费复检` (`支付[red]{FeeGold}[/red][gold]金币[/gold]。选择一张牌[gold]升级[/gold]。`) | `Locked`: `Requires [blue]{FeeGold}[/blue] [gold]Gold[/gold].` ↔ `需要[blue]{FeeGold}[/blue][gold]金币[/gold]。`
  - `Calibrate` (`Lose [red]{HpLoss}[/red] HP. [gold]Transform[/gold] [blue]2[/blue] cards.`) ↔ `校准` (`失去[red]{HpLoss}[/red]点生命。[gold]变化[/gold][blue]2[/blue]张牌。`)
  - `Step Off` (`Gain [blue]{ScrapGold}[/blue] [gold]Gold[/gold]. Add [red]Clumsy[/red] to your [gold]Deck[/gold].`) ↔ `走下传送带` (`获得[blue]{ScrapGold}[/blue][gold]金币[/gold]。将一张[red]笨拙[/red]加入你的[gold]牌组[/gold]。`)
- **结局亮点**
  - **`REINSPECT`**：`The inspector weighs your [gold]gold[/gold] twice, hums to itself, flips its stamp, and slaps [b][green]PASS[/green][/b] onto a paper tag.\n\nIt hands you a tiny brass wrench tip. “Carry on. Next!”` ↔ `质检员把你的[gold]金币[/gold]掂了两下，嗡嗡哼了一声，翻过印章在一张纸签上盖了个[b][green]合格[/green][/b]。\n\n它递给你一个小巧的黄铜扳手头。“走吧。下一个！”`
  - **`CALIBRATE`**：`The giant calipers clamp down [red][jitter]way too hard[/jitter][/red]. The inspector whacks a stray bolt on the calipers and nods.\n\n“There... within tolerance.” It doesn't sound convinced, though.` ↔ `大卡尺夹得[red][jitter]实在太狠了[/jitter][/red]。质检员敲了敲卡尺上一颗松掉的螺栓，点点头。\n\n“行了……在公差范围内。”不过听起来它自己也不太信。`
  - **`STEP_OFF`**：`You hop off the [jitter]moving belt[/jitter] and nab some [gold]gold[/gold] from the reject bin. The heavy stamp catches you on the way out.\n\n[b][red]DEFECTIVE[/red][/b].` ↔ `你跳下[jitter]运转中的传送带[/jitter]，顺手从废品箱里抓了些[gold]金币[/gold]。往外走时，那枚沉重的印章还是结结实实盖在了你身上。\n\n[b][red]次品[/red][/b]。`
  - **`loss`**：`{character} failed [gold]{event}[/gold].` ↔ `{character}没能通过[gold]{event}[/gold]。`

### 样例 `R7`：极简零标冷面猜疑 —— `Bucket` / `水桶`
- **开场 (`INITIAL`, 1 段极简钩子)**
  - **ENG**：`There is a wooden bucket of clear water in the center of a bare stone room. A crooked cardboard sign taped to it reads [b]FREE WATER[/b]. What's the catch?`
  - **ZHS**：`一间空荡荡的石室正中央放着一只盛满清水的木桶。桶身歪歪扭扭贴着块纸板，上面写着[b]免费饮水[/b]。这里面有什么猫腻？`
- **选项 & 结局**
  - **`Drink` / `喝水`** (`Heal [green]{Heal}[/green] HP.` ↔ `回复[green]{Heal}[/green]点生命。`) → **0 标 9 词冷面神击**：`It's just cold, fresh water. Nothing happens. That's worse.` ↔ `就是干净的凉水。什么都没发生。这反倒更怪了。`
  - **`Kick It` / `踢飞它`** (`Lose [red]{HpLoss}[/red] HP. Obtain a random [gold]Relic[/gold].` ↔ `失去[red]{HpLoss}[/red]点生命。获得一件随机[gold]遗物[/gold]。`) → `You kick the bucket across the room. Water splashes everywhere, and the heavy bucket bounces off the far wall [red]right back into you[/red]!\n\nIt lands upside down. A [gold]relic[/gold] was stuck to the bottom the whole time.` ↔ `你把水桶狠狠踢飞出去。水花溅得到处都是，沉重的木桶撞在对面墙上，[red]直直弹回来砸中了你[/red]！\n\n它底朝天翻了过来。桶底一直粘着一件[gold]遗物[/gold]。`
  - **`loss`**：`{character} lost to a [gold]{event}[/gold].` ↔ `{character}输给了一只[gold]{event}[/gold]。`

### 样例 `R8`：七臂怪商 + 战斗确认页 —— `Seven-Armed Peddler` / `七臂货郎`
- **开场 (`INITIAL`, 4 段铺陈)**
  - **ENG**：`You come upon a seven-armed figure in an oversized trenchcoat, hunched behind a [purple]velvet tray[/purple].\n\nMismatched brass buttons, knotted shoelaces, and [blue]glowing glass jars[/blue] crowd the tray.\n\n“Step right up! Pure vintage Spire right here!” Three hands juggle buttons while two more adjust the coat. “Got [gold]gold[/gold]? Got junk? I'll take either.”\n\nNone of this looks legal.`
  - **ZHS**：`你遇见一个穿着肥大风衣的七臂人影，正弓着背守在[purple]丝绒托盘[/purple]后面。\n\n托盘上摆着不成对的黄铜纽扣、打结的鞋带，还有几个[blue]发光的玻璃罐[/blue]。\n\n“来瞧瞧啊！地道的高塔古董货！”三只手抛着纽扣玩，另两只手整理着风衣。“带[gold]金币[/gold]了吗？带破烂了吗？我全收。”\n\n这摊子看着怎么都不合法。`
- **结局亮点**
  - **`BUY_BUTTON`**：`You point at a button. Six hands count your [gold]gold[/gold] [jitter]in a flash[/jitter]; the seventh ignores the buttons and slides over a [orange][sine]warm, pulsing[/sine][/orange] [gold]relic[/gold] wrapped in velvet.\n\n“No refunds! Tell your friends!”` ↔ `你指了枚纽扣。六只手把你的[gold]金币[/gold]点得[jitter]快出残影[/jitter]，第七只手却绕开纽扣，隔着托盘推来一件用丝绒裹着、[orange][sine]温热跳动[/sine][/orange]的[gold]遗物[/gold]。\n\n“概不退换！记得帮我多宣传！”`
  - **`SWAP`**：`The peddler sniffs your cast-off twice, nods approvingly, and slides a [sine][aqua]fizzing[/aqua][/sine] [gold]potion[/gold] across the tray. “Now that's quality junk.”` ↔ `货郎闻了两下你递过去的旧货，满意地点点头，顺着托盘推来一瓶[sine][aqua]滋滋冒泡[/aqua][/sine]的[gold]药水[/gold]。“这才叫好破烂嘛。”`
  - **`FLIP_TRAY`**（`FIGHT.description = ""`）：`You flip the tray. Brass buttons [jitter]scatter everywhere[/jitter] as the trenchcoat flies open, and all seven arms draw [red][jitter]wildly mismatched weapons[/jitter][/red]: a ladle, two daggers, a rusty saw, and worse.\n\n“My vintage buttons! You're paying for that!”` ↔ `你掀翻了托盘。黄铜纽扣[jitter]撒了一地[/jitter]，风衣跟着甩开，七条手臂齐刷刷掏出[red][jitter]乱七八糟的武器[/jitter][/red]：一把汤勺、两把匕首、一柄锈锯，还有更要命的东西。\n\n“我的古董纽扣！你得赔！”`
  - **`loss`**：`{character} got jumped by the [gold]{event}[/gold].` ↔ `{character}被[gold]{event}[/gold]围殴了。`

### 样例 `R9`：三页回声推进局（账目守恒 + 无引号第一人称发毛滑坡） —— `The Echoing Well` / `回声井`
- **开场 (`INITIAL`)**
  - **ENG**：`You find a dry, bottomless well in an empty courtyard. Glinting [gold]gold[/gold] sits on narrow ledges inside, and a [blue]glowing charm[/blue] hangs from an iron hook further down.\n\nYou lean over the rim and say hello. Two seconds later, your own voice comes back.\n\n[sine][purple]“Lean in... don't even look down.”[/purple][/sine]`
  - **ZHS**：`你在空无一人的院子里发现了一口干涸的无底井。井壁内侧窄窄的石台上散落着闪亮的[gold]金币[/gold]，再往下些的铁钩上还挂着一枚[blue]发光的护符[/blue]。\n\n你探身朝井里打了声招呼。两秒后，你自己的声音传了回来。\n\n[sine][purple]“再探进来点……别往下看。”[/purple][/sine]`
- **推进曲线与终局**
  - **`GRAB_RIM`（0 标 9 词微结局）**：`You clear the top ledge before it talks again.` ↔ `趁它再开口前，你扫空了最上面那层石台。`
  - **`LEAN_1`**：`You lean further down. Jagged mortar [red]scrapes[/red] you as you grip the cracked stone.\n\nTwo seconds later, your own voice chimes cheerfully from below.\n[purple][sine]“Let go of the rim! You'll be fine!”[/sine][/purple]` ↔ `你又往下探了探。抓着开裂的石壁，粗糙的灰浆把你[red]刮伤[/red]了。\n\n两秒后，你自己的声音欢快地从底下传了上来。\n[purple][sine]“松开井沿吧！你不会有事的！”[/sine][/purple]`
  - **`LEAN_2`（无引号第一人称心理滑坡）**：`Stones [jitter]crumble[/jitter] beneath your grip, scraping [red][jitter]much harder[/jitter][/red] as you stretch toward the iron hook.\n\n[sine][purple]“Jump. Jump. Jump...”[/purple][/sine]\n\nWhy am I still hanging over a bottomless hole?` ↔ `你朝铁钩伸去，抓着的石块开始[jitter]碎裂[/jitter]，把你[red][jitter]刮得更狠[/jitter][/red]了。\n\n[sine][purple]“跳啊。跳啊。跳啊……”[/purple][/sine]\n\n我为什么还吊在一个无底洞上面？`
  - **`GRAB_CHARM`（严格账目守恒）**：`The narrow ledge under you [red][jitter]gives way[/jitter][/red] as you unhook the [blue]glowing charm[/blue], sending all the loose [gold]gold[/gold] tumbling into the dark abyss.\n\nYou scrape against the wall and barely pull back over the rim. Below, your echo sounds [purple]genuinely annoyed[/purple].` ↔ `你刚摘下那枚[blue]发光的护符[/blue]，抵着的窄石台就[red][jitter]塌了下去[/jitter][/red]。散落的[gold]金币[/gold]全都滚进了漆黑的深渊。\n\n你贴着井壁重重刮过，勉强把自己拉回井沿。井底深处，你的回声听上去[purple]是真的恼了[/purple]。`
  - **`loss`**：`{character} followed [gold]{event}[/gold]'s advice.` ↔ `{character}听从了[gold]{event}[/gold]的建议。`

### 样例 `R10`：联机感知 `{IsMultiplayer:...|...}` 有机地标 —— `Lichen Alcove` / `地衣石龛`
- **开场 (`INITIAL`, 2 段)**
  - **ENG**：`Giant pillows of [orange]warm[/orange], [sine][green]purring[/green][/sine] lichen carpet a quiet stone alcove. The air smells like [blue]rain[/blue] and baked bread.\n\nTiny tendrils [green][sine]creep out[/sine][/green] to tuck you{IsMultiplayer: all|} in. Maybe for a quick nap... maybe for a century.`
  - **ZHS**：`安静的石龛里铺满了巨大、[orange]暖融融[/orange]又[sine][green]呼噜作响[/green][/sine]的地衣枕头。空气里透着[blue]雨水[/blue]和烤面包的味道。\n\n细小的卷须[green][sine]慢慢探出[/sine][/green]，想把你{IsMultiplayer:们都|}掖进被窝。也许只是打个盹……也许一睡就是一个世纪。`
- **分支结局**
  - **`REST`**（`[green]Heal to full HP.[/green] Add [red]Poor Sleep[/red] to your [gold]Deck[/gold].` ↔ `[green]回复全部生命。[/green]将一张[red]睡眠不佳[/red]加入你的[gold]牌组[/gold]。`）：`You{IsMultiplayer: all|} sink into the [sine][green]purring lichen[/green][/sine] for the best sleep you've had in ages.\n\nWhen you wake up, you're{IsMultiplayer: all|} [purple]tangled[/purple] tight in cozy tendrils and half-buried in moss. Getting loose takes way too long.` ↔ `你{IsMultiplayer:们都|}陷进[sine][green]呼噜作响的地衣[/green][/sine]里，睡了很久以来最香的一觉。\n\n醒来时，你{IsMultiplayer:们都|}被暖烘烘的卷须牢牢[purple]缠住[/purple]，大半埋进了苔藓里。费了好半天才挣脱出来。`
  - **`PEEL`**：`You rip off a [rainbow freq=0.3 sat=0.8 val=1]glowing chunk[/rainbow] of cushion lichen. The alcove lets out a [jitter][red]sharp hiss[/red][/jitter] and whips {IsMultiplayer:everyone|you} with thorny vines!\n\nStill, {IsMultiplayer:sharing|gobbling down} the [orange]hearty patch[/orange] makes you{IsMultiplayer: all|} feel a lot tougher.` ↔ `你撕下一团[rainbow freq=0.3 sat=0.8 val=1]发光的地衣[/rainbow]。石龛发出一声[jitter][red]刺耳的嘶响[/red][/jitter]，甩出带刺的藤蔓抽向{IsMultiplayer:所有人|你}！\n\n不过，{IsMultiplayer:分食|吞下}这团[orange]厚实的地衣[/orange]后，你{IsMultiplayer:们都|}觉得强壮了不少。`
  - **`LEAVE`（0 标 8 词微结局）**：`Resisting the Spire's comfiest bed takes real discipline.` ↔ `能扛住高塔里最舒服的床，真是好定力。`
  - **`loss`**：`{character} overslept in the [gold]{event}[/gold].` ↔ `{character}在[gold]{event}[/gold]里睡过了头。`

*(注：第一期 `v12` 单轮版生成的 5 篇随机主题样例 `R1`–`R5` 亦保留于训练 scratch 档案 `round_v12_random5.json` 供对照。)*
