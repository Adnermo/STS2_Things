# 人面柱（Human-Faced Column）Android / STS2Mobile 闪退排查与三项兼容性加固报告（2026-12-03）

## 1. 背景与日志排查结论

玩家反馈在 Android 移植版 **`STS2Mobile`（`com.megacrit.sts2re`）** 游玩 **《尖塔：琐事》（`STS2_Things v2.0.11 (v114.0)`）** 时，遭遇第二章深处精英 **人面柱（`THINGS_HUMAN_FACE_COLUMN_ENCOUNTER`）** 被击中即闪退。

三份现场日志（`godot.log`、`sts2.log`、`sts2_god_mod.log`）核验结果：

| 维度 | 日志实证 |
| --- | --- |
| 运行环境 | `Godot Engine v4.5.1.stable.mono.custom_build`，OpenGL ES 3.2 Compatibility，`ARM - Mali-G51`，.NET 9 Mono 解释器（Harmony `DMD<>` 动态 IL 解释执行），宿主 `v0.114.0` |
| 复现时间线 | 同一场存档战斗连续复现 2 次（`21:18:11` 与 `21:21:11`）；前序 15+ 场普通战斗均未闪退；进入人面柱房间并抽满 10 张手牌、完成回合开始校验（`Packet writer is growing from 1024 bytes to 2048 bytes!`）后至少稳定运行 5.5s，击中石柱瞬间无 C# 异常直接进程退出并在 `21:26:49` 重启 |
| 退出日志特征 | `ERROR: BUG: Unreferenced static string to 0`（`core/string/string_name.cpp:116`）为 Godot 进程异常退出时 C++ 静态析构顺序副产物；内置 `Sts2Logcat --pid <appPid>` 受 Android UID 限制无法抓取系统 `crash_dump64` 原生 tombstone |
| 玩家端外部干扰 | 同局存在多个与 `v0.114.0` 失配的第三方 Mod：`RitsuLib 0.6.13`（`0.113.0` 分支，补丁失败回滚 428 项但 `HealthBarForecast` 等残留钩子仍在触发）、`BaseLib 3.3.2`（`TypeLoadException: SingletonModel`）、`RepeatableEnchantments`（加载 `0.110.1` 变体）、`Sts2GodMod 1.7.10`（2 项补丁跳过且营火抛 `MissingMethodException`） |

---

## 2. 加固设计与改动清单（Design & Specs / Finished Artifacts）

针对代码审计中锁定的**全模组仅人面柱被击中链路独有**的 3 处移动端高危点实施零行为回退加固：

### 2.1 消除 `Hook.ModifyDamage` Postfix 递归重入与 `out int? __state`

- [Sts2VersionSeam.cs](../../STS2_Things/Platform/Sts2VersionSeam.cs)：新增 `EvaluateDamageWithoutHookReentry(...)`，直接按原版顺序通过 `cardSource.Enchantment` + `runState.IterateHookListeners(combatState)` 执行 `Additive` → `Multiplicative` → `MultiplicativeLate`（`#if STS2_V113_1`）→ `ThingsAsciiEncoded`/`ThingsScribbled` 后置缩放 → `Cap` → `Math.Max(0m, num)`，**完全不再重入被 Harmony 补丁的 `Hook.ModifyDamage` 包装器**。
- [HumanFaceColumnDamageRedirectPatch.cs](../../STS2_Things/Hooks/HumanFaceColumnDamageRedirectPatch.cs)：
  - `HumanFaceColumnDamageRedirectPatch.Postfix` 改为调用 `Sts2VersionSeam.EvaluateDamageWithoutHookReentry(...)`，彻底消除 ARM64 Mono 解释器下带 16 字节 `decimal` 与 `out` 参数的 Harmony `DMD<>` 递归重入及与第三方 `ModifyDamage` 补丁的互相踩踏。
  - `CreatureCmdDamageScopePatch` 与 `PoisonPowerPreviewScopePatch` 将 `out int? __state`（`Nullable<int>` byref 结构体）改为原始 `out int __state`（以 `previousDepth + 1` 编码，0 表示 Prefix 未执行）。
  - 新增 `HumanFaceColumnScaleAndHueGuardPatch`（`[HarmonyPatch(typeof(NCreatureVisuals), nameof(NCreatureVisuals.SetScaleAndHue))]` Prefix）：在 `NCombatRoom.RandomizeEnemyScalesAndHues()` 为同类多怪附加随机缩放与 `hsv.tres` 之前直接将人面柱锁定为 `(scale=1f, hue=0f)`。
- [PorcelainSealDamagePatch.cs](../../STS2_Things/Hooks/PorcelainSealDamagePatch.cs)：同步将 `PorcelainSealPoisonPreviewScopePatch` 与 `PorcelainSealAttackIntentPreviewScopePatch` 的 `out int? __state` 改为原始 `out int __state`，使整条伤害链路不再残留 `Nullable<int>` byref 补丁参数。

### 2.2 改造 `NHumanFaceColumnVisuals` 储备圆盘与材质清理

- [NHumanFaceColumnVisuals.cs](../../STS2_Things/Visuals/NHumanFaceColumnVisuals.cs)：
  - 储备圆盘不再对活体 `SpineSprite` 调用 `_sprite.Duplicate()`（避免克隆内部 `SpineMesh2D` 破坏 Android `spine-godot` 原生所有权），改为 `CreateFreshReserveSprite()` 通过 `ClassDB.Instantiate("SpineSprite")` 创建全新原生节点并共享只读 `skeleton_data_res`，遵循 `STS2Mobile` (`sts2-android-compat`) 推荐规范。
  - 移除 `SpineBody.SetNormalMaterial(null!)`；正常情况下由 `HumanFaceColumnScaleAndHueGuardPatch` 从第 0 帧即阻止 `hsv.tres` 挂载（`GetNormalMaterial()` 始终保持原生 `null`），若外部 Mod 强制挂载 `hsv` 材质则仅原地重置着色器参数 `h = 0f`，避免向 C++ `set_normal_material` 传入裸 `null`。
  - 加固 `UpdateReserves`、`ClearReserves` 与 `_ExitTree` 的节点有效性检查、`ProcessMode = Disabled` 停用及 `Variant` 释放。

