# 玩家日志（6 份 + docx）与 F2 新反馈全量排查及修复交付（2026-12-09）

> [!NOTE]
> 所有修复均已在本地工作树完成并通过 `v114.0` 与 `v111.1` 双版本隔离验证（**零 `#if`、零警告、零错误**、**0 处 `UnsafeAccessorAttribute` 残余**）；按约定未改动版本号 `3.0.5`，未覆盖 `STS2_Things/build/`、`dist/` 或主 Steam `mods/`，亦未执行 `git commit`。

---

## 1. 玩家日志（6 份）与 `.docx` 全量甄别总表

| 文件 | 平台 / 游戏版本 | 本模组状态 | 结论 |
| --- | --- | --- | --- |
| `ERROR__Cannot_g.docx` | PC | 非本模组堆栈 | **外部模组**（`STS2RitsuLib.Settings.Patches.GeneralSettingsModEntryFocusWire`），与 `STS2_Things` 无关 |
| `godot (5).log` | Android `v0.114.0` | `STS2_Things v3.0.3` | **无本模组真 Bug**（全篇 24 组唯一错误块均属 `Sts2LobbyEnhance` / `RandomForeseer.Loader` / `sts2_lan_connect` / `ZoneTheSpire` / `TheShame` / `STS2RitsuLib` / GLES3 / ENet） |
| `godot (4).log` / `sts2 (2).log` | Android `v0.111.1` | `Skipping loading mod STS2_Things` | **本模组未启用**，无本模组故障 |
| `godot (2).log` | PC `v0.113.0` | 统一引导安全拒载 | **按设计工作**（`v0.113.0` 与 `v0.111.1` / `v0.114.0` ABI 不兼容）；已润色 [UnifiedBootstrap.cs](../../bootstrap/UnifiedBootstrap.cs) 报错提示，更明确指引切换 `v0.114.0` / `v0.111.1` |
| `godot (3).log` | PC `v0.114.0` | `STS2_Things v3.0.5` | **2 项真 Bug（已修复）**：① **L1** 与 `HiroMod` 在 `ActModel.GenerateRooms` 转译冲突 + 未隔离 `PatchAll` 导致 222/398 个补丁被跳过；② **L2** `HumanFaceColumn` 级联空引用及 3 处防御加固 |
| `sts2.log (1).txt` | Android | `STS2_Things` | **1 项真兼容修复（已修复）**：**L3** 13 个 `[UnsafeAccessor]` 零 RVA 桩方法导致 `TheArchitect` 扫描抛出 `BadImageFormatException: Method has zero rva` |

---

## 2. F2 新反馈（4 条 + 1 条旧关联重复）全量排查与分流

| F2 Report ID | 归因 | 级别 | 根因与修复要点 | F2 状态 |
| --- | --- | --- | --- | --- |
| `ad052a62-36db-4d73-a0d9-92ffbcc1705f` | 外部模组 (`CombatSolver`) | — | `CombatSolver` 的 `VanillaRootGate` 只要启用任何玩法类模组就会主动抛 `IncompatibleGameplayModException` | `external_mod` |
| `483b3706-55d5-402a-9558-4a6a37493b8a` | `STS2_Things` | **P1** | `ThingsAsciiEncoded` 漏放 `NoEscape` 等纯 `CalculatedVar` 卡牌的 `CalculationBaseVar`/`CalculationExtraVar` 却缩放了除数 `DoomThreshold` (`10→5`)；全量 718 张跨版本卡牌审计同时查出 `ITemporaryPower` 卡牌（`Anticipate` / `Fade` / `FocusedStrike` / `Hotfix` / `SetupStrike` / `Coordinate` / `FeedingFrenzy` 等）经 Hook 放大后产生永久属性泄漏，一并根治 | `resolved` |
| `e7ed90d7-848f-40a1-a9bd-2986e8742c75` | `STS2_Things`（非 `DanmakuSpire`） | **P1** | 并非「已死亡餐车仍在攻击」逻辑错误，而是背景「武装平行森林列车」活跃车厢的 `2×2` 意图悬浮在已死亡 `ThingsDiningCart` 上方，同时其血条默认隐藏、常规鼠标悬停被吞掉导致玩家无法辨识来源；改为常驻紧凑深蓝血条 + 悬停名牌/高亮/双语提示 + 击碎即杀渐隐补间 | `resolved` |
| `08f97ea1-5ed7-4c0f-b07a-c8392fcff832` & 旧关联 `ae1284de-5415-44b9-94eb-817e3e2bd064` | `STS2_Things` | **P0** | `ThingsPorcelainSeal` 原 5 个 `AsyncLocal<DamageHitScope?>` 分段补丁在联机/多模组跨异步续体下脆弱，会出现房主伤前触发、客机落入 `AfterBlockBroken` 伤后回退进而产生 16 HP 不同步；重写为单一 `Priority.Last` 转译补丁直接包裹 `CreatureCmd.<Damage>d__*.MoveNext` 内的 `Hook.AfterModifyingDamageAmount`（附：日志内另见 `PopModel` 报错系原版 `RollingBoulderPower` 并发重叠 `DoDamage` 回调所致） | `resolved` (`ae1284de` 标为重复) |

