# 事件插画默认 Anima LoRA 生产规范落地与 5 事件重绘对比交付

- **日期**：2026-12-04
- **范围**：
  1. 将 **Anima 双风格事件 LoRA 管线**（`@sts2_ev_min` v5 / `@sts2_ev_scenic` v4-R6）写入项目正式制作规范与 Skill，确立为今后全部事件插画的**默认生产途径（除非用户明确指定提示词生图）**；
  2. 选用 **5 个代表性既有事件**（含用户点名的《满员的病房／蜗牛救生房》《药水试饮会／药水蝾螈》）按新规范端到端跑通 `1024×576` 四连种子初抽 → 两阶段门控 → `4x_foolhardy_Remacri.pth` 纯像素 4× 超分（`4096×2304 → 2480×1399` 超采样） → `3440×1616` RGBA 打包 → 真实 `1920×1080` 中英排版预览。
- **非破坏性声明**：本轮为**重绘审阅对比**，**未覆盖** `images/events/things_*.png` 任何现网运行贴图；全部候选均暂存于 `source_assets/event_lora_training/repaints_showcase_20261204/`，待确认后即可按选定版本一键替换并执行 `scripts/verify_project.py`。
- **算力与停机核验**：全程通过本机 `colab.exe` CLI（无浏览器）在单台 Tesla T4 上运行，总消耗仅 **`0.85 CU`**（余额 `2450.91 → 2450.06 CU`）；已执行 `colab stop` 并核实 `No active sessions found`、`Usage rate: 0.00/hr`。

---

## 1. 成品（Finished Artifacts）

### 1.1 规范与 Skill 同步更新清单

