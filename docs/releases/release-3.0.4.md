# 尖塔：琐事 3.0.4 / STS2 Things 3.0.4

> **发布日期**：2026-12-07  
> **版本范围**：`v3.0.3`（`fcfd411a` / 回执 `3e4bae83`）→ **`v3.0.4`**（含私有仓 PR #5 / PR #4 精选合入 `84977a6b` → `05e3a692` → `b5d04dee`）  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版，`511` 模型）** 与 **`v0.114.0`（public-beta 恐惧 / 急速模式，`521` 模型）** —— 单一四文件统一包自动识别加载，**零 `RitsuLib` / `BaseLib` 前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.0.4`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.4) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.0.4/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

- **第三幕「低性能模式」默认开启 + 零全屏回读演出大幅补回（`SchemaVersion 4 → 5`）**：
  - **默认开启与一次性平滑迁移**：`FeatureLowPerfModeEnabled` 默认值由 `false` 改为 **`true`**（仍为 **`LocalOnly` 仅本地生效**，`SyncedEntries` 保持 `379` 项、`Protocol = 3`，零联机同步开销）。旧版存档（`SchemaVersion < 5`，含 `v3.0.0–v3.0.3`）首次加载自动一次性开启并升级为 `SchemaVersion = "5"`；此后玩家若在设置页手动关闭（`"False"`），将严格永久保留。高配 PC 玩家仍可随时在局内实时关闭以切换完整桌面着色器、桶形 CRT 畸变与全屏折射热浪。
  - **零全屏回读（0 `BackBufferCopy` / 0 `hint_screen_texture`）下尽量保留完整内容与观感**：
    - **《想象之兽》桌面低性能恢复完整 8 态死亡闪回**（星夜击杀 9 态），配合逐拍流式骨骼贴图与长廊样式缓存淘汰（`EvictLowPerfStyleTexturesExcept`）控制显存峰值；真实移动硬件（`IsMobileHardware()`）按本局已访问形态闪回（`2..9` 态、零额外显存开销）。
    - **新建零 `BackBufferCopy` ASCII CRT 弧面外框（`NAsciiCrtLowPerfFrameOverlay` + `ascii_crt_frame_lowperf.gdshader`）**：完整保留 Trinitron 曜石双倒角圆弧边框、青/金切边、玻璃弧面反光、柔和暗角、克制扫描线、滚动刷新带及**响应式双色青/品红径向消磁冲击波**（`TriggerActiveDegauss` 自动转发），中心字符更锐利且零全屏回读；同步修复 `AsciiImaginationForm` 在低性能下仍预载完整 `ascii_crt_screen_postfx.gdshader` 的泄漏。
    - **新建零 `hint_screen_texture` 休整室暖流微光（`journey_rest_site_heat_haze_lowperf.gdshader`）**：征程双休整室火盆 `BrazierHeatHaze` 改为无缝 4.0s 循环叠加暖流微光，不再直接隐藏。
    - **ASCII 舞台与攻击演出补回 & 节拍提顺**：桌面低性能恢复吊灯/壁灯冠羽光晕、踢脚线反光波纹、旋转星盘刻度圆点（单遍无描边）与受击青/品红双色错位残影；代码雨重绘 `12 → 16 Hz`、一次性攻击特效 `15 → 20 Hz`（移动硬件维持 `12 / 15 Hz`）。
    - **涂鸦着色器施法涌动高光 & 粒子密度微调**：`imagination_beast_doodle_lowperf.gdshader` 为拼贴 / 立体 / 千禧 / 极繁补齐零额外采样的 `paint_surge` 施法高光；桌面低性能粒子保留率抬升至 `0.52–0.65×`（长廊微尘 `44 → 26`、休整室 `0.65×`、日月 `0.60×`、列车 `0.55×`、苦痛手牌 `0.52–0.55×`），燃蚀牌继续保持 `380×500` 真实透明燃烧洞；全套轻量着色器扩充至 **`19` 套**（`17 *_lowperf + 2 *_mobile`）。
