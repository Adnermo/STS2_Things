# 第三幕「征程」新弱敌《错印活字偶 ×2》端到端交付（含 27 骨 2.5D 动作精修）

> 交付日期：2026-12-04  
> 适用范围：第三幕「征程（`ThingsJourney`）」走廊弱敌池（`AllCorridorWeakEncounters`，扩充至 3 组，与原版第三幕 Glory 弱敌池数量持平）

---

## 一、成品总览（Finished Artifacts）

### 1.1 双偶近景特写 20 FPS 实景演示 GIF（122 帧，`480×270` 原生像素，`4.61 MB`）

直击本次 27 骨 2.5D 动作精修细节：**红刃高姿盯人 vs 蓝盾低重心膝弯持守**、独立三角目镜扫视/眯眼、胸核 2.5D 视差横移、真实 2 骨膝弯 IK、波纹软管 S 曲线 8 字连拍、铅字撞印 4 帧实感顿帧，以及液压颈跃起同步空翻换印。

![错印活字偶双偶近景 20 FPS 演示 GIF](../previews/misprint-type-imps-closeup.gif)

### 1.2 4 人对局全景 20 FPS 实景演示 GIF（122 帧，`640×360`，`8.84 MB`）

完整记录：无限木质旋转书库 4 人对局异相待机 → 前排**铅字撞印**与**刃字印**触发 → 后排**墨辊连拍**与**盾字印**触发 → 双偶回合末**同步空翻换印（红 ↔ 蓝）** → 切换后高低重心体态互换。

![错印活字偶全景 20 FPS 演示 GIF](../previews/misprint-type-imps-showcase.gif)

### 1.3 1080p 原生实机 2×2 关键帧总览与特写

![1080p 2×2 实景总览](../previews/misprint-type-imps-contact-sheet-2x2.png)

| 异相待机（刃高姿 / 盾低重心持守） | 回合末液压颈跃起同步翻印 | 换印完成与熄灯倒地接地 |
| :---: | :---: | :---: |
| ![异相待机](../previews/misprint-type-imps-01-idle.png) | ![同步翻印](../previews/misprint-type-imps-04-swap-midflip.png) | ![换印与倒地](../previews/misprint-type-imps-05-swapped-die.png) |

---

## 二、机制设计与第三幕数值规格（Design & Specs）

### 2.1 遭遇定位与舞台

