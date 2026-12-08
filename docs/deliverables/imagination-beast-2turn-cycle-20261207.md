# 想象之兽（`ThingsImaginationBeast`）全形态 2 回合切换浓缩交付

- **交付日期**：2026-12-07
- **模组基线版本**：`3.0.4.0`（未改动版本号、未安装至 Steam `mods/`、未发布至创意工坊 / GitHub / R2）
- **改造范围**：第三幕「征程」Boss **想象之兽** 全 **9 条招式序列**（星夜开篇 + 8 大画风循环）统一由 **3 回合/形态 → 2 回合/形态**（活跃 `MoveState` **`27 → 18`**），同步微调伤害（略微增强一点点）与格挡/力量节奏，并完成 `intentgraph.json`（22 个条件变体）、双语 `intentgraph` 本地化与原生回归探针全量同步。

---

## 1. 成品（Finished Artifacts）

### 1.1 运行时产物（`build/v114.0/`）

| 文件 | 大小（bytes） | SHA256 |
| --- | ---: | --- |
| `STS2_Things.dll` | `7,436,288` | `D70DF9CED0FEC254142A4A9516DD735D46C3EDFF9DCEBFDFBBCFC47117B1D638` |
| `STS2_Things.json` | `297` | `147D9C801AB2C7AED5E3D654F86FF1FD24815E066846987968C55AAD585B19D7` |
| `STS2_Things.pck` | `669,421,084` | `AA2BE51AE29DBA0734F7C016659543BC131423EDA0D05E78BD3C3CCCB56192F7` |

- `v111.1` 双版本 Release 隔离编译（`scratch\v111_out\`，验后已删除）：**PASS（`0` 警告 / `0` 错误，零 `#if`）**。

### 1.2 核心源码清单（14 个文件，严格隔离未碰同仓无关并发改动）

- **Boss 核心与轮换注释**
  - [`STS2_Things/Monsters/ThingsImaginationBeast.cs`](../STS2_Things/Monsters/ThingsImaginationBeast.cs)（保留实盘 `MinInitialHp = 515/550 (+25D)` 与 T1 `0% → 100%` 全长廊浸染）
  - [`STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs`](../STS2_Things/Monsters/ImaginationForms/ImaginationFormRotationBag.cs)（仅更新注释 `3-turn → 2-turn`）
- **8 大画风形态实现**
  - [`StarryNightImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/StarryNightImaginationForm.cs)
  - [`CollageImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/CollageImaginationForm.cs)
  - [`PicassoImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/PicassoImaginationForm.cs)
  - [`InkWashImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/InkWashImaginationForm.cs)
  - [`AeroImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs)
  - [`MaximalistImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs)
  - [`AsciiImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/AsciiImaginationForm.cs)
  - [`RealismImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/RealismImaginationForm.cs)
- **IntentGraph2 与双语本地化**
  - [`STS2_Things/intentgraph.json`](../STS2_Things/intentgraph.json)（仅替换 `STS2_Things.Monsters.ThingsImaginationBeast` 切片，前后 `416,120 B` / `175,976 B` 逐字节一致）
  - [`STS2_Things/localization/zhs/intentgraph.json`](../STS2_Things/localization/zhs/intentgraph.json)（仅更新 `things.imagination_beast.*` 中 8 个键）
  - [`STS2_Things/localization/eng/intentgraph.json`](../STS2_Things/localization/eng/intentgraph.json)（仅更新 `things.imagination_beast.*` 中 8 个键）
- **原生行为回归探针**
  - [`tools/CaveGodProbe/ImaginationBeastActionRegression.cs`](../tools/CaveGodProbe/ImaginationBeastActionRegression.cs)（`+268/-284` 行，覆盖 `VerifyImaginationBeastActions()` 全部 9 序列与 18 招断言；4000 行后独立离线视觉展示函数原样保留）

---

## 2. 设计与数值口径（Design & Specs）

### 2.1 已确认设计决策

