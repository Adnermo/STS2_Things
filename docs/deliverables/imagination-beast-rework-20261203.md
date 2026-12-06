# 想象之兽（`ThingsImaginationBeast`）七形态编舞、状态机与第三章 Boss 平衡精修交付

> 交付日期：2026-12-03（精修重制终版） | 目标版本：`v114.0`（同步通过 `v111.1` 双版本编译验证） | 关联纯字符专项：[`imagination-beast-ascii-20261203.md`](imagination-beast-ascii-20261203.md) | **后续独立世界与 7 态随机开篇升级（2026-12-04）**：[`imagination-beast-worlds-20261204.md`](imagination-beast-worlds-20261204.md) | 媒体目录：[`docs/previews/`](../previews/)

---

## 一、成品总览（Finished Artifacts）

### 1. 七形态全景动作与机制精修总表（`1384×1688` · 源自 `1920×1080` 原生渲染）

![想象之兽七形态与手牌附着全景总表](../previews/imagination-beast-rework-7forms-sheet.png)

- 全景总表文件：[`imagination-beast-rework-7forms-sheet.png`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-rework-7forms-sheet.png)

### 2. 七形态第三章高压 Boss 数值、编舞与 24 路零碰撞音效总表

> **基础生命值（Act 3 High-Pressure Boss）**：`600 HP`（A0–A7） / `640 HP`（A8+）；梦魇（Dread）额外 `+35 HP`（`635 / 675 HP`）。
> **开篇与循环节拍**：开篇固定 3 回合（`StarryNight` T1→T2→T3 将回廊星夜从 `0% → 33% → 66% → 100%` 铺满，T3 尾击落地后切入首轮变身）；此后每种形态均为 3 回合独立循环，尾招落地静默结算后再由内而外切换下一不重复形态。

