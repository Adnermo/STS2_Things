# 遗物画风与提示词制作规范：100% 无线哑光干水粉 ＋ 官方一手参考锚定

> 归档日期：`2026-12-07`  
> 实证基准：官方 `SlayTheSpire2.pck`（`STS2-V111/images/relics/*.png` + `relic.tscn` + `relic_atlas` / `relic_outline_atlas`）、15 件早期遗物全量无线重绘验收板（[`compare_all15_relics_vs_vanilla.png`](../source_assets/relics/compare_all15_relics_vs_vanilla.png)）、`2026-12-03` 列车信号楼 2 件遗物原版终稿、以及 `2026-12-06` 8 件新事件遗物原版无线重绘交付（[`event-relics-8-vanilla-restyle-20261206.md`](deliverables/event-relics-8-vanilla-restyle-20261206.md)）。

![8 件重绘事件遗物 vs 8 件官方原版遗物 1:1 穿插及模拟 52px 顶栏](previews/relics_restyle_8_20261206/compare_8redrawn_vs_vanilla_20261206.png)

---

## 一、原版 `NRelic` 渲染合同与导出五件套

直接实测官方 `STS2-V111/images/relics/*.png`（`256×256` RGBA）及 Godot `NRelic` 节点可知：**原版遗物原画本身 100% 无黑色外描边**；你在图鉴/顶栏看到的深色半透明外框是引擎或离线打包程序叠加的。若生图时把黑线烘焙进原画，`NRelic` 叠上原生描边后会形成难看的“双重粗黑框”，且在 `52–56px` 顶栏缩略图中迅速糊成黑团。

| 产物路径（相对仓库根） | 尺寸 / 格式 | 有效主体范围 | 描边 / 通道规格 |
| :--- | :---: | :---: | :--- |
| `images/relics/<slug>.png` | `256×256` RGBA | `max = 232px` | 无线原画下方程序化合成 **`10.0px RGBA(0, 0, 0, 128)`** 外影 |
| `images/relics/<slug>_packed.png` | `85×85` RGBA | `max = 78px` | **100% 无线原画**（零烘焙黑框；运行时由 `NRelic` 叠加 `(0, 0, 0, 0.502)` 轮廓） |
| `images/atlases/relic_outline_atlas.sprites/<slug>_outline.png` | `85×85` RGBA | 同上外扩 | 纯白 `(255, 255, 255)` 轮廓遮罩，欧氏距离膨胀 **`3.16px`**（羽化 `1.0px`） |
| `images/atlases/relic_atlas.sprites/<slug>.tres` | `AtlasTexture` | `Rect2(0, 0, 85, 85)` | 指向 `res://images/relics/<slug>_packed.png` |
| `images/atlases/relic_outline_atlas.sprites/<slug>.tres` | `AtlasTexture` | `Rect2(0, 0, 85, 85)` | 指向 `res://images/atlases/relic_outline_atlas.sprites/<slug>_outline.png` |

> **历史规范废弃提醒**：`2026-10`–`2026-11` 早期归档（`source_assets/relics/depths_event_refresh_20261009/`、`anesthetic_chart_20261010/`、`returns_wax_20261116/`）曾要求 `"thick uneven dark charcoal outline on transparent background"`。该方案**已被 `2026-12` 无线干水粉 + `#181c22` 暗底抠像管线完全取代**，新建或重绘遗物一律严禁再写粗黑外描边。

---

## 二、五大核心画风铁律（Mega Crit 无线哑光干水粉 DNA）

1. **100% 无线内外边缘（`dark(<42) ≈ 0%`）**：
   - 物体外缘与内部结构完全依靠 **色相/明度块面差与柔和本地色深一号暗面** 区分；
   - **禁止**：美漫粗黑钢笔描边、烘焙黑/灰贴纸外框、素描交叉排线、深泥色沟壑。
2. **2–3 阶哑光干水粉平涂块面 ＋ 轻微纸感**：
   - 每种材质仅保留 **受光面 / 固有色 / 暗面** 2–3 个宽大干脆的哑光色阶，带轻微手绘干笔纸纹；
   - **禁止**：3D PBR 金属镜面高光、油腻锤纹铜反光、柔焦喷枪霓虹泛光、巴洛克雕花卷草、多面体宝石折射。
