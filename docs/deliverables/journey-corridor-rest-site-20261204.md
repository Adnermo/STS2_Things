# 第三幕「征程」长廊火堆休整室《断廊悬空云海台》& 双路线 6 英雄动态云海/海面端到端交付

> 日期：2026-12-06（v13 · 双休整室专属 BGM《陽だまりにて和む猫》dB 域 `InOutSine` 淡入淡出与 FMOD 交接精修；含 v11 多人去重 & v10 断廊核心/仆从） · 所属章节：Act 3 `ThingsJourney`（征程） · 路线归属：长廊线《断廊悬空云海台》与铁路线《海滨候车站》双路线自动分流

## 1. 成品总览

为第三幕「征程」打造双路线对称火堆休整室——**长廊线《断廊悬空云海台》**（`res://scenes/rest_site/things_journey_corridor_rest_site.tscn`）与**铁路线《海滨候车站》**（`res://scenes/rest_site/things_journey_rest_site.tscn`），完整支持含 `v0.114.0` 第 6 位官方角色**愚者（`Fool`）**在内的**全部 6 位官方英雄**专属原版无黑描边水粉风姿态，并保持 `v111.1` 零编译报错兼容、`C∞` 丝滑舒缓动态自然景观与专属原声吉他/提琴背景音乐。

### 本轮 v13 更新：双休整室专属 BGM（《陽だまりにて和む猫》）及进出淡入淡出精修

仅在**《海滨候车站》与《断廊悬空云海台》**两座新休整室生效（非征程休整室完全不受影响）：
- **母带归档与零音染线性校准**（`tools/JourneyMusic/prepare_journey_rest_site_music.py`，快速增量校验 `<0.05s`，已接入 `scripts/build.ps1`）：
  - 源母带归档至 `source_assets/music/journey/journey_rest_site_master.mp3`（`5,504,917 B`；曲目 `陽だまりにて和む猫` · `Falcom Sound Team J.D.K.` · *英雄伝説 空の軌跡FC Evolution オリジナルサウンドトラック*；附 `rest_site_music_manifest.json` SHA-256 清单）。
  - 运行资产 `music/journey/journey_rest_site_theme.wav`（`44,100 Hz` 立体声 PCM16、`37,596,204 B`），Godot `.import` 烘焙 `edit/loop_mode=2`（`Forward`、`loop_end = 9,399,039`）+ `compress/mode=2`（**QOA**），打包入 PCK 后 `.sample` 仅 **`7,593,087 B`（`7.24 MiB`）**。
  - **严格保留原曲音色与完整尾音**：零 EQ、零动态压缩/削波；仅裁去片头 `120 ms` 数字静音（`4 ms` 余弦淡入，保留 `~141 ms` 首个吉他拨弦瞬态），完整保留至末尾和弦自然混响衰减（`212.45 s`、`<-70 dBFS`）+ `1.2 s` 余弦尾淡 + `~0.8 s` 宁静换气静音后平滑重头循环，总长 **`213.130 s`（`9,399,040` 帧，精确对齐 QOA 20 样本切片，`wrap_jump = [0, 0]`）**。
  - **响度标定**：原曲 `-16.80 LUFS` / 真峰值 `-1.6 dBFS` → 仅做统一线性增益 **`-4.70 dB`** 至 **`-21.50 LUFS`**（RMS `-23.91 dBFS`、真峰值 **`-6.30 dBFS`**）；篝火点燃时以 `authoredVolumeDb = -4.5 dB` 播放（**约 `-26.0 LUFS`**），熄火进入月夜态后 `2.30 s` 平滑轻降 **精确 `-3.50 dB`**（`ExtinguishedTargetGain = 0.92125`，**约 `-29.5 LUFS`**）。
