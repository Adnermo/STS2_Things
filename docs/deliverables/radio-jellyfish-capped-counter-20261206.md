# 收音水母（Receiver Jellyfish）固定计数上限与调频扩容改造交付 · 2026-12-06

> 前序重做记录：[radio-jellyfish-card-counter-rework-20261205.md](radio-jellyfish-card-counter-rework-20261205.md)

## 一、成品（Finished Artifacts）

### 1.1 改动文件清单
- [ThingsRadioJellyfish.cs](../../STS2_Things/Monsters/ThingsRadioJellyfish.cs)：
  - 新增 `InitialCardLimit = 2`、`TuneCardLimitGain = 1`、`AscensionPlaybackDamage = 10`、`AscensionTuneBlock = 14` 与只读属性 `CurrentCardLimit`。
  - 移除 `ReceptionBonus` 平摊 `+2/层` 成长：`PlaybackBaseDamage` 固定为 `8 / A9+ 10`（保留同日 `15:31` 并发二层削弱会话写入的 HP `136 / A8+ 152` 与开局回放基础伤 `6+2=8 / 8+2=10` 口径），`TuneBaseBlock` 固定为 `10 / A8+ 14`。
  - 移除 `BaseStaticTaintPerPower`、`StaticTaintPerPower` 与 `AssetPaths` 中的 `ThingsRadioStaticPower` 图标预载；`Playback()` 终结特效条件精简为 `snapshot.Attacks > 0`。
  - `BeforeCombatStart()` 改为施加 **`InitialCardLimit = 2`** 层 `ThingsRadioReceptionPower`；`Tune()` 改为施加 **`TuneCardLimitGain = 1`** 层（仅提升每回合计数上限 `2 → 3 → 4 → …`）。
- [ThingsRadioReceptionPower.cs](../../STS2_Things/Powers/ThingsRadioReceptionPower.cs)：
  - 移除 `BonusPerStack` 与 `ReplayBonus`；新增 `CardLimit => Math.Max(0, Amount)`、`RadioTurnCounts.Total` 与 `PlayerCounts.Total`。
  - **仅计数攻击与技能牌**：`BeforeCardPlayed()` 将过滤条件收紧为 `CardType.Attack or CardType.Skill`，移除 `CardType.Power` 分支、`PendingPowerActors` 与 `AfterCardPlayed()`；**能力牌完全忽略**（不占 `CardLimit` 槽位、不推进 `Revision`、不播收音 VFX / 闪烁、不再施加 `ThingsRadioStaticPower` 频蚀）。
  - 对每名玩家独立校验 `entry.Total >= CardLimit`：满额后直接早退停计。
  - 从 `ExtraHoverTips` 移除 `ThingsRadioStaticPower`；`CanonicalVars` / `Refresh()` 更新为 `CardLimit`、`TuneGain`、`CapturedCount`、`TeamCardLimit`、`Attack*`、`Skill*`、`LivingPlayers`（移除 `BonusPerStack` / `ReplayBonus` / `StaticPerPower` / `PowerCount`；全端对称，零联机不同步风险）。
  - `AfterRemoved()` 保留防御性 `ThingsRadioStaticPower` 清理循环，[ThingsRadioStaticPower.cs](../../STS2_Things/Powers/ThingsRadioStaticPower.cs) 类与图标暂保留不触发以兼容旧战斗中存档。
