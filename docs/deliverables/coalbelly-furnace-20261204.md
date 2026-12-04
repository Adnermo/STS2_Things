# 第三幕「征程」列车精英遭遇《燃煤胃炉》端到端交付（含 V2 · 56 骨工业蒸汽骨骼动画深度精修）

> 交付日期：2026-12-04  
> 适用范围：第三幕「征程（`ThingsJourney`）」列车专属精英池（`AllTrainEliteEncounters` 第 2 组，与 `司闸鬼` 并列；**首个启用并行森林铁路背景 `InitialTheme = 2` 的战斗遭遇**）

---

## 一、成品总览（Finished Artifacts · V2 精修版）

### 1.1 近景特写 20 FPS 实景演示 GIF（160 帧 / `8.00s`，`480×270`，`10.53 MB`）

直击 **V2 56 骨 / 52 槽 / 53 附件 · 20 吨重型铆接铸铁锅炉** 的深度动画重制（彻底告别 V1 果冻错切、同相待机与单张刚性贴片缩放）：
- **铸铁刚性物理（零果冻拉扯）**：将船体全局错切上限由 V1 的 `±6.2°` 严格压低至 **`max|shx| = 2.35°`**（`idle_loop` 仅 `0.58°`、`hull_crown ≤ 1.75°`），`44` 个底边顶点 `100%` 铆死于 `hull_base`（`0.0000px` 漂移），垂直黄铜拱筋与椭圆气压表在全部 21 条动画中严格保持一点透视笔直；改用 `18–25 Hz` 阻尼金属铆钉震颤与液压拱顶起伏传达重铁分量。
- **因果链双拍活体待机（`idle_loop`）**：不再是全员同相 `sin`！改为非对称强/弱双冲程因果链：**5 骨波浪风箱**（`bellows_0..4` 由右至左顺次压缩 **`-27.5%`**） → 炉膛炭火与 **3 股全双骨 S 卷火焰** + 内部上升菱形火星（`firebox_sparks_a/b`）+ **像素贴合铜管灼热线（`boiler_heat_seams`）** 点燃脉冲 → 拱顶液压微升、**门闩双响跳动（`+11.4°`）** 透出 **拱门缝熔金溢光（`door_seam_glow`）**、副表盘步进跳针 → 顶部黄铜哨盖 **被顶起悬颤后按 `t²` 重力坠落双弹（*clink-clink*）** 并喷出顺风弯折白汽，烟囱弹跳吐出 **3 枚错峰漂移水粉煤烟（`smoke_chimney_a/b/c`）**。
- **全真多层水粉特效（彻底替换 V1 单张刚性贴片）**：
  - `喷渣压盖` / `汽笛高压炮` / `超压爆门` **全部真 3D 透视掀开炉门**（`sx = 0.15` 棱边切换 `furnace_door_open_inner` + `sy/shy` 透视近大远小，绝不隔门穿火），前置真空回吸蓄力 + 顿帧冲击；
  - 3 层滚动喷焰（2 骨波浪 `maw_jet_core` + 错峰翻滚分离的尖塔水粉火焰 `maw_plume_a/b`）；
  - 4 段式蒸汽炮口（发炮前 `0.06s` 炮膛预热橙光 `nozzle_muzzle_glow` + 椭圆透视扩张 **炮口冲击环 `nozzle_ring`** + 错峰顺风蒸汽射流 `nozzle_jet_a/b`）；
  - **4 枚独立弹道火山炭渣（`slag_a..d`）** 沿真实重力抛物线飞射并在酒红地毯上**两次弹跳**；
  - 删除旧侧栅棉球贴片，改为 **顺列车风斜掠百叶蒸汽丝（`vent_steam_a/b`）** 与 **红微阀铜管弯头针状泄汽（`pipe_steam_leak`）**；
- **棘轮锁紧阀门 & 波登管 `Track 1` 气压表**：`_ratchet()` 分段棘轮卡位手轮取代倒放式回转；`gauge_0..5` 改用非对称波登管脉冲与红线 **`gauge_5` 限位销锯齿高频震颤**。
- **两段式断铰砸地 & 黑体退火冷却（`die`）**：`0.24..0.38s` **先断上铰链**（下铰销 `(172, 514)` 误差 **`0.0000px`** 歪斜悬挂并崩出火星） → `0.38..0.58s` **下铰链剪断** 按 `u²` 重力砸平于地毯，激起 `36.4°` 透视中空 **灰尘冲击环（`die_dust_puff`）** 与双次重铁弹跳；炉火/灰屉/侧热栅按真实 **黑体冷却色阶（亮橙 → 深猩红 → 暗樱桃 → 冷黑炭，`alpha = 0.0000`）** 错峰熄灭。

