# 第三幕「征程」长廊火堆休整室《断廊悬空云海台》端到端交付

> 日期：2026-12-04（v5 精修版） · 所属章节：Act 3 `ThingsJourney`（征程） · 路线归属：长廊线（与铁路线《海滨候车站》双路线自动分流）

## 1. 成品总览

为第三幕「征程」长廊路线打造专属火堆休整室 **`res://scenes/rest_site/things_journey_corridor_rest_site.tscn`**（《断廊悬空云海台 / The Broken Sky-Bridge Overlook》），与既有铁路线《海滨候车站》（`things_journey_rest_site.tscn`）形成“**铁轨线贴海而行，长廊线踏云而行**”的双路线对称意象：

- **100% 实机原版画风与体态对齐**：仅参考从 `SlayTheSpire2.pck` 实机渲染的官方 `*_rest_site.tscn` 角色/背景与 `creature_visuals/*.tscn` 站立模型（严格禁用卡图参考板），采用**完全无黑描边（lineless）、大色块粗笔触、细节极简**的哑光水粉风。
- **v5 四项定向精修（对应玩家反馈：`鸡煲身材不对，储君透视不对，猎人没靠东西，椅子去掉`）**：
  1. **彻底移除石长椅（`椅子去掉`）**：从 `things_journey_corridor_rest_site.tscn` 删除 `CorridorBench` 及其 3 枚阴影/火光节点（`load_steps=42`），删除 `JourneyRestSiteLayoutPatch.cs` 死代码与 `images/rooms/journey_corridor_rest_site/corridor_bench*.png(.import)`，探针 `DepthsProbeNode.cs` 断言 `CorridorBench == null`，右侧蓝板岩地面完全敞亮。
  2. **故障机器人身材重制（`鸡煲身材不对`）**：提取官方 `combat_defect.png` 站立骨骼实机渲染重新生成并烘焙 `char_defect.png`（`684×610`），精准还原原版**矮壮宽肩、圆鼓暗板岩背甲、极短外八双腿、宽大三鳍脚掌、长圆锥黄铜前臂与三趾爪、三瓣平顶后脑与整洁短颈缆**的 3/4 背向站姿；重新标定披风着色器 UV（`cape_start_u = 0.57`, `cape_body_u0 = 0.728`, `cape_body_u1 = 0.758`, `cape_cowl_v0 = 0.426`, `cape_cowl_v1 = 0.366`），保证右外展黄铜臂与三趾爪 `0` 像素卷曲，仅 3 股青蓝破披风随风飘动。
  3. **储君王座低俯角透视校正（`储君透视不对`）**：在 `build_journey_corridor_rest_site_assets.py` 新增可复现的 `flatten_regent_corridor_perspective()`，分离熟睡赤陶小侍从（保持零拉伸、独立修补石座衔接切口并顺平 `-6°` 贴合地面），对王座执行预乘 Alpha 零均值垂直列错切，将原先约 `~38°` 陡峭等距菱形底座压平至与长廊 `~15°` 一点透视地板砖缝一致（前底约 `+12°`、右侧底约 `-12°`），同时保持全部垂直石棱绝对笔直、四角星面具 `100%` 零畸变（`char_regent.png`，`386×655`）。
  4. **静默猎手贴靠 3 号石柱与垂直壁面 AO（`猎人没靠东西`）**：移至 3 号柱实心阴面石灰岩折墙前（`(1570, 718)`，完全避开浑天仪壁龛且在 `4:3` 内完整可见），绕站立右脚底中点施加 **`-6.5°` 倾角**使左肩紧抵 3 号柱石棱（`x = 1522`）、后屈左赤足稳踩石柱底座；新增程序化 `AddSilentPillarContactAo()`（`PillarContactAo` + `PillarFootContactAo`），阴影左侧在 `x = 1522` 石棱处以 2–3px 柔边截断，不渗入左侧受光浑天仪石面。
