# 2026-12-25 玩家日志（6 份）、F2 反馈（12 条）与玩法缺陷排查及修复报告

## 1. 排查范围与结论总览

本轮全量审计了 **6 份玩家上传日志/压缩包**、**12 条 F2 队列新反馈**（2026-12-18 至 12-23，均位于 `v3.3.2.0 / v0.115.0`）以及 **2 项玩家直报玩法缺陷**，共确认并修复 **6 处本模组问题**（零新增 `#if` 预编译指令，保留工作区其余未提交 WIP 改动，未发布或覆盖 Steam `mods/`）。

| 编号 | 级别 | 来源 | 问题摘要 | 修复位置 |
| --- | --- | --- | --- | --- |
| **#1** | **P0** | 玩家直报 | 噬甲蚯蚓回合末吸盾触发 `AfterBlockBroken`，白白浪费玩家稀有药水「碎瓷护剂」 | [`ThingsArmorSiphonPower.cs`](../../STS2_Things/Powers/ThingsArmorSiphonPower.cs#L61-L72) |
| **#2** | **P1** | 玩家直报（用户确认：不排除永恒牌） | 怪癖草蜢因过滤 `IsRemovable` 跳过「进阶之灾」等永恒诅咒，未优先偷取诅咒牌 | [`ThingsQuirkyHopper.cs`](../../STS2_Things/Monsters/ThingsQuirkyHopper.cs#L247-L256)、[`QuirkyHopperProbeNode.cs`](../../tools/QuirkyHopperProbe/QuirkyHopperProbeNode.cs#L240-L249) |
| **#3** | **P0** | F2 `c12c58af` + 同源巡检 | 「皮草大衣 (`FurCoat`)」标记房间内，`ThingsTetraConstruct` 二阶段重构直接满血复活；同源 `ThingsChromaticFissionPower` 分裂子体在 `CreatureCmd.Add` 后覆写 `CurrentHp` 吃掉皮草大衣 `1 HP` | [`ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs#L391-L453)、[`ThingsChromaticFissionPower.cs`](../../STS2_Things/Powers/ThingsChromaticFissionPower.cs#L284-L298) |
| **#4** | **P1** | F2 `95b1a67f` | 旧版 `v3.3.2` 印章册可在单次长廊商店双盖章并于战斗房 `AfterRoomEntered` 触发导致战斗牌堆残留任务牌 | 工作区已重做为双非战斗盖章（火堆 + 商店购买），[`ThingsStampBookQuest.cs`](../../STS2_Things/Cards/ThingsStampBookQuest.cs#L163-L180) 增补战斗牌堆副本兜底清理 |
| **#5** | **P1** | F2 `1eb77c42` | 第三方背景补丁（如 `figure_Saya`）抬升背景层/注入同级背景/隐藏 `Layer_00` 或替换列车背景时，铁帆海盗船与锚座/缆绳处于负 Z 被完全遮挡 | [`NJourneyTrainBackground.cs`](../../STS2_Things/Visuals/NJourneyTrainBackground.cs#L512-L570)、[`NCorsairZiplineCable.cs`](../../STS2_Things/Visuals/NCorsairZiplineCable.cs#L593-L680)、[`NFoghornSignalmanRunnerController.cs`](../../STS2_Things/Visuals/NFoghornSignalmanRunnerController.cs#L217-L270) |
| **#6** | **P2** | `godot.log.txt` | 乐加维林幼体缺 `DeathSfx` 报错、同源黄金甲虫缺 `CastSfx`/`DeathSfx`、场景道具缺 `HasDeathSfx => false`；`gravetide_slug_skel_data.tres` 残留失效原版 UID 告警 | [`ThingsLagavulinHatchling.cs`](../../STS2_Things/Monsters/ThingsLagavulinHatchling.cs#L73-L132)、[`ThingsGildedScarab.cs`](../../STS2_Things/Monsters/ThingsGildedScarab.cs#L40-L47)、[`ThingsCombatPropMonster.cs`](../../STS2_Things/Monsters/ThingsCombatPropMonster.cs#L65-L68)、[`gravetide_slug_skel_data.tres`](../../STS2_Things/animations/monsters/gravetide_slug/gravetide_slug_skel_data.tres#L4) |

---

