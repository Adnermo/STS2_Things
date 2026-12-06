# 全仓 Godot 图层归属与 `ZIndex` 越层全量排查修复交付（2026-12-06 · `v3.0.3`）

> **触发问题**：玩家反馈本模组存在图层归属问题（典型如 **星夜卡牌特效盖住原版关键词框**），要求全仓系统排查并全量修复。  
> **基准合同**：直接解包原版 `v0.114.0` `SlayTheSpire2.pck` 全量 `.tscn` 与 C# 源码实证——除 `dev_console.tscn`（`CanvasLayer layer=10`）外，原版全游戏运行在 **单一默认 `CanvasLayer (layer=0)`** 上：`CombatSceneContainer = -10`、`CombatVfxContainer = -9`，而 `CombatUi`、`GlobalUi`（TopBar / RelicInventory / MapScreen / OverlayScreens / Capstone 暂停设置与牌组）、`InspectionContainer`、**`HoverTipsContainer`（`z_as_relative=false, z_index=0`）**、`ModalContainer`、`NSendFeedbackScreen`（F2）与 `GameTransitionRect` **全部位于 `ZIndex = 0`**；`NHandCardHolder` 仅在悬停时临时设 `ZIndex = 1`；全部原版卡牌苦痛叠层 `z_index = 0`。  
> **执行方式**：4 组并行只读审计子代理（覆盖 100% C# 与 `.tscn`）→ 5 组完全无文件冲突的并行修复子代理（`L1`–`L5`，共改 **68 个源码/场景/探针/审计文件** + 新增 **`CardAfflictionHoverTipPatch.cs`**）。

---

## 一、成品（Finished Artifacts）

### 全 5 套卡牌苦痛叠层 `ZIndex = 0` 实机 Vulkan 验收总览 + 单层 `layer = 0` Z 区间图

![全 5 套卡牌苦痛叠层零 ZIndex 实机渲染与单层 Z 区间总览](../previews/layer-ownership-cards-verify-20261206.png)

### 核心修复清单

| 分组 | 范围 | 修复缺陷 | 关键改动 |
| --- | --- | --- | --- |
| **`L1` 卡牌叠层与关键词框**（18 文件） | 10 个叠层 `.cs` + 6 个 `.tscn` + `CardPoolCleanupGuard` + 新增 `CardAfflictionHoverTipPatch` | 8 处常驻 `z_index=2..10`、10 处离卡 VFX `abs Z=4..15`、宽描边悬停盖住 `NHoverTipSet` | 常驻全部归 `0`；`Collaged`/`Deconstructed`/`Ascii` 前景挂件迁入 `CardContainer` 末位 `things_card_fg_host`（`Z=0`，自动随 `Modulate`/`Reparent` 同步并在 `_ExitTree` + `CardPoolCleanupGuard` 清理）；10 处离卡 VFX 迁至 `NCombatRoom.Instance.Ui`（`Z=0, Inherit`）；`CardAfflictionHoverTipPatch` 成组避让宽描边（`+74/+66/+56/+22px`）+ 边缘重叠时临时同步 `tipSet.ZIndex = holder.ZIndex`；内收漂浮挂件与 `aflame/ember_drops` 半径 `196→142` |
| **`L2` 《想象之兽》**（10 文件） | 7 态 `TheatreProps` + `NStarryBeastVfx` + `NAsciiTheatreStage` + `NJourneyCorridorBackground` | 28 处 P0 `abs Z=13..48`、2 处 P1（`HoardBloom` 盖本体/血条/CRT、CRT 退场翻正 `+20`） | 28 处统一 `ZAsRelative=true, ZIndex=4..6`（实战 `-5..-3`）+ 30 处 `ProcessMode=Inherit`；`NMaximalistHoardBloomVfx` 迁回 `bossNode` child `0`（`-11`）；`NAsciiCrtScreenOverlay` `NGame!=null` 锁 `-2` 并在 `FinishedCombat \|\| RunManager.IsGameOver` 关停 |
| **`L3` 巨型 Boss**（16 文件） | 墨颚 / 洞穴之神 / 人面塔 / 日月明 + 4 `.tscn` + `CaveGodProbeNode` | `NAbyssalInkSprayOverlay` `CanvasLayer layer=48`、试炼 `NOverlayStack=100`、囚爪 `+4`、水炮 `+2`、横幅 `+18`、星芒 `+14`、偷牌点 `+1`、4 套代理 UI `Z=0` | `NAbyssalInkSprayOverlay` 改为 `Control` 挂于 `CombatUi`（`Z=0`）；删 `NOverlayStack=100`；囚爪改 `NCaveGodHandCreatureVisuals`；偷牌点 `.tscn`/兜底改 `-8`；水炮 `-2`、横幅 `-1`、`Beam/FrostWind -2`、`MeltSpark/AshFeedback` 挂 `CombatUi`；代理 UI 降至 **`-6`**（日月 **`-3`**）并同步 `CaveGodProbeNode` 断言 |
| **`L4` 战斗 VFX / 炮塔 / 柱体**（12 文件） | 8 组战斗 VFX + `NParallelTurret2D` + `NHumanFaceColumnVisuals` + `SeagullSnatchFlightChoreography` + `NThingsCombatBackground` | 炮塔 `Z=1..9` 穿出车窗与血条、人面柱 `ReserveDisc2=+1`、海鸥 `+40`、8 组 VFX `+26..+65`、`Layer_01=+1` | `NParallelTurret2D` 全员锁 `Z=0`（`-12`）+ 3-bit 脏检查 `SyncChildDrawOrder()` `MoveChild`；人面柱 `ReserveDisc*` 锁相对 `Z=1`（封顶 `-7`）、HUD 相对 `Z=2`（`-8..-6`）；海鸥 `40→6`；8 组 VFX 改安全负 Z；`Layer_01 1→-1` |
| **`L5` UI / 小游戏 / 休整室 / 门禁**（13 文件） | 商人猜拳、配置页/弹窗/选框、5 小游戏、双休整室 `.tscn`、`BossStateDisplayLayerPatch`、`verify_project.py` | 猜拳 `100`、调参弹窗 `60`、卡砖 `5`、共用选框 `5`（含原版设置页）、织机路径 `10`、飘字 `20`、`BrazierHeatHaze z_index=1` | 全部清零改自然兄弟序（青铜鼎 `_popLayer` 改挂 `stage` 位于 `_handsCanvas` 后方且同坐标）；`BossStateDisplayLayerPatch` 保留已测 `RelativeHudZIndex=4` 并补 `ThingsCaveGodCaptiveClaw` 跳过；`verify_project.py` 新增全仓静态防回退门禁 |