| 形态 | 招式顺序（3 回合） | Spine 动作 | A0 / A9+ 数值（括号为 Dread 加成） | 专属机制与意图书写 | 唯一双版本验证 FMOD SFX |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **01 · 星夜之兽（开篇）**<br>`starry_night` | T1 `初笔横扫` (`BRUSH_SWEEP_MOVE`)<br>T2 `逆笔重绘` (`REWRITE_SURGE_MOVE`)<br>T3 `星尾拍击` (`STAR_TAIL_SLAM_MOVE`) | `brush_sweep`<br>`rewrite_surge`<br>`tail_slam` | `22 / 26 (+3)` 单击 + 2 张涂鸦附着<br>`24 / 28 (+4)` 格挡 + `+2 / +3` 力量 + 1 涂鸦牌<br>`14 / 16 (+1) ×2` + 铺满 `100%` 后切换 | 开篇 `0%→33%→66%→100%` 渐进重绘；T1 挥笔后铭牌由 `想象之兽` 切入 `星夜之兽` 循环，T3 0.45s 加速满溢后静默停顿再变身 | `obscura_attack`<br>`obscura_buff`<br>`punch_construct_attack_double` |
| **01 · 星夜之兽（循环）**<br>`starry_night` | M1 `星夜鲸吞` (`STARRY_DELUGE_MOVE`)<br>M2 `厚涂叠浪` (`IMPASTO_TIDE_MOVE`)<br>M3 `狂想重稿` (`MANIC_DRAFT_MOVE`) | `starry_deluge`<br>`impasto_tide`<br>`manic_draft` | `34 / 39 (+4)` 重击 + 2/3 涂鸦附着<br>`10 / 11 (+1) ×3` + `18 / 22 (+3)` 格挡<br>`24 / 28 (+4)` 格挡 + `+2 / +2 (+1)` 力量 + 1 涂鸦牌 → 切换 | 唯一「涂鸦」手牌附着（打出随机改写本回合手牌消耗），全 7 形态均可循环复访 | `torch_head_amalgam_beam`<br>`owl_magistrate_attack_dive`<br>`obscura_summon` |
| **02 · 拼贴之兽**<br>`collage` | M1 `剪影裁切` (`SCISSOR_SNIP_MOVE`)<br>M2 `碎纸拼贴` (`SCRAP_PATCHWORK_MOVE`)<br>M3 `错页重装` (`CUTOUT_REBIND_MOVE`) | `twin_cleave`<br>`manic_draft`<br>`brush_sweep` | `13 / 15 (+1) ×2` + 预约 2 拼贴<br>`24 / 28 (+4)` 格挡 + `+1 / +2` 力量 + 1 涂鸦牌 + 2/3 拼贴<br>`30 / 35 (+4)` 单击 + `16 / 20 (+3)` 格挡 → 切换 | 「拼贴」临时改写手牌牌面与费用（排除 `ThingsDoodleCard`），M3 `brush_sweep` 裁切重击命中同步释放纸带潮涌 | `kaiser_crab_left_attack_scissor`<br>`scroll_of_biting_buff`<br>`scroll_of_biting_bite_double` |
| **03 · 立体之兽**<br>`picasso` | M1 `多面重构` (`CUBIST_FACET_MOVE`)<br>M2 `透视裂切` (`PERSPECTIVE_CLEAVE_MOVE`)<br>M3 `棱镜折射` (`PRISM_REFRACT_MOVE`) | `rewrite_surge`<br>`impasto_tide`<br>`starry_deluge` | `24 / 28 (+4)` 格挡 + `+1 / +2` 力量 + 1 涂鸦牌 + 1/2 解构<br>`9 / 10 (+1) ×3`（三段递进裂切）+ 1 解构<br>`31 / 36 (+4)` 重击 + `16 / 20 (+3)` 格挡 → 切换 | 「解构」将手牌拆为卡图半片 + 描述半片；形态切换时未拼合残片安全还原至弃牌堆（死亡仍返手牌），并清除克隆孤儿碎片 | `infested_prisms_buff`<br>`infested_prisms_attack_spin`<br>`infested_prisms_attack` |
| **04 · 水墨之兽**<br>`inkwash` | M1 `泼墨挥毫` (`INK_CALLIGRAPHY_MOVE`)<br>M2 `飞瀑泼墨` (`WATERFALL_INK_MOVE`)<br>M3 `留白云岚` (`CLOUD_BLANK_MOVE`) | `brush_sweep`<br>`starry_deluge`<br>`manic_draft` | `28 / 32 (+3)` 重墨单击（高潮节拍 `beat=1`）+ 2 留白<br>`34 / 39 (+4)` 飞瀑重击 + `16 / 20 (+3)` 格挡 + 2/3 留白<br>`26 / 30 (+4)` 格挡 + `+2 / +2` 力量 + 1 涂鸦牌 → 切换 | 「留白」洗去攻防牌副效果保留纯伤/纯甲；拉高单段压迫感避免水墨回合偏软 | `vantom_inky_lance`<br>`waterfall_giant_eruption`<br>`soul_fysh_intangible` |
| **05 · 千禧之兽**<br>`aero` | M1 `水光三漪` (`AQUA_RIPPLE_MOVE`)<br>M2 `玻璃极光` (`GLASS_AURORA_MOVE`)<br>M3 `虹泡涌潮` (`BUBBLE_CASCADE_MOVE`) | `impasto_tide`<br>`rewrite_surge`<br>`starry_deluge` | `9 / 10 (+1) ×3`（三段递进水刃）+ 赋予「纯净」（复访改为 `3 / 4 (+1)` 活力）<br>`28 / 32 (+4)` 格挡 + `+1 / +2` 力量 + 1 涂鸦牌<br>`31 / 36 (+4)` 重击 + `18 / 22 (+4)` 格挡 → 切换 | 「纯净」令自身倒计时类能力每回合自动多减 2 层（总减 3）；复访不再偷加格挡，以 `VigorPower` 保证 `BuffIntent` 100% 诚实 | `soul_fysh_wave`<br>`defect_glass_channel`<br>`defect_frost_channel` |
| **06 · 极繁之兽**<br>`maximalist` | M1 `鎏金奇珍` (`GILDED_MENAGERIE_MOVE`)<br>M2 `百宝叠藏` (`WUNDERKAMMER_HOARD_MOVE`)<br>M3 `万花终幕` (`KALEIDOSCOPE_FINALE_MOVE`) | `tail_slam`<br>`manic_draft`<br>`starry_deluge` | 入场即获 `ThingsMaximalismPower(1)`<br>M1 `11 / 12 (+1) ×2` + 精准 `Plating 3/4, Thorns 2/3, Regen 3/4, Artifact 1`<br>M2 `14 / 16 (+3)` 格挡（享极繁增幅）+ `+1/+2` 力量、`Blur 1`、`Vigor 4/5` + 1 涂鸦牌<br>M3 `24 / 28 (+4)` 重击 + `12 / 14 (+3)` 格挡（极繁 + 活力峰值）→ 离场蒸馏 | 方案 1（局部峰值 + 离场蒸馏）：修复 4 人联机 `Plating/Regen/Artifact` 膨胀 7× Bug；移除死代码 `RitualPower`；离场单拍同步溶解并蒸馏 `+1/+2` 永久力量 | `regent_sovereign_blade`<br>`regent_forge`<br>`regent_guiding_star` |
| **07 · 字符之兽**<br>`ascii` | M1 `字符脉冲` (`ASCII_PULSE_MOVE`)<br>M2 `语法编译` (`SYNTAX_COMPILE_MOVE`)<br>M3 `终端溢出` (`TERMINAL_OVERFLOW_MOVE`) | `twin_cleave`<br>`rewrite_surge`<br>`starry_deluge` | `13 / 15 (+1) ×2`（纯净双段脉冲，移除多余 `DebuffIntent`）<br>`24 / 28 (+3)` 格挡 + `+1 / +2` 力量 + 1 涂鸦牌<br>`31 / 36 (+4)` 同步谐振光炮 + `16 / 20 (+3)` 格挡 → 切换 | 「整手字符化」实时覆盖手牌中所有可打出牌：最左牌所有正数值与费用 `×2`（费用上限 `3`），其余手牌正数值 `÷2`（下限 `1`，费用不变）；回合中抽牌/生成牌即时入列并随出牌实时重算，全面支持 4 人联机多目标特效 | `defect_lightning_evoke`<br>`defect_plasma_channel`<br>`defect_hyperbeam` |

