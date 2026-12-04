# 玩家反馈三项 Bug 排查与修复报告（2026-12-03）

本报告记录针对三项玩家反馈问题的源码与反编译根因调查、修复实现与双版本（`v0.111.1` / `v0.114.0`）回归验证结果：

1. **滤渣溶剂（`ThingsSiftingTonic`）**：无法获得格挡 / 疑似部分第三方模组状态牌判定异常；
2. **RitsuLib 模组设定入口**：点击后卡顿、不弹出界面，需手动按返回键才露出配置页；
3. **同炉暖酿（`ThingsHearthsideBrew`）及同类多人药水**：单人局不合理出现多人团队向药水。

---

## 一、成品预览与改动清单

### 1.1 配置页「遗物与药水」分页（Tab 2）懒构建实机渲染定格

![Tab 2 遗物与药水配置页实机渲染](../previews/settings-tab2-coop-potions-20261203.png)

*上图为 `UnifiedStartupProbe` 在 `v114.0` 真实 Godot Viewport 下模拟鼠标依次点击 Tab 1 / 2 / 3 / 0 / 2 后捕获的 Tab 2 定格图：全部 3 件遗物与 21 瓶药水按需懒加载渲染正常，`Hearthside Brew`（同炉暖酿）与 `Shared Kettle`（共鸣茶汤）下方均带有「`Co-op` / 多人」蓝色标签。*

### 1.2 核心修改文件清单

| 模块 | 文件 | 修改摘要 |
| --- | --- | --- |
| 滤渣溶剂 | `STS2_Things/Potions/ThingsSiftingTonic.cs` | 放宽状态/诅咒牌判定（兼容 `Type`、`Rarity`、`StatusCardPool/CurseCardPool` 与安全 `VisualCardPool`）；移除非原版 `is { success: true }` 严苛门控，改为检测消耗结果或牌已离开手牌/进入消耗堆/移出状态并按原版 `SecondWind` 模式逐张调用 `CreatureCmd.GainBlock(target, DynamicVars.Block, null)`；新增 `PassesCustomUsabilityCheck` 在单人局手牌无可选状态/诅咒牌时禁止空喝（多人局仍可投掷队友）。 |
| RitsuLib 入口与遮挡 | `STS2_Things/Config/RitsuLibInteropProvider.cs` | 在 `SceneTree` 运行时延帧调度 `ThingsSettingsNavigator.OpenActive()`，避免在 RitsuLib 按钮回调与 `context.RequestRefresh()` 中途变更覆盖栈。 |
| 覆盖栈收起 | `STS2_Things/UI/Config/ThingsSettingsNavigator.cs` | 新增零第三方符号耦合的 `DismissOverlaySubmenuStacks()` / `DismissOverlaySubmenuStacksInRoot()`，打开原生配置页前自动收起挂在 `NGame` 下（排除 `RootSceneContainer`）且处于 `CanvasLayer.Layer > 0` 的打开中 `NSubmenuStack`，并在覆盖层焦点的 `CallDeferred` 之后补做一次 `ActiveScreenContext` 更新与焦点回归。 |
| 配置页首开卡顿 | `STS2_Things/UI/Config/NThingsSettingsSubmenu.cs` | 将 Tab 1（遭遇）、Tab 2（遗物与药水）、Tab 3（事件）改为首次切页时懒构建（`EnsureTabBuilt`）；刷新列表拆分为按分页维护与脏标记刷新（`_tabRefreshActions` / `_tabDirty`），消除首次打开同步加载 63 张全幅事件原画 PNG 与 3 次全量 `RefreshAll()`；为 `IsCoopOnly` 药水砖块渲染蓝色「多人 / Co-op」角标。 |
| 多人药水门控 | `STS2_Things/Core/Models/ThingsPotionModel.cs`、`Potions/ThingsHearthsideBrew.cs`、`Potions/ThingsSharedKettle.cs`、`Hooks/PotionContentPatches.cs` | 新增 `ThingsPotionModel.IsMultiplayerOnly` 并在 `ThingsHearthsideBrew`（同炉暖酿）与 `ThingsSharedKettle`（共鸣茶汤）覆写为 `true`；在 `PotionFactory.GetPotionOptions(Player)` 与 `SharedPotionPool.GetUnlockedPotions(UnlockState)`（进行中单人局）实施双层过滤，完整覆盖常规奖励/商店/炼药/熵酿与 6 个直读共享药水池的原版事件，同时保持 `NPotionLab` 图鉴可见与既有存档反序列化不受影响。 |
| 配置目录与本地化 | `STS2_Things/Config/ThingsSettingsCatalog.cs`、`localization/{zhs,eng}/settings_ui.json` | 为 `PotionConfigItem` 增加 `IsCoopOnly` 并标记 `hearthside_brew` 与 `shared_kettle`；同步更新 `settings_ui.json` 标题并补齐缺失的 `POTION_SHARED_KETTLE_ENABLED` / `POTION_NEGENTROPY_ENABLED` 键。 |
| 自动化回归探针 | `tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`、`tools/UnifiedStartupProbe/UnifiedStartupProbeNode.cs` | 补齐滤渣溶剂单/多人可用性、第三方伪状态/诅咒牌识别、第三方空返回 `CardCmd.Exhaust` 补丁兼容、多人药水双路径门控与图鉴放行、配置页懒加载断言、21 瓶药水懒渲染断言以及 `CanvasLayer(Layer=100)` 覆盖栈收起契约测试。 |

