# 杀戮尖塔 2（`v0.114.0`）数值平衡深度分析与人面塔（The Visage Tower）数值调优及回归交付

- **日期**：2026-12-03
- **目标版本**：`v0.114.0`（主线最新）与 `v0.111.1`（双版本同步验证）
- **交付范围**：原版 `v0.114.0` 全局数值基线分析、人面塔四面血量／伤害／格挡／力量曲线精调、5 项高危机制与联机／跨职业 Bug 修复、中英本地化同步与 267 项双版本原生探针回归（未改动版本号，未安装至玩家 Steam 目录，未推送工坊／GitHub／R2）。

---

## 一、成品（Finished Artifacts）

### 1.1 数值调优前后可视化总览

![STS2 v0.114.0 二幕 Boss 与人面塔平衡调优对照](../previews/human-face-tower-balance-20261203.png)

### 1.2 核心源码、文案与构建产物清单

| 类别 | 文件路径 | 修改摘要 |
| --- | --- | --- |
| **Boss 控制器** | [`HumanFaceTowerController.cs`](../../STS2_Things/Monsters/HumanFaceTowerController.cs) | 破面增力 `2/3 → 1/2`；取消转向连击每 2 回合全员加力（`ComboStrength = 0`）；保留残局 `+2/+3`；新增连击被动加力延后作用域（`BeginComboMoveScope` / `ApplyPassiveStrengthToAllLivingFacesAsync` / `EndComboMoveScopeAndFlushDeferredStrengthAsync`）；离场轮转强制重置状态机至隐藏态 |
| **石面基类** | [`ThingsHumanFaceTowerFace.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerFace.cs) | `ClimaxDamage` `16/18 → 15/17`；`COMBO_ROTATE_MOVE` 移除多余 `BuffIntent`；所有出伤/执行入口补齐 `!IsActiveFace` 守卫；新增 `ResetStateMachineToHiddenAfterRotation()` |
| **嗔怒面** | [`ThingsHumanFaceTowerWrath.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerWrath.cs) | 血量 `99/108 (+13D) → 94/101 (+11D)`；连击起手 `10/12 → 9/11`、追击 `11/13 → 10/12` |
| **悲叹面** | [`ThingsHumanFaceTowerLament.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerLament.cs) | 血量 `104/113 (+14D) → 98/106 (+12D)`；手牌直塞哀泪 `2 → 1`（保留 2 张抽牌堆，共 3 张）；连击起手 `9/11 → 8/10`、追击 `10/12 → 9/11`；补齐 `!IsActiveFace` 守卫 |
| **缄默面** | [`ThingsHumanFaceTowerBastion.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerBastion.cs) | 血量 `112/121 (+14D) → 106/114 (+12D)`；入场盾 `14/18 (+4D) → 12/15 (+3D)`；镇岳盾 `8/10 → 8/9`；合缝重击 `21/24 → 19/22`、破栓 `12/14 → 11/13`；连击起手 `13/15 (破栓 9/10) → 12/14 (破栓 8/9)`、追击 `11/13 → 10/12`；**移除连击追击阶段重复叠镇岳盾** |
| **诡笑面** | [`ThingsHumanFaceTowerMockery.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerMockery.cs) | 血量 `99/108 (+13D) → 94/101 (+11D)`；连击起手 `10/12 → 9/10`；补齐 `!IsActiveFace` 守卫 |
| **专属能力** | [`ThingsWrathGlarePower.cs`](../../STS2_Things/Powers/ThingsWrathGlarePower.cs)、[`ThingsBastionSealPower.cs`](../../STS2_Things/Powers/ThingsBastionSealPower.cs)、[`ThingsMockeryEchoPower.cs`](../../STS2_Things/Powers/ThingsMockeryEchoPower.cs)、[`ThingsTowerPivotPower.cs`](../../STS2_Things/Powers/ThingsTowerPivotPower.cs) | 怒目威压 `+2 → +1` 且仅判定真实玩家（`hit.Receiver.IsPlayer`，屏蔽 Osty 误触发）并走连击延后作用域；石栓合缝默认 `EntryBlock` `14 → 12`；戏谑反讽新增 1P–4P 每回合全员加力上限 `2`（5P+ 仍维持 `4`）及 `{MaxStrengthPerRound}` 动态变量；塔枢轮转移除已取消的 `ComboStrength` 变量 |
| **诈降兼容修复** | [`ThingsSurrender.cs`](../../STS2_Things/Cards/ThingsSurrender.cs) | `ResolveOriginalStateId` 对 `ThingsHumanFaceTowerFace` 优先回落 `MOVE_ROUTER`，从源头配合控制器根治 F2 报告（`27953c5f`）隐身幽灵攻击秒杀 Bug |
| **中英本地化** | [`localization/zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json)、[`localization/eng/powers.json`](../../STS2_Things/localization/eng/powers.json) | 同步 `THINGS_TOWER_PIVOT_POWER`、`THINGS_WRATH_GLARE_POWER`、`THINGS_BASTION_SEAL_POWER`、`THINGS_MOCKERY_ECHO_POWER` 中英静态与动态描述（371 条键/占位符零异常） |
| **回归探针** | [`DepthsHumanFaceTowerRules.cs`](../../tools/DepthsProbe/DepthsHumanFaceTowerRules.cs) | 更新 `392/422` 血量与 `136/155` 八回合预算契约，并新增 4 组专项回归用例（诈降隐身防攻击、4P 诡笑 `+2`/回合上限、Osty 承伤不触发怒目威压、嗔怒连击意图精确一致与缄默单次入场盾） |
| **隔离构建产物** | `build/v114.0/`、`build/v111.1/` | `v114.0` Release DLL (`SHA256 C9FB7B34...`)、`v111.1` Release DLL (`SHA256 E039BA36...`)、重打包 `STS2_Things.pck` (`SHA256 03D5B05C...`) |

