# 事件插画：默认 Anima 双风格 LoRA 管线与原版无黑线构图规范

- **2026-12-04 生产途径升级（默认生效）**：自本日起，本模组**所有新建与重绘事件插画默认采用项目自研 Anima 双风格事件 LoRA 管线**（`circlestone-labs/Anima` `anima-base-v1.0.safetensors` + 100% 纯原版 `STS2-V111/images/events/` 第一手无黑线 PNG 训练，零 AI 混入，经 5 轮训练 + 6 轮独立零上下文盲审子代理验收），**除非用户明确指定提示词生图**（如显式指定 `image-generator` / Gemini / 特定外部生图模型）。详细训练与盲审溯源见 [anima-dual-event-lora-final-20261204.md](deliverables/anima-dual-event-lora-final-20261204.md) 与 [source_assets/event_lora_training/README.md](../source_assets/event_lora_training/README.md)。
- **2026-11-26 `v0.114.0` 画风基准沿用**：保留原版《杀戮尖塔 2》（*Slay the Spire 2*）`v0.114.0`（含 `museum_of_torture.png`、`wood_carvings`、`stone_of_all_time`、`self_help_book`、`byrdonis_nest`、`sunken_statue`、`tea_master`、`the_legends_were_true` 等）的无黑线哑光水粉手绘块面、右侧 UI 对比度安全与 `3440 × 1616` 精确视口基准。

## 默认生产途径：Anima 双风格事件 LoRA 管线

### 1. 适用边界与例外条款

- **默认途径**：所有日常新增事件、旧事件重绘与画风统一改造，**默认使用本节的双风格 Anima LoRA 管线**（通过本机 `colab.exe` CLI 无浏览器运行，或本地 ComfyUI 复现）。
- **例外条款（何时改用提示词生图）**：
  1. **用户明确指定提示词生图**（例如用户直接要求使用 `image-generator`、Gemini 或指定外部模型与参考图直出提示词）；
  2. **原创生物／复杂力学 2 轮止损切换**：涉及本模组独创生物精确斑纹解剖（如逆行蝾螈、深处三蜗牛、菌根双子、洞胃、人面柱）或强非对称力学结构，且纯文生图 LoRA 在 2 轮提示词调优后仍明显偏离设定时，须如实汇报偏差，改用**粗灰阶块面 `img2img` 定构图**，或经用户确认后切换至后文「提示词生图参考协议」。

### 2. 双模型权重、校验与选型标准

底座固定使用 **`circlestone-labs/Anima`** 原始基础栈（严禁替换为二次微调动漫底模）：
- **DiT**：`anima-base-v1.0.safetensors`
- **Text Encoder**：`qwen_3_06b_base.safetensors`
- **VAE**：`qwen_image_vae.safetensors`（`--qwen_image_vae_2d`）
- **可选纯像素超分**：`4x_foolhardy_Remacri.pth`

| 模型档位 | 触发词 | 权重路径（相对仓库根） | 秩 (`dim/alpha`) | 大小 | SHA-256 | 推荐推理配方 | 适用事件题材 |
| :--- | :--- | :--- | :---: | :---: | :--- | :--- | :--- |
| **Model A（极简纯色留白）** | `@sts2_ev_min` | `source_assets/event_lora_training/models_v5/sts2_event_minimal_anima_v5-000016.safetensors` | `24 / 12` | `76,622,368 B` | `3cf215f9e7aeb8d554f70365afc65e24128f51e5618bcd41f51742f500e65ad8` | `mult=0.88`, `cfg=3.10`, `steps=36`, `flow_shift=1.0` | 独立物件、遗物、火盆、蜡封匣、砝码秤、邮筒、潜水钟、墨缸、单焦点微缩舞台 |
| **Model B（丰富全景渐暗）** | `@sts2_ev_scenic` | `source_assets/event_lora_training/models_v4/sts2_event_scenic_anima_v4-000018.safetensors` | `32 / 16` | `102,115,192 B` | `4ffe4d28ed4e7fb980c97159dd325524a7b5a59b35cd183cb7f69cd3a2e709c7` | `mult=0.825`（景深均衡）/ `0.85`（极致 UI 安全）, `cfg=3.15`, `steps=36`, `flow_shift=1.0` | 室内病房、药水摊位、工坊、走廊壁灯、码头、洞穴、车厢、带人物/生物叙事的连续全景 |

> **关键硬约束**：`flow_shift` 严格锁定 **`1.0`**（`3.0` 会诱发硬黑描边）；生成宽高**必须为 `32` 的倍数**（`1024×576` 构图最稳，`1280×704` 原生直出更锐利）。注意：本表为项目自研事件 LoRA 专属配方，社区卡面 LoRA `sts2_cardart_anima_v2` 仍遵守 `references/art.md` 的 `0.70–0.80` 权重规则，二者互不混用。

