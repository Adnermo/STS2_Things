# 《如何制作一个有「原版风味」的杀戮尖塔 2 模组？》三分区实操教程视频交付（2026-12-10）

> 面向 B 站 / 模组社区创作者的 **「卡面 · 事件图 · 遗物（含药水）」三分区可抄作业教程视频**，完整汇总自《尖塔：琐事（`STS2_Things`）》三条实战管线沉淀，全片以 **`1920×1080 @ 60fps BT.709`** 制作并同步输出 **成品带旁白版**、**无旁白纯配乐版**（可直接拖入剪辑软件换真人配音）、无损 BGM/SFX 分轨、字幕 `.srt` 与完整逐字口播稿。本任务未触碰游戏 C#、PCK、Steam `mods/` 或任何历史宣传片产物。

---

## 1. 成品

### 主视频与配套文件清单

| 产物 | 路径 | 规格 / 校验 | SHA-256（前 12 位） |
| --- | --- | --- | --- |
| **成品教程主视频（带解说 + 闪避配乐）** | [`tutorial_vanilla_mod_art/output/sts2_vanilla_mod_art_tutorial_1080p60.mp4`](../../../tutorial_vanilla_mod_art/output/sts2_vanilla_mod_art_tutorial_1080p60.mp4) | `124.03 MiB` · `1920×1080@60/1` · `26,070` 帧 (`7:14.5`) · `BT.709 (tv)` · `AAC 320 kbps / 48 kHz` · `AV_DRIFT = 0.000000s` · `moov@32` · 后 AAC 响度 **`-16.00 LUFS` / `TP = -1.90 dBFS`**（纯 `linear` 母带） | `6C175CF33832` |
| **无旁白纯配乐版（真人配音替换专用）** | [`tutorial_vanilla_mod_art/output/sts2_vanilla_mod_art_tutorial_bgm_only_1080p60.mp4`](../../../tutorial_vanilla_mod_art/output/sts2_vanilla_mod_art_tutorial_bgm_only_1080p60.mp4) | `124.01 MiB` · 同画质 `26,070` 帧 · 仅含版权安全三乐章原创配乐 + STS2 原生 UI 音效 · `AV_DRIFT = 0.000000s` · `moov@32` | `93A6A173C676` |
| **无损纯配乐 + 音效分轨（24-bit WAV）** | [`tutorial_vanilla_mod_art/audio/bgm_sfx_only.wav`](../../../tutorial_vanilla_mod_art/audio/bgm_sfx_only.wav) | `48 kHz / 24-bit PCM` 立体声，与主视频严格同长 (`434.500s`) | — |
| **时间轴字幕文件** | [`tutorial_vanilla_mod_art/output/subtitles.srt`](../../../tutorial_vanilla_mod_art/output/subtitles.srt) | 逐拍帧对齐中文字幕，可直接导入 B 站或剪辑软件 | — |
| **完整逐字配音脚本** | [`tutorial_vanilla_mod_art/output/narration_script.md`](../../../tutorial_vanilla_mod_art/output/narration_script.md) | 全 5 章 29 拍完整文案 + 精准时间戳（方便真人重录） | — |
| **校验清单** | [`tutorial_vanilla_mod_art/output/manifest_tutorial.json`](../../../tutorial_vanilla_mod_art/output/manifest_tutorial.json) | 全 5 章分帧计数、`ffprobe` / `ebur128` 实测数据与 SHA-256 | — |

### B 站章节分 P 时间戳（可直接粘贴至简介）

```text
00:00 开场盲测 & 为什么要拆成三大美术分区
00:42 分区一 · 卡面生图：Anima v1.0 LoRA 配方 × Nano Banana 四段骨架（附能力图标）
02:33 分区二 · 事件图生图：自研 20B Qwen-Image-2512 v4 LoRA × Nano Banana 三板斧
04:48 分区三 · 遗物与药水：揭秘引擎 10px 描边合同 + 去边原版板 + Nano Banana（附药水 v6 彩蛋）
06:34 一图抄作业总表 · 四句核心心法 & 开源计划
```

---

## 2. 设计

### 视频结构与视觉工程

```mermaid
flowchart LR
    C1["Ch1 开场总览 00:00"] --> C2["Ch2 卡面分区 00:42"]
    C2 --> C3["Ch3 事件图分区 02:33"]
    C3 --> C4["Ch4 遗物与药水分区 04:48"]
    C4 --> C5["Ch5 一图抄作业与实景片尾 06:34"]
```

