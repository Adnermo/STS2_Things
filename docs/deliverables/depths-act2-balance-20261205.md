# 第二幕「深处（The Depths）」& Hive 遭遇数值对齐原版「蜂巢（Hive）」平衡调优交付

- **日期**：2026-12-05
- **版本基线**：`STS2_Things v2.0.13`（未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本同步构建与验收
- **需求来源**：用户反馈二层整体强度偏弱，对照原版《杀戮尖塔 2》第二幕唯一章节「蜂巢（`Hive`）」全 20 组（+ 2 事件）遭遇基准，对「深处（`ThingsDepths`）」全部 **23 组遭遇**及 `Hive` 注入的模组遭遇（`QuirkyHopperWeak`、`BowlbugProgenitor`、`CaveGod` 共享）执行 1P（`A0` / `A8–A9` / `Dread`）强度抬升与平滑校准，同时完整保留 `2026-12-03` 人面塔平衡、`2026-12-04` 多人联机公平修复、`RadioJellyfish` 最新 `1/N` 计数重做与 `2026-12-05` 洞穴之神臂体改版机制。
- **交付边界**：未安装至玩家 Steam `mods/` 目录，未推送 Steam 工坊 / GitHub / Cloudflare R2，未改动版本号（`2.0.13`），未触碰其余未提交工作区内容。

---

## 一、成品（Finished Artifacts）

### 1.1 第二幕对齐可视化总览图

![STS2_Things 第二幕「深处」& Hive 遭遇数值对齐原版「蜂巢」总览](../previews/depths-act2-balance-20261205.png)

- 预览图路径：[`docs/previews/depths-act2-balance-20261205.png`](../previews/depths-act2-balance-20261205.png)（`554,829` bytes，SHA-256 `0AA6EAA83EC742B0CDA43E12FE332F58D5CF819711BC6AC198F5A80F44D5E790`）

