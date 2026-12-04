# 新增四瓶药水端到端交付（超荷四象浆 / 清澄露 / 蚀脉毒萃 / 商契半价酿）

本次为《尖塔：琐事（`STS2_Things`）》新增 **4 瓶兼具清晰策略定位与原版水粉美术风格的药水**，涵盖故障机器人、静默猎手与共享药水池（含全模组首瓶“仅可投向商店真实商人”的机制型药水）。至此模组共包含 **25 瓶配置开关药水 + 13 瓶事件药水 = 38 瓶（29 款独立原画）**。

---

## 一、原版画风对照与全模组 38 瓶总览

````carousel
![新增 4 瓶药水与 STS2-V111 原版 256×256 深色 UI、#e4e0d8 亮底抠图及 60×60 实机 HUD 栏位对照](../previews/potions_new4_20261204/compare_new4_vs_vanilla.png)
<!-- slide -->
![全模组 29 款独立原画（38 瓶药水：21 瓶重绘 + 4 瓶新增 + 13 瓶 v6 事件药水）统一原版画风总览](../previews/potions_new4_20261204/compare_all29_unique_overview.png)
````

---

## 二、新增药水机制与美术清单

| 中/英文名（ID） | 归属池 / 稀有度 / 目标 | 核心机制与实现细节 | 美术设计（`gpt-image-2.5-sunburst` 原版 `~42°` 水粉） |
| --- | --- | --- | --- |
| **超荷四象浆 / Tetra-Core Plasma** (`THINGS_TETRA_CORE_PLASMA`) | `DefectPotionPool` · `Rare` · `CombatOnly` · `AnyPlayer` | 按顺序依次生成 **1 个闪电 → 1 个冰霜 → 1 个黑暗 → 1 个等离子** 充能球；默认 3 槽位时第 4 颗等离子会自然激发最前方的闪电充能球，多人联机投向 0 槽队友也会自动开槽触发 | `things_tetra_core_plasma`：斜角切面机械金属护框方瓶，内部由上至下分四层对应等离子金黄、闪电天蓝、黑暗暗紫与冰霜冰青（无 3D 渲染糊边） |
| **清澄露 / Clarifying Tonic** (`THINGS_CLARIFYING_TONIC`) | `SharedPotionPool` · `Common` · `CombatOnly` · `AnyPlayer` | 清除目标**手牌**中所有可消除侵蚀（**跳过结构性 `ThingsDeconstructed` 碎片**，防止原卡丢失无法回流，并同步刷新 `ThingsAsciiEncoded` 缩放），随后将**虚弱 / 脆弱 / 易伤**各减少 **2** 层并**抽 1 张牌**；手牌无侵蚀且无负面状态时仍可正常饮用抽牌 | `things_clarifying_tonic`：纯净透亮冰青斜角晶面细瓶，木塞下斜插一枚平涂水粉薄荷草叶，与 `clarity` 区分且在 60px HUD 一眼辨识 |
| **蚀脉毒萃 / Venom Catalyst** (`THINGS_VENOM_CATALYST`) | `SilentPotionPool` · `Uncommon` · `CombatOnly` · `AnyEnemy` | **先对目标施加 5 层中毒**，随后立即调用 `PoisonPower.Trigger()` **触发 1 次目标的中毒效果**（原生继承 `AccelerantPower` 多段触发与 `ThingsBorrowedShadowPower` 窃影联动） | `things_venom_catalyst`：三角斜锥形翠绿毒瓶配青铜斜角长滴嘴与悬空毒液滴（清晰留白间隙），对齐 `poison_potion` 材质 |
| **商契半价酿 / Merchant's Rebate** (`THINGS_MERCHANTS_REBATE`) | `SharedPotionPool` · `Uncommon` · `Usage.AnyTime` · `TargetedNoCreature`（`CanBeGeneratedInCombat = true`） | **仅可在非战斗中、标准商店房间 `MerchantRoom` 内投向真实商人 `NMerchantButton`**；非商店/战斗中/`Blitz` 模式/假商人事件/本商店已生效时禁止使用；生效后投掷者本店内全部未购栏位（卡牌/遗物/药水/删牌）**5 折（`cost * 0.5m`）**、绿字刷新提示并触发商人语音与溅射特效；**完成 1 次成功购买后在 `AfterItemPurchased` 立即清零**（兼顾信使补货回原价，失败取消保留，离开商店未买自动失效）；已有「商人猜拳」获胜改价的栏位保持猜拳价不叠加折上折 | `things_merchants_rebate`：**斜 42° 裹红绸火漆金秤纹的小方瓶**，温暖蜂蜜琥珀药液与哑光朱红丝带、金色天平火漆印章 |

---

## 三、关键工程文件清单

- **药水模型与跨版本隔离**：
  - `STS2_Things/Potions/ThingsTetraCorePlasma.cs`
  - `STS2_Things/Potions/ThingsClarifyingTonic.cs`
  - `STS2_Things/Potions/ThingsVenomCatalyst.cs`
  - `STS2_Things/Potions/ThingsMerchantsRebate.cs`
  - `STS2_Things/Modifiers/ThingsMerchantRebatePricePolicy.cs`（`ConditionalWeakTable<IRunState, RunDiscountState>` + `ModHelper.SubscribeForRunStateHooks("STS2_Things.DiscountPotionPrice", ...)`，词典序早于 `"STS2_Things.MerchantBargainPrice"`）
  - `STS2_Things/Hooks/MerchantRebatePatches.cs`（`PotionModel.IsValidTarget` 强制校验、`v111.1 NPotionPopup.RefreshButtons` 可用性补丁、`NTargetManager.StartTargeting` 严格过滤只允许瞄准 `NMerchantButton`、`NPotionHolder.TargetNode` 手柄焦点保护与安全取消、4 类商店槽位绿字刷新与 `NGaseousImpactVfx` 预加载）
  - `STS2_Things/Platform/Sts2VersionSeam.cs`（统一封装 `NStandardMerchantRoom`/`NMerchantRoom`、`GetMerchantEntryPlayer`、`IsBlitz` 与商店库存刷新）
- **配置、本地化与资源导出**：
  - `STS2_Things/STS2_ThingsInit.cs`、`Config/ThingsModConfig.cs`、`Config/ThingsSettingsCatalog.cs`、`Hooks/PotionContentPatches.cs`
  - `STS2_Things/localization/zhs/{potions,merchant_room}.json` & `STS2_Things/localization/eng/{potions,merchant_room}.json`
  - `source_assets/potions/things_{tetra_core_plasma,clarifying_tonic,venom_catalyst,merchants_rebate}/*_final_raw.png`、`source_assets/potions/README.md`、`images/potions/**`、`images/atlases/potion_outline_atlas.sprites/**`
- **回归探针**：
  - `tools/ThingsConfigProbe/ThingsConfigProbeNode.cs`（`VerifyFourBrandNewPotionsAsync` + `--potions-only` 纳入配置总数与图集校验）
  - `tools/ThingsConfigProbe/BugFixRegressions.cs`、`tools/UnifiedStartupProbe/UnifiedStartupProbeNode.cs`

---

## 四、构建、探针与验收状态（未安装至玩家 Steam `mods/` 目录）

| 验证项 | 结果 |
| --- | --- |
| `scripts/build.ps1 -TargetVersion v114.0`（含 PCK 打包） | **0 warnings, 0 errors**；`STS2_Things PCK runtime asset contract: PASS`、`Harmony target probe: PASS (2.0.13.0)` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck build/v114.0/STS2_Things.pck` | **0 warnings, 0 errors**；`Harmony target probe: PASS (2.0.13.0)` |
| `scripts/test-things-config.ps1 -TargetVersion v114.0 -PotionsOnly` | **PASS**（25 瓶池药水 + 4 瓶新作机制 + 全量 38 瓶图集 `67` 精灵解析 + 设置目录 25 项校验） |
| `scripts/test-things-config.ps1 -TargetVersion v111.1 -PotionsOnly` | **PASS**（含 `v111.1` `OnTryPurchaseWrapper`、`GetMerchantEntryPlayer`、38 瓶图集 `64` 精灵解析） |
| `scripts/test-journey-events.ps1 -TargetVersion v114.0 -RenderBarSwitchbox` | **PASS**（`Journey 26 events probe: PASS (29 assertions)`） |
| `python scripts/verify_project.py` | **PASS**（双语键对齐与无 `#if` 架构不变量审计通过） |
