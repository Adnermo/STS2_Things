# 第三幕「征程」铁路线专属宝箱《海风黄铜行李箱》外观与演出交付（2026-12-07 · 2026-12-14 v2 透视精修）

## 摘要

为第三幕「征程（`ThingsJourney`）」**海滨铁路线**实装纯表现层专属宝箱 **《海风黄铜行李箱》（Coastal Steamer Trunk）**，并于 `2026-12-14` 完成 **v2 全链路双灭点 + `3×4` 针孔相机透视重构**。

- **纯表现零机制改动**：完全保留原生 `TreasureRoom` 与 `TreasureRoomRelicSynchronizer` 的单人（1 遗物 + 金币）与多人共享遗物投票流程，不触碰局内 RNG、存档字段或联机校验和。
- **严格仅限铁路线**：复用与 `JourneyEncounterRouter` / `JourneyCorridorRestSitePatch` 一致的 `JourneyRailwayPlan` 判定（`act is ThingsJourney && coord.row >= plan.StartRow && plan.IsRailStation(coord)`），同时覆盖中段宝箱站与铁路线 `?` 房随机到的宝箱房；**长廊线**及**全部非征程章节**保持 100% 原版宝箱与音效不变。
- **v2 透视统一精修（2026-12-14）**：消除 v1 的 4 项几何偏差（闭箱 `-2.78°` 地平线微倾与右侧过陡、箱内后左角 `P_RL` 平行偏移 `-90.5 px`、开盖顶沿偏离左灭点 `171.8 px` 且缺拱顶厚度、站台石板/钢轨与箱底扭转 `>10°` 及落定车票缺地面切向斜切），将闭箱、双壁箱内暗槽、3D 刚体旋转拱顶开盖、站台石板/钢轨、斜铰链轴与落地车票全部锁定至同一水平地平线 `0.00°` 的 `3×4` 针孔相机。
- **双版本全门禁零错误通过**：`v115.0` 与 `v111.1` 双版本 `Release` 均 **0 警告 0 错误**，共用重导 `STS2_Things.pck` 通过 **`verify_project.py --pck PASS`**、隔离 **`verify_pck.gd PASS`**、**`verify_fmod.py PASS`**、双版 Harmony **`PASS (3.3.0.0)`** 及原生 Godot 4.5.1 **Vulkan 1.4.341 Forward+ 探针 `200/200` 断言 `PASS`**（0 shader 报错、0 警告）。

---

## 视觉与实机循环预览

### v2 透视优化前后对照（Before v1 vs After v2 · Vulkan Forward+ 实录）

![透视优化前后对照](../previews/journey-rail-treasure-chest-perspective-before-after.png)

### 完整待机 → 悬停白边 → 开箱爆发 → 落票静置循环（v2 · `800×450 @ 20 FPS` · 94 帧）

![海风黄铜行李箱开箱完整循环](../previews/journey-rail-treasure-chest-loop.gif)

### 四态旗舰总览（闭箱待机 / 悬停白描边 / `t=0.42s` 爆发 / 开箱静置）

![海风黄铜行李箱四态总览](../previews/journey-rail-treasure-chest-hero.png)

### 开箱分镜与 `1P / 4P` 原生 UI 安全区对齐

![开箱分镜与单多人框体对齐](../previews/journey-rail-treasure-chest-sequence.png)

### 与原版第三幕「荣耀（Glory）」宝箱同视角对照

![与原版第三幕荣耀宝箱对照](../previews/journey-rail-treasure-chest-vs-vanilla.png)

---

## 设计与实现明细

### 1. v2 数学透视统一重构（[`tools/JourneyTreasureBuilder/build_rail_chest_assets.py`](../../tools/JourneyTreasureBuilder/build_rail_chest_assets.py)）

