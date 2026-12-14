# 第一幕「繁茂丛林」单体 Boss《闪光贾克斯树》数值与机制平衡交付（2026-12-14）

- **交付日期**：`2026-12-14`
- **目标内容**：Act 1A **繁茂丛林（`Overgrowth`）** 单体 Boss **《闪光贾克斯树 / Snapping Jaxtree》**（[`ThingsSnappingJaxtree`](../../STS2_Things/Monsters/ThingsSnappingJaxtree.cs)）
- **版本与边界**：保持 `v3.2.3`，生产 C# **100% 零 `#if`** 跨 `v115.0` / `v111.1` 双版本，未重打 `build/unified/`、未安装到 Steam `mods/`、未触碰存档与无关改动。

---

## 一、成品（Finished Artifacts）

对标 STS2 `v0.115.0` 原版第一幕繁茂丛林三大 Boss（`Vantom`、`CeremonialBeast`、`TheKin`）及同模组两位丛林 Boss（`ThingsOriginFogmog`、`ThingsScaleBeetle`），完成 `ThingsSnappingJaxtree` 的精准平衡校准、**开局全员直接施加 `1` 层脆弱**（含 `v111.1` / `v115.0` `SkipNextDurationTick` 跨版本零 `#if` 时序对齐）、T1 `1` 层虚弱补位、恐惧模式战力补齐与 >4 人联机回复人数兼容修复，并在保留全部 Spine 4.2 动画编排与 4 回合循环意图结构不变的前提下通过双版本全链路构建与回归探针验收。

![闪光贾克斯树数值平衡四联对照审计图（8T 累计输出、12T 进攻节奏与开局 1 脆弱/T2 虚弱双压制窗、14 档卡组战损模拟、A8/A9/恐惧等效生命与 4P 缩放）](../previews/snapping-jaxtree-balance-20261214.png)

### 调整前后核心数值对照（1P / 4P）

| 维度 | 调整前（V24 初版） | 调整后（2026-12-14 平衡版） | 调整依据与原版对标 |
| --- | --- | --- | --- |
| **初始生命（A0 / A8·A9 / 恐惧 A10）** | `225 / 240 / 260`（恐惧 `+20`） | **`225 / 240 / 265`**（恐惧 **`+25`**） | 维持中位血池（`OriginFogmog 220/230` .. `CeremonialBeast 252/262`），恐惧血量增量对齐 `ScaleBeetle (+25)` |
| **4P 血量（`×4.4` 截断）** | `990 / 1056 / 1144` | **`990 / 1056 / 1166`** | 稳居第一幕丛林 4P Boss 中位区间（`968–1284`） |
| **开局被动（`BeforeCombatStart`）** | 无 | **开局向所有存活玩家施加 `1` 层脆弱（`FrailPower`）** | 精准覆盖玩家 T1 应对「巨藤砸地」的格挡判定，并于敌 T1 结束时自然消散（显式 `SkipNextDurationTick = false` 抹平 `v111.1`/`v115.0` 引擎差异，且尊重玩家开局人工制品） |
| **T1 · 巨藤砸地（`VINE_SWEEP_MOVE`）** | `12 / 14` 伤害 + **`1` 脆弱**（失效减益） | **`14 / 16`** 伤害 + **`1` 虚弱（`WeakPower`）** | 根治原 `1` 脆弱在敌 T2（`0` 伤 `FRUIT_BLOOM`）结束即过期、实战全程零作用的机制缺陷；改为 `1` 虚弱精准压制玩家 T2 免费输出窗（`-25%` 伤害），伤害配合开局脆弱回调至 `14 / 16` 稳住战损对齐 |
| **T2 · 丰硕结实（`FRUIT_BLOOM_MOVE`）** | 仅 `BuffIntent`（不可震落「硕果累累」） | **保持不变（仅 `BuffIntent`）** | 完整保留原版预告节奏、V24 动画呼吸感与留能/能力部署反制深度，避免给低输出卡组叠加格挡拖死 |
| **T3 · 吸果枯萎（`CRUSH_ABSORB_MOVE`）** | 回复 `24 / 30` × 原始玩家数 + `+3 / +4` 力量 | 回复 **`24 / 28`** × **`GetEffectivePlayerCount`** + `+3 / +4` 力量 | A8+ 温和下调 `-2` 回复（4P `120 → 112`，占血上限 `10.6%`）平衡双压制窗与更高直伤；统一接入 `MultiplayerCompat.GetEffectivePlayerCount` 兼容 >4P 解限模组 |
| **T4 · 赤藤崩砸（`OVERDRIVE_SLAM_MOVE`）** | `20 / 24` 基础（首轮 `23 / 28`，次轮 `26 / 32`） | **`25 / 28`** 基础（首轮 **`28 / 32`**，次轮 **`31 / 36`**，恐惧首/次轮 **`33 / 37`**） | 维持单段 `0.82s` 地底四藤破土高潮与音效对齐，高潮爆发对齐原版 `Vantom` T3/T7（`26/30 → 28/32`） |
| **恐惧模式（`IsDread()`）战力加成** | 仅 `+20 HP`（`8T` 输出与 A9 完全相同） | **`+25 HP` + 开局 `+1` 力量**（`AfterAddedToRoom`） | 对齐同模组 `ThingsOriginFogmog` 恐惧开局 `+1` 力量范式，补齐恐惧模式实质压迫力 |
| **8T 累计输出 / DPT（A0 / A9 / 恐惧）** | `76 (9.5) / 92 (11.5) / 92 (11.5)` | **`90 (11.25) / 104 (13.0) / 108 (13.5)`** | 紧贴 `Vantom`（`98 / 112 / 116`）并预留开局脆弱、自回血与单回合峰值空间 |
| **14 档第一幕卡组模拟均战损（A0 / A9 / 恐惧）** | `7.4 / 23.2 / 28.3 HP`（仅原版 1/3～1/2） | **`21.1 / 44.7 / 57.5 HP`** | 精准落入 `Vantom`（`23.2 / 41.1 / 59.1`）与 `CeremonialBeast`（`25.5 / 40.2 / 96.7`）双基准核心带 |
| **恐惧支配（`ThingsSnappingJaxtreeDominion`）** | 第 2 回合非次级敌人回 `6` 血 + `+1` 力量 | **保持不变** | 已与 `OriginFogmogDominion`（再生 2/3）及 `ScaleBeetleDominion`（+10 放大）处于同一强度带 |

