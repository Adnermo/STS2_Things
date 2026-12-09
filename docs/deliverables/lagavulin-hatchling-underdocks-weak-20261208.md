# 第一幕暗港弱怪《乐加维林幼体（Lagavulin Hatchling）》全链路制作交付（V4 原创四瓣卵壳版）

> 日期：2026-12-08 · 模组版本：保持 `3.0.5`（未改版本号、未覆盖 Steam `mods/`、未重打 `dist/`）

---

## 一、成品（Finished Artifacts）

为第一幕 B 线 **暗港（`Underdocks`）** 新增填补弱怪池空缺的原生风格衍生怪 **《乐加维林幼体 / Lagavulin Hatchling》**（`ThingsLagavulinHatchling` / 遭遇 `ThingsLagavulinHatchlingWeak`）。按用户「**壳可以不用完全照搬一代乐嘉**」的最新反馈，V4 彻底摆脱一代乐加维林的弹头/`X` 印/尾鳍模板，改为 **原创幼体四瓣钙化卵壳（4-Lobe Brood Shell）**——直接承袭 STS2 原版 **乐加维林族母（`LagavulinMatriarch`）** 标志性的圆润骨白分瓣甲壳（`bod` / `brood1`）与瓣间金琥珀生长骨缝，完整保留 100% 无线哑光水粉画风、无脸纯黑空腔、深藏壳内的暗褐肋纹与南瓜橙管状节肢/锯齿平钳；并同步完成 22 骨 Spine 4.2 骨骼与 16 支 60Hz 动画重制、双版本 PCK 导出与 125/125 原生探针回归。

### 1. V4 原创四瓣壳形态、备选概念对比与家族尺度审图

- **采用方案（Concept A · 原创四瓣卵壳 `4-Lobe Brood Shell`）**：由前左右双颅瓣（带天然中裂额沟）+ 背顶卵瓣 + 后侧尾瓣 4 块圆润青骨白钙化壳瓣熔接而成，瓣缝间嵌有天然金琥珀生长纹（在 T3 `怯壳蜕劲` 时整条骨缝由内向外点燃脉冲），壳沿点缀暗港海青湿气包浆与细密微孔；彻底摒弃 STS1 照搬壳与任何卡通黑线/萌眼。
- **同步归档备选（Concept B · 三板波浪兜帽蛹壳 `Hooded Chrysalis`）**：一并完成无绿边 RGBA 抠图并列于对照板中段；若后续偏好更前倾的兜帽轮廓，可 1 轮直接切骨替换。
- **幼体比例**：场景缩放 `0.27×`，休眠缩壳 **`~122 px`** 贴地、苏醒展开 **`~168 px`**（约为 STS2 `LagavulinMatriarch` `540 px` 的 `31%`，显著小于 STS1 成年体 `~260 px`），自然落位在暗港弱怪池体积段。

![V4 原创四瓣壳实态、备选方案对比与家族血统尺度对照](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_lineage_and_scale.png)

### 2. 六联实景光影与无线哑光水粉净度审图（`sts2-monster-art` v4）

![乐加维林幼体 V4 原创四瓣卵壳六联审图](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_v4_art_audit.jpg)

### 3. 核心源码与运行产物清单

