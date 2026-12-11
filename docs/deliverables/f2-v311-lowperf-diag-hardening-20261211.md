# `v3.1.1` F2 低配巨型着色器漏口封堵与诊断模块空引用加固交付（2026-12-11）

> **交付状态**：针对 `2026-12-10 ~ 2026-12-11` 新增 F2 报告（`24d2ca64` / `7eea0ea1` / `916691f2`）及日志审计发现，已完成 **想象之兽桌面低配巨型着色器回落漏口彻底封堵** 与 **`STS2_Things.Diagnostics` 两处空引用加固**，并通过双版本（`v0.114.0` / `v0.111.1`）编译、静态审计、Harmony 契约、原生行为/存储/GPU 探针及 `v0.114.0` 隔离实机三场景验收；未改版本号 `3.1.1`、未写 `dist/` 或 Steam `mods/`，保留工作区其余并行改动未触碰。

---

## 一、修复总览与源码清单

| 编号 / 来源 | 问题现象 | 根因定位 | 修复方案 | 涉及文件 |
| --- | --- | --- | --- | --- |
| **1 · F2 `24d2ca64` / `7eea0ea1` / `916691f2`** | 想象之兽在默认低配模式下 T2→T3 转阶段、画廊转场或 T1 控制台秒杀触发死亡回放时卡死 / GPU 驱动超时崩溃 | 除常规 `TriggerImaginationStyleWave` 切态外，桌面低配仍留有 2 处漏口：① `ResolveDesiredCorridorShaderBucket` 与 `ResolveDesiredSkyShaderBucket` 在 `activeIsFullWorld == true` 且后台纹理尚未解码完成（典型场景：T1 未染星空前直接秒杀进入 Beat 1，`_everBoundVanGoghTextures == false`）或 `0.001 < vgActiveProg < 0.995` 时仍回落至 **3,441 行 `WaveTransition`** 与 **2,002 行 `FullSky`**；② `EnsureImaginationShadersUpgraded` 在桌面低配下仍同步预载从不使用的 **2,065 行 `WaveArt`** | 新增 `ShouldAvoidMonolithicUberShaders(bool useMobile)`，统一保护 `ResolveDesiredCorridorShaderBucket`、`ResolveDesiredSkyShaderBucket` 与 `EnsureImaginationShadersUpgraded`：桌面实机低配下跳过预载 `WaveTransition`/`WaveArt`/`FullSky` 全部 3 份单体巨型着色器（共 7,508 行 GLSL），异步纹理加载期与过渡期严格路由至轻量 `SteadyStarry` / `SteadyArt` / `SteadyRealism` + `SteadyStarrySkyBackdrop`，保留标准模式与确定性离屏探针行为不变 | [`NJourneyCorridorBackground.cs`](../../STS2_Things/Visuals/NJourneyCorridorBackground.cs) |
| **2 · 玩家日志 `mod_log.txt:43375-43378`** | 战斗刚结束拍诊断快照时，读取故障机器人充能球触发 `Hook.ModifyOrbValue(null, ...)` | 战斗收尾瞬间 `p.PlayerCombatState` 尚未置空而 `p.Creature.CombatState` 已为 `null`，直接访问 `o.PassiveVal` / `o.EvokeVal` 会以 `combatState == null` 调用原版钩子，在无第三方兜底补丁环境下抛出 NRE 中断本次快照 | 仅在 `manager.IsInProgress && combat is not null && p.Creature.CombatState is not null && o.Owner?.Creature?.CombatState is not null` 时求值 `PassiveVal` / `EvokeVal`，否则记 `null` | [`BugSnapshot.cs`](../../STS2_Things/Diagnostics/BugSnapshot.cs) |
| **3 · 玩家日志 `mod_log.txt:21891`** | 开局极早期 `BugRunRecorder.RuntimeMetadata` 抛出首发 `NullReferenceException` | `BugRunRecorder.RuntimeMetadata` 与 `BugSnapshot.CaptureInternal` 直接解引用 `RunManager.Instance.NetService`（以及 `run.Modifiers` / `run.Players`），在 `NetService` 尚未初始化或清理窗口内抛出 NRE | 对 `RunManager.Instance?.NetService`（含 `Type` / `IsConnected` / `IsGameLoading` / `Platform`）以及 `run.Modifiers` / `run.Players` 补齐空安全默认值 | [`BugRunRecorder.Core.cs`](../../STS2_Things/Diagnostics/BugRunRecorder.Core.cs)<br>[`BugSnapshot.cs`](../../STS2_Things/Diagnostics/BugSnapshot.cs) |

