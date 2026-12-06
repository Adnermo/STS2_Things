# 《尖塔：琐事（STS2_Things）》Intent Graph（意图状态机 Mod）全量适配与深度精修交付

- **交付日期**：2026-12-05
- **模组版本**：`v2.0.13`（未改动版本号、未安装至 Steam `mods/`、未发布至工坊 / GitHub / R2）
- **目标工坊 Mod**：`Intent Graph`（`intentgraph2` `v1.7.1`，Steam Workshop `3747528152`，作者 Chaofan）
- **覆盖范围**：全模组 **`89 / 89`** 个具体 `MonsterModel`（含第 89 只事件怪 `ThingsGildedScarab` 及 16 只第三幕列车专属怪）、**`56 / 56`** 组 `EncounterModel`、双语 `zhs` / `eng`（`358 / 358` 键 100% 对齐）
- **架构决策记录**：[ADR-0003: Intent Graph 适配](../adr/0003-intent-graph-adaptation.md) · [CONTEXT.md](../../CONTEXT.md)

> **视觉验收形式说明**：`Intent Graph`（`NIntentGraph`）为静态状态机流程图 UI，无骨骼/着色器循环动画；本交付以 Godot 4.5.1 OpenGL 3 实机 `SubViewport` 渲染的全量 89 怪逐图核查及 4 张高分辨率拼板（Boss、复杂机制、英文对齐、v114 恐惧与实战状态翻转）作为直接视觉验收依据。

---

## 1. 成品清单（Finished Artifacts）

| 产物 | 路径 | 规模 / SHA-256 | 说明 |
| --- | --- | --- | --- |
| 声明式状态机定义 | [intentgraph.json](../../STS2_Things/intentgraph.json) | `89` 怪 / `299` 条条件规则 | 零硬依赖，打入共用 `STS2_Things.pck`（`res://STS2_Things/intentgraph.json`） |
| 简体中文本地化表 | [zhs/intentgraph.json](../../STS2_Things/localization/zhs/intentgraph.json) | `358` 键（0 死键 / 0 孤儿键） | 含 `branch.*`、剥离招式名、机制注解与动态变量文本 |
| 英文本地化表 | [eng/intentgraph.json](../../STS2_Things/localization/eng/intentgraph.json) | `358` 键（与 `zhs` 100% 同步） | 术语逐项对齐 `monsters/powers/cards/afflictions.json` |
| `v114.0` 编译产物 | `build/v114.0/STS2_Things.dll` | `67125D14C976E1200102C008A151631574CFEFC6F6EB34D41F00540A156DCF8E` | Clean `-t:Rebuild`，`0` 警告 `0` 错误，适配 `intentgraph2core.dll`（含 `isDread`） |
| `v111.1` 编译产物 | `build/v111.1/STS2_Things.dll` | `804E9BD7BFEA6BA62FFEB2D3911D6A49F6128A1B82172B5BD883D420D48DFF91` | Clean `-t:Rebuild`，`0` 警告 `0` 错误，适配 `intentgraph2core-lt-0.113.0.dll` |
| 共用资源包 | `build/{v114.0,v111.1,unified}/STS2_Things.pck` | `819,847,412` 字节 · `F7AA3208DD046F0BB8175B9A4B36AD86F473802201CC19A351F154F1318B1F54` | 三份哈希完全一致；`export_presets.cfg` 已纳入 `STS2_Things/intentgraph.json` |
| 统一引导包 DLL | `build/unified/STS2_Things.dll` | `4E3A97A20F9748AF29CDF759C127CD5D34B90AD38683B63A7DAF32C25BA45736` | 内嵌上述两份独立 `v114.0` / `v111.1` DLL + BaseLib 配置桥 |

### 实机渲染预览拼板（`v0.114.0` + `intentgraph2` v1.7.1）

![全模组主力 Boss 中文 A9 意图状态机总览](../previews/intentgraph2-bosses-zhs.png)

![复杂机制怪与事件怪中文意图状态机总览](../previews/intentgraph2-mechanics-zhs.png)

