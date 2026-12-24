# 第三幕「征程」走廊线专属商店皮肤《高塔天桥 · 横向露天廊桥古玩亭》交付报告

- **交付日期**：`2026-12-15`
- **适用模组版本**：`STS2_Things`（双目标分支 `v115.0` & `v111.1`，共享单一 PCK，保持当前 `3.3.1` 版本号不变；未触碰 Steam `mods/` 或个人存档）
- **定位与边界**：纯表现层视觉与音效皮肤（**零机制、零物价/库存/RNG/存档/联机校验和改动**；零修改 `%MerchantButton`、`%MerchantVisual`、`NMerchantHand`、`NMerchantCharacter`、`NMerchantDialogue` 或 `NBlitzMerchantRoom`，完全兼容第三方商人皮肤与原版砍价/商契机制）

---

## 一、实机 Vulkan 1.4.341 Forward+ 验收总览

### 1. 四联实机总览（暮色露天廊桥 · 星夜弯月廊桥 · 云端古玩绒毯陈列台 · 购牌星盘金环微光飞牌）

![四联实机总览](../previews/journey-corridor-skybridge-shop-hero.png)

### 2. 三天气白昼 / 4P·商人·继续锚点 / 14 槽位安全线 / 三通道活态遮罩核验

![衍生物与对位核验](../previews/journey-corridor-skybridge-shop-derivatives.png)

### 3. 48 帧实机循环演示（7 层活态云海漂移 + 天鹅绒垂帘微摆 → 绒毯展开 → 星盘金环购牌飞牌）

![48 帧循环实机演示](../previews/journey-corridor-skybridge-shop-loop.gif)

---

## 二、视觉与交互设计要点

### 1. 横向露天廊桥商人房间（[`NJourneyCorridorShopRoomVisual.cs`](../../STS2_Things/Visuals/NJourneyCorridorShopRoomVisual.cs)）
- **全横向贯通露天古石廊桥 + 精确 4P 桥面与商人对中**：玩家与商人直接立于高悬无尽云海之上的残破古石灰岩桥面，左至右贯通开阔云海；经实机锚点校准，凉亭与波斯古玩地毯水平中心锁定至活体原版商人正中（`x = 1334.2`，相对实机商人中心 `1334.0` 误差仅 `0.2px`），同时将残破石护栏基线抬高至 `y = 638px` 并通过平滑透视桥面延展（四根立柱零折痕、左侧非镜像无接缝平移补边），确保 **1P–4P 多人全员**（后排 `P3/P4 y = 716` 留出 `+78px`、前排 `P1/P2 y = 766` 留出 `+128px`）稳踩纯平蓝灰石板，绝不站上桥沿，`%ProceedButton` 零遮挡。
- **铁路线冷藏车厢地板冰窖同步校准（[`NJourneyRailIceCellarRoomVisual.cs`](../../STS2_Things/Visuals/NJourneyRailIceCellarRoomVisual.cs)）**：开放式地板冰窖移位至玩家与商人之间（`x = 736..1196`，冰窖中心 `(923.8, 789.9)`），原商人下方无缝重建为干燥车厢木地板并铺设暖暗紫绒坐垫（中心 `(1334, 774)`），彻底消除商人坐在冰窖上的问题；上方 5 扇动态雪景拱窗、壁灯与行李箱提灯保持像素级不变。
- **原创云海观星穹顶远景（不复刻火堆同款水渠斜塔）**：左侧云海升起一座半淹于雾涛中的残破哥特圆形观星穹顶与玫瑰花窗，穹顶内一盏孤灯于暮色与星夜中柔和脉动；中景远山朦胧城垣与残塔退隐入云海地平线。
- **确定性三天气联动与 7 层活态云海**：自动调用 `JourneyCorridorRestSitePatch.PickDeterministicCorridorMood(state)` 同步本层长廊的 **`Daylight（晴昼）/ Dusk（暮色）/ StarryNight（星夜）`** 三天气；复用长廊无缝 [`cloud_billow_tile.png`](../../images/rooms/journey_corridor_rest_site/cloud_billow_tile.png) 与逐行天空减除三通道遮罩 [`corridor_shop_sky_mask.png`](../../images/rooms/journey_corridor_skybridge/corridor_shop_sky_mask.png)（`R` 开阔天空含白昼飞鸟 / 星夜闪烁星海与银辉弯月，`G` 7 层前后视差无描边水粉积云直穿露天凉棚背后，`B` 严格限于凉棚金穗垂帘与绯红飘带的高空微风摆动）。
- **零分配实时氛围粒子**：桥墩灯、凉棚双黄铜提灯与观星穹顶孤灯的暖光晕呼吸；14 缕越过残缺石栏缺口缓缓横飘的云海薄雾；34 枚随三天气变色的高空星尘/暖光微粒。

### 2. 云端古玩绒毯陈列台与星盘金环轻演出（[`NJourneyCorridorShopVisual.cs`](../../STS2_Things/Visuals/NJourneyCorridorShopVisual.cs)）
- **原生 `16:9` 零拉伸购物盘**：[`corridor_shop_rug.png`](../../images/rooms/journey_corridor_skybridge/corridor_shop_rug.png)（`1920×1075` RGBA，`green_leaks = 0`）1:1 匹配 `%SlotsContainer`（`1747×978`）；外框为风化石沿、黄铜包角、金穗流苏与四角微缩古玩（浑天仪卷轴、暖光提灯、放大镜火漆、怀表日晷与眼镜），内部全幅留白为沉静哑光午夜靛蓝绒面，保证全部 14 个商品槽与金币标价清晰锐利。
- **星盘金环与金箔星尘购牌演出**：购物界面打开/关闭伴随天鹅绒铺展与古铜风铃声；购买任意卡牌/遗物/药水/删牌服务时在目标槽位绽放零分配 **旋转星盘金环（带四向刻度）+ 金箔星尘微光 + 古铜风铃火漆清响**，同时完整保留原版 `NCardFlyVfx` 飞牌入右上角牌堆动效（不覆盖走廊线的 `NMerchantCard.OnSuccessfulPurchase`）。

