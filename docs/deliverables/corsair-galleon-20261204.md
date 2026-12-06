# 第三幕「征程」列车精英《铁帆海盗船》端到端交付报告（V3 玩家等体型与去滑稽/去僵硬深度精修版）

- **日期**：2026-12-04（V2 玩家等体型重标定 & V3 全套去滑稽/沉重生物力学骨骼与滑索物理精修更新于 2026-12-05）
- **遭遇战**：`ThingsCorsairGalleonEncounter`（《铁帆海盗船 / Ironclad Corsair》）
- **定位**：第三幕「征程（`ThingsJourney`）」**列车专属精英第 3 组**（`AllTrainEliteEncounters`，与《急刹恶鬼》《燃煤胃炉》并列补齐 3 组列车精英池，与长廊线 3 精英对称）
- **专属背景**：**首次启用**破损老式海景列车组合 `Ruined (InitialPreset = 1)` + `SparklingBlueSea (InitialTheme = 0)`（列车向右疾驰，海盗船船首朝右与列车并航于窗外蔚蓝海面，动态窗台遮罩 `ThingsCorsairSillOccluder` 精准遮挡水线与下沉船体，5 种登船海盗机器人朝左与铁甲战士/静默猎手等高对峙）

---

## 1. 成品（Finished Artifacts）

### 1.1 实机 `1080p` 五态定格与四格总览（V3 终版）

![铁帆海盗船 2×2 实机核心阶段总览](../previews/corsair-galleon-contact-2x2.png)

| 阶段 | 实机 `1080p` 定格 | 画面要点 |
| --- | --- | --- |
| **开局满缆并航** | ![开局满缆](../previews/corsair-galleon-01-opening.png) | 破损海景车厢 + `442px` 海盗船浮浪于 `y=488` 后窗台之外 + 2 根哑光麻绳滑索由主/前桅滑轮骨骼直连两座 `166px` 锚座顶环 + `跳帮滑索 [2]` 能力图标，桅顶红旗完整低于顶栏安全线 |
| **双索火花滑降** | ![滑索滑降](../previews/corsair-galleon-02-zipline-slide.png) | 船体吹响碎弧黄铜汽笛波；弯刀机与火药桶机**紧收重心垂直悬吊**滑降（彻底告别侧飞超人板），按目标落点投影自然脱钩陡降；火铳机（`232px`）与铁盾机（`284px`）与铁甲战士（`260px`）/静默猎手（`264px`）平视对峙 |
| **全 5 变种协同** | ![全 5 变种](../previews/corsair-galleon-03-all-variants.png) | 8 机同场压力测试（5 前排 + 3 错位后排 `bot_6..8` 零重合遮挡）：号角水手长机（`286px`）稳重帽檐微振吹响声波环、铁盾修舱机举锤过顶双敲舷窗释放八角护舱脉冲 |
| **齐射断缆与殉爆** | ![齐射断缆殉爆](../previews/corsair-galleon-04-broadside-snap.png) | 左侧锚座非对称侧翻砸台、前爪铰接压折与 6 辐飞轮脱轴弹跳（零悬空分离三角爪）；弯刀机低收副手前冲挥砍；船体方向性炮口焰齐射；火药桶真空收缩后爆出无描边水粉火球与骷髅烟反伤（`1126 → 1066`） |
| **双缆全断失衡** | ![双缆全断失衡](../previews/corsair-galleon-05-severed-reeling.png) | 双滑索永久斩断（船桅仅余 2 截断绳残段晃动），海盗船进入 `idle_reeling` 帆面瘪垂失风、重度倾摆冒黑烟 + 原生眩晕星标 + `跳帮滑索 [0]` + 原生 `易伤 [2]` |

### 1.2 核心源码、场景与资产清单

