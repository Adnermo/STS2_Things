# 想象之兽压轴第 8 形态《现实主义（现实之兽 / Beast of Realism）》端到端交付

> 交付日期：2026-12-05（含 **60 FPS 真推进/拍礁/拍滩活海洋** ＋ **35mm 纪录片级背景细节与氛围动效二次精修**） | 目标版本：`v114.0`（同步通过 `v111.1` 双版本编译验证） | 关联交付：[`imagination-beast-worlds-20261204.md`](imagination-beast-worlds-20261204.md) · [`imagination-beast-rework-20261203.md`](imagination-beast-rework-20261203.md) | 媒体目录：[`docs/previews/`](../previews/)

---

## 一、成品总览（Finished Artifacts）

作为第三幕「征程」Boss 想象之兽（`ThingsImaginationBeast`）的**压轴第 8 形态**，**「现实主义（`realism` · 现实之兽 / Beast of Realism）」**以“打破次元壁的超写实 35mm 纪录片实拍入侵”与“双向剥离一切魔幻数值滤镜的「祛魅」肉搏”为核心，完整交付美术、骨骼、着色器、舞台、玩法机制、零碰撞音效、双语本地化与自动化回归闭环，并在本轮完成 **35mm 电影级背景细节与氛围动效精修**（顺风风暴云与雨幡、隐秘云内微闪、毛细碎波与翡翠青透光、多孔珠边拍滩、180° 双束菲涅尔灯塔光柱、风吹猫爪水洼波纹、`128×128` 撕裂浪柱、4 只风暴海鸥、138 道入光暖染斜雨＋雨幕、32 处带飞溅水柱冠的雨滴涟漪、12 枚边缘镜头微水珠）及 **5 项微缺陷根除**。

### 1. 现实之兽实机主舞台与 4 人联机站位验收（`1280×720` 源自 `1920×1080` 原生渲染）

![现实之兽暴风雨大西洋灯塔海岸实机主舞台](../previews/imagination-beast-realism-hero.png)

![现实之兽 4 人联机湿玄武岩滩涂站位验收](../previews/imagination-beast-realism-4p.png)

- 1P 实机主舞台（峰值浪柱 `t = 2.10s`）：[`imagination-beast-realism-hero.png`](../previews/imagination-beast-realism-hero.png)（`1,244,984` 字节；闭嘴冷峻 BBC 实拍级北大西洋座头鲸、零密恐鲸须、毛细碎波与翡翠青透光涌浪、灯塔黑礁炸起 `128×128` 撕裂浪柱、180° 双束暖钨丝灯塔光扫过雨雾、远空风暴海鸥、带珠边拍滩白沫与玄武岩雨滴水柱冠）
- 4P 站位接地（拍滩中段 `t = 2.24s`）：[`imagination-beast-realism-4p.png`](../previews/imagination-beast-realism-4p.png)（`1,260,216` 字节；蕾丝白沫自然轻吻 4P 后排脚踝，4 名铁甲战士与血条 100% 清晰稳踏，水洼波纹在血条区自动柔和退避）

### 2. 1:1 原生像素四格细节精修验收（`1280×613` 源自 `1920×920` 1:1 裁切板）

![现实主义活海洋与海岸 1:1 四格精修细节审计板](../previews/imagination-beast-realism-ocean-1to1-after.png)

- 1:1 四格精修审计板：[`imagination-beast-realism-ocean-1to1-after.png`](../previews/imagination-beast-realism-ocean-1to1-after.png)（`992,980` 字节；**左上 A**：黑礁水线 `128×128` 三层体积撕裂浪柱 + 远空海鸥 + 零爬塔；**右上 B**：35mm 毛细碎波 + 顺风碎雾拉丝 + 多孔蕾丝与 `1–2px` 珠边拍滩前沿；**左下 C**：180° 双束菲涅尔暖光灯塔与零抖动避雷针塔尖；**右下 D**：玄武岩水洼猫爪风纹 + 32 处双环雨滴涟漪与垂直飞溅水柱冠 + 清晰无遮挡血条/能力图标）
- 原始对照文件（工作区留档）：`tools/ImaginationBeastRig/work/realism/realism_ocean_1to1_audit_before.png` vs `realism_ocean_1to1_audit_after.png`