![中英双语一致与术语对齐英文 A9 抽检板](../previews/intentgraph2-eng-parity.png)

![v114 恐惧模式（isDread）与实战状态翻转（海盗船狂怒 / 侍者无餐车）实机对照](../previews/intentgraph2-dread-and-live-zhs.png)

---

## 2. 设计要点与运行时契约（Design & Specs）

1. **零硬依赖架构**：不引用任何 `intentgraph2` 程序集，通过 `res://STS2_Things/intentgraph.json` 与 `res://STS2_Things/localization/{lang}/intentgraph.json` 原生声明；单份共用 PCK 同时兼容 `v114.0`（`intentgraph2core.dll`）与 `v111.1`（`intentgraph2core-lt-0.113.0.dll`）。
2. **逆序条件匹配**：`IntentDefinitionList` 逆序遍历，最后命中项完整胜出（不合并）。统一按 `true → ascension >= 8 → ascension >= 9 → isDread → isDread && ascension >= 8 → isDread && ascension >= 9 → !inBestiary && ...` 排序；槽位变体一律使用 `slotName_is_<slot>` 避免图鉴 `NullCombatState.Encounter == null` 报错。
3. **`IntentGraphLayouter` 渲染规则**：仅 `AttackIntent`、`StatusIntent` 及带 `details`（`ModelId != null`）的意图会绘制 `valueText`；纯 `DefendIntent` / `HealIntent` 的 `valueText` 会被静默丢弃，因此全部关键格挡/回复数值统一沉入简洁的 `graphPatch.labels`（配合 `ascension >= 8` `ToughEnemies` 档位拆分）。
4. **安全只读 C# 守卫**：
   - [ThingsMonsterModel.cs](../../STS2_Things/Core/Models/ThingsMonsterModel.cs)：`TryGetCreature()` 升级为缓存 `AccessTools.FieldRefAccess<MonsterModel, Creature?>("_creature")` 并加 `IsMutable` 守卫（零 `Assembly.GetTypes()` 扫描，Android 安全）。
   - [ThingsVakuuRemnantElite.cs](../../STS2_Things/Encounters/ThingsVakuuRemnantElite.cs)：`VakuuRemnantBestiaryRunScopePatch` 修复图鉴 `NullRunState.Instance` 泄漏局内多人手数问题，并升级为保存/恢复前值的嵌套安全 `AsyncLocal<bool>` 作用域。
   - **仅保留 5 个真实在用的只读 `Ig*` 属性**：`ThingsCaveGodHand.IgBodyPhase`、`ThingsCorsairGalleon.IgNextBoardingIsRigging`、`ThingsRadioJellyfish.IgLiveEchoDamage`、`ThingsRadioJellyfish.IgRecordedHits`、`ThingsSoulRoe.IgNormalizedStartPhase`。
5. **10 个禁止引用的无图标内部能力**：`THINGS_BOWLBUG_SEQUENCE_POWER`、`THINGS_CAVE_GOD_PENDING_TRIAL_POWER`、`THINGS_GRAVETIDE_MINION_POWER`、`THINGS_LEGACY_PROGRESS_POWER`、`THINGS_RADIO_RECEPTION_STATE_POWER`、`THINGS_REVERSE_SURGE_POWER`、`THINGS_ROCK_CRAWL_STATE_POWER`、`THINGS_SHIFTY_PARTNERS_POWER`、`THINGS_SPONGE_DAMAGE_PROGRESS_POWER`、`THINGS_SOLAR_MARK_POWER`（全部由 `verify_project.py` 强门禁拦截）。

---

## 3. 本轮接续深度审查与精修修复汇总

接续审查采用 **4 组并行逐行源码审计子代理（覆盖全部 89 个怪物 `Monsters/*.cs`、`Powers/*.cs`、`Cards/*.cs`、`Afflictions/*.cs`、`Encounters/*.cs` 与双语本地化表）+ 自动化 Schema/死键/重叠探针 + 全量 89 怪逐图目视复查**，完成以下实质修复：

