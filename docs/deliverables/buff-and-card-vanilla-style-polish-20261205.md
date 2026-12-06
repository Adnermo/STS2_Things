# 全模组 Buff、卡牌、苦痛与附魔原版文风精修交付

- **日期**：2026-12-05
- **参照基准**：解包自本地 `v0.114.0` 运行库（`SlayTheSpire2.pck`）的原版双语表 `powers.json`（325 项 / 955 键）、`cards.json`（745 项 / 1,501 键）、`afflictions.json`（10 项 / 22 键）、`enchantments.json`（24 项 / 57 键）、`card_keywords.json` 与 `static_hover_tips.json`。
- **范围**：全量 `117` 项能力（`414` 键）、`63` 张卡牌（`126` 键）、`11` 项苦痛（`63` 键）、`9` 项附魔（`23` 键）双语精修（内部 ID 零改动）；同步 `intentgraph.json`（`78` 中 / `38` 英）与 `events.json`（`6` 中 / `4` 英）跨表引用及既有旧名残留；顺带修复 `19` 个 C# 模型悬浮提示／`Frozen(2)` 传参／`ThingsNightfall.GainsBlock`／`BlockCardCap` 与 `1` 处 `.tscn` 默认标签残留。

---

## 1. 成品与量化文风对比（Finished Artifacts & Metrics）

### 1.1 修改键数总览

| 本地化表 | 总键数 | 中文修改 | 英文修改 | 备注 |
| --- | ---: | ---: | ---: | --- |
| `powers.json` | 414 | **229** | **170** | 37 项标题精简/消歧 + 全量正文原版化 + 机制纠偏 |
| `cards.json` | 126 | **37** | **24** | 7 项标题精简/对齐 + 清零 `[blue]`/`[red]` + 任务牌/涂鸦/手订残卷对齐 |
| `afflictions.json` | 63 | **13** | **13** | 统一 `extraCardText` 句号与离开手牌规则；保留纯文本 `scrap.*`/`effect.*`/`badge.*` |
| `enchantments.json` | 23 | **8** | **8** | `THINGS_PERMAFROST` 重命名 `永冻 / Permafrost` 消除与苦痛重名 |
| `intentgraph.json` | 356 | **78** | **38** | 同步全部改名 + 清理旧名（`潮涌`→`潮汐浸没`、`枯瘦/健壮`→`萎蔫/丰盛`、`招引`→`呼唤`、`碎石`→`碎屑`、`幻影齿眼`→`始源利齿之眼`、`寒霜`→`霜缚`、`眩晕`→`击晕`、`Frost Bind`→`Frostbind`、`Rigging Board`→`Drop Lines`、`Total Eclipse` 能力→`Eclipse Crown`） |
| `events.json` | 1,998 | **6** | **4** | `THINGS_WARM_ROYAL_CELL`（`粘稠巢渣`→`黏稠巢渣`）与 `THINGS_DRAFTY_WINDOW`（`冻结/Frozen`→`永冻/Permafrost`） |
| **合计** | **2,980** | **371** | **257** | 跨全部 16 张本地化表旧标题残留 **`0`** |

### 1.2 `powers.json` 句式、标点与标题分布对比

