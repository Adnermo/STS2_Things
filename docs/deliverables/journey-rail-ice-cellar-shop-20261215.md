# 2026-12-15 第三幕「征程」铁路线专属冰窖商店皮肤《铁道冷藏车厢 · 剧场蓝冰地窖》交付

## 概览与核心目标

为第三幕「征程（`ThingsJourney`）」**铁路线（Railway Line）** 商人房间实装纯表现层专属商店皮肤 **《铁道冷藏车厢 · 剧场蓝冰地窖》**（保持 mod 版本 `3.3.0.0`，零价格/库存/RNG/存档/校验和/联机机制变动，未改 Steam `mods/` 或个人存档）：

- **严格路线隔离**：沿用与铁路休息处、铁路宝箱完全一致的分流判据（`state.Act is ThingsJourney` 且 `plan.IsRailStation(coord) && coord.row >= plan.StartRow`）；长廊线（Corridor）与全部其它章节保持 `100%` 原版商人房间与商店。
- **商人本体零修改（第三方皮肤兼容）**：严禁改动 `%MerchantButton`、`%MerchantVisual` Spine、`NMerchantHand`、`NMerchantCharacter` 及 `NMerchantDialogue`，完整兼容第三方商人皮肤模组、本模组猜拳砍价（`MerchantBargain`）、商契半价酿（`ThingsMerchantsRebate`）及臭药水交互；`v115.0` 的 `NBlitzMerchantRoom` 亦保持完全不动。
- **100% 杀戮尖塔 2 原版无描边平涂水粉 + 剧场感冷暖光影**：
  1. **商人房间背景（`ice_cellar_carriage_bg.png`, `2560×1200` RGBA）+ 1:1 零压扁四层空间纵深《冰原夜行窗景》（`window_vista_{far,near}.png` + `journey_rail_ice_cellar_window_snow.gdshader` + `NJourneyRailIceCellarRoomVisual`）**：复古木质冷藏快车车厢内部——五扇结霜拱窗将**上下双格玻璃（共 10 格）**精细抠空，配**厚实车壁深凹内阴影与五窗差异化自然角霜**；窗外采用两张严格按原画 `1:1` 零压扁比例无缝拼合的超宽全景带（带 Mipmap 抗锯齿）与四层空气透视渲染：
     - **Plane 0/1 穹顶星夜 + 1:1 远景带（`window_vista_far.png`, `3840×480`, `U=0.690` 等比零变形，`~86s` 非重复循环）**：三段手绘远景无缝循环（冰川雪峰/月光镜面峡湾/多拱石桥 + 冰瀑/暖灯高山雪村与灯塔 + 高耸双子冰川雪峰与岗哨），经大气散射提亮暗部并叠入柔和月光雾纱与柔光月晕，推远至数里之外；
     - **Plane 2 中景过渡层**：在远景与近景之间夹入发光冰谷远雾、随列车以 `0.105` 速度绵延起伏的中景暗靛剪影松岭及一层近地寒雾，建立明确的远-中-近三维景深桥梁；
     - **Plane 3 1:1 高反差近景带（`window_vista_near.png`, `3072×480`, `73.7%` 开阔留白，`U=0.862` 等比零压扁，`~16.6s` 循环）**：挺拔雪松与白桦、未压扁的积雪木质铁路信号亭与水塔、石灯雪篱路标与冰岩风雪树；加深近景暗部对比、勾勒月光银边逆光，并用宽 Mip 采样让信号亭暖窗与路标铁灯真实照亮周边雪地；
     - **Plane 4 贴窗高速暗剪影与 3 景深虚化飘雪**：贴近窗底的高速暗色铁路护栏与雪堤（`0.78`）、宽间距积雪电线杆与暖琥珀里程灯（`0.68`），以及远景细雪 + 中景阵风雪 + **贴窗大颗粒柔焦虚化雪花**（3 景深镜头立体感），配合车厢内 5 道斜向月光窗束、顶棚黄铜冷气管下沉冷雾与地板冰窖冰晶星芒。
  2. **原生 `16:9` 零拉伸剧场蓝冰地窖盘（`ice_cellar_rug.png`, `1920×1075` RGBA + 沉水焦散与窖缘冷雾精修）**：按 `%SlotsContainer` 真实的 `1747×978`（`1.786:1`）比例原生生成并严格 1:1 等比输出——纤细暖光胡桃木地窖口、黄铜暗钉与底部嵌槽拉环自然融雪过渡入深邃蓝青冰池（中位亮度 `73.46`）；`journey_rail_ice_cellar_rug.gdshader` 叠加**深层蓝冰柔和微焦散、冰块细棱微闪与车厢暖灯映照黄铜/酒瓶的呼吸暖辉**，前景零 GC 绘制窖缘慢涌冷雾与四角冰块/黄铜拉环星芒。
  3. **轻薄通透凝冰裹层 + 悬停枝状冰裂 + 三面折光破冰飞牌演出（`NJourneyRailFrozenSlotVisual` + `NJourneyRailIceCellarShopVisual` + `JourneyRailIceCellarCardPurchasePatch`）**：
     - **卡牌 / 删牌（3 款不规则薄冰霜膜 `ice_veil_card_01..03.png`）** & **遗物 / 药水（2 款不规则天然晶冰壳 `ice_veil_item_01..02.png`）**：中心透明冰釉 `alpha ≈ 0.07–0.11`，左上角费用球 100% 敞亮；待机时按相位错落闪烁微弱冰晶星芒，悬停时浮现**随权重生长的枝状冰棱应力裂纹、双层冷光斜掠与淡青外框晕**；
     - **两段式购卡动画（双版零 `#if` 复用原版 `NCardFlyVfx`）**：购买冰封卡牌后，先在原地触发 **Beat 1（`~0.22s`）**——6 射线冰爆星芒 + 双层冷雾冲击环 + **24 片三轮廓（菱晶/冰棱尖片/五边冰块）三面折光零 GC 冰渣 + 28 粒冰粉星屑**（配 `ice_cellar_ice_break` QOA 碎冰音效），脱冰卡牌清亮上弹；紧接衔接 **Beat 2**——直接调用原版 `NCardFlyVfx.Create(cardNode, PileType.Deck, isAddingToPile: true, trailPath)`，让卡牌拖曳角色光带沿二次贝塞尔弧线飞入右上角牌堆。