- **v13 录音室级进出淡入淡出与无冲突 FMOD 交接**（`STS2_Things/Audio/JourneyRestSiteMusicController.cs`）：
  - **真实 dB 域 `InOutSine` 感知曲线**：在 `[-40 dB .. 0 dB]` 线性分贝区间内做 `InOutSine` 缓动，底部 `level ∈ [0 .. 0.10]` 叠加升余弦微斜坡直达精确 `0.0`（根除 v12 初期 `0.16s` 突兀跳至 `-27.6 dB` 与尾部 `50 ms` 从 `-34 dB` 硬切）；任意时刻中途打断均从当前实时电平 `C⁰` 连续衔接并按剩余幅度等比缩放时长。
  - **进火堆平滑渐入**：起播前预置 `VolumeDb = -80 / VolumeLinear = 0`；先向 FMOD 发送 `Progress = 3`（`Rest`）让上个房间尾音自然衰减 **`0.55 s`** 后再停 `_musicEv`（**始终保留 `_ambienceEv` 与原生篝火噼啪声**），吉他同步按 **普通 `2.20 s` / 快速 `1.45 s` / 极速 `1.10 s`** 柔和浮现（`0.55 s` 处约 `-37.9 dB`、`1.10 s` 处 `-22.2 dB`）。
  - **出火堆随黑屏同步淡出**：新增零 `#if` 的 `JourneyRestSiteRoomFadeOutMusicPatch` 钩住 `RunManager.FadeOut()`，在玩家点击下一地图节点、转场黑幕启动的瞬间即刻淡出（**普通 `1.35 s` / 快速 `0.95 s` / 极速 `0.85 s`**；普通模式在 `1.10 s` 全黑加载新房时已淡至 **`-40.7 dB`**，末 `80 ms` 低于 `-65 dB`），并带同房弱引用防回弹锁避免冗余 `UpdateTrack` 误抬音量；未走 `FadeOut` 的直接跳房由 `TreeExiting` / `UpdateTrack` 兜底 `1.20 s` 淡出。
  - **FMOD `-24 dB` 交接门控 & 软退出**：离房切入常规房间时若吉他仍高于 **`-24.0 dB`**（快速/极速或直接跳房），挂起原版 FMOD 恢复（最长 `0.55 s`）直至吉他淡落 `-24 dB` 以下再柔和拉起，零两曲打架；切入 `CustomBgm` Boss 战（《日月曀》《想象之兽》）、静默胜利房或跨幕时立即取消挂起恢复；**保存退出/放弃对局**改为 **`0.55 s`** 软淡出并在归零后立即 `Stream = null` 释放内存。
  - 实时联动设置内 **主音量 / BGM 音量滑块**（`NativeSfxPlayer.RefreshMusicVolume`）与 **`FeatureCustomBgmEnabled` 开关**（`ModMusicPolicy`）；看地图与联机等待队友不中断、不重头。

![第三幕征程双休整室 BGM《陽だまりにて和む猫》波形、RMS 响度与 v13 进出淡入淡出曲线对照](../previews/journey-rest-site-music-envelope.png)

### 前序 v11 更新：多人同角色去重 & Mod 角色主动适配显示