| 指标 | 原版 `v0.114.0` | 优化前模组 | **优化后模组** |
| --- | ---: | ---: | ---: |
| ZHS `.description` 均长 / 最长（去标签） | `19.4 / 44` | `42.4 / 143` | **`36.9 / 100`** |
| ZHS `.smartDescription` 均长 / 最长（去标签） | `18.4 / 42` | `40.9 / 124` | **`35.6 / 111`** |
| ZHS 标题 1–2 字（`n=309` / `117`） | `146 (47.2%)` | `35 (29.9%)` | **`67 (57.3%)`** |
| ZHS 标题 3 字 | `26 (8.4%)` | `5 (4.3%)` | **`6 (5.1%)`** |
| ZHS 标题 4 字 | `121 (39.2%)` | `74 (63.2%)` | **`42 (35.9%)`** |
| ZHS 标题 5+ 字 | `16 (5.2%)` | `3 (2.6%)` | **`2 (1.7%)`** |
| ENG 标题 1 词（`n=308` / `117`） | `178 (57.8%)` | `23 (19.7%)` | **`36 (30.8%)`** |
| ZHS `！` / ENG `!`（不含字面招式名） | `0 / 0` | `16 / 16` | **`0 / 0`** |
| ZHS `：` / `；` / `·` 列表 / `「」` | `0 / 0 / 0 / 0` | `35 / 38 / 2 / 2` | **`0 / 0 / 0 / 0`** |
| ENG `;` / `—` / `ALL CAPS` 告警头 | `0 / 0 / 0` | `43 / 2 / 6` | **`0 / 0 / 0`** |
| ZHS `\n` 换行 | `4` | `35` | **`5`** |
| ZHS `+` / ENG `+` 简写（不含 `燃料+/Fuel+`） | `0 / 0` | `3 / 13` | **`0 / 0`** |
| ZHS `眩晕`（应为 `击晕`） | `0` | `6` | **`0`** |
| ZHS `敌方回合` / `敌人回合` | `0` | `17` | **`0`** |
| ZHS `陷入` / `塞入` / `联机` / `永久` | `0 / 0 / 0 / 2` | `18 / 2 / 2 / 15` | **`0 / 0 / 0 / 0`** |
| ENG `Co-op` / `slay\|inflict\|dmg\|&` | `0 / 0` | `4 / 8` | **`0 / 0`** |
| ZHS/ENG `[gold]` 误包牌型（攻击/能力/无色） | `0 / 0` | `11 / 10` | **`0 / 0`** |

### 1.3 `cards.json` / `afflictions.json` / `enchantments.json` 关键指标

- **`cards.json`**：`[blue]` **`20 → 0`**、`[red]` **`2 → 0`**（原版除 1 条弃用卡提示外为 `0 / 0`）；中文 `：` / `与` / `施加` / `立即` / `永久` 全为 **`0`**；7 字卡名 `2 → 0`，6 字卡名 `5 → 2`（仅保留 2 张任务牌）；`THINGS_DOODLE_CARD` 去标签 `108 → 96` 字（其余单分支卡全部 `≤ 48` 字）；`THINGS_BOUND_FOLIO` 完全看齐原版 `MAD_SCIENCE`（去 `[blue]`、去 `展开书库法则：` 改为 `？？？`）。
- **`afflictions.json`**：中文均长 `39.1 → 38.4`（最长 `65 → 61`）；`extraCardText` 统一对齐原版（短标签 `着火` / `冻结（{Amount}）` 去句号，完整句 `回合结束时燃尽消耗。` 保留句号，零 `[gold]` 嵌套）。
- **`enchantments.json`**：中文均长 `29.2 → 24.2`（最长 `55 → 37`，原版最长 `35`）；去掉与嵌套 `Frozen` / `Aflame` 悬浮卡重复的逐字说明。

---

## 2. 设计原则、机制纠偏与 C# 修复（Design & Fixes）

### 2.1 文风规范（对齐原版 `v0.114.0`）
1. **克制、直白的规则陈述**：彻底移除告警式感叹号、全大写英文抬头（`REDLINE ALARM!` 等）、分号串句、`·` 列表、冗余冒号与括号；改用短句句号断开，保留所有决策所需阈值、动态变量与多人规则。
2. **术语与 BBCode 严格对齐**：
   - `cards.json` 禁用 `[blue]`/`[red]`，金币统一 `{Gold}[gold]金币[/gold]`（不再 `[gold]{Gold}[/gold][gold]金币[/gold]`）。
   - `powers.json` 仅用 `[gold]`/`[blue]`；牌型（攻击牌/技能牌/能力牌/无色牌）不套 `[gold]`；统一 `击晕`、`其回合 / 敌人的回合`、`给予`、`加入 / 放入`、`使…[gold]着火[/gold] / [gold]冻结[/gold]`、`被侵蚀为[gold]燃蚀[/gold]`；中文引号统一用 `“”` 替代 `「」`。
   - `afflictions.json` 的 `.scrap.*` / `.effect.*` 由原生 Godot `RichTextLabel`（非 `MegaRichTextLabel`）经字面 `string.Replace` 渲染，`.badge.*` 为纯 `Label`，均严守零 BBCode / 零 SmartFormat 约定。
3. **标题去冗余与消歧**：保留 `流笔星潮`、`合朔蚀冠`、`异彩裂变`、`磐岩护体`、`熔核锁印`、`死亡律动`、`失衡水银`、`共鸣茶汤`、`装订留白`、`墨印齐鸣`、`活字勘误` 等高辨识度既有名，精简 37 项 AI 四字/旧招式复制/撞名能力名、7 项过长或漂移卡名与 1 项重名附魔名。

