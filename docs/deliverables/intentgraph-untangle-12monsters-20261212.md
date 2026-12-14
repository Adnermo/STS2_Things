# 本模组 12 只怪物意图状态机解缠、零告警清零与不可逆阶段实时精简交付

- **交付日期**：2026-12-12
- **适用模组版本**：`STS2_Things v3.2.2`（保持 `3.2.2` 不变，零 C# 模组代码改动、零 `#if` 编译符号、零 `intentgraph2` 编译期依赖）
- **适配目标**：`STS2 v0.115.0` + `v0.111.1` 双版本 × Steam 创意工坊 `intentgraph2 v1.8.0`（同时实机验证 `intentgraph2core.dll` 与 `intentgraph2core-lt-0.113.0.dll`）
- **范围约束确认**：仅更新 `STS2_Things/intentgraph.json`、`STS2_Things/localization/{zhs,eng}/intentgraph.json`、`tools/IntentGraphWebExporter/ExporterNode.cs`、`docs/intentgraph-web/`、本地 `build/v115.0/` & `build/v111.1/` 共享 `.pck` 及交付归档；**未安装至 Steam `mods/`、未改动 `build/unified/` 或外部发布渠道**。

---

## 一、成品展示与实机效果

### 1.1 12 只精修怪物 1:1 实机总览（Godot 4.5.1 + `intentgraph2 v1.8.0`）

全模组 **91 怪 / 893 图** 一次性达成 **`0` 箭头交叉、`0` 异常共线重叠、`0` 自动审计报错、`0` 告警**：

![12 只精修怪物 IntentGraph2 1:1 实机总览](../previews/intentgraph-untangle-12monsters-20261212.png)

### 1.2 核心解缠成果与不可逆切阶段实时精简演示（循环 GIF）

涵盖 7 只重灾区双轨解缠实机面板，以及越框肖像画（陪框已毁）、乐加维林幼体（已苏醒）、晶壳蜗牛（已破壳）在战斗中的自动单轨精简视图：

![12 只怪物解缠与战斗切阶段精简循环演示](../previews/intentgraph-untangle-showcase-20261212.gif)

---

## 二、全量审计与 12 只怪物逐项解缠明细

通过对 `docs/intentgraph-web/data.js` 全部 91 怪展开正交线段求交、共线重叠及几何碰撞自动扫描，锁定并清零全部 **12 只问题怪**（42 处交叉、21 处共线重叠、12 处错误与 48 处告警全部归零）：

### 2.1 第一批 · 7 只连线缠绕 / 报错重灾区

