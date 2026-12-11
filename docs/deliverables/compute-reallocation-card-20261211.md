# 故障机器人普通技能牌《算力重分配》交付报告

- **日期**：2026-12-11
- **适用版本**：`STS2_Things v3.1.1`（未改动模组版本号、未写入 `dist/`、未安装至 Steam `mods/STS2_Things`、未推送远端）
- **版本兼容性**：零 Harmony 新增补丁、零 `#if` 条件编译，`v0.114.0` 与 `v0.111.1` 双版本共用同一份源码与 `STS2_Things.pck`

---

## 一、实机 4 态原画与排版预览

![算力重分配中英文基础与升级态实机 NCard 预览](../previews/compute_reallocation_ingame_sheet.png)

### 资产清单与校验

| 资产 | 规格 | 仓库路径 | SHA256 |
| --- | --- | --- | --- |
| 卡牌原画（已定稿 `D2`） | `1000×760` RGBA PNG（`495,557` bytes） | `images/packed/card_portraits/defect/things_compute_reallocation.png` | `F55E25CDF333AC58B8670A900A8B6C4B5B43F54489EB69967DE01A26ED98B844` |
| 临时集中大图标（复用原版 `focus_power.png`） | `256×256` RGBA PNG（`17,478` bytes） | `images/powers/things_compute_reallocation_power.png` | `D8872A955E61C66CB7E594888240301229A00545D9958A4A1C174782017AE7BD` |
| 临时集中图集图标 | `64×64` RGBA PNG（`4,987` bytes） | `images/powers/things_compute_reallocation_power_packed.png` | `B6F62F9245277C73A39025E53D992002750761CD4AA965FB13F567971465F658` |
| 能力图集精灵定义 | `AtlasTexture` `Rect2(0, 0, 64, 64)` | `images/atlases/power_atlas.sprites/things_compute_reallocation_power.tres` | `EDCC8CC400C1D0180335C4C9EE56FB69CFB3844A6044D2442AC4198DFDBAC8B4` |

---

## 二、机制规格与实现摘要

| 属性 | 数值 / 行为 |
| --- | --- |
| 模型 ID | `CARD.THINGS_COMPUTE_REALLOCATION`（能力 `POWER.THINGS_COMPUTE_REALLOCATION_POWER`） |
| 所属卡池 / 稀有度 / 类型 / 目标 | `DefectCardPool` / `CardRarity.Common` / `CardType.Skill` / `TargetType.Self` |
| 费用 | 基础 `1` 费 / 升级 `1` 费 |
| 格挡 | `new BlockVar(7m, ValueProp.Move)` → 升级 `8` 点（`+1m`，原生受敏捷/脆弱缩放，`GainsBlock => true`） |
| 临时集中 | `new PowerVar<FocusPower>(1m)` → 升级 `2` 点（`+1m`），施加 `ThingsComputeReallocationPower : TemporaryFocusPower` |
| 回合末回收与交互 | 完整继承原版 `TemporaryFocusPower`：即时施加等量 `FocusPower`；敌方回合末不提前撤销；玩家回合末移除 Buff 并扣除对应集中（保留既有永久集中、同回合多打可叠层、被 `ArtifactPower` 抵挡扣减后保留永久集中） |
| 悬停提示 | 卡牌挂 `HoverTipFactory.FromPower<FocusPower>()`；Buff 标题自动显示「算力重分配 / Compute Reallocation」，并挂起源卡牌与 `FocusPower` 双悬停提示 |
| 中文文本 | 标题：`算力重分配`；描述：`获得{Block:diff()}点[gold]格挡[/gold]。\n在本回合获得{FocusPower:diff()}点[gold]集中[/gold]。` |
| 英文文本 | 标题：`Compute Reallocation`；描述：`Gain {Block:diff()} [gold]Block[/gold].\nGain {FocusPower:diff()} [gold]Focus[/gold] this turn.` |

### 代码与配置改动点

