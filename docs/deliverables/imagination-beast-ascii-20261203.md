# 想象之兽（`ThingsImaginationBeast`）纯字符形态 · 精修重制成品、设计与衍生物全量交付

> 交付日期：2026-12-03（精修重制终版） | 目标版本：`v114.0`（同步通过 `v111.1` 双版本编译验证） | **后续独立满画幅世界升级（2026-12-04）**：[`imagination-beast-worlds-20261204.md`](imagination-beast-worlds-20261204.md) | 规范归档：[`docs/deliverables/`](.) | 媒体目录：[`docs/previews/`](../previews/)

---

## 一、成品总览（Finished Artifacts）

### 1. 主舞台成品定格（`1280×720` · 来自 `1920×1080` 原生渲染）

![想象之兽纯字符形态主舞台定格](../previews/imagination-beast-ascii-hero.png)

- **光雕塑暗靛 ANSI BBS 哥特大教堂**：彻底重制走廊与 3 号星盘彩窗，消除暗沉死黑与高频噪点（`ascii_corridor.png` 亮度提升至 `mean_luma = 30.2/255`），鲸体与背景图底对比清晰锐利。
- **官方 `BackBufferCopy` 层级隔离 CRT 玻璃罩**：在实机战斗中严格挂载于 `ZIndex = -2`（包裹背景 `-10`、生物 `-10` 与战斗特效 `-9`，完全位于 `NCombatUi = 0` 之下），柔和 Trinitron 曲面（`k = 0.046`）与 5-tap 磷光辉光仅作用于舞台，玩家血条、手牌与鼠标热区零畸变零裁切。
- **彻底去除伪 UI / 程序员梗贴纸**：移除旧版顶栏遥测框、`[01]..[04]` 编号条及 4 组中二伪弹窗盒，回归纯粹雕塑感 ANSI 字符艺术与星盘几何语言。
- 原生定格文件：[`imagination-beast-ascii-hero.png`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-hero.png)

### 2. 全八阶段关键动作与手牌定格总表

![想象之兽纯字符八阶段定格总览](../previews/imagination-beast-ascii-stages-sheet.png)

- 总览图文件：[`imagination-beast-ascii-stages-sheet.png`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-stages-sheet.png)

| 阶段 | 说明 | 源文件位置 |
| :--- | :--- | :--- |
| `[WAVE]` 形态切入 | 统一步进编译波（`24.0 / 0.34` 波前对齐）由鲸体向外席卷 + 柔和 Trinitron CRT 拉起，无泛白过曝 | [`ascii_full_wave.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_wave.png) |
| `[IDLE]` 主舞台待机 | 光雕塑 ANSI 大教堂 + 精确锚定 `(0.6253, 0.2267)` 3 号空心星盘窗 + 雕塑感三环星盘光环与腹侧 `▁▂▃▄▅▆▇█` 谐波柱 | [`ascii_full_hero.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_hero.png) |
| `[PULSE]` `ASCII_PULSE_MOVE` | 实时追踪嘴部原点与 `spine_chest` 骨骼的高密双载波月牙声波（`p = 0.14` 迅速同步命中，移除多余 `DebuffIntent` 回归纯净双段打击）+ 纯角标目标锁定（无伪横幅盒） | [`ascii_full_pulse.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_pulse.png) |
| `[COMPILE]` `SYNTAX_COMPILE_MOVE` | 严格位于鲸体背后（相对 `ZIndex = -1`）的八角星盘编译阵 + 前景悬浮符文柱（`ZIndex = 4`），零遮挡鲸面与零伪进度条 | [`ascii_full_compile.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_compile.png) |
| `[HURT]` 受击反馈 | 纯 CP437 字符 RGB 扫描撕裂带 + `degauss_pulse` CRT 径向彩虹消磁冲击波（无 `SEGFAULT // 0xDEAD` 梗文字） | [`ascii_full_hurt.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_hurt.png) |
| `[VACUUM]` 溢流前摇 | 5 点曲线对数螺旋吸扯细丝汇聚咽喉 `[ ◎ ]` 奇点（无黑圆遮挡与伪 `[ INHALE :: CRIT ]` 弹窗） | [`ascii_full_vacuum.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_vacuum.png) |
| `[CANNON]` `TERMINAL_OVERFLOW_MOVE` | `Phase1End = 0.28f` 在 `0.77s` 命中点精准爆裂的多层 ANSI 谐振光炮 + 透视八角星门 + 强震屏与 CRT 消磁脉冲（支持联机多目标同步落点） | [`ascii_full_cannon.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_full_cannon.png) |
| `[CARDS]` `ThingsAsciiEncoded` | 整手实时字符化：最左牌 `[首位 ×2]` 全部正数值与费用翻倍（费用上限 `3`），其余手牌 `[其余 ÷2]` 正数值减半（下限 `1`，费用不变）；Consolas + CJK 清晰回退无豆腐字，出牌即时顺延晋升 | [`ascii_cards_shift_and_err.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-card-preview/ascii_cards_shift_and_err.png) |

