# `v3.4.1` 事件低血量安全退路整治、圣诞帽生效窗口收窄与 F2 核查报告（2026-12-26）

> **归属版本**：`STS2_Things v3.4.1`（基于 `v3.4.0` `a922cb0c` 干净隔离工作树构建，严格排除未合入的第一幕构装工厂与算力球 WIP；`v111.1=533` / `v115.0=544`）  
> **触发来源**：玩家多人局实战截图反馈（22 层《会咬人的宝箱》中 `7/78 HP`、0 金币、0 药水无安全离开选项，双选项均呈致死红光）、全仓 81 个已入池事件防必死/防软锁专项普查，以及圣诞季限定窗口收窄与 F2 队列核查。

---

## 一、问题根因与 5 项事件安全退路修复

### 1.1 《会咬人的宝箱》（`ThingsBitingChest`）—— 玩家实拍缺陷根治

- **复现现场**：多人联机局中 `IsAllowed` 按 `runState.Players.Any(p => !p.Creature.IsDead && (p.Potions.Any() || p.Creature.CurrentHp > 10))` 放行；当一名队友达标、另一名队友以 `7/78 HP` 且无药水进房时，`GenerateInitialOptions()` 仅生成 `REACH`（50% `-16 HP` 致死）与 `WEDGE`（`-10 HP` 必死）两个选项，仅在稀有+普通遗物袋双空时才追加 `LEAVE`，导致残血队友被迫自杀或赌命；同时单人低血或持有珍贵药水时也缺少合法退路。
- **修复方案**：
  - `STS2_Things/Events/ThingsBitingChest.cs`：`GenerateInitialOptions()` 始终将 0 伤害安全选项 `LEAVE` 作为第 3 项输出（同步覆盖低血队友、谨慎单人玩家与遗物袋枯竭场景），`GameInfoOptions` 同步登记 `"LEAVE"`。
  - `STS2_Things/localization/{zhs,eng}/events.json`：更新 `THINGS_BITING_CHEST.pages.LEAVE.description` 为通用退场文案（不再仅描述空箱）。

### 1.2 全仓 81 个已入池事件同源普查与 4 项同类漏洞修复

对全仓全部 81 个已入池事件（特别覆盖 `v3.4.0` 精修的 28 个事件 `.cs`）逐一核查 `CurrentHp = 1`、`MaxHp = 5`、0 金币、0 药水/满药水、0 可交易遗物、0 可删/可升/可附魔牌、遗物袋枯竭及多人 `Players.Any` 放行场景，额外定位并修复 4 处真实被迫必死或软锁漏洞：

| 事件 | 源码 | 原漏洞触发条件 | 修复实现 |
| --- | --- | --- | --- |
| **晨昏分界线** | `STS2_Things/Events/ThingsDawnDuskLine.cs` | 牌组无任何可升级牌（`WALK_THRESHOLD` 锁定）且 `MaxHp <= 12` 时，仅剩日光/月影两项均扣 `12` 最大生命导致必死 | 当 `!hasUpgradable && EventOwner.Creature.MaxHp <= ThresholdMaxHpLoss` 时追加 0 伤害安全 `LEAVE` 选项（补齐双语 `INITIAL.options.LEAVE` 与 `pages.LEAVE.description`） |
| **日食下的日晷**（`IsShared`） | `STS2_Things/Events/ThingsEclipsedSundial.cs` | 第三幕前方已无可达精英房（`FACE_ECLIPSE` 全队锁定）且存在存活玩家 `MaxHp <= 12` 时，仅剩 `BLUR_DIAL` 扣 `12` 最大生命导致必死 | `IsAllowed` 增加可达精英或存活玩家 `MaxHp > 12` 守卫；`GenerateInitialOptions()` 按全端一致的 `RunState.Players.Any(!IsDead && MaxHp <= 12)` 判定，在无精英且任一存活队友无法承受 `BLUR_DIAL` 时为全队统一追加共享 0 伤害 `LEAVE`（复用 `ABORTED.description`），确保联机选项列表全端严格一致 |
| **漏风的拱窗** | `STS2_Things/Events/ThingsDraftyWindow.cs` | 牌组中合法牌均已附魔「永冻」（`SEAL_IN_FROST` 锁定、`FROST_RUBBING` 仍可复制）且 `CurrentHp <= 12` 时被迫承受 `-12 HP` 必死；若双选项均不可用则软锁 | 当 `(!canClone && !canFreeze) || (!canFreeze && CurrentHp <= FrostDamage)` 时追加 0 伤害安全 `LEAVE`（复用 `ABORTED.description`） |
| **遗物工坊** | `STS2_Things/Events/ThingsRelicWorkshop.cs` | 多人队友以 0 可交易遗物、0 可变化牌且 `CurrentHp <= 5` 进房时，`TRADE`/`SELL` 锁定、`REFORGE` 省略，唯一可点的 `LEAVE` 扣 `5` 点生命导致必死 | 当 `!canSell && !HasTransformableCard && CurrentHp <= LeaveDamage` 时将离场项切换为 0 伤害 `LEAVE_SAFE`（贴墙离开 / Slip Out）；正常含可交易遗物、可变化牌或高血量场景保留原 `5` 伤离开设定 |

