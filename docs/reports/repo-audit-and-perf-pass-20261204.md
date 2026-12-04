# 全仓代码审查、性能优化与真机核验落地报告（2026-12-04）

> **合入与核验状态（2026-12-04 22:20 CST）**：本报告最初由 `Q-xuan` 在无 `sts2.dll` 的 Linux 环境下通过 Cursor Cloud Agent **Auto** 产出（PR #3）。现已在本地 Windows 环境下对照 `v0.114.0` / `v0.111.1` 反编译原版源码完成逐项复核，补修 PR #1 缺陷、精简 PR #2 冗余基准文件、落地 PR #3 确诊的 3 项 P2 修复，并通过双版本零警告编译与原生探针回归。

## 最终合入记录（`Adnermo/STS2_Things_Private` `main`）

| 批次 | 来源 | 最终 Commit | 净变更 | 备注 |
| --- | --- | --- | --- | --- |
| 基线快照 | 未发布第三幕 WIP | `0c40267b` | — | 基于 `v2.1.2`（`0df428a8`）增量快照；**public `origin` 未改动** |
| PR #1（已 Squash Merge） | `Q-xuan:cursor/audit-fixes-and-perf-11d8`（补修 `20ceb996`） | `c4d6b483` | 22 文件，`+376/-107` | 采纳 6 项 Bug 修复 + 9 项性能优化；修正 `ThingsAsciiEncoded` 回归；剔除 `ThingsUnlockCrossroadAction` 与永久负缓存 |
| PR #2（已 Squash Merge） | `Q-xuan:fix/f2-diagnostics-redaction-and-performance`（清理 `6b99cc53`） | `dfdc36de` | 7 文件，`+113/-12` | 保留凭据脱敏、`Span.Split` 与 D1 复合索引；剔除 12 个绑定私人 fork 的一次性基准/证据文件 |
| P2 后续修复 | 本地核验确诊项 | `9149784e` | 10 文件，`+582/-269` | 第三幕双 Boss 幂等、改图事件刷新与未开横路保留、5 个小游戏断线复位与中途死亡离场 |

---

## 一、PR #1 7 项 Bug 修复核验与处置

| # | 文件与位置 | 根因与核验结论 | 最终处置 |
| --- | --- | --- | --- |
| 1 | `STS2_Things/Powers/ThingsMarginWardPower.cs:26,47-51`<br>`STS2_Things/Powers/ThingsInkVolleyPower.cs:26,56-60` | **确诊（P1）**：`readonly Dictionary<CardModel, int>` 在 `AbstractModel.MutableClone()`（`MemberwiseClone()`）后跨克隆共享并向规范单例泄漏引用（全仓仅此 2 处）。 | **已采纳**（移除 `readonly`，`DeepCloneFields()` 改 `= new()`） |
| 2 | `STS2_Things/Hooks/MonsterContentPatches.cs:448-467` | **确诊/潜在（P3）**：`yield return` 包裹 `[ThreadStatic]` 作用域，未释放或跨线程枚举会泄漏（原版 `AssetSets.cs:137,191` 当前为同步消费）。 | **已采纳**（`try/finally` 内 `.ToArray()` + 补 `if (__result is null) return;`） |
| 3 | `STS2_Things/Events/ThingsTidalSmugglerTunnel.cs:98-118,261-267` | **部分/潜在（P2–P3）**：同行已付费横路可能被选为唯一保留边或误删。 | **已采纳**（限定 `c.coord.row > current.coord.row`） |
| 4 | `STS2_Things/Map/ThingsUnlockCrossroadAction.cs:175-193` | **极低概率（P3）**：原版 `PlayerCmd.LoseGold` 为同步扣款；**原补丁有缺陷**，`catch` 仅回滚 `FromColumn`/`Payer` 未退还已扣玩家的 `Gold`/`GoldSpent`，异常会导致关路却扣钱、重试重复扣费。 | **已剔除回退**（保持基线实现） |
| 5 | `STS2_Things/Config/ThingsModConfig.cs:1055-1122` | **确诊（P1–P2）**：瞬时 `IOException` / `UnauthorizedAccessException` 被当作 JSON 损坏并 `Save()` 覆写默认配置；备份 `File.Copy` 未捕获权限异常。 | **已采纳**（拆分读取异常跳过 `Save()`，放宽备份 `catch` 至 `Exception`） |
| 6 | `STS2_Things/UI/Config/NThingsTuningPopup.cs:80-93` | **确诊（P3）**：`_ExitTree()` 未刷新 `_dirtyPendingSave`。 | **已采纳** |
| 7 | `STS2_Things/Audio/NativeSfxPlayer.cs:980-1018`<br>`STS2_Things/Audio/SfxHooks.cs:138-156` | **部分（P3）**：`UnifiedBootstrap` `LoadFromStream` 下 `Assembly.Location == ""`。原补丁两文件重复复制、空路径未缓存（Android 反复扫描）且捆绑永久负缓存。 | **已微调采纳**（收敛为 `NativeSfxPlayer.ResolveModRoot()`，在 `ModManager.GetLoadedMods()` 非空后缓存流加载回退；**移除永久负缓存**） |

