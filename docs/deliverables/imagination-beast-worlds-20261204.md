# 想象之兽（`ThingsImaginationBeast`）固定星夜三回合开场、鲸体去波纹净绘、七大独立世界与全场景动效精修交付

> 交付日期：2026-12-04（固定星夜 3 回合开场 ＋ 全 7 态鲸体去波纹光泽 ＋ Aero `v6` 融合 ＋ 全 7 场景 60 FPS 动效精修终版） | 目标版本：`v114.0`（同步通过 `v111.1` 双版本编译验证） | 关联交付：[`imagination-beast-rework-20261203.md`](imagination-beast-rework-20261203.md) · [`imagination-beast-ascii-20261203.md`](imagination-beast-ascii-20261203.md) | 媒体目录：[`docs/previews/`](../previews/)

---

## 一、成品总览（Finished Artifacts）

本轮围绕想象之兽完成三大核心精修并全量闭环验收：
1. **恢复固定 3 回合星夜走廊开场 ＋ T3 后直连无重复世界轮换**：每场战斗固定以「想象之兽」在原始石廊执行经典 3 回合渐进涂绘（`BRUSH_SWEEP_MOVE → REWRITE_SURGE_MOVE → STAR_TAIL_SLAM_MOVE`，石廊 `0% → 33% → 66% → 100%` 化为梵高星夜走廊）；**T3 结束即切出星夜**，进入 `ImaginationFormRotationBag` 公平无重复洗牌（第 1 轮随机直连遍历其余 6 大独立世界各 1 次，**梵高不再作为任何其他画风的中转站**；第 2 轮起遍历全 7 世界各 1 次，跨轮零连抽）。
2. **彻底清除鲸体奇怪波纹光泽与 UV 果冻扭曲**：清理 [`imagination_beast_doodle.gdshader`](../../shaders/monsters/imagination_beast_doodle.gdshader) 中覆盖全 7 形态与开场原态鲸体的滚动正弦斑马光泽条纹（`raw_wave` / `gouache_step`、`glint`、`facet_wave`、`sheen_wave`、`caustic_ridge`、`sheen_a/b`、`neural_pulse` / `beam_bar`）与 `compute_*_duv` 果冻晃动，同时减少每像素一次冗余纹理采样；完整保留 `h` 色相兼容、环境光 `style_tint`、出招瞬间非波纹轻闪反馈，以及全部 6 种形态切换时的由内而外径向变身波纹。
3. **七大独立世界、`Frutiger Aero v6` 融合与全场景 60 FPS 动效精修**：保留 `starry_night` 梵高星夜四拱廊，其余 6 态均为 `2048×960`（`32:15`）无拱窗独立满画幅世界；将 `v5` 全套标志性 Frutiger Aero 景物融入老版 `v2` 柔和雾感海玻璃 2D 手绘画风；零新增 uniform、零 `_Draw()` 堆分配精修全部 7 场景着色器与 `*TheatreStage` 动态演出。

### 1. 星夜之兽去波纹净体实机特写（固定 3 回合开场 100% 成品）

![星夜之兽去波纹净体实机主舞台](../previews/imagination-beast-starry-clean-whale-hero.png)

- 实机定格：[`imagination-beast-starry-clean-whale-hero.png`](../previews/imagination-beast-starry-clean-whale-hero.png)（`1,549,917` 字节，`1280×720` 源自 `1920×1080` 原生渲染；鲸身笔触、金黄漩涡、微星与月牙清晰锐利，零波纹条带与果冻形变）

### 2. 千禧之兽 Frutiger Aero `v6` 实机定格（去波纹净体）与画风演进（`v2 → v5 → v6 balanced`）

![千禧之兽 Frutiger Aero v6 手绘融合实机主舞台](../previews/imagination-beast-aero-v6-hero.png)

![Frutiger Aero v2 至 v6 手绘融合演进四格对照](../previews/imagination-beast-aero-v6-evolution.png)