---

## 3. 实机 1920×1080 视觉验证（武装平行列车常驻紧凑深蓝血条）

![武装平行列车常驻紧凑深蓝血条与 2x2 意图实机 1080p 验证](../previews/parallel-train-hpbar-affordance-20261209.png)

- 实机首拍即捕获到原 `NCreature.UpdateBounds(Visuals)` 将 `%HealthBar` 按 980px 车厢碰撞箱整宽拉长并侵入右侧前景敌人的布局问题；随即在 [NParallelTrainCarTarget.cs](../../STS2_Things/Visuals/NParallelTrainCarTarget.cs) 新增独立 `ParallelCarHpBarBounds`（`HealthBarHalfWidthPx = 140f`），实机二次复拍确认 `46/46` 深蓝血条居中紧凑贴于 `2×2` 意图正下方、完全框于车厢暗色门框内，与左侧玩家、右侧 `燃煤胃炉` 及顶部遗物栏零重叠。

---

## 4. 代码改动明细（共 25 文件，零 `#if`、未触碰并发代理文件）

### 4.1 启动补丁隔离、转译优先级、零 RVA 清理与人面石柱加固（L1 / L2 / L3）
- [STS2_ThingsInit.cs](../../STS2_Things/STS2_ThingsInit.cs)：新增 `InstallHarmonyPatchesIsolated(harmony, assembly)` 按类型 `try/catch` 隔离补丁安装，任一外部模组冲突绝不再连累其余补丁。
- [EncounterSelectionPolicy.cs](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)、[EventSelectionPolicy.cs](../../STS2_Things/Hooks/EventSelectionPolicy.cs)、[CrossroadNeowPatch.cs](../../STS2_Things/Map/CrossroadNeowPatch.cs)、[BorrowedShadowPoisonPatch.cs](../../STS2_Things/Hooks/BorrowedShadowPoisonPatch.cs)：转译补丁统一让渡至 `Priority.Last` 并补齐 `[HarmonyCleanup]` 安全回滚（兼容 `HiroMod` 等前置 IL 修改器）。
- [ThingsCollaged.cs](../../STS2_Things/Afflictions/ThingsCollaged.cs)、[ThingsScribbled.cs](../../STS2_Things/Afflictions/ThingsScribbled.cs)、[CollagedCardPatches.cs](../../STS2_Things/Hooks/CollagedCardPatches.cs)、[CardAfflictionHoverTipPatch.cs](../../STS2_Things/Hooks/CardAfflictionHoverTipPatch.cs)、[EngineAccess.cs](../../STS2_Things/Platform/EngineAccess.cs)：彻底移除全部 **13 处 `[UnsafeAccessor]`**，替换为缓存的 `AccessTools.FieldRefAccess` 与 `MethodInfo.CreateDelegate`，消除 `TheArchitect` 的 `BadImageFormatException: Method has zero rva`。
- [HumanFaceColumnDamageRedirectPatch.cs](../../STS2_Things/Hooks/HumanFaceColumnDamageRedirectPatch.cs)（`Priority.First`）、[ThingsHumanFaceColumnPower.cs](../../STS2_Things/Powers/ThingsHumanFaceColumnPower.cs)（`IsLiveCombat()` 与 `ContainsCreature(bottom)` 空状态守卫）、[DepthsColumnRules.cs](../../tools/DepthsProbe/DepthsColumnRules.cs)（新增 `[top, middle, bottom]` 顺序与空 `CombatState` 回归）。
- [UnifiedBootstrap.cs](../../bootstrap/UnifiedBootstrap.cs)：优化 `v0.113.x` 非支持版本的报错指引文案。
- [BugFixRegressions.cs](../../tools/ThingsConfigProbe/BugFixRegressions.cs)：新增第 12 组（转译共存 + 隔离 `PatchAll`）与第 13 组（零 RVA 方法体扫描），总计 `groups=13`。

