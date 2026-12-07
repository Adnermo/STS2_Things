# 第三幕「征程」铁路线专属宝箱《海风黄铜行李箱》外观与演出交付（2026-12-07）

## 摘要

为第三幕「征程（`ThingsJourney`）」**海滨铁路线**实装纯表现层专属宝箱 **《海风黄铜行李箱》（Coastal Steamer Trunk）**，覆盖手绘分层原画、原版对齐纯黑虚空站台石板地面、复古黄铜扫光着色器、多段物理开箱动画、蒸汽/车票/星芒粒子演出与定制物理合成音效。

- **纯表现零机制改动**：完全保留原生 `TreasureRoom` 与 `TreasureRoomRelicSynchronizer` 的单人（1 遗物 + 金币）与多人共享遗物投票流程，不触碰局内 RNG、存档字段或联机校验和。
- **严格仅限铁路线**：复用与 `JourneyEncounterRouter` / `JourneyCorridorRestSitePatch` 一致的 `JourneyRailwayPlan` 判定（`act is ThingsJourney && coord.row >= plan.StartRow && plan.IsRailStation(coord)`），同时覆盖中段宝箱站与铁路线 `?` 房随机到的宝箱房；**长廊线**（后续可接《馆藏星盘画匣》）及**全部非征程章节**保持 100% 原版宝箱与音效不变。
- **双版本原生验证通过**：`v114.0` 与 `v111.1` 双版本 `Release` 均 **0 警告 0 错误**，共用重导 `STS2_Things.pck` 通过隔离 `verify_pck.gd` 与 `verify_fmod.py`，双版 Harmony 目标探针 `PASS (3.0.3.0)`，原生 Godot 4.5.1 **Vulkan 1.4.341 Forward+ 探针 `200/200` 断言 `PASS`**（0 shader 报错、0 警告）。

---

## 视觉与实机循环预览

### 完整待机 → 悬停白边 → 开箱爆发 → 落票静置循环（Vulkan Forward+ 实录 · `800×450 @ 20 FPS` · 94 帧）

![海风黄铜行李箱开箱完整循环](../previews/journey-rail-treasure-chest-loop.gif)

### 四态旗舰总览（闭箱待机 / 悬停白描边 / `t=0.42s` 爆发 / 开箱静置）

![海风黄铜行李箱四态总览](../previews/journey-rail-treasure-chest-hero.png)

### 开箱分镜与 `1P / 4P` 原生 UI 安全区对齐

![开箱分镜与单多人框体对齐](../previews/journey-rail-treasure-chest-sequence.png)

### 与原版第三幕「荣耀（Glory）」宝箱同视角对照

![与原版第三幕荣耀宝箱对照](../previews/journey-rail-treasure-chest-vs-vanilla.png)

---

## 设计与实现明细

### 1. 分层美术资产（15 张 RGBA PNG，共 `2.75 MiB`，0 绿边泄漏）

原始一手原画归档于 [`source_assets/treasure/rail_chest/`](../../source_assets/treasure/rail_chest/)，由 [`tools/JourneyTreasureBuilder/build_rail_chest_assets.py`](../../tools/JourneyTreasureBuilder/build_rail_chest_assets.py) 精确切分、调色并输出至 `res://images/rooms/journey_rail_treasure/`（全部通过黑 `#000000` / 白 `#FFFFFF` 双底色 Alpha 溢色检查，`green_leaks = 0`）：

| 贴图 | 尺寸 | 用途 |
| --- | --- | --- |
| `platform_pool.png` | `1320×520` | 2.54:1 扁椭圆风化青石站台板 + 枕木 + 碎石道砟/钢轨/锈钉 + 顶灯暖光池，外缘有机干刷羽化融入 `#000000` 虚空 |
| `trunk_closed.png` | `1218×804` | 闭箱完整海风煤油蓝帆布拱顶行李箱（栗木压条、做旧黄铜护角与直斜铜唇缝、中央锁孔、右侧铜环拉手、双鞍褐皮带、零乱码灯塔/罗盘/海浪/落日图标贴纸） |
| `trunk_stroke.png` | `1218×804` | 仅包覆闭箱轮廓的纯白 `#FFFFFF` 外扩贴纸描边（严格对齐原版 `act3_stroke`，不描边地面） |
| `trunk_base.png` / `trunk_base_open.png` | `1218×804` | 沿实测铜唇缝（`P_FL→P_FR→P_RR`）像素锁定切分的下箱体；`trunk_base_open` 清除双扣带覆盖区并补绘铜唇磨损槽，开盖甩带 **零双扣重影** |
| `trunk_interior_cavity.png` | `1218×804` | 透视匹配的 3D 下沉暗槽，内壁铺贴**纯酒红菱格丝绒**（避免与箱盖地图重复），中央微暖余晖 |
| `trunk_lid_closed.png` | `1218×804` | 外拱顶盖（带 2.5px 防缝重叠），用于 `0°→45°` 启缝掀升阶段 |
| `trunk_lid_open.png` | `1218×804` | 锚定后铰链 `P_RL→P_RR` 的展开拱顶盖：曲面透视映射真实酒红菱格丝绒、黄铜铆钉、交叉香槟金丝带、弯月海浪明信片与海滨折页铁道路线图，右侧弧形端盖由闭箱实绘端盖真实曲面映射而成 |
| `trunk_strap_left.png` / `trunk_strap_right.png` | `69×148` / `78×162` | 解扣后独立弹簧摆动的鞍褐皮带与黄铜扣舌 |
| `chest_shine.png` | `1040×680` | 梯形暖金光柱（`#FFF0A8 → #F6BD44 → 透明`），叠乘柔和水粉斜光线 |
| `ticket_tag_hanging.png` | `145×300` | 右侧铜环悬挂的做旧奶白罗盘海浪行李牌（麻绳环与铜鸡眼内孔全净镂空） |
| `ticket_burst_{ochre,coral,teal}.png` | `220×140` / `190×131` / `220×132` | 零文字打孔车票与邮票（赭金蒸汽轮车票、珊瑚月灯锯齿邮票、海青三浪快车票） |