### 3. 双路线商店自动分流与专属 QOA 音效
- 升级 [`JourneyRailIceCellarMerchantPatch.cs`](../../STS2_Things/Hooks/JourneyRailIceCellarMerchantPatch.cs) 枚举 `JourneyMerchantShopSkin` 为 `{ Vanilla = 0, RailwayIceCellar = 1, CorridorSkybridge = 2 }`（100% 向下兼容既有公共方法）：
  - 第三幕「征程」**铁路线站台（`IsRailStation && row >= StartRow`）** → `RailwayIceCellar`（《铁道冷藏车厢 · 剧场蓝冰地窖》）；
  - 第三幕「征程」**走廊线及分叉前节点（含 `plan == null` 兜底）** → `CorridorSkybridge`（《高塔天桥 · 横向露天廊桥古玩亭》）；
  - 其他幕或空运行态 → `Vanilla`（100% 原版）。
- 新增 7 条立体声 `44.1 kHz` QOA 音效（[`ThingsSfx.cs`](../../STS2_Things/Audio/ThingsSfx.cs)）：`corridor_shop_rug_open-01/02.wav`、`corridor_shop_rug_close-01/02.wav`、`corridor_shop_purchase-01/02.wav` 及 10 秒无缝循环高空风铃环境音 `corridor_shop_ambience.wav`。

---

## 三、资产与代码清单

| 类别 | 路径 | 说明 |
| --- | --- | --- |
| 房间背景贴图 | `images/rooms/journey_corridor_skybridge/corridor_shop_room_bg.png` | `2560×1200` RGB（`1920×1080` 内核置于 `(320, 48)`） |
| 三通道活态遮罩 | `images/rooms/journey_corridor_skybridge/corridor_shop_sky_mask.png` | `2560×1200` RGB（`R` 天空 / `G` 7 层云海 / `B` 凉棚垂帘与飘带微摆） |
| 购物绒毯盘 | `images/rooms/journey_corridor_skybridge/corridor_shop_rug.png` | `1920×1075` RGBA（零拉伸、零绿边 `green_leaks = 0`） |
| 着色器（3 份） | `shaders/vfx/journey_corridor_shop_{bg,sky,rug}.gdshader` | 零 `fragment()` 提前 `return`、全 `v_modulate` 兼容 Godot 4.5.1 |
| 音效（7 条 QOA） | `sfx/journey/corridor_shop_*.wav` | 6 条 One-Shot + 1 条 10.00s 无缝循环高空微风古铜风铃环境音 |
| 运行时表现与路由 | `STS2_Things/Visuals/NJourneyCorridorShopRoomVisual.cs`<br>`STS2_Things/Visuals/NJourneyCorridorShopVisual.cs`<br>`STS2_Things/Hooks/JourneyRailIceCellarMerchantPatch.cs`<br>`STS2_Things/Audio/ThingsSfx.cs` | 房间三天气与氛围控制、绒毯盘与星盘金环购牌演出、双路线商店路由与预载 |
| 构建与实机探针 | `tools/JourneyMerchantBuilder/build_corridor_shop_assets.py`<br>`tools/JourneyMerchantBuilder/build_corridor_shop_previews.py`<br>`tools/JourneyCorridorShopProbe/` | 可复现资产/遮罩/QOA 构建脚本与 Vulkan Forward+ 自动化验收探针 |

---

## 四、全套验证门禁结果

| 验证项 | 结果 | 关键指标 |
| --- | --- | --- |
| `v115.0` Release 编译 | **PASS** | `0` 警告 / `0` 错误 → `build/v115.0/STS2_Things.dll` |
| `v111.1` Release 编译 | **PASS** | `0` 警告 / `0` 错误 → `build/v111.1/STS2_Things.dll` |
| 共享 Godot 4.5.1 PCK 打包与同步 | **PASS** | `717,928,860 B`（`build/v115.0/` 与 `build/v111.1/` 字节一致） |
| `verify_project.py --pck` | **PASS** | 源码与 PCK 静态合同零问题 |
| `verify_fmod.py` | **PASS** | FMOD 音频引用与银行契约零回归 |
| 隔离 `verify_pck.gd` | **PASS** | 全部新增 3 贴图、3 着色器、7 QOA 音频及全模组资产加载尺寸/循环契约全绿 |
| 双版 `verify-harmony-targets.ps1` | **PASS** | `v115.0` & `v111.1` 全部补丁目标解析成功（`3.3.1.0`） |
| `JourneyCorridorShopProbe`（Vulkan Forward+） | **PASS** | **`211 / 211` 断言全绿**（三天气明度分层、弯月高光、开阔谷口与凉棚背后双区云海运动、石板静止、`greenLeaks = 0`、48 帧动画采样无瑕） |
| `JourneyIceCellarProbe`（Vulkan 回归） | **PASS** | **`139 / 139` 断言全绿**（确认移位后冰窖辉光 `pitRGB=(0.52,0.67,0.73)`、5 窗雪景滚动 `0.1253` 及双路线分流真值表全绿） |
| `v0.115.0` 隔离游戏客户端实机验证 | **PASS** | 实机截屏复核走廊天桥古玩亭（商人居中、4P 宽石板桥面）与铁道冷藏车厢（冰窖移位至中区、商人端坐干燥木板绒垫），见 [`journey-dual-shops-live-v0115-20261215.png`](../previews/journey-dual-shops-live-v0115-20261215.png) |
