# 配置页全量补齐、4 项配置 Bug 修复与 `v3.0.0` 双版本统一包交付（2026-12-05）

## 1. 成品（Finished Artifacts）

- **统一成品压缩包（含 4 个运行文件，未对外发布、未覆写玩家 Steam `mods/`）**：
  - [`dist/v3.0.0/STS2_Things-3.0.0-unified.zip`](../../dist/v3.0.0/STS2_Things-3.0.0-unified.zip) — **`430,418,817` bytes（`410.48 MiB`）**，SHA-256：`7CE08E7F9990B772503DA890EA442FC37FD92E3A2F3345EF2713D72F7D707B70`
  - [`dist/v3.0.0/SHA256SUMS.txt`](../../dist/v3.0.0/SHA256SUMS.txt)
- **包内 4 文件（平铺结构，解压至 `mods/STS2_Things/`；CRC 与逐项 SHA-256 校验通过）**：

| 文件 | 大小（bytes） | SHA-256 | 说明 |
| --- | ---: | --- | --- |
| `STS2_Things.json` | 297 | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` | 统一清单（`version: "3.0.0"`，`min_game_version: "v0.111.0"`） |
| `STS2_Things.dll` | 13,259,264 | `2786FFB94B18CF875E6FFCAB55BEB73960DFACA52AE6E7FAD7E43112CB10BF57` | `STS2_Things.Bootstrap` `3.0.0.0`，内嵌 `v111.1`（511 模型，`8ECCBE76...`）与 `v114.0`（521 模型，`B45FC8BB...`） |
| `STS2_Things.pck` | 819,912,292 | `CC1C5FE54EB45FECD6CE5E570E5D943DEDD608D36875D875DD60E4C8531C5896` | Godot 4.5.1 Mono 全量重导共用资源包（含 `2026-12-05` 全部最新怪物/事件/动效/平衡与最新 `settings_ui.json`） |
| `STS2_Things.BaseLibBridge.dll` | 18,432 | `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0` | 可选 BaseLib 启动器桥 `3.0.0.0`（无 BaseLib 时不加载） |

## 2. 设计与改动说明（Design & Specs）

### 全仓盘点结论
- 「必定遇到征程（第三幕）」(`FeatureGuaranteedJourneyEnabled`) 与全部常规内容均已完整接入配置页（**Boss 10/10**、**非 Boss 遭遇 44/44** 含 `ThingsCorsairGalleonEncounter`、**事件 81/81** 含 12-05 新增 6 事件、**职业牌 5/5**、**药水 25/25**、**涅奥起始遗物 3/3**，0 遗漏）。
- 本轮补齐 **4 个尚未接入的新系统开关**（总配置键 `376 → 380`，379 项自动随房主联机同步 + 1 项本地触屏模式）并修复盘点发现的 **4 个真实配置 Bug + 1 项事件分组缺口**：

### A. 新增 4 个系统开关（Tab 0「常规」，默认均 `true` 与现网一致）
1. **`ActDepthsEnabled`**（启用第二幕：深处）与 **`ActJourneyEnabled`**（启用第三幕：征程）：
   - 文件：`STS2_Things/Config/ThingsModConfig.cs`、`Hooks/DepthsActPatches.cs`、`Hooks/DepthsActPityTracker.cs`、`Compatibility/Mods/ActLikeIt2Compatibility.cs`。
   - 联动规则：手动关闭 `Act*Enabled` 时自动清除 `FeatureGuaranteed*Enabled`；开启 `FeatureGuaranteed*Enabled`（或读档冲突裁决）时自动开启 `Act*Enabled`。
   - 存档与 ABI 安全：保持 `ModelDb.Acts` 注册不动，仅在 `ActModel.GetRandomList` Postfix（及 `ActLikeIt2` Finalizer）用默认/首个非禁用同幕章节替换，零额外 RNG 消耗；关闭 `ActDepthsEnabled` 时同步停用 `DepthsActPityTracker` 触发与计数。
2. **`FeatureCrossroadsEnabled`**（地图金币横路 / Toll Crossroads）：
   - 文件：`STS2_Things/Map/CrossroadPatches.cs`。
   - 新开局（`__state is null`）关闭时跳过挂载 `ThingsCrossroads` 账本；既有存档已序列化的账本仍正常恢复。
3. **`FeatureJourneyCombatPropsEnabled`**（征程战场可破坏物件与拾取物）：
   - 文件：`STS2_Things/Features/JourneyProps/ThingsJourneyPropRegistry.cs`、`Visuals/NJourneyPropLayer.cs`。
   - 关闭时跳过战斗初始化与场景层物件生成（保留带显式 `forcedSpecs` 的独立视觉探针）。

### B. 4 项配置/运行时 Bug 修复与 UI 分组整理
1. **高危 — 列车 6 组遭遇战权重滑块生效**：`Hooks/EncounterSelectionPolicy.cs` 新增 `HasCustomWeights` / `PickWeightedNoRepeat`（复用原版 `GrabBag`）；`Map/Journey/JourneyEncounterRouter.cs` `PickFromSeededCycle` 在存在非 `100%` 权重时改用有放回加权无连抽（全默认 `100%` 时保持原 `UnstableShuffle` 序列完全一致）。
2. **中危 — Blitz 商店琐事遗物门控**（`#if STS2_V113_1`）：`Platform/Blitz/ThingsBlitzShopIntegration.cs` `GetEligibleTriviaRelics` 按 `Event{Backrooms,Medusa,WarmRoyalCell}Enabled` 与 `NeowRelic{MagicGlove,WhiteFlag,CurseRemover}Enabled` 过滤。
3. **中危 — 单人事件池联机事件判漏与空队列洗牌**：`Hooks/DepthsEventPoolPatch.cs` `IsMultiplayerOnlyEvent` 补齐 `ThingsSilentBanquet` 与 `ThingsVolunteersBurden`；空 `events` 队列恢复改用 `EventSelectionPolicy.WeightedShuffleEvents`。
4. **中危 — `ThingsWeightlessScale` 幕序修正**：`Config/ThingsSettingsCatalog.cs` `ActScopeKeys` 由 `["glory", "journey"]` 修正为 `["journey", "glory"]`，横幅正确显示征程占比。
5. **Tab 3 事件分组与中英文案**：
   - 将 9 个列车专属事件拆至独立分组 `THINGS_CFG_ACT_JOURNEY_TRAIN`（`征程 · 列车专属` / `The Journey · Railway`），与 18 项长廊事件分离；`EstimateEventSharesByAct` 对列车事件将 `"journey"` 标记为 `"journey_train"`（修复 `ThingsSunkenPostbox` 弹窗/悬停标签）。
   - `THINGS_CFG_SEC_JOURNEY_ELITE` 补齐「长廊 / Corridor」前缀；补全 `STS2_THINGS-FEATURE_MERCHANT_BARGAIN_ENABLED.hover.desc`；修正内联中文 `"蜂巢" → "巢穴"` 与 `SoulRoes` 权重悬停错字。
   - 同步 `scripts/verify_project.py` `REQUIRED_THINGS_CFG_KEYS`、`docs/CONFIGURATION.md` 与 `v3.0.0` 全处版本号（`STS2_Things.json`、`manifests/{v111.1,v114.0}/STS2_Things.json`、`STS2_Things.csproj`、`bootstrap/STS2_Things.Bootstrap.csproj`、`bridges/STS2_Things.BaseLibBridge/STS2_Things.BaseLibBridge.csproj`、`STS2_ThingsInit.ModVersion`）。