---

## 二、动画 GIF 渲染（Animated GIF Previews）

### 1. 七形态重制编舞与动作高光集锦 GIF（142 帧 · 12 FPS · `720×439`）

![想象之兽七形态精修高光集锦 GIF](../previews/imagination-beast-rework-7forms.gif)

- 预览文件：[`imagination-beast-rework-7forms.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-rework-7forms.gif)（`15,927,098` 字节，连续呈现星夜开篇 T3 → 拼贴 → 立体主义 → 水墨 → 千禧梦核 → 极繁主义 → 纯字符完整 7 形态变身与招牌招式）
- GIF 解码回读 8 格审计拼板：[`rework_7forms_gif_decoded_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/rework_7forms_gif_decoded_audit.png)

### 2. 七形态动态乱码退格打字铭牌 GIF（117 帧 · 12 FPS · `600×430`）

![想象之兽动态乱码退格打字铭牌 GIF](../previews/imagination-beast-nameplate-morph.gif)

- 预览文件：[`imagination-beast-nameplate-morph.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-nameplate-morph.gif)（`11,587,634` 字节；常驻显示于 `%HealthBar` 正上方零遮挡能力栏，实时演示 `想象之兽` 变乱码 → 逐字退格清空 → 逐字键入新乱码 → 解码锁定对应形态名并持续在 `想象之兽 ⇄ 风格之兽` 间循环）
- 铭牌解码回读 6 格审计拼板：[`nameplate_gif_decoded_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/nameplate-preview/nameplate_gif_decoded_audit.png)

### 3. 纯字符形态专项动效 GIF（详见专项报告）