- **C# 运行时（13 个新增文件，严格零 `#if`、零非确定性 RNG，双版本通用）**：
  - 遭遇战：`STS2_Things/Encounters/ThingsCorsairGalleonEncounter.cs`（玩家等体型宽间距错位槽位 `bot_1..bot_10` + 确定性三排溢出扇形）
  - 能力：`STS2_Things/Powers/ThingsCorsairLinesPower.cs`、`STS2_Things/Powers/ThingsVolatileKegPower.cs`
  - 怪物：`STS2_Things/Monsters/ThingsCorsairGalleon.cs`（新增 **分缆槽位亲和** `Lane0PreferredSlots` / `Lane1PreferredSlots`，左缆优先落左/中左、右缆优先落右/中右）、`ThingsCorsairZipline.cs`、`ThingsCorsairBotBase.cs`（接入 `ComputeNaturalReleaseT` 按落点水平投影在 `t=0.36..0.82` 自然脱钩 + 重力陡降抛物线 + `u>=0.62` 精准卡帧衔接 `zipline_land`，彻底消除滑过锚座后倒飞 450px 的瞬移感）、`ThingsCorsairCutlassBot.cs`、`ThingsCorsairGunnerBot.cs`、`ThingsCorsairPowderBot.cs`（同步 V3 `CastCue=0.34f / AttackContact=0.44f / AttackDuration=0.98f`）、`ThingsCorsairBulwarkBot.cs`、`ThingsCorsairBosunBot.cs`
  - 动态视觉与特效：`STS2_Things/Visuals/NCorsairZiplineCable.cs`（实时骨骼追踪、悬链受力与火花、脱钩横向阻尼弹颤 `TriggerLaneTwang`、自然脱钩投影 `ComputeNaturalReleaseT`、**沉没期动态延伸窗台遮罩** `SillCropMaxY=605 -> SillCropSinkingMaxY=920`，战斗期保留全部地毯阴影、沉没期严密遮蔽下沉船尾杜绝穿帮）、`STS2_Things/Visuals/NCorsairBattleVfx.cs`（7 模态纯 `_Draw()` 无描边哑光水粉特效）
  - 最小外科联动：`STS2_Things/Visuals/NJourneyTrainBackground.cs`
- **池注册、配置与本地化**：
  - `STS2_Things/Acts/ThingsJourney.cs`（`AllTrainEliteEncounters` #3）、`ThingsModConfig.cs`、`ThingsSettingsCatalog.cs`、`EncounterSelectionPolicy.cs`、`ThingsJourneyPropRegistry.cs`（`TrainRuined`）
  - `STS2_Things/localization/{zhs,eng}/{encounters,monsters,powers}.json`（各 +35 键，0 重复键）
- **Godot 场景与图标资源**：
  - `scenes/encounters/things_corsair_galleon_encounter.tscn`、`scenes/backgrounds/things_corsair_galleon_encounter/`
  - 7 个原生 Spine 生物场景：`scenes/creature_visuals/corsair_*.tscn`
  - 7 套 V3 Spine 4.2.43 导出包：`STS2_Things/animations/monsters/corsair_*/`（合计 **`281` 根骨骼 / `220` 槽 / `71` 套动作**）
  - 2 枚原版能力图标：`images/powers/things_{corsair_lines,volatile_keg}_power[_packed].png` + `power_atlas.sprites`
- **回归探针与验收脚本**：
  - `tools/CaveGodProbe/CorsairGalleonActionRegression.cs`（Suites 0–3 + 5×`1080p` 静帧 + 错峰可读的 170 帧 `20 FPS` 全景/特写双 GIF，特写 `Rect2I(704, 54, 1216, 855)`）
  - `scripts/test-corsair-galleon.ps1`

---

## 2. 设计与机制规格（Design & Specs）

### 2.1 原版无描边画风 & 玩家等体型校准

- **画风锁定**：全面锁定第三幕原版构装体（`living_shield` / `axebot` / `globe_head`）**零黑描边直折多边形套索哑光水粉** DNA。
- **玩家等体型对照**（对比 `1920×1080` 实机英雄高度：铁甲战士 `~260px`、静默猎手 `~264px`、故障机器人 `~277px`）：