---

## 二、设计（Design Rationale & Benchmarks）

### 1. 原版与同模组第一幕「繁茂丛林」Boss 全量基准审计

直接反编译审计 `STS2-V115.0` 原版 3 位丛林 Boss 与本模组 2 位同层 Boss：

| Boss（Act 1A Overgrowth） | 1P 初始生命（A0 / A8 / 恐惧） | 4T 伤害（A0 / A9） | 8T 累计（A0 / A9 / 恐惧） | 8T DPT（A0 / A9 / 恐惧） | 核心机制税 / 恐惧加成 |
| --- | --- | --- | --- | --- | --- |
| **`Vantom`（原版）** | `173 / 183 / 183` | `45 / 52` | `98 / 112 / 116` | `12.2 / 14.0 / 14.5` | `Slippery 8/9/11`（~240–290 eHP）+ 每 4T 塞 3 张伤口；恐惧 `+2 滑溜` & `+3 力` |
| **`CeremonialBeast`（原版）** | `252 / 262 / 292` | 破前 `60 / 66`<br>T4 破 `38 / 42` | 破前 `168 / 182 / 196`<br>T4 破 `70 / 78 / 86` | 破前 `21.0 / 22.8 / 24.5`<br>T4 破 `8.8 / 9.8 / 10.8` | P1 强制 `102` 爆发破甲；P2 每 3T `Ringing` 限打 1 牌；恐惧 `+30 HP` + `Plow +3 力` + `Ritual 2` |
| **`TheKin`（原版）** | `307 / 324 / 386`（主 `190/199`） | 三活 `56 / 62` | 三活 `152 / 182 / 231` | 三活 `19.0 / 22.8 / 28.9` | 错峰多体零空窗、实时脆弱/虚弱叠进攻回合；恐惧多召第 3 名随从 |
| **`OriginFogmog`（模组）** | `220 / 230 / 250` + 复活魔眼 | 实战 `~48 / 55` | 实战 `118 / 135 / 150` | `14.8 / 16.9 / 18.8` | 10/15 格挡、双回血、2/3 晕眩、复活魔眼；恐惧本体与魔眼均开局 `+1` 力量 |
| **`ScaleBeetle`（模组）** | `200 / 210 / 235` | `25 / 31` | `77 / 93 / 101` | `9.6 / 11.6 / 12.6` | 永久缩小降玩家伤害 `15–40%`（~270–310 eHP）+ 14 格挡；恐惧 `+25 HP` + 开局 `10` 放大 + `17/17` |
| **`SnappingJaxtree`（调整前）** | `225 / 240 / 260` | `35 / 42` | `76 / 92 / 92` | `9.5 / 11.5 / 11.5` | T2/T3 连续两回合零伤害零格挡、T1 `1` 脆弱 100% 失效、恐惧无任何攻击增幅 |
| **`SnappingJaxtree`（调整后）** | **`225 / 240 / 265`** | **`42 / 48`**（恐惧 `50`） | **`90 / 104 / 108`** | **`11.25 / 13.0 / 13.5`** | **开局 `1` 脆弱**压制 T1 格挡 + T1 **`1` 虚弱**压制 T2 免费输出窗、保留 T2 纯 Buff 清晰节奏、A8+ 回血 `28` 防拖死、恐惧 `+25 HP` & 开局 `+1` 力量 |

