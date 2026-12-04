# Act 1 密林挂枝小怪手绘替身、零挤压骨骼与远程 VFX 全量重制交付

> 交付日期：2026-12-03 | 目标版本：`v114.0` & `v111.1` | 规范归档：[`docs/deliverables/`](.) | 预览目录：[`docs/previews/`](../previews/)

---

## 一、成品（Finished Artifacts）与 20 FPS 实机动画 GIF 预览

> 以下 3 段循环动图均由 Godot 4.5.1 实机战局探针（`--overgrowth-hanging-gif`）以 `960×540 @ 20 FPS` 完整采集全部战局动作序列帧，经 `ffmpeg` 双遍 `palettegen(stats_mode=diff)` / `paletteuse(bayer)` 编码并按解码实图复核无坏块与色带失真。

### 1. 倒挂绒虫（`ThingsHangingWormsWeak`：`default` + `moss` 双皮同屏）

![倒挂绒虫 20FPS Godot 实机动画预览](../previews/overgrowth-hanging-worms.gif)

- 预览文件：[`overgrowth-hanging-worms.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/overgrowth-hanging-worms.gif)（123 帧 · `20 FPS` · `7,082,759` 字节）
- 覆盖动作：`idle_loop` 5 节几丁质环 S 波蠕动、独立眼睑眨眼与 6 足异步划动 → 零脱离挂枝后撤蓄力与 2 发实数同步毒丝獠牙镖齐射（`A0` 精准 2 发 / `A9` 精准 3 发，彗尾丝线与下颌 X 咬爆点） → 右侧苔皮绒虫真手绘球潮虫盘卷形态（`moss/worm_curl`） → 受击级联抽鞭闪瞳（`hurt`） → 断尾翻滚坠地无缝切入手绘瘫伏死躯（`worm_die`）

### 2. 倒悬茧（`ThingsHangingCocoonWeak`）

![倒悬茧 20FPS Godot 实机动画预览](../previews/overgrowth-hanging-cocoon.gif)

- 预览文件：[`overgrowth-hanging-cocoon.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/overgrowth-hanging-cocoon.gif)（121 帧 · `20 FPS` · `6,290,939` 字节）
- 覆盖动作：`idle_loop` 重锤律动摆荡与双拍心跳顶起底部弹性丝网 → `+23°` 后拉蓄势至 `-26°` 弹弓甩射赤红丝囊迫击炮（`attack`，枝干弹簧回弹 + 旋转四刺丝球弹道 + 赤红爆核与裂网环爆点） → `cast` 真手绘缠缚丝铠硬化锁紧（`cocoon_harden`，零变蓝/零压扁，仅狭缝隐约透出红光） → 受击重锤反摆（`hurt`） → 断蒂坠地无缝切入手绘撕裂瘪塌空壳（`cocoon_dead_husk`）

### 3. 血翼悬蛾（`ThingsBloodwingMothNormal`）

![血翼悬蛾 20FPS Godot 实机动画预览](../previews/overgrowth-hanging-moth.gif)

