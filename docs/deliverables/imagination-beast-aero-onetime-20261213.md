# 想象之兽「千禧形态」整场战斗仅切入一次重构与图鉴/意图图收口交付（`2026-12-13`）

- **交付日期**：`2026-12-13`
- **对应基线**：`STS2_Things` `v3.2.3.0`（零 `#if`，双版本 `v115.0` + `v111.1` Release `0w/0e` + 共享 PCK，未改模组版本号、未装入 Steam `mods/`、未发布工坊/统一包）
- **核心目标**：将第三幕 Boss **想象之兽（`ThingsImaginationBeast`）** 的 **千禧形态（`AeroImaginationForm` / `aero`）** 改为**整场战斗严格只切入一次**——首轮进入施放「水波」赋予永久「纯净（`ThingsPurityPower`）」并在 2 招后切出，此后在本场战斗的所有后续轮次永久退场、永不再抽中；同步清理原「千禧重访（已持纯净→水波改活力）」分支的图鉴分页、IntentGraph2 规则、悬停提示与双语词条。

---

## 一、成品（Finished Artifacts）

### 1.1 代码、配置与探针修改清单（共 `13` 文件，生产 C# 零 `#if`）

| 模块 | 文件路径 | 变更内容 |
| --- | --- | --- |
| 形态接口 | [`STS2_Things/Monsters/ImaginationForms/ImaginationFormModels.cs`](../../STS2_Things/Monsters/ImaginationForms/ImaginationFormModels.cs) | `IImaginationBeastForm` 新增 `bool IsRetiredForCombat(ThingsImaginationBeast boss)`，基类 `ImaginationBeastFormBase` 默认返回 `false`，把「整场永久退场」与「临时延后（`CanEnterForm`）」解耦 |
| 轮转抽袋 | [`STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs`](../../STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs) | `DrawNextForm` 新增可选参数 `Func<string, bool>? isPermanentlyRetired = null`：抽前剔除袋内已退场形态、重填第二轮及之后抽袋时排除已退场形态、在常规分支/延后兜底分支（保留写实形态第一轮末兜底压轴）/边界回退分支全路径跳过已退场形态 |
| Boss 主体 | [`STS2_Things/Monsters/ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs) | `BestiaryFormPageCount` 由 `10 → 9`；删除 `_aeroEnteredWithPurity` 及其克隆/读写方法与 `IgAeroShowRevisit`；图鉴映射 `IgActiveFormState` 调整为 `0..8`；新增 `public bool HasVisitedForm(string formId)`；全部 4 处 `DrawNextForm` 与 `FindSoleNextCandidate` 均传入 `IsRetiredForCombat` 判定；仅在非随机开篇路由下记录开篇已访形态 |
| 千禧形态 | [`STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs) | 覆写 `IsRetiredForCombat`（`boss.HasVisitedForm(AeroFormId) \|\| boss.TryGetCreature()?.HasPower<ThingsPurityPower>() == true`）与 `CanEnterForm => !IsRetiredForCombat(boss)`；移除 `OnEnterFormSync` / `OnExitFormAsync` 空壳与重访记录；保留 `ExecuteAquaRippleMoveAsync` 内 `else` 活力分支作单态调试防御兜底 |
| 流动涂鸦能力 | [`STS2_Things/Powers/ThingsFlowingScribblesPower.cs`](../../STS2_Things/Powers/ThingsFlowingScribblesPower.cs) | 千禧态 `ExtraHoverTips` 精简为仅 `[HoverTipFactory.FromPower<ThingsPurityPower>()]`（移除 `VigorPower` 提示）；`SmartDescriptionLocKey` 统一返回 `aeroDescription` |
| 图鉴桥接 | [`STS2_Things/Compatibility/Mods/IntentGraph2Compatibility.cs`](../../STS2_Things/Compatibility/Mods/IntentGraph2Compatibility.cs) | 同步头部 XML 注释为 `9` 页独立形态图（实现已动态读取 `ThingsImaginationBeast.BestiaryFormPageCount`） |
| 意图图规则 | [`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json) | 移除 6 条 `m.IgAeroShowRevisit` 千禧重访分支规则（`60 → 54` 条），收拢总览标签分支（`lbl_aero_a9 → lbl_aero_a8`、`lbl_aero_d → lbl_aero_a8`、`lbl_aero_a9_d → lbl_aero_a8_d`） |
| 意图图双语 | [`STS2_Things/localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)<br>[`STS2_Things/localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 删除 6 条 `form_aero_revisit_*` 与 3 条未引用 `lbl_aero_{a9,a9_d,d}` 键（双语各 `446` 键对称）；更新 `form_aero_first_{base,a8,a8_d}` 与 `lbl_aero_{base,a8,a8_d}` 明确「整场仅一次 / 2招后切形态且本战不再进入」 |
| 能力双语 | [`STS2_Things/localization/zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json)<br>[`STS2_Things/localization/eng/powers.json`](../../STS2_Things/localization/eng/powers.json) | 删除 `THINGS_FLOWING_SCRIBBLES_POWER.aeroRevisitDescription`（双语各 `469` 键对称）；更新 `aeroDescription` 为「整场仅切入一次。使用`[gold]水波[/gold]`时获得永久`[gold]纯净[/gold]……」及对应英文 |
| 网页导出器 | [`tools/IntentGraphWebExporter/ExporterNode.cs`](../../tools/IntentGraphWebExporter/ExporterNode.cs) | 想象之兽拆分变体由 `10 → 9`（更新 `form5_aero` 为 `06 · 千禧之兽（整场一次）`，删除 `form5_aero_purity`，重排 `07..09` 对应 `PreviewPage(6..8)`，总览更新为 `9 行总览合图`） |
| 行为探针 | [`tools/CaveGodProbe/ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs) | 同步 Section 4 第二轮抽袋（`8 → 7` 态，断言千禧永久缺席及第三轮边界）、Section 11（`!CanEnterForm && IsRetiredForCombat`、HoverTips 仅含纯净不含活力）、新增 Section `11b`（连续 21 次形态切换跨 3 轮验证千禧永不重返且其余 7 态正常轮转）及 Section 15 本地化校验 |

