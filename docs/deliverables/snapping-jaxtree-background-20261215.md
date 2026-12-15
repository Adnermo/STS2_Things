# 第一幕 Boss《闪光贾克斯树》标准《杀戮尖塔 2》战斗背景交付

- **日期**：2026-12-15
- **对象**：第一幕「繁茂丛林（`Overgrowth`）」单体 Boss **《闪光贾克斯树 / ThingsSnappingJaxtree》**（[`ThingsSnappingJaxtreeBossEncounter.cs`](../../STS2_Things/Encounters/ThingsSnappingJaxtreeBossEncounter.cs)）
- **模组版本**：保持 `v3.3.0`（未修改版本号、`dist/` 及 Steam 本地 `mods/`；生产 C# 零 `#if`）

---

## 1. 设计目标与构图工程

遵循 [`docs/background-art-guidelines.md`](../background-art-guidelines.md) 与原版《杀戮尖塔 2》第一幕 Boss 场景（`ceremonial_beast_boss` / `vantom_boss` / `overgrowth_v1`）标准，为 `ThingsSnappingJaxtree`（`Marker2D "jaxtree"` 位于 `(1615, 800)`，相机缩放 `0.88f`、偏移 `(-15, -5)`）量身设计了独立战斗背景场景 **「古藤残碑林隙（Ancient Overgrowth Sanctuary Glade）」**：

1. **原版无描边哑光水粉（Lineless 2–3 Tone Matte Gouache）**：
   - 全程严禁黑色漫画硬描边、密集排线、写实石砾噪点与 3D PBR 强高光；1080p `@0.88x` 实测全屏中位亮度 **`43.08`**、站立地面中位亮度 **`42.61`**、地面梯度平滑度 **`0.46`**（优于原版 `ceremonial_beast_boss` 地面 `0.76` 与 `overgrowth_v1` `0.54`）。
2. **主次分区的非对称光影留白**：
   - **左半屏（`x = 0%..44%`, `y = 0%..49%`）**：厚重苔藓覆盖的远古石砌门坊圣坛遗迹，稳妥压暗在玩家队伍（`1P` 与 `4P` 后排）身后，形成深邃稳重的空间锚点。
   - **右半屏（`x = 48%..100%`, `y = 0%..49%`）**：刻意退隐为静谧、低对比度的暮色翡翠—青灰雾林空地，**零前景树干或高亮绯红干扰物**，让贾克斯树本体温暖木纹、鲜红发光汁液裂隙与悬挂贾克斯果在战斗中天然跃出画面。
3. **绝对水平的 100% 原创林地地板（严禁复用原版地砖）**：
   - 雾化地平线柔和落于 `y ≈ 48%`（`1080p` 约 `518px`，为 `4P` 后排 `Y = 620px` 留足 `100px+` 纵深缓冲）；整个战区（`y = 49%..88%`）为单一绝对水平压实泥壤与幽暗丝绒苔地面，**零阶梯/零凸起石块/零水洼反光**，也未复用原版丛林散落方砖、荣耀棋盘石板、虫巢六边形或暗港木板，而是完全原创 **贴地零起伏同心古根渗痕环纹与低对比微裂土纹**。
4. **严格分离的粒子氛围与底部前景遮罩（`ZIndex = 3`）**：
   - 底缘暗影盘根与蕨类剪影已干净剥离至透明通道前景层 [`snapping_jaxtree_fg.png`](../../images/backgrounds/snapping_jaxtree/snapping_jaxtree_fg.png)（`Layer_00` 底缘同步通过 `TELEA` 无缝修复回填为连续平实苔土，零重影），主要轮廓压在屏底 `y >= 88.5%` 边缘，完全避让上方人物血条（`<= 840px`）与手牌主区。
   - `Layer_01` 中景氛围层使用完全自包含的 Godot 程序化 `GradientTexture2D`（零跨版本 `res://images/vfx/*` 外部依赖），在 `STS2_Things.pck` 独立挂载下即可呈现缓慢横流的林间薄雾以及暖琥珀/绯红汁液孢子与冷青尘粒。
5. **多画幅 `3072×1440` (`32:15`) 全铺适配**：
   - 为匹配 Encounter `GetCameraScaling() => 0.88f`，两张底板均以 **`3072×1440` (`-1536..+1536, -720..+720`, `stretch_mode = 6`)** 封装并延展左右边缘与上下过渡区，确保 **`16:9` (`1920×1080`)**、**`21:9` (`2560×1080`)** 与 **`4:3` (`1440×1080`)** 全程满屏无黑边且无镜像折痕。

---

## 2. 交付资产与代码清单

- **背景底板原画与运行时贴图（`3072×1440` RGBA）**：
  - [`source_assets/backgrounds/snapping_jaxtree/snapping_jaxtree_raw_16x9.png`](../../source_assets/backgrounds/snapping_jaxtree/snapping_jaxtree_raw_16x9.png)
  - [`images/backgrounds/snapping_jaxtree/snapping_jaxtree_stage.png`](../../images/backgrounds/snapping_jaxtree/snapping_jaxtree_stage.png)
  - [`images/backgrounds/snapping_jaxtree/snapping_jaxtree_fg.png`](../../images/backgrounds/snapping_jaxtree/snapping_jaxtree_fg.png)