### 2.2 顺带修正的文案与机制误差
1. **`THINGS_BASTION_SEAL_POWER`**：英文 `applies Vulnerable` 改为 `gains Vulnerable`（实为自身获易伤）；中文 `unboltedDescription` 区分 `上栓`（8/9 挡）与再次转入中央（`{EntryBlock}` = 12/15 挡）。
2. **`THINGS_TABLE_MANNERS_POWER`**：修复英文 `billReadyDescription` 缺动词（`"will [gold]The Bill[/gold]"` → `"will use [gold]The Bill[/gold]"`）与 `！。`/`!.` 双标点；中文 `description` 补齐「每名存活玩家」与 3 人以上「半数向上取整」。
3. **`THINGS_NIGHTWATCH_POWER`**：移除撞名/不存在招式高亮 `[gold]破晓[/gold]` / `[gold]Sunrise[/gold]`，改为真实招式 **`[gold]刺眼[/gold]` / `[gold]Dazzled[/gold]`**；英文 `description` 明确 `gives itself` 易伤/虚弱。
4. **`THINGS_TOTAL_ECLIPSE_POWER`**：重命名为 **`食冕 / Eclipse Crown`**，消除英文与招式 `Total Eclipse` 撞名导致的 `"enters Total Eclipse, gaining Strength and Total Eclipse"` 歧义。
5. **`THINGS_CAVE_GOD_MAGMA_SEAL_POWER` / `THINGS_SERVICE_CART_POWER`**：修正时机，明确为 **下次行动时苏醒 / 下次行动改为 `翻车`**（非玩家回合内即时结算）。
6. **`THINGS_CAVE_MAW_APPETITE_POWER`**：仅在多人分支（`{IsMultiplayer:...}`）补入真实格挡计牌上限 `{BlockCardCap}`（`ThingsCaveMaw.DebrisCount`：2/3 张/人；单人无上限）。
7. **`THINGS_RADIO_RECEPTION_POWER`**：中文 `description` 去掉把战斗内 `频蚀` 误写为 `永久` 的表述。
8. **`THINGS_CELESTIAL_CYCLE_POWER`**：`smartDescription` / `sunSmartDescription` 补回「生命值降至 0 时」前提，避免首回合读作下回合直接沉海。
9. **`THINGS_GREEDY_COUNT_POWER`**：补齐多人力量按人数折算说明，与 `THINGS_GREEDY_TOME_POWER` 一致。
10. **`THINGS_FARE_INSPECTION_POWER` / `THINGS_BEAK_SNATCH_POWER` / `THINGS_TRAIN_SPEED_POWER` / `THINGS_BOILER_PRESSURE_POWER` / `THINGS_ABYSSAL_TIDE_LOCK_POWER` / `THINGS_ABYSSAL_TEMP_WARD_POWER`**：分别补齐每名存活玩家扣费/叼牌、`急刹` 弃置剩余手牌一致性、执行 `泄压` 后归 0 时机、二阶段获 `暗潮狂涌`、`护壳` 50% 减伤上限。
11. **`THINGS_EXPRESS_MAIL` / `THINGS_STAR_BLANK_QUEST` / `THINGS_STAMP_BOOK_QUEST` / `THINGS_PHILOSOPHER_STONE_CARD` / `THINGS_CONDUCTORS_BENTO`**：分别修正离开商店后移除时机、英文 `Forge`→`Forge Star`（对齐 `rest_site_ui.json`）、`铁道站点`→`列车站点`（对齐 `relics.json`）、回合开始与本场战斗升级口径、回复所有存活 `餐车侍者`。
12. **`THINGS_SOLAR_DOMINION_POWER` / `THINGS_LUNAR_DOMINION_POWER` / `THINGS_LUNAR_FROST_POWER`**：中文统一 `星夜`（对齐 `Starry Night` 与 `intentgraph.json`）；英文 `Freeze` 统一为 `Frozen`。

