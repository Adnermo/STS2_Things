# 想象之兽（`ThingsImaginationBeast`）IntentGraph2 十形态独立状态机拆分交付

- **交付日期**：2026-12-11
- **适用模组版本**：`STS2_Things v3.2.2`（保持 `3.2.2` 不变，零 `#if` 编译符号，零 `intentgraph2` 编译期依赖）
- **适配目标**：`STS2 v0.115.0` + `v0.111.1` 双版本 × Steam 创意工坊 `intentgraph2 v1.8.0`（同时兼容 `intentgraph2core.dll` 与 `intentgraph2core-lt-0.113.0.dll`）
- **范围约束确认**：仅更新仓库源码、`docs/intentgraph-web/`、`build/v115.0/` 与 `build/v111.1/` 本地构建及交付归档；**未安装至 Steam `mods/`、未改动 `build/unified/` 或外部发布渠道**。

---

## 一、成品展示与实机效果

### 1.1 十形态独立状态机 1:1 实机总览（Godot 4.5.1 + `intentgraph2 v1.8.0`）

将原本挤在一张 `1383×1040` 的 9 行巨幅状态机拆分为 **10 张清晰单形态独立状态机**（`1.0x` 原生像素比例，零挤压、零重叠、零裁切）：

![想象之兽 IntentGraph2 十形态独立状态机 1:1 实机总览](../previews/imagination-beast-intentgraph-10forms-20261211.png)

### 1.2 战斗实时固定面板随形态自动切换实录（循环 GIF）

玩家在战斗中固定 `NIntentGraphPanel` 后，每次开篇上色、常规切态或半血/首轮末触发「现实」形态时，零依赖兼容桥在 **`0–4 ms`** 内自动重建状态机并同步顶部 `%MonsterName` 标题（`想象之兽 → 星夜之兽 → 拼贴之兽 → 立体之兽 → 水墨之兽 → 千禧之兽（首至/含纯净）→ 极繁之兽 → 字符之兽 → 现实之兽`）：

![想象之兽战斗实时固定面板切换实录](../previews/imagination-beast-intentgraph-switch-20261211.gif)

---

## 二、核心架构设计与规格校准

### 2.1 十形态独立状态机映射与条件路由

| 页码 | 形态阶段（中 / 英） | 战斗标题 | `intentgraph.json` 路由条件 | 核心机制与状态机内容 |
| :---: | --- | --- | --- | --- |
| `[1/10]` | `01 · 开篇粉刷（星夜）` / `Opening (Starry)` | `想象之兽` | `(!inBestiary \|\| m.IgBestiaryFormPage >= 0) && m.IgActiveFormState == 0` | `大笔一挥 → 甩尾`（满染星空、2 张「涂鸦」侵蚀 + 2 张《潦草涂鸦》状态牌、甩尾 18/22 挡） |
| `[2/10]` | `02 · 星夜之兽（重访）` / `Starry Night (Revisit)` | `星夜之兽` | `... && m.IgActiveFormState == 1` | `厚涂 → 星潮`（26/30 挡 + 涂鸦侵蚀与星潮补力） |
| `[3/10]` | `03 · 拼贴之兽` / `Collage` | `拼贴之兽` | `... && m.IgActiveFormState == 2` | `剪开 → 装订`（2/3 张「拼贴」随机碎纸 0–2 费 + 26/30 挡） |
| `[4/10]` | `04 · 立体之兽` / `Cubism` | `立体之兽` | `... && m.IgActiveFormState == 3` | `错位斩 → 折射`（解构 1/2 张手牌为两张 1 费保留残片 + 26/30 挡） |
| `[5/10]` | `05 · 水墨之兽` / `Ink Wash` | `水墨之兽` | `... && m.IgActiveFormState == 4` | `泼墨 → 墨瀑`（2/3 张「留白」仅保留纯伤害或纯格挡且本次不消耗 + 26/30 挡） |
| `[6/10]` | `06 · 千禧之兽（首至）` / `Aero (First Visit)` | `千禧之兽` | `... && m.IgActiveFormState == 5 && !m.IgAeroShowRevisit` | `水波 → 泡泡潮`（首次赐予永久「纯净」：回合末自动减 1 的能力改为减 3 + 28/32 挡） |
| `[7/10]` | `07 · 千禧之兽（含纯净）` / `Aero (+Purity)` | `千禧之兽` | `... && m.IgActiveFormState == 5 && m.IgAeroShowRevisit` | `水波 → 泡泡潮`（已有永久「纯净」时水波改为获得 2/5 活力强化下击 + 28/32 挡） |
| `[8/10]` | `08 · 极繁之兽` / `Maximalism` | `极繁之兽` | `... && m.IgActiveFormState == 6` | `炫宝 → 万花筒`（完整覆盖 **A0 / A8 / A9 / Dread** 覆甲/荆棘/再生/活力/滑溜 + 3 奇珍与离态蒸馏力量） |
| `[9/10]` | `09 · 字符之兽` / `ASCII` | `字符之兽` | `... && m.IgActiveFormState == 7` | `脉冲 → 溢出`（全手牌字符化：最左牌数值与耗能×2（费≤3），其余牌数值÷2 + 26/30 挡） |
| `[10/10]` | `10 · 现实之兽` / `Realism` | `现实之兽` | `... && m.IgActiveFormState == 8` | `寒潮 → 沉没`（≤50% HP 或首轮末触发「祛魅」令 7 项核心能力失效，11/14 挡 → 18/22 挡） |