## 2. 本模组 6 处修复明细

### 2.1 碎瓷护剂 vs 噬甲蚯蚓（P0）
- **根因**：[`ThingsArmorSiphonPower.cs`](../../STS2_Things/Powers/ThingsArmorSiphonPower.cs#L68) 在敌方回合末调用 `Sts2VersionSeam.LoseBlock(choiceContext, target, stolen, owner)` 时传入了 `remover = owner`（噬甲蚯蚓）。原版 `CreatureCmd.LoseBlock` 触发 `Hook.AfterBlockBroken(..., remover: owner)`，导致 [`ThingsPorcelainSeal.AfterBlockBroken`](../../STS2_Things/Potions/ThingsPorcelainSeal.cs#L45-L61) 误判为敌方破盾，白白消耗药水换取下回合初立即清零的 16 格挡。
- **修复**：对齐原版 `CreatureCmd.LoseBlock` 能力移除格挡语义（参考原版 `BurrowedPower.cs:41`），将 `remover` 改为 `null`。噬甲蚯蚓仍正常吸走残余格挡并自获格挡，玩家保留碎瓷护剂且实际敌方攻击破盾仍完整生效。

### 2.2 怪癖草蜢优先偷取永恒诅咒（P1）
- **根因**：[`ThingsQuirkyHopper.SelectCardToSteal`](../../STS2_Things/Monsters/ThingsQuirkyHopper.cs#L249-L252) 过滤 `card.DeckVersion is { IsRemovable: true } && card.IsRemovable`，导致携带 `CardKeyword.Eternal` 的「进阶之灾 (`AscendersBane`)」等诅咒牌被排除出候选池。
- **修复**：按用户明确决策（「不排除永恒牌」）并对齐原版 `ThievingHopper.cs:196-198`，改为 `card.DeckVersion != null && card.Rarity != CardRarity.Quest && card.DeckVersion.Rarity != CardRarity.Quest`——永恒诅咒以第 0 优先级被偷取（击杀保留、逃跑经 `CardPileCmd.RemoveFromDeck` 正常移除），任务牌继续受保护。同步更新 [`QuirkyHopperProbeNode.cs`](../../tools/QuirkyHopperProbe/QuirkyHopperProbeNode.cs#L240-L249)。

### 2.3 皮草大衣 (`FurCoat`) 兼容四体重构与虹彩史莱姆分裂（P0）
- **根因**：
  1. [`ThingsTetraConstruct.RefoldMove`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs#L389-L391) 无条件 `CreatureCmd.Heal(Creature, scaledHexaHp)`，使皮草大衣标记房间的二阶段「六体」满血（如 4P A10 的 `470/470 HP`）复活。
  2. [`ThingsChromaticFissionPower.cs`](../../STS2_Things/Powers/ThingsChromaticFissionPower.cs#L287-L293) 在 `await CreatureCmd.Add(child)` 之后强制将 `child.CurrentHp` 写回 `splitHp`，覆盖了 `FurCoat.AfterCreatureAddedToCombat` 刚设好的 `1 HP`。
- **修复**：
  1. `ThingsTetraConstruct` 新增跨版本零 `#if` 的 `FindActiveFurCoat(ICombatState)` 检测（兼容 `MapPointHistoryEntry.IsAffectedByFurCoat` 与 `FurCoat.GetMarkedCoords()`）；命中时保留满额缩放 `MaxHp`，播放皮草大衣闪光与 `vfx/vfx_bite` 并以 `1 HP` 展开二阶段。
  2. `ThingsChromaticFissionPower` 在 `CreatureCmd.Add` 后仅校正 `MaxHp` 与向下钳位 `if (child.CurrentHp > splitHp)`，完整保留 `FurCoat` 的 `1 HP`。

### 2.4 印章册 (`ThingsStampBookQuest`) 双盖章与战斗残卡（P1）
- **状态与加固**：工作区已将 `ThingsStampBookQuest` 重构为非战斗双章（休整处 `HasRestStamp` + 商店购章 `HasShopStamp`），彻底根除单次长廊商店双盖章及战斗房内触发移除问题；本轮在 [`TryCompleteStampedQuestsAsync`](../../STS2_Things/Cards/ThingsStampBookQuest.cs#L163-L180) 增补战斗牌堆副本清理，防范第三方模组在战斗中调用完成时残留战斗克隆牌。

### 2.5 铁帆海盗船与信号灯守有效 Z 深度动态补偿与容错回退（P1）
- **根因**：F2 `1eb77c42`（非官方 iOS 移植 + `figure_Saya` 背景补丁）中 `Layer_00` 有效 Z 高于 `-12`，导致负 Z 的海盗船 (`-17`)、锚座 (`-14`) 与缆绳 (`-13`) 被完全遮挡。
- **修复**：
  1. [`NJourneyTrainBackground.FindActiveBackground`](../../STS2_Things/Visuals/NJourneyTrainBackground.cs#L512-L570) 增加祖先容器回溯与活跃实例表兜底。
  2. `SetCorsairWindowDepthActive(active, referenceContainer)` 基于 `BossStateDisplayLayerPatch.ComputeEffectiveZIndex` 动态计算 `Layer_00.ZIndex`，抵消外部容器 Z 偏移；`IsCorsairWindowDepthSafeFor` 同时校验 `Layer_00` 可见性、有效 Z 及 `BgContainer` 外部同级前景遮挡。
  3. [`NCorsairZiplineCable`](../../STS2_Things/Visuals/NCorsairZiplineCable.cs#L593-L680) 与 [`NFoghornSignalmanRunnerController`](../../STS2_Things/Visuals/NFoghornSignalmanRunnerController.cs#L217-L270) 在背景深度不安全或缺失时自动回退至 `ZIndex = 0`（并隐藏裁切遮罩、交回标准 HUD 层级），杜绝模型消失。

### 2.6 缺失 FMOD 音效事件与失效原版 UID 清理（P2）
- 为 `ThingsLagavulinHatchling` 补齐 `DeathSfx`（`lagavulin_matriarch_die`），为 `ThingsGildedScarab` 补齐 `CastSfx`/`DeathSfx`（`shrinker_beetle_cast` / `shrinker_beetle_die`），为 `ThingsCombatPropMonster` 显式声明 `HasDeathSfx => false`。
- 移除 [`gravetide_slug_skel_data.tres`](../../STS2_Things/animations/monsters/gravetide_slug/gravetide_slug_skel_data.tres#L4) 对原版 `corpse_slug.skel` 失效的 `uid="uid://cj45djwek3sbg"` 属性。

---

## 3. 玩家日志与 F2 队列全量归因分流

### 3.1 6 份玩家日志排查结论
| 文件 | 环境 | 结论 |
| --- | --- | --- |
| `godot.log.txt` | Android GLES3 `v0.115.0` / `v3.3.1`（29 模组） | 发现 2 处本模组 P2 缺陷（已按 **#6** 修复）；结尾 `THINGS_ABYSSAL_INKMAW` 处无任何 C#/Godot 报错，属 29 模组 Android LMK/GLES3 压力；其余报错来自外部模组及原版着色器 |
| `sts2.log (2).txt` | 与上条配对的 Android logcat 包装日志 | 仅 6 行启动横幅，无有效报错 |
| `godot (18).log` | Windows D3D12 `v0.115.0` / `v3.3.2` | 0 本模组报错；仅主菜单会话，存在外部 `Watcher v0.10.21` 报错 |
| `godot (19).log` | Windows D3D12 `v0.115.0` | **未安装 `STS2_Things`**；外部 `CardArtMod0.2` 纹理释放崩溃 |
| `godot (20).log` | Windows Vulkan `v0.115.0` / `v3.3.2` | 0 本模组缺陷；1 条按设计跳过更新版 `RegentCardsAnimeRework` 的兼容日志 |
| `sts2-logs-2305467733666394314(1).zip` | Android GLES3 `v0.115.0` / **旧版 `v3.0.0`** | 旧版 `MerchantBargainSyncBindPatch` 未适配 `v0.115.0` 5 参构造——**`v3.2.0`/`v3.3.2` 已修复** |

### 3.2 12 条 F2 新反馈分流结果（已同步至 Worker v2）
- **已本地修复并标为 `triaged`（待下个发布版合入并统一标记 `resolved`）**：`c12c58af`（皮草大衣×四体）、`95b1a67f`（印章册）、`1eb77c42`（铁帆海盗船深度容错）。
- **外部模组归因（标为 `external_mod`）**：
  - `7191a9a8` / `2c2ce7ca` / `788f1218`：**`CombatSolver v1.1.1`** `VanillaRootGate.ValidateVanillaOnly` 在回合开始选牌/自动打出时抛未捕获 `IncompatibleGameplayModException` 杀死回合循环。
  - `ce800a64`：**`Act4FinalAscent v0.2.2`** 未适配 `v0.115.0`（`ActModel.GenerateRooms` `MissingMethodException`），该局位于原版荣耀幕。
  - `8e581244`：**`PetYourAllyAndMonster`** `RitsuLibManagedGameAction`（opcode `10434896128919029425`）因客机/主机荆棘互动配置不一致导致精确 `-3` 格挡不同步。
  - `ab8222dc`：**`StS2ModBeta` (`Medieval Spire v5.7.3`)** `PlagueFormPower -> NDemonFormVfx -> NParticlesContainer.Restart` 空引用杀死第 6 回合（`ThingsMoonCelestial` 灾厄转阶段正常完成）。
  - `df7edecf`（及 404 同秒重复 `564155ea`）：**`Kafka v0.12.11`** + 外部缺资源模组，因 Harmony 包装名误归因至 `STS2_Things`。
- **非 Bug 建议（标为 `not_a_bug`）**：`5cc76f8b`（日全食三阶段文案篇幅优化建议，0 报错）。

---

## 4. 双版本构建与自动化回归验证

新增 5 组自动化回归探针写入 [`BugFixRegressions.cs`](../../tools/ThingsConfigProbe/BugFixRegressions.cs)（并同步支持 `-BugfixAsyncOnly`）：
- `VerifySfxOverridesAndGravetideUid`（3 怪物 FMOD 事件名 + 打包 PCK 内 `.tres` 零 `uid://`）
- `VerifyCorsairAndSignalmanDepthFailSafe`（`BgContainer Z=+12` 动态补偿、同级前景注入回退、隐藏 `Layer_00` 回退、无背景回退）
- `VerifyArmorSiphonDoesNotWastePorcelainSealAsync`（噬甲蚯蚓吸盾不消耗碎瓷护剂 + 随后真实攻击破盾仍正确触发）
- `VerifyQuirkyHopperStealsEternalCurseNotQuestAsync`（优先偷取 `AscendersBane`、保护任务牌、击杀保留/逃跑移除）
- `VerifyFurCoatWithTetraConstructAndChromaticSplitAsync`（皮草大衣标记房四体二阶段 `1 HP` + 虹彩史莱姆分裂子体 `1 HP`）

| 验证项 | `v115.0` | `v111.1` |
| --- | --- | --- |
| `scripts/build.ps1` (Release + PCK + Source/FMOD/SavedProperty/Harmony) | **PASS** (`0w / 0e`, 61 types) | **PASS** (`0w / 0e`, 61 types) |
| `scripts/test-things-config.ps1 -BugfixAsyncOnly` (含 5 组 async + 碎瓷护剂 6 例) | **PASS** (`groups=5`) | **PASS** (`groups=5`) |
| `scripts/test-quirky-hopper.ps1` | **PASS** | — |
| `scripts/test-scale-peeler.ps1` | **PASS** (`55` 断言) | — |
| `scripts/test-tetra-construct.ps1` | **PASS** | — |
| `scripts/test-chromatic-slime.ps1` | **PASS** (`201` 断言) | — |
| `scripts/test-lagavulin-hatchling.ps1` | **PASS** (`125` 断言) | — |
| `scripts/test-corsair-galleon.ps1` (含 Suite 3 实景 Z 序与窗台遮罩) | Suite 0/1/2 **PASS** | **PASS** (`723` 断言) |
| `scripts/test-foghorn-signalman.ps1` | — | **PASS** (`180` 检查) |

> 注：未动版本号、未构建 `dist/` 发布包、未覆盖本地 Steam `mods/STS2_Things/`；构建过程中顺手修复了工作区并行开发中的 2 处编译阻塞（`FactoryMapPatches.cs:454` 与 `NFactoryCastingMapLayer.cs:319,652`），其余未提交 WIP 完整保留。