### 4.2 ASCII 编码数值缩放与临时能力零泄漏（F2 `483b3706`）
- [ThingsAsciiEncoded.cs](../../STS2_Things/Afflictions/ThingsAsciiEncoded.cs)：区分 `hasHookedOrHitCountCalculated` 与纯 `CalculatedVar`（正确放大 `NoEscape` 等卡的 `CalculationBaseVar`/`CalculationExtraVar`）、引入 `IsIntegralPositiveBaseValue` 与 `ShouldExcludeDirectVar`（排除除数/阈值/倒计时/未读常量及 `v114` `HitCountVar` 防二次翻倍）、新增 `ShouldUseDirectValueInsteadOfHook` 根治包装能力预览/执行不一致及 `ITemporaryPower` 永久属性泄漏。
- [ImaginationBeastActionRegression.cs](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs)：新增 Section `13b-2` 全量确定性断言（零 `#if`，动态反射 `MY_SHINIES` 与 `HitCount`）。

### 4.3 瓷封药水单点状态机转译重写（F2 `08f97ea1` & `ae1284de`）
- [PorcelainSealDamagePatch.cs](../../STS2_Things/Hooks/PorcelainSealDamagePatch.cs)：删除全部 5 个旧 `AsyncLocal` 补丁，改以单一 `[HarmonyPriority(Priority.Last)]` 转译补丁 `PorcelainSealCreatureCmdDamageMoveNextPatch` 精准锚定 `CreatureCmd.<Damage>d__*.MoveNext`（`v114.0` 为 `d__13`、`v111.1` 为 `d__12`）内的 `Hook.AfterModifyingDamageAmount`，直接传入状态机字段（`<>8__1.props`/`this.props`、`<runState>`、`<combatState>`、`choiceContext`、`<originalTarget>`、`dealer`、`<modifiedAmount>`、`cardSource`），附零分配快速路径与按目标重入守卫。
- [ThingsConfigProbeNode.cs](../../tools/ThingsConfigProbe/ThingsConfigProbeNode.cs)：新增 Porcelain Seal Case 6（4P AoE + `5 Block` + `Buffer(2)` + 目标间穿插 `Hook.ModifyDamage(..., CardPreviewMode.None)`）；同步将 `*StatPercent` 与 `SyncedEntries` 断言改为按 `ThingsSettingsCatalog`/`ThingsModConfig.Entries` 动态推导以兼容同仓新增遭遇。