### 3.1 构建与工程门禁致命缺陷
- **修复 `v114.0` 增量编译串包**：先前未传 `-t:Rebuild` 导致 MSBuild 将 `v111.1` DLL 复用进 `build/v114.0/STS2_Things.dll` 及统一包（引发 11 项 `#if STS2_V113_1` Harmony 失配）。现双目标均执行干净 `-t:Rebuild` 并校验独立 SHA-256，双版本 `HarmonyTargetProbe` 全部 `PASS`。
- **修复并强化 [verify_project.py](../../scripts/verify_project.py) `verify_intentgraph_contract`**：原代码将 `dict` 结构的 `moveReplacements` 当作 `list` 遍历导致 100% 跳过校验。现改为严格遍历 `.items()`，并新增全量字段白名单、`relativeTo` 锚点校验（拦截 `/NODE` 及无效自定义状态路径）、`expand: true` 强制检查、10 个禁引能力与自定义能力/卡牌存在性校验、重复 `condition` 拦截、死 `*_MOVE.title` / `monsters.json` 重复键 / 孤儿本地化键拦截。
- **修复探针 `move.Icons` 漏检**：`Ig2LiveProbe` 新增遍历每个 `move.Icons` 检查贴图存在与非 `blank.png`，并新增文本像素宽度、左边界裁切、标签-节点碰撞几何审计。