---

## 视觉验收（原生 Vulkan 1.4.341 Forward+ 实渲）

### 1. 实时循环演示（120 帧 20fps：车厢五窗动态雪景疾驰 → 开窖 → 悬停冰裂 → 买卡破冰弹起 → 弧线飞入右上角牌堆 → 关窖）

![第三幕铁路线冰窖商店循环演示](../previews/journey-rail-ice-cellar-shop-loop.gif)

### 2. 四联核心画面与原生坐标对齐总览

![第三幕铁路线冰窖商店四联核心总览](../previews/journey-rail-ice-cellar-shop-hero.png)

### 3. 原版画风对照、五窗专属冰原夜行滚动对比（`t=1.2s → 4.6s`）、白底去绿边与 5 款晶冰拆解

![第三幕铁路线冰窖商店原版对照与衍生组件审计](../previews/journey-rail-ice-cellar-shop-derivatives.png)

---

## 实现清单

### 核心代码与着色器

| 文件 | 职责 |
| --- | --- |
| [`STS2_Things/Hooks/JourneyRailIceCellarMerchantPatch.cs`](../../STS2_Things/Hooks/JourneyRailIceCellarMerchantPatch.cs) | 路线分流（`ResolveMerchantSkin`）、双版本（`#if STS2_V113_1` `NStandardMerchantRoom` / `NMerchantRoom`）`_Ready` & `AssetPaths` 21 项资源预载（含 `3840×480` 与 `3072×480` 1:1 无缝窗景带及 3 份着色器）、`NMerchantInventory.Open` / `Close` / `OnPurchaseCompleted` 及 `NMerchantCard.OnSuccessfulPurchase` 两段式破冰飞牌钩子 |
| [`STS2_Things/Visuals/NJourneyRailIceCellarRoomVisual.cs`](../../STS2_Things/Visuals/NJourneyRailIceCellarRoomVisual.cs) | 车厢背景逆缩放对齐（精确映射 `1920×1080` 核心区并无缝覆盖 `21:9`/`32:15` 超宽屏）、在车厢底层挂载 `WindowSnowBackdrop`（`Color = Colors.White`）驱动四层纵深冰原窗景、联动 5 道月光窗束、顶棚冷气管下沉冷雾、地板冰窖升腾冷雾与冰晶星芒、4 盏壁灯与货箱提灯暖焰闪烁、进出渐变循环环境冷风 |
| [`STS2_Things/Visuals/NJourneyRailFrozenSlotVisual.cs`](../../STS2_Things/Visuals/NJourneyRailFrozenSlotVisual.cs) | 任意 `NMerchantSlot` 的多款非对称轻薄凝冰夹心控制器（3 款卡牌薄冰霜膜无镜像保费用球清晰 + 2 款遗物/药水天然晶冰壳，纯 `Node2D` 零抢焦、待机错落冰晶星芒、悬停枝状应力冰裂纹与双层棱光、缺金 `WiggleAnimation` 同步、售罄/删牌已用隐藏、快递员补货重冻闪光） |
| [`STS2_Things/Visuals/NJourneyRailIceCellarShopVisual.cs`](../../STS2_Things/Visuals/NJourneyRailIceCellarShopVisual.cs) | 冰窖背景暗蓝压暗、剧场暖灯顶光与窖缘寒雾星芒、蓝冰地窖槽贴图与着色器注入、全槽位自动凝冰封装、前景零 GC 6 射线冰爆 + 三轮廓三面折光 `IceShard[64]` + 冰粉 `FrostSpark[48]` + 双环 `FrostBurst[8]` 破冰飞溅池与碎冰音效触发 |
| [`STS2_Things/Audio/ThingsSfx.cs`](../../STS2_Things/Audio/ThingsSfx.cs) | 注册 `IceCellarRugOpen`、`IceCellarRugClose`、`IceCellarIceBreak`、`IceCellarAmbience` 共 7 条 QOA 音效预载表 |
| [`shaders/vfx/journey_rail_ice_cellar_bg.gdshader`](../../shaders/vfx/journey_rail_ice_cellar_bg.gdshader) | 车厢冰窖暖灯与冷窖呼吸/掠光着色器（零提前 `return;`，完整保留 `v_modulate` 与抠空拱窗深凹内影/霜边 Alpha） |
| [`shaders/vfx/journey_rail_ice_cellar_window_snow.gdshader`](../../shaders/vfx/journey_rail_ice_cellar_window_snow.gdshader) | 1:1 四层空气透视《冰原夜行窗景》着色器：星夜柔光月晕极光、雾化远峰峡湾、双层峡谷雾与中景剪影林脊、深暗高反差近景与暖灯照雪、贴窗暗护栏/电线杆及 3 景深虚化大雪花（零提前 `return;`、保留 `v_modulate`） |
| [`shaders/vfx/journey_rail_ice_cellar_rug.gdshader`](../../shaders/vfx/journey_rail_ice_cellar_rug.gdshader) | 冰窖盘冷霜扫光、深层蓝冰微焦散与黄铜/酒瓶暖辉着色器（零提前 `return;`，完整保留 `v_modulate`） |

