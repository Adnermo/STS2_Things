# 第三幕「征程」Buff 按阶段动态说明与悬浮框裁剪交付

- **日期**：2026-12-06
- **模组版本**：`v3.0.0`（未升版，未改动 Steam `mods/`，未发布）
- **变更性质**：**14** 个能力 C# 文件（动态 `SmartDescriptionLocKey` 与动态 `ExtraHoverTips`，**零 `#if`** 双版本兼容）+ 双语 `powers.json`（每语种更新 **17** 键、新增 **18** 键，共 **70** 键变动，`414 → 432`）+ **2** 份原生探针断言加固；**`intentgraph.json` 完整意图循环 100% 保留未改动**；零 `.title`/ID/玩法数值改动
- **关联前序**：[第三幕非 Boss 怪物 Buff 精简交付](act3-monster-buffs-condense-20261206.md) · [全表本地化原版文风对齐交付](full-localization-vanilla-style-polish-20261206.md)

---

## 1. 成品清单与量化指标

响应反馈「只在对应阶段给出对应说明，不要全量列出，太影响观感了（如想象之兽与日与月）」，并按确认口径执行：
- **A1（范围）**：第三幕全套（**想象之兽** + **日与月** + 3 处单键多态非 Boss 能力 `巡夜` / `重构` / `反客为主` + 6 处既有分叉能力的副悬浮框裁剪 + 精简三层 Boss 词条）。
- **A2（副悬浮框）**：`ExtraHoverTips` 严格随当前阶段动态返回，并精简 `祛魅` 的 7 个常见原版属性副框（利用 `PowerModel.HoverTips` 在 `v114.0` `:399` 与 `v111.1` `:400` 均逐次动态求值的原生机制，零 Harmony 补丁、零 `#if`）。
- **A3（意图图与静态说明）**：`intentgraph.json` 意图状态机循环完整保留不删改；局内仅显示当前阶段说明，静态 `.description`（`流笔星潮`、`日月轮替`）改为不剧透概括句，保留低档关键惩罚预告（如 `车速` 满档急刹）。

### 核心量化变化

> 统计口径：剥离 BBCode 标签（`[tag]`/`[/tag]`），将每个 SmartFormat 占位符 `{...}` 替换为单字符 `0`，中文去空白，英文合并连续空白。

| 维度 | 改造前 | 改造后 | 变化 |
| --- | ---: | ---: | --- |
| `流笔星潮`（想象之兽）单次战斗主说明（ZHS） | `91` 字（全列 8 画风 + 收割） | **`15–42` 字**（仅当前形态） | **-54% ~ -84%** |
| `流笔星潮`（想象之兽）`ExtraHoverTips` 数量 | **`10` 框**（常驻全弹） | **`1–3` 框**（原型 `0` 框） | **-70% ~ -90%** |
| `祛魅`（现实形态）`ExtraHoverTips` 数量 | **`7` 框**（7 项原版属性） | **`0` 框**（主说明已列出） | **-100%** |
| `日月轮替`（日与月）静态 `.description` | `78` 字（剧透月→日→明） | **`25` 字**（不剧透概括） | **-68%** |
| `巡夜`（熄灯吏）`ExtraHoverTips`（熄灯期 / 白昼） | `5` 框 / `5` 框 | **`2` 框 / `0` 框** | **-60% / -100%** |
| 本轮更新的 17 键累计 · **ZHS / ENG** | `913` / `2,717` | **`551` / `1,603`** | **-39.6% / -41.0%** |
| 全模组 `smartDescription` 分布（`n=107`） | `p75 44.0 / p90 56.4 / p95 69.7` | **`p75 40.5 / p90 49.2 / p95 59.7`** | Top 8 已**零第三幕能力**（含双 Boss） |

### 修改文件清单

- **本地化（2）**：[zhs/powers.json](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/powers.json) · [eng/powers.json](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/powers.json)（LF、UTF-8 无 BOM，`414 → 432` 键）
- **能力 C#（14，均位于 `STS2_Things/STS2_Things/Powers/`）**：
  - [ThingsFlowingScribblesPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsFlowingScribblesPower.cs)（+`SmartDescriptionLocKey` 10 态、动态 `ExtraHoverTips`、`SetOpeningFormStyle` 补调 `UpdateDynamicVars()`）
  - [ThingsDisenchantedPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsDisenchantedPower.cs)（`ExtraHoverTips` `7 → 0`）
  - [ThingsCelestialCyclePower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsCelestialCyclePower.cs)（+`IsTransitioning` 月/日 0 HP 过渡态）
  - [ThingsLunarFrostPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsLunarFrostPower.cs)（+`_pending && hasFrozen` `activePendingDescription`）
  - [ThingsSolarScorchPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsSolarScorchPower.cs)（+`activePendingDescription` + 动态 `Exhaust` 副框）
  - [ThingsNightwatchPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsNightwatchPower.cs)（4 态 `SmartDescriptionLocKey` + 动态 `ExtraHoverTips`）
  - [ThingsTetraRefoldPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsTetraRefoldPower.cs)（+`IsReviving` `revivingDescription`）
  - [ThingsVakuuProxyPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsVakuuProxyPower.cs)（+`_isInMonsterPhase` `monsterPhaseDescription`）
  - [ThingsCorsairLinesPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsCorsairLinesPower.cs)（`stunned` 2 框、`fury` `0` 框）
  - [ThingsBoilerPressurePower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsBoilerPressurePower.cs)（`open` 爆门 `4 → 1` 框）
  - [ThingsSolarEclipsePower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsSolarEclipsePower.cs)（移除已删除词条残留 `Block` 框，`3 → 2`）
  - [ThingsTableMannersPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsTableMannersPower.cs)（移除已移交意图栏的 `Block`/`Weak`/`Strength` 框，`3 → 0`）
  - [ThingsCanvasRetreatPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsCanvasRetreatPower.cs)（入画前 `1` 框 `Intangible`，入画中 `2` 框 `Intangible + Vulnerable`）
  - [ThingsTrainSpeedPower.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsTrainSpeedPower.cs)（0 档停驻 `0` 框，其余 `1` 框 `Vulnerable`）