- 战斗全流程：[`imagination-beast-ascii-showcase.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-showcase.gif)（97 帧 · 12 FPS · `720×439`，`11,773,245` 字节）
- 主体特写：[`imagination-beast-ascii-closeup.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-closeup.gif)（64 帧 · 12 FPS · `576×356`，`6,315,047` 字节）
- 整手实时缩放（`[首位 ×2]` / `[其余 ÷2]`）48 帧手牌动画：[`imagination-beast-ascii-cards.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-cards.gif)（48 帧 · 14 FPS · `880×418`，`422,877` 字节）

---

## 三、核心设计、状态机与 P0–P2 缺陷精修清单（Design & Fixes）

### 1. 全面落地 R1 / R2 / R3 设计决议

1. **R1（编舞差异化、24 路零碰撞音效与防抢跑切换）**：
   - 为 7 种形态全部 24 个招式（含开篇 3 招 + 循环 21 招）分配互不重复且同时存在于 `v114.0` 与 `v111.1` 原版音频库中的 FMOD SFX，杜绝跨形态复用串味。
   - 对齐所有尾招（共 8 处）的命中/施法后静默停顿（`settle` wait），彻底杜绝「特效刚出或尚未打中就开始径向变身」的抢跑感；加速开篇 T3 `66% → 100%` 铺满淡入至 `0.45s`，让满溢冲击与首次变身衔接干脆利落。
   - 修复多处视觉节拍错位：`Picasso` / `InkWash` / `Aero` 终结光束改为施法点（`0.42s`）同步 `isFinaleCannon: true`；`Collage` `CUTOUT_REBIND_MOVE` 改为命中点（`0.56s`）同步 `isFinaleCannon: false`；`Picasso` `PlayPerspectiveCleaveVfx` 与 `Aero` `PlayAquaSlashVfx(int? explicitBeat)` 升级为 3 段递进节拍（`0 / 1 / 2`）；`InkWash` `INK_CALLIGRAPHY_MOVE` 显式走 `beat: 1` 重墨高潮节拍；移除 `Maximalist` 重复叠放的 `PlaySonicWaveVfx(5)` 与 `Ascii` 入场重复的 `PlaySyntaxCompileBloomVfx()`。
2. **R2（第三章高压 Boss 9–12 回合数值收敛）**：
   - 将 Boss 血量校准至 `600 / 640 HP`（Dread `635 / 675`），避免 10+ 力量失控膨胀：所有带多段打击或强手牌干扰的形态（`Collage` / `Picasso` / `Aero` / `Ascii`）力量增益收敛至 `+1 / +2`，纯防御蓄力尾招（星夜 `ManicDraft` / 水墨 `CloudBlank`）保持 `+2 / +2`，开篇 `RewriteSurge` 保持 `+2 / +3` 确立第三章压迫感；提升水墨单段伤害至 `28/32` 与 `34/39`，并同步补强各形态防御节奏。
3. **R3（唯一手牌附着互斥、极繁主义方案 1 与全形态可复访）**：
   - **修复 4 人联机极繁主义 7× 数值爆炸 P0 缺陷**：原版 `PowerCmd.Apply` 在多人模式下会对部分敌方 Buff 自动乘以联机倍率，导致 4 人局 `Plating` / `Regen` 膨胀至 7× / 5.2×、`Artifact` 暴增至 +3。本次在 [`MaximalistImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs) 中新增 `ApplyExactHoardPowerAsync`（精确增量后用 `SetAmount(desired, silent: true)` 锁定目标层数），并通过 4 人联机回归测试锁死精准层数。
   - **修复极繁主义离场 3 秒卡死与白嫖力量缺陷**：将 8 次串行 `PowerCmd.Remove`（导致变身途中约 3.0s 停顿）重构为单拍同步溶解（~0.2s），同时将蒸馏力量 `HoardDistillStrength`（`+1 / +2`）守卫在 `removed.Count > 0` 内；入场立即赋予 `ThingsMaximalismPower(1)` 令 M1 即刻呈现极繁峰值；移除死代码 `RitualPower` 并将 `HoardBlur` 收敛至 `1`。
   - **修复跨形态切换的涂鸦惩罚丢失与解构卡漏洞**：在 [`ThingsFlowingScribblesPower.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsFlowingScribblesPower.cs) 中以 `_pendingDoodlePenaltyByPlayer` 暂存玩家回合末留手的 `ThingsDoodleCard` 惩罚，在形态切换后自动路由到新形态（如星夜→纯字符改附加字符化、星夜→极繁改加格挡）；形态切出立体主义时未拼合的 `ThingsDeconstructed` 残片改回退至**弃牌堆**（`toHand: false`，防止免费白嫖瞬时手牌复原，仅 Boss 阵亡时保留 `toHand: true`）；`ClearStyleAfflictionsInCombatAsync` 新增清扫被玩家复制出的孤儿 `ThingsDeconstructed` 碎片；路由器异常回退路径补齐 `ClearStyleAfflictionsSyncOnFallback`；[`ThingsCollaged.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsCollaged.cs) 的 `CanAfflict` 排除 `ThingsDoodleCard`。
   - **修复千禧梦核复访「偷加格挡」虚假意图**：已持有 `ThingsPurityPower` 时再次进入 `AquaRipple` 改为获得 `VigorPower`（`3 / 4`，Dread `+1`），确保 `BuffIntent` 在首访与复访时均 100% 诚实。

