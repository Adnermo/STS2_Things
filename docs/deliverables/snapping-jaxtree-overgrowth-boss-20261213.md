# 第一幕「繁茂丛林」单体 Boss《闪光贾克斯树》交付文档（V24 沉稳古木 ＋ T4 直插地面与地底四藤独立穿刺版）

- **交付日期**：`2026-12-13`（V24 T4 非三叉戟四藤独立破土更新：`2026-12-14`）
- **所属章节与定位**：Act 1A **繁茂丛林（`Overgrowth`）** 单体 Boss（与 `OriginFogmog` 始源雾菇、`ScaleBeetle` 放缩巨甲虫组成原版密林生物升级 Boss 三巨头）
- **核心 ID**：`ThingsSnappingJaxtree` / `ThingsSnappingJaxtreeBossEncounter` / `ThingsRipeJaxfruitPower` / `ThingsSnappingJaxtreeDominion`
- **构建与版本边界**：保持 `v3.2.3`，**100% 零 `#if`** 跨 `v115.0` / `v111.1` 双版本内容层，未触碰 Steam `mods/`、`dist/` 或无关文件。

---

## 1. 成品（Finished Artifacts）：V24 T4 直线插地钻行与玩家下方 4 根独立倒刺藤错落穿刺 ＋ 全剪辑沉稳树姿

