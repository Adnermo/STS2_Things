# 第三幕「征程」海滨候车站火堆休整室精致打磨与氛围动效交付

> 日期：2026-12-04（鸡煲披风布料物理、篝火热浪折射、骨妹全头鬼火、猎手压暗与背景细节精修版）  
> 目标场景：`ThingsJourney`（第三幕「征程」）专属火堆休整室 `res://scenes/rest_site/things_journey_rest_site.tscn`  
> 支持版本：`v0.114.0`（主目标）与 `v0.111.1`（双版本同步编译，未改模组版本号、未覆盖 Steam `mods/`）

---

## 一、成品（Finished Artifacts）

### 1.1 空场点火/熄火、5 人全景、原生 UI 安全区、月夜熄火态与 21:9 超宽屏实测
![海滨候车站火堆休整室全景与熄火/超宽屏对照](../previews/journey-rest-site-hero-showcase.png)

### 1.2 鸡煲布料风摆披风、骨妹全头鬼火、篝火热浪折射、压暗猎手与背景微细节特写
![氛围动效、鸡煲披风与骨妹全头鬼火特写](../previews/journey-rest-site-vfx-details.png)

### 1.3 全 5 位单人界面、4 人同职业重复席位、4:3 与 8 人扩展联机实测
![单人、多人重复、4:3 与 8 人扩展实测总览](../previews/journey-rest-site-solo-and-party.png)

### 1.4 核心源码与运行时产物清单

| 类型 | 路径 | 职责说明 |
| --- | --- | --- |
| 休整室场景 | `scenes/rest_site/things_journey_rest_site.tscn` | 32:15 露天海滨候车站底图、暮色反光与潮线星芒海面层、云星海鸟海雾大气层、臂板翠青信号灯、远岸海角灯塔、双层接地影、同步呼吸火盆/长椅受光层、黄铜护边与右侧铁轨暖光反光、篝火上方空气热浪折射层（`BrazierHeatHaze`）、袅袅炊烟、挂灯飞蛾与悬崖草丛萤火虫（`CliffFireflies`） |
| 布局与动效挂钩 | `STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs` | 鸡煲启用专属多谐波布料披风风摆（`cape_wind_strength = 1.05`）并锁定刚性金属身躯；骨妹鬼火放大至完整包覆整个头部且严格叠于 `ActorSprite` **上方**；静默猎手压暗（`Color(0.78, 0.81, 0.87)`）自然融入 3 号石柱雨棚阴影；全 5 层背景及 `%RestSiteLighting` 全部动效统一联控 `lights_out` 与 4.0s 预览时钟 |
| 角色布料风摆与受光着色器 | `shaders/backgrounds/journey_rest_site_actor.gdshader` | 新增鸡煲专属 2D 布料行波模拟：严格排除青铜刚体（`u < 0.562, v > 0.46`），自肩部向末端三条破布条传播 4.0s 阵风抬升 + 2/3/4 阶错相行波、弧长守恒回缩（零右边界裁切）及随波移动的布褶明暗高光阴影 |
| 篝火热浪空气折射着色器（新增） | `shaders/backgrounds/journey_rest_site_heat_haze.gdshader` | 基于 `hint_screen_texture` 的倾斜上升热气流折射层（位于 `%RestSiteLighting`，`z_index = 1`），严格在四边内归零（零矩形边缘），令火盆上方青石板与储君底座下缘随热气自然微微晃动，熄火自动消失 |
| 大气云星、海鸟与海雾着色器 | `shaders/backgrounds/journey_rest_site_atmosphere.gdshader` | 纯解析 4.0s 无缝循环：顶部暮云缓移、左上夜空 7 枚初星微闪、远方暮空 2 只低对比远景海鸟缓翼滑翔（熄火入夜淡出）、轻柔海雾带及信号灯下方海雾翠青泛光 |
| 信号灯与远岸灯塔着色器 | `shaders/backgrounds/journey_rest_site_beacon.gdshader` | 光学透镜核心 + 柔雾光晕 + 细长雾中横耀，驱动铁道臂板翠青信号灯（`SemaphoreSignalLamp`）与远方海角暖金灯塔（`DistantSeaBeacon`） |
| 火光同步呼吸着色器 | `shaders/backgrounds/journey_rest_site_lit_flicker.gdshader` | 4.0s 同步火光脉动，驱动 `StationHearthLitOverlay` 与 `StationBenchLitOverlay` 随篝火跳动自然明暗呼应 |
| 候车站底图动效与暮色调色 | `shaders/backgrounds/journey_rest_site_bg_grade.gdshader` | 栏杆后三簇暗影野草按精确 UV 随风轻摆、高空电线杆间暗色架空电线微幅垂弧风摆、两盏悬挂煤油灯灯芯暖光微颤与熄火冷靛月夜调色 |
| 海面涌浪、暮色倒影与湿沙微光 | `shaders/backgrounds/journey_rest_site_sea.gdshader` | 纯解析无接缝海涌与白沫冲岸、远海上部暮色琥珀/月光天光倒影，以及随浪潮起伏闪烁的湿沙滩潮线微光 |
| 幽蓝鬼火与光池着色器 | `shaders/backgrounds/journey_rest_site_soulfire.gdshader`、`journey_rest_site_firelight.gdshader` | 1:1 复刻原版 `res://shaders/vfx/vfx_stepped_shader_fire_dark.tres`（`OuterColor = (0.17, 0.6127, 1.0)`、`InnerColor = (0.0, 0.0373, 0.08)`、`InnerColorStep = (0.52, 0.92)`、双噪声相乘斑驳黑核青焰 + 顶部离散电蓝火滴、零底部霓虹硬圈），并叠加自下而上从透明渐深的颅顶柔化（`base_fade_bot -> base_fade_top`），让骨妹白骨清晰可见且平滑燃入深蓝鬼火；零硬边径向火光服务站台地砖、黄铜护边（`CurbFireSheen`）、右侧铁轨火光反光（`RailFireGlint`）与雨棚挂灯 |
| 原生 Godot 探针 | `tools/JourneyRestSiteProbe/DepthsProbeNode.cs` | 覆盖全部 9 枚着色器、篝火热浪层 `BrazierHeatHaze`、骨妹鬼火图层顺序（`NecroSoulFire.GetIndex() > ActorSprite.GetIndex()`），全量 **532 项断言**通过 |