### 3.2 高危 C# / 数值 / 核心机制误写修复
- **收音水母 (`ThingsRadioJellyfish`)**：修复 `IgLiveEchoDamage` 硬编码 `BaseEchoDamage`（5）导致 A9+ 实战少算 1 点伤害的 Bug（改为 `EchoDamage + ReplayBonus`）；同时修复 `NIntentGraphCanvas.ModifyDamage` 调用 `Hook.ModifyDamage` 导致的 `ReplayBonus` **双重加算**（实战改为 `valueText: "{m.IgLiveEchoDamage:int}"` + `volatileValueText: "{m.EchoDamage:int}"`）；修正录制时机为“本回合”并补齐 3–4 人需 `≥2` 人出攻击规则与官方译名「收音」。
- **瓦库之余孽 (`ThingsVakuuRemnant`)**：重写完全过时的核心说明（不存在“瓦库 AI 托管打你的牌”，而是玩家先手打自己牌库再点击「操控鬼手」耗尽 29 张指令牌能量）；修正「僵指失手」触发条件（全部 16 类行动均为 0，非仅攻防）；修正多人为每名玩家 1 只独立鬼手各自随机「爪势/壁势/魔势」；移除实战条目错位的固定索引 `moveReplacements`（`RebuildLiveIntent()` 长度动态变化），图鉴条目改用原生 IL 扫描真实展示全部 Buff/Debuff 图标。
- **想象之兽 (`ThingsImaginationBeast`)**：移除 8 个艺术形态子行末尾误导性的自循环箭头（实际为不重复洗袋切换至另一形态），删除空操作 `INK_CALLIGRAPHY_MOVE` 覆写，修正 **6 个形态**失实注解：星夜（打出清除涂鸦、未打给盾/力）、拼贴（24 种随机碎屑 + 随机 0–2 费，无弃牌回能）、立体（切分 1/A9:2、透视 1；拆为两张 1 费保留空碎片）、水墨（云岚 0 留白，泼墨 2 / 飞瀑 2/A9:3；抹去副效果与消耗）、千禧（「纯净」令回合末自动衰减能力 `-3` 而非 `-1`，非免易伤）、字符（全手牌被动光环：最左 `×2` 费上限 3、其余 `÷2` 下限 1）。
- **人面塔四面 (`ThingsHumanFaceTower*`)**：全部补齐 `A8`（`ToughEnemies`）档位；修正怒面「怒目威压」（我方被怒面造成未格挡生命伤时全员 `+1` 永久力量，无上限，原稿写反）、诡笑面「戏谑反讽」（连打 2 张同类型牌触发格挡与全员 `+1` 力，非破盾反制）、悲面「叹息淤积」（1 费消耗「哀泪」留手永久 `+1` 悲叹，非受击触发）、堡垒面「石栓合缝」恐惧难度崩落伤害 **`19/22→11/13` 更正为 `21/24→13/15`**；清理悲面/怒面冗余 `isDread` 克隆并补齐诡笑面恐惧格挡 `+2`。
- **渊墨巨噬者与 5 种深渊触手 (`ThingsAbyssal*`)**：重写「墨浊覆牌」效果（下回合全牌库覆墨并随机 0–3 费，非“下张抽牌费 +1”），修正二阶段 `TIDAL_CRASH` 增伤、每轮小触手 `1→2`、总槽位 4 及 `PHASE2_SURGE` 清减益填满 4 槽；**修复 5 种触手因 0-based `_normalCycleIndex` 导致的奇偶回合标签反转**（`index 0` 为第 1/3/5… 常态回合）。
- **活体巨岩 (`ThingsCaveGod*`)**：修复 `GuardBlock`（`15→18`）与 `CaptiveClaw` HP（`22→27` / `27→32`）缺失 `A8` 档位；修正 P1 单臂轮流 / P2 双臂齐出的投影标签反转；补齐 P1/P2 占位节点 `currentMoveCondition`（`m.Phase == 1` / `>= 2`）；区分双臂 P2 注解与试炼卡 2 选 1（`?`）；术语对齐「断刃」「岩石铠甲」。
- **其余关键数值/被动修复**：
  - `ThingsMoonCelestial`：修复 A9 / Dread+A9 下 `FROST_MOON_MOVE` 力量 `2 → 1`（源码固定 `1`）。
  - `ThingsBowlbugProgenitor`：修正「护巢本能」为**可重复**每累计 20% MaxHP 未格挡伤召 2 虫（**无格挡**），「护主」`-25%` 仅限存活盛碗虫期间的攻击伤害。
  - `ThingsGravetideSlug` & `Corpse`：修正「黏液」立即生成 1 具 6 HP 尸体（次个敌方回合起可吞食，绝不会变成噬尸蛞蝓），Boss 回合末**同时吞食全部**可吞食尸体合计回 1 次 `ceil(5% MaxHP)`。
  - `ThingsScaleBeetle`：修正写反/杜撰的被动（Boss 造成未格挡伤给玩家施 5 层「缩小」，无回合末差值转换；「放大」/「缩小」直接 `±1%`/层）。
  - `ThingsTwinAstrolabe`：修正杜撰的日月面被动（烈日面首次破血点燃 1 张随机手牌「着火」、不加灼伤；静月面无减伤、玩家每打技能 `+4/A8:5` 格挡）。
  - `ThingsWaterSponge`：修正「冲净」目标写反（赋予**每名存活玩家**而非自身）及跨段/跨回合累计机制。
  - `ThingsSunTotem`：修正「蓄耀」格挡目标为**仅自身**（非全体友军）并补齐 `A8` 档位；`ThingsMoonTotem` / `ThingsEclipseDevourer`（`THINGS_TOTAL_ECLIPSE_POWER` `5→6`）/ `ThingsTetraConstruct`（覆甲 `5→7`、`7→9`，六体 HP `140→153` 且清**全部增益/减益与格挡**）/ `ThingsTimewarpPocketwatch`（午夜格挡 `35→45`）/ `ThingsGreedyTome` / `ThingsStainedGlassSparrow`（补英文 0 伤免疫说明）全部补齐 `A8` 档位。
  - `ThingsOriginEyeWithTeeth` & `ThingsOriginFogmog`：`+1` 能量修正为**阵亡时**提供（非在场期间）。
  - `ThingsReverseSalamander`：A8+ 未打出「回流」格挡 **`13 → 14`**，术语统一为「回流」。
  - `ThingsRockSnail`：A9+ 条目补回被遗漏的 `CRAWL_2_MOVE`（破壳 `1→2` 必达）并重排偏移消除箭头穿节点。
  - `ThingsScalePeeler`：条件 `m.SlamBlockLossDivisor == 3` 改为 `ascension >= 8` 消除图鉴滑块失配，补充 3 人+ 章节除数说明。
  - `ThingsCorridorMason`：A8+ 重修拱柱 HP **`50→40→36` 补齐 `55→44→40`**。
  - `ThingsCorsairGalleon` & `ThingsDiningCarWaiter`：修复狂怒 / 无餐车实战条目上下行交换后的行标签反转。
  - `ThingsEclipseCelestial`：`CORONAL_MELT_MOVE` 额外预告由易混淆的 `+1/+2` 改为 `1*/2*`，术语对齐「合朔蚀冠」「燃蚀 / Smoldering」。
  - `ThingsGildedScarab`：修复无效 `relativeTo: "/NODE"`、`relativeToId: "SHAKE_GOLD_MOVE"`（真 ID 为 `SHAKE_GOLD`）、`horizontalAlignment`、缺失 `expand: true`，补齐 3 档伤害奖励阈值（`<50×P` / `50–120×P-1` / `≥120×P` 或击杀）。
  - `ThingsSootSeagull`：`SNATCH_SWOOP_MOVE` 补齐 `THINGS_BEAK_SNATCH_POWER` 专属图标。
  - `ThingsQuirkyHopper`：明确第 2 优先级仅匹配抽/弃牌堆中可移除的初始打击/防御。
  - `ThingsSoulRoe`：区分死亡裂解 1/2 无实体与循环「虚化」固定 2 层。