1. **T4（`OVERDRIVE_SLAM_MOVE` / `attack_heavy_slam` `1.70s`）全流程重构为「主藤直插泥土 → 地裂潜行涌动 → 玩家脚底 4 根独立带刺赤藤错落破土」（[`extract_parts.py`](../../tools/SnappingJaxtreeRig/extract_parts.py)、[`rigdef.py`](../../tools/SnappingJaxtreeRig/rigdef.py)、[`rigkit.py`](../../tools/SnappingJaxtreeRig/rigkit.py)、[`anims.py`](../../tools/SnappingJaxtreeRig/anims.py)、[`ThingsSnappingJaxtree.cs`](../../STS2_Things/Monsters/ThingsSnappingJaxtree.cs)）**：
   - **主藤垂直打桩入土 ＋ Spine 4.2 硬件地平线裁切（`0.00s..0.48s`）**：保留 V22 沉稳古木锚定（`trunk_base = 0`、`trunk_mid <= 1.45°`、`trunk_upper <= 1.95°`、`bough_left_tip <= 1.85°`）与 T1「巨藤砸地」（`attack_vine` `1.35s` @ `0.62s`）原样手感；T4 `giant_vine` 过顶弯折并精确对齐右侧泥地坑点 `ENTRY_PT`（`Spine (-524, +32)`，与古树前根留足净空），远端尖矛调至 `-90°` 垂直向下直插地缝（`vine_burrow` 事件 `@ 0.48s`），并发 `waterfall_giant_attack_stomp` 重闷踩地音效、`ScreenShake(Weak, Short)` 与前/后分裂入土坑口（`entry_crater_back/front`）＋ 聚焦翻飞碎土石块（`entry_debris`），并通过 [`rigkit.py`](../../tools/SnappingJaxtreeRig/rigkit.py) 扩展 Spine 4.2 `"type": "clipping"` 硬件遮罩 `entry_clip` 严密锁定仅在 `0.36..1.38s` 于地表 `y=548`（Spine `+28`）生效，彻底裁除地下埋入藤身、绝不穿出地面或波及待机姿态；
   - **地底潜行地裂波涌 ＋ 玩家下方 4 根彼此独立的错落破土刺藤（`0.48s..1.70s`，`hit @ 0.82s`，彻底消除三叉戟/共坑对称造型）**：`burrow_trail`（4 骨递进隆起波 `burrow_0..3` `right → left`）沿草地表面裂开翻涌至 `1P` 足底 `EMERGE_PT`（`Spine (-800, +40)`），随后从**分散横跨 `cx-58 / cx-22 / cx+18 / cx+58` 且前后纵深交错（`cy-8 / cy+10 / cy-4 / cy+6`）的各自独立紧凑土缝**中分别窜出 **4 根独立带刺赤藤**（3 根定制倒刺矛藤形态 + 1 根绯红萼片主矛，均经 CIE-Lab 锁定古树绿褐皮色与绯红 sap 脉络：`emerge_vine_{1..4}` ＋ 加色红液流光 `emerge_sap_{1..4}`，按前后排分别挂入 `emerge_back_clip` (`y <= 534`) 与 `emerge_front_clip` (`y <= 548`) 硬件裁切遮罩，并配独立前后排土缝唇边 `emerge_slit_{back,front}_{b,f}` ＋ 碎石喷泉 `emerge_debris`），按 `0.700s / 0.725s / 0.750s / 0.775s` 错拍撕裂破土并在 `0.805s..0.855s` 错落冲顶穿刺后独立回缩入土、随后右侧垂直拔出主藤归位至 `idle_loop`；
   - **图鉴自足预览 ＋ 实机 `NCombatRoom` 1P–4P／死灵术士（Osty `-150px` 偏移）夹心分层联动（[`NThingsJaxtreeVisuals.cs`](../../STS2_Things/Visuals/NThingsJaxtreeVisuals.cs)、[`NThingsJaxtreeSubterraneanAmbushVfx.cs`](../../STS2_Things/Visuals/NThingsJaxtreeSubterraneanAmbushVfx.cs)、[`snapping_jaxtree.tscn`](../../scenes/creature_visuals/snapping_jaxtree.tscn)）**：在图鉴及离屏动画预览中（`NCombatRoom.Instance == null`）直接完整演绎内置 Spine `1P` 钻地突刺；在实战 `NCombatRoom` 中由 [`NThingsJaxtreeVisuals`](../../STS2_Things/Visuals/NThingsJaxtreeVisuals.cs) 静默隐藏骨骼自带左侧潜行/突刺槽位并由 [`NThingsJaxtreeSubterraneanAmbushVfx`](../../STS2_Things/Visuals/NThingsJaxtreeSubterraneanAmbushVfx.cs) **直接复用图集 `snapping_jaxtree.png` 切片区域**，按每位存活受击目标真实脚底 `NCreature.GetBottomOfHitbox()` 生成从右侧入土点放射蔓延的潜行裂痕与双层独立破土夹心（后排土缝 `emerge_slit_back_*`＋`emerge_vine_{1,3}` 挂载 `BackCombatVfxContainer` 置于角色身后，前排土缝 `emerge_slit_front_*`＋`emerge_vine_{2,4}`＋`emerge_debris` 挂载 `CombatVfxContainer` 置于身前，前后各自按 `BackClip` / `FrontClip` 齐地干净裁切），同步触发 `vine_shambler_chomp`＋`heavy_attack.mp3`＋`vfx_rock_shatter`＋`ScreenShake(Strong, Normal)`，全面覆盖单人、死灵术士＋奥斯蒂左偏站位及 `2P–4P` 联机。

![V24 T4 直线插地→地裂左涌→玩家下方 4 根独立带刺赤藤错落破土→回缩拔出全八拍分镜审计](../previews/snapping-jaxtree-20261213/v23_t4_subterranean_storyboard.png)

![1920x1080 实机 NCombatRoom 四联构图与 HUD 安全区审计（T2 结实下坠 / T3 真空吸果 / T3 喉部吞咽与藤蔓充能 / T4 直线插地与 1P 下方四藤独立穿刺）](../previews/snapping-jaxtree-20261213/jaxtree_overgrowth_preview.png)

![V22 1:1 藤条抽打弯曲与地裂命中八拍特写审计（平滑 C2 曲线与饱满远端颈宽，无折角与捏扁）](../previews/snapping-jaxtree-20261213/v22_vine_closeup_8panel.png)

