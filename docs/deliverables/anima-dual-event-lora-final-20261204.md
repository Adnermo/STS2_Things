# Anima 双风格原版事件插画 LoRA（终版交付：Model A `v5` & Model B `v4-R6`）

- **交付日期**：2026-12-04
- **底座架构**：`circlestone-labs/Anima`（`anima-base-v1.0.safetensors` + `qwen_3_06b_base.safetensors` + `qwen_image_vae.safetensors`）
- **数据合规性**：**100% 纯原版第一手无黑线 PNG**（`STS2-V111/images/events/`，**0 张 AI 生成图混入**），经两轮独立盲审逐文件核验
- **算力与成本**：全程通过本机 `colab.exe` CLI 执行（禁用浏览器）；总计 5 轮训练 + 6 轮独立零上下文盲审 + ~200 张验证/高清图，**累计消耗仅 `~43.5 CU`**（本轮 v4 双训 + v5 重训 + 151 张图仅 **`11.65 CU`**，得益于 Turing `fp16` Tensor Core 8.3× 推理提速）；**所有 Colab 实例已释放（`Usage rate: 0.00/hr`，余额 `2,450.91 CU`）**

---

## 1. 最终推荐生产权重

| 模型 | 触发词 | 推荐 Checkpoint | 秩 | 文件大小 | Tensors | SHA-256 | 推荐配方 |
| :--- | :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| **Model A（极简纯色留白）** | `@sts2_ev_min` | `models_v5/sts2_event_minimal_anima_v5-000016.safetensors` | `24/12` | `76,622,368 B` | `1,020` | `3cf215f9e7aeb8d554f70365afc65e24128f51e5618bcd41f51742f500e65ad8` | `m=0.88`, `cfg=3.10`, `steps=36`, `shift=1.0` |
| **Model B（丰富全景渐暗）** | `@sts2_ev_scenic` | `models_v4/sts2_event_scenic_anima_v4-000018.safetensors` | `32/16` | `102,115,192 B` | `1,020` | `4ffe4d28ed4e7fb980c97159dd325524a7b5a59b35cd183cb7f69cd3a2e709c7` | `m=0.825`（景深均衡）/ `0.85`（极致 UI 安全）, `cfg=3.15`, `steps=36`, `shift=1.0` |

*权重根目录：`source_assets/event_lora_training/`（完整校验清单见 `models_v5/checksums_v5.json` 与 `models_v4/checksums_v4.json`）。*

---

## 2. 六轮独立零上下文盲审演进总表

> **口径透明说明**：R1–R4 采用 `n=6` 单组固定种子评估；从 **R5 起大幅收紧为严苛的 `n=18` 连续无筛选种子口径**，并新增右侧全景景深 `det>6%`、全 UI 框最差单像素 `wcag_min`、`s40>75%` / `ch40>100` 峰值计数与全分辨率逐项物理核查。所有 6 轮盲审均由全新无对话历史的 `research` 子代理独立完成。

| 轮次 | 盲审口径 | Model A (`@sts2_ev_min`) | Model A 结论 | Model B (`@sts2_ev_scenic`) | Model B 结论 |
| :---: | :--- | :---: | :---: | :---: | :---: |
| **R1 (`v1`)** | `n=6` 单种子 | `4.50 / 10` | `FAIL` | `3.50 / 10` | `FAIL` |
| **R2 (`v2`)** | `n=6` 单种子 | `7.90 / 10` | `COND_PASS` | `7.60 / 10` | `COND_PASS` |
| **R3 (`v3-raw`)** | `n=6` 单种子 | `8.35 / 10` | `COND_PASS` | `7.65 / 10` | `COND_PASS` |
| **R4 (`v3-GOLD`)** | `n=6` 单种子 | `8.65 / 10` | `PASS` | `8.40 / 10` | `COND_PASS` |
| **R5 (`v4`)** | **`n=18` 全量无筛选** | `7.92 / 10` (`m0.96`) / `8.07` (`m0.90 n=6`) | `COND_PASS` | `8.07` (`m0.85`) / `8.30` (`m0.82`) | `COND_PASS` |
| **R6（终版）** | **`n=18` 全量无筛选** | **`8.27`（原始）/ `8.42`（+`brazier_fix`）** | `COND_PASS`（前 5 轴 `8.4–9.5` 全过） | **`8.03 / 10`**（`s40/ch40` `0/18` 过艳） | `COND_PASS`（AA `83.3%`） |
| **R6（终版）** | **2 阶段生产门控 (Best-of-3)** | **`8.67` → `8.73`***（`100% AAA`） | `COND_PASS`（仅轴 6 底座物理 `7.4`） | **`8.65`**（纯 `1024p`）/ **`8.62`**（含 `1280p` 菌库） | **`PASS`（全轴 `≥7.95`, `100% AA`）** |

