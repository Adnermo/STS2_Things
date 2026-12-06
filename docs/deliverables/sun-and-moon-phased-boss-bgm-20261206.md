# 第三幕「征程」Boss《杰作 #A0002 日 · #A0003 月 / 未竟之作 #A???? 曀》多阶段自适应 Boss BGM 交付

- **交付日期**：`2026-12-06`
- **基线版本**：`v3.0.0`（未改版本号）
- **源母带**：`D:\Download\The March of the Void.wav`（Suno V6，`id=237cb6f4-762f-4ea4-8a3a-0e72f0d09736`，`2026-12-05T17:41:51Z`，48 kHz / 立体声 / PCM16，`141.600s`，`~97.6 BPM`，C 小调）
- **归档母带**：`source_assets/music/sun_and_moon/sun_and_moon_boss_master.wav`（`27,201,018` bytes）
- **对标架构**：原版《杀戮尖塔 2》（`v0.114.0`）FMOD `.bank` 多阶段 Boss 音乐机制（`The Queen` 前奏→主循环 + `Test Subject` 低通休整停顿池 + 全 Boss 通用 `progress = 5` 终结尾奏）

![日·月·曀多阶段自适应 Boss BGM 架构与母带审计](../previews/sun-and-moon-boss-music-architecture.png)

> 注：本轮为纯音频／音乐状态机接入，不涉及骨骼动作、着色器脉冲、战斗特效或 UI 视觉变动，故以 5 联频谱／声学包络／响度爬坡／状态机验收图替代循环 `.gif`。

---

## 1. 成品（Finished Artifacts）

### 1.1 运行时 7 分轨音频资产（`music/sun_and_moon/`）

所有分轨均以 Godot 4.5.1 `compress/mode=2`（**`FORMAT_QOA`**，48 kHz 立体声）导入 `.sample` 并打包进 `STS2_Things.pck`；**7 轨总时长 `154.91s`，PCK 内 QOA 实际仅占 `6,009,641` bytes（`5.73 MiB`）**（约等于单首常规 Boss 曲）。

| 文件 | 阶段角色 | 循环模式（Godot 实测） | 原曲区间（秒 / 小节） | 成品时长 | RMS / Peak（dBFS） | 质心 / Air(8–20k) | 原始 WAV 字节 | PCK 内 QOA `.sample` 字节 |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| `sun_and_moon_boss_theme.wav` | `0`：前奏 → **P1 月**（兼 `CustomBgm` 入口） | `LOOP_FORWARD` (`begin=961440`, `end=2877110`) | `0.175–20.205` (8b) + `20.205–60.105` (16b) | `59.940s` | `-21.9`（月本体 **`-20.7`**） / `-8.2` | `1322 Hz` / `0.011%` | `11,508,488` | `2,324,615` |
| `sun_and_moon_dawn_hold.wav` | `1`：**月落 / 黎明休整回合**停顿池 | `LOOP_FORWARD` (`begin=0`, `end=395999`) | `0.280–9.880`（4b，LPF `760 Hz`） | `8.250s` | **`-27.5`** / `-15.9` | `398 Hz` / `0.000%` | `1,584,044` | `320,347` |
| `sun_and_moon_sunrise_transit.wav` | `1→2`：**日出前奏拉升**（含 `0.30s` 叠尾） | `LOOP_DISABLED`（one-shot） | `17.710–20.205` (1b) + `0.30s` | `2.795s` | `-23.4` / `-8.1` | `1614 Hz` / `0.027%` | `536,684` | `108,811` |
| `sun_and_moon_sun_loop.wav` | `2`：**P2 日**（宏伟管风琴与铜管主调） | `LOOP_FORWARD` (`begin=0`, `end=1890593`) | `60.105–99.495` (16b: `B1+B2`) | `39.387s` | **`-19.9`** / `-7.9` | `1458 Hz` / `0.020%` | `7,562,420` | `1,527,707` |
| `sun_and_moon_syzygy_hold.wav` | `3`：**日蚀预警 / 朔望汇聚**悬停和弦 | `LOOP_FORWARD` (`begin=0`, `end=468348`) | `119.180–128.940` (4b) | `9.757s` | **`-20.3`** / `-7.4` | `894 Hz` / `0.000%` | `1,873,440` | `378,795` |
| `sun_and_moon_eclipse_loop.wav` | `4`：**P3 曀**（`C2` 零改动续接 + `C1` 猛攻） | `LOOP_FORWARD` (`begin=0`, `end=1416351`) | `128.940–138.755` (4b) + `99.495–119.180` (8b) | `29.507s` | **`-18.3`** / `-7.4` | `1168 Hz` / `0.003%` | `5,665,452` | `1,144,595` |
| `sun_and_moon_defeat_stinger.wav` | `5`：**终结尾奏**（自然教堂残响） | `LOOP_DISABLED`（one-shot） | `136.310–141.580` (1b + `2.8s` 尾音) | `5.270s` | **`-19.3`** / `-7.8` | `1203 Hz` / `0.002%` | `1,011,884` | `204,771` |

