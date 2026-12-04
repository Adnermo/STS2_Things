# 活体巨岩（Living Megalith）Android / STS2Mobile 首击闪退归因与反射扫描彻底加固报告（2026-12-04）

- **日期**：2026-12-04
- **关联前序报告**：[人面柱 Android / STS2Mobile 闪退排查与三项兼容性加固报告（2026-12-03）](human-face-column-android-hardening-20261203.md)
- **目标版本**：`v114.0`（主线）与 `v111.1`（双版本同步验证，未改动版本号，未安装至玩家 Steam 目录，未推送工坊／GitHub／R2）

---

## 1. 背景与跨日志对照归因

同一位 Android 移植版 **`STS2Mobile`（`com.megacrit.sts2re`、`ARM - Mali-G51`、OpenGL ES 3.2 Compatibility、.NET 9 Mono 解释器）** 玩家反馈：第二幕双臂 Boss **活体巨岩（`THINGS_CAVE_GOD_BOSS_ENCOUNTER`）** “被打到头之后会立刻闪退”，提供 `sts2(1).log`（429 KB）与 `godot(1).log`（11.7 MB）。

### 1.1 日志时间线（`STS2_Things v2.0.11`，尚未包含前序加固）

1. `godot(1).log:238`：加载的仍是旧包 **`STS2_Things v2.0.11 (v114.0)`**。同局仍存在 `v0.114.0` 失配旧 Mod：`RitsuLib 0.6.13`（应用 428 个 Harmony 补丁后因 2 个关键补丁失败全部回滚，生成大量 `DMD<>` 动态程序集）、`BaseLib 3.3.2`（`TypeLoadException: SingletonModel`）、`RepeatableEnchantments`（加载 `0.110.1` 变体）、`Sts2GodMod 1.7.10`（2 补丁跳过）、`DanmakuSpire 1.1.0`（2 补丁失败）。
2. `L50203–L50213`：读档直接进入 `THINGS_CAVE_GOD_BOSS_ENCOUNTER`，双层 Spine 背景控制器初始化成功。
3. `L56218` / `L59265`：打出 `CHAOS`（生成 `glass_orb`）、`COOLHEADED`（生成 `frost_orb`），正常。
4. `L66650` / `L66672`：连续打出 `BEAM_CELL` 与 `STRIKE_DEFECT` 击中 **`巨岩左臂 (index 1)`** —— **均正常未闪退**。
5. `L66673–L66674`：回合末 **`glass_orb` 被动**（`res://debug_audio/glass_orb_passive.mp3`）调用 `CreatureCmd.Damage` 全场 AOE，**首次击中活体巨岩本体（头）**瞬间无 C# 异常静默退出，仅留 Godot 退出析构尾迹 `ERROR: BUG: Unreferenced static string to 0`（`core/string/string_name.cpp:116`）；`sts2(1).log:3538` 于 `12:22:21` 重启新进程。

### 1.2 跨日志排除矩阵

| 代码路径 | 人面柱首击（闪退） | 活体巨岩**左臂**受击（正常 ×2） | 活体巨岩**头**首击（闪退） |
| --- | :---: | :---: | :---: |
| `SpineSprite.Duplicate()` | 有 | 无 | **无**（头与臂共用空 `Sprite2D` + `NCaveGodHandCreatureVisuals`） |
| `SetNormalMaterial(null!)` | 有 | 无 | **无** |
| `Hook.ModifyDamage` 递归重入 | 有 | 无 | **无** |
| `Background.PlayHurtAnim(...)` | 无 | **已执行 2 次正常**（`ThingsCaveGodHand.cs:395`） | 执行（`ThingsCaveGodBody.cs:757`） |
| **`ExternalCombatSimulationGuard.IsActive(...)`** | **全进程首次调用** | **不调用**（左臂仅在破臂 `L311`/`L338` 调用） | **全进程首次调用**（`ThingsCaveGodBody.cs:752`/`L331`） |

全仓检索确认 `ExternalCombatSimulationGuard.cs:194` 是 **`STS2_Things` 唯一一处调用 `Assembly.GetTypes()` 的位置**（且无 `GetTypesFromAssembly` / `GetExportedTypes` / `DefinedTypes` 调用）。在 `v2.0.11` 下首次触发即遍历 `AppDomain.CurrentDomain.GetAssemblies()` 对所有程序集（含 Harmony `DMD<>` 动态程序集及失配 Mod DLL）执行 `GetTypes()`，在 Android .NET 9 Mono 运行时下易触发 C# `try/catch` 无法拦截的原生 `SIGABRT`。

---

## 2. 成品与改动清单（Design & Specs / Finished Artifacts）

