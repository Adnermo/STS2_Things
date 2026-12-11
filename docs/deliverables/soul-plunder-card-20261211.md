# 亡灵契约师罕见攻击牌《灵魂掠夺》交付报告

- **日期**：2026-12-11
- **适用版本**：`STS2_Things v3.1.1`（未改动模组版本号、未写入 `dist/`、未安装至 Steam `mods/STS2_Things`、未推送远端）
- **版本兼容性**：零新增 Harmony 补丁类（复用既有 `CardPoolUnlockedCardsPatch` `NecrobinderCardPool` 门控）、零 `#if` 条件编译，`v0.114.0` 与 `v0.111.1` 双版本共用同一份源码与 `STS2_Things.pck`

---

## 一、成品预览与资产校验（Finished Artifacts）

![灵魂掠夺中英文基础与升级态实机 NCard 预览](../previews/soul_plunder_ingame_sheet.png)

> 本牌为静态卡面与原生攻击／召唤机制组合（不涉及新增骨骼动画、自定义着色器或手牌覆层），无额外循环 `.gif`；四态卡片排版已通过原生 Godot `NCard` 离屏实渲验收。

### 资产清单与校验

| 资产 | 规格 | 仓库路径 | SHA256 |
| --- | --- | --- | --- |
| 卡牌原画（已定稿 `A4`） | `1000×760` RGBA PNG（`921,806` bytes） | `images/packed/card_portraits/necrobinder/things_soul_plunder.png` | `ACBC4F873F05169775D20682F97A82E97BE924061F1337702415E02C801C6AD2` |

---

## 二、机制规格与设计（Design & Specs）

| 属性 | 数值 / 行为 |
| --- | --- |
| 模型 ID | `CARD.THINGS_SOUL_PLUNDER`（`STS2_Things.Cards.ThingsSoulPlunder : ThingsCardModel`） |
| 所属卡池 / 稀有度 / 类型 / 目标 | `NecrobinderCardPool` / `CardRarity.Uncommon` / `CardType.Attack` / `TargetType.AnyEnemy` |
| 费用 | 基础 `2` 费 / 升级 `2` 费 |
| 伤害 | `new DamageVar(9m, ValueProp.Move)` → 升级 `12` 点（`UpgradeValueBy(3m)`，升级预览 `[green]12[/green]`） |
| 等额召唤口径 | 完全对标原版《拳斗（`Fisticuffs`）》：`attackCommand.Results.SelectMany(r => r).Sum(r => r.TotalDamage + r.OverkillDamage)`；原生吃力量／易伤／虚弱等增减伤，**敌人格挡吸收与斩杀溢出均计入召唤值**；当所造成伤害 `> 0` 且施法者存活时触发 `Necrobinder.GetSummonAnimIfApplicable` 并执行 `OstyCmd.Summon`；`0` 伤害时自动跳过召唤 |
| 悬停提示 | `HoverTipFactory.Static(StaticHoverTip.SummonStatic)` |
| 中文文本 | 标题：`灵魂掠夺`；描述：`造成{Damage:diff()}点伤害。\n[gold]召唤[/gold]等量于所造成伤害的数值。` |
| 英文文本 | 标题：`Soul Plunder`；描述：`Deal {Damage:diff()} damage.\n[gold]Summon[/gold] equal to damage dealt.` |

### 代码与配置改动点

| 模块 | 文件路径 | 说明 |
| --- | --- | --- |
| 卡牌模型 | `STS2_Things/Cards/ThingsSoulPlunder.cs` | 2 费亡灵契约师罕见攻击，基础 `9`（升级 `12`）点伤害，按 `TotalDamage + OverkillDamage` 等额召唤奥斯提 |
| 卡池注册 | `STS2_Things/STS2_ThingsInit.cs` | `ModHelper.AddModelToPool<NecrobinderCardPool, ThingsSoulPlunder>()` |
| 配置与卡池门控 | `STS2_Things/Config/ThingsModConfig.cs`<br>`STS2_Things/Config/ThingsSettingsCatalog.cs`<br>`STS2_Things/Hooks/CardContentPatches.cs` | 新增单卡开关 `CardSoulPlunderEnabled`（归属 `Category.Card`，自制职业牌总计 `9` 张 / `Category.Card` 共 `10` 项，图鉴自动豁免） |
| 中英本地化 | `STS2_Things/localization/{zhs,eng}/{cards,settings_ui}.json` | 新增《灵魂掠夺 / Soul Plunder》卡牌与设置开关双语文本 |
| 审计与探针 | `scripts/verify_project.py`、`scripts/verify_pck.gd`<br>`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`<br>`tools/DepthsProbe/DepthsSoulPlunderRegression.cs`<br>`tools/DepthsProbe/DepthsProbeNode.cs`、`DepthsLocalizationSweep.cs`<br>`tools/PortraitCompatibilityProbe/PortraitNonInterferenceChecks.cs`<br>`tools/DepthsRiskEventsProbe/DepthsProbeNode.cs` | 补齐静态源码契约、PCK 资源校验、9 卡配置门控验证、`30` 项伤害缩放／格挡溢出／零伤守卫／多人隔离回归及 `12` 项 4 态原生 `NCard` 渲染验收 |

