# 故障机器人稀有技能牌《基因重编程》研发交付归档（2026-12-10）

本文档记录 **尖塔：琐事（`STS2_Things` v3.1.1）** 新增故障机器人稀有技能牌 **《基因重编程》（`Gene Reprogramming`）** 的最终成品、零 Harmony 原生机制与防退化设计、官方解剖锚定 + Colab `Anima v1.0` / `sts2_cardart_anima_v2` LoRA 图生图衍生资产，以及双版本（`v114.0` / `v111.1`）构建与原生行为回归验证结果。

---

## 1. 成品（Finished Artifacts）

### 实机 `NCard` 渲染定格（Godot 4.5.1 原生卡牌场景 `res://scenes/cards/card.tscn`）

![基因重编程中英文基础与升级态实机 NCard 预览](../previews/gene_reprogramming_ingame_sheet.png)

### 最终入包卡面

| 成品资产 | 规格 | 仓库路径 | SHA-256 |
| --- | --- | --- | --- |
| 卡牌原画（已选 `H4`） | `1000×760` RGBA PNG（`929,461` bytes） | `images/packed/card_portraits/defect/things_gene_reprogramming.png` | `7B292B9F37B8E1A3C7D469D197AD70AB67A0C4152F75AD14F08DDABDE3350D00` |

![基因重编程最终 1000×760 入包卡面 H4](../previews/gene_reprog_h4_1000x760.png)

### 核心源码、本地化与验证清单

| 模块 | 路径 | 职责 |
| --- | --- | --- |
| 卡牌模型 | `STS2_Things/Cards/ThingsGeneReprogramming.cs` | 故障机器人稀有技能，2 费（升级保持 2 费，本体不消耗，打出进弃牌堆）；将手牌、抽牌堆和弃牌堆中全部可变化状态牌变化为随机（升级后：已升级的）免费普通牌（本场战斗 0 费），并使其获得消耗 |
| 卡池注册 | `STS2_Things/STS2_ThingsInit.cs` | `ModHelper.AddModelToPool<DefectCardPool, ThingsGeneReprogramming>()` |
| 配置与门控 | `STS2_Things/Config/ThingsModConfig.cs`<br>`STS2_Things/Config/ThingsSettingsCatalog.cs`<br>`STS2_Things/Hooks/CardContentPatches.cs` | 新增单卡开关 `CardGeneReprogrammingEnabled`（归属 `Category.Card`，图鉴自动豁免；自制职业牌共 6 张） |
| 中英本地化 | `STS2_Things/localization/zhs/{cards,settings_ui}.json`<br>`STS2_Things/localization/eng/{cards,settings_ui}.json` | `THINGS_GENE_REPROGRAMMING.{title,description}`（含 `{IfUpgraded:show:已升级的\n|}` / `{IfUpgraded:show:Upgraded |}` 绿字升级预览与零拆词折行）及 `STS2_THINGS-CARD_GENE_REPROGRAMMING_ENABLED.title` |
| 静态/打包/行为探针 | `scripts/verify_project.py`、`scripts/verify_pck.gd`<br>`tools/DepthsProbe/DepthsGeneReprogrammingRegression.cs`<br>`tools/DepthsProbe/DepthsProbeNode.cs`、`DepthsLocalizationSweep.cs`<br>`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`<br>`tools/PortraitCompatibilityProbe/PortraitNonInterferenceChecks.cs`<br>`tools/DepthsRiskEventsProbe/DepthsProbeNode.cs` | 源码契约、PCK 贴图维度、配置门控与图鉴豁免、125 项行为回归断言与 4 态原生 `NCard` 渲染 |

### 双版本构建产物（未修改版本号，均保持 `3.1.1`，未安装至 Steam、未推送工坊/GitHub/R2）

| 目标版本 | 构件 | 大小 | SHA-256 |
| --- | --- | --- | --- |
| `v114.0`（主目标） | `build/v114.0/STS2_Things.dll` | `7,833,088` bytes | `A242EC751885B22F40BA9A7885FD0DDA8CD1860ACFB2C226D5B6E077C5D033A5` |
| `v114.0`（主目标） | `build/v114.0/STS2_Things.pck` | `690,178,800` bytes | `2BAF59F5E9E06F811EA9F5E6653795BC12FD6E422B8E3F28FADB25A3344A519E` |
| `v111.1`（兼容分支） | `build/v111.1/STS2_Things.dll` | `7,784,960` bytes | `77E03412ED9E8CECB75ABF03EE7388B4975BA277BFB9E55AAE8EFD2089DD9E12` |
| `v111.1`（兼容分支） | `build/v111.1/STS2_Things.pck` | `690,178,800` bytes | `2BAF59F5E9E06F811EA9F5E6653795BC12FD6E422B8E3F28FADB25A3344A519E` |

---

## 2. 设计（Design & Specs）

### 卡牌规格