仅作用于「征程」上述**两座新休整室**（不影响任何非征程火堆场景）：
- **多人每种角色最多显示 1 个**（含 5–32P `Sts2Unlimited` 共享 `Character_4` 的扩展队伍）：移除旧版重复角色 `#2/#3+` 槽位与默认 Mod 兜底槽位；同一角色类型存在多名玩家时，两阶段布局**优先挑选首位存活玩家**（`!Creature.IsDead`）作为唯一展示代表，全员阵亡时确定性回退首位玩家；`sharesParentWithVisibleOther` 与同级 Y 深度排序仅统计可见角色。
- **未主动适配的第三方 Mod 角色默认隐藏**：收紧 `ClassifyCharacter` 中 `Fool` 识别，要求程序集为 `typeof(Ironclad).Assembly`，防止同名第三方角色绕过隐藏策略；若注册的 `texturePath` 加载失败则记 `Log.Warn` 并安全隐藏。
- **联机安全与 `Mend`（治疗队友）兼容**：隐藏角色通过 `HideRestSiteCharacter` 将 `ch.Visible = false`、隐藏子级 `SpineSprite`/`OstyRightAnchor`/`Sprite2D`/`SelectionReticle` 并禁用 `ControlRoot/Hitbox`，写入调试元数据 `sts2_things_journey_hidden_reason`（`"duplicate"` / `"unadapted_mod"` / `"missing_texture"`），**绝不移除 `NRestSiteRoom.Characters` 条目，也不隐藏共享父节点 `Character_1..4`**。原生联机悬停/选人/熄火同步零崩溃；被隐藏的重复或未适配队友仍可通过左上角原生 `NMultiplayerPlayerState` 头像栏作为 `Mend` 目标。
- **第三方 Mod 零硬依赖按场景主动适配接口**（`STS2_Things.Hooks.JourneyRestSiteLayoutPatch`，已适配 Mod 角色同样遵守多人去重）：
  1. **C# 反射友好 API**：`RegisterAdaptedCharacter(string characterIdOrEntry, bool isCorridor, Vector2 viewportAnchor, float targetHeightPx = 230f, string? texturePath = null, bool faceLeft = false, ...)`（`texturePath == null` 沿用原版 `SpineSprite`，传入路径则走征程角色着色器与双层接地影）、`UnregisterAdaptedCharacter(characterIdOrEntry, isCorridor?)`、`HasAdaptedCharacter(model, isCorridor)`；双场景严格隔离（`isCorridor: false` 为车站、`true` 为长廊）。
  2. **Godot `.tscn` 节点元数据**：在角色休整室根节点设置 `sts2_things_journey_station_adapted = true` 或 `sts2_things_journey_corridor_adapted = true`（布尔值），可选配同前缀 `_anchor`（`Vector2`）、`_height`（`float`/`int`）、`_texture`（`string`）、`_face_left`（`bool`）。

### 前序 v10 针对性精修：断廊鸡煲「破损核心」& 储君「累趴木纹仆从」

按玩家目视 A/B 拍板结果执行**精准局部替换**：
- **《海滨候车站》保持 `v9` 逐字节原样**：坐姿鸡煲（`char_defect.png`，SHA256 前缀 `f24f5f2b6928`）与原版储君仆从（`char_regent.png`，SHA256 前缀 `6482bdff295b`）均未改动。
- **长廊鸡煲破损核心（`images/rooms/journey_corridor_rest_site/char_defect.png`，`684×675` RGBA）**：
  - 仅参考 `SlayTheSpire2.pck` 原版 `combat_defect.png`、`char_defect_rest_site.png` 与 `cracked_core.png` 零文字参考板，独立生成背侧 3/4 视角半透明冰蓝裂瓣玻璃球（`source_assets/backgrounds/journey_corridor_rest_site/defect_cracked_core_raw.png`，含暗青灰厚裂纹、几何自洽的右下 4 铆钉铁补丁、3 团柔和青白内发光能量球与顶沿披风投影）。
  - 经 `tools/JourneyRestSiteBuilder/journey_core_minion_refine.py` 仅替换躯干铁球像素，**`alpha_diff = 0`**，头部、软管、铜臂、双腿与 3 尾青色披风（`lower_brass_u = [0.018..0.629]`）像素级零漂移。
  - 在 `shaders/backgrounds/journey_rest_site_actor.gdshader` 中新增克制的 **`4.0s` 谐波自发光呼吸脉动**（`core_glow_strength = 0.16`, `core_uv_ellipse = (0.351, 0.433, 0.139, 0.092)`，无提前 `return`），实测 60 帧核心青蓝均值 `96.49–104.36`（`Δ = 7.87`，首尾衔接差 `0.55`），**星夜与熄火月夜仍保持柔和自亮**。
- **长廊储君累趴仆从（`images/rooms/journey_corridor_rest_site/char_regent.png`，`402×660` RGBA，对称左右补边 `+24px` 锁死王座世界锚点）**：
  - 清除旧版无四肢“肉桂卷”团块并无缝补全暗板岩王座右下角木纹石面（消除细黑缝与底沿缺口）。
  - 替换为参考原版 `combat_regent.png` / `merchant_regent.png`（哑光陶橙雕木纹材质，无惨白假高光）与 `regent_rest_site.png`（经典累趴姿势）生成的 **`Sprawled (c1)` 四肢清晰无脸木纹小仆从**（`source_assets/backgrounds/journey_corridor_rest_site/regent_minion_raw.png`）：双扁圆小木掌扶在王座底沿（带石面接触 AO），双细长尖腿软瘫向右外伸，底部留白 `11px`，深/浅底复核零绿边；同步校准 `MinionShadow` 横向偏移 `55→70`（半径 `32→36`）。