### 1.2 构建成品与校验哈希（`v3.2.3.0`，共享 PCK）

| 目标版本 | 文件 | 大小 (Bytes) | SHA256 |
| --- | --- | ---: | --- |
| `v115.0` | `build/v115.0/STS2_Things.dll` | `7,888,384` | `AAF68747C7BB989DFD9691E10497A6CE8A7ED74ECDA2AFA7B53D47783B6A6230` |
| `v115.0` | `build/v115.0/STS2_Things.json` | `285` | `39850D5A0342F6F004C6BE5ACCF8EC913058A8F2833DB254D3DD24A281D7D61C` |
| 共享 PCK | `build/v115.0/STS2_Things.pck`（`v111.1` 共用） | `694,779,900` | `9B114772B6E871A12D9428B106C413D61D92153AA5689652F0E5F7993353CBFB` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,838,208` | `F546C3590B541B7B1B3ECFEF5B2BC1C658EF2B1FD94B6DF0E88024BEA44F7FC8` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `0635927B218C37577EBC6445632894BE36F7611015366753EA642FF9EEDBE6F1` |

---

## 二、设计（Design & Specs）

### 2.1 「临时延后」与「整场退场」双语义分离

原有 `ImaginationFormRotationBag.DrawNextForm` 仅有一个 `isEligible` 谓词，且在袋中无满足 `isEligible` 项时会走兜底回退（忽略 `isEligible` 直接抽取），用于保证 **写实形态（`RealismImaginationForm`）** 在 Boss 血量尚未降至 `≤50%` 时延后至第一轮末压轴出场。如果直接复用 `CanEnterForm` 禁止千禧二次切入，第二轮抽完其余 7 态后仍会被该兜底分支强行重新抽中。

本轮新增独立的 `IsRetiredForCombat(ThingsImaginationBeast boss)` 契约，在抽袋与重填两个层面彻底分流：

```mermaid
flowchart TD
    A["DrawNextForm 入口"] --> B["先从 _remainingBag 剔除全部 isPermanentlyRetired 形态"]
    B --> C{"_remainingBag 为空?"}
    C -- "是（进入新一轮）" --> D["仅用非退场形态重填抽袋（Round 2+ 仅 7 态，不含千禧）"]
    C -- "否" --> E["保留当前轮剩余非退场候选"]
    D --> E
    E --> F["优先筛选：非当前形态且 isEligible 为真"]
    F --> G{"找到候选?"}
    G -- "是" --> H["RNG 确定性抽取并移出本轮抽袋"]
    G -- "否" --> I["延后兜底：仅在非当前且非退场候选中抽取（保留写实首轮末压轴）"]
    I --> J{"找到候选?"}
    J -- "是" --> H
    J -- "否" --> K["边界回退：从其余非退场形态中选或保持当前形态（永不召回已退场千禧）"]