1. **精简融合为 2 招**：每形态保留「标志起手 + 终结大招」演出（双尾猛击、厚涂连斩、星潮洪流炮、剪裁、棱镜折射、墨瀑、潮汐棱镜炮、万花筒管风琴炮、ANSI 溢出光束、深渊跃出等完整保留），将退役过渡招的格挡、力量、残影/活力、`潦草涂鸦` 与手牌侵蚀并入保留的 2 招中；**活跃 `MoveState` 由 27 精简为 18**。
2. **全部统一 2 回合**：星夜开篇（`T1–T2`）、星夜循环、拼贴、立体、水墨、千禧、极繁、字符、现实（高潮）共 **9 条序列** 全部 2 招一换；8–12 回合战斗可完整体验 **4–6 个画风世界**（原为 2–3 个）。
3. **伤害略微增强一点点**：基于实盘最新 3 回合基线（8 形态基础均值 `A0 15.12` / `A9 17.08` / `A9+D 18.96`），考虑 2 回合制下「全回合出手 + 每 2 回合稳定 +1 力量」对多段攻击的放大效应，将 8 形态基础 DPT 控制在 **`A0 15.19 (+0.4%)` / `A9 17.62 (+3.2%)` / `A9+D 19.81 (+4.5%)`**，避免无缩放删 Buff 回合导致的 `+50%` 暴涨；极繁去除 M1 重复 `HoardStrength`（离态蒸馏保留 `+1` 永久力量），现实维持 `0` 力量。

### 2.2 全 9 序列 18 招结构与意图槽位

```mermaid
flowchart LR
  Open["星夜开篇 T1-T2 (100%满染)"] --> Router["GrabBag 不重复轮换"]
  Router --> F1["星夜循环 (M1厚涂 -> M2星潮)"]
  Router --> F2["拼贴 (M1剪裁 -> M2重装)"]
  Router --> F3["立体 (M1错位斩 -> M2棱镜)"]
  Router --> F4["水墨 (M1泼墨 -> M2墨瀑)"]
  Router --> F5["千禧 (M1水波 -> M2气泡)"]
  Router --> F6["极繁 (M1镀金 -> M2万花筒)"]
  Router --> F7["字符 (M1脉冲 -> M2溢出)"]
  Router --> F8["现实 (M1寒潮 -> M2深渊)"]
  F1 --> Router
  F2 --> Router
  F3 --> Router
  F4 --> Router
  F5 --> Router
  F6 --> Router
  F7 --> Router
  F8 --> Router
```

| 序列（`IgActiveFormState`） | M1（起手） | M1 伤害 (`A0/A9 +D`) & 效果 | M2（终结切换） | M2 伤害 (`A0/A9 +D`) & 效果 | 退役招（保留兼容方法） |
| --- | --- | --- | --- | --- | --- |
| **星夜·开篇** (`0`) | `BRUSH_SWEEP_MOVE` | `11/13 (+2D)`；T1 瞬染 `100%`、`2` 涂鸦→抽牌、排 `2/3` 涂鸦侵蚀 | `STAR_TAIL_SLAM_MOVE` | `8×2 / 9×2 (+1D/击)`；`16/20 (+3D)` 挡、`+1` 力（A0/A9）、`1` 涂鸦→弃牌、切态 | `REWRITE_SURGE_MOVE` |
| **星夜·循环** (`1`) | `IMPASTO_TIDE_MOVE` | `5×3 / 6×3 (+1D/击)`；`24/28 (+4D)` 挡、`1` 涂鸦→抽牌、排 `2/3` 涂鸦侵蚀 | `STARRY_DELUGE_MOVE` | `16/19 (+2D)`；`+1 (+1D)` 力、`2` 涂鸦→弃牌（单态才排 `2` 侵蚀）、切态 | `MANIC_DRAFT_MOVE` |
| **拼贴** (`2`) | `SCISSOR_SNIP_MOVE` | `7×2 / 8×2 (+1D/击)`；`1` 涂鸦→弃牌、排 `2/3` 拼贴 | `CUTOUT_REBIND_MOVE` | `15/18 (+2D)`；`24/28 (+4D)` 挡、`+1` 力、切态 | `SCRAP_PATCHWORK_MOVE` |
| **立体** (`3`) | `PERSPECTIVE_CLEAVE_MOVE` | `5×3 / 6×3 (+1D/击)`；`1` 涂鸦→弃牌、排 `1/2` 解构 | `PRISM_REFRACT_MOVE` | `15/17 (+2D)`；`24/28 (+4D)` 挡、`+1` 力、切态 | `CUBIST_FACET_MOVE` |
| **水墨** (`4`) | `INK_CALLIGRAPHY_MOVE` | `14/16 (+2D)`；`1` 涂鸦→弃牌、排 `2/3` 留白 | `WATERFALL_INK_MOVE` | `17/20 (+2D)`；`24/28 (+4D)` 挡、`+1` 力（`0` 留白）、切态 | `CLOUD_BLANK_MOVE` |
| **千禧** (`5`) | `AQUA_RIPPLE_MOVE` | `5×3 / 6×3 (+1D/击)`；首至永久纯净 / 重入 `2/3 (+1D)` 活力、`1` 涂鸦→弃牌 | `BUBBLE_CASCADE_MOVE` | `15/17 (+2D)`；`26/30 (+4D)` 挡、`+1` 力、纯净兜底补施、切态 | `GLASS_AURORA_MOVE` |
| **极繁** (`6`) | `GILDED_MENAGERIE_MOVE` | `5×2 / 6×2 (+1D/击)`；攻后叠覆甲 `3/4`（底线人数+1）/荆棘 `2/3`/再生 `3/4`/人工 `1`/残影 `1`/活力 `3/4` + `1` 涂鸦→弃牌 | `KALEIDOSCOPE_FINALE_MOVE` | `12/14 (+2D)`（吃满极繁+活力）；`16/20 (+3D)` 挡、切态离场蒸馏 `+1` 永久力 | `WUNDERKAMMER_HOARD_MOVE` |
| **字符** (`7`) | `ASCII_PULSE_MOVE` | `7×2 / 8×2 (+1D/击)`；`1` 涂鸦→弃牌（入态已全手牌字符化） | `TERMINAL_OVERFLOW_MOVE` | `16/18 (+2D)`；`24/28 (+4D)` 挡、`+1` 力、切态 | `SYNTAX_COMPILE_MOVE` |
| **现实** (`8`) | `COLD_TIDE_MOVE` | `10×2 / 11×2 (+1D/击)`；`10/12 (+2D)` 挡、`1` 涂鸦→弃牌（`0` 力） | `ABYSSAL_BREACH_MOVE` | `20/23 (+2D)`；`16/20 (+3D)` 挡、切态解除祛魅 | `REALITY_CRUSH_MOVE` |