### 2.3 同步修复的 C# 悬浮提示与场景清单（19 C# + 1 `.tscn`）
- **5 处 `FromAffliction<ThingsFrozen>()` 传参修复**（旧代码用默认 `amount = 1`，与文案 `2` 矛盾）：
  - `STS2_Things/Cards/ThingsTidalDrenchCard.cs`（`PlayFreezeThawPlays`）
  - `STS2_Things/Enchantments/ThingsPermafrost.cs`（`ThawPlays`）
  - `STS2_Things/Powers/ThingsFrostBindPower.cs`（`ThingsMoonTotem.FrozenThawPlays`）
  - `STS2_Things/Powers/ThingsLunarFrostPower.cs`（`DefaultThawPlays`）
  - `STS2_Things/Relics/ThingsLunarMark.cs`（`ThawPlays`）
- **卡牌 `GainsBlock` 与 `ExtraHoverTips` 补全**：
  - `STS2_Things/Cards/ThingsNightfall.cs`（补 `public override bool GainsBlock => true;`）
  - `STS2_Things/Cards/ThingsSlagCoal.cs`（补 `ThingsBoilerPressurePower`）
  - `STS2_Things/Cards/ThingsBoundFolio.cs`（`VellumFold` 补能量提示，`MarginWard` 补 `StaticHoverTip.Block`）
  - `STS2_Things/Enchantments/ThingsWeighted.cs`（补 `StaticHoverTip.Block`）
  - `STS2_Things/Afflictions/ThingsAflame.cs`（补 `CardKeyword.Retain`）
  - `STS2_Things/Afflictions/ThingsMelting.cs`（补 `ThingsSyzygyCoronaPower`、`StaticHoverTip.Block`）
  - `STS2_Things/Powers/ThingsNightwatchPower.cs`（补 `StaticHoverTip.Stun`）
  - `STS2_Things/Powers/ThingsBoilerPressurePower.cs`（补 `Block`、`Stun`）
  - `STS2_Things/Powers/ThingsCorsairLinesPower.cs`（补 `Block`、`Stun`）
  - `STS2_Things/Powers/ThingsTableMannersPower.cs`（补 `Block`）
  - `STS2_Things/Powers/ThingsFareInspectionPower.cs`（补 `ThingsScrapTicket`）
  - `STS2_Things/Powers/ThingsArsonistPyroPower.cs`（补 `ThingsArsonistEmberPower`、`Retain`）
  - `STS2_Things/Powers/ThingsCaveMawAppetitePower.cs`（新增 `BlockCardCap` 动态变量）
- **解构残片兜底标签纠偏**：`STS2_Things/Afflictions/ThingsDeconstructed.cs:164` 与 `scenes/vfx/ui/card/deconstructed/deconstructed_card_effect.tscn:110`（`"保留 · 卡面片"` → `"解构 · 卡面片"`）。

---

## 3. 验证结果与诚实边界（Verification & Boundaries）

| 检查项 | 结果 | 说明 |
| --- | --- | --- |
| `scripts/verify_project.py`（源码静态门禁） | **PASS** | 全量 JSON 键对齐、`IntentGraph2` 合同、CaveGod / Split / Quirk 文案契约通过 |
| `scripts/verify_fmod.py` | **PASS** | 在 `build.ps1` 前置门禁内通过 |
| `sts2_localization_audit`（MCP） | **PASS** | `powers`（414）、`cards`（126）、`afflictions`（63）、`enchantments`（23）、`intentgraph`（356）全部 `0` 问题；`events`（1,998）仅报既有的 `THINGS_VOLUNTEERS_BURDEN.ledger.SEPARATOR` 空分隔键 |
| 自检脚本（括号/BBCode/占位符/40 项探针断言合同） | **PASS** | `0` 错误、`0` 双标点、`0` 旧标题残留、`40/40` 探针字符串断言合同匹配 |
| `v114.0` C# 编译（`build.ps1 -TargetVersion v114.0`） | **本轮改动 0 错 0 警** | **被 2 个无关并发改动文件阻塞**：`Hooks/JourneyDestructiblePropPatches.cs:518–523`（`CS0104` `Expression`，mtime `23:17:25`）与 `Visuals/NPicassoTheatreStage.cs:1079`（`CS1503` `Span<Vector2>`，mtime `23:22:07`） |
| `v111.1` C# 编译（`dotnet build --no-restore`） | **本轮改动 0 错 0 警** | 同上，仅报完全相同的 2 个无关并发文件 `6` 处错误；`FromAffliction<ThingsFrozen>(int)` 双版本签名一致 |