3. **粗敦略拙的童话道具比例（面向 `52–56px` 顶栏）**：
   - 必须有 **1 个超大、一眼可辨的标志性轮廓锚点**（如机械雀背上超大的发条 T 匙、压舱铁枕顶上两枚粗道钉、吃撑了被皮带勒鼓的陶土炖锅、银盖餐盒微掀的圆盖与蒸汽卷）；
   - **禁止**：细针剑刃、密密麻麻的小齿轮/微铆钉/细羽丝/虚线针脚、对称正面徽章式僵硬构图（易在小尺寸糊成一团）、任何可读字母/数字/文字。
4. **纯平 `#181c22` 暗板岩底 ＋ 单连通主体约束**：
   - 画布 `1:1`，主体居中占约 **`72%–76%`**，四边留白充足，直接落在纯平 **`#181c22` (`RGB 24, 28, 34`)** 上，**严禁投影、光晕、暗角、底座或地面**；
   - `scripts/build_relic_art.py` 的 `extract_relic_from_dark()` **仅保留面积最大的单个四连通前景分量（`best_comp`）**——任何飘在空中的火花、烟雾、尘粒、水滴都会被自动丢弃；**火花、蒸汽、挂饰必须物理搭接本体**；
   - 暗色金属/铁块/布料外缘明度须明显高于 `#181c22`（建议中亮灰蓝 `#5d7082`–`#7e91a3` 或暖黄铜 `#b28434`–`#e4ba52`），避免边缘被泛洪误吃；
   - 存在**封闭空气孔洞**（发条匙环、挂绳圈、沙漏柱缝、提手/蒸汽缝）时，孔内必须涂实纯平 `#181c22`，并在打包时启用 `--punch-dark-holes`（注意：该参数会打通所有面积 `≥ 24px` 且距背景色欧氏距离 `< 22.0` 的封闭暗区，因此本体暗部阴影不得接近 `#181c22`）。
5. **一手纯原版参考隔离（防 AI 套 AI 洗图）**：
   - 参考图**仅允许**来自解包原版 `STS2-V111/images/relics/*.png` 零文字拼板；**严禁**喂入旧版 AI 遗物或上一轮废稿连环重洗；
   - 推荐使用 `scripts/build_vanilla_icon_ref_board.py relic` 预先剥除官方 `10px RGBA(0,0,0,128)` 外影后再喂给生图模型，从源头杜绝模型模仿外黑框。

---

## 三、原版参考选型表（`STS2-V111/images/relics/`）

标准 12 件 `4×3` 零文字总板（`DEFAULT_RELIC_REFS`）：
`meal_ticket`, `pen_nib`, `anchor`, `pocketwatch`, `whetstone`, `stone_calendar`, `bag_of_preparation`, `lantern`, `art_of_war`, `blood_vial`, `ring_of_the_snake`, `white_beast_statue`。

按新遗物材质/品类在提示词中点名 2–4 件主锚点：

| 遗物品类 / 材质 | 推荐原版参考（去 `.png`） | 重点对齐特征 |
| :--- | :--- | :--- |
| 车票 / 纸牌 / 符箓 / 收据 | `meal_ticket`, `wongos_mystery_ticket`, `membership_card`, `seal_of_gold` | 微弯斜 `~38–40°` 哑光纸面、两端半圆检票缺口、粗笔单色内框、1 枚超大扁平图形徽记、零金属雕花 |
| 书册 / 时刻表 / 卷轴 | `book_of_five_rings`, `storybook`, `golden_compass`, `art_of_war` | 粗块封闭斜角小册、厚奶油白书口、封面 1 枚扁平暖金/亮色图案、零金属包角与繁复锁扣 |
| 黄铜 / 武器 / 金属工具 | `pen_nib`, `anchor`, `pocketwatch`, `whetstone` | 45° 粗敦比例、暖黄铜 3 阶哑光平涂（`#e4ba52`/`#c29436`/`#966d24`）、零 3D 镜面反光 |
| 石块 / 铁枕 / 建筑构件 | `whetstone`, `stone_calendar`, `anchor` | 3/4 等轴厚重块体、中亮灰蓝/暖灰石面、极简绑带或崩角、零细密铆钉与发光裂纹 |
| 陶器 / 布袋 / 餐饮 / 织物 | `bag_of_preparation`, `art_of_war`, `blood_vial`, `velvet_choker` | 圆敦略带幽默感的童话比例、柔和暖陶/卡其水粉面、零油腻写实高光 |
| 玻璃瓶 / 沙漏 / 灯笼 | `blood_vial`, `lantern`, `ink_bottle`, `bottled_flame` | 浅色粉质玻璃壁、暗灰半透腔体、扁平 2–3 阶液体或火焰 |
| 生物 / 玩具 / 雕像 / 环饰 | `ring_of_the_snake`, `white_beast_statue`, `bronze_scales` | 3/4 侧身动势（避开僵硬正面徽章）、3–4 片宽大简化鳞/羽/毛块面、小圆豆眼（零二次元高光） |

