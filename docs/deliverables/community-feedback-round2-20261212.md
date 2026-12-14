# 社区贡献站二轮 15 条玩家建议甄选合入与「暗潮狂涌」隐藏重构交付（`2026-12-12`）

- **交付日期**：`2026-12-12`
- **对应基线**：`STS2_Things` `v3.2.3` 工作区（零 `#if`，未改动模组版本号、未修改 `dist/` 或 Steam `mods/`）
- **线上贡献站**：[`https://text.adnermo.online`](https://text.adnermo.online)（Worker 版本 `e9c3160f-b153-4a68-a879-31424c1aafb3`，二轮 `15` 条与全站 `50` 条建议均已同步完毕：`total: 50, pending: 0, approved: 0, merged: 31, rejected: 19, votes: 78, endorsements: 43, comments: 3`）

---

## 1. 对齐范围与核心决策

对贡献站新增的 **15 条待审提案**（`123` 11 条 + `寡廉鲜齿` 4 条）逐一对照 C# 源码、原版 `v0.114.0` 本地化语料（`ASLEEP_POWER`、`PLATING_POWER`、`TEMPORARY_DEXTERITY_DOWN`）与测试约束完成核查并对齐执行 **14 条重构采纳 + 1 条婉拒 +「暗潮狂涌」隐藏收口**：

1. **`123` 全部 `11` 条**：保留玩家难以从头顶意图看出的核心机制、硬断言与关键 `DynamicVars`，按原版简练语风全部重写并同步中英双语（顺手将 `THINGS_JUVENILE_SLEEP_POWER` 旧术语「多层护甲」统一修正为原版 `覆甲 / Plating`）。
2. **`暗潮狂涌（ThingsAbyssalSurgePower）`**：采纳作者建议并依据 [`ThingsAbyssalInkmaw.cs`](../../STS2_Things/Monsters/ThingsAbyssalInkmaw.cs) 实证，保留类型以兼容旧档的同时设 `IsVisibleInternal => false` 并停止在 Phase 2 挂入，同步摘除 [`ThingsAbyssalTideLockPower.cs`](../../STS2_Things/Powers/ThingsAbyssalTideLockPower.cs) 的 `ExtraHoverTips` 联动与 [`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json) 16 处图标芯片。
3. **`寡廉鲜齿` `#1 / #2 / #4` 采纳、`#3` 婉拒**：采纳《想象之兽》战败语（补 `[gold]{encounter}[/gold]` 与句号、保留 `[red]虚幻[/red]/[blue]真实[/blue]` 染色）、《人面柱》战败语（补句号）及《白旗》风味（修「羞愧地 / 另一只手 / ……」），同步英语；婉拒《断袖》玩梗提案 `SUB-274f8b294d`。

---

## 2. 代码、意图图与双语修改清单

### 2.1 「暗潮狂涌」隐藏与审核链收口

| 文件 | 变更内容 |
|---|---|
| [`STS2_Things/Powers/ThingsAbyssalSurgePower.cs`](../../STS2_Things/Powers/ThingsAbyssalSurgePower.cs) | 新增 `protected override bool IsVisibleInternal => false;`（保留类定义防旧存档反序列化失效） |
| [`STS2_Things/Monsters/ThingsAbyssalInkmaw.cs`](../../STS2_Things/Monsters/ThingsAbyssalInkmaw.cs) | `ExecutePhase2SurgeCoreAsync` 不再施加 `ThingsAbyssalSurgePower`，并移出 `AssetPaths` 预载列表 |
| [`STS2_Things/Encounters/ThingsAbyssalInkmawBossEncounter.cs`](../../STS2_Things/Encounters/ThingsAbyssalInkmawBossEncounter.cs) | 从遇敌 `AssetPaths` 移除已隐藏 `ThingsAbyssalSurgePower` 图标预载 |
| [`STS2_Things/Powers/ThingsAbyssalTideLockPower.cs`](../../STS2_Things/Powers/ThingsAbyssalTideLockPower.cs) | 移除 `ExtraHoverTips` 对 `ThingsAbyssalSurgePower` 的悬停联动 |
| [`STS2_Things/STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json) | 从 `PHASE2_SURGE` 与 `PHASE2_SURGE_NO_SUMMON` 共 `16` 处移除 `THINGS_ABYSSAL_SURGE_POWER` 图标 |
| [`scripts/verify_project.py`](../../scripts/verify_project.py) | 将 `THINGS_ABYSSAL_SURGE_POWER` 加入 `forbidden_powers`（行 `908`）并从可见图标预载校验表移出（行 `4067`） |
| [`services/text-contrib/scripts/build_assets_and_catalog.py`](../../services/text-contrib/scripts/build_assets_and_catalog.py) | 将 `THINGS_ABYSSAL_SURGE_POWER` 加入 `HIDDEN_INTERNAL_POWERS`（`10 → 11` 项，行 `60`） |
| [`tools/DepthsProbe/DepthsAbyssalInkmawRules.cs`](../../tools/DepthsProbe/DepthsAbyssalInkmawRules.cs#L396-L405) | Phase 2 转场断言改为验证 `GetPower<ThingsAbyssalSurgePower>() == null` |
| [`tools/DepthsProbe/DepthsLocalizationSweep.cs`](../../tools/DepthsProbe/DepthsLocalizationSweep.cs#L282-L285) | 改为断言 `!ModelDb.Power<ThingsAbyssalSurgePower>().IsVisible` 及 `ThingsAbyssalTideLockPower` 不再引用该悬停提示 |

### 2.2 `14` 项采纳/重构文本明细（均已同步 `zhs` 与 `eng`）

| 提案 ID | 文件与键名 | 处理结果与关键口径 |
|---|---|---|
| `SUB-4afad7a428` | `powers` · `THINGS_TOWER_PIVOT_POWER.{description,smartDescription}` | `.description` 精简为轮转、未居中免疫及击碎击晕并强化其余石面；`.smartDescription` 同步精简并保留 `{ShatterStrength}` |
| `SUB-a3d62eaa47` | `powers` · `THINGS_LAMENT_SORROW_POWER.{description,smartDescription}` | 消除原句重复「受到」，保留 `[gold]人面塔[/gold]` 与 `[gold]悲叹面[/gold]死亡后移除。`（满足 [`DepthsHumanFaceTowerRules.cs`](../../tools/DepthsProbe/DepthsHumanFaceTowerRules.cs#L438-L443) 校验） |
| `SUB-0582260f27` | `powers` · `THINGS_ABYSSAL_TIDE_LOCK_POWER.{description,smartDescription,lockedDescription}` | 移除「获得暗潮狂涌」，精简为半血锁定、下次行动发动 `[gold]涨潮[/gold]`、清除负面与补满触腕 |
| `SUB-78ac70fdfd` | `powers` · `THINGS_ABYSSAL_SURGE_POWER.{description,smartDescription}` | 已隐藏该能力，条目标记 `内部二阶段强化状态。` / `Internal Phase 2 surge state.` |
| `SUB-747a557ca7` | `powers` · `THINGS_FLOWING_SCRIBBLES_POWER.asciiDescription` | 统一 `侵蚀为[gold]字符化[/gold]` 并补全 `最左牌数值与耗能翻倍，其余减半。` |
| `SUB-7c170e11de` | `powers` · `THINGS_LUNAR_FROST_POWER.{description,smartDescription,activePendingDescription}` | 理顺语序为 `随机使至多[blue]2[/blue]张[gold]手牌[/gold][gold]冻结[/gold]`，保留 `{ThawPlays}` 与 `至少保留[blue]3[/blue]张未冻结` |
| `SUB-e739757279` | `powers` · `THINGS_SOLAR_SCORCH_POWER.{description,smartDescription,activePendingDescription}` | 同步理顺为 `随机使至多[blue]2[/blue]张[gold]手牌[/gold][gold]着火[/gold]`，保留 `{Ticks}` 与 `至少保留[blue]3[/blue]张未着火` |
| `SUB-8f736001b9` | `powers` · `THINGS_COCOON_WEAVE_POWER.{description,smartDescription}` | 去掉冗余「移除[gold]织茧[/gold]」，保留回合开始回血与格挡数值 |
| `SUB-faac0edda3` / `SUB-95e1fe0cda` | `powers` · `THINGS_JUVENILE_SLEEP_POWER.{description,smartDescription}` | 对齐原版 `ASLEEP_POWER` 句式，统一 `多层护甲 → 覆甲` 并染色 `[blue]1[/blue]`，保留早醒失覆甲并 `[gold]击晕[/gold]` 核心对策 |
| `SUB-258a5f4d6e` | `powers` · `THINGS_JUVENILE_SIPHON_POWER.{description,smartDescription}` | 复刻原版 `TEMPORARY_DEXTERITY_DOWN` 单句 `在本回合结束前失去……`，兼顾时效性与极简长度 |
| `SUB-f8da6d0624` | `encounters` · `THINGS_IMAGINATION_BEAST_BOSS_ENCOUNTER.loss` | 补全 `[gold]{encounter}[/gold]` 与句号，保留 `[red]虚幻[/red]`/`[blue]真实[/blue]` 染色并同步 ENG |
| `SUB-18598d221d` | `encounters` · `THINGS_HUMAN_FACE_COLUMN_ENCOUNTER.loss` | `{character}成为了新的[gold]{encounter}[/gold]。` / `{character} became the new [gold]{encounter}[/gold].` |
| `SUB-bbf4a663f8` | `relics` · `THINGS_WHITE_FLAG.flavor` | `你羞愧地举起了白旗，可另一只手又偷偷摸向背后的小刀……` 与 ENG 同步 |
| `SUB-274f8b294d` | `relics` · `THINGS_MAGIC_GLOVE.flavor` | **婉拒（`rejected`）**：已附说明保留《断袖》原版冷兵器风味 |

---

## 3. 验证与线上部署记录（全部于最终编辑后执行）

| 验证项目 | 范围/目标 | 实测结果 |
|---|---|---|
| `sts2_localization_audit` | `powers` (`467`)、`encounters` (`116`)、`relics` (`129`) | **`3/3` `valid: true`，`issue_count: 0`** |
| JSON 对称 / 标签 / 无 BOM 检查 | 上述 3 组中英 6 文件 | **PASS**（键集一致、标签闭合、UTF-8 无 BOM） |
| `scripts/verify_project.py`（含 `--pck`） | 源码、意图图、隐藏能力与打包 PCK 契约 | **PASS** |
| `scripts/build.ps1 -TargetVersion v115.0` | `Release` + 全量 PCK（`SHA256 9C20AF83...`, `691,708,192 B`）+ Harmony | **0w / 0e**；`Harmony 3.2.3.0 PASS`；`SavedProperty (48 types) PASS`；`verify_pck.gd PASS` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck` | 共用 PCK 的 `v111.1 Release` + Harmony | **0w / 0e**；`Harmony 3.2.3.0 PASS`；`SavedProperty (48 types) PASS` |
| `DepthsProbe --loc-sweep-only`（`v115.0` & `v111.1`） | 全模组双语 SmartFormat + HoverTips + 隐藏/联动断言 | **`v115.0: PASS (7433 assertions)`**；**`v111.1: PASS (7341 assertions)`** |
| `test-depths.ps1 -HumanFaceTowerOnly`（`v115.0` & `v111.1`） | 人面塔机制与 `THINGS_LAMENT_SORROW_POWER` 硬断言 | **双版 `PASS (267 assertions)`** |
| `test-depths.ps1 -AbyssalInkmawOnly`（`v111.1`） | 渊墨巨蛸全循环与 `GetPower<ThingsAbyssalSurgePower>() == null` | **`PASS (415 assertions)`**（注：`v115.0` 下在运行完 Phase 2 逻辑后于 `card.tscn` 原生脚本引用 `res://src/Core/Nodes/Cards/NCard.cs` 处受 `v115` PCK 脚本剥离约束中断；全量 `test-depths.ps1` 另存在既有的行 418 `BossCaveGodForced` 双强制前置断言，非本次文本/隐藏改动引入） |
| `test-sun-and-moon.ps1`（`v111.1`） | 日·月·明双语能力与战斗动作回归 | **`PASS`**（`v115.0` 同 `card.tscn` 脚本引用中断） |
| `test-imagination-beast.ps1`（`v111.1`） | 想象之兽全 10 形态能力与战斗动作回归 | **`PASS`** |
| `test-lagavulin-hatchling.ps1`（`v111.1`） | 乐加维林幼体双语能力、沉睡/苏醒/虹吸回归 | **`v111.1 PASS (125 assertions)`**（`v115.0` 亦打印 `125 assertions` PASS 后因 `NCreatureVisuals.cs` PCK 脚本报错退出） |
| `test-overgrowth-hanging.ps1`（`v111.1`） | 倒悬茧 & 血翼悬蛾 `CocoonWeave` 回归 | **`PASS (402 assertions)`** |
| `test-things-config.ps1 -NeowOnly`（`v115.0` & `v111.1`） | 涅奥开局与《白旗》回归 | **双版 `PASS (cases=49)`** |
| `build_assets_and_catalog.py --skip-fonts` | 重建社区词条目录 | **`4,423` 键 / `576` 视觉组 / `24` 分区**（`THINGS_ABYSSAL_SURGE_POWER` 已标 `isInternal: true`） |
| `node --test tests/worker.test.mjs` | 贡献站后端 Miniflare + D1 集成测试 | **`12/12 PASS`** |
| Admin API 同步 & `wrangler deploy` | `https://text.adnermo.online` | **`total: 50, pending: 0, merged: 31, rejected: 19`**，版本 `e9c3160f-b153-4a68-a879-31424c1aafb3` 线上直查验证通过 |
