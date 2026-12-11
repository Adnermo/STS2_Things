# 亡灵契约师普通技能牌《呵护》交付报告

- **日期**：2026-12-11
- **适用版本**：`STS2_Things v3.1.1`（未改动模组版本号、未写入 `dist/`、未安装至 Steam `mods/STS2_Things`、未推送远端）
- **版本兼容性**：零新增 Harmony 补丁类（复用既有 `CardPoolUnlockedCardsPatch` 纳入 `NecrobinderCardPool` 门控）、零 `#if` 条件编译，`v0.114.0` 与 `v0.111.1` 双版本共用同一份源码与 `STS2_Things.pck`

---

## 一、成品预览与资产校验（Finished Artifacts）

![呵护中英文基础与升级态实机 NCard 预览](../previews/pamper_ingame_sheet.png)

> 本牌为静态卡面与原生召唤／灾厄机制组合（不涉及新增骨骼动画、自定义着色器或手牌覆层），无额外循环 `.gif`；四态卡片排版已通过原生 Godot `NCard` 离屏实渲验收。

### 资产清单与校验

| 资产 | 规格 | 仓库路径 | SHA256 |
| --- | --- | --- | --- |
| 卡牌原画（已定稿 `E3`） | `1000×760` RGBA PNG（`809,735` bytes） | `images/packed/card_portraits/necrobinder/things_pamper.png` | `8775C5BD33FB21CF5B5A4E9DE2A109A88B42DA1ABE805ECC58701B7E3A4691DE` |

---

## 二、机制规格与设计（Design & Specs）

| 属性 | 数值 / 行为 |
| --- | --- |
| 模型 ID | `CARD.THINGS_PAMPER`（`STS2_Things.Cards.ThingsPamper : ThingsCardModel`） |
| 所属卡池 / 稀有度 / 类型 / 目标 | `NecrobinderCardPool`（模组首张亡灵契约师职业牌） / `CardRarity.Common` / `CardType.Skill` / `TargetType.Self` |
| 费用 | 基础 `1` 费 / 升级 `1` 费 |
| 自身灾厄 | `new PowerVar<DoomPower>(2m)` → 升级 `1` 层（`UpgradeValueBy(-1m)`），配合 `{DoomPower:inverseDiff()}` 使营火／检视升级预览中 `1` 高亮为**绿字** |
| 召唤（Osty） | `new SummonVar(7m)` → 升级 `8`（`UpgradeValueBy(1m)`），通过 `Necrobinder.GetSummonAnimIfApplicable` 与 `OstyCmd.Summon` 执行 |
| 结算顺序与边界交互 | 先对 `Owner.Creature` 施加 `DoomPower`，再执行 `OstyCmd.Summon`；`ArtifactPower` 抵挡自身灾厄时仍正常召唤；多打叠层正常累计灾厄与奥斯提生命上限；联机 2P 场景下严格隔离不串扰队友 |
| 悬停提示 | `HoverTipFactory.FromPower<DoomPower>()` 与 `HoverTipFactory.Static(StaticHoverTip.SummonDynamic, DynamicVars.Summon)` |
| 中文文本 | 标题：`呵护`；描述：`给予自身{DoomPower:inverseDiff()}层[gold]灾厄[/gold]。\n[gold]召唤[/gold]{Summon:diff()}。` |
| 英文文本 | 标题：`Pamper`；描述：`Apply {DoomPower:inverseDiff()} [gold]Doom[/gold] to yourself.\n[gold]Summon[/gold] {Summon:diff()}.` |

### 代码与配置改动点

| 模块 | 文件路径 | 说明 |
| --- | --- | --- |
| 卡牌模型 | `STS2_Things/Cards/ThingsPamper.cs` | 1 费亡灵契约师普通技能，基础 `2` 灾厄 + `召唤 7`，升级 `1` 灾厄 + `召唤 8` |
| 卡池注册 | `STS2_Things/STS2_ThingsInit.cs` | `ModHelper.AddModelToPool<NecrobinderCardPool, ThingsPamper>()` |
| 配置与卡池门控 | `STS2_Things/Config/ThingsModConfig.cs`<br>`STS2_Things/Config/ThingsSettingsCatalog.cs`<br>`STS2_Things/Hooks/CardContentPatches.cs` | 新增单卡开关 `CardPamperEnabled`（归属 `Category.Card`，自制职业牌总计 `8` 张 / `Category.Card` 共 `9` 项，图鉴自动豁免）；`CardPoolUnlockedCardsPatch.Postfix` 扩展纳入 `NecrobinderCardPool` |
| 中英本地化 | `STS2_Things/localization/{zhs,eng}/{cards,settings_ui}.json` | 新增《呵护 / Pamper》卡牌与设置开关双语文本 |
| 审计与探针 | `scripts/verify_project.py`、`scripts/verify_pck.gd`<br>`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`<br>`tools/DepthsProbe/DepthsPamperRegression.cs`<br>`tools/DepthsProbe/DepthsProbeNode.cs`、`DepthsLocalizationSweep.cs`<br>`tools/PortraitCompatibilityProbe/PortraitNonInterferenceChecks.cs`<br>`tools/DepthsRiskEventsProbe/DepthsProbeNode.cs` | 补齐静态源码契约、PCK 资源校验、8 卡配置与 `NecrobinderCardPool` 门控验证、`28` 项战斗／联机／升级绿字回归及 `12` 项 4 态原生 `NCard` 渲染验收 |

