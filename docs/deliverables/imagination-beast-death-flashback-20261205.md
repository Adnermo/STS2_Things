# 想象之兽死亡动画《大梦初醒 · 横跨全八态倒叙闪回》端到端交付（v2 演出与性能深度精修）

> 交付日期：2026-12-05（**v2 精修版：无框浮空字效 · 7 态不重波纹 · 破晓升空消融 · `CanvasItemAddTriangleArray` 合批 · `-52.50 MiB` 显存去重 · 零 `PRG-6985` 泄漏**） | 目标版本：`v114.0`（同步通过 `v111.1` 双版本 Release 编译与 FMOD 审计） | 关联交付：[`imagination-beast-realism-20261205.md`](imagination-beast-realism-20261205.md) · [`imagination-beast-worlds-20261204.md`](imagination-beast-worlds-20261204.md) | 媒体目录：[`docs/previews/`](../previews/)

---

## 一、成品总览与 v1 → v2 前后对照（Finished Artifacts）

为第三幕「征程」Boss **想象之兽（`ThingsImaginationBeast`）** 打造的电影级四幕死亡终章 **《大梦初醒》**（标准 **`4.40s`** / 快速 **`2.80s`** / 即时与无头测试 **`0.0s`**），在 v2 轮次完成两路定量审计（性能热点 + 逐帧像素/音频导演审计）后，全面升级**演出连贯性、全无框浮空字体美学、不重不漏全态波纹与 CPU/GPU/VRAM 性能**。

### 1. v1 初版 vs v2 精修三组核心对照

![想象之兽死亡动画 v1 初版 vs v2 精修三组前后对照](../previews/imagination-beast-death-v1-vs-v2-compare.png)

- 对照板：[`imagination-beast-death-v1-vs-v2-compare.png`](../previews/imagination-beast-death-v1-vs-v2-compare.png)（`2,156,607` 字节）
  - **上排（`t = 0.40s`）**：`v1` 跳过致死态「现实」六叶快门且底框压住「死亡」 → **`v2`** 通过 `style_wave_sdf_mode = 1` 完整呈现 **六叶光学快门切入**（7 态招牌波纹**零跳过、零重复**），且 **无框浮空名字** 上移 `+14px` 留足呼吸感。
  - **中排（`t = 2.85s`）**：`v1` 第Ⅲ幕背环 `372` 次逐段 `DrawPolygon` + 无水平星芒 + 黑框铭牌 → **`v2`** 全 16 射线 + 352 锥形弧带合批为 **`5` 次 icall（`-98.7%`）**、叠加克制的 **水平变形光学星芒** 与 **无框珍珠金「想象之兽」**。
  - **下排（`t = 3.60s`）**：`v1` Spine `"die"` 内置槽位灰暗淡出把 `death_dissolve` 压成灰雾、鲸体下沉、圆/椭圆波环交叉、黑框残留 → **`v2`** 通过 `before_world_transforms_change` 保持槽位纯白不透明使 **金青笔触星尘耀眼绽放**，叠加 **暖金破晓色温 + 轻盈升空消散 + 同心椭圆波环 + 纯无框淡出**。

### 2. v2 六张原生 `1920×1080` 衍生高光定格（`1280×720`）

![第Ⅰ幕致死顿帧：六叶光圈锁焦与无框冷银现实之兽](../previews/imagination-beast-death-hitstop-hero.png)