| 字段 | 规格 |
| --- | --- |
| 卡牌名称 | 中文：**基因重编程** ／ 英文：**Gene Reprogramming** |
| 模型 ID | `CARD.THINGS_GENE_REPROGRAMMING` |
| 职业 / 稀有度 / 类型 / 目标 | 故障机器人（`DefectCardPool`）/ **稀有（`Rare`）**/ 技能（`Skill`）/ 自身（`Self`） |
| 费用与升级 | 基础 **2 费** → 升级（`基因重编程+`）保持 **2 费**；升级将转化出的随机免费普通牌改为**已升级的**免费普通牌 |
| 本体关键词 | **无自我消耗**（打出后正常进入弃牌堆，可多次循环使用） |
| 作用范围 | 战斗内全部**非消耗牌堆**（`Hand` 手牌 + `DrawPile` 抽牌堆 + `DiscardPile` 弃牌堆），不触及 `ExhaustPile` 消耗堆与永久牌组 `Deck` |
| 转化池与衍生词条 | 对齐原版《白噪音》《创造性 AI》《蜕变》，从 `Owner.Character.CardPool.GetUnlockedCards(...)`（空池兜底 `DefectCardPool`）筛选 `CardRarity.Common`，经 `CardFactory.GetForCombat(..., Owner.RunState.Rng.CombatCardGeneration)` 允许重复生成；全部调用原生 `SetToFreeThisCombat()`（本场战斗 0 费且 0 星耗）并赋予 `CardKeyword.Exhaust` |
| 卡面描述（中文） | `将你[gold]手牌[/gold]、[gold]抽牌堆[/gold]和\n[gold]弃牌堆[/gold]中的所有状态牌\n[gold]变化[/gold]为随机{IfUpgraded:show:已升级的\n|}免费的普通牌。\n它们获得[gold]消耗[/gold]。` |
| 卡面描述（英文） | `[gold]Transform[/gold] all Status cards in your [gold]Hand[/gold], [gold]Draw Pile[/gold], and [gold]Discard Pile[/gold] into random {IfUpgraded:show:Upgraded |}free Common cards. They gain [gold]Exhaust[/gold].` |
| 悬停提示（HoverTips） | 显式暴露 `变化`（`StaticHoverTip.Transform`）与 `消耗`（`HoverTipFactory.FromKeyword(CardKeyword.Exhaust)`） |

### 零 Harmony 原生机制与关键边界守卫

- **先升级、后免费与赋消耗（`Hologram+` 边界防退化）**：反编译确认原版故障机器人普通牌《全息影像（`Hologram`）》在 `OnUpgrade()` 内会调用 `RemoveKeyword(CardKeyword.Exhaust)`。实现严格按**先 `CardCmd.Upgrade(replacement)` → 再 `replacement.SetToFreeThisCombat()` → 最后 `CardCmd.ApplyKeyword(replacement, CardKeyword.Exhaust)`** 的顺序执行，确保即便转化出升级态 `Hologram+` 或升级变费牌，依然必定为本场战斗 0 费且严格携带「消耗」词条。
- **跨回合持久 0 费**：采用原版《蜕变（`Metamorphosis`）》同款原生 `CardModel.SetToFreeThisCombat()`（写入 `LocalCostModifierExpiration.EndOfCombat` 并同步归零星耗），抽牌堆与弃牌堆中转化出的普通牌跨回合抽起后依然保持 0 费。
- **单次原子跨堆变化与大批量预览防溢出**：按固定顺序 `[Hand, Draw, Discard]` 收集 `!HasBeenRemovedFromState && IsTransformable && Type == CardType.Status` 的目标牌，一次性通过原生 `CardCmd.Transform(transformations, null, previewStyle)` 原地替换；手牌内自动触发 `NCardTransformShineVfx`，非手牌目标超过 5 张时自动切换 `CardPreviewStyle.MessyLayout` 防止抽/弃牌堆批量变化溢出屏幕。
- **多轮实图排版精修**：两轮根据实机 `NCard` 渲染图修正中文折行（先后消除“消耗”“故障机器人”“弃牌堆”跨行拆词），最终金框四态中英文卡面所有关键词与绿字 `已升级的` / `Upgraded` 均完整落行、零拆词。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

### 3.1 解剖锚定 + Colab `Anima v1.0` / `sts2_cardart_anima_v2` LoRA 图生图流水线