---

## 三、卡面原版对齐与衍生物留档（Derivatives & Intermediate Assets）

- **官方骨相与画风校准**：参照原版亡灵契约师 4 联参考板（`glimpse_beyond` / `defend_necrobinder` / `the_scythe` / `soul_storm`）与 12+ 张职业原画，纠正早期候选的细长通用骷髅、松散肋骨、立领与额裂缺陷，锁定原版宽厚无裂痕橄榄卡其无下颌颅骨、深蓝黑灵火、紧凑厚实骨肋护胸、平展暗紫双肩甲与五指纤手掌心向上托举青边股骨递向镜头的构图。
- **生成管线与源素材归档**：以精准骨相锚定图 `V2-P1a` 输入 Colab T4 ComfyUI `Anima v1.0` + `sts2_cardart_anima_v2.safetensors` LoRA 图生图精修（`LoRA=0.86, denoise=0.46, seed=91303, steps=40, cfg=4.0, euler/simple` + `4x_foolhardy_Remacri` → `1000×760` RGBA）产出定稿 **`E3`**，原图、定稿图与 `manifest.json` 归档于 `source_assets/cards/things_pamper/`（Colab 会话已全部关闭）。

![定稿 E3 与原版亡灵契约师卡图并排盲测](../previews/pamper_e3_vanilla_lineup.png)

![批次 E 四候选 Colab LoRA 对比板](../previews/pamper_batch_e_contact.png)

---

## 四、双版本构建与原生探针验证

| 验证项 | 目标版本 | 结果 |
| --- | --- | --- |
| 静态源码与本地化契约（`scripts/verify_project.py`） | 全仓 | **PASS** |
| Release 构建与 PCK 打包（`scripts/build.ps1 -TargetVersion v114.0`） | `v114.0` | **0 警告 / 0 错误**，`verify_pck.gd PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| Release 构建复用 PCK（`scripts/build.ps1 -TargetVersion v111.1 -ReusePck`） | `v111.1` | **0 警告 / 0 错误**，`Merchant bargain presence: PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| 配置与卡池门控探针（`ThingsConfigProbe --cards-only`） | `v114.0` | **PASS**（`8` 张自制职业牌、`9` 项 `Category.Card` 默认项、`NecrobinderCardPool` + `CardPamperEnabled` 单卡门控隔离、总开关、图鉴豁免与配置恢复全绿） |
| 机制、数值与多人隔离回归（`DepthsProbe --pamper-only`） | `v114.0` | **PASS（28 assertions）**（双语元数据 / 原画 / 悬停提示、升级预览 `{DoomPower:inverseDiff()}` 绿字 `1` 与 `8`、基础 `2` 灾厄 + `召唤 7` 与双打叠层至 `4` 灾厄 / `+14` HP、升级 `1` 灾厄 + `召唤 8`、`ArtifactPower` 抵挡自身灾厄仍召唤 `7`、2P 联机隔离） |
| 实机 4 态原生 `NCard` 渲染（`DepthsProbe --render-pamper`） | `v114.0` | **PASS（12 assertions）**，4 态玫瑰紫红普通框无溢出、无截断、排版居中 |

### 产物校验（`build/`）

| 版本 | 文件 | 大小 | SHA256 |
| --- | --- | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,838,208` bytes | `836D03A2272DE50861781F839C7D01C04E9BF9442F13A78B526BAA9D9ADD1250` |
| `v114.0` & `v111.1` | `STS2_Things.pck`（共用） | `690,930,292` bytes | `DAA71FABAFEAB72A920A80225D592EC51684E0080DE504353AC16CCAA15D8355` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,790,080` bytes | `9092966732341A2107AFF0FADCBD354FD0F9451B809BCE5A570CC545E15B7FD6` |