### 运行时贴图与音效资产（全部纳入 `verify_pck.gd` 契约）

- **贴图（11 张专属共 `7.89 MiB`，白底与全像素 `green_leaks = 0`）**：
  - `res://images/rooms/journey_rail_ice_cellar/ice_cellar_carriage_bg.png`（`2560×1200` RGBA，5 扇拱窗 10 格通透抠空 + 深凹木框内阴影 + 五窗差异化霜角，核心区 `median_luma = 32.47`）
  - `res://images/rooms/journey_rail_ice_cellar/window_vista_far.png`（`3840×480` RGBA + Mipmap，三段 1:1 零压扁拼合，无缝循环误差 `0.0068`，零绿边）
  - `res://images/rooms/journey_rail_ice_cellar/window_vista_near.png`（`3072×480` RGBA + Mipmap，1:1 零压扁稀疏近景，无缝循环误差 `0.0004`，留白 `73.7%`，零绿边）
  - `res://images/rooms/journey_rail_ice_cellar/ice_cellar_rug.png`（`1920×1075` RGBA，精确 1:1 对齐 `%SlotsContainer` `1747×978` 零拉伸，蓝青冰床中位亮度 `73.46`）
  - `res://images/rooms/journey_rail_ice_cellar/ice_veil_card_01..03.png`（`344×462` RGBA ×3，中心冰釉 `alpha = 0.071–0.106`、左上角费用球完全敞亮）
  - `res://images/rooms/journey_rail_ice_cellar/ice_veil_item_01..02.png`（`210×210` RGBA ×2，天然多面晶冰冰壳）
  - `res://images/rooms/journey_rail_ice_cellar/ice_veil_card_back.png`（`344×462`）& `ice_veil_item_back.png`（`210×210`）（轻柔沉冰接触阴影与冰晕）