![V22 连续级联传力八拍全场审计条（T1 甩鞭砸地、HUD 安全线 y=118 校验与稳重树冠）](../previews/snapping-jaxtree-20261213/vine_curve_fast_audit.png)

![待机曲线 vs T1 过顶卷钩蓄力 vs T1 石板重砸与碎石冲击三联审计](../previews/snapping-jaxtree-20261213/jaxtree_sketch_overlay_audit.png)

![T1 足前砸地（含 1P 足前地裂冲击波与飞石）、T2 结实下压、T3 果实受击摆动与死亡枯木瘫塌四联审计](../previews/snapping-jaxtree-20261213/jaxtree_volley_hurt_audit.png)

---

## 2. 设计（Design & Specs）：分件切分、硬件遮罩与双态协作

- **状态机与数值不变**：维持 4 回合周期与 `monsters.json` / `intentgraph.json` 命名（「赤藤崩砸 / Sap-Surge Slam」，T4 `OverdriveSlamDamage = 20 / 24` 保留全员受击与正常状态重置），仅将 T4 动画时长从 `1.55s` 拓展至 `1.70s`（`0.48s` 插地埋入 + `0.82s` 下方突刺伤害命中），清晰保留钻地潜行的蓄势读招节奏。
- **V16 枯萎果实与虹吸通道复用**：保留 4 阶段渐进干瘪分件 `fruit_{1..4}_{wilt,dry}` 与 `12 fps` `ss_f0..ss_f5` 绯红虹吸流束。

![吸果枯萎六拍高清分镜审计（深吸挺枝 → 抽吸上扯 → 干瘪峰值与上干吞咽 → 中干吞咽与巨藤充能 → 枯壳脱落 → 充能归位）](../previews/snapping-jaxtree-20261213/jaxtree_crush_storyboard_audit.png)

![1:1 四拍枝头吸果枯萎与侧藤平滑粗颈特写审计](../previews/snapping-jaxtree-20261213/jaxtree_vine_joint_zoom.png)

![原版密林怪物同框光影与画风对比审计](../previews/snapping-jaxtree-20261213/jaxtree_vanilla_lineup_audit.png)

---

## 3. 衍生物（Derivatives & Intermediate Assets）与 Spine 4.2 校验

- **骨架与图集规模**：**`82`** 根骨骼（含 `burrow_0..3`、`entry_crater_b`、`entry_debris_b`、`emerge_root`、`emerge_slit_back_pos`、`emerge_slit_front_pos`、`emerge_debris_b` 与 4 组 3 节独立突刺藤骨链 `ev{1..4}_{0..2}`）、**`52`** 槽位（含 `entry_clip` / `emerge_back_clip` / `emerge_front_clip` 硬件 `clipping` 槽与前后排独立破土土缝层）、**`67`** 枚手绘分件、`4096×2048` 图集、**`6,769`** 顶点、**`10,362`** 三角面、**`16`** 条剪辑、**`6`** 个 C# 事件（含 `vine_burrow`）。
- **Spine 4.2 网格零折叠验证**：`spine42_tool.py validate --samples 48` **`16/16 [OK]`、`flips = 0`**、`min_sy >= 0.72`（`emerge_slit_back_pos`）、全剪辑最小三角形质量 **`min_tri >= 0.57`**（`attack_heavy_slam` **`dur=1.70s min_sy=0.72 min_area=0.52 flips=0 min_tri=0.57 [OK]`**、`attack_vine` `0.62`、`crush_absorb` `0.77`、`fruit_bloom` `0.81`、`hurt*` `0.82` / `min_area = 1.00`、`idle*` `0.82..0.84`）。

![V24 全 67 手绘分件 Spine 图板（含 4 根彼此独立倒刺绯红矛藤、前后排独立破土裂缝、潜行地裂条及聚焦碎土喷发）](../previews/snapping-jaxtree-20261213/jaxtree_spine_parts.png)

---

## 4. 动画渲染 GIF（实时待机节奏 ＋ 25fps 全 4 回合循环展示）

