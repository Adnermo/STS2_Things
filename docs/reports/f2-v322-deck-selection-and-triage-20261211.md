# `v3.2.2` F2 反馈全量分流与选牌空选取消 / F2 重试文案修复交付（2026-12-11）

- **日期**：2026-12-11
- **版本**：`STS2_Things v3.2.2`（`min_game_version: v0.111.0`，单包双目标 `v111.1 + v115.0`）
- **同步纳入**：本版本一并打包并发布已验收的第二幕「深处」5 战状态机错峰与全二层温和回调（[`depths-choreography-and-soften-20261211.md`](../deliverables/depths-choreography-and-soften-20261211.md)）。

---

## 一、F2 `new` 队列全量分流汇总（13 条）

| # | 报告 ID | 版本 / 客户端 | 结论归属 | 分流状态 | 说明 |
| :-: | --- | --- | --- | --- | --- |
| 1 | `27d74fbb` | `3.2.1.0` / `v0.115.0` | **本模组真缺陷 ×2** | `resolved` (`3.2.2`) | ① `NDeckEnchantSelectScreen.CancelSelection` 空选 `_selectedCards.Last()` 抛 `InvalidOperationException`；② 切离 `things_bug_retry` 后残留 `"Retry pending Things reports"` 占位文本（其余报错属外部模组 `GraveYard`/`DanmakuSpire`/`AncientsAwakened`/`TheShame`） |
| 2 | `723e7b4a` | `3.2.1.0` / `v0.115.0` | 外部模组 (`Kafka`) | `external_mod` | `Kafka.KafkaCode.BaseLib.UnknownCharacterPatches.FixArchitectLoadDialogue.Postfix` 调 `CharacterStats.get_TotalWins()` 抛 `MissingMethodException`，导致三层结局无法结算 |
| 3 | `1fc9bf86` | `3.2.1.0` / `v0.115.0` | 外部模组 (`Gurio.SkinChanger`) | `external_mod` | `STS2SkinChanger.Ui.CardSkinControls.ApplySelectedPortraitToNode` 抛 `InvalidOperationException: Handle is not initialized` |
| 4 | `0d1e5b5b` | `3.2.1.0` / `v0.115.0` | 外部模组 (`SpireTimeMachine`) | `external_mod` | `MelodyCmd.PlayedKiThisTurn` 在 `v0.115.0` 更名致 `MissingMethodException` 中断战斗循环 |
| 5–8 | `000598b0`, `1b45e6c0`, `4b6ce1cd`, `396aacbf` | `3.2.0.0` / `v0.115.0` | 旧版已修重复 | `duplicate` (`dc0b9655`, `3.2.1`) | `v3.2.0` 配置页「常规」标签横向溢出，已在 `v3.2.1` 彻底修复 |
| 9 | `aaea5954` | `3.2.0.0` / `v0.115.0` | 缺客户端日志 / 外部模组干扰 | `needs_info` | 22 模组联机房主侧零本模组异常，`PlayCardAction Canceled` 与 `STS2-RitsuLib` 同栈且缺非房主端日志 |
| 10 | `a3fb7113` | `3.1.1.0` / `v0.114.0` | 旧版已修 | `resolved` (`3.2.0`) | `v3.1.1` 瓦库补丁优先级与 `YUICore` 冲突，已在 `v3.2.0` 经 `[HarmonyPriority(Priority.Last)]` + `__runOriginal` 修复 |
| 11 | `4fb03fb2` | `3.1.1.0` / `v0.114.0` | 外部模组 (`cutenecrobinder-nsfwv0.5`) | `external_mod` | `ObjectDisposedException: Godot.CompressedTexture2D` |
| 12 | `7d65d803` | `3.1.1.0` / `v0.114.0` | 外部模组 (`AutoAnthony`) | `external_mod` | 原版 `DECIMILLIPEDE_ELITE` `CLAW` 不同步与 `autoanthony.v111` 取消动作 |
| 13 | `ac64d6e4` | `3.1.1.0` / `v0.114.0` | 原版控制台限制 | `wontfix` | 原版控制台 `travel` 重复进入已开启宝箱房，零本模组异常 |

---

## 二、代码修复细节