### 3.3 冗余清理、术语统一与两轮视觉防遮挡打磨
- 清理 **19 个**零引用 C# `Ig*` 辅助属性（仅保留 5 个在用属性）。
- 剥离 **195 条**静默失效的纯 `DefendIntent`/`HealIntent` `valueText` 及冗余外层 `valueText`（剩余 23 条 `valueText` 全部为有效 `AttackIntent` / `StatusIntent`），并将对应格挡/回复值提升至 `graphPatch.labels`。
- 合并全部字节相同的 `mm.startsWith_*` 克隆条目（`ThingsSanguineLeech` `8→2`、`ThingsHumanFaceColumn` `8→2`、`ThingsChromaticSlime*` `4→2`、`ThingsSilkMoth` `3→1`、`ThingsGreatSilkMoth` `3→1`、`ThingsHangingWorm` 折叠并改建 A8 档）。
- 删除 **40 条**死本地化键（35 条未剥离 `*_MOVE.title`、3 条与 `monsters.json` 冲突的 `THINGS_GILDED_SCARAB.moves.*`、2 条孤儿 `things.brake_fiend.brake_dmg_*`）。
- 全局统一 `PlatingPower` 中文译名为「覆甲」（消除 `金属化`/`多层护甲`/`多层`），统一 `无实体`、`牵丝`、`彩窗折射`、`时光回表`、`同根`、`壳` 等官方词条，并与 `monsters.json` 招式标题完成 30+ 处逐字对齐。
- **两轮视觉打磨**：缩短 `ThingsCoalbellyFurnace` `CINDER_RAKE` `timesText`（`2-3 → 2+`，消除 `9x2-3` 与 `+1` 重叠）；移除 `ThingsSlimeSnail` 冗余 `secondaryInitialStates: ["REPAIR_MOVE"]`；修正 `ThingsHangingCocoon` `relativeTo`（`/HARDEN_MOVE → /SLAM_MOVE`）；优化 `ThingsAbyssalInkmaw`、`ThingsGravetideSlug`、`ThingsLanternFish`、`ThingsSoulRoes`、`ThingsBowlbugProgenitor`、`ThingsTheLegacy`、`ThingsSlimeSnail`、`ThingsSootSeagull`、`ThingsTicketInspector`、`ThingsTicketSeller`、`ThingsCorsairPowderBot`、`ThingsCrumblingPillar`、`ThingsStillLifeFrame`、`ThingsStainedGlassSparrow`、`ThingsTimewarpPocketwatch`、`ThingsChromaticSlimeLarge`、`ThingsReverseSalamander`、`ThingsTeapotHermitCrab`、`ThingsGildedScarab`、`ThingsDiningCarWaiter`、`ThingsCorsairGalleon` 与 `ThingsRockSnail` A9+ 布局，达成全量 **`LABEL_HIT_MOVE = 0` / `ICON_TEXT_TIGHT = 0` / `LABEL_LEFT_CLIP = 0`**。

