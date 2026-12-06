# 《尖塔：琐事 / STS2_Things》v3.0.0 更新汇总与史诗宣传片（1080p 60fps）交付

- **交付日期**：`2026-12-05`
- **基线范围**：`v2.0.13`（`2a77a3b9`，2026-11-29）→ `v3.0.0` 当前工作树（含 `v2.1.0` / `v2.1.1` / `v2.1.2`）
- **成品视频**：`build/trailer/sts2_things_v3_0_0_trailer_1080p60.mp4`（已由 `export_presets.cfg` 的 `build/**` 排除，不进入 PCK）
- **完整更新日志草稿**：[release-3.0.0.md](../releases/release-3.0.0.md)
- **可复现脚本**：`scripts/build_v3_0_0_trailer_audio.py`、`scripts/build_v3_0_0_trailer.py`

---

## 一、成品（Finished Artifacts）

![v3.0.0 标题揭幕实解码 1080p 静帧](../previews/v3-trailer-hero-title.png)

![九幕 16 格全片实解码总览](../previews/v3-trailer-showcase-16grid.png)

![药水专属画面实解码 1080p（多列阵列 + STS2 原生 hover_tip 效果框）](../previews/v3-trailer-hero-potions.png)

![原版 STS2 卡牌框组装巡礼实解码 1080p](../previews/v3-trailer-hero-cards.png)

![系统重塑与性能优化实解码 1080p（原生 hover_tip 九宫格 + 6 区域金叉道锁印）](../previews/v3-trailer-hero-systems.png)

### 成品技术规格（`ffprobe` / `EBUR128` 实测）

| 项目 | 实测值 |
| --- | --- |
| 文件路径 | `build/trailer/sts2_things_v3_0_0_trailer_1080p60.mp4` |
| 文件大小 / SHA-256 | `173,650,634 B`（**`165.61 MiB`**）· `508AE3B265A7557DA9998B3A5693FCA21501EFDEF20F0910F411E08F17E647FE` |
| 容器与流式优化 | MP4 `+faststart`（`ftyp@0 → moov@32 → free@177188 → mdat@177196`） |
| 视频编码 | H.264 `High@L4.2` · `1920×1080`（16:9 全画幅）· `yuv420p` · `CRF 15` / `preset medium` / `aq-mode=3` · **`11.25 Mbps`** |
| 帧率与精确帧数 | 严格 **`60.000 fps`**（`60/1`）· **`7,200` 帧** · **`120.000000s`** |
| 色彩元数据 | 完整显式 **`bt709 / bt709 / bt709`** · `tv` range |
| 音频编码与同步 | AAC-LC · `48,000 Hz` · 立体声 `2ch` · **`318.6 kbps`** · **`120.000000s`**（**`0.000000s` 音画漂移**） |
| 响度与真峰值（成片解码实测） | **`-14.9 LUFS-I`** · **`LRA 7.6 LU`**（`-20.0 → -12.4 LUFS`）· **True Peak `-1.9 dBTP`**（两遍 `linear` 模式 `loudnorm`，零动态压扁、零削波） |
| 首尾淡入淡出 | `frame_0`: `max=0, mean=0.000` · `frame_7199`: `max=0, mean=0.000`（纯黑归零） |

### 核心产出品清单

| 产物 | 路径 | 说明 |
| --- | --- | --- |
| 成品宣传片 | `build/trailer/sts2_things_v3_0_0_trailer_1080p60.mp4` | `165.61 MiB`，1080p60 BT.709 成片 |
| 音频母带（24-bit WAV） | `build/trailer/v3_trailer_audio_master.wav` | `32.96 MiB`，48 kHz 立体声线性 `loudnorm` 母带 |
| 音频混音脚本 | `scripts/build_v3_0_0_trailer_audio.py` | 102.0 BPM 逐拍对齐混音 + 两遍 `loudnorm` |
| 视频合成脚本 | `scripts/build_v3_0_0_trailer.py` | OpenCV + NumPy + Pillow → FFmpeg `rgb24` 管道（支持 `--preview-keyframes`） |
| 完整更新日志草稿 | `docs/releases/release-3.0.0.md` | 核验后的全量 `v2.0.13 → v3.0.0` 中英文更新汇总 |