![燃煤胃炉 V2 近景 20 FPS 演示 GIF](../previews/coalbelly-furnace-closeup.gif)

### 1.2 4 人联机全景 20 FPS 实景演示 GIF（160 帧 / `8.00s`，`640×360`，`15.49 MB`）

![燃煤胃炉 V2 全景 20 FPS 演示 GIF](../previews/coalbelly-furnace-showcase.gif)

### 1.3 V2 关键动作 32 帧高密度实机条带（回吸掀门 / 炮口冲击环 / 铜管灼热 / 两段式断铰与暗红退火）

| 待机风箱波 + `喷渣压盖` 弹跳炭渣 + `余烬连喷` 预热/冲击环（`F000–F070`） | `爆门` 针状泄汽 + `hurt_open` 铰链摆门 + `高压炮` + `die` 两段断铰暗红冷却（`F080–F158`） |
| :---: | :---: |
| ![V2 条带 1](../previews/coalbelly-furnace-v2-strip-1.jpg) | ![V2 条带 2](../previews/coalbelly-furnace-v2-strip-2.jpg) |

### 1.4 1080p 原生实机 2×2 关键帧总览与全套 5 帧定格

![1080p 2×2 实景总览](../previews/coalbelly-furnace-contact-sheet-2x2.png)

| 残破车厢 + 并行森林列车待机（`BP 1`） | 喷渣压盖（真掀门 + 铜管熔金 + `gauge_2`） | 汽笛高压炮红线（冲击环 + 三连齐发 + `gauge_5`） |
| :---: | :---: | :---: |
| ![待机](../previews/coalbelly-furnace-01-idle.png) | ![喷渣压盖](../previews/coalbelly-furnace-02-slag-belch.png) | ![汽笛高压炮](../previews/coalbelly-furnace-03-whistle-cannon.png) |

| 超压爆门掀开 + 顺风百叶蒸汽 + 机车超车 | 死亡脱铰砸地 + 全炉火熄灭 |
| :---: | :---: |
| ![超压爆门](../previews/coalbelly-furnace-04-blowout.png) | ![死亡熄火](../previews/coalbelly-furnace-05-die.png) |

---

## 二、机制设计与第三幕数值规格（Design & Specs）

### 2.1 遭遇定位与舞台联动

- **遭遇类**：[`ThingsCoalbellyFurnaceEncounter`](../../STS2_Things/Encounters/ThingsCoalbellyFurnaceEncounter.cs)（`RoomType.Elite`，`Slots => ["furnace"]`，槽位 `Vector2(1624, 864)`）。
- **池与配置接入**：注册于 [`ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs) 的 `AllTrainEliteEncounters`（与 `ThingsBrakeFiendEncounter` 共 2 组），同步接入 [`STS2_ThingsInit.cs`](../../STS2_Things/STS2_ThingsInit.cs)、[`ThingsModConfig.cs`](../../STS2_Things/Config/ThingsModConfig.cs)、[`ThingsSettingsCatalog.cs`](../../STS2_Things/Config/ThingsSettingsCatalog.cs)、[`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)（默认 `Enabled=true` / `WeightPercent=100` / `StatPercent=100`）及 [`ThingsJourneyPropRegistry.cs`](../../STS2_Things/Visuals/ThingsJourneyPropRegistry.cs)。
- **舞台背景**：[`things_coalbelly_furnace_encounter_background.tscn`](../../scenes/backgrounds/things_coalbelly_furnace_encounter/things_coalbelly_furnace_encounter_background.tscn) 挂载 `NJourneyTrainBackground`（`InitialPreset = 1` `Ruined` 残破车厢 + `InitialTheme = 2` `ParallelForestTrain` 并行森林列车 + `ParallelAutoChoreography = false`），由 `SyncEnvironmentVisuals` 随气压实时驱动车速档位（`0..4`）、红线警报、紧急制动与并行列车竞速目标（低/爆门 `Locomotive` 超车 → `1` 档 `GrandPassenger` → 中压 `DiningSalon` → 红线 `ObservationCaboose`）。

### 2.2 数值与循环（零 `#if` 双版本实现）

- **生命值**：单人 `295–310`（A7+：`318–334`），随联机人数走原版精英缩放。
- **专属能力 [`ThingsBoilerPressurePower`](../../STS2_Things/Powers/ThingsBoilerPressurePower.cs)（锅炉气压）**：初始 `1` 点，上限 `3 + max(1, playerCount)`（`1P=4 / 2P=5 / 3P=6 / 4P=7`）；内部 `Amount >= 1` 永不自删；高压红线（`Max - 1`）将 `余烬连喷` 实时翻为 `3` 段且自身加压封顶于 `Max - 1`；玩家投煤触顶立即爆门（清盾 + `2` 层原生 `VulnerablePower` + `StunIntent` `炉门泄压`，保留被中断循环游标 `_resumeAfterVentMoveId`）。
- **专属衍生状态牌 [`ThingsSlagCoal`](../../STS2_Things/Cards/ThingsSlagCoal.cs)（炉渣炭块，`TokenCardPool`）**：`1` 费 / 状态 / 消耗 / 不可升级；打出抽 `1` 并使所有存活 `燃煤胃炉` 气压 `+1`；回合末滞留手牌造成 `3` 点无源闷烧伤害（不消耗）。
- **3 回合确定性循环**：