---

## 二、设计（Design & Specs）

### 2.1 原版 `v0.114.0` 数值平衡核心规律

1. **版本稳定性**：原版 `v0.111.1 → v0.113.1 → v0.114.0` 对标准 A0–A10 所有 1–3 幕 Boss、二幕精英与多人缩放系数均无数值改动，仅在 `v0.113.1` 增补了恐惧模式（Dread）专属加强并重做 `InfestedPrism`。
2. **玩家端「3 费底线」**：STS2 以「先古（Ancient）」替代 1 代 Boss 遗物，能量遗物不再稳定获取；第二幕 Boss 前典型 3 费卡组可持续单体输出 `32–52 DPR`、可持续格挡 `18–30/回合`、最大生命 `66–85`（六职业：铁甲 80 / 愚者 77 / 故障 75 / 储君 75 / 静默 70 / 亡灵 66）。A7 `Scarcity` 将稀有牌率与二幕升级率（`25% → 12.5%`）腰斩，因此 A8 `ToughEnemies` 原版仅温和上调二幕 Boss 血量 `+4.9%–+6.2%`。
3. **原版第二幕 Boss 数值锚点（1P，A0 / A8–A9）**：
   - **饥兽 (`TheInsatiable`)**：`321 / 341 HP`，T1–T6 均伤 `14.0 / 16.2`，峰值 `28 / 31`（T7 `30/34`），每 4T `+2/+3` 力量（`0.50/0.75`/T），含 3 个 0 伤喘息回合。
   - **知识恶魔 (`KnowledgeDemon`)**：`379 / 399 HP`（8T 含回血等效 `439 / 459`），攻击均伤 `11.8 / 13.2`（选解体则 `17–25`），攻击峰值 `30 / 36`，每 4T `+2/+3` 力量，含 0 伤诅咒回合。
   - **帝王蟹 (`KaiserCrab`)**：双臂 `209+199 = 408 / 428 HP`（等效 `525–563`，但 **2× AoE 收益**），最优朝向 T1–T6 均伤 `20.0 / 23.7`，峰值 `33 / 38`（脆弱下），每 5T `+2/+3` 力量 + 断臂一次性 `+6` 力量（同时永久砍半敌方行动数）。
