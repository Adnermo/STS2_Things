# 静默猎手罕见技能牌《销毁证据》研发交付归档（2026-12-03）

本文档记录 **尖塔：琐事（`STS2_Things` v2.0.13）** 新增静默猎手罕见技能牌 **《销毁证据》（`Destroy Evidence`）** 及其配套本回合 Buff（`ThingsDestroyEvidencePower`）的最终成品、机制设计与零 Harmony 原生架构、卡面与 Buff 图标衍生资产，以及双版本（`v114.0` / `v111.1`）构建与原生行为回归验证结果。

---

## 1. 成品（Finished Artifacts）

### 实机 `NCard` 渲染定格（Godot 4.5.1 原生卡牌场景 `res://scenes/cards/card.tscn`）

![销毁证据中英文基础与升级态实机 NCard 预览](../previews/destroy_evidence_ingame_sheet.png)

#### 配套调整：《整顿》（`ThingsPackUp`）奇巧触发实机 `NCard` 预览

![整顿中英文基础与升级态实机 NCard 预览](../previews/pack_up_ingame_sheet.png)

### 最终入包卡面与 Buff 图标

| 成品资产 | 规格 | 仓库路径 |
| --- | --- | --- |
| 卡牌原画（已选 `A1`） | `1000×760` RGBA PNG（`655,504` bytes） | `images/packed/card_portraits/silent/things_destroy_evidence.png` |
| Buff 高清图标（提示框/横幅） | `256×256` RGBA PNG（`56,529` bytes） | `images/powers/things_destroy_evidence_power.png` |
| Buff 战斗栏图标 | `64×64` RGBA PNG（`6,920` bytes） | `images/powers/things_destroy_evidence_power_packed.png` |
| Buff 图集条目 | `AtlasTexture` `Rect2(0, 0, 64, 64)` | `images/atlases/power_atlas.sprites/things_destroy_evidence_power.tres` |

![销毁证据最终 1000×760 入包卡面 A1](../previews/destroy_evidence_a1_1000x760.png)

### 核心源码与本地化清单

| 模块 | 路径 | 职责 |
| --- | --- | --- |
| 卡牌模型 | `STS2_Things/Cards/ThingsDestroyEvidence.cs` | 静默猎手罕见技能，1→0 费，保留，施加 1 层 `ThingsDestroyEvidencePower`，附带 `奇巧` / `消耗` 悬停提示 |
| 卡牌调整（整顿） | `STS2_Things/Cards/ThingsPackUp.cs` | 从抽牌堆选牌丢弃后，若所选牌本回合具有奇巧（`IsSlyThisTurn`）且原不在手牌，按原生 `CardCmd.AutoPlay(..., AutoPlayType.SlyDiscard)` 触发其奇巧，并补充 `奇巧` 悬停提示与双语文案 |
| Buff 模型 | `STS2_Things/Powers/ThingsDestroyEvidencePower.cs` | 本回合计数型 Buff，基于原生 `AfterCardDiscarded` 与 `AfterSideTurnEnd`，跳过 `IsSlyThisTurn` 牌并先减层再 `CardCmd.Exhaust` |
| 卡池注册 | `STS2_Things/STS2_ThingsInit.cs` | `ModHelper.AddModelToPool<SilentCardPool, ThingsDestroyEvidence>()` |
| 配置与开关 | `STS2_Things/Config/ThingsModConfig.cs`<br>`STS2_Things/Config/ThingsSettingsCatalog.cs`<br>`STS2_Things/Hooks/CardContentPatches.cs` | 新增单卡开关 `CardDestroyEvidenceEnabled`（归属 `Category.Card`，图鉴自动豁免） |
| 中英本地化 | `STS2_Things/localization/zhs/{cards,powers}.json`<br>`STS2_Things/localization/eng/{cards,powers}.json` | `THINGS_DESTROY_EVIDENCE`、`THINGS_DESTROY_EVIDENCE_POWER`（含单数/多层 `smartDescription`）及 `THINGS_PACK_UP` 奇巧触发文案 |
| 静态/打包/行为探针 | `scripts/verify_project.py`、`scripts/verify_pck.gd`<br>`tools/DepthsProbe/DepthsDestroyEvidenceRegression.cs`<br>`tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`<br>`tools/PortraitCompatibilityProbe/PortraitNonInterferenceChecks.cs`<br>`tools/DepthsProbe/DepthsLocalizationSweep.cs` | 源码契约、PCK 贴图挂载、卡池配置门控、77 项行为回归断言与 8 态原生 `NCard` 渲染 |

### 双版本构建产物（未修改版本号，均保持 `2.0.13`，未安装至 Steam、未推送工坊/GitHub/R2）