### 4.4 武装平行列车常驻紧凑血条与悬停可读性（F2 `e7ed90d7`）
- [NParallelTrainCarTarget.cs](../../STS2_Things/Visuals/NParallelTrainCarTarget.cs)：活跃且未击碎时常驻显示居中紧凑深蓝血条（独立 `ParallelCarHpBarBounds` 宽 `280+24` 局部像素，屏幕约 `258px`，绝不随 980px 碰撞箱拉伸）、支持常规鼠标悬停名牌/车厢高亮、击碎或隐藏时显式终止 `_intentFadeTween`；清除残余 `#if STS2_V113_1`。
- [JourneyDestructiblePropPatches.cs](../../STS2_Things/Hooks/JourneyDestructiblePropPatches.cs)、[ThingsCombatPropMonster.cs](../../STS2_Things/Monsters/ThingsCombatPropMonster.cs)、[zhs/monsters.json](../../STS2_Things/localization/zhs/monsters.json)、[eng/monsters.json](../../STS2_Things/localization/eng/monsters.json)：为活跃武装车厢开放常规鼠标悬停与 `THINGS_PROP_PARALLEL_CAR_TOOLTIP` 双语提示（普通背景装饰道具仍维持非瞄准静默）。

---

## 5. 全链路验证记录（`v114.0` + `v111.1` 双版本）

| 检查项 | `v114.0` | `v111.1` | 备注 |
| --- | --- | --- | --- |
| `verify_project.py` | **PASS** | — | `STS2_Things source audit: PASS`（零违规 `#if`） |
| `sts2_localization_audit` (`monsters.json`) | **PASS** | — | `554` 条，`0` 缺失 / `0` 多余 / `0` 异常 |
| `STS2_Things.csproj` 隔离 Release 编译 | **PASS (`0w/0e`)** | **PASS (`0w/0e`)** | 输出至会话 `scratch/verify-out/`，未污染 `build/` |
| `STS2_Things.Bootstrap.csproj` 隔离 Release 编译 | **PASS (`0w/0e`)** | — | 嵌入双版新 DLL，验证 `UnifiedBootstrap.cs` 改动 |
| 编译产物 `UnsafeAccessorAttribute` 二进制扫描 | **0 refs** | **0 refs** | 彻底清零 Zero-RVA 方法体 |
| `verify-harmony-targets.ps1` | **PASS (`3.0.5.0`)** | **PASS (`3.0.5.0`)** | 含新 `PorcelainSealCreatureCmdDamageMoveNextPatch` |
| `test-things-config.ps1` 全量（含 `groups=13` & Case 1–6） | **PASS** | **PASS** | 日志 `BUGFIX_REGRESSIONS_PASS groups=13`、`Things config probe: PASS`，`0` 真实错误（注：原版 `PacketWriter` 1024→2048 扩容 `[WARN] Warning:` 触发了脚本不区分大小写的 `WARNING:` 告警正则，属既有良性日志） |
| `test-imagination-beast.ps1`（含 Section `13b-2`） | **PASS** | **PASS** | `ThingsImaginationBeast action regression: PASS` |
| `test-depths.ps1 -ColumnRulesOnly` | **PASS (191 断言)** | **PASS (191 断言)** | 含 `[top, middle, bottom]` 与空 `CombatState` 回归 |
| `test-journey-train.ps1 -OnlyParallel` | **PASS (146 渲染 / 50 断言)** | **PASS (50 断言)** | `3.27–3.44 ms/frame` |
| 实机 2P 回环 ENet 复测（`08f97ea1` 裁剪存档） | **PASS (`7/7` 校验和一致)** | — | Host/Client 同达 Turn 2，`P0=46/70`、`P1=67/75`，双端同步伤前消耗 `ThingsPorcelainSeal`，`id=5 (After enemy turn end)` 校验和 **`1911889350 == 1911889350`**，0 不同步 |
| 实机 1920×1080 视觉复核（`燃煤胃炉` 平行列车） | **PASS** | — | 首拍发现 980px 过宽血条 → 修复 `ParallelCarHpBarBounds` → 二拍确认紧凑居中无遮挡 |
| 隔离与不触碰检查 | **PASS** | — | `Version=3.0.5`、`build/`、`dist/`、Steam `mods/` 与并发代理文件零变更 |
