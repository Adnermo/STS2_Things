# 第三幕「征程（`ThingsJourney`）」全 21 组遭遇柔和平衡与 Bug 修复交付（基于 `2026-12-05` 基准）

- **日期**：2026-12-06
- **版本基线**：`STS2_Things v3.0.0`（未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本同步构建与全量探针验收
- **需求来源**：承接 [journey-act3-balance-20261205.md](journey-act3-balance-20261205.md)（首次第三幕大平衡）与玩家反馈（三层输出偏高、希望战斗略微轻松化），统一收束全 21 组遭遇 + 并行武装车厢（`TrainParallelForest`），消除 [combat-polish-and-act3-nerf-20261206.md](combat-polish-and-act3-nerf-20261206.md) 局部重砍（`-20~32%`）与双 Boss 血量膨胀（`650/900`）导致的「倒沙漏 / 三段割裂」，并修复复审实锤的 P0/P1/P2 机制与联机 Bug。
- **交付边界**：未安装至玩家 Steam `mods/` 目录，未运行 `scripts/export_pck.ps1` 或重新导出 `.pck` / 打包 `dist/`，未推送 Steam 工坊 / GitHub / Cloudflare R2，未改动版本号（`3.0.0`），完整保留全部非第三幕改动（固定体型 `CanChangeScale => false`、倒悬茧、异彩史莱姆分裂击晕、BGM、宣传片等）以及 `12-06` 的良性第三幕机制优化。

---

## 一、成品（Finished Artifacts）

### 1.1 第三幕柔和平衡与削峰四联总览图

![STS2_Things 第三幕「征程」全 21 组遭遇柔和平衡总览](../previews/journey-act3-balance-20261206.png)

- 预览图路径：[`docs/previews/journey-act3-balance-20261206.png`](../previews/journey-act3-balance-20261206.png)（`516,950` bytes，SHA-256 `D21ED084C012C4A758AB5C11E9DAE23A15FF6DF5058CB4F9EE11B4C65F700D16`）