---

## 二、PR #1 10 项性能优化核验与处置

| # | 文件与位置 | 优化内容 | 最终处置 |
| --- | --- | --- | --- |
| 1 | `CollagedCardPatches.cs` / `AsciiCardPatches.cs` / `ScribbledCardPatches.cs` | `ConditionalWeakTable<NCard, object>` 跳过普通牌反射与子树遍历。 | **已微调采纳**（先 `TryGetValue` 再 `AddOrUpdate`，避免重复写锁） |
| 2 | `ThingsAsciiEncoded.cs:687-736` | 仅手牌首张可变 `ThingsAsciiEncoded` 触发 `SyncHandScaling`（`O(k^2)` → `O(k)`）。**发现严重回归**：已带词条的牌进入/重排至手牌 `0` 号位时压制后续同词条牌但自身分支未同步。 | **已修复回归后采纳**（`ReferenceEquals(card, Card)` 补 `else if (card.Pile?.Type == PileType.Hand) SyncHandScaling(card.Owner);`） |
| 3 | `NThingsSettingsSubmenu.cs:55,408-423`<br>`ThingsSettingsCatalog.cs:1282-1365` | `_refreshQueued` 帧内合并 + 事件池总权重按 `ThingsModConfig.Version` 缓存。 | **已微调采纳**（增 `InvalidateEventWeightCache()` 于 `RefreshAll()` 清除，写回时复核版本号） |
| 4 | `MultiplayerCompat.cs:39-49,135-153` | 订阅 `AssemblyLoad` 维护 volatile epoch 无锁命中缓存。 | **已微调采纳**（过滤 `if (!e.LoadedAssembly.IsDynamic)`，防止 Harmony 动态程序集抖动缓存） |
| 5 | `ThingsCardModel.cs:66-73`（及 `NativeSfxPlayer.cs` / `SfxHooks.cs`） | 缺失卡图 / 音频永久写入负缓存且无失效机制。 | **已剔除回退**（避免 PCK 未挂载/延迟挂载时永久卡默认图或静音） |
| 6 | `ThingsCaveGodBody.cs:120-149` / `ThingsCaveGodHand.cs:120-134` | `LeftHand` / `RightHand` / `Body` LINQ 改 `foreach`。 | **已采纳** |
| 7 | `NJourneyLibraryBackground.cs:71,204-210,274-281` | 绑定阶段预计算 `(CpuParticles2D Node, Vector2 TargetGravity)`。 | **已采纳** |
| 8 | `NMycorrhizalLink.cs:13-15,176` | 脉冲色提升为 `static readonly Color`。 | **已采纳** |
| 9 | `CrossroadPlan.cs:40-79` | `Fingerprint` 去 LINQ，保持 FNV-1a 比特一致。 | **已采纳** |
| 10 | `shaders/vfx/ascii_crt_screen_postfx.gdshader:14`<br>`shaders/backgrounds/journey_rest_site_heat_haze.gdshader:8` | `filter_linear_mipmap` → `filter_linear`（无 `textureLod`/`textureGrad`/bias）。 | **已采纳** |

---

## 三、PR #2 F2 凭据脱敏与后台索引（`dfdc36de`）

- **保留 7 个核心/测试文件**：
  - `STS2_Things/Diagnostics/LogSanitizer.cs`：新增 `QuotedSecretRegex`（`RegexOptions.NonBacktracking`，`O(n)` 无 ReDoS），在路径规范化与截断前脱敏 JSON 及单/双引号凭据字段。
  - `STS2_Things/Diagnostics/BugReportSchemaV4.cs`：`DiffStateDumps` 改 `ReadOnlySpan<char>.Split('\n')` + `SequenceEqual` 快路径，Schema v4 输出字节一致。
  - `services/bug-reports/migrations/0003_desync_index.sql`、`schema.sql`、`migrate.mjs`、`tests/worker.test.mjs`：幂等全量复合索引 `idx_reports_desync_date ON reports(has_desync, created_at DESC)`（支持参数化 `has_desync=?` 双值查询）。
  - `tools/BugReportStoreTests/SchemaV4Tests.cs`：新增 12 项回归断言（共 111 项）。