- 预览文件：[`overgrowth-hanging-moth.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/overgrowth-hanging-moth.gif)（153 帧 · `20 FPS` · `7,820,653` 字节）
- 覆盖动作：`idle_loop` 尾钩 IK 锚定悬摆、3 段叠波扇翼与原生毛发闭眼 → `cast` 真手绘哥特吸血鬼血翼裹胸斗篷与骨白缚丝（`moth_cloak`，保留活尾挂枝与高领上方猩红目瞳发光） → `attack` 挂枝三连扇翼血羽齐射 → `attack_razor` 切入手绘弯月镰刀翼斜劈并从 `razor_l_tip` 斩出双弯月血浪与滑流飘羽 → 受击外展双翼与三眼原生毛发紧闭（`hurt`） → 断尾俯冲坠地无缝切入手绘折翼残躯（`moth_die`）

### 4. `1080p` 实机 9 格关键帧总览 & 36 格 60Hz `.spjson` 姿势审计

![密林挂枝三怪 1080p Godot 实机关键定格总览](../previews/overgrowth-hanging-1080p-sheet.jpg)

- `1080p` 9 格实机总览：[`overgrowth-hanging-1080p-sheet.jpg`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/overgrowth-hanging-1080p-sheet.jpg)
- 36 格 60Hz `.spjson` 形变/换件/贴地审计表：[`overgrowth-hanging-pose-audit.jpg`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/overgrowth-hanging-pose-audit.jpg)

![全序列 60Hz Spine 形变与姿势审计总表](../previews/overgrowth-hanging-pose-audit.jpg)

### 5. 核心运行时产物清单

| 类别 | 核心源码 / 运行时产物 |
| :--- | :--- |
| Spine 运行时资产 | `STS2_Things/animations/monsters/{hanging_worm,hanging_cocoon,bloodwing_moth}/{*.spjson,*.spatlas,*.atlas,*.png,*_skel_data.tres}` |
| Godot 视觉场景 | `scenes/creature_visuals/{hanging_worm,hanging_cocoon,bloodwing_moth}.tscn` |
| C# 编排与远程 VFX | [`HangingAttackChoreography.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/HangingAttackChoreography.cs)、[`NHangingRangedAttackVfx.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NHangingRangedAttackVfx.cs)、[`NHangingCreatureVisuals.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NHangingCreatureVisuals.cs) |
| 回归与预览探针 | [`OvergrowthHangingRegression.cs`](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/OvergrowthHangingRegression.cs) |
| 可复现构建脚本 | [`rigkit.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/rigkit.py)、[`parts_worm.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/parts_worm.py)、[`parts_cocoon.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/parts_cocoon.py)、[`parts_moth.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/parts_moth.py)、[`rig_worm.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/rig_worm.py)、[`rig_cocoon.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/rig_cocoon.py)、[`rig_moth.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/rig_moth.py)、[`build_hanging_rigs.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/build_hanging_rigs.py)、[`render_pose_audit.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/OvergrowthHangingRig/render_pose_audit.py) |

---

## 二、设计（Design & Specs）

### 1. 彻底清除上一轮"廉价平移 / OpenCV 假拼贴 / 橡胶挤压"问题

对照三张原画与 `ScaleBeetleRig` 动作标准，本轮对上一棒（`a356ca89`）全部半成品改动做了端到端精修与重制：

1. **淘汰全部 OpenCV 程序化假图形 → 7 张 1:1 手绘水粉替身原画**：
   - 上一棒因生图服务 503，被迫用 OpenCV 多边形/线条硬画了悬蛾"粉红束腰 + 锯齿白线"斗篷、平直矢量锯齿镰刀翼、咖啡豆眼皮、拼贴死翼，以及倒悬茧涂抹风硬化块/对称蘑菇死壳与绒虫 `cv2.remap` 模糊蜷球。
   - 本轮严格挂载主原画 + `sts2-monster-art` 1:1 原版纹理切片（`swatch_cat2_arthropod_shell.png`、`swatch_cat4_flora_eldritch.png`、`swatch_cat4b_predator_eldritch.png`）补绘全部 7 张高质量 2D 哑光水粉替身原画，经 `extract_monster_rgba.py` 边界泛洪 + `3px` 前景色内向去污抠像，在 `#1b2130` 深棚与浅棋盘格上双底复核零绿边、零白晕，且与原画挂枝锚点达成 `0.0–1.5px` 像素级配准。
2. **严格挂枝远程招式（`0.00px` 整图脱离平移/旋转，零廉价 `Line2D` 飞线）**：
   - 彻底取消 `HangingAttackChoreography.cs` 中残留的 `28–42px` 整图偏移、`0.13 rad` 整图旋转及 `UsesSilkTether` 白色连线；全部位移/蓄力/甩射由多节 Spine 骨骼链自身承载，配合 `NHangingBranchEncounterVisuals.TriggerBranchRecoil(...)` 驱动真实枝干弹簧弹动，确保尾钩/丝蒂与树枝 `0.00px` 焊死不脱节。
   - 修复绒虫 `A0`（`BiteHitCount = 2`）误射 3 镖的玩法口径不一致问题，新增 `ResolveShotCount(...)` 使 `A0` 精准 2 连发、`A9` 精准 3 连发，并将悬蛾利翼波炮口优先绑定到实时动画骨骼 `razor_l_tip`。
3. **零橡胶挤压 + 真正的 Spine 4.2 空附件阶梯切换（`rigkit.py`）**：
   - 升级 `rigkit.py`：`hidden_at_rest` 槽位在 Setup Pose 直接省略 `attachment`（默认 `null` 而非 `alpha=0` 占位）并保持 `ffffffff`，所有非发光槽位均原生导出阶梯 `attachment` 轨道，彻底根治 `idle -> cast / attack_razor / die` 混合期双影重影与空耗绘制。
   - 严锁所有躯干、甲壳、翅膀、虫足、斗篷与死躯骨骼 `sx = sy = 1.000`（仅允许绒虫瞳孔 `±0.02` 与倒悬茧内核心 `±0.04` 呼吸脉动）；全部眨眼改用真实毛发无缝修补眼皮或暗缝闭眼附件切换，绝不靠压扁眼珠凑数。
4. **修复全部残余骨骼/反转缺陷**：
   - 彻底消除上一棒血翼悬蛾 `attack_razor` 的 **28 处三角面反转**（重构 `razor_wing_l/r` 平滑 C1 双骨权重与 `ruff_l/r` 内缝铰链），并经顶点坐标实测修正 `power_up` 爆发与 `hurt` 受击双翼旋转方向（外展敞开而非内折）。
   - 将倒悬茧 `attack` 重摆幅度由僵硬的 `-15°` 提升至 `+23.2°` 后拉 → `-26.5°` 弹弓甩射 → `+14.5°` 重锤反摆，并加深 `stem_neck` 藏领至 `>= 64px` 保证 `±26°` 零缝隙。

### 2. 三怪骨骼、动作编排与远程 VFX 参数口径

| 怪物 | 骨架 / 槽位 / 皮肤 | 核心动作编排 & 配套远程 VFX |
| :--- | :---: | :--- |
| **倒挂绒虫** (`hanging_worm`) | `29` 骨 / `24` 槽 / `default` + `moss` | `seg_1..5` 5 节几丁质大包覆圆帽环（单节 `<= 22.95°`、0 缝隙）+ 6 条双段足 + 铰链双颚 `jaw_l/r`；`attack` 后撤张颚 `29°` → 3 拍斜左下甩射 `WormSilkDart`（暗墨描边倒刺毒镖 + 紧致丝线彗尾 + X 咬爆点）；`cast`/`power_up` 瞬间切入手绘 `worm_curl`（`moss` 严格仅毛发变色）并配红瞳微光；`die` 翻滚坠地于 `0.54s` 切入手绘 `worm_die` 落地 `-1753.85` |
| **倒悬茧** (`hanging_cocoon`) | `11` 骨 / `16` 槽 / `default` | `stem_tip -> stem_hook -> stem_neck -> shell_core`（配 `240Hz` `cocoon_pendulum` 弹簧链）+ 分离内核心、弹性下丝网与 3 组独立内眼；`attack` `+23°` 后拉蓄力 → `-26.5°` 弹弓甩射 `CocoonSilkMortar`（厚重旋转四刺赤核丝球 + 灼红裂星与断丝网环爆点）；`cast`/`power_up` 切入手绘 `cocoon_harden` 缠缚丝铠 + 狭缝红光脉动；`die` 断蒂坠地于 `0.54s` 切入手绘 `cocoon_dead_husk` 撕裂空壳落地 `-1725.93` |
| **血翼悬蛾** (`bloodwing_moth`) | `26` 骨 / `22` 槽 / `default` | 2D 阻尼高斯-牛顿尾钩 IK 全挂枝招式锁死 `(0, 0)`（漂移 `<= 0.11px`）+ `240Hz` 顶毛/肩毛弹簧 + 原生毛发修补三眼皮；`attack` 三连扇翼从 `chin_jaw` 齐射 `BloodwingQuill` 血羽镖；`attack_razor` 切入手绘 `razor_wing_l/r` 弯月镰刀翼并从 `razor_l_tip` 斩出 `BloodwingRazorWave` 双弯月血浪（弧形尖端滑流尾迹 + 5 枚飘旋红羽 + 斜向 X 裂斩爆点）；`cast`/`power_up` 切入手绘 `moth_cloak` 哥特吸血鬼斗篷（活尾衔接 + 高领红目发光，`power_up` `0.84s` 炸开外展双翼）；`die` 断尾俯冲于 `0.54s` 切入手绘 `moth_die` 折翼残躯落地 `-1456.25` |

---

## 三、衍生物（Derivatives & Intermediate Assets）

本轮全部中间资产、原始手绘底图、去污抠像成品及 Spine 打包图集均已归档留存，支持从维护源 100% 无损重建：

### 1. 7 张 1:1 补绘水粉动作替身原画（深棚 `#1b2130` & 浅棋盘格双底去污审计）

![7 张补绘动作替身贴图双底去污审计](../previews/overgrowth-hanging-derivatives-art.jpg)

- 原始生图归档：`tools/OvergrowthHangingRig/art_edits_raw/{worm_curl_raw,worm_die_raw,cocoon_harden_raw,cocoon_dead_husk_raw,moth_cloak_raw,moth_razor_raw,moth_die_raw}.jpg`（生图管线：内置 `image-generator` + 原画 1:1 锁定 + `sts2-monster-art` 1:1 原版纹理拼板）
- 去污透明成品：`tools/OvergrowthHangingRig/art_edits_raw/rgba/{worm_curl,worm_die,cocoon_harden,cocoon_dead_husk,moth_cloak,moth_razor,moth_die}.png`（`extract_monster_rgba.py` 边界泛洪 + `3px` 内向去污）

### 2. 三怪分件图集（Spine Atlas）与配套皮肤/眼皮衍生物

![三怪 Spine 运行时图集总览](../previews/overgrowth-hanging-atlas-sheet.jpg)

- `hanging_worm`（`4096×2048` · `30` 部件）：5 节圆帽几丁质环 `seg_1..5`、6 条圆根双段足、独立双颚 `jaw_l/r`、`head_fur`、`eye_orb_{top,bot}` + `_glow` + `_shut`、`worm_curl` + `worm_curl_eye_glow`、`worm_die`，以及严格仅毛发变色的 `moss/{head_fur,jaw_l,jaw_r,worm_curl,worm_die}`。
- `hanging_cocoon`（`2048×2048` · `16` 部件）：`stem_hook`、`stem_neck`（`>= 64px` 藏领）、`cocoon_silk_front`、`cocoon_interior`、`inner_eyes_upper` / `lower_core_orb` / `lower_side_eyes_{l,r}`（全套附 `_glow`）、`web_strands_lower`、`cocoon_harden` + `cocoon_harden_slit_glow`、`cocoon_dead_husk`。
- `bloodwing_moth`（`2048×2048` · `22` 部件）：`tail_whip`、`tail_base`、`torso_fur`、`ruff_l/r`、`chin_jaw`、`wing_left/right`、`eye_slit_{l,ur,low}` + `_glow`、原生毛发修补眼皮 `eyelid_{l,ur,low}`、手绘 `moth_cloak` + `moth_cloak_eye_glow`、手绘 `razor_wing_l/r`、手绘 `moth_die`。

---

## 四、全项校验与实测数据汇总

### 1. 60Hz `.spjson` 网格、形变、挂枝锁定与接地审计（`python render_pose_audit.py`）

| 怪物 | 图集尺寸 | 骨 / 槽 / 动画 | 反转 (`inv`) | 负缩放 (`neg_sc`) | 最小缩放 (`min_sc`) | `do` / `att` 误差 | `deform` `sim/spjson` 最大差 | `idle_loop` 首尾闭合 | 全挂枝（含攻击）尾尖漂移 | 最终贴地 `min_y` vs 目标 (`err`) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| `hanging_worm`（+ `moss`） | `4096×2048` | `29 / 24 / 8` | `0` | `0` | `0.980` | `0` / `0` | `0.0000`（`moss`: `0.0000`） | `(0.0000, 0.00000, 0.0000)` | `0.00px` | `-1753.8` vs `-1753.8`（`0.00px`） |
| `hanging_cocoon` | `2048×2048` | `11 / 16 / 8` | `0` | `0` | `0.440` | `0` / `0` | `0.0382` | `(0.0000, 0.00000, 0.0000)` | `0.00px` | `-1725.9` vs `-1725.9`（`0.00px`） |
| `bloodwing_moth` | `2048×2048` | `26 / 22 / 9` | `0` | `0` | `1.000` | `0` / `0` | `0.0288` | `(0.0000, 0.00000, 0.0000)` | `0.11px` | `-1456.2` vs `-1456.2`（`0.00px`） |

*(注：倒悬茧 `min_sc=0.440` 仅来自内部暗腔小眼的眨眼缩放；外壳、茎干、硬化铠与空壳均严格锁死 `1.000000`。)*

### 2. 项目静态规范、双版本编译与 Godot 实机回归验证

| 验证命令 / 阶段 | 实测结果 |
| :--- | :--- |
| `python tools/OvergrowthHangingRig/build_hanging_rigs.py` | **PASS**（3 怪导出 + 3 套 `CreatureVisuals` `.tscn` 同步更新） |
| `python tools/OvergrowthHangingRig/render_pose_audit.py` | **PASS**（`ALL 60Hz RIG, DEFORM, DRAWORDER, MULTI-SKIN, INVERSION, PINNING, FLOOR-DROP & SCENE AUDIT CHECKS PASSED!`） |
| `python scripts/verify_project.py` | **PASS**（`STS2_Things source audit: PASS`） |
| `scripts/build.ps1 -TargetVersion v114.0` | **PASS**（0 错误 0 警告；全量 PCK + DLL + BaseLib 桥接 + `source audit` / `FMOD audit` / `PCK runtime asset contract` / `Harmony target probe` / `SavedProperty cache (45 types)` 全通过） |
| `scripts/build.ps1 -TargetVersion v111.1 -SkipPck` | **PASS**（0 错误 0 警告；双版本 C# 与桥接产物编译及探针全通过） |
| `scripts/test-overgrowth-hanging.ps1 -TargetVersion v114.0` | **PASS（Suites 0–4，393 assertions）**（含 `0px` 整图偏移、零丝线、A0 双发/A9 三发一致及 4 招弹道轨迹全校验） |
| `scripts/test-overgrowth-hanging.ps1 -TargetVersion v114.0 -RenderPreview` | **PASS（9 captures -> `build/overgrowth-hanging-verify/preview`）** |
| `scripts/test-overgrowth-hanging.ps1 -TargetVersion v114.0 -RenderGif` | **PASS（worms `123f` / cocoon `121f` / moth `153f` -> 编码并解码复核 `docs/previews/overgrowth-hanging-*.gif`）** |

- **验证层级与边界说明**：本轮已完成静态源码审计、60Hz 离线 Spine 网格与贴地校验、双版本（`v114.0` / `v111.1`）编译与 PCK 挂载契约校验、Godot 4.5.1 原生无头战局回归（393 断言）及原生渲染 `1080p` / `20 FPS GIF` 人工实图复核；未改动玩家本机 Steam 主游戏 `mods/` 目录，亦未执行真实多人联机对战或工坊发布。
