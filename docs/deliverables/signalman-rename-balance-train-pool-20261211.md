# 第三幕「征程」铁道普通池《信号灯守》更名与难度平衡交付（2026-12-11）

- **日期**：2026-12-11
- **版本基线**：`STS2_Things v3.1.1`（`HEAD = 085efb58`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建、共用 PCK 重导与全量原生探针验收
- **需求**：将「雾笛信号灯守」更名为 **「信号灯守」**，平衡其难度以对齐第三幕征程铁道普通池强度，并确认/安排其进入铁道普通池。
- **交付边界**：纯名称本地化、数值平衡、绿灯中毒跳伤与独立预览兜底修复、意图图文本与回归探针调整（零 `#if` 条件编译、零贴图/Spine/着色器/音频改动，零内部 `ModelId`/配置键破坏性更名以保障旧档与配置共享码 100% 兼容）；严格保留同仓并发工作树改动；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 《信号灯守》难度平衡与铁道普通池四联对照图

![STS2_Things v3.1.1 第三幕「征程」铁道普通池《信号灯守》更名与难度平衡四联对照（2026-12-11）](../previews/signalman-rebalance-20261211.png)

- 预览图路径：[`docs/previews/signalman-rebalance-20261211.png`](../previews/signalman-rebalance-20261211.png)（`519,608` B，SHA-256 `B83A5B911438A67510F2F78E7C14477A54837CBC113005D66A0BC840A0091854`，已实图目视核验零遮挡/裁切）

### 1.2 修改文件索引（共 16 份源码/配置/本地化/探针文件 + 3 份文档/预览）

