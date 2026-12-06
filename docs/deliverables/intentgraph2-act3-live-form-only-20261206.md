# 第三幕「征程」IntentGraph2 战斗内单形态/分阶段意图图适配交付（2026-12-06）

- **日期**：`2026-12-06`
- **基线版本**：保留当前工程版本不变（未改动 `<Version>`，未安装至 Steam `mods/`，未覆盖 `build/` 既有产物，未发布工坊）
- **适配目标**：`intentgraph2`（Steam Workshop `3747528152`，`v1.7.1`，含 `intentgraph2core.dll` 与 `intentgraph2core-lt-0.113.0.dll`），遵循 [ADR-0003](../adr/0003-intent-graph-adaptation.md) 零硬依赖、零 `Compatibility/Mods/` Harmony 补丁、零内容层 `#if` 原则
- **确认口径**：
  1. **范围**：仅第三幕多形态/多阶段全套 **8 怪**（其余 81 怪与第二幕双 Boss 原样保留；`TicketInspector`/`TicketSeller` 既有 `!inBestiary && m.IsProvoked` 裁剪保持不变）。
  2. **图鉴（`inBestiary == true`）**：完整保留全形态/全阶段总图，便于查阅全局机制。
  3. **注解（`note`）**：战斗内（`!inBestiary`）同步切换为**仅当前形态/阶段**的精简说明，去除已过期或未进入阶段的文字噪音。
- **动态图说明**：`IntentGraph` 为静态流程图悬浮 UI，无连续骨骼动画；沿用 [intentgraph2-adaptation-20261205.md](intentgraph2-adaptation-20261205.md) 约定，以 `IntentGraph2 v1.7.1` 原生 OpenGL 3 实机渲染拼图代替 GIF 验收。

---

## 1. 成品与实机渲染预览（Finished Artifacts）

### 想象之兽（`ThingsImaginationBeast`）：图鉴 9 行 / 27 招 → 战斗内单行 3 招（高度 `13.00 → 1.48`，`-88.6%`）

![想象之兽战斗内单形态意图图实机拼图](../previews/intentgraph2-act3-live-imagination-zhs.png)

### 第三幕其余 7 怪：战斗内按阶段实时切换与注解裁剪

![第三幕其余 7 怪战斗内分阶段意图图实机拼图](../previews/intentgraph2-act3-live-others-zhs.png)

### 改动文件清单（严格限定 6 源码 + 2 预览图）

