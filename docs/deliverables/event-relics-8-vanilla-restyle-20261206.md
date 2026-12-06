# 八件新事件遗物原版无线哑光水粉重绘交付

针对玩家与作者反馈「新的事件遗物有几个不太符合画风，比如机械鸟」，本轮对全模组 38 件遗物中除既有 15 件老遗物外的 **全部 23 件新事件遗物** 进行逐一拼板实图审查，并按确认范围重绘第一档明显违和的 **8 件**：`发条机械雀`、`超频机械雀`、`金边通票`、`星坯剑`、`压舱铁枕`、`吃撑了`、`鸣笛铜哨`、`银盖餐盒`。

> [!IMPORTANT]
> **未安装至 Steam `mods/`**：全程未传入 `-Install`；本轮为纯贴图与图集资源替换，**零 C# / 本地化 / 数值改动**，零 `#if`，零新增 Harmony。

---

## 一、成品对比与原版融合验收板

### 1.1 原版 1:1 穿插对照 & 52px 模拟实机顶栏

![8 件重绘遗物 vs 8 件官方原版遗物 1:1 穿插及模拟 52px 顶栏](../previews/relics_restyle_8_20261206/compare_8redrawn_vs_vanilla_20261206.png)

### 1.2 新旧逐项对照（256px 深底 · 85px 浅底 `_packed` · `NRelic` 85px & 56px）

![8 件事件遗物重绘前后完整像素质检板](../previews/relics_restyle_8_20261206/before_after_8relics_20261206.png)

---

## 二、设计与画风规格

- **一手参考隔离**：严格仅使用从官方 `SlayTheSpire2.pck` 基准提取的 **12 件纯原版遗物**（`meal_ticket`、`pen_nib`、`anchor`、`pocketwatch`、`whetstone`、`stone_calendar`、`bag_of_preparation`、`lantern`、`art_of_war`、`blood_vial`、`ring_of_the_snake`、`white_beast_statue`）零文字拼板，**未喂入任何旧版 AI 生成遗物**，避免二次洗图劣化。
- **官方遗物管线**：内置 `image-generator` 直接在纯平 `#181c22` 底色上输出 **100% 无线哑光干水粉** 单连通主体（2–3 阶简笔平涂块面、零黑描边、零 3D PBR 金属油光），经 [`scripts/build_relic_art.py`](../../scripts/build_relic_art.py) 导出 5 件套：
  - `images/relics/<slug>.png`（`256×256` RGBA：`max=232` 无线主体 + 程序化 `10.0px RGBA(0,0,0,128)` 外影）
  - `images/relics/<slug>_packed.png`（`85×85` RGBA：`max=78` **100% 无线**主体，避免与 `NRelic` 原生描边叠加成双重黑框）
  - `images/atlases/relic_outline_atlas.sprites/<slug>_outline.png`（`85×85` 纯白膨胀 `3.16px` 轮廓遮罩）
  - `images/atlases/relic_atlas.sprites/<slug>.tres` & `relic_outline_atlas.sprites/<slug>.tres`