- **《诈降》（`ThingsSurrender`）全仓怪物状态机重整 & 《瓦库之余孽》专项适配**：
  - 全量排查并适配全仓自定义怪物状态机，解决部分多阶段/特殊意图怪物在被施加「诈降」后无法正确改写意图或恢复后续循环的问题（覆盖始源利齿之眼、三蜗牛、吸水海绵、人面柱、墓潮蛞蝓、收音水母、人面塔、灵魂异鱼籽、活体巨岩本体与手部、渊墨巨蛸与触手、司闸鬼、餐车侍者、检票员、售票员、越框肖像画、双面星盘卫、燃煤胃炉、想象之兽、熄灯者等）。
  - **《瓦库之余孽》专项适配**：被诈降后**跳过该玩家本回合的怪物指令控制阶段**，完整兼容单人 / `2P–4P` 联机 / 额外回合 / 阶段中途触发以及原生 `CreatureCmd.Stun` / 鸣笛铜哨交互。
- **第三幕「征程」铁路线专属宝箱《海风黄铜行李箱》**：
  - 为海滨铁路线实装纯表现层专属宝箱（零机制/RNG/存档/联机同步改动，长廊线保持原版）：`15` 张分层 RGBA 贴图、`journey_rail_chest.gdshader` 黄铜扫光、`NJourneyRailChestVisual` 四拍蓄力开箱与车票飘落演出及 `4` 条 44.1 kHz QOA 物理合成音效（含 `Dmaj9` 古铜风铃）。
- **第三幕「征程」全 6 组精英强度回调与机制修复**：
  - 对齐原版 `v0.114.0`「荣耀」精英中位（1P 现实 DPT 均值 `A0 14.3→24.2 / A9 17.3→28.7`，主目标均血 `+14.4%`）：**瓦库之余孽**扩充至 36 张牌库、新增可格挡「本能反扑」并补齐 5 处 Phase 2 `Hook.*` 隔离；**燃煤胃炉**高炉压强化全 3 招、修复 4P 升压节奏及并行车厢脱屏 / 队友阵亡炉压溢出钳位 Bug；同步微调**铁帆海盗船**、**贪婪巨著**、**司闸鬼**与**衔日食影兽**。
- **第二幕 17 具非 Boss Spine 4.2 骨架 V3 精修（「反廉价动效 & 物种专属死亡演出」）**：
  - 全量重铸第二幕全部 17 具自定义非 Boss 骨架（`204` 片段）：攻击/死亡主骨滑移压降 **`-40% ~ -85%`**，彻底清除整身歪倒，主躯干缩放锁死 `|s-1| ≤ 0.040`，实现 **17 怪 17 套物种专属死亡演出**（海绵三连咳水拧干 + 死后着色器排水、余影魔 22 槽逐肢剥离至孤星闪灭、人面柱错缝瞬裂 8 块抛物弹跳碎石等）。
- **第二幕 & 第三幕战斗文本全量精简与术语修正**：
  - 精简 `powers` / `intentgraph` / `cards` / `afflictions` / `relics` 共 **`353` 键/语种（`706` 条）**：可见字数 **ZHS `-40.5%` / ENG `-37.6%`**，二/三幕 `≥100` 字意图图条目 `80 → 0`，同步修正 `19` 处中文 + `29` 处英文陈旧招式/能力术语。
- **玩家 F2 反馈 Bug 修复 & 社区 PR 合入（鸣谢 `Q-xuan`）**：
  - **`#cb9bf731`**：修复双人联机共享事件（《志愿者的重担》/《沉默宴桌》/《沉没邮筒》）全员选「旁观」后偶发丢失「继续」按钮的问题（新增 `EnsureMainThreadAsync()` 主线程内联续体、活跃中止选项恢复与跨读档旧轮次隔离）。
  - **`#27775660`**：修复煤灰海鸥叼走保留牌时产生重复 `NCard` 与误播消耗 VFX 的问题（复用无 VFX 移除、防同帧重复 `NodePool.Free` 与 `_ExitTree` 清理 `%StolenCardPos`）。
  - **`#c20a032c`**：修复《想象之兽》高频多段受击及死亡闪回异常（`90 ms` 纯视觉受击特效节流、死亡控制器 `try/catch` 防 `IDeathDelayer` 死锁、停止释放共享 Spine 骨架资源）。
  - **`#e66bfd2c`**：`JourneyActMusicController` 在异步加载 `InProgress` 时改用 `LoadThreadedGet` 汇合，避免退化为同步阻塞加载。
  - **私有仓 PR #5 & PR #4 精选合入（`Co-authored-by: pengyu / Q-xuan`）**：新增商人猜拳会话状态机形式化验证套件 `tools/MerchantBargainSessionVerify`（`115` 状态 / `1,040` 转移）并接入 `source-audit.yml` CI；加固 `CrossroadPlan` 读档横路恢复（补齐 `IsTopologyFallback` 与双 Boss 坐标守卫、跳过双向 2-环）、`BugReportStore` 备份恢复与 UTF-8/UTF-16 BOM 处理（`612` 断言）及 `services/bug-reports` 有界字节读取 `readBoundedBytes`（`13/13` 通过）。
  - **规范文档归档**：新增 [`docs/relic-art-guidelines.md`](../relic-art-guidelines.md)、[`docs/potion-art-guidelines.md`](../potion-art-guidelines.md) 与 `42` 份遗物/药水原文提示词归档。

