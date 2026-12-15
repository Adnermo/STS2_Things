# 第三幕「征程」走廊线专属方形宝箱《馆藏星盘画匣》外观与演出交付（2026-12-14）

## 摘要

为第三幕「征程（`ThingsJourney`）」**长廊线（Corridor）**实装纯表现层专属方形宝箱 **《馆藏星盘画匣》（Corridor Reliquary Astrolabe Coffer）**，与同幕海滨铁路线专属宝箱《海风黄铜行李箱》组成完整的**双路线专属宝箱视觉与声学体系**（保持版本号 `3.3.0.0`、零新增 `#if`、未修改 Steam `mods/` 与个人存档）。

- **纯表现零机制改动**：完全保留原生 `TreasureRoom` 与 `TreasureRoomRelicSynchronizer` 的单人（1 遗物 + 金币）与多人共享遗物投票流程，不触碰局内 RNG、存档字段或联机校验和。
- **双路线严格自动分流**：[`JourneyRailTreasureChestPatch.cs`](../../STS2_Things/Hooks/JourneyRailTreasureChestPatch.cs) 新增 `JourneyTreasureChestTheme`（`None / Railway / Corridor`）及 `ResolveChestTheme` / `ShouldUseCorridorTreasureChest` 契约，与 `JourneyCorridorRestSitePatch` / `JourneyEncounterRouter` 完全同源：
  - `act is ThingsJourney` 且 `plan != null && coord.row >= plan.StartRow && plan.IsRailStation(coord)` → **铁路线** `NJourneyRailChestVisual`（《海风黄铜行李箱》）；
  - 其余全部 `act is ThingsJourney` 节点（长廊主路、分岔前早期行 `row < StartRow`、无铁路规划兜底及长廊 `?` 房随机宝箱房）→ **走廊线** `NJourneyCorridorChestVisual`（《馆藏星盘画匣》）；
  - 非「征程」章节及无活跃对局调用 → **`None`**（100% 保留原版宝箱与音效）。
- **独立方形建筑语言与钟表星盘演出**：区别于铁路线拱顶皮箱，长廊宝箱采用**平顶阶梯石檐 + 古青铜玫瑰窗纹浮雕 + 哥特双尖拱彩窗 + 正面 3D 透视旋转日月星盘拨盘**，配以 12 张同 `3×4` 针孔相机（`0.00°` 水平地平线、`0` 绿边泄漏）对齐贴图、定制青铜/彩窗呼吸着色器与 4 条钟表星盘/石匣/彩窗竖琴物理合成 QOA 音效。
- **双版本全门禁零错误通过**：`v115.0` 与 `v111.1` 双版本 `Release` 均 **0 警告 0 错误**，共享 `STS2_Things.pck`（`697,766,328 B`）通过 **`verify_project.py --pck PASS`**、隔离 **`verify_pck.gd PASS`**、**`verify_fmod.py PASS`**、双版 Harmony **`PASS (3.3.0.0)`** 及原生 Godot 4.5.1 **Vulkan 1.4.341 Forward+ 双宝箱联合探针 `304/304` 断言 `PASS`**（0 shader 报错、0 警告）。

---

## 视觉与实机循环预览

### 完整待机 → 悬停白边与星盘微转 → 拨盘解锁与平盖翻转 → 落件静置循环（`800×450 @ 20 FPS` · 94 帧）

![馆藏星盘画匣开箱完整循环](../previews/journey-corridor-treasure-chest-loop.gif)

### 四态旗舰总览（闭箱待机 / 悬停白描边 / `t=0.44s` 棱镜爆发 / 开箱静置）

![馆藏星盘画匣四态总览](../previews/journey-corridor-treasure-chest-hero.png)

### 四拍开箱分镜与 `1P / 4P` 原生 UI 安全区对齐

![馆藏星盘画匣分镜与单多人框体对齐](../previews/journey-corridor-treasure-chest-sequence.png)

### 第三幕「征程」双路线宝箱 × 原版 Act 3 荣耀宝箱同视角对照

![征程铁路线与走廊线双宝箱及原版荣耀对照](../previews/journey-dual-treasure-chests-compare.png)

---

## 设计与实现明细

### 1. 方形建筑体量与 `3×4` 针孔透视资产管线（[`build_corridor_chest_assets.py`](../../tools/JourneyTreasureBuilder/build_corridor_chest_assets.py)）