### 1.2 核心修改文件索引

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **共享弱/常规种（11 份）** | [`ThingsLanternFish.cs`](../../STS2_Things/Monsters/ThingsLanternFish.cs)、[`ThingsSanguineLeech.cs`](../../STS2_Things/Monsters/ThingsSanguineLeech.cs)、[`ThingsLeechMother.cs`](../../STS2_Things/Monsters/ThingsLeechMother.cs)、[`ThingsCaveMaw.cs`](../../STS2_Things/Monsters/ThingsCaveMaw.cs)、[`ThingsCrystalSnail.cs`](../../STS2_Things/Monsters/ThingsCrystalSnail.cs)、[`ThingsSlimeSnail.cs`](../../STS2_Things/Monsters/ThingsSlimeSnail.cs)、[`ThingsRockSnail.cs`](../../STS2_Things/Monsters/ThingsRockSnail.cs)、[`ThingsScalePeeler.cs`](../../STS2_Things/Monsters/ThingsScalePeeler.cs)、[`ThingsWaterSponge.cs`](../../STS2_Things/Monsters/ThingsWaterSponge.cs)、[`ThingsSilkMoth.cs`](../../STS2_Things/Monsters/ThingsSilkMoth.cs)、[`ThingsGreatSilkMoth.cs`](../../STS2_Things/Monsters/ThingsGreatSilkMoth.cs) | 消除 `A0→A8/A9` 过陡的 `+25%~35%` 断崖，将严重偏脆/刮痧的 A0（及部分 A8）血量与输出抬至原版 `Hive` 均值；平滑 `RockSnail` A9 `Crush 32→28`（保留 `OpeningCrawls=1` 身份）；移除 `GreatSilkMoth` 冗余 `FlutterDamage` 覆写；校准 `CaveMaw` 与 `LeechMother` 联机首次 `PlatingPower`（`7× → 4.8×`） |
| **常规/Hive 弱怪（2 份）** | [`ThingsChromaticSlimeLarge.cs`](../../STS2_Things/Monsters/ThingsChromaticSlimeLarge.cs)、[`ThingsQuirkyHopper.cs`](../../STS2_Things/Monsters/ThingsQuirkyHopper.cs) | 彩泥保留 `1/3` 分裂血量链，微抬 A0 飞溅/猛砸 `+2`；古怪跳虫 `68/72 → 76/82` 血、三招各 `+2` 对齐原版 `ThievingHopper`（保留 `Flutter(3)`），并补 `HashSet<ulong>` `player.NetId` 去重 |
| **精英（6 份）** | [`ThingsMycorrhizalVanguard.cs`](../../STS2_Things/Monsters/ThingsMycorrhizalVanguard.cs)、[`ThingsMycorrhizalBulwark.cs`](../../STS2_Things/Monsters/ThingsMycorrhizalBulwark.cs)、[`ThingsReverseSalamander.cs`](../../STS2_Things/Monsters/ThingsReverseSalamander.cs)、[`ThingsReverseCurrentPower.cs`](../../STS2_Things/Powers/ThingsReverseCurrentPower.cs)、[`ThingsRadioJellyfish.cs`](../../STS2_Things/Monsters/ThingsRadioJellyfish.cs)、[`ThingsHumanFaceColumn.cs`](../../STS2_Things/Monsters/ThingsHumanFaceColumn.cs) | 补强全部 4 组精英攻势（均值 DPT `A0 16.2→20.2 / A9 18.7→23.2` 对齐原版 `20.2 / 22.9`）；水母增血 `130/144→148/164` 且 `BasePlaybackDamage 4→8`（开局底伤 `6/8→10/12`）；石柱略降单层血量 `34–40→30–36`（去海绵感）并大幅抬升攻势（`Knock 11/12→15/17`）；修复 `ThingsUpstreamRecall` 多人词条显示 `{Amount}` `2/3→1` 偏差 |
| **Boss（4 份）** | [`ThingsCaveGodBody.cs`](../../STS2_Things/Monsters/ThingsCaveGodBody.cs)、[`ThingsCaveGodHand.cs`](../../STS2_Things/Monsters/ThingsCaveGodHand.cs)、[`ThingsAbyssalInkmaw.cs`](../../STS2_Things/Monsters/ThingsAbyssalInkmaw.cs)、[`ThingsBowlbugProgenitor.cs`](../../STS2_Things/Monsters/ThingsBowlbugProgenitor.cs) | 洞穴之神本体 **`226/244/262D → 310/332/356D`**（补偿 12-05 站立核心去除 75% 减伤后的直拆漏洞；双臂 `68/75` 与 `×1.2` 再生链保留）并全面补强本体/双臂伤害；深渊墨颚 `288/316 → 306/336` 并抬升本体 3 个攻击回合伤害；碗虫始祖数值不变，仅补 `DisruptMove` `.Where(c => c.IsAlive)` 与修正过时注释 |
| **本地化与源码合同** | [`localization/{zhs,eng}/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`scripts/verify_project.py`](../../scripts/verify_project.py) | 同步 `14` 中 / `14` 英 `intentgraph.json` 硬编码格挡/镀层/底伤注记（`cave_maw`、`lantern_fish`、`radio`、`sanguine_leech`、`scale_peeler`、`sponge`）；更新 `verify_project.py:3860-3863` `ThingsQuirkyHopper` 4 项合同 |
| **回归探针（17 份）** | 9 组独立探针、`tools/DepthsProbe/`（5 份）、`CaveGodProbeNode.cs`、`ExtendedPartyProbe/DepthsProbeNode.cs` | 同步全部硬编码断言；新增 `DepthsStrongVariety` 4P `ThingsUpstreamRecall.Amount == 1` 检查、`DepthsColumnTracks` 防 81 伤击杀 80 血假人保护、以及 `ExtendedPartyProbe` `VerifyAct2CalibratedInitialPlatingAsync()`（验证二幕 4P `CaveMaw 38/48`、`LeechMother 38/57`） |

### 1.3 隔离构建产物与 SHA-256 校验（未安装至 Steam）

| 目标版本 | 文件 | 大小 (Bytes) | SHA-256 |
| --- | --- | ---: | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,470,144` | `FA78909C1B590D8524EA20E9B4AD60E112F4FABBCE5126E62196753F99BD9F14` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `298` | `3CC39D1DC189EA53E4B3188439D1F0C930924ABF506FF13377D11E27D382B52C` |
| `v114.0` | `build/v114.0/STS2_Things.pck`（共用） | `819,891,940` | `FB3E5FA1EC3132C83CEFB4EDEE412714F009CBB60E1304BAB49E0260261FA4CB` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `514AC27717B642B5E60257B60F2886072CE6FA345D536CFA80A97EE5CF7CE973` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,423,552` | `F673B22E863301ADDA99C240D6142F1778BBE5BAC874C1F631F5A2A6CF9447DF` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `298` | `8F8F9A1604A262C504979D281C3FA3E9472808EAF1F82CEDE187661C5C733854` |
| `v111.1` | `build/v111.1/STS2_Things.pck`（共用） | `819,891,940` | `FB3E5FA1EC3132C83CEFB4EDEE412714F009CBB60E1304BAB49E0260261FA4CB` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `D9B31EFDAB4D1AABB3F51F8831B7AF1855369A7173FBB8BCC32F4CD5EA20407B` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 原版 STS2 `v0.114.0` 第二幕「蜂巢（`Hive`）」基准（全 20 组 + 2 事件遭遇）

- **唯一二幕**：`Overgrowth`/`Underdocks` 为一幕（`Index=0`），**`Hive` 为唯一二幕（`Index=1`，2 弱怪、14 房）**，`Glory` 为三幕（`Index=2`）。
- **二幕原生联机缩放**：**非 Boss 与 Boss 均为 `M = 1.2`**（血量 `1 / 2.4 / 3.6 / 4.8×`；`ValueProp.Move` 格挡 `1 / 2.0 / 3.6 / 4.8×`；`Plating` 首次 `(2P-1)×`、每回合 `-P`；`Artifact` `+P-1`）。
- **`v111.1 → v114.0` 原版数值差异**：`Tunneler` 钻地攻 `23/26 → 24/28`；`InfestedPrism` **重做移除全部格挡**（eHP `-31/-35`），T2 改为 `15/17`、T4 改为 `8/10 + Vuln 1`（DPT `+2.5/+2.7`）；`HardToKill(9)` 改为格挡后限伤；新增 `Dread` 模式（锁 `A10`）。

| 分池 | 数量 | 1P 原始生命区间 (`A0 / A8`) | 均值 · 中位 (`A0 / A8`) | 1P 有效血量 eHP | 1P T1 均值 (`A0 / A9`) | 1P 场均 DPT (`A0 / A9`) |
| --- | :-: | --- | --- | --- | --- | --- |
| **弱敌** | `4` | `75.5–87.0` / `78.0–92.0` | **均 `79.9 / 84.5`** · 中 `78.5 / 84.0` | `78–119` (`97.6`) / `84–129` (`104.0`) | `15.3 / 17.1` | `10.4–24.8` (**均 `17.9`**) / `11.6–26.6` (**均 `20.2`**) |
| **常规（全部）** | `10` | `104–174` / `112–179` | **均 `126.6 / 131.7`** · 中 `123.5 / 129.0` | `104–187` (`138.0`) / `112–195` (`144.8`) | `8.2 / 9.3`（多怪 `14.6 / 16.6`） | `11.0–30.7` (**均 `19.6`**，含毒 `20.3`) / `13.3–33.4` (**均 `22.3`**，含毒 `22.9`) |
| **精英** | `3` | `129–161` / `147–171` | **均 `145.0 / 161.0`** | `145–161` (`153.3`) / `165–172` (`169.3`) | **`20.0 / 23.0`** | `14.3–31.3` (**均 `20.2`**，含 Prism 2 技 `22.7`) / `16.2–35.3` (**均 `22.9`**，含 2 技 `26.6`) |
| **Boss** | `3` | `321–408` / `341–428` | **均 `369.3 / 389.3`** · 中 `379 / 399` | `321–439` (`395.3`) / `341–459` (`415.3`) | `5.3 / 6.7` | `13.5–21.6`（含解体 **均 `20.3`**） / `15.5–25.6`（含解体 **均 `23.3`**） |

### 2.2 根因诊断与分池收敛结果

原版 `Hive` 从 `A0` 到 `A8/A9` 仅抬升 `+4%~15%`，而 `Depths` 历史回调后残留 **`+25%~35%` 血量 / `+30%~70%` 伤害的陡峭进阶断崖**，叠加洞穴之神 `2026-12-05` 改版去除站立核心 `75%` 减伤后未回调本体血量，造成二层明显偏弱。

| 分池 | 原版 `Hive` 均值 (`A0 / A8–A9`) | 调优前均值 (`A0 / A8–A9`) | 调优后均值 (`A0 / A8–A9`) | 收敛评价 |
| --- | --- | --- | --- | --- |
| **弱怪**（Depths 5*） | 血 `79.9 / 84.5` · DPT `17.9 / 20.2` | 血 **`60.9 / 77.4`** · DPT `11.7 / 17.0` | **血 `76.4 / 84.4`** · DPT **`14.1 / 16.7`**（+状态牌税 ~`16–18 / 19–21`） | A8 血量误差仅 `0.1` HP；*不含 `FleetingEcho 999` 生存战 |
| **常规**（Depths 10） | 血 `126.6 / 131.7` · DPT `19.6 / 22.3` | 血 **`101.8 / 126.1`** · DPT `17.3 / 24.4` | **血 `123.0 / 136.2`** · DPT **`20.2 / 24.8`**（破蚓盾 `24.1`） | A0 血量/DPT 均落在原版均值 ±3% 内 |
| **精英**（Depths 4） | 血 `145.0 / 161.0` · DPT `20.2 / 22.9` | 3 单/双血 `145.7 / 161.7` · DPT **`16.2 / 18.7`** | 3 单/双 **血 `154.0 / 170.0`** · DPT **`20.2 / 23.2`** | A0/A9 DPT 分别精确命中 `20.2` / `23.2` |
| **Boss**（3 Depths + 1 Hive） | 血 `369.3 / 389.3` · eHP `395.3` · DPT `20.3 / 23.3` | 洞穴神本体 **`226/244`**（DPT `13.8/16.3`） | 洞穴神 **`310/332`**（eHP `~360`、DPT `~19.2/22.8`）；4 Boss 均 eHP **`~421`** | 全部 4 Boss 进入原版 `321–439` / `20–23` DPT 区间 |

### 2.3 全二幕 26 组战斗遭遇（+ 1 事件试炼）调优前后对照表

| # | 分池 | 遭遇 | 总生命 A0（前→后） | 总生命 A8（前→后） | 1P DPT A0（前→后） | 1P DPT A9（前→后） | 关键单体与机制调整 |
| :-: | --- | --- | --- | --- | --- | --- | --- |
| 1 | 弱 | **灯笼鱼 ×2** `LanternFishWeak` | `68` → **`80`** | `87` → **`88`** | `13.0` → **`15.3`** | `18.0` → `18.0` | 单只 `38–42/42–46`、`Bite 16/18`、`Tail 7×2/6×3`、`Guard 8/10` |
| 2 | 弱 | **吸血血蛭 ×2** `SanguineLeechWeak` | `52` → **`74`** | `67` → **`82`** | `9.0` → **`11.0`** | `12.0` → **`13.0`** | 单只 `35–39/39–43`、`Sip 11/13`、`Curl 6/8`（保留个人血蚀与 `2P+` 多数再寄生） |
| 3 | 弱 | **馋嘴洞胃** `CaveMawWeak` | `67` → **`77`** | `84` → **`85`** | `7.8` → **`11.7`** | `10.7` → **`13.5`** | `Plating 8/12→8/10` + **4P 校准 `38/48`**；`Devour 14/17`、`Bite 22/25`、`Press 10/11×2` |
| 4 | 弱 | **流逝回影** `FleetingEchoWeak` | `999`（保留） | `999`（保留） | `28.8`（5T） | `37.2`（5T） | 5 回合生存转化谜题，保持不变 |
| 5 | 弱 | **蜗牛三重奏** `SnailTrioWeak` | `67.5` → **`83`** | `87` → **`93`** | `13.8` → **`15.2`** | `23.5` → **`21.5`** | 晶 `26–30/29–33` (`13/15`)、泥 `23–27/26–30` (`11/13`)、岩 `28–32/32–36` (`Crush 26/28`，保留 A9 `OpeningCrawls=1` 与 `intentgraph:6309` 阈值) |
| 6 | 弱 | **刮甲石蚓** `ScalePeelerWeak` | `50` → **`68`** | `62` → **`74`** | `14.7` → **`17.5`** | `21.0` → **`21.3`** | `66–70/72–76`、`Blk 7/9`、`Chisel 13/15`、`SlamBase 10/11`、`Scrape 6/7×2`（保留 `3P+` 除数） |
| 7 | Hive弱 | **古怪跳虫** `QuirkyHopperWeak` | `68` → **`76`** | `72` → **`82`** | `9.4` → **`10.6`** | `10.6` → **`11.8`** | 对齐原版 `ThievingHopper 79/84`；三招 `+2` (`17/21/15` A0, `19/23/17` A9)；保留 `Flutter(3)`；补 `NetId` 去重 |
| 8 | 常规 | **灯笼鱼 ×3** `LanternFishEncounter` | `102` → **`120`** | `130.5` → **`132`** | `19.7` → **`22.7`** | `27.0` → `27.0` | 同 #1 共享物种同步收益 |
| 9 | 常规 | **吸血血蛭 ×3** `SanguineLeechEncounter` | `78` → **`111`** | `100.5` → **`123`** | `13.5` → **`16.5`** | `18.0` → **`19.5`** | 同 #2（0 血蚀基准；留寄生再加个人血蚀） |
| 10 | 常规 | **水蛭母体** `LeechMotherEncounter` | `118` → **`144`** | `148` → **`160`** | `18.3` → **`21.3`** | `24.3` → **`25.3`** | 母体 `66/81→70/78`、`Sip 13/16`、`Crush 18/21` + **4P 初始镀层校准 `38/57`**（含 2 子蛭） |
| 11 | 常规 | **丝蛾三重奏** `SilkMothTrio` | `111` → **`135`** | `144.5` → **`149`** | `20.0` → **`24.0`** | `28.0` → `28.0` | 小蛾 `38–42/42–46`、大蛾 `52–58/58–64`、`Swoop 14/16`、`Flutter 5/6×2`（删大蛾冗余覆写） |
| 12 | 常规 | **七彩史莱姆** `ChromaticSlimeWeak` | `139`（保留） | `157`（保留） | `12.3` → **`13.7`** | `16.7` → `16.7` | 保留 `1/3` 分裂链血量；大泥 A0 `Splash 9→11`、`Slam 24→26` |
| 13 | 常规 | **海绵 + 2 血蛭** `SpongeLeechEncounter` | `89` → **`120`** | `114` → **`132`** | `16.5` → **`19.2`** | `21.8` → **`22.8`** | 海绵 `44–48/48–52`、`Slap 15/17`、`Spray 21/25`、`Soak 7/9` |
| 14 | 常规 | **海绵 + 2 灯笼鱼** `LanternSpongeEncounter` | `105` → **`126`** | `134` → **`138`** | `20.5` → **`23.0`** | `27.8` → `27.8` | 共享物种同步对齐原版均值 `126.6 / 131.7` |
| 15 | 常规 | **丝蛾 + 2 蜗牛** `SilkSnailEncounter` | `75` → **`95`** | `97` → **`106`** | `15.0` → **`16.0`** | `25.3` → **`23.3`** | eHP `115/134`；A9 T2 峰值 `48 → 44` |
| 16 | 常规 | **石蚓 + 2 蜗牛** `ScalePeelerEncounter` | `94` → **`123`** | `118.5` → **`136`** | `23.0` → **`26.0`** | `37.0` → **`35.3`** | A9 未破双盾 T2 峰值 `60 → 57`（破岩蜗 `7` 盾即降 `29`） |
| 17 | 常规 | **洞胃 + 灯笼鱼** `CaveMawLanternEncounter` | `101` → **`117`** | `127.5` → **`129`** | `14.5` → **`19.7`** | `19.7` → **`22.5`** | 洁净基准（吞碎石后略高） |
| 18 | 精英 | **菌根双生子** `MycorrhizalTwinsElite` | `152`（保留） | `168`（保留） | `18.3` → **`21.5`** | `21.2` → **`24.8`** | 先锋 `16/18, 8/9×2, 8/10, 12/14`；壁垒 `6/8, 10/12, 12/14, 14/16`；保留 4P 镀层 `9/14` |
| 19 | 精英 | **逆流蝾螈** `ReverseSalamanderElite` | `155` → **`162`** | `173` → **`178`** | `19.0` → **`21.5`** | `21.7` → **`24.5`** | `18/21, 23/26, 8/9×3, 16/19`（0 回流）；保留 `2P+` `+1`/次封顶 `2/3`；修 `Reflux` 联机显示为 `1` |
| 20 | 精英 | **收音水母** `RadioJellyfishElite` | `130` → **`148`** | `144` → **`164`** | `14.7` → **`19.5`** | `17.0` → **`22.5`** | `BasePlaybackDamage 4→8`（A9 `6→10`，开局底伤 `6/8→10/12`）；保留最新 `1/N` 实时计数 |
| 21 | 精英 | **人面石柱（6 层）** `HumanFaceColumnEncounter` | `222` → **`198`** | `258` → **`228`** | `12.7` → **`18.3`** | `14.7` → **`21.0`** | 单层 `30–36/35–41`；`Knock 15/17`、`Rattle 6/7×2`（去海绵感、强化 T1 `11→15` 压迫） |
| 22 | Boss | **洞穴之神** *(共享)* `CaveGodBossEncounter` | `226` → **`310`** | `244` → **`332`** (`D:356`) | `13.8` → **`~19.2`** | `16.3` → **`~22.8`** | 本体 `+37%` 补齐 12-05 站立 100% 承伤缺口；双臂 `68/75` 与 `×1.2` 再生不变；本体/臂攻全面 `+2~5`（断爪 DPT `14.6/17.5`） |
| 23 | Boss | **人面塔** `HumanFaceTowerBossEncounter` | `392`（保留） | `422` (`D:468`) | `14.2`（0 触发） | `16.7`（0 触发） | 已于 `2026-12-03` 专项平衡、碎面连击期 `~19–26` DPT，完整保留 |
| 24 | Boss | **深渊墨颚** `AbyssalInkmawBossEncounter` | `288` → **`306`** | `316` → **`336`** (`D:364`) | `12.8` → **`~16.2`** | `14.9` → **`~18.8`** | `Undertow 6/7×2`、`TidalCrash 17/20 & 21/24`、`InkSpray 11/13 & 14/16`（含小触 `~20–23 / 24–27`） |
| 25 | Hive Boss | **碗虫始祖** `BowlbugProgenitorBossEncounter` | `260`（保留） | `280` (`D:310`) | `~14–22` | `~16–25` | 含虫群 eHP `450–550` 已对齐；仅修 `DisruptMove` `.Where(c => c.IsAlive)` 与过时注释 |
| 26 | 事件 | **鎏金甲虫** `GildedScarabEncounter` | `500×P`（保留） | `500×P`（保留） | `0` | `0` | 3 回合非致命 DPS 试炼，保持不变 |

> **其他审计记录（未越界改动）**：`Events/ThingsBitterQuarrel.cs:272` 在 `Hive` `BackUnderdog` 分支对开局带 `2` 层人工制品的 `Chomper` 施加 `3` 层易伤会被抵消 1 层人工制品；因属事件逻辑且非本轮数值范围，留待后续独立处理。

---

## 三、衍生物（Verification & Derivatives）

### 3.1 静态审计与双版本构建门禁

| 检查项 | 结果 | 详情 |
| --- | --- | --- |
| `sts2_localization_audit` — `intentgraph.json` | **PASS** | `356` 键，`0` 问题（含 `14` 中 / `14` 英同步更新） |
| `verify_project.py`（源码 + `intentgraph.json` + PCK） | **PASS** | 同步 `ThingsQuirkyHopper` 4 项合同后独立与双版构建全过 |
| `v111.1` 完整 `build.ps1`（含新 PCK 导出） | **PASS** | `0` 警告 `0` 错误；PCK 资产合同 / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（48 类）/ `Harmony`（`2.0.13.0`）全绿 |
| `v114.0` 完整 `build.ps1`（`-ReusePck` 复用新 PCK） | **PASS** | `0` 警告 `0` 错误；FMOD 审计 / `BaseLibBridge` / `Merchant bargain` / `SavedProperty`（48 类）/ `Harmony`（`2.0.13.0`）全绿 |

### 3.2 双版本全量原生探针验收表（25 组 × 2 版本 = 50 次运行）

> 通过汇总：**`46 / 50` 次全绿 `0 stderr`**；其中明确输出断言计数的套件合计 **`11,628`（`v114.0`）+ `11,249`（`v111.1`）= `22,877` 项断言 `PASS`**，另加 `10` 次以 `PASS` 横幅结项的完整回归。

| # | 探针套件 | 分组 | `v114.0` 结果 | `v111.1` 结果 | 断言数 / 关键覆盖 |
| :-: | --- | --- | --- | --- | --- |
| 1 | `LanternFish` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **78** / **78** (`38–42/42–46`, `16/18`, `7×2/6×3`, `8/10`) |
| 2 | `SanguineLeech` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **279** / **279** (`35–39/39–43`, `11/13`, `6/8`, 个人血蚀) |
| 3 | `LeechMother` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **121** / **121** (`70/78`, `13/16`, `18/21`, 联机镀层校准) |
| 4 | `WaterSponge` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **278** / **278** (`44–48/48–52`, `15/17`, `21/25`, `7/9`) |
| 5 | `SilkMoth` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **236** / **236** (`38–42/42–46`, 大蛾 `52–58/58–64`, `14/16`, `5×2/6×2`) |
| 6 | `MycorrhizalTwins` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **107** / **107** (双生新伤与 4P `9/14` 镀层) |
| 7 | `ScalePeeler` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **54** / **54** (`66–70/72–76`, `7/9`, `10/11`, 4P A20 猛砸 `29`) |
| 8 | `ChromaticSlime` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | **196** / **196** (`1/3` 分裂链 + A0 猛砸 `26+2=28`) |
| 9 | `QuirkyHopper` | 独立 | **PASS** (`err=0`) | **PASS** (`err=0`) | `PASS` (`76/82`, `17/19`, `21/23`, `15/17`, `Flutter(3)`) |
| 10 | `DepthsBalance` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **8,302** / **8,302** (8 回合轨迹 + `BowlbugProgenitor` + 蝾螈/水母/洞胃) |
| 11 | `DepthsAbyssalInkmaw` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **415** / **415** (`306/336` HP + 5 触手 + 25% DR + 20 反噬) |
| 12 | `DepthsModes` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **388** / **9** (`v114.0` 含全部 Dread 权域与血量恢复) |
| 13 | `DepthsHumanFaceTower` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **267** / **267** (保留项零回归) |
| 14 | `DepthsColumnRules` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **191** / **191** (`30–36/35–41`, `15/17`, `12/14`, 8T 预算 `45/51`) |
| 15 | `DepthsFleetingEcho` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **117** / **117** (保留项零回归) |
| 16 | `DepthsCaveGodDoom` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **67** / **67** (双臂末日回归) |
| 17 | `DepthsRadioJellyfish` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **65** / **65** (`BasePlaybackDamage=8`, `10/12` 底伤, `1/N` 缩放) |
| 18 | `DepthsLeechSurrender` | `DepthsProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **64** / **64** (母蛭唤醒/投降/Z-index) |
| 19 | `CaveGodBehavior` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `PASS` (310/332 HP, 155/166 半血, 全 P1/P2 意图新伤, `×1.2` 臂再生) |
| 20 | `CaveGodActions` | `CaveGodProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `PASS` (无头/离屏 Spine 动作回归) |
| 21 | `CaveGodRandomTarget` | `CaveGodTargetProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `PASS` (1/2/4P 随机目标与倒地保护) |
| 22 | `CaveGodRetaliation` | `CaveGodTargetProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | `PASS` (荆棘站立 100% vs 倒地 25%) |
| 23 | `ExtendedParty` | `ExtendedPartyProbe` | **PASS** (`err=0`) | **PASS** (`err=0`) | **403** / **403** (含新增二幕 4P `CaveMaw 38/48` & `LeechMother 38/57` 镀层校准) |
| 24 | `DepthsStrong`* | `DepthsProbe` | **既有失败*** | **既有失败*** | **全部 80 组常规 8T 战、蜗牛、洞胃、逆流蝾螈（含 4P `Reflux=1`）与水母数学均已通过**，停在 L872 图标尺寸检查 |
| 25 | `DepthsCaveGodShackles`* | `DepthsProbe` | **既有失败*** | **既有失败*** | 停在既有 L40 `DarkShacklesPower` 击杀清力量断言（本次未触碰相关代码） |

> **`*` 2 项既有无关失败说明（双版完全对称，与本次数值调整无关）**：
> 1. `DepthsStrong`（`DepthsStrongVariety.cs:872`）：在 `VerifyStrongEncounters()` 加载 `power_atlas` 后，末尾图标尺寸断言 `Power packed Icon for POWER.THINGS_RADIO_RECEPTION_POWER must decode to 64x64` 失败；其前置的所有游戏性断言（L120–161 全部 80 组常规战、L247 蜗牛、L301 洞胃 `74–80/82–88` & `14/17` 吞食、L395 逆流蝾螈 `162/178` & 4P `ThingsUpstreamRecall.Amount == 1`、L621–863 水母 `1/N` 数学与 4P 伤害）均已执行通过（且 `--radio-jellyfish-only` 单独运行 `65/65 PASS`）。
> 2. `DepthsCaveGodShackles`（`DepthsCaveGodShackles.cs:40`）：`Cleansing temporary loss preserves original positive strength` 在 `CreatureCmd.Kill(broken.Creature)` 携带 `DarkShacklesPower(9)` 时失败；本次未触碰 `DarkShacklesPower`、`StrengthPower` 或手臂死亡清状态逻辑。

### 3.3 诚实验证边界

- **已验证**：双版 Release 零警告编译、新 PCK 导出与资产合同、`verify_project.py`、FMOD、`sts2_localization_audit`、`SavedProperty`（48 类）、Harmony `2.0.13.0`、上述 50 次原生 Godot 探针及四联对照图目视检查。
- **未执行**：Steam 完整客户端手工实局试玩、真实网络多端联机、`--column-tracks-only`（`DepthsColumnTracks.cs` 已零警告编译）、各独立探针 `--visual` 渲染模式（其中 `MycorrhizalVisualProbe.cs:82` 存在既有 `102` HP 历史断言），以及 `Ig2LiveProbe` 实机 OpenGL 意图图重渲染。
- **未触碰**：既有无关问题（`DepthsProbeNode.cs:316`、`DepthsLocalizationSweep.cs:62`、`ThingsConfigProbe` 30→53 项、`CrossroadRegression.cs:169`）、Steam `mods/` 目录与版本号 `2.0.13`。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮交付为**纯数值、多人镀层校准、文案/合同同步与 3 处低成本逻辑缺陷修复**，未修改任何怪物立绘、Spine 骨骼、Shader、粒子 VFX 或动画时序，因此不另行录制新动效 GIF；视觉与动效基线继续沿用各怪物既有交付文档。
