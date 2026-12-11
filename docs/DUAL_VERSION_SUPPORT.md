# STS2_Things 双版本支持

## 当前目标

| 实现目标 | 实际游戏版本与分支 | 编译常量 | 引导内嵌资源 | 目标清单 |
| --- | --- | --- | --- | --- |
| `v111.1` | `v0.111.0 / v0.111.1`，Steam 正式版分支（official） | `STS2_V111_1` | `STS2_Things.Implementations.v111.1.dll` | `manifests/v111.1/STS2_Things.json` |
| `v115.0` | `v0.115.0`（commit `5b7e59a8`），Steam 最新测试分支（public-beta） | `STS2_V113_1;STS2_V114_0;STS2_V115_0` | `STS2_Things.Implementations.v115.0.dll` | `manifests/v115.0/STS2_Things.json` |

双版本基线已由旧 `v111.1 + v114.0` 迁移至 **`v111.1 + v115.0`**（commit `5b7e59a8`）。统一清单 `STS2_Things.json` 的 `min_game_version` 保持为 `v0.111.0`；`v0.107.1`、`v0.110.1`、`v0.113.0`、`v0.113.1`、`v0.114.0` 等历史参考目标不再作为当前编译目标。

对外交付保持同一套四文件（`STS2_Things.json`、统一引导 `STS2_Things.dll`、共用 `STS2_Things.pck`、可选 `STS2_Things.BaseLibBridge.dll`）。两套实现程序集内部名均为 `STS2_Things`，每个游戏进程仅解包并加载匹配当前客户端的一套实现。联机玩家须使用相同游戏版本与同一统一包。

## 原生 API 适配（`STS2_V111_1` / `STS2_V115_0`）

- **`v0.115.0` 增量变更适配**（`STS2_V115_0` 与 `STS2_V113_1;STS2_V114_0` 累积启用）：
  - **`DamagePreviewTiming` 伤害预览时机**：`AbstractModel.ModifyHpLostAfterOsty` 与 `ModifyHpLostAfterOstyLate` 新增第 6 参数 `DamagePreviewTiming timing`，所有覆写该减伤/护主/锁血回调的模组能力与遗物均按 `STS2_V115_0` 条件编译对齐 6 参数签名。
  - **`MerchantSynchronizer` 5 参数构造**：`MerchantSynchronizer` 构造函数扩展为 5 参数（新增 `MapSelectionSynchronizer` 与 `RunLobby?`），商人猜拳与假商人同步路径按两版各自构造签名条件编译。
  - **`ResolveTurnEndCardEffects` 牌堆安全守卫**：针对 `v0.115.0` 回合末手牌效果结算流程（`ResolveTurnEndCardEffects`）补充对处于 `Play` 牌堆或已移除手牌的防护，避免回合末衍生/消耗牌状态异常。
  - **`EventSynchronizer.Events` 枚举化**：`EventSynchronizer.Events` 属性返回类型由 `IReadOnlyList<EventModel>` 变更为 `IEnumerable<EventModel>`，事件与联机小游戏同步代码统一通过枚举遍历而非索引/列表强转访问。
- **`v0.114.0` 累积变更适配**（保留于 `STS2_V114_0`）：
  - `ArrowSlot.DestroyAfterImpaled` 与 `ArrowStatus.Destroyed` 已随 `QuietusPower` 重做被移除；`Sts2VersionSeam.RemoveCreatureWithoutDeathOrEscape` 与 `FoolArrowTargetabilityPatch` 直接回收箭矢，彻底修复墓潮蛞蝓吞噬尸体、异彩史莱姆分裂及愚者箭矢时的 `MissingMethodException`。
  - `CardModel.UpgradeInternal` 签名变为 `UpgradeInternal(bool silent = false)`、`DowngradeInternal` 变为 `DowngradeInternal(int downgradeAmount = 1)`、`Creature.DamageBlockInternal` / `LoseHpInternal` 增加 `dryRun` 预览参数，通过独立面向 `v0.115.0` `sts2.dll` 编译保持零 IL 签名错配。
  - `DreadRunModel` 将 `ApplyCurrentDominion()` 迁移至 `BeforeActEntered()`，本模组 `EncounterModel.GetDominion` 后置补丁无感兼容。