> **关键状态机细节**：
> - `TransitionToFormStyle` 在切态时会清理旧形态待施加队列，因此所有卡牌侵蚀队列（涂鸦/拼贴/解构/留白）均前移至 **M1**，确保玩家在每个形态的第 2 回合完整体验对应画风手牌机制。
> - 非星夜强开测试路径下，所有 **M1** 统一调用 `AdvanceOpeningPaintStageIfNeededAsync(1, ...)`，所有 **M2** 统一调用 `AdvanceOpeningPaintStageIfNeededAsync(3, ...)` 并保留 `if (!await ...)` 保护 `TriggerPaintSurgePulse`，确保 T2 准时切换 `_phase = FormCycle`。
> - 极繁 M1 在 `DamageCmd.Attack` **之后** 施加 `VigorPower (3/4)` 与 `BlurPower (1)`，确保活力不被 M1 消耗、完整传递到 M2 `KALEIDOSCOPE_FINALE_MOVE`。

### 2.3 新旧 DPT 与格挡/累计真实伤害对比（对照 2026-12-07 实盘基线）

| 序列 | 基础 DPT `A0` (3T → 2T) | 基础 DPT `A9` (3T → 2T) | 基础 DPT `A9+D` (3T → 2T) | 每回合均挡 `A0 / A8+` (3T → 2T) |
| --- | --- | --- | --- | --- |
| 星夜·开篇 | `12.67 → 13.50 (+6.6%)` | `14.33 → 15.50 (+8.1%)` | `15.67 → 17.50 (+11.7%)` | `8.0/9.3 → 8.0/10.0` |
| 星夜·循环 | `15.33 → 15.50 (+1.1%)` | `17.67 → 18.50 (+4.7%)` | `19.67 → 21.00 (+6.8%)` | `14.0/16.7 → 12.0/14.0` |
| 拼贴 | `14.33 → 14.50 (+1.2%)` | `16.00 → 17.00 (+6.2%)` | `17.67 → 19.00 (+7.5%)` | `13.3/16.0 → 12.0/14.0` |
| 立体 | `15.00 → 15.00 (+0.0%)` | `17.00 → 17.50 (+2.9%)` | `19.00 → 20.00 (+5.3%)` | `13.3/16.0 → 12.0/14.0` |
| 水墨 | `15.33 → 15.50 (+1.1%)` | `17.67 → 18.00 (+1.9%)` | `19.33 → 20.00 (+3.4%)` | `14.0/16.7 → 12.0/14.0` |
| 千禧 | `15.00 → 15.00 (+0.0%)` | `17.00 → 17.50 (+2.9%)` | `19.00 → 20.00 (+5.3%)` | `15.3/18.0 → 13.0/15.0` |
| 极繁* | `12.00 → 11.00 (-8.3%)` | `13.33 → 13.00 (-2.5%)` | `15.00 → 15.00 (+0.0%)` | `8.7/10.0 → 8.0/10.0` |
| 字符 | `14.67 → 15.00 (+2.3%)` | `16.33 → 17.00 (+4.1%)` | `18.00 → 19.00 (+5.6%)` | `13.3/16.0 → 12.0/14.0` |
| 现实 | `19.33 → 20.00 (+3.4%)` | `21.67 → 22.50 (+3.8%)` | `24.00 → 24.50 (+2.1%)` | `12.0/14.7 → 13.0/16.0` |
| **8 形态均值** | **`15.12 → 15.19 (+0.4%)`** | **`17.08 → 17.62 (+3.2%)`** | **`18.96 → 19.81 (+4.5%)`** | **`13.00/15.50 → 11.75/13.88`** |