![三态待机 1:1 实时节奏循环对照（常态 4.8s / 结实 4.8s / 充能 3.8s，共 162 帧）](../previews/snapping-jaxtree-20261213/jaxtree_idles_realtime.gif)

![闪光贾克斯树 V24 密林实景 4 回合全循环 25fps 展示动图（含 T4 直线插地、地裂涌动与 1P 下方 4 根独立带刺赤藤错落破土，222 帧 @ 40ms/帧 640x360）](../previews/snapping-jaxtree-20261213/jaxtree_showcase.gif)

![GIF 222 帧 25fps 实解码 24 帧完整性校验条](../previews/snapping-jaxtree-20261213/jaxtree_gif_decoded_audit.png)

---

## 5. 数值设计与确定性 4 回合状态机

| 项目 | A0 / 常规 | A8 (`ToughEnemies`) | A9 (`DeadlyEnemies`) | 恐惧 (`Dread`) / 多人缩放 |
| --- | --- | --- | --- | --- |
| **初始生命** | `225` | `240` | `240` | 恐惧 `+20 HP`（`245 / 260`）；原版多人血量缩放 |
| **T1 · 巨藤砸地 (`VINE_SWEEP_MOVE`)** | `12` 伤 + `1` 脆弱 | `12` 伤 + `1` 脆弱 | `14` 伤 + `1` 脆弱 | 沉身蓄力→HUD 线下平滑过顶弧线→近端领坠甩鞭砸中 `1P` 足前地裂坑（`0.620s`），`0ms` 并发 `ScreenShake(Strong, Short)` + `vfx_rock_shatter` + `vfx_attack_blunt` (`heavy_attack.mp3`) + `lagavulin_matriarch_slam` |
| **T2 · 丰硕结实 (`FRUIT_BLOOM_MOVE`)** | **仅增益自身意图** | **仅增益自身意图** | **仅增益自身意图** | 古木微沉回弹，获得**不可震落**的「硕果累累」 |
| **T3 · 吸果枯萎 (`CRUSH_ABSORB_MOVE`)** | **治疗 + 增益意图**：回 `24` 血 + `+3` 永久力量 | 回 `30` 血 + `+3` 永久力量 | 回 `30` 血 + `+4` 永久力量 | **多人治疗量按玩家人数等比缩放**；主干稳重微膨胀吞咽而四果震颤抽干萎缩并脱落枯壳 |
| **T4 · 赤藤崩砸 (`OVERDRIVE_SLAM_MOVE`)** | `20` 基础重击（首轮含力量 **`23`**） | `20`（首轮 **`23`**） | `24`（首轮 **`28`**） | `1.70s` 全演出：主藤过顶垂直对准→`0.48s` 直线插入右侧泥坑（`waterfall_giant_attack_stomp`）→潜行地裂波涌左→`0.82s` 于每位目标脚底各自独立土缝错落窜出 4 根带刺绯红矛藤上下穿刺（`vine_shambler_chomp`＋`heavy_attack.mp3`＋`vfx_rock_shatter`＋`ScreenShake(Strong, Normal)`）→清洁缩回归位 |
| **恐惧支配 (`ThingsSnappingJaxtreeDominion`)** | — | — | — | 第 2 回合敌人行动开始时，所有非次级敌人回复 `6` 生命并获得 `1` 点力量 |

---

## 6. 代码改动与验证清单

