# 第三幕「征程（The Journey）」全 21 组遭遇数值对齐与多人联机平衡调优交付

- **日期**：2026-12-05
- **版本基线**：`STS2_Things v2.0.13`（未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本同步构建与验收
- **需求来源**：深度调研原版《杀戮尖塔 2》第三幕「荣耀（`Glory`）」强度基准，将第三幕「征程（`ThingsJourney`）」全部 21 组遭遇（3 弱敌 / 7 长廊常规 / 3 列车常规 / 3 长廊精英 / 3 列车精英 / 2 Boss）的 1P（`A0` / `A8–A9` / `Dread`）与多人联机（`1P–4P` & `5P+`）数值对齐原版第三幕区间，并同步修复审计发现的联机缩放失控、进阶枚举错位与 `IsPlayer` 守卫遗漏。
- **交付边界**：未安装至玩家 Steam `mods/` 目录，未推送 Steam 工坊 / GitHub / Cloudflare R2，未改动版本号（`2.0.13`），未触碰仓库内其余未提交工作区内容。

---

## 一、成品（Finished Artifacts）

### 1.1 第三幕对齐与 4P 联机修复总览图

![STS2_Things 第三幕「征程」全 21 组遭遇数值对齐原版「荣耀」总览](../previews/journey-act3-balance-20261205.png)

- 预览图路径：[`docs/previews/journey-act3-balance-20261205.png`](../previews/journey-act3-balance-20261205.png)（`574,295` bytes，SHA-256 `AF0B3DA66566F6ED2D3CF7591CFD6D3789A011BD24D9EEF15467CF2A249A6E55`）