### 2. 三项关键根因诊断与决策取舍

1. **根治 T1 `1` 脆弱的引擎时序死键并前置至开局**：核实原版 `PowerCmd.cs:148-204` 与 `FrailPower.cs:35-41`，敌方 T1 施加的 1 层减益在玩家 T2 生效并于敌方 T2 结束时自动清零，而贾克斯树 T2 为 `0` 伤害的 `FRUIT_BLOOM_MOVE`，原 T1 `1` 脆弱在常规对局中 **100% 空转**。现将 **`1` 层脆弱前置至 `BeforeCombatStart()` 战斗开局**（直接覆盖玩家 T1 抵挡「巨藤砸地」，同时在 T1 改施加 **`1` 层虚弱** 覆盖玩家 T2 输出窗），并显式对首次施加的脆弱设 `applied.SkipNextDurationTick = false` 抹平 `v111.1`（`PowerCmd.cs:148` 未判 `CurrentSide == Enemy`）与 `v115.0` 的跨版本减益衰减差异，确保双版本开局 1 脆弱均严格在敌 T1 结束时消散。
2. **为何保持 T2 `FRUIT_BLOOM_MOVE` 为纯 `BuffIntent` 而非额外加格挡**：在 14 档第一幕卡组扫频模拟中发现，若同时叠加「开局脆弱/T1 虚弱 + T2 格挡（10–15）+ T3 回复（24–30）」，有效生命回复过快，会把弱/中档第一幕卡组拖入 T14–T20 的高力量死循环（A9 平均战损飙至 `66+ HP` 远超原版）。保持 T2 纯净 `BuffIntent`、A8+ 回复温和收敛 `30 → 28` 并将 T1 基础伤害回调至 `14 / 16` 后，14 档卡组均战损（`21.1 / 44.7 / 57.5`）与平均击杀回合（`T10.2 / T11.6 / T12.6`）与原版 `Vantom`（`23.2 / 41.1 / 59.1`，`T10.1 / T11.3 / T12.4`）几乎完全重合。
3. **补齐恐惧模式与 >4P 联机契约**：补齐 `AfterAddedToRoom()` 在 `IsDread()` 下开局施加 `+1` 力量（`DreadStartStrength = 1`）与 `+25` 生命，并将 `CrushHealAmount` 由原始 `CombatState?.Players.Count` 改为 `MultiplayerCompat.GetEffectivePlayerCount(CombatState)`（1–4 人与原逻辑 100% 一致，5+ 人自动兼容主流联机解限模组）。

---

## 三、衍生物（Derivatives & Code/Contract Changes）

