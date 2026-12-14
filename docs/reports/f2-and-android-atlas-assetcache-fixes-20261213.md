# 2026-12-13 安卓图集递归崩毁、`AssetCache` 图标释放保护与 F2 全量排查修复交付报告

- **日期**：2026-12-13
- **版本状态**：保持 `v3.2.3`（尚未升版、未覆写 `dist/` 或 Steam `mods/`；F2 拟归入 `3.2.4`）
- **核心约束**：零新增 `#if` 条件编译、双版本（`v115.0` & `v111.1`）Release `0w/0e`、全量原生回归探针与 F2 Worker 单元测试全绿，完整保留工作区内同期其他开发内容。

---

## 一、3 份玩家上传日志诊断结论

| # | 文件 | 平台/版本 | 精确根因 | 处置结果 |
| --- | --- | --- | --- | --- |
| 1 | `sts2-logs-5437945812203204346.zip` | Android `STS2Mobile`（`v0.115.0` + 仅 `STS2_Things v3.2.3`） | 进局预载 `characters=IRONCLAD` 时，40+ 张令牌牌虚拟 `.tres` 连续排队进入 Godot 4.5.1 `WorkerThreadPool`，同步 `ResourceLoader.Load<Texture2D>` 触发 `_wait_collaboratively()` 同栈盗任务；`v3.2.3` `AtlasFallbackReentrancyGuardPatch` 仅在 `LoadFallback` 深度 4 返回 `null`，漏入 `GetMissingTexture` → 形成精确 **4 层 `LoadFallback` + 24 层 `GetMissingTexture` = 28 层 C#↔C++ 同栈递归（250+ 帧）** 撑爆安卓 1 MB 线程栈闪退。 | **P0 彻底根治（修复 #1 + #3）** |
| 2 | `sts2-logs-1604061343226818670.zip` | Android `STS2Mobile` | 与 `5437945812203204346.zip` 为**同一设备同一次崩溃**（`sts2.log` L1–L4708 字节完全一致，后段仅玩家二次导出日志）。 | 同上，一并根治 |
| 3 | `godot2026-12-13T12.47.25.log` | PC Steam（`v0.115.0` + `STS2_Things v3.2.3`） | 本模组仅含 17 条预载期 `Missing sprite 'token/things_vakuu_*'` 告警（由此前 `ThingsCardModel.PortraitPath` 修复 + 本次 `AtlasResourceLoader._Load` 熔断双重根治）；战斗报错均来自外部模组（`OneRelic` 调用已移除 `EventSynchronizer.get_Events()`、`TurnRewindOverlay` Z 轴越界、`MoreDefectAnimations` `VoltaicPatch` 触发 `NHitSparkVfx._Ready` 空引用及 `Callable.From<Task>`），玩家正常退出无崩溃。 | 已随上轮与本轮修复消除告警 |

---

## 二、5 条 2026-12-13 新增 F2 报告全量分流

全部 5 条报告均已通过 `sts2_report_triage` 完成后台状态回写：

