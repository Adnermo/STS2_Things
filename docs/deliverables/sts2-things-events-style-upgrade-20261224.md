# 《尖塔：琐事 (STS2_Things)》全量 84 篇叙事事件 `v20` 双阶段冠军文风精修交付

- **日期**：2026-12-24
- **适用范围**：`STS2_Things` 当前全部 `85` 个事件（`1,897` 条本地化键/语种）中的全部 **`84` 篇叙事事件（`458` 个叙事页、`1,675` 条可改写键/语种）**
- **方法论**：完整应用 `v0.115.0` 冠军提示词体系 [**`event-writing-prompt.md` (`v20: 9.11 / 10.00 NEAR_PERFECT`)**](../event-writing-prompt.md) 的 **「Pass 1 创作写手 + Pass 2 独立冷眼红笔编辑」双阶段管线**，按 6 组均衡分片（每片 14 篇、12 次独立子代理闭环执行）逐篇「保桥段、换骨髓」
- **安全边界**：未修改任何 C# 源码、`dist/`、Steam `mods/` 或版本号；全部 `85` 个 `.title` 键、`THINGS_FACTORY_FORGE` 全部 `46` 键与 5 个多人小游戏事件全部 `ui.*`/`map_tip.*` 键逐字节锁定零改动

---

## 1. 改写范围与工程安全合同

| 维度 | 数量 / 合同 | 校验结果 |
| --- | --- | --- |
| 总事件数 / 总键数（每语种） | `85` 事件 / `1,897` 键 | 键集与键序 100% 严格对齐 |
| 锁定未改事件 | `1` 个（`THINGS_FACTORY_FORGE` 构装锻造台专属 UI 节点，`46` 键） | 逐字节相同 |
| 锁定未改键（标题与自定义 UI） | `85` 个事件 `.title`（含 `38` 个与 `settings_ui.json` 联动）+ 全部 `ui.*` / `map_tip.*`（共 `222` 键/语种） | 逐字节相同 |
| 本次精修叙事事件 | **`84` 篇叙事事件（`458` 个叙事页，`1,675` 条可编辑键/语种）** | `84/84` 全覆盖 |
| 实际优化改动键数 | **ENG `910 / 1,897` 键**，**ZHS `943 / 1,897` 键** | 覆盖全部 `84` 篇 |
| Pass 2 独立冷眼红笔二修覆盖 | **`84 / 84` 篇（100%）**：二修 **ENG `351` 键**、**ZHS `451` 键** | 全 6 片 `0` 报错通过 |
| SmartFormat 占位符与条件分支 | `{Var}` / `{Var:plural:...}` / `{Var:energyIcons()}` / `{IsMultiplayer:...|...}` / `loss` 双键语义区分 | 100% 零漂移、零损坏 |
| 硬编码探针与 PCK 片段契约 | `verify_project.py`（`THINGS_CUTTING_IT_CLOSE`）、`VakuuRemnantProbe`（`THINGS_ABRUPT_DECK`）、`MerchantPairProbe`（`THINGS_ROBBERY_FAKE_MERCHANT`）、`verify_pck.gd` 全 8 条中英必含片段与零 `\r`/`\t` 约束 | 100% 全部命中 |

**实际修改文件**：
- [`STS2_Things/localization/eng/events.json`](../../STS2_Things/localization/eng/events.json)
- [`STS2_Things/localization/zhs/events.json`](../../STS2_Things/localization/zhs/events.json)

---

## 2. 改写前后全量量化对比（84 篇 / 458 叙事页 vs 原版 `v0.115.0` Train-50）

> 全部指标均由统一评测器 `03_eval_metrics.py` 针对同一份 84 篇事件前后快照与原版 `v0.115.0` 50 篇成品基线（197 叙事页）实测得出。