| 单位 | V1 → 终版高度 | 增幅 | 定位与图集 |
| --- | ---: | ---: | --- |
| **铁帆海盗船** (`corsair_galleon`) | `366px → 442px` | `+21%` | 凌驾于登车机器人之上，红旗仍低于顶栏 HUD (`2048×2048` POT) |
| **滑索锚座** (`corsair_zipline`) | `135px → 166px` | `+23%` | 稳重抓牢后窗台 (`1024×512` POT) |
| **弯刀登船机** (`corsair_cutlass_bot`) | `198px → 266px` | `+34%` | 与铁甲/静默平视对刃 (`1024×1024` POT) |
| **铁盾修舱机** (`corsair_bulwark_bot`) | `212px → 284px` | `+34%` | 魁梧重盾哨卫 (`1024×1024` POT) |
| **号角水手长机** (`corsair_bosun_bot`) | `215px → 286px` | `+33%` | 颀长海军指挥官 (`1024×1024` POT) |
| **火铳炮手机** (`corsair_gunner_bot`) | `162px → 232px` | `+43%` | 矮胖重铁三脚迫击炮 (`1024×1024` POT) |
| **火药桶工兵机** (`corsair_powderkeg_bot`) | `154px → 220px` | `+43%` | 滚圆爆破橡木桶 (`1024×1024` POT) |

### 2.2 核心战斗数值与状态机

| 单位 | 定位 / 血量（A0 / A7+） | 行动循环与核心反制 |
| --- | --- | --- |
| **铁帆海盗船** (`ThingsCorsairGalleon`) | **非建筑正常生物血量** `248–264` / `268–286`；**击沉即立即胜利**（清杀全部随从并压制火药桶尾声反伤） | 自带 `跳帮滑索`（`2→1→0` 不自删）。**有缆阶段**：T1 `跳帮哨令`（每条存活滑索各滑下 1 只不重复机器人 + `8/10` 掩护炮）→ T2 `侧舷齐射`（`6×3 / 7×3`）→ T3 `绞盘急攻`（滑降 + `14/18` 格挡）→ T4 `侧舷齐射` 往复。<br>**双缆全断（永久不可重射）**：立即清除全部格挡 + 原生 `2` 易伤 + 打断切入 `断缆失衡 (StunIntent)`；恢复后**永久切入狂怒炮击循环**：`狂怒双齐射`（`5×4 / 6×4` + `+1` 力量）↔ `铁甲压阵`（`18/21` + `16/20` 格挡）。 |
| **滑索锚座 ×2** (`ThingsCorsairZipline`) | `58–64` / `64–72` HP，自带原生 `MinionPower`，`HiddenIntent` | 锚定于车厢后窗台左右两端；**击毁永久斩断该路滑索，不可重射**。 |
| **1. 弯刀登船机** (`Cutlass`) | `34–38` / `38–42` HP（`MinionPower`） | `双弧连斩`（`6×2 / 7×2`）↔ `突刺格架`（`11/13` + `6/8` 格挡） |
| **2. 火铳炮手机** (`Gunner`) | `30–34` / `34–38` HP（`MinionPower`） | `霰弹轰鸣`（`10/12` + `1` 虚弱）↔ `装药架炮`（`8/10` 格挡 + 自 `+1` 力量） |
| **3. 火药桶工兵机** (`Powderkeg`) | `26–30` / `30–34` HP（`MinionPower` + `火药殉爆`） | T1 `点燃引信`（`+6/8` 格挡，切入 `idle_lit`）→ T2 `桶爆冲锋`（`18/21` 并自毁，不反伤船）。<br>**提前击杀反制**：殉爆反伤海盗船 **`24 + 12×(人数-1)`**（1P–4P：`24/36/48/60`）+ 其余存活敌人 **`10`** 溅射（无死循环连环爆）。 |
| **4. 铁盾修舱机** (`Bulwark`) | `38–42` / `42–46` HP（`MinionPower`） | `铁盾修舱`（为海盗船 + 最低血友军或自身各加 `10/12` 格挡）↔ `舷窗盾击`（`8/10`） |
| **5. 号角水手长机** (`Bosun`) | `34–38` / `38–42` HP（`MinionPower`） | `雾号集结`（全员存活海盗机 `+1/+2` 力量，不加成船体/锚座）↔ `敲钟破阵`（`7/9` + `1` 易伤） |