![v10 断廊鸡煲破损核心与储君累趴仆从原版/前后/实机对照](../previews/journey-corridor-core-minion-v10.png)

### 前序 v9 新增：官方第 6 位英雄「愚者（`Fool`）」双场景专属姿态

- **100% 官方原版参考 & 严格比例/无弓锁**：仅参考 Godot 4.5.1 直出 `SlayTheSpire2.pck` 原版 `char_fool_rest_site.png` 与去弓 `combat_fool.png`，**不画歌弓**，完整保留双银铃铛芥末黄尖帽、木纹尖口面具与柔和发光浅绿双眼、下巴 `×` 缝线、带金流苏橄榄绿围巾、青蓝上袖+蓬松系绳黄下袖、人字纹针织黄袍、斜条纹围裙/橙色飘带、背侧菱纹箭袋、短绑腿与分趾软靴，并按反馈专门校准为**官方圆敦短手短脚比例**。
- **长廊《断廊悬空云海台》**（`images/rooms/journey_corridor_rest_site/char_fool.png`，`518×560` RGBA）：
  - 坐于玩家指定位置——**篝火正后方、骨妹与储君之间的蓝板岩空地 `(1172, 736), h=158`**，抱膝团坐好奇望火；配底部暖火轮廓与漫反射（`rim_dir=(0.08, 0.99)`, `rim_strength=0.28`, `bounce_strength=0.16`）、贴地双层接触影（`ShadowOffset=(-4, -16)`）；**完整露出 2 号柱暖光壁灯，距上方原生 UI 选项留白 `>115px`**，`16:9` / `4:3` / `21:9` 全部入画（旧版 2/3 号重复愚者槽位已于 `v11` 移除，多人同角色仅显示 1 位）。
- **列车站《海滨候车站》**（`images/rooms/journey_rest_site/char_fool.png`，`640×415` RGBA）：
  - **仰躺在前景铁轨枕木上 `(914, 938), h=166`**，双银铃铛帽耳完整展开、一只短手枕在帽后、另一只短手惬意搭在圆滚滚的针织肚皮上，绿眼仰望暮空；配右侧月台篝火暖光轮廓（`rim_dir=(0.96, 0.14)`, `rim_strength=0.24`, `bounce_strength=0.11`）、斜角 `-0.05 rad` 枕木接触影及低风摆 `breeze_amp=0.0005`（平躺贴枕不晃动；旧版 2/3 号重复愚者槽位已于 `v11` 移除，多人同角色仅显示 1 位）。
- **双版本安全兼容**：`JourneyRestSiteLayoutPatch.ClassifyCharacter` 通过零 `#if` 运行时类型名 / `Id.Entry == "FOOL"` 识别愚者，`v114.0` 与 `v111.1` 均可 0 警告编译通过并复用同份 PCK。

### 前序已定稿成果摘要（v6–v8 完整保留，故障机器人按玩家要求保持 `v8` 经典背姿）