本牌历经多轮构图与角色解剖对齐：
1. 纯文本 Colab 生成（批次 1/2）确定了用户偏好的**双手操作 DNA 双螺旋**核心构图，但纯文生图未能还原原版故障机器人的锥形砂岩前臂与三瓣石爪；
2. 以官方解剖参考板（`sts2-card-art/resources/ref_defect_board.png`）构建结构锚点 **`G3`**，精准锁定裸露风化金砂岩锥形前臂、圆球腕关节、无指节弯月石爪与破损深青斗篷外角；
3. 将 `G3`（`1024×768`）上传至 Colab T4 GPU 运行 ComfyUI **`Anima v1.0` + `sts2_cardart_anima_v2.safetensors` LoRA 图生图**（`euler` / `simple` / `40 steps` / `CFG 4.0` + `4x_foolhardy_Remacri` → `1000×760` RGBA），扫描 `denoise 0.45~0.64` / `LoRA 0.80~0.88` 产出 4 稿（`H1`–`H4`），由用户选定 **`H4`**（`denoise 0.58`，`LoRA 0.88`，`seed 84004`）。
- 维护源归档：`source_assets/cards/things_gene_reprogramming/`（含 `g3_anatomy_anchor_1024x768.png`、`h4_raw_1024x768.png`、`h4_final_1000x760.png`、`manifest.json`）。

![官方故障机器人解剖锚点 G3（1000×760）](../previews/gene_reprog_g3_1000x760.png)

![Colab Anima v1.0 + sts2_cardart_anima_v2 图生图 H1-H4 四候选对比板](../previews/gene_reprogramming_batch_h_contact.png)

![选中稿 H4 故障机器人蓝卡框 250×190 安全区复检](../previews/gene_reprog_h4_frame_preview.png)

### 3.2 关于动画 GIF

本牌完全复用游戏原生出牌轨迹、原生 `Cast` 动作、原生 `CardCmd.Transform`（含手牌 `NCardTransformShineVfx` 与牌堆 `NCardTransformVfx`）与原生 `Exhaust` 焚毁演出，未引入自定义 Spine 骨骼、GLSL 着色器或自定义 VFX 序列，故无额外自定义动效 GIF；视觉验收以 Godot 4.5.1 原生 `NCard` 4 态实机定格图为准。

---

## 4. 验证矩阵与范围边界（Verification & Scope Notes）

| 验证项 | 目标 | 结果 |
| --- | --- | --- |
| 静态源码与本地化契约（`scripts/verify_project.py`） | 全仓 | **PASS**（覆盖 `1000×760` 卡面、故障机器人卡池注册、`ThingsGeneReprogramming.cs` 稀有/0 费/消耗/变换契约、中英 `cards.json`） |
| 完整发布构建 + Godot 导入 + PCK 导出 + `verify_pck.gd` + BaseLib 桥 + Harmony 目标探针 | `v114.0` | **PASS**（`0` 警告 `0` 错误，PCK 挂载与贴图维度合同通过，`SavedProperty` 48 类契约通过，Harmony `3.1.1.0` 通过） |
| 兼容分支发布构建 + 共用 PCK + BaseLib 桥 + Harmony 目标探针 | `v111.1` | **PASS**（`0` 警告 `0` 错误，与 `v114.0` 共用同 SHA-256 PCK，Harmony `3.1.1.0` 通过） |
| 配置与卡池门控探针（`ThingsConfigProbe --cards-only`） | `v114.0` | **PASS**（6 张自制职业牌目录与 7 项 `Category.Card` 默认项、单卡 `CardGeneReprogrammingEnabled` 禁/启用隔离、总开关关闭、图鉴豁免、重开保留单卡偏好全部通过） |
| 行为回归探针（`DepthsProbe --gene-reprogramming-only`） | `v114.0` | **PASS（125 assertions）**：覆盖稀有属性与无本体消耗、中英双语“免费的普通牌”/绿字升级预览/双悬停提示、基础态跨手牌/抽牌堆/弃牌堆原地变化且不碰消耗堆状态牌与非状态牌/诅咒、本体进入弃牌堆、转化牌实打 0 耗能且真实消耗、抽牌堆转化牌经 `EndOfTurnCleanup()` 仍保持 0 费、升级态 12 张大批量转化（覆盖 `>5` `MessyLayout` 分支与 `Hologram+` 先升级后赋消耗不变式）、0 状态牌空转、静默猎手跨职业按 `Owner.Character.CardPool` 生成免费静默普通牌、以及 2 人联机队友隔离 |
| 实机卡面渲染（`DepthsProbe --render-gene-reprogramming`） | `v114.0` | **PASS（12 assertions）**，输出稀有金框中英基础/升级共 4 张原生 `NCard` 渲染图并完成逐字折行复核 |

> **范围与未执行项说明**：本次仅完成研发、双版本构建与离线原生 Godot 探针验证；未变更版本号（保持 `3.1.1`），未安装至 Steam 游戏目录（`mods/STS2_Things`），未启动交互式实机游戏客户端，亦未执行 Steam 工坊 / GitHub / R2 发布。另外，运行全量 `--loc-sweep-only` 时，仓库既有的 `DepthsLocalizationSweep.cs:62`（`Soulfysh Disease+` 旧断言）在到达本牌检查前先行失败，按不触碰无关断言原则未修改该行，本牌完整双语与升级预览校验已由 `--gene-reprogramming-only` 全覆盖通过。
