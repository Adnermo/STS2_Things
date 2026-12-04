# 第三幕「征程」常规双怪遭遇《越框肖像画与静物陪框》端到端交付（含 40 骨 / 30 骨 2.5D 骨骼动画深度精修）

> 交付日期：2026-12-04  
> 适用范围：第三幕「征程（`ThingsJourney`）」走廊常规敌池（`AllCorridorRegularEncounters` 第 7 组，复用暮色哥特拱廊 `NJourneyCorridorBackground`）

---

## 一、成品总览（Finished Artifacts）

### 1.1 双框近景特写 20 FPS 实景演示 GIF（157 帧 / `7.85s`，`480×270` 原生裁切，`4.17 MB`）

直击本次 **40 骨肖像画 + 30 骨静物陪框** 2.5D 动作深度重制：
- **异相活画待机**：肖像画左手解析 2 骨 IK 死抠右木框（误差 **`0.0000px`**）呼吸探身、阶跃微扫视目光、调色刀腕部反光微抖、4 股独立衣摆油彩波纹与底部 4 枚错峰重力油滴；静物陪框暗箱景深逆向视差、悬停铜壶、骷髅微颌呼吸与 3 骨气流烛火；
- **`鎏金罩染` + `调色刀横劈`**：铜壶真正**悬空抬起蓄力再越过骷髅倾倒 S 波纹蜂蜜金漆**（精准对接底部膨胀垂滴的 `paint_drip_gold`）；肖像画借左手抠框支点大幅横探挥砍 + 4 帧顿帧；
- **`遁入画境`（原生 `无实体 1`）**：衣摆 → 躯干 → 刀臂 → 头颅 → 琥珀眼神 → **左手最后松爪剥离木框**的顺序粘滞吸入，隐没于 `frame_rim_front` 后方的 7 圈手绘厚涂水粉漩涡；
- **无实体受击（`638 → 637`）+ `腐果泼彩`**：静默猎手攻击被压至 `1` 点伤害（`hurt_framed` 挂钉震颤 + 表面张力油波）；同时**静物骷髅张颌吸气后整颗冲出左下金框外喷射扇形颜料**、烛火被气流吹平、三枚果子顺次弹离框底；
- **`破框挥刀`（移除无实体 / 重置 `220`）**：画中双目骤亮、油面鼓胀 → **双爪率先破画而出、左手拍上右木框锁死 IK** → 整具上半身顺杠杆大幅跃出挥刀强袭；
- **受击器物颠簸 + 碎框倾倒坠地**：`hurt` 木框平行四边形 `shx` 错切引发全员错峰弹跳离地；`die` **烛火骤灭升起手绘水粉青烟**，空框双弹跳接地，**铜壶/骷髅/双石榴/梨顺重力翻滚堆叠至左下低角**，上半幅暗靛画布干净无抠洞。

![越框肖像画与静物陪框近景 20 FPS 演示 GIF](../previews/unframed-portrait-closeup.gif)

### 1.2 4 人对局全景 20 FPS 实景演示 GIF（157 帧 / `7.85s`，`640×360`，`4.67 MB`）

![越框肖像画与静物陪框全景 20 FPS 演示 GIF](../previews/unframed-portrait-showcase.gif)

### 1.3 1080p 原生实机 2×2 关键帧总览与全套 5 帧定格

![1080p 2×2 实景总览](../previews/unframed-portrait-contact-sheet-2x2.png)

| 暮色拱廊双怪待机 | 调色刀横劈（IK 撑框）+ 铜壶悬空倒漆 | 遁入画境（无实体 `1`）+ 骷髅越框喷彩 |
| :---: | :---: | :---: |
| ![待机](../previews/unframed-portrait-01-idle.png) | ![横劈与上光](../previews/unframed-portrait-02-cleave-glaze.png) | ![入画无实体与喷彩](../previews/unframed-portrait-03-framed-intangible.png) |

| 破框挥刀强袭（框内厚涂漩涡 + IK 杠杆横探） | 击毁静物陪框（青烟/全员倾倒 + 肖像摔出 `1` 易伤） |
| :---: | :---: |
| ![破框挥刀](../previews/unframed-portrait-04-breach.png) | ![碎框震出](../previews/unframed-portrait-05-shattered.png) |

---