---

## 二、动画 GIF 渲染（Animated GIF Previews）

### 1. 纯字符形态战斗全流程 GIF（97 帧 · 12 FPS · `720×439`）

![想象之兽纯字符形态全流程 GIF](../previews/imagination-beast-ascii-showcase.gif)

- 预览文件：[`imagination-beast-ascii-showcase.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-showcase.gif)（`11,773,245` 字节，较旧版 26.1 MB 体积压缩 **55%**，标题与帧计数零碰撞）

### 2. 主体近景特写 GIF（64 帧 · 12 FPS · `576×356`）

![想象之兽纯字符主体特写 GIF](../previews/imagination-beast-ascii-closeup.gif)

- 预览文件：[`imagination-beast-ascii-closeup.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-closeup.gif)（`6,315,047` 字节，较旧版 16.1 MB 压缩 **61%**）

### 3. 整手实时缩放（`[首位 ×2]` / `[其余 ÷2]`）手牌动画 GIF（48 帧 · 14 FPS · `880×418`）

![ThingsAsciiEncoded 整手实时缩放动画 GIF](../previews/imagination-beast-ascii-cards.gif)

- 预览文件：[`imagination-beast-ascii-cards.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-cards.gif)（`422,877` 字节；48 帧实时 Godot 渲染，连续展示 `痛击+ [首位 ×2]`（`3 费 / 20 伤 / 6 易伤`）→ 出牌后 `剑柄打击` 即时递补 `[首位 ×2]`（`2 费 / 18 伤 / 抽 2`）→ `打击` 递补（`2 费 / 12 伤`），右侧手牌同步 `[其余 ÷2]` 减半且费用不变、原版绿增/红减数字高亮精确生效）
- 配套定格参考：[`ascii_cards_hero.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-card-preview/ascii_cards_hero.png) / [`ascii_cards_shift_and_err.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-card-preview/ascii_cards_shift_and_err.png)
- GIF 编码后解码回读 6 格审计拼板（覆盖前 3 个字符形态 GIF）：[`ascii_gif_decoded_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_gif_decoded_audit.png)

### 4. 七形态动态乱码退格打字 Boss 铭牌 GIF（117 帧 · 12 FPS · `600×430`）

![想象之兽动态乱码退格打字铭牌 GIF](../previews/imagination-beast-nameplate-morph.gif)

