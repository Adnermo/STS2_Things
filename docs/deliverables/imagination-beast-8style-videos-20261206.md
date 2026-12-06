# 第三幕「征程」Boss《想象之兽》8 画风纯净动态背景音乐视频交付

- **交付日期**：2026-12-06
- **适用版本**：`STS2_Things` `v3.0.0`（基于 `build/v114.0/STS2_Things.{dll,pck}` 实机渲染）
- **交付口径**：**8 支独立完整单曲视频** · **纯净动态背景（零英雄 / 零 Boss / 零战斗 UI）** · **未拉伸原始 Suno V6 母带（0% 变调与时间拉伸）** · **开场极简鎏金角标自动淡出（96% 纯画面）**
- **本地输出目录**：`STS2_Things/build/imagination-beast-videos/`（总计 **`2,110.06 MiB`**，总时长 **`1,239.10s`（20 分 39 秒）**，累计 **`74,346`** 帧 `1920×1080 @ 60fps`）
- **变更边界**：仅新增离屏采集探针模式与独立视频合成脚本，**未修改** `STS2_Things/STS2_Things/**` 任何游戏逻辑 C#、`dist/`、Steam `mods/`、现网工坊目录、个人存档/配置（`ThingsModConfig.Save()` 已通过 Harmony 拦截）或既有宣传片/封面产物；**未执行任何外部上传或发布**。

---

## 1. 成品（Finished Artifacts）

### 1.1 实解码总览对比（开场鎏金角标 `t = 3.50s` vs 纯画面 `t = 15.00s`）

![8 画风开场鎏金角标实解码总览](../previews/imagination-beast-8styles-contact.png)

![8 画风纯画面实解码总览](../previews/imagination-beast-8styles-clean-contact.png)

### 1.2 8 支成品 MP4 清单（`build/imagination-beast-videos/`）

所有 8 支视频统一采用 **`1920×1080 @ 60fps`、`H.264 High@L4.2 (yuv420p)`、`BT.709 (tv)`、`CRF 15 (-preset medium, aq-mode=3)`、`AAC-LC 320 kbps / 48 kHz / Stereo`、`+faststart (moov@32 < mdat)`**，逐支校验 `AV_DRIFT = 0.000000s` 与 `normalization_type == "linear"`。

| # | 文件名 | 画风名称（中 / 英） | 原始母带 | 成品时长 | 总帧数 | 体积 | 平均视频码率 | 原始响度 | 成品 AAC 响度 / TP / LRA | SHA-256（前 16 位） |
| :-: | --- | --- | --- | --: | --: | --: | --: | --: | --- | --- |
| 01 | `01_starry_night_1080p60.mp4` | **星夜之兽** / `BEAST OF STARRY NIGHT` | `01_starry_night_master.wav` (`154.68s`) | `154.933s` | `9,296` | `360.44 MiB` | `19.19 Mbps` | `-15.19 LUFS` | **`-15.00 LUFS`** / `-2.60 dBTP` / `6.6 LU` | `FA6795B21A777466` |
| 02 | `02_collage_1080p60.mp4` | **拼贴之兽** / `BEAST OF COLLAGE` | `02_collage_master.wav` (`154.00s`) | `154.250s` | `9,255` | `327.90 MiB` | `17.50 Mbps` | `-15.45 LUFS` | **`-15.00 LUFS`** / `-2.30 dBTP` / `6.7 LU` | `8884DDC1A9212F5D` |
| 03 | `03_picasso_1080p60.mp4` | **立体之兽** / `BEAST OF CUBISM` | `03_picasso_master.wav` (`154.80s`) | `155.050s` | `9,303` | `280.56 MiB` | `14.85 Mbps` | `-15.72 LUFS` | **`-15.00 LUFS`** / `-3.20 dBTP` / `4.4 LU` | `175892095392A12E` |
| 04 | `04_inkwash_1080p60.mp4` | **水墨之兽** / `BEAST OF INK WASH` | `04_inkwash_master.wav` (`154.76s`) | `155.017s` | `9,301` | `100.47 MiB` | `5.11 Mbps` | `-16.41 LUFS` | **`-15.00 LUFS`** / `-3.80 dBTP` / `5.4 LU` | `42DBFBC72E489763` |
| 05 | `05_aero_1080p60.mp4` | **千禧之兽** / `BEAST OF AERO` | `05_aero_master.wav` (`154.88s`) | `155.133s` | `9,308` | `212.82 MiB` | `11.18 Mbps` | `-15.40 LUFS` | **`-15.00 LUFS`** / `-2.10 dBTP` / `4.7 LU` | `40984740E8AB1D32` |
| 06 | `06_maximalist_1080p60.mp4` | **极繁之兽** / `BEAST OF MAXIMALISM` | `06_maximalist_master.wav` (`154.80s`) | `155.050s` | `9,303` | `89.38 MiB` | `4.50 Mbps` | `-16.20 LUFS` | **`-15.00 LUFS`** / `-3.00 dBTP` / `2.7 LU` | `E2AA10BD43340F74` |
| 07 | `07_ascii_1080p60.mp4` | **字符之兽** / `BEAST OF ASCII` | `07_ascii_master.wav` (`154.76s`) | `155.017s` | `9,301` | `299.28 MiB` | `15.86 Mbps` | `-15.01 LUFS` | **`-15.00 LUFS`** / `-4.10 dBTP` / `1.8 LU` | `A1494242BA658A61` |
| 08 | `08_realism_1080p60.mp4` | **现实之兽** / `BEAST OF REALISM` | `08_realism_master.wav` (`154.40s`) | `154.650s` | `9,279` | `439.20 MiB` | `23.49 Mbps` | `-16.75 LUFS` | **`-15.00 LUFS`** / `-3.70 dBTP` / `7.5 LU` | `AE21B0AEE003083F` |