- **开场即给干货框架（`00:00–00:41.88`）**：`0.5` 秒原版 vs 模组盲测三联 + 底栏 `52px` 遗物混排开场 → 全屏金线拭擦（机械雀 / 珊瑚罗盘 / 星海吧台 / 药水 4 组早废稿 vs 终稿）→ 亮明 **「卡面 / 事件图 / 遗物（含药水）」** 三大独立分区总览与每区双轨方案。
- **全片统一视觉语言**：延续 STS2 暗金编辑部动效体系（`tutorial_vanilla_mod_art/tools/studio_kit.py`），包含 8 张高 DPI Chromium/Playwright 渲染的可暂停截图抄作业提示词卡、3× 光学放大镜、发光古金双图拭擦、高分长图平滑纵移（Anima 73 联全景墙 / 8 件遗物暗黑对照 / 38 瓶药水总览）以及 Ch 5 真实融入《想象之兽》`星夜.mp4` 与 `现实.mp4` 60fps 实机动态背景。
- **版权安全三乐章混音**：全部使用《尖塔：琐事》自有原创母带（Ch 1–2 `journey_corridor_explore` → Ch 3 `08_realism_master` 独奏大提琴 → Ch 4–5 `04_inkwash_master` 古筝笛韵），以 `2.6s` 等功率交叉淡化衔接，配 `STS2` 原生 UI 音效微点缀，经包络侧链压低 `-5.7 dB` 让位人声，最终以两遍纯线性 `loudnorm`（`norm=linear`）锁定 `-16.00 LUFS / TP -1.90 dBFS`。
- **首轮听觉与逐帧 QA 闭环**：
  - 首轮 TTS 试听定位 4 处连读歧义（`928` 零放大、`珊瑚罗盘`、`EMA` 读音、过拟合断句）并重写口播稿 + 提速至 `+16%`，总时长由 `9.32 min` 压缩至紧凑 `7.24 min`。
  - 首轮全 5 章 29 拍实帧巡检定位并一次性修复全部 15 处细节（清除全部 4 处缺失符号方框 `✔/✘/≥/→`、精修 Ch 1 盲测裁切与高亮框高度、升级 Ch 3 Anima 73 联全景纵移与 1080p 中文事件零截断、优化 Ch 4 右栏大字换行、修正 Ch 5 动态背景中文文件名并复验通过）。

---

## 3. 衍生物与可复用配方

### 三大分区核心参数速查（与片尾一图抄作业总表 100% 一致）

| 分区 | 开源模型首选路线 | Nano Banana 搭档方案 | 核心提示词与避坑红线 | 实机验收门禁 |
| --- | --- | --- | --- | --- |
| **01 卡面** (`1000×760`) | `Anima v1.0` + `sts2_cardart_anima_v2`（权重锁 **`0.70–0.80`**、`40 steps`、`CFG 4.0` + `4× Remacri`） | 4 张纯原版卡面 + 头手解剖切片**零文字参考板** + 四段骨架 | 写 `straight-clicked polygonal-lasso flat matte facets` + `#08060c` 深影；**禁权重 `≥0.85` / 禁动漫微调底模 / 禁 `comic ink lineart` / 禁二轮洗图**；附 `#00FFFF` 亮青底能力图标 | 焦点锁 `y=14%..88%`，`250×190` 真机手牌一眼辨识 + 查单字换行 |
| **02 事件图** (`3440×1616`) | 自研 20B **`Qwen-Image-2512 v4_lineless_core`**（原生 `1664×928`、`32 steps`、`CFG 3.0`、`mult=1.0`，盲审 `4.44 → 8.50`） | `1–2` 张同地形单幅解包原版图 + 贴题纯色前景剪影 + 余弦羽化扩图脚本 | 触发词 `sts2_polygonal_lineless, sts2_event_minimal/scenic`；**禁 `glowing` / `diorama` / `wet/PBR` / 正向 `no/without` / 四宫格 / AI 套 AI** | 右侧 `x ≥ 48.6%` 零撞字、WCAG AAA 对比度 + 1080p 中文界面实排 |
| **03 遗物 & 药水** (`256/85/80px`) | 无需训 LoRA，统一交单步生图 + 去描边参考板 + 自动打包脚本 | 先跑 `build_vanilla_icon_ref_board.py` 剥原版 `10px/8px` 黑影铺 `#181c22` 零文字板 → **Nano Banana 单步直出** | `100% LINELESS 2D matte dry-gouache` + 纯平 `#181c22` 零外黑框 + 单连通剪影 + 暗洞填底；药水加原生 **`~42°` 倾角 + 水平液面 + 2D 扁平气泡** | `_packed` `dark(<42) = 0.0%`、`--punch-dark-holes` 镂空、`52px / 60px` 顶栏 1:1 混排 |

### 独立工程目录与脚本索引

- 独立目录：[`tutorial_vanilla_mod_art/`](../../../tutorial_vanilla_mod_art/)（含 42 份自包含素材、8 张高 DPI 卡片、脚本与中间分章）
  - [`script_beats.json`](../../../tutorial_vanilla_mod_art/script_beats.json) — 5 章 29 拍口播、字幕与视觉节拍源数据
  - [`tools/synth_tts_clips.py`](../../../tutorial_vanilla_mod_art/tools/synth_tts_clips.py) / [`tools/assemble_voice_timeline.py`](../../../tutorial_vanilla_mod_art/tools/assemble_voice_timeline.py) / [`tools/mix_audio_master.py`](../../../tutorial_vanilla_mod_art/tools/mix_audio_master.py) — 配音合成、帧锁时间轴与纯线性三乐章混音管线
  - [`tools/studio_kit.py`](../../../tutorial_vanilla_mod_art/tools/studio_kit.py) / [`tools/build_svg_cards.py`](../../../tutorial_vanilla_mod_art/tools/build_svg_cards.py) / [`tools/render_tutorial_video.py`](../../../tutorial_vanilla_mod_art/tools/render_tutorial_video.py) / [`tools/mux_final_tutorial.py`](../../../tutorial_vanilla_mod_art/tools/mux_final_tutorial.py) — Playwright 高 DPI 卡片生成、5 章并行 `1080p60 BT.709` 渲染与无损终混校验

---

## 4. 动画与实帧验收

### 16-Up 实解码关键帧巡检表（覆盖全部 5 章核心画面）
![16-Up 实解码关键帧巡检](../previews/vanilla-mod-art-tutorial-contact-16up.png)

### 高光片段循环动图（实解码 MP4 → 768×432 @ 14fps）
![教程视频高光片段循环动图](../previews/vanilla-mod-art-tutorial-highlights.gif)