![第Ⅱ幕闪回 #1：现实六叶光学快门同步切入字符深渊](../previews/imagination-beast-death-wave-hero.png)

![第Ⅱ幕闪回 #2：ASCII 108×62 像素编译波纹切入极繁大厅](../previews/imagination-beast-death-ascii-wave-hero.png)

![第Ⅲ幕前奏：八色虹环向心收束（英雄血条区零流光干扰）](../previews/imagination-beast-death-spiral-hero.png)

![第Ⅲ幕高潮：八色棱镜画师之轮 × 水平变形星芒 × 无框想象之兽](../previews/imagination-beast-death-prism-hero.png)

![第Ⅳ幕消融：破晓晨光逆向剥落 × 纯白保色金青星尘升空 × 68 枚八态碎屑](../previews/imagination-beast-death-dissolve-hero.png)

- 第Ⅰ幕锁焦（`t = 0.10s`）：[`imagination-beast-death-hitstop-hero.png`](../previews/imagination-beast-death-hitstop-hero.png)（`1,263,084` 字节）
- 现实六叶快门波前（`t = 0.40s`）：[`imagination-beast-death-wave-hero.png`](../previews/imagination-beast-death-wave-hero.png)（`1,005,377` 字节）
- ASCII 像素编译波前（`t = 0.75s`）：[`imagination-beast-death-ascii-wave-hero.png`](../previews/imagination-beast-death-ascii-wave-hero.png)（`1,231,405` 字节）
- 八色虹环向心收束（`t = 2.65s`）：[`imagination-beast-death-spiral-hero.png`](../previews/imagination-beast-death-spiral-hero.png)（`1,531,021` 字节）
- 八色棱镜共振定格（`t = 2.85s`）：[`imagination-beast-death-prism-hero.png`](../previews/imagination-beast-death-prism-hero.png)（`1,499,134` 字节）
- 破晓升空消融与碎屑（`t = 3.60s`）：[`imagination-beast-death-dissolve-hero.png`](../previews/imagination-beast-death-dissolve-hero.png)（`1,267,102` 字节）

---

## 二、动画 GIF 与 12 格全流程分解（Animated GIF & Storyboard）

![想象之兽死亡动画 v2 · 89 帧 20 FPS 完整闪回循环 GIF](../previews/imagination-beast-death-flashback.gif)

![想象之兽死亡动画 v2 · 12 格全 8 形态不重波纹精修总表](../previews/imagination-beast-death-storyboard-sheet.png)

- **完整死亡闪回 GIF（v2 无框版）**：[`imagination-beast-death-flashback.gif`](../previews/imagination-beast-death-flashback.gif)（`11,063,952` 字节，较 v1 `11.35 MB` 更精简 `-288 KB`；**`89` 帧 · `20 FPS` · 1:1 实时 `4.45s` · `768×462`**，FFmpeg 双通 `palettegen/paletteuse` 编码）
- **12 格精修分解总表**：[`imagination-beast-death-storyboard-sheet.png`](../previews/imagination-beast-death-storyboard-sheet.png)（`2,606,330` 字节，覆盖快门锁焦、六叶快门波前、ASCII 像素波前、全 8 形态清晰可读无框标题、棱镜高潮×星芒、破晓升空消融与无框平静石廊）
- **GIF 解码抽帧审计板**：`build/imagination-beast-actions/death-preview/death_gif_decoded_audit.png`（`2,184,973` 字节，`03/89 · 09/89 · 16/89 · 33/89 · 50/89 · 58/89 · 73/89 · 89/89` 8 格解码实图人工复核通过，中文零截断/零重叠/零方块字）。

---

## 三、v1 → v2 性能与连贯性实测对照（Measured Benchmarks）

### 1. 运行时 Godot 4.5.1 绘制调用与资源开销

| 维度 | v1 初版 | v2 精修后 | 降幅 / 收益 |
| :--- | :---: | :---: | :---: |
| **峰值总 VFX 绘制 icalls/帧** | `662–720+` | **`310`** *(全程均值 **`114.4`**)* | **`-55.7%`** |
| **峰值背光环（BackHalo）icalls/帧** | `498` | **`26`** | **`-94.8%`** |
| **第Ⅲ幕八色棱镜虹环 BackHalo icalls** | `372` | **`5`（峰值）/ `9`（重叠）** | **`-97.6% ~ -98.7%`** |
| **第Ⅱ幕星夜 / 拼贴 / ASCII 背环 icalls** | `122 / 75 / 40` | **`1 / 1 / 1`** | **零耳切三角化** |
| **第Ⅳ幕唤醒波环 icalls** | `50` | **`3`** | **`-94.0%`** |
| **致死首帧 `Image.SetPixel` 阻塞调用** | `78,848` (`~8–28 ms`) | **`0`**（`4× CreateFromData` + 入战预热） | **`-100%`（0 ms 顿卡）** |
| **未释放 `MegaSpineBinding`（`PRG-6985`）** | `560` 个/次死亡 | **`0`** | **根除终结器线程风险** |
| **7 张字节重复 `2048×960` 天空全景 VRAM** | `52.50 MiB` 冗余 | **`0 MiB`**（SHA256 全验去重） | **`-52.50 MiB` 显存** |
| **鲸体着色器峰值 `texture()` 采样/像素** | `12`（Act II）/ `9`（Act III–IV） | **`5–8`（Act II）/ `6`（Act III）/ 已溶提前剔除** | **50–90% 已溶像素省 8 采样** |
| **每拍背景 `ApplyAllParameters()` 次数** | `3×` | **`1×`**（同步停推未用 Tyndall 贴图与 CRT 隐身 uniform） | **`-66.7%`** |

### 2. 逐帧像素差连贯性实测（`960×540` 序列帧平均绝对差 MAD）

| 跳变点检测区域 | v1 初版 MAD | v2 精修后 MAD | 降幅 |
| :--- | :---: | :---: | :---: |
| `f59 → f60`（`t=2.95→3.00s`）左窗 `win1` | `10.62` *(11× 突跳)* | **`0.68`** *(前帧 `0.78`)* | **`-93.6%`** |
| `f59 → f60` 拱窗 `arch2` | `13.80` | **`1.10`** | **`-92.0%`** |
| `f59 → f60` 左上石墙 `wall` | `13.95` | **`0.43`** | **`-96.9%`** |
| `f59 → f60` 地面 `floor` | `1.77` | **`0.27`** | **`-84.7%`** |
| `f59 → f60` 英雄 `hero` | `2.22` | **`0.69`** | **`-68.9%`** |
| `f80 → f81`（`t=4.00→4.05s`）Boss 地面投影 | `5.04` *(7.5× 突消)* | **`0.89`** *(平滑 `0.97→0.89→0.76`)* | **`-82.3%`** |

---

## 四、设计与核心改动清单（Design & File Map）

### 1. v2 演出精修要点
- **全无框浮空名字（响应用户“名字不用加框”）**：`NImaginationDeathVfx` 移除 `StyleBoxFlat` 深色底框、边框与盒阴影（改用 `StyleBoxEmpty` 零状态写入），全程以高对比 **`7px` 形态专属描边**（如水墨朱砂红、千禧深海青、现实冷炭灰、终章暖暗金）＋柔和投影直接悬浮于画面；初始位置上移 **`+14px`** 避开红字「死亡」，每拍锁定 `(fromTitle, toTitle)` 测量宽度杜绝水平抖动；故障译码压缩至 `0.14 / 0.38`（**`62%` 清晰驻留**，第Ⅲ幕 `2.55→2.73s` 提前显影「想象之兽」，第Ⅳ幕 `3.40→3.94s` 柔和飘散）。
- **7 态波纹零跳过、零重复（`style_wave_sdf_mode`）**：7 拍非星夜击杀走退出态 SDF（`mode = 1`：`realism` 六叶快门 → `ascii` 像素编译 → `maximalist` 玫瑰花窗 → `aero` 肥皂泡膜 → `inkwash` 宣纸晕墨 → `picasso` 立体多面体 → `collage` 复古撕纸，7 组全部各播 1 次）；8 拍星夜击杀前 7 拍走进入态 SDF（`mode = 0`），第 8 拍归落星夜走 `mode = 2`（金蓝油画旋涡笔触）。第Ⅰ幕 `t = 0.00s` 同步触发致死态锁焦环（`realism` 为收缩→释放的六叶 SLR 光圈）。
- **纯白槽位保色 ＋ 破晓升空消融**：挂接 `before_world_transforms_change` 在 `update_skeleton(0f)` 内部 `apply` 之后将 6 个主体槽位保持为 `Colors.White`（丝带 `0.84`、星月 `0.86`），让着色器 `death_dissolve`（`cutoff` 收紧至 `0.04..1.06`）的金青星尘边缘以 100% 亮度绽放；`TriggerAwakeningPeel` 将 `surge` 置 `0.0f` 彻底消除 `11×` 窗格相位跳变，并途经 **暖金破晓色温 `(0.42, 0.36, 0.22)`（`t=3.45s`）** 柔和过渡至平静晨光 `(1, 0, 0)`；第Ⅳ幕减缓 Spine `"die"` 至 `0.54→1.08s` 并反向补偿下沉，令鲸体向第三扇哥特拱窗 **轻盈上升 `~30px`** 消散。
- **次级动态、同心椭圆、阴影与 4P 洁净**：修复 5 处 `DrawArc` 圆/椭圆错位环；第Ⅱ幕新增微浮 `hoverY`、交替仰俯倾斜与弹性非等比挤压拉伸 + 延长双曝光残影（`0.62→0.78`）；第Ⅲ幕连续吸气后撤 → 抬升绽放 + 水平变形光学星芒；`NJourneyCorridorBackground.SetActorShadowAlphaOverride` 平滑淡出 Boss 地面投影（`3.00→3.85s`）；开场未绘满（`0/33/66%`）击杀在第Ⅰ幕内平滑补满；第Ⅲ幕收束流光与第Ⅳ幕波环在英雄区（`x < 700px`）自动柔隐不遮挡 1P–4P 血条；`NAsciiCrtScreenOverlay` 死亡闪回期强度上限收敛至 `0.68×`（快速 `0.55×`）。
- **终局 FMOD 混音平衡**：将 `ThingsImaginationBeast.DeathSfx` 由 `gravetide_slug_die`（粘液音效）替换为双版本原生 `obscura_buff`（并移除控制器 `t=0.00s` 重复触发）；第Ⅱ幕音效与当前波纹 SDF 形态 1:1 绑定（第 1 拍即响起 `crossbow_ruby_raider_reload` 快门声），渐强 `0.32→0.52`（快速模式 `×0.80`）；第Ⅲ幕 `soul_fysh_intangible`（`2.58s`, `0.68`）；第Ⅳ幕 `regent_forge`（`2.98s`, `0.50`）与 `soul_fysh_wave`（**`3.10s`**, `0.34`）错峰 `120ms`。

### 2. 改动文件与构建指纹
- **核心文件**：[`NImaginationDeathVfx.cs`](../../STS2_Things/Visuals/NImaginationDeathVfx.cs) · [`NImaginationDeathController.cs`](../../STS2_Things/Visuals/NImaginationDeathController.cs) · [`NJourneyCorridorBackground.cs`](../../STS2_Things/Visuals/NJourneyCorridorBackground.cs) · [`ImaginationCorridorStyleSpec.cs`](../../STS2_Things/Visuals/ImaginationCorridorStyleSpec.cs) · [`NImaginationNameplateController.cs`](../../STS2_Things/Visuals/NImaginationNameplateController.cs) · [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs) · [`ThingsFlowingScribblesPower.cs`](../../STS2_Things/Powers/ThingsFlowingScribblesPower.cs) · 7 份 `N*TheatreStage.cs`（[`NAsciiTheatreStage.cs`](../../STS2_Things/Visuals/NAsciiTheatreStage.cs) 等）
- **着色器（0 新增 `sampler2D`）**：[`imagination_beast_doodle.gdshader`](../../shaders/monsters/imagination_beast_doodle.gdshader) · [`journey_corridor_lighting.gdshader`](../../shaders/backgrounds/journey_corridor_lighting.gdshader) · [`journey_sky_backdrop.gdshader`](../../shaders/backgrounds/journey_sky_backdrop.gdshader)
- **探针与脚本**：[`ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs) · [`CaveGodProbeNode.cs`](../../tools/CaveGodProbe/CaveGodProbeNode.cs) · [`test-imagination-beast.ps1`](../../scripts/test-imagination-beast.ps1)
- **最新 `v114.0` 构建指纹**：
  - `build/v114.0/STS2_Things.dll`：`6,720,512` 字节，SHA256 `7269667A5DD527C93D244D32FE14B43106514B1ED5633FEECDD0BD1630812E92`
  - `build/v114.0/STS2_Things.pck`：`819,945,368` 字节，SHA256 `4643D0F28495337BE0D4C948383A7D948815273ECED9D54637BAE6EAECEAC873`

---

## 五、衍生物与离线验收矩阵（Derivatives & Verification）

- **16 张原生 `1920×1080` 关键帧留档**：`build/imagination-beast-actions/death-preview/death_k01_hitstop_realism.png` .. `death_k13_calm_end.png`（含 `death_k02_wave_shutter.png`、`death_k02b_hold_ascii.png`、`death_k02c_wave_ascii.png`、`death_k09a_prism_spiral.png`）+ 89 张 `960×540` 序列帧 `frame_000..frame_088.png` + `frames.json`
- **保留兼容资产**：7 份字节重复 `images/rooms/imagination_beast/*_sky_panorama.png` 留在磁盘不删除，仅在 `ImaginationCorridorStyleSpec.cs` 中复用 `*_corridor.png` 并去重 `GetAssetPaths()`。

| 验收项 | 命令 / 范围 | 结果 |
| :--- | :--- | :---: |
| **`v114.0` 正式构建与全量门禁** | `scripts/build.ps1 -TargetVersion v114.0`（源码/FMOD/PCK 契约/BaseLib/商人议价/47 类 `SavedProperty`/Harmony `3.0.0.0`） | **PASS（0 警告 / 0 错误）** |
| **`v111.1` 双版本 Release 编译** | `dotnet build STS2_Things.csproj -c Release /p:NuGetAudit=false /p:Sts2TargetVersion=v111.1 ...`（零 `#if`；`find_slot`/`set_color` 双版原生调用） | **PASS（0 警告 / 0 错误）** |
| **`v111.1` FMOD 银行审计** | `python scripts/verify_fmod.py --game-dir <v111.1> --source-root STS2-V111.1` | **PASS** |
| **源码与 PCK 静态审计** | `python scripts/verify_project.py --pck build/v114.0/STS2_Things.pck` | **PASS** |
| **全 8 态与死亡闪回行为回归** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0` | **PASS（0 警告 / 0 错误）** |
| **89 帧 `1920×1080` 渲染与性能/连续性复核** | `scripts/test-imagination-beast.ps1 -TargetVersion v114.0 -DeathPreview`（`peak_total=310, peak_back=26, act3_back=9, avg_total=114.4`；MAD `f59→60` `-93.6%` / `f80→81` `-82.3%`）+ 无框关键帧 / `v1 vs v2` 对照 / 12 格总表 / 8 格 GIF 解码目视复核 | **PASS（0 警告 / 0 错误 / 0 三角化 / 0 着色器报错）** |

> **核验边界说明**：全部验收基于离线双版本编译、FMOD/PCK 审计、无头 Godot 4.5.1 回归与离屏 `1920×1080` `gl_compatibility` 渲染/GIF 复核，**尚未在 Steam 实机客户端内游玩验收**（含实机终局 `NAudioManager.PlayOneShot` 混音听感、真实 GPU 帧耗与联机奖励界面衔接），亦未安装至 Steam `mods/` 或发布创意工坊。