> 完整 64 位 SHA-256、字节数、原子偏移（`ftyp/moov/free/mdat`）及循环接缝时间戳详见 `build/imagination-beast-videos/manifest_imagination_beast_videos.json`。

### 1.3 新增核心源码与脚本

| 文件 | 作用 |
| --- | --- |
| `tools/CaveGodProbe/ImaginationBg60FpsCapture.cs` | 新增 `--imagination-bg-60fps` 纯净背景 60fps 离屏直录模式（Harmony 强制桌面满画质 `IsLowPerfEnabled = false`、拦截 `ThingsModConfig.Save()`、逐画风独立 `1920×1080` `SubViewport`、`rawvideo → ffmpeg CRF 11 BT.709` 管道、完整保留 7 套 `TheatreStage` 与 `ASCII` 曲面 CRT `BackBufferCopy`） |
| `tools/CaveGodProbe/CaveGodProbeNode.cs` | 注册 `--imagination-bg-60fps` CLI 分发入口（+6 行，零影响既有探针） |
| `scripts/render-imagination-bg-60fps.ps1` | PowerShell 采集封装脚本（支持 `-Only`、`-Seconds`、`-WarmupFrames`、`-Crf`、`-SkipBuild`） |
| `scripts/build_imagination_beast_style_videos.py` | 可复现母带归一化、C¹ 余弦无缝循环拼帧、2× 超采样鎏金角标生成、BT.709 `CRF 15` 封装与 `manifest` 校验脚本（支持 `--only`、`--no-title`、`--crf`、`--preset`） |

---

## 2. 设计与验证（Design, Specs & QA）

### 2.1 实机采集管线与循环周期设计

```
Godot 4.5.1 (--fixed-fps 60, lowPerf=False)
  -> 独立 SubViewport 1920x1080 + NJourneyCorridorBackground (progress=1.0, surge=0.0)
  -> 90 帧 (1.5s) 预热 (粒子 / 惰性着色器 / TheatreStage / BackBufferCopy CRT)
  -> 1,980 帧 (33.000s) 确定性步进 (dt = 1/60s) -> raw_loops/*_raw_1080p60.mp4 (CRF 11)
  -> 首周期 raw[0..C) + C1 余弦叠化瓦片 tile[0..C) 精确对齐 48kHz 母带帧边界
  -> BT.709 yuva420p 鎏金角标叠加 (0.90s 淡入 -> 5.20s 淡出, eof_action=pass)
  -> H.264 High@L4.2 CRF 15 medium + AAC-LC 320k 48kHz +faststart
```