---

## 二、设计（Design & Specs）

1. **为什么「星夜卡牌特效」会盖住原版关键词框？（三重根因）**
   - 悬停手牌 `NHandCardHolder.ZIndex = 1` > 原版 `%HoverTipsContainer`（`z_as_relative = false, ZIndex = 0`），而 `scribble_rim` 实际不透明像素延伸至 `[-221.6..+220.1]`（超出卡框 `±150` 达 `71.6/70.1px`，`|x|>160` 处含 `70,373 / 79,349` 个不透明像素）且 `OrbitingStars` 延伸至 `[-204.8..+187.5]`，直接越过原版 `10px` 间距压在关键词框上；
   - 相邻未悬停星夜手牌上的 `NScribbleSlashLayer` 设了 `ZIndex = 2`（> `HoverTipsContainer 0` 且 > 悬停手牌 `1`），红金斜杠会直接穿透关键词框与相邻悬停牌；
   - `NScribbledCardOverlay.PlayTransient` 在 `CombatVfxContainer(-9)` 上设了 `ZAsRelative = false, ZIndex = 10`（且 `NStarryBeastVfx` 设了 `ZIndex = 44..48`），触发期间直接覆盖全部 UI。
2. **绝不直接抬高全局 `%HoverTipsContainer.ZIndex`**：因为 `ModalContainer`、`NSendFeedbackScreen` 与 `GameTransitionRect` 是其后方的 `ZIndex = 0` 兄弟节点；改为「成组水平避让 + 仅边缘重叠且无弹窗/转场时局部同步 `tipSet.ZIndex = holder.ZIndex`」。
3. **`things_card_fg_host` 零 `ZIndex` 前景包装契约**：验证 `blank_space` / `collaged` / `deconstructed` `.tscn` 均无 `AnimationPlayer` 轨道后，将需盖在 `TitleBanner`/`EnergyIcon` 上的子节点移至 `CardContainer` 末位（位于 `NInkBlackoutCardVeil` 之前），通过累加父链偏移定位（无视 `Scale==0`/旋转/`SubViewport` 包装），乘算 `OverlayContainer.Modulate` 保持墨浊遮罩一致，`_ExitTree` 立即隐藏并延迟释放（跨 `Reparent()` 自动存活）。
4. **单层 `layer = 0` 全局 Z 区间纪律**：背景 `-20..-11` → 角色 `-10` → `CombatVfx` `-9` → `Foreground` `-7` → 血条/意图/代理 UI `-6`（日月 `-3`） → 瞬态特效 `-5..-2` → `NAsciiCrtScreenOverlay` `-2` → 横幅/死亡标题 `-1` → `CombatUi`（含离卡 VFX 与墨颚喷墨） / `GlobalUi` / `Inspection` / `HoverTips` / `Modal` / F2 / `GameTransition` 全部 `0`（仅悬停手牌及边缘重叠 tip 为 `1`）。