| 文件 | 改动摘要 |
| :--- | :--- |
| [AGENTS.md](../../AGENTS.md#L14) | 明确事件插画默认走项目自研 Anima 双风格事件 LoRA 管线，除非用户明确指定提示词生图 |
| [docs/event-art-guidelines.md](../event-art-guidelines.md) | 新增顶层「默认生产途径：Anima 双风格事件 LoRA 管线」（适用边界与例外条款、双模型 SHA-256 与选型表、5 条提示词铁律、5 步执行流 + T4 `fp16` 8.3× 加速 + 2 阶段 Best-of-3/4 门控），并协调 Style A（极简纯色留白 `FullSol 78%–92%`）与 Style B（丰富全景渐暗 `wcag_min >= 4.5, det>6% >= 15%`）双模式口径 |
| [source_assets/production_skill/sts2-things-production/SKILL.md](../../source_assets/production_skill/sts2-things-production/SKILL.md#L15) | 路由句注明事件插画默认走 Anima 双风格 LoRA 管线（除非用户指定提示词生图） |
| [source_assets/production_skill/sts2-things-production/references/art.md](../../source_assets/production_skill/sts2-things-production/references/art.md#L18-L24) | 新增第 4 条项目自研事件双风格 LoRA 规范，**保持社区卡面 LoRA `sts2_cardart_anima_v2` 的 `0.70–0.80` 规则不变** |
| [source_assets/production_skill/sts2-things-production/references/events.md](../../source_assets/production_skill/sts2-things-production/references/events.md#L20-L39) | 事件插画节升级为 2026-12-04 默认 LoRA 流程与双模式 UI 红线 |
| `.agents/skills/sts2-things-production/{SKILL.md,references/art.md,references/events.md}` | 与维护源全量同步，`Compare-Object` 差异计数 `0, 0, 0` |
| [source_assets/event_lora_training/pack_event_3440x1616.py](../../source_assets/event_lora_training/pack_event_3440x1616.py) | 新增 `--auto-center-left`（`minimal` 纯色留白重心左齐至 `x=30.0%`、亮部右缘 `<= 45.2%`）与 `--shift-x <px>`（支持 `scenic` 对齐反射外扩，记录 `packed_shift_x_px` 元数据） |

### 1.2 1920×1080 实机中文界面新旧直出对照（核心审阅图）

![1920x1080 实机中文排版新旧对照](../previews/event_lora_repaints_20261204/board_old_vs_new_1080p_zhs.jpg)

### 1.3 三列对照总览（旧图 16:9 视口 ｜ 新图 LoRA+4×Remacri ｜ 1080p 中文排版）

![5 事件三列新旧对照](../previews/event_lora_repaints_20261204/board_old_vs_new_5events.jpg)

### 1.4 双优备选对比（《满员的病房》`s1` vs `s3` · 《廊边提灯》`s2` vs `s3`）

![双优备选对比](../previews/event_lora_repaints_20261204/board_alt_picks_ward_lantern.jpg)

### 1.5 打包成品量化验收与 SHA-256（均暂存于 `packed_3440x1616/`）

全部 7 份均为精确 **`3440×1616` RGBA（`Alpha = 255` 全不透明）**、保留 **`19–20` 项 `PngInfo` 溯源键**（13 项生成参数 + 3 项 Remacri 超分 + 3–4 项打包元数据），**全员红通道截断 `r0 = 0.00%`**：

| 事件 | 档位 / 种子 | 打包文件 | 大小 | `shift_x` | `FullSol` | `cx%` | `Wmin@48` | `Wp995@48` | `det6%` | SHA-256（前 16 位） |
| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **满员的病房**（主推） | Model B `s1` (`61102`) | [things_crowded_ward_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_crowded_ward_3440x1616.png) | 1.88 MB | `0px` | 66.9% | 28.2% | **7.56 (AAA)** | 14.55 | 17.9% | `3fab38029f04c447` |
| 满员的病房（备选） | Model B `s3` (`61104`) | [things_crowded_ward_alt_s3_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_crowded_ward_alt_s3_3440x1616.png) | 1.99 MB | `0px` | 50.7% | 29.3% | 3.48\* | **10.70 (AAA)** | 41.5% | `52161a31a7ba5fc2` |
| **药水试饮会**（主推） | Model B `s0` (`61201`) | [things_potion_tasting_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_potion_tasting_3440x1616.png) | 1.90 MB | `-115px` | 46.0% | 27.0% | **6.83 (AA+)** | 12.33 | 27.8% | `9ae28ec8a65e2c09` |
| **廊边提灯**（主推） | Model B `s2` (`61303`) | [things_corridor_lantern_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_corridor_lantern_3440x1616.png) | 1.74 MB | `0px` | 49.4% | 28.0% | **12.43 (AAA)** | 13.23 | 38.1% | `0afe4ac93cc39bb6` |
| 廊边提灯（备选） | Model B `s3` (`61304`) | [things_corridor_lantern_alt_s3_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_corridor_lantern_alt_s3_3440x1616.png) | 1.63 MB | `0px` | 31.9% | 36.7% | **12.56 (AAA)** | 12.85 | 81.2% | `fc55eaa6ef300939` |
| **发烫的蜡封匣**（主推） | Model A `s0` (`61401`) | [things_hot_wax_box_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_hot_wax_box_3440x1616.png) | 1.04 MB | `-402px` | **91.4%** | 31.7% | **13.58 (AAA)** | 13.93 | 8.3% | `fd4a04c071535616` |
| **裂纹琉璃火盆**（主推） | Model A `s2` (`61503`) | [things_cracked_brazier_3440x1616.png](../../source_assets/event_lora_training/repaints_showcase_20261204/packed_3440x1616/things_cracked_brazier_3440x1616.png) | 1.04 MB | `-180px` | **91.4%** | 29.4% | **11.29 (AAA)** | 14.45 | 12.9% | `5ba6f109bf54c05b` |

> \*`things_crowded_ward` 备选 `s3` 的 `Wmin=3.48` 落在最左侧第 3 张病床熟睡紫色生物边缘（被首枚不透明 `event_button.png` 左尖遮挡），标题与正文区域为 `10.70 AAA`；其双柄圆眼镜在两根眼柄上的辨识度最高，故一并保留供挑选。

---

## 2. 设计与实图自审（Design, Specs & Honest Critique）

- **推理参数**：
  - **Model B `v4-R6`**（`sts2_event_scenic_anima_v4-000018.safetensors`，SHA-256 `4ffe4d28ed4e...`）：`mult=0.825`, `cfg=3.15`, `steps=36`, `flow_shift=1.0`, `1024×576`，用于 3 个连续室内／叙事全景事件；
  - **Model A `v5`**（`sts2_event_minimal_anima_v5-000016.safetensors`，SHA-256 `3cf215f9e7ae...`）：`mult=0.88`, `cfg=3.10`, `steps=36`, `flow_shift=1.0`, `1024×576`，用于 2 个独立静物微缩舞台事件；
  - **超分模型**：`FacehugmanIII/4x_foolhardy_Remacri/4x_foolhardy_Remacri.pth`（`spandrel` `fp16` `384px` 分块羽化，零接缝，`4096×2304 → 2480×1399` 超采样至 `DefaultEventLayout` 精确 16:9 视口分辨率）。
- **逐图新旧差异与诚实瑕疵记录（Stage-2 语义核验）**：
  1. **《满员的病房》（`things_crowded_ward`）**：彻底告别旧图的圆形钥匙孔黑洞与粗黑卡通描边。同时将蜗牛医生从旧图橙红色修正为贴合文案 `[aqua]蜗牛医生[/aqua]` 的**蓝青色**。**取舍说明**：`s1` 构图最稳（`AAA 7.56`、含空木担架与拉扯白绷带动作），但眼镜偏侧视单镜感；`s3` 两根眼柄上的**双圆铜框眼镜**极其精准传神，但右侧睡着的紫色病患略微贴近首枚按钮左尖且少了空担架。
  2. **《药水试饮会》（`things_potion_tasting`）**：旧图为狭小纯黑裁切框 + 重黑描边；新图 `s0` 展开为完整地下药水摊全景，精准囊括蓝绿胖蝾螈、米色围裙、木勺搅锅冒烟、多彩软木塞药水瓶、金币与**热汤碗**（旧图缺热汤），经 `-115px` 打包左移后全员避开选项按钮且 `3440×1616` 右缘柔化无接缝。**诚实物种偏差**：新图蝾螈颊鳍偏蓝绿小耳鳍，略短于旧图金黄色六角恐龙式羽状外鳃；桌上药水为 6 瓶（提示词写 5 瓶）。
  3. **《廊边提灯》（`things_corridor_lantern`）**：改善幅度最大——彻底消灭旧图突兀的羽化矩形砖墙贴纸与假铁链，化作纵深感极强的拱券石砌长廊（`s2` `AAA 12.43` 含拱门与石板路；`s3` `AAA 12.56` 为宏伟筒拱走廊，铜绿铁钩、旺火烘墙、油壶与焦边纸页齐全）。
  4. **《发烫的蜡封匣》（`things_hot_wax_box`）**：彻底去除旧图的柔焦喷枪霓虹青雾与克隆圆石台立柱，铁箍木匣、厚重滴落哑光红蜡、碎冰木盆、铁撬棍与红蜡点封条（无乱码文字）体块硬朗（`FullSol=91.4%`、`AAA 13.58`）。**小瑕疵**：蒸汽丝略淡，不如“滚烫冒烟”文案那么浓。
  5. **《裂纹琉璃火盆》（`things_cracked_brazier`）**：彻底去除旧图的紫电霓虹裂纹与碎柱孤岛，三足火盆、炽亮炭堆、炉底地缝火光、铁钳与焦卷纸片完整干净（`FullSol=91.4%`、`AAA 11.29`）。**小瑕疵**：盆身偏暗哑釉铁质感，表面细碎琉璃裂纹不如旧图显眼。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

- **全量未挑图 20 张 `1024×576` 候选接触表**（`5 事件 × 4 连续固定种子`，含橙色 `x=48%` UI 分界线与原始 Stage-1 指标）：

![20 张全量候选 5x4 接触表](../previews/event_lora_repaints_20261204/board_all_candidates_5x4.jpg)

- **1:1 原生像素锐度对照（`1024×576` Lanczos 直拉 vs `4x_foolhardy_Remacri` 纯像素超分）**：

![4x Remacri 细节锐度放大对照](../previews/event_lora_repaints_20261204/board_remacri_1to1_zoom.jpg)

- **暂存目录结构**（[repaints_showcase_20261204/](../../source_assets/event_lora_training/repaints_showcase_20261204/)）：
  - `candidates_1024x576/`：20 张原始 `1024×576` PNG + `manifest_repaints_1024x576.json`
  - `remacri_2480x1399/`：7 张 `4x_foolhardy_Remacri` 超采样 `2480×1399` PNG
  - `packed_3440x1616/`：7 张可一键替换的 `3440×1616` RGBA PNG（完整 SHA-256 见 `packed_3440_audit.json`）
  - `native_1080p_previews/`：全部 5 组旧图 + 7 组新图的中／英 `1920×1080` 原生字体按钮排版图（共 24 张 JPG）
  - `stage1_metrics_20.json` & `packed_3440_audit.json`：完整量化审计 JSON

---

## 4. 动画渲染 GIF

本轮交付对象均为**静态 `3440×1616` 事件插画原画与生产规范文档**，不涉及骨骼动画、着色器脉冲／转场、粒子 VFX 或 UI 动态切换，故无适用 GIF 动图；视觉清晰度与排版已通过上述 5 张高分辨率静态对比板及 1:1 细节锐度放大图完成全量实图复核。