- **高保真确定性步进**：全部 8 态均通过 `bg.SetDeterministicTime(simTime)` + `bg._Process(dt60)` + `StepAsciiCrtRecursive(room, simTime)` 驱动，实测总采集耗时 **`383.0s`**（均速 **`41.4 fps`**，共 `15,840` 帧唯一画面），`07_ascii` 实测 `AsciiCrtIntensity = 1.00`。
- **C¹ 余弦无缝循环（零冻结帧 / 零首尾跳变）**：
  - 流畅 60fps 流体画风（`01 星夜`、`04 水墨`、`05 千禧`、`06 极繁`、`08 现实`）：`overlap = 3.0s`（`180` 帧）、`cycle = 30.0s`（`1,800` 帧）。其中 **`08 现实` 的灯塔旋转周期 `LighthousePeriod = 7.5s`，`30.0s = 4 × 7.5s` 精确整数倍相位锁定（`0.00°` 误差）**，叠化中点（`t = 31.50s`）光束零重影。
  - 定格/步进节拍画风（`02 拼贴 7fps`、`03 立体 9fps`、`07 字符 12fps`）：`overlap = 1.8s`（`108` 帧）、`cycle = 31.2s`（`1,872` 帧），避免长叠化造成剪纸与终端字符双重曝光。
  - 瓦片边界连续性实测：8 支成品在首接缝处相邻帧 MAD 为 **`0.598–1.576 / 255`（`< 0.62%`）**（`02 拼贴` 出口 `3.642` 为原生 7fps 抽帧步进）；首帧黑场均值 `0.0`，尾帧黑场均值 `0.0–1.2`。

### 2.2 极简鎏金开场角标规范

- 沿用 `v3.0.0` 宣传片与封面同款 **2× 超采样抗断笔排版**（`SourceHanSerifSC-Bold` 金属鎏金三段渐变 `#FFF5CA → #F2C860 → #C48A2A` + `spectral_bold.ttf` 大写英文副标 + 矢量四角菱形 `◆`，外描边严格绘制于纯色填充下方）。
- 局部径向黑曜石软阴影衬底经 **C² 边界归零衰减**（`x = 850` 处 `max alpha = 0`），经浅色宣纸底复核彻底消除初版矩形裁切线。
- 特殊画幅安全内收：`07_ascii` 内收至 `(x=104, y_bottom=986)` 避让曲面 CRT 玻璃边框；`08_realism` 内收至 `(x=92, y_bottom=988)` 避让 35mm 光学取景器左下角标线。
- **时间线**：视频 `0.00–0.75s` 淡入 → 角标 `0.90–1.75s` 淡入 → `1.75–5.20s` 静态停留（`3.45s`）→ `5.20–6.40s` 淡出 → **`6.40s` 至结尾（约 `148s`，占全片 `~96%`）为 100% 纯净无字动态画面** → 结尾 `2.00s` 随音乐自然残响淡出黑场。

### 2.3 声学母带与实耳听检结果

![声学母带与视频编码实测审计](../previews/imagination-beast-8styles-audio-audit.png)

- 全部 8 首采用未拉伸原始 `48 kHz` Suno V6 母带（`source_assets/music/imagination_beast/masters/01..08_*_master.wav`，均为原创无版权风险素材；原始立体声相关性 `+0.145..+0.855`）。
- 仅施加 **`12 ms` `qsin` 头部去爆音斜坡**（完整保留 `02 拼贴`、`03 立体`、`07 字符` 强起拍瞬态）与自然尾奏保护淡出（常规 `0.30s`、`03 立体` 吉他余韵 `1.00s` + `0.25s` 呼吸静音对齐 60fps 帧边界）。
- 两遍 **pure `linear` EBU R128 `loudnorm`**（目标 `-15.0 LUFS / TP <= -1.5 dBTP / LRA 11.0`）：**8/8 均为 `linear` 零动态压缩**，成品 AAC 复测全部精准锁定 **`-15.00 LUFS`**，真峰值 `-4.10` 至 `-2.10 dBTP`（距 `-1.5 dBTP` 上限保留 `0.6–2.6 dB` 安全余量）。
- **实耳听检**：从 8 支最终封装 MP4 的 AAC 音轨导出首尾拼接试听片段并逐段实听（验收完毕后已删除临时 MP3），确认 8 支曲风与画面逐一精确对应（弦乐夜曲 / 巴松手风琴发条 / 弗拉门戈尼龙吉他 / 古筝箫韵 / 水晶合成器琶音 / 巴洛克羽管键琴管风琴 / 复古 FM 芯片音 / 暴风低音大提琴）、连播响度均衡、首尾零爆音与截断。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