- **剔除 12 个冗余文件**：`tools/BugReportPerf/*`（硬编码 fork commit `0c40267b`、Linux `taskset`、939 行 `package-lock.json` 与 `fixture-v4.json`）、`docs/reports/evidence/f2-diagnostics-20261204.jsonl`、`docs/reports/diagnostics-performance-20261204.md`，并恢复 PR #2 中的 `docs/README.md`。

---

## 四、原 6 项“待核验潜在 Bug”源码定论与 P2 修复（`9149784e`）

对照 `STS2-V114.0/src` 与 `STS2-V111.1/src` 反编译源码逐一核验：

| # | 原报告怀疑点 | 定论 | 严重度 | 处置与依据 |
| --- | --- | --- | --- | --- |
| 1 | 第三幕双 Boss 重复抽取与 RNG 消费（`ThingsJourney.cs` / `JourneyMapPatches.cs`） | **确诊 Bug** | **P2** | **已修复（`9149784e`）**：原版 `A10+ DoubleBoss` 会在 `GenerateRooms` 内先写入双 Boss（约 50% 互换），`GoldenCompass` 会再次调用 `CreateMap`。现保持单参 `EnsureDualBossesAssigned(Rng)` 幂等（通过 `RoomSet._boss` 与 `SecondBoss` 均非空且非 `DeprecatedEncounter` 判重，兼容反射探针 ABI），新增 `ReassignDualBosses(Rng)` 并为 `JourneyGenerateRoomsPatch.Postfix` 加 `[HarmonyPriority(Priority.Low)]`（排在 `ConfiguredRunGenerateRoomsSecondBossFallbackPatch` 之后）。 |
| 2 | 5 个小游戏事件死人卡退 & `OperationCanceledException` 泄漏 | **部分成立** | **P2** | **已修复（`9149784e`）**：入场已死玩家原版 `EventModel.BeginEvent:251-255` 会自动结束，仅中途死亡会卡住；本地 UI 取消为**误报**（仅 `!IsRunActive` 才 `TrySetCanceled`），但**联机远端队友断线**（`CancelWaitersForPeer`）**确诊**会残留 `_settling = true` 且扣光金币。现移除 5 事件 `BeginSettlement()` 的 `IsDead` 阻断（死人安全离场无奖励 / `GENERIC.youAreDead.description`），全异步选项包裹 `try/finally` 清 `_settling`，`OCE` 时复位回 `INITIAL` 选项（遵循原版 `EventSynchronizer.ChooseOptionForEvent` 断线重连不得为 `IsFinished` 的约束），`ThingsClamClaw` 与 `ThingsBilgeMines` 改在收到 `outcome` 后扣费（`ThingsForestPlinko` 扣血仍前置以保留致死页 `DROP.loss`）。 |
| 3 | 共享事件延迟消费 `EventModel.Rng` 致联机脱同步（`ThingsBronzeCauldron.cs:294`） | **误报** | — | **无需改动**：原版 `EventSynchronizer.cs:118-125` + `EventModel.cs:241` 为每个玩家克隆体分配独立 `new Rng(...)`，网络顺序不会互相污染。 |
| 4 | 改图事件与 `CrossroadPlan.Fingerprint` 交互 | **确诊 Bug + 额外发现** | **P2** | **已修复（`9149784e`）**：`ThingsCrossroads.EnsurePlan` 在指纹变化时改为**同时保留有效已付路与有效未开横路**（`ValidUnopenedPair` 校验节点仍有效、非同类型、无直连、无中间插点），仅空缺时按行距 `>= 2` 补齐。**额外修复**：`ThingsSeaSignalSwitchbox.RefreshLiveMapVisuals()` 原漏调 `SetMap(...)` 导致 `NCrossroadLayer` 旧锁按钮残留并报 `Stale`；两改图事件均改为先无条件同步 `EnsurePlan`（兼顾无头/联机），再 `SetMap` + 恢复 `InitMarker` + `RefreshAllPointVisuals()`，并将 `Switchbox.IsPrimarySharedActor` 对齐为首个存活玩家。 |
| 5 | `ThingsSootSeagull.cs:281-343` 在渲染帧循环结算伤害/偷牌 | **部分/边界** | **P3** | **暂缓**：**无联机/无头不同步**（`CombatManager.ExecuteEnemyTurn:1518` 会 `await` 完成再算校验和，RNG 在飞行前已执行），仅忽略 `FastModeType.Instant`。 |
| 6 | `BugReportStore.FlushJournal(force: true)` 主线程同步阻塞 | **误报** | — | **无需改动**：线上唯一调用（`BugRunRecorder.Core.cs:884`）传 `force: false`（每 30s 异步落盘）；`force: true` 仅探针/单测调用。 |

