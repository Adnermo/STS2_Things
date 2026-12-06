# 第三幕「征程（`ThingsJourney`）」铁道 × 长廊双路线仿原版 Act 3 Bank 自适应 BGM 交付

- **交付日期**：`2026-12-06`
- **基线版本**：`v3.0.0`（未改版本号）
- **源母带**：
  - **铁道线（老式海滨蒸汽列车）**：`D:\Download\Locomotive Dissonance.wav`（Suno V6，`id=a08e46ed-eef5-4768-bb8c-bf860e69654c`，`48 kHz` 立体声 PCM16，`154.760s`，**`112.50 BPM` 4/4**，暗调 `C# min / D min`，`crest=17.4 dB`）→ 归档至 `source_assets/music/journey/masters/journey_train_master.wav`（`29,727,738` B）
  - **长廊线（悬空暮色云海长廊）**：`D:\Download\Twilight Corridor.wav`（Suno V6，`id=6abc9500-2cb0-4f07-a8a6-2aec0129c879`，`48 kHz` 立体声 PCM16，`212.400s`，**`~90.9 BPM` / `1.32s` 庄严慢拍**，`crest=15.7 dB`）→ 归档至 `source_assets/music/journey/masters/journey_corridor_master.wav`（`40,794,618` B）
- **对标架构**：原版《杀戮尖塔 2》（`v0.114.0`）`act3_a1.bank` / `act3_a2.bank`（`Glory`）完整垂直分层结构——**逐采样 1:1 等长**的 `Combat` / `NonCombat(Explore)` / `Unknown(Event)` 三层 + 抽空低音的 `Init`（先古之民房）空灵云层 + 原生 FMOD `Merchant(2/9)` 与 `Elite(6/8)` 委托 + 既有休整室与双 Boss 控制器无缝让路

![征程双路线仿原版 Act 3 Bank 自适应 BGM 验收总览](../previews/journey-dual-route-act-bgm.png)

> 注：本轮为纯音频母带分层与章节双路线音乐状态机接入，不涉及骨骼动作、着色器脉冲、战斗特效或 UI 视觉变动，故以 6 联响度包络、频谱分化、原版 `Glory` 响度对照与状态机验收图替代循环 `.gif`。

---

## 1. 成品（Finished Artifacts）

### 1.1 运行时 7 分轨音频资产（`music/journey/`，保留既有 `journey_rest_site_theme.wav` 完好不动）

全部 7 条分轨均以 Godot 4.5.1 `compress/mode=2`（**`FORMAT_QOA`**，`48 kHz` 立体声）导入 `.sample` 并打入共用 `STS2_Things.pck`；总时长 **`1,085.72s`（`18 分 05.72 秒`）**，原始 WAV 合计 `208,458,548` bytes（`198.80 MiB`），PCK 内 QOA `.sample` 实占 **`42,101,953` bytes（`40.15 MiB`，`4.95×` 压缩）**；运行时稳态内存仅常驻 **1 条流（铁道 `5.36 MiB` / 长廊 `7.63 MiB`）**，淡接期 **`≤ 2` 条流（`≤ 15.25 MiB`）**。

