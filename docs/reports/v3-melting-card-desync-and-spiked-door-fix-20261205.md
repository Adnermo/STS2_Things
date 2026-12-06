# 燃蚀牌多人数据不同步（`NMeltingCardOverlay` `%UniqueName` 丢失）与《谁去推门》联机血量门槛修复报告

- **日期**：`2026-12-05`
- **版本**：`STS2_Things 3.0.0`（双版本统一包：`v0.114.0` + `v0.111.1`，同时包含上一轮想象之兽移动端轻量着色器 PCK `64A0B993...`）
- **输入日志**：`c:\Users\adner\Downloads\godot (3).log`（`70,743` 行 / `8,358,831 B`）
- **玩家反馈**（`L70736`）：`打出燃蚀牌会多人数据不同步`
- **测试环境**：Windows PC（`v0.114.0`，RTX 4060 Laptop，OpenGL 3.3 Compatibility），2 人联机（Host `76561198831190853` / Client `76561199556113172`），40+ 模组（含 `STS2_Things 3.0.0` `sha256=9DD8A107...`、`Sparxie`、`BaseLib`、`Acheron`、`Heidemarie`、`TeamHandView`、`rightclickplay` 等）

---

## 1. 根因定位

### 问题 A（严重）：打出 `ThingsMelting`（燃蚀）牌触发多人 `StateDivergence`

两份完整的 `LOCAL STATE DUMP` vs `REMOTE STATE DUMP` diff 互为镜像，100% 实锤同一根因：

| 场次 | 日志行 | Checksum ID | 出牌方 | 燃蚀牌 | 本地结果（拥有 `PlayQueue` 节点） | 远端结果（无本地 `PlayQueue` 节点） |
| --- | --- | ---: | --- | --- | --- | --- |
| #1 | `L5913–6252` | `146` | Host | `CARD.MINION_DIVE_BOMB` | 抛出 `NullReferenceException` 中断 `PlayCardAction`，Boss HP 保持 `616`，牌仍留在手牌且带 `THINGS_MELTING` | 正常执行，Boss HP 降至 `600`，牌移入消耗堆且清除 `THINGS_MELTING` |
| #2 | `L69845–70108` | `161` | Client | `CARD.CHAOS_HEIDEMARIE_CARD_EFFULGENT_BLADE_CARD` | 抛出 `NullReferenceException` 中断 `PlayCardAction`，Boss HP 保持 `671`，牌卡在 `Play` 堆且带 `THINGS_MELTING`（`CombatTargets=260`） | Host 正常执行，Boss HP 降至 `627`，牌移入消耗堆（`CombatTargets=262`） |

**精确代码链**：
1. `NMeltingCardOverlay.AttachBurnViewport()`（`L440-448`）与 `RestoreCardBodyStatic()`（`L675-688`）调用 `RemoveChild(body)` 将 `NCard.Body`（`CardContainer`）移入/移出 `MeltingBurnSubViewport`。
2. 在 Godot 4（`scene/main/node.cpp`）中，`RemoveChild(body)` 会通过 `Node::_clean_up_owner()` 递归清空 **`body` 整棵子树**的 `data.owner`，并从 `NCard` 的 `owned_unique_nodes` 哈希表注销全部场景唯一节点（`%EnergyIcon`、`%EnergyLabel`、`%StarIcon`、`%StarLabel`、`%TitleLabel` 等）。
3. 原代码仅恢复了 `body.Owner = originalBodyOwner`，**未恢复任何子孙节点的 `Owner` 与 `UniqueNameInOwner`**。导致：
   - **包裹期间**：`NHandCardHolder`（`L5642`, `L69845`）、`PlayQueue`（`L5913`）、`MultiplayerPlayerIntent`（`L69903`）、`TeamHandViewRemoteHandPreview`（`L6155`）上 `NCard.GetNode("%EnergyIcon")` / `GetNode("%EnergyLabel")` 全部失败。
   - **卸载池化复用后**：被 `NodePool` 回收的 `NCard` 永久丢失 `%UniqueName` 索引，级联导致 `NDeckTransformSelectScreen`（`L7273`）与 `NDeckViewScreen`（`L8009` → `L8115` 55× `NCardGrid.get_DefaultFocusedControl` `ArgumentOutOfRangeException`）。
