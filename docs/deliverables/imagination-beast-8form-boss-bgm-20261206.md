# 第三幕「征程」Boss《想象之兽（`ThingsImaginationBeast`）》全 8 形态同拍锁相自适应 Boss BGM 交付

- **交付日期**：`2026-12-06`
- **基线版本**：`v3.0.0`（未改版本号）
- **源母带**：`D:\Download\The Starless March.wav` 及 `(1)`–`(7)`（Suno V6，全 8 轨同为 **F# 小调 / `semi=+0`**、`48 kHz` 立体声 PCM16、`154.00–154.88s`，黄金基准 `~110.34 BPM`）
- **归档母带**：`source_assets/music/imagination_beast/masters/01_starry_night_master.wav` .. `08_realism_master.wav`（8 份合计 `237,629,904` bytes / `226.62 MiB`，不打包入 PCK）
- **对标架构**：原版《杀戮尖塔 2》（`v0.114.0`）FMOD 垂直分层 Boss `.bank`（`Kaiser Crab` / `Waterfall Giant` / `The Insatiable` 同拍多轨切换 + 全 Boss 通用终结尾奏）

![想象之兽全 8 形态同拍锁相 Boss BGM 验收总览](../previews/imagination-beast-8form-music-sync.png)

> 注：本轮为纯音频母带对齐与音乐状态机接入，不涉及骨骼动作、着色器脉冲、战斗特效或 UI 视觉变动，故以 5 联分段对齐曲线、频谱相似与瞬态残差、响度均衡、波形包络与状态机验收图替代循环 `.gif`。

---

## 1. 成品（Finished Artifacts）

### 1.1 运行时 9 分轨音频资产（`music/imagination_beast/`）

所有分轨均以 Godot 4.5.1 `compress/mode=2`（**`FORMAT_QOA`**，`48 kHz` 立体声）导入 `.sample` 并打包进 `STS2_Things.pck`；**全部 8 条形态循环主体逐采样严格等长（`6,507,560` 帧 = `135.574s`，62 小节，对齐 QOA 20 采样片边界）**。9 轨总时长 **`1,101.13s`（`18 分 21.13 秒`）**，原始 WAV 合计 `211,416,636` bytes（`201.62 MiB`），PCK 内 QOA `.sample` 仅占 **`42,700,319` bytes（`40.72 MiB`，`4.95×` 压缩）**；运行时内存常驻 **`≤ 2` 条流（`≤ 10.36 MiB`）**。

