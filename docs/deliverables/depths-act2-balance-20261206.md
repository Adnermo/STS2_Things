# 第二幕「深处（ThingsDepths）」& Hive 遭遇柔和回调交付（2026-12-06）

- **日期**：2026-12-06
- **版本基线**：`STS2_Things v3.0.0`（未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本构建与原生探针验收
- **需求来源**：承接同日三层柔和回调（[`journey-act3-balance-20261206.md`](journey-act3-balance-20261206.md)），基于 [`2026-12-05`](depths-act2-balance-20261205.md) 二层对齐基线，对「深处（`ThingsDepths`）」偏紧遭遇与 `Hive` 模组 Boss「盛碗虫始祖（`ThingsBowlbugProgenitor`）」执行整体柔和回调：**伤害约 `-8% ~ -14%`、血量约 `-6% ~ -9%`、平滑 `A9` 爆发刺点、`FleetingEcho` 5 回合生存总额下调 `-16.7% / -17.2%`、4 位 Boss 恐惧（`Dread`）额外血量全部减半**；5 组原本已偏柔和的遭遇（`SanguineLeech`、`CaveMaw`、`ChromaticSlime`、`QuirkyHopper`、`GildedScarab`）保持原样。
- **并发会话协作说明**：本轮执行期间，外部并发会话同步重做了 `ThingsRadioJellyfish` / `ThingsRadioReceptionPower`（移除固定 `+2` 接收增伤，改为每回合每名玩家限张计数 `InitialCardLimit = 2`、每次调频 `+1`），并已完整合入并保留本轮设定的 `MinInitialHp = 136 / 152` 与固定 `BasePlaybackDamage = 8 / 10`（`BaseTuneBlock = 10 / 14`）；本轮未覆盖 `ThingsRadioJellyfish.cs`、`ThingsRadioReceptionPower.cs` 及 `things.radio.*` 本地化键。
- **交付边界**：未改动版本号（`3.0.0`）；未执行 `export_pck.ps1` 或 `build.ps1 -Install`（统一使用 `-SkipPck`）；未安装至玩家 Steam `mods/` 目录或触碰存档；未推送 Steam 工坊 / GitHub / Cloudflare R2。

---

## 一、成品（Finished Artifacts）

### 1.1 第二幕柔和回调可视化总览图

![STS2_Things v3.0.0 第二幕「深处」& Hive 遭遇柔和回调总览（2026-12-06）](../previews/depths-act2-balance-20261206.png)

- 预览图路径：[`docs/previews/depths-act2-balance-20261206.png`](../previews/depths-act2-balance-20261206.png)（`520,914` bytes，SHA-256 `6C354283D1D43A0E53EB4BC51634519D8B7B388300405545E169958C675A7B54`，已通过 `read_file` 两轮目视检查，零文字重叠/裁切）