4. **多人缩放规则（第二幕 `M = 1.2`）**：血量 `1× / 2.4× / 3.6× / 4.8×`；`ValueProp.Move` 格挡 `1× / 2.0× / 3.6× / 4.8×`；`ValueProp.Unpowered` 格挡不缩放；攻击固定全体命中。因此任何按人数线性叠加或 `.Any()` 触发的全体加力在 2P–4P 都会产生乘法灾难。

### 2.2 人面塔改造动机与精确数值口径

经项目文档对齐与用户确认，本次采用 **「保留偏高耐打定位（-5% 血量微调）+ 彻底消除早杀力量滚雪球 + 全量修复 5 项高危机制与联机 Bug」** 方案：

| 指标 | 改造前 (A0 / A8–A9 / Dread) | **改造后 (A0 / A8–A9 / Dread)** | 变化与校准落点 |
| --- | --- | --- | --- |
| **四面总血量 (1P)** | `414 / 450 / 504` (`99/104/112/99`) | **`392 / 422 / 468`** (`94/98/106/94`) | 回调 ~5–6%，精准落在知识恶魔 (`379/399`) 与帝王蟹 (`408/428`) 之间（4P A8 `2,023` vs 帝王蟹 `2,054`） |
| **破面增力 (`ShatterStrength`)** | `+2 / +3` | **`+1 / +2`** | 3 次破面总计 `+3 / +6` 力量，不再未进残局先背 `+9` |
| **转向连击增力 (`ComboStrength`)** | `+1 / +2` 每 2T | **`0`（已移除）** | 消除早杀 1 面令力量增速暴涨 `2.67×` 的逆向惩罚与「修血连碎」畸形最优解 |
| **残局增力 (`FinalStandStrength`)** | `+2 / +3` 每 2T | **`+2 / +3` 每 2T（保留）** | 维持最后 1 面明确斩杀倒计时 |
| **嗔怒面·怒目威压** | 破防全员 `+2` 力量（含 Osty） | **破防全员 `+1` 力量（仅真实玩家）** | T1–T2 漏伤不再瞬间叠出 `+4` 力量；修复 Osty 挡刀误触发；连击先手触发延后至追击结束，保证伤害 100% 匹配预览意图 |
| **悲叹面·哀泪投放** | `2 抽牌 + 2 手牌`（共 4 张） | **`2 抽牌 + 1 手牌`（共 3 张）** | 3 费卡组 T4 花 1 费清手牌哀泪后仍余 2 费防血雨/连击；保留跨面「悲叹」 |
| **缄默面·格挡与重击** | 入场 `14/18 (+4D)`、镇岳 `8/10`；合缝 `21/24`、破栓 `12/14`；连击入场**双倍叠盾** (`28` / 4P `134`) | 入场 **`12/15 (+3D)`**、镇岳 **`8/9`**；合缝 **`19/22`**、破栓 **`11/13`**；连击追击**仅保留入场盾** (`15` / 4P `72`) | 3 费卡组可稳定触发破栓机制；4P 连击入场盾削减 `-46%` |
| **诡笑面·戏谑反讽** | 1P–4P 无上限，5P+ 限 4 次 | **1P–4P 每回合最多 `+2` 力量**（5P+ 仍限 `4` 次） | 4P 局杜绝单回合 `+4～+8` 力量炸服；`TauntBlock` 仍按人数封顶提供反馈 |
| **满周期高潮 / 连击基础伤** | 高潮 `16/18`；起手 `10–13 / 11–15`、追击 `10–11 / 12–13`（诡笑 `5×2/6×2`） | 高潮 **`15/17`**；起手 **`8–12 / 9–14`**、追击 **`9–10 / 11–12`**（诡笑 `5×2/6×2`） | 8T 无防预算 `161/180 → 136/155`；常规早杀 T8 易伤连击峰值 `48/62 → 36/43` |
| **F2 隐身幽灵攻击修复** | `ThingsSurrender` 覆盖后隐藏面越过 `MOVE_ROUTER` 下回合隐身满额攻击 | `ThingsSurrender` 回落 `MOVE_ROUTER` + `RotateToFaceAsync` 强制重置至隐藏态 + 全出招 `!IsActiveFace` 守卫 | 三层防线根治 `27953c5f` 报告中的不可见秒杀 Bug |