### 2. 黄铜光泽着色器与多段演出

- **着色器**：[`shaders/vfx/journey_rail_chest.gdshader`](../../shaders/vfx/journey_rail_chest.gdshader)（零 `fragment()` 提前 `return`；使用 `varying vec4 v_modulate` 保留调制色，避免 Godot 4 `COLOR` 二次自乘压暗）：按暖金像素掩码仅对黄铜护角、铜唇、铆钉、锁扣与拉手施加周期性斜向提灯高光扫掠、悬停暖吻与开箱瞬间闪光。
- **演出节点**：[`STS2_Things/Visuals/NJourneyRailChestVisual.cs`](../../STS2_Things/Visuals/NJourneyRailChestVisual.cs)（挂载于原生 `%Chest` / `NTreasureButton` 内部并隐藏 `%ChestVisual`，零 `_Draw()` 堆分配）：
  - **待机**：海风双频驱动行李牌二阶阻尼摆（`ω_n=5.4, ζ=0.26`）、每 `8.6s` 一次微弱远处快车震颤、黄铜斜向扫光、按 `ActFloor` 确定的极淡怀旧邮戳环（1–2 枚，纯视觉哈希不耗局内 RNG）、20 粒暖金提灯浮尘与 8 道低空海雾。
  - **悬停**：`#FFFFFF` 贴纸白边平滑淡入、底边锚定轻微上提（`1.018×`）、铜唇与锁孔呼吸金光、行李牌轻晃与上升沿 `RailChestHover` 音效。
  - **开箱演出**：
    - `0.00–0.11s`：底边锁定蓄力下压（`(1.046, 0.922)`）、锁孔蓄光、微颤；
    - `0.11–0.21s`：双铜扣火星迸射、双皮带解扣弹簧外甩（最终自然垂落 `-14.3°/+13.2°`）、铜唇泄出炽金光缝、触发轻量 `ScreenShake(Weak, Short)`；
    - `0.21–0.39s`：外盖翻转交接配 7 道尖锐水粉奶金速度线与高斯羽化香槟金爆闪、`trunk_lid_open` 展开过冲 `1.135×`、暖金光柱升腾、16 团软边机车蒸汽云、28 枚四角星芒、9 张 3D 翻滚飘落车票与行李牌大幅甩摆；
    - `0.39–1.45s`：厚重箱盖铰链阻尼回弹归稳，**3 张主角车票**以透视压扁姿态+接触投影永久落定在站台石板上。
  - **选遗物压暗与还原**：`AnimOut` 采用纯 RGB 衰减至 `0.50×`（`alpha=1.0`，适配纯黑 `#000000` 虚空背景，彻底避免分层子节点半透穿帮），光柱同步柔隐对齐原版 `shine_fade`；`AnimIn` 于 `0.30s` 恢复全亮展示丝绒内衬与落定车票。
- **路由与生命周期补丁**：[`STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs`](../../STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs)（零 `#if`，6 个薄顶层 Harmony 补丁：`NTreasureButton.{Setup,UpdateChestSkin,AnimOut,AnimIn}`、`NTreasureRoom.OnChestButtonReleased`、`SfxCmd.Play` 线程局部单次抑制仅拦截铁路箱开启瞬间重复的 `Glory` 金属金库音效）。

### 3. 定制物理合成音效（44.1 kHz 立体声 QOA）

由 [`tools/JourneyTreasureBuilder/build_rail_chest_sfx.py`](../../tools/JourneyTreasureBuilder/build_rail_chest_sfx.py) 生成并登记于 [`STS2_Things/Audio/ThingsSfx.cs`](../../STS2_Things/Audio/ThingsSfx.cs) 与 [`scripts/verify_pck.gd`](../../scripts/verify_pck.gd)：