| 资产组 | 规格与数量 | 数学透视与视觉要点 |
| --- | --- | --- |
| **同画布核心层（6 张）** | `1218×804` RGBA PNG（`coffer_closed` / `coffer_stroke` / `coffer_base` / `coffer_interior_cavity` / `coffer_lid_closed` / `coffer_lid_open`） | 3 面分片单应矫正（前立面/右侧面/平顶石板）对齐至水平地平线 `y_H = 116.2`（`0.00°` 倾角），预乘 Alpha 采样保证 **`green_leaks = 0`**；下底座与闭盖沿水平青铜缝无损切分（`coffer_base` 保留完整圆形日月星盘底托，仅上铰链扣随盖抬起）；内腔拆出独立受光的**深靛青棱格绒布后壁 + 左侧壁**与内角暗折线；开盖按 **`76.0°`** 刚体绕后铰链轴 `P_RL → P_RR` 投影平顶厚石盖与午夜靛星图绒布内衬 |
| **地面光影池（1 张）** | `1320×520` RGBA PNG（`corridor_floor_pool.png`） | 锁定同一 `Y = -1.0` 地面平面单应投影风化长廊蓝灰石板与斜射哥特彩窗光斑，与箱底角点 `1:1` 共面配准（`pool_center_out = [601.5, 628.5]`），外缘余弦羽化至纯黑 `#000000` |
| **棱镜光束与独立摆件（5 张）** | `coffer_shine.png` (`1040×680`)、`astrolabe_dial.png` (`220×220`)、`prop_amber_prism.png` (`180×220`)、`prop_sapphire_pane.png` (`170×220`)、`prop_gallery_bookmark.png` (`140×280`) | 香槟星光中心 + 左玫瑰金 / 右暮色蓝彩窗棱镜渐变；独立零文字圆形青铜日月拨盘与 3 款零文字走廊馆藏坠饰/彩窗片/丝穗书签 |

- 运行时贴图目录：[`images/rooms/journey_corridor_treasure/`](../../images/rooms/journey_corridor_treasure/)（12 张 PNG + `.png.import`，合计 `2.35 MiB`）
- 布局标定元数据：[`source_assets/treasure/corridor_chest/corridor_chest_layout.json`](../../source_assets/treasure/corridor_chest/corridor_chest_layout.json)

### 2. 专属演出控制器与着色器

- **共享契约**：[`IJourneyTreasureChestVisual.cs`](../../STS2_Things/Visuals/IJourneyTreasureChestVisual.cs)（统一铁路与走廊双视觉节点的悬停/开箱/压暗/步进与确定性接口）
- **走廊演出节点**：[`NJourneyCorridorChestVisual.cs`](../../STS2_Things/Visuals/NJourneyCorridorChestVisual.cs)（零 `_Draw()` 堆分配、高斯 `GradientTexture2D` 接触阴影与云海雾团、纯 RGB 压暗 `0.50×` 防多层透明穿透）：
  1. **待机（Idle）**：彩窗内发光 `glass_pulse` 呼吸、古青铜对角提灯扫光、蓝灰地砖暮色云海微雾与金/玫/星光三色浮尘。
  2. **悬停（Hover）**：仅闭箱边缘亮起纯白 `#FFFFFF` 贴纸描边（地砖零漏白），正面青铜日月星盘沿 3D 前立面切向矩阵 `Transform2D` 轻响棘轮转动 **`0° → +24°`**，彩窗同步提亮。
  3. **Beat 1（`0.00–0.145s`）**：正面日月星盘加速旋转 **`+24° → +156°`**，同心镂空金线星盘符文环（含 8 向星盘刻度）沿前立面 3D 透视扩散并溅出钟表黄铜火花，石匣沉稳蓄力压缩（`sx = 1.036, sy = 0.942`）。
  4. **Beat 2（`0.145–0.295s`）**：厚重平顶石檐沿斜轴后铰链（`+6.51°`）裂开香槟金与玫瑰/靛蓝棱镜缝光，并触发轻微 `ScreenShake(Weak, Short)`。
  5. **Beat 3–4（`0.295–1.52s`）**：平顶石盖跨过 `FlipMid = 0.295s` 无缝切换至 3D 刚体开盖（`1.105×` 过冲后沉重阻尼落稳），伴随 **6 道金/玫/蓝彩窗棱镜笔触射线 + 双重细金星弧**、香槟棱镜 `coffer_shine`、14 团暮色云海雾气、32 颗四角星光与 9 枚飞散馆藏件；其中 **3 枚主摆件（琥珀棱镜、蓝宝石玫瑰窗片、象牙粉丝穗书签）最终通过地面切向 `Transform2D` 平贴落定在长廊石板上**。
