# 社区贡献站四轮 72 条文案精修合入、C# 动态变量落地与双语重构交付（`2026-12-13`）

- **交付日期**：`2026-12-13`
- **对应基线**：`STS2_Things` `v3.2.3.0` 工作区（零 `#if`，未改动模组版本号、未修改 `dist/` 或 Steam `mods/`）
- **线上贡献站**：[`https://text.adnermo.online`](https://text.adnermo.online)（Worker 版本 `e94f0c2d-b47a-4f5d-9ca4-316bb9140f99`；全站状态 `total: 166, pending: 2, approved: 0, merged: 134, rejected: 30, votes: 195, endorsements: 43, comments: 5`；仅保留 `化合价非猫` 的 `SUB-42bb5e4792` 与 `SUB-baf72e1b23` 为 `pending`）

---

## 1. 对齐范围与 C# 动态变量升级

围绕贡献站四轮新增的 **`72` 条 `adnermo` 待审提案**，严格遵循「**只精简描述，实际机制不精简；参考样例静态数字与 `n` 均按真实 C# 动态变量结算；标准化为《杀戮尖塔 2》原版 `[gold]`/`[blue]` 标签与 `DynamicVars` 契约**」完成审核落地，**合并 `67` 条（覆盖 `cards` + `powers` 共 `56` 个唯一词条，含多版草稿去重合并）、拒绝/归档 `5` 条、零改动保留 `2` 条 `化合价非猫` 提案为 `pending`**：

1. **两项 C# 实时动态变量落地（替换静态占位数字）**：
   - **`《奶油焗饭 / ThingsConductorsBento》`**（[`ThingsConductorsBento.cs`](../../STS2_Things/Cards/ThingsConductorsBento.cs)）：新增 `CurrentWaiterHeal`、`WaiterHealAmount`（按多人玩家数动态计算 `20/30/40/50/90`）、`AfterCloned`、`AddExtraArgsToDescription` 与 `SyncWaiterHealVar`，令卡面 `{WaiterHeal}` 在手牌与战斗中实时随队伍人数缩放；[`DiningCarWaiterActionRegression.cs`](../../STS2_Things/tools/CaveGodProbe/DiningCarWaiterActionRegression.cs) 修复 `LocManager.Initialize()` 时序（置于 `InitializeModelDb()` 之后）并补齐 `1P=20` 与 `4P=50` `GetDescriptionForPile` 实机断言。
   - **`《水海绵 · 储液喷淋 / ThingsSpongeReservoirPower》`**（[`ThingsWaterSponge.cs`](../../STS2_Things/Monsters/ThingsWaterSponge.cs)、[`ThingsSpongeReservoirPower.cs`](../../STS2_Things/Powers/ThingsSpongeReservoirPower.cs)）：公开 `SprayHealing`，新增 `DefaultSprayHeal = 5`、`CanonicalVars => [new IntVar("SprayHeal", DefaultSprayHeal)]`、`RefreshDynamicVars()` 及 `ExtraHoverTips` 中对 `DynamicVars.AddTo(sprayDesc)` 的绑定，令喷淋悬浮说明实时显示 `Ceiling(MaxHp * 0.10m)`；[`WaterSpongeProbeNode.cs`](../../STS2_Things/tools/WaterSpongeProbe/WaterSpongeProbeNode.cs) 同步修正初始化时序并新增 `{SprayHeal}` 实时渲染断言。
2. **逐条澄清定案与双语原版规范化**：
   - **`晶壳蜗牛（`THINGS_SNAIL_SHELL_POWER`）`**：`.description` 与 `.smartDescription` 统一按原版定稿为「当前所有`[gold]格挡[/gold]`被移除时，将意图变为`[gold]破壳[/gold]`。」（动态说明保留 `[gold]{OwnerName}[/gold]`）。
   - **`牵丝（`THINGS_SILK_THREAD_POWER.activeMultiDescription`）`**：按指示删去尾部冗余并定稿为「接下来`[blue]{RemainingTurns}[/blue]`回合将会缠绕你的`[gold]手牌[/gold]。需先打出`[gold]牵丝·1[/gold]`，才能打出`[gold]牵丝·2[/gold]`。」。
   - **`餐桌礼仪（`THINGS_TABLE_MANNERS_POWER`）`**：将口语化「狂暴」规范回原版机制名 `[gold]掀桌！[/gold]`，保留 `[blue]{CalmRequired}[/blue]`、`[blue]{EatenThisTurn}[/blue]` 与 `[blue]{Remaining}[/blue]`（`SUB-1db84f0eee`/`SUB-52e1654d71`/`SUB-7c703f0c91` 三版草稿去重合并）。
   - **`蓄日成蚀（`THINGS_SOLAR_ECLIPSE_POWER.totalityDescription`）`**：采纳为「本回合获得`[blue]{EclipseStrength}[/blue]`点日食`[gold]力量[/gold]。使用`[gold]吐余光[/gold]`后移除日食`[gold]力量[/gold]`和`[gold]食冕[/gold]`、获得`[blue]2[/blue]`点永久`[gold]力量[/gold]并重置。」。
   - **`退入画布（`THINGS_CANVAS_RETREAT_POWER`）`**：恢复缺失的「失去」并合并双稿（`.description` 保留「单回合失去`[blue]55[/blue]`点生命」，`.smartDescription` 为「本回合再失去`[blue]{Remaining}[/blue]`点生命」）。
   - **`查票稽查（`THINGS_FARE_INSPECTION_POWER.smartDescription`）`**：定稿为「若未攻击，在`[blue]{Amount}[/blue]`回合后失去`[blue]{FareGold}[/blue]`[gold]金币[/gold]`并结束战斗。攻击会使其转为敌对，并将`[blue]{ScrapCount}[/blue]`张`[gold]杂票[/gold]`加入你的`[gold]手牌[/gold]`。」。
   - **探针契约与完整机制保留**：`异彩分裂`（保留「死亡时」与红/碧/金三分色条件）、`时光怀表`（完整 6 占位符、`且不结束你的回合` 与 `（[gold]灾厄[/gold]除外）`）、`电波接收`（6 个 `[blue]` 变量与 `[gold]调频[/gold]` 追加攻击条件）、`洞口馋涎`（`{BlockPerCard}`/`{StrengthCap}`/`IsMultiplayer` 多人分支）、`刃字印`（保留 `(每回合至多[blue]3[/blue]次)`）、`菌根共生`（`25%` 与对称 `增益增强`/`增益减弱`）及 `错印活字临时力量`（`在其回合结束时`）均在精简同时完整保留原机制与双语对齐。
3. **`5` 条过时 / 重复 / 误贴提案归档（`rejected`）与保留边界**：
   - **纵火狂 `SUB-dd5c783487` / `SUB-fce1062a72`（`rejected`）**：仓库已更新 `THINGS_ARSONIST_PYRO_POWER` 为「下回合，使你所有`[gold]手牌[/gold]`获得`[gold]着火[/gold]`（`[blue]{Ticks}[/blue]`）。」（受 `ArsonistActionRegression` 保护），旧机制提案不再适用。
   - **反客为主早先草稿 `SUB-c3ecab583d` / `SUB-04c03dba6b`（`rejected`）**：已被前序定稿并提前合入的去能量极简版取代。
   - **双子星盘静月面误贴 `SUB-a65b1a2222`（`rejected`）**：误贴烈日面文本，已由后续正确的静月面提案 `SUB-6c726c2a1e` 合并落地。
   - **未触碰项**：`化合价非猫` 的 `SUB-42bb5e4792`（`things.radio.echo_a0`）与 `SUB-baf72e1b23`（`THINGS_RADIO_RECEPTION_POWER.description`）继续保持 `pending`。

---

## 2. 四轮全量处理清单（`67 merged` + `5 rejected`）

### 2.1 已合并重构并部署上线（`67` 条提案 → `56` 个唯一本地化键）

| 提案 ID | 词条键名 | 中文定稿（`zhs`） |
|---|---|---|
| `SUB-1b8a62a739` | `cards::THINGS_CONDUCTORS_BENTO.description` | `回复{Heal:diff()}点生命。\n所有[gold]餐车侍者[/gold]回复{WaiterHeal}点生命。` |
| `SUB-586ed638f8` | `powers::THINGS_ASTROLABE_MOON_FACE_POWER.description` | `每当你打出一张技能牌时，自身获得[gold]格挡[/gold]。单回合失去足够生命后翻面并打断意图。` |
| `SUB-6507cb4770` | `powers::THINGS_ASTROLABE_MOON_FACE_POWER.lockedDescription` | `每当你打出一张技能牌时，自身获得[blue]{SkillBlock}[/blue]点[gold]格挡[/gold]。本回合已翻面。` |
| `SUB-6c726c2a1e` | `powers::THINGS_ASTROLABE_MOON_FACE_POWER.smartDescription` | `每当你打出一张技能牌时，自身获得[blue]{SkillBlock}[/blue]点[gold]格挡[/gold]。本回合再失去[blue]{Remaining}[/blue]点生命后翻面并打断意图。` |
| `SUB-71cf1fc299`, `SUB-b8990bbd1f` | `powers::THINGS_ASTROLABE_SUN_FACE_POWER.lockedDescription` | `每回合首次受到未被格挡的攻击伤害时，使你[gold]手牌[/gold]中[blue]{IgniteCount}[/blue]张随机牌[gold]着火[/gold]（[blue]{Ticks}[/blue]）。本回合已翻面。` |
| `SUB-9437b93d3f` | `powers::THINGS_ASTROLABE_SUN_FACE_POWER.smartDescription` | `每回合首次受到未被格挡的攻击伤害时，使你[gold]手牌[/gold]中[blue]{IgniteCount}[/blue]张随机牌[gold]着火[/gold]（[blue]{Ticks}[/blue]）。本回合再失去[blue]{Remaining}[/blue]点生命后翻面并打断意图。` |
| `SUB-fb0e663bde` | `powers::THINGS_BLADE_TYPE_STAMP_POWER.description` | `在你的回合内，每次受到攻击伤害获得临时[gold]力量[/gold]（每回合至多[blue]3[/blue]次）。在其回合结束时翻转为[gold]盾字印[/gold]。` |
| `SUB-0d95f39a6b` | `powers::THINGS_BLADE_TYPE_STAMP_POWER.smartDescription` | `在你的回合内，每次受到攻击伤害获得[blue]{Amount}[/blue]点临时[gold]力量[/gold]（每回合至多[blue]3[/blue]次）。在其回合结束时翻转为[gold]盾字印[/gold]。` |
| `SUB-6fb285a81b` | `powers::THINGS_BOILER_PRESSURE_POWER.highDescription` | `当前处于高压（[blue]{Pressure}[/blue]/[blue]{MaxPressure}[/blue]）。再打出[blue]{Remaining}[/blue]张[gold]炉渣炭块[/gold]，可使其失去所有[gold]格挡[/gold]、获得[blue]{Vulnerable}[/blue]层[gold]易伤[/gold]并被[gold]击晕[/gold]。` |
| `SUB-16ea88af80`, `SUB-e3b83c24cd` | `powers::THINGS_CANVAS_RETREAT_POWER.description` | `[gold]静物陪框[/gold]存活时，单回合失去[blue]55[/blue]点生命将获得[gold]无实体[/gold]。` |
| `SUB-682424ef2f`, `SUB-a98a0239ee` | `powers::THINGS_CANVAS_RETREAT_POWER.framedDescription` | `在[gold]破框而出[/gold]前保持[gold]无实体[/gold]。击毁[gold]静物陪框[/gold]可将其震出并给予[blue]1[/blue]层[gold]易伤[/gold]。` |
| `SUB-f47458f3cd`, `SUB-f968719705` | `powers::THINGS_CANVAS_RETREAT_POWER.smartDescription` | `[gold]静物陪框[/gold]存活时，本回合再失去[blue]{Remaining}[/blue]点生命将获得[gold]无实体[/gold]。` |
| `SUB-12390a35df` | `powers::THINGS_CAVE_MAW_APPETITE_POWER.description` | `在[gold]吞食[/gold]回合，[gold]消耗[/gold]你的[gold]手牌[/gold]和[gold]弃牌堆[/gold]中所有状态牌。每[gold]消耗[/gold]一张获得[blue]10[/blue]点[gold]格挡[/gold]和[blue]1[/blue]点[gold]力量[/gold]（[gold]力量[/gold]至多[blue]3[/blue]点）。` |
| `SUB-83840288b4` | `powers::THINGS_CAVE_MAW_APPETITE_POWER.smartDescription` | `在[gold]吞食[/gold]回合，[gold]消耗[/gold]{IsMultiplayer:所有玩家|你}[gold]手牌[/gold]和[gold]弃牌堆[/gold]中所有状态牌。每[gold]消耗[/gold]一张获得[blue]{BlockPerCard}[/blue]点[gold]格挡[/gold]{IsMultiplayer:并按人均获得[gold]力量[/gold]|和[blue]1[/blue]点[gold]力量[/gold]}（[gold]力量[/gold]至多[blue]{StrengthCap}[/blue]点）。` |
| `SUB-633e8ae680` | `powers::THINGS_CHROMATIC_FISSION_POWER.description` | `死亡时分裂为[blue]2[/blue]只[blue]1/3[/blue]最大生命值的较小[gold]异彩史莱姆[/gold]。大型超杀≥[blue]5[/blue]分[gold]炽红[/gold]与[gold]苍碧[/gold]，不足分[gold]琥金[/gold]与[gold]炽红[/gold]，非攻击击杀分[gold]苍碧[/gold]与[gold]琥金[/gold]。` |
| `SUB-ccbb37c4ca` | `powers::THINGS_CHROMATIC_FISSION_POWER.largeDescription` | `死亡时分裂为[blue]2[/blue]只拥有[blue]{SplitHp}[/blue]点生命的中型史莱姆。超杀≥[blue]{ExcessThreshold}[/blue]分[gold]炽红[/gold]与[gold]苍碧[/gold]，不足分[gold]琥金[/gold]与[gold]炽红[/gold]，非攻击击杀分[gold]苍碧[/gold]与[gold]琥金[/gold]。` |
| `SUB-8cf792213a`, `SUB-9ff53b2379` | `powers::THINGS_CHROMATIC_FISSION_POWER.smartDescription` | `死亡时分裂为[blue]2[/blue]只拥有[blue]{SplitHp}[/blue]点生命的较小史莱姆。超杀≥[blue]{ExcessThreshold}[/blue]分[gold]炽红[/gold]与[gold]苍碧[/gold]，不足分[gold]琥金[/gold]与[gold]炽红[/gold]，非攻击击杀分[gold]苍碧[/gold]与[gold]琥金[/gold]。` |
| `SUB-f840228397` | `powers::THINGS_CORSAIR_LINES_POWER.description` | `每条存活的[gold]滑索锚座[/gold]在跳帮时各召唤[blue]1[/blue]名机兵（场上至多[blue]3[/blue]名）。全部击毁时，船体失去所有[gold]格挡[/gold]、获得[gold]易伤[/gold]并被[gold]击晕[/gold]。` |
| `SUB-dce51b8e83` | `powers::THINGS_CORSAIR_LINES_POWER.furyDescription` | `所有滑索均已击毁，不再召唤机兵，转入纯炮击模式。` |
| `SUB-5d5c40641c` | `powers::THINGS_CORSAIR_LINES_POWER.smartDescription` | `剩余[blue]{Lines}[/blue]条[gold]滑索锚座[/gold]，跳帮时每条召唤[blue]1[/blue]名机兵（场上至多[blue]3[/blue]名）。全部击毁时，船体失去所有[gold]格挡[/gold]、获得[blue]{Vulnerable}[/blue]层[gold]易伤[/gold]并被[gold]击晕[/gold]。` |
| `SUB-39634abcba` | `powers::THINGS_CRUMBLING_PILLAR_POWER.teeteringDescription` | `下回合倒塌造成[blue]{CollapseDamage}[/blue]点伤害。` |
| `SUB-89e3e68155` | `powers::THINGS_FARE_INSPECTION_POWER.smartDescription` | `若未攻击，在[blue]{Amount}[/blue]回合后失去[blue]{FareGold}[/blue][gold]金币[/gold]并结束战斗。攻击会使其转为敌对，并将[blue]{ScrapCount}[/blue]张[gold]杂票[/gold]加入你的[gold]手牌[/gold]。` |
| `SUB-4551ddcc3b` | `powers::THINGS_GLOOM_POWER.description` | `下回合抽牌后，你[gold]手牌[/gold]中的随机牌在本回合耗能增加[blue]1[/blue]。` |
| `SUB-1a6096092e` | `powers::THINGS_GLOOM_POWER.smartDescription` | `下回合抽牌后，你[gold]手牌[/gold]中[blue]{Amount}[/blue]张随机牌在本回合耗能增加[blue]1[/blue]。` |
| `SUB-9a7e641429` | `powers::THINGS_GREEDY_COUNT_POWER.smartDescription` | `已打出[blue]{Amount}[/blue]张牌。再打出[blue]{Remaining}[/blue]张牌时，该牌本场战斗被移除，[gold]贪婪巨著[/gold]获得[blue]{StrengthGain}[/blue]点[gold]力量[/gold]。` |
| `SUB-c3daf1242b` | `powers::THINGS_MISPRINT_TEMP_STRENGTH_POWER.description` | `在其回合结束时，失去这些[gold]力量[/gold]。` |
| `SUB-55947dbb27`, `SUB-9919e2f1fe` | `powers::THINGS_MYCORRHIZAL_BOND_POWER.robustDescription` | `造成的伤害和获得的[gold]格挡[/gold]提高[blue]25%[/blue]，增益增强。\n在其回合结束时与同伴互换生命值，生命不等时双方各回复[blue]{NourishHeal}[/blue]点生命。同伴死亡时获得[blue]{DeathStrength}[/blue]点[gold]力量[/gold]、[blue]{DeathBlock}[/blue]点[gold]格挡[/gold]和[gold]断根狂暴[/gold]。` |
| `SUB-5eeb62a21b` | `powers::THINGS_MYCORRHIZAL_BOND_POWER.witheredDescription` | `造成的伤害和获得的[gold]格挡[/gold]减少[blue]25%[/blue]，增益减弱。\n在其回合结束时与同伴互换生命值，生命不等时双方各回复[blue]{NourishHeal}[/blue]点生命。同伴死亡时获得[blue]{DeathStrength}[/blue]点[gold]力量[/gold]、[blue]{DeathBlock}[/blue]点[gold]格挡[/gold]和[gold]断根狂暴[/gold]。` |
| `SUB-d8a85fc2fb` | `powers::THINGS_MYCORRHIZAL_FURY_POWER.description` | `保持[gold]丰盛[/gold]，攻击伤害和获得的[gold]格挡[/gold]增加[blue]25%[/blue]。` |
| `SUB-04dd242092` | `powers::THINGS_NIGHTWATCH_POWER.darknessDescription` | `壁灯全灭，[gold]摸黑乱挥[/gold]下回合转为[gold]白昼[/gold]，获得[blue]{DawnDebuff}[/blue]层[gold]易伤[/gold]、[gold]虚弱[/gold]并[gold]击晕[/gold]。` |
| `SUB-7d02c3237d` | `powers::THINGS_NIGHTWATCH_POWER.daylightDescription` | `当前处于[gold]白昼[/gold]，即将重新入夜。` |
| `SUB-4ee74068ed` | `powers::THINGS_NIGHTWATCH_POWER.smartDescription` | `剩余[blue]{LitLanterns}[/blue]盏壁灯（夜色[gold]力量[/gold][blue]{NightStrength}[/blue]点）。逐一熄灯并给予你[gold]晦暗[/gold]，全灭后转为[gold]白昼[/gold]。` |
| `SUB-58b58c5ebd`, `SUB-df87e184db` | `powers::THINGS_RADIO_RECEPTION_POWER.attackDescription` | `在上限内每打出一张攻击牌，当前意图增加[blue]{AttackPerCard}[/blue]点伤害（在[gold]调频[/gold]回合获加成时追加一次攻击）。` |
| `SUB-681b3fed69` | `powers::THINGS_RADIO_RECEPTION_POWER.description` | `每回合仅记录所有玩家各自打出的前若干张攻击牌或技能牌，攻击牌增加伤害，技能牌增加[gold]格挡[/gold]。` |
| `SUB-262f899c77` | `powers::THINGS_RADIO_RECEPTION_POWER.smartDescription` | `每回合记录每名玩家打出的前[blue]{CardLimit}[/blue]张攻击牌或技能牌（[blue]{LivingPlayers}[/blue]人存活，上限[blue]{TeamCardLimit}[/blue]张，已计[blue]{CapturedCount}[/blue]张）。\n每张攻击牌增加[blue]{AttackPerCard}[/blue]点伤害（+[blue]{AttackBonus}[/blue]），每张技能牌增加[blue]{SkillPerCard}[/blue]点[gold]格挡[/gold]（+[blue]{SkillBonus}[/blue]）。使用[gold]调频[/gold]使上限提高[blue]{TuneGain}[/blue]张。` |
| `SUB-f17ebc4bdf`, `SUB-f202ace45a` | `powers::THINGS_RADIO_STATIC_POWER.description` | `受到[gold]收音水母[/gold]的攻击时额外受到伤害。所有[gold]收音水母[/gold]死亡后移除。` |
| `SUB-ee2225e821` | `powers::THINGS_RADIO_STATIC_POWER.smartDescription` | `受到[gold]收音水母[/gold]的攻击时额外受到[blue]{Amount}[/blue]点伤害。所有[gold]收音水母[/gold]死亡后移除。` |
| `SUB-da8041410e` | `powers::THINGS_REVERSE_CURRENT_POWER.refluxDescription` | `本回合耗能减少[blue]1[/blue]，打出后解除其余牌的[gold]回流[/gold]。` |
| `SUB-dea3dd39be` | `powers::THINGS_REVERSE_CURRENT_POWER.surgeDescription` | `下回合所有可打出的[gold]手牌[/gold]获得[gold]回流[/gold]。` |
| `SUB-d53f82e7e2` | `powers::THINGS_SHIELD_TYPE_STAMP_POWER.description` | `在你的回合内，每当你打出一张技能牌获得[gold]格挡[/gold]。在其回合结束时翻转为[gold]刃字印[/gold]。` |
| `SUB-e7604e45cd` | `powers::THINGS_SHIELD_TYPE_STAMP_POWER.smartDescription` | `在你的回合内，每当你打出一张技能牌获得[blue]{Amount}[/blue]点[gold]格挡[/gold]。在其回合结束时翻转为[gold]刃字印[/gold]。` |
| `SUB-5a6c30da73` | `powers::THINGS_SILK_THREAD_POWER.activeDescription` | `需先打出[gold]牵丝·1[/gold]，才能打出[gold]牵丝·2[/gold]。在你的回合结束时或任一牌离开你的[gold]手牌[/gold]时消除。` |
| `SUB-0f719ecc8a` | `powers::THINGS_SILK_THREAD_POWER.activeMultiDescription` | `接下来[blue]{RemainingTurns}[/blue]回合将会缠绕你的[gold]手牌[/gold]。需先打出[gold]牵丝·1[/gold]，才能打出[gold]牵丝·2[/gold]。` |
| `SUB-f4e58d9716` | `powers::THINGS_SILK_THREAD_POWER.description` | `抽牌后随机缠绕你[gold]手牌[/gold]中的[blue]2[/blue]张牌。` |
| `SUB-3869d93907` | `powers::THINGS_SILK_THREAD_POWER.smartDescription` | `在下{Amount:choose(1):个|[blue]{}[/blue]个}回合抽牌后，随机缠绕你[gold]手牌[/gold]中的[blue]2[/blue]张牌。` |
| `SUB-96ef4ba069`, `SUB-cf04953cff` | `powers::THINGS_SILK_THREAD_POWER.unboundDescription` | `下回合抽牌后再次缠绕[blue]2[/blue]张[gold]手牌[/gold]。` |
| `SUB-c73a3b8bbd` | `powers::THINGS_SNAIL_SHELL_POWER.description` | `[gold]格挡[/gold]不会在其回合开始时移除。当前所有[gold]格挡[/gold]被移除时，将意图变为[gold]破壳[/gold]。` |
| `SUB-edaf97740f` | `powers::THINGS_SNAIL_SHELL_POWER.smartDescription` | `[gold]格挡[/gold]不会在[gold]{OwnerName}[/gold]的回合开始时移除。当前所有[gold]格挡[/gold]被移除时，将意图变为[gold]破壳[/gold]。` |
| `SUB-7f80025448` | `powers::THINGS_SOLAR_ECLIPSE_POWER.description` | `蓄蚀期间受到的攻击伤害增加[blue]50%[/blue]且无法打断。蓄满[blue]100%[/blue]时获得[gold]力量[/gold]和[gold]食冕[/gold]，使用[gold]吐余光[/gold]后重置。` |
| `SUB-62c24253ad` | `powers::THINGS_SOLAR_ECLIPSE_POWER.smartDescription` | `蓄蚀[blue]{ChargePct}%[/blue]。受到的攻击伤害增加[blue]{DamagePct}%[/blue]且无法打断。满[blue]100%[/blue]时获得[gold]力量[/gold]和[gold]食冕[/gold]。` |
| `SUB-52d2706499` | `powers::THINGS_SOLAR_ECLIPSE_POWER.totalityDescription` | `本回合获得[blue]{EclipseStrength}[/blue]点日食[gold]力量[/gold]。使用[gold]吐余光[/gold]后移除日食[gold]力量[/gold]和[gold]食冕[/gold]、获得[blue]2[/blue]点永久[gold]力量[/gold]并重置。` |
| `SUB-387fee8529` | `powers::THINGS_SPONGE_RESERVOIR_POWER.sprayDescription` | `攻击后，所有玩家的[gold]虚弱[/gold]、[gold]易伤[/gold]、[gold]脆弱[/gold]和[gold]致盲[/gold]各减少[blue]1[/blue]层，并获得[blue]1[/blue]层[gold]冲净[/gold]。自身回复[blue]{SprayHeal}[/blue]点生命。` |
| `SUB-1db84f0eee`, `SUB-52e1654d71`, `SUB-7c703f0c91` | `powers::THINGS_TABLE_MANNERS_POWER.smartDescription` | `本回合打出菜肴不足[blue]{CalmRequired}[/blue]道（已打[blue]{EatenThisTurn}[/blue]道），将触发[gold]掀桌！[/gold]。再打出[blue]{Remaining}[/blue]道触发[gold]买单[/gold]。` |
| `SUB-c647c42cc1` | `powers::THINGS_TABLE_MANNERS_POWER.tastedDescription` | `本回合侍者已平息。再打出[blue]{Remaining}[/blue]道触发[gold]买单[/gold]。` |
| `SUB-1333030e68` | `powers::THINGS_TIMEWARP_CLOCK_POWER.description` | `每打出[blue]1[/blue]张牌，指针前进[blue]1[/blue]小时。走满[blue]24[/blue]小时重置且不结束你的回合，自身负面效果减半（[gold]灾厄[/gold]除外），获得[gold]力量[/gold]和[gold]格挡[/gold]，并将[blue]2[/blue]张[gold]晕眩[/gold]加入你的[gold]弃牌堆[/gold]。` |
| `SUB-383d31add3` | `powers::THINGS_TIMEWARP_CLOCK_POWER.smartDescription` | `当前[gold]{ClockTime}[/gold]（第[blue]{DayCount}[/blue]日，余[blue]{HoursRemaining}[/blue]小时）。每打出{CardsPerHour:choose(1):[blue]1[/blue]|[blue]{}[/blue]}张牌，指针前进[blue]1[/blue]小时。\n走满[blue]24[/blue]小时重置且不结束你的回合，自身负面效果减半（[gold]灾厄[/gold]除外），获得[blue]{StrengthGain}[/blue]点[gold]力量[/gold]和[blue]{BlockGain}[/blue]点[gold]格挡[/gold]，并将[blue]{StatusCount}[/blue]张[gold]晕眩[/gold]加入你的[gold]弃牌堆[/gold]。` |

### 2.2 归档关闭条目（`5` 条 `rejected`）与保留未决条目（`2` 条 `pending`）

| 提案 ID | 词条键名 | 状态与说明 |
|---|---|---|
| `SUB-dd5c783487`, `SUB-fce1062a72` | `powers::THINGS_ARSONIST_PYRO_POWER.{smartDescription,description}` | **`rejected`** · 仓库已按现行机制更新为「下回合，使你所有`[gold]手牌[/gold]`获得`[gold]着火[/gold]`（`[blue]{Ticks}[/blue]`）。」，已刷新线上目录。 |
| `SUB-c3ecab583d`, `SUB-04c03dba6b` | `powers::THINGS_VAKUU_PROXY_POWER.{smartDescription,description}` | **`rejected`** · 早先草稿已被作者于 16:04 亲自定稿的《反客为主》去能量极简版取代。 |
| `SUB-a65b1a2222` | `powers::THINGS_ASTROLABE_MOON_FACE_POWER.smartDescription` | **`rejected`** · 误粘贴为烈日面文案，已被随后提交的静月面文案 `SUB-6c726c2a1e` 取代。 |
| `SUB-42bb5e4792`, `SUB-baf72e1b23` | `intentgraph::things.radio.echo_a0` / `powers::THINGS_RADIO_RECEPTION_POWER.description` | **`pending`（原样保留）** · `化合价非猫` 的 2 条射电水母提案保持未改动待审状态。 |

---

## 3. 验证与线上部署记录（全部于最终代码/本地化编辑后执行）

| 验证项目 | 范围/目标 | 实测结果 |
|---|---|---|
| `sts2_localization_audit` | `cards` (`134`)、`powers` (`468`) 双语表 | **`2/2` `valid: true`，`issue_count: 0`**；键集对称、BBCode 平衡、UTF-8 无 BOM、纯 LF |
| `scripts/verify_project.py`（含 `--pck`） | 源码静态审计与 `STS2_Things/build/v115.0/STS2_Things.pck` | **PASS**（`STS2_Things source audit: PASS`） |
| `scripts/build.ps1 -TargetVersion v115.0` | `STS2_Things.dll`（`7,889,408 B`，SHA256 `9301E518...`）+ PCK（`693,970,844 B`，SHA256 `AEB1582B...`） | **0w / 0e**；`SavedProperty (48 types) PASS`；`Harmony target probe: PASS (3.2.3.0)` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck` | 复用 PCK 的 `STS2_Things.dll`（`7,839,232 B`，SHA256 `B9038B6B...`） | **0w / 0e**；`SavedProperty (48 types) PASS`；`Harmony target probe: PASS (3.2.3.0)` |
| `DepthsProbe --loc-sweep-only` | 全模组双语 SmartFormat 与悬浮动态变量渲染扫描 | **`v115.0: PASS (7477 assertions)`**；**`v111.1: PASS (7385 assertions)`** |
| `test-depths.ps1 -TargetVersion v111.1 -BalanceOnly` | 第二幕数值与机制均衡验证 | **`PASS (8329 assertions)`** |
| 深处专项探针（`v111.1`） | `test-silk-moth` / `test-chromatic-slime` / `test-timewarp-pocketwatch` | **全绿**：`236 assertions` / `201 assertions` / `PASS` |
| `CaveGodProbe` 专项回归（`v111.1`，`12/12`） | `dining-car-waiter` (`234 checks`，含 `{WaiterHeal}` `1P=20`/`4P=50`)、`corsair-galleon`、`coalbelly-furnace` (`397 assertions`)、`arsonist`、`twin-astrolabe`、`ticket-inspector` (`73 duo checks`)、`unframed-portrait` (`371 assertions`)、`corridor-mason`、`lantern-snuffer`、`misprint-type-imps` (`214 assertions`)、`greedy-tome`、`eclipse-devourer` | **`12/12 PASS`，`0` 错误** |
| 遗留 `Start-Process` 包装探针（`v111.1`） | `test-water-sponge.ps1` / `test-mycorrhizal-twins.ps1` | stdout 分别打印 **`Water Sponge probe: PASS (279 assertions)`** 与 **`Mycorrhizal Twins probe: PASS (107 assertions)`** 且 stderr 均为空白 **`0` 字节**；旧式 `Start-Process` + `WaitForExit(30000)` 包装在 Godot 退出收尾处抛出非 `0` 退出码 |
| `build_assets_and_catalog.py --skip-fonts` | 重建贡献站词条目录 | **`4,427` 键 / `577` 视觉组 / `24` 分区**（`2605.3 KB raw` / `371.9 KB gzip`） |
| `node --test tests/worker.test.mjs` | 贡献站 Worker 集成测试 | **`12/12 PASS`** |
| 贡献站同步与 `wrangler deploy` | [`https://text.adnermo.online`](https://text.adnermo.online) | Worker `e94f0c2d-b47a-4f5d-9ca4-316bb9140f99` 已部署并在线验证抽检键；状态同步为 `merged: 134 (+67)`、`rejected: 30 (+5)`、`pending: 2` |