| 路径 | 数量 / 体积 | 说明 |
| --- | --- | --- |
| `build/imagination-beast-videos/raw_loops/*_raw_1080p60.mp4` | 8 支 / `658.04 MiB` | `33.000s`（`1,980` 帧）Godot 4.5.1 `CRF 11` 纯净背景原始循环母带（保留以便后续 `--no-title` 快速重压或制作串烧，需省空间时可安全删除） |
| `build/imagination-beast-videos/raw_loops/check_*.png` | 8 张 | 采集阶段每画风 `f=240` 无损定格检查图 |
| `build/imagination-beast-videos/title_overlays/*_title.png` | 8 张 / `~760 KB` | `1920×1080` 透明 RGBA 2× 超采样鎏金角标图 |
| `build/imagination-beast-videos/manifest_imagination_beast_videos.json` | 1 份 | 全量元数据、字节数、SHA-256、原子偏移、声学与循环接缝清单 |
| `docs/previews/imagination-beast-8styles-contact.png` | `2350×850` / `2.12 MiB` | 8 画风开场鎏金角标 `t = 3.50s` 4×2 实解码总览 |
| `docs/previews/imagination-beast-8styles-clean-contact.png` | `2350×850` / `2.11 MiB` | 8 画风无字纯画面 `t = 15.00s` 4×2 实解码总览 |
| `docs/previews/imagination-beast-8styles-audio-audit.png` | `1800×760` / `90 KB` | 响度归一化、真峰值余量与体积/码率双联审计图 |
| `docs/previews/imagination-beast-8styles-showcase.gif` | `1120×316` / `5.78 MiB` | 8 屏同步实解码循环动图（`12 fps`，`t = 10.0..13.2s` 纯画面） |
| `docs/previews/imagination-beast-highlight-2x2.gif` | `880×496` / `7.90 MiB` | 四联重点画风特写循环动图（`14 fps`，`星夜 / 千禧 / 字符 / 现实` 含角标） |

---

## 4. 动画渲染 GIF（Live Decoded Looping Previews）

> 以下 `.gif` 均由最终封装 `1080p60` MP4 经两遍 `palettegen/paletteuse`（`sierra2_4a`）实解码生成，并已抽取中间帧复核清晰度与色彩还原。

### 4.1 全 8 画风同步 4×2 纯画面动态总览（`t = 10.0..13.2s`）

![全 8 画风同步动态总览 GIF](../previews/imagination-beast-8styles-showcase.gif)

### 4.2 重点画风 2×2 特写（星夜 / 千禧 / 字符曲面 CRT / 现实灯塔，含开场鎏金角标）

![重点画风 2x2 特写 GIF](../previews/imagination-beast-highlight-2x2.gif)

---

## 复现命令

```powershell
# 1. 重录全部 8 态 33.0s 1080p60 纯净动态背景母带（可选 -Only "starry_night,realism"）
powershell -NoProfile -ExecutionPolicy Bypass -File STS2_Things\scripts\render-imagination-bg-60fps.ps1 -Seconds 33.0 -WarmupFrames 90 -Crf 11

# 2. 重新归一化母带并封装全部 8 支 MP4（如需零文字纯壁纸版可追加 --no-title）
python -u STS2_Things/scripts/build_imagination_beast_style_videos.py --crf 15 --preset medium
```