---

## 二、设计（Design & Specs）

### 1. 全面复用原版《杀戮尖塔 2》素材资产（`STS2-V111/`）
- **官方字体**：`SourceHanSerifSC-Bold.otf`、`SourceHanSerifSC-Medium.otf`、`kreon_bold.ttf`、`kreon_regular.ttf`、`spectral_bold.ttf`。
- **原生 UI 框与横幅**：
  - `images/ui/hover_tip.png`（真 Godot `NinePatchRect` 九宫格，保留 `hover_tip.tscn` 原生 `#EFC851` 标题金、`#86D6F8` 蓝字与 `(3,2)` 投影）用于**药水效果框、全片左下角字幕条、想象之兽 8 态实时角标、系统 KPI 卡片与终幕总览条**；
  - `images/ui/reward_screen/reward_banner.png` 拱形羊皮纸横幅用于各专题页眉；
  - `images/ui/reward_screen/reward_panel.png` 缺角石板面板用于第三章双线地图右侧说明卡；
  - `images/packed/inspect_relic_screen/relic_inspect_frame.png` 拆解为**无拉伸原生四角 + 原生中点双菱形 + 细金线**（`make_filigree_border`），框定标题、双 Boss 徽章卡、药水选中框、手牌折磨视窗与终幕；
  - `images/ui/sts2_logo_static.png` 官方 `Slay the SPIRE II` 徽标与模组双 Boss 地图白墨图标（熔金渐变着色）；
  - `images/rooms/merchant_room/shop_rug.png` 透视贴地作为药水坠落专属舞台地毯。
- **原生卡牌模板（`images/atlases/ui_atlas_{0,1}.png`）**：真实拼装 `card_frame_{attack,skill,power,quest}_s`、`card_portrait_border_*_s`、`card_banner`、`card_portrait_border_plaque_s` 与各职业能量球，按 HSV 着色器规则还原静默/故障/铁甲/事件/任务/衍生牌色板。
- **原生 VFX 与音效**：`images/vfx/globby_spark.png`、`light.png` 驱动漂浮金尘、药水落地火花涟漪与聚光光晕；混入 `promo_v2/assets/audio/sfx/` 原版提取音效（`logo_echo`、`map_open`、`relic_heavy`、`bell_tingsha`、`gold_1`/`gold_many`、`epoch_click`、`ui_hover`、`relic_magical`、`card_stack`/`card_slide`、`timeline_open_epoch`/`timeline_slide`/`timeline_unlock`、`enchant_shimmer`）。

### 2. 九幕逐拍分镜表（`102.0 BPM`，`1` 小节 = `2.35294s`，严格锚定 `abyssal_inkmaw_boss_master.wav` 实测重拍）