## 二、机制设计与第三幕数值规格（Design & Specs）

### 2.1 遭遇定位与舞台

- **遭遇类**：[`ThingsUnframedPortraitEncounter`](../../STS2_Things/Encounters/ThingsUnframedPortraitEncounter.cs)（`Slots => ["still_life", "portrait"]`；槽位 `still_life (1185, 760)`、`portrait (1585, 745)`）。
- **章节与配置接入**：注册于 [`ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs) 的 `AllCorridorRegularEncounters` 第 7 项，同步接入 [`ThingsModConfig.cs`](../../STS2_Things/Config/ThingsModConfig.cs)、[`ThingsSettingsCatalog.cs`](../../STS2_Things/Config/ThingsSettingsCatalog.cs)、[`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)（`EncounterUnframedPortrait*` 独立开关/权重/属性倍率）与 [`ThingsJourneyPropRegistry.cs`](../../STS2_Things/Visuals/ThingsJourneyPropRegistry.cs)（`CorridorIntact` / `CorridorWorn`）。
- **场景与背景**：[`things_unframed_portrait_encounter.tscn`](../../scenes/encounters/things_unframed_portrait_encounter.tscn) 与 [`things_unframed_portrait_encounter_background.tscn`](../../scenes/backgrounds/things_unframed_portrait_encounter/things_unframed_portrait_encounter_background.tscn)（`NJourneyCorridorBackground`，复用 `journey_corridor_01`、`journey_corridor_02`、`journey_corridor_worn_01`）。

### 2.2 核心机制：「躲进画里获得无实体，直至出来」

全程复用**原版原生 `IntangiblePower`**（`v0.111.1` 与 `v0.114.0` 行为一致：同时通过 `ModifyHpLostAfterOsty` 与 `ModifyDamageCap` 将伤害与牌面预览压至 `1`，并于 `AfterSideTurnEnd(Enemy)` 自动衰减 `1` 层），配合双专属能力（零 `#if` 双版本编译，`ThingsPowerModel.OnCreatureDeathAsync` 统一抽象 `AfterDeath` 签名差异）：

| 能力 | 类名 | 关键实现与规则 |
| --- | --- | --- |
| **遁入画境** (`Canvas Retreat`) | [`ThingsCanvasRetreatPower`](../../STS2_Things/Powers/ThingsCanvasRetreatPower.cs) | `Amount` 恒存满阈值 **`55 × 玩家数`**（`55 / 110 / 165 / 220`）防止 `0` 层自删；`DisplayAmount` 实时显示本回合剩余可承受生命损失（入画时归 `0` 并切换 `.framedDescription`）。 |
| **构图锚点** (`Composition Anchor`) | [`ThingsCompositionAnchorPower`](../../STS2_Things/Powers/ThingsCompositionAnchorPower.cs) | 挂于 `静物陪框`。最后一只陪框被击毁时永久移除肖像画的 `遁入画境`；若肖像画正藏身画中，立即触发强制震出。 |

- **两种入画路径**（仅当 `静物陪框` 存活时）：
  1. **被动应急入画（玩家回合中）**：单回合累计失去 `≥ 55 × 玩家数` 未格挡生命时，立即播放 `retreat → idle_framed`，施加 **`1` 层原生 `IntangiblePower`**（覆盖本玩家回合剩余全部攻击），并将意图即时翻转为 `FRAME_BREACH`。
  2. **主动蓄势入画（第 3 回合 `CANVAS_WITHDRAW`）**：造成 `10`（A9+：`12`）伤害后主动退入画中，施加 **`2` 层原生 `IntangiblePower`** → 当回合 `AfterSideTurnEnd(Enemy)` 衰减为 **`1` 层**，从而完整覆盖整个下一玩家回合直至第 4 回合破框而出。
- **两种出画出口**（出画即刻移除由入画授予的 `IntangiblePower`）：
  1. **敌方回合 `FRAME_BREACH`**：播放 `emerge_attack`（`0.50s` 命中同步），造成 `22`（A9+：`25`）重击后立即移除入画无实体，并重新上膛 `遁入画境` 计数器。
  2. **反制破局（击毁 `静物陪框`）**：永久剥离 `遁入画境`；若肖像画正躲在画中（`IsInsideFrame`），立即以 `emerge_stagger` 震出画框、**当场剥离 `IntangiblePower`**、施加 **`1` 层 `易伤`**，并将 `FRAME_BREACH` 打断改写为 `PALETTE_CLEAVE`（若处于画外且意图为 `CANVAS_WITHDRAW`，则改写为 `UNBOUND_FRENZY`）。

