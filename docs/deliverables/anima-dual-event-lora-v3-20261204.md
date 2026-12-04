# Anima 双风格原版事件插画 LoRA（`v3` 黄金校准版）端到端训练与四轮盲审交付

- **日期**：2026-12-04
- **底模栈**：`circlestone-labs/Anima`（`anima-base-v1.0.safetensors` + `qwen_3_06b_base.safetensors` + `qwen_image_vae.safetensors`，配套推荐 `4x_foolhardy_Remacri.pth` 超分）
- **训练算力**：本地 `colab.exe` CLI（A100 首轮 + 双卡 Tesla T4 并行加速），三轮共训练 **6 套完整模型** + **50+ 张未见过测试图**，总消耗约 **`31.8` 计算单元**（余额 `2,462.56 CU`，全部云端会话已关机归零 `0.00 CU/hr`）。
- **核心结论**：经 **4 轮独立零上下文盲审子代理**逐图严审：
  - **Model A（极简纯色留白 `@sts2_ev_min`）**：`4.50 → 7.90 → 8.35 →` **`8.65 / 10`（`PASS` 正式放行，累计 `+4.15`）**；
  - **Model B（丰富实景渐暗 `@sts2_ev_scenic`）**：`3.50 → 7.60 → 7.65 →` **`8.40 / 10`（`CONDITIONAL_PASS`，累计 `+4.90`，明确无需 v4 重训，配合 2–4 种子 UI 安全门禁即可投产）**。

---

## 一、成品（Finished Artifacts）

### 1.1 双模型 vs 原版四行 24 图总览对比

![最终双模型黄金档 vs 原版事件总对比](../previews/event_lora_v3/audit_final_dual_models_vs_vanilla.jpg)

> 图序：Row 1 = 原版 Style A（官方） | Row 2 = **Model A v3 GOLD（`ep16, m=0.88, cfg=3.7`）** | Row 3 = 原版 Style B（官方） | Row 4 = **Model B v3 GOLD（`ep16, m=0.84, cfg=3.45`）**；橙线为 `DefaultEventLayout` 右侧 UI 边界（`x = 48.1%`）。

### 1.2 核心交付权重清单（全部 8 份已做 safetensors 头/字节偏移完整性校验，`dim=24, alpha=12, 1020 tensors`）

| 模型 | 触发词 | 推荐主权重（本地路径） | 字节数 | SHA-256 | 终审评分 | 状态 |
| :--- | :--- | :--- | :---: | :--- | :---: | :---: |
| **Model A v3** | `@sts2_ev_min` | `source_assets/event_lora_training/models_v3/sts2_event_minimal/sts2_event_minimal_anima_v3-000016.safetensors` | `76,621,656` | `6f35438a0abe02df92bb883bee2cde05a2bb175002a494d32784f5b6ad1f16f0` | **`8.65 / 10`** | **`PASS`** |
| **Model B v3** | `@sts2_ev_scenic` | `source_assets/event_lora_training/models_v3/sts2_event_scenic/sts2_event_scenic_anima_v3-000016.safetensors` | `76,621,312` | `6b826fd8134535cb6b076dbf8d70372bab20dadfab522ebf78c9152b82733b0d` | **`8.40 / 10`** | **`COND_PASS`** |

- 配套使用说明与 ComfyUI 配方模板已同步更新至 `source_assets/event_lora_training/README.md`；同目录下完整归档 `ep12 / ep14 / ep16 / ep18` 全套权重（含 `B ep18` 偏暗参考版）。

---

## 二、设计（Design & Specs）