---

## 四、可直接复制的通用提示词模板

纯文本模板文件见 [`source_assets/relics/SHARED_STYLE_TEMPLATE.txt`](../source_assets/relics/SHARED_STYLE_TEMPLATE.txt)。使用前先用 `build_vanilla_icon_ref_board.py` 生成干净参考板（实测内置 `image-generator` 与 `gpt-image-2.5-sunburst` 均稳定收敛）：

```text
Generate a 1:1 square 2D roguelike relic icon for **<English Name>** (`<slug>`), saving the file as a PNG or JPG.

Reference image (pure official Slay the Spire 2 relics — especially compare <2–4 anchor relic names> for exact <silhouette/material/proportions>, chunky simplicity, soft dry-gouache brushstrokes, warm muted storybook colors, and charming 2D silhouette):
<PATH_TO_UNSTROKED_VANILLA_RELIC_BOARD.png>

CRITICAL STYLE LOCK (MUST FOLLOW STRICTLY):
- 100% LINELESS 2D hand-painted matte dry-gouache illustration in the exact simplified style of the official Slay the Spire 2 relics shown in the reference.
- CRITICAL BACKGROUND & EDGE RULE: Paint the relic centered (filling ~74% of the 1:1 square canvas with generous clean margin on all four sides) directly on a completely FLAT, UNIFORM, SOLID dark slate-charcoal background `#181c22` (RGB 24, 28, 34). Do NOT paint ANY dark/black outer border or sticker outline — the game engine adds the outer shadow outline programmatically! Every colored matte gouache edge must terminate cleanly and directly against flat `#181c22` (keep dark outer surfaces clearly lighter than `#181c22`) with zero outer outline, zero drop shadow, zero glow/halo, zero vignette, zero floor.
- STRICTLY ZERO black comic ink outlines, ZERO dark exterior contour line, ZERO dense cross-hatching, ZERO 3D metallic PBR gloss / chrome mirror reflections, ZERO smooth airbrushed gradients or neon bloom, ZERO tiny screws/micro-rivets/baroque filigree. Use only soft muted local-color shadow edges and 2–3 broad, flat, chunky dry-gouache value planes per shape.
- MUST BE ONE SINGLE SOLID CONNECTED SILHOUETTE (every spark, steam curl, strap, or charm MUST physically overlap/touch the main body — ZERO floating disconnected pieces!).
[OPTIONAL — 含镂空挂环/发条孔/绳圈时追加]:
- Keep enclosed open air holes (ring loop / key bow / strap opening) filled with pure flat `#181c22` so automated alpha extraction punches them cleanly.

SUBJECT — <English Name> (<concise 5–8 word object tagline>):
- <Pose & tilt: e.g. diagonal ~38–45° or lively 3/4 side profile, chunky proportions readable at 56x56px.>
- <Primary body material + explicit 2–3 matte hex values (lit / midtone / shadow), clearly lighter than #181c22.>
- <1–2 bold secondary details painted as simple broad shapes (e.g. 2 straps, 3 scalloped wing plates, 1 flat emblem).>
- <Hero silhouette hook: 1 oversized unforgettable feature that reads even as a pure black silhouette at 52px.>
- No text, no letters, no numbers, no borders, no UI frame, no labels, no extra objects.
```

### 常见偏离与定向纠偏速查

| 翻车症状 | 典型原因 | 直接改词对策 |
| :--- | :--- | :--- |
| 烘焙出一圈黑/灰贴纸外框 | 喂了未去描边的原版图且未强调无框 | 用 `build_vanilla_icon_ref_board.py` 默认剥边模式，并保留 `Do NOT paint ANY dark/black outer border` |
| 车票/书本过度华丽像页游 VIP 卡 | 写了 `ornate / gleaming gold / faceted ruby / gilded lace` | 改锚定 `meal_ticket` / `wongos_mystery_ticket` / `book_of_five_rings`，写死 `matte paper`, `NO ornate metal frame, NO filigree scrolls, NO 3D bevels, NO wax seal` |
| 金属/银器变成 3D 渲染球或油腻铜锅 | 写了 `chrome / polished / hammered copper / specular` | 改写 `matte powder-silver-blue / matte ochre-brass`，显式列出 2–3 个低饱和 HEX 色阶与 `ONE flat crescent highlight band` |
| 生物/机械缩到 56px 糊成徽章团 | 正面对称展翅 + 细羽毛/小齿轮 | 改为 `dynamic forward-leaning 3/4 side profile` + `ONLY 3 broad simple scalloped gouache plates` + 1 枚超大轮廓锚点 |
| 打包后火花/蒸汽/小饰件凭空消失 | 与主体分离，被 `best_comp` 丢弃 | 写死 `physically attached / emerging directly out of the gap and hugging the dome` |
| 暗部铁块/阴影被 `--punch-dark-holes` 挖穿 | 内部阴影 RGB 落入 `#181c22` 欧氏距离 `< 22` | 抬高暗面色阶（如 `#475766` 以上），仅对真正镂空孔洞使用 `--punch-dark-holes` |