---

## 二、根因分析与设计决策

### 2.1 问题 1：滤渣溶剂（`ThingsSiftingTonic`）不能获得格挡

经对照原版 `v114.0` 与 `v111.1` 的 `CardSelectCmd.FromHand`、`NPlayerHand.SelectCards`、`CardCmd.Exhaust`、`CardPileCmd.Add`、`CreatureCmd.GainBlock` 以及本模组全部 337 处 Harmony 补丁，纯原版 + 本模组状态下 9 张自制状态牌与原版状态/诅咒牌均可正常消耗得格挡，但 `ThingsSiftingTonic.cs` 存在三处脆弱点，在安装第三方模组或特定手牌场景下会表现为「不能获得格挡」：

1. **筛选条件仅认 `CardType`**：原版卡牌外观底框/横幅由 `CardRarity` 与 `VisualCardPool` 决定，与 `CardType` 独立。若第三方模组构造状态/诅咒牌时设置了 `CardRarity.Status`/`Curse` 或加入 `StatusCardPool`/`CurseCardPool` 却遗漏 `CardType`，原 `card.Type is CardType.Status or CardType.Curse` 会全部过滤掉；且 0 张匹配时 `CardSelectCmd.FromHand` 直接返回空集合、静默消耗药水并给 0 格挡。
2. **非原版的 `is { success: true }` 判成功门控**：原版所有「消耗并触发效果」的卡牌/药水（`SecondWind`、`Ashwater`、`Purity`、`FiendFire`、`Optimism` 等）均不检查 `CardCmd.Exhaust` 的 `CardPileAddResult.success`。一旦第三方模组补丁 `CardCmd.Exhaust`/`CardPileCmd.Add` 返回 `null`/默认结构体，或自定义状态牌在消耗流程中移出状态，就会出现牌已消耗但 `exhaustedCount == 0` 导致 0 格挡。
3. **缺少单人空喝防护**：未覆写 `PassesCustomUsabilityCheck`，单人局手牌无可选牌时仍可点击饮用导致白白浪费。

