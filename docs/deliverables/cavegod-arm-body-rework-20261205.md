# 活体巨岩（Living Megalith）双臂复利涨血、移除岩石铠甲与倒地免伤反转交付 · 2026-12-05

## 1. 交付摘要

已完成第二幕「深处」Boss **《活体巨岩 / Living Megalith》** 的三项机制调整（经用户确认细节后精确实施）：

| 机制项 | 调整前 | 调整后 |
| --- | --- | --- |
| **磐岩护体（`ThingsCaveGodAncientCorePower`）** | 双臂健在时躯干减少 **75%** 伤害（`0.25m`）；击倒任一臂进入倒地期后解除（受 100% 伤害） | **反转**：双臂健在时躯干正常承受 **100%** 伤害（无护体）；击倒任意一臂进入倒地期间躯干获得 **75% 减伤**（`0.25m`），苏醒/半血狂暴恢复双臂后解除 |
| **双臂复原血量成长（`ThingsCaveGodHand`）** | 复原时仅回满初始 `MaxHp`（68 / A8 75，恐怖 +18，多人缩放） | **仅被击倒的手臂**在复原时（含一阶段半血狂暴强制苏醒 `ENRAGE_RECOVER`）按**当前最大生命值复利 `×1.2`**（四舍五入 `MidpointRounding.AwayFromZero`，至少 `+1`），并一次回满；未倒下手臂仅回满血不涨上限 |
| **原「老化」能力（`ThingsCaveGodAgingPower`）** | 每次击倒手臂向所有存活玩家手牌加入 1 张 0 费 `岩石铠甲`（遗物 `ThingsMedusaHair` 另独立发放） | **彻底移除** 0 费 `岩石铠甲` 赠牌与卡牌悬浮提示；保留旧内部 ID `THINGS_CAVE_GOD_AGING_POWER`（兼容旧存档/迁移表）与防清除/防 `Fatal` 生命周期覆写；更名为 **「凝岩 / Stone Regrowth」**，并附带 `磐岩护体` 能力悬浮提示（非 `CardHoverTip`），让玩家在一、二阶段开局即可提前看到规则 |

> **未改动范围**：遗物 `ThingsMedusaHair` 的 `岩石铠甲+` 发放逻辑未受影响；未修改模组版本号、未覆写 Steam `mods/`、未推送/发布任何远端仓库。

### 单人基础复利成长示例（多人及自定义倍率自动基于缩放后 `Creature.MaxHp` 计算）

| 难度 | 初始 MaxHP | 第 1 次复原 | 第 2 次复原 | 第 3 次复原 |
| --- | ---: | ---: | ---: | ---: |
| A0（`68`） | `68` | `82`（`+14`） | `98`（`+16`） | `118`（`+20`） |
| A8+（`75`） | `75` | `90`（`+15`） | `108`（`+18`） | `130`（`+22`） |
| A0 恐怖（`86`） | `86` | `103`（`+17`） | `124`（`+21`） | `149`（`+25`） |
| A8+ 恐怖（`93`） | `93` | `112`（`+19`） | `134`（`+22`） | `161`（`+27`） |

---

## 2. 改动文件清单