### 2.1 分离训练动机与原版基准
- 经排查，项目原有 Colab 生图管线使用 `circlestone-labs/Anima` + Civitai 卡面 LoRA `sts2_cardart_anima_v2`（作者 `geoffery10`）；卡面 LoRA 与事件插画在构图（居中满幅 vs 左聚右空）与勾线（黑线描边 vs 无黑线哑光水粉）上存在先验冲突，因此不基于卡面 LoRA 二改，而是直接基于 **`anima-base-v1.0.safetensors`** 与 **100% 纯原版事件图**（严守第一手真实参考红线、零 AI 图混入）拆分为两个独立风格 LoRA：
  1. **Model A（`@sts2_ev_min`）**：21 张纯无黑线极简左舞台 + 大面积单一深色纯色底事件（`vp16x9 × 3` + `detail1x1 × 1` = 75% 精确视口占比）。
  2. **Model B（`@sts2_ev_scenic`）**：17 张纯无黑线丰富实景渐暗事件（16 张核心 `vp16x9 × 3` + `battleworn_dummy × 1` + `detail4x3 × 1`，彻底剔除右移污染的 `pano16x9`）。

### 2.2 四轮独立盲审演进与核心参数口径

| 轮次 | Model A | Model B | 关键根因发现与工程改造 |
| :---: | :---: | :---: | :--- |
| **R1 (`v1`)** | `4.50` (`FAIL`) | `3.50` (`FAIL`) | 混入 16 张原版重黑线/右越界异类 + `newest, masterpiece, best quality` 激活 Anima Danbooru 黑线先验 + `flow_shift` 错配（训 `1.0` / 推 `3.0`）+ Model B T4 `832×448`（`9.2%` 畸变）与 `pano16x9` 右溢。 |
| **R2 (`v2`)** | `7.90` (`+3.40`) | `7.60` (`+4.10`) | 1:1 笔触放大净化为 21/17 纯无黑线原版集、彻底删 Booru 标签与 `pano16x9`、改 `bucket_reso_steps=32` 实现精确 `1024×576`（`0.00%` 畸变）、对齐 `flow_shift=1.0`、`32 steps`。 |
| **R3 (`v3-raw`)** | `8.35` (`+0.45`) | `7.65` (`+0.05`) | 单调 `max(pixel, bg_rgb)` 抬升暗于底色的外缘剪影（`wellspring`/`infested_automaton`/`slippery_bridge`/`whispering_hollow`，零 1px 描边环）、无损微抬死黑基底（数据集 `r0=0%, L<3=0%`）、`dim=24/12`、`network_dropout=0.10/0.15`、`caption_dropout=0.12/0.15`、`keep_tokens=2`、`PngInfo` 全量内嵌。初测权重偏低（`0.78/0.74, cfg=3.3`）且提示词含 `"lifted"` 导致背景偏亮。 |
| **R4 (`v3-GOLD`)** | **`8.65` (`PASS`)** | **`8.40` (`COND_PASS`)** | 零重训黄金校准：去掉 `"lifted"`，锁定 **A: `m=0.88, cfg=3.7`**、**B: `m=0.84, cfg=3.45`**（`steps=32, flow_shift=1.0`）。 |

### 2.3 六维评分与量化中位数对照（终审 R4）

| 评估维度（等权 1/6） | Model A GOLD | Model B GOLD |
| :--- | :---: | :---: |
| 1. STS2 无黑线哑光水粉笔触还原 | **9.2** | **9.1** |
| 2. 深色留白与暗部纪律 | **8.7** | **8.7** |
| 3. 色板克制与明暗层次 | **8.6** | **8.0** |
| 4. 构图、体量与裁切边界 | **8.4** | **8.3** |
| 5. 右半区 UI 安全度（`x >= 48.1%`） | **9.8** | **8.1** |
| 6. 提示词遵循与结构连贯性 | **7.2** | **8.2** |
| **等权总分** | **`8.65 / 10` (`PASS`)** | **`8.40 / 10` (`COND_PASS`)** |