### C. 探针同步修复
- `tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`：将过时硬编码 `30` (`*StatPercent`) 与 `8` (`*Forced`) 改为随 `ThingsSettingsCatalog` 动态校验（当前 `54` / `10`）；修复既有 `BuildDeterministicCatalog` `AmbiguousMatchException`；新增 `VerifyGuaranteedJourneyAndNewSystemToggles()`（覆盖章节启用↔必定联动、RNG 保序、Crossroads 开关、Journey 物件热缓存、列车精英权重 `1000%` 偏移、`weightless_scale` 幕序与 9 项列车事件分组）。
- `tools/UnifiedPackageProbe/Program.cs`：版本号更新为 `3.0.0.0`，`IsKnownModelBase` 补入 `"TemporaryDexterityPower"`（支持 `ThingsOysterAgilityPower` 元数据遍历）。
- `tools/UnifiedStartupProbe/UnifiedStartupProbeNode.cs`：`ModVersion` 断言更新为 `"3.0.0"`。

## 3. 衍生物与动画渲染说明（Derivatives & GIF）

- 本轮为配置键、运行时过滤 Hook、列表分组、本地化文本与 `v3.0.0` 统一打包交付，不涉及新美术原画、骨骼动画或着色器动效改动，因此无需额外导出循环 `.gif`。

## 4. 验收矩阵

| 验收项 | 版本 | 结果 | 详情 |
| --- | --- | --- | --- |
| `dotnet build -c Release` | `v114.0` / `v111.1` / `BaseLibBridge` / `Bootstrap` | **PASS** | 全部 **0 warning / 0 error**（`TreatWarningsAsErrors=true`） |
| Godot 4.5.1 `--import` & `--export-pack` | 共用 PCK | **PASS** | `819,912,292` bytes，import/export 日志 0 `ERROR:`、0 禁止路径 |
| `scripts/verify_pck.gd` | 共用 PCK | **PASS** | `STS2_Things PCK runtime asset contract: PASS` |
| `scripts/verify_project.py --pck` | 源码 + PCK | **PASS** | 全仓合同、双语键 100% 对齐、ModelId 审计通过 |
| `verify-harmony-targets.ps1` | `v114.0` / `v111.1` | **PASS** | 双版 `3.0.0.0`，48 个 `SavedProperty` 类型 |
| `build-unified.ps1` (`UnifiedPackageProbe`) | `v111.1` / `v114.0` | **PASS** | `v111.1`: 511 模型 / `v114.0`: 521 模型（差 10 个 Dread Dominion），内嵌 SHA-256 逐字节一致 |
| `test-unified-startup.ps1` | `v114.0` / `v111.1` | **PASS** | 双版真实加载、药水图集 `38`、配置页 4 页签实机点击 `1,2,3,0,2` 全绿 |
| `test-things-config.ps1` | `v114.0` | **PASS**（见注） | `Things config probe: PASS`（含 44 项 Neow、新增 `VerifyGuaranteedJourneyAndNewSystemToggles`、防连歪保底、联机同步、11 组 Bug 回归） |
| `test-journey-events.ps1` | `v114.0` | **PASS** | **4,120** 断言全绿 |
| ZIP CRC & 逐项 SHA-256 | `dist/v3.0.0/` | **PASS** | `testzip() is None`，4 文件哈希逐字节一致 |

> **注**：`test-things-config.ps1` 内 Godot 进程全部断言通过并输出 `Things config probe: PASS`，仅外层 PS 脚本日志正则捕获到原版 `PacketWriter` 正常扩容提示 `[WARN] Warning: Packet writer is growing from 1024 bytes to 2048 bytes!`（379 项联机同步配置 × 4 字节 = 1,516 字节 > 1,024 初始缓冲，联机包编解码与往返均已 `PASS`）。