| 文件 | 路线 / `Progress` 角色 | 循环模式（Godot 实测） | 帧数 / 时长 | 立体声 RMS / Peak | 质心 / `R85` | Sub / Bass / Mid / Air | 回绕跳变 `[L, R]` | 原始 WAV 字节 | QOA `.sample` 字节 |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `journey_corridor_intro.wav` | 长廊 / **`0` `Init`**（先古之民 / 行 0） | `LOOP_FORWARD` (`begin=0`, `end=1535999`) | `1,536,000` / `32.000s` | `-30.50` / `-15.91` | `442` / `527 Hz` | `0.0%` / `0.1%` / `48.8%` / `0.000%` | `[4, 41]` | `6,144,044` | `1,241,227` |
| `journey_train_combat.wav` | 铁道 / **`1` `Enemy`**（常规战斗） | `LOOP_FORWARD` (`begin=615160`, `end=6961919`) | `6,961,920` / `145.040s` | `-20.50` / `-5.96` | `406` / `633 Hz` | `2.1%` / `18.0%` / `33.3%` / `0.007%` | `[18, 26]` | `27,847,724` | `5,624,375` |
| `journey_train_explore.wav` | 铁道 / **`5, 7` `NonCombat`**（战后/宝箱/地图） | `LOOP_FORWARD` (`begin=615160`, `end=6961919`) | `6,961,920` / `145.040s` | `-25.20` / `-9.81` | `252` / `398 Hz` | `3.1%` / `26.5%` / `14.7%` / `0.000%` | `[31, 3]` | `27,847,724` | `5,624,375` |
| `journey_train_unknown.wav` | 铁道 / **`4` `Unknown`**（奇遇 `?` 事件） | `LOOP_FORWARD` (`begin=615160`, `end=6961919`) | `6,961,920` / `145.040s` | `-26.20` / `-10.50` | `483` / `662 Hz` | `0.0%` / `4.3%` / `47.1%` / `0.000%` | `[9, 19]` | `27,847,724` | `5,624,375` |
| `journey_corridor_combat.wav` | 长廊 / **`1` `Enemy`**（常规/弱敌战斗） | `LOOP_FORWARD` (`begin=0`, `end=9897599`) | `9,897,600` / `206.200s` | `-21.30` / `-7.57` | `351` / `627 Hz` | `8.7%` / `24.3%` / `30.8%` / `0.000%` | `[22, 33]` | `39,590,444` | `7,995,867` |
| `journey_corridor_explore.wav` | 长廊 / **`5, 7` `NonCombat`**（战后/宝箱/地图） | `LOOP_FORWARD` (`begin=0`, `end=9897599`) | `9,897,600` / `206.200s` | `-25.50` / `-11.87` | `191` / `369 Hz` | `13.9%` / `37.7%` / `8.4%` / `0.000%` | `[8, 21]` | `39,590,444` | `7,995,867` |
| `journey_corridor_unknown.wav` | 长廊 / **`4` `Unknown`**（奇遇 `?` 事件） | `LOOP_FORWARD` (`begin=0`, `end=9897599`) | `9,897,600` / `206.200s` | `-26.60` / `-10.66` | `537` / `779 Hz` | `0.0%` / `2.0%` / `52.5%` / `0.000%` | `[15, 3]` | `39,590,444` | `7,995,867` |

> 同路线 3 层不仅逐采样严格等长（铁道 `span = 6,346,759`、长廊 `span = 9,897,599`），连 **QOA `.sample` 字节数也逐位一致**（铁道 `5,624,375` B、长廊 `7,995,867` B）。

### 1.2 核心代码与脚本索引

| 路径 | 职责 |
| --- | --- |
| `STS2_Things/Audio/JourneyActMusicController.cs` | **新增** 独立 Godot `Node` 双路线自适应章节音乐控制器（**零 `#if`、零新增 Harmony 补丁**；专属 `ThingsJourneyBgm` 总线 + `12 dB/oct` LPF；双 A/B 轨 `GetTimeSinceLastMix()` 延迟补偿同拍等功率淡接；双路线独立播放时钟记忆；后台线程预热；淡出即置空 `Stream = null`） |
| `STS2_Things/Audio/DepthsActMusicController.cs` | 复用既有 `NRunMusicController` 中心 Harmony 补丁枢纽（`UpdateMusic` / `UpdateTrack` / `PlayCustomMusic` / `StopCustomMusic` / `ToggleMerchantTrack` / `TriggerEliteSecondPhase` / `StopMusic` / `_ExitTree`），同步转发至 `JourneyActMusicController` |
| `STS2_Things/Audio/JourneyRestSiteMusicController.cs` | 退出休整室的 `shouldRestoreFmod` 新增排除 `!(runState.Act is ThingsJourney && ModMusicPolicy.Enabled)`，杜绝离开《海滨候车站》或《断廊悬空云海台》时误重启原版 `Glory` FMOD 叠播 |
| `STS2_Things/Audio/CustomMusicHooks.cs` | 离开 Mod Boss 房时同样排除 `ThingsJourney` 不触发原生 `StopCustomMusic()`；战后淡出同步调用 `JourneyActMusicController.NotifyCustomMusicStopped(__instance)` |
| `STS2_Things/Audio/ModMusicPolicy.cs` | 局内实时开关 `FeatureCustomBgmEnabled` 时同步调用 `JourneyActMusicController.SyncWithCurrentRun`（关闭立即平滑还原原版 `Glory` 对应 `Progress`，开启立即切回当前路线/分层） |
| `STS2_Things/Audio/NativeSfxPlayer.cs` | 在 `RefreshMusicVolume()` 中同步刷新 `JourneyActMusicController.RefreshVolume()` |
| `tools/JourneyMusic/prepare_journey_music.py` | **新增** 纯 NumPy 零 SciPy 依赖母带分层管线（零相位双二阶 EQ、分块 `np.partition` STFT Wiener HPSS、零延迟丝绒噪声立体声厅堂残响、相位相关回绕、`--render-audition`、`--render-chart` 及 `<0.1s` 增量缓存校验模式） |
| `scripts/build.ps1` | 构建流水线接入 `prepare_journey_music.py`（紧随 `prepare_journey_rest_site_music.py`） |
| `scripts/verify_project.py` | 校验全部 7 轨 `.wav` + `.wav.import` 存在性及 `JourneyActMusicController.cs` 总线与 7 轨路径常量合同 |