1. **全 4 类选牌界面空选 `CancelSelection` 守卫与附魔空选预览拦截（[`ThingsEventHelpers.cs`](../../STS2_Things/Events/ThingsEventHelpers.cs)）**：
   - 原版 `NDeckCardSelectScreen`、`NDeckEnchantSelectScreen`、`NDeckTransformSelectScreen`、`NDeckUpgradeSelectScreen` 均在 `CancelSelection(NButton _)` 中直接调用 `_grid.GetCardHolder(_selectedCards.Last())?.TryGrabFocus()`，当 `_selectedCards.Count == 0`（如 `MinSelect == 0` 打开空预览后取消，或快速连点取消键）时必抛 `InvalidOperationException`。
   - 为四类界面统一添加空选 `[HarmonyPrefix]`：在 `_selectedCards.Count == 0` 时安全隐藏对应单/多选预览容器（`Visible = false`、`MouseFilter = Ignore`）、禁用预览取消/确认按钮、释放多选预览子节点（变化界面调用 `_transformPreview.Uninitialize()`）、恢复 `_grid` 聚焦与滚动、在 `_prefs.Cancelable` 时重新启用 `_closeButton`，并短路跳过 `_selectedCards.Last()`（已有 `Postfix` 继续刷新 `_confirmButton`）。
   - 同步收紧 `DeckEnchantSelectPreviewGuardPatch`：当 `selectedCards.Count == 0 || selectedCards.Count < prefs.MinSelect` 时直接拦截 `NDeckEnchantSelectScreen.PreviewSelection()` 并刷新确认键，消除 `MinSelect == 0` 时单选 `_selectedCards.First()` 崩溃与空预览残留。
2. **F2 重试分类切换自动清空默认占位文案（[`BugRunRecorder.cs`](../../STS2_Things/Diagnostics/BugRunRecorder.cs)）**：
   - 在 `ThingsFeedbackSelectionPatch.ApplySelection` 合并父节点查找逻辑：当切换到非 `things_bug_retry` 分类（包括 `things_bug` 或任意原版分类）且输入框文本恰好为自动填充的 `"Retry pending Things reports"` 时，清空 `input.Text` 并发出 `TextChanged` 信号；若为玩家手动输入内容则原样保留。

---

## 三、自动化探针与 `v0.115.0` 隔离实机验证

- **构建与静态审计**：
  - `verify_project.py`：`PASS`；`verify_fmod.py`：`PASS`
  - `v115.0` Release：`0w/0e` · `STS2_Things.dll` (`7,848,960 B`) · 全新导出 `STS2_Things.pck` (`691,560,924 B`，`PCK runtime asset contract: PASS`) · `SavedProperty (48 types) PASS` · `Harmony target probe: PASS (3.2.2.0)`
  - `v111.1` Release（复用共用 PCK）：`0w/0e` · `STS2_Things.dll` (`7,800,832 B`) · `Harmony target probe: PASS (3.2.2.0)`
  - `build-unified.ps1`：`0w/0e` · `UnifiedPackageProbe PASS (v111.1=529 models / v115.0=539 models)`
- **新增与全量回归探针**：
  - `BugReportProbe`（`v115.0` + `v111.1` 双目标）：**`PASS (63 assertions)`**（含切回 `things_bug` / 原版分类清空与保留用户输入 3 项新增断言）
  - `ThingsConfigProbe`（`v111.1`）：**`BUGFIX_REGRESSIONS_PASS groups=15`** & **`Things config probe: PASS`**（含第 15 组全 4 类选牌界面空选 `CancelSelection` 单/多选与附魔 `MinSelect == 0` 预览拦截，零错误）
  - `UnifiedStartupProbe`：`v111.1` 全量 **`PASS`**（`models=2189`, `POTION_ATLAS=38`, `SETTINGS_TABS PASS`）+ `v115.0 -LoadOnly` **`PASS`**（`models=2407`）
- **隔离实机 `v0.115.0` 验证（实例 `02c5524c0aad`，已关闭 `remaining_pids: []`）**：
  - 实机启动日志确认 `STS2_Things v3.2.2 (v115.0) - 加载成功!`、零本模组报错。
  - `sts2_game_diagnose` 确认全部 4 个 `CancelSelection` 补丁、`NDeckEnchantSelectScreen.PreviewSelection()` 与 `NFeedbackCategoryDropdown.OnDropdownItemSelected` 在真实 `v0.115.0` 进程中全部无错挂载（`harmony_error: null`）。

![v3.2.2 v0.115.0 隔离实机启动与补丁核验截图](../previews/v322_live_v0115_verify_20261211.png)