- **诚实边界与未改动项**：
  - 未修改上述 2 个并发会话正在编辑的无关 C# 文件；因此尚未完成本轮新的 DLL/PCK 导出与 Godot 运行时探针执行（待该并发改动修复编译后重跑 `build.ps1` 与 `test-depths.ps1` / `test-journey-events.ps1` / `test-sun-and-moon.ps1` / `test-imagination-beast.ps1` / `test-corsair-galleon.ps1` 即可闭环）。
  - 未升版、未安装至 Steam `mods/`、未发布三端、未启动实机客户端。
  - **动画 GIF 说明**：本轮为纯本地化文案精修与悬浮提示补全，不涉及骨骼动画、着色器或 VFX 画面改动，故未新增 `.gif` 渲染。
  - **顺带发现但保持原样的范围外项**：`eng/events.json` 中 `THINGS_SEA_SIGNAL_SWITCHBOX...BLUE_LEVER.description` 写 `[gold]Signal Smoke[/gold]`（实际药水名为 `Signal Smoke Canister`）；`afflictions.json` 保留 4 个 `HasExtraCardText => false` 的历史 `.extraCardText` 键以免破坏外部键表对齐。

---

## 4. 全量 45 项标题精修对照表（Derivatives & Title Diff）

| 类型 | 内部 ID（不变） | 原中文 | 新中文 | 原英文 | 新英文 |
| --- | --- | --- | --- | --- | --- |
| 能力 | `THINGS_SOUL_ROES_POWER` | 鱼子爆发 | **鱼籽爆发** | Roe Burst | Roe Burst |
| 能力 | `THINGS_BOWLBUG_PROGENITOR_POWER` | 护巢本能 | **护巢** | Nest-Protecting Instinct | **Nest Guard** |
| 能力 | `THINGS_ABSORBENT_SPONGE_POWER` | 吸水体质 | **吸水** | Absorbent | Absorbent |
| 能力 | `THINGS_TOWER_PIVOT_POWER` | 塔枢轮转 | **轮转** | Tower Pivot | **Pivot** |
| 能力 | `THINGS_WRATH_GLARE_POWER` | 怒目威压 | **怒目** | Wrathful Glare | **Wrath** |
| 能力 | `THINGS_LAMENT_SIGH_POWER` | 叹息淤积 | **叹息** | Stagnant Sigh | **Sigh** |
| 能力 | `THINGS_BASTION_SEAL_POWER` | 石栓合缝 | **石栓** | Stone-Bolt Seal | **Bolted** |
| 能力 | `THINGS_MOCKERY_ECHO_POWER` | 戏谑反讽 | **反讽** | Mocking Echo | **Mockery** |
| 能力 | `THINGS_ABYSSAL_TIDE_LOCK_POWER` | 深渊锁潮 | **锁潮** | Abyssal Tide Lock | **Tide Lock** |
| 能力 | `THINGS_INK_BLACKOUT_POWER` | 墨浊覆牌 | **墨蔽** | Ink Blackout | Ink Blackout |
| 能力 | `THINGS_ABYSSAL_TEMP_STRENGTH_POWER` | 墨涌蓄力 | **注墨** | Ink Surge Channel | **Pumped Ink** |
| 能力 | `THINGS_ABYSSAL_TEMP_THORNS_POWER` | 棘甲反刺 | **尖刺** | Barbed Infusion | **Barbed** |
| 能力 | `THINGS_ABYSSAL_TEMP_WARD_POWER` | 岩壳覆护 | **护壳** | Carapace Ward | **Carapace** |
| 能力 | `THINGS_GREEDY_TOME_POWER` | 贪噬书页 | **噬页** | Greedy Pages | Greedy Pages |
| 能力 | `THINGS_ARSONIST_PYRO_POWER` | 纵火引燃 | **纵火狂** | Pyromania | Pyromania |
| 能力 | `THINGS_ARSONIST_EMBER_POWER` | 余烬倒数 | **余烬** | Ember Countdown | **Embers** |
| 能力 | `THINGS_NIGHTWATCH_POWER` | 巡夜熄灯 | **巡夜** | Nightwatch | Nightwatch |
| 能力 | `THINGS_SOLAR_ECLIPSE_POWER` | 蚕食天日 | **蚀日** | Solar Devour | Solar Devour |
| 能力 | `THINGS_TOTAL_ECLIPSE_POWER` | 日全食冕 | **食冕** | Total Eclipse | **Eclipse Crown** |
| 能力 | `THINGS_TETRA_REFOLD_POWER` | 几何重构 | **重构** | Geometric Refold | **Refold** |
| 能力 | `THINGS_CRUMBLING_PILLAR_POWER` | 危柱掩护 | **危柱** | Precarious Pillar | Precarious Pillar |
| 能力 | `THINGS_LUNAR_TIDE_POWER` | 潮汐盈月 | **盈月** | Lunar Tide | Lunar Tide |
| 能力 | `THINGS_LUNAR_FROST_POWER` | 寒月冰封 | **月霜** | Lunar Frost | Lunar Frost |
| 能力 | `THINGS_SOLAR_CORONA_POWER` | 日冕积热 | **日冕** | Solar Corona | Solar Corona |
| 能力 | `THINGS_SOLAR_SCORCH_POWER` | 烈阳灼锋 | **日灼** | Solar Scorch | Solar Scorch |
| 能力 | `THINGS_FARE_INSPECTION_POWER` | 验票核查 | **验票** | Fare Inspection | Fare Inspection |
| 能力 | `THINGS_OYSTER_AGILITY_POWER` | 冰镇沿海生蚝 | **冰镇生蚝** | Coastal Oysters | Coastal Oysters |
| 能力 | `THINGS_SERVICE_CART_POWER` | 餐车供膳 | **供膳** | Service Cart | Service Cart |
| 能力 | `THINGS_TRAIN_SPEED_POWER` | 疾驰车速 | **车速** | Express Velocity | **Train Speed** |
| 能力 | `THINGS_VOLATILE_KEG_POWER` | 火药殉爆 | **殉爆** | Volatile Keg | Volatile Keg |
| 能力 | `THINGS_BOILING_SHELL_POWER` | 沸水茶壳 | **沸壳** | Boiling Shell | Boiling Shell |
| 能力 | `THINGS_BEAK_SNATCH_POWER` | 衔牌窃贼 | **衔牌** | Beak Snatcher | **Snatched** |
| 能力 | `THINGS_INVERTED_SUSPEND_POWER` | 倒悬 | 倒悬 | Inverted Suspend | **Inverted** |
| 能力 | `THINGS_COCOON_WEAVE_POWER` | 织茧 | 织茧 | Cocoon Weave | **Cocoon** |
| 能力 | `THINGS_MISPRINT_TEMP_STRENGTH_POWER` | 拓印增力 | **拓印** | Inked Might | Inked Might |
| 能力 | `THINGS_CANVAS_RETREAT_POWER` | 遁入画境 | **入画** | Canvas Retreat | Canvas Retreat |
| 能力 | `THINGS_COMPOSITION_ANCHOR_POWER` | 构图锚点 | **锚点** | Composition Anchor | **Anchor** |
| 卡牌 | `THINGS_STICKY_BEESWAX` | 粘稠巢渣 | **黏稠巢渣** | Sticky Beeswax | Sticky Beeswax |
| 卡牌 | `THINGS_SUNSTROKE_CARD` | 日晒灼雾 | **中暑** | Sunstroke | Sunstroke |
| 卡牌 | `THINGS_ESPRESSO_SHOT` | 黑椒浓缩咖啡 | **浓缩咖啡** | Espresso Shot | Espresso Shot |
| 卡牌 | `THINGS_ICED_CITRUS_FIZZ` | 冰镇柠檬气泡水 | **柠檬汽水** | Iced Citrus Fizz | Iced Citrus Fizz |
| 卡牌 | `THINGS_COASTAL_OYSTERS` | 冰镇沿海生蚝 | **冰镇生蚝** | Coastal Oysters | Coastal Oysters |
| 卡牌 | `THINGS_FLAMBE_CREPE` | 火焰朗姆可丽饼 | **火焰可丽饼** | Flambé Crêpe | Flambé Crêpe |
| 卡牌 | `THINGS_CONDUCTORS_BENTO` | 铁路奶油焗饭 | **奶油焗饭** | Conductor's Bento | Conductor's Bento |
| 附魔 | `THINGS_PERMAFROST` | 冻结 | **永冻** | Frozen | **Permafrost** |