---

## 二、设计（Design & Specs）

### 2.1 本轮核心精修对照

| 项目 | 精修目标 | 落地实现与效果核验 |
| --- | --- | --- |
| **鸡煲披风自然风摆** | 摆脱整图僵硬平晃，做出精致布料感 | 在 `journey_rest_site_actor.gdshader` 启用鸡煲专属布料物理：机械青铜头/躯干/腿完全稳固；肩部至尾部三条破布条沿 `s` 传播 4s 阵风抬升 + 2×/3×/4× 错相行波（上下布条相位错开各自翻卷）、带弧长守恒微缩（零裁边）与随波滚动的布褶受光高光/折痕阴影 |
| **骨妹与奥斯提原版级鬼火重制** | 对标原版 `necrobinder_rest_site.tscn` 鬼火质感，从头往上透明渐深而非死板遮盖 | 直接挂载 `SlayTheSpire2.pck` 实机渲染并解包原版 `vfx_stepped_shader_fire_dark.tres`，1:1 复刻双噪声相乘斑驳黑核钴蓝/天蓝火焰、顶部离散火滴与无底边硬圈效果；在 `ActorSprite` 上方精准居中补偿 `necro_fire_shape.png`（`Offset.X = -24`）并加入平滑由下至上透明渐深渐变（`baseFadeBot = 0.83 -> baseFadeTop = 0.54`），骨妹下部头骨清晰透出、向上渐深汇入修长原版蓝焰；奥斯提断腕鬼火同步升级为原版斑驳黑蓝质感 |
| **篝火上方画面热浪变形** | 火焰上方空气因高温产生细腻折射晃动 | 新增 `BrazierHeatHaze`（`hint_screen_texture`，`z_index = 1`），沿微向右上方斜升的柔和热羽包络驱动多频上涌对流波（最大 ~4–5px 微妙折射）与极淡暖空气反光，同时折射青石地砖与储君底座下缘，四边无缝羽化、熄火即停 |
| **静默猎手明度压暗** | 贴合 3 号石柱雨棚阴影，避免亮绿跳出 | 为猎手 `ActorSprite` 叠加 `Color(0.78, 0.81, 0.87)` 暮色冷影压暗并保留右缘灯笼暖边光，与储君、战士、鸡煲整体明度统一 |
| **背景氛围小细节扩充** | 在克制不杂乱前提下增加海滨铁路暮色生命力 | 新增远方暮空双海鸟缓翼滑翔、信号灯下方海雾翠青泛光、悬崖野草萤火虫（熄火常明）、架空电线微风垂弧晃动、右侧铁轨内缘篝火暖反光与湿沙滩潮线浪闪微光 |
| **附带解除编译阻塞** | 并行会话在 `STS2_Things/Events/ThingsWeightlessScale.cs:99` 遗留 1 处 `CS1503` | 最小 1 行显式数组类型修复（零行为改动），确保双版本 0 警告 / 0 错误编译 |