*\*Model A 终版展示集与 1080p 排版图已按 R6 盲审建议将 `s2_ink_crab`（双蟹）替换为 `s1_ink_crab`（单蟹 `7.8`）、`s0_stone_mirror`（白裂）替换为 `s1_stone_mirror`（真金缮 `9.3`），并修正所有文案与画面严格一致。*

---

## 3. R6 终审六维打分与核心量化指标

### 3.1 六维打分（`0.0–10.0` 等权均值）

| 维度 | A `v5` 原始 18 | A `v5` 15+3 修正 | **A `v5` 2 阶段展示** | B `v4-R6` 原始 18 | B `v4-R6` 纯 `1024p` 展示 | **B `v4-R6` 2 阶段展示** |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| 1. 画风还原度 | `8.7` | `8.9` | **`9.0`** | `8.8` | `9.0` | **`9.0`** |
| 2. 暗底与阴影纪律 | `8.3` | `8.6` | **`8.7`** | `7.9` | `8.6` | **`8.6`** |
| 3. 色彩克制 | **`9.0`** | `8.5` | **`8.7`** | **`9.1`** | **`9.2`** | **`9.1`** |
| 4. 构图与体量 / 景深 | `8.0` | `8.4` | **`8.7`** | `7.6` | `8.3` | **`8.3`** |
| 5. 右侧 UI 安全 | **`9.5`** | **`9.3`** | **`9.9`** | `7.9` | **`9.0`** | **`8.7`** |
| 6. 提示词与物理连贯 | `6.1` | `6.8` | `7.0` (`7.4` 换选后) | `6.9` | `7.77` | **`7.95 / 8.0`** |
| **等权总分 (`÷6`)** | **`8.27`** | **`8.42`** | **`8.67` (`8.73`)** | **`8.03`** | **`8.65`** | **`8.62`** |

### 3.2 相对旧版的关键工程突破

- **Model A `v5` vs `v4_gold`（全 18 种子无筛选）**：
  - 剔除 8 张 `act=2.7%–6.6%` 微型点状原图的 `vp16x9` 构图（全部 21 张保留在 `detail1x1` 笔触桶），回归 `dim=24/12`：`act` 均值 **`2.65% → 7.39%`（×2.8）**，微缩计数 `tiny < 2.7%` **`9/18 → 0/18`**；
  - 色彩过艳峰值 `s40 > 75%` **`5/18 → 0/18`**，`ch40 > 100` **`6/18 → 0/18`**（`s40=49.4%`）；
  - 红通道裁切 `r0` 对比 `v3`（`36.31%` 中位 / `94.98%` 最大）清零至 **`0.042%`（15+3 版最大 `0.15%`）**；
  - `brass_scale` 3/3 恢复完整双臂双挂盘、`stone_mirror` 3/3 恢复平贴翡翠镜片（零 3D 翡翠蛋）、`cracked_hourglass` 3/3 恢复双球细腰沙漏；
  - `iron_brazier` 独立对照实验证实背景教堂窗源自正向词 `"tall arched window panels set into iron mullions"`，移除后 3/3 还原为独立三脚铁火盆 + 零橙色火星（`orange_px = 0`）。
- **Model B `v4-R6` vs `v3-GOLD` & `v4_gold`**：
  - 剔除带黑橙贴纸描边与平直亮地平线的 `battleworn_dummy`（16 张纯无黑线分层 `muted×5 / core×3 / vivid_wide×1`），`m=0.825, cfg=3.15`：`s40` **`70.8% (v3) / 65.1% (v4_gold) → 51.5%`**（**`0/18` >75%，`0/18` `ch40>100`**，对齐原版 `50.1%`）；
  - `r0` 较 `v4_gold`（最大 `41.67%`）暴降 **30 倍**至 **`0.078%`（展示集 `0.000%`）**；
  - 右侧低对比全景景深 `det>6%` 从 `v4_gold` 的 `20.9%` 恢复至 **`43.0%`（16/18 > 6%，对齐原版 `42.7%`）**；
  - `alchemist_greenhouse` 达 **3/3 原版级（`9.2/10`, 3/3 AAA）**，`sunken_library` 3/3 讲台落地（消除悬浮书），`clock_vault` 3/3 恢复绿松石珐琅钟摆盘。

