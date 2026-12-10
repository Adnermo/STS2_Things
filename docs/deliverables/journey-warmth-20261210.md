# 第三幕「征程」常规与弱怪池温和回暖平衡交付（2026-12-10）

- **日期**：2026-12-10
- **版本基线**：`STS2_Things v3.1.0`（`HEAD = d634b102`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建、共用 PCK 重导与全量原生探针验收
- **需求与用户锁定三项方案**：响应「稍微让征程的水温再高一点」，先经全 21 组征程遭遇与原版 `v0.114.0`「荣耀（`Glory`）」分池实证对比，按确认方案执行：
  - **A1（精准定向范围）**：仅对 **10 组偏冷遭遇** 实施补强——全部 **7 组长廊常规战** + **2 组偏冷弱怪**（四面构体、错印铅字精） + **1 组偏冷列车常规战**（餐车侍者）。其余 3 组已达标非精英遭遇（彩绘玻璃麻雀、验票员、茶壶蟹海鸥）、全部 6 组精英与双 Boss **原样保持不动**。
  - **A2（温和回暖幅度）**：伤害整体 **`+12%~+25%`**（向最冷的长廊常规池倾斜）、生命整体 **`+6.5%~+11.5%`**，全程不堆叠超高单回合突发秒杀峰值。
  - **A3（并行武装车厢 `bg_00_c`）**：维持 **`2×2 / A9 2×3` 伤害与 `40–50` 生命/节不动**，不波及燃煤胃炉与茶壶海鸥+车厢首回合压力。
- **交付边界**：纯数值、意图图文本与回归探针调整（零 `#if` 条件编译、零贴图/Spine/着色器/音频改动，已重导共用 PCK 以打包更新后的 `intentgraph.json` 与双语 `localization/*/intentgraph.json`）；严格保留同仓既有并发修改（含 `ThingsCrumblingPillar.cs` 既有的倒塌清理改动）；未改动版本号（`3.1.0`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 第三幕「征程」温和回暖四联对照图

![STS2_Things v3.1.0 第三幕「征程」温和回暖四联对照图（2026-12-10）](../previews/journey-warmth-20261210.png)

- 预览图路径：[`docs/previews/journey-warmth-20261210.png`](../previews/journey-warmth-20261210.png)（`519,474` bytes，SHA-256 `9472F6262BD3152BDE392E30E262A7D791727376DC7DE8664D6E526A8204BE51`，已通过实图目视核验，四面板零重叠/裁切）

### 1.2 修改文件索引（共 28 份代码/配置/探针文件 + 3 份文档/预览）

#### A. 怪物数值文件（14 份，零 `#if`）