### 1.2 核心修改文件索引

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **弱怪与常规种（10 份）** | [`ThingsLanternFish.cs`](../../STS2_Things/Monsters/ThingsLanternFish.cs)、[`ThingsScalePeeler.cs`](../../STS2_Things/Monsters/ThingsScalePeeler.cs)、[`ThingsRockSnail.cs`](../../STS2_Things/Monsters/ThingsRockSnail.cs)、[`ThingsCrystalSnail.cs`](../../STS2_Things/Monsters/ThingsCrystalSnail.cs)、[`ThingsSlimeSnail.cs`](../../STS2_Things/Monsters/ThingsSlimeSnail.cs)、[`ThingsSilkMoth.cs`](../../STS2_Things/Monsters/ThingsSilkMoth.cs)、[`ThingsGreatSilkMoth.cs`](../../STS2_Things/Monsters/ThingsGreatSilkMoth.cs)、[`ThingsWaterSponge.cs`](../../STS2_Things/Monsters/ThingsWaterSponge.cs)、[`ThingsLeechMother.cs`](../../STS2_Things/Monsters/ThingsLeechMother.cs)、[`ThingsFleetingEcho.cs`](../../STS2_Things/Monsters/ThingsFleetingEcho.cs) | 血量普遍下调 `-5.4% ~ -8.7%`、伤害下调 `-8.3% ~ -15.4%`；`FleetingEcho` 5 回合生存序列降至 `[18,21,24,27,30]` / `[24,27,31,34,38]`（`-16.7% / -17.2%`）；完整保留全部格挡、`OpeningCrawls`、联机分摊系数与 `LeechMother` 4P 初始镀层 `38/57` |
| **精英种（6 份*）** | [`MycorrhizalTwin.cs`](../../STS2_Things/Monsters/MycorrhizalTwin.cs)、[`ThingsMycorrhizalVanguard.cs`](../../STS2_Things/Monsters/ThingsMycorrhizalVanguard.cs)、[`ThingsMycorrhizalBulwark.cs`](../../STS2_Things/Monsters/ThingsMycorrhizalBulwark.cs)、[`ThingsReverseSalamander.cs`](../../STS2_Things/Monsters/ThingsReverseSalamander.cs)、[`ThingsRadioJellyfish.cs`](../../STS2_Things/Monsters/ThingsRadioJellyfish.cs)*、[`ThingsHumanFaceColumn.cs`](../../STS2_Things/Monsters/ThingsHumanFaceColumn.cs) | 4 组精英血量下调 `-6.1% ~ -8.1%`；双生子/蝾螈/石柱攻势下调 `-10.8% ~ -14.8%`；保留 `MycorrhizalTwin` 4P 镀层 `9/14`、蝾螈联机回流封顶 `2/3`、石柱 `CanChangeScale => false`；*`ThingsRadioJellyfish.cs` 已与并发会话限张重做合入并保留本轮 `136/152` HP 与 `8/10` 底伤 |
| **Boss 种（9 份）** | [`ThingsCaveGodBody.cs`](../../STS2_Things/Monsters/ThingsCaveGodBody.cs)、[`ThingsCaveGodHand.cs`](../../STS2_Things/Monsters/ThingsCaveGodHand.cs)、[`ThingsAbyssalInkmaw.cs`](../../STS2_Things/Monsters/ThingsAbyssalInkmaw.cs)、[`ThingsHumanFaceTowerFace.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerFace.cs)、[`ThingsHumanFaceTowerBastion.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerBastion.cs)、[`ThingsHumanFaceTowerLament.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerLament.cs)、[`ThingsHumanFaceTowerMockery.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerMockery.cs)、[`ThingsHumanFaceTowerWrath.cs`](../../STS2_Things/Monsters/ThingsHumanFaceTowerWrath.cs)、[`ThingsBowlbugProgenitor.cs`](../../STS2_Things/Monsters/ThingsBowlbugProgenitor.cs) | 4 位 Boss 本体血量下调 `-6.2% ~ -8.5%`，**恐惧（`Dread`）额外血量全部减半**（`+24→+12`、`+18→+8` 臂、`+28→+14`、`+46→+22` 塔、`+30→+14` 始祖）；本体/双臂/四面/始祖重砸伤害下调 `-8% ~ -14%`；始祖虫群甲壳 `6/8 → 5/7`（保留 `+2D`） |
| **意图图与本地化（3 份）** | [`intentgraph.json`](../../STS2_Things/intentgraph.json)、[`localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 同步 `ThingsBowlbugProgenitor` 4 个条件分支的 `THINGS_BOWLBUG_CARAPACE_POWER`（`6/8/8/10 → 5/7/7/9`）；同步 `things.scale_peeler.slam_{a0,a9}`（`10/11 → 9/10`）与 `things.tower_bastion.note_*`（12 键）中英各 **14 键**（未触碰 `things.radio.*`） |
| **回归探针（15 份）** | `LanternFishProbeNode.cs`、`LeechMotherProbeNode.cs`、`ScalePeelerProbeNode.cs`、`SilkMothProbeNode.cs`、`GreatMothRules.cs`、`WaterSpongeProbeNode.cs`、`MycorrhizalTwinsProbeNode.cs`、`CaveGodProbeNode.cs`、`DepthsAbyssalInkmawRules.cs`、`DepthsBalanceReview.cs`、`DepthsColumnRules.cs`、`DepthsColumnTracks.cs`、`DepthsFleetingEcho.cs`、`DepthsHumanFaceTowerRules.cs`、`DepthsStrongVariety.cs` | 同步全部硬编码血量、伤害、再生阈值、甲壳层数与人面塔 8 回合无减伤预算（`136/155 → 125/143`）、石柱 8 回合峰值预算（`45/51 → 39/45`）及双生子换血/萎蔫断言 |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam）

> 下表同时记录 **本轮 46/46 探针实际执行的 `-SkipPck` 构建快照** 与 **当前磁盘最新快照**（因并发 `RadioJellyfish` 会话在 `16:06` 完成末轮重编与 PCK 导出，已包含本轮全部源码与 `intentgraph.json` 改动）。

| 目标版本 | 文件 | 本轮探针实测大小 (B) | 本轮探针实测 SHA-256 | 当前磁盘 SHA-256（含并发水母末轮构建） |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,022,592` | `CDA068A2190A27BB29CEDA88FBEDAF3349CB9003B86DDF9C25BEF555C42E431D` | `47CCFC202148EEFB81E74CA62DC2801FAA97922337CCF6A399A5FB3D3FC9B6A7` (`7,021,568` B) |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `A57C3BD95555244F7F404BE905186D9D998E2A1F6A67973922BBAFFEE475694B` | 同左 (`297` B) |
| `v114.0` | `build/v114.0/STS2_Things.pck` | `691,907,788` | `1BCB3873F106DF8728C654B05E72B612C96BD71CA245BB6948F6EB4040FB9E6F` | `AC3C0C4068EC9178D10EF68F5FC29BEA148031D5BF305D792C4DDDD1A215BC28` (`691,892,860` B) |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | —（0w/0e） | `A9746CFE9C4456A27DB9FEBEE5853E451AA6B80C738E5C3EFA3438E76E519F81` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,972,416` | `FCE2488D34B522F2C9054998A4A724091AA0BBB423E365D74A7D4ABCF178D81D` | `2F9AA512EDC7BDC85FF346536F69C7A244951D6B13FB9CE589BE2971052C7408` (`6,972,928` B) |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` | 同左 (`297` B) |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `691,907,788` | `1BCB3873F106DF8728C654B05E72B612C96BD71CA245BB6948F6EB4040FB9E6F` | `AC3C0C4068EC9178D10EF68F5FC29BEA148031D5BF305D792C4DDDD1A215BC28` (`691,892,860` B) |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | —（0w/0e） | `81A4CDF5B892FCE01F546409C2EF88824E149B674C6E1BEB8F676C3C1FDC6028` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 分池收敛对照（原版 `Hive` vs `2026-12-05` 基线 vs `2026-12-06` 柔和回调）

地图经济 `ThingsDepths.cs:21-22, 56` 与原版 `Hive` 1:1 一致（`NumberOfWeakEncounters = 2`、`BaseNumberOfRooms = 14`）。所有原版 `Hive` 基准取自 `v0.114.0` 全 20 组遭遇（详见 [`depths-act2-balance-20261205.md`](depths-act2-balance-20261205.md)）。

| 分池 | 原版 `Hive` 均值 (`A0 / A8–A9`) | `2026-12-05` 基线 (`A0 / A8–A9`) | **`2026-12-06` 回调后 (`A0 / A8–A9`)** | 较 `12-05` / 较原版 |
| --- | --- | --- | --- | --- |
| **弱怪**（Depths 5*） | 血 `79.9 / 84.5` · DPT `17.9 / 20.2` | 血 `76.4 / 84.4` · DPT `14.1 / 17.5` | **血 `73.2 / 81.2`** · **DPT `12.9 / 16.1`** | 血 `-4.2%/-3.8%`（较原版 `-8.4%/-3.9%`）；DPT `-8.5%/-8.0%`（另含状态牌税） |
| **常规**（Depths 10） | 血 `126.6 / 131.7` · DPT `19.6 / 22.3` | 血 `123.0 / 136.2` · DPT `20.2 / 24.8` | **血 `117.4 / 130.5`** · **DPT `18.8 / 22.6`** | 血 `-4.6%/-4.2%`（A8 贴齐 `131.7` 仅 `-0.9%`）；DPT `-7.2%/-8.9%`（较原版 `-4.3%/+1.4%`） |
| **精英**（Depths 4） | 血 `145.0 / 161.0` · DPT `20.2 / 22.9` | 3 单/双血 `154.0 / 170.0` · DPT `20.2 / 23.2` | **3 单/双血 `142.0 / 158.0`** · **3 精英 DPT `17.7 / 20.6`**（含限张水母 `16.6 / 19.1`） | 血 `-7.8%/-7.1%`（较原版 `-2.1%/-1.9%`）；3 非重做精英 DPT `-13.2%/-12.0%` |
| **Boss**（3 Depths + 1 Hive） | 血 `369.3 / 389.3` · eHP `395.3 / 415.3` · DPT `20.3 / 23.3` | 4 本体均 `317.0 / 342.5` · **Dread `374.5`** | **4 本体均 `294.5 / 319.5`** · **Dread `335.0`** | 本体 `-7.1%/-6.7%`；**Dread `-10.5%`**（4 Boss 额外血量全减半）；伤害约 `-8% ~ -13%` |

> `*` 弱怪均值不含 `FleetingEchoWeak`（`999` HP 5 回合生存转化谜题）；若纳入 `Hive` 弱怪 `QuirkyHopperWeak`（`76/82` HP、`10.6/11.8` DPT），6 组弱怪均值为 `73.7 / 81.3` HP、`12.5 / 15.4` DPT。

### 2.2 全二幕 26 组遭遇（23 Depths + 2 Hive 独有 + 1 事件试炼）调优前后对照表

| # | 分池 | 遭遇 | 总生命 A0 (`12-05 → 12-06`) | 总生命 A8 (`12-05 → 12-06`) | 1P DPT A0 (`12-05 → 12-06`) | 1P DPT A9 (`12-05 → 12-06`) | 关键单体与机制改动 / 保留项 |
| :-: | --- | --- | --- | --- | --- | --- | --- |
| 1 | 弱 | **灯笼鱼 ×2** `LanternFishWeak` | `80` → **`74`** | `88` → **`82`** | `15.3` → **`13.3`** | `18.0` → **`15.7`** | 单只 `35–39/39–43`、`Bite 14/16`、`Tail 6×2/5×3`；保留 `Guard 8/10`、`TailHits 2/3`（稳态 4T `13.0/15.5`） |
| 2 | 弱 | **吸血血蛭 ×2** `SanguineLeechWeak` | `74`（保留） | `82`（保留） | `11.0`（保留） | `13.0`（保留） | 已偏柔和，保持不变（保留个人血蚀与 `2P+` 多数再寄生） |
| 3 | 弱 | **馋嘴洞胃** `CaveMawWeak` | `77`（保留） | `85`（保留） | `11.7`（保留） | `13.5`（保留） | 已偏柔和，保持不变（保留 4P 初始镀层 `38/48`） |
| 4 | 弱 | **流逝回影** `FleetingEchoWeak` | `999`（保留） | `999`（保留） | `28.8` → **`24.0`** | `37.2` → **`30.8`** | 5T 序列 `[22,25,29,32,36]→[18,21,24,27,30]`（总额 `144→120`, `-16.7%`）；A9 `[29..46]→[24,27,31,34,38]`（`186→154`, `-17.2%`） |
| 5 | 弱 | **蜗牛三重奏** `SnailTrioWeak` | `83` → **`77`** | `93` → **`87`** | `15.2` → **`12.8`** | `21.5` → **`18.5`** | 岩 `26–30/30–34` (`Crush 22/24`)、晶 `24–28/27–31` (`Bump 11/13`)、泥 `21–25/24–28` (`Bite 10/11`)；保留 `OpeningCrawls 2/1` 与全部壳盾 |
| 6 | 弱 | **刮甲石蚓** `ScalePeelerWeak` | `68` → **`64`** | `74` → **`70`** | `17.5` → **`15.8`** | `21.3` → **`19.7`** | `62–66/68–72`、`Chisel 11/13`、`SlamBase 9/10`、`Scrape 5/6×2`（0 甲基准 `10.0/11.7`）；保留 `Blk 7/9`、`3P+` 除数 |
| 7 | Hive弱 | **古怪跳虫** `QuirkyHopperWeak` | `76`（保留） | `82`（保留） | `10.6`（保留） | `11.8`（保留） | 已偏柔和，保持不变（同时保持 `verify_project.py:3860-3863` 合同） |
| 8 | 常规 | **灯笼鱼 ×3** `LanternFishEncounter` | `120` → **`111`** | `132` → **`123`** | `22.7` → **`19.7`** | `27.0` → **`23.3`** | 同 #1 共享物种（稳态 4T `19.5/23.3`） |
| 9 | 常规 | **吸血血蛭 ×3** `SanguineLeechEncounter` | `111`（保留） | `123`（保留） | `16.5`（保留） | `19.5`（保留） | 已偏柔和，保持不变 |
| 10 | 常规 | **水蛭母体** `LeechMotherEncounter` | `144` → **`139`** | `160` → **`154`** | `21.3` → **`20.3`** | `25.3` → **`23.7`** | 母体 `70/78→65/72`、`Sip 13/16→12/14`、`Crush 18/21→16/18`；保留 4P 镀层 `38/57`、沉眠 `3/2`、格挡 `6/7 & 8/9` |
| 11 | 常规 | **丝蛾三重奏** `SilkMothTrio` | `135` → **`125`** | `149` → **`139`** | `24.0` → **`22.0`** | `28.0` → **`24.0`** | 小蛾 `35–39/39–43`、大蛾 `48–54/54–60`、`Swoop 12/14`、`Flutter 5×2/5×2`；保留 `WeaveLayers 1/2` |
| 12 | 常规 | **七彩史莱姆** `ChromaticSlimeWeak` | `139`（保留） | `157`（保留） | `13.7`（保留） | `16.7`（保留） | 保持不变（`12-06` 已在 `ThingsChromaticFissionPower.cs` 补足玩家回合分裂 1 回合击晕） |
| 13 | 常规 | **海绵 + 2 血蛭** `SpongeLeechEncounter` | `120` → **`116`** | `132` → **`128`** | `19.5` → **`18.3`** | `22.8` → **`21.7`** | 海绵 `40–44/44–48`、`Attack 13/15`、`Spray 18/22`；保留 `SoakBlock 7/9`、`WaterGain 1/2`（被动 6T `8.5/9.8→7.3/8.7`） |
| 14 | 常规 | **海绵 + 2 灯笼鱼** `LanternSpongeEncounter` | `126` → **`116`** | `138` → **`128`** | `23.5` → **`20.7`** | `27.8` → **`24.2`** | 共享海绵 + 灯笼鱼联动下调（`-11.9% / -12.9%`） |
| 15 | 常规 | **丝蛾 + 2 蜗牛** `SilkSnailEncounter` | `95` → **`88`** | `106` → **`99`** | `16.7` → **`14.7`** | `23.3` → **`20.0`** | **A9 T2 峰值 `44 → 38`**（`-13.6%`） |
| 16 | 常规 | **石蚓 + 2 蜗牛** `ScalePeelerEncounter` | `123` → **`115`** | `136` → **`128`** | `26.2` → **`23.2`** | `35.3` → **`31.7`** | **A9 未破双盾 T2 峰值 `57 → 52`**（破岩蜗 `7` 盾即降至 `28`） |
| 17 | 常规 | **洞胃 + 灯笼鱼** `CaveMawLanternEncounter` | `117` → **`114`** | `129` → **`126`** | `19.7` → **`18.4`** | `22.5` → **`21.3`** | 洞胃保留 + 灯笼鱼下调 |
| 18 | 精英 | **菌根双生子** `MycorrhizalTwinsElite` | `152` → **`140`** | `168` → **`156`** | `21.5` → **`18.7`** | `24.8` → **`21.7`** | 单只 `70/78`；先锋 `14/16, 7/8×2, 7/9, 11/12`；壁垒 `5/7, 11/12, 12/14, 9/11`；保留 `Guard 10/12`、换血回 `3/4`、亡语 `3/4` 力与 4P 镀层 `9/14` |
| 19 | 精英 | **逆流蝾螈** `ReverseSalamanderElite` | `162` → **`150`** | `178` → **`166`** | `21.3` → **`18.7`** | `24.3` → **`21.7`** | `Tide 16/19`、`Tail 20/23`、`Roll 7/8×3`、`Gather 14/17`（0 回流 6T）；保留 `Growth 2/3`（多人封顶 `2/3`）与全部格挡 |
| 20 | 精英 | **收音水母** `RadioJellyfishElite`† | `148` → **`136`** | `164` → **`152`** | `19.5` → **`13.3`** | `22.5` → **`14.7`** | 合入并发会话限张重做（`CardLimit=2`, `+1/Tune`, 移 `+2` 固定底伤）+ 本轮 `136/152` HP 与 `BasePlayback 8/10`（2 攻/回合 `13.3/14.7`；T4 起 3 攻 `15.3/16.7`） |
| 21 | 精英 | **人面石柱（6 层）** `HumanFaceColumnEncounter` | `198` → **`186`** | `228` → **`210`** | `18.3` → **`15.6`** | `21.0` → **`18.3`** | 单层 `28–34/32–38`、`Knock 13/15`、`Rattle 5/6×2`；完整态单回合 `10–23 / 12–27`，坍塌上限 `39/45`；保留 `Seal 10/14` 与 `CanChangeScale => false` |
| 22 | Boss | **洞穴之神** *(共享)* `CaveGodBossEncounter` | `310` → **`288`** | `332` → **`310`** (`D:356→322`) | `~19.2` → **`~17.2`** | `~22.8` → **`~20.7`** | 本体 `+24→+12D`（半血 `144/155`）、`Jab 6/7×3`、`Guard 14/17`、`Crush 10/11×2`、`AngrySlam 19/23`；双臂 `62/68/+8D`（`76D`）、`10/12, 11/13, 12/14, 8/10, 18/21, Weak 16/18`；保留 `+3` P1 单臂加成与 `×1.2` 再生链（`62→74→89→107` / `68→82→98→118`） |
| 23 | Boss | **人面塔** `HumanFaceTowerBossEncounter` | `392` → **`366`** | `422` → **`396`** (`D:468→418`) | `17.0` → **`15.6`** *(8T)* | `19.4` → **`17.9`** *(8T)* | 四面 `88/92/98/88` / `95/100/106/95`（Dread `+5/+6/+6/+5 = +22D`）；**8T 无减伤预算 `136→125` / `155→143`**（0 怒目力 `13.0/15.2` DPT）；`Climax 13/15`、堡垒崩落 `17/19→10/12` |
| 24 | Boss | **深渊墨颚** `AbyssalInkmawBossEncounter` | `306` → **`286`** | `336` → **`314`** (`D:364→328`) | `~16.2` → **`~14.0`** | `~18.8` → **`~16.6`** | 本体 `+28→+14D`；`Undertow 5/6×2`、`InkSpray 10/12 & 12/14`、`TidalCrash 15/18 & 18/21`（含触手 `~18–20 / ~21–24`）；保留全部格挡与 5 触手反噬机制 |
| 25 | Hive Boss | **碗虫始祖** `BowlbugProgenitorBossEncounter` | `260` → **`238`** | `280` → **`258`** (`D:310→272`) | 约 `-12%` | 约 `-11%` | 本体 `+30→+14D`；`HeavySlam 14/16 → 12/14`；`SwarmCarapace 6/8 → 5/7`（`+2D → 7/9`） |
| 26 | 事件 | **鎏金甲虫** `GildedScarabEncounter` | `500×P`（保留） | `500×P`（保留） | `0` | `0` | 3 回合非致命 DPS 试炼，保持不变 |

> 注：表中 #13/#14/#15/#16 的 `12-05` DPT 按统一 6 回合精确公式复核（分别较旧稿简算相差 `0.2~0.7`）。

---

## 三、衍生物（Verification & Derivatives）

### 3.1 静态审计、PCK 校验与双版本构建门禁

| 检查项 | 结果 | 详情 |
| --- | --- | --- |
| `sts2_localization_audit` — `zhs ↔ eng` `intentgraph.json` | **PASS** | 双向均 **`356` 键，`0` 缺失，`0` 多余，`0` 问题**（含本轮中英各 `14` 键同步） |
| `python scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS`（退出码 `0`） |
| PCK 内 `intentgraph.json` 内容校验 | **PASS** | 解析 `build/{v114.0,v111.1}/STS2_Things.pck`（`15:40:43` 导出，4,350 项）：确认已内嵌 `THINGS_BOWLBUG_CARAPACE_POWER = 5/7/7/9`、`9+甲 / 10+甲`、`9+Blk / 10+Blk`、`崩落17→10`、`Drop 17→10` |
| `scripts/build.ps1 -TargetVersion v114.0 -SkipPck` | **PASS** | **`0` 警告 `0` 错误**；FMOD / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（47 类）/ `Harmony`（`3.0.0.0`）全绿 |
| `scripts/build.ps1 -TargetVersion v111.1 -SkipPck` | **PASS** | **`0` 警告 `0` 错误**；FMOD / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（47 类）/ `Harmony`（`3.0.0.0`）全绿（首轮曾遇并发会话保存 `ThingsRadioReceptionPower.cs` 间隙短暂 CS0117，待其落盘后零修改一次通过） |

### 3.2 双版本全量二层原生 Godot 探针验收表（23 组 × 2 版本 = 46 次运行）

> 通过汇总：**`46 / 46` 次全绿 `exit=0` 且全 `0 stderr`（`err=0B`）**；明确输出断言计数的套件合计 **`11,684`（`v114.0`）+ `11,309`（`v111.1`）= `22,993` 项断言 `PASS`**，另加 `10` 次完整行为/离屏动作回归 `PASS`。

| # | 探针套件 | 分组 | `v114.0` 结果 | `v111.1` 结果 | 断言数 / 关键验证点 |
| :-: | --- | --- | --- | --- | --- |
| 1 | `LanternFish` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **78** / **78** (`35–39/39–43`, `14/16`, `6×2/5×3`, `8/10`) |
| 2 | `LeechMother` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **121** / **121** (`65/72`, `12/14`, `16/18`, 4P 镀层 `38/57`) |
| 3 | `WaterSponge` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **278** / **278** (`40–44/44–48`, `13/15`, `18/22`, 易伤喷淋 `27`) |
| 4 | `SilkMoth` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **236** / **236** (`35–39/39–43`, 大蛾 `48–54/54–60`, `12/14`, `5×2/5×2`) |
| 5 | `ScalePeeler` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **54** / **54** (`62–66/68–72`, `11/13`, `9/10`, `5/6×2`, 吸甲/猛砸) |
| 6 | `MycorrhizalTwins` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **107** / **107** (`70/78`, 双生新伤, 换血, 萎蔫 `12`, 4P 镀层 `9/14`) |
| 7 | `SanguineLeech` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **279** / **279** (保留项零回归) |
| 8 | `ChromaticSlime` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **201** / **201** (保留项 + 分裂击晕零回归) |
| 9 | `QuirkyHopper` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | `PASS` / `PASS` (保留项零回归) |
| 10 | `ExtendedParty` | 独立 | **PASS** (`0B`) | **PASS** (`0B`) | **404** / **404** (`>4P` 兼容与二幕 4P 初始镀层校准) |
| 11 | `Depths_Balance` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **8,327** / **8,329*** (`--balance-only`, 含 `BowlbugProgenitor 12/14 & 5/7`, 蝾螈 `150/166`, 水母, 洞胃) |
| 12 | `Depths_Inkmaw` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **415** / **415** (`286/314` HP, 5 触手, 25% DR, 20 反噬) |
| 13 | `Depths_Modes` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **388** / **9** (`v114.0` 覆盖全部 Dread Boss 加血与恢复) |
| 14 | `Depths_Tower` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **267** / **267** (`366/396` HP, **8T 预算 `125/143`**, 崩落 `17/19→10/12`, Osty/投降回归) |
| 15 | `Depths_ColumnRules` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **191** / **191** (`28–34/32–38`, `13/15`, `10/12`, 8T 峰值 `39/45`) |
| 16 | `Depths_FleetingEcho` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **117** / **117** (`--fleeting-echo-combat-only`, `[18..30]` / `[24..38]`) |
| 17 | `Depths_CaveGodDoom` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **67** / **67** (双臂末日回归) |
| 18 | `Depths_LeechSurrender` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **64** / **64** (母蛭唤醒/投降/Z-index) |
| 19 | `Depths_RadioJellyfish` | `DepthsProbe` | **PASS** (`0B`) | **PASS** (`0B`) | **90** / **92*** (`136/152` HP, `8/10` 底伤, 限张计数) |
| 20 | `CaveGod_Behavior` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `PASS` / `PASS` (`288/310` 本体, `144/155` 半血, `62/68` 臂, `107/118` 再生) |
| 21 | `CaveGod_Actions` | `CaveGodProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `PASS` / `PASS` (`--rendering-driver opengl3` 离屏 Spine 动作回归) |
| 22 | `CaveGod_Target` | `CaveGodTargetProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `PASS` / `PASS` (1/2/4P 随机目标与倒地保护) |
| 23 | `CaveGod_Retaliation` | `CaveGodTargetProbe` | **PASS** (`0B`) | **PASS** (`0B`) | `PASS` / `PASS` (荆棘站立 100% vs 倒地 25%) |

> `*` `Depths_Balance`（`8,327 → 8,329`）与 `Depths_RadioJellyfish`（`90 → 92`）在 `v111.1` 多出的 2 项断言来自并发会话在两次构建间隙新增的水母能力牌测试断言；探针脚本已加入运行时版本标签守卫（强制校验 `STS2_Things v3.0.0 (<Target>)` 防跨目标 DLL 串读）。

### 3.3 诚实验证边界

- **已验证**：`verify_project.py`、双向 `sts2_localization_audit`（356 键）、PCK `intentgraph.json` 字节解包校验、`v114.0` 与 `v111.1` 零警告 Release 构建及全门禁（FMOD / `BaseLibBridge` / `Merchant bargain` / `SavedProperty` 47 类 / `Harmony` `3.0.0.0`）、46/46 次原生 Godot 探针（`22,993` 项计数断言，全 `0 stderr`），以及四联总览图两轮目视检查。
- **未执行 / 跳过**：
  - `--column-tracks-only`（含场景渲染等待，无头模式超时；`DepthsColumnTracks.cs` 已零警告编译并同步 `28..34` 范围）与各独立探针 `--visual`（`MycorrhizalVisualProbe.cs:82` 存既有 `102` HP 历史断言）；
  - 两项在 [`depths-act2-balance-20261205.md`](depths-act2-balance-20261205.md) 已记录的既有无关失败套件（`DepthsStrong` L872 水母 64×64 图标、`DepthsCaveGodShackles` L40 `DarkShacklesPower` 击杀清力量）；
  - Steam 完整客户端手工实局试玩、真实网络联机与统一包（`build/unified/`）重新打包（若要同步发布到 `unified`，请在所有并发会话空闲后统一执行一次完整双版/统一打包）。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮交付为**纯数值回调、`intentgraph.json` 注记同步与探针断言更新**，未修改任何怪物立绘、Spine 骨骼、Shader、粒子 VFX 或动画时序，因此不另行录制新动效 GIF；视觉与动效基线继续沿用各怪物既有交付文档。