| Report ID | 玩家描述 | 版本/模式 | 分流状态 | 根因与处置 |
| --- | --- | --- | --- | --- |
| `6f921947-9367-4855-ad86-22673c481de3` | 事件牌用不了，一用就有bug导致崩溃 | `3.2.3` / 房主（`has_desync=1`） | `fixed_in_version` (`3.2.4`, `STS2_Things`) | 清除 `STS2-RitsuLib` 误归因；回放逐比特解码证实 42 层第 2 回合客机 `WISH` 将 36 层日月双讲台获得的 `CARD.THINGS_DAYLIGHT+` 拉入手牌时，客机在 `CardPileCmd.Add → NCard.UpdateVisuals` 抛异常中止 `OnPlayWrapper`（跳过 `RazorTooth` 与消耗，校验和 ID 111 不同步）。根因系原版 `AssetCache.UnloadAssets` 在离房时释放了非 `AtlasTexture` 的本模组共享 `CompressedTexture2D` → **修复 #2 彻底根治**。 |
| `88c3bef1-bdd0-4dde-a3f8-34edbfea73dc` | 联机朋友上不来牌 | `3.2.3` / 客机 | `needs_info`（清空 `external:Adnermo.STS2_Things` 误归因） | 旧聚类误抓开局前 8 分 48 秒断线报错与 `fingerprint.js` 漏认 `Adnermo.STS2_Things`（已修）；客机本局仅 `OrchisNecrobinderSkinMod` 532 次报错。7 层首回合房主手牌 #0 为 4 层事件获得的 `CARD.THINGS_BOUNTY_NOTICE`（与 `ThingsBountyPoster` 纹理离房被 `AssetCache` 释放高度吻合，修复 #2 已覆盖），因缺房主日志（亦可能涉及 `IoriFool.SoloDrawPostfix`），标 `needs_info`。 |
| `a4ca13d2-2d5a-436e-be9d-5d34487ff1b8` | 闪退了很多次，不知道是不是mod的原因 | `3.2.3` / 单人 | `not_a_bug`（清空误归因） | 58 模组（`1.46 GiB` PCK）触发 Vulkan `VK_ERROR_OUT_OF_DEVICE_MEMORY (error -2)`，首个 `error -2` 出现在一层古神房 `AncientEntrances.DarvTreasureRain._Draw`（早于本模组绘制）；`ThingsPerfProfile.ApplyParticleScale` 零代码故障。同时在 **修复 #4** 顺带优化 `NJourneyRailwayLayer` 缓冲分配与重绘次数。 |
| `d9f6e6cc-f02c-4de8-a338-d3dbfef17c0a` | 玩不了 | `3.2.3` / 菜单 | `external_mod` (`LustTravel2`) | 清除 `STS2-RitsuLib` 误归因：`LustTravel2 v0.62.5` 在选人初始化调用已移除的 `CharacterStats.get_TotalWins()` 中断 `InitCharacterButtons()` 致 `_randomCharacterButton` / `_rotatingCharacterButton` 为 null，本模组 0 参与。 |
| `38a672bd-3b7c-45c2-9956-5603e423aef4` | 115 到灵魂鱼卵团策略塞状态牌闪退 | `3.2.3` / 安卓单人 | `needs_info`（清空 `BaseLib` 误归因） | 安卓 `STS2Mobile` 39 模组（`1.48 GiB` PCK）在首次敌方 `AddGeneratedCardToCombat(Beckon)` 时原生硬闪退（无托管栈）；核查 `ThingsSoulRoes`/`ThingsSoulRoe` 与 4 套 Spine 骨架均完全合规，同路径含已在 v115 报错的 `RelicUpgrade v0.14.211`、`HextechRunes` 与面向 0.114 的 `STS2-RitsuLib` 转译补丁，需安卓 `sts2.log` 定位。 |

---

## 三、五项核心修复与回归详情

### 修复 #1（P0）：`AtlasResourceLoader` `_Load` + `GetMissingTexture` 全链路重入熔断与缓存
- **文件**：[`PotionContentPatches.cs`](../../STS2_Things/Hooks/PotionContentPatches.cs)（`L277-L436`）
- **改动**：
  1. 新增 `AtlasResourceLoaderLoadReentrancyGuardPatch`（`MaxLoadDepth = 1`）：同一线程重入 `AtlasResourceLoader._Load` 时，若精灵已在已加载图集中则 O(1) 直返 `AtlasTexture`；否则直接短路返回 `(long)Error.FileNotFound`（`7L`），同时跳过 `LoadFallback`、`Missing sprite` 假告警与 `GetMissingTexture`，交由 `AssetLoadingSession.CheckLoadingStatus()` 在主线程干净重试，彻底杜绝安卓栈溢出与 Windows `beta.png` 缓存污染。
  2. 新增 `AtlasMissingTextureCacheAndGuardPatch`：按图集名以 `ConcurrentDictionary<string, Texture2D>` 缓存有效缺失纹理（后续 O(1) 零 `ResourceLoader.Load`），并在递归重入时直接返回 `7L`。
  3. 同步将 `AtlasFallbackReentrancyGuardPatch.MaxDepth` 收紧为 `2` 作为纵深防线。

### 修复 #2（P0/P1）：`ThingsAssetCacheIconProtectionPatch` 防止本模组共享 `CompressedTexture2D` 图标被切房释放
- **文件**：[`PotionContentPatches.cs`](../../STS2_Things/Hooks/PotionContentPatches.cs)（`L448-L520`）
- **改动**：
  - 对齐原版 `AssetCache.cs:94-103` 对 `AtlasTexture` 永不释放的生命周期契约，新增 `IsProtectedSharedIconPath(string? path)`，**仅豁免**本模组 `things_*` 小型共享图标（卡面、遗物、药水、能力、附魔与轮廓图集），**不豁免**大型战斗背景、事件插画、怪物 Spine 纹理与音频。
  - 在 `AssetCache.UnloadAssets`（单趟零列表分配 `yield return` 过滤）与 `AssetCache.UnloadMissedCacheAssets`（`RemoveWhere`）中保留本模组共享图标，根治切房后池化 `NCard` 与第三方卡面模组踩中 `ObjectDisposedException('Godot.CompressedTexture2D')` 的跨房间崩溃与联机不同步（串联解决 `6f921947`、`88c3bef1`、`69c15b2e`、`0424280a`）。