---

## English Release Notes

- **Act III Low-Performance Mode On by Default + Zero-Backbuffer Content Restoration (`SchemaVersion 4 → 5`)**:
  - **Default-On With One-Time Migration**: `FeatureLowPerfModeEnabled` now defaults to **`true`** (still **`LocalOnly`**, keeping `379` synced keys / `Protocol = 3` and zero multiplayer overhead). Existing configs (`SchemaVersion < 5`, including `v3.0.0–v3.0.3`) automatically migrate to `true` once under `"SchemaVersion": "5"`; subsequent manual opt-outs (`"False"`) are strictly preserved. High-end PCs can toggle Low-Perf off anytime mid-run for full desktop shaders, barrel CRT distortion, and screen-space heat refraction.
  - **Restored Experience With Zero Full-Screen Backbuffer Copies (0 `BackBufferCopy` / 0 `hint_screen_texture`)**:
    - **Full 8-form *Beast of Imagination* death flashback on desktop Low-Perf** (9 on Starry kill) with per-beat streaming skin & corridor texture eviction (`EvictLowPerfStyleTexturesExcept`); real mobile hardware (`IsMobileHardware()`) plays a visited-forms flashback (`2..9` entries, zero extra VRAM).
    - **New zero-`BackBufferCopy` ASCII CRT bezel overlay (`NAsciiCrtLowPerfFrameOverlay` + `ascii_crt_frame_lowperf.gdshader`)**: preserves the Trinitron obsidian rounded bezel, cyan/gold chamfer rim, curved glass reflection, soft vignette, crisp subtle scanlines, rolling refresh band, and **reactive dual cyan/magenta radial degauss shockwave ring**; fixes `AsciiImaginationForm` preloading the full `ascii_crt_screen_postfx.gdshader` in Low-Perf.
    - **New zero-`hint_screen_texture` rest-site warm convective shimmer (`journey_rest_site_heat_haze_lowperf.gdshader`)**: swaps `BrazierHeatHaze` to a seamless 4.0s additive shimmer instead of hiding it.
    - **ASCII theatre flourishes & smoother desktop Low-Perf cadence**: restores lamp/sconce coronas, baseboard ripples, astrolabe dial dots (single-pass, no outline), and dual cyan/magenta hurt-glitch echoes; bumps code rain `12 → 16 Hz` and one-shot attack VFX `15 → 20 Hz` on desktop Low-Perf (mobile stays `12 / 15 Hz`).
    - **Cast-surge highlights & fuller desktop particle ratios**: adds zero-tap `paint_surge` specular/edge pops to `imagination_beast_doodle_lowperf.gdshader` (modes 1/2/4/5), raises desktop Low-Perf particle ratios to `0.52–0.65×` (corridor motes `44 → 26`), keeps true transparent `380×500` Smoldering burn holes, and expands the lightweight suite to **19 shaders** (`17 *_lowperf + 2 *_mobile`).
- ***Fake Surrender* (`ThingsSurrender`) Full-Repo State-Machine Overhaul & *Vakuu Remnant* Adaptation**:
  - Updated custom monster state machines repo-wide so Fake Surrender reliably overrides moves and resumes valid transitions across multi-phase/special monsters.
  - ***Vakuu Remnant***: Fake Surrender now skips that player's Monster Command control phase for the turn across 1P, 2P–4P co-op, extra turns, mid-phase applications, and native `CreatureCmd.Stun` / *Brass Whistle*.