- **丝滑缓节奏动态云海与海面（v8 精修）**：彻底移除双相位交叉淡入中权重反转导致的硬跳变与原地溶解“变换”，改用基于 `512×512` 环面无损无缝纹理的 **纯直接连续环面滚动（`C∞`）**；长廊 7 层积云视差 **`5.0 → 43.7 px/s`**（卷云 `~6.5/9.5 px/s`、暮光呼吸 `12.0s`、星空弯月银蓝云带），列车站海面 **`8.0s` 主涌浪 / `11.2s` 交叉涌浪 / `12.0s` 双列错相拍岸冲浪（每 `6.0s` 轻拍岸 1 次）** + `C¹` 物理湿沙记忆（`dryA` 跨 `0.96..1.00..0.04` 零闪烁，距骨妹干沙留 `254px` 安全余量）。
- **其余 5 位长廊专属姿态（100% 实机原版无黑描边水粉风）**：
  - **故障机器人（`char_defect.png`, `684×675`）**：保留玩家确认的 `v8` 自然直立放松 3/4 背向站姿 `(530, 808), h=242`（多谐波披风刚性锁 `cape_start_u=0.53`，右铜臂与双腿 0 弯折）。
  - **储君 & 小侍从（`char_regent.png`, `354×660`）**：纤瘦小巧比例高踞原生 `~15°` 暗板岩独石王座，围炉 `(1338, 838), h=352`，脚边蜷缩雕刻纹赤陶小侍从。
  - **亡灵契约师 & 奥斯蒂（`char_necrobinder.png`, `295×600` / `char_osty.png`, `340×295`）**：站立烤火 `(1038, 902)` + 严格位于 `ActorSprite` 之上的原版渐深暗核幽蓝鬼火。
  - **铁甲战士（`char_ironclad.png`, `500×560`）**：盘腿平坐于篝火右侧蓝板岩地面 `(1484, 958)`。
  - **静默猎手（`char_silent.png`, `218×620`）**：绕右脚底 `-6.5°` 贴靠 3 号柱阴面折墙 `(1570, 718)`，配石棱截断垂直壁面 AO；原石长椅已移除。

### 预览组图（全 6 英雄实机 Vulkan 渲染）

![全 6 位官方英雄近景特写（含双场景短手短脚无弓愚者）](../previews/journey-corridor-rest-site-hero-showcase.png)

![三时段天空与熄灯对比（6 英雄 + 7 层纯环面水粉积云海）](../previews/journey-corridor-rest-site-moods.png)

![列车站海滨候车站 1080p 实机定格（6 英雄 + 愚者仰躺铁轨）](../previews/journey-rest-site-hero-5p.png)

![原生 UI 安全区、4P 重复角色去重（仅显示 3 名唯一英雄）与 4:3 多画幅构图](../previews/journey-corridor-rest-site-solo-and-party.png)

![双场景 8 秒时序推进对比与 119 步帧间连续性曲线](../previews/journey-rest-site-living-nature-strips.png)

![6 英雄 120 帧（8.0s）动效热力图与官方原版画风对照（含愚者）](../previews/journey-corridor-rest-site-vfx-and-style.png)

## 2. 工程改动清单与构建验证

### 2.1 本轮 v12 改动文件（含 v11/v10/v9 基线）
- **v12 双休整室专属 BGM（母带、控制器、构建/PCK/探针校验）**：
  - `source_assets/music/journey/journey_rest_site_master.mp3`（源 MP3 归档，`5,504,917 B`）+ `rest_site_music_manifest.json`
  - `tools/JourneyMusic/prepare_journey_rest_site_music.py`（线性 `-21.50 LUFS` 校准 + QOA-20 对齐 + `.import` 生成 + 快速缓存校验）
  - `music/journey/journey_rest_site_theme.wav` + `.wav.import`（PCK 内 QOA `.sample` `7,593,087 B` / `7.24 MiB`）
  - `STS2_Things/Audio/JourneyRestSiteMusicController.cs`（独立淡入淡出、熄火 `-3.50 dB` 月夜降音、仅抑 `_musicEv` 保篝火环境音、防 Boss 战误唤醒原版 FMOD、离房即释流）
  - `STS2_Things/Audio/NativeSfxPlayer.cs`、`ModMusicPolicy.cs`、`DepthsActMusicController.cs`、`STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs`（1–8 行轻量生命周期联动，0 新增 Harmony 补丁类）
  - `scripts/build.ps1`、`scripts/verify_project.py`、`scripts/verify_pck.gd`（新增 QOA `_verify_wav_loop(..., 9000000)` 校验）
  - `tools/JourneyRestSiteProbe/DepthsProbeNode.cs`（新增 `VerifyJourneyRestSiteMusicContract()` `42` 项断言）
  - `docs/previews/journey-rest-site-music-envelope.png`（波形与响度标定包络图）