| 指标类别 | 核心指标 | 改写前（84 篇） | 改写后（84 篇） | 原版 `v0.115.0` 基线 | 变化亮点 |
| --- | --- | --- | --- | --- | --- |
| **硬错误门禁** | BBCode 语法/配色/重言错误 (`ENG / ZHS`) | `13 / 16` | **`0 / 0`** | `5 / 10` | **全部清零** |
| **硬错误门禁** | 选项公式/选牌提示规范错误 (`ENG / ZHS`) | `11 / 39` | **`0 / 0`** | `6 / 9` | **全部清零** |
| **去 AI 味** | ZHS AI 陈词命中（次 / 每万字） | `92`（`35.6 / 10k`） | **`0`（`0.0 / 10k`）** | `5.8 / 10k` | **92 → 0 彻底肃清** |
| **去 AI 味** | ENG AI 陈词命中（次 / 每万词） | `1`（`0.1 / 10k`） | **`0`（`0.0 / 10k`）** | `0.8 / 10k` | **归零** |
| **去规则出戏** | 叙事页元术语泄露 (`ENG / ZHS`) | `149 / 53` | **`4* / 0`** | `3 / 1` | ZHS 清零；ENG 降幅 `97.3%` |
| **去机械色块** | 叙事页大写 `[gold]Gold/Relic/Potion` | `96` | **`1*`** | `3` | 降幅 `99.0%` |
| **英语句法** | `straightPrep / inversion / stepInto / straightQuotes` | `16 / 1 / 7 / 5` | **`0 / 0 / 0 / 0`** | `0 / 0 / 0 / 1` | **全项清零** |
| **开场活人感** | `INITIAL` 问句 / 感叹 / 省略号占比 | `14.3% / 16.7% / 4.8%` | **`50.0% / 44.0% / 41.7%`** | `50.0% / 40.0% / 48.0%` | 全面贴合原版呼吸感 |
| **结果页活人感** | `OUTCOME` 感叹 / 省略号占比 (`ENG`) | `18.2% / 3.2%` | **`39.6% / 34.2%`** | `42.9% / 35.4%` | 告别平铺直叙说明文 |
| **英语口语化** | 英文缩写总数（次 / 页均） | `20`（`0.04 / pg`） | **`199`（`0.43 / pg`）** | `0.37 / pg` | 提升 `10×` 贴近原版 |
| **篇幅与节奏** | `INITIAL` 中位长度 [范围] (`ENG` 词 / `ZHS` 字) | `47.5 [25..88]` / `87.0 [50..155]` | **`44.0 [20..61]` / `85.5 [46..122]`** | `41.5 [14..70]` / `89.0 [30..170]` | 削掉臃肿长段、收紧上限 |
| **结果页松紧** | `OUTCOME` 单段 / 微结局占比 (`ENG` / `ZHS`) | `35.8%·32.9%` / `35.8%·28.1%` | **`38.8%·36.9%` / `38.8%·34.5%`** | `37.4%·36.7%` / `38.1%·32.0%` | 精准对齐原版利落收尾 |
| **BBCode 生态** | 叙事页均标签 / 零标签页占比 | `1.74 / 23.1%` | **`2.72 / 18.6%`** | `2.80 / 16.2%` | 补齐原版情绪动效密度 |
| **BBCode 色彩** | 色彩种类 / 叠层标签数 | `7 色` / `83` | **`8 色` / `309`** | `8 色` / `0.58/pg` | 覆盖全部原版 8 色谱 |
| **BBCode 分布** | 动效占比 (`sine+jitter`) / `[gold]` 占比 | `19.9% / 41.1%` | **`30.3% / 15.5%`** | `32.6% / 15.8%` | 终结「万事皆 `[gold]`」机械感 |

> **`*` 例外说明**：
> 1. 叙事页 `meta_leaks` 仅余 ENG `4` 处，全部位于以实体卡牌本身为桥段前提的 `THINGS_ABRUPT_DECK`（`deck` / `card`）；ZHS 已达 `0`。
> 2. 叙事页 `cap_loot_narr` 仅余 `1` 处，为 `scripts/verify_pck.gd` 硬校验的 `THINGS_ROBBERY_FAKE_MERCHANT.pages.TAKEGOLDS.description` 必含片段 `"genuine [gold]Gold[/gold]"`。

---

## 3. Pass 2 独立冷眼红笔编辑的典型实抓案例