### 2.3 收紧 `ExternalCombatSimulationGuard` 程序集扫描过滤

- [ExternalCombatSimulationGuard.cs](../../STS2_Things/Compatibility/ExternalCombatSimulationGuard.cs)：
  - `ShouldSkipAssemblyForScan` 在 `GetName()` / `GetTypes()` 之前优先跳过 `assembly.IsDynamic`（过滤所有 Harmony / MonoMod `DMDASM_*` 动态程序集）。
  - `IgnoredAssemblyPrefixes` 补充 `GodotSharp`、`Mono`、`STS2Mobile`、`Sts2Mobile`、`HarmonyLib`，避免首次受击时对移动端兼容层与运行时程序集执行无意义反射扫描。

### 2.4 视觉实图核验（GPU OpenGL Compatibility）

![人面柱原生 ClassDB SpineSprite 储备圆盘与零 HSV 材质核验预览](../previews/human_face_column_android_hardening_preview.png)

- 3 层活体石柱（`35/35`、`36/36`、`40/40`）与上方 3 层 `ClassDB.Instantiate("SpineSprite")` 储备圆盘比例严格一致（`scale=(1, 1)`、子骨架 `(0.41, 1.04)`、包围盒 `(420, 194)`）、独立 `SpineAnimationState` 正常驱动、无 `hsv.tres` 材质残留，破层重建储备流程零报错。

---

## 3. 回归验证矩阵（Verification Matrix）

新增回归测试见 [DepthsExternalSimulationRegression.cs](../../tools/DepthsProbe/DepthsExternalSimulationRegression.cs) 与 [DepthsColumnTracks.cs](../../tools/DepthsProbe/DepthsColumnTracks.cs)。

| 验证项 | 目标版本 | 结果 | 关键断言覆盖 |
| --- | --- | --- | --- |
| `dotnet build STS2_Things.csproj -c Release` | `v114.0` | **PASS**（0 warning / 0 error） | 双版本编译与 `Sts2VersionSeam` 无报错 |
| `dotnet build STS2_Things.csproj -c Release` | `v111.1` | **PASS**（0 warning / 0 error） | `v111.1` 兼容缝隙编译通过 |
| `python scripts/verify_project.py` | 源码全量 | **PASS** | `STS2_Things source audit: PASS` |
| `DepthsProbe --external-sim-only` | `v114.0` | **PASS（63 assertions）** | `Hook.ModifyDamage` 最大嵌套深度严格 `== 1`（零递归重入）；力量+易伤单点/AoE 转移精准；`STS2Mobile`/`GodotSharp`/`Mono.*`/动态 `AssemblyBuilder` 全部跳过 |
| `DepthsProbe --column-rules-only` | `v114.0` | **PASS（191 assertions）** | A0/A20、1P/4P 全量减伤/转移/格挡/穿甲/AoE/破层/眩晕/攻防预算 |
| `DepthsProbe --column-tracks-only`（OpenGL Compatibility GPU） | `v114.0` | **PASS（28 assertions）** | 3 层活体 + 3 层独立原生 `SpineSprite` 储备、`GetNormalMaterial() == null`、`RestoreReservePoses` 清空重建、渲染输出实图核验 |
| `ThingsConfigProbe --potions-only` | `v114.0` | **PASS** | `PorcelainSealDamagePatch` 原始 `out int __state` 战斗回归全部通过 |
| `DepthsProbe --external-sim-only` | `v111.1` | **PASS（63 assertions）** | 与 `v114.0` 完全一致 |
| `DepthsProbe --column-rules-only` | `v111.1` | **PASS（191 assertions）** | 与 `v114.0` 完全一致 |

---

## 4. 衍生物与配套文件

- 渲染验证定格图：[docs/previews/human_face_column_android_hardening_preview.png](../previews/human_face_column_android_hardening_preview.png)
- 回归探针增强：[tools/DepthsProbe/DepthsExternalSimulationRegression.cs](../../tools/DepthsProbe/DepthsExternalSimulationRegression.cs)、[tools/DepthsProbe/DepthsColumnTracks.cs](../../tools/DepthsProbe/DepthsColumnTracks.cs)
- 说明：本轮为纯逻辑与节点实例化兼容性加固，未修改 Spine 骨骼动作、贴图或 VFX，故无新增动画 GIF。

## 5. 剩余边界与玩家侧建议

- 本机仅具备 Windows Godot 4.5.1 + OpenGL Compatibility 环境，无法直接运行 Android ARM64 `STS2Mobile` 实机；此次已将人面柱命中链路上的全部 3 项已知移动端高危实现（递归 Harmony `decimal+out` DMD、活体 `SpineSprite.Duplicate()` + `SetNormalMaterial(null!)`、首次受击扫描动态/`STS2Mobile` 程序集）一并清零。
- 建议同步提醒玩家更新/关闭与 `v0.114.0` 不兼容的旧 Mod（特别是 `RitsuLib 0.6.13`、`BaseLib 3.3.2`、`RepeatableEnchantments 0.110.1`、`Sts2GodMod 1.7.10`），并在手机端用新版本实测单开 `STS2_Things` 击中上/中/下层与破层。