---

## 4. 终审视觉验收板

### 4.1 双模型 2 阶段展示 vs 纯原版参考（四行 24 图）
![双模型终极对比](../previews/event_lora_final/audit_final_v5A_v4B_vs_vanilla.jpg)

### 4.2 离线 `1920×1080` 原生字体与 9-slice 按钮排版模拟（非游戏实机截图）
![Model A v5 1080p 原生排版模拟](../previews/event_lora_final/audit_final_ui_mockups_modelA_v5_3x2.jpg)
![Model B v4-R6 1080p 原生排版模拟](../previews/event_lora_final/audit_final_ui_mockups_modelB_v4r6_3x2.jpg)

### 4.3 原生高分辨率 `1280×704` 直出样张（`steps=38`，零超分）
![原生 1280x704 高清直出](../previews/event_lora_final/audit_hires_1280x704_showcase_2x4.jpg)

> **高清直出实测结论（R6 审定）**：两套 LoRA 无需重训即可在 `1280×704` 保持极锐利的哑光水粉笔触与克制色域（**`8/8 AA`, `7/8 AAA`, `r0 ≤ 0.07%`**）。4/8 为顶级成品（`B_alchemist_greenhouse`、`A_stone_mirror`、`B_fungal_bank` 精准 3 宝箱、`B_misty_dock`），其余 4/8 存在底座构图瑕疵（`A_brass_scale` 倾角反转、`A_cracked_hourglass` 矩形切边 `seam=10.8`、`A_ink_crab` 紫瓶与浮环、`B_sunken_library` 灯绳穿书）。**生产推荐先在 `1024×576` 定构图，再过 `4x_foolhardy_Remacri.pth` 或 `1280×704` 配合 2 阶段门控。**

### 4.4 无筛选 18 种子透明审计与 `iron_brazier` 提示词对照
![Model A v5 18 种子（含独立火盆对照）](../previews/event_lora_final/audit_modelA_v5_18seeds_with_brazier_fix.jpg)
![iron_brazier 提示词对照](../previews/event_lora_final/audit_modelA_v5_brazier_prompt_fix.jpg)
![Model A v5 单变量消融](../previews/event_lora_final/audit_modelA_v5_ablation.jpg)
![Model B v4-R6 无筛选 18 种子](../previews/event_lora_final/audit_modelB_v4_r6_18seeds.jpg)

---

## 5. R6 后置本地修复清单

1. **展示图与文案 100% 对齐**：将 Model A 展示/排版中的 `s2_ink_crab`（双蟹）替换为 `s1_ink_crab`（单蟹 `Wmin=17.49 AAA`），`s0_stone_mirror`（白裂）替换为 `s1_stone_mirror`（真金缮 `Wmin=17.93 AAA`），并微调 Model B 菌库/齿轮库描述词与实际像素严格一致。
2. **修复 `3440×1616` 全景打包边缘拉丝 & 保留元数据**：新增可复用脚本 `source_assets/event_lora_training/pack_event_3440x1616.py`，将全景模式 1D 像素复制改为**高斯柔化暗角余弦羽化外扩**（彻底消除 `y=0..100` 铁艺肋条 90° 竖向拉丝），并自动将 `PngInfo` 溯源键写入成品 `3440×1616` RGBA PNG（`previews_final_showcase/packed_3440x1616/`）。
3. **清理临时文件**：移除已解压完毕的 9 个临时下载预览 zip 与切片目录；保留 `datasets_v3/v4/v5` 压缩包与全部 `models_v1..v5` 权重归档。

## 6. 已知底座边界与使用建议

- **为什么无需继续盲目重训**：两套 LoRA 负责的 **画风、暗底纪律、色彩克制、主体体量/右侧景深、UI 安全** 五大维度均已达 **`8.3–9.9 / 10`**（盲审明确结论：*“weights are ready for production use — do NOT retrain blindly”*）。剩余扣分集中在 Anima 2B 底座纯文生图（`txt2img`）的复杂力学与精确计数（如非对称天平力矩倾角、横卧空心钟裙、精确 `>=3` 宝箱），实际制作复杂事件时建议用**粗灰阶草图 `img2img`** 锁定轮廓，再由本 LoRA 上色出原版质感。
- 若需更高原生分辨率训练，待 Colab L4/A100 非高峰释放后可直接复用自适应脚本一键切换原生 `bf16 + resolution=1024`。
