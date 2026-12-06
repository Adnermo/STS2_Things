# STS2_Things 适配 Intent Graph（意图状态机 Mod）

状态：Accepted，2026-12-05。用户已确认按推荐方案完整适配工坊 Mod `intentgraph2`（v1.7.1）。

## 背景

`Intent Graph`（`intentgraph2`）会在对局悬停与图鉴（Bestiary）中自动解析每个 `MonsterModel` 的 `MonsterMoveStateMachine`、Intent 与 `_onPerform` IL 指令以绘制状态流程图。本模组大量深度机制怪（如八形态、双人/四人机制、协同 Boss、动态计数器、隐藏阶段）在默认自动解析下存在以下清晰度与兼容性问题：

1. `ConditionalBranchState` 在无本地化键时一律显示 `"条件?"` / `⚠️ 未知条件`；
2. 自定义 `MonsterState`（`ThingsBloodwingMoth.BAG_BRANCH`、`ThingsImaginationBeast.ImaginationFormRouterState`）被标为 `⚠️ 不完整` 并在节点处断链；
3. 图鉴在 `NullCombatState` / `NullRunState.Instance` 下无法触发战斗内 Hook/Death/Controller 协作，导致人面塔、活体巨岩、铁帆海盗船、检票员/售票员、燃煤胃炉、急刹恶鬼、越框肖像画等二阶段或敌对支路完全不可达；
4. `ThingsRadioJellyfish` 拥有 32 个 `REPLAY_{a}_{b}` 排列状态，自动遍历会导致图鉴空态单一或战斗爆炸，且伤害倍率需要动态/公式解释；
5. `IntentGraphLocalizer.GetMoveName` 贪婪剥离 `_MOVE` 后继续剥离末尾数字，导致 `CRAWL_2_MOVE`、`CRAWL_1_MOVE`、`MULTI6_MOVE`、`REPLAY_*_MOVE` 等招式名查表失配；
6. 经辅助函数或 `AddGeneratedCardToCombat` 注入的能力/卡牌不被自动 IL 扫描识别；`ThingsVakuuRemnantElite` 在 `NullRunState.Instance` 下仍读取当前局内联机人数。

## 决策

1. **零硬依赖声明式主架构**：在 `STS2_Things/intentgraph.json` 与 `STS2_Things/localization/{zhs,eng}/intentgraph.json` 中为全量 89 个具体怪物声明清晰的状态机、分支条件、图标细节补全、动态文本覆写与机制注解，并通过 `export_presets.cfg` 打入共用 `STS2_Things.pck`，原生兼容 `v111.1`（`intentgraph2core-lt-0.113.0`）与 `v114.0`（含 `isDread` 的 `intentgraph2core`），不引入任何针对 `intentgraph2` 程序集的运行时硬依赖。
2. **最小只读辅助与图鉴安全守卫**：
   - 在 `ThingsMonsterModel` 引入基于缓存 `AccessTools.FieldRefAccess`（带 `IsMutable` 守卫）的 `TryGetCreature()` / `TryGetCombatState()` 访问器，消除图鉴或状态探针在未绑定 `Creature` 前读取属性时的 `InvalidOperationException`；
   - 修复 `ThingsVakuuRemnantElite` 在 `GenerateMonstersWithSlots(NullRunState.Instance)` 时泄漏局内多人手数的问题（支持嵌套作用域保存/恢复）；
   - 仅保留 5 个被 `intentgraph.json` 实际引用的纯只读表达式辅助属性（`ThingsCaveGodHand.IgBodyPhase`、`ThingsCorsairGalleon.IgNextBoardingIsRigging`、`ThingsRadioJellyfish.IgLiveEchoDamage`、`ThingsRadioJellyfish.IgRecordedHits`、`ThingsSoulRoe.IgNormalizedStartPhase`），零死代码；
   - `SnailCrawlIntent` 通过 `moveReplacements`（`details` 搭配 `valueText`）在状态机图中直观显示倒计时；普通 `DefendIntent`/`HealIntent` 数值统一写入 `graphPatch.labels`（因 `IntentGraphLayouter` 会静默忽略纯格挡/回复意图上的 `valueText`），暂不在 `Compatibility/Mods/` 新增对 `intentgraph2` 的脆弱画布入侵补丁。
3. **复杂机制的可视化口径**：
   - `ThingsRadioJellyfish` 折叠为清晰 3 步循环（「回放 → 回放 → 调频」），配合 `alternativeMoveNames`、实时伤害/段数表达式与机制图例；
   - `ThingsImaginationBeast` 展开开篇粉刷 3 招与全部 8 个独立艺术形态子行（星夜、拼贴、立体、水墨、千禧、极繁、字符、现实），去除误导性自循环箭头，按实际代码标注各形态手牌/能力机制；
   - 协同 Boss 与隐藏支路通过 `secondaryInitialStates` 与 `graphPatch` 说明完整展现全阶段。
4. **双版本门禁**：将 `intentgraph.json` 与双语 `intentgraph.json` 纳入 `verify_project.py` 与 `verify_pck.gd` 强校验（涵盖全怪物覆盖、严格 schema 字段白名单、`relativeTo` 锚点合法性、`moveReplacements` 字典遍历与 10 个禁引无图标能力拦截、中英键一致、零死键/零重复条件），并在隔离 Godot 环境中挂载 `STS2_Things` + 工坊 `intentgraph2` 实际跑通 A0 / A8 / A9+ / v114 Dread 渲染与几何防遮挡回归。