- **原生探针断言加固（2）**：
  - [ImaginationBeastActionRegression.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/ImaginationBeastActionRegression.cs#L3384-L3406)（双语遍历校验 `THINGS_FLOWING_SCRIBBLES_POWER` 全 10 键 SmartFormat 及原型 `FlowingScribbles`/`Disenchanted` `HoverTips.Count() == 1`）
  - [SunAndMoonActionRegression.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/SunAndMoonActionRegression.cs#L147-L180)（双语遍历校验 `CelestialCycle`/`LunarFrost`/`SolarScorch`/`SyzygyCorona` 全 12 键 SmartFormat）

---

## 2. 设计与阶段路由明细

### 2.1 想象之兽 · `流笔星潮`（`ThingsFlowingScribblesPower`）

| 阶段 / `_activeFormId` | 路由键后缀 | ZHS 字数 | `ExtraHoverTips`（原 10 框） |
| --- | --- | ---: | --- |
| 原型（`!IsMutable`） | `.description` | 25 | `[]` (**0**) |
| `starry_night`（`PaintStage < 3` 开场浸染） | `.smartDescription` | 42 | `涂鸦` · `格挡` · `力量` (**3**) |
| `starry_night`（`PaintStage >= 3` 满染循环） | `.starryDescription` | 35 | `涂鸦` · `格挡` · `力量` (**3**) |
| `collage`（拼贴） | `.collageDescription` | 35 | `拼贴` · `格挡` · `力量` (**3**) |
| `picasso`（立体） | `.picassoDescription` | 17 | `解构` (**1**) |
| `inkwash`（水墨） | `.inkwashDescription` | 16 | `留白` (**1**) |
| `aero` 首访（未持有 `纯净`） | `.aeroDescription` | 20 | `纯净` (**1**) |
| `aero` 再访（已持有 `纯净`） | `.aeroRevisitDescription` | 15 | `纯净` · `活力` (**2**) |
| `maximalist`（极繁） | `.maximalistDescription` | 29 | `极繁主义` · `力量` (**2**) |
| `ascii`（字符） | `.asciiDescription` | 22 | `字符化` (**1**) |
| `realism`（现实） | `.realismDescription` | 21 | `祛魅` (**1**) |

> 同 Boss 伴生能力：`THINGS_PURITY_POWER.smartDescription` `21→19` 字；`THINGS_MAXIMALISM_POWER` `.description` `49→36` / `.smartDescription` `60→43` 字；`THINGS_DISENCHANTED_POWER` 主说明 `39` 字不变，副框 `7→0`。英文招式名核实 `AQUA_RIPPLE` 为 `[gold]Ripple[/gold]`（与 `eng/monsters.json:347` 一致）。

### 2.2 日与月（`ThingsSunAndMoon`）

- **`THINGS_CELESTIAL_CYCLE_POWER`（日月轮替）**：
  - `.description`（静态概括，不剧透 P3）：`78 → 25` 字
  - 月存活 `.smartDescription`：`45 → 38` 字；月 0 HP 过渡 `.moonTransitionDescription`：**`30` 字**
  - 日存活 `.sunSmartDescription`：`39 → 32` 字；日 0 HP 过渡 `.sunTransitionDescription`：**`24` 字**
- **`THINGS_LUNAR_FROST_POWER`（月霜）**：`.description`/`.smartDescription` `45 → 30` 字；`.activeDescription` `39 → 20` 字；新增双态叠加 `.activePendingDescription`（**`30` 字**，修复 `_pending && hasFrozen` 时隐藏下回合冻结预告的边角问题）。
- **`THINGS_SOLAR_SCORCH_POWER`（日灼）**：`.description`/`.smartDescription` `45 → 31` 字；`.activeDescription` `34 → 17` 字；新增 `.activePendingDescription`（**`24` 字**），`Exhaust` 副框仅在存在生效 `着火` 牌时显示（`2 → 1..2`）。
- **`THINGS_SYZYGY_CORONA_POWER`（合朔蚀冠）**：`.description` `80 → 52` 字；`.smartDescription` `70 → 48` 字。

### 2.3 第三幕其余多态能力与副框裁剪

- **`THINGS_NIGHTWATCH_POWER`（巡夜）**：4 态分叉——亮灯期 `.smartDescription`（`48 → 32` 字，**2** 框：`晦暗`+`力量`）→ 全灭期 `.darknessDescription`（`37` 字，**4** 框）→ 即将日出 `.sunrisePendingDescription`（`29` 字，**5** 框）→ 白昼 `.daylightDescription`（`22` 字，**0** 框）。
- **`THINGS_TETRA_REFOLD_POWER`（重构）**：存活 `.smartDescription` / 0 HP 坍塌 `.revivingDescription`（`34` 字）。
- **`THINGS_VAKUU_PROXY_POWER`（反客为主）**：玩家出牌 `.smartDescription` / 操控鬼手 `.monsterPhaseDescription`（`30` 字）。
- **副悬浮框动态裁剪**：`跳帮滑索`（`3→2→0`）、`锅炉气压`（`4→1`）、`蚀日`（`3→2`）、`餐桌礼仪`（`3→0`）、`入画`（`2→1/2`）、`车速`（`1→0/1`）。

---

## 3. 衍生物与验证矩阵

### 验证矩阵（分层如实记录）

| 层级 | 检查项 | 结果 | 备注 |
| --- | --- | --- | --- |
| 静态 / MCP | `sts2_localization_audit` (`zhs` vs `eng` `powers.json`) | **PASS** | `entries: 432`, `missing_keys: []`, `extra_keys: []`, `issue_count: 0`, `valid: true` |
| 静态 / 脚本 | `apply_phase_scoped_powers_t4.py` 内建校验 | **PASS** | 占位符与 BBCode 标签计数逐键完全对称、LF 无 BOM、零 `[n]`/分号/`敌方回合`/`.title` 变动、`.description` 不含 `50%` |
| 静态 / 仓库 | `python -X utf8 STS2_Things/scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS`（14 份 C# 零 `#if` 违规） |
| 隔离编译 · `v114.0` | `dotnet build STS2_Things.csproj -c Release` → `scratch/v114_bin_t4/` | **PASS** | `0` 错误 `0` 警告（2.57s） |
| 隔离编译 · `v111.1` | `dotnet build STS2_Things.csproj -c Release` → `scratch/v111_bin_t4/` | **PASS** | `0` 错误 `0` 警告（11.52s） |
| 隔离 PCK | Godot 4.5.1 `--export-pack "STS2 PCK"` → `scratch/STS2_Things_t4.pck` | **PASS** | `[ DONE ] savepack`（`660.15 MB`），`forbidden: 0`，仅 2 条既有无害 `.NET Sdk 10.0.7` 编辑器插件 stderr |
| PCK 校验 | `verify_project.py --pck` + `verify_pck.gd` | **PASS** | `source audit: PASS` & `PCK runtime asset contract: PASS` |
| `v114.0` 原生探针（11 套） | `vakuu-remnant` (**753**) · `imagination-beast` *(含新增 20 项双语 SmartFormat + 4 项 HoverTips 数量断言)* · `sun-and-moon` *(含新增 24 项双语 SmartFormat 断言)* · `lantern-snuffer` · `tetra-construct` *(首跑 Godot 原生退出段错误 `-1073741819`，复跑绿灯)* · `corsair-galleon` (**722**) · `coalbelly-furnace` (**372**) · `eclipse-devourer` · `dining-car-waiter` (**232**) · `unframed-portrait` (**371**) · `brake-fiend` (**93**) | **11/11 PASS** | 明示计数 **2,543** 项断言/检查 + 5 套无计数 `PASS` |
| `v111.1` 跨版本烟测 | `test-sun-and-moon.ps1 -TargetVersion v111.1` | **PASS** | `0` 错 `0` 警，双语分阶段键 SmartFormat 断言全绿 |
| 剩余边界说明 | ① 5 个非 Boss 新增键（`巡夜`×3、`重构`×1、`反客为主`×1）已通过静态占位符/括号/MCP 审计及对应探针战斗流程，未单独在探针内写死 `LocString` 逐键渲染断言；② 未运行整包 `build.ps1` 与 Steam 实机局内悬停框目视 | — | 待统一出包安装至 Steam `mods/` 后实机复核 |

### 临时脚本与备份（未写入仓库）

- 改前快照：`scratch/before_loc_t4/{zhs,eng}/powers.json`
- 批处理与探针脚本：[apply_phase_scoped_powers_t4.py](file:///C:/Users/adner/.gemini/antigravity/brain/4659100a-6751-42f8-a107-c749abb7598f/scratch/apply_phase_scoped_powers_t4.py) · [run_probes_t4.ps1](file:///C:/Users/adner/.gemini/antigravity/brain/4659100a-6751-42f8-a107-c749abb7598f/scratch/run_probes_t4.ps1)

---

## 4. 视觉与 GIF 说明

本轮仅调整 Buff 动态文本路由与 `ExtraHoverTips` 集合，未改动任何立绘、Spine 骨骼、动画、着色器或音频资产，故无需录制 GIF。
