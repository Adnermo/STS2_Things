# 《匿影滑油》手牌两段选择卡死与重复空槽 Bug 修复报告（2026-12-06）

- **日期**：`2026-12-06`
- **版本**：`STS2_Things 3.0.0`（双版本源码零 `#if` 修复：`v0.114.0` + `v0.111.1`；未覆盖 Steam `mods/`；未修改玩家本地存档）
- **玩家反馈 / F2 上报**：
  - 用户反馈：「隐匿滑油有Bug，卡没办法被正确的丢弃」
  - F2 报告 ID：`b30ee101-689b-4b6b-beb3-fecf71b2b735`（`v0.111.1`，Silent，`ENCOUNTER.BYGONE_EFFIGY_ELITE` 8 层：「隱匿滑油不能將卡正確的丟棄，會卡在手牌」）

---

## 1. 根因分析

[ThingsSlickOil.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Potions/ThingsSlickOil.cs#L43-L80) 在同一次 `OnUse` 中**先后两次**向同一个 `source: this` 发起手牌选择：

1. **第一步**（`L53-L58`）：`await CardSelectCmd.FromHand(choiceContext, targetPlayer, slyPrefs, ..., this)`，为最多 `2` 张牌施加本回合「奇巧（`Sly`）」。
2. **第二步**（`L70-L75`）：`await CardSelectCmd.FromHandForDiscard(choiceContext, targetPlayer, discardPrefs, null, this)`，丢弃至多 `2` 张牌并抽等量牌。

结合反编译原版 `v0.111.1` / `v0.114.0` 的 `NPlayerHand.AfterCardsSelected(AbstractModel? source)` 与 `PotionModel.OnUseWrapper`：

- 当 `CardSelectCmd.FromHand*` 传入非空 `source`（即 `this`）时，原版 `NPlayerHand.AfterCardsSelected` **不会立即归还已选卡牌**，而是将第一步选中的卡牌留在 `NSelectedHandCardContainer`（手牌中央悬浮容器）中，并向 `source.ExecutionFinished` 注册 `OnSelectModeSourceFinished`，等待 `PotionModel.OnUseWrapper` 在整个 `OnUse` 返回后才调用 `InvokeExecutionFinished()`。
- **故障链条（双 Bug 并发）**：
  1. **卡在悬浮区无法在手牌中被弃置**：第二步 `FromHandForDiscard` 在 `OnUse` 内部立刻开启时，第一步选中的牌仍然滞留在 `SelectedHandCardContainer`（未返回 `CardHolderContainer`），玩家既无法在手牌中点选这批刚赋予「奇巧」的牌来触发弃牌，也无法用普通路径选到它们；直接确认则会弃 0 张并把悬浮牌放回手牌。
  2. **多播委托连发两次导致 `NHandCardHolder` 重复与手牌空隙**：第二步再次向同一个 `this.ExecutionFinished` 订阅了第二个 `OnSelectModeSourceFinished`。当 `OnUseWrapper` 最终触发 `InvokeExecutionFinished()` 时，C# 多播委托快照连续执行两次回调——第一次调用 `QueueFreeSafely()` 后原 `NSelectedHandCardHolder` 需帧末才释放且 `NCardHolder.OnChildExitingTree` 在 `Reparent` 清父前仍见原节点，第二次回调继续看到 `item.CardNode` 并在 `CardHolderContainer` 重复创建第二个 `NHandCardHolder`、将牌挪过去，把第一个 Holder 留在原位变成空槽（`hand_consistency.count_match == false`）。

全仓审计 `STS2_Things` 内全部 `CardSelectCmd.FromHand*` 调用点（[ThingsSiftingTonic.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Potions/ThingsSiftingTonic.cs)、[ThingsSleightInk.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Potions/ThingsSleightInk.cs)、[ThingsPrismPhial.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Potions/ThingsPrismPhial.cs)）均为单次手牌选择；`ThingsSlickOil` 为全仓唯一同激活两次连续 `FromHand*` 的实现。

---

## 2. 原生修复方案

仅修改 [ThingsSlickOil.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Potions/ThingsSlickOil.cs#L59-L68) 一行原生调用（零 Harmony 补丁、零 `#if` 条件编译、原生多端确定性等价）：

```csharp
foreach (CardModel card in slyChosen)
{
    CardCmd.ApplySingleTurnSly(card);
}

// Finalize Step 1's hand selection before opening Step 2 so NPlayerHand returns
// SelectedHandCardContainer cards to CardHolderContainer and unsubscribes Step 1's listener.
InvokeExecutionFinished();
```

- 在第一步付与「奇巧」之后、第二步 `FromHandForDiscard` 开启之前调用基类 `AbstractModel.InvokeExecutionFinished()`，立即触发选择端 `NPlayerHand.OnSelectModeSourceFinished(this)`：
  1. 将第一步选中的牌归还至 `CardHolderContainer` 并清空 `SelectedHandCardContainer`；
  2. 注销第一步注册的 `OnSelectModeSourceFinished`，保证第二步独立且 `OnUseWrapper` 结束时只触发一次回调；
  3. 仅拥有本地手牌 UI 订阅的选择方客户端响应 UI 归还，对远端同行与 1–4 人联机状态哈希无任何副作用；第一步选 0 张时同样可安全注销监听。

---

## 3. 回归测试与双版本构建验证

### 3.1 新增真实 Godot UI 回归用例（先败后胜）

在 [SlickOilUiRegression.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/ThingsConfigProbe/SlickOilUiRegression.cs)（挂载于 [ThingsConfigProbeNode.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/ThingsConfigProbe/ThingsConfigProbeNode.cs#L1935-L1938)）构建完整 `NCombatRoom` + `NCombatUi` + `NPlayerHand` + `NSelectedHandCardContainer` 场景树，覆盖 3 类分支：

- **Case 1（同牌奇巧后全弃）**：第一步选 `StrikeSilent + DefendSilent` 确认 → 断言第二步刚打开时 `SelectedHandCardContainer` 零残留、`s1`/`d1` 均为 `IsSlyThisTurn` 且位于 `CardHolderContainer` → 第二步选中并确认弃置这 2 张 → 断言 `DefendSilent` 自动结算 `Block == 5`、`StrikeSilent` 造成伤害、手牌数量保持 `3`、两张均进入 `DiscardPile` 且 `CardHolderContainer` 与 `PileType.Hand` 形成严格 1:1 双射。
- **Case 2（选 A 赋奇巧、改弃非奇巧牌 B）**：验证第二步可正常切换并无重复 `NHandCardHolder`。
- **Case 3（选 A 赋奇巧、第二步 0 弃确认）**：验证收尾无重复 `NHandCardHolder`、无空槽残留。
- **先败实证（修复前 `v114.0`）**：`SlickOilUiRegression.cs:306` 准确失败于 `Step 1 cards remained trapped in SelectedHandCardContainer when Step 2 opened (count=2)`。

### 3.2 构建与探针结果（全部在最终改动后实测）

| 验证项 | `v0.114.0` | `v0.111.1` | 备注 |
| --- | :---: | :---: | --- |
| `scripts/build.ps1`（未加 `-Install`） | **PASS**（`0w/0e`） | **PASS**（`0w/0e`） | 含 `verify-harmony-targets` 与 `validate_mod` |
| `scripts/test-things-config.ps1 -PotionsOnly` | **PASS**（Exit 0） | **PASS**（Exit 0） | 含 `SlickOilUiRegression` 全 3 用例、0 警告、0 泄漏 |
| `scripts/test-things-config.ps1`（全量） | **`PASS` 标志输出** | **`PASS` 标志输出** | `BUGFIX_REGRESSIONS_PASS groups=11` + `Things config probe: PASS`；仅受既有 `[WARN] Warning: Packet writer is growing from 1024 bytes to 2048 bytes!` 日志扫描门槛拦截，无其他告警/报错 |
| `scripts/verify_project.py --pck` | **PASS** | **PASS** | 源码、资产、模型 ID 与 PCK 合约通过 |

---

## 4. `v0.111.1` F2 原报隔离实机对照验收

在零污染隔离实例 `report-b30ee101689b4b6b`（`v0.111.1`，原版复现存档 Silent `41/70 HP` vs `BYGONE_EFFIGY 132/132 HP`）安装工作区重编产物验证（验收结束后已关闭实例，Steam `mods/` 零触碰）：

| 阶段 | 修复前（工坊旧包实机） | 修复后（工作区实机 `report-b30ee101689b4b6b`） |
| --- | --- | --- |
| **Step 2 选择打开时** | `打击(奇巧)` 卡在 `SelectedHandCardContainer` 悬浮无法在手牌选中丢弃 | `SelectedHandCardContainer` 完全清空（`selected_count=0`），`entity-2`（打击）与 `entity-5`（防御）带金色高亮回到手牌，手牌 `7/7` 一致 |
| **Step 2 确认弃牌后** | 产生重复 `NHandCardHolder`，手牌与UI计数错位并出现视觉空隙 | `DefendSilent` 触发奇巧 `+5 Block`，`StrikeSilent` 击中雕像 `132 → 126`，`DiscardPile 0 → 2`，`DrawPile 10 → 8`（抽取 `生存者+` 与 `中和`），手牌 `7/7` 无空隙，`game-22648376.log` 零报错 |
| **`sts2_game_diagnose` 校验** | `count_match: false` | `count_match: true, model_count: 7, holder_count: 7, missing_holders: [], orphan_holders: []` |

### 实机截图对照

| 修复前 · Step 2 悬浮卡死 | 修复前 · 弃牌后重复空槽 |
| :---: | :---: |
| ![修复前 Step 2 卡死](../previews/slick_oil_fix_20261206/slick_oil_before_step2_trapped.png) | ![修复前 弃牌后空槽](../previews/slick_oil_fix_20261206/slick_oil_before_post_gap.png) |

| 修复后 · Step 2 正常归还可选 | 修复后 · 弃双奇巧结算完好无空隙 |
| :---: | :---: |
| ![修复后 Step 2 归还](../previews/slick_oil_fix_20261206/slick_oil_after_step2_clean.png) | ![修复后 结算与手牌正常](../previews/slick_oil_fix_20261206/slick_oil_after_post_discard.png) |