### 2. 纯字符整手实时缩放与七形态常驻动态乱码铭牌

1. **纯字符「整手字符化」实时缩放重制（[`ThingsAsciiEncoded.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsAsciiEncoded.cs) / [`AsciiCardPatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/AsciiCardPatches.cs)）**：
   - 在纯字符形态下，进入形态、每回合开始及回合中任何抽牌/造牌都会自动为手牌中全部可打出牌附上 `ThingsAsciiEncoded`，并按手牌从左至右位置实时同步缩放：
     - **最左侧牌（`[首位 ×2]` / `HeadDouble`）**：所有正动态数值翻倍（`×2`），能量与星辰费用通过原版双版本一致的 `TryModifyEnergyCostInCombat` / `TryModifyStarCost` 翻倍并上限 `3`（`0→0, 1→2, 2→3, 3→3, 4→4`，原版费用球自动标红）。
     - **其余手牌（`[其余 ÷2]` / `TailHalf`）**：所有正动态数值减半（`Math.Max(1, value / 2)`，避免产生 0 层幽灵能力或空图标），费用不变。
   - 通过 `DirectAsciiEntry(OriginalBase, AppliedDelta)` 无损追踪保留 `EnchantedValue = OriginalBase`，使原版牌面自动对翻倍数值标绿、减半数值标红；同步隔离卡牌升级/降级预览克隆，清除/打出后无任何数值残留；`ASCII_PULSE_MOVE` 移除多余 `DebuffIntent` 回归纯净双段脉冲。
2. **七形态动态名称与常驻乱码退格打字铭牌（[`NImaginationNameplateController.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationNameplateController.cs) / [`ImaginationNameplatePatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/ImaginationNameplatePatches.cs)）**：
   - 覆写 `ThingsImaginationBeast.Title` 并配置全 7 形态中英称号：`想象之兽`（开篇 0% 空白）→ `星夜之兽` / `拼贴之兽` / `立体之兽` / `水墨之兽` / `千禧之兽` / `极繁之兽` / `字符之兽`（英文 `Beast of Imagination` → `Beast of Starry Night` / `Beast of Collage` / `Beast of Cubism` / `Beast of Ink Wash` / `Beast of Aero` / `Beast of Maximalism` / `Beast of ASCII`）。
   - 仅对 `ThingsImaginationBeast` 将 `NCreatureStateDisplay` 的 `%NameplateContainer` 常驻显示并精准上移至 `%HealthBar` 正上方（`OffsetTop = -40f, OffsetBottom = -12f`），彻底避开底部 `%PowerContainer` 能力栏与鲸体主体。
   - 内置 5 阶段确定性状态机（`Hold` → `ScrambleOld 0.44s` → `BackspaceDelete 0.38s` → `TypeNewGlitch 0.40s` → `ResolveNewName 0.50s` → `Hold`），在形态内持续循环 `想象之兽 ⇄ 对应风格之兽`，一旦切换形态立即中断并无缝转码为新形态名。

