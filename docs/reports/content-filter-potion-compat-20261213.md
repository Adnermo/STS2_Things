# 内容过滤器模组（`Sts2CardGuard v0.9.3`）局内药水过滤崩溃排查与兼容修复报告（2026-12-13）

> **目标外部模组**：Steam 创意工坊 `3755719310` — **内容过滤器（卡牌/遗物/药水/事件）**（`Sts2CardGuard v0.9.3`，作者 `inggom`）  
> **测试环境**：隔离 `v0.115.0`（`5b7e59a8`）与 `v0.111.1` 双版本；保持本模组版本号 **`v3.2.3`** 不变，未改动 `dist/` 与 Steam `mods/`，生产代码零新增 `#if`。

---

## 1. 复现与根因结论（共 3 项真缺陷）

通过对已订阅的 `Sts2CardGuard v0.9.3` 反编译源码审计，以及在隔离 `v0.115.0` 实机同时挂载 `STS2_Things v3.2.3 + Sts2CardGuard v0.9.3` 进行全禁药水（61/61）与部分禁药水（60/61）实测，共定位出 **3 个导致闪退/失效的独立根因**：

| 序号 | 归属 | 现象与日志堆栈 | 根本原因 | 处置方式 |
| :---: | --- | --- | --- | --- |
| **1** | 外部模组 `Sts2CardGuard v0.9.3` × 原版 `v0.114+`/`v0.115+` | 进入商店 100% 抛出 `NullReferenceException`：`NMerchantInventory.GetWrappedStockedSlotInRow` ← `SetWrappedHorizontalNeighbors` ← `UpdateHorizontalNavigation` ← `UpdateNavigation` ← `NMerchantRoom._Ready`（即使不装 `STS2_Things` 也会在 **0 瓶全禁** 或 **仅剩 1~2 瓶部分禁用** 时稳定触发） | 原版 `v0.114.0`/`v0.115.0` 重构了商店键盘/手柄导航，`GetWrappedStockedSlotInRow` 与 `GetClosestStockedSlot` 直接解引用 `slot.Entry.IsStocked` 未判空。而 `NMerchantInventory.Initialize` 仅对 `0..PotionEntries.Count - 1` 调用 `FillSlot`，未填满的 `NMerchantPotion` 子节点 `Entry == null` 且自身 `Visible == true`（即便 `_potionContainer.Visible == false`）。`Sts2CardGuard v0.9.3` 基于 `v0.111.1` 编写，仅修补了全禁时的 `GetAllSlots()`，未适配 `v0.114+`/`v0.115+` 导航与 1~2 瓶部分缺槽场景。 | **本模组提供引擎防崩兜底**：新增 [`MerchantSlotNullEntryGuard.cs`](../../STS2_Things/Hooks/DefensiveGuards/MerchantSlotNullEntryGuard.cs)（受设置页「底层引擎防崩护栏」开关控制），自动隐藏 `Entry == null` 槽位、从 `GetAllSlots` 过滤空槽，并对 `v0.114+`/`v0.115+` 导航方法做零分配快路径判空。 |
| **2** | 本模组 `STS2_Things` | 玩家在 `Sts2CardGuard` 中禁用本模组职业药水或全禁药水时，`IRONCLAD_POTION_POOL` 等职业池仍会漏出 `ThingsScaldingDraught`、`ThingsLancetVinegar` 等职业药水 | [`PotionContentPatches.cs`](../../STS2_Things/Hooks/PotionContentPatches.cs) 的 `CharacterPotionPoolUnlockedPotionsPatches.Postfix` 标记为 `[HarmonyPriority(Priority.Last)]`（`0`），执行顺序晚于 `Sts2CardGuard` 的 `PotionPoolModel_GetUnlockedPotions_Patch.Postfix`（`Priority.Normal = 400`），在过滤完成后把已禁用的职业药水重新补回了药水池。 | **本模组修复**：将 `CharacterPotionPoolUnlockedPotionsPatches.Postfix` 调整为 `[HarmonyPriority(Priority.First)]`（`800`），使本模组职业药水在所有下游过滤器之前注入，随后由 `Sts2CardGuard` 按单瓶禁令或模组包禁令统一过滤。 |
| **3** | 本模组 `STS2_Things` | 药水被全禁或部分禁用叠加黑名单耗尽时，触发本模组发药水事件直接抛出 `InvalidOperationException: Sequence contains no elements`（实机复现 `ThingsDivingBell.EnsurePrizesRolled` → `PotionFactory.CreateRandomPotionOutOfCombat` → `Enumerable.First`） | 原版 `PotionFactory.CreateRandomPotionOutOfCombat` 内部对 `CreateRandomPotionsOutOfCombat(...)` 直接调用 `.First()`；当过滤后可用药水为 0 时直接抛异常。本模组共有 13 个单瓶事件直接调用该接口、1 个多瓶事件未过滤 `null`、5 个事件未在空池时守卫 `new PotionReward(player)`。 | **本模组修复**：在 [`ThingsEventHelpers.cs`](../../STS2_Things/Events/ThingsEventHelpers.cs) 新增 `HasUnlockedPotions` 与 `TryCreateRandomPotionOutOfCombat`（正常池保持完全一致的 RNG 消耗，空池安全返回 `null`），并完成全部 19 个相关事件加固。 |