### 3. 六叶光学快门对焦径向波纹定格（`ascii → realism`，精确 `bgWaveProg = 0.446`）

![字符深渊向现实海岸切换的六叶光圈快门波纹](../previews/imagination-beast-realism-shutter-wave.png)

- 波纹特写：[`imagination-beast-realism-shutter-wave.png`](../previews/imagination-beast-realism-shutter-wave.png)（`1,205,749` 字节；六叶六边形相机光圈边缘、冷白光学高光、暗色光圈压边与微距色散棱边将复古终端直接切回 35mm 实拍风暴海岸）

### 4. 全八大世界总览、4P 接地与全量跨世界波纹拼板

![想象之兽八大独立世界净体主舞台总表](../previews/imagination-beast-worlds-7heroes-sheet.png)

![固定开场石廊与七大新世界 4P 接地总表](../previews/imagination-beast-worlds-4p-grounding-sheet.png)

![固定星夜开场与八组直连波纹定格总表](../previews/imagination-beast-worlds-waves-sheet.png)

- 八世界总表：[`imagination-beast-worlds-7heroes-sheet.png`](../previews/imagination-beast-worlds-7heroes-sheet.png)（`1390×1690`，`3,303,744` 字节）
- 4P 接地总表：[`imagination-beast-worlds-4p-grounding-sheet.png`](../previews/imagination-beast-worlds-4p-grounding-sheet.png)（`1390×1690`，`3,135,276` 字节）
- 十格波纹总表：[`imagination-beast-worlds-waves-sheet.png`](../previews/imagination-beast-worlds-waves-sheet.png)（`1390×2110`，`4,262,084` 字节）

### 5. 核心源码与构建产物清单

- **构建产物（`v114.0` 正式包）**：
  - `build/v114.0/STS2_Things.dll`（`6,458,880` 字节，SHA256 `9D905FABD24AB0E1DCE16EC25AD57F6ECB7006C599BFDF8662CAE61402FB2D15`）
  - `build/v114.0/STS2_Things.pck`（`819,846,948` 字节，SHA256 `6AF52444C8465F5809BB964BD79F5DD40AE18B4ADA6B3399301998AA351AD888`）