### 核心 C# 逻辑
- [ThingsCaveGodBody.cs](../../STS2_Things/Monsters/ThingsCaveGodBody.cs)：新增 `IsBulwarkActive => IsWeakPhase || LeftHand is { IsDown: true } || RightHand is { IsDown: true }`（避免 `AfterAddedToRoom()` 在双臂尚未加入战斗前因 `BothArmsHealthy == false` 误挂护体）；重写 `EnsureBulwarkPower()` 双向同步挂/卸 `ThingsCaveGodAncientCorePower`；`ExposeCore()` 全部三条分支改为调用 `EnsureBulwarkPower()`，苏醒（`AwakenAsync`）与半血狂暴（`EnrageMove`）在双臂复原后自动移除护体。
- [ThingsCaveGodHand.cs](../../STS2_Things/Monsters/ThingsCaveGodHand.cs)：新增 `RecoveryMaxHpGrowthRate = 0.20m`、`ComputeRegrownMaxHp(int)`、`RegrowthCount` 与 `_pendingMaxHpGrowth`（在 `AfterCloned()` 重置）；在 `HandleArmDefeatedAsync()` 仅首次倒地时置位 `_pendingMaxHpGrowth = true`（重复击打/毒伤已倒下手臂直接早退不重复计数），并在第二条臂倒地时幂等调用 `body.EnsureBulwarkPower()`；在 `Restore()` 中通过 `CreatureCmd.SetMaxHp` + 单次 `CreatureCmd.Heal` 完成复利涨血与回满（避免 `GainMaxHp` 产生双次治疗数字与音效），并触发 `aging.OnArmRecovered()` 闪烁反馈。
- [ThingsCaveGodAncientCorePower.cs](../../STS2_Things/Powers/ThingsCaveGodAncientCorePower.cs)：`OnModifyDamageMultiplicative` 反转判断为 `Owner.Monster is ThingsCaveGodBody { IsBulwarkActive: false } => 1m`。
- [ThingsCaveGodAgingPower.cs](../../STS2_Things/Powers/ThingsCaveGodAgingPower.cs)：移除 `GiveStoneArmor()` 与 `StoneArmor` 悬浮提示；保留 `ShouldPowerBeRemovedAfterOwnerDeath()` 与 `ShouldOwnerDeathTriggerFatal()`；新增 `ExtraHoverTips => [HoverTipFactory.FromPower<ThingsCaveGodAncientCorePower>()]` 与 `OnArmRecovered()` 闪烁钩子。
- [ThingsCaveGodMagmaSealPower.cs](../../STS2_Things/Powers/ThingsCaveGodMagmaSealPower.cs)：同步类注释（苏醒时解除而非重塑磐岩护体）。

### 本地化与 IntentGraph
- [zhs/powers.json](../../STS2_Things/localization/zhs/powers.json) / [eng/powers.json](../../STS2_Things/localization/eng/powers.json)：更新 `THINGS_CAVE_GOD_ANCIENT_CORE_POWER`、`THINGS_CAVE_GOD_MAGMA_SEAL_POWER` 与 `THINGS_CAVE_GOD_AGING_POWER`（更名 `凝岩` / `Stone Regrowth`）全部描述键。
- [zhs/intentgraph.json](../../STS2_Things/localization/zhs/intentgraph.json) / [eng/intentgraph.json](../../STS2_Things/localization/eng/intentgraph.json)：同步更新 `things.cave_god_body.note_core_*`（6 键×双语）、`things.cave_god_left_hand.note_*`（4 键×双语）与 `things.cave_god_right_hand.note_*`（4 键×双语）。

### 回归探针
- [CaveGodProbeNode.cs](../../tools/CaveGodProbe/CaveGodProbeNode.cs)：更新 `VerifyDefaultBodyAndBulwark`、`Phase2`、`VerifyPhaseScaling`、`VerifyTransitionPoisonAndGrowth`、`VerifyRepeatedBreakGrowth`、`VerifySweepCardTheft`、`VerifyAgingPowerAndStoneArmor`、`VerifyHalfHpEnragePaths`（新增零 `StoneArmor` 赠牌、双人/四人缩放、`68→82→98→118` / `75→90→108→130` 复利校验、重复击打已倒下手臂防重计、未倒下手臂不涨上限、`ENRAGE_ROAR` 不涨上限、`ENRAGE_RECOVER` 必涨上限、倒地期本体 25% 减伤跨半血校验）。
- [CaveGodRandomTargetRegression.cs](../../tools/CaveGodTargetProbe/CaveGodRandomTargetRegression.cs)：更新 1/2/4 人原生 `Stardust` 随机目标与同指令中途断臂立即触发 `5 → 1`（25%）减伤校验。
- [RetaliationRegression.cs](../../tools/CaveGodTargetProbe/RetaliationRegression.cs)：更新 1/2/4 人原生 `Thorns` 反伤校验（直立 100%：`12×人数` 与直伤 `8 → 8`；倒地 25%：直伤 `8 → 2`）。
- [DepthsExternalSimulationRegression.cs](../../tools/DepthsProbe/DepthsExternalSimulationRegression.cs)：更新外部伤害预览隔离断言（模拟致死手臂不得误挂 `磐岩护体`；真实断臂后正确挂载）。