### 2.3 血量与确定性招式循环

#### 越框肖像画 (`ThingsUnframedPortrait`)
- **生命值**：单人 `195–205`（A7+ Tough：`212–222`），4 人联机自动缩放（预览局 `858`）。

| 招式 ID | 中文名 / 英文名 | 数值（A0 / 高进阶） | Spine 动作与命中时刻 |
| --- | --- | --- | --- |
| `PALETTE_CLEAVE` | 调色刀横劈 / Palette Cleave | 单体 `15`（A9+：`17`）+ `1` 虚弱 | `attack`（`1.10s`，命中 `0.48s` + 4 帧顿帧 + 甩滴收刀） |
| `PIGMENT_DRIP` | 流彩双斩 / Pigment Drip | 多段 `7×2`（A9+：`8×2`）+ `8` 格挡（A7+：`10`） | `slash_double`（`1.30s`，8 字连贯甩鞭 `0.42s` / `0.78s`） |
| `CANVAS_WITHDRAW` | 敛影入画 / Canvas Withdraw | 单体 `10`（A9+：`12`）+ 入画并获 **`2` 层无实体**（下回合玩家阶段保持 `1` 层） | `retreat`（`0.72s`，顺序吸入卡点 `0.36s`） |
| `UNBOUND_FRENZY` | 脱框狂挥 / Unbound Frenzy | （陪框已毁时 T3 替代）多段 `10×2`（A9+：`11×2`）+ `2` 力量 | `slash_double`（`1.30s`，命中 `0.42s` / `0.78s`） |
| `FRAME_BREACH` | 破框挥刀 / Frame Breach | （入画后下回合必出）单体 `22`（A9+：`25`）+ 出画移除无实体 | `emerge_attack`（`1.18s`，命中 `0.50s` + 4 帧顿帧） |

#### 静物陪框 (`ThingsStillLifeFrame`)
- **生命值**：单人 `58–62`（A7+ Tough：`66–70`），4 人联机自动缩放（预览局 `259–268`）。

| 招式 ID | 中文名 / 英文名 | 数值（A0 / 高进阶） | Spine 动作与命中时刻 |
| --- | --- | --- | --- |
| `GILDED_GLAZE` | 鎏金罩染 / Gilded Glaze | 肖像画（单怪时自身）`12` 格挡（A7+：`15`）+ `1` 力量 | `cast`（`1.10s`，悬空倒漆生效 `0.48s`） |
| `ROTTEN_STILL_LIFE` | 腐果泼彩 / Rotten Still Life | 单体 `8`（A9+：`10`）+ `1` 虚弱 + `1` 脆弱 | `attack`（`1.05s`，骷髅越框喷彩 `0.46s`） |
| `VARNISH_COAT` | 上光护漆 / Varnish Coat | 全体存活敌人 `8` 格挡（A7+：`10`）+ 单体 `7`（A9+：`9`） | `cast`（`1.10s`，生效 `0.48s`） |

---

## 三、2.5D 骨骼动画深度精修与衍生物（Derivatives）

- **原版画风对标**：参考原版 `STS2-V111` 1:1 风格板 [`vanilla_gallery_style_board.png`](../../source_assets/monsters/unframed_portrait/vanilla_gallery_style_board.png)（`scroll_of_biting` / `bygone_effigy` / `devoted_sculptor` / `living_shield`），保留零修改的锁定原画立绘。
- **程序化手绘油画特效 [`NPaintSplashVfx.cs`](../../STS2_Things/Visuals/NPaintSplashVfx.cs)**：纯 `_Draw()` 零 RNG 零外部贴图，采用去重首尾顶点 + `Geometry2D.TriangulatePolygon` 守卫的 `DrawTaperedArc` 绘制尖端收窄朱红/古金月牙挥砍、琥珀清漆弧带、靛青涡旋与 11 枚非对称镀金/胡桃木碎框飞屑（0 Godot 报错）。

### 3.1 越框肖像画 40 骨 2.5D 精修（`29 → 40` 骨 / `19` 槽 / `14` 动作）