### 3. 提示词铁律（6 轮盲审实证）

1. **严禁 Danbooru 质量词**：禁止写入 `newest, masterpiece, best quality, safe`——会激活 Anima 的二次元黑线描边先验。
2. **正向提示词严格“只写正向视觉”**：严禁在正向词内写否定或缺失描述（如 `no orange wood fire`、`blind`、`eyeless`、`no black outlines`、`empty right side without...`）；Qwen3 正向注意力会把被否定的元素画出来。所有排除项统一放入 **Negative Prompt**。
3. **暖中性暗底描述**：冷色背景写成 `very dark charcoal midnight-navy`、`muted slate-teal charcoal` 或 `dusty plum-indigo charcoal`，避免纯冷青／纯黑在 CFG 下把红通道压死为 `R = 0`。
4. **独立静物禁用 `arched window / mullions`**：在 Model A 独立静物（如火盆、灯笼）中写 `tall arched window panels set into iron mullions` 会诱发教堂彩绘玻璃背景墙；改用 `perforated geometric slots revealing small flat glass insets`。
5. **标准 Negative Prompt 基线**：
   - **Model A 追加**：`lineart, black outline, ink lines, crosshatching, comic book, anime, glossy specular highlights, circular vignette, keyhole mask, portrait frame, rectangular tile slab, centered object, right half object`
   - **Model B 追加**：`lineart, black outline, ink lines, crosshatching, comic book, anime, glossy specular highlights, oversaturated neon, fluorescent cyan, bright sky, bright objects on right half, sharp horizontal horizon line across right half, flat empty solid void on right`

### 4. 标准 5 步执行流与两阶段门控（Best-of-3/4）

1. **算力与环境准备**：
   - 使用本机 `colab.exe` CLI（无浏览器）或本地 ComfyUI；Colab 代理遇 TLS 1.3 EOF 时启用 TLS 1.2 OpenSSL 配置，REST 请求保持顺序执行；上传 `> 50 MB` `.safetensors` 时按 `20 MB` 分片顺序上传并在远端校验 SHA-256，本地分片随用随清。
   - **T4（SM 7.5）推理加速**：`sd-scripts/anima_minimal_inference.py` 默认硬编码 `torch.bfloat16`（T4 软模拟 `~5m41s/张`）；将 DiT 与 Qwen3 行替换为 `torch.float16` 并强制 `enabled=True` 开启 autocast（**VAE 行保持原高精度不动**），可提速 **8.3×**（`1024×576` 约 `41–49s/张`、`1280×704` 约 `85s/张`，零 NaN）。
2. **多候选初抽（`1024×576`，3–4 连续固定种子）**：
   - 每个事件先用 `1024×576`、`steps=36`、`flow_shift=1.0` 生成 **3–4 个连续固定种子**，并将完整溯源字段（模型、LoRA、权重、CFG、步数、种子、正负提示词等 13 项）写入 `PngInfo`。
3. **两阶段门控择优（Best-of-3/4）**：
   - **Stage 1（像素硬门）**：在右侧 UI 区域（`x ∈ [48.0%, 94.0%], y ∈ [14%, 88%]`）对原版 `#FFF6E2` 字体测算：
     - **`wcag_min >= 4.5`**（AA 必达，优先 **`>= 7.0` AAA**）；
     - **`r0_pct <= 2.0%`**（防红通道死黑截断）、**`L<3 <= 0.5%`**；
     - **Model A**：有效受光占比 **`act >= 3.5%`**（防点状过小主体），无矩形/钥匙孔切边；
     - **Model B**：右侧暗部景深 **`det>6% >= 15%`**（保留真实连续暗景，非一刀切纯黑），无突兀亮斑或硬水平切割线。
   - **Stage 2（人工／视觉语义核验）**：全图目检物种外形与配色（含模组原创生物）、关键道具数量、物理倾角/支撑逻辑、无黑线哑光水粉质感；如实记录任何物种偏差，严禁 AI 套 AI 连环洗图（遵循 2 轮止损）。
4. **高清定稿**：
   - 对通过门控的胜出方案，执行 **`1280×704` 原生高清直出**（`steps=36–38`），和／或使用 **`4x_foolhardy_Remacri.pth`** 纯像素超分（必要时仅允许极轻度单次 refine，严禁多轮高噪扩散重洗）。