| 文件 | 变更摘要 |
| --- | --- |
| [`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json) | 89 怪全覆；条目 **`299 → 355`（`+56`）**，行数 **`25,659 → 27,872`（`+2,213`）**，LF 无 BOM；保留全部 8 怪 `inBestiary` 完整总图（并移除 `ThingsImaginationBeast` 冗余的 4 份 536 行全图 `hasPower_THINGS_PURITY_POWER` 克隆） |
| [`STS2_Things/localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json) | 更新 **4** 键（`corsair_galleon.note_fury_{a0,a8}`、`dining_car_waiter.note_cartless_{a0,a8}`）+ 新增 **42** 键，总计 **`356 → 398` 键**（排序、LF 无 BOM） |
| [`STS2_Things/localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 同步更新 **4** 键 + 新增 **42** 键，总计 **`356 → 398` 键**（`AQUA_RIPPLE` 英文标题对齐官方 `eng/monsters.json` 为 `"Ripple"`） |
| [`STS2_Things/Monsters/ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs#L128-L151) | 新增只读 `internal int IgActiveFormState`（`0` = 星夜开篇粉刷；`1..8` = 8 大形态循环；非星夜起手态在 `OpeningPaintOver` 即直入循环） |
| [`STS2_Things/Monsters/ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs#L97-L100) | 新增只读 `internal bool IgIsReviving`（0 HP 坍缩待重折判定） |
| [`STS2_Things/Monsters/ThingsCoalbellyFurnace.cs`](../../STS2_Things/Monsters/ThingsCoalbellyFurnace.cs#L130-L136) | 新增只读 `internal int IgResumeAfterVentIndex`（`0` = 喷渣、`1` = 溅火星、`2` = 汽笛炮） |
| [`docs/previews/intentgraph2-act3-live-imagination-zhs.png`](../previews/intentgraph2-act3-live-imagination-zhs.png) | `2280×1460` 实机渲染拼图（左侧图鉴 9 行对照 + 右侧全部 10 种战斗态单行图含千禧首至/重入切换） |
| [`docs/previews/intentgraph2-act3-live-others-zhs.png`](../previews/intentgraph2-act3-live-others-zhs.png) | `2280×2243` 实机渲染拼图（其余 7 怪全部阶段转场实机面板，标题与动态改名原汁呈现） |

---

## 2. 设计要点与 8 怪路由对照（Design & Routing）

基于对 `intentgraph2core.dll`（`v1.7.1`）的反编译核实：
- **表达式类型**：`TwoOperandExpression` / `ValueOperand` 仅支持 `int` 与 `bool`（不支持字符串字面量），因此 3 处只读辅助属性全部暴露为 `internal int` / `internal bool`（`VariableContext` 通过 Harmony `Traverse` 直接反射读取，无 IL detour）。
- **动态热切换**：`IntentDefinitionList.FindFirstMatchIntentDefinition` 逆序匹配（末条命中胜出）；`IntentGraphHost.Create` 每次悬停（含已打开/钉住面板）均比对 `GetIntentDefinition(...) != graph.IntentDefinition`，变更时自动重建图并 `ResetSize()`，无需设置 `upToDateCondition`（该字段仅用于显示 `"Outdated"` 告警横幅）。
- **消除零警告陷阱**：首轮实机探针捕获到 `ThingsMoonCelestial` / `ThingsSunCelestial` 常驻分支在仅去掉 `secondaryInitialStates` 时触发 `MonsterStateNodeConverter` 的 `State 'MOON_SET_MOVE' / 'ECLIPSE_CONVERGENCE_MOVE' is not included in the graph` 警告（共 8 条）；改为显式声明 5 节点 `stateMachine` 后保持完全一致的 3+2 视觉布局，且双版本 `igWarns` 归零。
- **视觉间距精修**：首轮逐图目视检查发现 `铁帆海盗船`（跳帮）与 `燃煤胃炉`（闭合 / 爆门）的底部黄色回环箭头紧贴注解文字上沿（`y=1.50`）；统一调至 `y=1.74` 后重新打包、重渲并复验，留白舒适清晰。

| # | 怪物 | 图鉴总图（`inBestiary`） | 战斗内分支（`!inBestiary`，按 `zhs` `ShowMoveDetail=true` 实测尺寸） | 新增/复用 `m.*` 条件 |
| --- | --- | --- | --- | --- |
| 1 | **想象之兽** `ThingsImaginationBeast` | 27 招 / 9 行（`20.72×13.00`） | **18 条**单行 3 招分支（`6.68–10.70 × 1.48`）：`0` 星夜起手、`1` 星夜循环、`2` 拼贴、`3` 立体、`4` 水墨、`5` 千禧首至（水波赐纯净）& 重入（`hasPower_THINGS_PURITY_POWER` → 活力 `2/3/3/4`）、`6` 极繁、`7` 字符、`8` 现实（已施祛魅） | `m.IgActiveFormState`（新增）、`m.hasPower_THINGS_PURITY_POWER` |
| 2 | **杰作 #A0003 月** `ThingsMoonCelestial` | 7 招（`12.44×4.30`） | 常驻 5 招 3+2 循环（`9.59×2.68`，显式 `stateMachine` 隐去月落行）；0 HP 过场 2 招 `月落→拂晓`（`6.66×1.48`） | `m.IsMoonSetPending`、`m.IsInDawnIntermission` |
| 3 | **杰作 #A0002 日** `ThingsSunCelestial` | 6 招（`10.63×4.30`） | 常驻 5 招 3+2 循环（`9.28×2.68`，显式 `stateMachine` 隐去合朔行）；0 HP 过场 1 招 `合朔`（`5.61×1.48`） | `m.IsEclipsePending` |
| 4 | **铁帆海盗船** `ThingsCorsairGalleon` | 7 招（`9.88×3.19`） | 跳帮 4 招循环（`7.35×1.74`）；断缆震晕 3 招（`7.09×1.50`）；纯炮击 2 招循环（`4.68×1.50`） | `m.InFuryMode`、`m.IsReelingStunned` |
| 5 | **餐车侍者** `ThingsDiningCarWaiter` | 8 招（`14.81×3.66`） | 餐车存活 `上菜 + 4 路分支`（`13.11×2.28`）；失车暴走 3 招 `翻车→泼茶↔砸盘子`（`6.01×1.50`） | `m.CartDestroyed` |
| 6 | **失败作#C1001 四体 / 六体** `ThingsTetraConstruct` | 5 招（`8.28×3.37`） | 四体 2 招（`6.31×1.48`）；坍缩重折 3 招 `折叠→重压↔六面护盾`（`7.35×1.48`）；六体 2 招（`6.95×1.48`） | `m.IgIsReviving`（新增）、`m.IsHexaForm` |
| 7 | **燃煤胃炉** `ThingsCoalbellyFurnace` | 7 招含 3 路分支（`7.85×6.39`） | 炉门闭合 3 招循环（`8.18×1.74`）；爆门泄压 **4 招直链**（`9.10×1.74`，按游标 `0/1/2` 精确续接 `喷渣`/`溅火星`/`汽笛炮`） | `m.IsDoorBlownOpen`、`m.IgResumeAfterVentIndex`（新增） |
| 8 | **双面星盘卫** `ThingsTwinAstrolabe` | 4 招（`8.88×5.12`） | 烈日 2 招（`8.70×1.48`）；烈日·已翻 3 招（`7.66×1.48`）；静月 2 招（`7.46×1.48`）；静月·已翻 3 招（`6.03×1.48`） | `m.IsMoonFace`、`m.HasForceFlippedThisTurn` |

---

## 3. 分层验证矩阵（Verification Matrix）

所有临时构建产物（`STS2_Things.dll`、`STS2_Things_t5.pck`、独立 `Ig2Probe` 与回归日志）均隔离存放于会话 `scratch/` 目录，未污染仓库 `build/` 与 Steam `mods/`。

| 层级 | 检查项 | 结果 | 关键证据 |
| --- | --- | --- | --- |
| **静态本地化** | `sts2_localization_audit`（`zhs` vs `eng` `intentgraph.json`） | **PASS** | `398` 键完整对齐，`missing_keys=0`、`extra_keys=0`、`issue_count=0` |
| **源码与 PCK 契约** | `verify_project.py` + `verify_project.py --pck STS2_Things_t5.pck`（v2 重打包后） | **PASS** | 全量 `verify_intentgraph_contract`（89 怪键白名单、`relativeTo` 路径、`expand: true`、禁无图能力、零重复 `condition`、零孤立/死键、零 `#if`）全绿 |
| **双版本编译** | `dotnet build -c Release`（`v114.0` & `v111.1` 隔离输出） | **PASS** | `v114.0` **`0w / 0e`**（13.32s）；`v111.1` **`0w / 0e`**（13.27s） |
| **Godot PCK 导出与挂载** | `--headless --export-pack "STS2 PCK"`（v2）+ `verify_pck.gd` | **PASS** | 导出日志仅含 2 行预期无害 `.NET Sdk 10.0.7` 提示（`forbidden: 0`）；`STS2_Things PCK runtime asset contract: PASS` |
| **`v114.0` 真实 `intentgraph2` 探针** | 挂载原生 `SlayTheSpire2.pck` + `STS2_Things_t5.pck` + `intentgraph2.pck` + `intentgraph2core.dll`（OpenGL 3 RTX 5070） | **PASS** | **`igWarns=0, igErrors=0, failures=0, layoutIssues=0`**：89/89 图鉴全过（`zhs`+`eng`，含零意图 `ThingsCombatPropMonster` 预期空图），`39 × 2 语种 × 2 细节模式 = 156` 项第三幕用例全绿，`blankIcons=0`，非星夜起手态 `collage` 精确命中 `state == 2`，千禧重入 `Purity→Vigor` 图标实测切换，渲染 29 张带真实标题面板 PNG |
| **`v111.1` 真实 `intentgraph2` 烟测** | 挂载 `v111.1` 游戏 PCK + `STS2_Things_t5.pck` + `intentgraph2core-lt-0.113.0.dll` | **PASS** | **`igWarns=0, igErrors=0, failures=0, layoutIssues=0`**（`isDread` 与 3 个新 `Ig*` 属性在官方分支零告警） |
| **C# 改动怪物原生行为回归** | `test-imagination-beast.ps1`、`test-tetra-construct.ps1`、`test-coalbelly-furnace.ps1`（顺序执行，`v114.0`） | **PASS (3/3)** | `ThingsImaginationBeast` PASS、`ThingsTetraConstruct` PASS、`ThingsCoalbellyFurnace` PASS（372 assertions） |
| **视觉验收** | 逐张 `read_file` 目视审查渲染单图与 2 张拼图 | **PASS** | 修正 `铁帆海盗船`/`燃煤胃炉` 回环箭头间距（`y=1.50→1.74`）及拼图小节标题对齐正式中文怪名；无重叠、无裁切、无占位符泄漏 |

### 明确未覆盖项（Honest Gaps）
- 未运行全量 `build.ps1` 覆盖 `build/v114.0/` 与 `build/v111.1/`，也未安装至 Steam `mods/` 目录（遵循本次不覆盖发布产物与防并发 `.import` 锁约束）。
- 未启动完整游戏窗口手动悬停 `NCreature` 触发 `IntentGraphHost.Create`（其热切换逻辑已通过 `ilspycmd` 源码核实：`GetIntentDefinition(...) != graph.IntentDefinition` 时自动重生成并 `ResetSize()`；图生成、本地化、图标、标题与 `NIntentGraphPanel` 渲染均由真实 `intentgraph2core.dll` 实机执行）。

---

## 4. 衍生项与后续建议（Derivatives & Follow-ups）
- 本仓库可复现生成器与独立探针位于本次会话 `scratch/`（`build_act3_live_intentgraph_t5.py`、`ig2_probe_t5/`、`build_ig2_previews_t5.py`），未向仓库引入临时脚本。
- **可选后续**：如需将同样口径推广至**第二幕双 Boss**（`CaveGodBody` 3 行 → 当前阶段 1 行、`AbyssalInkmaw` P1/P2 分阶段），可在确认后按同一模式追加。