---

## 五、端到端制作、打包与自审流程

1. **生成零文字官方参考板（不提交临时 `tmp/` 文件）**：
   ```powershell
   # 默认 12 件 4x3 去描边总板
   python scripts/build_vanilla_icon_ref_board.py relic --out tmp/ref_relic_board.png

   # 或按题材定制 2x2 纸票/书册板（如对齐 2026-12-03 超速罚单/星轨时刻表）
   python scripts/build_vanilla_icon_ref_board.py relic --refs wongos_mystery_ticket meal_ticket book_of_five_rings storybook --cols 2 --out tmp/ref_paper_relics.png
   ```
2. **单步生图（遵循 2 轮止损、严禁 AI 套 AI 连环洗图）**：
   - 将母版归档至 `source_assets/relics/<slug>/<slug>_final_raw.png`，完整提示词归档至 `source_assets/relics/<slug>/prompt.txt`。
3. **导出原版五件套**：
   ```powershell
   python scripts/build_relic_art.py --slug <slug> --source source_assets/relics/<slug>/<slug>_final_raw.png [--punch-dark-holes]
   ```
4. **四项必检像素自审（必须亲眼看图）**：
   - **`_packed` 内部暗线占比**：`85×85` `_packed.png` 不透明像素中 `max(R,G,B) < 42` 应接近 **`0.0%`**（无烘焙黑线）；
   - **浅底 `#e4e0d8` 边缘与孔洞检视**：无深灰脏边、无残余 `#181c22` 未挖通孔洞、无误穿孔；
   - **原版 1:1 穿插对照（`256×256` 深 UI 底）**：笔触粗细、饱和度、对比度与 2–3 件官方遗物自然混排无违和；
   - **模拟 `52–56px` 顶栏 `NRelic` 合成**：叠 `(0, 0, 0, 0.502)` 轮廓后一眼认出物体轮廓与功能意象。

---

## 六、全仓库遗物提示词归档索引（38 件现役 ＋ 2 件退役）

> `source_assets/**` 已被 `export_presets.cfg` 排除出 PCK，不增加游戏包体体积。

### 6.1 2026-12-06 无线哑光水粉重绘批（8 件 · 完整原文 · 当前最佳基准）

使用内置 `image-generator` + 12 件纯原版 `4×3` 零文字参考板单步生成，8 件 `_packed` `dark(<42)` 全部 `0.0%`：

| Slug | 中 / 英文名 | 后处理参数 | 原文提示词 |
| :--- | :--- | :--- | :--- |
| `things_clockwork_finch` | 发条机械雀 / Clockwork Rail-Finch | `--punch-dark-holes` | [`prompt.txt`](../source_assets/relics/things_clockwork_finch/prompt.txt) |
| `things_clockwork_finch_overclocked` | 超频机械雀 / Overclocked Rail-Finch | `--punch-dark-holes` | [`prompt.txt`](../source_assets/relics/things_clockwork_finch_overclocked/prompt.txt) |
| `things_gilded_pass` | 金边通票 / Gilded All-Line Pass | standard | [`prompt.txt`](../source_assets/relics/things_gilded_pass/prompt.txt) |
| `things_star_blade` | 星坯剑 / Star-Forged Blade | standard | [`prompt.txt`](../source_assets/relics/things_star_blade/prompt.txt) |
| `things_ballast_sleeper` | 压舱铁枕 / Ballast Sleeper | standard | [`prompt.txt`](../source_assets/relics/things_ballast_sleeper/prompt.txt) |
| `things_stuffed_stomach` | 吃撑了 / Stuffed Stomach | standard | [`prompt.txt`](../source_assets/relics/things_stuffed_stomach/prompt.txt) |
| `things_whistle_brass` | 鸣笛铜哨 / Brass Whistle | `--punch-dark-holes` | [`prompt.txt`](../source_assets/relics/things_whistle_brass/prompt.txt) |
| `things_silver_cloche` | 银盖餐盒 / Silver Cloche | `--punch-dark-holes` | [`prompt.txt`](../source_assets/relics/things_silver_cloche/prompt.txt) |