---

## 2. 本模组代码修改清单（零新增 `#if`）

1. **Harmony 优先级修复（1 处）**
   - [`STS2_Things/Hooks/PotionContentPatches.cs`](../../STS2_Things/Hooks/PotionContentPatches.cs)：`CharacterPotionPoolUnlockedPotionsPatches.Postfix` 由 `[HarmonyPriority(Priority.Last)]` 调整为 `[HarmonyPriority(Priority.First)]`。
2. **商店空槽防崩守卫（新增 1 文件，受 `FeatureDefensiveEngineGuardsEnabled` 开关门控）**
   - [`STS2_Things/Hooks/DefensiveGuards/MerchantSlotNullEntryGuard.cs`](../../STS2_Things/Hooks/DefensiveGuards/MerchantSlotNullEntryGuard.cs)：
     - `NMerchantInventory.UpdateNavigation`（`Prefix`, `Priority.First`）：隐藏五个商品容器（`_potionContainer`、`_relicContainer`、`_characterCardContainer`、`_colorlessCardContainer`、`_blitzContainer`）内所有 `Entry == null` 的 `NMerchantSlot`。
     - `NMerchantInventory.GetAllSlots`（`Postfix`, `Priority.Last`）：剔除 `null` 或 `Entry == null` 槽位（全部满槽时零分配）。
     - `NMerchantInventory.GetWrappedStockedSlotInRow` & `GetClosestStockedSlot`（`Prefix`, `Priority.First`，通过反射 `Prepare()` 仅在 `v0.114+`/`v0.115+` 存在该私有方法时挂载）：所有槽位均满时直接走原版实现；存在 `Entry == null` 时以 `slot?.Entry?.IsStocked == true` 安全遍历。
3. **空药水池事件安全封装与全量迁移（20 文件，0 处残留直调 `PotionFactory.CreateRandomPotionOutOfCombat`）**
   - 公共辅助：[`STS2_Things/Events/ThingsEventHelpers.cs`](../../STS2_Things/Events/ThingsEventHelpers.cs)（新增 `HasUnlockedPotions(Player?)` 与 `TryCreateRandomPotionOutOfCombat(Player, Rng, IEnumerable<PotionModel>?)`）。
   - 13 个单瓶事件迁移至 `TryCreateRandomPotionOutOfCombat`：
     `ThingsAstrolabeFork.cs`、`ThingsBitterQuarrel.cs`、`ThingsChronometerRig.cs`、`ThingsCrackedArmillary.cs`、`ThingsDivingBell.cs`（2 处）、`ThingsFadedMilestone.cs`（2 处）、`ThingsGildedScarabEvent.cs`、`ThingsLingeringAlembic.cs`、`ThingsLuggageRack.cs`、`ThingsSiltWinch.cs`、`ThingsSpikedDoor.cs`、`ThingsStarlightBarCar.cs`、`ThingsSunkenPostbox.cs`。
   - 1 个多瓶事件空值过滤：`ThingsPotionTasting.cs`。
   - 5 个 `new PotionReward(player)` 事件前置 `HasUnlockedPotions(player)` 守卫：
     `ThingsBilgeMines.cs`、`ThingsBronzeCauldron.cs`、`ThingsClamClaw.cs`、`ThingsForestPlinko.cs`、`ThingsHotWaxBox.cs`。
