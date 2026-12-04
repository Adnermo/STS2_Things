# 非模板四大创意事件交付：《潮汐走私暗道》《三只说谎的乌鸦》《沉默分饼桌》《鹬蚌相争》

本交付归档彻底跳脱「付钱 / 强化 / 附魔」传统模板、优先填补 **蔓生林（`Overgrowth`）、暗港（`Underdocks`）、虫巢（`Hive`）与全幕通用池** 的 **4 项高辨识度机制事件**，覆盖地图连线拓扑改写、程序化唯一解逻辑推理、联机秘密同时盲选囚徒困境与残血/增益异色战斗，完成 `v114.0`/`v111.1` 双版本零警告构建、Godot 4.5.1 PCK 导出、**3,953** 项行为探针与 **7 张实机 1080p 渲染验收**。

> [!WARNING]
> **插画待补项说明（1 / 4）**：《潮汐走私暗道》《三只说谎的乌鸦》《沉默分饼桌》三幅均已使用内置 `image-generator` 完成专属原版无黑线水粉成品（UI 区渗入全员 `0.0%`）；第 4 幅《鹬蚌相争》（`images/events/things_bitter_quarrel.png`）在生图时触发了内置模型 `HTTP 429 RESOURCE_EXHAUSTED` 配额上限（冷却约 `2h`），**当前暂以 `dense_vegetation_vp16x9.png` 打包的临时占位图防止缺图报错**（已在 `manifest.json` 标记 `TEMP_PLACEHOLDER_PENDING_IMAGE_GEN_429`）。配额恢复后补生 1 张 `things_bitter_quarrel_v1*.jpg` 并执行 `python source_assets/events_non_template_batch_20261204/pack_assets.py` 即可无缝替换。

---

## 一、总览矩阵

| 编号 / 类名 / 中文名 | 英文名 | 投放池 | 联机模式 | 打破的底层维度与核心玩法 |
| --- | --- | --- | --- | --- |
| **#7** `ThingsTidalSmugglerTunnel`<br>**《潮汐走私暗道》** | The Tidal Smuggler's Tunnel | 第一幕 `Underdocks` 专属 | `IsShared => true` | **地图连线拓扑自由度博弈**（原生 `MapPoint.Children` 持久化 + `NMapScreen.SetMap` 实时重绘连线）：① `撬开全轨暗门` 将地图上下一层**全部节点**与当前节点联通（+`25g`）；② `炸塌岔口抢暗货` 仅保留 1 条预滚预览路径（优先保护任务节点）换 `1` 件随机普通遗物；③ `沿旧道顺走零钱` 不改航道得 `40g` |
| **#9** `ThingsThreeLyingCrows`<br>**《三只说谎的乌鸦》** | Three Lying Crows | 第一幕 `Overgrowth` 专属 | `IsShared => true` | **程序化唯一解逻辑推理谜题**（18 条全排列穷举认证模板 × 6 碗置换 × 6 发言人置换 = **648 题零背板**）：金/银/铜三碗藏 **稀有遗物 / `110g` 金币 / 伏击战（`NibbitsNormal`）**，规则「仅有一只乌鸦说真话」；全队共用同一房间确定性种子并投票掀碗，另提供 `掀桌赶鸟`（`+30g` 安全退路） |
| **#10** `ThingsSilentBanquet`<br>**《沉默分饼桌》** | The Silent Banquet | 全幕通用共享池（**仅联机 `Players.Count > 1` 且 ≥2 存活**） | `IsShared => false`（秘密盲选 + 原生同步栅栏） | **真人秘密囚徒困境**（零投票图标泄露）：先选者停留在含 1 枚锁定占位钮的 `等待揭盖` 悬念页（保持 `IsFinished == false`），全员落定后借原生 `OptionIndexChosenMessage` 同步结算并揭晓完整 `{Ledger}` 账本——① 全员共享：每人 **罕见遗物 + `60g`**；② 仅 1 人独吞：叛徒独享 **稀有遗物 + `150g`**，老实人 `15g`；③ `≥2` 人独吞：掀桌！叛徒空手吃原版 **`羞耻（Shame）`**，老实人稳拿 **`90g`** |
| **#11** `ThingsBitterQuarrel`<br>**《鹬蚌相争》** | The Bitter Quarrel | 第一幕 `Overgrowth` + 第二幕 `Hive` 双池（`TotalFloor >= 4`） | `IsShared => true` | **多模式残局异色战斗**（`CombatSetUp` 预置残血 + `CombatBegan` 施加力量/易伤，随章节自适应缩放）：① `坐山观虎斗` 迎战 `60%` 生命且 `+2/+3` 力量的独活胜者（`MawlerNormal`/`SpinyToadNormal`），额外得 **罕见遗物 + `60/80g`**；② `趁伤拉偏架` 迎战两怪（前排 `50%` 生命 + `3` 易伤，后排 `65%`；`NibbitsNormal`/`ChompersNormal`），额外得 **药水 + `35/50g`**；③ `趁乱摸尸溜走` 先拿 `55/75g`，**30%** 房间确定性共享概率踩断枯枝触发 `70%` 生命两怪伏击 |

---

## 二、实机 `NEventLayout` 全界面展示（Godot 4.5.1 · 1920×1080）

### 2.1 #7《潮汐走私暗道》与 #9《三只说谎的乌鸦》（单人 & 双人合作投票）