第二阶段红笔编辑在不带 Pass 1 创作执念的前提下，逐篇对照原版基准与物理/语境一致性，实际二修了全部 **`84/84` 篇（ENG `351` 键、ZHS `451` 键）**，清除了大量单轮模型容易放过的隐蔽瑕疵：

1. **物理与物件账本矛盾**：如 `THINGS_BILGE_MINES.pages.INITIAL.description` 在 Pass 1 中写了「零散金币在栏缝里上下浮动」，Pass 2 敏锐指出**金币沉水不会漂浮**，改为「玻璃瓶和财物在栏缝间上下浮动。木板边散着些金币」（ENG 同步改为 `Bottles and salvage [aqua][sine]bob[/aqua][/sine] between the bars, loose [gold]gold[/gold] lies on the planks`）。
2. **全角色中立性（适配故障机器人 / 奥斯提等非人形角色）**：Pass 2 将 `THINGS_ANT_SORTING_TABLE.pages.ABORTED.description` 的「把行囊收了回来 / pull your pack back」改为更中立的「把东西收了回来 / pull your things away」；将 `THINGS_CORRIDOR_AUCTION.pages.FOLD.description` 的「举手退出」改为「收手退出」。
3. **多余尾句与翻译腔修剪**：清除 `THINGS_GRUDGE_VENDING_MACHINE.pages.BOUGHT.description` 末尾画蛇添足的「挺省心 / Fair enough.」；将 `THINGS_BLIND_CRAB_INKWELL` 的蟹钳动作与拟声由「钳着 / 啪啪响」修为更贴切甲壳质感的「夹着支 / 嗒嗒直响」，ENG `soaked quill` 修为 `dripping quill`。
4. **空间方位与色彩语义对齐**：在 `THINGS_ASTROLABE_FORK` 补齐 Pass 1 漏掉的 `inlaid in the floor` 与 `on the right` 空间对应，并将 `[blue]狭小的书库夹层[/blue]` 修为与蓝色意象契合的 `[blue]昏暗的书库夹层[/blue]`；在 `THINGS_CHRONOMETER_RIG` 将静态 `[sine]清凉的微光` 收紧为有动态触感的 `[sine][aqua]清凉的微颤[/aqua][/sine]`。
5. **中文形近错别字与口语词校对**：全库清扫 Pass 1 残留的形近字（如「绞链」→「铰链」、「不管你的事」→「不关你的事」）、单薄量词、静态物体误挂 `[sine]` 与 `verify_pck.gd` 必含原文片段一致性。

---

## 4. 精选改写前后双语对比（6 篇典型样本）

### 样本 1：`THINGS_WALL_CRACK_LEDGER`（The Wall-Crack Ledger / 墙缝账房）
- **原版病灶**：叙事页滥用 `[gold]Gold[/gold]` / `[gold]Relic[/gold]`、过早给非钱财道具刷金、`loss` 写法偏解释腔。
- **INITIAL（旧 → 新）**：
  - 旧 ENG：`A pale, withered hand extends from a crack in the damp stone wall, holding out a dripping [gold]brass-clasped ledger[/gold].\n\nAbacus beads [jitter]clack[/jitter] inside the masonry, followed by a raspy voice:\n[sine][purple]“Short on coin? Sign here, principal and interest. Or... care to pawn something valuable?”[/purple][/sine]`
  - **新 ENG**：`A [blue]cold, withered hand[/blue] sticks out of a damp crack in the wall, holding a dripping brass-clasped ledger. Abacus beads [jitter]clack[/jitter] deep inside the stone.\n\n[purple][sine]“Short on coin? Sign here—principal and interest. Or... got anything nice you'd rather pawn?”[/sine][/purple]`
  - 旧 ZHS：`一只发青的枯手从潮湿的石墙裂缝里伸出，挡在你面前，掌中托着一本滴水的[gold]黄铜账簿[/gold]。\n\n墙缝深处传来[jitter]噼里啪啦[/jitter]的算盘声，紧接着响起一个沙哑的嗓音：\n[sine][purple]“急用钱？签个字，连本带利。或者……把值钱的家伙典给我？”[/purple][/sine]`
  - **新 ZHS**：`一只[blue]冰凉的枯手[/blue]从潮湿的石墙裂缝里伸出来，托着本滴水的黄铜账簿。墙缝里传来[jitter]噼里啪啦[/jitter]的算盘声。\n\n[purple][sine]“急用钱？签个字，连本带利。或者……身上有什么值钱货想先典了？”[/sine][/purple]`
