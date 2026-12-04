# 第二幕「深处（The Depths）」多人联机（1P–4P & 5P+）数值缩放平衡调优交付

- **日期**：2026-12-04
- **版本基线**：`STS2_Things v2.0.13`（未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本同步构建与验证
- **起源反馈**：玩家反馈新版二幕「深处」在 3–4 人联机下水温过高，包括但不限于水蛭的寄生、蝾螈的回流、诡笑的力量，敌怪获取力量的速度为单人的数倍（“每个怪都是觉醒者”）。
- **交付范围**：对 `ThingsDepths.cs` 全部 **23 组遭遇战**（6 弱敌 / 10 常规 / 4 精英 / 3 Boss）执行 1P–4P 与 5P+ 联机缩放全量审计，对齐原版 `v0.114.0` 联机规范完成 7 项精确调优、新增个人减益能力 **「血蚀 / Blood Taint」（`ThingsLeechTaintPower`）**、同步中英本地化、补充 4P/16P 回归断言并完成双版本 16 次探针全绿验收（未安装至玩家 Steam `mods/` 目录，未推送工坊／GitHub／R2）。

---

## 一、成品（Finished Artifacts）

### 1.1 多人联机调优前后可视化总览

![STS2_Things 二幕「深处」多人联机数值缩放调优对照](../previews/depths-multiplayer-balance-20261204.png)

### 1.2 核心新增与修改文件清单