### 1.2 核心代码与脚本索引

| 路径 | 职责 |
| --- | --- |
| `STS2_Things/Audio/SunAndMoonBossMusicController.cs` | **新增** 独立 Godot `Node` 多阶段自适应播放控制器（`ThingsSunAndMoonBgm` 专属总线 + `AudioEffectLowPassFilter`、双 A/B 等功率淡接轨 + 独立 Stinger 轨、半小节拍点量化、后台线程预加载与离房释放） |
| `STS2_Things/Audio/CustomMusicHooks.cs` | 注册 `SunAndMoonTheme`（`-4.5 dB` 基准音量，兼容 `MomoLibCompatibility` 与 `DepthsActMusicController` 自动让路），将播放路由至 `SunAndMoonBossMusicController`，保护 `DefeatStinger` 胜利残响不被 `UpdateTrack()` 截断 |
| `STS2_Things/Audio/ModMusicPolicy.cs` | 拦截 `sun_and_moon_progress` 直连控制器（**零新增 Harmony 补丁**，避免向原生 FMOD Proxy 写入未知参数）；局内实时开关恢复时按当前存活怪物断点续播（跳过 P1 20s 前奏） |
| `STS2_Things/Audio/NativeSfxPlayer.cs` | 开放 `LoadOneShotMusicStream` / `EnsureOneShotMusicStream` / `internal ResolveMusicVolumeDb`，并在 `RefreshMusicVolume()` 同步刷新 `SunAndMoonBossMusicController` 音量 |
| `STS2_Things/Audio/CombatRoomAudioCleanupPatch.cs` | 在 `CombatRoom.Exit` 与非战斗中 `NCombatRoom._ExitTree` 立即硬停并释放全部流 |
| `STS2_Things/Encounters/ThingsSunAndMoonBossEncounter.cs` | 声明 `CustomBgm => ConfiguredBgm("res://music/sun_and_moon/sun_and_moon_boss_theme.wav")`（字面量满足 `verify_fmod.py` 正则校验） |
| `STS2_Things/Monsters/ThingsMoonCelestial.cs` | 接入 `TriggerMoonSetPendingAsync`（`MoonSetPending` 柔化低通）、`MoonSetMove`（`DawnHold`）、`DawnRestMove`（`SunriseTransit → Sun`） |
| `STS2_Things/Monsters/ThingsSunCelestial.cs` | 接入 `EnsureSunInitializedAsync`（兜底）、`TriggerEclipsePendingAsync`（`SyzygyHold` + `EclipseWarning` 低通）、`EclipseConvergenceMove`（汇聚开窗 + 钻石闪光瞬切 `Eclipse`） |
| `STS2_Things/Monsters/ThingsEclipseCelestial.cs` | 接入 `EnsureEclipseInitializedAsync`（直刷兜底）与 `OnCreatureDeathAsync`（`sun_and_moon_progress = 5f` 触发 `DefeatStinger`） |
| `STS2_Things/Visuals/NSunAndMoonBossBackground.cs` | `ResolveDuckAudioBusIndex()` 优先返回活跃的 `ThingsSunAndMoonBgm` 总线，使 `TriggerConvergenceAudioDuck` **只闪避 Boss BGM、不压暗 `Master` 上的战斗与日食音效** |
| `tools/BossMusic/prepare_sun_and_moon_music.py` | **新增** 纯 NumPy 零依赖（无 SciPy 亦可运行，兼容 `build.ps1` 的 `codex-primary-runtime`）母带 EQ、相位相关接缝、Godot `.wav.import` 生成、试听带导出（`--render-audition`）与架构图渲染（`--render-chart`）脚本 |
| `scripts/build.ps1` | 构建流水线接入 `prepare_sun_and_moon_music.py` |
| `scripts/verify_project.py` | 校验全部 7 轨 `.wav` 与 `.wav.import` 存在性、`ThingsSunAndMoonBossEncounter` 的 `CustomBgm` 合同及控制器 7 轨常量合同 |

---

## 2. 设计（Design & Specs）

### 2.1 原版声学包络校准（单一全局增益）

