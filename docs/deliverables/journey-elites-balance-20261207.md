# 第三幕「征程（ThingsJourney）」全 6 组精英强度回调与机制修复交付（2026-12-07）

- **日期**：2026-12-07
- **版本基线**：`STS2_Things v3.0.3`（`HEAD = 3e4bae83`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本构建、共用 PCK 重导与原生探针验收
- **需求来源**：玩家反馈第三幕「征程」精英整体偏弱（尤为突出的是 **瓦库之余孽** 与 **燃煤胃炉**）。经双路只读实测与 4 项设计决策确认，本轮面向全部 **6 组征程精英** 执行数值与机制回调，**完整对齐原版 `v0.114.0`「荣耀（Glory）」精英中位强度**（`1P` 现实 `T1–T6` DPT `A0 ~23–28 / A9 ~27–33`，首回合 `T1` 抬至 `19–26+`）：
  - **6 组现实 DPT 均值**：`A0` **`14.3 → 24.2`**（**`+69.9%`**，原版均 `24.6`），`A9` **`17.3 → 28.7`**（**`+65.9%`**，原版均 `27.9`）；**改前 5/6 低于原版下限（`18.6 / 22.0`），改后 6/6 稳定落入原版中位带**。
  - **主目标原始生命均值**：`A0` **`260 → 297`**（`+14.4%`，原版均 `270`），`A8` **`280 → 321`**（`+14.4%`，原版均 `289`）；`1P A0` 首回合均值 **`12.0 → 21.6`**（原版 `21–29`）。
- **重点一（瓦库之余孽 `ThingsVakuuRemnant`）**：保留纯手动 **「反客为主」** 玩法，扩充指令牌库至 **36 张（14 攻 + 22 独立技能，保留全部 28 个 `CardModel`）**，新增 **单发可格挡未强化「本能反扑」**（未打出攻击牌 `+10/12`、剩余能量 `+8/10`，`5P+` 向下取整 `≥1`，带实时意图预览）、削弱永久瘫痪/白送能量自残牌、补齐 **5 处通用 Phase 2 `Hook` 隔离补丁**，并修复多人 `min=1` 双倍破坏与手势膨胀。
- **重点二（燃煤胃炉 `ThingsCoalbellyFurnace`）**：全面上调本体血伤与汽笛成长、爆门易伤 `2 → 1`、`炭块` 留手自伤 `3 → 5/6`、高炉压强化 **全部 3 招**、溅火星自升压改为 **`+存活有效人数`**（令 4P 被动红线由 **T26 → T5** 与 1P 完全同步），并修复两处线上 Bug：**Bug A**（`SyncEnvironmentVisuals` 补齐 `!bg.IsParallelTrainCombatControlled` 守卫，消除并行列车车厢被胃炉推离屏幕）与 **Bug B**（联机队友阵亡时实时钳位炉压至 `MaxPressure - 1` 红线，消除 `8/8`、`8/6` 溢出显示）；并行武装车厢 `bg_00_c` 维持 **`2×2 / 2×3`** 不动，不波及铁路常规战。
- **并发会话协作说明**：工作区存在并发会话修改（`ThingsSurrender`、`Powers/ThingsOriginPower.cs`、`JourneyRailwayPlan.IsTopologyFallback`、二幕 Spine `anims.py`/`.spjson`、`JourneyRailTreasure`、`source_assets/{potions,relics}`）。本轮完整保留并兼容了 `ThingsVakuuRemnant.cs` 与 `ThingsBrakeFiend.cs` 中的 `ThingsSurrender` 逻辑，未回退或篡改任何无关文件；末轮重编 DLL 已自然包含 `JourneyRailwayPlan.IsTopologyFallback` 以供 `CaveGodProbe` 编译通过。
- **交付边界**：未改动版本号（`3.0.3`）；未重新打包 `build/unified/`；未安装至玩家 Steam `mods/` 或触碰存档；未推送 Steam 工坊 / GitHub / Cloudflare R2。

---

## 一、成品（Finished Artifacts）

### 1.1 第三幕全 6 组精英强度回调四联总览图

![STS2_Things v3.0.3 第三幕「征程」全 6 组精英强度回调总览（2026-12-07）](../previews/journey-elites-balance-20261207.png)