````carousel
![潮汐走私暗道 · 初始页（动态预览下一层节点数与封口留存节点类型）](../previews/events_non_template_batch_20261204/tidal-smuggler-tunnel-initial-zhs.png)
<!-- slide -->
![三只说谎的乌鸦 · 单人初始页（动态 1 真 2 假三碗推理题）](../previews/events_non_template_batch_20261204/three-lying-crows-initial-zhs.png)
<!-- slide -->
![三只说谎的乌鸦 · 双人联机共享投票页（原生合作横幅 + 176px 紧凑描述区，四按钮完整居中）](../previews/events_non_template_batch_20261204/three-lying-crows-coop-zhs.png)
````

### 2.2 #10《沉默分饼桌》三态流转（初始盲选 → 等待揭盖 → 3 人揭晓账本）

````carousel
![沉默分饼桌 · 初始秘密盲选页（无联机投票图标泄露）](../previews/events_non_template_batch_20261204/silent-banquet-initial-zhs.png)
<!-- slide -->
![沉默分饼桌 · 等待队友揭盖页（1 枚锁定占位钮保持 IsFinished=false）](../previews/events_non_template_batch_20261204/silent-banquet-waiting-zhs.png)
<!-- slide -->
![沉默分饼桌 · 3 人同步揭晓页（铁甲战士独吞 vs 静默猎手/故障机器人共享）](../previews/events_non_template_batch_20261204/silent-banquet-reveal-zhs.png)
````

### 2.3 #11《鹬蚌相争》（⚠️ 当前使用临时占位图，待 `image-generator` 429 冷却后补绘）

![鹬蚌相争 · 初始页（文案与三选项排版已验收，左侧插画暂为临时占位图）](../previews/events_non_template_batch_20261204/bitter-quarrel-initial-zhs.png)

---

## 三、插画资产与 UI 安全区质检表（`3440×1616` RGBA）

![四项新事件插画安全区审计总览（contact_zones_4pack）](../previews/events_non_template_batch_20261204/contact_zones_4pack.jpg)

| 资产文件 (`images/events/`) | 状态 | 主体重心 `cx` | 主体右缘 `x_right` | `FullSol` | `16:9Act` | UI 区渗入 `ui_leak` |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `things_tidal_smuggler_tunnel.png` | **正式专属成品** | `30.81%` | `46.42%` | `89.19%` | `17.32%` | **`0.0%`** |
| `things_three_lying_crows.png` | **正式专属成品** | `29.23%` | `46.93%` | `86.10%` | `22.27%` | **`0.0%`** |
| `things_silent_banquet.png` | **正式专属成品** | `30.81%` | `46.66%` | `87.27%` | `20.40%` | **`0.0%`** |
| `things_bitter_quarrel.png` | **⚠️ 临时占位（429 待补绘）** | `23.98%` | `46.86%` | `92.85%` | `9.88%` | **`0.0%`** |

---

## 四、关键实现文件与验证矩阵

- **新增 C# 源码（零 `#if` 条件编译，零新增 Harmony 补丁，原生跨 `v111.1` & `v114.0`）**：
  - `STS2_Things/Events/ThingsTidalSmugglerTunnel.cs`
  - `STS2_Things/Events/ThingsThreeLyingCrows.cs`
  - `STS2_Things/Events/ThingsSilentBanquet.cs`
  - `STS2_Things/Events/ThingsBitterQuarrel.cs`
- **接入、配置、本地化与源资产脚本**：
  - `STS2_Things/Hooks/ActEventCatalogPatches.cs`、`Hooks/EventSelectionPolicy.cs`、`Config/ThingsModConfig.cs`（+8 键）、`Config/ThingsSettingsCatalog.cs`（`silent_banquet` 标 `IsCoopOnly: true`）
  - `STS2_Things/localization/zhs/events.json` & `STS2_Things/localization/eng/events.json`
  - `source_assets/events_non_template_batch_20261204/pack_assets.py` & `manifest.json`
  - `tools/JourneyEventsProbe/DepthsProbeNode.cs` & `scripts/test-journey-events.ps1`（新增 `-RenderNonTemplateBatch`）

| 验证项 | 覆盖范围 / 命令 | 结果 |
| --- | --- | --- |
| **`v114.0` Release 编译与 PCK 导出** | `scripts/build.ps1 -TargetVersion v114.0` + Godot 4.5.1 `--export-pack` | **0 警告 / 0 错误，`[ DONE ] savepack`** |
| **`v111.1` Release 编译** | `scripts/build.ps1 -TargetVersion v111.1 -SkipPck`（同步复制 PCK） | **0 警告 / 0 错误** |
| **源码 / FMOD / Harmony / SavedProperty 审计** | `verify_project.py` + `verify_fmod.py` + `verify-harmony-targets.ps1` | **全部 `PASS`（47 SavedProperty 类型）** |
| **原生全事件行为回归探针** | `scripts/test-journey-events.ps1 -TargetVersion v114.0`（含 200 种子乌鸦唯一解穷举、2P 地图全联通/封口、2P/3P 秘密分饼三结局、双幕《鹬蚌相争》`CombatState` 残血/力量/易伤） | **PASS（3,953 项断言全绿）** |
| **Godot 4.5.1 实机 1080p 渲染验收** | `scripts/test-journey-events.ps1 -TargetVersion v114.0 -RenderNonTemplateBatch` | **PASS（29 项断言，7 张 1080p 实机截图全量像素复核，全部 `bottomY <= 1048px`）** |