对照原版 `v0.114.0` 30 轨 `.bank` 基线（`air ≈ 0.0%`、`cent ≈ 1488 Hz`、`bass ≈ 25.8%`），使用纯 NumPy 零相位频域滤波（精确双线性 2 阶 Butterworth 平方幅频 + 双二阶货架）校准整首母带：
- `HPF 24 Hz`（清直流与次声隆隆声）
- `Low-Shelf +2.0 dB @ 155 Hz`（低音提琴／定音鼓暖度：`bass 16.1% → 20.7%`）
- `High-Shelf -3.2 dB @ 4.8 kHz` + `LPF 13.0 kHz`（平滑削减 AI 超高频毛刺：`air 0.138% → 0.010%`、`cent 2338 Hz → 1308 Hz`）
- **单一全局增益**（按战斗本体均值对齐 `-19.0 dBFS`）：既保证跨段衔接**零响度跳变**，又完整保留从 **Intro (`-25.3 dB`) → P1 月 (`-20.7 dB`) → DawnHold (`-27.5 dB`) → P2 日 (`-19.9 dB`) → P3 曀 (`-18.3 dB`)** 的天然 `+2.4 dB` 管弦动态爬坡；游戏内叠加 `-4.5 dB` 播放（`~-25.2` 至 `-22.8 dBFS`），与其余 7 首 Mod Boss 曲一致。

### 2.2 小节锁相与零缝策略

1. **硬件 `loop_begin` 零缝前奏**：`sun_and_moon_boss_theme.wav` 合并 8 小节前奏与 16 小节月主循环，`loop_begin = 961,440`（`20.030s`，对齐 QOA 20 采样片边界）。首次播放前奏进 P1 月**完全无剪辑缝**；末尾 `95ms` 与前奏末端做相位相关等功率淡接，保证循环回绕零咔嗒且强拍鼓头 `100%` 锐利。
2. **自然顺接的 `C2 + C1` 日蚀循环**：原曲 `119.180–128.940s`（`SyzygyHold` 悬停管风琴）在母带中本就直冲 `128.940s`（`C2` 雷鸣终局行军）。将 `eclipse_loop` 编排为 **`C2 (4b) + C1 (8b)`** 后，合朔钻石闪光切入 P3 时直落原曲未剪辑的 `128.940s` 爆发点，且 `C1 → C2` 经 1 拍呼吸后重砸强拍。
3. **半小节拍点量化**：非电影瞬时指令（`MoonSetMove → DawnHold`、`TriggerEclipsePending → SyzygyHold`）按 `HalfBarSec = 1.2296s`（上限等待 `0.85s`）对齐强拍切入；高同步演出（`BeginSunRise` `2.495s` 上冲、`DiamondFlash` `45ms` 切 `Eclipse`、`BeginEclipseDeathBurst` 切 `DefeatStinger`）立即响应，其中 `DefeatStinger` 的 `2.46s` 终结重击与 Beat 4（`2.30s` 双星沉海）自然共振，尾音覆盖至 `3.85s` 结算破晓。

### 2.3 状态机流转（`sun_and_moon_progress`）

```mermaid
stateDiagram-v2
    [*] --> Moon: "StartForCombat (0)"
    Moon --> Moon: "MoonSetPending: LPF 2200Hz / 0.86x"
    Moon --> DawnHold: "MoonSetMove (1, 半小节量化, 1.55s xfade)"
    DawnHold --> SunriseTransit: "DawnRestMove / BeginSunRise (2, 0.42s xfade)"
    SunriseTransit --> Sun: "t = 2.495s (65ms 等功率接管)"
    Sun --> SyzygyHold: "Sun HP=0 预警 (3, 半小节量化, LPF 6800Hz)"
    SyzygyHold --> SyzygyHold: "BeginEclipseConvergence (不断流, LPF→20kHz + 专线闪避)"
    SyzygyHold --> Eclipse: "DiamondFlash (4, 瞬时 45ms xfade, 解除闪避)"
    Eclipse --> DefeatStinger: "OnCreatureDeath (5, 140ms xfade, 胜利保护残响)"
    DefeatStinger --> [*]: "Finished / CombatRoom.Exit"
    Moon --> [*]: "战败淡出 1.5s / 离房硬停"
    Sun --> [*]: "战败淡出 1.5s / 离房硬停"
    Eclipse --> [*]: "战败淡出 1.5s / 离房硬停"
```

### 2.4 两轮实耳听检与精修记录

- **v1 → v2 音频修正**：
  1. `dawn_hold` 原区间 `0.24–10.16s` 末段夹带前奏 `~10.1s` 低频鼓峰（`pk=-8.3 dB, crest=19.5 dB`）→ 收紧为 `0.28–9.88s` + `-16 dB` 软限幅，`pk` 降至 **`-15.9 dB`（`crest=11.6 dB`）**，听感丝滑如晨雾。
  2. `syzygy_hold` 悬停管风琴回绕淡接由 `0.22s` 拓宽至 **`0.42s`**，若玩家在预警回合停留超过 `9.76s` 仍呈自然管风琴呼吸循环。
  3. 战斗本体目标由 `-19.5 → -19.0 dBFS`，使 P1 月（`-20.7`）／P2 日（`-19.9`）紧贴全 Mod `-20.0 dBFS` 基准。