| 维度 | v1 问题诊断 | v2 数学解法与实测指标 |
| --- | --- | --- |
| **闭箱地平线与右侧坡度** | 原图存在 `-2.78°` 地平线倾斜，右侧沿 `-24.6°/-32.7°` 比原版 Act 3 偏陡，产生右上翘感 | 两面连续分片单应矫正（共享前右棱 `P_FR→B_FR` 接缝误差 `0.00 px`），将 `VP_L` / `VP_R` 对齐至严格水平 `y_H = 275.0`（`0.00°` 倾角），右侧柔和至 `-15.4°/-26.2°` 并采用预乘 Alpha 双线性采样保持 `green_leaks = 0` |
| **箱内暗槽与后铰链 `P_RL`** | `P_RL` 沿右侧平行平移，相对真实左/右灭点交点偏左 `90.5 px`，箱口呈反透视外扩 | 按 `P_RL = (P_FL→VP_R) ∩ (P_RR→VP_L)` 精确求解（误差 `0.00 px`），在 `3×4` 针孔相机（`W=3.40, D=1.65, H=1.00`, `max_err=3.95 px`）下投影近厚远薄的铜唇壁厚，并拆出受光不同的**内后壁 + 内左壁**与竖直内角暗折线 |
| **3D 拱顶开盖 `trunk_lid_open`** | `O_FL→O_FR` 偏离左灭点 `171.8 px`、缺少顶沿拱形外顶厚度，略显平板 | 绕真实后铰链轴 `(Z=D, Y=0)` 刚体旋转 `θ = 76.0°`（`VP_L` 误差由 `171.8 px → -3.78 px`），按真实拱高 `h_arch = 0.90` 投影顶沿弯曲木条/煤油蓝外顶冠、右侧真实闭箱端盖单应曲面映射、内凹菱格酒红丝绒与重力垂直下垂皮带舌 |
| **站台石板地面 `platform_pool`** | 俯角偏陡且钢轨与箱底 `B_FL→B_FR` 偏转 `>10°`，宛如斜垫杯垫 | 用真实 `3×4` 相机底面 `Y = -1.0` 单应映射石板、枕木、碎石道砟与钢轨，使轨道严格收敛至 `VP_L`、石板缝与枕木严格收敛至 `VP_R`，并与箱体以完全一致的 `0.94×` 比例 1:1 共面配准 |
| **开合铰链与落地车票** | 竖直缩放令斜铰链两角轻微漂移；落地车票仅纵向压扁未贴地平面 | [`NJourneyRailChestVisual.cs`](../../STS2_Things/Visuals/NJourneyRailChestVisual.cs) 改用沿 `HingeAngleRad = 0.07834 rad` 旋转的 `_lidClosedHingePivot` / `_lidOpenHingePivot` 锁定后铰链 `0.00 px` 漂移；接地阴影沿底边倾斜 `+9.5°`；3 张主角车票采用 `Transform2D(FloorAxisX, FloorAxisZ)` 真地平面切向透视并在落地末段平滑插值 |

### 2. 分层美术资产（15 张 RGBA PNG，共 `2.54 MiB`，全 `green_leaks = 0`）

原始一手原画归档于 [`source_assets/treasure/rail_chest/`](../../source_assets/treasure/rail_chest/)，全部运行时贴图位于 `res://images/rooms/journey_rail_treasure/`（黑 `#000000` / 白 `#FFFFFF` 双底色 Alpha 溢色检查均零绿边）：

- `platform_pool.png`（`1320×520`）、`trunk_closed.png` / `trunk_stroke.png` / `trunk_base.png` / `trunk_base_open.png` / `trunk_interior_cavity.png` / `trunk_lid_closed.png` / `trunk_lid_open.png`（均 `1218×804`）、`trunk_strap_left.png`（`69×148`）、`trunk_strap_right.png`（`78×162`）、`chest_shine.png`（`1040×680`）、`ticket_tag_hanging.png`（`145×300`）、`ticket_burst_{ochre,coral,teal}.png`（`220×140` / `190×131` / `220×132`）。

### 3. 黄铜着色器、演出与定制音效

