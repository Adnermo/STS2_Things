# `v3.0.0` 《旧货回收井》选项一 `NotImplementedException` 修复报告（F2 `65d5adb9` / `63663858`）

- **日期**：2026-12-06
- **来源**：F2 上报 `65d5adb9-532d-4251-b877-b5cbc019daad`（`15:15:12 CST`，联机 Host ×2）与 `63663858-997e-46cf-87d2-cde30c3a8d67`（`11:06:39 CST`，单人 ×1）
- **基线版本**：`3.0.0`（未升版、未改动 `dist/` 历史包、未安装至 Steam `mods/`、未推送远端、未修改 F2 后台状态）
- **同步核查**：
  - `9c36f37f`（`09:45 CST`，`v3.0.0.0` 旧测试包 `2786ffb9`）：日月三阶段 `NMeltingCardOverlay` `%UniqueName` / `_ExitTree` 问题已在正式版 `v3.0.0` 修复。
  - `63663858` 主卡死栈：外部 Mod `FlawTheFunction`（`ReloadPatch.Postfix` `NullReferenceException`）。
  - `811ddd1b`（`2026-12-05 16:36 CST`，`2786ffb9`）：《悬赏令》（`ThingsBountyNotice`）多人各标不同精英问题已在正式版 `v3.0.0`（`01c0b601`）通过 `FindExistingSharedMark` + `CreateSharedActRng` + `IsPrimaryActiveEmpowerer` 修复。

## 1. 根因

`STS2_Things/Events/ThingsRoadNotTaken.cs:331-335` 调用 `CardSelectCmd.FromSimpleGrid(...)` 时误传了 `new ThrowingPlayerChoiceContext()`。实机下 `CardSelectorStack.GetSelector(player)` 为 `null`，原版 `CardSelectCmd.FromSimpleGrid`（`CardSelectCmd.cs:217-222`）调用 `await context.SignalPlayerChoiceBegun(player, PlayerChoiceOptions.None)`，直接抛出 `System.NotImplementedException` 并被 `EventSynchronizer` 捕获吞掉，导致点击第一选项「摇起吊桶」后不弹出 3 选 1 界面且直接跳过（原无头探针挂载了全局测试 `ICardSelector`，绕过了该分支）。

全仓扫描所有 `CardSelectCmd.*` 与 `ThrowingPlayerChoiceContext` 调用，确认**仅此一处误用**（`ThingsAbruptDeck`、`ThingsHalfStarryNight`、`ThingsLuggageRack`、`ThingsScalesOfVanity` 均已使用 `BlockingPlayerChoiceContext`）。

## 2. 修改清单（4 份文件）

| 文件 | 修改说明 |
| --- | --- |
| [`STS2_Things/Events/ThingsRoadNotTaken.cs`](../../STS2_Things/Events/ThingsRoadNotTaken.cs#L331-L335) | 将 `new ThrowingPlayerChoiceContext()` 改为 `new BlockingPlayerChoiceContext()`（对齐原版 `EventModel.cs:693` 与 `ThingsLuggageRack.cs:452`，零 `#if`） |
| [`scripts/verify_project.py`](../../scripts/verify_project.py#L4633-L4647) | 新增静态审计规则：禁止 `STS2_Things/**/*.cs` 中任何 `CardSelectCmd.*` 调用传入 `ThrowingPlayerChoiceContext` |
| [`tools/ProbeSupport/ProbeRuntimeApi.cs`](../../tools/ProbeSupport/ProbeRuntimeApi.cs#L77-L85) | 新增跨版本反射辅助 `UseLocalSelector(ICardSelector)`（`v114.0` 走 `CardSelectorStack.UseLocalSelector`，保持 `GetSelector(player) == null`；旧版回退 `UseSelector`） |
| [`tools/JourneyEventsProbe/DepthsProbeNode.cs`](../../tools/JourneyEventsProbe/DepthsProbeNode.cs#L5335-L5345) | 改用 `UseLocalSelector` 验证 `ThingsRoadNotTaken` 选项一，完整经过 `ReserveChoiceId` → `SignalPlayerChoiceBegun` → `SignalPlayerChoiceEnded`，并覆盖取消返回初始 3 选项（清除 `_settling`）后再重选成功 |

## 3. 验证结果

- `python scripts/verify_project.py --pck build/v114.0/STS2_Things.pck`：**PASS**（含新静态规则）
- `scripts/verify_fmod.py`：**PASS**
- `dotnet build -c Release -t:Rebuild`（`v114.0`）：**`0` 警告 `0` 错误**（`build/v114.0/STS2_Things.dll`，`7,023,616 B`，SHA-256 `f1006757...`）
- `scripts/build.ps1 -TargetVersion v111.1 -SkipPck`：**`0` 警告 `0` 错误**（`build/v111.1/STS2_Things.dll`，`6,974,976 B`，SHA-256 `cb5d5843...`）
- `scripts/test-journey-events.ps1 -TargetVersion v114.0`：**PASS（`4,189` 断言）**
- `scripts/test-journey-events.ps1 -TargetVersion v111.1`：**PASS（`4,189` 断言）**
- `scripts/build-unified.ps1 -Configuration Release`：**`0` 警告 `0` 错误**，`UnifiedPackageProbe` 双版通过（`v111.1` `511` 模型 / `v114.0` `521` 模型；`build/unified/STS2_Things.dll` `14,016,000 B`，SHA-256 `e8f68944...`）

> 注：本轮构建时工作区存在另一并行会话进行中的第二幕「深处」怪物数值与 `STS2_Things.pck`（`691,907,788 B`）改动，本轮未触碰上述并行文件，亦未改动 `dist/v3.0.0/` 或覆盖 Steam `mods/`；后续发 `v3.0.1` 热更时统一收敛打包发布。