- **结构升级**：
  - `paint_ripple_veil` **严格退至 `frame_rim_front` 后方**，由模糊蓝雾方块重绘为 **7 圈手绘厚涂水粉同心漩涡**（普鲁士靛 `#22314A` / 灰紫 `#4B4C6D` / 松节油青 `#8DB8C9` / 赭金点缀），绑定 3 骨同心波纹网格（`veil_outer → veil_mid → veil_inner`）；
  - 新增独立 2 骨飘动领结 `cravat_ruff`、`4` 股独立 2 骨液态衣摆链（`coat_L/CL/CR/R`）、`4` 枚拆分重力油滴槽（`drip_left` / `drip_mid` 双骨拉颈 / `drip_right_top` / `drip_right`）及 `head_emerged` 平滑下颌骨 `jaw`；清理头顶 4px 杂点并羽化左肩接缝；
  - 网格：`1,686` 顶点 / `2,600` 三角形，`2048×2048` RGBA8888 图集，Rest RGB MAE 从 `1.50` 降至 **`1.355`**。
- **核心动力学 & 60Hz 全帧审计**：
  - **`_solve_arm_grip_ik` 精确解析 2 骨 IK**：在 `frame_tilt` 空间内逆解全 7 元仿射矩阵，将左手牢牢锁死于右木框 `(796, 492)`——`idle_loop` / `attack` / `slash_double` / `emerge_attack`（`t≥0.30s`）/ `emerge_stagger`（`t≥0.42s`）/ `hurt` 全段误差 **`0.0000px`**；`retreat`（`≤0.24s` `1.86px`）与 `die`（`≤0.32s` `3.20px`）叠加刻意颤抖脱框微震，松手最后扯入画中；
  - `neg_scales=0`、`inversions=0`、`max_loop_drift=0.0000px`、`max_stance_err=0.0000px`、`max_alpha_err=0.0000`、`die` 空框双弹跳接地 `min_y=+3.26px`。
- 场景：[`unframed_portrait.tscn`](../../scenes/creature_visuals/unframed_portrait.tscn)（`scale=0.365`）。

![越框肖像画 40 骨分件表](../previews/unframed-portrait-parts-sheet.png)

![越框肖像画 20 关键帧姿态审计表](../previews/unframed-portrait-pose-audit.jpg)

![越框肖像画 36 帧连续动作弧线审计表](../previews/unframed-portrait-motion-arcs.jpg)

### 3.2 静物陪框 30 骨 2.5D 景深暗箱精修（`20 → 30` 骨 / `18` 槽 / `8` 动作）

- **结构升级**：
  - 拆分外扩 `+34px` 的 **`frame_canvas_bg`**（绑定独立 `canvas_bg` 逆向 2.5D 视差骨，彻底清除原画布小黑点）与镂空前框 **`frame_rim_front`**，打造真实巴洛克景深暗箱；
  - `skull_cranium` 新增无缝下颌/上齿骨 **`skull_jaw`**（眼眶以上 100% 刚性不变形）；`candle_flame` 升至 3 骨 S 曲线气流摆动，并新增熄烛专用手绘水粉青烟 **`candle_smoke`**（3 骨世界竖直反旋飘散）；`glaze_stream` 升至 3 骨液态波纹流、`pigment_spit` 升至 2 骨扇形喷射、`paint_drip_gold/plum` 升至 3 骨拉颈膨头垂滴；修复 `rigdef._lin()` 递减渐变权重退化 bug；
  - 网格：`1,645` 顶点 / `2,484` 三角形，`2048×2048` RGBA8888 图集，Rest RGB MAE **`2.017`**。
- **核心动力学 & 60Hz 全帧审计**：
  - `cast` 铜壶悬空 `+62px` 抬起蓄力 → 倾倒 3 骨 S 波金漆精准落入 `paint_drip_gold` → 归位引发全员微震弹跳；`attack` 骷髅张颌吸气、三果挤压蓄液 → 越框冲出 `-58px`（`1.19x`）扇形喷彩、烛火吹平；`hurt` 木框 `shx -8.2°` 错切 + 全员器物错峰腾空（`+18..+48px`）依次落回；`die` 熄烛升烟 + 双弹跳坠地 + 全部静物顺重力翻滚堆叠至左下低角；
  - `neg_scales=0`、`inversions=0`、`max_loop_drift=0.0000px`、`max_stance_err=0.0000px`、`die` 最终 `frame_rim_front min_y=+2.90px`（所有倾倒静物均 `≥ +49px` 零穿地）。