---

## 三、衍生物（Derivatives & Intermediate Assets）

- **平衡对照可视化图表**：[`docs/previews/human-face-tower-balance-20261203.png`](../previews/human-face-tower-balance-20261203.png)（四象限图：1P A8 等效耐久对照、T2 早杀单回合威胁曲线、A9+ 累计力量曲线、4P 多人与 3 费痛点收敛比例）。
- **构建与校验产物指纹（隔离目录，未覆盖游戏目录）**：
  - `build/v114.0/STS2_Things.dll` (`5,607,936 bytes`, `SHA256 C9FB7B345A38FB5061F09EA45DB882EDA2508EC31B839651220A38D08C0A342A`)
  - `build/v111.1/STS2_Things.dll` (`5,561,344 bytes`, `SHA256 E039BA36B7668C3DC17FA0ABFA7EDC24861E93E083F15BBBEFF4C01199F523C6`)
  - `build/v114.0/STS2_Things.pck` / `build/v111.1/STS2_Things.pck` (`779,175,160 bytes`, `SHA256 03D5B05C91138E414823DA7F785DB37831DEA26EBCFB0F91367495BAB1553FD7`)

---

## 四、动画渲染 GIF 说明

本次改动为纯数值平衡、力量状态机与意图／多人逻辑修复，**未修改任何 Spine 骨骼动画、着色器、粒子 VFX 或 UI 过渡动效**，因此不涉及动效 GIF 重渲染。

---

## 五、双版本验证矩阵与边界说明

| 验证项 | `v0.114.0` | `v0.111.1` | 结果与证据 |
| --- | --- | --- | --- |
| 静态源码审计（`scripts/verify_project.py`） | PASS | PASS | `STS2_Things source audit: PASS` |
| 本地化键与 SmartFormat 静态校验（`sts2_localization_audit`） | PASS | PASS | `371 entries`, `issue_count: 0` |
| 主工程与 BaseLib 桥接 Release 编译 | PASS | PASS | `0 Warning(s)`, `0 Error(s)` |
| PCK 重打包与运行期资源契约校验 | PASS | PASS | `STS2_Things PCK runtime asset contract: PASS` |
| Harmony 目标与 SavedProperty 缓存契约 | PASS | PASS | `Harmony target probe: PASS (2.0.13.0)`，`47 types` |
| 人面塔全规则＋5 项修复原生探针（`DepthsProbe --human-face-tower-only`） | **PASS (267 断言)** | **PASS (267 断言)** | A0/A20、1P/4P、392/422 HP、136/155 八回合轨迹、诈降防隐身攻击、4P 诡笑 `+2` 上限、Osty 挡刀防误触发、嗔怒连击意图保真、缄默单次入场盾全过 |
| 5–32 人扩展多人回归（`ExtendedPartyProbe`） | — | **PASS (380 断言)** | 16P 诡笑 `+4` 上限及全部扩展多人契约全过 |

> **验证与交付边界**：以上均在隔离构建目录与原生 Godot 探针中完成，未执行实机完整通关或真实多机联机，未安装至本机 Steam 游戏目录，未修改版本号或推送 Steam／GitHub／R2；隐藏面期间静默猎手中毒按既定确认保持原样衰减，未作冻结改动。