| 模块 | 文件路径 | 说明 |
| --- | --- | --- |
| 卡牌模型 | `STS2_Things/Cards/ThingsComputeReallocation.cs` | 1 费故障机器人普通技能，`7→8` 格挡 + `1→2` 临时集中 |
| 临时集中能力 | `STS2_Things/Powers/ThingsComputeReallocationPower.cs` | 继承原版 `TemporaryFocusPower`，`OriginModel => ModelDb.Card<ThingsComputeReallocation>()` |
| 卡池注册 | `STS2_Things/STS2_ThingsInit.cs` | `ModHelper.AddModelToPool<DefectCardPool, ThingsComputeReallocation>()` |
| 配置与门控 | `STS2_Things/Config/ThingsModConfig.cs`<br>`STS2_Things/Config/ThingsSettingsCatalog.cs`<br>`STS2_Things/Hooks/CardContentPatches.cs` | 新增单卡开关 `CardComputeReallocationEnabled`（归属 `Category.Card`，图鉴自动豁免；自制职业牌共 7 张） |
| 中英本地化 | `STS2_Things/localization/{zhs,eng}/{cards,powers,settings_ui}.json` | 新增卡牌、能力与设置项中英文本 |
| 审计与探针 | `scripts/verify_project.py`、`scripts/verify_pck.gd`<br>`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`<br>`tools/DepthsProbe/DepthsComputeReallocationRegression.cs`<br>`tools/DepthsProbe/DepthsProbeNode.cs`、`DepthsLocalizationSweep.cs`<br>`tools/PortraitCompatibilityProbe/PortraitNonInterferenceChecks.cs`<br>`tools/DepthsRiskEventsProbe/DepthsProbeNode.cs` | 补齐静态源码契约、PCK 资源校验、7 卡配置门控验证、45 项战斗/多人回归与 4 态原生 `NCard` 渲染验证 |

---

## 三、卡面原版对齐与美术留档

- 完整对标原版故障机器人 48 张卡图范式（`Coolant` / `Capacitor` / `Charge Battery` / `Overclock` / `Double Energy` / `Scavenge`），摒弃盾牌/星星图标拼贴与繁复暗背景，改以高饱和翠青波普底色 + 单一巨型多核 CPU 算力偏移主体（左侧双核关闭、青色电路将算力灌注至右侧爆燃超频阵列）。
- 使用 Colab T4 `Anima v1.0` + `sts2_cardart_anima_v2` LoRA（`LoRA=0.94, seed=97202, steps=40, cfg=4.0, euler/simple` + `4x_foolhardy_Remacri` → `1000×760` RGBA）生成定稿 `D2`，源素材与 `manifest.json` 归档于 `source_assets/cards/things_compute_reallocation/`。
- 临时集中 Buff 图标直接复用原版 `focus_power.png`（`256×256` + `64×64` 打包贴图与 `.tres`）。

![D2 与原版故障机器人卡图并排盲测](../previews/compute_reallocation_d2_vanilla_lineup.png)

![批次 4 原版范式四候选对比板](../previews/compute_reallocation_batch4_vanilla_contact.png)

---

## 四、双版本构建与原生探针验证

| 验证项 | 目标版本 | 结果 |
| --- | --- | --- |
| 静态源码与本地化契约（`scripts/verify_project.py`） | 全仓 | **PASS** |
| Release 构建与 PCK 打包（`scripts/build.ps1 -TargetVersion v114.0`） | `v114.0` | **0 警告 / 0 错误**，`verify_pck.gd PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| Release 构建复用 PCK（`scripts/build.ps1 -TargetVersion v111.1 -ReusePck`） | `v111.1` | **0 警告 / 0 错误**，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| 配置与卡池门控探针（`ThingsConfigProbe --cards-only`） | `v114.0` | **PASS**（7 张自制职业牌、8 项 `Category.Card` 默认项、`CardComputeReallocationEnabled` 单卡禁/启用隔离、总开关、图鉴豁免、重开保留偏好全绿） |
| 机制、数值与多人隔离回归（`DepthsProbe --compute-reallocation-only`） | `v114.0` | **PASS（45 assertions）**（双语元数据/绿字升级预览、`1000×760` 原画与 `256`/`64` 图标、基础 `7` 挡 + `1` 临时集中、敏捷 `9` 挡 / 脆弱 `5` 挡、升级 `8` 挡 + `2` 临时集中与双打叠层 `+4`、保留永久 `+2` 集中、人工制品转永久、敌方回合末不误删、2P 联机隔离） |
| 实机 4 态原生 `NCard` 渲染（`DepthsProbe --render-compute-reallocation`） | `v114.0` | **PASS（12 assertions）**，4 态无溢出、无截断、排版居中 |

### 产物校验（`build/`）

| 版本 | 文件 | 大小 | SHA256 |
| --- | --- | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,836,160` bytes | `E6ECD9E53A772F4C641C9E9C5B6DADD21BE9F4052666E4085126EEE1A5069806` |
| `v114.0` & `v111.1` | `STS2_Things.pck`（共用） | `690,363,804` bytes | `7CA8FA55056AF8950EA24B78DB54406617E893CCCCD1A7A10676D8322EE31AE9` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,788,032` bytes | `82F8E6E3F505D4D544B0581F97FB024E14BAD78AFD1F15F2C3021EA4CD4294FA` |