### 6.2 2026-12-03–05 无线哑光水粉事件遗物（3 件现役 ＋ 2 件退役 · 完整原文）

| Slug | 中 / 英文名 | 状态 / 说明 | 原文提示词 |
| :--- | :--- | :--- | :--- |
| `things_overrun_ticket` | 超速罚单 / Overrun Ticket | 现役（`wongos_mystery_ticket` + `meal_ticket` 极简纸票范例） | [`things_overrun_ticket.txt`](../source_assets/events_bar_switchbox/prompts/things_overrun_ticket.txt) |
| `things_star_rail_timetable` | 星轨时刻表 / Star-Rail Timetable | 现役（`book_of_five_rings` + `storybook` + `golden_compass` 极简书册范例） | [`things_star_rail_timetable.txt`](../source_assets/events_bar_switchbox/prompts/things_star_rail_timetable.txt) |
| `things_lingering_stopper` | 余香瓶塞 / Lingering Stopper | 现役（未挂原版图直出，属可选二档微调候补） | [`prompt.txt`](../source_assets/relics/things_lingering_stopper/prompt.txt) |
| `things_lead_card_clip` | 沉铅牌夹 / Lead Card Clip | **已退役**（《老千的洗牌台》改原生附魔后停用） | [`prompt.txt`](../source_assets/relics/things_lead_card_clip/prompt.txt) |
| `things_second_turn_sleeve` | 顺手暗牌 / Second-Turn Sleeve | **已退役**（同上） | [`prompt.txt`](../source_assets/relics/things_second_turn_sleeve/prompt.txt) |

### 6.3 早期 15 件无线重绘老遗物（母版齐全；原会话日志未留存重绘原文）

全部 15 件的最终无线水粉母版均归档在 `source_assets/relics/<slug>/<slug>_final_raw.png`（详见 [`source_assets/relics/README.md`](../source_assets/relics/README.md) 与对照板 [`compare_all15_relics_vs_vanilla.png`](../source_assets/relics/compare_all15_relics_vs_vanilla.png)）。其中 **10 件** 在仓库内保留了早期有黑描边时代的历史提示词（仅作主题意象参考，**画风条款已废弃**）：

- **2026-10-09 深处 5 件**（`source_assets/relics/depths_event_refresh_20261009/prompts/`）：`things_bottled_echo`（`bottled_echo.txt`）、`things_borrowed_ember`（`borrowed_ember.txt`，现英译 `Ember Pact`）、`things_mycelial_deposit`（`mycelial_deposit.txt`）、`things_shadow_claim_ticket`（`shadow_claim_ticket.txt`，现英译 `Claim Ticket`）、`things_medusa_hair`（`things_medusa_hair.txt`）。
- **2026-10-10 麻醉记录 1 件**：[`source_assets/relics/anesthetic_chart_20261010/prompt.txt`](../source_assets/relics/anesthetic_chart_20261010/prompt.txt)（`things_anesthetic_chart`）。
- **2026-11-16 退货/蜡封 4 件**（`source_assets/relics/returns_wax_20261116/prompts/`）：`things_return_receipt`、`things_narrow_viewfinder`、`things_hot_wax_parcel`、`things_chilled_wax_parcel`。
- **其余 5 件无历史 `.txt`**（母版完好，后续若重绘直接套用第四节模板）：`things_almond_water`（杏仁水）、`things_amber_comb_core`（琥珀脾核）、`things_curse_remover`（黄符）、`things_magic_glove`（断袖 / Severed Sleeve）、`things_white_flag`（白旗）。

### 6.4 其余 12 件第三幕事件遗物（原会话日志未留存原文）

- **已贴合原版（7 件）**：`things_one_way_ticket`（单程车票）、`things_full_moon_dial`（满月石盘）、`things_lunar_mark`（冷月印记）、`things_solar_mark`（烈日印记）、`things_blur_sundial`（残影晷盘）、`things_everlit_wick`（长明灯芯）、`things_eccentric_ring`（偏心星环）。
- **可选二档待精修（5 件）**：`things_eclipse_gnomon`（食影晷针）、`things_star_mirror`（星坯镜）、`things_star_aegis`（星坯盾）、`things_ember_lamp_oil`（余烬灯油）、`things_wet_oil_paint`（未干油彩）。后续如需重绘，直接按第四节标准模板搭配 `build_vanilla_icon_ref_board.py relic` 单步生成。