### 修改文件清单
- [`STS2_Things/Monsters/ThingsSnappingJaxtree.cs`](../../STS2_Things/Monsters/ThingsSnappingJaxtree.cs)：更新常量（`DreadBonusHp = 25`、`DreadStartStrength = 1`、`OpeningFrailAmount = 1`、`BaseVineSweepDamage = 14`、`DeadlyVineSweepDamage = 16`、`VineSweepWeakAmount = 1`、`ToughCrushHeal = 28`、`BaseOverdriveSlamDamage = 25`、`DeadlyOverdriveSlamDamage = 28`），新增 `BeforeCombatStart()` 向全员施加 `1` 层 `FrailPower` 并零 `#if` 显式对齐 `SkipNextDurationTick = false`，T1 改施加 `WeakPower` 并在 `AssetPaths` 同时声明 `WeakPower` 与 `FrailPower` 图标，`CrushHealAmount` 改用 `MultiplayerCompat.GetEffectivePlayerCount`，新增 `AfterAddedToRoom()` 恐惧开局 `+1` 力量。
- [`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json)：更新 `ThingsSnappingJaxtree` 三档（A0 / A8 / A9）T1 减益芯片 `FRAIL_POWER → WEAK_POWER`，A8/A9 T3 回复文本 `30 → 28`。
- [`STS2_Things/localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json) & [`STS2_Things/localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json)：同步 `things.snapping_jaxtree.note_{a0,a8,a9}` 中的「开局施加 1 脆弱 / Start: 1 Frail to all players」、`28` 回复与 `25(+力量)` / `28(+力量)` 数值描述（`powers.json` 静态基值仍为 A0 `24` / `3`，战斗动态值经 `ThingsRipeJaxfruitPower.RefreshDisplay()` 实时绑定无需改动）。
- [`tools/CaveGodProbe/SnappingJaxtreeActionRegression.cs`](../../tools/CaveGodProbe/SnappingJaxtreeActionRegression.cs)：按真实引擎顺序对齐 `AfterAddedToRoom → BeforeCombatStart`，同步 Suite 1–3 全数值断言，新增开局全员（1P/2P/4P）`1` 层 `FrailPower` 于玩家 T1 生效、敌 T1 后清零且次轮 T5 不重复触发、T1 `WeakPower` 于玩家 T2 生效且敌 T2 后清零断言，并新增 `v115.0` **Suite 4 恐惧模式 A10 实测套件**（`MaxHp == 265`、开局 `+1` 力量 + 玩家 `1` 脆弱、T1 `17`、T3 `+28` 回复与力量 `1 → 5`、T4 `33`）。

### 全链路构建与验证收据
- **静态与本地化审计**：
  - `python scripts/verify_project.py`：**`STS2_Things source audit: PASS`**
  - `sts2_localization_audit`：`intentgraph.json`（`446` 键）**`valid=true, issue_count=0`**；`powers.json`（`468` 键）**`valid=true, issue_count=0`**
- **双版本 Release 构建与共享 PCK 校验**：
  - `v115.0` Release 构建 + 共享 PCK 导出：`STS2_Things.dll`（`7924224` bytes, `SHA256 33A446BBDDF20B8D87CE9EABF150F4B4055A6F3D3DD83EE766721E1590174574`，`0` 警告 `0` 错误）、共享 `STS2_Things.pck`（`696027004` bytes, `SHA256 B6CCB8E297F6CF7F864255C6377A090939F4498270AFA6EA2C97D96E9B7C7048`）；`PCK runtime asset contract PASS`、`Source Audit PASS`、`FMOD Audit PASS`、`BaseLibBridge 0w/0e`、`Merchant bargain presence PASS`、`SavedProperty (48 types) PASS`、`Harmony target probe: PASS (3.2.3.0)`；PCK 字节校验确认新双语 `开局施加 1 脆弱` / `Start: 1 Frail to all players` 与 `25/28` 已入包。
  - `v111.1` Release 构建：`STS2_Things.dll`（`7874048` bytes, `SHA256 FC3AA7057A3CD3F8648A2C0167BBAE9D510F26D63C525E9EEDDAA418EEB28F77`，`0` 警告 `0` 错误），复验同份共享 `STS2_Things.pck` 与 `Source / FMOD / BaseLibBridge / Merchant bargain / SavedProperty (48 types) / Harmony (3.2.3.0)` 全部 `PASS`。
- **双版本原生无头回归探针**：
  - `scripts/test-snapping-jaxtree.ps1 -TargetVersion v115.0`：**`ThingsSnappingJaxtree action regression: PASS (169 checks)`**（`0` 警告 `0` 错误）
  - `scripts/test-snapping-jaxtree.ps1 -TargetVersion v111.1`：**`ThingsSnappingJaxtree action regression: PASS (160 checks)`**（`0` 警告 `0` 错误）

---

## 四、动效 GIF 说明（Animation & Visual Preservation）

本次平衡调整**未修改任何 Spine 4.2 骨骼、贴图图集、事件时间轴或地底四藤 VFX 逻辑**，`snapping_jaxtree.{spjson,spatlas,atlas,png,_skel_data.tres}` 及 T1（`attack_vine` `1.35s` @ `0.62s`）、T2（`fruit_bloom` `1.30s` @ `0.56s`）、T3（`crush_absorb` `2.10s`）、T4（`attack_heavy_slam` `1.70s` @ `0.48s / 0.82s`）全套演出保持原样无回归；实时待机与 4 回合完整动效展示沿用 V24 归档 [`snapping-jaxtree-overgrowth-boss-20261213.md`](snapping-jaxtree-overgrowth-boss-20261213.md) 中的 [`jaxtree_idles_realtime.gif`](../previews/snapping-jaxtree-20261213/jaxtree_idles_realtime.gif) 与 [`jaxtree_showcase.gif`](../previews/snapping-jaxtree-20261213/jaxtree_showcase.gif)。
