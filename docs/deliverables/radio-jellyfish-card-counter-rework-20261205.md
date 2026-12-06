# 收音水母（Receiver Jellyfish）全牌类实时计数、人数反比增幅与持久「频蚀」重做交付 · 2026-12-05

## 1. 交付摘要

已按用户确认的 4 项设计规则完成第二幕「深处」精英 **《收音水母 / Receiver Jellyfish》**（`ThingsRadioJellyfish`，HP `130` / A8+ `144`）机制重做，保留原有 Spine 动画、双玻璃收音腔灯光、声波/飞线 VFX 与 `THINGS_RADIO_RECEPTION_POWER` / `THINGS_RADIO_RECEPTION_STATE_POWER` 内部 ID，并新增原版贴纸风个人减益图标 **「频蚀 / Static Taint」（`ThingsRadioStaticPower`）**：

| 维度 | 调整前 | 调整后 |
| --- | --- | --- |
| **出牌计数规则** | 仅在 `回放` 回合录制每名玩家前 **2** 张攻击/技能牌，忽略第 3+ 张与能力牌 | **取消 2 张上限**：每回合 **1:1 实时计数**所有玩家打出的 **攻击 / 技能 / 能力** 牌（跳过复制/连锁重放），**回合开始时清零**（额外回合仅重置参与玩家），**`调频` 回合同样响应** |
| **攻击牌效果** | 每拍达到阈值后追加 1 段回放攻击（1~3 段） | 每张实时提高当前回合攻击伤害；单人基值 **`+4` / 张**，按存活人数 `N` 精确反比 `Round(攻击数 × 4 / N, AwayFromZero)`。`回放` 基础伤害 `4 / A9+ 6` + `收音层数 × 2`（开局 `1` 层 = `6 / 8`）；`调频` 回合加成 `> 0` 时动态切换 `TUNE_ATTACK_MOVE` 追加一段攻击 |
| **技能牌效果** | 每张技能给 `5 / A8+ 6 + 2×层数` 无加成格挡 | 每张实时提高当前回合基础格挡；单人基值 **`+4` / A8+ `+5` / 张**，按存活人数 `N` 精确反比 `Round(技能数 × 基值 / N, AwayFromZero)`，经原生 `ValueProp.Move` 施加（保证 1P–32P 格挡占 Boss 血量比例严格一致）。`回放` 加成 `> 0` 时动态亮起 `DefendIntent`；`调频` 基础格挡 `8 / A8+ 12` + `收音层数 × 2`（开局 `10 / 14`）再叠加本回合技能加成 |
| **能力牌效果** | 无响应 | 新增持久个人减益 **「频蚀 / Static Taint」（`ThingsRadioStaticPower`）**（对标原版感染棱柱 `TaintedPower` 但**不在敌方回合末清除**）：在 `AfterCardPlayed` 立即对**出牌者本人**施加 **`+2` / A9+ `+3` 层**（可被 `人工制品` 格挡，不连累队友），使其受到任意存活 `收音水母` 的受加成攻击时每击额外受伤 `+层数`，实时刷新意图数值，直至场上所有 `收音水母` 死亡或离场自动清除 |
| **状态机** | 32 个 `REPLAY_{a}_{b}` / `REPLAY_SECOND_{a}_{b}` + `TUNE_MOVE`（共 33 态） | 精简为 **6** 个清晰状态：`REPLAY_MOVE`、`REPLAY_DEFEND_MOVE`、`REPLAY_SECOND_MOVE`、`REPLAY_SECOND_DEFEND_MOVE`、`TUNE_MOVE`、`TUNE_ATTACK_MOVE`（3 回合循环 `回放 → 回放 → 调频`，保留眩晕阶段恢复） |

### 多人反比数值对照表（以每名玩家本回合打出 3 张攻击 / 2 张技能为例，A0 开局 `1` 层收音）