| 回合 | 招式 ID | 显示名（中 / 英） | 效果（A0 / A7+–A9+） | 对应 Spine 片段与命中点 |
| :---: | :--- | :--- | :--- | :--- |
| T1 | `STOKER_SHOVEL` | **喷渣压盖** / `Slag Belch` | `14`（`16`）伤害 + `18`（`22`）格挡 + 洗入 `2` 张 `炉渣炭块` 至各存活玩家抽牌堆 | `attack`（`1.12s`，`hit @ 0.48s`） |
| T2 | `CINDER_RAKE` | **余烬连喷** / `Cinder Volley` | `8`（`9`）× `2` 段（红线 `3` 段）伤害 + 自身气压 `+1`（封顶 `Max - 1`） | `rake_double`（`1.32s`，`0.40s/0.78s`） / `rake_triple`（`1.56s`，`0.36s/0.68s/1.00s`） |
| T3 | `WHISTLE_CANNON` | **汽笛高压炮** / `Whistle Cannon` | `24`（`28`）伤害 + `2` 力量 + 洗入 `2` 张 `炉渣炭块` 至各存活玩家抽牌堆 | `whistle_cannon`（`1.36s`，`hit @ 0.62s`） |
| 中断 | `PRESSURE_VENT` | **炉门泄压** / `Pressure Vent` | `StunIntent` 眩晕空过 → 合门 `reclose → idle_loop`，气压归 `0` 续接原招式 | `reclose`（`0.80s`，`reclose_snap @ 0.42s`） |

---

## 三、V1 → V2 骨骼动画精修对照与量化审计

| 维度 | V1 初版 | **V2 精修版** |
| :--- | :--- | :--- |
| 骨架 / 槽位 / 附件 | `38` 骨 / `35` 槽 / `36` 附件 | **`56` 骨 / `52` 槽 / `53` 附件**（仍紧凑装入 **`2048×2048`** 图集） |
| 网格顶点 / 三角 | `1,412` / `2,062` | **`1,828` / `2,574`** |
| 船体最大错切 `max\|shx\|` | `±6.2°`（略显果冻拉扯） | **`2.35°`**（`idle_loop 0.58°` / `hull_crown 1.75°`，纯铸铁刚性） |
| 待机风箱波形 | 3 骨同步缩放，幅小难辨 | **5 骨右→左行进压缩波**（待机 **`-27.5%`** / 峰值 **`-31.1%`**，`x=793.2 < 796`） |
| 炉内火焰 & 铜管热脉 | 仅中焰 2 骨；无热脉 | **全 3 股 2 骨 S 卷焰 + 上升火星 + 像素贴合 `boiler_heat_seams` / `door_seam_glow`** |
| `attack`/`whistle_cannon` 炉门 | 压扁闭门 `sx=0.30` 穿火 | **全真 3D 透视铰链掀开切换内侧面**（`sy/shy` 透视缩放 + 回吸顿帧） |
| 喷焰 / 炮口 / 炭渣 / 侧汽 | 4 张单帧刚性贴片缩放淡出 | **3 层滚动水粉焰 + 预热光/椭圆冲击环/双射流 + 4 枚独立弹跳炭渣 + 斜掠百叶丝/针状泄汽** |
| 死亡 `die` 物理 | 双铰同断平落 + 纯透明淡出 | **两段式断铰（下销误差 `0.0000px`）+ `36.4°` 灰尘环双弹 + 黑体暗红退火冷却** |
| `Track 1` 气压表 | 平滑正弦摆动 | **波登管非对称脉冲 + `gauge_5` 限位销锯齿高频震颤**（`max_dn = 0.785`） |
| 60 Hz 核心硬指标 | `MAE=0.175`, `0` 负缩放/翻转 | **`12/12` 全绿**：`MAE=0.175`（op `0.283` / 含焰 `0.695`）、`neg_scales=0`、`inversions=0`、循环/姿态/底边漂移 **`0.0000px`**、`die_max_glow_a=0.0000`、`min_right_edge_x=2190.0px` |

### 3.1 配套图标、卡面与真·一点透视证明