*\*极繁零初始力量下计入「极繁主义」能力种数加成与活力后的实际 DPT：`A0 17.67 → 18.50 (+4.7%)`，`A9 19.33 → 21.00 (+8.6%)`。*

**全排列累计真实伤害模拟**（星夜开篇 + 6 常规形态全排列，计入逐回合力量成长 + 极繁加成 + 活力）：

| 截止回合 | `A0` 累计真实伤害 | `A9` 累计真实伤害 |
| --- | --- | --- |
| `T1–T6` | `90.7 → 99.8 (+10.1%)` | `106.5 → 113.5 (+6.6%)` |
| `T1–T8` *(旧 3T 落 Buff 谷底)* | `121.6 → 141.0 (+16.0%)` | `142.9 → 159.5 (+11.6%)` |
| `T1–T10` | `168.2 → 185.3 (+10.2%)` | `196.6 → 208.7 (+6.2%)` |
| `T1–T12` *(旧 3T 落 Buff 谷底)* | `203.1 → 232.8 (+14.6%)` | `236.6 → 261.0 (+10.3%)` |

---

## 3. 衍生物与兼容保留（Derivatives & Intermediate Assets）

- 本轮为**纯状态机、数值、IntentGraph2 图谱与本地化节奏改造**，**未改动**任何 Spine 骨骼/贴图、着色器、粒子 VFX、FMOD 音频或卡牌美术，故无新增中间贴图/着色器衍生物。
- 9 个退役招式的 ID 常量、数值属性、`internal`/`private` `Execute*MoveAsync` 方法与 `localization/{zhs,eng}/monsters.json` 标题键均完整保留，避免破坏 `ImaginationBeastActionRegression.cs` 下半部离线视觉展示脚本及既有反射入口。
- `intentgraph.json` 全部 **22 个条件变体**（`0..3` 图鉴总图 `27 → 18` 节点、`4..21` 战斗内单形态过滤 `3 → 2` 节点）已清除 9 个退役招式，重锚 `/STARRY_DELUGE_MOVE`、`/WATERFALL_INK_MOVE`、`/IMPASTO_TIDE_MOVE`、`/PERSPECTIVE_CLEAVE_MOVE`、`/COLD_TIDE_MOVE` 标签并按 M2 意图图标数对齐 `x` 偏移（2 意图 `2.05` / 3 意图 `2.69` / 4 意图 `3.33`）。

---

## 4. 动画渲染 GIF 与验证边界

- **GIF 说明**：本轮未修改任何骨骼动画帧、着色器、粒子特效或切态波形，既有形态演出与《大梦初醒》死亡闪回保持原样（可参阅既有归档 [`imagination-beast-death-flashback-20261205.md`](imagination-beast-death-flashback-20261205.md) 与 [`imagination-beast-realism-20261205.md`](imagination-beast-realism-20261205.md)）。
- **已执行验证**：
  - `python scripts/verify_project.py`：`STS2_Things source audit: PASS`（`intentgraph.json` 契约 `0` 错误，双语 `398/398` 键一致，`0` 孤立键）
  - 22 变体 × 18 招 `intentOverrides` 槽位数与 C# 实盘 `MoveState` 意图数组交叉核对：**PASS**
  - `scripts/build.ps1 -TargetVersion v114.0`：**PASS（`0` 警告 / `0` 错误）** — `source audit`、`FMOD audit`、`PCK runtime asset contract`、`BaseLibBridge (0w/0e)`、`Merchant bargain presence`、`Unified SavedProperty (47 types)`、`Harmony target probe (3.0.4.0)` 全绿
  - `v111.1` Release `dotnet build`（隔离输出目录已清理）：**PASS（`0` 警告 / `0` 错误，16.22s，零 `#if`）**
  - `scripts/test-imagination-beast.ps1 -TargetVersion v114.0`：**PASS（`0` 警告 / `0` 错误，`TreatWarningsAsErrors=true`，`ThingsImaginationBeast action regression: PASS`）**
- **剩余未测边界**：
  - 均为离线构建与原生探针验证，**未**启动 Steam 实机对局、**未**运行真实 `intentgraph2` Mod UI 截图排版复核、**未**执行真实联机回环、**未**安装至 Steam `mods/` 目录或发布到任何外部平台。
