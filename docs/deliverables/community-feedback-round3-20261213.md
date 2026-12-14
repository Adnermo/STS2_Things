# 社区贡献站三轮 42 条文案精修合入与双语重构交付（`2026-12-13`）

- **交付日期**：`2026-12-13`
- **对应基线**：`STS2_Things` `v3.2.3.0` 工作区（零 `#if`，未改动模组版本号、未修改 `dist/` 或 Steam `mods/`）
- **线上贡献站**：[`https://text.adnermo.online`](https://text.adnermo.online)（Worker 版本 `b1c864cc-8ced-48c4-8c00-040794cb2931`；三轮全部 `42` 条 `adnermo` 提案已同步闭环：`total: 94, pending: 2, approved: 0, merged: 67, rejected: 25, votes: 123, endorsements: 43, comments: 5`；仅保留 `化合价非猫` 的 2 条射电水母建议为 `pending`）

---

## 1. 对齐范围与核心决策

对 `adnermo` 在贡献站提交的 **42 条文本改进提案** 逐一对照 C# 源码 `DynamicVars` 契约、单测断言、原版《杀戮尖塔 2》状态牌／能力词条格式及 `v3.2.3.0`《想象之兽 · 千禧形态整场仅切入一次》机制完成梳理与双语重构，合并 **`36` 条有效改进**、归档 **`6` 条已失效旧条目**，未改动其他作者提案：

1. **千禧形态旧目录 `6` 条 `revisit` 提案归档（`rejected`）与现行文案重写**：
   - `SUB-dc79fac7ed`、`SUB-32bf940a30`、`SUB-a8ac36b7b3`、`SUB-6bc84c33fc`、`SUB-293e75b029`、`SUB-e8cd286845` 针对已于 [`imagination-beast-aero-onetime-20261213.md`](imagination-beast-aero-onetime-20261213.md) 删除的 `things.imagination_beast.form_aero_revisit_*` 词条，因线上 `catalog.json` 尚停留在前一版本缓存而被提交；已标记 `rejected` 附说明并重建发布最新 `catalog.json`（`4,428` 键，已移除旧 `revisit` 键）。
   - `THINGS_FLOWING_SCRIBBLES_POWER.aeroDescription`（`SUB-030d9f8e67`）按新机制重写为 `整场仅切入一次。在此形态下，使用[gold]水波[/gold]时获得永久[gold]纯净[/gold]。` 并同步英语，确保不误导为切入即获纯净。
2. **`THINGS_DOODLE_CARD` 与 `流变涂鸦` C# 语义守卫**：
   - [`cards.json`](../../STS2_Things/localization/zhs/cards.json) `THINGS_DOODLE_CARD.description`（`SUB-be2020fd20`）完整保留第 1 行 `{DoodleEffect:choose(Unrolled|Block|Draw|Damage):...}` 动态选择分支（满足 `ImaginationBeastActionRegression` 断言），仅精简第 2 行为 `在你的回合结束时，如果这张牌仍在你的[gold]手牌[/gold]中，下回合增强[gold]想象之兽[/gold]的侵蚀与强化。` 并同步英语。
   - `THINGS_FLOWING_SCRIBBLES_POWER` `.smartDescription` / `.starryDescription` / `.collageDescription`（`SUB-c0a40afeb2`、`SUB-e8c4e7b3a9`、`SUB-f9d649296a`、`SUB-c4b1021905`）保留 `[blue]{PaintPct}%[/blue]` 与 `将[gold]手牌[/gold]侵蚀为[gold]涂鸦[/gold]/[gold]拼贴[/gold]`，采纳玩家「被涂鸦／拼贴的牌」与「想象之兽」主语表达，并明确写为 `每张使[gold]想象之兽[/gold]获得[blue]{BlockGain}[/blue]点[gold]格挡[/gold]，并额外获得[blue]{StrengthGain}[/blue]点[gold]力量[/gold]。`，避免误读为每张加力量（C# 中力量每回合仅获得 1 次）。
3. **意图摘要、极繁主义、祛魅、合朔蚀冠、潮汐锁定、太阳风暴、日全食与状态牌按原版格式全双语补齐**：
   - `intentgraph.json` 中 `form_aero_first_{base,a8,a8_d}` 与 `form_ascii_{base,a8,a8_d}`（`SUB-58640cacbf`、`SUB-2f600cc421`、`SUB-4f81d946e6`、`SUB-a0d578ee37`、`SUB-da0ba6e6e1`、`SUB-f04e1a8e32`、`SUB-31cdb4439f`、`SUB-535ea172cf`）精简为单行核心规则，保留 `（费≤3）` 上限提示并同步英语。
   - `THINGS_SYZYGY_CORONA_POWER` `.smartDescription` 与 `.description`（`SUB-a744854ebe`、`SUB-b507bb1fc5`）采用 `[blue]3[/blue]` 叠层上限与动态 `[blue]{DamagePerStack}[/blue]`（A9+ 为 `5` 点），保留 `{MeltCount}` 与 `{MeltBlock}`；三大节律能力（`THINGS_LUNAR_CHILL_CADENCE_POWER`、`THINGS_SOLAR_EMBER_CADENCE_POWER`、`THINGS_SOLUNAR_CADENCE_POWER`）均统一保留 `（再打出[blue]{Remaining}[/blue]张触发）` 实时计数。
   - `THINGS_LUNAR_FROST_POWER`、`THINGS_SOLAR_SCORCH_POWER` 精简移除 `至少保留3张` 冗余句并去重合并 `SUB-822ab5e2a2`；`THINGS_TIDAL_DRENCH_CARD`、`THINGS_SUNSTROKE_CARD`、`THINGS_DECONSTRUCTED`、`THINGS_MAXIMALISM_POWER`、`THINGS_DISENCHANTED_POWER` 全部按原版格式补齐 `[gold]`、`[blue]` 与 `{FrailPower:diff()}` / `{Damage:diff()}` / `{Amount}`。
4. **未触碰项**：`化合价非猫` 的 2 条射电水母提案（`SUB-42bb5e4792`、`SUB-baf72e1b23`）保持 `pending` 原样未动。

---

## 2. 本轮合并词条与双语修改清单

| 提案 ID | 文件与键名 | 处理结论与关键口径 |
|---|---|---|
| `SUB-a94091ad08` | `cards` · `THINGS_TIDAL_DRENCH_CARD.description` | `merged` · 保持 `{FrailPower:diff()}` 与 `[gold]冻结[/gold]`/`[gold]脆弱[/gold]`，紧缩收束为 `你获得{FrailPower:diff()}层[gold]脆弱[/gold]并将其[gold]消耗[/gold]。`（同步 `eng`） |
| `SUB-9c5320a098` | `cards` · `THINGS_SUNSTROKE_CARD.description` | `merged` · 保持 `{Damage:diff()}` 与 `[gold]着火[/gold]`/`[gold]消耗[/gold]`，紧缩收束为 `你受到{Damage:diff()}点伤害并将其[gold]消耗[/gold]。`（同步 `eng`） |
| `SUB-be2020fd20` | `cards` · `THINGS_DOODLE_CARD.description` | `merged` · 完整保留第 1 行 `{DoodleEffect:choose(...)}` 分支；第 2 行重写为 `在你的回合结束时，如果这张牌仍在你的[gold]手牌[/gold]中，下回合增强[gold]想象之兽[/gold]的侵蚀与强化。`（同步 `eng`） |
| `SUB-572b51476b` | `afflictions` · `THINGS_DECONSTRUCTED.description` | `merged` · 精简为 `拆分为无效果的[gold]卡面片[/gold]和[gold]描述片[/gold]。全部打出后将原牌复原。`（同步 `eng`） |
| `SUB-c0a40afeb2` / `SUB-e8c4e7b3a9` / `SUB-f9d649296a` / `SUB-c4b1021905` | `powers` · `THINGS_FLOWING_SCRIBBLES_POWER.{smart,starry,collage}Description` | `merged` · 保留 `{PaintPct}%`、侵蚀首句及 `{BlockGain}`/`{StrengthGain}`，主语显式指明 `[gold]想象之兽[/gold]` 并避免力量歧义（同步 `eng`） |
| `SUB-030d9f8e67` | `powers` · `THINGS_FLOWING_SCRIBBLES_POWER.aeroDescription` | `merged` · 结合新单次进场机制重写为 `整场仅切入一次。在此形态下，使用[gold]水波[/gold]时获得永久[gold]纯净[/gold]。`（同步 `eng`） |
| `SUB-1b25124098` | `powers` · `THINGS_FLOWING_SCRIBBLES_POWER.maximalistDescription` | `merged` · `在此形态下，按自身能力种类提高伤害与[gold]格挡[/gold]。切换画风时，临时增益转为[gold]力量[/gold]。`（同步 `eng`） |
| `SUB-3d06832d75` | `powers` · `THINGS_FLOWING_SCRIBBLES_POWER.realismDescription` | `merged` · `在此形态下，所有生物的核心属性能力暂时失效。`（同步 `eng`） |
| `SUB-4bf0f45032` / `SUB-4d3fb687a6` | `powers` · `THINGS_MAXIMALISM_POWER.{description,smartDescription}` | `merged` · 精简括号附加统计，保留 `[blue]1[/blue]` / `[blue]{Amount}[/blue]` 与 `[gold]格挡[/gold]`/`[gold]力量[/gold]`（同步 `eng`） |
| `SUB-1327466745` / `SUB-91b9362f6c` | `powers` · `THINGS_DISENCHANTED_POWER.{description,smartDescription}` | `merged` · 保留全 7 项 `[gold]` 属性标签，移除尾部 `（保留层数）`（同步 `eng`） |
| `SUB-dc26d1c4be` / `SUB-822ab5e2a2` / `SUB-88e07f9fec` | `powers` · `THINGS_LUNAR_FROST_POWER.{description,smartDescription}` | `merged`（去重合并）· 移除 `至少保留3张未冻结`，保留 `[blue]2[/blue]` / `[blue]{ThawPlays}[/blue]` 与 `[gold]` 标签（同步 `eng`） |
| `SUB-c81cde47ad` / `SUB-0a6cc282af` | `powers` · `THINGS_SOLAR_SCORCH_POWER.{description,smartDescription}` | `merged` · 移除 `至少保留3张未着火`，保留 `[blue]3[/blue]` / `[blue]{Ticks}[/blue]` 与 `[gold]` 标签（同步 `eng`） |
| `SUB-e82827204c` / `SUB-5efa15f3ac` | `powers` · `THINGS_LUNAR_CHILL_CADENCE_POWER.{description,smartDescription}` | `merged` · 删去 `计数跨回合保留`，`.smartDescription` 保留 `（再打出[blue]{Remaining}[/blue]张触发）`（同步 `eng`） |
| `SUB-2972f11f74` / `SUB-09ed9529c4` | `powers` · `THINGS_SOLAR_EMBER_CADENCE_POWER.{description,smartDescription}` | `merged` · 删去 `计数跨回合保留`，`.smartDescription` 保留 `（再打出[blue]{Remaining}[/blue]张触发）`（同步 `eng`） |
| `SUB-f532f6877b` / `SUB-909be8b27a` | `powers` · `THINGS_SOLUNAR_CADENCE_POWER.{description,smartDescription}` | `merged` · 删去 `两项计数独立且跨回合保留`，`.smartDescription` 对称保留双计数 `{IgniteRemaining}` / `{FreezeRemaining}`（同步 `eng`） |
| `SUB-b507bb1fc5` / `SUB-a744854ebe` | `powers` · `THINGS_SYZYGY_CORONA_POWER.{description,smartDescription}` | `merged` · 统一 `[blue]3[/blue]` 层上限；`.description` 标静态 `[blue]4[/blue]` 点，`.smartDescription` 采用动态 `[blue]{DamagePerStack}[/blue]`、`[blue]{MeltCount}[/blue]` 与 `[blue]{MeltBlock}[/blue]`（同步 `eng`） |
| `SUB-58640cacbf` / `SUB-2f600cc421` / `SUB-4f81d946e6` / `SUB-a0d578ee37` / `SUB-da0ba6e6e1` | `intentgraph` · `things.imagination_beast.form_aero_first_{base,a8,a8_d}` | `merged`（3 份 `a8` 草案去重合并）· `【千禧 · 整场一次】水波获得永久「纯净」` / `Aero (Once/Combat) · Ripple grants perm Purity` |
| `SUB-f04e1a8e32` / `SUB-31cdb4439f` / `SUB-535ea172cf` | `intentgraph` · `things.imagination_beast.form_ascii_{base,a8,a8_d}` | `merged` · `【字符】最左牌数值与耗能×2（费≤3），其余牌数值÷2` / `ASCII · Leftmost ×2 numbers & cost (≤3); others ÷2` |
| `SUB-dc79fac7ed` / `SUB-32bf940a30` / `SUB-a8ac36b7b3` / `SUB-6bc84c33fc` / `SUB-293e75b029` / `SUB-e8cd286845` | `intentgraph` · `things.imagination_beast.form_aero_revisit_*` (`6` 键) | **`rejected`（目录已淘汰）** · 该组词条已随 `v3.2.3` 千禧单次进场重构删除，已说明并重建线上 `catalog.json` 清除过时条目 |

---

## 3. 验证与线上部署记录（全部于最终编辑后执行）

| 验证项目 | 范围/目标 | 实测结果 |
|---|---|---|
| `sts2_localization_audit` | `cards` (`134`)、`afflictions` (`63`)、`powers` (`469`)、`intentgraph` (`446`) | **`4/4` `valid: true`，`issue_count: 0`** |
| JSON 对称 / 标签 / 编码检查 | 上述 4 组中英 8 个文件 | **PASS**（键集 100% 一致、BBCode 标签闭合、UTF-8 无 BOM、纯 LF） |
| `scripts/verify_project.py`（含 `--pck`） | 源码静态审计与打包 `STS2_Things.pck` 契约 | **PASS**（`STS2_Things source audit: PASS`） |
| `scripts/build.ps1 -TargetVersion v115.0` | `Release` DLL（`7,888,384 B`，`AAF68747...`）+ 全量 PCK（`693,974,412 B`，`5FEDFC91...`） | **0w / 0e**；`SavedProperty (48 types) PASS`；`Harmony 3.2.3.0 PASS`；`verify_pck.gd PASS` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck` | 共用 PCK 的 `v111.1 Release` DLL（`7,838,208 B`，`F546C359...`）+ Harmony | **0w / 0e**；`SavedProperty (48 types) PASS`；`Harmony 3.2.3.0 PASS` |
| `DepthsProbe --loc-sweep-only`（`v115.0` & `v111.1`） | 全模组双语 SmartFormat + HoverTips + 动态变量渲染扫描 | **`v115.0: PASS (7481 assertions)`**；**`v111.1: PASS (7389 assertions)`** |
| `test-sun-and-moon.ps1`（`v111.1`） | 日·月·明双语能力、`TidalDrench`/`Sunstroke`、`SyzygyCorona` 与 3 阶段回归 | **`PASS`** |
| `test-imagination-beast.ps1`（`v111.1`） | 想象之兽全 9 形态、`ThingsDoodleCard`、`ThingsDeconstructed`、`Maximalism` 与动作回归 | **`PASS`** |
| `build_assets_and_catalog.py --skip-fonts` | 重建社区词条目录 | **`4,428` 键 / `577` 视觉组 / `24` 分区**（`2609.3 KB` 原始 / `372.8 KB` gzip） |
| `node --test tests/worker.test.mjs` | 贡献站后端 Miniflare + D1 集成测试 | **`12/12 PASS`** |
| `wrangler deploy` & Admin API 同步 | [`https://text.adnermo.online`](https://text.adnermo.online) | Worker `b1c864cc-8ced-48c4-8c00-040794cb2931` 已部署；`merged +36`、`rejected +6`、仅剩 `化合价非猫` 2 条 `pending` |