| 能力图标（`256×256`）与《炉渣炭块》卡面（`1000×760`） | V6 一点透视四宫格对照 |
| :---: | :---: |
| ![图标与卡面](../previews/coalbelly-furnace-icon-card-audit.png) | ![透视对照](../previews/coalbelly-furnace-v6-perspective-compare.jpg) |

### 3.2 V2 53 附件拆件表、20 姿态 + 波登管指针条、运动轨迹与波形图

| 53 附件拆件表 | 20 姿态 + `gauge_0..5` 放大条 | 轨迹 + 风箱波/因果链/波登管曲线 + `32:15` 贴边 |
| :---: | :---: | :---: |
| ![拆件表](../previews/coalbelly-furnace-parts-sheet.png) | ![姿态审计](../previews/coalbelly-furnace-pose-audit.jpg) | ![轨迹与曲线](../previews/coalbelly-furnace-motion-arcs-audit.jpg) |

### 3.3 GIF 8 帧解码回读校验拼图

| 全景 `640×360` 解码拼图（`15.49 MB`） | 特写 `480×270` 解码拼图（`10.53 MB`） |
| :---: | :---: |
| ![全景解码](../previews/coalbelly-furnace-gif-decode-check.png) | ![特写解码](../previews/coalbelly-furnace-closeup-decode-check.png) |

---

## 四、双版本构建产物与校验记录（Verification）

### 4.1 最终构建产物 SHA256（均 `0` 警告 `0` 错误）

| 目标版本 | 文件 | 大小 (Bytes) | SHA256 |
| :---: | :--- | ---: | :--- |
| **`v114.0`** | `build/v114.0/STS2_Things.dll` | `6,088,192` | `61B04429A14F0BC49375306292C0A92205D6F58B6E6ED948454784B4C7D656AE` |
| **`v114.0`** | `build/v114.0/STS2_Things.pck` | `795,879,984` | `A380476674E638B9DF3D9D8CFDCE3852D25D0A1F448155E9C1E20ED909D4F46D` |
| **`v114.0`** | `build/v114.0/STS2_Things.json` | `298` | `3CC39D1DC189EA53E4B3188439D1F0C930924ABF506FF13377D11E27D382B52C` |
| **`v111.1`** | `build/v111.1/STS2_Things.dll` | `6,041,600` | `F55A5B1A354C4F1C05379251A144D153E8A2CBDF97CBD416D83D1AA27D6FD0DD` |
| **`v111.1`** | `build/v111.1/STS2_Things.pck` | `795,879,984` | `A380476674E638B9DF3D9D8CFDCE3852D25D0A1F448155E9C1E20ED909D4F46D` |
| **`v111.1`** | `build/v111.1/STS2_Things.json` | `298` | `8F8F9A1604A262C504979D281C3FA3E9472808EAF1F82CEDE187661C5C733854` |

### 4.2 自动化校验汇总

- `tools/CoalbellyFurnaceRig/build_rig.py`（V2 `extract_parts → rigkit → package → validate_motion`）：**PASS（`12/12` 项 60 Hz 指标全绿）**
- `build.ps1 -TargetVersion v114.0`（全量含 PCK + BaseLibBridge）：**PASS**（`0` 警告 `0` 错误，source / FMOD / PCK runtime contract / `SavedProperty` 47 types / Harmony `2.0.13.0` 全绿）
- `build.ps1 -TargetVersion v111.1 -SkipPck`（+ 同步 PCK）：**PASS**（`0` 警告 `0` 错误）
- `test-coalbelly-furnace.ps1 -TargetVersion v114.0`（Suites 0–3）：**PASS（`351/351` 断言全绿）**
- `test-coalbelly-furnace.ps1 -TargetVersion v114.0 -RenderPreview`：**PASS**（5 张 `1920×1080` + `contact_sheet_2x2.png`，`stderr` 为空）
- `test-coalbelly-furnace.ps1 -TargetVersion v114.0 -RenderGif`：**PASS**（160 帧 @ `20 FPS` 全景 `15.49 MB` + 特写 `10.53 MB` 解码校验全绿，`stderr` 为空）

### 4.3 已知验证边界（诚实声明）

- 未运行 `v111.1` `CaveGodProbe`（受无关预存 `TeapotSeagullActionRegression.cs` `CS1061` 阻塞，主模组 `v111.1` DLL 与 `BaseLibBridge` 已 0w/0e 通过且 PCK 字节一致）。
- 未启动 Steam 实机客户端，未修改模组版本号、未覆盖 Steam `mods/` 目录，未推送/发布。
- 本轮 V2 重制仅改动 `tools/CoalbellyFurnaceRig/{extract_parts,rigdef,anims,validate_motion}.py` 及导出的 `STS2_Things/animations/monsters/coalbelly_furnace/*`，零 C#/`.tscn`/本地化侵入。