### 修复 #3（P1）：扫清残留虚拟 `.tres` 预载与 `v115.0` `compressed_atlas` 兼容
- **文件**：
  - [`ThingsRelicModel.cs`](../../STS2_Things/Core/Models/ThingsRelicModel.cs)：重写 `PackedIconPath`（直读 `res://images/relics/{IconBaseName}_packed.png` / `.png`）与 `PackedIconOutlinePath`（直读 `res://images/atlases/relic_outline_atlas.sprites/{IconBaseName}_outline.png`，同时修正原版回退加载 256×256 大图作轮廓的旧缺陷）。
  - [`ThingsPotionModel.cs`](../../STS2_Things/Core/Models/ThingsPotionModel.cs)、[`ThingsStarlightBarCar.cs`](../../STS2_Things/Events/ThingsStarlightBarCar.cs)、[`ThingsSeaSignalSwitchbox.cs`](../../STS2_Things/Events/ThingsSeaSignalSwitchbox.cs)：新增 `DirectPackedImagePath`，消除星光餐车 12 瓶鸡尾酒与海标开关箱的虚拟 `.tres` 并发预载。
  - [`ThingsMinigameUiTheme.cs`](../../STS2_Things/Events/Minigames/ThingsMinigameUiTheme.cs)：通过 `AtlasManager.IsAtlasLoaded` / `.tpsheet` 存在性检测无告警解析 `v115.0` `compressed_atlas` 与 `v111.1` `compressed` 的 `proceed_button_outline.tres`。

### 修复 #4（P2）：`NJourneyRailwayLayer` 低显存 RD 缓冲与重绘优化
- **文件**：[`NJourneyRailwayLayer.cs`](../../STS2_Things/Map/Journey/NJourneyRailwayLayer.cs)
- **改动**：使用静态单位八边形/二十四边形 + 复用实例缓冲数组 `DrawSmallDot` / `DrawDisc` 替代全部抗锯齿 `DrawCircle`（含 0.9–2.65px 铆钉点），圆弧段数从 `48/56` 优化至 `32/36`，并合并初始化与开图重复 `QueueRedraw()`。

### 修复 #5（P1）：F2 归因引擎 `services/bug-reports/fingerprint.js` 缺陷修复
- **文件**：[`fingerprint.js`](../../services/bug-reports/fingerprint.js)、[`worker.test.mjs`](../../services/bug-reports/tests/worker.test.mjs)
- **改动**：
  1. `isThingsOwnerToken` 正确识别 `Adnermo.STS2_Things` 及其子 ID，不再误标 `external:Adnermo.STS2_Things`。
  2. `isPassiveDiagnosticMethod` 跳过 `ChecksumTracker.CompareChecksums` / `LogStateDivergence` / `RunManager.OnStateDivergence` 被动日志补丁的归因甩锅（不再误怪 `STS2-RitsuLib`）。
  3. `collectFaults` / `choosePrimaryFault` 识别早于 `run.started_at - 2000ms` 的同进程历史旧局报错（`beforeCurrentRun`）并显著降权。

---

## 四、双版本构建与自动化验证汇总

| 验证项 | 目标版本 | 结果 | 摘要 |
| --- | --- | --- | --- |
| `python scripts/verify_project.py` | 源码全量 | **PASS** | 零新增 `#if` |
| `node --test services/bug-reports/tests/worker.test.mjs` | F2 Worker | **PASS** | **16/16 passed** |
| `scripts/build.ps1 -TargetVersion v115.0 -ReusePck ...` | `v115.0` | **PASS** | `0w/0e`，SavedProperty 48 类 PASS，Harmony `3.2.3.0` PASS |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck ...` | `v111.1` | **PASS** | `0w/0e`，SavedProperty 48 类 PASS，Harmony `3.2.3.0` PASS |
| `scripts/test-things-config.ps1 -TargetVersion v115.0 -BugfixOnly` | `v115.0` | **PASS** | `GOD_BYRD_WEIGHTED_VERIFY: PASS`、`BUGFIX_HEADLESS_CORE_PASS groups=7`（0 错 0 泄漏） |
| `scripts/test-things-config.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | `BUGFIX_REGRESSIONS_PASS groups=23` + `ASYNC_PASS groups=1`（0 错） |
| `scripts/test-journey-map.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | 5/5 + 4b 全绿，验证铁路图层多边形与重绘优化 |
| `scripts/test-journey-events.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | **4,288 assertions**（26 事件 + 遗物/药水直读 PNG） |
| `scripts/test-act1-minigame-events.ps1 -TargetVersion v111.1` | `v111.1` | **PASS** | **1,561 assertions**（含小游戏 `proceed_button_outline` 探测） |