| # | 怪物（类名） | 改造前指标 | 改造后结构与指标 | 战斗不可逆切阶段精简 |
| :---: | --- | --- | --- | --- |
| 01 | **吸血血蛭**（`ThingsSanguineLeech`） | `12.3×9.1`，15 招 / 15 箭，**16 交叉 / 10 重叠**（`再寄生` 被自动复制 5 份） | `5.8×3.5`，5 招 / 4 箭，**0 交叉 / 0 重叠**（顶轨 4 招循环 + 底轨独立 `再寄生` 行） | —（可反复触发） |
| 02 | **燃煤胃炉**（`ThingsCoalbellyFurnace`） | 图鉴 `7.6×6.4`，**6 交叉 / 2 重叠 + 8 次 `10x2+` 挤字告警** | 图鉴 `7.6×3.5`，4 招 / 3 箭，**0 交叉 / 0 重叠 / 0 告警**（常规 3 招循环 + 独立 `泄压` 行；移除 `CINDER_RAKE[0]` 多余 `2+`） | 保留既有爆门 3 续接线性轨；顺手修复 `ExporterNode.cs` 招式 ID 错写 |
| 03 | **越框肖像画**（`ThingsUnframedPortrait`） | `9.1×5.2`，**5 交叉 / 4 重叠**（嵌套分支复制节点且底轨互压） | `7.9×3.8`，**0 交叉 / 0 重叠**（上轨陪框存活 4 招 + 下轨陪框已毁 3 招，双轨配 `currentMoveCondition` 精准高亮） | 陪框已毁（`powerAmount_THINGS_CANVAS_RETREAT_POWER == 0 && !m.IsInsideFrame`）自动仅示 3 招独战轨 |
| 04 | **司闸鬼**（`ThingsBrakeFiend`） | `11.7×5.2`，8 招 / 8 箭，**6 交叉 / 1 重叠**（`急刹` 被复制 4 份） | `9.4×3.3`，5 招 / 4 箭，**0 交叉 / 0 重叠**（上轨 `提速 → 甩链 ↔ 高压撞击` + 下轨 `急刹 → 增压`） | —（档位可回落重来） |
| 05 | **菌根幼弟**（`ThingsMycorrhizalBulwark`） | `14.3×4.1`，9 招 / 9 箭，**4 交叉 / 2 重叠**（3 分支重复拉出狂暴入口） | `6.9×3.5`，5 招 / 5 箭，**0 交叉 / 0 重叠**（上轨双生 3 招 + 下轨狂暴双招） | 同伴阵亡（`m.IsFurious`）自动仅示 `重撞 ↔ 固守` 狂暴双招 |
| 06 | **菌根长兄**（`ThingsMycorrhizalVanguard`） | `11.8×4.1`，9 招 / 9 箭，**4 交叉 / 2 重叠** | `5.6×3.5`，5 招 / 5 箭，**0 交叉 / 0 重叠**（上轨双生 3 招 + 下轨狂暴双招） | 同伴阵亡（`m.IsFurious`）自动仅示 `狂鞭 ↔ 狂怒孢子` 狂暴双招 |
| 07 | **乐加维林幼体**（`ThingsLagavulinHatchling`） | `12.3×3.4`，**12 报错（`条件?` / `Unknown conditions`）+ 1 交叉 / 1 重叠** | `7.1×3.6`，5 招 / 5 箭，**0 报错 / 0 交叉 / 0 重叠**（上轨 `沉睡` 自循环 + 下轨苏醒 4 招循环；`多层护甲` 统一为 `覆甲`） | 已苏醒（`m.IsAwake`）自动隐藏沉睡行，仅示 4 招循环 |

### 2.2 第二批 · 5 只剩余告警与共线重叠清零

| # | 怪物（类名） | 改造前问题 | 精准修复与结果 |
| :---: | --- | --- | --- |
| 08 | **信号灯守**（`ThingsFoghornSignalman`） | 16 次 `LABEL_HIT_MOVE` + `LABEL_HIT_ARROW`（底注锚点压住 `鸣哨` 与箭头） | 改锚 `relativeTo: "/CLEAR_WHISTLE_MOVE", (0.0, 1.38)` → **0 告警** |
| 09 | **血蛭之母**（`ThingsLeechMother`） | 8 次 `LABEL_HIT_ARROW`（沉眠注 `x=1.3` 擦碰自循环右缘） | 右移至 `x=1.48` → **0 告警** |
| 10 | **错印活字偶**（`ThingsMisprintTypeImp`） | 16 次 `LABEL_HIT_ARROW`（底注 `y=1.45` 擦碰底轨回返线） | 4 条规则统一下移至 `y=1.62` → **0 告警** |
| 11 | **晶壳蜗牛**（`ThingsCrystalSnail`） | 重复节点与 1 处共线重叠 | 拆为「带壳 `撞击 ↔ 缩壳` + 破壳 `撞击 ↺`」双轨，并增配破壳后单招战斗精简视图 → **0 重叠** |
| 12 | **爬岩蜗牛**（`ThingsRockSnail`） | 全 4 档 `RECOIL_MOVE` 回返线共线重叠，且 A9 档箭穿 `缩回` 节点 | 独立 `缩回` 击晕行并重排 A9 3 行结构 → **全 4 档 0 重叠 / 0 穿节点** |

> 同步清理上述怪物转为显式 `stateMachine` 后失效的 **41 个** `branch.*` 孤立本地化键，并补齐中英轨道标签与实时精简说明（全表 `452/452` 对齐，UTF-8 LF 无 BOM，`verify_project.py` 零孤立键）。

---

## 三、衍生工具链与网页工作台联动