4. 任意在 `NCard.UpdateVisuals` / `UpdateEnergyCostVisuals` 中调用 `GetNode("%EnergyIcon")` 的第三方 Mod（本日志为 `SparxiePrototype.SparxieCardEnergyDisplayPatch.UpdateCostArt`）在本地 `PlayCardAction.ExecuteAction → NCardPlayQueue.UpdateCardBeforeExecution` 中抛出 `NullReferenceException`，仅中断出牌方本地 `PlayCardAction`，远端正常结算，立即引发 `StateDivergence`。

*(注：Batch 1 的 `NMeltingCardOverlay` 延迟 `_ExitTree` 修复已生效，本日志零 `_ExitTree` 崩溃；全仓 `RemoveChild(` 审计确认仅 `NMeltingCardOverlay` 移动 `NCard.Body`。)*

### 问题 B（顺带实 Bug）：《谁去推门》（`ThingsSpikedDoor`）多人场外致死报错

- 日志（`L28135-28180`）：`EVENT.THINGS_SPIKED_DOOR` 选择 `DRAW_LOTS`（抽签，22 点无视格挡伤害）后触发原版 `CreatureCmd.KillWithoutCheckingWinCondition` 报错：`[ERROR] Player 76561198831190853 has been killed outside of combat in multiplayer! This should not occur`（原版自动将其回血至 `1 HP` 未闪退）。
- 根因：`ThingsSpikedDoor.IsAllowed` 仅校验 `Any(hp > 12)`（而非原版共享投票事件 `DenseVegetation` / `JungleMazeAdventure` 的 `All(hp > maxDamage)`），且 `DRAW_LOTS` 选项缺少 `.ThatDoesDamage(ScapegoatDamage)`。

### 日志中其他非 `STS2_Things` 报错（供对照）

- `BaseLib.Patches.UI.ModSourceTooltip.Fold`：`ArgumentOutOfRangeException`（`L25131`，151×）。
- `Acheron.AcheronCode.Mechanics.MyriadVoidDescriptionPatch.Postfix`：`CanonicalModelException: Footwork`（`L7450`，5×）。
- `HeidemarieRegentSkin`：缺少 `multiplayer_hand_chaos_heidemarie_character_heidemarie_{paper,rock}.png`（`L29707`，3×）。
- 原版 `NHandImageCollection._Input`：`InvalidOperationException: Nullable object must have a value`（`L29023`，23×，随缺图出现）。

---

## 2. 改动清单

- **`STS2_Things/Visuals/NMeltingCardOverlay.cs`**：
  - 新增 `SubtreeOwnerEntry(Node Node, Node Owner, bool UniqueNameInOwner)` 与 `CaptureSubtreeOwners` / `RestoreSubtreeOwners` / `ApplySubtreeOwnerEntries`。
  - 在 `AttachBurnViewport()` 调用 `_cardNode.RemoveChild(body)` 前快照整棵 `Body` 子树归属并缓存至 `_bodySubtreeOwners`，`cardOriginPivot.AddChild(body)` 后完整恢复每个子孙节点的 `Owner` 与 `UniqueNameInOwner`（若 `owner.GetNodeOrNull($"%{node.Name}") != node` 则重新触发唯一名注册）。
  - 在 `RestoreCardBodyStatic()` 调用 `bodyParent.RemoveChild(body)` 前同步捕获当前 live 归属，结合 `fallbackSubtreeOwners` 恢复完整子树归属（`_ExitTree → ResolveDeferredExit`、`DetachBurnViewport` 与 `EnsureUnwrapped` 全路径覆盖）。