4. **双版本自动化回归测试**
   - [`tools/ThingsConfigProbe/BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)：新增 `VerifyPotionFilterCompatAndMerchantSlotGuard()`（同时接入 `Run()` `groups=24` 与 `RunHeadlessCoreRegressions()` `groups=8`），覆盖优先级验证、下游 `Priority.Normal` 禁用职业药水拦截、空池/全黑名单 `TryCreateRandomPotionOutOfCombat` 与 `HasUnlockedPotions`、以及 `NMerchantInventory` 空槽防崩守卫与实机 Harmony 补丁验证。

---

## 3. 验证结果总览

### 3.1 静态审计、双版本编译与自动化探针

| 检查项 | 结果 | 关键回执 |
| --- | :---: | --- |
| `python scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS`（零 `#if`、零残留） |
| `scripts/build.ps1 -TargetVersion v115.0 -Configuration Release` | **PASS** | `0w/0e`，`Merchant bargain presence: PASS`，`Unified SavedProperty cache contract: PASS (48 types)`，`Harmony target probe: PASS (3.2.3.0)`，DLL SHA-256 `0889D613D4A8F712337C2E3634FD352F08FC84AABC1FBCFD8B27CABFE366EC6B` |
| `scripts/build.ps1 -TargetVersion v111.1 -Configuration Release` | **PASS** | `0w/0e`，`Harmony target probe: PASS (3.2.3.0)`，DLL SHA-256 `2148548B8568F95B402A5DF8A50B1C45E9F11B732A49481596CB1251BAE700D7` |
| `scripts/test-things-config.ps1 -TargetVersion v115.0 -BugfixOnly` | **PASS** | `0w/0e`，`BUGFIX_HEADLESS_CORE_PASS groups=8`，`Things bugfix probe: PASS` |
| `scripts/test-things-config.ps1 -TargetVersion v111.1`（全套） | **PASS** | `0w/0e`，含药水开关与全套回归：`BUGFIX_REGRESSIONS_PASS groups=24`、`BUGFIX_REGRESSIONS_ASYNC_PASS groups=1`、`Things config probe: PASS` |

### 3.2 `v0.115.0` 隔离实机实测（挂载 `STS2_Things` + `Sts2CardGuard v0.9.3`）

在隔离实例 `5959f0dbb639` 上使用最新编译产物实测两大高危场景（测试后实例已干净关闭）：

1. **全禁药水（铁甲战士 + 公共池 61/61 全禁）**：
   - `sts2_game_diagnose` 确认补丁链为 `IroncladPotionPool.GetUnlockedPotions`: `STS2_Things (priority 800)` → `Sts2CardGuard (priority 400)`；4 个 `NMerchantInventory` 守卫全部精准挂载。
   - 日志确认 `POTION_POOL.IRONCLAD_POTION_POOL filtered: removed 2 blocked potion(s), 0 remain`（本模组职业药水不再泄漏）。
   - 进入并打开商店 **零 `NullReferenceException`**，3 个空药水槽全部隐藏；依次触发并交互 `THINGS_DIVING_BELL`（领取打捞奖励 +40 金）、`THINGS_POTION_TASTING`、`THINGS_ASTROLABE_FORK`、`THINGS_LINGERING_ALEMBIC`（点击药水选项）均 **零 `InvalidOperationException`**。
2. **部分禁用（仅放行 `POTION.FIRE_POTION` 1 瓶，其余 60/61 禁用）**：
   - 日志确认 `starved potion draw: 2 empty rarity roll(s) — substituted 0, dropped 2 (asked 3, returning 1)`。
   - 进入并打开商店 **零 `NullReferenceException`**，仅渲染 `MerchantPotion`（火焰药水，50 金），未填充的 `MerchantPotion2`/`MerchantPotion3` 自动隐藏；成功以 50 金购入火焰药水触发二次 `UpdateNavigation()` 仍 **零异常**。
   - 在仅剩 1 瓶药水池条件下触发 `THINGS_FADED_MILESTONE`（二次抽取叠加黑名单耗尽药水池），**零异常**。

#### 实机验收截图

**场景 A：全禁药水（0/61）打开商店 — 零闪退、无幽灵槽位**

![全禁药水打开商店验收图](../previews/content_filter_fullban_shop_20261213.png)

**场景 B：仅放行 1 瓶火焰药水（1/61）打开商店 — 正常展示 1 瓶且隐藏 2 个空槽、可正常购买**

![仅放行1瓶药水打开商店验收图](../previews/content_filter_1potion_shop_20261213.png)

---

## 4. 仍属 `Sts2CardGuard v0.9.3` 自身边界的提示（外部模组范畴）

以下边缘情形由 `Sts2CardGuard v0.9.3` 与原版游戏代码交互产生，超出 `STS2_Things` 自身逻辑边界（如玩家遇及需等待内容过滤器作者更新或调整过滤配置）：

1. **未全解锁档案仅禁用公共药水池**：`Sts2CardGuard` 的 `AnyPotionAllowedFor` 遍历的是 `pool.AllPotions` 而非 `GetUnlockedPotions(UnlockState)`。若某角色职业药水尚未通过 Epoch 解锁且玩家禁光了公共药水池，其 `IsFullyBannedFor` 会误判为 `false`，导致原版 `PotionReward.Populate` / `炼制药水（Alchemize）` / `混沌药水（EntropicBrew）` / `脆弱蕨叶（DelicateFrond）` 等直接调用原版空池逻辑抛 `InvalidOperationException`。
2. **仅保留局外药水（如水果汁、瓶中精灵）时在战斗中触发随机药水**：这类药水 `CanBeGeneratedInCombat == false`，而 `IsFullyBannedFor` 为 `false`，战斗中打出原版 `炼制药水（Alchemize）` 时 `PotionFactory.CreateRandomPotionInCombat` 仍会因候选集为空抛 `InvalidOperationException`。
3. **仅禁光某一稀有度（如禁光全部稀有药水）**：触发原版 `CrystalSpherePotion.ToReward` 等按固定稀有度抽药水逻辑时，可能因 `rng.NextItem(items)` 返回 `null` 抛 `NullReferenceException`。
4. **`Sts2CardGuard` 内部初始化顺序**：其 `MainFile.Initialize` 先执行 `[HarmonyPatch]`（含 `MerchantInventory_GetDefaultPotionEntries_FullBan_Patch`）再手动注册 `PotionFactory_CreateRandomPotions_FullBan_Patch`，在 JIT 内联情况下全禁商店主要依赖其 `MerchantInventory` Postfix 兜底而非 `PotionFactory` 前缀短路。