---

## 2. 设计（Design & Specs）

### 2.1 原版 `act3_a1.bank` / `act3_a2.bank` 四层声学 1:1 复刻

对照二进制解包测得的原版 `Glory 3-A / 3-B` 实测曲线：
- **`Init`（先古之民 / 行 0 开场）**：原版 `Glory_3-B_v2_Intro` 为 `sub=0.0% / bass=0.0% / mid=48.4% / r85=533 Hz` 的超安静悬空和声云。本轮从 `Twilight Corridor` 开场提取 `32.00s`（`HPSS 92%` 剥离鼓点 + `145–1250 Hz` 零相位带通 + `RT60=2.3s` 厅堂扩散，`3.2s` 延续段无缝回绕），实测 **`sub=0.0% / bass=0.1% / mid=48.8% / r85=527 Hz`**；局内 `-4.5 dB` + `0.78×` 衰减（约 `-37 dBFS`），与先古之民对话和环境风声自然融合。
- **`Combat`（`Progress = 1` 常规/弱敌战）**：
  - **铁道**：保留 `0.133–12.949s` 未剪辑 **6 小节冷峻机车启动前奏**（硬件 `loop_begin = 615,160`，QOA-20 对齐），`12.949–145.173s` 为 **62 小节**循环（`chroma_sim = 0.978`，相位微调 `-85f = -1.77ms`，`110ms` 等功率回绕）；温和滚降 `>12.8 kHz` 将高频毛刺由 `0.106%` 降至 **`0.007%`**，对齐 `-20.50 dBFS`（原版 `Glory 3-A` `-20.8 dBFS`）。
  - **长廊**：保留 `1.600–207.800s`（**`206.20s` / `97.1%` 完整交响呼吸**），经 `2.20s` 延续段等功率持续低音回绕（相位微调 `+934f`）；温和清理原始过厚次声（`sub 21.2% → 8.7%`，逼近原版 `Glory 3-B` `6.6%`）并 `+2.4 dB @ 780 Hz` 托起独奏英国管与暮色弦乐，对齐 `-21.30 dBFS`（比铁道略柔 `0.8 dB`，呼应原版 `3-B` 较 `3-A` 柔和的层级）。
- **`Explore / NonCombat`（`Progress = 5, 7` 战后 / 宝箱 / 地图）**：与 `Combat` 逐采样等长。零相位 2 遍 2 阶 Butterworth 温暖低通（铁道 `720 Hz` → `r85=398 Hz`、`-4.7 dB`；长廊 `680 Hz` → `r85=369 Hz`、`sub+bass=51.6%`、`-4.2 dB`），完整保留低音脉搏的同时褪去刺激高频。
- **`Unknown`（`Progress = 4` 奇遇 `?` 事件房）**：复刻原版 `Glory Unknown` 截然不同于 `NonCombat` 的灵魂——通过**纯 NumPy 分块 STFT Wiener HPSS**（铁道 `80%` / 长廊 `82%` 谐波权重，混入原始干声杜绝水波感）剥离尖锐军鼓/定音鼓瞬态，轻抽战斗低频（`sub → 0.0%`），叠加 `0.0 ms` 零延迟丝绒噪声立体声厅堂残响（`pre-delay 20/24 ms`，`RT60 1.7/2.0 s`），将奇遇房化作悬停半空的朦胧余韵；若事件内突然触发伏击战（`EnterCombatWithoutExitingEvent`），鼓点与低弦会在**同一拍瞬间轰然回涌**，战罢 `ResumePreviousRoom()` 再次柔隐回 `Unknown`。