其余 57 个常规事件均经逐一核验，已具备无条件安全选项或全锁兜底退路。

---

## 二、圣诞帽生效日期窗口调整

- 将 `STS2_Things/Visuals/ThingsChristmasHatCatalog.cs` 中唯一权威日期门控 `IsDateInChristmasSeason(DateTime localDate)` 从 `12/20–1/5` 收窄为每年 **12 月 25 日、26 日**（`localDate.Month == 12 && (localDate.Day == 25 || localDate.Day == 26)`），所有 74 具标准怪与 4 大背景式巨型 Boss（战斗与怪物图鉴）均通过 `IsSeasonActive()` 自动同步生效。
- 同步更新 `ChristmasHatPatches.cs`、`NThingsChristmasHat.cs`、`docs/deliverables/christmas-hats-20261225.md`、`docs/README.md`，并将 `tools/ChristmasHatProbe/ChristmasHatProbeMain.cs` 扩充至 11 项日期边界断言（12/19、12/20、12/24 关闭；12/25、12/26 开启；12/27、12/31、1/1、1/5、1/6、7/15 关闭）。

---

## 三、F2 队列与线上服务健康核查

- **服务端链路**：`https://reports.adnermo.online` Worker v2（`cd9c9529`）实测 `/health` `200 OK`（D1 `sts2-things-bug-reports` `175 MB / 500 MB` ready）、`/api/reports` 校验入口正常返回 `422 {"error":"invalid_report"}`、`/api/reports/status` 返回 `200 OK` 并正确下发 `v3.4.0` 三条修复致谢回执。
- **队列核查**：2026-12-24、12-25 及 `v3.4.0` 发布后均为 **0 条**新增上报；原 `status=new` 队首 `564155ea`（2026-12-19，`v3.3.2.0`）核实为 `df7edecf` 37 秒后同种子重复上报的外部模组报错（`Yetannia`/`Kafka` `CharacterStats.get_TotalWins()` + 外部模组缺资产 + `wwyymod`，仅因 `AssetLoadingSession.CheckLoadingStatus_Patch1` 包装帧被误聚类到本模组），已分流为 `duplicate`（关联 `df7edecf`）。

---

## 四、双版本构建与回归验证矩阵

| 检查项 | 目标版本 | 结果 | 关键回执 |
| --- | --- | --- | --- |
| Release 编译 + PCK 导出 + `verify_pck.gd` + Harmony | `v115.0` | **PASS** | `0 warnings / 0 errors`；`SavedProperty (49 types)`；`Harmony (3.4.1.0)`；`STS2_Things.pck` `719,430,956 B` |
| Release 编译 + `-ReusePck` + Harmony | `v111.1` | **PASS** | `0 warnings / 0 errors`；`SavedProperty (49 types)`；`Harmony (3.4.1.0)` |
| 四文件统一包 + 双版本元数据校验 | `unified` | **PASS** | `v111.1 models=533`、`v115.0 models=544`（严格零工厂/算力球模型混入） |
| 静态源码与 PCK 门禁 (`verify_project.py --pck`) | `unified` | **PASS** | `STS2_Things source audit: PASS`；双语 `events.json` `1,846/1,846` 键对称 |
| 统一包原生启动回归 (`test-unified-startup.ps1`) | `v111.1` | **PASS** | `models=2193`、`DEPTHS_EVENTS=28`、`POTION_ATLAS=38`、`SETTINGS_TABS PASS` |
| 深处风险事件回归 (`test-depths-risk-events.ps1`) | `v115.0` | **PASS** | **2,004** 断言全过（含 7 血 0 药水《会咬人的宝箱》安全离开与《遗物工坊》0 伤 `LEAVE_SAFE` 回归） |
| 征程事件回归 (`test-journey-events.ps1`) | `v115.0` | **PASS** | **4,301** 断言全过（含《晨昏分界线》《日食下的日晷》《漏风的拱窗》低血/低上限安全离开回归） |
| 全池圣诞帽探针 (`test-christmas-hats.ps1`) | `v115.0` / `v111.1` | **PASS** | `v115.0` **173** 断言 / `v111.1` **169** 断言（含 11 项 12/25–12/26 日期边界 + 74 标准怪 + 4 巨型 Boss） |