- **保留已验收角色**：
  - **亡灵契约师 & 奥斯蒂（骨妹）**：站立于篝火左侧伸手烤火（`char_necrobinder.png`，`295×600`），头顶挂接严格位于 `ActorSprite` 之上的原版 `vfx_stepped_shader_fire_dark` 透明渐深暗核幽蓝鬼火，方块骨骼风奥斯蒂伴随左后方并自带腕口蓝焰。
  - **铁甲战士**：盘腿平坐于篝火右侧开阔蓝板岩地面（`char_ironclad.png`，`500×560`）。
- **双路线自动切换 & 确定性三时段天空**：`JourneyCorridorRestSitePatch` 复用 `JourneyRailwayPlan.IsRailStation(coord) && coord.row >= plan.StartRow` 自动分流，`NJourneyCorridorBackground.PickDeterministicMood()` 同源哈希切换 **`Daylight` / `Dusk` / `StarryNight`**，并联动 `Lights-Out` 熄火与壁灯冷却。
- **无缝真超宽幅底图（`2520×960`，2.625:1 等比）**：保留 `1376×768` 主画布居中不动，左右各 `320px` 白边扩图无缝拼接（`dx=0, dy=0`，MAE `2.89–2.93 / 255`，40px 余弦羽化），完整覆盖 `16:9`、`21:9` 与 `4:3` 且零镜像。

> **生图配额透明说明**：本轮完成新鸡煲 `defect_back_view_standing_1796368697176.jpg` 后，生图模型于 `2026-12-04 15:18:11 +08:00` 触发 `HTTP 429 RESOURCE_EXHAUSTED`（预计约 **`17:10 +08:00`** 重置）。因此储君与猎手本轮采用上述可复现低俯角透视校正与石柱贴靠/壁面 AO 方案落地；若配额恢复后仍希望针对储君或猎手重绘全新立绘，可随时重跑。

### 预览组图

![三时段天空与熄灯对比](../previews/journey-corridor-rest-site-moods.png)

![五位英雄实机 Vulkan 近景特写](../previews/journey-corridor-rest-site-hero-showcase.png)

![原生 UI 安全区、重复角色与多画幅构图](../previews/journey-corridor-rest-site-solo-and-party.png)

![60 帧动效热力图与官方原版火堆画风对照](../previews/journey-corridor-rest-site-vfx-and-style.png)

## 2. 设计与工程实现

### 2.1 着色器与 `4.0s` 无缝循环动效

全部动态着色器统一使用 `OMEGA = 1.5707963268`（`TAU / 4.0s`）与 `time_sec` 确定性覆写（`< 0` 回落实时 `TIME`）：

| 着色器 | 职责 | 关键约束 |
| --- | --- | --- |
| `shaders/backgrounds/journey_corridor_rest_bg_grade.gdshader` | 双面靛蓝旗帜底摆微风、两盏挂灯烛火微闪、浑天仪黄铜微光、三时段石廊调色、熄火壁灯冷却 | 旗帜色相掩码（`b - r`）锁定石灰岩立柱 |
| `shaders/backgrounds/journey_corridor_rest_sky.gdshader` | 三时段天空重调色、周期平铺 FBM 滚动云海、星空眨眼与弯月光晕、远景飞鸟、两扇尖拱彩窗背光 | 三通道遮罩 `journey_corridor_rest_site_sky_mask.png`（`R=天空 / G=云海 / B=彩窗`）；`fragment()` 无提前 `return` |
| `shaders/backgrounds/journey_corridor_rest_lightshafts.gdshader` | 哥特彩窗体积丁达尔光束、廊下微雾脉动、地面四色彩窗焦散光斑 | `blend_add` 叠加，随三时段与 `lights_out` 缩放 |
| `shaders/backgrounds/journey_rest_site_actor.gdshader` | 角色呼吸/微风、方向性火光轮廓边与反光、故障机器人多谐波披风布料物理 | 参数化 `cape_*` 制服（默认保留海滨候车站行为零回归） |
| 复用着色器 | `journey_rest_site_soulfire.gdshader`、`journey_rest_site_heat_haze.gdshader`（`z_index=1`）、`journey_rest_site_firelight.gdshader`、`journey_rest_site_lit_flicker.gdshader`、`journey_rest_site_beacon.gdshader` | 复用既有原生着色器 |