- **v11 多人去重与 Mod 主动适配（保留）**：
  - `STS2_Things/Hooks/JourneyRestSiteLayoutPatch.cs`（新增 `HiddenReasonMetaKey` / `StationAdaptedMetaKey` / `CorridorAdaptedMetaKey`、`RegisterAdaptedCharacter` / `UnregisterAdaptedCharacter` / `HasAdaptedCharacter`、`TryGetNodeMetaModSlot`、`HideRestSiteCharacter`；收紧 `Fool` 官方程序集校验；两阶段布局按 `GetCharacterIdentityKey` 仅保留 1 名代表且存活优先；移除重复 `#2/#3+` 与默认 Mod 兜底槽位）
  - `tools/JourneyRestSiteProbe/DepthsProbeNode.cs`（更新 `BuildJourneyRoomViewport` 断言验证可见人数等于唯一角色数且重复节点禁用 `Hitbox`、标记 `"duplicate"`；新增 `VerifyDeduplicationAndModOptInContract()` 借 `ModelDb.Character<Deprived>()` 端到端覆盖双场景默认隐藏、按场景隔离注册、重复 Mod 去重、缺失贴图降级隐藏、节点元数据适配、先死后活代表挑选与反注册回收）
  - `docs/previews/journey-corridor-rest-site-solo-and-party.png`（刷新双场景 `4P` 重复角色去重实机对比格）
- **v10 断廊核心与仆从精修（保留）**：
  - `source_assets/backgrounds/journey_corridor_rest_site/defect_cracked_core_raw.png` → 局部合成入 `images/rooms/journey_corridor_rest_site/char_defect.png`（`684×675` RGBA，`alpha_diff = 0`）
  - `source_assets/backgrounds/journey_corridor_rest_site/regent_minion_raw.png` → 局部合成入 `images/rooms/journey_corridor_rest_site/char_regent.png`（`402×660` RGBA，`pad_x=24` 对称锁锚）
  - `tools/JourneyRestSiteBuilder/journey_core_minion_refine.py`（共享确定性无损合成模块，已接入 `build_journey_corridor_rest_site_assets.py`）
  - `shaders/backgrounds/journey_rest_site_actor.gdshader`（`core_glow_strength` / `core_uv_ellipse` `4.0s` 谐波自发光呼吸脉动与熄火自亮保留）
- **v9 愚者原始与运行纹理（保留）**：
  - `source_assets/backgrounds/journey_corridor_rest_site/char_fool_raw.png` → `images/rooms/journey_corridor_rest_site/char_fool.png`（`518×560` RGBA，`311,343 B`）
  - `source_assets/backgrounds/journey_rest_site/char_fool_raw.png` → `images/rooms/journey_rest_site/char_fool.png`（`640×415` RGBA，`287,162 B`）

### 2.2 构建产物与校验和（v13 · 复用同份含 QOA 音乐的共用 PCK `3.0.0.0`）

| 目标版本 | 文件 | 大小（Bytes） | SHA-256 | 结果 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,988,800` | `F2F5070636F52BDF9591C8988935CBABC7B86F391A10F44BB4D51EC9D1AD8945` | 0 警告 / 0 错误，`SavedProperty`(47)/Harmony(`3.0.0.0`) PASS |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `A57C3BD95555244F7F404BE905186D9D998E2A1F6A67973922BBAFFEE475694B` | 有效（未改动版本号） |
| `v114.0` | `build/v114.0/STS2_Things.pck` | `649,827,044` | `684A4238358E45E56BEA678A0315191A0C761BB53A80C751380FFC07BFDFC5EA` | 含 QOA 休整室 BGM（`7.24 MiB`），导出日志 `0` 错、`0` 禁入项、`verify_pck.gd PASS` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,942,208` | `A330A84127D85EC243FE63026E115A3F2917C0D8252677B85AFA02BBB2A57320` | 0 警告 / 0 错误，`SavedProperty`(47)/Harmony(`3.0.0.0`) PASS |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` | 有效（未改动版本号） |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `649,827,044` | `684A4238358E45E56BEA678A0315191A0C761BB53A80C751380FFC07BFDFC5EA` | 复用同份 PCK |

> 注：`verify_project.py --pck` 仅报出 1 条仓库既有无关项 `STS2_Things\Powers\ThingsPrismRefractionPower.cs:401`（`2026-12-06 09:27` 遗留的 `#if STS2_V113_1`），按最小改动边界未修改该无关文件，其余全部项目与 PCK 校验（含新音乐文件与 `.import`）均通过；本轮 `v13` 为纯 C# 淡入淡出精修，双版本重编 DLL 并复用同份已验 PCK。

