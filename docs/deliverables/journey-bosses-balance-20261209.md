# 第三幕「征程（ThingsJourney）」双 Boss 强度回调交付（2026-12-09）

- **日期**：2026-12-09
- **版本基线**：`STS2_Things v3.0.5`（`HEAD = ad14062e`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本构建、共用 PCK 重导与原生探针验收
- **需求与已锁定方案（`A1 + A2 + M1 + I1 + I2`）**：将第三幕「征程」双 Boss 整体难度上调约 **`1.2×`**，重点补足 **日·月·明（三阶段）的血量** 与 **想象之兽（8 形态）的攻击**，并同步高进阶 `A9+` 关键微调；**恐惧（`Dread`）额外加成、冻结/灼烧节奏、中暑留手伤害、融蚀格挡、想象之兽全招式格挡与 `2026-12-08` 刚重做的极繁 12 奇珍 / `滑溜(3)` 机制均保持原样不动**：
  - **日·月·明（`A1 + M1`）**：总生命 **`560 → 700 (+25.0%)`** / `A8` **`600 → 755 (+25.8%)`**（月 `200/216`、日 `235/254`、明 `265/285`；`Dread` 维持 `+35` → `735/790`；4P `3,640/3,926`）；攻击与格挡同步抬升约 **`+12%~+15%`**（14 活回合 DPT `A0 19.50 → 22.00`、`A9 21.21 → 25.36`）；**M1（仅 A9+）** 三阶段高潮层数增伤 `+1`/层（盈月 `3→4`、日冕 `4→5`、合朔蚀冠 `4→5`），将血月 / 正午 / 钻石环抬至 `44 / 52 / 50`，同时避免向 `10×` 潮汐涌动 / `15×` 大漩涡直接堆额外力量导致 `90` 点秒杀刺点（仅平滑升至 `2×11` 与 `2×16`，大漩涡 T3 `45→48` / T6 `60→64`）。
  - **想象之兽（`A2 + I1 + I2`）**：全 9 序列（开篇 + 8 形态）攻击全面上调 **`+20%~+45%`**（T1 `大笔一挥 11/13 → 16/19`，现实态裸伤 `20/22.5 → 26/30`，`T1–T8` 精确 `6!` 全排列均 DPT **`A0 17.6 → 22.2–22.4 (+26%~+28%)`** / **`A9 19.9 → 26.4–26.5 (+33%)`**），生命微抬 **`+10%`**（`515/550 → 565/605`，`Dread` 维持 `+25` → `590/630`）；**I1（仅 A9+）** 开篇 `甩尾` 与 `极繁` 离态蒸馏力量 `+1→+2`、极繁 `炫宝` 活力 `4→5`；**I2（仅 A9+）** `千禧` 重访 `水波` 活力 `3→5`（`+1D→6`）。
- **并发与工作区保留说明**：完整保留并叠加在 `2026-12-08` 磁盘现有改动之上（包括极繁 `Slippery(3)` + 3 槽百兽珍奇柜、想象之兽与日·月·明全链路性能优化、`Act4Heart` 双 Boss 兼容、`JourneyRailwayPlan`、`ThingsFrozen` 豁免 `Enthralled` 等），未回退或触碰任何无关文件。
- **交付边界**：未改动版本号（`3.0.5`）；未重新打包 `build/unified/`；未安装至玩家 Steam `mods/` 或触碰存档；未推送 Steam 工坊 / GitHub / Cloudflare R2。

---

## 一、成品（Finished Artifacts）

### 1.1 第三幕双 Boss 强度回调四联总览图

![STS2_Things v3.0.5 第三幕「征程」双 Boss 强度回调总览（2026-12-09）](../previews/journey-bosses-balance-20261209.png)

- 预览图路径：[`docs/previews/journey-bosses-balance-20261209.png`](../previews/journey-bosses-balance-20261209.png)（`489,531` bytes，SHA-256 `2D54F539EEFFC09B015612418D1C6BA15FBC2E3B998680B2C29C6C2EC395B951`，已通过 `read_file` 两轮目视核验，四联面板 CJK 标签与不透明背板清晰、零重叠/裁切）