| 目标版本 | 构件 | 大小 | SHA-256 |
| --- | --- | --- | --- |
| `v114.0`（主目标） | `build/v114.0/STS2_Things.dll` | `5,605,376` bytes | `5C62C70C70E5832AA68778F8B636FA0F31DFE02307861B1931B3D81B85FF5818` |
| `v114.0`（主目标） | `build/v114.0/STS2_Things.pck` | `779,163,496` bytes | `8F2512CF013DF675E19D57853FA144A01B936D0E95A19D752CC1D4B51B90CB65` |
| `v111.1`（兼容分支） | `build/v111.1/STS2_Things.dll` | `5,558,784` bytes | `20249D00F669058DB559310BC927B4CAFE66760BE7E1C0770959E54058904B0F` |
| `v111.1`（兼容分支） | `build/v111.1/STS2_Things.pck` | `779,163,496` bytes | `8F2512CF013DF675E19D57853FA144A01B936D0E95A19D752CC1D4B51B90CB65` |

---

## 2. 设计（Design & Specs）

### 卡牌与 Buff 规格

| 字段 | 规格 |
| --- | --- |
| 卡牌名称 | 中文：**销毁证据** ／ 英文：**Destroy Evidence** |
| 模型 ID | `CARD.THINGS_DESTROY_EVIDENCE` ／ `POWER.THINGS_DESTROY_EVIDENCE_POWER` |
| 职业 / 稀有度 / 类型 / 目标 | 静默猎手（`SilentCardPool`）/ 罕见（`Uncommon`）/ 技能（`Skill`）/ 自身（`Self`） |
| 费用与升级 | 基础 **1 费** → 升级（`销毁证据+`）**0 费**（`EnergyCost.UpgradeBy(-1)`） |
| 关键词 | **保留**（`CardKeyword.Retain`）；自身打出后正常进入弃牌堆，不自我消耗 |
| 卡面描述（中文） | `保留。` + `本回合，你丢弃的下一张非[gold]奇巧[/gold]牌将[gold]消耗[/gold]。` |
| 卡面描述（英文） | `Retain.` + `This turn, the next non-[gold]Sly[/gold] card you discard [gold]Exhausts[/gold].` |
| Buff 持续时间与叠层 | 仅**本回合**有效（`PowerStackType.Counter`，可叠层：每层使下 1 张非奇巧弃牌消耗）；玩家回合结束自动移除 |
| 悬停提示（HoverTips） | 自动暴露 `保留`（由 `CanonicalKeywords` 派生）+ 显式暴露 `奇巧`（`Sly`）与 `消耗`（`Exhaust`） |

### 零 Harmony 原生生命周期与防重入设计

- **天然隔离回合结束自动弃牌**：经对照 `v0.114.0` 与 `v0.111.1` 源码确认，主动弃牌（`CardCmd.Discard` / `CardCmd.DiscardAndDraw`）触发 `Hook.AfterCardDiscarded`，而回合结束自动清空手牌（`CombatManager.FlushPlayerHand`）走 `CardPileCmd.Add(..., PileType.Discard)` 与 `Hook.AfterFlush`，从不调用 `AfterCardDiscarded`。因此**无需任何 Harmony 补丁**即可保证回合结束弃手牌不会误触消耗。
- **奇巧牌豁免与不浪费层数**：`AfterCardDiscarded` 检查 `card.IsSlyThisTurn`（同时覆盖原生 `CardKeyword.Sly` 牌如《本能反应》《异鱼症》与《手艺活》赋予的单回合奇巧）。遇到奇巧牌直接跳过，既不与 `CardCmd.DiscardAndDraw` 随后的 `AutoPlay(..., AutoPlayType.SlyDiscard)` 冲突，也不浪费层数。
- **防重入与多人归属隔离**：触发时校验 `Owner.IsAlive`、`!CombatManager.Instance.IsOverOrEnding`、`Amount > 0`、`card.Owner.Creature == Owner`、`!card.HasBeenRemovedFromState`、`card.Pile?.Type != PileType.Exhaust`；随后**先 `PowerCmd.Decrement(this)` 再 `CardCmd.Exhaust(choiceContext, card)`**，杜绝消耗连锁再次弃牌时发生重入双触发。
- **回合结束清理**：`AfterSideTurnEnd` 仅在 `side == Owner.Side && participants.Contains(Owner) && Owner.Powers.Contains(this)` 时移除剩余层数（敌方回合结束不误清）。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

### 3.1 Colab CLI + Anima v1.0 + `sts2_cardart_anima_v2` 卡面候选与裁剪校验

