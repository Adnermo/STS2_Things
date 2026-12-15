# 《歪掉的砝码秤 / Crooked Counterweight》中英双语文案与原画机制精修对齐交付（`2026-12-15`）

- **交付日期**：`2026-12-15`
- **对应基线**：`STS2_Things` `v3.3.0`（未改动模组版本号、未修改 `dist/` 或 Steam `mods/`；仅精修双语 `events.json` 文本并移除 1 个不可达死键，未触碰既有工作区其他在途开发文件）
- **反馈来源**：Steam 创意工坊玩家 **`MrBalloons`**（`12月14日 06:04 & 06:07` 两则留言）

---

## 1. 成品与实机双语 1080p 渲染（Finished Artifacts）

![歪掉的砝码秤 1920x1080 ENG & ZHS 原生排版对照](../previews/crooked-counterweight-text-align-20261215.png)

- **修改源码／数据清单**：
  - [`STS2_Things/localization/eng/events.json`](../../STS2_Things/localization/eng/events.json)：重构 `THINGS_CROOKED_COUNTERWEIGHT.*` 全部叙事、选牌提示与选项标题（保留精确原版机械规则标签 `{Curse}` / `{MaxHp}` / `[gold]` / `[red]` / `[blue]` / `[purple]`，删除不可达死键 `.pages.WEIGHT.loss`；`1,877` 键）。
  - [`STS2_Things/localization/zhs/events.json`](../../STS2_Things/localization/zhs/events.json)：与英文完全对称同步定稿（`1,877` 键）。
  - [`docs/previews/crooked-counterweight-text-align-20261215.png`](../previews/crooked-counterweight-text-align-20261215.png)：由 `FiveEventsProbe` (`v111.1`) 原生 `NEventLayout` 实渲输出的 `ENG + ZHS` `1920×1080` 双语全景对照图。

---

## 2. 设计规格与玩家 6 项问题逐条校准（Design & Specs）

核对原事件插画 [`things_crooked_counterweight.png`](../../images/events/things_crooked_counterweight.png) 与 [`ThingsCrookedCounterweight.cs`](../../STS2_Things/Events/ThingsCrookedCounterweight.cs) 机制后，逐一对齐 `MrBalloons` 指出的 **6 项事实、逻辑与主题断层**：

| 问题序号 | 玩家反馈问题 | 原文案偏差 | 本轮双语精修口径 |
|---|---|---|---|
| `#1` | **怀表明明有指针（原称“没有指针”）** | `handless pocket watch` / `没有指针的怀表`，且结果页误称 `pry open` / `撬开` | 原画左表实为已掀盖、白色表盘带两根黑色指针并泛幽冷微光；统一改为 **`open, glowing pocket watch with its hands frozen still`** / **`敞盖泛光的怀表，表针停在原地`**，结果页改为表针跳动 `one [blue]tick[/blue]` / `一[blue]嘀嗒[/blue]` |
| `#2` | **铁砧称呼每次都不一样** | `black iron block` → `Iron Weight` → `iron block` → `iron weight`（中：`黑铁砝码`/`铁块`/`铁秤盘`） | 全局统一命名为 **`iron anvil`** / **`黑铁砧`**（含 `INITIAL`、`downgradePrompt`、`WEIGHT`/`WEIGHT_CURSE` 标题与结果页）；同步删除 0 伤机制永不触发且错写 `"iron pan"` 的死键 `.pages.WEIGHT.loss` |
| `#3` | **秤底座与垫片并非黄铜** | `loose brass shims prop up the base`、`flat brass shim from beneath the base`（易误读底座/垫片为黄铜） | 明确区隔：**`[gold]brass scale[/gold]`（`旧铜秤`）**置于 **`carved stone base`（`刻纹石座`）** 上，底座角落与地面散落 **`flat grey stone shim` / `spare stone shims`（`灰石垫片`）** |
| `#4` | **画面里有两枚金币却只字未提** | 开篇与选项均未提及石座前青石砖上的两枚金币 | 将石座旁散落的 **`Two gold coins`**（`两枚金币`）与备用石垫片自然写入 `INITIAL`（作为前人尝试配平却失败遗弃的散碎筹码），并在 `SHIM_UPGRADE` 与 `LEAVE` 中呼应绕开金币抽石片磨牌 |
| `#5` | **铁砧比怀表重属正常物理，不能证明“秤动过手脚”** | 旧版仅凭“拨动秤杆又回倾斜 + 铁块压怀表”断言被篡改 | 改为动作悖论实证：**`You lift the iron anvil to free the beam, yet the watch stays hovering aloft until an unseen catch snaps the arm back.`**——连手托起铁砧本该让高盘下沉却依然悬空并被暗榫锁回，真正坐实天平被做手脚 |
| `#6` | **天平本身在选项行动中毫无主题存在感** | 选项显得像直接剥边/撬怀表/拿垫片，与“秤”无实质交互 | 全面围绕**天平交换/支点机制**重构三项操作：① **`Balance the Iron Anvil` / `配平黑铁砧`**（把已升级牌放上高盘或承受 `{Curse}` 补欠重，使铜梁短暂归平并将铁砧之力灌注进目标牌）；② **`Weigh Life on the Watch` / `以寿配平怀表`**（将牌放上怀表盘，押上 `{MaxHp}` 最大生命换取铜梁沉降与怀表微光）；③ **`Pull a Stone Shim` / `抽走石座垫片`**（无视两枚闲置金币，抽出石座垫脚灰石片如磨刀石般修锐旧牌，令石座与铜秤进一步歪斜） |