- **遭遇类**：[`ThingsMisprintTypeImpsWeak`](../../STS2_Things/Encounters/ThingsMisprintTypeImpsWeak.cs)（`IsWeak => true`，槽位 `imp_front (1195, 760)` 与 `imp_rear (1595, 748)`）。
- **章节归属**：注册于 [`ThingsJourney.cs`](../../STS2_Things/Acts/ThingsJourney.cs) 的 `AllCorridorWeakEncounters`，成为征程第 3 组走廊弱敌；同步接入 [`ThingsModConfig.cs`](../../STS2_Things/Config/ThingsModConfig.cs)、[`ThingsSettingsCatalog.cs`](../../STS2_Things/Config/ThingsSettingsCatalog.cs) 与 [`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs)（独立开关、权重与属性倍率）。
- **专属旋转书库背景**：[`things_misprint_type_imps_weak_background.tscn`](../../scenes/backgrounds/things_misprint_type_imps_weak/things_misprint_type_imps_weak_background.tscn) 复用 `NJourneyLibraryBackground`。

### 2.2 双偶错位机制：可翻面活字头印

两名 [`ThingsMisprintTypeImp`](../../STS2_Things/Monsters/ThingsMisprintTypeImp.cs) 开局呈**异相起手**（前排 `刃字印` + Phase 0；后排 `盾字印` + Phase 1），并于**每个敌方回合结束（`AfterSideTurnEnd`）同步翻面**（`刃字印 ↔ 盾字印`）：

| 能力 ID / 类名 | 触发条件与防循环守卫 | 效果（A0 / 高进阶） | 视觉与体态反馈 |
| --- | --- | --- | --- |
| **刃字印** (`ThingsBladeTypeStampPower`) | 仅在**玩家回合**受到**受加成攻击伤害**（`ValueProp.IsPoweredAttack()`）时触发；荆棘/毒/反伤不触发 | 获得 `+2` / `+3`（A9+ Deadly）**活字余威**（本回合临时力量，实时刷新意图数值） | 红刃活字印 + 鬼祟直立盯人待机 + 额头朱砂印环 |
| **盾字印** (`ThingsShieldTypeStampPower`) | 仅在**玩家回合**玩家打出**技能牌**且 `PlayIndex == 0`（防连发重复触发）时触发 | 立即获得 `4` / `5`（A7+ Tough）点**不受加成格挡**（`ValueProp.Unpowered`） | 蓝盾活字印 + 低重心横辊护胸待机 + 额头钴蓝印环 |
| **活字余威** (`ThingsMisprintTempStrengthPower`) | `ITemporaryPower` 临时力量计数；敌方回合结束自动归零并扣回等量力量 | 防止前回合爆发力量滚雪球至下回合 | 专属深红握拳活字图标 |

### 2.3 血量与三段确定性招式循环

- **生命值**：单人 `88–94`（A7+ Tough：`96–102`），四人联机按原版曲线自动缩放。
- **招式循环**（前排从 `铅字撞印` 起手，后排从 `错版校对` 起手，全程零随机分支）：

| 招式 ID | 中文名 / 英文名 | 数值（A0 / 高进阶） | Spine 动作与命中时刻 |
| --- | --- | --- | --- |
| `TYPE_SLAM` | 铅字撞印 / Type Slam | 单体 `13` 伤害（A9+：`15`） | `attack` / `attack_shield`（`1.10s`，命中 `0.48s` + 4 帧顿帧） |
| `PROOF_PRESS` | 错版校对 / Proof Press | 单体 `7` 伤害（A9+：`8`）+ `8` 格挡（A7+：`10`） | `press` / `press_shield`（`1.22s`，命中 `0.52s` + 4 帧锁压） |
| `INK_ROLLER` | 墨辊连拍 / Ink Roller | 多段 `5×2` 伤害（A9+：`6×2`） | `roller` / `roller_shield`（`1.32s`，8 字连贯甩鞭 `0.42s` / `0.78s`） |
| 回合末同步翻印 | `FlipStampAsync` | 同步移除旧印、空翻换印、施加新印 | `swap_to_shield` / `swap_to_blade`（`0.78s`，卡榫翻面 `0.36s`） |

---

## 三、27 骨 2.5D 骨骼重绑、动作弧线与衍生物（Derivatives）

### 3.1 摆脱僵硬旋转平移的核心升级

- **3 处 2.5D 子部件精拆（17 件分件，静帧复原 MAE `1.06`）**：
  - `optic_eye`（独立三角目镜 + 无痕深灰内腔）：支持向左急瞥盯人、蓄力/受击眯眼、翻印睁大与死亡彻底熄灯；
  - `chest_core`（独立青色胸核 + 无缝补绘青铜铜绿背带）：随躯干扭转产生 `±15px` 圆柱 2.5D 视差横移与透视缩窄；
  - `neck_collar`（独立深铁波纹液压颈）：头块蓄力下压、跃起拉伸与受击甩尾均露出真实液压颈节且零破缝。
- **真实关节动力学（27 根骨骼、16 插槽、`1,941` 顶点 / `3,100` 三角形、`2048×1024` 4px 扩边图集）**：
  - 双腿采用 **2 骨解析膝弯 IK + 脚跟抬离/脚尖落地滚动**（彻底取代直线活塞伸缩）；
  - 双臂升级为 **3 段波纹软管 S 曲线甩鞭链 + 2.5D 肩深位移**；
  - 全套 18 条动画（含 2.40s 差异化红刃/蓝盾个性待机）彻底消除同拍对称插值，采用逐节滞后传导、蓄力微颤、4–5 帧爆发抽击、实感顿帧与重石跷跷板倒地回弹。
- **60Hz 全帧数值审计**：`neg_scales=0`（翻印最窄 `scaleX=0.08` 严格为正）、`inversions=0`、待机脚底漂移 `0.0000px`、循环闭合 `0.0000px`、起止体态衔接误差 `0.0000px`、倒地头块落地 `min_y=+7.51px`（零穿地）。

### 3.2 24 帧连续动作弧线审计（`attack` / `roller` / `swap_to_shield` / `die`）

![24 帧连续动作弧线与重叠滞后审计表](../previews/misprint-type-imps-motion-arcs.jpg)

### 3.3 17 件拆分部件、20 关键帧姿态与 3 枚原生能力图标

![17 部件拆解、无痕内腔与红蓝活字印章复原](../previews/misprint-type-imps-parts-sheet.png)

![20 关键帧骨骼姿态审计表](../previews/misprint-type-imps-pose-audit.jpg)

![三枚原生能力图标审计图](../previews/misprint-type-imps-power-icons.png)

---

## 四、验证结果与边界说明（Verification & Scope）

| 检查项 | 结果 | 说明 |
| --- | --- | --- |
| `tools/MisprintTypeImpRig/build_rig.py`（60Hz 全帧校验） | **PASS** | `bones=27`、`slots=16`、`clips=18`、`inversions=0`、`neg_scales=0`、`max_foot_err=0.0000px`、`max_stance_err=0.0000px` |
| `scripts/build.ps1 -TargetVersion v114.0`（DLL + PCK + BaseLibBridge） | **PASS** | 0 警告 0 错误；`PCK runtime asset contract: PASS`、`SavedProperty: PASS (47 types)`、`Harmony target probe: PASS` |
| `scripts/build.ps1 -TargetVersion v111.1 -SkipPck`（DLL + BaseLibBridge） | **PASS** | 0 警告 0 错误（本轮动作精修仅更新 PCK 骨骼资产，未改动 C# 代码，双版本 DLL 均已同步验证） |
| `scripts/test-misprint-type-imps.ps1 -TargetVersion v114.0` | **PASS（206/206 断言）** | Suites 0–3 全绿（含 Normal/Fast/Instant 动画节奏对齐） |
| `scripts/test-misprint-type-imps.ps1 -TargetVersion v114.0 -RenderPreview` | **PASS（0 警告）** | 新版 5 张 1080p 原生实景定格 + 2×2 总览表全部视觉复核通过 |
| `scripts/test-misprint-type-imps.ps1 -TargetVersion v114.0 -RenderGif` + 近景裁切 | **PASS** | 全景 122 帧 @ 20 FPS（`640×360`，`8.84 MB`）与双偶近景 122 帧 @ 20 FPS（`480×270`，`4.61 MB`）及其 8 帧解码验片全部复核通过 |
| `v111.1` 探针工程 / Steam 真机实局 | **未在本轮执行** | `v111.1` `CaveGodProbe.csproj` 受无关既有文件 `TeapotSeagullActionRegression.cs` 编译阻塞；未在 Steam 真机客户端手打实局，也未改动版本号或覆盖 Steam `mods/` |