- 修复 [`tools/IntentGraphWebExporter/ExporterNode.cs`](../tools/IntentGraphWebExporter/ExporterNode.cs) 中燃煤胃炉 `blown_0/1/2` 招式名错写（`STOKER_SHOVEL` / `CINDER_RAKE` / `WHISTLE_CANNON`），并新增越框肖像画（`live_solo`）、菌根双子（`live_fury`）、乐加维林幼体（`live_awake`）、晶壳蜗牛（`live_bare`）实时变体导出。
- 重建离线审核网页 [`docs/intentgraph-web/data.js`](../intentgraph-web/data.js)（`91 怪 / 893 图 / 88 图标`，**`errors=0, warns=0`**），同步打磨对比卡片页脚 `.diff-card-foot` 单行省略排版。

---

## 四、双版本验证与构建产物核验

### 4.1 自动化测试与实机验证矩阵

| 验证项目 | 目标环境 | 结果 | 关键指标 |
| --- | --- | :---: | --- |
| `verify_project.py --pck` | 源码 + 共享 `STS2_Things.pck` | **PASS** | 91 怪全覆盖、白名单字段、`452/452` 双语零孤立、PCK 校验通过 |
| `scripts/verify_pck.gd`（隔离工程） | 共享 `STS2_Things.pck` | **PASS** | `STS2_Things PCK runtime asset contract: PASS` |
| `Ig2UntangleProbe`（`v115.0` 实机） | `build/v115.0` + `intentgraph2core.dll` | **PASS** | **225 断言、`0` 警告、`0` 错误**；12 怪×中英×A0/A8/A9 + 4 组实时切阶段全通 |
| `Ig2UntangleProbe`（`v111.1` 实机） | `build/v111.1` + `intentgraph2core-lt-0.113.0.dll` | **PASS** | **225 断言、`0` 警告、`0` 错误**；双版本 100% 对等 |
| `IntentGraphWebExporter` + `build_web_data.py` | `v115.0` + `intentgraph2 v1.8.0` | **PASS** | `91 怪 / 893 图 / 88 图标`，**`errors=0, warns=0`** |
| 全模组 91 怪几何交叉脚本审计 | 893 张导出矢量图 | **PASS** | `0` 交叉、`0` 异常共线重叠、`0` 告警 |
| 浏览器实机验收（`docs/intentgraph-web/`） | 1440×900 桌面端 | **PASS** | `0` JS 报错、`0` 破图；全局 `0 错误 / 0 警告`；4 只旗舰怪与燃煤胃炉 5 变体单行页脚全通过 |
| 交付媒体逐帧视觉自检 | 静态总览 PNG + 解码 GIF 帧 | **PASS** | 12 张 1:1 渲染图 + 30 帧循环 GIF 逐帧核验零重叠、零裁切、零色带 |

### 4.2 双版本构建产物清单（SHA-256）

| 版本目录 | 文件 | 字节数 | SHA-256 |
| --- | --- | ---: | --- |
| `build/v115.0/` | `STS2_Things.dll` | `7,856,640` | `48992259EDCCABB711753EC835234F2E2F314410B5FBA41775B2D5F23CF98D2A` |
| `build/v115.0/` | `STS2_Things.json` | `285` | `96CCB2BDE7B82F91DEC1AC94B88B81870BE352576EF829E98997E11D09D35952` |
| `build/v115.0/` | `STS2_Things.pck` | `691,711,392` | `85EC6D593C9ED93D4ADEA3A847DD5A8ABB4E0444496FFB1512A38B7EF3A7A51F` |
| `build/v111.1/` | `STS2_Things.dll` | `7,808,000` | `FC64106F503C4023CB7ACE5203BB92A54952A3FCCD930ED7AE7BBECC70B569B0` |
| `build/v111.1/` | `STS2_Things.json` | `297` | `128443284F9E0586DBF1BAC1E61B4F0C980F75BDEC1580BE8A8DD817B3C0C1C9` |
| `build/v111.1/` | `STS2_Things.pck` | `691,711,392` | `85EC6D593C9ED93D4ADEA3A847DD5A8ABB4E0444496FFB1512A38B7EF3A7A51F` |