- **新增核心源码（5 个文件）**：
  - [`ThingsDisenchantedPower.cs`](../../STS2_Things/Powers/ThingsDisenchantedPower.cs)：Boss 专属常驻能力「祛魅」，零分配战斗态查询与多端 UI（意图/手牌/充能球）即时刷新
  - [`DisenchantedPowerPatches.cs`](../../STS2_Things/Hooks/DisenchantedPowerPatches.cs)：8 处双版本一致的零损耗 Harmony Prefix（精确压制力量/敏捷/集中/活力/易伤/虚弱/脆弱，且保护活力层数不被空耗）
  - [`RealismImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/RealismImaginationForm.cs)：压轴第 8 形态状态机、3 招物理重击编舞与 4 路零碰撞原版 FMOD SFX
  - [`NRealismTheatreStage.cs`](../../STS2_Things/Visuals/NRealismTheatreStage.cs)：零 `_Draw()` 堆分配 35mm 纪录片风暴海岸舞台（`EmitterCount = 211`：`128×128` 撕裂浪柱贴图、4 处三层体积黑礁浪柱 + 灯塔塔身护卫、6 处台沿碎沫、`C∞` 连续岸雾、138 道四层级入光暖染斜雨 + 3 层斜向雨幕、32 处双环雨滴涟漪与水柱冠、4 只远空风暴海鸥、12 枚镜头边缘微水珠、四角取景框与六叶光圈波前层）
  - [`NRealismBeastTheatreProps.cs`](../../STS2_Things/Visuals/NRealismBeastTheatreProps.cs)：复用柔羽化 `GetSoftMistTexture()` / `GetSprayPlumeTexture()` 取代硬边多边形雾片，配单调相位累加器（`_mistPhase`/`_rainPhase`/`_dripPhase`）消除脉冲衰减倒流；含入场光学快门锁焦闪光、物理重浪/寒潮连拍与受击水珠飞溅 VFX
- **协同修改源码与着色器（14 个文件 + 6 张本地化表 + 探针预览）**：
  - 状态机与轮换：[`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs) · [`ImaginationFormRotationBag.cs`](../../STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs) · [`StarryNightImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/StarryNightImaginationForm.cs) · [`ThingsFlowingScribblesPower.cs`](../../STS2_Things/Powers/ThingsFlowingScribblesPower.cs) · [`ThingsImaginationBeastBossEncounter.cs`](../../STS2_Things/Encounters/ThingsImaginationBeastBossEncounter.cs)
  - 视觉、着色器与铭牌（0 新增 uniform / 0 新增采样器）：[`ImaginationCorridorStyleSpec.cs`](../../STS2_Things/Visuals/ImaginationCorridorStyleSpec.cs) · [`NJourneyCorridorBackground.cs`](../../STS2_Things/Visuals/NJourneyCorridorBackground.cs) · [`NImaginationBeastFormMorph.cs`](../../STS2_Things/Visuals/NImaginationBeastFormMorph.cs) · [`NStarryBeastVfx.cs`](../../STS2_Things/Visuals/NStarryBeastVfx.cs) · [`NImaginationNameplateController.cs`](../../STS2_Things/Visuals/NImaginationNameplateController.cs) · [`imagination_beast_doodle.gdshader`](../../shaders/monsters/imagination_beast_doodle.gdshader) · [`journey_corridor_lighting.gdshader`](../../shaders/backgrounds/journey_corridor_lighting.gdshader) · [`journey_sky_backdrop.gdshader`](../../shaders/backgrounds/journey_sky_backdrop.gdshader)
  - 双语本地化：[`zhs/monsters.json`](../../STS2_Things/localization/zhs/monsters.json) · [`eng/monsters.json`](../../STS2_Things/localization/eng/monsters.json) · [`zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json) · [`eng/powers.json`](../../STS2_Things/localization/eng/powers.json) · [`zhs/cards.json`](../../STS2_Things/localization/zhs/cards.json) · [`eng/cards.json`](../../STS2_Things/localization/eng/cards.json)
  - 探针与预览：[`ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs)（`RenderRealismOceanShowcasePreview` 瞬时 HUD/能力图标定帧与鲸体确定性时间同步）

---

## 二、动画 GIF 渲染（Animated GIF Previews）

### 1. 电影级北大西洋 60 FPS 活海洋完整浪涌循环（60 帧 · `4.20s` · 14 FPS · `768×462`）

![现实之兽北大西洋真推进涌浪、礁石浪柱、双束灯塔与雨滴冠 60 帧 GIF](../previews/imagination-beast-realism-ocean-loop.gif)

![现实之兽活海洋 4.20 秒六时刻分解总表](../previews/imagination-beast-realism-ocean-6frames-sheet.png)

- 活海洋 GIF：[`imagination-beast-realism-ocean-loop.gif`](../previews/imagination-beast-realism-ocean-loop.gif)（`10,067,170` 字节，60 帧，`dt = 0.070s` 覆盖完整 `4.20s` 主涌浪周期，FFmpeg 双通调色板编码）
- 六时刻分解板：[`imagination-beast-realism-ocean-6frames-sheet.png`](../previews/imagination-beast-realism-ocean-6frames-sheet.png)（`1310×1198`，`2,094,193` 字节，`t = 0.00s..3.50s`，含 `t = 0.70s` 双束灯塔光、`t = 2.10s` 峰值浪柱、`t = 3.50s` 云内微闪，首帧血条与能力图标 100% 实色清晰）
- 解码审计板：`build/imagination-beast-actions/realism-ocean-preview/realism_ocean_gif_decoded_audit.png`（`01/60..60/60` 6 格抽帧中文顶栏与画面全量目视通过；实时游戏内 3 组涌浪为非锁频 `4.20s / 2.95s / 1.85s` 无限连续 `C∞` 运动，GIF 仅截取 `4.20s` 主周期切片）。

#### 精修前后逐帧定量指标对比（60 帧 `1920×1080` 原生实测）

| 指标 | 初版活海洋 | 电影级精修后 | 变化与说明 |
| :--- | :---: | :---: | :--- |
| 天空动态标准差 `sky_std` | — | **`8.34`** | 顺风双相风暴云平流 + 雨幡 + 180° 双束灯塔 + 隐秘云内微闪 |
| 远海波动 `sea_std` / 步进连续比 `max/med` | `31.30` / `1.15×`（`med=12.80`） | **`30.30` / `1.15×`**（`med=12.58, max=14.51`） | 保持丝滑涌浪推进并叠加毛细碎波与翡翠青透光 |
| 礁石撞击带 `cliff_std` | `23.16` | **`21.77`** | 根除岸雾 `30–62px` 回绕跳变，三层体积撕裂浪柱更克制真实 |
| 拍滩回退 `swash_std` / 步进连续比 `max/med` | `21.15` / `1.63×`（`med=7.98`） | **`20.71` / `1.51×`**（`med=8.54, max=12.86`） | **连续性提升**（`smoothstep` 平滑叠层替代硬切换，消除跳变） |
| 灯塔锁定中位抖动 `lh_step_med` | `1.65` | **`1.51`** | **更稳固**（`realism_spire_guard` + `EvaluateLighthouseTowerGuard`） |
| 玄武岩前滩 `floor_std` | — | **`1.64`** | 保持低噪战斗可读性，叠加猫爪风纹与 32 处雨滴涟漪冠 |

### 2. 现实主义专项：六叶光圈快门切入 → 风暴灯塔海岸稳态 → 反向切回星夜（40 帧 · 12 FPS · `720×436`）

![想象之兽现实主义六叶快门切入与风暴海岸稳态动效 GIF](../previews/imagination-beast-realism-showcase.gif)

- 专项 GIF：[`imagination-beast-realism-showcase.gif`](../previews/imagination-beast-realism-showcase.gif)（`5,848,796` 字节，40 帧）
- 解码审计板：`build/imagination-beast-actions/worlds-preview/realism_gif_decoded_audit.png`（6 格抽帧复核六叶光圈由鲸体中心展开与反向合拢，零截断、零黑缝、零花屏）。

### 3. 全八大世界完整闭环 GIF（固定 3 回合星夜开场 → 全八世界直连切换，200 帧 · 12 FPS · `720×436`）

![想象之兽八大独立世界完整闭环直连切换 GIF](../previews/imagination-beast-worlds-direct-chain.gif)

- 完整闭环 GIF：[`imagination-beast-worlds-direct-chain.gif`](../previews/imagination-beast-worlds-direct-chain.gif)（`17,975,655` 字节，200 帧，涵盖固定石廊 `0%→33%→66%→100%` 星夜开场及 `starry_night → inkwash → collage → picasso → aero → maximalist → ascii → realism → starry_night` 完整无中转循环）
- 解码审计板：`build/imagination-beast-actions/worlds-preview/worlds_gif_decoded_audit.png`（8 格全量目视通过）。

---

## 三、设计与技术实现（Design & Specs）

### 1. 压轴触发机制（联机 100% 确定性）

- **前期隐藏，压轴爆发**：`ImaginationFormRotationBag` 保留未触发的 `realism` 于首轮抽袋内但优先抽取其他 6 个独立世界，确保前期不会提早把压轴大招随机抽掉。
- **首次血量 `≤ 50%` 下回合初强切**：`ThingsImaginationBeast.AfterCurrentHpChanged` 检测到 Boss 生命值首次跌至 `≤ MaxHp / 2` 时仅预约 `_pendingRealismSwitch = true`（**绝不在玩家回合中途篡改已预告意图**，也避免打断正在结算的拼贴牌）；若该敌方回合恰好结束当前形态循环则由 `CompleteCurrentFormCycleAsync` 立即直切现实主义，否则在下一玩家回合 `AfterSideTurnStart(CombatSide.Player)`（位于 `RollMove` 之后、`ChecksumTracker` 之前，联机绝对确定性）强制以六叶快门波纹切入 `realism` 锁定 M1 `现实重压`。
- **高血量慢速对局保底**：若玩家防御型卡组在 Boss 仍 `> 50% HP` 时走完首轮其余 6 个世界，第 7 轮必然压轴切入现实主义。打完 3 回合若 Boss 未倒下，则解除「祛魅」并让 `realism` 正式加入第 2 轮起的全 8 世界无连抽轮换池。

### 2. 核心机制「祛魅（`ThingsDisenchantedPower`）」与零损耗 7 项属性压制

| 维度 | 详细规格 |
| :--- | :--- |
| **覆盖范围（7 项双向压制）** | 敌我双方全部生物的 **力量（Strength）**、**敏捷（Dexterity）**、**集中（Focus）**、**活力（Vigor）**、**易伤（Vulnerable）**、**虚弱（Weak）**、**脆弱（Frail）** 在现实主义 3 回合内全部按无效（加数 `0` / 乘数 `1`）结算；保留中毒与基础充能球机制不锁死职业流派 |
| **零精度损耗实现** | 经 `v114.0` 与 `v111.1` 双源码实证，反向抵消会触发 `decimal` `1m / 0.75m` 截断丢 1 点伤/甲及负集中提前钳零缺陷；改用 8 处极简双版本一致 Harmony `Prefix`（含 `VigorPower.BeforeAttack` 防止活力在 0 效期白白消耗），**绝不修改或删除原有层数**，离场移除 `ThingsDisenchantedPower` 的瞬间 100% 完整恢复 |
| **三回合纯物理裸值编舞** | **M1 `现实重压` (`REALITY_CRUSH_MOVE`)**：`28/32 (+3D)` 单击 + `16/20 (+3D)` 格挡（`tail_slam` / `lagavulin_matriarch_slam`）<br>**M2 `寒潮连拍` (`COLD_TIDE_MOVE`)**：`13×2 / 15×2 (+1D/段)` + 1 张 `潦草涂鸦`入弃牌堆（`twin_cleave` / `waterfall_giant_attack_stomp`）<br>**M3 `深海倾覆` (`ABYSSAL_BREACH_MOVE`)**：`34/39 (+4D)` 重击 + `20/24 (+4D)` 格挡 → 离场解除祛魅（`starry_deluge` / `the_insatiable_finisher`）<br>**入场快门 SFX**：`crossbow_ruby_raider_reload`；回合末未打出的涂鸦牌为 Boss 提供 `6/8` 点格挡 |
| **铭牌配色** | 中文 `现实之兽` / 英文 `Beast of Realism`，冷银白高对比字体 `(0.84, 0.88, 0.92)` 配深炭灰描边 |

### 3. 超写实闭嘴鲸体、暴风雨活海洋与 35mm 电影级二次精修（`MotionMode = 7.0`）

- **闭嘴超写实座头鲸（Spine 第 8 页）**：彻底闭合鲸口去除密恐鲸须，保留冷峻真实的暗色鲸眼、藤壶、海伤与腹部褶皱；针对闭口轮廓单独重建 `skins["realism"]` 的 `torso_mesh`/`jaw_lower`/`mouth_interior` 三角网格与 `0.78 spine_head + 0.22 jaw_bone` 柔顺下颌耦合（内口腔纯暗影无齿），全 15 段动画 60 Hz 校验 `max_w_err = 0.000000`、`inversions = 0`、`nans = 0`；6 个原星月彩带配饰位改绘微弱 35mm 远摄海雾与散景水珠，彻底杜绝卡通出戏元素。
- **逐像素掩码烘焙（`realism_corridor_flow.png`, `1024×480` RGBA）**：由 [`pack_imagination_worlds.py`](../../tools/ImaginationBeastRig/pack_imagination_worlds.py) 精准分割：`R` = `ocean_mask`（覆盖率 `0.774`）、`G` = `cliff_impact`（礁石水线距离场）、`B` = `rock_lock`（`35,642 px` 实心黑礁/草坡补孔/灯塔塔身锁死）、`A` = `paint_order`。
- **着色器 7 项 35mm 电影级精修（`journey_corridor_lighting.gdshader` `L1200–L2101`，0 新增 uniform/采样器，0 `pow()`，0 反向 `smoothstep()`）**：
  1. **顺风双相风暴云平流与雨幡**：`CLOUD_PERIOD = 6.30s` 连续向右（`+x`）流动 + `realism_spire_guard` 锁死 `y > 0.068` 避雷针塔尖 + 2 阶 `realism_fbm2` 银边/暗云腹明暗（`±0.052`）+ 倾斜雨幡帘幕。
  2. **克制隐秘的云内片状微闪**：`12.6s`（`3 × SWELL_PERIOD`）周期软双闪（`t_mod ∈ [2.65s, 4.18s]`，`3.48s` 峰值 `1.0`，`0.00s/4.20s/12.60s` 严格归零），经 `shoulder` 限幅 `+0.108` 埋藏于 `y < 0.30` 高云内并避开 `boss_box`，同步为远海浪背与湿玄武岩水洼带来 `+0.022..0.032` 冷阴天漫反光。
  3. **北大西洋微距海面光学**：抗锯齿 35mm 徕卡毛细碎波（`aa_cap = smoothstep(0.14, 0.44, sea_v)`）、克制翡翠青次表面透光 `vec3(0.165, 0.365, 0.345)`、3D 背风泡沫暗底 `vec3(0.570, 0.640, 0.670)`、顺风各向异性碎雾拉丝、延伸远海大气透视（`sea_v ∈ [0.0, 0.38]`）与湿礁石阴天菲涅尔冷反光。
  4. **多孔蕾丝与珠边拍滩**：域扭曲高频多孔细胞拍滩网纹、`1–2px` 珠状前沿弯月面与气泡颗粒、退潮玻璃镜面拉丝、更宽不规则 `rim_edge` 波齿（`±0.0072` 彻底消融 `y = 0.5406`），并用 `b_on_top = smoothstep(-0.18, 0.18, rushB - rushA)` 取代离散 `if (rushB > rushA)`（上限仍严锁 `y ≤ 0.625`）。
  5. **180° 双束对称菲涅尔灯塔光**：主光束＋`0.42×/0.48×` 反向副光束、双层亮核＋米氏雨雾晕环、`beam_sx = 0` 处 `C¹` 连续平滑并在 `boss_box` 衰减，同步映射对称海面闪点与 `x ∈ [0.28, 0.88], y ∈ [0.545, 0.665]` 血条上方低角度暖琥珀湿岩掠光。
  6. **风吹「猫爪」水洼波纹**：透视压缩各向异性 2 阶阵风波纹掠过暗色湿玄武岩积水，经 `hp_bar_calm` 在 `y ∈ [0.67, 0.80]` 血条带平滑退避。
  7. **24fps 中间调权重 35mm 胶片颗粒**：`grain_env ∈ [0.25, 1.0]`，黑部与高光干净无脏噪。
- **舞台与鲸体氛围层精修（`NRealismTheatreStage.cs` + `NRealismBeastTheatreProps.cs`，0 `_Draw()` 堆分配）**：
  - `GetSprayPlumeTexture()` 升级为 **`128×128` 4 阶旋转值噪声＋各向异性撕裂纤维贴图**（`r = 0.96` 羽化归零），驱动 **4 处三层体积黑礁浪柱**（冷暗板岩底影 + 亮白撕裂浪冠 + `rx/ry ≈ 2.4` 顺风碎雾）并增加 `EvaluateLighthouseTowerGuard` 禁入白塔身；
  - 斜雨由 `72 → 138` 道四层级渐变雨丝（按 `pxScale` 缩放，穿过 `7.5s` 双束灯塔光锥时微妙暖钨丝染色）＋ **3 层宽幅斜向雨幕**；
  - 玄武岩雨滴涟漪由 `18 → 32` 处（双同心环 + 暗波谷影 + **`cyc < 0.22` 垂直飞溅水柱冠与 2–3 枚弹跳微珠**），在英雄与 Boss 血条下方同步柔隐；
  - 新增 **4 只远空风暴海鸥**（`_gullBuf[7]` 双段后掠上反角翅动力学，严控于 `16:9` 可见天空 `ux ∈ [0.095, 0.465], uy ∈ [0.075, 0.325]`，避开灯笼与 Boss）与 **12 枚镜头外缘 35mm 雨水微珠**（`ux ∈ [0.088, 0.158]` 与 `[0.842, 0.912]` 四角，折射亮边 + 慢速重力滑移 + `C∞` 淡入淡出）。
- **本轮同步根除的 5 项微缺陷**：
  1. `DrawOrganicWaveImpactMist` 在 `pA=0.84/pB=0.78` 处的 `30–62px` 回绕瞬移 → 拆分为连续 `sin/cos` 环境雾＋严格 `0→peak→0` 随浪雾团；
  2. `DrawSlantingAtlanticRain` 缺少底部渐隐导致低位硬截断 → 新增 `bottomFade = 1 - SmoothStep(0.76, 0.88, uy)` 与水平边缘淡出；
  3. `NRealismBeastTheatreProps` 硬边多边形雾片与脉冲衰减倒流 → 改用共享柔羽化 `GetSoftMistTexture()` / `GetSprayPlumeTexture()` 及单调相位累加器；
  4. `rushB > rushA` 双列拍滩叠层硬跳变 → 改为 `smoothstep(-0.18, 0.18, rushB - rushA)` 连续过渡（`swash max/med` 由 `1.63×` 降至 `1.51×`）；
  5. `RenderRealismOceanShowcasePreview` 首帧 `t = 0.00s` 血条与能力图标淡入未完成 → 预览模式启用 `FastModeType.Instant` 与 `SnapCreatureHudImmediate` / `SnapPowerIconsImmediate` 瞬时定帧，并同步鲸体确定性时间。

---

## 四、衍生物与验收矩阵（Derivatives & Verification）

### 1. 闭嘴 12 分件 Spine 皮肤审计板、「祛魅」原版矢量能力图标与海岸/掩码审计板

![现实之兽闭嘴版第 8 页 Spine 12 分件审计板](../previews/imagination-beast-realism-skin-audit.png)

![祛魅能力图标四尺寸多背景审计板](../previews/imagination-beast-realism-power-audit.png)

![暴风雨大西洋海岸 32:15 布局与安全线审计板](../previews/imagination-beast-realism-layout-audit.png)

![现实主义活海洋逐像素海域/撞击带/礁石灯塔锁定掩码审计板](../previews/imagination-beast-realism-ocean-mask-audit.png)

- 衍生物归档：
  - 1:1 电影级精修四格审计：[`imagination-beast-realism-ocean-1to1-after.png`](../previews/imagination-beast-realism-ocean-1to1-after.png)（`992,980` 字节）
  - 逐像素海洋掩码审计：[`imagination-beast-realism-ocean-mask-audit.png`](../previews/imagination-beast-realism-ocean-mask-audit.png)（`721,957` 字节，`R` 海域 / `G` 撞击带 / `B` 黑礁与灯塔锁死）
  - 闭嘴皮肤 12 分件审计：[`imagination-beast-realism-skin-audit.png`](../previews/imagination-beast-realism-skin-audit.png)（`700,132` 字节，Page 8 `imagination_beast_realism.png` `2048×1024` 同 UV 1:1 锁定）
  - 「祛魅」原版矢量图标审计：[`imagination-beast-realism-power-audit.png`](../previews/imagination-beast-realism-power-audit.png)（`80,636` 字节，配套 `things_disenchanted_power.png` `256×256`、`things_disenchanted_power_packed.png` `64×64` 与 `power_atlas.sprites/things_disenchanted_power.tres`）
  - 海岸安全线审计：[`imagination-beast-realism-layout-audit.png`](../previews/imagination-beast-realism-layout-audit.png)（`1,126,417` 字节）
  - 原始生图母版与退役/备选稿：`source_assets/imagination_beast_realism/`（含 `realism_whale_raw.jpg`、`realism_whale_closed_alt.jpg`、`realism_whale_open_mouth_retired.jpg`、`realism_world_raw.jpg`、3 份海岸备选稿与 `things_disenchanted_power_raw.jpg`）
  - 构建脚本：[`build_realism_assets.py`](../../tools/ImaginationBeastRig/build_realism_assets.py) · [`pack_imagination_worlds.py`](../../tools/ImaginationBeastRig/pack_imagination_worlds.py) · [`make_worlds_gif.py`](../../tools/ImaginationBeastRig/make_worlds_gif.py)

### 2. 自动化构建与回归验证矩阵

| 验收项 | 命令 / 范围 | 结果 |
| :--- | :--- | :---: |
| **`v114.0` 正式构建与全量门禁** | `scripts/build.ps1 -TargetVersion v114.0`（DLL + PCK + 运行时资源契约 + 源码审计 + FMOD 4 路新音效 + BaseLib 桥接 + 商人议价 + 48 类 `SavedProperty` + Harmony 2.0.13.0 含 8 处新祛魅补丁） | **PASS（0 警告 / 0 错误）** |
| **`v111.1` 双版本编译** | `dotnet build STS2_Things/STS2_Things.csproj -c Release /p:Sts2TargetVersion=v111.1 ...` | **PASS（0 警告 / 0 错误）** |
| **源码与 PCK 静态审计** | `python scripts/verify_project.py --pck build/v114.0/STS2_Things.pck` | **PASS** |
| **全 8 态行为与「祛魅」数学回归** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0`（固定星夜 3 回合开场、满血第 7 槽压轴、半血不打断当回合且下回合初快门强切、7 项属性含负集中 `-5` 与活力保留精确零损耗压制、离场无损还原、双语本地化） | **PASS（0 警告 / 0 错误 / 0 着色器报错）** |
| **1080p 活海洋循环渲染与 1:1 精修校验** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0 -RealismOceanPreview`（60 帧 `dt=0.070s` = `4.20s` + `ocean_4p_mid_slap.png`）+ 1:1 四格前后对比 + 逐帧连续性（`sea 1.15×` / `swash 1.51×` / `lh_med 1.51`）与解码 GIF 目视复核 | **PASS（0 警告 / 0 错误 / 0 着色器报错）** |
| **1080p 八世界渲染与双 GIF 目视复核** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0 -WorldsPreview`（200 帧）+ `make_worlds_gif.py` + 专项 40 帧快门 GIF + 解码拼板人工逐帧目视复核 | **PASS（0 警告 / 0 错误 / 0 着色器报错）** |

> **核验边界说明**：上述验收均基于离线 `v114.0` 构建/PCK/FMOD/Harmony 门禁、`v111.1` 双版本编译、无头 Godot 4.5.1 全量行为回归与离屏 `1920×1080` `gl_compatibility` 实图/GIF 核验，**尚未在 Steam 实机客户端内游玩验收**；亦未执行 Steam `mods/` 安装或创意工坊发布。