---

## 三、衍生物（Derivatives & Intermediate Assets）

![32:15 露天底图、海面遮罩与全 8 件手绘资产透明通道核验](../previews/journey-rest-site-derivatives.png)

- **全部 9 枚运行期 GLSL 着色器（`shaders/backgrounds/`）**：
  - `journey_rest_site_actor.gdshader`、`journey_rest_site_atmosphere.gdshader`、`journey_rest_site_beacon.gdshader`、`journey_rest_site_bg_grade.gdshader`、`journey_rest_site_firelight.gdshader`、`journey_rest_site_heat_haze.gdshader`、`journey_rest_site_lit_flicker.gdshader`、`journey_rest_site_sea.gdshader`、`journey_rest_site_soulfire.gdshader`。
- **静态原画与烘焙图**：保持已验收的 `journey_rest_site_bg.png`（`2048×960`）、`journey_rest_site_ocean_mask.png`、道具及角色贴图构图完全稳定。

---

## 四、动画渲染 GIF（Mandatory GIF Rendering）

![第三幕「征程」海滨候车站 60 帧实机循环动图（4.0s @ 15fps）](../previews/journey-rest-site-coastal-station.gif)

- **编码规格**：由 Godot 4.5.1 Vulkan 原生探针导出的 60 帧全周期序列（`t = 0.00s .. 3.93s`，`4.0s @ 15fps`，`960×540`），经 FFmpeg 两趟 `palettegen / paletteuse (sierra2_4a)` 编码为 `docs/previews/journey-rest-site-coastal-station.gif`（`10.75 MiB`）。
- **解码复核结果**：已将最终 `.gif` 解码回 `build/journey-rest-site/gif_decoded_audit.png` 逐帧抽查第 `0 / 15 / 30 / 59` 帧并放大核验鸡煲披风波峰/波谷对照、骨妹原版渐深鬼火与奥斯提双鬼火——确认骨妹头骨清晰透出并向上渐深燃出原版斑驳黑核青蓝火舌、鸡煲披风随海风翻卷波动而身躯稳固、篝火上方热浪细腻折射无方框边缘、全场景 4.0s 无缝循环且无压缩坏块。

---

## 五、构建与验证记录

| 检查项 | 结果 | 产物 / 摘要 |
| --- | --- | --- |
| `scripts/build.ps1 -TargetVersion v114.0` | **PASS（0 警告 / 0 错误）** | `STS2_Things.dll` (`AC6D5072...`, `5,794,304 B`) / `STS2_Things.pck` (`61A1C361...`, `781,865,180 B`)；源审计 PASS、FMOD 审计 PASS、PCK 运行时资产合同 PASS、SavedProperty 缓存合同 PASS（47 types）、Harmony 目标探针 PASS（`2.0.13.0`） |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck ...` | **PASS（0 警告 / 0 错误）** | `STS2_Things.dll` (`F714969E...`, `5,747,200 B`) / 复用同哈希 `STS2_Things.pck` (`61A1C361...`)；源审计 PASS、Harmony 目标探针 PASS（`2.0.13.0`） |
| `scripts/test-journey-rest-site.ps1 -TargetVersion v114.0` | **PASS（532 项断言）** | 原生 Godot 4.5.1 Vulkan（RTX 5070）离屏渲染全部 15 组实景 + 60 帧无缝动画序列，涵盖鸡煲布料风摆、热浪折射层与骨妹鬼火图层回归断言；全部静态图、帧差热力图与解码 GIF 均已逐图视觉核验 |
| 实机游玩 / 真实多机联机 | **未执行** | 本轮完成双版本编译、PCK 挂载、Harmony 探针与 Godot 4.5.1 离屏 Vulkan 渲染及解码动图验收；未修改模组版本号，未覆盖 Steam `mods/` 或个人存档 |