| 幕次 | 时段（s） | 时长 | 核心画面（零 GIF 抖动，全取无损原始帧 / 1080p60 MP4） | 标志性转场与音效 |
| :---: | :---: | :---: | --- | --- |
| **I. 序章·微光** | `0.00–10.50` | 10.5s | 断廊悬空云海台 MP4 → 海滨候车站 v2 MP4（真 60fps 全员 5 人无 UI） | `depths_a1_explore` 独奏木管 + `HeartBeat_1` + `origin_fogmog_summon` 推升 |
| **II. 标题揭幕** | `10.50–15.20` | 4.7s | `Slay the SPIRE II` + 《尖塔：琐事 v3.0.0 · 征程》熔金主标 + 双 Boss 金徽 | Bar 6 重拍 + `cauldron_gong` + `toss_impact` + `logo_echo` + 变形星芒闪光 |
| **III. 双线征程** | `15.20–25.79` | 10.6s | `journey_map_full_scroll.png` (`1490×3227`) 纵向漫游 + 海滨铁道完整→破损 `1080p` | `map_open` + 水平高速铁道划像 |
| **IV. 走廊与书库** | `25.79–37.58` | 11.8s | 彩窗残翼、越框肖像画、怀表、纵火者、衔日食影兽、错印活字偶、瓦库之余孽 | 逐小节硬切 + 棱镜/墨染/织纹音效 |
| **V. 铁道激战与旧章** | `37.58–53.78` | 16.2s | 司闸鬼、检票员/餐车侍者/煤烟海鸥、燃煤胃炉、铁帆海盗船、茂林倒悬三部曲 | 铁道划像 + `bilge_mine` / `train_car_wreck` + 阻尼震屏 |
| **VI. 想象之兽** | `53.78–75.18` | 21.4s | 徽章揭幕 → `wf_0000..0155` 八大艺术世界径向波 → **6 叶光学快门切《现实之兽》** → 解构/字符化/燃蚀手牌三连 | `61.08s` ASCII RGB CRT 故障；`64.84s` `-8.5 dB` 音乐瞬压 + 快门咔嚓 + 冷色 35mm 纪录片调色 |
| **VII. 日·月·明** | `75.18–88.73` | 13.6s | 徽章揭幕 → `#A0003 月` 漫灌怒潮 → `#A0002 日` 烈阳 → **`未竟之作 #A???? 明`** 钻石环与日全食 | 4 连重拍（`0.073/0.074/0.055/0.066` 峰值）+ 白金钻石环光斑 |
| **VIII-A. 药水专场** | `88.73–95.18` | **6.45s** | 商人地毯舞台：`商契半价酿` 中央重力坠落+挤压弹跳+火花环 → 28 瓶波浪雨瀑布掉落 → `10+10+9` 多列阵列 → 下方原生 `hover_tip.png` 依次展示 3 瓶 `[gold]/[blue]` 词条 | `relic_heavy` + `bell_tingsha` + 立体声波浪叮当 + `ui_hover` |
| **VIII-B/C. 遗物与卡牌** | `95.18–99.33` | 4.15s | 23 件全新事件遗物（带金线角花）→ 12 张 **真·原版框拼装卡牌** 横移巡礼 | `relic_magical` + `card_stack` / `card_slide` |
| **VIII-D. 事件闪切** | `99.33–102.76` | **3.43s** | **16 张实装 `3440×1616` 事件原画纯图极速闪切**（加速曲线 `0.25s → 0.18s`/张，无对话文字墙） | `timeline_open_epoch` + `timeline_slide` |
| **VIII-E. 系统优化** | `102.76–106.26` | 3.50s | 6 张原生 `hover_tip` KPI 卡片 + 全 6 区域金叉道干笔锁印条 | `timeline_unlock` 错拍弹入 |
| **IX. 终幕与落版** | `106.26–120.00` | 13.7s | 《大梦初醒》89 帧倒叙交响 → 日月解缚破晓 `1080p` → 暖金过曝切云海双金徽落版 + `116.21s` 尾声重音点亮规格条 | 自然乐队收束 + `cauldron_gong` 尾韵 + `enchant_shimmer` + S-curve 纯黑淡出 |

### 3. 严格口径核验（Zero Unshipped Claims）
1. **事件原画**：100% 读取运行时 `images/events/*.png`（**未**引用 `source_assets/event_lora_training/full_repaint_20261204/` 中尚未合入的 62 张暂存重绘），未宣称「73 张全量重绘已实装」。
2. **配乐来源**：全程使用已实装 Act 1/2 曲目（`music/depths/depths_a1_explore.wav` 与 `abyssal_inkmaw_boss_master.wav` 完整自然尾音母带），未宣称第三章 Boss 专属配乐已实装。
3. **三阶段 Boss 名称**：严格使用实装定名 **`未竟之作 #A???? 明 / Unfinished #A????: Solunar`**（非旧文档 `曀`）。
4. **Boss 血量二次复核**：已直接核对 C# 源码（`ThingsImaginationBeast.cs:195` `650/690`、`ThingsMoonCelestial.cs:97` `200/212`、`ThingsSunCelestial.cs:92` `300/313`、`ThingsEclipseCelestial.cs:72` `400/414`）。
5. **发布状态**：`v3.0.0` 当前仅完成本地统一包打包，尚未推送 Steam / GitHub / R2。