```

- **退场判定**：`AeroImaginationForm.IsRetiredForCombat(boss)` 在 `boss.HasVisitedForm("aero")` 或 Boss 已持有 `ThingsPurityPower` 时即返回 `true`。
- **首轮与后续轮容量**：
  - **第 1 轮**：全部 `8` 大形态（开篇星夜 + 其余 `7` 态）依次切完，其中千禧必在首轮现身一次、通过「水波」赋予永久「纯净」，2 招后切出并立即标记退场。
  - **第 2 轮及之后**：抽袋容量固定为 **`7` 态**（星夜 / 拼贴 / 立体 / 水墨 / 极繁 / 字符 / 现实），跨任意轮次（已实测连续 21 次切态跨 3 轮）均不再切回千禧。
- **防御性兼容**：保留 `AeroImaginationForm.ExecuteAquaRippleMoveAsync` 内已持纯净改获活力的 `else` 代码路径，防止单形态调试模式或外部强制挂纯净后重复触发异常；正常战局中因千禧永不重返，该分支不再暴露给玩家，图鉴/能力悬停/意图图亦已完全收口。

### 2.2 更新后的最终双语文案口径

- `THINGS_FLOWING_SCRIBBLES_POWER.aeroDescription`：
  - `zhs`：`整场仅切入一次。使用[gold]水波[/gold]时获得永久[gold]纯净[/gold]，加快自身在回合结束时减少的能力层数衰减。`
  - `eng`：`Entered once per combat. Using [gold]Ripple[/gold] grants permanent [gold]Purity[/gold], accelerating its end-of-turn power decay.`
- `things.imagination_beast.form_aero_first_{base,a8,a8_d}`（意图图独立千禧页）：
  - `zhs`：`【千禧 · 整场一次】水波赐永久「纯净」：回合末自动减1的能力改为减3\n泡泡潮获得28/32/36挡与+1力量；2招后切形态且本战不再进入`
  - `eng`：`Aero (Once/Combat) · Ripple grants perm Purity (turn-end -1 → -3)\nBubble Wave gains 28/32/36 Blk & +1 Str; switches after 2 moves & retires`

---

## 三、衍生物与构建验收（Derivatives & Verification）

| 验证项目 | 目标/命令 | 实测结果 |
| --- | --- | --- |
| 静态源码与 PCK 契约审计 | `python scripts/verify_project.py --pck build/v115.0/STS2_Things.pck` | **PASS**（零错误、零孤立键、零 `#if`） |
| 本地化双语对称与占位符审计 | `sts2_localization_audit`（`zhs` vs `eng`） | **`powers.json` (`469` 键) / `intentgraph.json` (`446` 键) 均 `valid: true`、`issue_count: 0`** |
| `v115.0` Release 构建 + 全量 PCK + Harmony | `scripts/build.ps1 -TargetVersion v115.0` | **`0w / 0e`**；FMOD `PASS`；PCK 契约 `PASS`；BaseLibBridge `0w/0e`；SavedProperty `PASS (48 types)`；Harmony `PASS (3.2.3.0)` |
| `v111.1` Release 构建（共用 PCK）+ Harmony | `scripts/build.ps1 -TargetVersion v111.1 -ReusePck build/v115.0/STS2_Things.pck` | **`0w / 0e`**；BaseLibBridge `0w/0e`；SavedProperty `PASS (48 types)`；Harmony `PASS (3.2.3.0)` |
| 想象之兽全形态行为回归探针 | `scripts/test-imagination-beast.ps1 -TargetVersion v111.1` | **`0w / 0e`、`probe.stderr.log = 0 B`、`ThingsImaginationBeast action regression: PASS`**（含第 2 轮 `7` 态抽袋、千禧 `!CanEnterForm && IsRetiredForCombat`、HoverTips 仅纯净无活力、连续 `21` 次切态跨 3 轮千禧 `0` 重返断言） |
| 真实 `intentgraph2 v1.8.0` 离线导出核验 | `scripts/export-intentgraph-web.ps1 -OutDir <scratch>`（`v115.0` + 工坊 `intentgraph2`） | **`IntentGraphWebExporter` `0w / 0e`**；`STS2_Things v3.2.3 (v115.0) - 加载成功!`；`IG2_WEB_EXPORT_PASS`；**想象之兽 `9` 形态页 + `1` 总览 = `10` 变体（`zhs/eng × a0/a8/a9/d` 共 `80` 张图）`0` 错 `0` 告警**（隔离导出至临时目录，验证后已清理） |

---

## 四、视觉/动图说明与诚实验证边界

1. **视觉与动图**：本轮为纯轮转状态机、Bestiary 分页计数、IntentGraph2 规则与双语文本收口，未改动任何骨骼、贴图、着色器、音效或战斗场景，因此无新增预览图或 GIF。
2. **`v115.0` `CaveGodProbe` 已知编辑态约束**：`CaveGodProbe.csproj` 在 `v115.0` 下以 `0w/0e` 编译通过；运行时因原版 `v0.115.0` `SlayTheSpire2.pck` 剥离了 `.cs` 源文件（详见 [`v0115-adaptation-20261211.md`](v0115-adaptation-20261211.md) §2.2），Godot Editor 进程实例化原版 `creature.tscn` 会在进入回归主体前报 `NCreature.cs` 缺失，因此全量行为与场景断言于 `v111.1` 完成零错闭环，`v115.0` 侧通过 `build.ps1`、`HarmonyTargetProbe` 与 `IntentGraphWebExporter` 实机装载 `STS2_Things.dll` + `intentgraph2 v1.8.0` 验证通过。
3. **未执行与保留项**：
   - 未改动版本号（维持 `3.2.3.0`），未覆盖 `dist/`、`build/unified/` 或 Steam `mods/`，未启动 Steam 客户端手打实机/联机局。
   - 静态网页目录 `docs/intentgraph-web/`（`data.js` / `index.html`）未在本轮重导写入（避免混入工作区其他并行改动），待下次统一发布时运行 `.\scripts\export-intentgraph-web.ps1` 并同步 `index.html` 文案（`10 → 9`）即可一并刷新。