### 3. 全量文本资产原版 STS2（`v0.114.0`）风格对齐

- 全面对照原版 `v0.114.0` 中文与英文语料，统一重写并清理想象之兽相关的全部 5 张本地化表与代码兜底文案：
  - [`localization/zhs/monsters.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/monsters.json) / [`localization/eng/monsters.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/monsters.json)：补齐 7 项 `.formName.*` 称号，24 个招式标题按原版四字/精炼风格统一校准。
  - [`localization/zhs/encounters.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/encounters.json) / [`localization/eng/encounters.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/encounters.json)：遭遇名称与胜败文本对齐原版格式与标点习惯。
  - [`localization/zhs/powers.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/powers.json) / [`localization/eng/powers.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/powers.json)：清理中英文混排多余空格，统一 `[blue]` / `[gold]` 富文本标签与 1–2 句原版简练表述（含「流淌涂鸦」「纯净」「极繁主义」）。
  - [`localization/zhs/afflictions.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/afflictions.json) / [`localization/eng/afflictions.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/afflictions.json) 与 [`ThingsBlankSpace.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsBlankSpace.cs)：全面更新涂鸦 / 拼贴 / 解构 / 留白 / 字符化（含 `.badge.head` / `.badge.tail`）双语文案，修复「造成{Damage}点伤害。」/「获得{Block}点格挡。」中的冗余空格，并保持纯 `RichTextLabel` 覆盖层无非法标签。
  - [`localization/zhs/cards.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/zhs/cards.json) / [`localization/eng/cards.json`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/localization/eng/cards.json)：对齐「潦草涂鸦」原版状态牌风格与全部 7 形态回合末惩罚说明。

---

## 四、衍生物、修改文件与回归验证矩阵（Derivatives & Verification）

### 1. 源码与工具修改清单