| 存活人数 `N` | 每张攻击增伤 | 队均 3 攻（总张数）→ 增伤 / 回放总伤 | 每张技能基础格挡（A0） | 队均 2 技（总张数）→ 基础 / 原生联机实得格挡 | 能力牌「频蚀」（仅出牌者） |
| ---: | ---: | --- | ---: | --- | ---: |
| `1P` | `+4` | `3` 张 → `+12` / **`18`** | `+4` | `2` 张 → `8` / **`8`** | `+2`（A9+ `+3`） |
| `2P` | `+2` | `6` 张 → `+12` / **`18`** | `+2` | `4` 张 → `8` / **`16`**（×2） | `+2`（A9+ `+3`） |
| `3P` | `+1.33` | `9` 张 → `+12` / **`18`**（单张 `1,3,4,5,7,8...` 严格递增） | `+1.33` | `6` 张 → `8` / **`29`**（×3.6） | `+2`（A9+ `+3`） |
| `4P` | `+1` | `12` 张 → `+12` / **`18`** | `+1` | `8` 张 → `8` / **`38`**（×4.8） | `+2`（A9+ `+3`） |
| `8P` | `+0.5` | `24` 张 → `+12` / **`18`** | `+0.5` | `16` 张 → `8` / 按有效倍率 | `+2`（A9+ `+3`） |
| `16P` | `+0.25` | `48` 张 → `+12` / **`18`** | `+0.25` | `32` 张 → `8` / 按有效倍率 | `+2`（A9+ `+3`） |

---

## 2. 改动文件清单

### 新增文件
- [ThingsRadioStaticPower.cs](../../STS2_Things/Powers/ThingsRadioStaticPower.cs)：持久个人减益 **「频蚀 / Static Taint」**（`PowerType.Debuff` / `Counter`，对标 `ThingsLeechTaintPower` & `ThingsLamentSorrowPower`，`OnModifyDamageAdditive` 仅对 `ThingsRadioJellyfish` 的受加成攻击生效，层数变更刷新意图，最后一只水母死亡/离场自动移除）。
- [things_radio_static_power.png](../../images/powers/things_radio_static_power.png)（`256×256` RGBA，`55,476 B`）、[things_radio_static_power_packed.png](../../images/powers/things_radio_static_power_packed.png)（`64×64` RGBA，`6,694 B`）、[things_radio_static_power.tres](../../images/atlases/power_atlas.sprites/things_radio_static_power.tres)：按 `sts2-power-art` 规范生成并预乘 Lanczos 打包的原版平涂贴纸风能力图标（与 `things_radio_reception_power.png` 同系 `#2e1f34` 深梅炭外描边与双侧声波弧，绿幕抠图残留 **`0`** 像素）。

### 核心 C# 与视觉
- [ThingsRadioJellyfish.cs](../../STS2_Things/Monsters/ThingsRadioJellyfish.cs)：6 态状态机 + 动态 `SingleAttackIntent(() => CurrentPlaybackDamage / CurrentTuneAttackDamage)`、`RefreshMoveState()`、`Playback()` 与 `Tune()` 均读取 `RadioTurnCounts` 快照并复用 16 组 `playback_{m0}_{m1}` 与 `power_up` 动画；`AssetPaths` 预载 `ThingsRadioStaticPower`。
- [ThingsRadioReceptionPower.cs](../../STS2_Things/Powers/ThingsRadioReceptionPower.cs)：`RadioTurnCounts`、`ComputeInverseScaledBonus()`、`FormatPerCardRate()`、按 `NetId` 隔离的每回合三类计数（支持额外回合与中途阵亡清理）、`ExternalCombatSimulationGuard` 预览隔离、`BeforeCardPlayed` 1:1 捕获与 `AfterCardPlayed` 施加 `ThingsRadioStaticPower`、离场清理与动态悬浮提示。
- [ThingsRadioReceptionStatePower.cs](../../STS2_Things/Powers/ThingsRadioReceptionStatePower.cs)：更新联机校验和 FNV-1a 同步签名以覆盖 `(Attacks, Skills, Powers, LivingPlayers)`。
- [NRadioJellyfishVisuals.cs](../../STS2_Things/Visuals/NRadioJellyfishVisuals.cs) / [NRadioCaptureVfx.cs](../../STS2_Things/Visuals/NRadioCaptureVfx.cs)：左玻璃腔响应攻击（橙 `#e6a078`）、右玻璃腔响应技能（青 `#83d1d2`）、能力牌双腔紫光（`#c8a7e0`）脉冲，亮度随本回合张数平滑递增。