---

## 4. 衍生物与工具门禁（Derivatives & Gates）

- [scripts/verify_project.py](../../scripts/verify_project.py)：升级 `verify_intentgraph_contract(errors)`（严格 schema、字典遍历、禁引能力、本地化零死键/零重复条件）。
- [scripts/verify_pck.gd](../../scripts/verify_pck.gd)：`_verify_intentgraph_resources()` 校验打入 PCK 的 JSON 可挂载与解析。
- [export_presets.cfg](../../export_presets.cfg)：`include_filter` 纳入 `STS2_Things/intentgraph.json`。
- [CONTEXT.md](../../CONTEXT.md) & [docs/adr/0003-intent-graph-adaptation.md](../adr/0003-intent-graph-adaptation.md)：同步 89 怪、8 形态、5 个实存 `Ig*` 属性、剥离键查表规则与 `IntentGraphLayouter` 渲染约束。
- 4 张归档预览图：`docs/previews/intentgraph2-{bosses-zhs,mechanics-zhs,eng-parity,dread-and-live-zhs}.png`（无残留 `build/ig2_work/` 临时目录）。

---

## 5. 双版本验证矩阵（Verification Matrix）

| 门禁 / 探针 | `v114.0` | `v111.1` | 关键指标 / 备注 |
| --- | :---: | :---: | --- |
| `dotnet build -t:Rebuild -c Release` | **PASS** | **PASS** | `0` 警告 `0` 错误；双版本 DLL SHA-256 独立 |
| Godot 4.5.1 `--import` & `--export-pack` | **PASS** | **PASS** | 导出日志 `0` `ERROR:`/`SCRIPT ERROR:`；共用 PCK `819,847,412` B |
| `verify_pck.gd`（隔离工程挂载） | **PASS** | **PASS** | `STS2_Things PCK runtime asset contract: PASS` |
| `verify_project.py --pck` | **PASS** | **PASS** | 89/89 怪覆盖、严格 schema、`358/358` 双语键、0 禁引能力、0 死键 |
| `HarmonyTargetProbe` | **PASS** | **PASS** | `SavedProperty` 48 类 `PASS`，`2.0.13.0` 全补丁目标命中 |
| `Ig2LiveProbe`（实机 `intentgraph2` v1.7.1） | **PASS** | **PASS** | `v114.0` 加载 `intentgraph2core.dll`（含 `isDread`）；`v111.1` 加载 `intentgraph2core-lt-0.113.0.dll`；双版均 `monsters=89 encounters=56 igWarns=0 igErrors=0 graphFailures=0`，`LABEL_HIT_MOVE=0 / ICON_TEXT_TIGHT=0 / LABEL_LEFT_CLIP=0`，`VakuuRemnantElite` `NullRunState` 手数 `=1`，`RadioJellyfish.IgLiveEchoDamage=(5,6)` |
| `build-unified.ps1`（Bootstrap 编译） | **PASS** | **PASS** | `STS2_Things.Bootstrap.dll` `0` 警告 `0` 错误，含 BaseLib 桥接 |
| `UnifiedPackageProbe` | — | **PRE-EXISTING FAIL** | 仅报告本任务无关的既有差异：`only-left=[STS2_Things.Powers.ThingsOysterAgilityPower]`（未擅动无关能力/引导逻辑） |
| 全量 89 怪 OpenGL 渲染目视复查 | **PASS** | — | 全 88 张默认可见怪 + 13 张 Dread + 2 张实战翻转 + 20 怪复查板 + 4 张终版拼板逐一 `read_file` 验收 |
