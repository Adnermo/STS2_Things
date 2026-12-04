# 第三幕「征程」海滨候车站纯氛围视频（1080p 60fps · v2）交付

> 日期：2026-12-04（`03:15` 全量精修重渲 v2）  
> 目标场景：`ThingsJourney`（第三幕「征程」）专属海滨候车站火堆休整室 `res://scenes/rest_site/things_journey_rest_site.tscn`  
> 最新成品视频：`build/journey-rest-site/journey_rest_site_coastal_ambient_1080p60_v2.mp4`（`1920×1080` · `60fps` · `94.000s` · `89.60 MiB`）

---

## 一、成品（Finished Artifacts）

### 1.1 v2 编码实解码 1080p 主画面（全员 5 人齐聚 · 无 UI · 全量 `03:15` 最新特效）
![第三幕征程海滨候车站 1080p60 纯氛围视频 v2 高潮定格](../previews/journey-rest-site-ambient-video-hero.png)

### 1.2 v2 新增细节近景核验（斑驳幽蓝鬼火+颅骨渐隐 / 鸡煲披风波浪+热浪折射 / 远海海鸟+信号灯绿雾 / 湿沙波光）
![v2 新增氛围与着色器精修四象限细节复核](../previews/journey-rest-site-ambient-video-v2-details.png)

### 1.3 完整 94 秒情绪曲线六节点解码复核
![94 秒纯氛围视频六节点解码复核总览](../previews/journey-rest-site-ambient-video-showcase.png)

### 1.4 核心产物与可复现脚本清单

| 类型 | 路径 | 说明 |
| --- | --- | --- |
| 最新成品视频（v2） | `build/journey-rest-site/journey_rest_site_coastal_ambient_1080p60_v2.mp4` | 基于 `03:15` 正式 `STS2_Things.{dll,pck}` 纯原生渲染；`1920×1080` 16:9、`60fps`（5,640 帧）、H.264 High@L4.2 BT.709 `CRF 15`（7.67 Mbps）+ 320kbps AAC 立体声、精准 `94.000s` 音画零漂移、`+faststart`（`89.60 MiB`） |
| 历史对照版（v1） | `build/journey-rest-site/journey_rest_site_coastal_ambient_1080p60.mp4` | `01:34` 版本保留供前后画质对比（`85.46 MiB`） |
| 一键视频渲染脚本 | `scripts/render-journey-rest-site-video.ps1` | 调用 Godot 4.5.1 Vulkan `--fixed-fps 60` 锁步实机渲染并直连管道至 FFmpeg，默认直读正式 `STS2_Things.{dll,pck}`（也保留 `-UseLiveSceneOverride` 供未打包迭代预览） |
| 原生 Godot 视频导出器 | `tools/JourneyRestSiteProbe/DepthsProbeNode.cs` | 新增 `THINGS_REST_VIDEO_OUT` 导出分支与全量 `02:27–03:15` 新着色器断言（`BrazierHeatHaze`、`distant_seabird`、`cape_wind_strength`、`skull_fade`、`wet_glint_col`、`cat_sway`） |
| 预览静态与动图 | `docs/previews/journey-rest-site-ambient-video-{hero,showcase,v2-details}.png`、`journey-rest-site-ambient-video-preview.gif` | 均由 `v2` 最终编码 MP4 实解码生成 |

---

## 二、设计（Design & Specs）

### 2.1 v2 纳入的全部 `02:27–03:15` 实机精修亮点
- **零覆写纯官方打包件渲染**：直接使用刚于 `03:12:45` / `03:15:19` 完成构建的 `build/v114.0/STS2_Things.pck` 与 `STS2_Things.dll`，彻底移除早期临时覆写逻辑。
- **篝火热浪折射（`BrazierHeatHaze` / `journey_rest_site_heat_haze.gdshader`）**：基于 `hint_screen_texture` 在火盆上方生成随海风微倾的多频对流热浪折射与暖气微光。
- **故障机器人披风布料物理（`journey_rest_site_actor.gdshader`）**：为青绿色披风加入多谐波海风行波、弧长守恒防裁切回缩与动态布料褶皱高光/阴影。
- **原版质感斑驳幽蓝鬼火 + 颅骨基底渐隐（`journey_rest_site_soulfire.gdshader` & `JourneyRestSiteLayoutPatch.cs` `03:11`）**：复刻原版 `vfx_stepped_shader_fire_dark.tres` 双噪声相乘暗核斑驳与碎焰滴落，并在颅骨下部实现柔顺半透明雾化过渡（`skull_fade`），使骨妹颅骨自然透出。
- **远海暮色滑翔海鸟与信号灯海雾绿晕（`journey_rest_site_atmosphere.gdshader`）**：左上暮色海平面新增两只舒缓扇翼滑翔海鸟剪影，铁道臂板信号灯在海雾中散发出细腻翡翠绿晕。
- **湿沙海岸波光与电线风摆（`sea.gdshader` / `bg_grade.gdshader`）**：浪潮拍岸处新增湿沙退潮反光闪烁（`wet_glint_col`），高空电线随海风轻柔悬垂摆动（`cat_sway`）。
- **连续 60fps 无循环接缝 + 电影 S 曲线头尾淡入淡出**：前置 240 帧（4.0s）粒子预热、`--fixed-fps 60` 锁步 5,640 帧直推 FFmpeg BT.709 `CRF 15` 暗部抗色带编码，片头 `2.4s` / 片尾 `3.8s` 柔和淡入淡出。