- 实机定格：[`imagination-beast-aero-v6-hero.png`](../previews/imagination-beast-aero-v6-hero.png)（`1,133,116` 字节，`1280×720`）
- 画风演进对照：[`imagination-beast-aero-v6-evolution.png`](../previews/imagination-beast-aero-v6-evolution.png)（`1,345,745` 字节，保留 `v6 storybook` 暖云双彩虹备选）

### 3. 极繁之兽 `Maximalist` 动效精修实机特写（去波纹净体 × 彩窗神光 × 旋转星盘 × 四彩蝶）

![极繁之兽动效精修实机主舞台](../previews/imagination-beast-maximalist-polish-hero.png)

- 实机定格：[`imagination-beast-maximalist-polish-hero.png`](../previews/imagination-beast-maximalist-polish-hero.png)（`1,345,747` 字节）

### 4. 固定开场 0% 与七大世界主舞台定格总表（`1390×1690` · 源自 `1920×1080` 原生渲染）

![想象之兽固定开场石廊与七大独立世界去波纹净体总表](../previews/imagination-beast-worlds-7heroes-sheet.png)

> 注：预览探针使用 4 人联机战斗场景初始化以复用同一套 4P 站位校验，因此血条显示原版 4P 缩放血量 `2640/2640`（单人局基础生命值仍为 `600 / 640 HP`）。

- 总表文件：[`imagination-beast-worlds-7heroes-sheet.png`](../previews/imagination-beast-worlds-7heroes-sheet.png)（`3,204,065` 字节，含 `00` 固定开场 0% 石廊净体鲸与 `01–07` 全七态净体定格）

| 形态 | 标识 | 独立世界主题 | `IsFullWorld` | 着色器地平线 `eff_hor` | 成品亮度（全图 / 地板中位） |
| :--- | :--- | :--- | :---: | :--- | :--- |
| **01 · 星夜之兽** | `starry_night` | **固定 3 回合开场**：梵高厚涂星夜四拱廊（保留经典 4 扇流动星空拱窗） | `false` | `0.433`（原始拱廊） | 保留原版 |
| **02 · 拼贴之兽** | `collage` | 维多利亚剪报微缩纸艺戏台 | `true` | `0.562`（精确贴合纸山底缝） | `51.13 / 67.50` |
| **03 · 立体之兽** | `picasso` | 综合立体主义碎裂地中海画室 × 菱格石砖广场 | `true` | `0.526`（贴合海面/地砖边界） | `55.63 / 54.32` |
| **04 · 水墨之兽** | `inkwash` | 宋元千里泼墨长卷 · 云海孤舟（完整古松与朱砂落日） | `true` | `0.530` | `163.19 / 114.74` |
| **05 · 千禧之兽** | `aero` | **Frutiger Aero `v6` 手绘海玻璃融合 · 生态地球晴空浅海** | `true` | `0.542`（100% 等比零压扁） | `140.00 / 126.70` |
| **06 · 极繁之兽** | `maximalist` | 巴洛克鎏金天球穹顶 · 蒂芙尼玫瑰窗 × 皇家珍奇阁 | `true` | `0.555 + 0.28·dx²`（弧形踢脚线） | `31.80 / 32.21` |
| **07 · 字符之兽** | `ascii` | `256×80` CP437 ANSI 轨道主机深渊 · 双环戴森星盘与数据总线 | `true` | `0.4875`（`horizon_row = 39`） | `27.6 (mean) / 26.1 (med)` |

### 5. 六大新世界 4 人联机站位验收总表（`1390×1270` · 后排 `Y=620` / 前排 `Y=740`）

![六大新世界 4P 站位接地验收总表](../previews/imagination-beast-worlds-4p-grounding-sheet.png)

- 总表文件：[`imagination-beast-worlds-4p-grounding-sheet.png`](../previews/imagination-beast-worlds-4p-grounding-sheet.png)（`2,365,995` 字节，`surge = 0` 稳态照明下前后排 4 名铁甲战士自然接地、零剪影压迫、零走廊幽灵）

### 6. 固定星夜开场涂绘与六组直连跨世界径向波纹定格（精确 `bgWaveProg = 0.446`）

![固定星夜渐进开场与六组直连跨世界径向波纹定格总表](../previews/imagination-beast-worlds-waves-sheet.png)