### 修改与维护文件
- **原画提取、硬件遮罩与 V24 动画**：[`extract_parts.py`](../../tools/SnappingJaxtreeRig/extract_parts.py)（基于 [`v24_thorn_spears_src.png`](../../source_assets/monsters/snapping_jaxtree/v24_thorn_spears_src.png) 生成 4 根独立带刺绯红矛藤及 CIE-Lab 树体同色锁色、前后排独立破土裂缝、潜行地裂条与聚焦碎土石喷发）、[`rigdef.py`](../../tools/SnappingJaxtreeRig/rigdef.py)（`CLIPS` / `NULL_ATTACHMENT_AT_SETUP`、`82` 骨与 `52` 槽顺序）、[`rigkit.py`](../../tools/SnappingJaxtreeRig/rigkit.py)（支持 Spine 4.2 `"type": "clipping"` 槽构建与跳过图集加载）、[`anims.py`](../../tools/SnappingJaxtreeRig/anims.py)（V24 `attack_heavy_slam` `1.70s` 垂直插地 `@0.48s`→`burrow_0..3` 地裂涌动→`0.700..0.855s` 4 根独立带刺藤错拍破土与独立回缩归位）
- **运行时骨骼与多目标夹心特效**：`STS2_Things/animations/monsters/snapping_jaxtree/snapping_jaxtree.{spjson,spatlas,atlas,png,_skel_data.tres}`、[`NThingsJaxtreeVisuals.cs`](../../STS2_Things/Visuals/NThingsJaxtreeVisuals.cs)、[`NThingsJaxtreeSubterraneanAmbushVfx.cs`](../../STS2_Things/Visuals/NThingsJaxtreeSubterraneanAmbushVfx.cs)、[`snapping_jaxtree.tscn`](../../scenes/creature_visuals/snapping_jaxtree.tscn)、[`ThingsSnappingJaxtree.cs`](../../STS2_Things/Monsters/ThingsSnappingJaxtree.cs)
- **回归脚本扩展**：[`SnappingJaxtreeActionRegression.cs`](../../tools/CaveGodProbe/SnappingJaxtreeActionRegression.cs)

### 验收结果
- **Spine 4.2 网格与静态检查**：`spine42_tool.py validate --samples 48` **`16/16 [OK]`、`flips = 0`**、`min_sy >= 0.72`、`min_tri >= 0.57`（`attack_heavy_slam min_tri = 0.57`、`idle* min_tri = 0.82..0.84`）；`verify_project.py --pck STS2_Things/build/v115.0/STS2_Things.pck` **`STS2_Things source audit: PASS`**；`sts2_localization_audit`（`monsters` `563` 键 / `intentgraph` `446` 键 / `powers` `468` 键）**`3/3 valid=true, issue_count=0`**。
- **双版本构建与共享 PCK**：
  - `v115.0` Release 全链路构建与 PCK 导出：`STS2_Things/build/v115.0/STS2_Things.dll`（`7922176` bytes, `SHA256 A63ACA3B391BFE7C3CF406B70CA5312BD12DAA9391387A172E8A88F62EAC7018`，`0` 警告 `0` 错误）、共享 `STS2_Things/build/v115.0/STS2_Things.pck`（`696035724` bytes, `SHA256 64328ABA819A07DCD5C0392FF5EF92AD62FAB9A40CFD0617FB89249045C2B538`），`STS2_Things PCK runtime asset contract: PASS`、`Source Audit PASS`、`FMOD Audit PASS`、`Merchant bargain presence: PASS`、`SavedProperty (48 types) PASS`、`Harmony target probe: PASS (3.2.3.0)`。
  - `v111.1` Release `-ReusePck` 全链路构建：`STS2_Things/build/v111.1/STS2_Things.dll`（`7872000` bytes, `SHA256 CBDA6A128593F29CB8D63ABE3DEDF5560F6BEF4E0961EFFD85A95BD4A5063BA`）+ 复用同份共享 `STS2_Things.pck`（`0` 警告 `0` 错误，`Source Audit PASS`、`FMOD Audit PASS`、`Merchant bargain presence: PASS`、`SavedProperty (48 types) PASS`、`Harmony target probe: PASS (3.2.3.0)`）。
- **双版本原生无头回归探针**：
  - `scripts/test-snapping-jaxtree.ps1 -TargetVersion v115.0`：**`PASS (152 checks)`**（`0` 错误）
  - `scripts/test-snapping-jaxtree.ps1 -TargetVersion v111.1`：**`PASS (152 checks)`**（`0` 错误）