- **Godot 战斗背景场景与分层**：
  - [`scenes/backgrounds/things_snapping_jaxtree_boss_encounter/things_snapping_jaxtree_boss_encounter_background.tscn`](../../scenes/backgrounds/things_snapping_jaxtree_boss_encounter/things_snapping_jaxtree_boss_encounter_background.tscn)（基于 [`NThingsCombatBackground.cs`](../../STS2_Things/Visuals/NThingsCombatBackground.cs)，按 `_Ready()` 自动管理 `Layer_00=-2` / `Layer_01=-1` / `Foreground=3` 及低配粒子缩减）
  - [`scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_bg_00_a.tscn`](../../scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_bg_00_a.tscn)
  - [`scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_bg_01_a.tscn`](../../scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_bg_01_a.tscn)
  - [`scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_fg_a.tscn`](../../scenes/backgrounds/things_snapping_jaxtree_boss_encounter/layers/things_snapping_jaxtree_boss_encounter_fg_a.tscn)
- **Encounter 接入与工程/PCK 校验**：
  - [`STS2_Things/Encounters/ThingsSnappingJaxtreeBossEncounter.cs`](../../STS2_Things/Encounters/ThingsSnappingJaxtreeBossEncounter.cs#L22)：`HasCustomBackground => true;`
  - [`scripts/verify_project.py`](../../scripts/verify_project.py#L3400-L3407)：纳入 `boss_backgrounds`
  - [`scripts/verify_pck.gd`](../../scripts/verify_pck.gd#L19-L29)：纳入 `background_slugs` 独立 PCK 场景加载校验
  - [`tools/CaveGodProbe/SnappingJaxtreeActionRegression.cs`](../../tools/CaveGodProbe/SnappingJaxtreeActionRegression.cs)：新增 `BackgroundAssets("things_snapping_jaxtree_boss_encounter")` 层发现、图层实例化、`NThingsCombatBackground` 结构断言及按需 `SubViewport` 多画幅实机抓拍辅助

---

## 3. 视觉验收预览

![Live Godot NCombatRoom 四联多画幅与原版对照验收板（1P 16:9 / 4P 16:9 / 21:9 & 4:3 无黑边 / vs ceremonial_beast_boss）](../previews/snapping-jaxtree-20261213/jaxtree_background_live_audit.png)

![1920x1080 Live Godot NCombatRoom 单人实机全尺寸截图](../previews/snapping-jaxtree-20261213/jaxtree_background_godot_1p.png)

![1920x1080 Live Godot NCombatRoom 四人联机实机全尺寸截图](../previews/snapping-jaxtree-20261213/jaxtree_background_godot_4p.png)

![分层与 HUD 安全区校验板（1920x1080 @ 0.88x 4P/Boss 站位与 840/860px 安全线 / 21:9&4:3 / Layer_00 洁净地板 / Foreground ZIndex=3 透明通道）](../previews/snapping-jaxtree-20261213/jaxtree_background_layers_hud.png)

![Live Godot 24 帧林间薄雾与孢子浮尘循环实景动图（960x540 @ 12fps）](../previews/snapping-jaxtree-20261213/jaxtree_background_ambient.gif)

![24 帧 GIF 实解码 6 关键帧完整性校验条](../previews/snapping-jaxtree-20261213/jaxtree_background_gif_decoded.png)

---

## 4. 构建与双版本实机回归结果

1. **`v115.0` Release 全量构建 + PCK 导入与独立 PCK 校验**：
   - `.\scripts\build.ps1 -TargetVersion v115.0 -Configuration Release`：**`0` 警告 `0` 错误**
   - 导出 `build\v115.0\STS2_Things.pck`（`705,831,872` bytes，`SHA256 EA7FA2AE8281960DED282B4D8252EA0513CBD8F46D5C320999A800DA7AA7A53F`）
   - `verify_pck.gd`：**`STS2_Things PCK runtime asset contract: PASS`**（验证全部 `_bg_00_a`/`_bg_01_a`/`_fg_a` 在独立挂载 PCK 内 `PackedScene` 加载通过）
   - `verify_project.py --pck`：**`STS2_Things source audit: PASS`**
   - `SavedProperty` 契约：**`PASS (48 types)`**；Harmony 目标探针：**`PASS (3.3.0.0)`**
2. **`v111.1` Release 共享 PCK 构建与 Harmony 校验**：
   - `.\scripts\build.ps1 -TargetVersion v111.1 -Configuration Release -ReusePck build\v115.0\STS2_Things.pck`：**`0` 警告 `0` 错误**，`STS2_Things source audit: PASS`，**`Harmony target probe: PASS (3.3.0.0)`**
3. **双版本原生 Godot `test-snapping-jaxtree.ps1` 回归**：
   - **`v115.0`**：**`ThingsSnappingJaxtree action regression: PASS (180 checks)`**（退出码 `0`，零异常 stderr）
   - **`v111.1`**：**`ThingsSnappingJaxtree action regression: PASS (171 checks)`**（退出码 `0`，实机 `SubViewport` 多画幅 PNG + 24 帧循环捕捉同步通过）