![星夜走廊向水墨长卷直连切换波纹特写](../previews/imagination-beast-worlds-starry-to-inkwash-wave.png)

- 8 格波纹总表：[`imagination-beast-worlds-waves-sheet.png`](../previews/imagination-beast-worlds-waves-sheet.png)（`3,372,912` 字节，首行展示固定开场 `T1 33%` / `T2 66%` 石廊涂绘，后三行展示 6 组零中转直连波纹）
- 反向封窗特写（`starry_night → inkwash`）：[`imagination-beast-worlds-starry-to-inkwash-wave.png`](../previews/imagination-beast-worlds-starry-to-inkwash-wave.png)（`1,261,952` 字节）
- **实测覆核**：全部 7 组直连方向（含 `starry_night → inkwash` 四拱廊→满画幅封窗 与 `ascii → starry_night` 满画幅→四拱廊开窗）零黑边、零预乘暗环、零漏窗孔洞。

### 7. 核心源码与构建产物清单

- **构建产物（`v114.0` 正式包）**：
  - `build/v114.0/STS2_Things.dll`（`6,283,776` 字节，SHA256 `B505F6A04C37D6C35FE1035B7D5D8E5F3582DCA29355609762A7D3CA86C2FB32`）
  - `build/v114.0/STS2_Things.pck`（`807,423,904` 字节，SHA256 `F6B09E4DCE85A4814B6CA9152A7ADD23411F99B4FE41C2A05D8C6B18E2A0B4F1`）
- **着色器（0 新增 uniform）**：
  - [`imagination_beast_doodle.gdshader`](../../shaders/monsters/imagination_beast_doodle.gdshader)（移除全 7 态稳态波纹光泽与 UV 果冻晃动，保留变身波纹、色相与施法反馈）
  - [`journey_corridor_lighting.gdshader`](../../shaders/backgrounds/journey_corridor_lighting.gdshader)
  - [`journey_sky_backdrop.gdshader`](../../shaders/backgrounds/journey_sky_backdrop.gdshader)
- **背景控制器、6 组剧场舞台与零 GC 辅助**：
  - [`ImaginationCorridorStyleSpec.cs`](../../STS2_Things/Visuals/ImaginationCorridorStyleSpec.cs) · [`NJourneyCorridorBackground.cs`](../../STS2_Things/Visuals/NJourneyCorridorBackground.cs)
  - [`NCollageTheatreStage.cs`](../../STS2_Things/Visuals/NCollageTheatreStage.cs) · [`NPicassoTheatreStage.cs`](../../STS2_Things/Visuals/NPicassoTheatreStage.cs) · [`NInkWashTheatreStage.cs`](../../STS2_Things/Visuals/NInkWashTheatreStage.cs) · [`NAeroTheatreStage.cs`](../../STS2_Things/Visuals/NAeroTheatreStage.cs) · [`NMaximalistTheatreStage.cs`](../../STS2_Things/Visuals/NMaximalistTheatreStage.cs) · [`NAsciiTheatreStage.cs`](../../STS2_Things/Visuals/NAsciiTheatreStage.cs) · [`NAsciiBeastTheatreProps.cs`](../../STS2_Things/Visuals/NAsciiBeastTheatreProps.cs)
- **Boss 状态机、能力与形态脚本**：
  - [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs) · [`ThingsFlowingScribblesPower.cs`](../../STS2_Things/Powers/ThingsFlowingScribblesPower.cs)
  - [`ImaginationFormRotationBag.cs`](../../STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs) · [`StarryNightImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/StarryNightImaginationForm.cs) · 其余 6 态 `*ImaginationForm.cs`
- **回归与渲染探针**：
  - [`ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs) · [`CaveGodProbeNode.cs`](../../tools/CaveGodProbe/CaveGodProbeNode.cs) · [`test-imagination-beast.ps1`](../../scripts/test-imagination-beast.ps1)

---

## 二、动画 GIF 渲染（Animated GIF Preview）