- **程序集关联与存档属性缓存**：`v111.1` 与 `v115.0` 均原生支持官方 `ModManager.AssociateAssemblyWithMod`，并由 `ModelIdSerializationCache` 自动扫描关联程序集中的 `[SavedProperty]`。
- **战斗单位节点解析**：两版统一通过 `NCombatRoom.Instance?.GetCreatureNode(creature)` 获取战斗场景单位节点。
- **死亡回调与生命上限损失**：`v111.1` 使用四参数死亡 Hook 与 `isFromCard: false`；`v115.0` 使用包含 `CardModel?` 来源的五参数死亡 Hook 与 `cardSource: null`。
- **巨岩（CaveGod）交互与章节房间生成**：按两版各自 `NCreature` 可交互接口与 `ActModel.GenerateRooms` 重载签名条件编译。
- **商人猜拳、联机大厅与 F2 反馈**：分别按 `v111.1` 与 `v115.0` 的 `MerchantSynchronizer`、`NMerchantRoom`/`NStandardMerchantRoom`、`StartRunLobby`/`JoinFlow` 及 `FeedbackLogFiles` 签名条件编译。
- **隔离探针**：`tools/ProbeSupport/ProbeRuntimeApi.cs` 统一封装两版开局、进阶、选牌、死亡和生命周期差异，仅用于验证探针，不进入发布包。

## 引导判定（`DetectTarget`）与注册

1. `UnifiedBootstrap.DetectTarget` 在进程内检查当前已加载 `sts2.dll` 的真实运行时签名：
   - 当同时满足现代五参数死亡 Hook、`NStandardMerchantRoom`、`BeforeAnimPlayedInCompendium`、`v0.114.0` 指纹（`BeforeActEntered`、`CardModel.UpgradeInternal(bool)` 且移除 `ArrowSlot.DestroyAfterImpaled`），以及以下 3 项 **`v0.115.0` ABI 指纹**时，判定为 `v115.0`：
     1. 存在 `MegaCrit.Sts2.Core.Entities.Creatures.DamagePreviewTiming`，且 `AbstractModel.ModifyHpLostAfterOsty` 具有第 6 参数为 `DamagePreviewTiming` 的 6 参数重载；
     2. `MegaCrit.Sts2.Core.Multiplayer.Game.MerchantSynchronizer` 具有公开 5 参数构造函数；
     3. `MegaCrit.Sts2.Core.Multiplayer.Game.EventSynchronizer.Events` 属性类型为泛型 `IEnumerable<>`（而非 `IReadOnlyList<>`）。
   - 当具备 `v0.111.0 / v0.111.1` 正式版签名（六参数伤害 Hook、`CombatId`、无 `CardModel` 参数的四参数死亡 Hook 及传统 `NMerchantRoom`）时，判定为 `v111.1`；
   - 其余客户端 ABI（包括过时的 `v0.113.x / v0.114.x` 测试版）直接抛出清晰的版本范围诊断，绝不误加载不匹配实现。
2. 选定目标后，引导从嵌入资源读取对应 `STS2_Things.Implementations.<target>.dll`，调用 `ModManager.AssociateAssemblyWithMod` 完成官方模型、本地化与 `[SavedProperty]` 归属注册，再触发所选实现的初始化入口。

## 构建与验证命令

- **源码与契约静态审查**：
  ```powershell
  python .\scripts\verify_project.py
  ```
- **单版本构建**（未显式传 `-DataDir` / `-SourceRoot` 时自动读取 `STS2_DATA_DIR_V111_1` / `STS2_DATA_DIR_V115_0` 或隔离运行时，以及同级 `STS2-V111.1` / `STS2-V115.0` 源码树）：
  ```powershell
  .\scripts\build.ps1 -TargetVersion v115.0
  .\scripts\build.ps1 -TargetVersion v111.1 -ReusePck .\build\v115.0\STS2_Things.pck
  ```
- **全量双版本构建、探针回归与统一包生成**：
  ```powershell
  .\scripts\build-all.ps1
  ```
- **单独组装与校验统一包**：
  ```powershell
  .\scripts\build-unified.ps1
  .\scripts\verify-unified-package.ps1
  .\scripts\test-unified-startup.ps1 -TargetVersion v111.1
  .\scripts\test-unified-startup.ps1 -TargetVersion v115.0
  ```
