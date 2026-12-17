# 2026-12-18 `v3.3.2` 纯热修：8 份玩家日志与 8 条 F2 队列全量排查及冰窖商店 / 四体能力窃取 / 长廊骨骼释放修复报告

> **发布版本**：`3.3.2`（基于 `v3.3.1` 提交 `b3041012` 的干净隔离热修基线，严格排除未合入的独立工厂 / 充能球 / 新卡牌 WIP 内容；统一包模型数 `v111.1=532` / `v115.0=543` 与 `v3.3.1` 完全一致）  
> **适配游戏版本**：`v0.111.0 / v0.111.1`（正式版）与 `v0.115.0`（测试版），生产 C# 零新增 `#if`  
> **实机验收图**：[`v332_live_v0115_verify_20261218.png`](../previews/v332_live_v0115_verify_20261218.png)

---

## 一、8 份玩家提交日志 / 压缩包审计汇总（`0` 项 `v3.3.1` 本模组缺陷）

| 来源文件 | 平台 / 游戏版本 | `STS2_Things` 状态 | 归因结论 |
| --- | --- | --- | --- |
| `godot(1).log` | Android `STS2Mobile` / `v0.115.0` | 未安装 | 第三方 `ModConfig` / `DamageMeter` `InvalidProgramException`、`BaseLib` `steam_api64` `DllNotFoundException`、`RitsuLib` 可选 `CreateForTest` |
| `godot (16).log` | Windows / `v0.115.0` | `v3.3.1`（`0` 报错） | 外部 `Watcher` / `TheShame` / `TreasureVault` PCK 加载异常、`LoneCrescentBellona` `KeyNotFoundException`、`wtw` / `figure_Saya` `SavedProperty` 告警 |
| `godot (17).log` | Android `STS2Mobile` / `v0.115.0` | 未安装 | 外部 `ModConfig` / `DamageMeter` / `BaseLib` / `Herta` 安卓适配报错 |
| `godot(2).log` | Android `STS2Mobile` / `v0.115.0` | 未安装 | 外部 `BattleWear.HeavyAttackGate..cctor`（`MissingFieldException: AttackCommand._singleTarget`）及 `succubusIroncladHpWear` |
| `godot2026-12-15T18.00.42.log` | Android `STS2Mobile` / `v0.115.0` | 未安装 | 外部 `ModConfig` / `BaseLib` / `NetBridge` / `Herta` 安卓适配报错 |
| `godot (15).log` | Windows 2P Steam 主机 / `v0.115.0` | `v3.3.1`（全程 10+ 幕内遭遇/事件/药水 `0` 报错 `0` 不同步） | Act 3 `SHAME_ACT` 3 次 `StateDivergence` 唯一差异为 `EVENT.SHAME_MISPRINT_LINE` 复制的两张 `CARD.BIG_BANG` 缺少客户端 `TheShameEventCardStateV2` 属性（主机 `TheShame v2.1.8` 且标 `NeedsUpdate`；本模组附魔双端 100% 一致） |
| `sts-jvm-logs-export-20261217-121046.zip` | Android Slay the Amethyst / `v0.115.0` | `v3.3.1`（4 场均 `errors=[]`、`0` 本模组报错） | `libgodot_android.so` `GLThread` 退出空指针 `SIGSEGV`（3 次）+ `AmethystRuntimeCompat` `FontVariation` 已释放异常（×60）+ `Graveyard` ASTC / Mali 16 采样器限制 / `TurnRewindMp` |
| `sts2-logs-6678029304194909955.zip` | Android `STS2Mobile` / `v0.115.0` | 旧版 `v3.0.0`（未更新至 `v3.3.1`） | 旧版 `STS2-RitsuLib 0.6.16` `UnlockState..ctor` `MissingMethodException`（×29，主阻断崩溃）及旧版 `STS2_Things v3.0.0` `MerchantSynchronizer` 构造签名漂移（已在 `v3.2.0` 修复） |

---

## 二、8 条 F2 队列全量分流汇总（`2` 条确认修复 `3` 项真实 Defect，`6` 条外部 / 非缺陷）