### 2.2 双路线精准判定与全房间状态机

- **路线判定优先级（`ResolveRoute`）**：
  1. `CombatRoom` 显式匹配 `Encounter.Id` 属于 `ThingsJourney.AllTrain*`（→ 铁道）或 `AllCorridor*`（→ 长廊），正确覆盖调试刷怪、铁道节点强制走廊精英、事件注入战斗与禁池回退；
  2. `EventRoom` 先判 `AncientEventModel`（→ 长廊 `Init`），再匹配 `ThingsJourney.AllTrainEvents`（10 项列车专属事件 → 铁道）；
  3. 其余房间/共享事件/宝箱/地图统一走 `JourneyRailwayPlan.Resolve(runState, runState.Map)`（`(IsRailStation(coord) && row >= StartRow) || coord == RailBossCoord`，原生兼容实局地图、`SavedActMap` 读档重建、内置双线立交、`Crossroads` 同行侧路、飞翼靴跨线与 Blitz 模式自动回落长廊）。
- **跨线换乘记忆断点**：首次登车从 `0.0s` 播放完整 6 小节启动前奏；后续在长廊与铁道间换乘时各自保存/恢复实时播放位置（`1.80s` 等功率平滑过渡）。

```mermaid
stateDiagram-v2
    [*] --> Init: "进入第三幕 / 先古之民 (corridor_intro.wav)"
    Init --> Combat: "首场常规/弱敌战 (1.45s 淡入)"
    Combat --> Explore: "胜利 CombatEnd / 宝箱 / 地图 (1.65s 同拍)"
    Explore --> Combat: "进入常规战 (0.75s 同拍)"
    Explore --> Unknown: "进入 ? 奇遇房 (1.85s 同拍)"
    Unknown --> Combat: "事件内伏击战 (0.75s 同拍回涌)"
    Combat --> Unknown: "ResumePreviousRoom 返回事件 (1.85s 同拍)"
    Combat --> DelegateFmod: "商店 (Prog 2/9) / 精英 (Prog 6/8)"
    Explore --> DelegateFmod: "商店 (Prog 2/9) / 精英 (Prog 6/8)"
    DelegateFmod --> Explore: "精英战罢 / 离店恢复记忆断点"
    Explore --> YieldRest: "休整室让路 JourneyRestSiteMusic"
    YieldRest --> Explore: "离房平滑接管 (不误重启 Glory FMOD)"
    Explore --> YieldBoss: "日·月·曀 / 想象之兽 / 自定义曲"
    YieldBoss --> Silent: "TheArchitect 胜利房强制静默"
    Silent --> [*]: "StopMusic / 退出本局"
```

### 2.3 两轮实耳听检与精修记录

- **v1 → v2 听感精修（`Explore` 层清晰度）**：v1 的 4 遍陡降 `LPF`（铁道 `540 Hz` / 长廊 `440 Hz`）使 `corridor_explore` `r85` 压低至 `164 Hz`、在普通耳机/外放上略偏水下闷糊 → v2 调整为 2 遍温润滚降（铁道 `720 Hz` → `r85=398 Hz`、`cent=252 Hz`；长廊 `680 Hz` → `r85=369 Hz`、`sub+bass=51.6%`），实耳复听（`reel1` / `reel2` v2）低音提琴与大提琴律动脉搏清晰温暖，与原版 `Glory NonCombat` 几乎无异。
- **v1 → v2 验收图精修**：拉开副标题与主标题间距（`y=0.935` / `top=0.892` 消除微叠），将 `Microsoft YaHei` 缺字的 `↔` 替换为 `<->` 消除方块字（零 matplotlib 警告）。
- **回绕与接缝**：v1/v2 实耳听检 `reel3_all_loop_wraps.mp3`，全部 7 轨回绕边界跳变仅 **`3–33` 采样（PCM16 `±32768` 量程内 `< 0.1%`）**，零咔嗒、零重拍错位。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