| 模块 | 文件路径 | 说明 |
| --- | --- | --- |
| 怪物模型 | [`STS2_Things/Monsters/ThingsLagavulinHatchling.cs`](../../STS2_Things/Monsters/ThingsLagavulinHatchling.cs) | 42–46 (A8: 46–50) HP、`NSleepingVfx`、`sleep_loop / wake_up / molting_idle_loop` 状态动画机与 4 招确定性循环 |
| 遭遇模型 | [`STS2_Things/Encounters/ThingsLagavulinHatchlingWeak.cs`](../../STS2_Things/Encounters/ThingsLagavulinHatchlingWeak.cs) | `RoomType.Monster` + `IsWeak = true`，接入 `Underdocks` 弱怪池 |
| 专属能力 ×3 | [`ThingsJuvenileSleepPower.cs`](../../STS2_Things/Powers/ThingsJuvenileSleepPower.cs) / [`ThingsJuvenileSiphonPower.cs`](../../STS2_Things/Powers/ThingsJuvenileSiphonPower.cs) / [`ThingsShellMoltingPower.cs`](../../STS2_Things/Powers/ThingsShellMoltingPower.cs) | 幼体沉睡（破甲惊醒晕 1 回合 / 2 回合自然醒不晕）、微弱虹吸（单图标 `-1` 临时力敏、人工制品洁净拦截与净化退还）、壳内蓄劲（破盾即时打断，否则下回合 `+2/+3` 永久力量） |
| 骨骼与场景 | [`scenes/creature_visuals/lagavulin_hatchling.tscn`](../../scenes/creature_visuals/lagavulin_hatchling.tscn) / [`STS2_Things/animations/monsters/lagavulin_hatchling/`](../../STS2_Things/animations/monsters/lagavulin_hatchling/) | V4 22 骨 / 22 槽 Spine 4.2（`scale = 0.27`，`lagavulin_hatchling.{png,atlas,spatlas,spjson,_skel_data.tres}`），含 `%SleepVfxPos` |
| 能力图标 ×3 | [`images/powers/things_{juvenile_sleep,juvenile_siphon,shell_molting}_power{,_packed}.png`](../../images/powers/) + [`power_atlas.sprites/`](../../images/atlases/power_atlas.sprites/) | 256×256 + 64×64 纯透明 `#505050` 贴纸外框矢量图标 |
| 配置与接入 | [`MonsterContentPatches.cs`](../../STS2_Things/Hooks/MonsterContentPatches.cs) / [`EncounterSelectionPolicy.cs`](../../STS2_Things/Hooks/EncounterSelectionPolicy.cs) / [`ThingsModConfig.cs`](../../STS2_Things/Config/ThingsModConfig.cs) / [`ThingsSettingsCatalog.cs`](../../STS2_Things/Config/ThingsSettingsCatalog.cs) | `EncounterLagavulinHatchlingWeak{Enabled,WeightPercent,StatPercent}` 全量接入 |
| 本地化与意图图 | `localization/{zhs,eng}/{monsters,encounters,powers,intentgraph}.json` + [`STS2_Things/intentgraph.json`](../../STS2_Things/intentgraph.json) | 完整双语招式/遭遇/能力/A0·A8·A9 意图图注记 |
| 原生探针 | [`LagavulinHatchlingActionRegression.cs`](../../tools/CaveGodProbe/LagavulinHatchlingActionRegression.cs) + [`scripts/test-lagavulin-hatchling.ps1`](../../scripts/test-lagavulin-hatchling.ps1) | 9 套 125 项实机断言（单人/多人/A8/A9/Spine/Artifact/Cleanse） |

---

## 二、设计（Design & Specs）

### 1. 机制与初始卡组博弈状态机