- **`STS2_Things/Events/ThingsSpikedDoor.cs`**：
  - `IsAllowed(IRunState)` 改为 `runState.Players.Count > 1 && runState.Players.All(player => !player.Creature.IsDead && player.Creature.CurrentHp > ScapegoatDamage)`（对齐原版 `DenseVegetation` / `JungleMazeAdventure`）。
  - `GenerateInitialOptions()` 为 `DRAW_LOTS` 补齐 `.ThatDoesDamage(ScapegoatDamage)`。
- **`tools/CaveGodProbe/SunAndMoonActionRegression.cs`**：
  - 在真实 `res://scenes/cards/card.tscn`（嵌套 `SubViewport` 内，覆盖 `MultiplayerPlayerIntent` 场景）上收集 `CardContainer` 下全部 `UniqueNameInOwner` 节点（显式断言含 `%EnergyIcon` 与 `%EnergyLabel`），在 `before-add`、`wrapped-in-subviewport`、`after-reparent-to-play`、`after-return-to-hand`、`after-reload-overlay-unwrap`、`after-same-frame-reafflict`、`after-ensure-unwrapped-pool-reuse` 全部 7 个阶段逐一校验 `ReferenceEquals(nCard.GetNodeOrNull($"%{name}"), node)`。
- **`tools/Act1MinigameEventsProbe/DepthsProbeNode.cs`**：
  - 更新 `ThingsSpikedDoor.IsAllowed` 回归断言为全员存活且 `HP > ScapegoatDamage (22)`。

---

## 3. 验证矩阵

| 验证项 | `v114.0` | `v111.1` | 关键指标 |
| --- | :---: | :---: | --- |
| `scripts/build-all.ps1 -Configuration Release -SkipPck -SkipBehaviorProbe -SkipVisualProbe` | **PASS** | **PASS** | `0` 警告 `0` 错误；`source audit` / `FMOD audit` / `SavedProperty (47)` / `HarmonyTargetProbe` 全绿 |
| `scripts/build-unified.ps1 -Configuration Release` + `UnifiedPackageProbe` | **PASS** (`521`) | **PASS** (`511`) | `0` 警告 `0` 错误；复用 `21:51:08` PCK `64A0B993...` |
| `scripts/test-sun-and-moon.ps1`（含 7 阶段全 `%UniqueName` 回归） | **PASS** | **PASS** | `0` 警告 `0` 错误，`probe.stderr.log = 0 B` |
| `scripts/test-act1-minigame-events.ps1`（含 `THINGS_SPIKED_DOOR`） | **PASS** | **PASS** | 双版均 **`1,547` 断言** PASS |
| 统一 ZIP 打包 + `testzip()` CRC + 4 文件流式 SHA-256 | **PASS** | **PASS** | `SHA256SUMS.txt` 已更新 |

---

## 4. 最新统一发布包（累计含本轮 + 想象之兽安卓轻量着色器）

- **文件**：`dist/v3.0.0/STS2_Things-3.0.0-unified.zip`
  - **大小**：`430,506,766 B`（`410.56 MiB`）
  - **SHA-256**：`0B61CA95FF41C1150107007272DF85B6750AF1DAFC5E36333CF71DD517BEB99A`
- **包内 4 文件**：
  - `STS2_Things.json` — `297 B` — `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972`
  - `STS2_Things.dll` — `13,423,104 B` — `ACBF243BE65F6DE5AA031AB97878B445A79D4C10DB1F0711D1DCC5F2992F3E92`
    - 内嵌 `v114.0` DLL：`272795410623C6E0151B92FE4E4B1097C8B2AD62B4445175F1C799A2C0EA2735`
    - 内嵌 `v111.1` DLL：`C775D8BA913376E96FFE819846BC3A59C902547E420A479A22D7EA526C41EC4A`
  - `STS2_Things.pck` — `819,989,648 B` — `64A0B9930844A6E4A5AFC013CD68FCF8715B19A2CB1510554AC310199BA5A1A8`
  - `STS2_Things.BaseLibBridge.dll` — `18,432 B` — `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0`
- **未改动/未执行**：`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）未改动；未安装至 Steam `mods/`、未改动存档、未写 F2 后台分流、未推送远端或发布至工坊/GitHub/R2。