- **死因墓志铭 `loss`（旧 → 新）**：
  - `{character} was dragged into the wall crack at [gold]{event}[/gold].` → **`{character} defaulted on [gold]{event}[/gold].`**
  - `{character}被拖入了[gold]{event}[/gold]的墙缝深处。` → **`{character}没能还上[gold]{event}[/gold]的债。`**

### 样本 2：`THINGS_POLITE_MAW`（Polite Maw / 礼貌的洞胃）
- **原版病灶**：叙事页直接出戏提及 `your deck` / `你的牌组`、结果页漏出 `the card` / `将牌`、`[gold]` 打包刷满整串物品。
- **INITIAL（旧 → 新）**：
  - 旧 ENG：`You nearly step into a [red]giant mouth[/red] set flush into the floor.\n\nBefore you can recoil, it spreads a neat white napkin, lines up [gold]a potion, coins, and a relic[/gold], and fixes its eyes on your deck.\n\n[green]“Excuse me... might you spare a bite to eat?”[/green]`
  - **新 ENG**：`You nearly step into a [red]giant mouth[/red] built flush into the floor.\n\nIt spreads out a neat white napkin, lines up a [aqua]potion[/aqua], some [gold]gold[/gold], and a [gold]relic[/gold], and stares eagerly up at you.\n\n[green]“Pardon me... [sine]couldn't spare a little bite, could you?[/sine]”[/green]`
  - 旧 ZHS：`你险些一脚踩进地板裂开的一张[red]大口[/red]里。\n\n你还没退开，它便麻利地铺好一块白餐巾，将[gold]药水、金币和一件遗物[/gold]依次摆齐，眼睛一眨不眨地盯着你的牌组。\n\n[green]“请问……能分我一口吃的吗？”[/green]`
  - **新 ZHS**：`你差点一脚踩进地板上那张[red]大口[/red]里。\n\n它麻利地铺开一块白餐巾，把一瓶[aqua]药水[/aqua]、一堆[gold]金币[/gold]和一件[gold]遗物[/gold]依次摆齐，眼睛一眨不眨地盯着你。\n\n[green]“打扰了……[sine]能分我一口吃的吗？[/sine]”[/green]`

### 样本 3：`THINGS_GRUDGE_VENDING_MACHINE`（Grudge Vending Machine / 记仇的贩卖机）
- **原版病灶**：叙事页堆砌 `Potions` / `Common Relic` / `Rare Relic` 等机制稀有度术语、ZHS 存在 AI 词「猛地」和色词重言 `[red]红灯[/red]`。
- **INITIAL & KICK_2（旧 → 新）**：
  - 旧 ENG（KICK_2）：`You kick the panel a second time. The heavy iron cabinet jolts back against your shin.\n\nA lower compartment pops open, dropping a [gold]Common Relic[/gold] to your feet. Inside the glass, a [red][jitter]red light flashes rapidly[/jitter][/red], and the [gold]Rare Relic[/gold] on the top coil hangs by a thread.`
  - **新 ENG（KICK_2）**：`You kick it again. The whole machine bucks back and [jitter][blue]jolts you off balance[/blue][/jitter]!\n\nA lower hatch pops open and rolls out a [gold]relic[/gold]. Inside the glass, a [red][jitter]warning light flashes[/jitter][/red] while the top chest hangs by a thread...`
  - 旧 ZHS（KICK_2）：`你抬脚又踹了一下。沉重的铁柜猛地反震回来，撞得你小腿生疼。\n\n暗格随之震松，滚出一件[gold]普通遗物[/gold]。玻璃后[red][jitter]红灯急闪[/jitter][/red]，顶层那件[gold]稀有遗物[/gold]已滑到边缘。`
  - **新 ZHS（KICK_2）**：`你抬脚又踹了一下。整台机器狠狠反震回来，震得你[jitter][blue]差点站不稳[/blue][/jitter]！\n\n下方暗格震松弹开，滚出一件[gold]遗物[/gold]。玻璃后[red][jitter]警灯狂闪[/jitter][/red]，顶层那只小木箱已经悬在了铁丝边上……`