- **专属着色器**：[`journey_corridor_chest.gdshader`](../../shaders/vfx/journey_corridor_chest.gdshader)（`varying vec4 v_modulate` 避免双倍相乘、片段着色器零提前 `return;`、自动分离古青铜扫光掩码与高饱和彩窗呼吸掩码）。

### 3. 物理合成定制音效（[`build_corridor_chest_sfx.py`](../../tools/JourneyTreasureBuilder/build_corridor_chest_sfx.py)）

| 逻辑键（[`ThingsSfx.cs`](../../STS2_Things/Audio/ThingsSfx.cs)） | 资源路径（`44.1 kHz` 立体声 QOA） | 时长 / 声学层次 |
| --- | --- | --- |
| `CorridorChestHover` | `res://sfx/journey/corridor_chest_hover-0{1,2}.wav` | `0.26 s`（峰值 `-10.5 dBFS`）· 精密钟表擒纵棘轮轻嘀 + 玻璃轻鸣 |
| `CorridorChestOpen` | `res://sfx/journey/corridor_chest_open-0{1,2}.wav` | `1.75 s`（峰值 `-2.5 dBFS`）· 加速星盘齿轮棘轮 → 沉重石栓青铜落锁 → 核桃木与石板重盖抬起 → 暮色微风/彩窗晶铃与 `F#m9/Aadd9` 钢片琴和弦 → 重盖落位闷响与坠饰落砖轻叩 |

---

## 全量自动化验证结果

| 验证项 | 范围 / 命令 | 结果 |
| --- | --- | --- |
| **`v115.0` Release 编译** | `dotnet build STS2_Things.csproj -c Release -p:Sts2TargetVersion=v115.0` | **PASS**（`0` 警告 `0` 错误，`7,972,352 B`） |
| **`v111.1` Release 编译** | `dotnet build STS2_Things.csproj -c Release -p:Sts2TargetVersion=v111.1` | **PASS**（`0` 警告 `0` 错误，`7,922,688 B`） |
| **Godot 4.5.1 导入与 PCK 打包** | `--import` + `--export-pack 'STS2 PCK'`（双版共用） | **PASS**（`0` 错误，`697,766,328 B`） |
| **工程与 PCK 源码审计** | `python scripts/verify_project.py --pck build/v115.0/STS2_Things.pck` | **PASS** |
| **隔离 PCK 运行时资源契约** | `verify_pck.gd`（覆盖全部 12 张走廊贴图尺寸、4 条 QOA 音效及着色器） | **PASS** |
| **FMOD 音频表审计** | `python scripts/verify_fmod.py` | **PASS** |
| **双版本 Harmony 补丁目标校验** | `verify-harmony-targets.ps1`（`v115.0` & `v111.1`） | **PASS (`3.3.0.0`)**（`48` 存档类型契约全绿） |
| **原生 Vulkan 1.4.341 Forward+ 探针** | `tools/JourneyTreasureProbe`（铁路 + 走廊双套件联合验证） | **PASS (`304/304` 断言)** · `corridorStroke=3500`（地砖漏白 `0`）、`corridorBurstSky=0.289`、`corridorBaseDiff=0.0011`、`corridorDimRatio=0.482`、`dialDeg=0.3°→24.0°→156.0°`、双路线 `ResolveChestTheme` 真值表全通过、0 shader/渲染报错 |
| **真实解码动图复核** | `ffmpeg` 两遍 `palettegen/paletteuse` 导出 `800×450 @ 20fps` 94 帧循环 GIF 并实机解码抽帧目视核验 | **PASS**（纯黑外缘、零绿边、流畅循环） |

### 诚实验证边界

- 未修改模组版本号（保持 `3.3.0.0`），未写入 Steam 安装目录 `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`，未修改个人存档。
- 本次已完成双版本编译、Harmony 目标验真、PCK 隔离加载及原生 Godot 4.5.1 Vulkan Forward+ `1920×1080` 完整开箱与 `1P/4P` 安全区实机渲染验证；未在 Steam 客户端启动带存档的真实游戏局进行人工鼠标点击测试。