- 场景：[`still_life_frame.tscn`](../../scenes/creature_visuals/still_life_frame.tscn)（`scale=0.280`）。

![静物陪框 30 骨分件表](../previews/still-life-frame-parts-sheet.png)

![静物陪框 16 关键帧姿态审计表](../previews/still-life-frame-pose-audit.jpg)

![静物陪框 30 帧连续动作弧线审计表](../previews/still-life-frame-motion-arcs.jpg)

### 3.3 双枚原生扁平矢量能力图标（`256×256` + `power_atlas`）

![双枚原生能力图标审计图](../previews/unframed-portrait-power-icons.png)

---

## 四、验证结果、产物校验与边界说明（Verification & Scope）

| 检查项 | 结果 | 说明 |
| --- | --- | --- |
| `UnframedPortraitRig` / `StillLifeFrameRig` 60Hz 全帧审计 | **PASS** | 肖像画 `40` 骨 MAE `1.355`（IK 抓框 `0.0000px`）/ 陪框 `30` 骨 MAE `2.017`；双 rig 均 `neg_scales=0`、`inversions=0`、`loop_drift=0.0000px`、`stance_err=0.0000px`、`die` 接地 `+3.26px` / `+2.90px` |
| `sts2_localization_audit` & `verify_fmod.py` | **PASS** | 中英文 `monsters/encounters/powers.json` 0 缺键/0 占位符问题；双版本 FMOD 路径全绿 |
| `scripts/build.ps1 -TargetVersion v114.0`（全量 DLL + PCK + BaseLibBridge） | **PASS** | **0 警告 0 错误**；`STS2_Things.dll` `5,859,328 B`（SHA256 `ECB6D62FA4011C52CB99262E48A1287B3816223C9BCF32D4306D18EAA1A1BAD0`）、`STS2_Things.pck` **`785,922,608 B`**（SHA256 `6B9BD09CC705BD50D066E8937E56EDAB4BC71EA12BBC1301975D1ACB21CB514F`）；`PCK runtime asset contract: PASS`、`SavedProperty: PASS (47 types)`、`Harmony target probe: PASS (2.0.13.0)` |
| `scripts/build.ps1 -TargetVersion v111.1 -SkipPck`（DLL + 同步新版 PCK） | **PASS** | **0 警告 0 错误**（本轮骨骼精修未修改任何模组 C# 代码，`v111.1` `STS2_Things.dll` `5,812,224 B` SHA256 `E57638FDF84C09EBC82BE87EA2FFDE8A765A8E5FE529C576EA0C6167C0FD79DF` 已通过验证，且已将新版 `STS2_Things.pck` 同步至 `build/v111.1/`） |
| `scripts/test-unframed-portrait.ps1 -TargetVersion v114.0`（Suites 0–3） | **PASS（367/367 断言）** | 新版双骨骼零警告单 `CanvasItem` 加载，Normal/Fast/Instant 全部命中时序契约全绿 |
| `scripts/test-unframed-portrait.ps1 -TargetVersion v114.0 -RenderPreview` | **PASS（0 报错）** | 新版 5 张 1080p 实景定格 + `contact_sheet_2x2.png` 逐张视觉复核通过 |
| `scripts/test-unframed-portrait.ps1 -TargetVersion v114.0 -RenderGif` | **PASS（0 报错）** | 157 帧 @ 20 FPS（`7.85s`）全景 `640×360`（`4.67 MB`）+ 近景 `480×270`（`4.17 MB`）双 GIF、8 帧解码抽帧表及 4 张动作峰值原帧（`F034/F086/F108/F129`）全部人工视觉复核通过 |
| `v111.1` 探针工程 / Steam 真机实局 / 发布动作 | **未在本轮执行** | `v111.1` `CaveGodProbe.csproj` 受无关既有文件 `TeapotSeagullActionRegression.cs`（`CS1061`）编译阻塞，未改动无关文件；未启动 Steam 真机客户端手打实局，也未递增版本号、覆盖 Steam `mods/` 或发布外部平台 |