### 本地化与 IntentGraph
- [zhs/powers.json](../../STS2_Things/localization/zhs/powers.json) / [eng/powers.json](../../STS2_Things/localization/eng/powers.json)：更新 `THINGS_RADIO_RECEPTION_POWER`（含实时人数、单张反比率、本回合已出张数与加成预览）并新增 `THINGS_RADIO_STATIC_POWER`。
- [zhs/monsters.json](../../STS2_Things/localization/zhs/monsters.json) / [eng/monsters.json](../../STS2_Things/localization/eng/monsters.json)：将 32 条旧 `REPLAY_{a}_{b}` 精简为 6 条正式招式键。
- [intentgraph.json](../../STS2_Things/intentgraph.json) 及 [zhs/intentgraph.json](../../STS2_Things/localization/zhs/intentgraph.json) / [eng/intentgraph.json](../../STS2_Things/localization/eng/intentgraph.json)：更新全部 6 条条件规则（`true / a8 / a9` × Bestiary/Live），移除 2 条与 `monsters.json` 重复的旧标题键。

### 回归探针
- [DepthsStrongVariety.cs](../../tools/DepthsProbe/DepthsStrongVariety.cs) + [DepthsProbeNode.cs](../../tools/DepthsProbe/DepthsProbeNode.cs)：新增 `VerifyRadioJellyfishCardCounterMechanics()` 及 `--radio-jellyfish-only` 入口（65 项断言：1P A0/A20 无限 1:1 计数、意图实时刷新、回合初重置、`频蚀` 跨回合持久保留、`调频` 回合三类响应、击杀自动清理、4P 1:1 反比与个人 `频蚀` 隔离、`Artifact` 格挡、1P–16P 精确尺度不变性、3P 严格单调递增、256×256 & 64×64 PCK 图标解码）。
- [DepthsBalanceReview.cs](../../tools/DepthsProbe/DepthsBalanceReview.cs)：校验 1P/4P × A0/A20 渲染后的 `ThingsRadioReceptionPower` 动态提示文本（`4/1`、`4/5/1/1.25`、`2/3`、`+2`）。
- [ExtendedPartyProbe/DepthsProbeNode.cs](../../tools/ExtendedPartyProbe/DepthsProbeNode.cs)：更新 16P 联机 `RadioTurnCounts` 反比缩放回归（4 攻 → `+1`、48 攻 → `+12`）。

---

## 3. 构建与验证结果

### 双版本构建产物（未改版本号、未安装至 Steam `mods/`、未推送远端）
| 目标版本 | 文件 | 大小（Bytes） | SHA256 | 编译结果 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,469,632` | `7E54D576EBEE0FE82EAFDE9427DCBF88903FCEDF5BDB39DCF1201340FC7B40AB` | 0 警告 / 0 错误 |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,422,528` | `38068C5755269CD2BB23BAFD7F8F9A522E0E69CCD8A799F1ED3F7150B3AC496F` | 0 警告 / 0 错误 |
| 共用 PCK | `build/{v114.0,v111.1}/STS2_Things.pck` | `819,891,924` | `9199A7595C6D9AB153AE49551D031D2D7F664C2D529F6496E531E23710EEFE5A` | 完整导入打包 PASS |

### 探针验收矩阵
| 检查项 | 版本 | 结果 | 详情 |
| --- | --- | --- | --- |
| `build.ps1` 全门禁（静态 / FMOD / PCK / `BaseLibBridge` / `SavedProperty` 48 类 / `HarmonyTargetProbe` `2.0.13.0`） | `v114.0` & `v111.1` | **PASS** | 0 警告 / 0 错误，含 `things_radio_static_power` 导入与 `intentgraph.json` 校验 |
| `DepthsProbe --radio-jellyfish-only` | `v114.0` & `v111.1` | **PASS** | 双版各 **65** 项断言全绿（含图标 256×256 / 64×64 PCK 解码） |
| `DepthsProbe --balance-only` | `v114.0` | **PASS** | **8,302** 项断言全绿（112 组 1P/4P 轨迹 + 448 组 A1 参照 + 1P/4P 提示词实测） |
| `test-extended-party.ps1` | `v114.0` & `v111.1` | **PASS** | 双版各 **399** 项断言全绿（16P 兼容校验） |
| 图标目视 QA | `256 / 64 / 32 px` | **PASS** | 深/浅底与 `things_radio_reception_power` 并排核验，`0` 绿边 |

> **验证边界**：未做多机真实联机对战截图与 `Ig2LiveProbe` 渲染（已通过 `verify_project.py` 全量 `intentgraph.json` 契约与双语键校验）；`test-depths.ps1` 无参数全量入口仍受无关既有 Act 3 断言（`DepthsProbeNode.cs:311`）影响，相关回归均已通过独立开关跑通。