### 样本 4：`THINGS_CLERIC_PROTOTYPE`（Cleric Prototype / 牧师原型机）
- **原版病灶**：英文直引号 `"..."` 未用弯引号、ZHS 夹杂 AI 词「猛地」「缓缓」、零 BBCode 表现机械人失真声线。
- **INITIAL（旧 → 新）**：
  - 旧 ENG：`A strange sandstone-plated construct wearing a gold helmet(?) clanks up to you, sporting an impossibly wide grin. Ribbed hoses hiss along its joints as a crackling chest speaker blares out:\n\n"Hello friend! I am Cleric—Prototype! Are you interested in my services?!"`
  - **新 ENG**：`A [orange]sandstone construct[/orange] wearing a gold helmet(?) clanks up with an impossibly wide grin. Ribbed hoses hiss along its joints as a chest speaker crackles to life:\n\n[jitter][aqua]“Hello friend! I am Cleric... Prototype! Interested in my services?!”[/aqua][/jitter]\n\nIts smile doesn't twitch. Not once.`
  - 旧 ZHS：`一具戴着金头盔（？）的古怪砂岩构装体挂着夸张的机械大笑，咔哒咔哒地走到了你面前。它关节里的波纹管滋滋作响，胸腔扬声器猛地爆出一阵失真的热情呐喊：\n\n“你好啊朋友！我是牧师——原型机！你想不想试试我的服务呐？！”`
  - **新 ZHS**：`一具戴着金头盔（？）的[orange]砂岩构装体[/orange]咧着宽得吓人的笑脸，哐啷哐啷走到你面前。关节里的波纹管嘶嘶漏气，胸口扬声器滋啦一响：\n\n[jitter][aqua]“你好呀朋友！我是牧师……原型机！要试试我的服务吗？！”[/aqua][/jitter]\n\n它那张笑脸一动不动，连颤都没颤一下。`

### 样本 5：`THINGS_THUNDERSTORM_ROD`（Thunderstorm and Lightning Rod / 雷雨与引雷针）
- **原版病灶**：选项公式 `[gold]附魔[/gold]` 漏标、`[purple]带电[/purple]` 错标金色、`获得[gold]{Gold}[/gold]金币` 违反原版 `[blue]{Gold}[/blue] [gold]Gold[/gold]` 色彩分工；开场文风偏说明文且缺收尾钩子。
- **INITIAL & 选项公式（旧 → 新）**：
  - **新 ENG（INITIAL）**：`Rain hammers through a shattered skylight while [jitter]rolling thunder[/jitter] shakes the flooded catwalk. A copper lightning rod juts out of the grate, drinking strikes from the [blue]storm[/blue]!\n\nA jammed strongbox spills [gold]gold[/gold] across the steel while live [aqua][jitter]arcs[/jitter][/aqua] dance around it. Worth getting zapped?`
  - **新 ZHS（INITIAL）**：`暴雨砸进破损的天窗，[jitter]闷雷[/jitter]震得积水的铁栈道直颤。一根铜引雷针从栅格中央竖起，正把[blue]风暴[/blue]里的落雷接个正着！\n\n卡死的铁箱撒出满地[gold]金币[/gold]，偏偏[aqua][jitter]电弧[/jitter][/aqua]还在钢条上乱窜。为了这点钱被电一下，值吗？`
  - **选项公式校准**：
    - `Choose an Attack and Enchant it with [gold]Charged[/gold] [blue]{ChargedAmount}[/blue].` → **`[gold]Enchant[/gold] an Attack with [purple]Charged[/purple] [blue]{ChargedAmount}[/blue].`**
    - `选择一张攻击牌，为其附魔[gold]带电[/gold][blue]{ChargedAmount}[/blue]。` → **`为一张攻击牌[gold]附魔[/gold]：[purple]带电[/purple][blue]{ChargedAmount}[/blue]。`**
    - `失去[red]{HpLoss}[/red]点生命，获得[gold]{Gold}[/gold]金币。` → **`失去[red]{HpLoss}[/red]点生命。获得[blue]{Gold}[/blue][gold]金币[/gold]。`**