- `res://sfx/journey/rail_chest_hover-0{1,2}.wav`（`0.24s`，峰 `-10.5 dBFS`）：轻脆黄铜搭扣轻响 + 纸牌微拂。
- `res://sfx/journey/rail_chest_open-0{1,2}.wav`（`1.65s`，峰 `-2.5 dBFS`）：双黄铜扣弹开 → 皮带啪嗒回甩 → 中央锁扣 → 木箱启盖闷响 → 温暖蒸汽嘶声 → 硬卡纸车票扑簌 → 后铰链回弹 → 与征程休整室 BGM 同调的 `Dmaj9` 古铜风铃余韵。

### 4. 首轮 Vulkan 实机审图检出与即时精修

1. 修复 `journey_rail_chest.gdshader` 未通过 `varying v_modulate` 传递 `COLOR` 导致的贴图二次相乘压暗；
2. 将地面暖光池、接触投影、爆闪椭圆与机车蒸汽由硬边多边形/圆改为 `GradientTexture2D` 高斯羽化径向贴图；
3. 将 `AnimOut` 压暗由子节点 Alpha 改为纯 RGB 衰减（消除内部暗槽/石板半透重影，实测 `dimRatio = 0.653 → 0.475`）；
4. `trunk_interior_cavity.png` 改为纯酒红菱格丝绒平铺，避免下箱暗槽重复出现箱盖折页地图；
5. 修复 `verify_pck.gd` 中 `_fail(...)` 调用与探针 `SetProcess(false)` 置于 `AddChild` 之后。

---

## 构建产物与验证结果

### 构建产物（版本保持 `3.0.3.0`，未改版本号）

| 产物 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `build/v114.0/STS2_Things.dll` | `7,257,088` | `D6F929EDF9F2756C3BD412264DE26E187E2D0264ADFD11E441C8C30B21694570` |
| `build/v111.1/STS2_Things.dll` | `7,208,448` | `B644F07D04A665001E0A1BC332534E95F439D15A6FB72DE05E3FF00C13B6E70F` |
| `build/v114.0/STS2_Things.pck` | `669,189,004` | `AECF7BA8292C31323F4DA4BB857639CD92C680A59DEA8C1440D611E56634B0FC` |
| `build/v111.1/STS2_Things.pck` | `669,189,004` | `AECF7BA8292C31323F4DA4BB857639CD92C680A59DEA8C1440D611E56634B0FC` |

### 自动化门禁与探针

- `dotnet build -t:Rebuild -c Release`（`v114.0`）：**`PASS`（0 警告 0 错误）**
- `dotnet build -t:Rebuild -c Release`（`v111.1`）：**`PASS`（0 警告 0 错误）**
- Godot 4.5.1 `--import` + `--export-pack 'STS2 PCK'`：**`PASS`（0 错误、0 违禁路径）**
- 隔离挂载 `scripts/verify_pck.gd`（含 15 张贴图、4 条 QOA 音效与着色器）：**`PASS`**
- `scripts/verify_fmod.py`：**`PASS`**
- 双版本 `scripts/verify-harmony-targets.ps1`（`v114.0` & `v111.1`）：**`PASS (3.0.3.0)`**（含 `Merchant bargain presence: PASS` 与 `SavedProperty 47 types: PASS`）
- 原生 **Vulkan 1.4.341 Forward+** 探针 [`tools/JourneyTreasureProbe/`](../../tools/JourneyTreasureProbe/)（NVIDIA GeForce RTX 5070 Laptop GPU）：**`PASS (200/200 断言)`**，0 警告 0 shader 报错：
  - `whiteStroke = 4003`（地面白边泄漏 `= 0`）
  - `burstSky = 0.240`
  - `baseDiff = 0.0191`（闭→开下箱体像素锁定）
  - `dimRatio = 0.475`（`AnimOut` 压暗比例）
  - 路由真值表 7/7、15 贴图尺寸、4 条 QOA 44.1 kHz 立体声单次音效、四角纯黑 `#000000` 全绿
- 实解码 GIF 抽帧校验：`journey-rail-treasure-chest-loop.gif`（`800×450`、`94` 帧 `@ 20fps`、`loop=0`、`3.49 MiB`）已重新解码并逐格目视复核。

### 验证边界与无关并发提示

- 未修改 Steam 安装目录（`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`），未进行实机 Steam 客户端交互式联机点击。
- 末次复跑 `verify_project.py --pck` 时，本任务全部新增/修改文件均为 `0` 问题；仅检出 1 条来自并发未触碰文件的无关报错（`Powers/ThingsOriginPower.cs` 缺少 `origin.NextMove.StateId == ThingsOriginFogmog.IllusionMoveId`），按职责边界未作改动。
