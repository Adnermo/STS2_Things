# 第三幕「征程」长廊《断廊悬空云海台》纯氛围视频（1080p 60fps 全程版）交付

> 日期：2026-12-05  
> 目标场景：`ThingsJourney`（第三幕「征程」）长廊线专属火堆休整室《断廊悬空云海台》`res://scenes/rest_site/things_journey_corridor_rest_site.tscn`  
> 成品视频：`build/journey-rest-site/journey_corridor_rest_site_clouds_ambient_1080p60.mp4`（`1920×1080` · `60fps` · `3分33.65秒` / `213.650s` · `171.21 MiB`）

---

## 一、成品（Finished Artifacts）

### 1.1 编码实解码 1080p 主画面（全员 5 人齐聚 · 无 UI · 全程暮色玫瑰霞光云海 `Dusk`）
![断廊悬空云海台 1080p60 纯氛围视频实解码全景](../previews/journey-corridor-ambient-video-hero.png)

### 1.2 四象限细节近景审核（7 层环面玫瑰云海 / 斑驳暗核幽蓝鬼火 / 储君围炉与彩窗丁达尔光柱 / 远塔微光与星空）
![断廊悬空云海台四象限近景复核](../previews/journey-corridor-ambient-video-details.png)

### 1.3 完整 3分33秒 六节点时序与头尾淡入淡出解码复核
![断廊悬空云海台 213.65 秒六节点解码复核总览](../previews/journey-corridor-ambient-video-showcase.png)

### 1.4 核心产物与可复现脚本清单

| 类型 | 路径 | 说明 |
| --- | --- | --- |
| 最终云海氛围视频 | `build/journey-rest-site/journey_corridor_rest_site_clouds_ambient_1080p60.mp4` | 基于 `23:45` 最新 v8 正式 `STS2_Things.{dll,pck}` 纯原生渲染；`1920×1080` 16:9、`60fps`（12,819 帧）、H.264 High@L4.2 BT.709 `CRF 15`（6.39 Mbps）+ 320kbps AAC 立体声、精准 `213.650s` 音画零漂移、`+faststart`（`171.21 MiB`） |
| 通用双路线渲染脚本 | `scripts/render-journey-rest-site-video.ps1` | 新增 `-Scene ('station','corridor')` 与 `-CorridorMood ('daylight','dusk','starry')` 参数，一键直出铁路线或长廊线 1080p60 氛围视频 |
| 原生 Godot 导出器 | `tools/JourneyRestSiteProbe/DepthsProbeNode.cs` | 扩展 `ExportAmbientVideoAsync` 支持 `THINGS_REST_VIDEO_SCENE=corridor` 与 `THINGS_REST_VIDEO_MOOD`，含全套 v8 连续环面云海与 5 位角色断言校验 |
| 预览静态与动图 | `docs/previews/journey-corridor-ambient-video-{hero,details,showcase}.png`、`journey-corridor-ambient-video-preview.gif` | 均由最终 H.264 MP4 实解码生成 |

---

## 二、设计（Design & Specs）

### 2.1 画面与引擎实机渲染规格
- **场景与天色**：第三幕「征程」长廊线《断廊悬空云海台》（v8 终稿），全程保持 **暮色玫瑰霞光（`Dusk`）** 点灯态与 **全员 5 位长廊专属姿态**（断崖故障机器人、站立烤火亡灵契约师+奥斯蒂、围炉石座储君+赤陶小侍从、盘腿铁甲战士、贴靠 3 号柱静默猎手），纯画面无任何游戏 UI。
- **全量 v8 实机自然与建筑动效**：
  - 7 层前后叠压 `C∞` 纯连续环面水粉积云海（`BANK_VEL` `5.0 → 43.7 px/s`，全程 213 秒永不卡顿、永不原地溶解），环绕远景倾斜尖塔与残破引水渠，云隙漫游掠崖薄雾；
  - 故障机器人青绿披风多谐波布料物理、骨妹原版斑驳暗核幽蓝鬼火与颅骨基底渐隐（`skull_fade`）、篝火热浪折射（`BrazierHeatHaze`）、炉烟与上升火星；
  - 彩绘尖拱窗斜射暮色丁达尔光柱与四色彩窗地面焦散（`CorridorLightShaftsOverlay`）、壁龛星盘黄铜反光、高空蓝金挂旗微摆、近/远壁灯暖光与漂浮尘粒、远塔暖色信标与暮色微烁繁星/滑翔远鸟。