---

## 五、中大型性能优化待办（实查定性，暂未改动）

1. **`NJourneyTrainBackground.cs` `SetShaderParameter`**：**真实（轻-中）** — 133 处调用、0 缓存 `StringName`，静态 uniform 亦每帧重设。
2. **`NJourneyRailwayLayer.cs:202-217`**：**夸大** — 关图已早退且有脏检查，仅开图且 `_isA10BridgeActive` 时逐帧重绘。
3. **`BugReportStore.cs:194`**：**部分真实（低影响）** — 30 秒节流且文件 I/O 已在 `Task.Run`。
4. **`shaders/cards/frozen_glaze.gdshader`**：**真实（轻 GPU）** — 未碎裂时中心像素仍执行 18-tap Voronoi（边角是有意 `idle_corner_crack`）。
5. **`NThingsSettingsSubmenu.cs:1353-1360`**：**真实（仅设置页）** — `UpdateMode.WhenParentVisible` 关闭设置即停，局内零开销。
6. **`ThingsPrismRefractionPower.cs` / `ThingsQuirkPower.cs`**：待实机战斗 Profiler 确认后再决定是否重构。

---

## 六、本地 Windows 实测验收矩阵（2026-12-04）

构建产物来自基于 `0c40267b` 的纯净隔离树（与合入 `private/main` 的源码字节完全一致，排除本地并行会话的未完成 WIP）：

- `v114.0` `STS2_Things.dll` SHA-256：`74088CB24F067F223DF2DB3CF8ADA04E7594BD30704F67EEA9A6FD896CE6F288`
- `v111.1` `STS2_Things.dll` SHA-256：`0BADDD777D7BFECA8341592A124AE0961CCC2D96D80E1143B4B7B19EACBD8367`

| 验收项 | 目标版本 | 结果 | 详情 |
| --- | --- | --- | --- |
| `python scripts/verify_project.py` | 源码门禁 | **PASS** | 全仓静态审计通过（并行会话新增 `ThingsCorsairGalleonEncounter` 未进入本轮提交） |
| `dotnet build STS2_Things.csproj -c Release` | `v114.0` | **PASS** | 0 warning / 0 error（12.49s，`TreatWarningsAsErrors=true`） |
| `dotnet build STS2_Things.csproj -c Release` | `v111.1` | **PASS** | 0 warning / 0 error（12.49s） |
| `tools/BugReportStoreTests` | `.NET 9` | **PASS** | **111 / 111** 断言通过 |
| `node --test services/bug-reports/tests/worker.test.mjs` | Miniflare / D1 | **PASS** | **12 / 12** 集成测试通过（7.73s，含 `EXPLAIN QUERY PLAN` 命中 `idx_reports_desync_date`） |
| `verify-harmony-targets.ps1` | `v114.0` / `v111.1` | **PASS** | 双版通过（47 个 `SavedProperty` 类型、`Merchant bargain presence: PASS`） |
| `test-journey-events.ps1` | `v114.0` / `v111.1` | **PASS** | 双版 **3,953** 断言通过（含 `Switchbox` 与 `SmugglerTunnel`） |
| `test-act1-minigame-events.ps1` | `v114.0` / `v111.1` | **PASS** | 双版 **1,547** 断言通过（覆盖全部 5 个小游戏事件） |
| `CaveGodProbe -- --imagination-beast-actions` | `v114.0` | **PASS** | 覆盖 `ThingsAsciiEncoded` / `Collaged` / `Scribbled` 与七形态 |
| `CaveGodProbe -- --journey-map-verify` | `v114.0` | **PASS** | 9 列铁道、20 种子 Crossroads / `SavedActMap`、双 Boss 与 A10 双 Boss 全绿 |

### 既有无关测试基线说明（未在本轮改动）
- `CaveGodProbe -- --crossroads`：`VerifyCrossroadSaveFiltering` 与 `VerifyCrossroadActPricing` 均通过；`CrossroadRegression.cs:169`（`VerifyCrossroadOpenEdgeGenerationInvariance`）命中基线 `CrossroadPlan.cs:91` 既有的 `a.Children.Contains(b)` 过滤问题（本轮未改动 `CrossroadPlan.Generate`）。
- `ThingsConfigProbe`：模组正常加载，命中既有过时数量断言（`Expected 30 *StatPercent entries, got 53`，因第三幕新增怪物）。