**修复策略**：
- 扩展 `ThingsSiftingTonic.IsEligibleStatusOrCurse(CardModel?)` 依次匹配 `CardType`、`CardRarity`、`StatusCardPool/CurseCardPool.AllCardIds` 以及带异常保护的 `VisualCardPool`（避免未注册进任何卡池的第三方牌在访问 `CardModel.Pool` 时抛出 `InvalidProgramException`）；
- 消耗后以 `result is { success: true } || card.Pile?.Type == PileType.Exhaust || card.HasBeenRemovedFromState || card.Pile?.Type != PileType.Hand` 判定，并在存活且未结束战斗时对齐原版 `SecondWind` / `BlockPotion` 逐张调用 `CreatureCmd.GainBlock(target, DynamicVars.Block, null)`；
- 覆写 `PassesCustomUsabilityCheck`：多人局（`Players.Count > 1`）保持可用以便投掷队友，单人局仅当战斗中且手牌存在至少 1 张符合条件的状态/诅咒牌时启用饮用按钮。

### 2.2 问题 2：RitsuLib 设置入口卡顿且不弹出界面，需按返回键才出现

反编译实装版创意工坊 `STS2-RitsuLib`（`v0.6.16`，`shared/STS2-RitsuLib.Settings.dll` 与 `compat/0.114.0/STS2-RitsuLib.Runtime.dll`）后 100% 定位双根因：

1. **层级遮挡（`CanvasLayer Layer = 100` vs 原生 `Layer = 0`）**：
   - RitsuLib 在 `NGame.Instance` 下挂载 `RitsuOverlayHost`，并在 `WorkspaceCanvasLayer`（`CanvasLayer.Layer = 100`）内维护独立的 `RitsuOverlaySubmenuStack`（`_fixedStack`，`ZIndex = 70`）与不透明遮罩 `_fixedBackdrop`（`ZIndex = 60`，`MouseFilter = Stop`），同时通过 `RitsuOverlayActiveScreenPatch` 劫持 `ActiveScreenContext.GetCurrentScreen()`。
   - 点击「打开琐事配置页面」时，`ThingsSettingsNavigator.OpenActive()` 将 `NThingsSettingsSubmenu` 推入 Layer 0 的原版菜单栈（`NMainMenu.SubmenuStack` 或 `NRun.GlobalUi.SubmenuStack.Stack`），整个界面完全被遮盖在 Layer 100 之下；玩家手动点击返回或按 ESC 弹掉 `_fixedStack`、触发 `RitsuOverlayHost.OnFixedStackModified()` 隐藏 Layer 100 后，底层已打开的琐事配置页才显露出来。
   - **架构权衡**：不将 `NThingsSettingsSubmenu` 直接推入 RitsuLib 的 `_fixedStack`，因为「恢复全部默认设置」会通过 `NModalContainer` 在 Layer 0 弹出确认框（在 Layer 100 下会被遮挡并锁死热键），且对局内不会触发 `NCapstoneContainer.Open` 暂停战斗。正确方案是先收起打开中的高层 `CanvasLayer (Layer > 0)` 覆盖子菜单栈，再推入原生栈，并利用 FIFO 顺序的 `CallDeferred` 在 RitsuLib 的 `RestoreBackgroundFocus()` 之后把焦点归还给 `NThingsSettingsSubmenu`。
2. **首次打开同步卡顿**：
   - `NThingsSettingsSubmenu._Ready()` 此前在首帧一次性构建全部 4 个分页（含 63 张完整事件原画 PNG、20 张 Boss 徽章、40 张遭遇卡、21 瓶 `NPotion`、3 件 `NRelic`、150+ 选择框），且 `_Ready()` → `OnSubmenuOpened()` → `OnSubmenuShown()` 连续触发 3 次全量 `RefreshAll()`（189 次事件概率重算）。
   - 改为仅在 `_Ready()` 构建 Tab 0、Tab 1–3 按需在 `SwitchTab` 懒构建，按分页记录刷新回调与脏状态，并将首次打开的 `RefreshAll()` 合并为单次。

### 2.3 问题 3：同炉暖酿与共鸣茶汤仅限多人局出现