---

## 3. V3 去滑稽/去僵硬根因修复与 7 套骨骼明细（281 骨 / 220 槽 / 71 动作）

针对 V2 逐帧复核暴露的“卡通滑稽感与僵硬感”，V3 彻底重构了全部 7 套 Spine 4.2.43 动作曲线与贴图特效，并同步升级 C# 滑索脱钩物理：

| 骨骼包 (`STS2_Things/animations/monsters/`) | 骨 / 槽 / 动作 | 60 Hz 质检指标 | V2 根除的滑稽/僵硬项 → V3 沉重生物力学表现 |
| --- | --- | --- | --- |
| `corsair_galleon` (`2048²`) | **`86 / 50 / 12`** | `MAE=0.423`, `neg=0`, `inv=0`, `loop=0.0000px`, `idle_sh=0.000°`, `max\|sh\|=2.30°` | **根除 3 块静止白色贝壳浪花贴纸、硬圆圈描边炮烟、闪烁船首水花与粉色受击浪花** → `90°` 错相椭圆涌浪 + `0.2s` 桅杆柔性滞后；炮膛伸出 `+5.4px` 蓄力/逐门猛缩 `-12.4px` 后坐 + 方向性炮口焰 + 无描边水粉漂散炮烟；**重做泰坦尼克式真实下沉 `die`**：双桅反向 V 断（`-36°/+30°`）+ 4 块飞溅船板 + 船体真实下沉 `-268..-288px` 入海（配合动态窗台遮罩严密裁切）+ 3 组异步短寿（`0.4s` 消散）水花柱与锅炉蒸气 |
| `corsair_cutlass_bot` (`1024²`) | **`39 / 34 / 10`** | `MAE=0.247`, `neg=0`, `inv=0`, `floor_sim=0.0000px`, `max\|sh\|=1.50°`, `arm_l<=-32.8°` | **根除举天欢呼副手、侧飞超人板滑降、交警挥刀待机、空中鱼雷翻滚与飞弹三角帽** → 副手铁钩全程低收腰后配重；滑索紧收重心垂直悬吊（`4.3–8.2°`）；蓄力下蹲 `-15.8px` → 前冲 `-26.5px` 髋胸肩肘腕鞭打连斩 + 2 帧顿帧 + 低胸十字格挡；单膝跪地前仆倒下，三角帽顺势盖住熄灭独眼 |
| `corsair_bulwark_bot` (`1024²`) | **`31 / 30 / 10`** | `neg=0`, `inv=0`, `sh=0.00°`, `boot=0.0000px`, `shield_xy=0.87px`, `zip_sh<=5.0°` | **新增独立 `pauldron_l` 肩甲骨（`0.15s` 滞后）；根除滑索青蛙劈叉、斜飞门板盾与冲锋 90° 飞机翼锤臂** → 滑索盾牌严格垂直（`≤5°`）双靴下收；待机重盾稳锁地面（`0.11px` Y 漂移）；盾击收锤贴肋肩顶前推 `-32.5px` + 2 帧顿帧；修舱先顿盾砸地再 2 关节过顶双锤重敲舷窗（`1.05px` 精度）；双膝跪地砸盾前仆握锤倒下 |
| `corsair_bosun_bot` (`1024²`) | **`33 / 32 / 10`** | `neg=0`, `inv=0`, **`sh=0.00°`**, `skid=0.0000px`, **`cap<=3.60px`**, `zip<=6.5°` | **根除 `+34.5px` 猫和老鼠飞帽、节拍器僵硬摇摆与 22° 倾斜路灯滑降** → 军帽稳扣号筒仅 `3.6px` 金属帽檐微振；待机底座稳锁（`stalk_rot=0.000°`）改由 3 骨风琴皮颈呼吸 + `0.25s` 滞后船钟摆动表达；吹号吸气举杖 → 猛然前倾喷发声波 + 平挥指挥杖；敲钟宽幅引臂重击引发 `40°` 船钟阻尼摆；死亡漏气俯冲砸地 |
| `corsair_gunner_bot` (`1024²`) | **`31 / 25 / 10`** | `MAE=0.157`, `neg=0`, `inv=0`, `dome_sq=0.0000`, `sh=0.89°`, **`atk_up=14.3°`** | **根除 `35°` 受惊青蛙后空翻、褐色星爆棍、四脚朝天死龟翻滚与卡通烟圈** → 炮击改为真实重铁水平后坐（`+18px` 后滑 + `+14.3°` 克制抬头 + `8.0px` 前足离地砸回 + 浓密水粉炮烟）；死亡两次哑火咳嗽后前足内折，重铁圆顶向前 **`+24°` 俯冲砸地熄灯** |
| `corsair_powderkeg_bot` (`1024²`) | **`38 / 29 / 11`** | `MAE=2.182`, `neg=0`, `inv=0`, `sh=0.00°`, `skid=0.0000px`, `slide<=6.6°` | **根除侧伸白兔耳蒸汽贴片、橡皮球压扁落地与剪贴画黄星闪光** → 保留 4 骨权重橡木条径向鼓胀网格；`idle_lit` 改为紧绷压颤 + 顶部桶盖缝上升半透明细汽；落地重铁滑撬顿挫（`≤3.5%` 吸收）；爆破前 **`0.18s` 真空内缩蓄力** → 多层无描边水粉火球 + 飞溅木条/弹跳铜齿 + 骷髅烟 |
| `corsair_zipline` (`1024×512`) | **`23 / 20 / 8`** | `MAE=1.790`, `neg=0`, `inv=0`, `sh=0.00°`, `claw=0.0000px` | **根除灯座闪烁剪贴画黄星与死亡悬空分离三角爪** → 待机/召唤展现缆绳真实拉扯绷紧（`3.3°/4.6°`）+ 6 辐 2.5D 黄铜飞轮棘进/高速切向细火星；死亡先崩断顶环再后爪脱栓，前爪铰接压折在侧翻砸台的铁座之下，飞轮脱轴地面二次弹跳 |