- **v1 → v2 架构图修正**：拉开副标题与 Panel 1 间距；将 Panel 3 `+2.0 dB 暖低频` 移至曲线下方暗区避免压线；抬高 Panel 4 响度标签 `zorder`；将 Panel 5 虚线箭头改为中通道折线绕开 `DawnHold` 卡片。
- **兼容性加固**：发现 `build.ps1` 首选的 `codex-primary-runtime` Python 未安装 `scipy`，随即将默认生成路径改为 100% 纯 NumPy 频域零相位滤波（指标与 SciPy 版**逐位一致**，9 秒完成）。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

- **归档母带**：`STS2_Things/source_assets/music/sun_and_moon/sun_and_moon_boss_master.wav`（`27,201,018` bytes，不打包入 PCK）
- **可复现构造脚本**：`STS2_Things/tools/BossMusic/prepare_sun_and_moon_music.py`
- **Godot 导入描述**：`STS2_Things/music/sun_and_moon/*.wav.import`（7 份，均已同步打入 PCK）
- **可视化验收图**：`STS2_Things/docs/previews/sun-and-moon-boss-music-architecture.png`（`956,905` bytes）
- **会话临时试听带**（位于会话 `scratch/`，不入仓库）：`sun_moon_audition_v2/reel1_moon_dawn_sunrise.mp3`、`reel2_sun_syzygy_eclipse_stinger.mp3`、`reel3_eclipse_alt_c1c2.mp3`

---

## 4. 构建与验证结果

| 验证项 | 目标版本 | 结果 | 关键产出 / 说明 |
| --- | --- | --- | --- |
| 实耳接缝听检（`read_file` MP3） | 音频 v1 + v2 | **PASS** | 全 7 轨及 `Intro→Moon`、月/日/晨雾/朔望/曀循环回绕、`Dawn→Sunrise→Sun`、`Syzygy→Eclipse`、`C2↔C1`、`Eclipse→Stinger` 无咔嗒、无重击、无拍点错位 |
| `prepare_sun_and_moon_music.py`（`codex-primary-runtime` 纯 NumPy） | 通用 | **PASS** | 9 秒生成 7 轨 WAV + `.import`，与 SciPy 版指标完全一致 |
| `scripts/build.ps1 -Configuration Release` | `v114.0` | **PASS** | `0` 警告 `0` 错误；`STS2_Things.dll` (`6,815,744` B, SHA256 `D52B831B...86A8BFE2`)、`BaseLibBridge.dll` (`0w/0e`)、Godot 4.5.1 `--import` & `--export-pack` 零日志告警、`STS2_Things.pck` (`816,605,680` B, SHA256 `CDA0895C...BFB1A098`)、`verify_pck.gd` / `verify_project.py` / `--pck` / `verify_fmod.py` / `Merchant bargain` / `SavedProperty (47 types)` / `HarmonyTargetProbe (3.0.0.0)` 全绿 |
| `scripts/build.ps1 -Configuration Release -ReusePck` | `v111.1` | **PASS** | 零 `#if` 分支、`0` 警告 `0` 错误；`STS2_Things.dll` (`6,768,128` B, SHA256 `429D5FFA...12928A4D`)、`BaseLibBridge.dll` (`0w/0e`)、复用同哈希 PCK、全套审计与 `HarmonyTargetProbe` 全绿 |
| Godot 4.5.1 隔离挂载 PCK 音频解码检查 | 共用 PCK | **PASS** | **7/7** 轨加载为 `AudioStreamWAV` (`fmt=3` QOA, `48000 Hz`, `stereo=true`)，精确验证 `sun_and_moon_boss_theme.wav` `loop=1 begin=961440 end=2877110`、两首 one-shot `loop=0`、以及 `ThingsSunAndMoonBgm` 总线与 12dB LPF 挂载 |
| `scripts/test-sun-and-moon.ps1` | `v114.0` | **阻塞（无关文件）** | `SunAndMoonActionRegression.cs` 本身 `0` 错 `0` 警；编译被并发无关 WIP 文件 `tools/CaveGodProbe/TrailerBossCaptureRegression.cs` 的 7 处错误阻塞（按作用域未修改该文件） |

### 限制与发布状态

- **未执行项**：未启动实机 Steam 客户端交互式听音通刷；受上述无关 WIP 文件阻塞，未运行 `CaveGodProbe` 运行期三阶段脚本。
- **安装与发布状态**：**未**安装至 Steam `mods/`，**未**重打统一发布 ZIP，**未**推送 Steam 工坊 / GitHub / R2 网盘。
- **附注**：本会话早期为想象之兽试制的干钢琴 Demo 仍保留于 `source_assets/music/imagination_beast/leitmotif_demos/` 与 `tools/BossMusic/compose_imagination_leitmotifs.py`，未经确认未主动删除。