---

## 三、卡面原版对齐与衍生物留档（Derivatives & Intermediate Assets）

- **官方骨相与双层纵深构图**：严格绑定官方纯血参考板 `ref_necrobinder_board.png`（同时囊括 `defend_necrobinder` / `reap` / `soul_storm` 青蓝灵魂流 / `unleash` 巨型纯骨奥斯提），采用无裂痕橄榄象牙色无下颌颅骨、宝蓝硬边黑魂火、暗紫尖肩甲、梅粉宽袍与裸露胸肋笼，右侧前景由巨型五指纯骨奥斯提在宝蓝黑焰中攥紧涌入的青蓝魂流，与罕见青色攻击卡框天然契合。
- **生成管线与源素材归档**：基于精准骨相与奥斯提双构图锚定稿 `S1` / `S2`，经 Colab T4 ComfyUI `Anima v1.0` + `sts2_cardart_anima_v2.safetensors` LoRA 图生图精修产出 4 候选（`A1`–`A4`），最终按用户确认锁定 **`A4`**（`LoRA=0.88, denoise=0.50, seed=94404, steps=40, cfg=4.0, euler/simple` + `4x_foolhardy_Remacri` → `1000×760` RGBA）；原图、定稿图与 `manifest.json` 归档于 `source_assets/cards/things_soul_plunder/`（Colab GPU 会话 `sts2_sp` 已关闭）。

![定稿 A4 与原版 Soul Storm 和 Unleash 并排盲测](../previews/soul_plunder_a4_vanilla_lineup.png)

![批次 A 四候选 Colab LoRA 对比板](../previews/soul_plunder_batch_a_contact.png)

---

## 四、双版本构建与原生探针验证

| 验证项 | 目标版本 | 结果 |
| --- | --- | --- |
| 静态源码与本地化契约（`scripts/verify_project.py`） | 全仓 | **PASS** |
| Release 构建与 PCK 打包（`scripts/build.ps1 -TargetVersion v114.0`） | `v114.0` | **0 警告 / 0 错误**，`verify_pck.gd PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| Release 构建复用 PCK（`scripts/build.ps1 -TargetVersion v111.1 -ReusePck`） | `v111.1` | **0 警告 / 0 错误**，`Merchant bargain presence: PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| 配置与卡池门控探针（`ThingsConfigProbe --cards-only`） | `v114.0` | **PASS**（`9` 张自制职业牌、`10` 项 `Category.Card` 默认项、`CardSoulPlunderEnabled` 单卡门控隔离、总开关、图鉴豁免与配置恢复全绿） |
| 机制、数值与多人隔离回归（`DepthsProbe --soul-plunder-only`） | `v114.0` | **PASS（30 assertions）**（双语元数据 / 原画 / `SummonStatic` 悬停提示 / 升级绿字 `12`、基础 `9` 伤召唤 `9`、力量 `+3→12` / 易伤 `13` / 虚弱 `6` 精准缩放、对标《拳斗》满格挡 `20` 打 `12` 仍召唤 `12` 与 `3` 血斩杀溢出仍召唤 `12`、`-10` 力量 `0` 伤跳过召唤、2P 联机隔离） |
| 实机 4 态原生 `NCard` 渲染（`DepthsProbe --render-soul-plunder`） | `v114.0` | **PASS（12 assertions）**，4 态玫瑰紫红罕见青框攻击牌无溢出、无截断、排版居中 |

### 产物校验（`build/`）

| 版本 | 文件 | 大小 | SHA256 |
| --- | --- | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,841,280` bytes | `C806494A1CC6A4AD5ACAF4FD2129E82B8909CF39BE35468CAEF492B44F8BBC12` |
| `v114.0` & `v111.1` | `STS2_Things.pck`（共用） | `691,559,372` bytes | `2C96C98A4E3EBC178B0E0F8774967B92CD5D7B82D23DA478F3ADCB90F38D1C09` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,792,640` bytes | `B8473906C1B944DD10F8871E5713C212E0042B32A02576BAD01F1551B248117C` |