| 类别 | 文件 | 核心变更摘要 |
| --- | --- | --- |
| 怪物核心 | [`STS2_Things/Monsters/ThingsFoghornSignalman.cs`](../../STS2_Things/Monsters/ThingsFoghornSignalman.cs) | 生命 `212–222 / A8 230–240 →` **`228–238 / A8 248–258`**；绿灯阈值 `24/28 →` **`28/32`**；抢道撞笛 `26/31 →` **`27/32`**（保留 `1` 虚弱）；放行长笛 `14/17 →` **`16/19`**；红灯警鸣 `14/17 →` **`16/19`**、格挡 `12/15 →` **`14/17`**、永久力量 `+1 →` **`+2`**（闯红灯每层 `+4/A9 +5` 上限 `4` 层与 `1P:1/2P:2/3P:2/4P:3` 保持不变）；放开 `DowngradeGreenMoveAsync` 的敌方行动前窗口以兼容中毒跳伤降级；更新 XML 注释为「信号灯守 (Signalman)」 |
| 能力核心 | [`STS2_Things/Powers/ThingsGreenSignalPower.cs`](../../STS2_Things/Powers/ThingsGreenSignalPower.cs) | 接入 `ExternalCombatSimulationGuard.IsActive(Owner)`；放开 `AfterDamageReceived` 在 `!signalman.IsPerformingMove && !signalman.IsRedSignal` 下的敌方回合初窗口，修复此前 `PoisonPower`（于 `AfterSideTurnStart(Enemy)` 触发）不计入绿灯阈值的问题 |
| 能力核心 | [`STS2_Things/Powers/ThingsRedSignalPower.cs`](../../STS2_Things/Powers/ThingsRedSignalPower.cs) | 接入 `ExternalCombatSimulationGuard.IsActive(Owner)`，防止第三方战斗模拟模组误叠闯红灯 |
| 遭遇与视觉 | [`STS2_Things/Encounters/ThingsFoghornSignalmanEncounter.cs`](../../STS2_Things/Encounters/ThingsFoghornSignalmanEncounter.cs)、[`STS2_Things/Visuals/NFoghornSignalmanRunnerController.cs`](../../STS2_Things/Visuals/NFoghornSignalmanRunnerController.cs)、[`STS2_Things/Visuals/NJourneyTrainBackground.cs`](../../STS2_Things/Visuals/NJourneyTrainBackground.cs) | 更新遭遇/控制器文档名为「信号灯守 (Signalman)」；修复 `NJourneyTrainBackground.ApplyPresetAndTheme` 在 `SuppressArmedParallelTurrets == true` 时将独立预览道具层场景类型同步回落至 `TrainRuined`（与 `ThingsJourneyPropRegistry` 实机战 100% 一致） |
| 铁道普通池注释 | [`STS2_Things/Acts/ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs)、[`STS2_Things/Config/ThingsSettingsCatalog.cs`](../../STS2_Things/Config/ThingsSettingsCatalog.cs) | 确认 `ThingsFoghornSignalmanEncounter` 已位于 `AllTrainRegularEncounters`（第 4 组）与 `THINGS_CFG_SEC_JOURNEY_TRAIN`（`THINGS_CFG_ROLE_REGULAR`），同步修正 3 处旧注释（`21 → 22`、`3 → 4`） |
| 双语命名与意图图 | [`STS2_Things/localization/zhs/monsters.json`](../../STS2_Things/localization/zhs/monsters.json)、[`zhs/encounters.json`](../../STS2_Things/localization/zhs/encounters.json)、[`eng/monsters.json`](../../STS2_Things/localization/eng/monsters.json)、[`eng/encounters.json`](../../STS2_Things/localization/eng/encounters.json)、[`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json)、[`zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 怪物与遭遇展示名改名：**`雾笛信号灯守 → 信号灯守`**、**`Foghorn Signalman → Signalman`**（保留 `THINGS_FOGHORN_SIGNALMAN*` 内部 ID 防坏档）；同步 `intentgraph.json`（`16+/19+`、`STRENGTH_POWER: 2`）及双语 `note_a0/a8/a9` |
| 原生回归探针 | [`tools/CaveGodProbe/FoghornSignalmanActionRegression.cs`](../../tools/CaveGodProbe/FoghornSignalmanActionRegression.cs) | 同步 7 套回归数值断言；新增中英展示名精确断言（`信号灯守` / `Signalman`）；新增 **Suite 7** 实测敌方回合初 `PoisonPower` 跳伤配合直接伤害触发绿灯降级（总计 **`111` 项检查**） |

### 1.3 双版本隔离构建产物与 SHA-256 校验（已重导共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,837,184` | `539FD8F4B10781626A9A94EEC084CDC763B4B9DB0FA8560714A1B9B21E385D8D` | `2026-12-11 02:56:48` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `5A517304A5F6196077325739608CB30057419CED75286C957A20F12D4D69BEEA` | `2026-12-10 09:35:19` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(重导共用)* | `691,003,940` | `8C4C4C42456FA2829C75079496CD564CE83289B571BBC1800482D68C9C9B095F` | `2026-12-11 02:57:25` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `CA7980285992A9AC79671D94B0F57607F418D8258D4B6279914B2BB3E9285B56` | `2026-12-11 02:56:50` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,788,544` | `2F5ED890A7E5C7DAED75C44A65C6E454D7D21D91729497DFB09A1B77F55C79A6` | `2026-12-11 02:57:04` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `D77A5A4059CC7A6804983B327BFA1A801C07D308C379D91BE68CEBEF39ED2187` | `2026-12-10 09:35:19` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(重导共用)* | `691,003,940` | `8C4C4C42456FA2829C75079496CD564CE83289B571BBC1800482D68C9C9B095F` | `2026-12-11 02:57:25` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `BFC1B2F5CB4DE468F8B6ADFBEF8921069F468D7F70BE216ABA6A85DF34FF9566` | `2026-12-11 02:57:05` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 更名与铁道普通池核查结论
1. **更名边界**：将面向玩家的展示名统一由 **`雾笛信号灯守 / Foghorn Signalman`** 改为 **`信号灯守 / Signalman`**（配置页 `ThingsSettingsCatalog` 动态读取遭遇标题，自动同步显示为「信号灯守 / Signalman」）；保留全部内部 `ModelId`（`THINGS_FOGHORN_SIGNALMAN*`）、配置键（`EncounterFoghornSignalman*`）与 Spine/场景路径，保障跨版本存档、图鉴历史与配置共享码零破坏。
2. **铁道普通池核查与加固**：
   - `ThingsFoghornSignalmanEncounter` 已经注册在 [`ThingsJourney.AllTrainRegularEncounters`](../../STS2_Things/Acts/ThingsJourney.cs#L146-L153)（与验票员、餐车侍者、茶壶蟹海鸥共 **4 组**），经 [`JourneyEncounterRouter`](../../STS2_Things/Map/Journey/JourneyEncounterRouter.cs#L74-L95) 在铁道站常规房按种子无连重抽取，并被 `IsTrainExclusiveNonBossEncounter` 严格隔离，绝不泄漏至走廊 `RoomSet` 或原版 `Glory`（图鉴/履历仍完整收录全部 22 组）。
   - `ThingsSettingsCatalog` 已将其归类于 `征程 · 列车专属遭遇`（`THINGS_CFG_ROLE_REGULAR`），支持独立开关、权重与倍率调节；本次补修 `NJourneyTrainBackground` 独立预览在 `SuppressArmedParallelTurrets == true` 下的道具场景类型回落，并与 `ThingsJourneyPropRegistry`（`TrainRuined`，零武装车厢炮台）达成 100% 一致。

### 2.2 数值平衡诊断与 `Before → After` 对照（1P，`A0 / A8–A9`）
- **原版基线问题**：其余 3 组铁道普通战均带 `1/3` 概率并行列车武装车厢（每回合 `2×2 / A9 2×3` 伤，即 `+1.33 / +2.00` 期望 DPT），3 组综合均值为 HP `209.0 / 229.0`、DPT **`20.78 / 25.89`**（原版 `Glory` 9 组常规为 `193.2 / 207.1` HP、`23.54 / 26.15` DPT）。而《信号灯守》禁用武装车厢（`0/3` 炮台）且无垃圾牌/易伤/偷牌，原数值绿灯阈值 `24/28`（含格挡）对第三幕构筑过于宽松，守规打法 6T DPT 仅 **`15.0 / 18.0`**、常规 1–2 次闯红灯也仅 **`17.67 / 21.33`**，明显拖低铁道普通池强度，成为全铁道最软一战。
- **调优思路**：小幅上调血量、放行/红灯底伤、绿灯阈值与红灯格挡，并将每 2 回合的红灯力量由 `+1 → +2`（因全部为单段攻击，等效仅 `+1.0` 伤/回合软狂暴且与联机人数无关，零 4P 力量膨胀风险）；同时严控抢道撞笛仅 `+1`（`27/32`）与闯红灯每层 `+4/+5` 不变，避免 T1 手牌卡手暴毙或上限失控。

| 数值项 | 调前 (`A0 / A8–A9`) | 调后 (`A0 / A8–A9`) | 调整意图 |
| --- | --- | --- | --- |
| 初始生命（1P） | `212–222` (`217`) / `230–240` (`235`) | **`228–238` (`233`) / `248–258` (`253`)** | 对齐三层同级单怪/核心战（时光怀表 `232/252`、验票员 `226/246`、餐车侍者 `240/262`） |
| 4T / 6T 有效血量（eHP） | `229/250` · `241/265` | **`247/270`** · **`261/287`** | 与其余 3 组铁道常规 `220–287` eHP 持平 |
| 绿灯阈值（含格挡与中毒，×多人） | `24 / A9 28` | **`28 / A9 32`** | 对齐双子星盘 `28/32` 但仍计入格挡/充能球/中毒/奥斯提/锻刃，五职业均公平 |
| `抢道撞笛`（未过绿灯） | `26 / A9 31` + `1` 虚弱 | **`27 / A9 32`** + `1` 虚弱 | 仅 `+1`，保护首回合卡手体验，保留 `11/13` 伤 + `1` 虚弱达标差额 |
| `放行长笛`（通过绿灯） | `14 / A9 17` *(无虚弱)* | **`16 / A9 19`** *(无虚弱)* | 抬升纯守规地板至 `18.0/21.0` DPT，补偿 `0` 炮台与零垃圾牌 |
| `红灯警鸣` 基伤 / 格挡 / 永久力量 | `14/17` · `12/15` 挡 · **`+1` 力** | **`16/19`** · **`14/17` 挡** · **`+2` 力** | 单段攻击 `+1` 伤/T 稳步软狂暴，不随联机人数膨胀 |
| `闯红灯` 每层增伤（上限 4 层） | `+4 / A9 +5`（满层 `30/37`） | **保持 `+4 / A9 +5`**（满层 `32/39`） | 保留清晰惩罚梯度与 `1P:1 / 2P:2 / 3P:2 / 4P:3` 多人阈值 |

### 2.3 六类玩家打法画像与铁道 4 组综合对标（1P `T1–T6`，`A0 / A9`）

| 对比维度 | 调前 `6T DPT` (`A0 / A9`) | 调后 `6T DPT` (`A0 / A9`) | 调后单回峰值 (`A0 / A9`) | 评价 |
| --- | :-: | :-: | :-: | --- |
| 信号灯守 · 全守规（绿全过 / 0 闯） | `15.00 / 18.00` | **`18.00 / 21.00`** | `20 / 23` | 明显高于走廊均值（`17.26/20.48`），守规仍可省 `-2.7/-3.3` DPT + 0 虚弱 |
| 信号灯守 · 常规实战（绿全过 / 1–2 闯） | `17.67 / 21.33` | **`20.67 / 24.33`** | `26 / 31` | 与餐车侍者含车厢期望（`20.83 / 24.50`）几乎 1:1 贴合 |
| 信号灯守 · 首回卡手（T1 未过 / 1 闯） | `19.00 / 22.83` | **`21.83 / 25.67`** | `27 / 32` | 紧贴铁道 3 组均值（`20.78 / 25.89`），峰伤低于餐车账单 `28/33` |
| 信号灯守 · 慢速防流（绿全未过 / 0 闯） | `21.00 / 25.00` | **`23.50 / 27.50`** | `31 / 36` | 对龟缩构筑形成有效压力但无瞬杀 |
| 信号灯守 · 红灯强攻（绿全过 / 3 闯） | `21.00 / 25.50` | **`24.00 / 28.50`** | `32 / 38` | 红灯约束真实成立 |
| **铁道普通池 4 组均值（常规实战）** | `20.00 / 24.75` *(HP `211.0/230.5`)* | **`20.75 / 25.50`** *(HP **`215.0/235.0`**)* | — | 精准持平原 3 组铁道均值（`20.78 / 25.89`）并自然承接原版 `Glory`（`23.54 / 26.15`） |

### 2.4 顺带修复的两项机制隐患
- **中毒跳伤计入绿灯**：原 `ThingsGreenSignalPower` 与 `DowngradeGreenMoveAsync` 限定 `CurrentSide == CombatSide.Player`，而原版 `PoisonPower` 于 `AfterSideTurnStart(CombatSide.Enemy)`（敌方行动前）结算，导致毒猎人中毒永远无法触发绿灯降级。现改为校验 `!signalman.IsPerformingMove && !signalman.IsRedSignal`（反伤/火焰屏障在 `PerformMove` 期间仍因 `IsPerformingMove == true` 被排除），实现「直接伤 + 中毒跳伤」在信号灯守出手前准确降级为放行长笛。
- **外部战斗模拟守卫**：`ThingsGreenSignalPower` 与 `ThingsRedSignalPower` 补齐 `ExternalCombatSimulationGuard.IsActive(Owner)`，避免第三方伤害预测模组污染真实战斗状态。

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计、双版本构建与 PCK 契约验证

| 验证项 | `v114.0` | `v111.1` | 实证结果 |
| --- | :-: | :-: | --- |
| `sts2_localization_audit` (`monsters`/`encounters`/`intentgraph`) | **PASS** | — | 3/3 `valid: true`（`558` + `116` + `406` 键，缺键/占位符问题全为 `0`） |
| `verify_project.py` & `--pck` | **PASS** | — | 源码与打包后 PCK 均输出 `STS2_Things source audit: PASS` |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误，零 `#if` 增量 |
| `HarmonyTargetProbe` + `SavedProperty` + `Merchant` | **PASS (`3.1.1.0`)** | **PASS (`3.1.1.0`)** | `SavedProperty cache: PASS (48 types)`、`Merchant bargain: PASS` |
| Godot 4.5.1 共用 PCK 导出 | **PASS (`0 errors`)** | *(共用)* | `691,003,940` B，导出日志错误行 `0` |
| 隔离空目录 `verify_pck.gd` | **PASS** | *(共用)* | `STS2_Things PCK runtime asset contract: PASS` |

### 3.2 双版本原生 Godot 探针全量验收（`8 / 8` 一次全绿）

| 探针 | `v114.0` | `v111.1` | 覆盖内容与日志状态 |
| --- | :-: | :-: | --- |
| `FoghornSignalman` (`test-foghorn-signalman.ps1`) | **PASS (`111` checks, `err=0B`)** | **PASS (`111` checks, `err=0B`)** | 全 8 套套件：中英更名 `信号灯守`/`Signalman`、铁道普通池（`Count == 4`）与零走廊/荣耀泄漏、A0/A8/A9 全新数值、4P 联机缩放、**Suite 7 中毒跳伤过绿灯**、OpenDeck 多节并行列车契约与活体 Spine 4.2 全 12 剪辑 |
| `JourneyMap` (`test-journey-map.ps1`) | **PASS (`5/5` + `4b`, `err=124B`*)** | **PASS (`5/5` + `4b`, `err=124B`*)** | 20 种子 9 列三叉铁道图、铁道 vs 走廊分池路由与防连重、存读档稳定性、游标隔离、A10 双 Boss 与 `Act4Heart` 兼容 |
| `JourneyTrain -OnlyParallel` (`test-journey-train.ps1`) | **PASS (`50` assertions, `err=0B`)** | **PASS (`50` assertions, `err=0B`)** | 并行列车场景与武装车厢/禁止炮台契约零回归 |
| `ThingsConfig` (`test-things-config.ps1`) | **PASS (`groups=13`, `Neow=49`)** | **PASS (`groups=13`, `Neow=49`)** | 配置目录动态对齐、列车遭遇权重、联机同步、配置共享码与全部回归全绿 |

- `*` `JourneyMap` 双版 `124 B` stderr 经逐行核对为 `0` ERROR，仅含 1 条既有的 Godot 无头退出 `WARNING: ObjectDB instances leaked at exit`。
- **诚实验证边界**：本轮完成了双版本隔离构建、共用 PCK 重导与隔离契约验证、静态本地化/工程/FMOD 全过检及 `8/8` 无头原生探针全绿；未执行带界面人工长局通刷，未改版本号（`3.1.1`），未重打 `build/unified/`，未安装至 Steam `mods/` 或发布至外部平台。

---

## 四、动效 GIF 说明

本轮为**名称本地化、数值平衡与逻辑/兜底微调**（未改动任何 Spine 骨骼、贴图、动画剪辑、着色器或粒子 VFX），按仓库交付规范无需重录 `.gif`；《信号灯守》既有的 144 帧并行列车实景循环动图仍见原交付 [`foghorn_signalman_showcase.gif`](../previews/foghorn-signalman-20261210/foghorn_signalman_showcase.gif)，本轮四联数值与铁道池对标图见 1.1 节 [`signalman-rebalance-20261211.png`](../previews/signalman-rebalance-20261211.png)。