### 1.2 核心修改文件索引

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **章节注释** | [`Acts/ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs) | 修正过时 XML 注释（`19 → 21` 遭遇，`1 → 3` 列车精英） |
| **弱怪（3 组）** | [`ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs)、[`ThingsStainedGlassSparrow.cs`](../../STS2_Things/Monsters/ThingsStainedGlassSparrow.cs)、[`ThingsMisprintTypeImp.cs`](../../STS2_Things/Monsters/ThingsMisprintTypeImp.cs)、[`ThingsBladeTypeStampPower.cs`](../../STS2_Things/Powers/ThingsBladeTypeStampPower.cs) | 下调超标血量（均值 `207.7 → 136.3` A0），补强四面构装体攻击压迫感与镀层 `P×M` 逆缩放，为错版铅字魔 `BladeTypeStamp` 增加联机每回合全队上限 `3` 次 |
| **长廊常规（7 组）** | [`ThingsArsonist.cs`](../../STS2_Things/Monsters/ThingsArsonist.cs)、[`ThingsSunTotem.cs`](../../STS2_Things/Monsters/ThingsSunTotem.cs)、[`ThingsMoonTotem.cs`](../../STS2_Things/Monsters/ThingsMoonTotem.cs)、[`ThingsLanternSnuffer.cs`](../../STS2_Things/Monsters/ThingsLanternSnuffer.cs)、[`ThingsTimewarpClockPower.cs`](../../STS2_Things/Powers/ThingsTimewarpClockPower.cs)、[`ThingsTimewarpPocketwatch.cs`](../../STS2_Things/Monsters/ThingsTimewarpPocketwatch.cs)、[`ThingsAstrolabeMoonFacePower.cs`](../../STS2_Things/Powers/ThingsAstrolabeMoonFacePower.cs)、[`ThingsCorridorMason.cs`](../../STS2_Things/Monsters/ThingsCorridorMason.cs)、[`ThingsUnframedPortrait.cs`](../../STS2_Things/Monsters/ThingsUnframedPortrait.cs)、[`ThingsCanvasRetreatPower.cs`](../../STS2_Things/Powers/ThingsCanvasRetreatPower.cs) | 补强偏刮痧常规输出（日月图腾 / 石匠 / 纵火犯 / 熄灯者），微调肖像画血量并按 `ScaleHpForMultiplayer` 缩放遁入画境阈值；时扭怀表新增 `CardsPerHour = livingPlayers`（保持 `00:00–23:00` 表盘）且午夜格挡改为 `ValueProp.Move`；补全 `CurrentSide == Player` 与 `IsPlayer` 守卫 |
| **列车常规（3 组）** | [`ThingsTicketInspector.cs`](../../STS2_Things/Monsters/ThingsTicketInspector.cs)、[`ThingsTicketSeller.cs`](../../STS2_Things/Monsters/ThingsTicketSeller.cs)、[`ThingsDiningCarWaiter.cs`](../../STS2_Things/Monsters/ThingsDiningCarWaiter.cs)、[`ThingsDiningCart.cs`](../../STS2_Things/Monsters/ThingsDiningCart.cs)、[`ThingsTableMannersPower.cs`](../../STS2_Things/Powers/ThingsTableMannersPower.cs)、[`ThingsConductorsBento.cs`](../../STS2_Things/Cards/ThingsConductorsBento.cs)、[`ThingsTeapotHermitCrab.cs`](../../STS2_Things/Monsters/ThingsTeapotHermitCrab.cs)、[`ThingsSootSeagull.cs`](../../STS2_Things/Monsters/ThingsSootSeagull.cs)、[`ThingsBeakSnatchPower.cs`](../../STS2_Things/Powers/ThingsBeakSnatchPower.cs) | 削减检票员/售票员与餐车组远超原版常规上限的血量与激怒爆发（检票员总血 `345 → 259`，激怒 A9 峰值 `92 → 47`）；茶壶蟹+海鸥小幅增血并修剪壁垒格挡堆叠；联机校准餐桌礼仪安抚碟数、便当治疗、净 ID 去重与叼牌击落次数 |
| **精英（6 组）** | [`ThingsEclipseDevourer.cs`](../../STS2_Things/Monsters/ThingsEclipseDevourer.cs)、[`ThingsVakuuRemnant.cs`](../../STS2_Things/Monsters/ThingsVakuuRemnant.cs)、[`ThingsVakuuCommandCards.cs`](../../STS2_Things/Cards/ThingsVakuuCommandCards.cs)、[`ThingsGreedyTome.cs`](../../STS2_Things/Monsters/ThingsGreedyTome.cs)、[`ThingsTrainSpeedPower.cs`](../../STS2_Things/Powers/ThingsTrainSpeedPower.cs)、[`ThingsCoalbellyFurnace.cs`](../../STS2_Things/Monsters/ThingsCoalbellyFurnace.cs)、[`ThingsBoilerPressurePower.cs`](../../STS2_Things/Powers/ThingsBoilerPressurePower.cs)、[`ThingsVolatileKegPower.cs`](../../STS2_Things/Powers/ThingsVolatileKegPower.cs)、[`ThingsCorsairPowderBot.cs`](../../STS2_Things/Monsters/ThingsCorsairPowderBot.cs) | 补强蚀日吞噬者血量与攻势；瓦库残骸锁定精确镀层/人工制品层数并修正 `GildedBinding` 进阶枚举；贪婪魔典改用累计人均向上取整力量；刹车恶魔每档需牌 `1+P → 2P`；燃煤胃炉略降血量匹配常驻并行车厢并将爆压上限改为 `2+2×存活人数`；火药桶联机反噬/溅射按 `P×1.2` 缩放维持单人同比例收益 |
| **Boss（2 组）** | [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs)、`Monsters/ImaginationForms/*.cs`（7 份）、[`ThingsFlowingScribblesPower.cs`](../../STS2_Things/Powers/ThingsFlowingScribblesPower.cs)、[`ThingsMoonCelestial.cs`](../../STS2_Things/Monsters/ThingsMoonCelestial.cs)、[`ThingsSunCelestial.cs`](../../STS2_Things/Monsters/ThingsSunCelestial.cs)、[`ThingsEclipseCelestial.cs`](../../STS2_Things/Monsters/ThingsEclipseCelestial.cs)、[`ThingsBossDominions.cs`](../../STS2_Things/Platform/Dread/ThingsBossDominions.cs) | 想象之兽降血 `600/640 → 550/585`、柔化现实之兽伤害、修复全部 17 处格挡/镀层/再生进阶枚举（`DeadlyEnemies → ToughEnemies`）、封顶极繁未打涂鸦联机活力 `2/回合`；日月曀三阶段总血 **`870/950/1025D → 590/640/700D`**、`CoronalMeltStrength` 恒定 `1`（修复 P3 A9 峰值 `90 → 60`）、微调格挡与正午/钻石环基伤、绝望权域人工制品锁精确 `1` 层/阶段 |
| **本地化与意图图** | [`localization/{zhs,eng}/powers.json`](../../STS2_Things/localization/zhs/powers.json)、[`localization/{zhs,eng}/cards.json`](../../STS2_Things/localization/zhs/cards.json)、[`intentgraph.json`](../../STS2_Things/intentgraph.json)、[`localization/{zhs,eng}/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json) | 同步 6 条能力与 1 张牌双语说明（含修正时扭怀表“洗入→加入”与小时单位）；同步 `intentgraph.json` 4 怪 `moveReplacements` 与双语各 `55` 条数值文本 |
| **回归探针（21 份）** | `tools/CaveGodProbe/*.cs`（18 份）、[`TimewarpPocketwatchProbeNode.cs`](../../tools/TimewarpPocketwatchProbe/TimewarpPocketwatchProbeNode.cs)、[`VakuuRemnantProbeNode.cs`](../../tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs)、[`ExtendedPartyProbe/DepthsProbeNode.cs`](../../tools/ExtendedPartyProbe/DepthsProbeNode.cs) | 更新全部硬编码数值与 4P/16P 断言；新增 `VerifyJourneyMultiplayerScalingAsync()`；顺带修复 3 处既有探针阻塞（详见第三节） |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam）

| 目标版本 | 文件 | 大小 (Bytes) | SHA-256 |
| --- | --- | ---: | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,462,976` | `0E60C155C8B7FF6E15556564E491CBBD772D525CB19715E9C0614FB676D5D344` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `298` | `3CC39D1DC189EA53E4B3188439D1F0C930924ABF506FF13377D11E27D382B52C` |
| `v114.0` | `build/v114.0/STS2_Things.pck`（共用） | `819,842,420` | `FF8F2A294A62DE459A00484E263BFB22B9B8356585FD4245F4A91A95A81B5D0B` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `514AC27717B642B5E60257B60F2886072CE6FA345D536CFA80A97EE5CF7CE973` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,416,384` | `FB45FB5659C533AD8BE994F957C74F4BC5386D9D1978D7ECD22E15BD00F0E4AB` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `298` | `8F8F9A1604A262C504979D281C3FA3E9472808EAF1F82CEDE187661C5C733854` |
| `v111.1` | `build/v111.1/STS2_Things.pck`（共用） | `819,842,420` | `FF8F2A294A62DE459A00484E263BFB22B9B8356585FD4245F4A91A95A81B5D0B` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `D9B31EFDAB4D1AABB3F51F8831B7AF1855369A7173FBB8BCC32F4CD5EA20407B` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 原版 STS2 `v0.114.0` 第三幕「荣耀（`Glory`）」基准（全 18 组遭遇）

- **版本对比（`v0.114.0` vs `v0.111.1`）**：仅 1 处非绝望数值差异（`Axebot` 由 `70–78 / 76–86` 收束为固定 `70 / 80`）。
- **最高进阶**：`A10`（`A8` `ToughEnemies` 控制生命/格挡/护甲类能力，`A9` `DeadlyEnemies` 控制伤害/力量/进攻减益，`A10` 双 Boss；`GameMode.Dread` 另加权域与 Boss 强化）。
- **开发组 DPS 标尺（`BattlewornDummy`，3 回合）**：`75`（25 DPT）/ `150`（50 DPT）/ `300`（100 DPT）。
- **第三幕原生多人缩放公式（`MultiplayerScalingModel.cs:14-49`）**：
  - 非 Boss（`Monster`/`Elite`/`Event`）：`M = 1.2`（生命 `1 / 2.4 / 3.6 / 4.8×`；`ValueProp.Move` 格挡 `1 / 2.0 / 3.6 / 4.8×`）。
  - Boss（`RoomType.Boss`）：`M = 1.3`（生命 `1 / 2.6 / 3.9 / 5.2×`；`ValueProp.Move` 格挡 `1 / 2.0 / 3.9 / 5.2×`）。
  - `Unpowered` 格挡 `1.0×`；`PlatingPower` 首次施加 `(2P - 1)×`（4P 达 `7×`，每回合衰减 `-P`）；`ArtifactPower` 首次施加 `amt + P - 1`；`RegenPower`/`RampartPower` 为 `P × M`。且 `PowerCmd.Apply` 仅在首次挂上能力（无现有实例叠层）时触发 `ShouldScaleInMultiplayer` 缩放。

| 分池 | 原版代表遭遇（数量） | 1P 原始生命 `A0 / A8` | 1P 均值 · 中位 `A0 / A8` | 1P 有效血量 eHP `A0 / A8` | 1P 场均 DPT `A0 / A9` | 关键峰值 / 备注 |
| --- | --- | --- | --- | --- | --- | --- |
| **弱敌** | `DevotedSculptor` `162/172`、`ScrollsOfBitingWeak×3` `100.5/108`、`TurretOperatorWeak×2` `96/116`（`n = 3`） | **`96–162` / `108–172`** | 均 `119.5 / 132.0` · 中 `100.5 / 116.0` | `96–162` / `108–172` | `17.7–31.0` / `21.0–35.3` | 峰值 `26–48 / 31–51` |
| **常规** | `Axebots`（3 命 `240/270`）、`ConstructMenagerie×3` `185/200`、`Fabricator` `150/155`、`FrogKnight` `191/199`、`GlobeHead` `148/158`、`OwlMagistrate` `231/247`、`ScrollsOfBitingNormal×4` `134/144`、`SlimedBerserker` `261/281`、`TheLostAndForgotten×2` `199/210`（`n = 9`） | **`134–261` / `144–281`** | 均 `193.0 / 207.0` · 中 `191.0 / 200.0` | `134–261` / `144–290`（中 `231 / 246`） | 单体 `12.8–22.2` / `14.7–23.0`（群怪最高 `41.7 / 47.3`） | 史莱姆狂战混 10 黏液 |
| **精英** | `KnightsElite×3` `276/294`、`MechaKnight` `300/320`、`SoulNexus` `234/254`（`n = 3`） | **`234–300` / `254–320`** | 均 `270.0 / 289.0` | `234–315` / `254–335` | `18.6–38.2` / `22.0–43.4` | 首回合 `21–29 / 24–31`；峰值 `43–65.6 / 46–74.4` |
| **Boss** | `Aeonglass` `512/535`、`Queen` `400+199=599/630`、`TestSubject` 3 态 `100+200+300=600/636`（`n = 3`） | **`512–600` / `535–636`** | — | `599–611` / `630–636`（rush `500/519`） | `20.3–28.6` / `22.1–31.4` | 峰值 `36–50 / 42–60` |

> **环境与跨幕说明**：① `TrainParallelForest` 并行武装车厢（HP `40–50 × (1 + 0.25 × clamp(P-1, 0, 7))`）每回合追加 **`+6` A0 / `+8` A9** 伤害，在 `CoalbellyFurnace` **常驻生效**，在 `TicketInspector`/`DiningCarWaiter`/`BrakeFiend` 的 `_bg_00_c` 变体生效；② 3 组长廊精英（`VakuuRemnant`、`EclipseDevourer`、`GreedyTome`）亦可通过共享事件（`ThingsAbruptDeck`、`ThingsEclipsedSundial`、`ThingsMisfiledCatalog`）在原版 `Glory` 中遭遇。

### 2.2 分池收敛结果摘要（1P `A0 / A8–A9`）

- **弱怪池（`n = 3`）**：平均原始总血量 **`207.7 / 226.7 → 136.3 / 149.3`**（对齐原版均值 `119.5 / 132.0`、区间 `96–162 / 108–172`；四面构装体为两形态拆分 `75+90=165`）。
- **常规池（`n = 10`，7 长廊 + 3 列车）**：最高总血量 **`345 / 371 → 259 / 279`**，**10/10（100%）严格落入原版上限 `261 / 281` 内**；场均 DPT 从极度两极化 **`9.3–34.7 / 11.0–46.2`** 收束至 **`13.8–23.8 / 15.7–30.3`**（不含可选并行车厢与未破壁垒蟹）；检票员激怒 A9 峰值 **`92 → 47`（-48.9%）**。
- **精英池（`n = 6`，3 长廊 + 3 列车）**：主目标 A0 血量 `256–330`（蚀日 `330` 蓄力易伤期 eHP 约 `220`），DPT `19.1–27.3` (A0) / `23.3–31.9` (A9，含胃炉常驻车厢)。
- **Boss 池（`n = 2`）**：`想象之兽` **`600/640/675D → 550/585/620D`**；`日月曀（3 阶段）` **`870/950/1025D → 590/640/700D`（-32.2%）**，全面对齐原版三形态 Boss `TestSubject`（`600/636`），P3 A9 峰值 **`90 → 60`**。

### 2.3 征程全 21 组遭遇调优前后对照表

| # | 分池 | 遭遇（中文 / ID） | 总生命 A0（前 → 后） | 总生命 A8（前 → 后） | 核心招式 / 格挡 / DPT 调整（A0 / A9） | 联机与机制修复要点 |
| :-: | --- | --- | --- | --- | --- | --- |
| 1 | 弱 | **四面构装体** `ThingsTetraConstruct` | `115+140=255` → **`75+90=165`** | `125+153=278` → **`82+98=180`** | P1 击 `14/16→20/23`、力 `+3/4→+4/5`、盾 `16/20→10/12`、镀 `5/7→3/4`；P2 击 `17/20→24/28`、盾 `20/24→12/15`、镀 `7/9→4/5` | 首次 `PlatingPower` 改按 `RegenPower.GetScaledAmountForMultiplayer` 逆缩放（4P `4.8×`：P1 `14`、P2 `19`，替代 `7×`） |
| 2 | 弱 | **彩窗雀群 ×3** `ThingsStainedGlassSparrow` | `186` (`60–64×3`) → **`120`** (`38–42×3`) | `204` (`66–70×3`) → **`132`** (`42–46×3`) | `PrismChime` 格挡 `8/10 → 6/8`；啄击/连击/力量不变（攻击 eHP 约 `147/161`） | 保持折射机制 |
| 3 | 弱 | **错版铅字魔 ×2** `ThingsMisprintTypeImp` | `182` (`88–94×2`) → **`124`** (`60–64×2`) | `198` (`96–102×2`) → **`136`** (`66–70×2`) | 招式不变，去除虚高血池 | `BladeTypeStamp` 联机每回合全队上限 **`3` 次**（A0 `+6` / A9 `+9` 临时力），克隆安全 `InitInternalData()` 按 `RoundNumber` 计数 |
| 4 | 廊常 | **纵火犯** `ThingsArsonist` | `195`（不变） | `210`（不变） | `IgniteHand 12/14→14/16`、`FlameSweep 16/18→18/21`、`FlameBurst 8/9→9/11` (×2)；DPT **`13.3/15.7 → 15.0/18.0`** | 格挡 `14/18` 与力量 `+2/3` 不变 |
| 5 | 廊常 | **日月图腾 ×2** `ThingsSunTotem` / `MoonTotem` | `216` (`108×2`) → **`196`** (`98×2`) | `232` (`116×2`) → **`212`** (`106×2`) | 盾 `10/12→7/9`、`ChargeBlock 8/10→6/8`；`Flare`/`Cleave 13/15→22/25`（加成后 `27/31`）；DPT **`9.3/11.0 → 13.8/16.0`** | 伴侣阵亡 `+3/4` 力与 `12/15` 盾不变 |
| 6 | 廊常 | **熄灯者** `ThingsLanternSnuffer` | `205`（不变） | `220`（不变） | 全部基础伤害 `+2`（`Snuff 12/14/10→14/16/12`、`Thrash 6→8×2`、`Daylight/NightFall 12→14` 等）；DPT **`12.8/15.8 → 14.7/17.8`** | 格挡 `12/15` 与力量成长不变 |
| 7 | 廊常 | **时扭怀表** `ThingsTimewarpPocketwatch` | `240`（不变） | `260`（不变） | 1P 数值与 24 牌/日完全不变 | `CardsPerHour = max(1, 存活人数)`（4P `96` 牌/日，保留 `00:00–23:00`）；午夜格挡改 `ValueProp.Move`；补 `c.IsPlayer` 守卫 |
| 8 | 廊常 | **双面星盘** `ThingsTwinAstrolabe` | `186`（不变） | `202`（不变） | 全数值不变（零影响事件战探针） | `AstrolabeMoonFacePower` 补 `CurrentSide == Player` 与 `ExternalCombatSimulationGuard` 守卫 |
| 9 | 廊常 | **廊柱石匠 + 柱** `ThingsCorridorMason` | `167.5+62=229.5`（不变） | `181+68=249`（不变） | `ChiselStrike 15/17→18/20`、`MalletFlurry 7/8→9/10` (×2)；DPT **`12.0/13.3 → 14.3/15.7`**；坍塌 `30/34` 不变 | 虚弱循环补 `t.IsPlayer` 守卫 |
| 10 | 廊常 | **越框肖像 + 陪框** `ThingsUnframedPortrait` | `200+60=260` → **`180+60=240`** | `217+68=285` → **`195+68=263`** | 肖像 `195–205/212–222 → 175–185/190–200`；陪框 `58–62/66–70` 不变 | `ComputeTurnThreshold` 联机改为 `floor(ScaleHpForMultiplayer(55, ...))`（三幕 `1P:55, 2P:132, 3P:198, 4P:264`） |
| 11 | 车常 | **检票员 + 售票员** `ThingsTicketInspector` / `Seller` | `216+129=345` → **`167+92=259`** | `232+139=371` → **`179+100=279`** | 检票 `162–172/174–184`、攻 `22/11×2/20/28 → 16/8×2/14/20`、盾 `14/16→10/12`、力 `2/3→1/2`；售票 `88–96/96–104`、攻 `12→9`、盾 `10/14/16→8/10/10`、力 `2/3→1/2`（独活 `+1`）、易伤 `1/2→1/1`；激怒 DPT **`34.7/46.2 → 23.8/30.3`**，峰值 **`50/92 → 34/47`** | 保留和平付 `150G` 逃脱机制 |
| 12 | 车常 | **餐车侍者 + 餐车** `ThingsDiningCarWaiter` / `Cart` | `221.5+82=303.5` → **`188+59=247`** | `237+90=327` → **`202+65=267`** | 侍者 `182–194/196–208`、餐车 `56–62/62–68`；全员格挡约 `-25%`（侍者 `12/10/16/10→9/8/12/8`，餐车 `8/6→6/5`）；攻击不变 | 上菜按 `Player.NetId` 去重；`TableManners` 安抚碟数 `ceil(living/2)`（`1P:1, 3P/4P:2`）+ `!IsFirstInSeries` 守卫；便当回血按 `ScaleHpForMultiplayer(30)` 缩放（4P=`144`） |
| 13 | 车常 | **茶壶蟹 ×2 + 海鸥** `ThingsTeapotHermitCrab` / `SootSeagull` | `51×2+59=161` → **`55×2+65=175`** | `57×2+65=179` → **`61×2+71=193`** | 蟹 `52–58/58–64`、鸥 `62–68/68–74`；微裁格挡（6T 总盾 **`148/189 → 118/145`**） | `BeakSnatch` 击落次数 `max(2, effPlayers)`（`1P/2P:2, 3P:3, 4P:4`） |
| 14 | 廊精 | **蚀日吞噬者** `ThingsEclipseDevourer` | `295` → **`330`** | `315` → **`355`** | 蓄力 1.5× 易伤 eHP `197/210→220/237`；全攻上调（`Peck1 14→18`、`Peck2 16→20`、`Descent 12→15`、`Rend 11→13×2`、`Exhale 22→28`）；DPT **`17.9/20.6 → 21.9/25.5`** | 格挡/力量/日全食不变 |
| 15 | 廊精 | **瓦库残骸** `ThingsVakuuRemnant` | `260`（不变） | `280`（不变） | 1P 血量与 29 张指令牌不变 | `Artifact`/`Plating` 精确 `SetAmount(before + exact, silent: true)`（3P 堡垒镀层 **`45 → 9`**，4P `63 → 9`）；修复 `GildedBinding` `DeadlyEnemies → ToughEnemies`；保留 `VakuuProxyPower` 按实际 `Players.Count` 分牌 |
| 16 | 廊精 | **贪婪魔典** `ThingsGreedyTome` | `270`（不变） | `290`（不变） | 1P 数值与攻击不变 | 吞噬力量改累计人均向上取整 `ceil(totalDevours × gain / livingPlayers)`（4P 吞 4 张 **`+8/+12 → +2/+3`**，防爆发/错峰/16P 膨胀）；`AfterCloned()` 重置计数器；补 `c.IsPlayer` 守卫 |
| 17 | 车精 | **刹车恶魔** `ThingsBrakeFiend` | `287` (`280–294`，不变) | `309` (`302–316`，不变) | 1P 不变 | `ComputeCardsPerGear` 由 `1+P` 改为 **`2×P`**（`1P:2, 2P:4, 3P:6, 4P:8`，消除 4P 首回合瞬红线）；补 `!IsFirstInSeries` 守卫 |
| 18 | 车精 | **燃煤胃炉** `ThingsCoalbellyFurnace` | `302.5` (`295–310`) → **`285`** (`278–292`) | `326` (`318–334`) → **`306`** (`298–314`) | 略降血量以补偿常驻并行武装车厢（`+6/+8`/回合） | `ComputeMaxPressure` 由 `3+P` 改为 **`2 + 2×存活人数`**（`1P:4, 2P:6, 3P:8, 4P:10`）；炉渣洗牌补 `t.IsPlayer` 守卫 |
| 19 | 车精 | **铁帆海盗船** `ThingsCorsairGalleon` | `256` (`248–264`，不变) | `277` (`268–286`，不变) | 1P 血量与招式不变 | `VolatileKeg` 联机伤害按 `round(base × effP × 1.2)` 缩放（反噬 `24→24/58/86/115`，溅射 `10→10/24/36/48`），保持精确 `9.4%` 船血 / `28%` 机器人血量收益 |
| 20 | Boss | **想象之兽** `ThingsImaginationBeast` | `600` → **`550`**（Dread `635→585`） | `640` → **`585`**（Dread `675→620`） | `Realism` 伤害 `28/13×2/34 → 25/12×2/30`（A9 `32/15×2/39 → 29/14×2/34`，DPT `29.3/33.7 → 26.3/30.3`） | 修复全部 **17 处**形态格挡 + 镀层/再生 `DeadlyEnemies → ToughEnemies`；极繁主义未打涂鸦 `VigorPower` 联机封顶 **`2/回合`** |
| 21 | Boss | **杰作 日·月 / 未竟 曀** `ThingsSunAndMoonBossEncounter` | `250+300+320=870` → **`170+200+220=590`** | `275+325+350=950` → **`185+215+240=640`**（Dread `1025→700`） | 盾：月 `20/14→16/12`、日 `28/22→22/18`、曀 `26→20`（A8 同比下调）；`ZenithBlaze 10/11→8/9`（`42/46/48D`）；**`CoronalMeltStrength` 恒定 `1`**（P3 A9 峰值 **`90 → 60`**）；`DiamondRing 12/13→8/9`（`48/50/52D`） | 绝望权域 `ArtifactPower` 锁精确 `1` 层/阶段（4P 全战 **`12 → 3`** 层） |

---

## 三、衍生物（Verification & Derivatives）

### 3.1 静态审计与构建门禁

| 检查项 | 结果 | 详情 |
| --- | --- | --- |
| `sts2_localization_audit` — `cards.json` | **PASS** | `126` 键，`0` 问题 |
| `sts2_localization_audit` — `powers.json` | **PASS** | `411` 键，`0` 问题 |
| `sts2_localization_audit` — `intentgraph.json` | **PASS** | `358` 键，`0` 问题（含 `55` 中 / `55` 英同步更新） |
| `verify_project.py`（源码 + `intentgraph.json` + PCK） | **PASS** | 独立运行与双版 `build.ps1` 均通过 |
| `v111.1` 完整 `build.ps1`（含新 PCK 导出） | **PASS** | `0` 警告 `0` 错误；PCK 资产合同 / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（48 类）/ `Harmony`（`2.0.13.0`）全绿 |
| `v114.0` 完整 `build.ps1`（`-ReusePck` 复用新 PCK） | **PASS** | `0` 警告 `0` 错误；FMOD 审计 / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（48 类）/ `Harmony`（`2.0.13.0`）全绿 |

### 3.2 双版本全量原生探针验收表（22 组 × 2 版本 = 44 次运行）

> 含明确计数输出的 9 组探针单版合计 **`2,569`** 项断言（双版合计 **`5,138`** 项），另加 13 组以 `PASS` 横幅结项的完整行为回归（含 `TimewarpPocketwatch` 7 套件、`CorsairGalleon`、`ImaginationBeast`、`SunAndMoon` 等）。

| # | 探针套件 | 项目 | `v114.0` 结果 | `v111.1` 结果 | 断言数 / 关键覆盖 |
| :-: | --- | --- | --- | --- | --- |
| 1 | `TimewarpPocketwatch` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | 7 套件（含 2P `CardsPerHour=2`、48 牌午夜、`ValueProp.Move` 格挡缩放） |
| 2 | `VakuuRemnant` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **723**（含 3P 堡垒镀层精确 `9`、人工制品精确 `1`） |
| 3 | `ExtendedParty` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **400**（新增 `VerifyJourneyMultiplayerScalingAsync` 覆 1P/4P/16P） |
| 4 | `TetraConstruct` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS*** (`exit=0`) | P1 `75/82` + P2 `90/98` + 三幕 4P 镀层 `14/19`（*见下方 `v111.1` 说明） |
| 5 | `StainedGlassSparrows` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `38–42 / 42–46` HP、`PrismChime 6/8`、折射 `19/40` |
| 6 | `MisprintTypeImps` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **208**（含 4P 铅字印记 3 次封顶 `+6`） |
| 7 | `Arsonist` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `14 / 18 / (9+2)×2=22` 伤害回归 |
| 8 | `SunMoonTotems` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `98/106` HP、`7/6` 盾、`27` 耀斑/月斩 |
| 9 | `LanternSnuffer` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | A0/A9 全 8 回合 +2 伤害与虚弱取整 |
| 10 | `TwinAstrolabe` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | 日月翻转、天色同步、A9+4P |
| 11 | `CorridorMason` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `18/9` (A0) / `20/10` (A9)、掩体坍塌重建 |
| 12 | `UnframedPortrait` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **371**（含三幕 `55/132/198/264` 阈值） |
| 13 | `TicketInspector` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **73**（和平 `150G`、A0 激怒 T4 `33`、A9+4P） |
| 14 | `DiningCarWaiter` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **226**（含 4P 需吃 2 碟安抚） |
| 15 | `TeapotSeagull` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **104**（含 4P 叼牌 4 击掉落） |
| 16 | `EclipseDevourer` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `330/355` HP、A0/A9 5 回合新伤害 |
| 17 | `GreedyTome` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `1P/2P/4P` 连续吞噬累计人均力量 |
| 18 | `BrakeFiend` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **92**（含 4P 每档 `8` 牌与换挡序列） |
| 19 | `CoalbellyFurnace` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **372**（含 4P `MaxPressure=10`、9 煤红线） |
| 20 | `CorsairGalleon` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `24/58/86/115` 反噬与 `10/24/36/48` 溅射（改后已双版复跑通过） |
| 21 | `ImaginationBeast` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `550/585/620D` HP、`Realism 25/12/30` |
| 22 | `SunAndMoon` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | 三阶段 `170→200→220`、`CoronalMeltStrength=1`、A9 4P |

> **`*` `TetraConstruct` `v111.1` `stderr` 诚实说明**：`v114.0` 为 `exit=0, err=0`；`v111.1` 进程退出码为 `0` 且输出 `ThingsTetraConstruct action regression: PASS`（全部游戏性与 4P 镀层 `14/19` 断言通过），但 `stderr` 稳定打印 3 行既有 GLES3 退出日志（`Parameter "material" is null` at `material_set_shader (drivers/gles3/storage/material_storage.cpp:2415)` + `1 shaders of type CanvasShaderGLES3 were never freed` / `1 RID allocations leaked`）。本次未触碰 `TetraConstruct` 场景或 Shader，属既有 `v111.1` 渲染上下文差异，未越界改动。

### 3.3 顺带修复的既有探针测试阻塞（仅限 `tools/`）

1. **`CoalbellyFurnaceActionRegression.cs:477-483`**：更新过时断言 `AllTrainEliteEncounters.Count == 2 → 3`（纳入 `ThingsCorsairGalleonEncounter`）。
2. **`SunAndMoonActionRegression.cs:144`**：同步前序招式名精修（`"Blood Moon Rising" → "Blood Moon"`）。
3. **`v111.1` 双版本 `CaveGodProbe.csproj` 编译解阻**：
   - `TeapotSeagullActionRegression.cs:448-478`：`PowerModel.GetExtraHoverTips()` 为 `v113.1+` 新增 API，在 `#if STS2_V111_1` 下改为与 `CaveGodUiRegression.cs:93` 一致的反射读取 `ExtraHoverTips`。
   - `CorsairGalleonActionRegression.cs:336`：将可选 Harmony 补丁中的 `nameof(NCombatRoom.ForceFocusOnFirstAvailableCreature)` 改为字符串字面量 `"ForceFocusOnFirstAvailableCreature"`（与相邻 L328–L334 风格一致，`v114.0` 零行为变化并已重编译复跑通过）。

### 3.4 未执行项与诚实验证边界

- **已验证**：`STS2_Things` 双版本 Release 零警告编译、全新 Godot 4.5.1 PCK 导出与资产合同、`verify_project.py`、FMOD 审计、`sts2_localization_audit`、`SavedProperty`（48 类）、Harmony 目标探针、以及上述 44 次原生 Godot 无头/离屏行为回归与四联对照图目视检查。
- **未执行**：真实启动 Steam 完整客户端进行手工实局通关体感试玩、真实双端/四端网络联机对战、以及 `Ig2LiveProbe` 实机 OpenGL 意图图重渲染（静态 `intentgraph.json` 结构与双语键已由 `verify_project.py` 与 `sts2_localization_audit` 校验通过）。
- **未触碰**：既有无关问题（`ThingsConfigProbe` 30→53 项、`CrossroadRegression.cs:169`、`DepthsProbe --loc-sweep-only` 灵魂鱼疾病+）、Steam `mods/` 目录与版本号 `2.0.13`。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮交付为**纯数值、多人缩放、进阶枚举、守卫补齐与文本同步调优**，未修改任何怪物立绘、Spine 骨骼/附件、Shader、粒子 VFX、镜头演出或动画时序，因此不另行录制新动效 GIF；各遭遇的既定视觉/动效基线继续沿用对应历史交付文档。