### 2.2 音乐精剪结构（《風を待った日》 · 70.00 BPM 精准拍点母带）
| 视频时间轴 | 对应原曲区间 | 音乐段落与听感体验 |
| --- | --- | --- |
| `00:00.00 – 00:14.05` | `00:00.00 – 00:14.05`（Bar 0–3） | 完整 4 小节独奏钢琴前奏，配合画面 2.4s 柔和淡入建立海滨黄昏车站氛围 |
| `00:14.05 – 00:27.74` | `00:55.19 – 01:08.88`（Bar 16–19） | 45ms 等功率跨拍无缝直入弦乐铺垫与闪耀高音钢琴，`00:23` 即抵达原曲 **`1:04` 高潮起步与镲片推升** |
| `00:27.74 – 00:55.17` | `01:08.88 – 01:36.31`（Bar 20–27） | 鼓点与温暖贝斯正式落拍 |
| `00:55.17 – 01:22.60` | `01:36.31 – 02:03.75`（Bar 28–35） | **完整高音弦乐华彩大高潮** |
| `01:22.60 – 01:34.00` | `02:58.60 – 03:10.00`（Bar 52–尾声） | 利用 Bar 36 ↔ Bar 52 **`0.99692` 逐采样锁相波形** 30ms 无痕直切原曲官方尾奏自然混响淡出（峰值 `-1.00 dBFS`） |

---

## 三、衍生物（Derivatives & Intermediate Assets）

- **编码与渲染管线**：`scripts/render-journey-rest-site-video.ps1`、`tools/JourneyRestSiteProbe/DepthsProbeNode.cs`。
- **实解码审核预览图**：`docs/previews/journey-rest-site-ambient-video-hero.png`、`docs/previews/journey-rest-site-ambient-video-v2-details.png`、`docs/previews/journey-rest-site-ambient-video-showcase.png`。

---

## 四、动画渲染 GIF（Mandatory GIF Rendering）

![第三幕征程海滨候车站氛围视频 v2 实解码 60 帧动图预览（4.0s @ 15fps）](../previews/journey-rest-site-ambient-video-preview.gif)

- **规格与解码复核**：从 `v2` 成品 MP4 高潮段（`t = 56.0s .. 60.0s`）双趟调色板导出 `960×540`、`15fps`、60 帧预览动图（`10.77 MiB`）；抽解码第 `0 / 15 / 30 / 45` 帧实图复核：骨妹斑驳暗核幽蓝鬼火与颅骨透显自然、鸡煲披风波浪起伏、远海海鸟与信号灯绿雾、篝火热浪折射、湿沙波光均清晰稳定，零坏块与暗部色带。

---

## 五、验证记录

| 检查项 | 结果 | 关键数据 |
| --- | --- | --- |
| `JourneyRestSiteProbe` 编译（对齐 `03:15` `STS2_Things.dll`） | **PASS（0 警告 / 0 错误）** | 纯官方构建产物直连，移除全部旧覆写补丁 |
| 94 秒 v2 完整 1080p60 成品渲染 | **PASS（5,697 项断言）** | RTX 5070 Vulkan 实机渲染 `5,640` 帧（耗时 `155.0s`，平均 `38.0fps`），`engineTime = 94.017s`，`lastDt = 0.01667s` |
| `ffprobe` 容器与音画同步校验 | **PASS** | 视频 `1920×1080 60fps yuv420p bt709/bt709/bt709` `7.67 Mbps` `94.000000s`；音频 `AAC LC 44.1kHz stereo 320kbps` `94.000000s`；`89.60 MiB` |
| 实解码近景与 GIF 视觉复核 | **PASS** | 全景图、四象限细节近景图、六节点情绪图与 4 帧 GIF 解码审核全绿 |
