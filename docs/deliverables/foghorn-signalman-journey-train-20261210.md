# 第三幕「征程」列车常规独行遭遇《雾笛信号灯守》交付

> 日期：2026-12-11 · 适用版本：`STS2_Things` 当前开发版（未变更版本号、未覆盖 Steam `mods/`、未重打包 `dist/`）

---

## 1. 成品（Finished Artifacts）

### 1.1 并行列车 OpenDeck 2.5D 多节编组实景构图（`1920×1080` 2 号衔接车厢位 + 露出式铁轨 + HUD 安全区）

![并行列车 OpenDeck 2.5D 实景构图](../previews/foghorn-signalman-20261210/foghorn_signalman_opendeck_preview.png)

### 1.2 核心新增与改动产物清单

| 模块 | 文件路径 | 说明 |
| --- | --- | --- |
| 怪物与状态机 | [`STS2_Things/Monsters/ThingsFoghornSignalman.cs`](../../STS2_Things/Monsters/ThingsFoghornSignalman.cs) | 独行怪物本体（`212–222 / A8 230–240 HP`）、绿灯↔红灯确定性交替循环、动态意图 `() => CurrentRedHornDamage` 与全 Spine 4.2 动画编排（零 `#if`） |
| 3 项核心能力 | [`ThingsGreenSignalPower.cs`](../../STS2_Things/Powers/ThingsGreenSignalPower.cs) / [`ThingsRedSignalPower.cs`](../../STS2_Things/Powers/ThingsRedSignalPower.cs) / [`ThingsSignalViolationPower.cs`](../../STS2_Things/Powers/ThingsSignalViolationPower.cs) | **绿灯行**（含格挡伤害的全源竞速降级）、**红灯停**（技能/能力/充能球安全，攻击牌多人缩放叠层）、**闯红灯**（实时 `+4/A9 +5` 伤害，上限 4 层） |
| 遭遇与列车池 | [`ThingsFoghornSignalmanEncounter.cs`](../../STS2_Things/Encounters/ThingsFoghornSignalmanEncounter.cs) / [`ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs) | 接入 `ThingsJourney.AllTrainRegularEncounters`（列车常规池 `3 → 4`，严格不泄漏至长廊 `RoomSet` 或原版 `Glory`） |
| 并行列车编组扩展与防炮台守卫 | [`NJourneyTrainBackground.cs`](../../STS2_Things/Visuals/NJourneyTrainBackground.cs)、[`NJourneyTrainBackground.ArmedTrain.cs`](../../STS2_Things/Visuals/NJourneyTrainBackground.ArmedTrain.cs)、[`ThingsJourneyPropRegistry.cs`](../../STS2_Things/Features/JourneyProps/ThingsJourneyPropRegistry.cs) | 新增默认关闭的 `SuppressArmedParallelTurrets`、`ParallelEmptyCarSlotIndex`、`ParallelEmptySlotShrinkPx`、`ParallelLockedCarPos`、`ParallelRailUvYOverride`，保留完整多节并行列车（`Caboose` + `GrandPassenger` ↔ `[2 号信号车厢位]` ↔ `DiningSalon`）并严格屏蔽多余炮台敌方道具 |
| 2.5D 护栏纵深控制器 | [`NFoghornSignalmanRunnerController.cs`](../../STS2_Things/Visuals/NFoghornSignalmanRunnerController.cs) | 复用 `SetCorsairWindowDepthActive(true)` 负 Z 夹层（背景与并行列车 `-18` → 顶置红绿灯信号车厢 `-17` → OpenDeck 透空铁栏杆遮挡 `-16` → 实时贴轨阴影、向左轮轨火花与红绿灯雾锥 `-15` → 玩家与抬升血条/意图 `-10`） |
| Spine 4.2 与工具链（V3 去廉价感精修） | [`tools/FoghornSignalmanRig/`](../../tools/FoghornSignalmanRig/) → [`STS2_Things/animations/monsters/foghorn_signalman/`](../../STS2_Things/animations/monsters/foghorn_signalman/) | **`20` 骨、`33` 槽位**、`2048×1024` 图集、`18/18` 剪辑全 `[OK]`（`flips=0`，刚性金属骨 `min_sy=1.00` 零橡皮拉伸）：彻底消除整车翘头摇晃（巡航俯仰 `≤ 0.8°`、受击/攻击 `≤ 2.4°`、死亡 `≤ 3.2°`）；拆出 **6 组独立机械联动部件**——前轴/后轴错拍钢轨接缝双撞避震、独立活体气压表指针（绿灯左侧 `+32°` ↔ 红灯深压红区 `-68°` 抖动 ↔ 雾笛泄压 ↔ 死亡归零 `+96°`）、240Hz 重力钟摆无矩形切边铁丝提灯（干净回填铁柜底板）、铁质耳轴支架与独立可俯仰/双段气压后坐的黄铜雾笛管、伸缩液压卡榫红绿灯立柱、双错峰手绘水粉声波环 + 喷雾锥 + 横向菲涅尔光学镜耀 + 双态纤细电弧 + 针状高速火花与电烧黑烟 |
| 场景与并行列车舞台 | [`foghorn_signalman.tscn`](../../scenes/creature_visuals/foghorn_signalman.tscn)（`scale=0.42`）、[`things_foghorn_signalman_encounter.tscn`](../../scenes/encounters/things_foghorn_signalman_encounter.tscn)（`signalman=(1389, 549)`）、[`scenes/backgrounds/things_foghorn_signalman_encounter/`](../../scenes/backgrounds/things_foghorn_signalman_encounter/) | `InitialPreset = OpenDeck (3)`、`InitialTheme = ParallelForestTrain (2)`、`MotionDirection = 1.0`、`ScrollSpeed = 1.25`、`ParallelEmptyCarSlotIndex = 2`、`ParallelEmptySlotShrinkPx = 302.0`、`ParallelLockedCarPos = 1.50`、`ParallelRailUvYOverride = 0.508`；双轮严丝合缝压在露出式日光钢轨上，左右缓冲器与 1/3 号并行列车车厢车钩平齐衔接 |
| 能力图标 | `images/powers/things_{green_signal,red_signal,signal_violation}_power{,_packed}.png` + `images/atlases/power_atlas.sprites/things_*_power.tres` | 3 枚 `#505050` 统一贴纸外描边 `256×256` / `64×64` 原版风格图标 |
| 配置 / 双语 / 意图图 | [`ThingsModConfig.cs`](../../STS2_Things/Config/ThingsModConfig.cs)、[`ThingsSettingsCatalog.cs`](../../STS2_Things/Config/ThingsSettingsCatalog.cs)、[`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)、`localization/{zhs,eng}/{monsters,encounters,powers,intentgraph,settings_ui}.json`、[`intentgraph.json`](../../STS2_Things/intentgraph.json) | 全量开关/权重/整体数值倍率（同步更新总缩放文案 `44 → 45` 组遭遇）、双语 `5/5` 本地化审计 `0` 问题 |
| 原生回归探针 | [`FoghornSignalmanActionRegression.cs`](../../tools/CaveGodProbe/FoghornSignalmanActionRegression.cs) + [`scripts/test-foghorn-signalman.ps1`](../../scripts/test-foghorn-signalman.ps1) | 7 大套件 **`106`** 项原生断言（含多节并行列车编组契约、活体 Spine 4.2 全 12 剪辑与 `lantern_lens` / `horn_muzzle` 追踪骨验证） |

---

## 2. 设计（Design & Specs）

### 2.1 创作动机与第三幕「征程」定位
- 填补第三幕 **征程（`ThingsJourney`）** 铁道线常规池的两处结构空缺：此前 `AllTrainRegularEncounters` 仅 3 组（低于铁道线 4–8 场常规战的抽样跨度），且 **全部为双怪/三怪编组、0 组纯独行常规怪**。
- 采用第三幕最具标志性的 **并行列车古树森林高架桥（`ParallelForestTrain` + `OpenDeck`）** 场景：保留多节并行列车编组（`ObservationCaboose` + `GrandPassenger` + `DiningSalon`）行驶在相邻铁轨上，并将 2 号车厢槽位严丝合缝替换为 **《雾笛信号灯守》非火车头式红绿灯信号车厢**，双轮直接压在露出式日光钢轨上、左右缓冲器与相邻车厢车钩平齐咬合，零违和融入整个列车世界观。

### 2.2 数值与红绿灯双态博弈口径（零废牌、全五职业公平）
- **生命值**：`212–222`（A0）/ `230–240`（A8 `ToughEnemies`），精准对齐 `2026-12-10` 征程列车常规均值（`209 / 229 HP`）。
- **确定性 2 回合交替状态机**（T1 🟢 绿灯 → T2 🔴 红灯 → T3 🟢 绿灯 → T4 🔴 红灯，绝不连续重复同色）：
  - **🟢 绿灯行（`ThingsGreenSignalPower`）**：基础意图 **`抢道撞笛 / STALL_RAM_MOVE`**（`26 / A9 31` 伤 + `1` 虚弱）。本回合对灯守造成累计 `≥ 24 (A9: 28)` 点**总伤害**（**计入被格挡伤害**，充能球、毒、奥斯提与铸剑均可公平计入；多人联机走引擎原生 `ShouldScaleInMultiplayer` 缩放）时，意图**实时降级**为 **`放行长笛 / CLEAR_WHISTLE_MOVE`**（`14 / A9 17` 伤，无虚弱），行动后切入红灯。
  - **🔴 红灯停（`ThingsRedSignalPower`）**：基础意图 **`红灯警鸣 / RED_HORN_MOVE`**（`14 / A9 17` 伤 + `12 / A8 15` 格挡 + `+1` 永久力量）。**技能牌、能力牌与充能球完全安全**；每打出攻击牌（多人阈值缩放：`1P:1 / 2P:2 / 3P:2 / 4P:3` 张攻击叠加 1 层）实时叠 1 层 **`闯红灯 / ThingsSignalViolationPower`**（上限 4 层，每层使本回合伤害 `+4 / A9 +5`，最高 `30 / A9 37`）并伴随红灯爆闪、双瓷瓶电弧与短促雾笛警告音；行动后清空闯红灯并切回绿灯。

### 2.3 非火车头信号车厢美术与机械动效编排
- **画风 DNA**：完全去除蒸汽火车头元素（零锅炉、零排障器、零烟囱、零驾驶室），100% 沿用 `journey_train_parallel_car_flatbed`/`caboose`/`passenger` 的简洁 2–3 阶哑光干水粉工艺——纯水平铆接炭黑铁底梁与对称双缓冲器、深红木板敞口围栏与黄铜包角、右舱气压表 + 暖光铁丝提灯 + 双瓷瓶继电器箱、左缘朝左古黄铜大雾笛、车中立柱顶置**上红下绿双灯铁路红绿灯**。
- **V3 去廉价感重工业机械骨骼与手绘特效**：
  - **真重铁底盘 + 前后轮错拍接缝双撞**：彻底删除整车翘头摇摆与一切金属缩放拉伸（所有钢铁刚体 `min_sy = 1.00`，巡航俯仰严格锁定 `≤ 0.8°`）；四只无痕补全的真圆 8 辐铁轮以 `0.60s/周` 顺时针 `-360°` 疾转，右轮先压轨缝（`u=0.06`）、左轮随后跟进（`u=0.22`）触发紧实沉重的钢板弹簧短行程双震，针状拖尾轮轨火花顺着铁轨向左高速飞溅。
  - **6 组独立甲板机械细节**：① **活体气压表指针**（擦净原图静态指针，绿灯稳停左侧 `+32°`，切红灯横扫至红区 `-68°` 颤动，雾笛强吹逼近 `-92°`，死亡掉零 `+96°`）；② **240Hz 重力钟摆铁丝提灯**（沿提灯轮廓精准抠切零棕底框，并羽化回填铁柜背板，随冲撞/制动/受击自然惯性甩荡）；③ **耳轴分离式黄铜雾笛**（铆接铁质 A 形耳轴座 `horn_mount` 固定，黄铜笛管 `horn_barrel` 独立抬角蓄压与双段气压后坐）；④ **伸缩液压卡榫信号柱**（切灯先下压蓄力 `-8.5 px` 再清脆顶起锁止 `+5.5 → 0`，配横向光学菲涅尔镜耀与 `lantern_lens` 实时追灯）；⑤ **招式轮廓鲜明区分**——`attack_ram` 为在轨后拉蓄力 `+20 px` → 水平急冲 `-46 px` 撞击单响短鸣，`attack_horn` 为锁刹下沉 + 笛管仰角蓄压 + 发射 **2 道错峰独立行进的手绘水粉气压波环 + 雾锥**；⑥ **四拍重力机械损毁 `die`（`1.40s`）**——双瓷瓶纤细电弧短接爆闪 → 信号立柱重力加速（`ease_in`）砸落并产生两次真实铸铁回弹（`-35° → -29.5° → -35.5°`）→ 钢板弹簧塌陷、黄铜雾笛耳轴脱扣垂头 `+44°` 回弹、机柜升起炭黑余烬电烧烟雾，严丝合缝原地暗化淡出（绝不穿模相邻 1/3 号车厢）。

---

## 3. 衍生物（Derivatives & Intermediate Assets）

### 3.1 原画提取 6 面板画风与边缘自检（`extract_monster_rgba.py`）
![原画 6 面板提取自检](../previews/foghorn-signalman-20261210/foghorn_signalman_art_audit.jpg)

### 3.2 3 枚 `#505050` 贴纸风能力图标（`256 / 64 / 32 px` 透明与深底核验）
![能力图标自检板](../previews/foghorn-signalman-20261210/foghorn_signalman_power_icons_audit.png)

### 3.3 33 件 V3 精细拆骨分件（独立指针/轮廓提灯/分离耳轴雾笛/全手绘水粉特效）总览
![33 件 Spine 机械分件与手绘 VFX 贴图](../previews/foghorn-signalman-20261210/foghorn_signalman_spine_parts.png)

### 3.4 6 组核心剪辑逐帧接触表（全 18 剪辑 `[OK]` / `flips=0`）
![核心动画接触表](../previews/foghorn-signalman-20261210/foghorn_signalman_contact_sheet.png)

---

## 4. 动画渲染 GIF 与实解码复核

### 4.1 多剪辑串联展示循环动图（`172` 渲染帧 / `144` 去重帧 @ `18 FPS`，`420×360`）
![雾笛信号灯守 Spine 4.2 动画展示](../previews/foghorn-signalman-20261210/foghorn_signalman_showcase.gif)

### 4.2 GIF 解码抽帧清晰度复核（10 帧均匀抽样）
![GIF 解码抽帧复核](../previews/foghorn-signalman-20261210/foghorn_signalman_gif_decoded_audit.png)

---

## 5. 双版本构建与原生验证记录

| 检查项 | 结果 | 关键指标 |
| --- | --- | --- |
| `sts2_localization_audit`（5 张表） | **PASS** | `monsters` (`558`)、`encounters` (`116`)、`powers` (`464`)、`intentgraph` (`406`)、`settings_ui` (`341`) 均 `issue_count = 0` |
| `spine42_tool.py validate` | **PASS** | **`18/18` 剪辑全部 `[OK]`**，闭合无跳变，`flips = 0`（刚性金属骨 `min_sy = 1.00`，VFX 骨 `min_sy = 0.76`，`20` 骨 / `33` 槽位） |
| `build.ps1 -TargetVersion v114.0` | **PASS** | 主 DLL（`SHA256 67A2DBBE...`）& BaseLibBridge **0w/0e**；共用 PCK（`690,004,736 B`，`SHA256 445303F7...`）`verify_pck.gd PASS`、`verify_project.py PASS`、`verify_fmod.py PASS`、SavedProperty (`48` 类)、Harmony (`3.1.1.0`) 全绿 |
| `build.ps1 -TargetVersion v111.1 -ReusePck` | **PASS** | 主 DLL（`SHA256 BE92F770...`）& BaseLibBridge **0w/0e**；复用同份 V3 PCK（`SHA256 445303F7...`），Harmony (`3.1.1.0`) & SavedProperty (`48` 类) 全绿 |
| `test-foghorn-signalman.ps1` (`v114.0` & `v111.1`) | **PASS** | 双版均 **`106/106` checks PASS**（`0` 运行时错误），覆盖池隔离、双语、多节并行列车 OpenDeck 2 号衔接槽位与防炮台守卫、V3 20 骨 Spine 4.2 全 12 剪辑实步与 `lantern_lens` / `horn_muzzle` 追踪骨、绿灯降级/含盾计伤、红灯技能安全/攻击叠层上限 4/实时意图、A8/A9 与 2P/4P 缩放 |
| `test-journey-train.ps1 -OnlyParallel` (`v114.0`) | **PASS** | **`50` assertions PASS**（`1920×1080 4P live 3.56 ms/frame`），确认既有并行列车遭遇零回归 |
| `test-things-config.ps1` (`v114.0`) | **PASS** | 新增配置键与共享码、联机配置、列车权重全绿（`BUGFIX_REGRESSIONS_PASS groups=13`） |