> 仍保留 6 条默认 `inBestiary` 回退规则（`#0..#5`，9 行总览合图）供未触发翻页钩子或作者总览核对时兜底。

### 2.2 零编译依赖反射兼容桥（`IntentGraph2Compatibility.cs`）

- 新增 [`STS2_Things/Compatibility/Mods/IntentGraph2Compatibility.cs`](../STS2_Things/Compatibility/Mods/IntentGraph2Compatibility.cs)，并在 [`KnownModAdapters.cs`](../STS2_Things/Compatibility/Mods/KnownModAdapters.cs) 同时注册 `intentgraph2core` 与 `intentgraph2core-lt-0.113.0`（隔离 Harmony ID `Adnermo.STS2_Things.Compatibility.IntentGraph2`），未安装 `intentgraph2` 时零开销、零异常。
- **图鉴原生翻页拆分**：Postfix `NIntentGraphBestiary.GenerateGraphs()`，遇到 `ThingsImaginationBeast` / `ThingsImaginationBeastBossEncounter` 时通过 `ConfigureIntentGraphPreviewState(0..9)` 生成 10 张带 `[1/10]`..`[10/10]` 徽标的独立图页，原生复用图鉴 `<` / `>` 翻页箭头、高进阶/恐惧开关与 `%ShowIntentGraph` 勾选状态（`lt-0.113.0` 无 `dread` 字段时自动优雅跳过）。
- **战斗实时自动刷新**：在 [`ThingsImaginationBeast.cs`](../STS2_Things/Monsters/ThingsImaginationBeast.cs) 的开篇粉刷变形、`ResolveNextFormCycleMoveId`、`TransitionToFormCoreAsync` 与玩家回合初统一回调 `IntentGraph2Compatibility.NotifyImaginationBeastFormChanged(this)`；自动刷新 `IntentGraphHost.GeneratedGraphs` 缓存、重建正在打开或固定的 `NIntentGraphPanel` 图体、同步 `%MonsterName` 为当前形态名并调用 `ResetSize()`，同时 Postfix `IntentGraphHost.Create(NCreature)` 确保重新悬停时标题始终一致。

### 2.3 机制时序与全难度数值校准