### 3.1 原版画风对照 & 2 枚原生能力图标

![V2 构装体与原版 STS2 同高同框 + V1→V2 船体进化](../previews/corsair-galleon-vanilla-parity.jpg)

![跳帮滑索与火药殉爆能力图标 256/64/32 三底色审计](../previews/corsair-galleon-power-icons-audit.png)

### 3.2 全部 8 张 V3 骨骼导出接触表（`docs/previews/corsair-galleon-rig-*.png`）

- ![海盗船待机与炮击接触表](../previews/corsair-galleon-rig-ship-combat.png)
- ![海盗船失衡与真实下沉接触表](../previews/corsair-galleon-rig-ship-die.png)
- ![滑索锚座接触表](../previews/corsair-galleon-rig-zipline.png)
- ![火药桶工兵机接触表](../previews/corsair-galleon-rig-powderkeg.png)
- ![弯刀登船机接触表](../previews/corsair-galleon-rig-cutlass.png)
- ![火铳炮手机接触表](../previews/corsair-galleon-rig-gunner.png)
- ![铁盾修舱机接触表](../previews/corsair-galleon-rig-bulwark.png)
- ![号角水手长机接触表](../previews/corsair-galleon-rig-bosun.png)

---

## 4. 动画渲染 GIF（V3 20 FPS 实机连续演出）