5. **原版 `3440 × 1616` RGBA 打包、1080p 排版验收与停机清理**：
   - 调用 `source_assets/event_lora_training/pack_event_3440x1616.py --input <src.png> --output <dst_3440x1616.png> --mode minimal|scenic`：
     - `minimal`（Model A）：采样右侧纯净区统一 `bg_rgb` 并做余弦平滑羽化外扩，零接缝；
     - `scenic`（Model B）：采用高斯模糊暗化反射延展（杜绝 `BORDER_REPLICATE` 90° 竖/横拉丝）；
     - 自动保留 13 项生成 `PngInfo` 并追加 3 项打包元数据（共 16 项）。
   - 用 `scripts/archive/native_event_preview.py` 渲染真实中／英 `1920 × 1080` 排版模拟图目检（确认零切边、零撞字）；若仅“重绘预览看看”，**先落盘至 `source_assets/event_lora_training/` 预览目录并做新旧对比交付，获用户确认后再覆盖 `images/events/things_*.png`**。
   - 使用 Colab 完毕后**立即执行 `colab stop` 并核验 `Usage rate: 0.00/hr`**；正式合入运行目录后运行 `python scripts/verify_project.py`。

## 核心画风与构图铁律

1. **无黑线勾边的不透明手绘雕琢块面（Lineless Painted Angular Shapes & Crisp Opaque Value Planes）**：
   - 原版核心事件与本模组全套原生生物均采用**无黑线勾边（Lineless / Edge-to-Edge Opaque Painting）**的 2D 手绘概念块面：石砖、木板、金属、衣褶、菌盖与生物体块完全依靠**明暗色阶对比、冷暖折面转折、硬朗崩角高光（Chipped Bevel Highlights）与深色闭塞缝隙**区分形体，单一材质保持 3~5 阶克制哑光手绘层次。
   - **四大绝对禁区**：
     - 严禁 **Flash／手游式均匀黑线卡通勾边与矢量贴纸描边**（禁用 `"polygonal-lasso + 2-4 flat steps"` 写法）；
     - 严禁 **《暗黑地牢》／美漫墨线排线（Darkest Dungeon / Mike Mignola comic cross-hatching）** 与狰狞写实恐怖肌肉；
     - 严禁 **柔焦喷枪霓虹光晕（blurry airbrush glow）** 与油腻厚涂模糊；
     - 严禁 **3D CGI / Blender 塑料高光与写实摄影噪点**。

2. **紧凑拉远微缩舞台与原版级纯色留白占比（Compact Diorama + Expanded Pure Solid Margins）**：
   - `default_event_layout.tscn` 将 `3440 × 1616` 原画按 `(2662.4, 1248.0)`、偏移 `(-371.2, -79.0)` 贴入 `1920 × 1080` 视口：
     - `16:9` 实际可见窗位于纹理 `x = 13.94%..86.06%, y = 6.33%..92.87%`；
     - 右侧 `%Title`（居中 `x = 1322, y = 236`）、`%EventDescription` 与 `%OptionsContainer` 占据 `x >= 48.6%`（`1671..2820px`）。
   - 经对原版 `v0.114.0` 全量事件测绘，原版主体分为**极简纯色留白（Style A / Model A `@sts2_ev_min`）**与**丰富全景渐暗（Style B / Model B `@sts2_ev_scenic`）**两类，分别执行对应量化红线：
     - **Style A（极简纯色留白，含传统提示词纯色剪影）**：全幅 `3440 × 1616` 纯色外围占比 **`FullSol = 78%–92%`**（理想值 `84%–90%`），`16:9` 有效受光占比 **`14%–23%`**（Anima Model A 原始 `1024×576` 硬门 `act >= 3.5%`），受光重心收束在 **`x = 28%–33%`**、右缘 **`x <= 47.2%`**，右侧 UI 亮部泄漏 **`<= 0.5%`**；
     - **Style B（丰富全景渐暗，Model B `@sts2_ev_scenic`）**：允许低明度连续室内／自然景物自然延伸至右侧 UI 区，不再强求右侧为单一纯色，但**必须满足右侧 UI 区（`x ∈ [48.0%, 94.0%], y ∈ [14%, 88%]`）对 `#FFF6E2` 文字 `wcag_min >= 4.5`（优先 `>= 7.0` AAA）、暗部景深 `det>6% >= 15%`、无突兀亮斑或硬水平切割线**，主受光叙事重心仍保持在左侧可视舞台（`x ≈ 24%–38%`）。

