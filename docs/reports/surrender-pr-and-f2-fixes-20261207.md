# `v3.0.4` 《诈降》全仓状态机重整、私有仓 PR 审查合入与 F2 反馈修复报告

- **日期**：2026-12-07
- **涵盖版本**：`STS2_Things v3.0.4`

## 1. 《诈降》（`ThingsSurrender`）全仓状态机重整 & 《瓦库之余孽》专项适配

- 全量排查并修复多阶段/特殊意图怪物在「诈降」覆盖下无法改写意图或恢复后续循环的缺陷，涵盖 `ThingsOriginEyeWithTeeth`、`ThingsOriginPower`（保留 `verify_project.py` 静态串并兼容 `ResolveEffectiveMoveId`）、`ThingsRockSnail`、`ThingsCrystalSnail`、`ThingsSlimeSnail`、`ThingsWaterSponge`、`ThingsAbsorbentSpongePower`、`ThingsHumanFaceColumn`、`GravetideRavenousPowerPatch`、`ThingsRadioJellyfish`、`ThingsHumanFaceTowerFace`、`ThingsSoulRoe`、`ThingsCaveGodBody` / `Hand`、`ThingsAbyssalInkmaw` / 触手、`ThingsBrakeFiend`、`ThingsDiningCarWaiter`、`ThingsTicketInspector`、`ThingsTicketSeller`、`ThingsUnframedPortrait`、`ThingsTwinAstrolabe`、`ThingsCoalbellyFurnace`、`ThingsImaginationBeast`、`ThingsLanternSnuffer`。
- **《瓦库之余孽》（`ThingsVakuuRemnant`）专项适配**：被诈降后跳过该玩家本回合的怪物指令控制阶段（`ThingsVakuuRemnant.cs`、`ThingsVakuuProxyPower.cs`、`ThingsVakuuCommandCards.cs`、`VakuuRemnantPatches.cs`），完整覆盖 1P / `2P–4P` 联机 / 额外回合 / 阶段中途施加 / 原生 `CreatureCmd.Stun` 与鸣笛铜哨；新增 8 项回归用例（`VakuuRemnantProbe` `943` 断言 `PASS`）及 `DepthsLeechSurrenderZIndexRegression` `6a–6d`（`101` 断言 `PASS`）。

## 2. 私有仓 PR 审查与合入（`Adnermo/STS2_Things_Private`）

- **PR #5**（`Q-xuan`）：Squash 合并至 `private/main`（`84977a6b`）+ 精修提交（`05e3a692`，修复 `.cursor` 排除规则、`global.json` `rollForward: "latestMajor"` 兼容 .NET 10 SDK、`verify.sh` LF & Windows 路径、新增 `scripts/test-merchant-bargain-session.ps1`）。`MerchantBargainSessionVerify`：`PASS`（`states=115, transitions=1040, TriggerAttempt=5`）。
- **PR #4**（`Q-xuan`）：精选审查合入 `b5d04dee`（`Co-authored-by: pengyu`，`14` 文件，`Source audit` CI `#47769323297` `success`）并附详细中文审查意见关闭原 PR（拒绝含 `CS0103` 的 `tools/HistoricalPropertyTests/*` 与硬编码 `z3-solver` 脚本）：
  - `JourneyRailwayPlan` `IsTopologyFallback` 标志 + `CrossroadPlan` 读档横路恢复与双 Boss 坐标/双向 2-环守卫；
  - `BugReportStore` 保留主线 W9 加固并合入 `pending-report.json.backup` 迁移、损坏恢复、UTF-8/UTF-16 BOM 处理与孤儿 `.backup` 清理（`BugReportStoreTests` `612` 断言 `PASS`）；
  - `services/bug-reports` `readBoundedBytes` 有界字节读取（`worker.test.mjs` `13/13 PASS`；*注：线上 Cloudflare Worker 需另行 `wrangler deploy` 生效*）；
  - `.github/workflows/source-audit.yml` 集成 `BugReportStoreTests` 与 `MerchantBargainSessionVerify`。
- 未触碰公开仓 `origin` PR #2（`gromzhu`）。

## 3. F2 玩家 Bug 报告分流与修复（共 9 条）

| 报告 ID | 结论 / 归因 | 修复与状态 |
| --- | --- | --- |
| `cb9bf731` | 本模组 2P 共享事件全员「旁观」缺「继续」按钮 | `ThingsEventModel.EnsureMainThreadAsync()` 主线程内联续体 + 活跃中止选项恢复 + `WeakReference` 跨读档旧轮次隔离（`JourneyEventsProbe` `4,198` 断言 `PASS`）→ `fixed_in_version: 3.0.4` |
| `27775660` | 煤灰海鸥叼走保留牌重复 `NCard` / 消耗 VFX | 复用 `RemoveTableCardVisualWithoutExhaustVfx`、`CardPreviewVisualFactory` 同帧去重 `PendingPoolFreeIds`、`_ExitTree` 清理 `%StolenCardPos`（`teapot-seagull` `107` 断言 `PASS`）→ `fixed_in_version: 3.0.4` |
| `c20a032c` | 想象之兽高频多段受击 / 死亡闪回异常 | `HurtVfxCooldownMsec = 90` 视觉节流、`NImaginationDeathController.Start` `try/catch` 防 `IDeathDelayer` 死锁、停止释放共享 Spine 绑定（双版 `ImaginationBeast` `PASS`）→ `fixed_in_version: 3.0.4` |
| `e66bfd2c` | 外部模组 `QuickSlAndRerollStart`（顺手加固音频竞态） | `JourneyActMusicController` `InProgress` 改走 `LoadThreadedGet`；分流 `external_mod` |
| `bd56eb5d` / `fd2373b1` / `c8604b26` / `91ff5602` | 外部模组（`BetterExperience` / `chujun` / `HextechRunes` / `RegentCardsNSFW`） | 分流 `external_mod` |
| `4a4587cf` | 已于 `3.0.2` 修复的旧版本问题 | 分流 `fixed_in_version: 3.0.2` |