| 核心量化中位数（6 组未见过题材） | 原版 Style A | **Model A GOLD** | 原版 Style B | **Model B GOLD** |
| :--- | :---: | :---: | :---: | :---: |
| `bg_luma`（右缘底色亮度） | `9.3` (全量) / `13.9` (6参) | **`10.75`** | `16.1` (全量) / `15.35` (6参) | **`16.4`** |
| `ui_leak_row_pct`（逐行 UI 泄漏） | `0.03%` | **`0.00%`** (5/6 全零) | `1.17%` | **`0.06%`** (5/6 AAA) |
| `wcag_cream_p10`（对 `#FFF6E2`） | `17.71` | **`18.18`** | `16.18` | **`16.72`** |
| `cx_pct`（受光重心） | `27.6%` | **`28.2%`** | `29.8%` | **`24.7%`** |
| `crushed_L3_pct`（死黑裁切） | `0.00%` | **`0.01%`** (max `0.24%`) | `0.00%` | **`0.03%`** (max `0.06%`) |

### 2.4 剩余微瑕疵与投产守则
- **Model A (`8.65 PASS`)**：单主体较紧凑（`vp_active=3.45%`），进 `3440×1616` 打包前建议先经 `4x_foolhardy_Remacri` 超分；冷色极暗底偶有 `R=0` 通道截断（亮度无死黑），打包时可顺手将最低 `R` 抬至 `>= 4`；涉及杠杆比较物理或否定词（`"eyeless"`, `"no orange"`）时抽 2–4 个种子择优。
- **Model B (`8.40 COND_PASS`)**：5/6 达 100% WCAG AAA（`83.3%`，**高于原版 Style B 的 `75.0%`**）；仅差 `0.10` 分系单一种子 `misty_dock (10304)` 船灯落入 `x=48.0–58.7%`（`wcag_min=1.31`）及 `fungal_bank` 青色偏艳（`S40=94.8%`）。投产时请：**① 严禁套用 Model A 的缩小单色羽化打包器，改按 1:1 视口贴入 + 21:9 外扩；② 抽 2–4 种子并校验 `x95 <= 47.2%` 且 `wcag_min >= 4.5`；③ 开阔海天题材可将 `m` 微调至 `0.86–0.88` 并保留 `sharp horizon line across right half, bright cyan neon` 负向词。**

---

## 三、衍生物（Derivatives & Intermediate Assets）

### 3.1 Model A 校准前后对比（`m=0.78` → `m=0.88 GOLD`）
![Model A v3 校准对比](../previews/event_lora_v3/audit_modelA_v3_cal.jpg)

### 3.2 Model B 三档权重扫描（`m=0.74` / `m=0.84 GOLD` / `ep18 m=0.92`）
![Model B v3 四行权重对比](../previews/event_lora_v3/audit_modelB_v3_gold_4row.jpg)

### 3.3 历史基线演变留档（v1 → v2）
- v1 基线：`audit_modelA_v1_baseline.jpg` / `audit_modelB_v1_baseline.jpg`
- v2 纯无黑线版：`audit_modelA_v2_vs_vanilla.jpg` / `audit_modelB_v2_vs_vanilla.jpg`

### 3.4 中间资产与脚本路径
- 数据集构建脚本：`source_assets/event_lora_training/build_event_lora_datasets_v3.py`（另保留 `v1`/`v2` 版本与 `dataset_manifest_v3.json`）
- 纯原版 v3 数据集包：`source_assets/event_lora_training/sts2_event_lora_datasets_v3.zip`（`20.96 MB`）
- 历史权重留档：`models/`（v1）、`models_v2/`（v2）、`models_v3/`（v3 共 8 份）
- 完整 18 张带 11 键 `PngInfo` 校准原图与 JSON 指标：`source_assets/event_lora_training/previews_v3_cal/`

---

## 四、动画渲染 GIF 说明

本次交付物为**静态 2D 事件插画生成 LoRA 权重模型**，不涉及骨骼动画、着色器脉冲、VFX 粒子或 UI 动效，故无循环 `.gif` 渲染项。