| 阶段 / 招式 | 英文 ID | 意图 | 数值（A0 / A8 / A9） | 与初始卡组的博弈设计 |
| --- | --- | --- | --- | --- |
| **开场沉睡** | `SLEEP_MOVE` | 睡眠 | 生命 `42–46 / 46–50`，开场 **多层护甲 `6 / 7`** + **幼体沉睡 `2`** | 单张 `打击 (6)` 无法打穿 6 盾唤醒；玩家可选择 **直接交爆发打穿（赚 1 回合击晕抢节奏）**，或 **白嫖 1–2 回合拍能力/调牌序**，但自然苏醒不击晕 |
| **苏醒 T1 · 昏沉钳击** | `DROWSY_PINCH_MOVE` | 单攻 + 减益 | **`8 / 8 / 9`** 伤 + **微弱虹吸 `1`**（下回合玩家 `-1` 临时力敏） | 精确兑现设定；单图标 Debuff 使 1 层人工制品洁净拦截不送白嫖属性 |
| **苏醒 T2 · 试探轻夹** | `TIMID_SNIP_MOVE` | 单攻 | **`5 / 5 / 6`** 纯伤 | 玩家正处 `-1` 临时敏捷期，初始 `防御` 仅提供 `4` 格挡——恰好卡住 **1 点血/费抉择断点**（卖 1 血打输出 vs 多交 1 费防满） |
| **苏醒 T3 · 怯壳蜕劲** | `SHELL_RETREAT_MOVE` | 防御 + 增益 | **`10 / 12 / 12`** 格挡 + **壳内蓄劲（`+2 / +2 / +3` 永久力量）** | 玩家刚从 `-1` 临时力敏恢复，**0 伤空档期** 迫使玩家把火力打穿 10 盾（2 张 `打击 = 12` 刚够破盾打断）以取消永久加力，伴随四瓣间熔金骨缝发光提示 |
| **苏醒 T4 · 双螯乱抓** | `FRANTIC_CLAW_MOVE` | 连击 | **`4×2 / 4×2 / 5×2`**（若 T3 未破盾则飙升至 **`6×2 / 8×2`**） | 检验 T3 破盾决策的奖惩兑现，随后循环回到 `DROWSY_PINCH_MOVE` |

### 2. V5 补图精修与迪士尼 12 原则 + 240Hz 弹簧动力学口径

- **彻底无线条哑光水粉 + 10 处遮挡区无痕贴图补齐**（沿用 V4.5 全量补图）：补回 `shell_dome` 右后下腹弧面、360° 光滑重塑 `shell_cave_back` 黑腔左沿与下唇、双钳 `+95 px` 深腔渐隐圆柱上臂、双钳颚球形铰链包覆、以及全 5 条步足无痕加长股骨与圆润膝盖球。
- **240Hz 二阶弹簧随动链（`CHAINS`）+ 无截断 2 骨 IK + 迪士尼 `Curve` 节奏与 2D 弧线**：
  - **240Hz 二阶物理随动**：在 `rigdef.py` 启用 `shell_inertia`（`shell_root` 重壳惯性滞后与阻尼回摆）与 `claw_l/r_whip`（双钳前臂→钳颚 240Hz 鞭打拖尾），通过 `spring_mix` 按片段塑形，休眠与死亡终态自动归零。
  - **解锁 2 骨 IK + C² 连续缩壳过渡**：将 `motion.py` `solve_2bone` 关节上限由 `±48°` 解锁至 `±78° / ±104°`，配合 T3 宽站位与 C² 连续混合 `_blend_tuck_to_ik_leg`，彻底消除 `molting_idle_loop` / `shell_tuck` 前三足截断穿地及 `attack_double` 后足 `+21.2°` 突跳。
  - **真地面支点撑起 + 2D 大弧线打击 + 2 帧卡肉**：全攻击改用 Hermite `Curve`（`'go3' / 'hit3' / 'stop'` 慢蓄力→3–5 帧鞭抽→2 帧卡肉停顿→重滞后回位）——`wake_up`（`1.45s`）由前足先撑地撬起壳前缘再由后足顶起后瓣（彻底消灭“气球悬浮”）并重踏双夹；`attack_siphon`（`1.28s`）改为上下对咬捕兽夹弧线 + 吸气虹吸；`attack_snip`（`0.98s`）改为上钩俯冲轻夹 + 双拍交替蟹步快退；`attack_double`（`1.36s`）改为高反差下劈 + 低伏反扫上勾斩；`die`（`1.50s`）改为前足先跪、后足滞后 `120 ms` 塌陷的四拍重壳双弹落地与全足向腹内自然蜷收（全 16 支 60Hz 动画 `flips=0`）。

---

## 三、衍生物与中间资产（Derivatives & Intermediate Assets）