### 样本 6：`THINGS_BACKROOMS`（Stumble / 跌倒）
- **原版病灶**：ZHS 含有「猛地」「似乎」等 AI 味弱化词、`[gold]` 强标「暖光灯」「滋滋作响」，且需精准保留 `verify_pck.gd` 校验片段。
- **SEARCH_FAIL（旧 → 新）**：
  - **新 ENG**：`One hallway bends into another identical hallway. Overhead, the lights [jitter][orange]BUZZ[/orange][/jitter] louder while your shadow stays stuck on the exact same side.\n\nYou scratch a mark into the wallpaper. Around the next turn, it's already waiting for you. Didn't I just pass this corner?\n\n[red][sine]This place is learning you...[/sine][/red]`
  - **新 ZHS**：`一条走廊绕完，前面还是另一条一模一样的走廊。头顶的灯[jitter][orange]滋滋声[/orange][/jitter]越来越响，你的影子不管怎么拐弯都始终倒在同一侧。\n\n你在墙纸上划了个记号。刚拐过弯，那道记号已经在前方等着你了。我刚才不是才路过这个拐角吗？\n\n[red][sine]这个地方正在记住你……[/sine][/red]`

---

## 5. 全链路验证结果矩阵

| 验证项 | 命令 / 工具 | 结果 | 关键产出 |
| --- | --- | --- | --- |
| 分片契约与风格门禁（×12 次） | `02_validate_shard.py`（6 片 Pass 1 + 6 片 Pass 2） | **PASS（`0` 错误）** | 84/84 篇全门禁零报错 |
| 全局合并、占位符与探针断言审计 | `03_merge_and_audit.py` + `04_apply_final.py` | **PASS（`0` 错误）** | 锁定键 100% 字节一致、`verify_pck.gd` 8/8 必含片段命中 |
| 静态源项目审计 | `python scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS` |
| `v115.0` Release 构建与 PCK 打包校验 | `scripts/build.ps1 -TargetVersion v115.0 -Configuration Release` | **PASS（`0w / 0e`）** | `STS2_Things.dll` (`9,703,424` B, `SHA256 B66836E7...`) + `BaseLibBridge.dll` (`0w/0e`) + **`STS2_Things PCK runtime asset contract: PASS`** + `Merchant bargain presence: PASS` + `Unified SavedProperty cache contract: PASS (51 types)` + `Harmony target probe: PASS (3.3.1.0)` |
| `v111.1` Release 构建与复用 PCK 校验 | `scripts/build.ps1 -TargetVersion v111.1 -Configuration Release -ReusePck ...` | **PASS（`0w / 0e`）** | `STS2_Things.dll` (`9,653,248` B, `SHA256 A72CD5BF...`) + `BaseLibBridge.dll` (`0w/0e`) + `Merchant bargain presence: PASS` + `Unified SavedProperty cache contract: PASS (51 types)` + `Harmony target probe: PASS (3.3.1.0)` |
| 共享 `STS2_Things.pck` 产物 | `build/v115.0/STS2_Things.pck` & `build/v111.1/STS2_Things.pck` | **一致** | `746,467,968` bytes，SHA-256 `776D2421008D02BA39995F2764C7933E7A475A9F82161209C6449BADCC829FA9` |
| 安全边界确认 | `git status --short -- STS2_Things/localization dist` | **PASS** | 未触碰 C# 源码、`dist/`、Steam `mods/` 与版本号 |
| 未执行项（诚实声明） | 启动游戏客户端实机逐篇点击 / 独立运行时探针 | **未执行** | 按确认的验证层级（全量量化审计 + `verify_project.py` + 双版构建 + `verify_pck.gd`）完成静态与打包验证；如需对特定事件做实机 1080p 渲染抽检可随时追加 |