| 遭遇池 | 文件 | 核心变更摘要 (`A0 / A8–A9`) |
| --- | --- | --- |
| 弱怪 | [`STS2_Things/Monsters/ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs) | P1 生命 `66/72 → 74/80`、P2 `82/90 → 90/98`（合 `148/162 → 164/178`）；`TetraStrike 18/21 → 22/26`、`TetraFortify` 格挡 `8/10 → 10/12`、`HexaStrike 22/25 → 26/30`、`HexaFortify` 格挡 `10/12 → 12/14`（保留力量 `3/4`、多层护甲 `3/4`、`2` 眩晕） |
| 弱怪 | [`STS2_Things/Monsters/ThingsMisprintTypeImp.cs`](../../STS2_Things/Monsters/ThingsMisprintTypeImp.cs) | 单只生命 `54–58/60–64 → 58–62/64–68`（×2 均合 `112/124 → 120/132`）；`TypeSlam 11/13 → 13/16`、`ProofPress 6/7 → 8/9`、`InkRoller 4/5×2 → 5/6×2`（保留 `6/8` 格挡、锋刃 `+2` 上限 `3`、护盾 `3/4`） |
| 列车常规 | [`STS2_Things/Monsters/ThingsDiningCarWaiter.cs`](../../STS2_Things/Monsters/ThingsDiningCarWaiter.cs) | 生命 `166–176/180–190 → 180–190/196–206`；`Opening` & `NextCourse 12/14 → 15/18`、`TeaRefill` & `CartlessTeaWhip 9/10×2 → 11/12×2`、`Outrage 20/24 → 24/28`、`Bill 24/28 → 28/33`；拆出独立 `CartShatteredDamage = 23/27`（原复用 `Outrage 20/24`）、`CartlessSlam 16/18 → 19/22`（保留全格挡、菜品/账单与力/易伤） |
| 列车常规 | [`STS2_Things/Monsters/ThingsDiningCart.cs`](../../STS2_Things/Monsters/ThingsDiningCart.cs) | 餐车生命 `46–52/52–58 → 52–58/58–64`（遭遇总均血 `220/240 → 240/262`） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsArsonist.cs`](../../STS2_Things/Monsters/ThingsArsonist.cs) | 生命 `180/195 → 196/212`；`IgniteHand 12/14 → 15/18`、`FlameSweep 16/18 → 20/23`、`Pressurize` 格挡 `12/15 → 14/18`、`FlameBurst 8/9×2 → 10/11×2`（T4 含力 `24/28`；保留力量 `2/3`、灼烧与引燃手牌） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsSunTotem.cs`](../../STS2_Things/Monsters/ThingsSunTotem.cs) | 生命 `88/96 → 96/104`（双图腾合 `176/192 → 192/208`）；`FlareDamage 19/22 → 25/29`（T2/T4 含力+权域 `30/35`、T6 `32/38`）；`Dawn/Recede/Ward` 格挡 `6/7 → 7/8`、`Charge` 格挡 `5/6 → 6/7`（保留队友阵亡 `10/12` 挡、力量 `2/3`、权域 `+3`、引燃） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsMoonTotem.cs`](../../STS2_Things/Monsters/ThingsMoonTotem.cs) | 生命 `88/96 → 96/104`；`CleaveDamage 19/22 → 25/29`；`Gather/Nightfall/Ward` 格挡 `6/7 → 7/8`、`Charge` 格挡 `5/6 → 6/7`（与日图腾完全对称，保留霜缚） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsLanternSnuffer.cs`](../../STS2_Things/Monsters/ThingsLanternSnuffer.cs) | 生命 `184/198 → 200/216`；`SnuffFirst 12/14 → 16/19`、`SnuffSecond 14/16 → 18/21`、`SnuffFinal 11/13 → 15/17`（格挡 `10/12 → 12/15`）、`BlackoutThrash 7/8×2 → 9/10×2`（T4 含黑夜力 `30/38`）、`DaylightDefend 12/14 → 16/19`（格挡 `10/12 → 12/15`）、`NightFallDark 12/14 → 16/19`（保留黑夜力量、破晓 `2` 易伤/虚弱、幽暗 `1/2/3`） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsTimewarpPocketwatch.cs`](../../STS2_Things/Monsters/ThingsTimewarpPocketwatch.cs) | 生命 `216/234 → 232/252`；`Reverberate 5/6×3 → 6/7×3`、`TimeRipple` 格挡 `15/18 → 17/21`、`PendulumSlam 19/23 → 22/26`（接 T2 易伤 `33/39`；保留午夜 `24h`、`+4/+5` 力量、`26/34` 挡、`2` 眩晕） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsTwinAstrolabe.cs`](../../STS2_Things/Monsters/ThingsTwinAstrolabe.cs) | 生命 `176/192 → 192/210`；`SolarSear 18/21 → 23/27`、`SunGlance 11/13 → 14/17`、`LunarVeil 11/13 → 14/17`（格挡 `15/18 → 17/20`）、`MoonGlance 9/11 → 12/14`（格挡 `8/10 → 9/11`；保留 `FlipThreshold 28/32`、`2` 虚弱、日引燃与月技格挡 `3/4`） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsCorridorMason.cs`](../../STS2_Things/Monsters/ThingsCorridorMason.cs) | 生命 `148–154/160–166 → 160–166/174–180`；`ChiselStrike 15/17 → 19/22`、`BolsterStrengthGain` 从常量 `2` 改为 `DeadlyEnemies ? 3 : 2`、`MalletFlurry 8/9×2 → 10/11×2`（保留 `50%` 掩体、`22/26` 塌方基伤、重构血线 `44/48→36/40→30/34` 与全格挡） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsCrumblingPillar.cs`](../../STS2_Things/Monsters/ThingsCrumblingPillar.cs) | 拱柱初始生命 `54/60 → 58/64`（遭遇总均血 `205/223 → 221/241`）；**完整保留既有 L361–407 倒塌清理改动** |
| 长廊常规 | [`STS2_Things/Monsters/ThingsUnframedPortrait.cs`](../../STS2_Things/Monsters/ThingsUnframedPortrait.cs) | 生命 `156–164/170–178 → 166–174/182–190`；`Cleave 13/15 → 15/18`、`Drip 6/7×2 → 7/8×2`、`Withdraw 9/11 → 11/13`、`Breach 19/22 → 22/26`、`UnboundFrenzy 9/10×2 → 10/12×2`（保留格挡、`55` 退回线、`+1` 釉光力与 `+2` 狂乱力） |
| 长廊常规 | [`STS2_Things/Monsters/ThingsStillLifeFrame.cs`](../../STS2_Things/Monsters/ThingsStillLifeFrame.cs) | 画框生命 `50–54/56–60 → 56–60/62–66`（遭遇总均血 `212/232 → 228/250`）；`Rotten 7/8 → 8/10`、`Varnish 6/8 → 7/9` |

#### B. 意图图与双语本地化文件（3 份）

| 文件 | 变更摘要 |
| --- | --- |
| [`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json) | 精准增补 `STS2_Things.Monsters.ThingsCorridorMason` 的 `"condition": "ascension >= 9"` 分支（`BOLSTER_ARCH_MOVE` 力量 `2 → 3`），其余节点逐字节不变 |
| [`STS2_Things/localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json) | 行级更新 **30 键**（`tetra_construct` 8、`arsonist` 2、`sun_totem` 3、`moon_totem` 3、`lantern_snuffer` 1、`timewarp_pocketwatch` 3、`twin_astrolabe` 10；全表 `403` 键零问题） |
| [`STS2_Things/localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 与中文 1:1 同步更新 **30 键**（全表 `403` 键零问题） |

#### C. 原生回归探针更新（11 份）

- [`tools/CaveGodProbe/TetraConstructActionRegression.cs`](../../tools/CaveGodProbe/TetraConstructActionRegression.cs)、[`MisprintTypeImpsActionRegression.cs`](../../tools/CaveGodProbe/MisprintTypeImpsActionRegression.cs)、[`DiningCarWaiterActionRegression.cs`](../../tools/CaveGodProbe/DiningCarWaiterActionRegression.cs)、[`ArsonistActionRegression.cs`](../../tools/CaveGodProbe/ArsonistActionRegression.cs)、[`SunMoonTotemsActionRegression.cs`](../../tools/CaveGodProbe/SunMoonTotemsActionRegression.cs)、[`LanternSnufferActionRegression.cs`](../../tools/CaveGodProbe/LanternSnufferActionRegression.cs)、[`TwinAstrolabeActionRegression.cs`](../../tools/CaveGodProbe/TwinAstrolabeActionRegression.cs)、[`CorridorMasonActionRegression.cs`](../../tools/CaveGodProbe/CorridorMasonActionRegression.cs)、[`UnframedPortraitActionRegression.cs`](../../tools/CaveGodProbe/UnframedPortraitActionRegression.cs)
- [`tools/TimewarpPocketwatchProbe/TimewarpPocketwatchProbeNode.cs`](../../tools/TimewarpPocketwatchProbe/TimewarpPocketwatchProbeNode.cs)
- [`tools/JourneyEventsProbe/DepthsProbeNode.cs`](../../tools/JourneyEventsProbe/DepthsProbeNode.cs)（`VerifyTwinAstrolabeEncounterAsync` L2251–2416）

### 1.3 双版本隔离构建产物与 SHA-256 校验（已重导共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,773,696` | `32D1DD7107F69DE02288AB7B7F60EC644E9014C828D14C662E6310F1F10E03B9` | `2026-12-10 01:50:47` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `1CC4B617ACF5B8B1DE6DC1C34A33A46BFF1FE06EB3C41BE12224733620B3C772` | `2026-12-10 01:50:47` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(重导共用)* | `687,978,532` | `FACF6EBBA428E205FCEDA1D2258937672E1ED292FBDA01FF332E9D60799DE204` | `2026-12-10 01:51:34` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `0ABA73DB50293EF506E227E9C2FD4E5892378A90656002513A7693144D1D7BC9` | `2026-12-10 01:50:48` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,725,568` | `7F90BC7C16E949E6492B77B7D3724ABC1064AEE4A672A00978FF8366F992A606` | `2026-12-10 01:51:04` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `0ADB6190DFA5839C38B774C6A4C9D8E05A5FC51FD9218818B47D0CA3EF3D3682` | `2026-12-10 01:51:04` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(重导共用)* | `687,978,532` | `FACF6EBBA428E205FCEDA1D2258937672E1ED292FBDA01FF332E9D60799DE204` | `2026-12-10 01:51:34` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `FE7D574BD68DAF87600682E92992EB103B26E83B87049BD772E9DC5CE477936C` | `2026-12-10 01:51:05` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 分池温度总览：调优前后 vs 原版 `v0.114.0`「荣耀（`Glory`）」（1P，`A0 / A8–A9`）

| 遭遇池 | 改动数 | 遭遇均血 (`Before → After`) | 均血增幅 | `T1–T6` 均 DPT (`Before → After`) | DPT 增幅 | 原版 `Glory` 对标 (`HP` / `DPT`) |
| --- | :-: | --- | :-: | --- | :-: | --- |
| **弱怪池（Weak，3 组）** | 2 / 3 | `122.7/135.3 →` **`130.7 / 143.3`** | `+6.5% / +5.9%` | `17.11/20.11 →` **`19.11 / 22.50`** | `+11.7% / +11.9%` | `119.5/132.0` / `24.56/27.92` |
| **长廊常规池（Corridor，7 组）** | 7 / 7 | `192.7/209.4 →` **`208.7 / 227.0`** | `+8.3% / +8.4%` | `14.21/16.71 →` **`17.26 / 20.48`** *(1 午夜 `17.69/21.00`)* | **`+21.4% / +22.5%`** | 单体 `12.83–22.17 / 14.67–23.00`；全 9 组 `193.2/207.1` / `23.54/26.15` |
| **列车常规池（Train，3 组）** | 1 / 3 | `202.3/221.7 →` **`209.0 / 229.0`** | `+3.3% / +3.3%` | 裸战 `18.28/22.50 →` **`19.44 / 23.89`** *(含 1/3 车厢期望 **`20.78 / 25.89`**)* | `+6.4% / +6.2%` | 全 9 组 `23.54 / 26.15`（A9 含车厢期望精准贴合！） |
| **精英池（6 组） & 双 Boss（2 组）** | 0 / 8 | 保持 `2026-12-07 / 12-09` 已校准档位不动 | `0%` | 精英 `24.2/28.7`；双 Boss `22.0–22.4 / 25.4–26.5` | `0%` | 已对齐原版 `Glory` |

### 2.2 全 10 组调整遭遇逐战 `Before → After` 详表（1P `T1–T6`，`A0 / A8–A9`）

| 池 | 遭遇 | 总均血 (`Before → After`) | 首回合 `T1` 伤 | `T1–T6` 均 DPT (`Before → After`) | `T1–T6` 单回峰值 | 备注与反制保留 |
| --- | --- | --- | :-: | --- | :-: | --- |
| 弱怪 | **四面构体** (`ThingsTetraConstruct`) | `148/162 →` **`164/178`** | `18/21 → 22/26` | `10.83/12.50 →` **`12.83/15.00`** *(T2/T3 击杀 P1)* | `29/34` | 保留力量 `3/4`、多层护甲 `3/4`、`2` 眩晕 |
| 弱怪 | **错印铅字精 ×2** (`ThingsMisprintTypeImp`) | `112/124 →` **`120/132`** | `17/20 → 21/25` | `16.67/20.00 →` **`20.67/24.67`** *(0 锋刃基线)* | `23/28` *(3 锋刃 `35/40`)* | 保留锋刃 `+2`（上限 `3`）与 `6/8` 格挡 |
| 列车 | **餐车侍者 + 餐车** (`ThingsDiningCarWaiter`) | `220/240 →` **`240/262`** | `12/14 → 15/18` | 礼貌 `16.00/18.33 →` **`19.50/22.50`** *(破车 `21.17/23.83`)* | `28/33` *(+车厢 `23.5/28.5` DPT)* | 拆出破车反扑 `23/27`，全菜品/账单机制不动 |
| 长廊 | **纵火犯** (`ThingsArsonist`) | `180/195 →` **`196/212`** | `12/14 → 15/18` | `13.33/15.67 →` **`16.33/19.33`** | `24/28` | 另加 `5/6` 张灼烧 + 引燃手牌，防过猛堆伤 |
| 长廊 | **日/月双图腾** (`ThingsSunTotem` + `MoonTotem`) | `176/192 →` **`192/208`** | `0/0` *(双蓄势)* | `12.33/14.50 →` **`15.33/18.00`** | `32/38` *(T2/T4 `30/35`)* | 解决原 `T1=0` 且 `T2/T4` 单击仅 `24/28` 过软问题 |
| 长廊 | **熄灯者** (`ThingsLanternSnuffer`) | `184/198 →` **`200/216`** | `12/14 → 16/19` | `13.00/16.00 →` **`16.17/19.67`** *(T1–T4 **`21.25/26.00`**)* | `30/38` | T1–T4 施压显著回暖，破晓 `2` 易伤/虚弱与幽暗不变 |
| 长廊 | **时光怀表** (`ThingsTimewarpPocketwatch`) | `216/234 →` **`232/252`** | `15/18 → 18/21` | 0 午夜 `14.33/17.33 →` **`17.00/20.00`** *(1 午夜 **`20.00/23.67`**)* | `33/39` *(1 午夜 `39/46`)* | 保留 `24h` 控表博弈、`+4/+5` 力量与 `2` 眩晕 |
| 长廊 | **双子星盘** (`ThingsTwinAstrolabe`) | `176/192 →` **`192/210`** | `18/21 → 23/27` | 不翻面 `14.50/17.00 →` **`18.50/22.00`** *(每回翻面 **`13.00/15.50`**)* | `23/27` | 保留 `28/32` 翻面阈值、日引燃与月技格挡反制 |
| 长廊 | **长廊石匠 + 残柱** (`ThingsCorridorMason`) | `205/223 →` **`221/241`** | `15/17 → 19/22` | 柱未破 `12.67/14.00 →` **`15.33/18.17`** | `28/34` | 补齐 A9 `BolsterStrengthGain 2 → 3`（同步 `intentgraph.json`） |
| 长廊 | **无框肖像 + 静物框** (`ThingsUnframedPortrait`) | `212/232 →` **`228/250`** | `14/16 → 16/19` | 双活 `19.33/22.50 →` **`22.17/26.17`** *(T1 破框 **`18.00/21.00`**)* | `25/30` | 稳健小步抬升（T5 `Rotten+Cleave`、T6 `Varnish+Drip` 精确循环） |

- **3 组确认保持不变的非精英遭遇**：`ThingsStainedGlassSparrowsWeak`（HP `108/120`、DPT `23.83/27.83`）、`ThingsTicketInspectorEncounter`（HP `170/186`、裸 DPT `16.0/21.0`）、`ThingsTeapotCrabSeagullEncounter`（HP `217/239`、裸 DPT `22.83/28.17`），以及并行武装车厢 `bg_00_c`（`2×2 / A9 2×3`、`40–50` HP/节）。

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计、双版本构建与 PCK 契约验证

| 验证项 | `v114.0` | `v111.1` | 实证结果 |
| --- | :-: | :-: | --- |
| `sts2_localization_audit` (`intentgraph.json`) | **PASS** | — | `valid: true`，`403` 键 `0` 问题（ZHS / ENG 完整匹配） |
| `verify_project.py` & `--pck` | **PASS** | — | `STS2_Things source audit: PASS`（源码与打包后 PCK 双过检） |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误，零 `#if` 增量 |
| `HarmonyTargetProbe` + `SavedProperty` + `Merchant` | **PASS (`3.1.0.0`)** | **PASS (`3.1.0.0`)** | `SavedProperty cache: PASS (47 types)`、`Merchant bargain: PASS` |
| Godot 4.5.1 共用 PCK 导出 | **PASS (`0 errors`)** | *(共用)* | `687,978,532` B，导出日志错误行 `0` |
| 隔离空目录 `verify_pck.gd` | **PASS** | *(共用)* | `STS2_Things PCK runtime asset contract: PASS` |

### 3.2 双版本原生 Godot 探针全量验收（`22 / 22` 一次全绿）

| 探针 | `v114.0` | `v111.1` | 说明 / 断言计数 |
| --- | :-: | :-: | --- |
| `TetraConstruct` | **PASS** (`err=0B`) | **PASS** (`err=0B`) | 全阶段生命/意图/格挡/变形回归（无显式计数） |
| `MisprintTypeImps` | **PASS (`214` assertions, `err=0B`)** | **PASS (`214` assertions, `err=0B`)** | 双体血量、全招式伤害、锋刃与护盾同步验证 |
| `DiningCarWaiter` | **PASS (`232` checks, `err=0B`)** | **PASS (`232` checks, `err=0B`)** | 含新拆分 `CartShatteredDamage = 23/27` 与破车/礼貌双路线 |
| `Arsonist` | **PASS** (`err=0B`) | **PASS** (`err=0B`) | 生命、全招式伤害、蓄压格挡与引燃回归 |
| `SunMoonTotems` | **PASS** (`err=0B`) | **PASS** (`err=0B`) | 双图腾对称生命、爆发 `25/29`、格挡与阵亡联动 |
| `LanternSnuffer` | **PASS** (`err=51,561B`*) | **PASS** (`err=51,561B`*) | 全暗/明招式伤害、格挡、黑夜力量与破晓循环 |
| `TwinAstrolabe` | **PASS** (`err=0B`) | **PASS** (`err=0B`) | 实机输出验证 `flip=28/32, SolarSear=23/27, LunarVeil=14/17+17/20Blk+2Weak` |
| `CorridorMason` | **PASS** (`err=0B`) | **PASS** (`err=0B`) | 实机输出验证 `cover=50%, teeter->22dmg->collapse->rebuild=44->36` 与 A9 `+3` 力 |
| `UnframedPortrait` | **PASS (`371` assertions, `err=0B`)** | **PASS (`371` assertions, `err=0B`)** | 画框/肖像双活与破框全序列精确校验 |
| `TimewarpPocketwatch` | **PASS** (`err=0B`) | **PASS** (`err=0B`) | `6/7×3`、`17/21` 挡、`22/26` 钟摆与 `24h` 午夜全校验 |
| `JourneyEvents` | **PASS (`4,205` assertions, `err=0B`)** | **PASS (`4,205` assertions, `err=0B`)** | 覆盖 `VerifyTwinAstrolabeEncounterAsync` 及全征程事件/遭遇综合校验；实载确认 `[INFO] STS2_Things v3.1.0 (v114.0)` 与 `(v111.1)` |

- **合计**：**22 / 22 原生探针一次全绿**，显式计数合计 **`10,044` 项断言/检查**（每版 `5,022` 项：`214 + 232 + 371 + 4,205`）另加 `14` 次无数字计数器的完整遭遇回归。
- `*` `LanternSnuffer` 双版 stderr（`51,561 B`）经逐行检查 **0 处 ERROR**，全部为既有的 `WARNING: LanternSnuffer: native Spine skeleton is missing 'power_up'`（本轮未改动 Spine 资源）。
- **诚实验证边界**：本轮完成了双版本隔离构建、共用 PCK 重导与契约验证、`22/22` 无头原生探针全绿与 `verify_project.py`/`verify_fmod.py`/`sts2_localization_audit` 静态全过检；未执行带界面人工 30 分钟长局通刷，未重打 `build/unified/`，未安装至 Steam `mods/` 或发布至外部平台。

---

## 四、动效 GIF 说明

本轮为**纯数值与意图图文本回调**（仅改动 14 份怪物 C# 数值属性、3 份意图图/双语 JSON 与 11 份回归探针，未改动任何贴图、Spine 骨骼、动画片段、着色器或粒子 VFX），按仓库交付规范无需录制 `.gif`；全 10 组遭遇与 5 遭遇池的调优前后对照见 1.1 节四联图 [`journey-warmth-20261210.png`](../previews/journey-warmth-20261210.png)。