| F2 报告 ID | 分类结论 | 说明 |
| --- | --- | --- |
| `4d867efc-5a20-404c-a84a-f2b5d16e73e8` | **`fixed_in_version = 3.3.2`（P0）** | 第三幕冰窖商店静态冰膜贴图被 `AssetCache.UnloadAssets` 释放后未做 `IsInstanceValid` 校验，二次进店于 `NMerchantInventory.Open()` 抛 `ObjectDisposedException` 中断原版 `LordsParasol` 掠夺 |
| `4689cc2f-f58e-48e0-a98b-751d0196c230` | **`fixed_in_version = 3.3.2`（P0 + P1）** | ① `LotmMod` 将 `ThingsTetraRefoldPower` 窃取到玩家身上时，无条件 `ShouldStopCombatFromEnding() => true` 导致击败所有敌人后战斗卡死不结算；② 同报告 `fault-08bfcb38-31`：`NJourneyCorridorBackground.UnbindActor` 访问已被外部换肤模组（`YUWatcherForms`）或退回主菜单释放的 `SpineBody` `Node2D` 抛 `ObjectDisposedException` |
| `ebc893ae-e621-4193-b213-bb7cb6310d87` | `external_mod` (`VEA`) | `CARD.ZAP` 触发 `ThunderPower.AfterOrbEvoked` `ArgumentNullException("source")`；原版 `v0.115.0` `LightningOrb.Evoke` 不可返回 `null`，本模组未补丁任何充能球/雷电钩子，仅因 `CardModel.OnPlayWrapper` 帧被误归因 |
| `6ab8cef8-3c73-46e7-ab57-5b2fabfb2852` | `external_mod` (`STS2-RitsuLib`) | `CARD.STS2MOD-EVER_FORWARD` 虚无消耗于 `Hook+<AfterCardExhausted>d__17.MoveNext_Patch1` 空引用；`STS2-RitsuLib v0.6.23` 为唯一补丁持有者 |
| `b337578a-03f8-4393-aea6-0f3c63b55cdd` | `external_mod` (`Kafka`) | `Kafka v0.12.11` `FixArchitectLoadDialogue.Postfix` 在 `v0.115.0` 调用已移除的 `CharacterStats.get_TotalWins()` |
| `742cbcdb-bcfc-4275-88e0-5487a26eda64` | `external_mod` (`TheShame`) | `TheShame v2.1.8` `ShameKlotskiScreen` 释放后 `FontVariation` 访问异常 |
| `bb547331-e7aa-4415-9b12-a282050b5241` | `not_a_bug` | 纯功能建议（希望地图横路扣费可选配置，零程序缺陷） |
| `33b69ae4-76d9-4155-99b3-f875836eb91b` | `not_a_bug` | 极速模式 / 变速模组下 `ThingsImaginationBeast` 死亡动画按预期跳过 |

---

## 三、3 项缺陷根因与工程修复明细

### 1. P0：冰窖商店静态贴图 `ObjectDisposedException` 导致二次进店中断 `LordsParasol`（F2 `4d867efc`）
- **根因**：`JourneyRailIceCellarAssetPreloadPatch` 将 7 张 `ice_veil_*.png` 加入 `NStandardMerchantRoom.AssetPaths`，`NJourneyRailFrozenSlotVisual.EnsureTexturesLoaded()` 将 `ResourceLoader.Load(..., CacheMode.Reuse)` 返回的 `CompressedTexture2D` 缓存到 7 个 `static` 字段中。离开首家冰窖商店后，原版 `AssetCache.UnloadAssets -> DisposeAtEndOfFrame` 会释放房间预载资源句柄；同局第二次进入冰窖商店时，`EnsureTexturesLoaded()` 仅判断 `== null` 未校验 `GodotObject.IsInstanceValid`，导致 `AttachToSlot` 与 `NMerchantInventory.Open()` 抛 `ObjectDisposedException`，直接打断原版 `LordsParasol.PurchaseEverythingLocked` 的扫货循环。
- **修复**：
  - [`STS2_Things/Visuals/NJourneyRailFrozenSlotVisual.cs`](../../STS2_Things/Visuals/NJourneyRailFrozenSlotVisual.cs)：新增 `LoadValidTexture(ref Texture2D? slot, string path)`（`IsInstanceValid` 校验 → `CacheMode.Reuse` → 失效时回退 `CacheMode.Ignore`），更新 `HasAllBlockTexturesLoaded()` / `HasValidCachedBlockTextures()`，并对 `AttachToSlot`、`AttachToMockContainer` 与 `_Ready` 的 `Sprite2D.Texture` 赋值加有效性守卫。
  - 同类房间贴图 / 着色器加载加固：[`NJourneyRailIceCellarRoomVisual.cs`](../../STS2_Things/Visuals/NJourneyRailIceCellarRoomVisual.cs)、[`NJourneyRailIceCellarShopVisual.cs`](../../STS2_Things/Visuals/NJourneyRailIceCellarShopVisual.cs)、[`NJourneyRailChestVisual.cs`](../../STS2_Things/Visuals/NJourneyRailChestVisual.cs)、[`NJourneyCorridorChestVisual.cs`](../../STS2_Things/Visuals/NJourneyCorridorChestVisual.cs) 统一补齐 `IsInstanceValid` + `CacheMode.Ignore` 回退。
  - [`STS2_Things/Hooks/JourneyRailIceCellarMerchantPatch.cs`](../../STS2_Things/Hooks/JourneyRailIceCellarMerchantPatch.cs) 与 [`STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs`](../../STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs)：所有纯表现层商店 / 宝箱 Harmony 钩子均包裹 `try/catch`（`Log.Warn`），确保皮肤异常永不中断 `LordsParasol` 等原版核心玩法逻辑。