- **归档母带（不入 PCK）**：`STS2_Things/source_assets/music/journey/masters/journey_train_master.wav`（`29,727,738` B）、`journey_corridor_master.wav`（`40,794,618` B）
- **原版 Act 3 参考导出 WAV（不入 PCK）**：`STS2_Things/source_assets/music/journey/refs/0{1..4}_act3_glory_*_full.wav`（4 份）
- **锁相与声学清单（不入 PCK）**：`STS2_Things/source_assets/music/journey/sync_manifest.json`
- **可复现构造脚本**：`STS2_Things/tools/JourneyMusic/prepare_journey_music.py`
- **Godot 导入描述（7 份，已入 PCK）**：`STS2_Things/music/journey/journey_{corridor_intro,train_*,corridor_*}.wav.import`
- **6 联可视化验收图**：`STS2_Things/docs/previews/journey-dual-route-act-bgm.png`（`589,755` B）
- **会话临时试听带与校验脚本（位于 `scratch/`，不入仓库）**：`journey_audition_v2/reel{1,2,3}_*.mp3`、`pck_audio_check/verify_journey_pck.gd`

---

## 4. 构建与验证结果

| 验证项 | 目标版本 | 结果 | 关键产出 / 说明 |
| --- | --- | --- | --- |
| 实耳听检（`read_file` MP3） | 母带 + v1/v2 | **PASS** | 完整试听两首原始母带、v1/v2 铁道与长廊全垂直分层切换、跨线换乘、铁道 `Intro→Loop` 及全部 7 处循环回绕（跳变 `3–33` 采样），零咔嗒、零 HPSS 水波感 |
| `prepare_journey_music.py` 增量校验 | Python / NumPy | **PASS** | `<0.1s` 返回 `JOURNEY_MUSIC_READY (cached) count=7 train=6961920f(intro=615160f) corridor=9897600f intro=1536000f` |
| `dotnet build -t:Rebuild -c Release` | `v114.0` | **PASS** | **`0` 警告 `0` 错误**；`build/v114.0/STS2_Things.dll`（`7,023,104` B，SHA-256 `55B0D55E01D9C1B3A9ABD1C3FEBEFC128454961F1DB74DC38EF75AD9A5C56BEE`） |
| `dotnet build -t:Rebuild -c Release` | `v111.1` | **PASS** | 零 `#if` 分支，**`0` 警告 `0` 错误**；`build/v111.1/STS2_Things.dll`（`6,974,464` B，SHA-256 `8025A5F3FB093003BFF9547548FEF912290E337B3B1B7CC78ECA9E4E350C5262`） |
| `scripts/verify_fmod.py` | `v114.0` & `v111.1` | **PASS** | 双版均返回 `STS2_Things FMOD audit: PASS` |
| `scripts/verify_project.py` & `--pck` | 源码 + 共用 PCK | **PASS** | **`STS2_Things source audit: PASS`**（全仓库零报错） |
| Godot 4.5.1 `--import` & `--export-pack 'STS2 PCK'` | 共用 PCK | **PASS** | 导入与导出日志均 `0` 错误、`0` 警告、`0` 违禁路径；7 轨新 `.sample` + `.wav.import` 及既有 `journey_rest_site_theme` 全部入包；`STS2_Things.pck`（`691,933,580` B / `659.88 MiB`，净增 `+40.16 MiB`，SHA-256 `0D71F25ACC9FA1D94B0F6E33CC60942B8890938C3E75009D901027F91942F2C6`）已同步至双版目录 |
| Godot 4.5.1 隔离挂载 PCK 音频解码（`verify_journey_pck.gd`） | 共用 PCK | **PASS** | **7/7** 新轨解码为 `AudioStreamWAV`（`fmt=3` QOA，`48000 Hz`，`stereo=true`），铁道 3 轨 `begin=615160 span=6346759`、长廊 3 轨 `begin=0 span=9897599` 逐采样相等，`journey_rest_site_theme.wav` 完好，`BUS_CHECK PASS`（日志零告警） |
| Godot 4.5.1 隔离挂载 PCK 运行时资产合同（`verify_pck.gd`） | 共用 PCK | **PASS** | `STS2_Things PCK runtime asset contract: PASS` |

### 限制与发布状态

- **未执行项**：未启动实机 Steam 客户端交互式通刷听音（可通过会话试听带直接预览各层切换与跨线过渡）。
- **安装与发布状态**：**未**安装至 Steam `mods/`，**未**重打统一发布 ZIP，**未**推送 Steam 工坊 / GitHub / R2 网盘。