---

## 二、隔离实机验收预览（`v0.114.0`，默认 `FeatureLowPerfModeEnabled: true`）

![想象之兽低配 T1 控制台秒杀与 T2→T3 实机切态双联验证](../previews/f2_v311_lowperf_kill_and_t3_verify_20261211.png)

- **场景 A（复现 `24d2ca64`「控制台直接杀也会崩」）**：在 Act 3「征程」进入 `THINGS_IMAGINATION_BEAST_BOSS_ENCOUNTER`，**Turn 1 未触发《画笔横扫》染星空前**直接执行 `kill all`；死亡回放与日出清场在 `1.859s` 内平滑结算并弹出战利品界面，0 报错。
- **场景 B（复现 `24d2ca64` / `7eea0ea1` / `916691f2`「T2→T3 转阶段卡死/崩」）**：完整跑通 T1 → T2（`1.891s`）→ T2 敌方《星尾重击》→ **T3 切入 ASCII 全屏态（耗时 `1.875s`）**，ASCII 鲸鱼、CRT 场景与手牌编码均正常渲染。
- **场景 C（T3 全屏态中途击杀）**：在 ASCII 全屏态执行 `kill all`，`1.860s` 平滑收尾弹出战利品界面。
- **完整实机日志审计**：`290` 行完整日志中 `ERROR:` / `Exception` / `WaveTransition` / `FullSky` / `WaveArt` 命中数均为 **`0`**；测试实例 `11bccd5bd259` 已关闭并确认 `remaining_pids: []`。

---

## 三、全量验证矩阵

| 验证项 | 目标版本 | 结果 | 关键指标 |
| --- | --- | --- | --- |
| `dotnet build`（Release） | `v0.114.0` | **PASS** | `0` 警告，`0` 错误 |
| `sts2_workflow_start(compile)`（Debug） | `v0.111.1` | **PASS** | `0` 警告，`0` 错误 |
| `scripts/verify_project.py` | 源码审计 | **PASS** | `STS2_Things source audit: PASS` |
| `HarmonyTargetProbe` | `v0.114.0` / `v0.111.1` | **PASS × 2** | `3.1.1.0`，48 个 `SavedProperty` 类型全绿 |
| `BugReportProbe`（Godot Headless） | `v0.114.0` | **PASS** | `60` 项断言全绿 |
| `BugReportStoreTests` | `.NET 9` | **PASS** | `612` 项断言全绿 |
| `CaveGodProbe --imagination-beast-actions` | `v0.114.0` | **PASS** | `ThingsImaginationBeast action regression: PASS` |
| `CaveGodProbe --act3-lowperf-compare`（真 Vulkan GPU） | `v0.114.0` | **PASS** | `38/38` 轻量着色器 + `6/6` 拆桶着色器全绿（`ImaginationBeast std=3.32ms / low=3.34ms`） |
| 隔离实机三场景（`11bccd5bd259`，已关闭归零） | `v0.114.0` | **PASS** | T1 秒杀 `1.859s` + T2→T3 ASCII 切态 `1.875s` + T3 秒杀 `1.860s`，290 行日志 `0` 错误、`0` 巨型着色器命中，`remaining_pids: []` |