### 1.2 核心修改文件索引（共 19 份源码/配置/探针 + 3 份文档/预览）

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **日·月·明本体（3 份）** | [`ThingsMoonCelestial.cs`](../../STS2_Things/Monsters/ThingsMoonCelestial.cs)、[`ThingsSunCelestial.cs`](../../STS2_Things/Monsters/ThingsSunCelestial.cs)、[`ThingsEclipseCelestial.cs`](../../STS2_Things/Monsters/ThingsEclipseCelestial.cs) | HP 提至 `200/216`、`235/254`、`265/285`（`+10/+12/+13D` 不变）；攻击/格挡上调约 `+13%`（`TidalSurge 2×10→2×11`、`SolarProminence 3×5/6→3×6/7`、`CoronalMaelstrom 2×15→2×16`、三高潮基础 `6/7→8/9`）；新增 **M1** `GetBloodMoonDamagePerTide()` / `GetZenithBlazeDamagePerCorona()` / `GetDiamondRingDamagePerSyzygy()`（`A0 3/4/4`、`A9+ 4/5/5`）；零 `#if` |
| **日·月·明层数能力（3 份）** | [`ThingsLunarTidePower.cs`](../../STS2_Things/Powers/ThingsLunarTidePower.cs)、[`ThingsSolarCoronaPower.cs`](../../STS2_Things/Powers/ThingsSolarCoronaPower.cs)、[`ThingsSyzygyCoronaPower.cs`](../../STS2_Things/Powers/ThingsSyzygyCoronaPower.cs) | 保留 A0 `CanonicalVars` 常量纯净；新增 `ActiveDamagePerTideStack` / `ActiveDamagePerCoronaStack` 驱动 `CurrentBonusDamage`；在 `SyncDynamicVars()` 与可写态 `SmartDescriptionLocKey` 实时同步 `DamagePerStack` 与 `BonusDamage`；保持 `MeltEmpowerBlock = 4/6` 不变 |
| **想象之兽本体与 7 形态（8 份）** | [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs)、[`CollageImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/CollageImaginationForm.cs)、[`PicassoImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/PicassoImaginationForm.cs)、[`InkWashImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/InkWashImaginationForm.cs)、[`AeroImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs)、[`MaximalistImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs)、[`AsciiImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/AsciiImaginationForm.cs)、[`RealismImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/RealismImaginationForm.cs) | HP `515/550→565/605`（`+25D` 不变）；全 18 招攻击抬升约 `+26%~+33%`（`BrushSweep 11/13→16/19`、`ColdTide 10/11×2→13/15×2`、`AbyssalBreach 20/23→26/30`、`KaleidoscopeFinale 8/10→14/17`）；**I1** A9+ `RewriteStrength 1→2`、`HoardDistillStrength 1→2`、`HoardVigor 4→5`；**I2** A9+ `AquaRippleRevisitVigor 3→5 (+1D→6)`；完整保留全部招式格挡、`Slippery(3)` + 3 槽奇珍与既有性能优化；零 `#if` |
| **意图图与双语本地化（3 份）** | [`intentgraph.json`](../../STS2_Things/intentgraph.json)、[`localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 精准切片更新 `ThingsImaginationBeast` A9+ 分支（`STAR_TAIL_SLAM` 力 `1→2`、`GILDED_MENAGERIE` 活力 `4→5`、`AQUA_RIPPLE` 重访活力 `3/4→5/6`）；行级同步中英各 **25 键**（月 `8`、日 `8`、明 `4`、想象之兽 `5`），切片外逐字节一致 |
| **回归探针（2 份）** | [`SunAndMoonActionRegression.cs`](../../tools/CaveGodProbe/SunAndMoonActionRegression.cs)、[`ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs) | 同步全量 A0 / A9 / 4P / Dread 血伤盾断言；新增 **M1**（盈月/日冕/合朔蚀冠 `4/5/5` 与动态变量）、**I1**（`RewriteStrength`/`HoardDistillStrength`/`HoardVigor` 含实跑 A9 `StarTailSlam`）、**I2**（A9 实跑千禧重访 `+5` 活力与 A9+D `6`）显式回归断言 |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,755,264` | `693BD6E9054EA66D19C349DBC98D004CF8B86EEE67BE4361D7DC5D4EB3249ACF` | `2026-12-09 10:01:54` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `F3D9F6FD22D97BB6ECD15BDA1F2DA3C206865AF00E48D697C3B52497D5006FEF` | `2026-12-08 09:03:44` |
| `v114.0` | `build/v114.0/STS2_Things.pck` | `687,977,204` | `925A89C010BE327D755DB577BA7F8F0AE4D786B944228F537E47C8431BF8264A` | `2026-12-09 10:02:47` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `0E7A1FC0F3E7C2E9414375260A4EC1AAEE0A5EB026B0D4078CA4977CC36C04BD` | `2026-12-09 10:01:57` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,707,648` | `97CFFF597F55CC6222DFF1511F0F0D38D38089453991BCFDDE7B741D24F25390` | `2026-12-09 10:02:15` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `A8FA848D8CB0D03325295B29B9D3B7714B5DB121739D2C5D7629D6DB6132BECC` | `2026-12-08 09:03:44` |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `687,977,204` | `925A89C010BE327D755DB577BA7F8F0AE4D786B944228F537E47C8431BF8264A` | `2026-12-09 10:02:47` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `F67F69A9A3AE6F5884925EB09F9241180785A6EE0176DAF2BE1D0F8AE1C0005B` | `2026-12-09 10:02:17` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 原版 `v0.114.0`「荣耀（Glory）」三 Boss 对照基准（`1P`）

| Boss | 原始 HP (`A0 / A8`) | 4P HP (`A0 / A8`) | 8T eHP (`A0 / A8`) | T1 (`A0 / A9`) | T1–T8 均 DPT (`A0 / A9`) | 单回合峰值 (`A0 / A9`) |
| --- | --- | --- | --- | --- | --- | --- |
| **`Aeonglass`** | `512 / 535` | `2,662 / 2,782` | `611 / 634` | `22 / 26` | `20.25 / 23.62` | `36 / 42` |
| **`Queen + Amalgam`** | `400+199=599 / 419+211=630` | `3,114 / 3,276` | `599–630` | `26 / 32` | `22.8–28.6 / 27.8–31.4` *(含 99 易伤)* | `48–50 / 48–60` |
| **`TestSubject`** *(3 阶段)* | `100+200+300=600 / 636` | `3,120 / 3,307` | `600 / 636` *(+P3 无形)* | `20 / 22` | `22.38 / 24.12` *(0 激怒底线；6 活回合 `29.8/32.2`)* | `45+ / 45+` *(+2/3 力/技)* |
| **原版区间汇总** | **`512–600 / 535–636`** | `2,662–3,120 / 2,782–3,307` | **`599–636`** | **`20–26 / 22–32`** | **`20.3–28.6 / 23.6–31.4`** | **`36–50 / 42–60`** |

### 2.2 双 Boss 改前 vs 改后全局指标（`1P`, `A0 / A8–A9 / +Dread`）

| Boss | 档位 | 总 HP (`旧 → 新`) | 4P HP (`新`) | T1 (`旧 → 新`) | 场均 DPT (`旧 → 新`) | 单回合峰值 (`旧 → 新`) |
| --- | --- | --- | ---: | --- | --- | --- |
| **日·月·明** *(14 活 T / 16 总 T)* | `A0` | `560 →` **`700`** *(+25.0%)* | `3,640` | `14/16/15 →` **`17/19/18`** | `19.50 →` **`22.00`** *(16T: `17.06→19.25`)* | `45 →` **`48`** *(血/正/钻 `32/38/38→36/42/42`)* |
| **日·月·明** | `A9` | `600 →` **`755`** *(+25.8%)* | `3,926` | `16/19/17 →` **`20/23/21`** | `21.21 →` **`25.36`** *(16T: `18.56→22.19`)* | `45 →` **`52`** *(血/正/钻 `34/42/40→44/52/50`)* |
| **日·月·明** | `A0+D` | `595 →` **`735`** *(+23.5%)* | `3,822` | `16/18/17 →` **`19/21/20`** | `20.93 →` **`23.43`** *(16T: `18.31→20.50`)* | `45 →` **`48`** *(血/正/钻 `34/40/40→38/44/44`)* |
| **日·月·明** | `A9+D` | `635 →` **`790`** *(+24.4%)* | `4,108` | `18/21/19 →` **`22/25/23`** | `22.64 →` **`26.79`** *(16T: `19.81→23.44`)* | `45 →` **`54`** *(血/正/钻 `36/44/42→46/54/52`)* |
| **想象之兽** *(T1–T8 6! 均)* | `A0` | `515 →` **`565`** *(+9.7%)* | `2,938` | `11 →` **`16`** | `17.66 →` **`22.16`** *(含现实T7: `17.49→22.37`)* | `28 →` **`34`** *(均值 `24.1→28.8`)* |
| **想象之兽** | `A9` | `550 →` **`605`** *(+10.0%)* | `3,146` | `13 →` **`19`** | `19.98 →` **`26.49`** *(含现实T7: `19.82→26.39`)* | `31 →` **`40`** *(均值 `26.9→34.5`)* |
| **想象之兽** | `A0+D` | `540 →` **`590`** *(+9.3%)* | `3,068` | `13 →` **`18`** | `19.79 →` **`24.29`** *(含现实T7: `19.57→24.45`)* | `30 →` **`36`** *(均值 `26.4→31.1`)* |
| **想象之兽** | `A9+D` | `575 →` **`630`** *(+9.6%)* | `3,276` | `15 →` **`21`** | `22.10 →` **`28.61`** *(含现实T7: `21.91→28.48`)* | `33 →` **`42`** *(均值 `29.3→36.9`)* |

### 2.3 日·月·明（`A1 + M1`）逐招改动明细（`Dread` 加成全维持原值）

| 阶段 | 参数 / 招式 | `v3.0.5` (`A0 / A8–A9`, `+D`) | `2026-12-09` (`A0 / A8–A9`, `+D`) |
| --- | --- | --- | --- |
| **月 (P1)** | 初始生命 | `160 / 172` (`+10D`) | **`200 / 216`** (`+10D`) |
| 月 | `涨潮 LUNAR_PULL` | `14 / 16` (`+2D`) | **`17 / 20`** (`+2D`) |
| 月 | `潮汐涌动 TIDAL_SURGE` | `2 × 10` (`20`) | **`2 × 11`** (`22`；T6 含力 `33`) |
| 月 | `霜月 FROST_MOON` 格挡 / 力量 | `16 / 20` (`+4D`) · `+1` 力 | **`18 / 22`** (`+4D`) · `+1` 力 |
| 月 | `血月 BLOOD_MOON` 基础 / **盈月每层** | `6 / 7` (`+1D`) ×2 · **`+3`/层** | **`8 / 9`** (`+1D`) ×2 · **`+3 (A9: +4)`/层** *(T4 `36 / 44`)* |
| 月 | `退潮 WANING_EBB` 伤害 / 格挡 | `18 / 20` (`+2D`) · `12 / 15` (`+4D`) | **`21 / 24`** (`+2D`) · **`14 / 18`** (`+4D`) |
| **日 (P2)** | 初始生命 | `190 / 204` (`+12D`) | **`235 / 254`** (`+12D`) |
| 日 | `太阳光束 SOLAR_RAY` | `16 / 19` (`+2D`) | **`19 / 23`** (`+2D`) |
| 日 | `日珥喷发 SOLAR_PROMINENCE` | `3 × 5 / 6` (`+1D` 段) | **`3 × 6 / 7`** (`+1D` 段；T2 含易伤 `24 / 28`) |
| 日 | `日晕 SCORCHING_HALO` 格挡 / 力量 | `22 / 26` (`+4D`) · `+1 / +2` 力 | **`25 / 30`** (`+4D`) · `+1 / +2` 力 |
| 日 | `正午 ZENITH_BLAZE` 基础 / **日冕每层** | `6 / 7` (`+1D`) ×2 · **`+4`/层** | **`8 / 9`** (`+1D`) ×2 · **`+4 (A9: +5)`/层** *(T4 `42 / 52`)* |
| 日 | `黄昏 SOLAR_ECLIPSE_DUSK` 伤害 / 格挡 | `20 / 23` (`+3D`) · `18 / 21` (`+4D`) | **`23 / 27`** (`+3D`) · **`20 / 24`** (`+4D`) |
| **明 (P3)** | 初始生命 | `210 / 224` (`+13D`) | **`265 / 285`** (`+13D`) |
| 明 | `日食 TOTALITY_DESCENT` | `15 / 17` (`+2D`) | **`18 / 21`** (`+2D`) |
| 明 | `日冕 CORONAL_MELT` 格挡 / 力量 / 融蚀 | `20 / 24` (`+4D`) · `+1` 力 · `+1/+2` 融 | **`24 / 28`** (`+4D`) · `+1` 力 · `+1/+2` 融 |
| 明 | `大漩涡 CORONAL_MAELSTROM` | `2 × 15` *(T3 `45` / T6 `60`)* | **`2 × 16`** *(T3 **`48`** / T6 **`64`**)* |
| 明 | `钻石环 DIAMOND_RING` 基础 / **合朔每层** | `6 / 7` (`+1D`) ×2 · **`+4`/层** | **`8 / 9`** (`+1D`) ×2 · **`+4 (A9: +5)`/层** *(T4 `42 / 50`)* |

### 2.4 想象之兽（`A2 + I1 + I2`）全 9 序列改动明细（招式格挡、`Dread` 与极繁奇珍不变）

| 序列 | M1 伤害 (`旧 → 新`, `+D`) | M2 伤害 (`旧 → 新`, `+D`) | 高进阶微调 (`I1` / `I2`) & 单态 2T 均伤 (`A0 / A9`) |
| --- | --- | --- | --- |
| **开篇粉刷** (`T1–T2`) | `大笔一挥`: `11/13 →` **`16/19`** (`+2D`) | `甩尾`: `8/9×2 →` **`10/11×2`** (`+1D`/击) | **I1**：`RewriteStrength` `1 →` **`1 (A9: 2)`** · 2T 均 `13.5/15.5 → 18.0/20.5` |
| **星夜循环** | `厚涂`: `5/6×3 →` **`6/7×3`** (`+1D`/击) | `星潮`: `16/19 →` **`21/25`** (`+2D`) | `ManicDraftStrength 1 (+1D)` 不变 · 2T 均 `15.5/18.5 → 19.5/23.0` |
| **拼贴** | `剪开`: `7/8×2 →` **`9/10×2`** (`+1D`/击) | `装订`: `15/18 →` **`20/24`** (`+2D`) | 2T 均 `14.5/17.0 → 19.0/22.0` |
| **立体** | `错位斩`: `5/6×3 →` **`6/7×3`** (`+1D`/击) | `折射`: `15/17 →` **`20/23`** (`+2D`) | 2T 均 `15.0/17.5 → 19.0/22.0` |
| **水墨** | `泼墨`: `14/16 →` **`19/22`** (`+2D`) | `墨瀑`: `17/20 →` **`22/26`** (`+2D`) | 2T 均 `15.5/18.0 → 20.5/24.0` |
| **千禧 (Aero)** | `水波`: `5/6×3 →` **`6/7×3`** (`+1D`/击) | `泡泡潮`: `15/17 →` **`20/23`** (`+2D`) | **I2**：重访活力 `2/3 (+1D) →` **`2 / 5 (+1D→3/6)`** · 2T 均 `15.0/17.5 → 19.0/22.0` |
| **极繁** *(保留 12 奇珍)* | `炫宝`: `5/6×2 →` **`7/8×2`** (`+1D`/击) | `万花筒`: `8/10 →` **`14/17`** (`+2D`) | **I1**：`HoardVigor 3/4 →` **`3/5`**、`HoardDistillStrength 1 →` **`1/2`** · 实效 2T 均 `18.5/21.0 → 23.5/27.0` |
| **字符 (ASCII)** | `脉冲`: `7/8×2 →` **`9/10×2`** (`+1D`/击) | `溢出`: `16/18 →` **`21/24`** (`+2D`) | 2T 均 `15.0/17.0 → 19.5/22.0` |
| **现实 (祛魅裸伤)** | `寒潮`: `10/11×2 →` **`13/15×2`** (`+1D`/击) | `沉没`: `20/23 →` **`26/30`** (`+2D`) | 2T 裸均 `20.0/22.5 → 26.0/30.0`（保留 `RealityCrushDamage` 兼容属性） |

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计与双版本构建门禁

| 检查项 | 结果 | 详情 |
| --- | :-: | --- |
| `sts2_localization_audit` | **PASS** | `intentgraph.json`（`403` 键）、`powers.json`（`453` 键）双语均 `0` missing / `0` extra / `0` issues（`valid: true`） |
| `verify_fmod.py` | **PASS** | `STS2_Things FMOD audit: PASS`（对照 `v114.0` 运行时与源码根） |
| `verify_project.py --pck` | **PASS** | `STS2_Things source audit: PASS`（零警告零报错，覆盖全仓源码与 PCK 合同） |
| `verify_pck.gd` *(空项目隔离目录)* | **PASS** | `STS2_Things PCK runtime asset contract: PASS` |
| `v114.0` Release 构建 + 门禁 | **PASS** | `STS2_Things.dll` **`0w/0e`**、`BaseLibBridge.dll` **`0w/0e`**、`Merchant bargain: PASS`、`SavedProperty cache: PASS (47 types)`、`Harmony target probe: PASS (3.0.5.0)` |
| `v111.1` Release 构建 + 门禁 | **PASS** | `STS2_Things.dll` **`0w/0e`**、`BaseLibBridge.dll` **`0w/0e`**、`Merchant bargain: PASS`、`SavedProperty cache: PASS (47 types)`、`Harmony target probe: PASS (3.0.5.0)` |
| Godot 4.5.1 共用 PCK 重导 | **PASS** | `Export log error lines: 0`，`687,977,204` B，逐字节一致写入 `build/v114.0` 与 `build/v111.1` |

### 3.2 原生 Godot 探针全量验收（`12/12` PASS · `15,624` 项显式计数 + `6` 组无计数器 Boss/地图全量套件）

| 探针套件 | `v114.0` 结果 | `v114.0` 摘要 / `stderr` | `v111.1` 结果 | `v111.1` 摘要 / `stderr` |
| --- | :-: | --- | :-: | --- |
| `SunAndMoon` (`--sun-and-moon-actions`) | **PASS** | Moon `200` → Sun `235` → Eclipse `265` + A9 4P + **M1** 全绿 · `err=4,129B`* | **PASS** | 同左 · `err=4,129B`* |
| `ImaginationBeast` (`--imagination-beast-actions`) | **PASS** | 全 9 序列 + 12 奇珍 + **I1/I2** + 死亡回顾全绿 · **`err=0B`** | **PASS** | 同左 · **`err=0B`** |
| `JourneyMap` (`--journey-map-verify`) | **PASS** | 5/5 铁路/双 Boss/A10/Act4 全绿 · `err=124B`† | **PASS** | 同左 · `err=124B`† |
| `ExtendedParty` | **PASS** | **`404`** assertions · **`err=0B`** | **PASS** | **`404`** assertions · **`err=0B`** |
| `JourneyEvents` | **PASS** | **`4,205`** assertions · **`err=0B`** *(加载确认 `v3.0.5 (v114.0)`)* | **PASS** | **`4,205`** assertions · **`err=0B`** *(加载确认 `v3.0.5 (v111.1)`)* |
| `JourneyProps` (`opengl3`) | **PASS** | **`3,203`** checks · `err=244B`† | **PASS** | **`3,203`** checks · `err=244B`† |
| **合计（`12/12`）** | **6/6** | **`7,812`** 项显式计数 + 3 套 Boss/地图全绿 | **6/6** | **`7,812`** 项显式计数 + 3 套 Boss/地图全绿（双版合计 **`15,624`**） |

- `*` `SunAndMoon.err`（`4,129B`）已核实仅为既有桩测行 `SunAndMoonActionRegression.cs:1489` 实例化无骨架 `NHangingCreatureVisuals` 时触发的 1 条 `WARNING: native STS2_Things SpineSprite did not load its skeleton data`，零报错。
- `†` `JourneyMap.err`（`124B`）与 `JourneyProps.err`（`244B`）均为既有的 Godot 退出清理告警（`ObjectDB instances leaked at exit` / `3 RIDs of type "CanvasItem" were leaked`）。

### 3.3 诚实验证边界

1. 全部验证均基于 headless / OpenGL 3 原生 Godot 4.5.1 探针、双版本隔离构建与精确数学仿真；未运行实机完整通关局、真实多机联机局或 `intentgraph2` 外部模组实机图鉴渲染（`intentgraph.json` 合同已通过 `verify_project.py --pck` 与 `sts2_localization_audit` 校验）。
2. 未改动版本号（`3.0.5`），未重打 `build/unified/`，未安装至 Steam `mods/` 或触碰玩家存档，未推送 Steam 工坊 / GitHub / Cloudflare R2。

---

## 四、动效 GIF 说明

本轮为**纯数值回调与高进阶层数/力量/活力微调**（未改动任何贴图、Spine 骨架、动画片段、着色器、UI 或粒子 VFX），按仓库交付规范无需录制或附带 `.gif` 动效预览；可视化验收以 1.1 节四联对照总览图 [`journey-bosses-balance-20261209.png`](../previews/journey-bosses-balance-20261209.png) 呈现。