---

## 三、衍生物（Derivatives & Intermediate Assets）

![药水专场 6 节点物理坠落、挤压弹跳与波浪雨时序分解](../previews/v3-trailer-potion-progression.png)

- **中间音频与母带**：
  - `build/trailer/v3_trailer_audio_raw_f32.wav`（48 kHz 立体声 float32 混音总线，峰值 `-6.06 dBFS`、L/R 相关系数 `+0.334`、单声道折算差 `-1.76 dB`）
  - `build/trailer/v3_trailer_audio_master.wav`（48 kHz 24-bit PCM 线性 `loudnorm` 终混母带，`32.96 MiB`）
- **无损复用脚本与关键帧质检**：
  - `scripts/build_v3_0_0_trailer_audio.py`
  - `scripts/build_v3_0_0_trailer.py`（`--preview-keyframes` 两轮 48 帧 + 4 张 1080p 预审）
- **QA 预审发现并修复的 5 项缺陷**：
  1. `kreon_bold.ttf` 渲染 `F2 反馈` 导致中文缺字方块 → 拆分为 `F2` + 标题 `暂停栏一键问题反馈`；
  2. `reward_banner.png` 中央上拱导致文字偏低 → 上移至 `top_y + 0.14 * banner_h`；
  3. 原版卡牌 `card_banner` 标题略低及类型铭牌偏青 → 上移居中并将铭牌去饱和还原浅石色；
  4. 中文行首出现孤立逗号/句号 → 为 `draw_rich_sts_text` 补齐中文避头点禁则（kinsoku）；
  5. `relic_inspect_frame.png` 宽幅九宫格拉伸中点双菱形 → 改写 `make_filigree_border` 保持原生四角与双菱形零畸变。

---

## 四、动画渲染 GIF（实解码导出与复核）

### 1. 药水专属画面实况循环 GIF（`854×480 @ 18fps` · `6.45s` · `116` 帧 · `9.79 MiB`）
完整展示单瓶坠落弹跳 → 28 瓶波浪形瀑布掉落 → `10+10+9` 多列整齐排列 → 下方原生 `hover_tip.png` 框切换 3 瓶药水词条：

![药水坠落波浪雨与原生效果框实时循环 GIF](../previews/v3-trailer-potion-drop-preview.gif)

### 2. 全片八拍高光混剪循环 GIF（`768×432 @ 15fps` · `8.00s` · `120` 帧 · `14.80 MiB`）
串切标题揭幕、双线地图、铁帆海盗船、想象之兽八大世界、现实之兽快门、未竟之作明、药水波浪雨与终幕落版：

![v3.0.0 宣传片八拍高光循环 GIF](../previews/v3-trailer-highlights-preview.gif)

---

## 五、验证记录

- **元数据与流完整性**：`ffprobe` 全项断言 `PASS`（`1920×1080`、`yuv420p`、`60/1`、`7200` 帧、`bt709`×3、`48000 Hz` 立体声、`120.000000s` 音画零漂移、`moov` 位于 `mdat` 之前）。
- **声学听审与响度核验**：实听 4 段过渡片段（冷开场→标题重击、ASCII→现实快门、终幕→尾声重音、成片解码 AAC 药水坠落波浪雨），`EBUR128` 终测 `-14.9 LUFS` / `LRA 7.6 LU` / `-1.9 dBTP`。
- **视觉实解码核验**：直接从最终编码 `.mp4` 抽取 16 格全片总览、4 张 1080p 原图、6 格药水分解板，并对两份 `.gif` 执行逐帧解码拼板复核（清晰度、中文字形、配色、排版全绿）。
- **打包隔离**：`sts2_things_v3_0_0_trailer_1080p60.mp4` 位于 `build/trailer/`，已命中 `export_presets.cfg` `exclude_filter` 的 `build/**`；未修改任何游戏 C# 代码、`dist/v3.0.0/` 包体、Steam `mods/` 或个人存档。