两段连续 `8.50s`（`170` 帧 @ `20 FPS`）真实 Godot 4.5.1 离屏渲染动图完整呈现 V3 错峰编排：**椭圆涌浪并航 → 分缆三波次自然脱钩垂直陡降与缆绳阻尼弹颤 → 号角稳帽指挥声波 & 火药桶顶缝细汽 → 铁盾过顶双锤重敲舷窗 → 弯刀低副手前冲连斩 & 火铳重铁后坐 & 船体三门炮膛后坐齐射 → 锚座 A 侧翻甩绳 + 火药桶真空内缩水粉爆破反伤 → 锚座 B 斩断失风失衡眩晕 → 海盗船双桅 V 断真实下沉入海（动态窗台遮罩零穿帮）与全员沉重倒地**。

![铁帆海盗船 20 FPS 实机全景动画](../previews/corsair-galleon-panoramic.gif)

![铁帆海盗船 20 FPS 实机特写动画](../previews/corsair-galleon-closeup.gif)

![全景 GIF 4×2 解码复核帧](../previews/corsair-galleon-gif-panoramic-decode.png)

![特写 GIF 4×2 解码复核帧](../previews/corsair-galleon-gif-closeup-decode.png)

---

## 5. 构建与验证结果及诚实边界

| 检查项 | 结果 | 产物 / 证据 |
| --- | --- | --- |
| `v114.0` Release 编译与 PCK | **0 警告 / 0 错误** | `build/v114.0/STS2_Things.dll` (`6,358,528 B`, SHA256 `C185A1E672EF92BB3291C0E45C1FC3DC4B084133543D2B18861F53F3D6FDDB9D`) + 共享 `STS2_Things.pck` (`813,880,428 B`, SHA256 `41A1E560B71503C075ABB8ACD6284106B4854FD90E73FD77607CCE89C89F1ADF`，`godot-export.log` 零报错零警告) |
| `v111.1` Release 编译与 PCK 同步 | **0 警告 / 0 错误** | `build/v111.1/STS2_Things.dll` (`6,312,960 B`, SHA256 `EA570D3BE1EDAC85EC839CEC2FCF1F1EE1477094A4EE110667617875485AE97B`) + 同步共享 `STS2_Things.pck` (`41A1E560...`) |
| `v114.0` 行为与视觉探针 | **`688 / 688` PASS** | `scripts/test-corsair-galleon.ps1 -TargetVersion v114.0`（Suites 0–3 全绿，`stderr` 为空） |
| `v114.0` `1080p` 静帧 & 双 GIF | **PASS（0 `stderr`）** | `-RenderPreview` 5×`1080p` + `contact_sheet_2x2.png`；`-RenderGif` 全景 `18.53 MB` (`960×540`) + 特写 `19.21 MB` (`768×540`)，已按 2 帧间隔连续条带逐帧目视复核并实证沉没船尾零穿帮 |

- **验证边界声明**：
  1. 未修改模组版本号、未覆盖 Steam 本地 `mods/` 目录，也未推送或发布至 Steam / GitHub / R2。
  2. 本轮运行 `scripts/build.ps1` 时，仓库内既有并行任务于 `01:02` 修改 `scripts/verify_project.py` 引入了 `verify_intentgraph_contract`（见 `docs/adr/0003-intent-graph-adaptation.md`）但尚未生成 `STS2_Things/intentgraph.json`，导致 `verify_project.py` 仅报该 1 条缺失项（本轮涉及的海盗船文件 0 报错）。遵循不碰无关并行 WIP 文件的边界，本轮直接执行标准 `dotnet build`（`v114.0` / `v111.1`）与 Godot 4.5.1 `--import` / `--export-pack 'STS2 PCK'` 完成产物打包与探针验收；待该并行任务补齐 `intentgraph.json` 后可一键重跑 `build.ps1` 全门禁。
  3. `v111.1` 目标下的 `CaveGodProbe` 编译仍受仓库既有无关文件 `TeapotSeagullActionRegression.cs`（`CS1061`）阻塞，未改动该文件也未在 `v111.1` 下单独运行探针。
  4. 本轮为无头/离屏 Godot 4.5.1 渲染与行为探针核验，未在交互式 Steam 客户端内启动实机对局。