- **连续锁步 60fps 渲染与影院级收尾**：前置 **300 帧（5.0s）** 全粒子预热，`--fixed-fps 60` 严格锁步 `12,819` 帧（`lastDt = 0.01667s`）零转换直推 FFmpeg BT.709 `CRF 15` 暗部抗色带编码；片头 `2.4s` Smoothstep 柔和开启，片尾 `5.0s` 柔滑淡入黑幕，精准贴合原曲结尾吉他和弦的自然 5 秒混响衰减（`-50 dB → -92 dB`）。

### 2.2 全程原曲配乐规格（《陽だまりにて和む猫》）
- **曲目**：Falcom Sound Team J.D.K.《陽だまりにて和む猫》（*英雄伝説 空の軌跡 FC Evolution OST*）
- **母带处理**：**全程无删减、无压限、无改音色**，原曲峰值 `-1.63 dBFS`（RMS `-19.22 dBFS`）自带充裕动态余量，仅在末尾补齐 `2.3 ms` 数字静音以精准对齐 60fps 整数帧边界（`213.650000s = 12,819` 帧），24-bit PCM 无损送入 FFmpeg 压制 `320 kbps` AAC 立体声。

---

## 三、衍生物（Derivatives & Intermediate Assets）

- **通用渲染脚本与探针**：`scripts/render-journey-rest-site-video.ps1`、`tools/JourneyRestSiteProbe/DepthsProbeNode.cs`。
- **实解码审核预览图**：`docs/previews/journey-corridor-ambient-video-hero.png`、`docs/previews/journey-corridor-ambient-video-details.png`、`docs/previews/journey-corridor-ambient-video-showcase.png`。

---

## 四、动画渲染 GIF（Mandatory GIF Rendering）

![断廊悬空云海台纯氛围视频实解码 90 帧动图预览（6.0s @ 15fps）](../previews/journey-corridor-ambient-video-preview.gif)

- **规格与解码复核**：从最终成品 MP4 中段（`t = 132.0s .. 138.0s`）双趟调色板导出 `960×540`、`15fps`、90 帧（`6.0s`）实解码预览动图，已抽检第 `0 / 22 / 45 / 67` 帧核验云海连续平缓推进、鸡煲披风波浪、双鬼火、热浪折射与光柱尘粒，零坏块与暗部色带。

---

## 五、验证记录

| 检查项 | 结果 | 关键数据 |
| --- | --- | --- |
| `JourneyRestSiteProbe` 编译（对齐 `23:45` v8 `STS2_Things.dll`） | **PASS（0 警告 / 0 错误）** | 纯官方构建包直连，含完整 `corridor` v8 断言集 |
| 2 秒 1080p60 暮色云海烟雾验证 | **PASS（179 项断言）** | 实测 `lastDt = 0.01667s`，实图复核 5 人姿态、云海与光影全绿 |
| 213.65 秒全程 1080p60 成品渲染 | **PASS（12,878 项断言）** | RTX 5070 Vulkan 实机连续渲染 `12,819` 帧（耗时 `316.3s`，平均 `41.2fps`），`engineTime = 213.667s` |
| `ffprobe` 容器与音画同步校验 | **PASS** | 视频 `1920×1080 60fps yuv420p bt709/bt709/bt709` `6.39 Mbps` `213.650000s`；音频 `AAC LC 44.1kHz stereo 320kbps` `213.650000s`；`171.21 MiB` |
| 实解码关键帧与 GIF 视觉复核 | **PASS** | 全景图、四象限近景图、六节点淡入淡出图与 4 帧 GIF 解码核验全绿 |