---

## 三、衍生物（Derivatives & Intermediate Assets）

- 新增 Hook：[CardAfflictionHoverTipPatch.cs](../../STS2_Things/Hooks/CardAfflictionHoverTipPatch.cs)（双版本 API 实证：`SetAlignmentForCardHolder(NCardHolder)` 单参、`NTransition.InTransition`、`NModalContainer.OpenModal`、`[UnsafeAccessor]` 零反射分配）。
- 新增静态门禁：[verify_project.py](../../scripts/verify_project.py)（拦截 `scenes/cards/`、`scenes/vfx/ui/card/`、`scenes/rest_site/` 正 `z_index`，拦截 `: CanvasLayer`，拦截 `ZAsRelative = false` 配 `ZIndex >= 0`，仅白名单 `NAsciiTheatreStage.cs` 独立非 `NGame` 预览）。
- 预览与动图：`docs/previews/layer-ownership-cards-verify-20261206.png`、`docs/previews/layer-ownership-scribbled-loop-20261206.gif`、`docs/previews/layer-ownership-collaged-loop-20261206.gif`。

---

## 四、动画渲染 GIF（实解码中点帧已复核）

| 星夜涂鸦（`ThingsScribbled` + `NScribbleSlashLayer`，`ZIndex = 0`，30 帧） | 拼贴（`ThingsCollagedFgHost`，`ZIndex = 0` + 内收蝴蝶/邮票，22 有效优化帧） |
| :---: | :---: |
| ![星夜涂鸦卡牌 ZIndex=0 循环预览](../previews/layer-ownership-scribbled-loop-20261206.gif) | ![拼贴卡牌 ZIndex=0 循环预览](../previews/layer-ownership-collaged-loop-20261206.gif) |

---

## 五、构建与回归验收汇总

- **静态审计**：`verify_project.py`（含新增全仓图层防回退门禁）**PASS**、`verify_fmod.py` **PASS**、`SavedProperty`（47 类）**PASS**、`HarmonyTargetProbe`（`3.0.3.0`）**PASS**。
- **双版本构建**：`v114.0`（全新 PCK，`4,356` 项，`0` `.bptc.ctex`）与 `v111.1`（`-ReusePck`）均 **0 警告 / 0 错误**。
- **行为与渲染探针**：`test-imagination-beast`（双版）、`test-sun-and-moon`（双版）、`cavegod_actions`、`cavegod_ui`（`-6` 断言）、`journey_train`（含 `NParallelTurret2D`）、`teapot_seagull`、`corsair_galleon`、`overgrowth_hanging`、`corridor_mason`、`coalbelly_furnace`、`unframed_portrait`、`misprint_imps`、`stained_glass`、`chromatic_slime`、`scale_peeler`（54 断言）、`merchant_bargain`、`things_config`（11 组）、`journey_rest_site`（1,864 断言）、`journey_corridor`（224 断言）、`journey_events`（4,189 断言）、`DepthsProbe`（`ColumnRulesOnly` 191 / `HumanFaceTowerOnly` 267 / `AbyssalInkmawOnly` 415 含 `NInkBlackoutCardVeil` / `--leech-surrender-zindex-only` 7/7）、5/5 卡牌叠层展示（`CardPreview` 87f / `CollageCardPreview` 93f / `DeconstructedCardPreview` 123f / `BlankSpaceCardPreview` 106f / `AsciiCardPreview` 48f）全部 **PASS**。
- **统一包与启动**：`UnifiedPackageProbe`（`v111.1` 511 / `v114.0` 521）与 `UnifiedStartupProbe`（`v114.0` 2388 模型 Hash `3235850801` / `v111.1` 2171 模型 Hash `259608082`，设置页全页签点击 `1,2,3,0,2`）均 **PASS**，`ZIP_CRC_OK`。