| 类别 | 文件路径 | 核心变更 |
| :--- | :--- | :--- |
| 主体状态机与星夜形态 | [`ThingsImaginationBeast.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ThingsImaginationBeast.cs) | `600 / 640 HP` 基准、动态 `Title` 覆写与 7 形态称号通知、6 路唯一星夜 SFX、T3 `0.45s` 满溢、尾招静默停顿与 `ResolveAllAliveTargetNodes` 联机多目标支持 |
| 6 大变身形态 | [`CollageImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/CollageImaginationForm.cs) / [`PicassoImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/PicassoImaginationForm.cs) / [`InkWashImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/InkWashImaginationForm.cs) / [`AeroImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs) / [`MaximalistImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs) / [`AsciiImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/AsciiImaginationForm.cs) | 18 路零碰撞 SFX、Act 3 数值校准、极繁 4 人联机精确缩放与单拍同步溶解蒸馏、Aero 复访 Vigor、ASCII 入场即时整手字符化与纯净双段脉冲 |
| 整手字符缩放与附着互斥 | [`ThingsAsciiEncoded.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsAsciiEncoded.cs) / [`AsciiCardPatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/AsciiCardPatches.cs) / [`ThingsFlowingScribblesPower.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsFlowingScribblesPower.cs) / [`ThingsCollaged.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsCollaged.cs) / [`ThingsBlankSpace.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsBlankSpace.cs) | 整手实时 `[首位 ×2]`（费用上限 3）/ `[其余 ÷2]` 缩放与无损晋升、跨切换涂鸦惩罚暂存路由、解构切换退弃牌堆、孤儿克隆碎片清扫与涂鸦牌免拼贴 |
| 常驻乱码打字铭牌与舞台 | [`NImaginationNameplateController.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationNameplateController.cs) / [`ImaginationNameplatePatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/ImaginationNameplatePatches.cs) / [`NAsciiCardOverlay.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiCardOverlay.cs) / [`NPicassoBeastTheatreProps.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NPicassoBeastTheatreProps.cs) / [`NAeroBeastTheatreProps.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAeroBeastTheatreProps.cs) | 常驻血条上方 5 阶段乱码退格打字铭牌、`[首位 ×2]` / `[其余 ÷2]` 无豆腐中文徽章、三段连斩递进视觉节拍（`0 / 1 / 2`） |
| 回归测试与离线展示探针 | [`ImaginationBeastActionRegression.cs`](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/ImaginationBeastActionRegression.cs) / [`CaveGodProbeNode.cs`](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/CaveGodProbeNode.cs) / [`test-imagination-beast.ps1`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/test-imagination-beast.ps1) | 新增整手字符缩放、中回合抽牌入列、费用上限 3、无损晋升与预览隔离、7 形态动态称号与 5 阶段铭牌状态机硬断言，新增 `-NameplatePreview` 156 帧离屏渲染通道 |
| 七形态与铭牌 GIF 工具 | [`make_rework_gif.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/make_rework_gif.py) / [`make_ascii_gif.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/make_ascii_gif.py) | 自动合成 7 形态高光 GIF、8 格全景总表、117 帧铭牌乱码打字 GIF、48 帧手牌缩放 GIF 与全部解码回读审计拼板 |

### 2. 离线渲染衍生物目录（`STS2_Things/build/imagination-beast-actions/`）

- `preview/`（星夜 247 帧 + 3 张 `1920×1080` 关键帧）
- `collage-preview/`（拼贴 186 帧 + 4 张 `1920×1080` 关键帧）
- `picasso-preview/`（立体主义 195 帧 + 4 张 `1920×1080` 关键帧）
- `inkwash-preview/`（水墨 195 帧 + 4 张 `1920×1080` 关键帧）
- `aero-preview/`（千禧梦核 195 帧 + 4 张 `1920×1080` 关键帧）
- `maximalist-preview/`（极繁主义 195 帧 + 6 张 `1920×1080` 关键帧）
- `ascii-preview/`（纯字符 162 帧 + 7 张 `1920×1080` 关键帧）、`ascii-card-preview/`（48 帧整手缩放动画 + 2 张高分定格）与 `nameplate-preview/`（156 帧动态乱码铭牌动画 + 解码拼板）

### 3. 最终验证结论与边界说明

以下检查均在最终一次代码与资源修改后全部通过（**验证范围：离线 `v114.0` 构建与 PCK 审计、`v111.1` 双版本编译、5 张本地化表双语审计、静态资源审计、离线 Godot 全七形态回归测试与离屏视觉渲染复核；未启动 Steam 游戏客户端进行实机联机游玩**）：

| 检查项 | 执行命令 / 脚本 | 实测结果 |
| :--- | :--- | :--- |
| `v114.0` 全量构建、PCK 打包与 Harmony/FMOD 审计 | `build.ps1 -TargetVersion v114.0` | **0 警告 0 错误**；FMOD / PCK / `SavedProperty` / Harmony 全部 `PASS` |
| `v111.1` 双版本兼容性编译 | `dotnet build -p:Sts2TargetVersion=v111.1` | **0 警告 0 错误** |
| 全七形态动作、整手缩放、动态铭牌与联机回归测试 | `test-imagination-beast.ps1 -TargetVersion v114.0` | `ThingsImaginationBeast action regression: PASS` |
| 5 张本地化表原版一致性审计 | `sts2_localization_audit` | `afflictions` (60) / `monsters` (510) / `powers` (368) / `cards` (120) / `encounters` (102) **5/5 全部 `valid: true`**（0 缺失、0 多余、0 告警） |
| 全七形态 + 手牌 48 帧 + 动态铭牌 156 帧离屏 Godot 渲染 | `-RenderPreview` / `-CollagePreview` / `-PicassoPreview` / `-InkWashPreview` / `-AeroPreview` / `-MaximalistPreview` / `-AsciiPreview` / `-AsciiCardPreview` / `-NameplatePreview` | **9/9 全部 `PASS`**，关键定格与解码 GIF 拼板经实图目视核验无误 |
| 项目源码与 PCK 静态完整性审计 | `verify_project.py --pck STS2_Things/build/v114.0/STS2_Things.pck` | `STS2_Things source audit: PASS` |