- [zhs/powers.json](../../STS2_Things/localization/zhs/powers.json) / [eng/powers.json](../../STS2_Things/localization/eng/powers.json)：更新 `THINGS_RADIO_RECEPTION_POWER`（`description`、`smartDescription`、`attackDescription`、`skillDescription`），明确为仅计攻击或技能牌、展示每人上限 `CardLimit`、本回合 `CapturedCount/TeamCardLimit` 与 `调频 +TuneGain`，不再提及能力牌与「频蚀」。
- [zhs/intentgraph.json](../../STS2_Things/localization/zhs/intentgraph.json) / [eng/intentgraph.json](../../STS2_Things/localization/eng/intentgraph.json)：更新 `things.radio.{echo_a0,echo_a9,note_a0,note_a8,note_a9}`（`8+ / 10+`、开局 `2` 层上限、仅计攻/技且不计能力牌、固定基础伤/盾）。`STS2_Things/intentgraph.json` 6 条覆写规则已核验均为 `value: 1` 与动态表达式，无需修改。
- 回归探针：[DepthsStrongVariety.cs](../../tools/DepthsProbe/DepthsStrongVariety.cs)、[DepthsBalanceReview.cs](../../tools/DepthsProbe/DepthsBalanceReview.cs)、[ExtendedPartyProbe/DepthsProbeNode.cs](../../tools/ExtendedPartyProbe/DepthsProbeNode.cs)。

### 1.2 双版本隔离构建产物（未改动版本 `3.0.0`，未安装至 Steam `mods/`，未推送）