- **着色器**：[`shaders/vfx/journey_rail_chest.gdshader`](../../shaders/vfx/journey_rail_chest.gdshader)（零 `fragment()` 提前 `return`、`varying vec4 v_modulate` 保色、仅扫暖金黄铜件）。
- **演出节点**：[`STS2_Things/Visuals/NJourneyRailChestVisual.cs`](../../STS2_Things/Visuals/NJourneyRailChestVisual.cs)（零 `_Draw()` 堆分配、`GradientTexture2D` 高斯羽化光影与蒸汽、海风阻尼摆行李牌、每 `8.6s` 微弱远车震颤、四拍蓄力→双扣爆星甩带+轻震屏→7 道水粉速度线与爆闪→铰链回弹→3 张车票地平面落定、`AnimOut` 纯 RGB 压暗零内部半透重影）。
- **路由补丁**：[`STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs`](../../STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs)（零 `#if`，6 个顶层薄 Harmony 补丁，仅在铁路箱开启瞬间线程局部单次抑制重复的 `Glory` 金属金库音效）。
- **定制物理合成音效**（[`tools/JourneyTreasureBuilder/build_rail_chest_sfx.py`](../../tools/JourneyTreasureBuilder/build_rail_chest_sfx.py) / [`STS2_Things/Audio/ThingsSfx.cs`](../../STS2_Things/Audio/ThingsSfx.cs)）：`rail_chest_hover-0{1,2}.wav`（`0.24s`）、`rail_chest_open-0{1,2}.wav`（`1.65s`，双扣弹开→皮带回甩→木盖启合→蒸汽嘶声→车票扑簌→`Dmaj9` 古铜风铃）。

---

## 构建产物与验证结果（2026-12-14 v2）

### 构建产物（版本保持 `3.3.0.0`，未改版本号）

| 产物 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `build/v115.0/STS2_Things.dll` | `7,926,272` | `711DAD0E82D368859D80C2B0BD72992BB6BEC4884AAD10C7EAF78E5CE0D5F65A` |
| `build/v111.1/STS2_Things.dll` | `7,876,096` | `23CD3C063E34532BD90FEFBFACB2E2719C2A09A6D8AA6204DEF9728D190D1B77` |
| `build/v115.0/STS2_Things.pck` | `695,886,220` | `1CF5447F9088E0AA3B654FFBBF17A7B1E4A17FCFE031218B5FF0D2D8B4F77893` |
| `build/v111.1/STS2_Things.pck` | `695,886,220` | `1CF5447F9088E0AA3B654FFBBF17A7B1E4A17FCFE031218B5FF0D2D8B4F77893` |

### 自动化门禁与探针

- `dotnet build -t:Rebuild -c Release`（`v115.0` & `v111.1`）：**`PASS`（均 0 警告 0 错误）**
- Godot 4.5.1 `--import` + `--export-pack 'STS2 PCK'`：**`PASS`（0 错误、0 违禁条目）**
- `scripts/verify_project.py --pck`：**`STS2_Things source audit: PASS`（全仓库零报错）**
- 隔离挂载 `scripts/verify_pck.gd`（15 PNG + 4 QOA + shader）：**`PASS`**
- `scripts/verify_fmod.py`：**`PASS`**
- 双版本 `scripts/verify-harmony-targets.ps1`（`v115.0` & `v111.1`）：**`PASS (3.3.0.0)`**（含 `Merchant bargain presence: PASS` 与 `SavedProperty 48 types: PASS`）
- 原生 **Vulkan 1.4.341 Forward+** 探针 [`tools/JourneyTreasureProbe/`](../../tools/JourneyTreasureProbe/)（NVIDIA GeForce RTX 5070 Laptop GPU）：**`PASS (200/200 断言)`**，0 警告 0 shader 报错：
  - `whiteStroke = 3933`（地面白边泄漏 `= 0`）
  - `burstSky = 0.259`
  - `baseDiff = 0.0219`（闭→开下箱体像素锁定）
  - `dimRatio = 0.472`（`AnimOut` 压暗比例）
- 实解码 GIF 抽帧校验：`journey-rail-treasure-chest-loop.gif`（`800×450`、`94` 帧 `@ 20fps`、`loop=0`、`3.33 MiB`）已重新解码并逐格目视复核。

### 验证边界

- 未修改 Steam 安装目录（`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`），未执行 Steam 客户端实机交互式点击测试。