- **Act III Railway Exclusive Treasure Chest (*Sea-Breeze Brass Trunk*)**:
  - Pure visual exclusive chest for the Coastal Railway route (15 layered RGBA PNGs, `journey_rail_chest.gdshader`, `NJourneyRailChestVisual` animation, 4 QOA 44.1 kHz SFX; zero gameplay/RNG/sync impact).
- **Act III All 6 Elites Balance Calibration & Fixes**:
  - Aligned with vanilla `v0.114.0` Glory medians (`A0 14.3→24.2 / A9 17.3→28.7` realistic 1P DPT, main HP `+14.4%`): expanded *Vakuu Remnant* to a 36-card deck with blockable *Instinctive Retaliation* + 5 Phase-2 `Hook.*` isolations; upgraded *Coalbelly Furnace* pressure/4P scaling and fixed parallel-car / ally-death pressure clamp bugs; tuned *Ironsail Corsair*, *Greedy Tome*, *Brake Fiend*, and *Eclipse Devourer*.
- **Act II 17 Non-Boss Spine 4.2 Rigs V3 Polish** (204 clips, `-40% ~ -85%` root slip, 17 unique species-specific death animations) & **Act II/III Combat Text Condensation** (`353` keys/lang, `ZHS -40.5% / ENG -37.6%`, `≥100`-char IntentGraph entries `80 → 0`, `19` ZHS + `29` ENG terminology fixes).
- **F2 Bug Fixes & Community PRs (thanks `Q-xuan`)**:
  - **`#cb9bf731`**: Fixed missing Proceed button in 2P co-op barrier events when all players spectate (`EnsureMainThreadAsync()` inline main-thread continuation, live-abort option restore, stale-round guard).
  - **`#27775660`**: Fixed *Soot Seagull* snatching retained cards producing duplicate `NCard` / unwanted exhaust VFX and same-frame double `NodePool.Free`.
  - **`#c20a032c`**: Hardened *Beast of Imagination* multi-hit VFX (`90 ms` visual throttle) and death flashback (`try/catch` preventing `IDeathDelayer` deadlock, stopped disposing shared Spine bindings).
  - **`#e66bfd2c`**: Joined `InProgress` threaded audio loads via `LoadThreadedGet` in `JourneyActMusicController`.
  - **PR #5 & PR #4 cherry-picks (`Co-authored-by: pengyu / Q-xuan`)**: Added `MerchantBargainSessionVerify` (`115` states / `1,040` transitions) in CI, `CrossroadPlan` saved-map edge recovery guards (`IsTopologyFallback` & dual-boss coords), `BugReportStore` backup/BOM hardening (`612` assertions), and `services/bug-reports` `readBoundedBytes` (`13/13` tests).

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.0.4-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`683,845,621` B**（`652.17 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.4-unified.zip` | `505,773,457` | `482.34 MiB` | `05ee2a5c3902d94104f094cb68abb764e011a66a8312a87d719204e4ac2e6b64` |
| `STS2_Things.json` | `297` | `297 B` | `89a2e248cfea2c4ce87d216b5f036898d71258039c0d5dd65cb88ed8a5c38b48` |
| `STS2_Things.dll` | `14,549,504` | `13.88 MiB` | `83438ac571877349415e4173177c016b1915a01d82d52aff23d5ec03a8714d8b` |
| `STS2_Things.pck` | `669,277,388` | `638.27 MiB` | `06ea8697f0b49be4afacb1f8b9271fef1bb8ac21e9a5ff70c244850d36e47bb3` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `52ab65c69e97347ccffcc56ea7206a273667c5a03f69df642d4f713d5ed1b91e` |

> 嵌入式目标载荷校验：`v111.1`（`511` 模型，`7,241,728 B`，`29392303af7e7581cf4ad2757a3e2b8d05cb2d4deb5349dfe896bcddfe80aa29`） · `v114.0`（`521` 模型，`7,290,368 B`，`2df84c2af03f3034ade8ed90c28c163baf05c84d81e33f76c2b9857dde46020f`）。