### 2. P0：四体及同类敌方复活 / 分裂能力被窃取或移除后战斗软锁（F2 `4689cc2f` Part A）
- **根因**：原版 `Hook.ShouldStopCombatFromEnding` 会同时遍历敌我双方生物上的全部 `PowerModel`。`ThingsTetraRefoldPower.ShouldStopCombatFromEnding()` 与 `ThingsSoulRoesPower.ShouldStopCombatFromEnding()` 此前无条件返回 `true`，且死亡移除 / 致命触发钩子未限定持有者必须为对应敌方怪物。当第三方模组（如 `LotmMod`）将该能力窃取至玩家身上，或在四体倒地等待重构时剥离该能力，战斗永远无法结算。
- **修复与实机拦截的二次时序闭环**：
  - [`STS2_Things/Powers/ThingsTetraRefoldPower.cs`](../../STS2_Things/Powers/ThingsTetraRefoldPower.cs)：新增 `CanRefoldOwner()`（校验 `IsMutable && Owner is { Side: CombatSide.Enemy, Monster: ThingsTetraConstruct construct } && (!construct.IsHexaForm || _isReviving) && Owner.CombatState?.Enemies.Contains(Owner) == true`），收口全部 5 个死亡 / 结算钩子；新增 `AfterRemoved(Creature oldOwner)`，若能力在四体 0 HP 倒地待重构状态被外部强行移除，立即清理残骸并解除结算锁。
  - [`STS2_Things/Monsters/ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs)：新增 `HasActiveRefoldPower()` 收口 `ShouldDisappearFromDoom`、`DeathSfx` 与 `GenerateAnimator` 死亡触发；`RefoldMove` 缺失 `refoldPower` 时直接清理不再复活；并在实机 `v0.115.0` 复测中捕获并修复了 `RefoldMove` 先调 `CompleteRevive()` 再 `SetMaxHp/Heal` 导致 `IsOverOrEnding` 误判跳过六体二阶的时序缺陷（现将 `CompleteRevive()` 严格置于 `CreatureCmd.Heal` 之后）。
  - 同类敌方能力全量收口：[`ThingsSoulRoesPower.cs`](../../STS2_Things/Powers/ThingsSoulRoesPower.cs)（`CanSpawnRoes()`）、[`ThingsCrumblingPillarPower.cs`](../../STS2_Things/Powers/ThingsCrumblingPillarPower.cs)（`IsActiveOnEnemyPillar()` + `AfterRemoved`）、[`ThingsCelestialCyclePower.cs`](../../STS2_Things/Powers/ThingsCelestialCyclePower.cs) 与 [`ThingsChromaticFissionPower.cs`](../../STS2_Things/Powers/ThingsChromaticFissionPower.cs)。

### 3. P1：`NJourneyCorridorBackground.UnbindActor` 访问已释放 `SpineBody` `Node2D` 报错（F2 `4689cc2f` Part B / `fault-08bfcb38-31`）
- **根因**：`NJourneyCorridorBackground` 在裁剪、材质重申、绑定与 `UnbindActor` 4 处直接调用 `SpineBody.GetNormalMaterial()` / `SetNormalMaterial(...)` 而未校验 `GodotObject.IsInstanceValid(spineBody.BoundObject)`，当第三方形态换肤模组替换玩家 `SpineSprite` 或退回主菜单拆树时触发 `ObjectDisposedException`。
- **修复**：
  - [`STS2_Things/Visuals/NJourneyCorridorBackground.cs`](../../STS2_Things/Visuals/NJourneyCorridorBackground.cs) 与 [`NJourneyTrainBackground.cs`](../../STS2_Things/Visuals/NJourneyTrainBackground.cs)：新增 `IsSpineBodyValid`、`TryGetNormalMaterial` 与 `TrySetNormalMaterial`（同时校验 `BoundObject` 与目标材质有效性并捕获 `ObjectDisposedException`），在 `UpdateActorLighting` 裁剪已替换骨骼并支持自动重绑，`RestoreAllActorBindings` / `RestoreAndCleanupActorBindings` 用 `finally` 确保清理完整。
  - 同类骨骼读取加固：[`NHumanFaceColumnVisuals.cs`](../../STS2_Things/Visuals/NHumanFaceColumnVisuals.cs)、[`NImaginationBeastFormMorph.cs`](../../STS2_Things/Visuals/NImaginationBeastFormMorph.cs)、[`NImaginationDeathController.cs`](../../STS2_Things/Visuals/NImaginationDeathController.cs)。

---

## 四、回归探针与 `v0.115.0` 隔离实机验收

- **新增 3 组专项回归**（[`tools/ThingsConfigProbe/BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)）：
  1. `VerifyIceCellarDisposedTextureReloadAndGuard`：主动 `Dispose()` 全部静态冰窖冰膜贴图 → 校验检测失效 → 触发重载 → 挂载模拟槽并校验前后 `Sprite2D.Texture` 均有效。
  2. `VerifyCorridorBackgroundDisposedSpineGuard`：释放 `MegaSprite.BoundObject` `Node2D` 后验证 `IsSpineBodyValid == false` 且 `TryGetNormalMaterial` / `TrySetNormalMaterial` 零异常返回 `false`。
  3. `VerifyEnemyRevivePowerBuffTheftAndRemovalAsync`：完整覆盖敌方四体正常保活、窃取至玩家后 5 个敌方能力均不阻断战斗结束、四体 0 HP 倒地后被移除能力自动清除残骸、以及 `RefoldMove` 中段（`IsHexaForm=true`、`HP=0`、`_isReviving=true`）继续保活直至回血完成。