1. **修复极繁（`Maximalist`）遗漏的 A8（`ToughEnemies`）缩放档**：此前仅写 A0 与 A9，导致 A8 时覆甲/再生显示少 1 层且万花筒格挡偏低；现已在全部 60 条规则中补齐 A8 档（A0 `覆甲3/荆棘2/再生3/活力3/万花筒14挡` → A8 `覆甲4/荆棘2/再生4/活力3/万花筒18挡` → A9 `覆甲4/荆棘3/再生4/活力5/万花筒18挡/+2力`），并经 `v115.0`/`v111.1` 双版本探针验证。
2. **修复 `ExecuteStarTailSlamMoveAsync` 提前翻转 `_phase = FormCycle`**：原实现在甩尾执行完毕、切态之前已将 `_phase` 置为 `FormCycle`，导致 T2 敌方行动刚结束瞬间的状态机过早跳至 `State == 1`；现改在真正切态前保持开篇语义，且未影响任何原战斗回归断言。
3. **稳定化千禧（`Aero`）首至 T1→T2 显示（`IgAeroShowRevisit`）**：新增 `_aeroEnteredWithPurity`（同步纳入 `DeepCloneFields` / `AfterCloned`，并在 [`AeroImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs) 进出态维护），避免首至 T1 施加永久「纯净」后 T2 面板误跳回「含纯净」重访版。
4. **澄清文案与清理残留**：明确区分开篇 `BRUSH_SWEEP_MOVE` 恒定洗入的 2 张《潦草涂鸦》状态牌与随 A9 缩放（`2→3`）的「涂鸦」手牌侵蚀；清除水墨残留标注 `(墨瀑0)`；`STS2_Things/intentgraph.json` 中 `ThingsImaginationBeast` 规则由 `22 → 60` 条，双语 `localization/{zhs,eng}/intentgraph.json` 想象之兽词条由 `22 → 93` 键（全表 `477/477` 对齐，UTF-8 LF 无 BOM，0 孤立键）。
5. **图鉴状态与实战零耦合**：新增 `_igBestiaryFormPage`（跨 `SetUpForCombat()` 保留、仅在 `AfterCloned()` 重置），确保图鉴与网页导出器预览 10 页时绝不污染任何战斗 RNG 或存档状态。

---

## 三、三端联动与衍生工具链升级

1. **游戏内战斗（Live Combat）**：悬停/固定 `NIntentGraphPanel` 自动随变身毫秒级切换对应单形态状态机与标题。
2. **游戏内图鉴（In-Game Bestiary）**：`NIntentGraphBestiary` 顶部 `<` / `>` 按钮顺滑翻阅 `[1/10]`–`[10/10]` 全部 10 页，完全告别 9 行巨图压缩糊字。
3. **作者审核网页工作台（[`docs/intentgraph-web/index.html`](../intentgraph-web/index.html)）**：
   - 更新 [`tools/IntentGraphWebExporter/ExporterNode.cs`](../tools/IntentGraphWebExporter/ExporterNode.cs) 与 [`build_web_data.py`](../tools/IntentGraphWebExporter/build_web_data.py)，通过 `ConfigureIntentGraphPreviewState(0..9)` 导出 10 个带画风主题色（`accent`）的独立形态 + 可选第 11 项 `9 行总览合图（备选）`（`isOverview: true`）；支持一键脚本 [`scripts/export-intentgraph-web.ps1`](../scripts/export-intentgraph-web.ps1) 重导。
   - 左侧列表为 `想象之兽` 新增 `▾ 10形态` 彩色子项树，点选任意形态直达单怪精审；单怪精审顶部新增 `全形态 10 格总览` 快捷按钮（对比网格默认省略总览合图并配 `包含 9 行总览合图` 开关及页脚单行省略排版）；`91 怪全览` 画廊默认勾选「想象之兽拆分为 10 形态」（展示 `100` 张清晰卡片，可一键切回 `91` 张），100% 保持离线 `file://` 直接打开零依赖。

---

## 四、双版本验证与构建产物核验

### 4.1 自动化测试与实机验证矩阵

| 验证项目 | 目标环境 | 结果 | 关键指标 |
| --- | --- | :---: | --- |
| `dotnet build -c Release` | `v115.0` & `v111.1` | **PASS** | 双版均 `0` 警告 / `0` 错误，零 `#if` |
| `HarmonyTargetProbe` | `v115.0` & `v111.1` | **PASS** | `3.2.2.0` 全量目标有效，48 类 `SavedProperty` 与商人砍价契约通过 |
| `verify_project.py --pck` | 共享 `STS2_Things.pck` | **PASS** | 源码、双语 `477/477` 键与 PCK 一致性零异常 |
| `scripts/verify_pck.gd`（隔离目录） | 共享 `STS2_Things.pck` | **PASS** | `STS2_Things PCK runtime asset contract: PASS` |
| `Ig2ImaginationProbe`（自建全链路实机探针） | `v115.0` + `intentgraph2 v1.8.0` | **PASS** | `IG2_COMPAT_INSTALLED=True (intentgraph2core.dll)`，**235 断言**、`0` 警告、`0` 错误；图鉴 10 页×双语×A0/A9/恐惧 + 极繁 A0/A8/A9 + 10 次固定面板自动切换（`0–4 ms`）与 10 张实时渲染全部通过 |
| `Ig2ImaginationProbe`（双版本对等实机探针） | `v111.1` + `intentgraph2 v1.8.0` | **PASS** | `IG2_COMPAT_INSTALLED=True (intentgraph2core-lt-0.113.0.dll)`，**171 断言**、`0` 警告、`0` 错误；全 10 页图鉴与 10 次固定面板切换（`0–3 ms`）全部通过 |
| `CaveGodProbe --imagination-beast-actions` | `v111.1`（`ThingsImaginationBeast` 双版零 `#if` 同源） | **PASS** | `ThingsImaginationBeast action regression: PASS`（全 9 序列 18 招 / 1P & 4P / A0·A7·A9·恐惧 / 死亡闪回 / 双语本地化零回归；注：`v0.115.0` 原版 `SlayTheSpire2.pck` 移除 `.cs` 占位 stub 导致编辑器态 `creature.tscn` 不可直载，已由 `v111.1` 完整执行闭环） |
| `IntentGraphWebExporter` + `build_web_data.py` | `v115.0` + `intentgraph2 v1.8.0` | **PASS** | `91 怪 / 853 独立图 / 88 图标 (0 失败)`；`ThingsImaginationBeast` 11 变体 **`0` 错误 / `0` 告警** |
| 浏览器实机验收（`docs/intentgraph-web/`） | 1440×900 桌面端（中/英、A0/A8/A9、对比、画廊） | **PASS** | `0` JS 报错、`0` 破图；确认 10 形态树、极繁 A0/A8/A9 精准跳变、`全形态 10 格总览`、画廊 `100↔91` 开关与英文模式零原始键 |
| 交付媒体逐帧视觉自检 | 静态 PNG + 解码 GIF 帧 | **PASS** | 10 张 1:1 实机图 + 40 帧循环 GIF 逐帧检查零裁切、零重叠、零色带失真 |

### 4.2 双版本构建产物清单（SHA-256）

| 版本目录 | 文件 | 字节数 | SHA-256 |
| --- | --- | ---: | --- |
| `build/v115.0/` | `STS2_Things.dll` | `7,856,640` | `48992259EDCCABB711753EC835234F2E2F314410B5FBA41775B2D5F23CF98D2A` |
| `build/v115.0/` | `STS2_Things.json` | `285` | `96CCB2BDE7B82F91DEC1AC94B88B81870BE352576EF829E98997E11D09D35952` |
| `build/v115.0/` | `STS2_Things.pck` | `691,673,072` | `F188DEE41FA132B20B492D4AF4856433BB070E2CD8E9318A574B5B7C6B77FF3C` |
| `build/v111.1/` | `STS2_Things.dll` | `7,808,000` | `FC64106F503C4023CB7ACE5203BB92A54952A3FCCD930ED7AE7BBECC70B569B0` |
| `build/v111.1/` | `STS2_Things.json` | `297` | `128443284F9E0586DBF1BAC1E61B4F0C980F75BDEC1580BE8A8DD817B3C0C1C9` |
| `build/v111.1/` | `STS2_Things.pck` | `691,673,072` | `F188DEE41FA132B20B492D4AF4856433BB070E2CD8E9318A574B5B7C6B77FF3C` |