### 2.2 代码与资产改动清单

- **新增** `STS2_Things/Hooks/JourneyCorridorRestSitePatch.cs`：`ActModel.CreateRestSiteBackground` Harmony Prefix 双路线分流、纯函数 `ShouldUseCorridorRestSite`、`PickDeterministicCorridorMood`、`CreateCorridorRestSiteBackground`、`ApplyCorridorSkyMood`。
- **更新** `STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs`：
  - 支持 `ThingsJourneyRestSite` 与 `ThingsJourneyCorridorRestSite`；
  - 更新 `CorridorDefectSlots`（`684×610` 矮壮背向鸡煲、宽脚底投影 `ShadowRadiusX=78, ShadowOffsetX=-36`）及零黄铜形变披风 UV（`cape_start_u=0.57, cape_body_u0=0.728, cape_body_u1=0.758, cape_cowl_v0=0.426, cape_cowl_v1=0.366`）；
  - 更新 `CorridorSilentSlots`（主位 `(1570, 718)` 贴靠 3 号柱、复数 2 号位 `(1322, 610)` 贴靠 2 号柱，绕脚底 `-6.5°` 倾角 + 程序化 `AddSilentPillarContactAo` 垂直石棱截断 AO）；
  - 更新 `CorridorRegentSlots` 低俯角宽扁底影（`88×20`），清理已移除的 `CorridorBench` 死引用。
- **更新** `scenes/rest_site/things_journey_corridor_rest_site.tscn`：完整场景树与 `%RestSiteLighting` 契约，移除全部长椅节点与 `ext_resource`（`load_steps=42`）。
- **更新** `tools/JourneyRestSiteBuilder/build_journey_corridor_rest_site_assets.py`：新增 `flatten_regent_corridor_perspective()`（分离无拉伸小侍从 + 修补石座接缝），停止输出并自动清理废弃的 `corridor_bench*.png(.import)`，同步刷新 `manifest.json`。
- **更新** `tools/JourneyRestSiteProbe/DepthsProbeNode.cs`：断言 `CorridorBench == null`，保留全部海滨候车站回归 + 长廊 19 机位 + 60 帧循环导出。

### 2.3 构建与验证记录

| 目标版本 | 文件 | 大小（Bytes） | SHA-256 | 结果 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,088,192` | `61B04429A14F0BC49375306292C0A92205D6F58B6E6ED948454784B4C7D656AE` | 0 警告 / 0 错误，Harmony 探针 PASS |
| `v114.0` | `build/v114.0/STS2_Things.json` | `298` | `3CC39D1DC189EA53E4B3188439D1F0C930924ABF506FF13377D11E27D382B52C` | 有效 |
| `v114.0` | `build/v114.0/STS2_Things.pck` | `795,014,752` | `8FB7228CA681457CD91290941BBC949AF123D9CFC9035A8B77986030A2BD7A47` | PCK 运行时契约 PASS |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,041,600` | `F55A5B1A354C4F1C05379251A144D153E8A2CBDF97CBD416D83D1AA27D6FD0DD` | 0 警告 / 0 错误，Harmony 探针 PASS |
| `v111.1` | `build/v111.1/STS2_Things.json` | `298` | `8F8F9A1604A262C504979D281C3FA3E9472808EAF1F82CEDE187661C5C733854` | 有效 |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `795,014,752` | `8FB7228CA681457CD91290941BBC949AF123D9CFC9035A8B77986030A2BD7A47` | 复用同份 PCK |