### 固定 3 回合星夜开场 ＋ 全 7 态去波纹净体 ＋ 1 秒稳态动效 ＋ 直连径向波纹闭环 GIF（177 帧 · 12 FPS · `720×436`）

![想象之兽固定星夜三回合开场与七大独立世界直连切换循环 GIF](../previews/imagination-beast-worlds-direct-chain.gif)

- 预览文件：[`imagination-beast-worlds-direct-chain.gif`](../previews/imagination-beast-worlds-direct-chain.gif)（`15,949,387` 字节，每场景稳态停留 12 帧 / 1.0 秒）
- **播放顺序**：原始石廊 `0%`（想象之兽净体）→ 固定星夜开场 `T1 33% / T2 66% / T3 100%`（星夜之兽）→ `starry_night → inkwash → collage → picasso → aero (v6) → maximalist → ascii → starry_night` 完整无中转闭环，同步鲸体由内而外变身与乱码退格打字铭牌。
- 解码回读 8 格审计拼板（`[0, 25, 50, 75, 101, 126, 151, 176]` 抽帧）：`build/imagination-beast-actions/worlds-preview/worlds_gif_decoded_audit.png`（标题、帧计数与中文字体零截断、零重叠、零花屏）。

---

## 三、设计与技术实现（Design & Specs）

### 1. 固定 3 回合星夜走廊开场 ＋ T3 后零中转直连轮换