| 目标版本 | 文件 | 大小 (Bytes) | SHA-256 |
| --- | --- | ---: | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,021,568` | `47CCFC202148EEFB81E74CA62DC2801FAA97922337CCF6A399A5FB3D3FC9B6A7` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `A57C3BD95555244F7F404BE905186D9D998E2A1F6A67973922BBAFFEE475694B` |
| `v114.0` | `build/v114.0/STS2_Things.pck`（共用） | `691,892,860` | `AC3C0C4068EC9178D10EF68F5FC29BEA148031D5BF305D792C4DDDD1A215BC28` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,972,928` | `2F9AA512EDC7BDC85FF346536F69C7A244951D6B13FB9CE589BE2971052C7408` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` |
| `v111.1` | `build/v111.1/STS2_Things.pck`（共用） | `691,892,860` | `AC3C0C4068EC9178D10EF68F5FC29BEA148031D5BF305D792C4DDDD1A215BC28` |

---

## 二、设计（Design & Specs）

按用户确认的规则（含追改「不再计能力牌」），将收音水母由「无限 1:1 全计 + 每层 `+2` 基础值成长」改为「仅计攻/技固定张数上限 + `调频` 仅提高计数量」：

| 维度 | 改动前 | 改动后 |
| --- | --- | --- |
| **`收音` 层数语义** | 强化次数（开局 `1` 层，每层 `+2` 基础回放伤 & 调频基础盾） | **每名玩家每回合可计数的攻/技张数上限 `X`**（开局 **`2`** 层，直接显示在能力图标上） |
| **计数范围与上限** | 无上限，每回合计数全部攻/技/能力牌 | 每名玩家每回合**独立合计前 `X` 张攻击或技能牌**（忽略能力/状态/诅咒、非首张连锁与复制牌）；满 `X` 张后停止计数、不播收音 VFX、不闪烁 |
| **能力牌处理** | 对出牌者施加 `2 / A9+ 3` 层持久「频蚀」 | **完全忽略**：不占 `X` 张上限、不触发任何效果、`HoverTip` 不再展示「频蚀」（`ThingsRadioStaticPower` 类与图标休眠保留以兼容旧战斗存档） |
| **`调频` 强化效果** | `+1` 层（基础回放伤 `+2`、调频基础盾 `+2`） | **`+1` 层（`2 → 3 → 4 → …`），完全移除 `+2` 基础伤/盾成长** |
| **固定基础数值** | `回放` `6/8 + 2×层`（原 `8/10 + 2×层`）；`调频` `8/12 + 2×层` | `回放` 固定 **`8 / A9+ 10`**（若需回调至 `10 / A9+ 12` 仅需改 2 个常量）；`调频` 固定 **`10 / A8+ 14`**；HP `136 / A8+ 152` |
| **单张增幅与联机** | 攻 `+4/N`、技 `+4(A8+ 5)/N` | 保持不变；`N` 人联机每人独立 `X` 张（全队上限 `N×X`），经 `1/N` 反比后全攻/全技上限在 `1P–32P` 严格一致 |

### 单人（1P）循环峰值参考（`A0 / A9+`，全攻 vs 混合）

| 阶段 | 上限 `X` | `回放` 基础伤 | 全打攻击上限（`+4×X`） | `1` 攻其余技 |
| --- | :-: | :-: | :-: | :-: |
| T1–T3（开局） | **2** | `8 / 10` | **`16 / 18`** | `12 / 14` 伤 + `4 / 5` 盾 |
| T4–T6（1 次调频后） | **3** | `8 / 10` | **`20 / 22`** | `12 / 14` 伤 + `8 / 10` 盾 |
| T7–T9（2 次调频后） | **4** | `8 / 10` | **`24 / 26`** | `12 / 14` 伤 + `12 / 15` 盾 |

---

## 三、衍生物与验证（Derivatives & Verification）

- **复用既有资产**：沿用 `things_radio_reception_power` 图标、Spine 16 组 `playback_{m0}_{m1}` / `power_up` 动画与双玻璃腔灯光（左橙攻击 / 右青技能），`things_radio_static_power` 图标暂随休眠类保留；未新增贴图或着色器衍生物。
- **验收矩阵（全绿，`0` 警告 `0` 错误）**：

| 检查项 | 版本 | 结果 | `stderr` | 摘要 |
| --- | --- | --- | --- | --- |
| `scripts/build.ps1`（含新 PCK） | `v114.0` | **PASS** | — | `0w/0e`；`verify_project.py` / FMOD / PCK 资产合同 / `BaseLibBridge` / `SavedProperty`（47 类）/ `Harmony target probe`（`3.0.0.0`）全绿 |
| `scripts/build.ps1 -ReusePck` | `v111.1` | **PASS** | — | `0w/0e`；上述全部门禁绿灯 |
| `DepthsProbe --radio-jellyfish-only` | `v114.0` | **PASS** | `0 B` | **92 断言**（`0w/0e`；A0/A20 空槽先打能力牌不占槽/不推进 `Revision`/不加频蚀、前 2 张攻/技计满、超限停计、T2 夹打能力牌跳过、T3 调频忽略能力牌且 `2→3` 不涨基础伤/盾、T4 新上限 3 张、旧存档遗留频蚀击杀清理、4P 各自独立 2 张上限且全员无频蚀、1P–16P 反比不变性、3P 单调递增、PCK 图标解码） |
| `DepthsProbe --radio-jellyfish-only` | `v111.1` | **PASS** | `0 B` | **92 断言**（`0w/0e`；运行时 `Entries: 2169`，`Hash: 259608082`） |
| `DepthsProbe --balance-only` | `v114.0` | **PASS** | `0 B` | **8,329 断言**（含新版 PCK 中 1P/4P × A0/A20 渲染后的 `收音` 动态提示词及**无「频蚀 / Static Taint」悬浮提示校验**、112 组原生轨迹与 448 组 Act 1 精英参照） |
| `scripts/test-extended-party.ps1` | `v114.0` & `v111.1` | **PASS** | — | 双版各 **404 断言**（`0w/0e`；含 `16P` 开局上限 `32` 攻 → `+8`、调频后 `48` 攻 → `+12`） |

- **未执行项**：`v111.1` 侧 `--balance-only` 全量轨迹、Steam 客户端实局手玩与真实多机联机、`dist/` 统一包重打与 Steam `mods/` 覆盖安装。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮改造仅涉及收音水母计数上限逻辑、能力牌过滤、双语文本与回归探针，未修改 Spine 骨骼关键帧、贴图、着色器或 VFX 粒子定义；能力牌及满额后的牌均自动跳过 `NRadioCaptureVfx` 与双腔脉冲，无需新录动画 GIF。