- 预览文件：[`imagination-beast-nameplate-morph.gif`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-nameplate-morph.gif)（`11,587,634` 字节；常驻悬浮于 `600/600` 血条正上方、零遮挡能力栏，完整展示 `想象之兽` → 乱码扭曲 → 逐字退格清空 → 逐字打出新乱码 → 解码锁定 `字符之兽` / `星夜之兽` / `极繁之兽` 等 7 形态名称并循环回切）
- 铭牌 GIF 解码回读 6 格审计拼板：[`nameplate_gif_decoded_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/nameplate-preview/nameplate_gif_decoded_audit.png)

---

## 三、设计思路与架构精修（Design & Implementation）

### 1. 精修重制解决的核心问题

1. **修复 CRT 全屏层级的 P0 阻断缺陷**：旧版 `CanvasLayer` 覆写会扭曲整个战斗 UI 与卡牌命中区域，且缺少空着色器兜底。本次对照原版 `NRadialBlurVfx : BackBufferCopy` 架构，重构 [`NAsciiTheatreStage.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiTheatreStage.cs) 中的 `NAsciiCrtScreenOverlay`，采用 `TopLevel = true`、`CopyMode = Viewport`、`ZAsRelative = false`、`ZIndex = -2`（独立离屏探针无 `Ui` 时自动切换 `ZIndex = 20`），并加入 `degauss_pulse` 径向消磁波统一接口与空材质白屏保护。
2. **修复编译阵与攻击特效 Z 轴穿帮**：将 [`NAsciiBeastTheatreProps.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiBeastTheatreProps.cs) 中的 `NAsciiSyntaxCompileBloomVfx` 挂载为 `bossNode` 子节点相对 `ZIndex = -1`（严格压在鲸体背后），同时将前景符文柱分流至 `CombatVfxContainer` 相对 `ZIndex = 4`，各攻击招式特效置于 `CombatVfxContainer` 相对 `ZIndex = 5..6`（严格高于生物 `-10`、留在 CRT `-2` 内、低于 UI `0`）。
3. **四枚 GLSL 着色器全量重打磨**：
   - [`ascii_crt_screen_postfx.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/vfx/ascii_crt_screen_postfx.gdshader)：引入柔和 Trinitron 桶形曲率（`k = 0.046`）、5-tap 磷光晕光（halation）、单一来源精细扫描线与 `degauss_pulse` 消磁径向色散波，移除旧版跳变回扫条与血条抖动。
   - [`imagination_beast_doodle.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/monsters/imagination_beast_doodle.gdshader)：改为无缝 `local_pos` 神经脉冲波、精确 `10×14` 字符网格 pitch、磷光轮廓边缘提亮，与舞台同步采用 `24.0 / 0.34` 阶梯波前。
   - [`journey_corridor_lighting.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_corridor_lighting.gdshader) 与 [`journey_sky_backdrop.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_sky_backdrop.gdshader)：消除走廊双重扫描线压暗、对齐 `0.4375` 地平线透视、在 `sample_ascii_sky` 中真实接入 `sky_flow_tex` 驱动 3 号星盘涡旋。
4. **全面视觉雕塑感升级与零逐帧分配**：彻底清除 4 组伪 HUD 弹窗框与英文梗文案；为 `NAsciiTheatreStage` 接入 24 FPS 节流重绘与精确 `AsciiRampCols = 10` 逐字符 CP437 绘制；补全 `▁▂▃▄▅▆▇▀▌▐` 纯矢量块字符绘制以驱动鲸腹谐波柱；修复 `UpperHarmonicLeft` 射向方向；消除 `_Draw()` 逐帧临时数组分配。
5. **整手实时字符化机制重制（`[首位 ×2]` / `[其余 ÷2]`）**：彻底重构 [`ThingsAsciiEncoded.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsAsciiEncoded.cs) 与 [`AsciiCardPatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/AsciiCardPatches.cs)：
   - 纯字符形态下，进入形态、每回合开始及回合中任何抽牌/造牌都会即时为手牌中全部可打出牌附上 `ThingsAsciiEncoded`，并按手牌从左至右位置实时同步 `AsciiScaleMode`：最左侧首位牌（`HeadDouble`）所有正动态数值翻倍（`×2`）且能量/星辰费用通过双版本一致的原生钩子 `TryModifyEnergyCostInCombat` / `TryModifyStarCost` 翻倍并封顶 `3`（`0→0, 1→2, 2→3, 3→3, 4→4`，自动触发原版红费高亮）；其余手牌（`TailHalf`）所有正动态数值减半（`Math.Max(1, value / 2)`，防止 0 层幽灵能力或空图标）且费用不变。
   - 伤害、格挡、能力层数经由 `Hook.ModifyDamageInternal`（后乘区前封顶）、`Hook.ModifyBlock`、`Hook.ModifyPowerAmountGiven` 与 `CardModel.UpdateDynamicVarPreview` 同步缩放；其余 `DynamicVar`（抽牌、能量、星辰、次数等）通过 `DirectAsciiEntry(OriginalBase, AppliedDelta)` 无损追踪并保留 `EnchantedValue = OriginalBase`，既原生呈现绿增红减高亮，又确保卡牌升级/降级预览隔离与打出/清除后零残留。
   - [`NAsciiCardOverlay.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiCardOverlay.cs) 同步升级为 `[首位 ×2]` / `[其余 ÷2]`（英文 `[LEFT ×2]` / `[REST ÷2]`），并在 [`NAsciiTheatreStage.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiTheatreStage.cs) 的 `GetMonoFont()` 尾部补充 CJK 回退字体（微软雅黑 / 黑体 / 苹方 / Noto Sans CJK），确保英文/字符保持 Consolas 且中文徽章零豆腐字。
6. **常驻动态乱码打字 Boss 铭牌与原版文案对齐**：新增 [`NImaginationNameplateController.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationNameplateController.cs) 与 [`ImaginationNameplatePatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/ImaginationNameplatePatches.cs)，将 Boss 的 `%NameplateContainer` 精准重定位到 `%HealthBar` 上方（`OffsetTop = -40f..OffsetBottom = -12f`）常驻显示，零遮挡血条与能力栏，以 5 阶段状态机（`Hold → ScrambleOld → BackspaceDelete → TypeNewGlitch → ResolveNewName → Hold`）驱动 `想象之兽 ⇄ 字符之兽 / 星夜之兽 / 极繁之兽` 等 7 形态变名循环；同步完成全部 5 张中英本地化表（`monsters` / `encounters` / `powers` / `afflictions` / `cards`）的 `v0.114.0` 原版风味对齐。

### 2. 核心源码变更清单

| 模块 | 文件路径 | 核心精修内容 |
| :--- | :--- | :--- |
| 离线资产构造 | [`build_ascii_assets.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/build_ascii_assets.py) | 雕塑级 ANSI 大教堂走廊（`mean_luma = 30.2`）、柔羽 3 号玫瑰星盘天空、无缝 `ascii_sky_flow.png` 与透视 `ascii_corridor_flow.png`、高对比 Page 7 图集（`opaque_luma mean = 80.5`，`IoU = 1.000`，`tofu = 0`） |
| CRT 后处理 | [`ascii_crt_screen_postfx.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/vfx/ascii_crt_screen_postfx.gdshader) | Trinitron 曲率 `k = 0.046`、5-tap 磷光辉光、单源扫描线与 `degauss_pulse` 径向消磁波 |
| Boss 着色器 | [`imagination_beast_doodle.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/monsters/imagination_beast_doodle.gdshader) | 无缝 `local_pos` 神经波、`10×14` 字距、磷光剪影轮廓光与 `24.0 / 0.34` 同步波前 |
| 走廊与天空着色器 | [`journey_corridor_lighting.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_corridor_lighting.gdshader) / [`journey_sky_backdrop.gdshader`](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_sky_backdrop.gdshader) | 去重扫描线、精确 `0.4375` 地平线、`sky_flow_tex` 接入 3 号星盘流场 |
| 舞台与 CRT 挂载 | [`NAsciiTheatreStage.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiTheatreStage.cs) | `BackBufferCopy` `ZIndex = -2` 隔离、空着色器保护、去顶栏伪 HUD、`AsciiRampCols = 10`、精确 `(0.6253, 0.2267)` 3 号窗锚点、CJK 回退字体与 24 FPS 节流重绘 |
| Boss 光环与 4 组特效 | [`NAsciiBeastTheatreProps.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiBeastTheatreProps.cs) | 背后/前景分流 Z 轴、`spine_chest` 骨骼追踪、纯几何星盘与腹侧块状谐波柱、清除全部伪弹窗、同步命中光炮（`Phase1End = 0.28f`）与曲线对数螺旋吸扯、零 `_Draw()` 分配 |
| 整手字符缩放与钩子 | [`ThingsAsciiEncoded.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Afflictions/ThingsAsciiEncoded.cs) / [`AsciiCardPatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/AsciiCardPatches.cs) / [`ThingsFlowingScribblesPower.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Powers/ThingsFlowingScribblesPower.cs) | 整手实时 `[首位 ×2]`（费用 `×2` 上限 `3`）与 `[其余 ÷2]`（费用不变、下限 `1`）、无损 `DirectAsciiEntry` 回写、升级预览隔离与回合中抽/造牌自动入列 |
| 手牌渲染层 | [`NAsciiCardOverlay.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NAsciiCardOverlay.cs) | `Visible` 守卫、动态徽章测宽、`[首位 ×2]` / `[其余 ÷2]` 视觉切换、晋升翡翠爆散与确定性 48 帧动画采样 |
| 动态乱码铭牌 | [`NImaginationNameplateController.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NImaginationNameplateController.cs) / [`ImaginationNameplatePatches.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Hooks/ImaginationNameplatePatches.cs) | 仅限想象之兽生效的常驻顶部铭牌、`OffsetTop = -40f..-12f` 零遮挡定位、5 阶段乱码退格打字解析循环与确定性测试推进接口 |
| 形态切换波与招式 | [`NStarryBeastVfx.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NStarryBeastVfx.cs) / [`AsciiImaginationForm.cs`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Monsters/ImaginationForms/AsciiImaginationForm.cs) | `styleMode == 6` 相对 `ZIndex = 5`、入场即时触发整手字符化、移除 `ASCII_PULSE_MOVE` 多余 `DebuffIntent`、4 人联机同步声波与光炮 |
| GIF 与拼板导出 | [`make_ascii_gif.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/make_ascii_gif.py) | 真实 48 帧整手缩放 GIF、117 帧动态铭牌 GIF、防溢出标题截断、体积减半 `ffmpeg` 双遍调色板 GIF 与解码审计拼板 |

---

## 四、衍生物完整视觉展示与清单（Derivatives Showcase）

### 1. Spine 皮肤图集对照与 12 枚切分部件 / 配饰总览

![Spine 皮肤对照、Page 7 图集与 12 枚独立切分部件](../previews/imagination-beast-ascii-derivatives-parts.png)

- 总览图文件：[`imagination-beast-ascii-derivatives-parts.png`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-derivatives-parts.png)

| 衍生物类别 | 产物路径 | 规格与用途说明 |
| :--- | :--- | :--- |
| 运行时 Page 7 皮肤图集 | [`imagination_beast_ascii.png`](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/animations/monsters/imagination_beast/imagination_beast_ascii.png) | `2048×1024 RGBA`，高亮度雕塑字符皮肤（`opaque_luma mean = 80.5`），与原皮 Page 1 位级对齐（Pages 1–6、`parts_meta.json` 与 `.atlas`/`.spatlas`/`.spjson` 零扰动） |
| 原版对比校样图 | [`ascii_skin_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/ascii_skin_audit.png) | `StarryNight` 原版 vs `Ascii` 纯字符皮肤并排轮廓对照 |
| 解剖 6 大主件 | [`torso_mesh.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/torso_mesh.png) (`1316×514`), [`mouth_interior.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/mouth_interior.png) (`377×171`), [`jaw_lower.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/jaw_lower.png) (`540×188`), [`eye_iris.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/eye_iris.png) (`79×77`), [`fin_near.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/fin_near.png) (`427×316`), [`fin_far.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/fin_far.png) (`191×151`) | 全 6 项解剖分件维持原版轮廓 `IoU = 1.000` |
| 丝带与符文印记 6 件 | [`ribbon_cobalt.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/ribbon_cobalt.png) (`520×136`), [`ribbon_gold.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/ribbon_gold.png) (`480×124`), [`ribbon_crimson.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/ribbon_crimson.png) (`420×112`), [`doodle_star_a.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/doodle_star_a.png) (`96×96`), [`doodle_star_b.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/doodle_star_b.png) (`84×84`), [`doodle_crescent.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/parts/doodle_crescent.png) (`88×88`) | 无泥灰底垫柔羽呼气符文带、赛博星盘眼与三款高对比符文印记 |
| 配饰单独对照页 | [`ascii_accessories_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/ascii_accessories_audit.png) | 三色丝带 + 赛博星盘眼 + 三枚印记同屏核验页 |

### 2. 走廊、天空全景、流场贴图（Flow）与 VFX 字符阶梯色板

![走廊天空合成校样、原始贴图、RG 流场图与字符色阶](../previews/imagination-beast-ascii-derivatives-env.png)

- 总览图文件：[`imagination-beast-ascii-derivatives-env.png`](file:///d:/Things/Things-Workspace/STS2_Things/docs/previews/imagination-beast-ascii-derivatives-env.png)

| 衍生物类别 | 产物路径 | 规格与用途说明 |
| :--- | :--- | :--- |
| 走廊 + 天空合成校样 | [`ascii_corridor_sky_composite_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/ascii_corridor_sky_composite_audit.png) | 光雕塑走廊柱廊与 3 号空心星盘拱窗叠合透视审计图 |
| ANSI 建筑走廊贴图 | [`ascii_corridor.png`](file:///d:/Things/Things-Workspace/STS2_Things/images/rooms/imagination_beast/ascii_corridor.png) | `2048×960 RGB`（`mean_luma = 30.2/255`），雕塑感柱廊、壁龛提灯与纯平透视总线地面 |
| ANSI 星空与星盘穹顶 | [`ascii_sky_panorama.png`](file:///d:/Things/Things-Workspace/STS2_Things/images/rooms/imagination_beast/ascii_sky_panorama.png) | `2048×960 RGB`，柔羽极光星幕与精确锚定 3 号拱窗的空心玫瑰星盘 |
| 走廊流场贴图 | [`ascii_corridor_flow.png`](file:///d:/Things/Things-Workspace/STS2_Things/images/rooms/imagination_beast/ascii_corridor_flow.png) | `1024×480 RGBA`，真透视走廊地平线流场与绘制序通道 |
| 天空涡旋流场贴图 | [`ascii_sky_flow.png`](file:///d:/Things/Things-Workspace/STS2_Things/images/rooms/imagination_beast/ascii_sky_flow.png) | `1024×480 RGBA`，无缝径向旋转星盘流场（修复旧版对角接缝并接入着色器） |
| VFX 10 阶字符色带 | [`ascii_glyph_ramp.png`](file:///d:/Things/Things-Workspace/STS2_Things/images/vfx/imagination_beast/ascii/ascii_glyph_ramp.png) / [`ascii_glyph_ramp_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/work/ascii/ascii_glyph_ramp_audit.png) | `320×32 RGBA`（10 格 × `32×32` 逐字映射 `" .:-=+*#%@"`） |

---

## 五、最终验证记录与范围边界

以下检查均在最终一次代码与资产修改后完整通过（覆盖 `v114.0` 全量构建、PCK 打包挂载审计、`v111.1` 双版本编译验证、离线 Godot 离屏探针与解码图像复核；**未启动 Steam 游戏客户端进行实机对局**）：

| 检查项 | 执行脚本 / 范围 | 最终实测结论 |
| :--- | :--- | :--- |
| 离线 ASCII 资源生成与字形核验 | [`build_ascii_assets.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/build_ascii_assets.py) | `ASCII_ALL_ASSETS_BUILD_PASS`；6 部位 `IoU = 1.000`；`tofu = 0`；`corridor mean_luma = 30.2`；`Page 7 opaque_luma = 80.5` |
| `v114.0` 编译、PCK 打包与 Harmony 审计 | [`build.ps1`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/build.ps1)（`-TargetVersion v114.0`） | **0 警告 0 错误**；PCK 运行时资源契约 / FMOD 事件审计 / `SavedProperty` 契约 / Harmony 探针全部 `PASS` |
| `v111.1` 双版本兼容性编译 | `dotnet build -p:Sts2TargetVersion=v111.1` | **0 警告 0 错误** |
| 项目源码与 PCK 静态审计 | [`verify_project.py`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/verify_project.py)（含 `--pck`） | `STS2_Things source audit: PASS` |
| 全七形态动作与机制回归测试 | [`test-imagination-beast.ps1`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/test-imagination-beast.ps1) | `ThingsImaginationBeast action regression: PASS`（覆盖全部 7 种形态、整手字符缩放与费用上限 3、动态称号与 5 阶段铭牌状态机、4 人联机精确缩放与跨切换保护） |
| 5 张本地化表双语审计 | `sts2_localization_audit` | `afflictions` (60) / `monsters` (510) / `powers` (368) / `cards` (120) / `encounters` (102) 全部 `valid: true`（0 缺键、0 多余键、0 格式问题） |
| 舞台与战斗预览渲染 | [`test-imagination-beast.ps1`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/test-imagination-beast.ps1)（`-AsciiPreview`） | `AsciiForm showcase render: PASS`（162 帧 + 7 张 `1920×1080` 关键帧，全部实图目视核验通过） |
| 手牌整手缩放 48 帧动画渲染 | [`test-imagination-beast.ps1`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/test-imagination-beast.ps1)（`-AsciiCardPreview`） | `ThingsAsciiEncoded card VFX showcase render: PASS`（48 帧动画序列 + 2 张高分定格，实图核验零重叠零豆腐字） |
| 动态乱码铭牌 156 帧渲染 | [`test-imagination-beast.ps1`](file:///d:/Things/Things-Workspace/STS2_Things/scripts/test-imagination-beast.ps1)（`-NameplatePreview`） | `ThingsImaginationBeast nameplate morph showcase render: PASS`（156 帧完整捕获 5 阶段乱码退格打字循环与多形态切换） |
| GIF 编码与衍生物展示导出 | [`make_ascii_gif.py`](file:///d:/Things/Things-Workspace/STS2_Things/tools/ImaginationBeastRig/make_ascii_gif.py) | 输出 4 个优化循环 GIF、4 张成品/衍生物展示图与 2 张 6 格解码审计拼板（[`ascii_gif_decoded_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/ascii-preview/ascii_gif_decoded_audit.png)、[`nameplate_gif_decoded_audit.png`](file:///d:/Things/Things-Workspace/STS2_Things/build/imagination-beast-actions/nameplate-preview/nameplate_gif_decoded_audit.png)），经实图复核清晰无重叠 |