### 2.3 原生 Vulkan 6 英雄实机探针与连续性审计

- **v13 运行命令**：`scripts/test-journey-rest-site.ps1 -TargetVersion v114.0`（RTX 5070 Forward+，含 PCK 内 QOA 音乐流、60 FPS 逐帧淡入/淡出包络单调性与步进上限、`-24 dB` FMOD 交接门控、`-3.50 dB` 熄火月夜降音、`RunManager.FadeOut()` 目标校验、去重/Mod 适配契约及双场景静帧与循环帧）。
- **v13 探针结果**：**`PASS (1864 assertions)`**（较 v12 `1,635` 新增 **`229`** 项帧级淡入淡出与交接断言），全程 **`0` 条 `SHADER ERROR` / `version_get_shader`**；验证 `2.20 s` 淡入单调递增零突跳（`0.55 s` 处 `-37.9 dB`、`1.10 s` 处 `-22.2 dB`）、`1.35 s` 淡出在 `1.10 s` 黑幕结束时已降至 **`-40.7 dB`**、末 `80 ms` 低于 **`-65 dB`** 零硬切、`FastMode` 三档时长梯度与半程打断等比时长缩放精确吻合。
- **延续的动效基线（未改贴图/着色器）**：断廊纯云 60 帧步进 **`1.16×`**，鸡煲核心 60 帧呼吸 **`96.49–104.36 (Δ=7.87, wrap_diff=0.55)`**；海滨车站 120 帧 `1.08×` 全海面 / `1.11×` 拍岸湿沙。

- **实装与安装状态（如实核验）**：
  - 仓库源码与 `build/v114.0/`、`build/v111.1/` 均已完整接入并打包两座背景（长廊线由 `JourneyCorridorRestSitePatch` 拦截 `ActModel.CreateRestSiteBackground` 分流，铁路线由原生约定加载 `things_journey_rest_site.tscn`）。
  - Steam 本地 `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\` 仍保持 `2026/12/03 08:42` 旧包（`DLL 5,407,744 B / PCK 760,556,152 B`），按约定未擅自覆盖；未改动版本号、个人存档，亦未启动 Steam 实机交互对局或跨机联机测试。

## 3. 动画渲染 GIF（原生 Vulkan 实录预览）

- **长廊《断廊悬空云海台》v10 · 6 英雄 60 帧 `4.00s` 原生实录**（`854×480 @ 15fps`，`7,844,687 B` / `7.84 MB`，解码 ROI 59 步 `med=1.579 / max=1.710`，**`ratio = 1.08×`**，含 `4.0s` 完整鸡煲核心呼吸周期与 6 帧 `[0, 12, 24, 36, 48, 59]` 解码抽检）：

![断廊悬空云海台 6 英雄 v10 60 帧 4 秒原生实录预览](../previews/journey-corridor-rest-site-skybridge.gif)

- **列车站《海滨候车站》v9 原样保留 · 6 英雄 120 帧 `8.00s` 原生实录**（`854×480 @ 15fps`，`19,088,456 B` / `19.09 MB`，解码 ROI 119 步 `med=2.924 / max=3.064`，**`ratio = 1.05×`**，`4s_drift = 16.99`）：

![海滨候车站 6 英雄 120 帧 8 秒原生实录预览](../previews/journey-rest-site-coastal-station.gif)