### 版式实图二次修整（ENG 首段孤立尾词消除）

首次渲染 `native-event-crooked_counterweight-eng.png` 时审图发现英文首段第 5 行出现单个孤立尾词 `below.`；随后删去多余词 `below`（收束为 `...on the flagstones.`）并重打双版 PCK 与复跑探针，复图确认首段收拢为工整 4 行、零孤行、全部文本与按钮高对比度坐落于深色留白安全区。

---

## 3. 衍生物资产与动图说明（Derivatives & Animated GIF）

- **衍生物清单**：本轮严格限于文本精修与双语排版校准，零美术重绘与 C# 机制变更；产出渲染对照图 [`crooked-counterweight-text-align-20261215.png`](../previews/crooked-counterweight-text-align-20261215.png) 与核心事件原图 [`things_crooked_counterweight.png`](../../images/events/things_crooked_counterweight.png) 保持 1:1 对齐。
- **动画渲染 GIF**：**N/A**（本轮不涉及骨骼动画、着色器、粒子特效或界面状态切换动画改动）。

---

## 4. 最终验证明细（全部于最终删除 `" below"` 后执行）

| 验证项目 | 范围 / 目标 | 实测结果 |
|---|---|---|
| `sts2_localization_audit` | `eng/events.json` 对照 `zhs/events.json` | **`1,877` 键完全对称，零缺键/多键**；仅存工作区既有无关空值 `THINGS_VOLUNTEERS_BURDEN.ledger.SEPARATOR`，`THINGS_CROOKED_COUNTERWEIGHT.*` 零异常 |
| 双语标签与编码静检 | `THINGS_CROOKED_COUNTERWEIGHT.*` 全 `31` 键 | **PASS**（BBCode 闭合、中英 `{Curse}`/`{MaxHp}`/`{character}`/`{event}` 占位符对称、UTF-8 无 BOM、统一行尾零嵌入式 `\r`/`\t`） |
| `scripts/verify_project.py --pck` | 源码全量与打包 `v115.0` `.pck` 审计 | **PASS**（`STS2_Things source audit: PASS`） |
| `scripts/build.ps1 -TargetVersion v115.0` | `Release` DLL（`8,050,176 B`, `A5DB6BBC...`）+ PCK（`708,903,592 B`, `AF0A4C76...`） | **0w / 0e**；`PCK runtime asset contract: PASS`；`BaseLibBridge 0w/0e`；`SavedProperty (48 types) PASS`；`Harmony target probe: PASS (3.3.0.0)` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck` | `Release` DLL（`8,000,000 B`, `412AD6D6...`）+ 复用同 SHA256 PCK | **0w / 0e**；`BaseLibBridge 0w/0e`；`SavedProperty (48 types) PASS`；`Harmony target probe: PASS (3.3.0.0)` |
| `test-five-events.ps1 -TargetVersion v111.1` | 全 5 事件逻辑/SmartFormat/交互 + 中英 `1920×1080` 原生 `NEventLayout` 渲染 | **`Five events probe: PASS (497 assertions)`**，`stderr = 0 B` |
| `DepthsProbe --loc-sweep-only`（`v115.0`） | `v115.0` 全模组双语 SmartFormat + HoverTips 运行时全扫 | **`Depths localization sweep probe: PASS (7477 assertions)`**（`exit code 0`） |

> 附注：较早先的 `FiveEventsProbe` 在 `v115.0` 下因原版 `v0.115.0` `SlayTheSpire2.pck` 未内置 `.cs` 脚本而在 `RenderLiveUiAsync` 强转 `NEventLayout` 处受限（已在前序交付中记录，属于 `v115.0` 探针工程固有边界）；`v115.0` 本地化运行态已改由 `DepthsProbe --loc-sweep-only`（`7,477` 断言）实跑全绿，完整 `1080p` 实机渲染则由 `v111.1` `FiveEventsProbe`（`497` 断言 `0B` 错误）直出并经视觉核验。