- 预览图路径：[`docs/previews/journey-elites-balance-20261207.png`](../previews/journey-elites-balance-20261207.png)（`481,253` bytes，SHA-256 `0BCB6F94AC2BC02310042F8F368D0D4E7CFA3C0AC093C87FC1A68FD6615D7D22`，已通过 `read_file` 实图目视核验，四联面板 CJK 标签清晰、零重叠/裁切）

### 1.2 修改文件索引（共 36 份代码/数据/探针文件 + 3 份文档/预览）

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **瓦库之余孽（5 份）** | [`ThingsVakuuRemnant.cs`](../../STS2_Things/Monsters/ThingsVakuuRemnant.cs)、[`ThingsVakuuHandStancePower.cs`](../../STS2_Things/Powers/ThingsVakuuHandStancePower.cs)、[`ThingsVakuuProxyPower.cs`](../../STS2_Things/Powers/ThingsVakuuProxyPower.cs)、[`ThingsVakuuCommandCards.cs`](../../STS2_Things/Cards/ThingsVakuuCommandCards.cs)、[`VakuuRemnantPatches.cs`](../../STS2_Things/Hooks/VakuuRemnantPatches.cs) | `BaseSoloHp 250/270→280/300`；牌库 `29→36` 张（`14` 攻 + `22` 技）；单发未强化本能反扑（`UnpoweredSingleAttackIntent` + 实时预览）；`Burnout` 0 攻转 `+1` 永久力量；`BrittleBastion` 删永久 `Slow`、`OverdrawSurge` 改 1 回合减费；`Claw +2→+1`、`Hex` 排除力量/仪式；5 处 `Hook.*` 隔离 Prefix；兼容 `ThingsSurrender`（强制跳过时 `commitBacklash: false`） |
| **燃煤胃炉（4 份）** | [`ThingsCoalbellyFurnace.cs`](../../STS2_Things/Monsters/ThingsCoalbellyFurnace.cs)、[`ThingsBoilerPressurePower.cs`](../../STS2_Things/Powers/ThingsBoilerPressurePower.cs)、[`ThingsSlagCoal.cs`](../../STS2_Things/Cards/ThingsSlagCoal.cs)、[`NParallelTrainCarTarget.cs`](../../STS2_Things/Visuals/NParallelTrainCarTarget.cs) | HP `262–276/282–296→300–316/324–340`；全 3 招高炉压强化（`+6/+8` 动态意图或 `×3`）；溅火星自升压 `+effectiveLivingPlayers`；汽笛力 `+2→+3/4`；爆门易伤 `2→1`；`SlagCoal` 留手 `3→5/6`；修 **Bug A**（`!bg.IsParallelTrainCombatControlled`）与 **Bug B**（`OnCreatureDeathAsync` + `AfterSideTurnStart` 炉压钳位）；同步 `NParallelTrainCarTarget` 注释 `2×2/2×3` |
| **铁帆海盗船系（8 份）** | [`ThingsCorsairGalleon.cs`](../../STS2_Things/Monsters/ThingsCorsairGalleon.cs)、[`ThingsCorsairZipline.cs`](../../STS2_Things/Monsters/ThingsCorsairZipline.cs)、[`ThingsCorsairCutlassBot.cs`](../../STS2_Things/Monsters/ThingsCorsairCutlassBot.cs)、[`ThingsCorsairGunnerBot.cs`](../../STS2_Things/Monsters/ThingsCorsairGunnerBot.cs)、[`ThingsCorsairBulwarkBot.cs`](../../STS2_Things/Monsters/ThingsCorsairBulwarkBot.cs)、[`ThingsCorsairBosunBot.cs`](../../STS2_Things/Monsters/ThingsCorsairBosunBot.cs)、[`ThingsCorsairPowderBot.cs`](../../STS2_Things/Monsters/ThingsCorsairPowderBot.cs)、[`ThingsVolatileKegPower.cs`](../../STS2_Things/Powers/ThingsVolatileKegPower.cs) | 船体 HP `226–240/244–260→268–284/290–308`、全招抬升（`BOARDING 8/10→20/23`）；双锚座 `42–46/46–52→56–62/62–68`；5 种机器人血/攻/盾上调；炸药桶反噬 `24/10→18/6`（1P–4P 船伤 `18/43/65/86`、溅射 `6/14/22/29`）；保留 `MaxLivingBots = 3`、盾兵跳过锚座、砍缆 `2` 易伤 |
| **贪婪巨著 / 司闸鬼 / 食影兽（5 份）** | [`ThingsGreedyTome.cs`](../../STS2_Things/Monsters/ThingsGreedyTome.cs)、[`ThingsGreedyCountPower.cs`](../../STS2_Things/Powers/ThingsGreedyCountPower.cs)、[`ThingsBrakeFiend.cs`](../../STS2_Things/Monsters/ThingsBrakeFiend.cs)、[`ThingsEclipseDevourer.cs`](../../STS2_Things/Monsters/ThingsEclipseDevourer.cs)、[`ThingsTotalEclipsePower.cs`](../../STS2_Things/Powers/ThingsTotalEclipsePower.cs) | 巨著 HP `250/270→280/302`、吞牌力 `2/3→3/4`；司闸鬼 HP `260–272/280–294→292–308/314–330`、急刹 `10+3G/12+4G→14+5G/16+6G` 且新增 **`+1` 永久力** + `BuffIntent`（保留 `ThingsSurrender` 逻辑）；食影兽 HP `290/314→340/368`、`SOLAR_EXHALE` 剥离后新增 **`+2` 未追踪永久力** + `BuffIntent`；同步两份 Power XML 注释 |
| **意图图与双语本地化（7 份）** | [`intentgraph.json`](../../STS2_Things/intentgraph.json)、[`localization/zhs/cards.json`](../../STS2_Things/localization/zhs/cards.json)、[`localization/eng/cards.json`](../../STS2_Things/localization/eng/cards.json)、[`localization/zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json)、[`localization/eng/powers.json`](../../STS2_Things/localization/eng/powers.json)、[`localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 精准替换 7 个精英顶级意图图键（`Coalbelly` 15 块含 A9 力 `4` 与 `+N` 升压、`BrakeFiend` 6 块含 `ascension >= 9` 与 `[2] Str +1`、`EclipseDevourer` `[null, Str +2]`、`GreedyTome` `4/5`、`CorsairGalleon/Bosun/Gunner` 力 `2`）；行级更新每语种 `cards.json` **4** 键、`powers.json` **12** 键、`intentgraph.json` **31** 键（零触碰并发键） |
| **回归探针（7 份）** | [`VakuuRemnantProbeNode.cs`](../../tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs)、[`CoalbellyFurnaceActionRegression.cs`](../../tools/CaveGodProbe/CoalbellyFurnaceActionRegression.cs)、[`CorsairGalleonActionRegression.cs`](../../tools/CaveGodProbe/CorsairGalleonActionRegression.cs)、[`GreedyTomeActionRegression.cs`](../../tools/CaveGodProbe/GreedyTomeActionRegression.cs)、[`BrakeFiendActionRegression.cs`](../../tools/CaveGodProbe/BrakeFiendActionRegression.cs)、[`EclipseDevourerActionRegression.cs`](../../tools/CaveGodProbe/EclipseDevourerActionRegression.cs)、[`DepthsProbeNode.cs`](../../tools/ExtendedPartyProbe/DepthsProbeNode.cs) | 同步全量数值断言；新增瓦库 `ScorchedSurge` 0 攻、`Hook` 隔离与 1P–8P 反扑预览测试（并补齐 L1784 `#if STS2_V111_1 UndoReadyToEndTurn / TryUndoReadyToEndTurn` 分支）；新增胃炉 **Suites 2B / 2C / 2D**（4P T5 被动红线、队友阵亡钳位、`IsParallelTrainCombatControlled` 守卫）；更新 `ExtendedPartyProbe` 桶伤与巨著 `[1,1,1,0]` |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,269,376` | `0328BCB0032320B8C0005AC2225321E64BDFF39692C5B68152C85F7CD0DC7526` | `2026-12-07 14:44:05` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `7562F50F0A2FA7BC085021F62961A6F435A275E6A00ECD5B5DFB7138BEED2D20` | `2026-12-07 00:28:54` |
| `v114.0` | `build/v114.0/STS2_Things.pck` | `669,266,572` | `08552FC71C26991CC175D891C862F43EF42C8F32D18C2466D641FF144075B26F` | `2026-12-07 14:41:10` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `0AB61C0FE037DD43F7A47A08579E25121B209E409A69379BBB99052038B58491` | `2026-12-07 14:44:07` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,223,296` | `EB4F0821D5130B0BB8EEAB2D5CBF0144466930EFB122331F416679AA11E472A2` | `2026-12-07 14:47:26` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `F656A50CAD5FB2C2F93E4D913481A741ED75742453DD091A3A98E1C06E0369A3` | `2026-12-07 00:28:54` |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `669,266,572` | `08552FC71C26991CC175D891C862F43EF42C8F32D18C2466D641FF144075B26F` | `2026-12-07 14:41:10` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `536116DF59637488BB1AC54FAC873DFEC95D4EFEB110FED6BF0C6CC74238109A` | `2026-12-07 14:47:27` |

> 双版 `STS2_Things.pck` 逐字节一致（Godot 4.5.1 headless 重导 `Export log error lines: 0`）。

---

## 二、设计（Design & Numeric Alignment）

### 2.1 原版 `v0.114.0`「荣耀（Glory）」精英基准

- 三组原版精英：`Knights ×3`（`276 / 294`）、`MechaKnight`（`300 / 320`）、`SoulNexus`（`234 / 254`）。
- 原始生命区间 **`234–300 / 254–320`**（均值 **`270 / 289`**），有效生命 eHP **`234–315 / 254–335`**。
- 首回合压迫 `T1` **`21–29 / 24–31`**；`1P` 场均 DPT 区间 **`18.6–38.2 / 22.0–43.4`**（均值 **`24.6 / 27.9`**）；峰值 **`43–65.6 / 46–74.4`**。
- 顺带核实并纠偏历史文档两处过时口径：列车精英中**仅 `CoalbellyFurnace` 使用 `TrainParallelForest` 并行车厢**（`BrakeFiend` 为 `0%`）；`VakuuRemnant` 实有 **28 个独立 `CardModel`**（`6` 攻 + `22` 独立技，故新牌库为 **36 张** 而非 35 张）。

### 2.2 全 6 组征程精英调优前后对照表（`1P`, `A0 / A8–A9`）

| 精英遭遇 | 主目标 HP A0 (`旧 → 新`) | 主目标 HP A8 (`旧 → 新`) | T1 A0 (`旧 → 新`) | 现实 DPT A0 (`旧 → 新`) | 现实 DPT A9 (`旧 → 新`) | 关键机制 / 路线数据 |
| --- | --- | --- | --- | --- | --- | --- |
| **瓦库之余孽** `ThingsVakuuRemnant` | `250` → **`280`** | `270` → **`300`** | `1.7` → **`21.8`** | `1.3` → **`22.2`** | `1.8` → **`27.3`** | `2,000` 局/手势 MC；随机 `26.4/32.9`；`2P` 理智 `23.7/29.0`、`3P` `22.7/28.7`、`4P` `28.1/30.1`（随机 `36.8/38.9`）；`0` 伤回合 **`82.5% → 5.9%`** |
| **燃煤胃炉** `ThingsCoalbellyFurnace` | `269` → **`308`** *(300–316)* | `289` → **`332`** *(324–340)* | `16` → **`22`** *(裸 18)* | `17.2` → **`22.8`** *(裸 18.8)* | `21.2` → **`28.3`** *(裸 22.3)* | 含并行车厢 `2×2/2×3`（`+4/+6`）；T4 炸炉 `23.8/29.7`；0 煤被动 **`29.0/35.7`**（**1P 与 4P 均在 T5 进红线**） |
| **铁帆海盗船** `ThingsCorsairGalleon` | `233` → **`276`** *(268–284)* | `252` → **`299`** *(290–308)* | `8` → **`20`** | `13.7` → **`23.2`** | `16.5` → **`26.7`** | `20,000` 局 MC（代表 `sever_t2_clear`）；双锚座 `59/65×2`；`kill_all 18.7/21.2`、`kill_1 20.4/23.2`、`sever_t1 25.0/28.3`、`kill_half 27.0/30.7`、`ignore 38.2/43.3`（贴齐原版上限 `38.2/43.4`） |
| **贪婪巨著** `ThingsGreedyTome` | `250` → **`280`** | `270` → **`302`** | `19` → **`26`** | `16.3` → **`23.7`** | `19.7` → **`27.7`** | 代表 `1-dev(T3)`；`0-dev 21.2/24.3`、`1-dev(T4) 22.2/25.7`、`2-dev 25.2/29.7`（`T7 Flurry 39–57 / 45–69`） |
| **司闸鬼** `ThingsBrakeFiend` | `266` → **`300`** *(292–308)* | `287` → **`322`** *(314–330)* | `11` → **`19`** | `17.2` → **`27.5`** | `21.0` → **`31.7`** | 代表 `3–4 cpt`；`2 cpt 22.8/26.3`、`5–6 cpt 26.5/30.8`、`9 cpt 28.3/33.3`、`12 cpt 28.0/33.0`（峰 `39–41/46–48`）；**无并行车厢** |
| **衔日食影兽** `ThingsEclipseDevourer` | `290` → **`340`** | `314` → **`368`** | `16` → **`21`** | `20.0` → **`26.0`** | `23.5` → **`30.2`** | T3 攻击 eHP `248.0/272.0`；`T1–T3 20.3/23.7`、`5T 26.6/31.0`、`6T 26.0/30.2`；峰 `38/44` |
| **6 组均值** | `260` → **`297`** *(+14.4%)* | `280` → **`321`** *(+14.4%)* | `12.0` → **`21.6`** | `14.3` → **`24.2`** *(+69.9%)* | `17.3` → **`28.7`** *(+65.9%)* | **原版均值：HP `270/289` · T1 `21–29` · DPT `24.6/27.9`** |

### 2.3 重点一：`ThingsVakuuRemnant`（瓦库之余孽）牌库、反扑与隔离详表

- **血量与多人缩放**：`BaseSoloHp 250/270 → 280/300`（`A8`；`2P 672/720`、`3P A0 1002`、`4P 1344/1440`），统一接入 `MultiplayerCompat.GetEffectivePlayerCount(CombatState)`。
- **36 张指令牌库（14 攻 `38.9%` + 22 独立技 `×1`，删去第 2 张 `ThrottleFlow`）**：
  - **攻击（6 类共 14 张）**：`CasualSwipe ×3`（`5/6→10/12`）、`CardFlurry ×3`（`4/5×2→6/7×2`）、`DazeCascade ×2`（`5/6→9/11 +2 Dazed`）、`GuardedStrike ×2`（`7/9+9B→16/19+12/14B`）、`DeckSlam ×2`（`15/18→24/28`）、`CardStorm ×2`（`3/4×4→7/8×3`，改为 3 段）。
  - **防御/成长**：`StackedWall 10→12/14B`、`FoldedBulwark 7/9→10/12B+1Blur`、`IronboundStack 18/20→22/26B`、`SiphonVitality 16/18→22/26H`、`ThornedDeck 2/3→3/4`、`SealedWard 7→8/10B+1Art`、`GildedBinding 4/5→6/8`、`DrawPower 2/2→2/3 Str`（`ForbiddenRitual 1/2`、`DemonWhisper`、`SlipBurns`、`InkMire` 保持不变）。
  - **破坏/双刃剑（修复零代价瘫痪与白嫖能量）**：`SlackGrip` **+消耗**（`-6→-4` 临时力）；`ExposeFlaw`（`-2→-1` 永久力、`2→1` 易伤）；`FeedVakuu` **+消耗**（`2→1` 固定费）；`LendEnergy` **+消耗**（`2→1` 固定费 + **`+1` 排队力量**）；`ScorchedSurge`（保留 `+4/+5` 临时力，`QueueBurnout(2, 1)` 仅当 `attacks.Count > 0` [不含反扑] 才扣 `-2` 永久力，**0 攻则转 `+1` 永久力**）；`BrittleBastion`（`15/18→20/24B`，**移除永久 `SlowPower`**、`2→1` 易伤）；`OverdrawSurge`（`+2E`、抽 `1→2`、`1 Art`、**`+1` 排队力量**、改为 **1 回合** `AddNextTurnMonsterEnergyPenalty(1)`，动态变量 `PermanentEnergyLoss → EnergyLoss`）；`CoiledRestraint`（`-6/-5→-4/-3` 临时力、`2→1` 虚弱、`+1/+2` 力）；`ShatteredPact` **+消耗**（`-14/-12→-10/-8` HP、`2→1` 易伤、`+1` 下回合费、**`+1/+2` 力**）。`1P` 6 回合白送能量 **`4.0 → 1.6`**。
- **单发未强化「本能反扑」与实时预览**：未打出攻击牌 **`10/12`**、剩余能量 **`8/10`**；`ScaleBacklashForPlayers` 对 `2..4P` 走 `ScaleInverseForPlayers(..., min: 1)`、对 **`5P+` 走整数向下取整 `Math.Max(1, solo / effN)`**（如 `8P A9`: `12/8 = 1`）。退出 Phase 2 时汇总为**单发可格挡未强化打击**（`DamageCmd.Attack(...).Unpowered()`，配嵌套 `UnpoweredSingleAttackIntent`）；`RebuildLiveIntent()` 实时叠加 `ComputeLivePendingBacklashForThisHand()`，每张指令牌 `OnPlay` 末尾刷新，退出时零重复计数。
- **手势回调**：`ClawDamageBonus 2 → 1`（`BastionBlockBonus = 3`、`HexStackBonus = 1` 保留）；`Hex` 移除对 `QueueStrength` / `QueueRitual` 的 `+1` 与对应 `ExtraHoverTips`（保留荆棘/虚弱/易伤/脆弱/灼伤/粘液/晕眩）。
- **通用 Phase 2 `Hook` 隔离**：在 `VakuuRemnantPatches.cs:721-799` 新增 5 处针对 `ThingsVakuuCommandCard` 短路的 Prefix：`Hook.BeforeCardPlayed`、`Hook.AfterCardPlayed`、`Hook.AfterCardExhausted`、`Hook.AfterCardDrawn`、`Hook.ModifyCardPlayCount`（双版签名逐字一致），保留既有 `ConfusedPower`、`VelvetChoker`、`CorruptionPower`、`BurningSticks` 豁免。

### 2.4 重点二：`ThingsCoalbellyFurnace`（燃煤胃炉）强化与双 Bug 修复

- **招式与高炉压全强化（`BaseHighPressureAttackBonus = 6 / 8` [A9]）**：
  - `STOKER_SHOVEL`：`12/14 → 18/21`（红线 **`24/29`**，动态 lambda 意图），格挡 `15/19 → 18/22`。
  - `CINDER_RAKE`：`7/8 → 10/12`（常规 `×2` / 红线 `×3`），自升压 **`+1 → +effectiveLivingPlayers`**（`1P:1, 2P:2, 3P:3, 4P:4, 8P:8`；满足 `1 + 2N == (2 + 2N) - 1`，**全人数档位均于 T5 同步进入红线**）。
  - `WHISTLE_CANNON`：`21/25 → 28/32`（红线 **`34/40`**，动态 lambda 意图），力量 **`+2 → +3/4`**（A9）。
  - 爆门易伤 **`2 → 1`**；`ThingsSlagCoal` 留手闷烧 **`3 → 5/6`**（A9，可格挡，不篡改规范模板变量）。
- **Bug A（并行车厢脱屏）**：`SyncEnvironmentVisuals` 中 `SetParallelAutoChoreography` / `SetParallelTrainState` / `SetParallelTargetCar` 补齐 `if (!bg.IsParallelTrainCombatControlled)` 守卫；档位速度与红线/急刹警报 FX 照常触发。并行武装车厢 `ThingsJourneyPropCatalog.cs` 维持 **`2×2 / 2×3`** 未改。
- **Bug B（联机队友阵亡炉压溢出）**：`ThingsBoilerPressurePower` 统一 `ComputeEffectiveLivingPlayerCount(ICombatState?)`，覆写 `OnCreatureDeathAsync`（`!wasRemovalPrevented`）与 `AfterSideTurnStart`，炉门关闭时钳位 `_pressure` 至 `MaxPressure - 1`（红线）、打开时钳位至 `MaxPressure`，同步刷新脉冲、`DynamicVars`（含新增 `HighPressureBonus` 与 `RakePressureGain`）、视觉与实时意图。

### 2.5 其余 4 组精英关键改动摘要

- **铁帆海盗船**：`BOARDING 8/10→20/23`、`BROADSIDE 5/6×3→8/9×3`、`RIGGING 12/15B→16/20B`、`FURY 4/5×4+1S→6/7×4+2S`、`CANNON_WALL 16/19+14/17B→24/28+18/22B`；`Cutlass 34–38/38–42 (6/7×2, 12/14+7/9B)`、`Gunner 30–34/34–38 (11/13, 9/11B+2S)`、`Bulwark 38–42/42–46 (11/14B, 10/12)`、`Bosun 34–38/38–42 (+2/+2S, 9/11)`、`Powder 28–32/32–36 (7/9B, 20/24)`；炸药桶反噬 **`24/10 → 18/6`**（移除未使用的 `PerExtraPlayerShipDamage`）。
- **贪婪巨著**：`PAGE_BITE 19/22→26/30`、`SPINE_SLAM 13/15+16/20B→20/23+20/24B`、`PAPER_FLURRY 6/7×3→9/10×3`、`GREEDY_INDEX +3/4S→+4/5S`、吞牌力量 **`2/3 → 3/4`**（4P 增量 `[1,1,1,0]=3` / `[1,1,1,1]=4`）。
- **司闸鬼**：`THROTTLE 11/13+10/14B→19/22+14/18B`、`CHAIN_WHIP 6/7→9/10`（`×2`/`×3`）、`PRESSURE 16/19+2S→21/25+3/4S`（A9）、`EMERGENCY_BRAKE 10+3G/12+4G→14+5G/16+6G`（5 档 `39/46`）+ **`+1` 永久力** + `[2] BuffIntent`（杜绝刷牌彻底锁死力量成长）、`REPRESSURIZE 9/11+12/15B→14/17+16/20B`；保留 `3×livingPlayers` 换挡门槛与红线弃 1 牌。
- **衔日食影兽**：`PECK1 16/18+12/15B→21/24+15/19B`、`PECK2 17/20+14/17B→22/26+17/21B`、`DESCENT 13/16+15/19B+4/5S→18/21+18/22B+5/6S`（同步蚀日力量与日冕 `5/6`）、`REND 11/13×2+12/15B→14/16×2+15/19B`（`38/44`）、`EXHALE 24/28→29/34`（`34/40`）+ 剥离后 **`+2` 未追踪永久力** + `[1] BuffIntent`。

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计与双版本构建门禁

| 检查项 | 结果 | 详情 |
| --- | --- | --- |
| `sts2_localization_audit` | **PASS** | `cards.json`（`126`）、`powers.json`（`432`）、`intentgraph.json`（`398`）共 **`956` 键**，全部 `0` missing / `0` extra / `0` issues（`valid: true`） |
| `verify_fmod.py` | **PASS** | `STS2_Things FMOD audit: PASS` |
| `verify_project.py` | **FAIL（仅无关并发文件）** | 唯一报错为外部并发编辑的 `Powers/ThingsOriginPower.cs`（`missing 'origin.NextMove.StateId == ThingsOriginFogmog.IllusionMoveId'`）；**本轮修改的全部 36 份文件、`intentgraph.json` 与本地化均零报错**，未越权触碰 `ThingsOriginPower.cs` |
| `v114.0` Release 构建 + 门禁 | **PASS** | `STS2_Things.dll` **`0w/0e`**、`BaseLibBridge.dll` **`0w/0e`**、`Merchant bargain presence: PASS`、`Unified SavedProperty cache contract: PASS (47 types)`、`Harmony target probe: PASS (3.0.3.0)` |
| `v111.1` Release 构建 + 门禁 | **PASS** | `STS2_Things.dll` **`0w/0e`**、`BaseLibBridge.dll` **`0w/0e`**、`Merchant bargain presence: PASS`、`Unified SavedProperty cache contract: PASS (47 types)`、`Harmony target probe: PASS (3.0.3.0)` |
| Godot 4.5.1 PCK 重导 | **PASS** | `Export log error lines: 0`，`669,266,572` B，共用写入 `build/v114.0` 与 `build/v111.1` |

### 3.2 原生 Godot 探针全量验收（`18/18` PASS · `19,903` 项显式计数断言/检查）

| 探针套件 | `v114.0` 结果 | `v114.0` 计数 / `stderr` | `v111.1` 结果 | `v111.1` 计数 / `stderr` |
| --- | :-: | --- | :-: | --- |
| `VakuuRemnant` | **PASS** | **`943`** assertions · `err=0B` *(加载日志确认 `v3.0.3 (v114.0)`)* | **PASS** | **`942`** assertions* · `err=0B` *(加载日志确认 `v3.0.3 (v111.1)`)* |
| `CoalbellyFurnace` | **PASS** | **`397`** assertions · `err=0B` *(含 Suite 2B/2C/2D)* | **PASS** | **`397`** assertions† · `err=0B` *(含 Suite 2B/2C/2D)* |
| `CorsairGalleon` | **PASS** | **`722`** assertions · `err=0B` | **PASS** | **`722`** assertions · `err=0B` |
| `GreedyTome` | **PASS** | 无显式计数 · `err=0B` | **PASS** | 无显式计数 · `err=0B` |
| `BrakeFiend` | **PASS** | **`94`** checks · `err=0B` | **PASS** | **`94`** checks · `err=0B` |
| `EclipseDevourer` | **PASS** | 无显式计数 · `err=166,104B`‡ | **PASS** | 无显式计数 · `err=158,436B`‡ |
| `ExtendedParty` | **PASS** | **`404`** assertions · `err=0B` | **PASS** | **`404`** assertions · `err=0B` |
| `JourneyEvents` | **PASS** | **`4,189`** assertions · `err=0B` *(加载日志确认 `v3.0.3 (v114.0)`)* | **PASS** | **`4,189`** assertions · `err=0B` *(加载日志确认 `v3.0.3 (v111.1)`)* |
| `JourneyProps` (`opengl3`) | **PASS** | **`3,203`** checks · `err=244B`§ | **PASS** | **`3,203`** checks · `err=244B`§ |
| **合计（18/18）** | **9/9** | **`9,952`** 项显式计数 | **9/9** | **`9,951`** 项显式计数（双版合计 **`19,903`**） |

- `*` `VakuuRemnant` 在 `v114.0` 与 `v111.1` 相差 `1` 条断言，系探针内既有的 `#if STS2_V111_1` 版本差异分支；另在 L1784 补齐并发 `ThingsSurrender` 测试的 `#if STS2_V111_1 UndoReadyToEndTurn / TryUndoReadyToEndTurn` 分支。
- `†` `CoalbellyFurnace` Suite 2C 首跑在 `v111.1` 合成战斗中于 `CombatSide.Player` 调用 `CreatureCmd.Kill` 触发了 `PlayerCmd.EndTurn` 对未初始化 `CombatTurnState` 的 `NullReferenceException`（`Hook.AfterDeath` 本身已在之前执行）；探针改为在 `CombatSide.Enemy` 下走完整 `CreatureCmd.Kill → Hook.AfterDeath → ThingsBoilerPressurePower.OnCreatureDeathAsync` 链路后，双版均复跑 **`397` assertions · `err=0B` PASS**（零 mod C# 改动）。
- `‡` `EclipseDevourer` 非零 `stderr` 已逐条核查：全部 **`18/18` 条 `NullReferenceException`**（双版完全一致）均来自既有合成环境的 `RunManager.get_IsSingleplayerOrFakeMultiplayer()`（`NCreature.AnimDie`），其余为既有的 `native Spine skeleton is missing 'cast'/'power_up'` 警告，非本轮引入。
- `§` `JourneyProps`（`opengl3`）`err=244B` 仅为既有 OpenGL 退出清理提示（`3 RIDs of type "CanvasItem" were leaked` + `ObjectDB instances leaked at exit`）。

### 3.3 诚实验证边界与未改动项

1. **未触碰无关并发报错**：`verify_project.py` 仅因外部并发文件 `Powers/ThingsOriginPower.cs` 报 1 条阈值合同告警，保留由对应改动方处理。
2. **`VoidFormPower` 费用改写边界**：`VakuuRemnantPatches.cs` 已隔离 5 处核心牌局 `Hook` 及 4 处既有特例，但未修改既有 `VoidForm` 切换抑制范围；若玩家在 `T2+` 带着 `VoidFormPower` 费用改写进入 Phase 2，其费用覆写边缘交互未在本轮单独新增实机验证。
3. **未做实机交互局与统一包/发布**：本轮全部验收基于 headless / OpenGL 3 原生 Godot 4.5.1 探针与蒙特卡洛仿真；未运行 `intentgraph2` 外部模组联调渲染、未重打 `build/unified/`、未安装至 Steam `mods/`、未改版本号（`3.0.3`）、未触碰存档或推送外部平台。

---

## 四、动效 GIF 说明

本轮为**纯数值平衡、指令牌库/规则重整与两处逻辑 Bug 修复**（未改动任何贴图、Spine 骨架、动画片段、着色器或粒子 VFX），按仓库交付规范无需录制或附带 `.gif` 动效预览；可视化验收以 1.1 节四联对照总览图 [`journey-elites-balance-20261207.png`](../previews/journey-elites-balance-20261207.png) 呈现。