| 文件 | 修改摘要 |
| --- | --- |
| [`ExternalCombatSimulationGuard.cs`](../../STS2_Things/Compatibility/ExternalCombatSimulationGuard.cs) | 1. 新增 `ShouldDisableReflectionScan(bool? isAndroidOverride = null)`：Android 平台（`OperatingSystem.IsAndroid()`）直接禁用 Signal B 反射扫描与 `AssemblyLoad` 订阅，完全依赖零反射 Signal A（`IsPresentationGateActive`）。<br>2. 新增 `ShouldSkipAssemblyName(string?)` 并收紧 `ShouldSkipAssemblyForScan`（外包 `try/catch`）：**桌面端也仅对名称匹配 `DamagePreview` / `damage-preview` / `damage_preview` 的非动态程序集调用 `GetTypes()`**，不再扫描 `BaseLib`、`STS2-RitsuLib`、`RepeatableEnchantments`、`sts2_god_mod`、`DanmakuSpire` 等无关或失配第三方 Mod。 |
| [`NHumanFaceColumnVisuals.cs`](../../STS2_Things/Visuals/NHumanFaceColumnVisuals.cs) | 顺带采纳本轮人面柱 `UpdateReserves` 审计结论（已证伪 `Add` 在 `if (rawState != null)` 内的反编译缩进误读）：将 `_reserveSprites.Add(copy)` 与 `_reserveSettleFrames.Add(2)` 提前至 `AddChild(copy)` 之后，避免后续 Spine `Call(...)` 抛异常时每帧泄漏孤儿 `ReserveDisc` 节点。 |
| [`DepthsExternalSimulationRegression.cs`](../../tools/DepthsProbe/DepthsExternalSimulationRegression.cs) | 新增 17 项断言（总计 `63 → 80`）：验证 Android 禁用 Signal B、`BaseLib`/`STS2-RitsuLib`/`RepeatableEnchantments`/`sts2_god_mod`/`DanmakuSpire`/`naiwa`/`WoLuGuo` 等无关 Mod 均被跳过、`DamagePreview` 命名变体在桌面端放行、命名为 `DamagePreview.DynamicTest` 的动态 `AssemblyBuilder` 仍被跳过。 |
| [`DepthsStrongVariety.cs`](../../tools/DepthsProbe/DepthsStrongVariety.cs) | 修复工作区中 `L382` 既有的编译错误（`addedByPlayer: false` → `null`，与同文件 `L547–550`/`L597–598` 及 `v114.0`/`v111.1` `CardPileCmd.AddGeneratedCardToCombat` 签名一致），以恢复 `DepthsProbe` 双版本构建。 |

### 构建产物（仅替换 `.dll`，未重打 `.pck`）

- `build/v114.0/STS2_Things.dll` — SHA-256: `7CA4C427A38DC4D367B3DAD1E21DE901AFF44A45CBEE7EBDC67C48EF30D94246`
- `build/v111.1/STS2_Things.dll` — SHA-256: `6B3AEC42466390523101098470DEBA91AC43332E3693F0BD33E46857F84F4C74`

---

## 3. 回归验证矩阵

| 验证项 | 目标版本 | 结果 | 关键说明 |
| --- | --- | --- | --- |
| `dotnet build STS2_Things.csproj -c Release` | `v114.0` | **PASS**（0 warning / 0 error） | 10.89s |
| `dotnet build STS2_Things.csproj -c Release` | `v111.1` | **PASS**（0 warning / 0 error） | 11.19s |
| `python scripts/verify_project.py` | 源码全量 | **PASS** | `STS2_Things source audit: PASS` |
| `DepthsProbe --external-sim-only` | `v114.0` | **PASS（80 assertions）** | 覆盖活体巨岩/深渊墨喉/人面柱隔离、Android 禁用反射、非 `DamagePreview` Mod 跳过、动态程序集跳过 |
| `DepthsProbe --column-tracks-only`（GPU GL Compatibility） | `v114.0` | **PASS（28 assertions）** | 验证 `UpdateReserves` 注册顺序调整后 3 活体 + 3 储备圆盘重建零报错 |
| `DepthsProbe --column-rules-only` | `v114.0` | **PASS（191 assertions）** | 人面柱全量规则回归通过 |
| `DepthsProbe --external-sim-only` | `v111.1` | **PASS（80 assertions）** | 双版本一致性验证通过 |

---

## 4. 衍生物与预览说明

- 本轮为纯反射守卫与节点登记顺序加固，未改动贴图、Spine 骨骼、着色器或 VFX，无新增动画 GIF；人面柱原生储备圆盘渲染定格复用前序预览 [human_face_column_android_hardening_preview.png](../previews/human_face_column_android_hardening_preview.png)。

---

## 5. 剩余边界

- Android 内置 `Sts2Logcat --pid` 受 UID 隔离限制无法抓取系统 `crash_dump64` 原生 tombstone，当前归因基于两份现场日志的高度一致对照；需由玩家在手机端使用**包含本轮加固的新版本包**实测活体巨岩打头 / 破臂与人面柱受击（并建议先移除/升级失配的 `RitsuLib 0.6.13`、`BaseLib 3.3.2`、`RepeatableEnchantments 0.110.1`、`Sts2GodMod 1.7.10`）。若仍复现，请采集电脑 `adb logcat` 下的 `crash_dump64` 原生栈。
- 尚未重新打包 `build/unified/STS2_Things.dll` 统一引导包（如需直接发玩家测试，可按需运行 `scripts/build-unified.ps1`）。