### 1. 3 枚配套能力图标（256px / 64px / 32px 实尺寸审图）

![乐加维林幼体三枚配套能力图标](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_power_icons.png)

### 2. V5 Spine 4.2 22 分件切骨、缺失贴图补全与 12 帧极端姿态复检

- 骨骼构建工具链归档于 [`tools/LagavulinHatchlingRig/`](../../tools/LagavulinHatchlingRig/)（`extract_parts.py` / `rigdef.py` / `motion.py` / `anims.py` / `rigkit.py` / `package.py`）。
- 原图与两版概念资产均保留于 `source_assets/monsters/lagavulin_hatchling/`（`lagavulin_hatchling_v4_lobed_rgba.png` 与 `lagavulin_hatchling_v4_hooded_rgba.png`）。

![乐加维林幼体 22 分件切骨与缺失贴图补全总览](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_spine_parts.png)

![V5 12 帧极端姿态 2× 关节零断口与零穿地复检表](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_stress_poses.png)

### 3. 全招式姿态接触表与 `wake_up / die` 12 帧分解条

![乐加维林幼体 V5 全招式接触表](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_contact_sheet.png)

![V5 wake_up 与 die 12 帧分解条](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_wake_die_strip.png)

---

## 四、动画渲染 GIF 与实解码复核

### 1. 多状态连贯演示循环 `.gif`（244 帧 @ 18 FPS，`loop=0`）

展示完整战斗生命周期：`sleep_loop`（非对称缓慢吸气呼吸）→ `hurt_sleeping`（沉闷双弹震壳）→ `wake_up`（前足撑地撬壳→后足顶起威慑→重踏双夹）→ `idle_loop`（非对称呼吸 + 0 滑步 IK 蟹足微步）→ `attack_siphon`（上下对咬捕兽夹弧线 + 2 帧卡肉 + 海青紫雾吸气倒吸）→ `attack_snip`（上钩俯冲轻夹 + 双拍蟹步快退）→ `shell_tuck` → `molting_idle_loop`（无截断零穿地低伏护壳 + 四瓣间熔金骨缝蓄压脉动）→ `attack_double`（高空下劈 + 低伏反扫上勾斩）→ `die`（四拍前后足错拍跪塌 + 全 5 足向腹内蜷收 + 重壳双弹落地）。

![乐加维林幼体 V5 全状态循环演示 GIF](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_showcase.gif)

### 2. GIF 实解码 12 帧抽检表

![GIF 实解码 12 帧清晰度核验](../previews/lagavulin-hatchling-20261208/lagavulin_hatchling_gif_decoded_audit.png)

---

## 五、双版本构建与原生探针验证记录

| 检查项 | 结果 | 关键指标 / 校验摘要 |
| --- | --- | --- |
| `verify_project.py --pck`（源码 + V5 PCK 静态合同） | **PASS** | 场景/Spine/图集/配置/双语/意图图零告警 |
| `verify_fmod.py`（FMOD 音效审计） | **PASS** | 全部复用原版 `LagavulinMatriarch` 音效事件，零无效路径 |
| Godot 4.5.1 V5 PCK 导出 + `verify_pck.gd` | **PASS** | V5 仅改动 Spine 资产零 C# 改动（已规避工作区并发未完工的无关 `ThingsImaginationBeast.cs`），`STS2_Things.pck` `687,977,124 bytes` `SHA256 3D138562...`，双版 DLL 沿用零告警 `v114.0 (28493129...)` / `v111.1 (57706095...)` |
| `test-lagavulin-hatchling.ps1 -TargetVersion v114.0` | **PASS** | **9/9 Suites · 125/125 断言全绿**，16 支 V5 Spine 片段原生 GDExtension 步进零错 |
| `test-lagavulin-hatchling.ps1 -TargetVersion v111.1` | **PASS** | **9/9 Suites · 125/125 断言全绿**，双版本行为完全一致 |