- **原生 Godot 4.5.1 Vulkan 离屏探针**（RTX 5070 Forward+，`scripts/test-journey-rest-site.ps1 -TargetVersion v114.0`）：**`PASS (1192 assertions)`**，全程 **0 条 `SHADER ERROR` / `version_get_shader`**，同时实机截屏复核海滨候车站零退化（`journey_5p_all_lit.png`）。
- **60 帧动效差分审计（1920×1080 无损 PNG）**：
  - 首尾闭环 `wrap_mae(f0, f59) = 0.842`（对比中帧 `mid_mae(f0, f30) = 1.208`）
  - 动态区：`necro_soulfire = 13.36`、`hearth_fire_haze = 8.83`、`defect_cape_tails = 6.63`、`cloud_sea_left = 2.72`
  - 刚性金属与静态区：`defect_right_arm_claw = 0.46`（仅微弱呼吸与背景云）、`defect_brass_legs = 0.29`、`static_books_corner = 0.00`
- **已知微小备注**：8 人扩展队列（`corridor_8p_extended.png`）中同时存在储君与第 2 位重复猎手时，2 号猎手（`(1322, 610)` 靠 2 号柱）位于储君高背王座后方仅露出鹿角头骨，后续如需优化可微调至 4 号柱侧或 1 号柱侧（单人/标准 4P/5P 无影响）。
- **验证边界（如实说明）**：已完成双版本编译、PCK 挂载契约、Harmony 目标探针、纯函数路由/三时段哈希测试、Godot 4.5.1 Vulkan 离屏全机位渲染及编码 GIF 回读帧像素审计；未改动版本号、Steam `mods/` 目录与个人存档，亦未启动真实 Steam 交互对局或多机网络联机实玩。

## 3. 衍生物与源素材清单

- **运行时素材**（`images/rooms/journey_corridor_rest_site/`）：
  - `journey_corridor_rest_site_bg.png`（`2520×960`）、`journey_corridor_rest_site_sky_mask.png`（`2520×960`）
  - `corridor_hearth.png`（`528×360`）、`corridor_hearth_lit_glow.png`（`corridor_bench*.png` 已移除）
  - `char_ironclad.png`（`500×560`）、`char_silent.png`（`218×620`）、`char_defect.png`（`684×610`）、`char_necrobinder.png`（`295×600`）、`char_osty.png`（`340×295`）、`char_regent.png`（`386×655`）
- **可追溯源素材与归档**（`source_assets/backgrounds/journey_corridor_rest_site/`）：
  - `manifest.json`、最终采用原图（`bg_corridor_skybridge_raw.png`、`bg_corridor_outpaint_{left,right}_raw.png`、`char_*_raw.png`、`prop_corridor_hearth_raw.png`）
  - 历史废弃草稿隔离归档于 `_rejected_v1_too_detailed/`、`_previous_v2_poses/`、`_previous_v3_poses/`、`_previous_v4_poses/`（不打入运行时 PCK）
- **预览产物**（`docs/previews/`）：
  - `journey-corridor-rest-site-skybridge.gif`（`960×540`，60 帧，15 fps，4.0s，`9,730,743 B`）
  - `journey-corridor-rest-site-moods.png`、`journey-corridor-rest-site-hero-showcase.png`、`journey-corridor-rest-site-solo-and-party.png`、`journey-corridor-rest-site-vfx-and-style.png`

## 4. 动画渲染 GIF

编码参数：FFmpeg 9.1 2-pass `palettegen=max_colors=256:stats_mode=diff` + `paletteuse=dither=sierra2_4a`，`960×540 @ 15 fps`，60 帧（`4.00s` 无缝无限循环），已执行实际解码帧 `[0, 12, 24, 36, 48, 59]` 像素与视觉审计（`Decoded f0_vs_f59_mae = 2.03`，`f0_vs_f24_mae = 2.65`，无色带、无闪烁、无残影）。

![断廊悬空云海台 60 帧无缝循环实机预览](../previews/journey-corridor-rest-site-skybridge.gif)