| 类别 | 文件路径 | 修改摘要 |
| --- | --- | --- |
| **新增能力（C#）** | [`ThingsLeechTaintPower.cs`](../../STS2_Things/Powers/ThingsLeechTaintPower.cs) | 新增 `PowerType.Debuff` / `Counter` 个人减益 **「血蚀 / Blood Taint」**：持有者受到任意存活 `ThingsSanguineLeech` 的受加成攻击时，每击额外受到 `Amount` 点伤害；层数变化时实时刷新水蛭意图；最后一只存活 `ThingsSanguineLeech` 死亡或离场后自动清除 |
| **新增图标资源** | [`things_leech_taint_power.png`](../../images/powers/things_leech_taint_power.png)、[`things_leech_taint_power_packed.png`](../../images/powers/things_leech_taint_power_packed.png)、[`things_leech_taint_power.tres`](../../images/atlases/power_atlas.sprites/things_leech_taint_power.tres) | 复用原版风格手绘深红水蛭贴纸图标（原为隐藏被动 `things_leech_infestation_power` 未展示素材，256×256 + 64×64 打包纹理及 `AtlasTexture`，已由 Godot 4.5.1 自动生成 `.import` 并打入 PCK） |
| **寄生状态牌** | [`ThingsLeechParasite.cs`](../../STS2_Things/Cards/ThingsLeechParasite.cs) | 回合末留在手牌时：无存活 `ThingsSanguineLeech` 直接早退；保留给全体存活水蛭 `+2` `RegenPower`（联机首次施加已做逆缩放防二次放大，5P+ 每轮限 4 次）；**移除全局 `StrengthPower`**，改为仅对持有者施加 **`+2` 层 `ThingsLeechTaintPower`**；补齐 `using MegaCrit.Sts2.Core.Combat;` |
| **吸血血蛭** | [`ThingsSanguineLeech.cs`](../../STS2_Things/Monsters/ThingsSanguineLeech.cs) | 将 `ModelDb.Power<ThingsLeechTaintPower>().ResolvedBigIconPath` 加入 `AssetPaths`（`ThingsLeechMother` 已自动串联） |
| **水蛭再寄生** | [`ThingsLeechInfestationPower.cs`](../../STS2_Things/Powers/ThingsLeechInfestationPower.cs) | 将多数消耗再寄生门槛 `Math.Max(2, (alivePlayers + 1) / 2)`（或场上已无绑定副本）从 `5P+` 下放至 **`2P+`**，防止单名队友提前消耗导致其余队友被刷满重复寄生；`AfterRemoved` 补充最后一只水蛭离场时清理全体玩家 `ThingsLeechTaintPower` |
| **逆流蝾螈** | [`ThingsReverseCurrentPower.cs`](../../STS2_Things/Powers/ThingsReverseCurrentPower.cs) | 移除旧 `MaxExtendedStrengthTriggersPerRound = 4`，改为阶梯式全队每回合上限：`1P` 维持每次打出回流 `+2` (A0) / `+3` (A9+) 力量；**`2P+`（2P–4P 及 5P+）每次打出 `+1` 力量，全队每回合上限 `Amount`（`2` A0 / `3` A9+）**；未打出 `Unpowered` 格挡维持原样 |
| **人面塔·诡笑面** | [`ThingsMockeryEchoPower.cs`](../../STS2_Things/Powers/ThingsMockeryEchoPower.cs) | 维持 `1P–4P` 每回合全员 `+2` 力量上限，并将 `5P+` 上限 `MaxStrengthTriggersPerRoundExtended` 从 `4` 收紧至 **`2`**（全人数统一 `+2`/回合） |
| **收音水母** | [`ThingsRadioReceptionPower.cs`](../../STS2_Things/Powers/ThingsRadioReceptionPower.cs) | 新增 `AttackThreshold` 动态变量并在 `Refresh()` 同步；将 `3P–4P` 攻击回音触发门槛从 `1` 提升至 **`2`**（`1P→1, 2P→1, 3P→2, 4P→2, 5P+→max(2, (alive+3)/4)`） |
| **馋嘴洞胃** | [`ThingsCaveMaw.cs`](../../STS2_Things/Monsters/ThingsCaveMaw.cs) | 联机力量改为 `min(ceil(consumed / rawPlayers), StrengthPerMeal)`（1P 不变）；将 `2P–4P` 吞食 `Unpowered` 格挡上限对齐至 `rawPlayers * DebrisCount * BlockPerCard` |
| **菌根双生子** | [`MycorrhizalTwin.cs`](../../STS2_Things/Monsters/MycorrhizalTwin.cs) | 联机首次施加 `PlatingPower` 时，由原版 `2P - 1`（4P 达 `7×`、全衰减累计 `10.7×–11.0×`）逆缩放校准至 `floor(plating * P * M)`（二幕 4P `4.8×`：`2→9`、`3→14`，累计 `5.0×–5.3×`） |
| **刮甲石蚓** | [`ThingsScalePeeler.cs`](../../STS2_Things/Monsters/ThingsScalePeeler.cs)、[`ThingsArmorSiphonPower.cs`](../../STS2_Things/Powers/ThingsArmorSiphonPower.cs) | `PlatedSlamDivisor` 在 `effPlayers >= 3` 时按 `effPlayers * actFactor` 缩放（`1P→1, 2P→2, 3P→3.6, 4P→4.8`），消除 3P/4P 自盾重击 `+2/+4` 漂移；`5P+` 吸盾总格挡在 `effectivePlayers < rawPlayers` 时按 `effectivePlayers / rawPlayers` 归一化 |
| **中英本地化** | [`zhs/cards.json`](../../STS2_Things/localization/zhs/cards.json)、[`eng/cards.json`](../../STS2_Things/localization/eng/cards.json)、[`zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json)、[`eng/powers.json`](../../STS2_Things/localization/eng/powers.json) | 同步 `THINGS_LEECH_PARASITE`、`THINGS_LEECH_TAINT_POWER`（新增）、`THINGS_REVERSE_CURRENT_POWER`、`THINGS_CAVE_MAW_APPETITE_POWER`、`THINGS_RADIO_RECEPTION_POWER.attackDescription` 中英双语静态与动态 SmartFormat 描述 |
| **回归探针（6 个）** | [`SanguineLeechProbeNode.cs`](../../tools/SanguineLeechProbe/SanguineLeechProbeNode.cs)、[`LeechMotherProbeNode.cs`](../../tools/LeechMotherProbe/LeechMotherProbeNode.cs)、[`WaterSpongeVisualProbe.cs`](../../tools/WaterSpongeProbe/WaterSpongeVisualProbe.cs)、[`MycorrhizalTwinsProbeNode.cs`](../../tools/MycorrhizalTwinsProbe/MycorrhizalTwinsProbeNode.cs)、[`ScalePeelerProbeNode.cs`](../../tools/ScalePeelerProbe/ScalePeelerProbeNode.cs)、[`DepthsStrongVariety.cs`](../../tools/DepthsProbe/DepthsStrongVariety.cs)、[`ExtendedPartyProbe/DepthsProbeNode.cs`](../../tools/ExtendedPartyProbe/DepthsProbeNode.cs) | 全面覆盖个人「血蚀」增伤隔离与击杀清理、4P 多数再寄生门槛、4P 逆流阶梯上限、4P 水母 2 人攻频门槛、4P 洞胃部分清理与额外状态牌格挡封顶、4P 双生子镀层 `9/14`、4P A20 石蚓自盾重击 `28` 与 16P 诡笑 `+2` 上限 |
| **构建解阻（无关文件）** | [`NSunAndMoonArchiveBanner.cs`](../../STS2_Things/Visuals/NSunAndMoonArchiveBanner.cs#L1240) | 仅将并存修改中阻断 `verify_project.py` 的 1 处裸 `catch` 改为 `catch (Exception)`，零逻辑改动 |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam）

| 目标版本 | 文件 | 大小 (Bytes) | SHA-256 |
| --- | --- | ---: | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,017,024` | `9BB8CB70277FA77F3080E435B6050E5414B736DFC30A76C35ACADAAEB87C755D` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `298` | `3CC39D1DC189EA53E4B3188439D1F0C930924ABF506FF13377D11E27D382B52C` |
| `v114.0` | `build/v114.0/STS2_Things.pck` | `790,159,168` | `499985672480C42AE496B46528A0A591D815FD8F1B0168B3578E4C9C4E9325FC` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `5,969,920` | `6B3AEC42466390523101098470DEBA91AC43332E3693F0BD33E46857F84F4C74` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `298` | `8F8F9A1604A262C504979D281C3FA3E9472808EAF1F82CEDE187661C5C733854` |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `790,159,168` | `499985672480C42AE496B46528A0A591D815FD8F1B0168B3578E4C9C4E9325FC` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `D9B31EFDAB4D1AABB3F51F8831B7AF1855369A7173FBB8BCC32F4CD5EA20407B` |

---

## 二、设计（Design & Specs）

### 2.1 原版 STS2 `v0.114.0` 多人缩放基线与根因诊断

对照原版 `v0.114.0` 源码（`MultiplayerScalingModel.cs`、`PowerCmd.cs` 及全部第二幕 `Hive` 遭遇战）：

1. **第二幕人数倍率 `M = 1.2`**：敌怪生命值 `hp * P * 1.2`（2P `2.4×` / 3P `3.6×` / 4P `4.8×`）；`ValueProp.Move` 格挡 `2P 2.0×` / `3P 3.6×` / `4P 4.8×`；`ValueProp.Unpowered` 格挡不缩放；敌怪攻击默认全体命中。
2. **力量成长 100% 恒定 `1×`**：原版第二幕所有敌人（以及全游戏移除 `Angry` / `Curiosity` / `BeatOfDeath` / `TimeWarp` 后）在 1P 与 4P 下的力量获取速度完全相同；18 张原版状态牌中 **0 张**会直接强化敌怪，所有惩罚机制（如 `TaintedPower` / `WitheringPresence` / `PersonalHive`）均只作用于持有者或出牌者本人。
3. **`PlatingPower` 首次施加 `(2P - 1)` 陷阱**：`PowerCmd.Apply` 仅在首次施加时缩放 `ShouldScaleInMultiplayer => true` 的能力，其中 `PlatingPower` 层数为 `2P - 1`（4P 达 `7×`）且每回合 `-P`，导致高基础层数在全衰减周期内产出 **`10.7×–11.0×`** 累计格挡（远超 4P 的 `4.8×` 团队输出锚点）。
4. **模组根因**：`MultiplayerCompat.IsExtendedParty` 仅针对 `raw > 4`（`5P+`）生效，使标准联机 **`2P–4P` 处于完全无上限状态**，甚至出现 4P 吸血血蛭单回合 `+24` 力量反而比 16P（限 4 次 `+8`）高出 3 倍的倒挂。

### 2.2 7 项调优精确 Before → After 数值对照

| 怪物 / 机制 | 调优前（Before） | 调优后（After） | 1P 影响 | 4P / 16P 效果 |
| --- | --- | --- | --- | --- |
| **吸血血蛭 / 水蛭母体产子** (`ThingsLeechParasite` + `ThingsLeechInfestationPower`) | 留牌全体水蛭 `+2` 再生 + **`+2` 全局力量**（3 只全留：1P `+6`, 4P **`+24`**, 16P `+8`）；`2P–4P` 任意 1 人消耗即触发全体再寄生 | 保留 `+2` 再生（逆缩放防 `P²`）；**全局力量改为 `0`**，仅给持有者 **`+2` 个人「血蚀」**（水蛭每击额外 `+1/层`，全部水蛭死亡清除）；`2P+` 需 `max(2, ceil(alive/2))` 人消耗（或无剩余绑定牌）才触发再寄生 | 单回合增伤 `+6/hit` 与原版数学完全等价 | 4P 每人仅因自己留牌承伤（`+24 → +6` 个人），队友清牌不再互相连坐 |
| **逆流蝾螈** (`ThingsReverseCurrentPower`) | 每次打出回流 `+2`(A0) / `+3`(A9+) 力量（4P 最高 `+8/+12`，5P+ 限 4 次 `+8/+12`） | `1P` 维持 `+2/+3`；**`2P+` 每次打出 `+1` 力量，全队每回合上限 `Amount`（`2` A0 / `3` A9+）** | 零改动 | 4P A9+ 单回合上限 **`+12 → +3`**（2P 两人全打为 `+2`） |
| **人面塔·诡笑面** (`ThingsMockeryEchoPower`) | `1P–4P` 上限 `+2`/回合（已在前序人面塔平衡落地），`5P+` 上限 `+4`/回合 | **全人数统一上限 `+2`/回合**（`MaxStrengthTriggersPerRoundExtended: 4 → 2`） | 零改动 | 5P+（如 16P）单回合上限 **`+4 → +2`** |
| **收音水母** (`ThingsRadioReceptionPower`) | `1P–4P` 每拍只要 `1` 人打攻击即触发攻击回音（4P 仅需 25% 队伍） | `1P–2P` 门槛 `1`；**`3P–4P` 门槛 `2`**；`5P+` `max(2, (alive+3)/4)` | 零改动 | 4P 需至少 2 名玩家（50%）同拍出攻才触发额外群攻 |
| **馋嘴洞胃** (`ThingsCaveMaw`) | 联机按总消耗状态牌直接加力（4P 残余 3/8 碎屑即 `+3` 力量）；`2P–4P` 无格挡上限 | 联机力量 **`min(ceil(consumed / rawPlayers), StrengthPerMeal)`**；`2P–4P` 吞食 `Unpowered` 格挡上限对齐 `rawPlayers * DebrisCount * BlockPerCard` | 零改动 | 4P 残余 3/8 碎屑 **`+3 → +1` 力量**；额外状态牌不再无限堆盾 |
| **菌根双生子** (`MycorrhizalTwin`) | 原版镀层 `2P - 1`（4P 枯萎 `14` 累计 `32` = `10.7×`；健壮 `21` 累计 `66` = `11.0×`） | 联机首次施加逆缩放至 **`floor(plating * P * M)`**（4P 枯萎 **`9`** 累计 **`15` = `5.0×`**；健壮 **`14`** 累计 **`32` = `5.3×`**） | 零改动 | 累计格挡回落至 4P `4.8×` 耐久锚点附近 |
| **刮甲石蚓** (`ThingsScalePeeler` + `ThingsArmorSiphonPower`) | `PlatedSlam` 仅除以 `effPlayers`（4P A20 自盾 `86` → `+22` 附伤 = `32` 总伤，偏高 `+4`）；`5P+` 吸盾未归一化 | `effPlayers >= 3` 时除以 **`effPlayers * actFactor`**（4P `4.8` → `+18` 附伤 = **`28`** 总伤）；`5P+` 吸盾按 `effectivePlayers / rawPlayers` 归一化 | 零改动 | 3P/4P 消除 `+2/+4` 自盾重击漂移；5P+ 吸盾不再膨胀 |

### 2.3 第二幕「深处」全部 23 组遭遇战联机审计总表

| 池类型 | 遭遇战类名 (`ThingsDepths.cs`) | 涉及怪物 | 联机审计结论 |
| --- | --- | --- | --- |
| 弱敌 (1/6) | `ThingsLanternFishWeak` | 灯笼鱼 | 安全（无人数叠加力量/异常格挡，维持原样） |
| 弱敌 (2/6) | `ThingsSanguineLeechWeak` | 吸血血蛭 ×2 | **已调优**（个人「血蚀」替代全局力量 + 2P+ 多数再寄生） |
| 弱敌 (3/6) | `ThingsCaveMawWeak` | 馋嘴洞胃 | **已调优**（人均向上取整力量 + 2P–4P 格挡封顶） |
| 弱敌 (4/6) | `ThingsFleetingEchoWeak` | 瞬逝回声 | 安全（维持原样） |
| 弱敌 (5/6) | `ThingsSnailTrioWeak` | 岩蜗 / 晶蜗 / 史莱姆蜗 | 安全（各自原生 `Move` 格挡与单人芯片奖励，维持原样） |
| 弱敌 (6/6) | `ThingsScalePeelerWeak` | 刮甲石蚓 | **已调优**（3P+ 重击除数对齐 `P×M` + 5P+ 吸盾归一化） |
| 常规 (1/10) | `ThingsLanternFishEncounter` | 灯笼鱼 | 安全（维持原样） |
| 常规 (2/10) | `ThingsSanguineLeechEncounter` | 吸血血蛭 ×3 | **已调优**（同上，4P 全留 `+24 → +6` 个人） |
| 常规 (3/10) | `ThingsLeechMotherEncounter` | 水蛭母体 + 产子血蛭 ×2 | **已调优**（产子继承血蚀与 2P+ 多数再寄生；母体沉眠镀层遇袭即清） |
| 常规 (4/10) | `ThingsSilkMothTrio` | 丝蛾 / 大丝蛾 | 安全（维持原样） |
| 常规 (5/10) | `ThingsChromaticSlimeWeak` | 炫彩史莱姆（分裂链） | 安全（维持原样） |
| 常规 (6/10) | `ThingsSpongeLeechEncounter` | 吸水海绵 + 吸血血蛭 | **已调优**（海绵安全；血蛭适用血蚀与多数再寄生） |
| 常规 (7/10) | `ThingsLanternSpongeEncounter` | 灯笼鱼 + 吸水海绵 | 安全（维持原样） |
| 常规 (8/10) | `ThingsSilkSnailEncounter` | 丝蛾 + 蜗牛 | 安全（维持原样） |
| 常规 (9/10) | `ThingsScalePeelerEncounter` | 刮甲石蚓组合 | **已调优**（同 `ThingsScalePeelerWeak`） |
| 常规 (10/10) | `ThingsCaveMawLanternEncounter` | 馋嘴洞胃 + 灯笼鱼 | **已调优**（洞胃适用人均力量与格挡封顶） |
| 精英 (1/4) | `ThingsMycorrhizalTwinsElite` | 菌根双生子（长/幼） | **已调优**（联机首次镀层校准为 `P×M`） |
| 精英 (2/4) | `ThingsReverseSalamanderElite` | 逆流蝾螈 | **已调优**（2P+ 每次 `+1`，全队每回合上限 `2/3`） |
| 精英 (3/4) | `ThingsRadioJellyfishElite` | 收音水母 | **已调优**（3P–4P 攻频门槛 `1 → 2`） |
| 精英 (4/4) | `ThingsHumanFaceColumnEncounter` | 人面石柱 ×3 | 安全（维持原样） |
| Boss (1/3) | `ThingsCaveGodBossEncounter` | 洞穴神明 / 活体巨岩 | 安全（维持原样） |
| Boss (2/3) | `ThingsHumanFaceTowerBossEncounter` | 人面塔（四面） | **已调优**（诡笑面全人数统一 `+2`/回合；悲叹「悲叹」本为个人减益，缄默/嗔怒按用户确认保持现状） |
| Boss (3/3) | `ThingsAbyssalInkmawBossEncounter` | 渊墨巨蛸 | 安全（维持原样） |

> 跨幕影响确认：上述 7 项涉及的能力与状态牌均为第二幕「深处」专属，无跨幕共用敌人受影响。

---

## 三、衍生物（Derivatives & Verification Matrix）

### 3.1 静态审计、双版本构建与原生探针验证矩阵

| 验证项 | `v114.0` | `v111.1` | 关键覆盖点 |
| --- | --- | --- | --- |
| `sts2_localization_audit` (`cards.json`) | **PASS**（124 条 / 0 异常） | 同 PCK | 中英键与 SmartFormat 占位符 |
| `sts2_localization_audit` (`powers.json`) | **PASS**（399 条 / 0 异常） | 同 PCK | 含 `THINGS_LEECH_TAINT_POWER` 与 `choose(1)` |
| `verify_project.py` + `verify_fmod.py` | **PASS** | **PASS** | 源码契约与 FMOD 事件校验 |
| `build.ps1` Release + `BaseLibBridge` | **PASS**（0 警告 0 错误） | **PASS**（0 警告 0 错误） | 双版本完整编译 + PCK 资产契约 + 47 个 `SavedProperty` + Harmony 目标探针 (`2.0.13.0`) |
| `DepthsProbe --strong-only` | **PASS（5,179 断言）** | **PASS（5,179 断言）** | 80 组 1–4P A0/A20 八回合强敌战、洞胃 4P `3/8` 残余与 `80` 盾封顶、蝾螈阶梯上限、水母 1–2P/3–4P 门槛 |
| `DepthsProbe --human-face-tower-only` | **PASS（267 断言）** | **PASS（267 断言）** | 人面塔四面数值、诡笑 `+2`/回合上限、诈降隐身修复 |
| `SanguineLeechProbe` | **PASS（279 断言）** | **PASS（279 断言）** | 血蚀持有者隔离、0 全局力量、非末只存活保留血蚀、末只击杀自动清除、4P `1/4` 不触发 / `2/4` 触发再寄生 |
| `LeechMotherProbe` | **PASS（121 断言）** | **PASS（121 断言）** | 1–4P 苏醒产子、多数消耗再寄生与同回合击晕安全 |
| `WaterSpongeProbe` | **PASS（278 断言）** | **PASS（278 断言）** | 状态牌洗牌/消耗、水蛭 delayed reinfest 协同 |
| `MycorrhizalTwinsProbe` | **PASS（107 断言）** | **PASS（107 断言）** | 4P 枯萎 `ARMOR_MOVE` 镀层 `9`、4P 健壮镀层 `14` |
| `ScalePeelerProbe` | **PASS（54 断言）** | **PASS（54 断言）** | 4P A20 自盾 `86` → 附伤 `18` / 总伤 `28`、1P/2P/4P 吸盾 |
| `ExtendedPartyProbe`（挂载新 PCK） | **PASS（391 断言）** | **PASS（391 断言）** | 16P 蝾螈上限 `Amount`、16P 血蛭 `regen=8 / str=0 / taint=2`、16P 诡笑 `str=2`、收音水母门槛 |
| **合计原生探针断言** | **6,676 项全绿** | **6,676 项全绿** | **双版本合计 13,352 项断言，0 引擎报错** |

### 3.2 验证边界与说明

1. **`DepthsProbe --loc-sweep-only` 未完整跑完**：在 `DepthsLocalizationSweep.cs:62` 命中无关既有卡牌断言 `Soulfysh Disease+ must cost 1 Energy (zhs)` 中止；本次修改的 `cards.json` / `powers.json` 已通过 `sts2_localization_audit`（0 异常）并在上述 8 组原生探针中完整合并加载 `eng` / `zhs` 词表。
2. **未执行实机可交互启动与真实网络联机局**：本次仅完成静态审计、双版本 Release 编译、Godot PCK 导出与无头原生探针验证，未执行 `WaterSpongeProbe -Visual` 截图或真实多客户端网络联机对局。
3. **发布与安装边界**：严格未修改模组版本号（维持 `2.0.13`）、未写入玩家 Steam `mods/STS2_Things` 目录、未发布至 Steam 创意工坊 / GitHub / R2。
4. **图表与辅助脚本**：
   - 预览图：[depths-multiplayer-balance-20261204.png](../previews/depths-multiplayer-balance-20261204.png)
   - 生成脚本：会话 scratch 目录 `render_depths_mp_chart.py`、`run_depths_flag.ps1`（未污染仓库）。

---

## 四、动效 GIF 说明（Animation GIF Notes）

本次任务为**纯多人联机数值缩放与能力逻辑调优**，未修改任何 Spine 骨骼动画、GLSL 着色器、场景布局或战斗 VFX，亦未新增动态视觉特效；新增减益 **「血蚀 / Blood Taint」** 图标直接复用仓库内既有原版风格静态水蛭贴纸图标（`256×256` / `64×64`），因此**不适用动效 GIF 录制**，以四联 1P–4P / 16P 数值缩放对照图作为可视化交付件。