对照原版 `v114.0` 与 `v111.1` 源码确认：
- 原版药水系统不存在 `MultiplayerConstraint`（且原版 67 瓶药水中无任何 `TargetType.AllAllies` 药水；原版全部 43+ 张 `AllAllies` 卡牌均设为 `CardMultiplayerConstraint.MultiplayerOnly`）。
- 原版药水生成存在**两条独立路径**：
  - **路径 A**：`PotionFactory.GetPotionOptions(Player)`（覆盖战斗奖励、商店、炼药、熵酿、水晶球及本模组所有事件/道具）；
  - **路径 B**：6 个原版事件直接调用 `SharedPotionPool.GetUnlockedPotions(UnlockState)`（`Wellspring`、`TheLegendsWereTrue`、`PotionCourier`、`BattlewornDummy`、`EndlessConveyor` 以及 `v114.0` 新增的 `WuppyInTrouble`），绕过了 `PotionFactory`。
- 本模组两瓶共享多人向药水（`ThingsHearthsideBrew` 同炉暖酿、`ThingsSharedKettle` 共鸣茶汤）经确认一并设为 `IsMultiplayerOnly => true`，通过 `PotionFactoryOptionsPatch` + `SharedPotionPoolUnlockedPotionsPatch` 双层过滤单人局，同时保证 `ModelDb.AllPotions` / `NPotionLab` 图鉴（`UnfilteredPotionLabScopePatches`）与既有存档读取不受影响。

---

## 三、验证矩阵与结果

所有验证均在离线编译、静态源码检查与隔离探针环境中执行，未改动玩家主游戏 `mods/` 或存档：

| 验证项 | 目标版本 | 结果 | 覆盖范围 |
| --- | --- | --- | --- |
| `scripts/verify_project.py` (`verify_source`) | 源码 | **PASS** | 全量配置契约、零 RitsuLib/BaseLib 越界引用检查、`eng`/`zhs` 本地化键一致性 |
| `dotnet build STS2_Things.csproj -c Release` | `v114.0`、`v111.1` | **PASS**（0 警告 0 错误） | 双目标兼容编译 |
| `HarmonyTargetProbe` | `v114.0`、`v111.1` | **PASS** | 含新增 `PotionFactoryOptionsPatch` 在内的全部 Harmony 目标绑定与 `SavedProperty` 缓存契约 |
| `ThingsConfigProbe --potions-only` | `v114.0`、`v111.1` | **PASS** | 滤渣溶剂单/多人 `PassesCustomUsabilityCheck`、第三方伪状态/诅咒牌识别、第三方空返回 `CardCmd.Exhaust` 补丁下正常获盾；同炉暖酿与共鸣茶汤在单/多人 `PotionFactory`、进行中单人 `SharedPotionPool` 与 `NPotionLab` 放行范围的全部断言 |
| `RitsuLibInteropProbe`（实装 Workshop `STS2-RitsuLib.Settings.dll`） | `v114.0`、`v111.1` | **PASS** | 真实 RitsuLib 注册启动器页、按钮动作触发、值访问器、可见性与多人锁定往返 |
| `UnifiedStartupProbe`（双版本统一引导包 + 真实 PCK） | `v114.0`（含 GPU 实机渲染捕获）、`v111.1` | **PASS** | 原生 `ModManager` 加载、21 瓶药水图集、首次打开懒构建 `[true,false,false,false]`、真实 Viewport 鼠标切换 4 分页、Tab 2 懒渲染 21 瓶 `NPotion`、`CanvasLayer(Layer=100)` 覆盖栈收起且不影响 Layer 0 与 `RootSceneContainer`、Tab 2 渲染截图视觉自审 |

### 剩余未覆盖层级说明
- 本轮验证均完成于编译、原生探针与 Godot 视口渲染层；尚未启动完整 Steam 游戏客户端联机或进入带第三方模组的实时对局人工实操（因仅做代码修复与探针回归，未安装至主游戏目录亦未发布更新）。