| # | Slug / 中英文名 | 旧版主要问题 | 重绘设计要点 | `--punch-dark-holes` | `_packed` `dark(<42)` | 成品 SHA-256（前 12） |
| :-: | --- | --- | --- | :-: | ---: | --- |
| 1 | `things_clockwork_finch`<br>**发条机械雀** / Clockwork Rail-Finch | 粗黑漫画描边、烘焙黑外框、过细羽毛/铆钉 | 圆敦哑光黄铜侧身玩具雀 + 灰青简笔折翼 + 奶油青豆眼 + 超大奶金发条 T 匙 | **是**（双发条孔） | `18.4% →` **`0.0%`** | `4ffff9ba361c` |
| 2 | `things_clockwork_finch_overclocked`<br>**超频机械雀** / Overclocked Rail-Finch | 对称正面展翅暗铜徽章，56px 糊成一团 | 改为同系 3/4 侧身**奔跑前冲**姿态：朱红项圈、珊瑚胸核、张喙扬翼、银白大发条匙 + 连通锯齿火花 | **是**（火花隙） | `3.7% →` **`0.0%`** | `f26666b7c83f` |
| 3 | `things_gilded_pass`<br>**金边通票** / Gilded All-Line Pass | 烘焙黑边、华丽雕花、3D 宝石红心 | 直接对齐原版 `meal_ticket` 与 `超速罚单`：微弯酒红车票、粗笔奶金框、扁平奶金爱心与双环金戳 | 否 | `8.6% →` **`0.0%`** | `22ae7fbce745` |
| 4 | `things_star_blade`<br>**星坯剑** / Star-Forged Blade | 极重烘焙粗黑框、锐利 3D 金属高光 | 45° 粗敦灰蓝短阔剑 + 暖金哑光刃边 + 黄铜护手四角星徽 + 棕皮缠柄 | 否 | `16.9% →` **`0.0%`** | `7e31769537fc` |
| 5 | `things_ballast_sleeper`<br>**压舱铁枕** / Ballast Sleeper | 粗黑漫画框、繁密铆钉、发光熔金裂纹 | 对齐原版 `whetstone` 3/4 等轴灰蓝铁块 + 双道黄铜绑带 + 两枚大号金色道钉 | 否 | `12.6% →` **`0.0%`** | `cbebe096752f` |
| 6 | `things_stuffed_stomach`<br>**吃撑了** / Stuffed Stomach | 油腻写实 3D 锤纹铜锅浓汤 | 略带幽默感的鼓胀陶土炖锅：棕色皮带与金扣勒出上下“撑圆肚皮”、金黄浓汤、单滴挂边与木勺 | 否 | `0.4% →` **`0.0%`** | `1920aa0a105f` |
| 7 | `things_whistle_brass`<br>**鸣笛铜哨** / Brass Whistle | 暗沉高细节铜管、深沟壑、孤立浮空小烟 | 对齐原版 `pen_nib` 暖黄哑光铜哨 + 哑光暗红编织挂绳环（零浮空烟雾） | **是**（挂环 + 绳孔） | `0.8% →` **`0.0%`** | `2ce78adcd0c6` |
| 8 | `things_silver_cloche`<br>**银盖餐盒** / Silver Cloche | 写实冷灰金属球面高光 + 烘焙深边 | 微微掀开的粉灰蓝哑光圆盖 + 暖金顶珠/托盘 + 金汤一角 + 连通奶油白简笔蒸汽卷 | **是**（蒸汽缝） | `4.1% →` **`0.0%`** | `f47c432503f6` |

---

## 三、衍生物、母版归档与未改动项

- **原始母版（均排除出 PCK）**：归档于 `STS2_Things/source_assets/relics/<slug>/<slug>_final_raw.png`（已登记至 [`source_assets/relics/README.md`](../../source_assets/relics/README.md)）。
- **审计拼板**：`source_assets/relics/before_after_8relics_20261206.png` 与 `compare_8redrawn_vs_vanilla_20261206.png`（副本归档于 `docs/previews/relics_restyle_8_20261206/`）。
- **其余 15 件新遗物（本次按确认未改动）**：
  - 可选二档 6 件：`食影晷针`、`余香瓶塞`、`星坯镜`、`星坯盾`、`余烬灯油`、`未干油彩`
  - 已贴合原版 9 件：`星轨时刻表`、`超速罚单`、`单程车票`、`满月石盘`、`冷月印记`、`烈日印记`、`残影晷盘`、`长明灯芯`、`偏心星环`
- **动画说明**：本批均为静态 2D 遗物图标，未新增 Spine 骨骼或 GLSL 着色器，无循环 GIF 需求。

---

## 四、构建与打包验证矩阵

| 验证项 | 产物 / 摘要 | 结果 |
| --- | --- | --- |
| **Godot 4.5.1 重导 & PCK 导出** | `godot-import.log` 确认全部 **24 张** PNG（`8 × {256px, _packed, _outline}`）重新导入；`STS2_Things.pck`（`692,181,564 B`，SHA256 `B7A662CA14256706C182F2B02B2EA1D53CF2E68EB301D5B6547DA2F0B539341F`） | **`[ DONE ] savepack` · `PCK runtime asset contract: PASS`** |
| **`v114.0` Release 构建** | `build/v114.0/STS2_Things.dll`（`7,176,704 B`，SHA256 `B8096C1DACD187F07055485DB30AC58FF457B3A95DA74DCAB8B701889F9102D4`） | **0 警告 / 0 错误**（BaseLib 桥 `0` 警告） |
| **`v111.1` Release 构建（复用 PCK）** | `build/v111.1/STS2_Things.dll`（`7,128,064 B`，SHA256 `C3F2C0016E057F56AB85FFE9C51EF0B0F8F86376ABF0AF38C52785B20A4E556A`） | **0 警告 / 0 错误**（BaseLib 桥 `0` 警告） |
| **源码 / FMOD / Harmony / SavedProperty** | `verify_project.py --pck` + `verify_fmod.py` + `verify-harmony-targets.ps1` | 双版全 **`PASS`**（`SavedProperty` 47 类，`Harmony 3.0.2.0`） |
| **Steam `mods/` 安装状态** | 未传入 `-Install` | **未安装** |