- [`StarryNightImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/StarryNightImaginationForm.cs) 恢复 `IsOpeningForm => true`。
- [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs) 在 `GenerateMoveStateMachine()` 中优先解析 `explicitOpeningForm`（测试钉选 `_forcedOpeningFormIdForTest` 或声明 `IsOpeningForm` 的星夜形态）：常规战斗跳过随机开场路由器，直接以 `BRUSH_SWEEP_MOVE → REWRITE_SURGE_MOVE → STAR_TAIL_SLAM_MOVE` 完成经典 3 回合石廊→星夜渐进涂绘（`0% → 33% → 66% → 100%`）。
- T3 结束后进入 `OpeningCompleteRouterId`，立即调用 [`ImaginationFormRotationBag.cs`](../../STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs)（`RunRng.MonsterAi` 确定性洗牌）：第 1 轮随机直连遍历其余 6 大满画幅独立世界各 1 次（绝不经梵高中转），第 2 轮起遍历全 7 世界各 1 次且跨轮边界零连抽。

### 2. 鲸体着色器去波纹净绘（`imagination_beast_doodle.gdshader`）

- 移除全 7 形态的 `compute_*_duv` UV 周期扭曲（改为恒定 `vec2(0.0)`）并消除 `fragment()` 内冗余二次 `texture()` 采样。
- 清除全部稳态滚动波纹光泽条纹：`starry_night`/原态（`raw_wave`/`gouache_step`）、`collage`（斜向 `glint`）、`picasso`（`facet_wave`）、`inkwash`（水纹 `sheen_wave`）、`aero`（`caustic_ridge`/`curve_wave`）、`maximalist`（双路 `sheen_a/b` 与 `facet_wave`）、`ascii`（`neural_pulse`/`beam_bar`）。
- 完整保留 `apply_yiq_hue(rgb, hue_h)` 色相兼容、`style_tint` 环境光适配、出招瞬间 `surge > 0.001` 的柔和局部非波纹提亮，以及 `morph_active` 期间全套 6 风格由内而外形态切换波纹。

### 3. Frutiger Aero `v6` 画风融合与全七场景 60 FPS 动效精修

- **Frutiger Aero `v6`**：双参考图风格融合将 `v5` 全套标志性 Frutiger Aero 景物融入老版 `v2` 柔和无黑线 2D 手绘海玻璃笔触，[`pack_imagination_worlds.py`](../../tools/ImaginationBeastRig/pack_imagination_worlds.py) 保持上半部 100% 等比零压扁，仅轻调下半部镜面水域至 `y = 0.542`（`floor_med = 126.7`）。
- **全七场景着色器与剧场舞台 60 FPS 动效（0 新增 Uniform · 0 `_Draw()` 堆分配）**：

| 场景 | 着色器精修（`journey_corridor_lighting` / `journey_sky_backdrop`） | 剧场舞台与环境层精修（`*TheatreStage` / `NJourneyCorridorBackground`） |
| :--- | :--- | :--- |
| **01 · `starry_night`** | 6 盏提灯按独立相位 `i·1.9` 分别呼吸烛光；近墙油画地面金光反射微波；窗外天空四大主月/主星同心油画晕环脉动 + 蓝色漩涡切向脊光 + 地平线青碧雾光；修复 `pow` 负底保护 | 6 盏 `LanternGlow_*` 升级为独立多谐波油灯摇曳（透明度 `0.78..1.16` + 缩放 `0.94..1.08`）；保留窗后 `NightOnlyStarGlints` 微弱星光 (`0.35`) |
| **02 · `collage`** | `eff_hor` 校准 `0.530 → 0.562`；7 FPS 顶锚钟摆微摆；暗碳背景 7 FPS 复古星图针孔闪烁 + 剧院脚灯缓扫；日食环射线、月牙金箔光与黄铜齿轮高光扫掠 | 3 枚 7 FPS 咬合反转黄铜齿轮、1 枚左悬浑天仪、2 枚顶挂飞蛾/挂饰钟摆、2 条剪纸云带；`FlutterScrap` 避开 Boss 剪影；`NCollageDustMoteLayer` 限高 `y ≤ 0.53` |
| **03 · `picasso`** | 移除破坏画作三角块的合成 `8.5` 网格硬切，改用画作自色彩平面量化呼吸 + 月牙径向棱镜光束；地中海 9 FPS 水粉月光短划；右侧柏树轻摆；修复亚麻画布纹路 | `_wallHost` 新增 3 只 9 FPS 立体主义飞鸽；月牙双色棱镜光束 + 4 条炭笔金线透视草图；`FloatFacet` 避让 Boss；尘埃棱片限高 `y ≤ 0.50`（零堆分配） |
| **04 · `inkwash`** | 修复 `is_cinnabar` 掩码泄漏 63.5% 宣纸天空的 bug 并新增朱砂落日日冕；左侧飞瀑 60 FPS 双相流水与瀑底云雾；孤舟保护校准至 `(0.247,0.681)`；前景芦苇与松冠微摆 | `_wallHost` 新增 3 只 60 FPS 红顶丹顶鹤 + 朱砂日圆相淡晕；云海雾带下移至 `y = 0.468..0.552` 改用青黛底色＋宣纸顶缘；孤舟椭圆墨圈涟漪；屏蔽错误加法灰白尘埃 |
| **05 · `aero` (`v6`)** | 修复关键 `gl_compatibility` UB `pow(负值, 2.0)` 及 `atan(0,0)`；收紧 `is_aqua_orb`；新增左侧瀑布 60 FPS 竖向流水与喷雾；跃水海豚尾移出水波扭曲；肥皂泡旋转菲涅尔彩虹边缘 | 修复热路径每帧 16 次 `DrawFourPointStar` 数组分配 bug（预分配 `_starQuadBuf` / `_hexBuf`）；4 条高光玻璃热带鱼高空巡游；6 条气泡道绕开 Boss；六边形散景限 `x < 0.52` |
| **06 · `maximalist`** | 修复 `is_star` 矩形框 64.8% 泄漏到木质护墙板的 bug（严格限定 `y < 0.412` 拱龛）；地平线升级为贴合真实半圆踢脚线的曲线 `0.555 + 0.28·dx²`；玫瑰彩窗 16 瓣旋转透光 | 4 只八字翩跹宝石彩蝶（避开 Boss）；玫瑰彩窗 3 层反转细金星盘弧与 12 刻度；2 道羽化体积神光斜洒大理石圆环玫瑰投影（零堆分配）；星空拱龛 14 星点 + 金流星；金尘限 `y ≤ 0.58` |
| **07 · `ascii`** | 塔楼代码雨排除戴森环左尖端，戴森扫光排除塔楼与山脊；戴森核心校准至 `(0.637,0.259)` 内外环反转；塔楼状态条均衡扫描；满画幅地板改用纯电子青/翠绿＋中轴金脊 | 24 列代码雨按左右主机塔楼加权并挖空 Boss/戴森核心；12 枚反转戴森字符遥测节点；地板数据包改用真灭点公式 `(0.19 + fy·1.28)/0.82` 严丝合缝贴合轨道并在 `y = 0.67..0.76` 淡出保护血条 |

- **全量公共修复（`NJourneyCorridorBackground.cs`）**：`UpdateActorLighting` 改传衰减后的 `corridorBeamScale`（满画幅世界不再让角色采样旧 4 拱石窗虚影）；全 36 个满画幅精灵与 Boss 剪影 `x ∈ [0.52, 0.85], y ∈ [0.22, 0.60]` 保持 **0 重叠**。

---

## 四、衍生物与验收矩阵（Derivatives & Verification）

### 1. 六大世界 `32:15` 等比裁切与安全线布局审计板（含新版 `Aero v6`）

![六大世界 32:15 布局与 4P 安全线审计板](../previews/imagination-beast-worlds-layout-audit.png)

- 预览副本：[`imagination-beast-worlds-layout-audit.png`](../previews/imagination-beast-worlds-layout-audit.png)（`2,173,259` 字节）
- 原始母版与清单：`source_assets/imagination_beast_worlds_20261204/`（含无损原图与 [`manifest.json`](../../source_assets/imagination_beast_worlds_20261204/manifest.json)）
- 旧版 24 张走廊贴图无损备份：`source_assets/imagination_beast_legacy_corridors/`
- 辅助脚本：[`pack_imagination_worlds.py`](../../tools/ImaginationBeastRig/pack_imagination_worlds.py)、[`build_ascii_world.py`](../../tools/ImaginationBeastRig/build_ascii_world.py)、[`make_worlds_gif.py`](../../tools/ImaginationBeastRig/make_worlds_gif.py)

### 2. 自动化构建与回归验证矩阵

| 验收项 | 命令 / 范围 | 结果 |
| :--- | :--- | :---: |
| **`v114.0` 正式构建与全量门禁** | `scripts/build.ps1 -TargetVersion v114.0`（DLL + PCK + 运行时资源契约 + 源码审计 + FMOD + BaseLib 桥接 + 商人议价 + 47 类 `SavedProperty` + Harmony 2.0.13.0） | **PASS（0 警告 / 0 错误）** |
| **`v111.1` 双版本编译** | `dotnet build STS2_Things/STS2_Things.csproj -c Release /p:Sts2TargetVersion=v111.1 ...` | **PASS（0 警告 / 0 错误）** |
| **源码与 PCK 静态审计** | `python scripts/verify_project.py --pck build/v114.0/STS2_Things.pck` | **PASS** |
| **Boss 全量动作与固定开场回归** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0`（多种子全固定星夜 3 回合开场、T3 后第 1 轮 6 世界全覆盖无重复、第 2 轮全 7 世界无连抽、联机确定性、全 6 组舞台精灵契约、直连跨世界 E2E） | **PASS（0 警告 / 0 错误 / 0 着色器报错）** |
| **1080p 七世界动效与净体渲染** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0 -WorldsPreview`（177 帧，固定 `0%→33%→66%→100%` 星夜开场 + 每态 12 帧稳态动效 + 7 组直连波纹精准 `bgWaveProg = 0.446` + 4P `surge = 0`） | **PASS（0 警告 / 0 错误 / 0 着色器报错）** |
| **GIF 打包与解码实图复核** | `python tools/ImaginationBeastRig/make_worlds_gif.py` + 人工目视检查 `open_starry_00/33/66`、全 7 态净体主图、全部 4 张拼板及 `worlds_gif_decoded_audit.png` | **PASS** |

> **核验边界说明**：上述验收均基于离线 `v114.0` 构建/PCK/FMOD/Harmony 门禁、`v111.1` 双版本编译、无头 Godot 4.5.1 全量行为回归与离屏 `1920×1080` `gl_compatibility` 渲染实图核验，**尚未在 Steam 实机客户端内游玩验收**；亦未执行 Steam 创意工坊安装或发布。