| 文件 | 源母带 / 形态（`style_id`） | 循环模式（Godot 实测） | 帧数 / 时长 | LUFS-I / RMS / Peak | Rubberband 伸缩比 | Chroma 相似度 / 中位·P90 残差 | 回绕跳变 `[L, R]` | 原始 WAV 字节 | QOA `.sample` 字节 |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `imagination_beast_boss_theme.wav` | 原版 / **星夜之兽** (`starry_night`, REF) | `LOOP_FORWARD` (`begin=433580`, `end=6941139`) | `6,941,140` / `144.607s` | `-19.2` / `-21.6` / `-6.3` | `1.000`（零拉伸） | `1.000` / `0.0` · `0.0 ms` | `[80, 25]` | `27,764,604` | `5,607,591` |
| `imagination_beast_collage.wav` | `(1)` / **拼贴之兽** (`collage`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | `-19.2` / `-21.6` / `-5.3` | `0.979–1.019` | `0.892` / `8.0` · `14.9 ms` | `[99, 389]` | `26,030,284` | `5,257,355` |
| `imagination_beast_picasso.wav` | `(2)` / **立体之兽** (`picasso`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | `-19.2` / `-21.7` / `-6.3` | `0.920–1.055` | `0.860` / `5.3` · `53.1 ms` | `[613, 590]` | `26,030,284` | `5,257,355` |
| `imagination_beast_inkwash.wav` | `(3)` / **水墨之兽** (`inkwash`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | `-19.2` / `-21.7` / `-5.6` | `0.979–1.002` | `0.873` / `5.3` · `20.8 ms` | `[100, 10]` | `26,030,284` | `5,257,355` |
| `imagination_beast_aero.wav` | `(4)` / **千禧之兽** (`aero`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | `-19.5` / `-21.8` / `-6.7` | `0.961–0.985` | `0.901` / `13.3` · `48.0 ms` | `[11, 306]` | `26,030,284` | `5,257,355` |
| `imagination_beast_maximalist.wav` | `(5)` / **极繁之兽** (`maximalist`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | `-19.2` / `-21.9` / `-6.7` | `0.943–0.976` | `0.940` / `29.3` · `55.5 ms` | `[2436, 1271]` | `26,030,284` | `5,257,355` |
| `imagination_beast_ascii.wav` | `(6)` / **字符之兽** (`ascii`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | `-19.7` / `-22.3` / `-7.7` | `0.956–0.999` | `0.911` / `8.0` · `11.5 ms` | `[1294, 1010]` | `26,030,284` | `5,257,355` |
| `imagination_beast_realism.wav` | `(7)` / **现实之兽** (`realism`) | `LOOP_FORWARD` (`begin=0`, `end=6507559`) | `6,507,560` / `135.574s` | **`-20.6`** / `-22.5` / `-7.4` | `0.957–1.080` | `0.776` / `37.3` · `47.5 ms` | `[218, 12]` | `26,030,284` | `5,257,355` |
| `imagination_beast_defeat_stinger.wav` | 原版尾奏 / **终结尾奏** (`defeat_stinger`) | `LOOP_DISABLED`（one-shot） | `360,000` / `7.500s` | `-17.8` / `-21.5` / `-8.3` | `1.000`（零拉伸） | `1.000` / `hit@3.000s` | `[0, 0]` | `1,440,044` | `291,243` |

> 注：7 条独立循环轨与 `imagination_beast_boss_theme.wav` 的 Godot 实测循环跨度（`loop_end - loop_begin`）全部逐采样一致，为 **`6,507,559`**。

### 1.2 核心代码与脚本索引

| 路径 | 职责 |
| --- | --- |
| `STS2_Things/Audio/ImaginationBeastBossMusicController.cs` | **新增** 独立 Godot `Node` 8 形态同拍自适应控制器（**零新增 Harmony 补丁**；专属 `ThingsImaginationBgm` 总线 + `12 dB/oct` `AudioEffectLowPassFilter`；双 A/B 轨 `GetTimeSinceLastMix()` 延迟补偿等功率切轨 + 独立 Stinger 轨；后台线程预加载；淡出即卸载确保常驻 `≤ 2` 轨；死亡终章三档速度同步） |
| `STS2_Things/Audio/CustomMusicHooks.cs` | 注册 `ImaginationBeastTheme`（`-4.5 dB` 基准音量），路由播放至 `ImaginationBeastBossMusicController`，支持局内开关断点续播，并保护胜利 `DefeatStinger` 残响不被 `UpdateTrack()` 截断 |
| `STS2_Things/Audio/ModMusicPolicy.cs` | 直连拦截 `imagination_beast_progress` 参数（`0..7` 形态、`≥7.5` 尾奏，零 Harmony 补丁）；`RefreshCurrentCombat` 停播并标记 `MarkResumeImaginationLiveState()` |
| `STS2_Things/Audio/NativeSfxPlayer.cs` | 在 `RefreshMusicVolume()` 中同步刷新 `ImaginationBeastBossMusicController.RefreshVolume()` |
| `STS2_Things/Audio/CombatRoomAudioCleanupPatch.cs` | 在 `CombatRoom.Exit` 与非战斗中 `NCombatRoom._ExitTree` 两处同步调用 `StopImmediate()` 硬停并释放全部流 |
| `STS2_Things/Encounters/ThingsImaginationBeastBossEncounter.cs` | 声明字面量 `CustomBgm => ConfiguredBgm("res://music/imagination_beast/imagination_beast_boss_theme.wav")`（满足 `verify_fmod.py` 正则校验） |
| `STS2_Things/Powers/ThingsFlowingScribblesPower.cs` | 在 `SetPaintStage` 调用 `NotifyPaintStage`（驱动 T1–T3 渐进涂绘滤波绽放），在 `TransitionToFormStyle` 径向笔刷波纹起帧调用 `NotifyFormChanged` |
| `STS2_Things/Monsters/ThingsImaginationBeast.cs` | 在 `ResolveNextFormCycleMoveId` 与 `TransitionToFormCoreAsync` 提前调用 `PreloadForm(targetForm.FormId)` 后台预热；在 `OnCreatureDeathAsync` 调用 `TriggerDeathFinale(fastMode, instantMode)` |
| `tools/BossMusic/prepare_imagination_beast_music.py` | **新增** 纯 NumPy + FFmpeg（`librubberband` + `ebur128`，零 SciPy 依赖）分段锁相母带管线；默认 `<0.1s` 增量缓存校验模式供 `build.ps1` 快速调用，`--force` 完整重算 |
| `scripts/build.ps1` | 构建流水线接入 `prepare_imagination_beast_music.py`（紧随 `prepare_sun_and_moon_music.py`） |
| `scripts/verify_project.py` | 校验全部 9 轨 `.wav` 与 `.wav.import` 存在性、`ThingsImaginationBeastBossEncounter` 的 `CustomBgm` 合同及控制器 9 轨路径常量合同 |

---

## 2. 设计（Design & Specs）

### 2.1 分段 Chroma 脊线 + `2.67ms` 频谱通量精密锁相

1. **黄金时间轴（`01_starry_night_master.wav`，0% 拉伸）**：
   - 全 8 轨均为同调 **F# 小调（伴 F# 大调明亮转调）**，无需移调（`pitch=1.0`）。
   - `Intro [0.060..9.093s]`（`433,580` 帧 = `9.033s`，4 小节，硬件 `loop_begin = 433580` 零剪辑缝直入主循环）
   - `Loop [9.093..144.667s]`（`6,507,560` 帧 = `135.574s`，62 小节，紧接高潮主和弦解决后回绕至第 5 小节圆号独奏）
   - `DefeatStinger [146.051..153.551s]`（`360,000` 帧 = `7.500s`，`149.051s` 终结 F# 重击**精准落于 `t = 3.000s`**，自带 `4.5s` 厅堂自然残响）
2. **三类分段脊线拓扑（`~4` 小节粗锚 + `2.67ms` 立体声 Spectral Flux 精锚）**：
   - **单段 1:1 连续孪生轨**：`02_collage`、`05_aero`（裁去 `+8.0s` 前奏）、`06_maximalist`（均值 `0.957×`）、`07_ascii`（均值 `0.983×`），内部零剪辑缝（`sim = 0.892–0.940`）。
   - **双段结构对齐轨**：
     - `04_inkwash`：在 `ref 44.587s`（循环内 `35.494s`）强拍以 `0.16s` 等功率淡接裁去 1 处约 4 小节额外静谧竹笛呼吸（`var 37.4–45.7s`），中位残差仅 **`5.3 ms`**。
     - `03_picasso`：裁去 `+26.0s` 弗拉门戈独奏吉他前奏，连续锁定 `100.9s` 主体（`ref 9.09–110.00s`），并在 `ref 110.000s`（循环内 `100.907s`）以 `0.11s` 淡接炽热高潮段，中位残差 **`5.3 ms`**。
   - **三段柔弓连奏轨（`08_realism`）**：使用 `transients=smooth:detector=soft:window=long` + `0.38s` 拉弦交叉淡接，将 `r=+0.56` 匹配的独奏大提琴昂扬高潮（`var 63.2–97.9s`）精准锁至 `ref 110.00–144.67s`（循环内 `52.407s` 与 `100.907s` 两处平滑接缝）。
3. **风格保真零相位 EQ 与 `ebur128` 感知响度均衡**：
   - 依各画风音色配置差异化 `HPF / Low-Shelf / High-Shelf / LPF`（保留字符清脆、水墨暖底、极繁管风琴厚重、千禧海玻璃通透），并经 FFmpeg `ebur128` 统一校准至 **`-19.2 LUFS`**（`aero -19.5`、`ascii -19.7` 防高频刺耳；`realism` 刻意下压 **`-1.4 LU` 至 `-20.6 LUFS`** 塑造祛魅暴风雨海岸的孤寂反差）；游戏内叠加 `-4.5 dB` 基准音量，与全 Mod Boss 曲一致。

### 2.2 局内渐进涂绘、同拍变身与死亡终章同步

- **T1–T3 固定星夜渐进涂绘低通绽放**（`ThingsImaginationBgm` 专属总线 `12 dB/oct` LPF，不压暗任何战斗 SFX）：
  - Stage `0`（白昼 `0%` 未涂绘）：`1150 Hz` / `0.86×`
  - Stage `1`（T1 黄昏 `33%`）：`2200 Hz` / `0.91×`
  - Stage `2`（T2 星夜 `66%`）：`4800 Hz` / `0.96×`
  - Stage `3`（T3 满溢 `100%` 及全形态循环）：`20000 Hz`（旁路） / `1.00×`
- **同拍垂直变身切换**：
  - 读取前台轨播放位置并叠加 `AudioServer.GetTimeSinceLastMix()` 延迟补偿，换算为统一 `loopPosSec ∈ [0, 135.574s)`；切回 `starry_night` 时自动偏移 `+9.033s`（跳过前奏）。
  - 常规画风使用等功率 `sin/cos` 淡接（`waveDuration × 0.44`，默认 `1.35s` 波纹对应 **`0.594s`**）；压轴 `realism` 使用 **`0.24s`** 锐利快门骤切，精准贴合 `NRealismShutterLockVfx`（`0.28s`）六叶光学快门。
- **死亡倒叙闪回《大梦初醒》三档帧级同步**（`NImaginationDeathController`）：
  - **标准模式（`4.40s`，`DissolveStartSec = 3.00s`）**：从 `0.000s` 播起，前 `2.52s` 轻微闪避至 `0.70×`（`-3.1 dB`）让 12 路快速怀旧 FMOD 音效保持清晰，于 `t = 2.142s`（`0.85 × 2.52s`）抬升回 `1.00×`，**`t = 3.000s` 终结 F# 重击与破晓消融同帧落地**。
  - **快速模式（`2.80s`，比例 `0.6364`）**：自动跳转 `seek = 1.0909s`，重击精准落于 **`1.909s`**。
  - **即时模式（`0.0s`）**：跳转 `seek = 2.72s`，零延迟收束尾音。

```mermaid
stateDiagram-v2
    [*] --> StarryIntro: "StartForCombat (T1, LPF 1150Hz)"
    StarryIntro --> StarryLoop: "硬件 loop_begin=433580 (9.033s 零缝)"
    StarryLoop --> StarryLoop: "SetPaintStage 1->2->3 (2200->4800->20kHz)"
    StarryLoop --> CycledForm: "TransitionToFormStyle (同拍 0.594s xfade)"
    CycledForm --> CycledForm: "6 态直连轮换 (GetTimeSinceLastMix 补偿)"
    CycledForm --> StarryLoop: "第 2 轮回星夜 (seek = +9.033s + loopPos)"
    StarryLoop --> Realism: "半血预约 / 压轴 (0.24s 六叶快门骤切)"
    CycledForm --> Realism: "半血预约 / 压轴 (0.24s 六叶快门骤切)"
    Realism --> CycledForm: "祛魅结束继续轮换 (0.594s xfade)"
    Realism --> DefeatStinger: "OnCreatureDeath (3.00s / 1.909s / instant)"
    StarryLoop --> DefeatStinger: "OnCreatureDeath (胜利残响保护)"
    CycledForm --> DefeatStinger: "OnCreatureDeath (胜利残响保护)"
    DefeatStinger --> [*]: "Finished / CombatRoom.Exit"
```

### 2.3 两轮实耳听检与精修记录

- **母带顺序盲听核验**（`verify_group1.mp3` / `verify_group2.mp3`）：逐一确认 `01_starry_night` .. `08_realism` 编配与顺序 `100%` 匹配。
- **v1 → v2 循环回绕接缝修复**：v1 中 `pre_seg` 经独立一次 `librubberband` 拉伸导致相位微偏（`maximalist` 边界跳变 `[3249, 7876]`）→ v2 改为在首段 `k=0` 同一次声码器调用内直接通过 `extra_head_frames = wrap_xf` 预留前导缓冲，边界跳变骤降 **5×–94×**（`inkwash [100,10]`、`realism [218,12]`、`collage [99,389]`、`aero [11,306]`、`picasso [613,590]`、`maximalist [2436,1271]`、`ascii [1294,1010]`）。经 `reel1_opening_8form_morph.mp3`、`reel2_climax_8form_morph.mp3` 与 `reel3_wraps_splices_stinger.mp3` 实耳听检：全 8 态同拍切换同音同拍、零响度跳变、零音高漂移，8 处循环回绕、前奏接主循环、3 处内部脊线接缝及 `DefeatStinger` 均零咔嗒。
- **验收图精修**：修正 v1 验收图 Panel 2 图例遮挡与 Panel 5 LPF 文本排布，v2 5 联图目视零重叠。
- **编译警告修复**：移除 `ImaginationBeastBossMusicController.WrapLoopSec` 中因 `LoopDurationSec` 为常量触发的 `CS0162` 不可达判断，双版达成 `0` 警告 `0` 错误。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

- **归档母带（8 份，不入 PCK）**：`STS2_Things/source_assets/music/imagination_beast/masters/01_starry_night_master.wav` .. `08_realism_master.wav`（`237,629,904` bytes / `226.62 MiB`）
- **锁相清单（置于 `res://music/` 之外，不入 PCK）**：`STS2_Things/source_assets/music/imagination_beast/sync_manifest.json`
- **可复现构造脚本**：`STS2_Things/tools/BossMusic/prepare_imagination_beast_music.py`
- **Godot 导入描述（9 份，已入 PCK）**：`STS2_Things/music/imagination_beast/*.wav.import`
- **5 联可视化验收图**：`STS2_Things/docs/previews/imagination-beast-8form-music-sync.png`（`595,938` bytes）
- **会话临时试听带与校验脚本（位于会话 `scratch/`，不入仓库）**：`imag_audition_v2/reel{1,2,3}_*.mp3`、`pck_audio_check/verify_imagination_pck.gd`

---

## 4. 构建与验证结果

| 验证项 | 目标版本 | 结果 | 关键产出 / 说明 |
| --- | --- | --- | --- |
| 实耳听检（`read_file` MP3） | 母带 + v1/v2 | **PASS** | 核验全部 8 份母带形态顺序、开场 & 高潮 8 态实时同拍变形、全部 8 处循环回绕、`Intro→Starry`、3 处内部脊线接缝与 `DefeatStinger`，零咔嗒、零拍点错位、零响度突跃 |
| `prepare_imagination_beast_music.py` 增量校验 | `codex-primary-runtime` | **PASS** | `<0.1s` 返回 `IMAGINATION_BEAST_MUSIC_READY (cached) count=9 intro=433580f(9.033s) loop=6507560f(135.574s)` |
| `dotnet build -t:Rebuild -c Release` | `v114.0` | **PASS** | **`0` 警告 `0` 错误**；`build/v114.0/STS2_Things.dll`（`6,959,616` B，SHA256 `B1D50D79F2E5F19B2374AF0B6B7A9127E9212293AA5C66FF37DA9AEB69C08DAB`） |
| `dotnet build -t:Rebuild -c Release` | `v111.1` | **PASS** | 零 `#if` 分支，**`0` 警告 `0` 错误**；`build/v111.1/STS2_Things.dll`（`6,910,976` B，SHA256 `BD64F71656F415F2ACEC26A86CECB7BBB4C9F114F3DDA35241DEC5F42F78661E`） |
| `scripts/verify_fmod.py` | `v114.0` & `v111.1` | **PASS** | 双版均返回 `STS2_Things FMOD audit: PASS` |
| Godot 4.5.1 `--import` & `--export-pack 'STS2 PCK'` | 共用 PCK | **PASS** | 导出日志 `0` 错误、`0` 警告、`0` 违禁路径；9 轨 `.sample` + 9 份 `.wav.import` 全部入包；`STS2_Things.pck`（`649,826,872` B / `619.72 MiB`，SHA256 `60D26928A7288A61AC76E2E963A728E2DA61A32F8066D2BA43B1FCE24CD1404C`）已同步至 `build/v114.0/` 与 `build/v111.1/` |
| Godot 4.5.1 隔离挂载 PCK 音频解码（`verify_imagination_pck.gd`） | 共用 PCK | **PASS** | **9/9** 轨解码为 `AudioStreamWAV`（`fmt=3` QOA，`48000 Hz`，`stereo=true`），8 条形态轨 `loop_end - loop_begin == 6507559` 逐采样相等，`boss_theme` `loop_begin=433580`，`defeat_stinger` `loop=0`，`BUS_CHECK PASS`（日志零告警） |
| Godot 4.5.1 隔离挂载 PCK 运行时资产合同（`verify_pck.gd`） | 共用 PCK | **PASS** | `STS2_Things PCK runtime asset contract: PASS`（日志零告警） |
| `scripts/verify_project.py --pck` | 共用 PCK | **局部阻塞（无关文件）** | **本轮 9 轨音频、`.wav.import`、PCK ModelId、遭遇与控制器合同全部零报错**；唯一失败项为并发无关 WIP 文件 `STS2_Things\Powers\ThingsPrismRefractionPower.cs` 含 `#if`（按作用域未触碰） |

### 限制与发布状态

- **未执行项**：未启动实机 Steam 客户端交互式听音通刷；因并发无关文件 `ThingsPrismRefractionPower.cs`（`#if` 阻断 `build.ps1` 门禁）与 `tools/CaveGodProbe/TrailerBossCaptureRegression.cs`（7 处编译错误阻断 `CaveGodProbe`），改以逐项等价门禁完成构建与挂载 PCK 实测（未修改上述无关文件）。
- **安装与发布状态**：**未**安装至 Steam `mods/`，**未**重打统一发布 ZIP，**未**推送 Steam 工坊 / GitHub / R2 网盘。
- **遗留提示**：本会话早期为想象之兽试制的干钢琴 Demo 仍保留于 `source_assets/music/imagination_beast/leitmotif_demos/` 与 `tools/BossMusic/compose_imagination_leitmotifs.py`，如需清理请告知。
