# `STS2_Things` v3.0.0 全量审查缺陷修复交付报告（133 / 134 项已落地）

- **交付日期**：`2026-12-06`（版本号保持 **`3.0.0`**，双版本支持 `v0.114.0` + `v0.111.1`）
- **依据审查基线**：[v3-full-codebase-audit-20261206.md](v3-full-codebase-audit-20261206.md)（共 **134 项**：`5 P0 · 32 P1 · 46 P2 · 51 P3`）
- **实际落地**：**133 / 134 项全部修复**（**5 / 5 P0 · 32 / 32 P1 · 46 / 46 P2 · 50 / 51 P3**），**仅 1 项可选 P3**（5 张 `>4096 px` 手绘列车视差 PNG 原图缩放）按原图画质保护原则**刻意保留原生分辨率**；另额外补修了着色器扫描中发现的 23 处非恒定反向 `smoothstep` 与 28 处桌面 `atan2(0,0)` 防护、原版 `clonedBy: null` + `card.CloneOf` 克隆链路兜底、以及《贤者之石》低最大生命锁定双语文案。
- **执行方式**：拆分为 **11 个文件零重叠的并行子代理** 协同改码，随后统一完成全仓静态审计、Godot 4.5.1 `--import` 重导、`v114.0` + `v111.1` 双版本 Release 零警告构建、`80 / 80` 着色器双后端（OpenGL 3.3 Compatibility + Vulkan 1.4 Forward+）真机 GPU 编译渲染、**36 次原生回归/单元/启动探针**与统一包 `STS2_Things-3.0.0-unified.zip` 重打及 CRC/SHA-256 校验。
- **安装与发布状态**：**未**安装至 Steam `mods/`，**未**触碰玩家存档、**未**触碰回滚包 `STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`），**未**推送 Git / Steam / GitHub / R2。

---

## 1. 用户拍板口径（4 项全部严格执行）

| 议题 | 确认方案 | 落地位置 |
| --- | --- | --- |
| **P1-8《中暑 / 潮汐浸没》回合末消耗弹回** | 新增窄作用域 Harmony Prefix 跳过已在消耗堆的牌（**不加 `Ethereal` 关键字**，100% 忠于现有牌面） | 新建 [TurnEndExhaustCardPatch.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/TurnEndExhaustCardPatch.cs) |
| **P1-31 120 张 BPTC-only 旧贴图** | 统一改为 `compress/mode=0`（与其余 1,222 张一致，安卓/PC 通吃），100% 保留 `uid://` | 120 份 `images/**/*.png.import` + Godot `--import`（PCK 净减 `166.8 MB`） |
| **P1-16 联机商店与开岔路并发扣费** | 联机处于商店房（`MerchantRoom` / `FakeMerchant`）时禁用开岔路，保留全员 AA 扣费原设计 | [ThingsUnlockCrossroadAction.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/ThingsUnlockCrossroadAction.cs)、[NCrossroadLayer.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Map/NCrossroadLayer.cs) |
| **P1-32 日月 Boss 音乐 & 控制器** | 并行会话已结束，一并修复 `SunAndMoonBossMusicController.cs` 并重导 7 轨最新 `.wav` 入 PCK | [SunAndMoonBossMusicController.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Audio/SunAndMoonBossMusicController.cs) + `music/sun_and_moon/*.wav` |

---

## 2. 成品产物与视觉验证预览（Finished Artifacts）

### 2.1 统一发布包清单（`v3.0.0`）