- **QOA WAV 音效（7 条，全部 `44100 Hz` 立体声 QOA）**：
  - `ice_cellar_rug_open-0{1,2}.wav`（开窖木盖滑动 + 冰霜气浪，单次）
  - `ice_cellar_rug_close-0{1,2}.wav`（合窖低沉冷木合盖，单次）
  - `ice_cellar_ice_break-0{1,2}.wav`（购入冰封商品清脆破冰 + 冰渣弹跳，单次）
  - `ice_cellar_ambience.wav`（`10.00s` 无缝冷库低风环境，Godot `edit/loop_mode=2` `Forward` 循环）
- **制作与探针脚本**：
  - [`tools/JourneyMerchantBuilder/build_ice_cellar_prep_and_sfx.py`](../../tools/JourneyMerchantBuilder/build_ice_cellar_prep_and_sfx.py)
  - [`tools/JourneyMerchantBuilder/build_ice_cellar_assets.py`](../../tools/JourneyMerchantBuilder/build_ice_cellar_assets.py)
  - [`tools/JourneyMerchantBuilder/build_ice_cellar_previews.py`](../../tools/JourneyMerchantBuilder/build_ice_cellar_previews.py)
  - [`tools/JourneyIceCellarProbe/IceCellarProbeNode.cs`](../../tools/JourneyIceCellarProbe/IceCellarProbeNode.cs)

---

## 验证结果与诚实边界

| 检查项 | 结果 | 关键数据 |
| --- | --- | --- |
| `v0.111.1` Release 编译 | **PASS** | `0` 警告 / `0` 错误，`build/v111.1/STS2_Things.dll` |
| `v0.115.0` Release 编译 | **PASS** | `0` 警告 / `0` 错误，`build/v115.0/STS2_Things.dll` |
| Godot 4.5.1 `--import` & `--export-pack` | **PASS** | `0` 报错，共享 PCK `708,902,344 B` 已同步双版本目录 |
| `scripts/verify_project.py --pck` | **PASS** | 全源码/资产/PCK 审计通过 |
| `scripts/verify_fmod.py` | **PASS** | 音频事件与路径审计通过 |
| 隔离 `scripts/verify_pck.gd` | **PASS** | 全量 11 张冰窖贴图（含 `3840×480` 与 `3072×480` 1:1 零压扁无缝冰原窗景带、深凹霜窗 RGBA 车厢与 `1920×1075` 零拉伸冰窖盘）、3 份着色器、7 条 QOA 音效验证通过 |
| 双版本 `verify-harmony-targets.ps1` | **PASS** | `v115.0` & `v111.1` 均输出 `Harmony target probe: PASS (3.3.0.0)`（含 `NMerchantCard.OnSuccessfulPurchase` Prefix） |
| 原生 Vulkan 1.4.341 Forward+ `JourneyIceCellarProbe` | **PASS** | **`255/255` 断言全绿**（`0` 着色器报错、`roomLum=0.153`、5 扇窗实时滚动像素差均值 `winMotion=0.1254`、木墙静止 `woodStatic=0.0009`、`pitRGB=(0.54,0.69,0.75)`、`bedLum=0.338`、`shatterDiff=0.1855`、`greenLeaks=0`），已人工逐张抽检双时间戳实机窗景及 6 帧实解 120 帧 `.gif` 采样图 |

> **验证边界说明**：本次未在实机客户端内开启一局完整第三幕跑图手动点击进店（所有坐标、节点结构、`NMerchantSlot` 夹心挂载、双版本 Harmony 目标与 Vulkan Forward+ 实渲均经源码反编译契约、双版 Harmony 探针及原生 1920×1080 独立探针充分验证；如后续进局实测发现特定分辨率/模组卡牌边框尺寸需微调冰层贴合度，可直接调整 `NJourneyRailFrozenSlotVisual` 局部缩放系数热修）。