---

## 3. 构建与验证结果

### 双版本构建产物（未安装至 Steam `mods/`）
| 目标版本 | 文件 | 大小（Bytes） | SHA256 | 编译结果 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,462,976` | `0E60C155C8B7FF6E15556564E491CBBD772D525CB19715E9C0614FB676D5D344` | 0 警告 / 0 错误 |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,416,384` | `89B46B591A2EBBC2B77AD9BE42B1FAAC47608F8EA287DB0687C64AACECCE92EB` | 0 警告 / 0 错误 |
| 共用 PCK | `build/{v114.0,v111.1}/STS2_Things.pck` | `819,843,604` | `5C08FF096F392338B7755E06B02F23AA6054407FDA28D36EFED1105A57040520` | 完整导出 PASS |

### 自动化审计与探针矩阵
| 检查项 | 版本 | 结果 | 备注 |
| --- | --- | --- | --- |
| `verify_project.py` + `--pck` / `verify_fmod.py` / `BaseLibBridge` / `SavedProperty` (48 类) / `HarmonyTargetProbe` (`2.0.13.0`) | `v114.0` & `v111.1` | **PASS** | `build.ps1` 全门禁通过 |
| `CaveGodProbe` 核心行为回归 | `v114.0` | **PASS** | 21/21 子测试全绿，退出码 `0` |
| `test-cavegod-random-targets.ps1` | `v114.0` & `v111.1` | **PASS** | 1/2/4p 原生 `Stardust` + 中途断臂即时 `5→1` |
| `test-cavegod-random-targets.ps1 -Retaliation` | `v114.0` & `v111.1` | **PASS** | 1/2/4p 原生 `Thorns` 100% 直立 vs 25% 倒地 |
| `test-cavegod-ui.ps1` | `v114.0` | **PASS*** | stdout `CaveGod UI regression: PASS`，`probe.stderr.log` 0 字节；确认 `ExtraHoverTips` 不含 `CardHoverTip` |
| `test-cavegod-actions.ps1 -NoImages` | `v114.0` | **PASS*** | stdout `CaveGod action regression: PASS`，`probe.stderr.log` 0 字节；4 个能力图标解码通过 |
| `DepthsProbe --external-sim-only` | `v114.0` | **PASS** | `80` 项断言全绿（退出码 `0`） |
| `DepthsProbe --bestiary-boss-only` | `v114.0` | **PASS** | `380` 项断言全绿（退出码 `0`，双语合并表加载无误） |

### 已知边界与未改动既有问题
1. **`test-cavegod-ui.ps1:86` / `test-cavegod-actions.ps1:108` 包装脚本空退出码**：Windows PowerShell 5.1 下 `Start-Process -PassThru` 未在 `WaitForExit` 前读取 `.Handle` 导致 `$taskProcess.ExitCode` 为 `$null`；两者的实际 Godot 进程均已完整打印 `PASS` 且 `probe.stderr.log` 均为空文件（0 字节）。
2. **`test-depths.ps1` 全量入口既有失败**：因工作区既有第三幕「征程」接入，停在无关断言 `DepthsProbeNode.cs:311`（`Depths never replaces act 1 or 3.`）；本次改动的 `DepthsExternalSimulationRegression` 与 `DepthsBestiaryBossRegression` 已分别通过独立参数跑通。
3. **未做实机联机多机对战与旧 `v111.1` `CaveGodProbe` 运行**：`v111.1` 侧已通过 `build.ps1` 全门禁及 `CaveGodTargetProbe`（随机目标 + 反伤）实跑验证。