- **双版本全量验证矩阵**：
  - `build.ps1 -TargetVersion v115.0` & `v111.1`：`0` 警告 / `0` 错误、`verify_project.py PASS`、`verify_pck.gd PASS`、`verify_fmod.py PASS`、`SavedProperty PASS (48 types)`、`Harmony target probe PASS (3.3.2.0)`。
  - `build-unified.ps1` + `UnifiedPackageProbe`：`v111.1 (models=532)` & `v115.0 (models=543)`（与 `v3.3.1` 精确一致，确认零 WIP 模型混入）；`validate_mod.py --strict` `0 errors / 0 warnings`。
  - `test-things-config.ps1`：`v115.0 -BugfixOnly`（`BUGFIX_HEADLESS_CORE_PASS groups=11`）& `v111.1` 全量（`BUGFIX_REGRESSIONS_PASS groups=27` + `BUGFIX_REGRESSIONS_ASYNC_PASS groups=2` + `Multiplayer config PASS` + `Config bulk actions & share code PASS`）。
  - `test-journey-map.ps1 (v111.1)` 5/5 PASS；`test-unified-startup.ps1 (v111.1)` `models=2192` 全绿。
- **`v0.115.0` 隔离实机端到端验收**（实例 `654e6dda8035`，零模组报错加载 `STS2_Things v3.3.2 (v115.0)`）：
  - 进入 `ACT.THINGS_JOURNEY` / `ENCOUNTER.THINGS_TETRA_CONSTRUCT_WEAK`，控制台为铁甲战士施加 `POWER.THINGS_TETRA_REFOLD_POWER`（复刻第三方窃取场景），击杀一阶四体 → 正常倒地进入 `REFOLD_MOVE` → 结束回合后成功重构展开为二阶六体（`90/90 HP`、`HEXA_STRIKE_MOVE`、`Artifact 2`）→ 击杀六体后立即正常弹出 `NRewardsScreen` 战斗胜利界面，全程日志 0 本模组报错。

![v3.3.2 v0.115.0 隔离实机验收：铁甲战士持有窃取的几何重构能力面对正常展开的二阶六体](../previews/v332_live_v0115_verify_20261218.png)