本次卡面通过本机 `colab` CLI 在 Colab T4 GPU 上运行 ComfyUI（`circlestone-labs/Anima` `anima-base-v1.0.safetensors` + `qwen_3_06b_base.safetensors` + `qwen_image_vae.safetensors` + 本地官方画风 LoRA `sts2_cardart_anima_v2.safetensors`，`euler`/`simple`/`40 steps`/`CFG 4.0`，并经 `4x_foolhardy_Remacri` 纯像素超分后 Lanczos 缩至 `1000×760` RGBA）。共生成 4 张候选（`A1`/`A2`/`B`/`C`），由用户选定 **`A1`**（LoRA `0.76`，seed `51001`）。

- 维护源归档：`source_assets/cards/things_destroy_evidence/`（含 `a1_raw_1024x768.png`、`a1_final_1000x760.png`、`manifest.json`）。

![四候选 Colab Anima v2 卡面对比板](../previews/destroy_evidence_all4_contact.png)

![选中稿 A1 牌框安全区与 250×190 手牌尺寸复检](../previews/destroy_evidence_a1_frame_preview.png)

### 3.2 Buff 图标生成与去背审核（`ThingsDestroyEvidencePower`）

Buff 图标按 `sts2-power-art` 规范生成（倾斜羊皮卷文书 + 右下角双色扁平火焰 + 3 点火星 + 统一 `#5c5c5c` 粗贴纸描边，纯 `#00FFFF` 青色底去背，零青边残留），同步输出 `256×256`、`64×64` 与 `power_atlas.sprites` 条目，并留档于 `source_assets/powers/things_destroy_evidence_power/`（`raw_generated.jpg`、`final_256.png`、`final_64.png`）。

![Buff 图标暗底/浅底/64px/32px 与原版 Burst 图标对比审核](../previews/destroy_evidence_power_icon_audit.png)

### 3.3 关于动画 GIF

本牌完全复用游戏原生出牌轨迹、原生 `Retain` 留牌、原生 `PowerModel.Flash()` 图标闪烁与原生 `CardCmd.Exhaust` 焚毁演出，未引入自定义 Spine 骨骼、GLSL 着色器或自定义 VFX 序列，故无额外自定义动效 GIF；实机视觉以 Godot 4.5.1 原生 `NCard` 4 态静态定格图验收。

---

## 4. 验证矩阵与范围边界（Verification & Scope Notes）

| 验证项 | 目标 | 结果 |
| --- | --- | --- |
| 静态源码与本地化契约（`scripts/verify_project.py`） | 全仓 | **PASS**（覆盖 1000×760 卡面、256/64/atlas Buff 图标、Silent 卡池注册、中英 `cards.json` / `powers.json`） |
| 完整发布构建 + Godot 导入 + PCK 导出 + `verify_pck.gd` + BaseLib 桥 + Harmony 目标探针 | `v114.0` | **PASS**（0 警告 0 错误，PCK 挂载纹理与维度合同通过，Harmony 2.0.13.0 通过） |
| 兼容分支发布构建 + PCK 契约 + BaseLib 桥 + Harmony 目标探针 | `v111.1` | **PASS**（0 警告 0 错误，Harmony 2.0.13.0 通过） |
| 配置与卡池门控探针（`ThingsConfigProbe --cards-only`） | `v114.0` | **PASS**（5 张自制卡目录计数、单卡禁/启用隔离、总开关禁用、图鉴豁免全部通过） |
| 行为回归探针（`DepthsProbe --destroy-evidence-only`） | `v114.0` | **PASS（77 assertions）**：覆盖《销毁证据》全套 59 项断言，以及《整顿》丢弃抽牌堆内原生奇巧（`Tactician`/`FlickFlack`）与动态奇巧触发 `AutoPlayType.SlyDiscard`、非奇巧牌不自动打出、与《销毁证据》联动（奇巧牌触发奇巧不消耗且保留层数；非奇巧牌消耗并扣层） |
| 实机卡面渲染（`DepthsProbe --render-destroy-evidence`） | `v114.0` | **PASS（20 assertions）**，输出《销毁证据》与《整顿》中英基础/升级共 8 张原生 `NCard` 渲染图并完成逐字折行复核 |

> **范围与未执行项说明**：本次仅完成研发、双版本构建与离线原生 Godot 探针验证；未安装至 Steam 游戏目录（`mods/STS2_Things`），未启动交互式实机游戏客户端，亦未执行 Steam 工坊 / GitHub / R2 发布。另外，运行全量 `--loc-sweep-only` 时，仓库既有未提交 WIP 中 `DepthsLocalizationSweep.cs:62`（`Soulfysh Disease+` 断言旧用 `EnergyCost.Canonical`）在到达本牌前先行失败，按不改动无关 WIP 原则未修改该行，本牌本地化与升级校验已由 `--destroy-evidence-only` 全覆盖通过。
