# 药水画风与提示词制作规范：去描边 `2×2` 原版板 ＋ `~42°` 原生倾角 ＋ 哑光水粉（`v6` 基准）

> 归档日期：`2026-12-07`  
> 实证基准：官方 `SlayTheSpire2.pck`（`STS2-V111/images/potions/large/*.png` + `potion_atlas` / `potion_outline_atlas`）、`2026-12-03` 13 瓶事件药水 `v6` 还原（[`journey-bar-car-and-switchbox-20261203.md`](deliverables/journey-bar-car-and-switchbox-20261203.md)）、`2026-12-04` 21 瓶旧药水全量重绘（[`potions-vanilla-restyle-20261204.md`](deliverables/potions-vanilla-restyle-20261204.md)）与 4 瓶新增药水（[`potions-new4-20261204.md`](deliverables/potions-new4-20261204.md)）。  
> **覆盖率**：全模组 **38 / 38 瓶（29 / 29 款独立原画）** 最终成品的**真实原文提示词与 `2×2` 原版配板已 100% 归档**。

````carousel
![21 瓶重绘药水与 STS2-V111 原版 256×256 交错对照及 60×60 实机 HUD 栏位](previews/potions_vanilla_restyle_20261204/potions-21-vs-vanilla-v2.png)
<!-- slide -->
![新增 4 瓶药水与 STS2-V111 原版 256×256 深底、#e4e0d8 亮底与 60×60 HUD 对照](previews/potions_new4_20261204/compare_new4_vs_vanilla.png)
<!-- slide -->
![4 款 v6 事件药水基底（覆盖 13 瓶事件药水）vs 原版 256×256 / 亮底 / 60×60 对比](previews/journey_bar_switchbox/potions-v6-vanilla-audit.png)
````

---

## 一、原版 `NPotion` 渲染合同与导出五件套

直接实测官方 `STS2-V111/images/potions/large/*.png`（`256×256` RGBA）与 Godot `NPotion` 可知：**官方大图已预烘焙 `8.0px RGBA(0, 0, 0, 127)` 程序外影，而图集小图（`80×80`）为 100% 无线原画**。因此母版必须**无外描边**，由 [`scripts/build_potion_art.py`](../scripts/build_potion_art.py) 统一导出五件套：

| 产物路径（相对仓库根） | 尺寸 / 格式 | 有效主体范围 | 描边 / 通道规格 |
| :--- | :---: | :---: | :--- |
| `images/potions/large/<slug>.png` | `256×256` RGBA | `max = 232px` | 无线原画下方程序化合成 **`8.0px RGBA(0, 0, 0, 127)`** 外影 |
| `images/potions/<slug>_packed.png` | `80×80` RGBA | `max = 74px` | **100% 无线原画**（`NPotion` 运行时叠加 `(0,0,0,0.502)` 暗影、药水图鉴青边或未解锁剪影） |
| `images/atlases/potion_outline_atlas.sprites/<slug>_outline.png` | `80×80` RGBA | 同上外扩 | 纯白 `(255, 255, 255)` 轮廓遮罩，欧氏距离膨胀 **`2.6px`**（羽化 `1.0px`） |
| `images/atlases/potion_atlas.sprites/<slug>.tres` | `AtlasTexture` | `Rect2(0, 0, 80, 80)` | 指向 `res://images/potions/<slug>_packed.png` |
| `images/atlases/potion_outline_atlas.sprites/<slug>.tres` | `AtlasTexture` | `Rect2(0, 0, 80, 80)` | 指向 `res://images/atlases/potion_outline_atlas.sprites/<slug>_outline.png` |

---

## 二、前五轮（`v1–v5`）失败根因与 `v6` 突破复盘

`2026-12-03` 在制作《星海吧台》与《海上信号楼》事件药水时，`v1–v5` 连续五轮偏离原版，`v6` 一次定位全部根因并随即推广至全模组 25 瓶池药水：

1. **直接喂入带 `8px` 程序黑边的原版大图**：生图模型会把 `RGBA(0,0,0,127)` 外影误当成原画粗轮廓或 3D 边缘光。**解法**：先用 [`scripts/build_vanilla_icon_ref_board.py`](../scripts/build_vanilla_icon_ref_board.py) 泛洪剥除程序黑边，铺在纯平 `#181c22` 上拼成无边框、零文字的 **`2×2` 原版参考板**（`556×556` 或 `1024×1024`）。
2. **提示词误写“柔光/气球气泡” ＋ AI 套 AI 洗图**：`v5` 曾写 `"smooth glowing gradients"` 与 `"soft glowing translucent halo bubbles"`，并把 `v3` AI 图喂回自身叠加，直接滑向手游 3D 油腻光效。**解法**：**只喂纯官方原版 `2×2` 板**，提示词改为**哑光干水粉 + 扁平 2D 实心/双色同心圆气泡**，明确禁止径向白光晕与柔焦烟雾。
3. **竖直/小角度出图后靠 Python 强行旋转**：旧稿仅 `27°–33°`（甚至 `0°` 像罗盘/遗物），后期硬旋到 `42°` 会把瓶内水平液面弯月面一起转歪。**解法**：**原生直出 `~42°` 顺时针倾角**（瓶颈朝右上；实测原版基线 `+36.1°..+46.7°`，`v6` 实测 `+37.1°..+42.9°`），瓶内液面保持**近水平（`3°–12°` 微晃）**，彻底弃用后期旋转。
4. **模型实测记录**：全模组现役 **29/29 款独立药水终版**（21 重绘 + 4 新增 + 4 `v6` 事件基底）均由 **`gpt-image-2.5-sunburst`** 配合去描边 `2×2` 原版板（`1024×1024`, `quality=high`, `/v1/images/edits` 思路）单步直出。若在无该模型时改用内置 `image-generator` / Gemini，仍必须喂同一张**去描边 `2×2` 原版板**并严守 `SHARED_DNA` 禁用柔光气泡与 3D 渐变条款；如实标注实际模型，严禁将密钥或第三方代理地址写入仓库。

---

## 三、五大核心画风铁律（`SHARED_DNA` 拆解）

1. **介质与笔触**：手绘 2D 哑光水粉 / 干笔 UI 图标（**既非** 3D 喷枪 CGI，**也非** 冰冷矢量剪贴画）；每个表面 2–3 阶干脆不透明色面、略带有机手绘边缘；无粗黑漫画线，金属/木塞内部凹槽仅用深一号本地色或暖褐水粉短笔触（如 `blood_potion` 的 `#3d2f23`）。
2. **粉质同色系厚玻璃壁 ＋ 暗灰半透上腔 ＋ 单道斜直高光带**：
   - 玻璃外壁厚实、略带粉笔质感，**着色呼应药液色系**（暖奶桃、冰蓝、浅薄荷、淡玫红、淡薰衣草——**不是**写实透明 3D 塑料管）；
   - 上部空玻璃腔体呈暗半透明（透出 `#181c22` 叠加一层极淡灰雾）；
   - 瓶身正面斜切 **1 道干脆笔直的半透明浅色高光带**。
3. **扁平 2D 气泡（零柔光光晕）**：
   - 气泡必须是**扁平 2D 实心圆或简洁双色同心圆**；烟雾/灰烬/毒雾必须是类似 `ghost_in_a_jar` / `snecko_oil` 的**锐利硬边双色水粉卷带**，严禁模糊雾化或镜头泛光。
4. **短粗敦实比例 ＋ `~25%` 视觉权重超大瓶塞 ＋ `~42°` 原生倾角**：
   - 面向 **`60×60px` HUD 药水栏**：瓶身紧凑短粗、瓶颈厚实、瓶塞占视觉权重约 `25%`；
   - 顺时针倾斜 **`~42°`**（瓶颈朝右上），液体弯月面保持**近水平**（略带亮色上表面弯月 + 较深底部暗面）。
5. **纯平 `#181c22` 隔离 ＋ 单连通主体**：
   - `1:1` 单瓶居中、四边留白充足，底色纯平 `#181c22`（`RGB 24, 28, 34`），零黑/灰外框、零投影、零文字；
   - `build_potion_art.py` 仅保留最大四连通分量——**悬滴（如 `things_slick_oil` / `things_venom_catalyst`）若要保留必须贴近/连着滴嘴**，不得出现孤立碎点。

---

## 四、可直接复制的通用提示词模板

完整纯文本 `SHARED_DNA` 原文见 [`source_assets/potions/SHARED_DNA.txt`](../source_assets/potions/SHARED_DNA.txt)。标准组合方式为 **`SHARED_DNA` + 空格 + `SUBJECT`**，搭配 **4 张去描边官方原版药水 `2×2` 参考板**：

### 4.1 固定底座：`SHARED_DNA`（2026-12-04 25 瓶终版原文）

```text
Study the 4 official vanilla Slay the Spire 2 potions in the attached reference image carefully — you MUST paint ONE brand-new single potion icon in that EXACT Mega Crit 2D studio style, matching its brushwork, silhouette chunkiness, glass construction, and color treatment 100%. CRITICAL ART STYLE RULES (EXACT VANILLA STS2 POTION DNA): 1) MEDIUM & BRUSHWORK: Hand-painted 2D matte gouache / dry-brush game UI icon (NEITHER smooth 3D airbrushed CGI render NOR sterile flat vector clipart!). Each surface uses 2-3 decisive opaque/matte painted tonal planes with slightly organic hand-painted edges and subtle dry-chalk brush texture along thick glass borders. Zero heavy black comic ink outlines; internal creases use subtle darker local-color or warm-brown gouache strokes like blood_potion. 2) GLASS WALLS & CAVITY (EXACT MATCH TO REFERENCE): Thick, chunky, pastel-tinted opaque/chalky glass outer wall harmonized with the potion color (pale cream, ice-blue, sage-mint, rose-tint, or lavender — NOT photoreal clear 3D glass!), a dark semi-transparent empty upper glass chamber showing the dark #181c22 background behind a faint grey veil, and ONE crisp straight diagonal translucent pale reflection stripe slicing cleanly across the bottle face. 3) ZERO GLOWING AIRBRUSH HALOS: Bubbles MUST be flat 2D solid circles or crisp 2-tone concentric circles — STRICTLY FORBIDDEN to draw soft radial white glowing aura halos, blurry smoke gradients, or lens bloom! 4) PROPORTION & TILT: Chunky, compact, stubby silhouette with thick sturdy neck and oversized chunky stopper (~25% of visual weight) so it reads cleanly at 60x60px HUD size. Natively tilted ~42 degrees clockwise (neck/stopper pointing upper-right), while liquid inside rests nearly horizontal (gentle 3-10 deg slosh, NOT vertical!). 5) ISOLATION: Paint ONLY ONE single centered potion icon on completely solid uniform flat dark slate #181c22 with generous empty margin on all 4 sides. ZERO black or grey outer sticker border, ZERO drop shadow, ZERO text.
```

### 4.2 `SUBJECT` 槽位公式

```text
SUBJECT (<English Name> / <中文名> — <Pool & 3–5 word role>): Paint a chunky <bottle silhouette, distinct from existing vanilla bottles> natively tilted 42 deg clockwise. <Collar/brackets/handle/lugs in 2-3 flat matte gouache tones; if open handle/ring, explicitly specify "(clean open hole showing #181c22)"> and <oversized chunky stopper/cork/spout pointing upper-right>. Thick chalky <pastel-tinted> glass walls (<#hex>) enclosing a dark empty upper chamber, filled ~65% horizontally with <vivid liquid color so it never reads muddy black at 60px> (<bright top meniscus>, <rich body>, <4-5 flat 2D circular bubbles / crisp 2D swirl bands / solid chunks — NO micro gravel or blurry fog>) + ONE crisp straight diagonal white highlight ribbon.
```

### 4.3 按职业 / 题材推荐的 `2×2` 原版配板

| 职业 / 题材 | 推荐 4 张原版药水（`STS2-V111/images/potions/large/`） | 风格侧重 |
| :--- | :--- | :--- |
| 铁甲战士 / 火焰 / 血瓶 | `blood_potion`, `strength_potion`, `fire_potion`, `heart_of_iron` | 暖铜/锻铁领口、深褐凹槽短笔触、炽红液面、暖桃玻璃 |
| 静默猎手 / 毒液 / 油墨 | `poison_potion`, `snecko_oil`, `dexterity_potion`, `cunning_potion` | 锐利 2D 翠绿毒纹（**必须提亮明度防暗底融黑**）、尖嘴/弯角廓形 |
| 故障机器人 / 冷媒 / 充能 | `focus_potion`, `potion_of_capacity`, `colorless_potion`, `block_potion` | 冷灰钢/哑铜护框、工业折面瓶体、冰青/天蓝液面 |
| 亡灵契约师 / 骨灰 / 幽灵 | `potion_of_doom`, `ghost_in_a_jar`, `ashwater`, `liquid_memories` | 硬边 2D 烟灰卷带、紫堇/浅薰衣草玻璃、简笔 2 阶骨质塞 |
| 储君 / 星辰 / 皇室金油 | `kings_courage`, `star_potion`, `cosmic_concoction`, `attack_potion` | 棱角方瓶/菱形晶瓶、蜂蜜金与钴蓝高对比、扁平四角星（零泛光） |
| 共享防御 / 格挡 / 瓷瓶 | `block_potion`, `fortifier`, `ashwater`, `heart_of_iron` | 盾形/圆腹、冰蓝厚玻璃、简笔 2 阶火漆或金缮接缝 |
| 共享彩虹 / 异变 / 沙漏 | `entropic_brew`, `bottled_potential`, `cosmic_concoction`, `kings_courage` | 粉彩多色平涂液带、动态倾角、简洁沙漏/茶壶轮廓 |
| 金属烟雾罐（`v6` 事件） | `blood_potion`, `ghost_in_a_jar`, `powdered_demise`, `shackling_potion` | 哑铜阶梯盖、真实镂空拉环、硬边青灰旋涡雾 |

> **定向修词教训（`things_lancet_vinegar` 刺血醋）**：首轮将铜导流嘴写成细长装饰后模型画成了飘带/布条；二次改为 `solid sculpted matte tarnished-bronze collar ring featuring ONE crisp short rigid triangular bronze pouring spout protruding cleanly from the left collar shoulder (solid thick gouache bronze, NEVER floppy ribbon tails or leather strips!)` 后一次定型。

---

## 五、端到端制作、打包与自审流程

1. **生成去描边 `2×2` 原版参考板**：
   ```powershell
   # 标准 556x556 板（2026-12-04 21+4 终版同款参数：tile=256, gap=12, margin=16）
   python scripts/build_vanilla_icon_ref_board.py potion --refs block_potion fortifier heart_of_iron blood_potion --out tmp/ref_potion_board.png

   # 或 1024x1024 无缝板（v6 事件药水同款参数）
   python scripts/build_vanilla_icon_ref_board.py potion --refs kings_courage strength_potion energy_potion block_potion --tile-size 512 --gap 0 --margin 0 --out tmp/ref_rum_board.png
   ```
2. **单步生图与归档**：
   - 将母版归档至 `source_assets/potions/<slug>/<slug>_final_raw.png`，完整提示词归档至 `source_assets/potions/<slug>/prompt.txt`。
3. **导出原版五件套（务必加 `--lineless-dark-bg --keep-painted-glass`）**：
   ```powershell
   python scripts/build_potion_art.py --slug <slug> --source source_assets/potions/<slug>/<slug>_final_raw.png --lineless-dark-bg --keep-painted-glass [--punch-dark-holes]
   ```
   - **`--keep-painted-glass`（必加）**：保留生图时已精确手绘的深灰半透玻璃上腔，防止 `glass_cavity_mask` 把皮带扣暗部、暗蓝宝石液影误替换成亮灰白块。
   - **`--punch-dark-holes`（按需）**：仅在存在**暖色金属/陶土封闭提手或拉环**（周圈 `warm_ratio > 0.72` 且面积 `≥ 24px`）时启用；若为冷色陶瓷/银色提手且瓶内无暗玻璃空腔，可改用 `--punch-all-dark-holes`。
   - **特例 — `things_signal_smoke_potion`**：同时包含 1 个大拉环（需镂空）与 4 个小气孔（须保持实心暗色），由 [`source_assets/events_bar_switchbox/pack_assets.py`](../source_assets/events_bar_switchbox/pack_assets.py)（第 315–336 行）仅迁移最大连通孔洞并还原其余小孔。
4. **四项必检自审（亲眼看图）**：
   - 原生倾角是否落在 **`37°–46°`**、液面是否**近水平**；
   - 浅底 **`#e4e0d8`** 抠像检查：无黑雾边、无烟雾/玻璃腔误穿孔、拉环真镂空；
   - `256×256` 深 UI 底与原版 1:1 穿插：玻璃壁厚度、2D 气泡平涂度、饱和度与暗底辨识度（深墨/深蓝/深毒绿不可融黑）；
   - **`60×60px` HUD 药水栏**（`NPotion` 叠 `(0,0,0,0.502)` 轮廓）下瓶型与瓶塞轮廓一眼区分。

---

## 六、全仓库 38 瓶（29 款独立原画）原文提示词归档索引

### 6.1 2026-12-04 全量重绘池药水（21 瓶 · `gpt-image-2.5-sunburst` · `556×556` `2×2` 板）

| Slug | 中 / 英文名 | 归属池 | `2×2` 原版参考 | 镂空 | 原文提示词 |
| :--- | :--- | :--- | :--- | :-: | :--- |
| `things_sealing_wax` | 封盾蜡 / Sealing Wax | `Shared` | `block_potion`, `fortifier`, `heart_of_iron`, `blood_potion` | — | [`prompt.txt`](../source_assets/potions/things_sealing_wax/prompt.txt) |
| `things_porcelain_seal` | 碎瓷护剂 / Porcelain Seal | `Shared` | `ashwater`, `block_potion`, `liquid_memories`, `kings_courage` | — | [`prompt.txt`](../source_assets/potions/things_porcelain_seal/prompt.txt) |
| `things_prism_phial` | 棱镜复刻液 / Prism Phial | `Shared` | `entropic_brew`, `kings_courage`, `attack_potion`, `cosmic_concoction` | — | [`prompt.txt`](../source_assets/potions/things_prism_phial/prompt.txt) |
| `things_hearthside_brew` | 同炉暖酿 / Hearthside Brew | `Shared` | `blood_potion`, `kings_courage`, `heart_of_iron`, `focus_potion` | 是 | [`prompt.txt`](../source_assets/potions/things_hearthside_brew/prompt.txt) |
| `things_cinder_jar` | 返灰瓶 / Cinder Jar | `Shared` | `ghost_in_a_jar`, `fire_potion`, `blood_potion`, `ashwater` | 是 | [`prompt.txt`](../source_assets/potions/things_cinder_jar/prompt.txt) |
| `things_sifting_tonic` | 滤渣溶剂 / Sifting Tonic | `Shared` | `potion_of_capacity`, `poison_potion`, `blood_potion`, `block_potion` | — | [`prompt.txt`](../source_assets/potions/things_sifting_tonic/prompt.txt) |
| `things_quicksilver_drop` | 失衡水银 / Quicksilver Drop | `Shared` | `liquid_memories`, `cunning_potion`, `block_potion`, `blood_potion` | 是 | [`prompt.txt`](../source_assets/potions/things_quicksilver_drop/prompt.txt) |
| `things_shared_kettle` | 共鸣茶汤 / Shared Kettle | `Shared` | `entropic_brew`, `ashwater`, `kings_courage`, `liquid_memories` | 是 | [`prompt.txt`](../source_assets/potions/things_shared_kettle/prompt.txt) |
| `things_negentropy` | 逆熵 / Negentropy | `Shared` | `entropic_brew`, `bottled_potential`, `cosmic_concoction`, `kings_courage` | — | [`prompt.txt`](../source_assets/potions/things_negentropy/prompt.txt) |
| `things_scalding_draught` | 炽血烈酒 / Scalding Draught | `Ironclad` | `blood_potion`, `strength_potion`, `fire_potion`, `heart_of_iron` | 是 | [`prompt.txt`](../source_assets/potions/things_scalding_draught/prompt.txt) |
| `things_lancet_vinegar` | 刺血醋 / Lancet Vinegar | `Ironclad` | `attack_potion`, `blood_potion`, `strength_potion`, `poison_potion` | — | [`prompt.txt`](../source_assets/potions/things_lancet_vinegar/prompt.txt) |
| `things_slick_oil` | 匿影滑油 / Slick Oil | `Silent` | `poison_potion`, `cunning_potion`, `dexterity_potion`, `swift_potion` | — | [`prompt.txt`](../source_assets/potions/things_slick_oil/prompt.txt) |
| `things_miasma_sac` | 毒雾囊 / Miasma Sac | `Silent` | `poison_potion`, `snecko_oil`, `dexterity_potion`, `ashwater` | — | [`prompt.txt`](../source_assets/potions/things_miasma_sac/prompt.txt) |
| `things_sleight_ink` | 诡袖墨 / Sleight Ink | `Silent` | `cunning_potion`, `liquid_memories`, `kings_courage`, `attack_potion` | — | [`prompt.txt`](../source_assets/potions/things_sleight_ink/prompt.txt) |
| `things_vitreous_serum` | 琉璃冷液 / Vitreous Serum | `Defect` | `focus_potion`, `potion_of_capacity`, `bottled_potential`, `block_potion` | — | [`prompt.txt`](../source_assets/potions/things_vitreous_serum/prompt.txt) |
| `things_supercoolant` | 超导冷媒 / Supercoolant | `Defect` | `focus_potion`, `colorless_potion`, `potion_of_capacity`, `block_potion` | — | [`prompt.txt`](../source_assets/potions/things_supercoolant/prompt.txt) |
| `things_knell_oil` | 催钟露 / Knell Oil | `Necrobinder` | `potion_of_doom`, `liquid_memories`, `blood_potion`, `ghost_in_a_jar` | 是 | [`prompt.txt`](../source_assets/potions/things_knell_oil/prompt.txt) |
| `things_toll_ash` | 丧钟余灰 / Toll Ash | `Necrobinder` | `ghost_in_a_jar`, `potion_of_doom`, `ashwater`, `liquid_memories` | — | [`prompt.txt`](../source_assets/potions/things_toll_ash/prompt.txt) |
| `things_sovereign_polish` | 御剑星油 / Sovereign Polish | `Regent` | `kings_courage`, `star_potion`, `cosmic_concoction`, `strength_potion` | — | [`prompt.txt`](../source_assets/potions/things_sovereign_polish/prompt.txt) |
| `things_starlight_quench` | 淬星寒露 / Starlight Quench | `Regent` | `cosmic_concoction`, `star_potion`, `bottled_potential`, `attack_potion` | — | [`prompt.txt`](../source_assets/potions/things_starlight_quench/prompt.txt) |
| `things_starforge_grit` | 星锻砂 / Starforge Grit | `Regent` | `star_potion`, `cosmic_concoction`, `kings_courage`, `focus_potion` | — | [`prompt.txt`](../source_assets/potions/things_starforge_grit/prompt.txt) |

### 6.2 2026-12-04 新增池药水（4 瓶 · `gpt-image-2.5-sunburst` · `556×556` `2×2` 板）

| Slug | 中 / 英文名 | 归属池 | `2×2` 原版参考 | 镂空 | 原文提示词 |
| :--- | :--- | :--- | :--- | :-: | :--- |
| `things_tetra_core_plasma` | 超荷四象浆 / Tetra-Core Plasma | `Defect` | `focus_potion`, `essence_of_darkness`, `potion_of_capacity`, `entropic_brew` | — | [`prompt.txt`](../source_assets/potions/things_tetra_core_plasma/prompt.txt) |
| `things_clarifying_tonic` | 清澄露 / Clarifying Tonic | `Shared` | `block_potion`, `bottled_potential`, `cunning_potion`, `liquid_memories` | — | [`prompt.txt`](../source_assets/potions/things_clarifying_tonic/prompt.txt) |
| `things_venom_catalyst` | 蚀脉毒萃 / Venom Catalyst | `Silent` | `poison_potion`, `snecko_oil`, `dexterity_potion`, `cunning_potion` | — | [`prompt.txt`](../source_assets/potions/things_venom_catalyst/prompt.txt) |
| `things_merchants_rebate` | 商契半价酿 / Merchant's Rebate | `Shared` | `kings_courage`, `attack_potion`, `blood_potion`, `strength_potion` | — | [`prompt.txt`](../source_assets/potions/things_merchants_rebate/prompt.txt) |

### 6.3 2026-12-03 `v6` 列车事件药水（4 款独立基底 → 13 瓶 · `gpt-image-2.5-sunburst` · `1024×1024` `2×2` 板）

| 基底 Key | 覆盖成品药水（共 13 瓶） | `2×2` 原版参考 | 实测倾角 | 原文提示词 |
| :--- | :--- | :--- | :---: | :--- |
| `things_signal_smoke_potion` | 信号烟雾弹 / Signal Smoke Canister（1 瓶） | `blood_potion`, `ghost_in_a_jar`, `powdered_demise`, `shackling_potion` | `+41.9°` | [`things_signal_smoke_potion.txt`](../source_assets/events_bar_switchbox/prompts/things_signal_smoke_potion.txt) |
| `things_cocktail_rum` | 朗姆特调 ×4：`chili`（炽烈）/ `ice`（冰雾）/ `sugar`（星霜）/ `honey`（琥珀） | `kings_courage`, `strength_potion`, `energy_potion`, `block_potion` | `+40.0°` | [`things_cocktail_rum.txt`](../source_assets/events_bar_switchbox/prompts/things_cocktail_rum.txt) |
| `things_cocktail_gin` | 金酒特调 ×4：`chili` / `ice` / `sugar` / `honey` | `block_potion`, `bottled_potential`, `potion_of_capacity`, `speed_potion` | `+37.1°` | [`things_cocktail_gin.txt`](../source_assets/events_bar_switchbox/prompts/things_cocktail_gin.txt) |
| `things_cocktail_absinthe` | 苦艾特调 ×4：`chili` / `ice` / `sugar` / `honey` | `liquid_memories`, `snecko_oil`, `dexterity_potion`, `poison_potion` | `+42.9°` | [`things_cocktail_absinthe.txt`](../source_assets/events_bar_switchbox/prompts/things_cocktail_absinthe.txt) |