3. **场景内纯色剪影物品过渡（In-Scene Solid-Silhouette Foreground Transition — 对齐原版 `museum_of_torture.png`）**：
   - 学习原版 `v0.114.0` 拇指夹事件（`museum_of_torture.png`）用粗犷纯色铁链斜穿前景、自然将紧凑受光场景过渡到外围大片纯色底的手法：每个事件须采用**高度贴合自身题材的前景纯色剪影道具**承接主体与纯色外缘的过渡——例如斜向铁链与滑轮（命悬一线、歪掉的砝码秤、裂纹琉璃火盆）、码头缆绳与木桩海带（盲蟹墨缸、蚌口夹珍）、垂挂电缆与铁管（过载接线亭、记仇的贩卖机）、郊区树冠电线与白栅栏（对齐之屋）、天鹅绒帷幕与立镜框（镀银试衣镜、药水试饮会）、病房拱门与挂环拉帘（满员的病房）、钟乳石与树根（礼貌的洞胃、收音井、借牌老藤）、六边形蜂巢拱肋（兵蚁分拣台、温热的育王巢房）、后室隔断门框与管道（后室）等。
   - **同色融合与零截断线铁律**：所有前景剪影装饰必须与最外围纯色底采用**完全一致的单一深色底 RGB（`bg_rgb`）**，无缝延伸融入外围纯色并贯通画布四边——**严禁前景剪影比外围底色更黑而产生矩形/水平截断线，严禁通用锯齿假山洞钥匙孔黑框、浅色椭圆舞台聚光圈或镜像翻转拼接缝**。

4. **提示词生图参考协议（仅当用户明确指定提示词生图，或 LoRA 2 轮止损后经确认启用）**：
   - **严禁投喂带分割线的 `2×2` 四宫格拼图参考板**（易诱发分屏与边框伪影）。
   - **严禁将《收音井》（`things_echoing_well.png`）作为非井类事件的默认地形参考**（防止模型把环形石砖地台和背后三立柱克隆进所有事件）。
   - 新建事件时优先传入 `museum_of_torture.png` 作为**紧凑比例 + 场景前景纯色剪影过渡**结构参考，搭配 1 张同地形无圆台的原版单幅事件（如 `wood_carvings.png`、`self_help_book.png`、`tea_master.png`、`the_legends_were_true.png`、`hungry_for_mushrooms.png`、`sunken_statue.png`）；改版/扩图已有事件时，先将原干净主体缩放锁定到 `1920 × 1080`（`16:9`）纯色底图左侧（`x ≈ 13%..50%, y ≈ 18%..82%`）作为图 1，再配对 `museum_of_torture.png` 生成贴合主题的前景剪影过渡。
   - 涉及本模组怪物（逆行蝾螈、菌根双子、洞胃、深处三蜗牛、甲虫匠、人面柱）时，单独传入无白边暗底物种标准参考卡，锁解剖与配色并在场景光影中重绘。

## 制作、确定性扩图打包与交付核验

1. **确定性 `16:9 → 3440 × 1616` 扩图打包流程**：
   - **默认 LoRA 管线**：直接使用 `source_assets/event_lora_training/pack_event_3440x1616.py`（`--mode minimal` 对应 Model A 纯色余弦羽化外扩；`--mode scenic` 对应 Model B 高斯柔化暗化反射外扩，零 90° 拉丝，完整保留 16 项 `PngInfo` 溯源元数据）。
   - **提示词生图备选通道（仅用户显式指定时）**：母版固定生成 `16:9`（受光主体位于 `x ≈ 5%..58%`，右侧 `x = 60%..100%` 为纯净单一深色底 `bg_rgb`），按以下步骤确定性合成 `3440 × 1616` RGBA（`Alpha = 255`）：
     1. 采样右侧纯净区中位数 `bg_rgb`；
     2. 对低于 `bg_luma + 10` 的极暗前景剪影像素平滑抬升至精确 `bg_rgb`，并统一外围 JPEG 暗部噪点，确保前景剪影与外围纯色 100% 同色零阶跃；
     3. 按目标亮部面积（`16:9Act ≈ 16%–20%`）等比缩放至 `height_scale ∈ [0.62, 0.88]`，四边施加 `72–96px` 余弦平滑羽化（`smoothstep`）消除任何宽屏贴图边线；
     4. 自动将受光重心对齐至 `x ≈ 30.8%`（右缘严格 `<= 47.2%`），四周用精确 `bg_rgb` 延展补全至 `3440 × 1616`。
2. **双维度视觉验收**：
   - 生成候选接触表／总览表（标注像素硬门指标 `bgL, act, Wmin, r0, det6` 或叠加青色 `16:9` 视口框与橙色 `x = 48.6%` UI 分界线）逐张目检比例一致性与零接缝；
   - 调用 `scripts/archive/native_event_preview.py`（原版思源宋体／Kreon、真实 `event_button.png`、精确 `DefaultEventLayout` 坐标）抽检 `1920 × 1080` 实机排版，确认零切边、零撞字。
3. **归档与工程校验**：
   - LoRA 管线产物归档至 `source_assets/event_lora_training/<批次目录>/`（含原始 `16:9` 候选 PNG、高清定稿、`3440 × 1616` 成品、对比板、1080p 排版图与元数据／`SHA-256` 清单；历史 v6 提示词批次保留在 `source_assets/events_v6_solid_silhouette_20261126/`）；
   - 部署至 `images/events/` 后运行 `python scripts/verify_project.py` 确认全部事件资产为精确 `3440 × 1616` RGBA 且零报错。