### 1.2 核心修改文件索引（61 份源码 + 7 份配置/本地化 + 24 份探针）

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **平台缝隙 & 路由（2）** | [`Platform/Sts2VersionSeam.cs`](../../STS2_Things/Platform/Sts2VersionSeam.cs)、[`Map/Journey/JourneyEncounterRouter.cs`](../../STS2_Things/Map/Journey/JourneyEncounterRouter.cs) | 新增 `ApplyDamageMultiplicativeLate` 跨版本辅助消除内容层 `#if STS2_V113_1`；新增基于原生 `MapPointHistory` 回溯的 `HasPendingForcedEliteChoice` 防止事件强制精英（`ThingsAbruptDeck` / `ThingsEclipsedSundial`）被铁道精英站绕过 |
| **弱怪（5）** | [`ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs)、[`ThingsStainedGlassSparrow.cs`](../../STS2_Things/Monsters/ThingsStainedGlassSparrow.cs)、[`ThingsPrismRefractionPower.cs`](../../STS2_Things/Powers/ThingsPrismRefractionPower.cs)、[`ThingsMisprintTypeImp.cs`](../../STS2_Things/Monsters/ThingsMisprintTypeImp.cs)、[`ThingsBladeTypeStampPower.cs`](../../STS2_Things/Powers/ThingsBladeTypeStampPower.cs) | 四体降血提节奏（`165→148` A0）+ 镀层改用 `MultiplayerCompat`；彩窗雀/活字偶从 `12-06` 过度削弱微回调至 `12-05` 约 `-10%`；保留活字偶单/多人每回合 `3` 次封顶并将 `DeadlyStrengthGain` `3→2`（消 A9 T1–T3 `105→90` 刺点）；`PrismRefraction` 迁移至 `Sts2VersionSeam` |
| **走廊常规（12）** | [`ThingsArsonist.cs`](../../STS2_Things/Monsters/ThingsArsonist.cs)、[`ThingsSunTotem.cs`](../../STS2_Things/Monsters/ThingsSunTotem.cs)、[`ThingsMoonTotem.cs`](../../STS2_Things/Monsters/ThingsMoonTotem.cs)、[`ThingsLanternSnuffer.cs`](../../STS2_Things/Monsters/ThingsLanternSnuffer.cs)、[`ThingsTimewarpPocketwatch.cs`](../../STS2_Things/Monsters/ThingsTimewarpPocketwatch.cs)、[`ThingsTimewarpClockPower.cs`](../../STS2_Things/Powers/ThingsTimewarpClockPower.cs)、[`ThingsTwinAstrolabe.cs`](../../STS2_Things/Monsters/ThingsTwinAstrolabe.cs)、[`ThingsAstrolabeMoonFacePower.cs`](../../STS2_Things/Powers/ThingsAstrolabeMoonFacePower.cs)、[`ThingsCorridorMason.cs`](../../STS2_Things/Monsters/ThingsCorridorMason.cs)、[`ThingsCrumblingPillar.cs`](../../STS2_Things/Monsters/ThingsCrumblingPillar.cs)、[`ThingsUnframedPortrait.cs`](../../STS2_Things/Monsters/ThingsUnframedPortrait.cs)、[`ThingsStillLifeFrame.cs`](../../STS2_Things/Monsters/ThingsStillLifeFrame.cs) | 全员锚定 `12-05` 柔和下调约 `-10% ~ -14%`；**完整保留**怀表 `12-06` 午夜减半/灾厄免疫/临时力量隔离重做并补 `ExternalCombatSimulationGuard`、降怀表血量 `240→216` 与午夜力/盾 `5/6→4/5`、`35/45→26/34`；图腾减盾提速防拖沓；熄灯/石匠/肖像微回稳并保留石匠崩塌 `22/26` |
| **列车常规 & 并行车厢（12）** | [`ThingsJourneyPropCatalog.cs`](../../STS2_Things/Features/JourneyProps/ThingsJourneyPropCatalog.cs)、[`ThingsJourneyPropRegistry.cs`](../../STS2_Things/Features/JourneyProps/ThingsJourneyPropRegistry.cs)、[`ThingsCombatPropMonster.cs`](../../STS2_Things/Monsters/ThingsCombatPropMonster.cs)、[`ThingsTicketInspector.cs`](../../STS2_Things/Monsters/ThingsTicketInspector.cs)、[`ThingsTicketSeller.cs`](../../STS2_Things/Monsters/ThingsTicketSeller.cs)、[`ThingsDiningCarWaiter.cs`](../../STS2_Things/Monsters/ThingsDiningCarWaiter.cs)、[`ThingsDiningCart.cs`](../../STS2_Things/Monsters/ThingsDiningCart.cs)、[`ThingsTableMannersPower.cs`](../../STS2_Things/Powers/ThingsTableMannersPower.cs)、[`ThingsConductorsBento.cs`](../../STS2_Things/Cards/ThingsConductorsBento.cs)、[`ThingsTeapotHermitCrab.cs`](../../STS2_Things/Monsters/ThingsTeapotHermitCrab.cs)、[`ThingsSootSeagull.cs`](../../STS2_Things/Monsters/ThingsSootSeagull.cs)、[`ThingsBeakSnatchPower.cs`](../../STS2_Things/Powers/ThingsBeakSnatchPower.cs) | 并行车厢 `2×3/2×4 → 2×2/2×3`（`4/6`）、和平检票期间停火、补登茶壶蟹与移除死项 `brake_fiend`、改用 `MultiplayerCompat`；保留检票员 `12-06` 招式与杂票 `2` 张/`20G`；餐车击毁改为侍者 **`+1` 力 + `2` 易伤**（消除砸车陷阱）、`ComputeTabThreshold` 平滑为 `ceil(P/2)×3+1`、便当治疗 `30→20` 且联机柔和缩放（`4P:50, 8P:90` 替代 `144/288`）；茶壶蟹 A9 沸壳 **`+2→+1`**、微裁攻盾；海鸥叼牌改按存活人数 + `ExternalCombatSimulationGuard` |
| **精英（14）** | [`ThingsEclipseDevourer.cs`](../../STS2_Things/Monsters/ThingsEclipseDevourer.cs)、[`ThingsVakuuRemnant.cs`](../../STS2_Things/Monsters/ThingsVakuuRemnant.cs)、[`ThingsVakuuCommandCards.cs`](../../STS2_Things/Cards/ThingsVakuuCommandCards.cs)、[`ThingsGreedyTome.cs`](../../STS2_Things/Monsters/ThingsGreedyTome.cs)、[`ThingsBrakeFiend.cs`](../../STS2_Things/Monsters/ThingsBrakeFiend.cs)、[`ThingsTrainSpeedPower.cs`](../../STS2_Things/Powers/ThingsTrainSpeedPower.cs)、[`ThingsCoalbellyFurnace.cs`](../../STS2_Things/Monsters/ThingsCoalbellyFurnace.cs)、[`ThingsCorsairGalleon.cs`](../../STS2_Things/Monsters/ThingsCorsairGalleon.cs)、[`ThingsCorsairZipline.cs`](../../STS2_Things/Monsters/ThingsCorsairZipline.cs)、5 份 `ThingsCorsair*Bot.cs` | 蚀日微回稳至 `290/314`；**瓦库残骸**修 6 处 `Deadly→Tough`、修 2P–8P 3 张易伤牌 `SkipNextDurationTick`、修 `PlatingPower` `Decrement=1m` 防蒸发、去 `Unpowered` 盾/疗 `1/N` 双重削弱（保留 29 牌构筑）；**贪婪巨著**微降攻血 + 改增量小数累计根除减员力量暴冲；**司闸鬼** `2P→3P` 牌/档且红线弃牌 `2→1`；**胃炉**轻裁攻血配 `4/6` 车厢；**海盗船**保留 `MaxLivingBots=3`/铁盾不贴锚座/水手长 A9 `+1`，船体与 5 机兵回稳至 `12-05` 约 `-12~15%`，**双锚座 `66–72 → 42–46`** 使砍缆有战术价值，补齐火枪/水手长 `IsPlayer` 守卫 |
| **Boss & Dread（16）** | [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs)、`Monsters/ImaginationForms/*.cs`（7 份）、[`ThingsFlowingScribblesPower.cs`](../../STS2_Things/Powers/ThingsFlowingScribblesPower.cs)、[`ThingsMaximalismPower.cs`](../../STS2_Things/Powers/ThingsMaximalismPower.cs)、[`ThingsMoonCelestial.cs`](../../STS2_Things/Monsters/ThingsMoonCelestial.cs)、[`ThingsSunCelestial.cs`](../../STS2_Things/Monsters/ThingsSunCelestial.cs)、[`ThingsEclipseCelestial.cs`](../../STS2_Things/Monsters/ThingsEclipseCelestial.cs)、[`ThingsSyzygyCoronaPower.cs`](../../STS2_Things/Powers/ThingsSyzygyCoronaPower.cs)、[`ThingsLunarFrostPower.cs`](../../STS2_Things/Powers/ThingsLunarFrostPower.cs)、[`ThingsSolarScorchPower.cs`](../../STS2_Things/Powers/ThingsSolarScorchPower.cs)、[`Platform/Dread/ThingsBossDominions.cs`](../../STS2_Things/Platform/Dread/ThingsBossDominions.cs) | **想象之兽** `650/690/735D → 515/550/575D`，**日月曀** `900/939/999D → 160+190+210 = 560/600/635D`（A10 连战 `1,629 → 1,150`，4P `8,469 → 5,980`）；全形态/阶段伤害柔和下调约 `-10~12%`；**修复双 Boss `BeforeFlush` 格挡被 `ClearBlock()` 清零 Bug**（延后至 `AfterSideTurnStart(Enemy)` 发放并调低基值至 `3/4/5D` 与 `4/6`）；极繁负面计数封顶 `6`、多人镀层保底 `max(base, P+1)`；日月 `Syzygy` 熔牌每回合至多 `+1` 层、移除 P3-T1 空转易伤、月霜/日灼折磨上限 **`4` 张**；`SunAndMoonDominion` `18` `Unpowered` → **`8` `Move` 盾**，并按种子 `50/50` 轮选 `ImaginationBeastDominion` |
| **本地化 & 意图图（7）** | [`intentgraph.json`](../../STS2_Things/intentgraph.json)、`localization/{zhs,eng}/{ascension,powers,intentgraph}.json` | 更新 `intentgraph.json` 4 怪 14 组 `moveReplacements`（四体、餐车侍者、曀、司闸鬼）；双语 `intentgraph.json` 各同步 **68 键**（含修正纵火者假保留、瓦库 4 手上限）；双语 `powers.json` 同步 8 项能力（含修崩岩柱旧值 `30→22`、刃字印静态上限 `3`）；双语 `ascension.json` 更新日月支配 `18→8` 格挡 |
| **回归探针（24 份）** | `tools/CaveGodProbe/*.cs`（19 份）+ `TimewarpPocketwatchProbe` / `VakuuRemnantProbe` / `ExtendedPartyProbe` / `JourneyPropsProbe` / `JourneyEventsProbe` | 全量同步新数值并新增多项专项回归（双 Boss 跨 `ClearBlock()` 留盾、`Syzygy` 4P `+1/round`、10 牌手牌上限 `4`、和平检票车厢停火、贪婪巨著 `4P→2P` 减员不跳力、瓦库 A8 枚举 / 2P 易伤存活 / `Decrement=1m`、叼牌存活人数、`ExternalCombatSimulationGuard`、餐车砸车 `2` 易伤 + 便当缩放）；顺带修复 `TetraConstructActionRegression.cs:888` 空 `async` `CS1998` |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam `mods/`）

| 目标版本 | 文件 | 大小 (Bytes) | SHA-256 | 备注 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,991,872` | `0852D428DEF317B8D3D2A3F044752C5E228E251783EF1291F0DF42C9D1F03662` | 本轮新编（0w/0e） |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0` | 本轮新编（0w/0e） |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `A57C3BD95555244F7F404BE905186D9D998E2A1F6A67973922BBAFFEE475694B` | 版本 `3.0.0` 未变 |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,943,232` | `A4D10ADF9686D9E6BBEAA45BE8E3F016428486DFB67AC6E558C14B637748A706` | 本轮新编（0w/0e） |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `4D254FF68A2FE09126182BC6A85C544C41AC9F57DAD5B018D58348B1497143F8` | 本轮新编（0w/0e） |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` | 版本 `3.0.0` 未变 |

> **PCK 说明（诚实边界）**：遵循本轮边界未运行 `export_pck.ps1`；`v114.0` 使用 `-ReusePck`、`v111.1` 使用 `-SkipPck`。全量 48 次原生探针通过 `THINGS_PROBE_PCK` 挂载完整包 `build/unified/STS2_Things.pck`（`810,591,348` bytes，因既有 `build/v114.0/STS2_Things.pck` 为 `649,827,972` bytes 的精简/外部包）。新修改的 `intentgraph.json` 与 `localization/{zhs,eng}/{ascension,powers,intentgraph}.json` 已落盘源码并通过静态/MCP 审计，**下次打正式分发包时需执行一次完整 PCK 导出**以将其打入 `.pck`。

---

## 二、设计（Design & Exact Tuning Table）

### 2.1 三段基线对比原则
- **锚点**：`2026-12-05` 首次三层大平衡（已对齐原版 `Glory` `v0.114.0`）。
- **伤害口径**：相对 `12-05` 整体统一下调约 **`-10% ~ -14%`**（比原版 `Glory` 略温和、消除高压暴毙刺点，同时将 `12-06` 过度重砍 `-20~32%` 的 8 组遭遇回拉至同一匀称曲线）。
- **血量与节奏轻松化**：相对 `12-05` 适度下调约 **`-5% ~ -12%`**；将双 Boss 从 `650/900` 回调至略低于 `12-05` 的 **`515/560`（A0）/ `550/600`（A8）/ `575/635`（Dread）**；保留 `ThingsPurityPower` 加速消耗 `RegenPower`（既有探针 `ImaginationBeastActionRegression.cs:2664-2672` 明确记录为既定协同且利好玩家）。

### 2.2 全 21 组「征程」遭遇调优前后总表（1P：`A0 / A8–A9`）

| # | 池 | 遭遇 | `12-05` HP | 改前磁盘 HP | **新 HP `A0 / A8`** | 核心 DPT（新 `A0 / A9`） | 关键数值 / 机制 / Bug 改动 |
| :-: | :-: | --- | --- | --- | --- | --- | --- |
| 1 | 弱 | **四体→六体** `TetraConstruct` | `165 / 180` | `165 / 180` | **`148 / 162`** *(66+82 / 72+90)* | `10.8 / 12.5` *(T2 转)* | 击 `20/23→18/21`、`24/28→22/25`，力 `4/5→3/4`，盾 `10/12→8/10`、`12/15→10/12`，六体镀 `4/5→3/4`；镀层改用 `MultiplayerCompat` |
| 2 | 弱 | **彩窗雀 ×3** `StainedGlassSparrow` | `120 / 132` | `99 / 111` | **`108 / 120`** *(34–38 / 38–42)* | `23.8 / 27.8` *(逐杀 `11.2/13.5`)* | 啄 `8/10→9/11`（原 `10/12`），保留旋风 `3/4×2` 与齐鸣盾 `5/6`；`PrismRefraction` 迁至 `Sts2VersionSeam` |
| 3 | 弱 | **活字偶 ×2** `MisprintTypeImp` | `124 / 136` | `104 / 114` | **`112 / 124`** *(54–58 / 60–64)* | `22.0 / 25.3` *(2 刃/T)* | 保留 1P+MP `3` 次上限与 `12-06` 招式；**刃印 A9 力 `+3→+2`**（A9 满触发 T1–T3 **`105→90`**，峰值 `41→35`） |
| 4 | 廊 | **纵火者** `Arsonist` | `195 / 210` | `195 / 210` | **`180 / 195`** | `13.3 / 15.7` *(不含灼伤)* | 点燃 `14/16→12/14`、扫 `18/21→16/18`、盾 `14/18→12/15`、爆发 `9/11→8/9×2`；修正 `intentgraph` 假保留文案 |
| 5 | 廊 | **日月图腾 ×2** `Sun/MoonTotem` | `196 / 212` | `196 / 212` | **`176 / 192`** *(88/96 ×2)* | `12.3 / 14.5` *(杀 1 `8.3/9.8`)* | 盾 `7/9→6/7`、固守 `6/8→5/6`、耀斑/月斩 `22/25→19/22`（加成 `24/28`）、狂暴 `12/15盾+3/4力 → 10/12盾+2/3力` |
| 6 | 廊 | **巡夜熄灯吏** `LanternSnuffer` | `205 / 220` | `172 / 186` | **`184 / 198`** | `13.0 / 16.0` *(T4 `26/34`)* | 三熄 `12/14/11`（A9 `14/16/13`）、乱挥 `7/8×2`、T6/T7 `12/14`；保留盾 `10/12` 与力 `2/3`、`4/5` |
| 7 | 廊 | **时扭怀表** `TimewarpPocketwatch` | `240 / 260` | `240 / 260` | **`216 / 234`** | `14.3 / 17.3` *(1 午夜 `17.3/21.2`)* | **保留 12-06 午夜重做**；回响 `6/7→5/6×3`、涟漪盾 `18/22→15/18`、钟摆 `22/26→19/23`、午夜力 `5/6→4/5`、盾 `35/45→26/34` |
| 8 | 廊 | **双面星盘** `TwinAstrolabe` | `186 / 202` | `186 / 202` | **`176 / 192`** | `14.5 / 17.0` *(每 T 翻 `10/12`)* | 烈日 `21/24→18/21`、月屏 `12/14+18/22盾 → 11/13+15/18盾`、技能盾 `4/5→3/4`；保留 `28/32` 翻面 |
| 9 | 廊 | **石匠 + 拱柱** `CorridorMason` | `229.5 / 249` | `191 / 208` | **`205 / 223`** *(54+151 / 60+163)* | `12.7 / 14.0` | 凿 `15/17`、连锤 `8/9×2`、柱盾 `10/12`、重建 `44→36→30`（A8 `48→40→34`）；保留崩塌 `22/26` 并修正 `powers.json` 旧值 `30→22` |
| 10 | 廊 | **越框肖像 + 框** `UnframedPortrait` | `240 / 263` | `198 / 217` | **`212 / 232`** *(52+160 / 58+174)* | `19.5 / 22.5` *(T1 杀框 `16.3/18.3`)* | 肖像劈 `13/15`、甩盾 `7/9`、入画 `9/11`、狂乱 `9/10×2`、破框 `19/22`；陪框涂金 `10/13`、腐 `7/8`、刷 `6/8+7/9全盾` |
| 11 | 车 | **检票员 + 售票** `TicketInspector` | `259 / 279` | `214 / 233` | **`226 / 246`** *(146+80 / 158+88)* | `19.8 / 26.2`<br/>*(含车 `24.2/32.7`)* | 保留 `12-06` 柔和招式与杂票 `2` 张/`20G`；**和平验票期间并行车厢停火（T1 0 伤）** |
| 12 | 车 | **餐车侍者 + 车** `DiningCarWaiter` | `247 / 267` | `247 / 267` | **`220 / 240`** *(必杀 `171/185`)* | `16.0 / 18.3` *(吃 1/T)*<br/>*(掀桌+车 `26.0/31.7`)* | 全攻约 `-13%`（开餐/续菜 `12/14`、掀桌 `20/24`、茶 `9/10×2`、账单 `24/28`、砸盘 `16/18`）；**砸车改给 `+1` 力 + `2` 易伤**；账单 `ceil(P/2)×3+1`；**便当 `20` 温和联机缩放（`4P:50, 8P:90`）** |
| 13 | 车 | **茶壶蟹×2 + 鸥** `TeapotSeagull` | `175 / 193` | `175 / 193` | **`161 / 179`** *(51×2+59 / 57×2+65)* | `19.3 / 23.3` *(破盾)*<br/>*(未破+车 **`30.3/36.3`**)* | **A9 沸壳 `+2→+1`**（未破+车 A9 **`49.0→36.3`**，低于原版上限 `47.3`！）；蟹攻 `5/6·4/4×2·6/8`、盾全 `-1`；鸥攻 `7/9·5/7·8/10`；叼牌改按 `livingPlayers` |
| 14 | 廊精 | **衔日食影兽** `EclipseDevourer` | `330 / 355` | `270 / 292` | **`290 / 314`** | `20.0 / 23.5` | T1 `16/18+12/15`、T2 `17/20+14/17`、T3 `13/16+15/19`、T4 `11/13×2+12/15`、T5 `24/28`；保留力/食冕 `4/5` |
| 15 | 廊精 | **瓦库残骸** `VakuuRemnant` | `260 / 280` | `260 / 280` | **`250 / 270`** | `~2` *(反客为主)* | **修 6 处 `Deadly→Tough`**、**修 3 张 2P–8P `1` 易伤 0 回合失效**、**修镀层 `Decrement=1m`**、**移除 `Unpowered` 盾/疗 `1/N` 双重削弱**（4P `SiphonVitality` `4→16 HP`）；保留 29 牌构筑 |
| 16 | 廊精 | **贪婪巨著** `GreedyTome` | `270 / 290` | `270 / 290` | **`250 / 270`** | `16.3 / 19.7` *(1 吞)* | 咬页 `22/25→19/22`、砸脊 `14/16→13/15`、飞页 `7/8→6/7×3`；**增量小数累计吞噬力量消除减员跳档** |
| 17 | 车精 | **司闸鬼** `BrakeFiend` | `287 / 309` | `287 / 309` | **`266 / 287`** *(260–272 / 280–294)* | `17.7 / 21.7` *(4 cpt)* | **每档需牌 `2P→3P`**（1P `3`/4P `12`，消除 T2 常规出牌误触红线）、**红线弃牌 `2→1`**；提速 `11/13+10/14`、甩链 `6/7`、压程 `16/19`、急刹 `10+3G / 12+4G`（5 档 `25/32`）、增压 `9/11+12/15` |
| 18 | 车精 | **燃煤胃炉** `CoalbellyFurnace` | `285 / 306` | `285 / 306` | **`269 / 289`** *(262–276 / 282–296)* | `17.7 / 22.0` *(T4 炸+车)*<br/>*(不炸+车 `22.5/27.3`)* | 喷渣 `14/16+18/22 → 12/14+15/19`、溅火星 `8/9→7/8`、汽笛 `24/28→21/25`；叠加常驻并行车厢 `6/8→4/6` |
| 19 | 车精 | **铁帆海盗船** `CorsairGalleon` | `256 / 277` | `217 / 236` | **`233 / 252`** *(226–240 / 244–260)* | `~14.2 / ~17.5` *(估算·杀 1 兵/T)* | 保留 `MaxLivingBots=3`/铁盾不贴锚座/水手长 A9 `+1`；船跳帮 `8/10`、放索 `12/15`、重炮 `16/19+14/17`；**双锚座 `66–72/72–80 → 42–46/46–52`**；5 机兵血/攻/盾回稳至 `12-05` 约 `-15%` |
| 20 | Boss | **想象之兽** `ImaginationBeast` | `550 / 585 / 620D` | `650 / 690 / 735D` | **`515 / 550 / 575D`** | `~16.2 / ~18.6` *(9T 估算)* | 全 8 态伤害约 `-10%`（现实 `18/9×2/22`）；**修 `BeforeFlush` 涂鸦盾清零**（延后敌回合初生效，基值 **`3/4/5D`**）；极繁负面封顶 `6` + 多人镀层保底 `max(base,P+1)`；修字符态 Dread 盾 `+3→+4` |
| 21 | Boss | **杰作 日·月 / 曀** `SunAndMoon` | `590 / 640 / 700D` | `900 / 939 / 999D` | **`560 / 600 / 635D`** *(160+190+210)* | 活跃 `19.8 / 21.5`<br/>*(含转场 `15.8/17.2`)* | **A10 双 Boss 连战 `1,629→1,150`（4P `8,469→5,980`）**；全 3 态伤害约 `-12%`（钻石环 `6/7+4×层`，峰 `38/40/42D`）；**修 `BeforeFlush` 燃蚀盾清零**（基值 **`4/6`**）；`Syzygy` 熔牌 **`+1`/回合封顶**；删 P3-T1 空转易伤；月霜/日灼上限 **`4` 张** |

*(注：#19 海盗船与 #20 想象之兽 9T DPT 标 `~` 者为基于精确单招变化对 `2026-12-06` 蒙特卡洛/循环基线的解析估算值，其余 19 组均经 `verify_act3_math.py` 逐回合精确验算。)*

---

## 三、衍生物（Verification & Derivatives）

### 3.1 静态门禁与双版本构建

| 检查项 | 结果 | 详情 |
| --- | :-: | --- |
| `verify_project.py`（源码 + `intentgraph.json`） | **PASS** | 内容层 0 处 `#if STS2_V113_1`（已迁入 `Sts2VersionSeam`） |
| `sts2_localization_audit` — `powers.json` | **PASS** | `414` 键，`0` 问题 |
| `sts2_localization_audit` — `intentgraph.json` | **PASS** | `356` 键（含双语各 `68` 键 1:1 同步），`0` 问题 |
| `sts2_localization_audit` — `ascension.json` | **PASS** | `10` 键，`0` 问题 |
| `sts2_localization_audit` — `cards.json` | **PASS** | `126` 键，`0` 问题 |
| `build.ps1 -TargetVersion v114.0 -ReusePck` | **PASS** | `0` 警告 `0` 错误；FMOD / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（47 类）/ `Harmony`（`3.0.0.0`）全绿 |
| `build.ps1 -TargetVersion v111.1 -SkipPck` | **PASS** | `0` 警告 `0` 错误；FMOD / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（47 类）/ `Harmony`（`3.0.0.0`）全绿 |

### 3.2 双版本全量原生探针验收表（24 组 × 2 版本 = **48 / 48 PASS**）

> 单版明确计数断言合计 **`10,731`** 项，双版本合计 **`21,462`** 项（另加 12 组 × 2 = **24 次**以 `PASS` 横幅结项的完整行为回归）。全部探针均挂载完整 `build/unified/STS2_Things.pck` 与各自版本的隔离 `SlayTheSpire2.pck`（`JourneyPropsProbe` 源码 L83 默认读 Steam `SlayTheSpire2.pck`）。

| # | 探针套件 | 工程 | `v114.0` | `v111.1` | 断言数 / 关键覆盖 |
| :-: | --- | --- | :-: | :-: | --- |
| 1 | `JourneyEvents` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **4,188**（含双面星盘 `176 HP` 与 26 征程事件） |
| 2 | `JourneyProps` (`opengl3`) | 独立 | **PASS** (`exit=0`) | **PASS** (`exit=0`) | **3,203**（含和平检票停火 + `2×2 / 2×3` 扫射 + 渲染避让） |
| 3 | `VakuuRemnant` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **753**（含 6×A8 枚举、2P 易伤存活、`Decrement=1m`、1× 盾/疗） |
| 4 | `CorsairGalleon` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **722**（`226–240` 船、`42–46` 锚座、`MaxLivingBots=3`） |
| 5 | `ExtendedParty` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **403**（含 `ComputeCardsPerGear` `3/12/48` 与 16P） |
| 6 | `CoalbellyFurnace` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **372**（`262–276` HP、4P `MaxPressure=10`） |
| 7 | `UnframedPortrait` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **371**（`156–164` / `50–54` HP、4P 破框 `20`） |
| 8 | `DiningCarWaiter` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **232**（砸车 `2` 易伤 + `+1` 力、账单 `4/4/7/7/10/10/13/13`、便当 `20..90`） |
| 9 | `MisprintTypeImps` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **214**（`54–58` HP、A0/A9 刃印均 `+2` 上限 `3` 次） |
| 10 | `TeapotSeagull` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **107**（A9 沸壳 `+1`、叼牌按存活人数 `4→3→2`、模拟守卫） |
| 11 | `BrakeFiend` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **93**（`3P` 牌/档、红线弃 `1`、急刹 `25/32`） |
| 12 | `TicketInspector` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **73**（`142–150` / `76–84` HP、杂票 `2` 张/`-20G`） |
| 13 | `TimewarpPocketwatch` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | 7 套件（含午夜减半/灾厄免疫新 A0 `+4` 力 Subcase D/F） |
| 14 | `TetraConstruct` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | P1 `66/72` + P2 `82/90`、4P 六体镀层 `14` |
| 15 | `StainedGlassSparrows` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `34–38` HP、啄 `9/11`、折射 `19/40` |
| 16 | `Arsonist` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `180/195` HP、`12/16/12盾/20` |
| 17 | `SunMoonTotems` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `88/96` HP、`6/5` 盾、`24` 耀斑/月斩 |
| 18 | `LanternSnuffer` | `CaveGodProbe` | **PASS*** (`exit=0`) | **PASS*** (`exit=0`) | `184/198` HP、A0/A9 全 8 回合 |
| 19 | `TwinAstrolabe` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `176/192` HP、烈日 `18/21`、月屏 `11+15` |
| 20 | `CorridorMason` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `54+151` HP、崩塌 `22`、重建 `44→36` |
| 21 | `EclipseDevourer` | `CaveGodProbe` | **PASS*** (`exit=0`) | **PASS*** (`exit=0`) | `290/314` HP、A0/A9 T1–T5 |
| 22 | `GreedyTome` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `250/270` HP + 新增 Suite 5 `4P→2P` 减员不跳力 |
| 23 | `ImaginationBeast` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `515/550/575D`、跨 `ClearBlock()` 留盾、`MaxTrackedDebuffs=6`、4P 镀层 `5` |
| 24 | `SunAndMoon` | `CaveGodProbe` | **PASS*** (`exit=0`) | **PASS*** (`exit=0`) | `160→190→210`、跨 `ClearBlock()` 燃蚀盾、4P `Syzygy +1/T`、10 牌上限 `4`、支配 `8 Move` 盾 |

> **`*` 非零 `stderr` 诚实说明**：`LanternSnuffer`（既有 Spine 骨架缺 `power_up` 警告）、`EclipseDevourer`（既有合成 `RunManager.IsSingleplayerOrFakeMultiplayer` 警告）、`SunAndMoon`（既有离屏 mock `NCard` 缺 `%AncientBorderGlassOverlay` 节点报错）及 `JourneyProps`（3 条 `Asset not cached` 与 OpenGL 退出信息）均为既有无头/离屏探针日志，与本轮数值改动无关；全部进程退出码均为 `0` 且完整输出 `PASS`。

### 3.3 未执行项
- 未重新导出 `STS2_Things.pck`（本地化/意图图变更待下次打包 `export_pck` / 完整 `build.ps1` 时合入 `.pck`）。
- 未安装至 Steam `mods/`，未启动完整 Steam 客户端手工通关或进行真实网络联机试玩。
- 未改动事件奖励本身与瓦库 29 张指令牌的攻击/非攻占比（若后续希望瓦库理智出牌时更有进攻压迫感，可再单独增补攻击牌）。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮为**纯数值平衡、多人缩放、进阶枚举、机制 Bug 修复与本地化/意图图同步**，未修改任何怪物立绘、Spine 骨骼/附件、Shader、VFX、镜头或动画时序，因此不另行导出循环 `.gif`；视觉与动效基线继续沿用各遭遇对应历史交付文档。