- 统一归档 ZIP：[STS2_Things-3.0.0-unified.zip](file:///d:/Things/Things-Workspace/STS2_Things/dist/v3.0.0/STS2_Things-3.0.0-unified.zip)（**`464,915,972 B` / `443.38 MiB`**，CRC 全通过）
- 校验文件：[SHA256SUMS.txt](file:///d:/Things/Things-Workspace/STS2_Things/dist/v3.0.0/SHA256SUMS.txt)
- 保留未动回滚包：`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`，`2026-12-05 18:48:30`）

| 文件 | 大小（Bytes） | SHA-256 | 说明 |
| --- | ---: | --- | --- |
| `STS2_Things-3.0.0-unified.zip` | `464,915,972` | `a5e5aa63d8c19518da138910803b3f8d4a95ce10874bf5e5345d575a30b89e0d` | 4 文件平铺根目录，CRC 校验通过 |
| `STS2_Things.dll`（统一引导） | `13,954,560` | `280cacc47984b551238d92e6e992c9c80573c646e35fe2a80637d1eb03612a7d` | 内嵌 `v114.0`（`521` 模型，`9C9728E0...`）+ `v111.1`（`511` 模型，`7D975E9D...`） |
| `STS2_Things.pck`（双版共用） | `649,827,972` | `2a1a39d0150b3940b2a3fe5d3a680bfb63b96224d6ca18411a44f1d197a17e1f` | **`4,337` 项，`0` 个 `.bptc.ctex`，含 `7/7` 日月 Boss `.sample`**；较 `816.6 MB` **净减 `166.8 MB`（`-20.4%`）** |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `32a617f6e1f39e76a1498058cec0c1ae93cc5e26df1da7a97d7508b86fb77ea0` | 可选 BaseLib 配置页桥 |
| `STS2_Things.json` | `297` | `96ff9f131fae834712230a25915846d2c68a10ff7788a6fefa1fdfc0784b4972` | 统一清单 |

> **体积说明**：原始 `.pck` 从 `816.61 MB` 骤降至 `649.83 MB`（`-166.78 MB`），因 `compress/mode=0` 内嵌无损 WebP/PNG 比固定码率 BPTC 更紧凑；而 ZIP 为 `443.38 MiB`（较前版 `401.48 MiB` +`41.9 MiB`），系因 WebP/PNG 预压缩像素 DEFLATE 再压缩率低于 BPTC 且新增了 7 轨共 `29.7 MB` 的日月 Boss PCM `.sample` 音轨。

### 2.2 实机 Vulkan 渲染复核（着色器 `smoothstep` 重写 + 3 处休整室 Mipmap 修复）

两座第三幕休整室经 `test-journey-rest-site.ps1`（`1,864` 断言全绿）重新实机渲染并目视核查：海面涌浪与白沫（`ocean_mask_tex`/`wave_tile_tex` mipmap + 17 处 `smoothstep`）、云海（`cloud_billow_tile.png` mipmap + 15 处 `smoothstep`）、亡灵契约师与奥斯提幽蓝鬼火、故障机器人披风、彩窗光柱、火光与信号灯均锐利平滑，零黑块/NaN 伪影。

![海滨候车站 5 人实机渲染复核](../previews/audit_fix_coastal_rest_site_v114.png)

![断廊悬空云海台 故障机器人实机渲染复核](../previews/audit_fix_corridor_rest_site_v114.png)

*(说明：本轮属于缺陷修复与着⾊器等价数学改写，未引入新骨骼动作或新转场编排，故无新增循环 `.gif` 动图需求。)*

---

## 3. 分域修复汇总（11 组并行子代理，零文件重叠）

| 组别 | 覆盖文件数 | 落地项 | 核心改造摘要 |
| --- | ---: | --- | --- |
| **W1 · Events P0 Softlock** | 7 | `P0-1..5`、`P1-11` + 2×P3 | `ThingsBackwardClock` / `ThingsOpenSeaWindow` 补可点击 `LEAVE` 兜底；`ThingsSilentBanquet` / `ThingsVolunteersBurden` / `ThingsSunkenPostbox` 接入 `IsMultiplayer()` 门控的掉线与 `RunManager.CleanUp` 取消钩子（`Postbox` 仅取消远端选牌不破坏本地 `NOverlayStack`，且先判 `incoming != null` 再删捐牌）；补齐 8 组对称双语 `events.json` 键 + `REVEAL_SOLO` / `ABORTED` |
| **W2 · Events P1–P3** | 19 | `P1-10/12/14/15`、`P2-21..24` + 8×P3 | `ThingsRoadNotTaken` `DeepCloneFields`；`ThingsEventHelpers` 补 `NDeckEnchantSelectScreen` & `NDeckTransformSelectScreen` `CancelSelection` 刷新与 `PreviewSelection` `MinSelect` 守卫；`ThingsSpikedDoor` 放行已死队友完成事件并按楼层快照唯一替罪羊；`ThingsFadedMilestone` 空药水无黑名单重试；`ThingsBitterQuarrel` 借原生 `EncounterState` 持久化；`ThingsGildedScarabEvent` / `ThingsLingeringAlembic` 先 `OfferCustom` 后 `Finish`；`ThingsTidalSmugglerTunnel` 缓存变更前拓扑；`ThingsScalesOfVanity` 改 `(prompt, 1, removeTarget)` 对齐“至多 2 张”；8 项 P3 含 `GoldLossType.Spent`、重掷目标药水、陈旧状态回退初始页、及主代理补齐《贤者之石》`DEVOUR_CURSE_LOW_HP_LOCKED` 双语文案 |
| **W3 · Minigames Sync & Input** | 9 | `P1-13`、`P2-25..28` | `ThingsEventMinigameSync` 订阅时登记已离线成员并唤醒 waiter，校验 `HostNetId` 拦截非房主伪造锅内消息；`NBronzeCauldronScreen` 非房主隐藏态继续推进倒计时与转盘角；`ForestPlinko` / `ClamClaw` `ForceEnd` 调 `FinishEarly` 保住已投奖励；全部 5 个小游戏新增 Steam Deck / 手柄操控、焦点链、光标框与同帧防重入去重（键鼠/触控零回退） |
| **W4 · Monsters** | 20 | `P1-1..4`、`P2-1..8` + 6×P3 | `ThingsCorsairGalleon` `DeepCloneFields` + `_adriftReelState` `MustPerformOnceBeforeTransitioning`；`ThingsBrakeFiend` `emergencyBrake` `MustPerformOnceBeforeTransitioning` + `!IsPerformingMove` + 保留 Stun；`ThingsCaveGodBody.EnrageMove` 补 `IsWeakPhase = false`；`DiningCarWaiter` / `UnframedPortrait` / `TicketInspector` & `Seller`（双端 `FareCollected` 防收 300G）保留 Stun；`SootSeagull` 跳过被本击击杀队友；`AbyssalInkmaw` + 4 触手 + `OriginEye` 死于荆棘不再挂效果；`CorsairBotBase` `await` 后复核有效性；`CrumblingPillar` `LoseBlockInternal` 清 0 血格挡与清零临时力/灾厄 |
| **W5 · Powers & CoreModels** | 25 | `P1-5/6`、`P2-9..15/31` + 7×P3 | `ThingsFlowingScribblesPower` 严格 `ReferenceEquals` 防克隆碎片污染、倒地队友用 `AddInternal` 保留原牌、补 `AfterRemoved`；`ThingsCaveGodPendingTrialPower` 重连 `Applier == null` 扫描兜底；`ThingsPrismRefractionPower` 攻击帧栈 + `AsyncLocal` + `ModifyDamageMultiplicativeLate`/苦痛缩放；`ThingsVakuuProxyPower` `LocalContext.IsMe` 门控关牌堆；`ThingsCelestialCyclePower` 禁转阶段不再锁死战斗；6 个能力原型实例 `CombatState` 判空；`PurityTurnEndPatches` `Entered/Wrapped` 状态与 `CombatManager.Reset` 清零；`FrostBind`/`LunarFrost` 共存防误减；`Abyssal/MisprintTempStrength` 双桶分回合回退；`TimewarpClock`/`ThingsMonsterModel` 泛化临时敏捷/集中 |
| **W6 · Cards / Relics / Potions** | 12 | `P1-7/8/9`、`P2-16..20` + 2×P3 | `ThingsLingeringStopper` 补 `PushModel`/`PopModel`、`Begin/EndCardOrPotionEffect` 与 `finally` `InvokeExecutionFinished()`；新建 `Hooks/TurnEndExhaustCardPatch.cs` 保护《中暑》《潮汐浸没》不被弹回弃牌堆；`ThingsNegentropy` & `ThingsPrismPhial` 排除解构碎片；`ThingsLunarMark`/`SolarMark`/`EmberLampOil` 完整兜底 `clonedBy != null` 及原版 `clonedBy == null && card.IsClone` 克隆牌（含双遗物互斥防双扣）；`ThingsAlmondWater` 限 `TurnNumber == 1`；`ThingsStampBookQuest` 纳入 `RailBossCoord`；`ThingsSurrender` 倒序校验 `StateLog`；`ThingsVakuuGildedBinding` 对齐 `DeadlyEnemies`(A9)；`ThingsLeechParasite` 设 `CanBeGeneratedInCombat => false` |
| **W7 · Hooks / Map / Features** | 23 | `P1-16..19`、`P2-29/30/32..34` + 10×P3 | 联机商店禁开岔路（`Crossroads.Purchase` 权威拒绝 + `NCrossroadLayer` 禁用按钮）；砍价降价夹紧 `entry.Cost` + `NegotiatedUnderRebate` 联机同步防半价酿白消耗；`FoolArrowTargetabilityPatch` 改 4 参 `DislodgeArrow(combatState, power, ...)` 防空 `CombatState`/0 箭崩溃；`Sts2VersionSeam.ApplyDamageCapWithoutHookReentry` 消除 `Ascii`/`Scribbled` 重入 `Hook.ModifyDamageInternal`（Android ARM64 安全）并夹紧 `int.MaxValue`；`MerchantRebate`/`VakuuRemnant` 补 `Finalizer`；`DeterministicPoolOrderPatches` `sourceCount < 0` 跳过缓存；`ThingsJourneyActMap` 最小行数防 `Math.Clamp` 异常；`ThingsModConfig.Load()` 提至 `ModCompatibility.Initialize()` 之前供 `ActLikeIt2` 遵循启停开关；`ThreadedScenePreloadGuardPatch` 补 `"journey_"` 前缀等 |
| **W8 · Visuals & Death Sequence** | 21 | `P1-20..24/26`、`P2-39..42/45` + 5×P3 | `NParallelTurret2D`(12 项)/`NPrismRefractionBeamVfx`/`NJourneyPropNode`/`NMarbleCollapseVfx` 静态资源补 `IsInstanceValid` 重载；`HangingAttackChoreography` `await` 后验活；`NAbyssalInkmawBossBackground` 3 处 `GetTree()` 守卫；**`NImaginationDeathController` 低性能模式跳过 8 皮肤同步预载、抑制未挂载舞台并压缩 8 世界连刷峰值（桌面完整演出零变化）**；`NThingsSettingsSubmenu` 归还池解绑 `Ready`；3 个牌面 overlay 延迟退出校验；`NMeltingCardOverlay` 修正 `FramePostDraw` 首帧标记；`StringName` 缓存清零每帧字符串分配；`NSilkCastThreads`/`NSpongeWaterJet` 去除每帧 `FindChildren` + LINQ |
| **W9 · Audio / Config / Diagnostics** | 11 | `P1-25`、`P2-35..38/43/44` + 5×P3 + Loc | `DepthsActMusicController` & `CustomMusicHooks` `_ExitTree` 实例校验 + 单调代数令牌根治 QuickSL 静音；`SunAndMoonBossMusicController` 静态重置收进 `ReferenceEquals`、清理已加载线程队列、与 `NSunAndMoonBossBackground` 联动取消 `_audioDuckTween` 防退战覆写 `-9 dB`；`NativeSfxPlayer` 无符号 `uint chunkSize` + 序列代数令牌 + `MaxOverflowPlayers=16`；`ThingsModConfig.Save()` 加锁与唯一临时文件清理；`BugReportStore` 超大报告隔离解阻塞、`WritePending` `finally` 释放锁、`ReadObject` 补 IO 异常回退 `.backup`、`reports/` 上限 100 份；`zhs/settings_ui.json:105` `"日月曀" → "日月明"` |
| **W10A · Core & No-Lowperf Shaders** | 30 | `P1-27/28`、`P2-46` + P3 | 墨颚 2 份着色器 **7 处负数底 `pow(x, 2.0)` → `d * d`**；61 处常量 + 2 处 uniform 默认 + 9 处非常量反向 `smoothstep` 重写；8 处 `atan(y,x)` 守卫；3 处 `normalize(mood_ray)` 守卫；3 处三元纹理采样改 `if/else`；11 处 `hint_default_black` |
| **W10B · Desktop Shaders & Imports** | 137 | `P1-29/30/31`、`P2-46` + P3 | 14 份桌面着色器 115 常量 + 25 非常量反向 `smoothstep` 重写、4 处 `filter_linear`、4 处三元采样改 `if/else`、3 处动态循环界改定界 `break`/`continue`、28 处 `atan2` 守卫、9 处 `hint_default_black`、1 处 `normalize` 守卫；3 份休整室 `.import` 启用 `mipmaps/generate=true`；**120 份 BPTC `.png.import` 转 `compress/mode=0`（123/123 `uid://` 原样保留）** |
| **探针测试同步** | 2 | 断言对齐 | [DepthsProbeNode.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/Act1MinigameEventsProbe/DepthsProbeNode.cs#L1710) 同步覆盖《虚荣天平》删 1 张与删 2 张双路径；[SunAndMoonActionRegression.cs:141](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/SunAndMoonActionRegression.cs#L141) 对齐既有英文遭遇名 `"Masterpieces #A0002 Sun and #A0003 Moon"` |

---

## 4. 全链路验证矩阵（区分验证层级）

### 4.1 静态与构建门禁
- `audit_loc_assets.py`：16/16 `zhs`/`eng` 表，`0` 重复键、`0` 缺失键、`0` BBCode 错、`0` SmartFormat 顶层变量错；`sts2_localization_audit`：`events.json`（`2,008` 键零缺失/多余）、`settings_ui.json`（`275` 键 `valid: true`）。
- `audit_shaders_cs.py`：反向 `smoothstep` **`176 → 0`**、场景 mipmap 错配 **`3 → 0`**、墨颚负数底 `pow` **`7 → 0`**、三元采样 **`0`**、`async void` **`0`**、裸/空 `catch` **`0`**、`UpdateMode.Always` **`0`**、`TODO/FIXME` **`0`**。
- `verify_project.py`（源码 + PCK 挂载双模式）：**PASS**；`verify_fmod.py`（`v114.0` & `v111.1`）：**PASS**。
- `build.ps1 -TargetVersion v114.0`：**`0 警告 / 0 错误`**，Godot `--import` / `--export-pack` 零 error/warning，`SavedProperty`（47 类）**PASS**，`HarmonyTargetProbe (3.0.0.0)` **PASS**，`BaseLibBridge` **`0 警告 / 0 错误`**。
- `build.ps1 -TargetVersion v111.1 -ReusePck`：**`0 警告 / 0 错误`**，`SavedProperty`（47 类）**PASS**，`HarmonyTargetProbe (3.0.0.0)` **PASS**。
- `build-unified.ps1` + `verify-unified-package.ps1`：`v111.1`（`511` 模型，`7D975E9D...`）与 `v114.0`（`521` 模型，`9C9728E0...`）**双双逐字节匹配干净 Release 产物**。

### 4.2 GPU 着色器全量编译渲染
- **OpenGL 3.3 Compatibility**（RTX 5070 Laptop GPU）：`SHADERS_MOUNTED total=80 loaded=80 failed=0` → `SHADERS_RENDERED_OK`（`0` 错误/警告）。
- **Vulkan 1.4.341 Forward+**：`SHADERS_MOUNTED total=80 loaded=80 failed=0` → `SHADERS_RENDERED_OK`（`0` 错误/警告）。

### 4.3 单元与原生 Godot 回归探针（零本轮回归）
- **`BugReportStoreTests`**：**PASS（111 断言）**
- **`UnifiedStartupProbe (v114.0)`**：**PASS**（`models=2388`，`DEPTHS_EVENTS count=29`，`NEOW choices=3`，`POTION_ATLAS count=38`，`SETTINGS_TABS clicked=1,2,3,0,2`）
- **`v114.0` 回归通过（22 组退出码 `0` + 3 组内部全 `PASS` = 25 组）**：
  - `test-journey-events`、`test-act1-minigame-events`（1,549 断言）、`test-merchant-bargain`、`test-corsair-galleon`（722 断言）、`test-brake-fiend`（93 项）、`test-sun-and-moon`（3 阶段全流程）、`test-imagination-beast`、`test-stained-glass-sparrows`、`test-vakuu-remnant`（753 断言）、`test-actlikeit2-compatibility`、`test-dining-car-waiter`（232 项）、`test-teapot-seagull`（107 项）、`test-ticket-inspector`（73 项）、`test-corridor-mason`、`test-unframed-portrait`（371 断言）、`test-timewarp-pocketwatch`、`test-overgrowth-hanging`（402 断言）、`test-bug-reports`（60 断言）、`test-journey-rest-site`（**1,864 断言 + 实机渲染**）、`test-journey-map`、`test-arsonist`、`test-misprint-type-imps`（214 断言）。
  - 另 **3 组探针内部断言全 `PASS`、仅外层 PS 5.1 包装脚本既有缺陷报错**：`test-cavegod-actions`（`CaveGod action regression: PASS`，PS 5.1 `Start-Process.ExitCode` 为 `$null`）、`test-origin-fogmog-actions`（`OriginEye` + `OriginFogmog` 36 场景 `PASS`，同上）、`test-things-config`（`Things config probe: PASS`，含 `NEOW` 44、`Multiplayer config`、`BUGFIX_REGRESSIONS` 11，脚本误拦截原版 `Packet writer is growing from 1024 bytes to 2048 bytes!` 警告）。
- **`v111.1` 跨版本回归通过（6 / 6 全绿）**：`test-journey-events`、`test-merchant-bargain`、`test-imagination-beast`、`test-sun-and-moon`、`test-corsair-galleon`（722 断言）、`test-brake-fiend`（93 项）。
- **2 项既有无关旧探针失败（未由本轮改动引起，已核实源码）**：
  1. `test-crossroads.ps1`（`CrossroadRegression.cs:169`）：既有 `CrossroadPlan.cs:91`（在第三幕铁路线引入 `a.Children.Contains(b) || b.Children.Contains(a)` 以避开水平铁轨）与旧 `SavedActMap` 水平边重载不变性测试冲突。
  2. `test-depths.ps1`（`DepthsProbeNode.cs:316`）：第三幕上线前的旧断言写死 `a[2] is Glory`（现第 3 幕可随机到 `ThingsJourney`）。

### 4.4 未覆盖边界与保留项
- **刻意保留（1 / 134）**：5 张 `>4096 px` 手绘列车视差 PNG（`5120×640` / `6144×384` / `6144×640`）未降采样，以保护原生美术画质。
- **验证层级边界**：以上均为离线静态扫描、双版本编译、双后端 GPU 着色器编译、离屏原生 Godot 探针与实机渲染图复核；**未**执行真实多机跨网 ENet 联机掉线实测、Android 真机 APK（Adreno/Mali GLES 3.2）实测及 Steam Deck 实机手柄试玩。
