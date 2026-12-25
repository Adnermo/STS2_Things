# 2026-12-25 尖塔：琐事 全池怪物圣诞季限定圣诞帽（12/25–12/26 自动生效）全链路交付

> **交付范围与版本**：为 **尖塔：琐事（`STS2_Things v3.3.1`）** 全部 **91 个已实装入池怪物类**（**74 具标准怪物视觉** + **4 大背景式巨型 Boss / 17 类本体与部位**）实装圣诞季（每年 **12 月 25 日 – 12 月 26 日** 本地日期自动激活）原版画风双段可动圣诞帽系统，同步覆盖**战斗场景**与**原生怪物图鉴（`NBestiary`）**。
> - **零入侵边界**：不新增任何配置键/UI 开关（`ThingsModConfig` / `BaseLib` / `RitsuLib` 零改动），零联机同步/校验和/存档/全局 RNG 影响，业务层零 `#if`、零 `GD.Rand*()`、零 `Line2D`；严格排除未装配入池的 25 个第一幕构装工厂 WIP 怪物及无敌道具锚点 `ThingsCombatPropMonster`；未改动 `dist/` 与 Steam `mods/`。

---

## 1. 成品总览（Finished Artifacts）

### 1.1 实机骨骼锁步与弹簧绒球物理动图（66 帧 · Vulkan Forward+）

涵盖待机呼吸（`idle_loop`）、攻击冲刺甩尾（`attack`）、受击震退回弹（`hurt`）与阻尼回稳四阶段，展示原版无线水粉帽子在四具不同骨架/体型的代表怪（`起源雾魔` / `纵火狂` / `天平甲虫` / `灵动跃虫`）头顶的零延迟骨骼锁步与 $ \tau = r \times F $ 欠阻尼弹簧绒球摆动：

![圣诞帽实机骨骼锁步与物理摆动动图](../previews/christmas-hats-20261225/christmas_hats_live.gif)

![66 帧解码关键帧检验条](../previews/christmas-hats-20261225/christmas_hats_gif_decode_strip.png)

### 1.2 四大背景式巨型 Boss & 原生图鉴全 11 态实渲检视板

覆盖 **活体巨岩 (`Cave God`)**、**深渊墨颚 (`Abyssal Inkmaw` 本体 + 巨触手 + 尖刺小触手)**、**人面塔 (`Human Face Tower` 怒/哀/盾/嘲 4 面动态透视)** 与 **日月明 (`Sun & Moon` 银月 / 烈日 / 日全食 3 态动态追踪)**：

![四大背景式 Boss 11 态图鉴实渲板](../previews/christmas-hats-20261225/bosses_bestiary_sheet.png)

### 1.3 全 74 具已入池标准怪物 100% Vulkan 实机审校板（5 页全检）

全部 74 个已入池普通/精英/事件/召唤/分裂/Boss 标准怪物经两轮全图逐格眼检微调定型（含悬垂系、多皮肤 `想象之兽`、静态尸体 `噬尸蛞蝓尸体`、原版场景复用 `黄金甲虫`/`噬尸蛞蝓` 与超大巨树 `闪光贾克斯树`）：

| 审校页 | 覆盖范围（按类名排序） | 审校板 |
| --- | --- | --- |
| 第 1 页 (1/5) | `ThingsArsonist` – `ThingsCorsairBulwarkBot` (16 具) | ![全池审校板 1/5](../previews/christmas-hats-20261225/sheet_01.png) |
| 第 2 页 (2/5) | `ThingsCorsairCutlassBot` – `ThingsGravetideSlugCorpse` (16 具) | ![全池审校板 2/5](../previews/christmas-hats-20261225/sheet_02.png) |
| 第 3 页 (3/5) | `ThingsHangingCocoon` – `ThingsOriginFogmog` (16 具) | ![全池审校板 3/5](../previews/christmas-hats-20261225/sheet_03.png) |
| 第 4 页 (4/5) | `ThingsParchmentMoth` – `ThingsSoulRoes` (16 具) | ![全池审校板 4/5](../previews/christmas-hats-20261225/sheet_04.png) |
| 第 5 页 (5/5) | `ThingsStillLifeFrame` – `ThingsWaterSponge` (10 具) | ![全池审校板 5/5](../previews/christmas-hats-20261225/sheet_05.png) |

---

## 2. 美术与技术规格（Design & Specs）

### 2.1 原版 STS2 无线水粉三造型圣诞帽 + 双段零接缝关节

由三路独立生成原画（留档于 [`source_assets/christmas_hats/`](../../source_assets/christmas_hats/)）经可复现管线 [`tools/ChristmasHatArt/build_christmas_hats.py`](../../tools/ChristmasHatArt/build_christmas_hats.py) 色键抠图与闭合多边形关节切分，产出 **6 张高清 RGBA 贴图**（含 Godot `.import` 侧车并注册至 [`scripts/verify_pck.gd`](../../scripts/verify_pck.gd)）：

| 变体 | 轮廓朝向 | 基底贴图（`base`） | 垂尾绒球贴图（`tail`） | 关节摆角审校 |
| --- | --- | --- | --- | --- |
| `ClassicLeft` | 经典左垂 | `santa_hat_left_base.png` (`262×197`) | `santa_hat_left_tail.png` (`132×113`) | `-26° .. +26°` 零裂口 |
| `ClassicRight` | 经典右垂 | `santa_hat_right_base.png` (`239×224`) | `santa_hat_right_tail.png` (`122×122`) | `-26° .. +26°` 零裂口 |
| `PerkyTall` | 高耸俏翘 | `santa_hat_perky_base.png` (`206×267`) | `santa_hat_perky_tail.png` (`133×115`) | `-26° .. +26°` 零裂口 |

> 垂尾层通过圆形枢轴重叠瓣置于基底之后（`ZIndex = -1`），经全量摆角审校确认在极限 `±26°` 甩动下无接缝、无碎点、无绿边：

![三款圣诞帽 ±26° 关节摆动质检板](../previews/christmas-hats-20261225/santa_hat_swing_audit.png)

### 2.2 日期门控与覆盖契约

- **日期判定（`ThingsChristmasHatCatalog.IsDateInChristmasSeason`）**：严格遵循 `(month == 12 && day >= 20) || (month == 1 && day <= 5)`，支持跨年窗口；非节日日期零节点创建、零贴图加载。
- **探针覆盖钩子**：仅通过内部测试属性 `DebugForceEnabledOverride` 及环境变量 `STS2_THINGS_FORCE_SANTA_HAT` 供自动化探针验证开关两侧逻辑，无玩家设置入口。
- **全量覆盖明细（91 类）**：
  - **74 类标准怪物视觉**：经 [`ChristmasHatPatches.cs`](../../STS2_Things/Hooks/ChristmasHatPatches.cs)（`MonsterModel.CreateVisuals` Postfix）自动挂接，同步覆盖战斗实机与 `NBestiaryLayoutDefault`。
  - **17 类四大背景式巨型 Boss**：
    1. **活体巨岩（4 类）**：[`NCaveGodBossBackground.cs`](../../STS2_Things/Visuals/NCaveGodBossBackground.cs) + [`NBestiaryLayoutCaveGod.cs`](../../STS2_Things/Visuals/NBestiaryLayoutCaveGod.cs)（追踪 `head` 骨；图鉴单看左右手/俘获巨爪时自动隐藏）。
    2. **深渊墨颚（6 类）**：[`NAbyssalInkmawBossBackground.cs`](../../STS2_Things/Visuals/NAbyssalInkmawBossBackground.cs) + [`NBestiaryLayoutAbyssalInkmaw.cs`](../../STS2_Things/Visuals/NBestiaryLayoutAbyssalInkmaw.cs)（本体追踪 `crown_tip`，双巨触手追踪 `tentacle_12`，三小触手追踪 `small_spike_8`）。
    3. **人面塔（4 类）**：[`NHumanFaceTowerBossBackground.cs`](../../STS2_Things/Visuals/NHumanFaceTowerBossBackground.cs) + [`NBestiaryLayoutHumanFaceTower.cs`](../../STS2_Things/Visuals/NBestiaryLayoutHumanFaceTower.cs)（每面独立追踪 `f{0..3}_lat_4_0` 并随转盘透视宽度缩放、碎面/背面时隐藏）。
    4. **日月明（3 类）**：[`NSunAndMoonBossBackground.cs`](../../STS2_Things/Visuals/NSunAndMoonBossBackground.cs) + [`NBestiaryLayoutSunAndMoon.cs`](../../STS2_Things/Visuals/NBestiaryLayoutSunAndMoon.cs)（动态追踪升起的银月、烈日与日全食天体上缘并随升落淡入淡出）。
  - **明确排除项**：全部 25 个未装配入池的第一幕构装工厂 WIP 怪物及无敌锚点 `ThingsCombatPropMonster`（已纳入自动化探针负向断言校验，保证 0 挂载）。

---

## 3. 核心架构与实现清单（Derivatives & Implementation）

### 3.1 关键源码与资产路径

| 模块 | 文件路径 | 核心职责 |
| --- | --- | --- |
| 核心双段节点与物理 | [`STS2_Things/Visuals/NThingsChristmasHat.cs`](../../STS2_Things/Visuals/NThingsChristmasHat.cs) | `CreateForSpine` / `CreateStatic` / `CreateDynamic` 三种挂载模式；连接 `world_transforms_changed` + `RunWhenSpineReady` 实现零帧延迟骨骼锁步；免疫非等比缩放与镜像翻转；$ \tau = r \times F $ 欠阻尼弹簧绒球摆动（钳位 `±24.5°`）；宿主/骨骼隐身或销毁时自动隐藏 |
| 全量位姿目录与日期门控 | [`STS2_Things/Visuals/ThingsChristmasHatCatalog.cs`](../../STS2_Things/Visuals/ThingsChristmasHatCatalog.cs) | 12/25–12/26 日期判定、74 具标准怪物逐怪校准位姿表（含回退骨名、旋转跟随权重与最大倾角限制）、4 大 Boss 位姿规范；兼容 `CreateVisuals` 阶段 `SpineBody == null` 的提前挂载 |
| 通用挂接补丁 | [`STS2_Things/Hooks/ChristmasHatPatches.cs`](../../STS2_Things/Hooks/ChristmasHatPatches.cs) | `[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.CreateVisuals))]` Postfix 零侵入挂接 |
| 四大背景 Boss & 图鉴集成 | `NCaveGodBossBackground.cs` / `NBestiaryLayoutCaveGod.cs`<br>`NAbyssalInkmawBossBackground.cs` / `NBestiaryLayoutAbyssalInkmaw.cs`<br>`NHumanFaceTowerBossBackground.cs` / `NBestiaryLayoutHumanFaceTower.cs`<br>`NSunAndMoonBossBackground.cs` / `NBestiaryLayoutSunAndMoon.cs` | 战斗背景与原生图鉴双路径同步佩戴圣诞帽 |
| 美术生产与自动化探针 | [`tools/ChristmasHatArt/build_christmas_hats.py`](../../tools/ChristmasHatArt/build_christmas_hats.py)<br>[`tools/ChristmasHatProbe/`](../../tools/ChristmasHatProbe/)<br>[`scripts/test-christmas-hats.ps1`](../../scripts/test-christmas-hats.ps1) | 贴图切分、全 74 怪 + 11 Boss 态 Vulkan 实渲、66 帧物理动图合成、日期边界与构装工厂负向隔离回归 |

### 3.2 顺带修复的跨版本/探针工程问题

- [`STS2_Things/Monsters/ThingsTetraConstruct.cs`](../../STS2_Things/Monsters/ThingsTetraConstruct.cs)：`FindActiveFurCoat` 参数类型收口为 `ICombatState`（消除 `v115.0` 编译差异）。
- [`tools/UnifiedPackageProbe/Program.cs`](../../tools/UnifiedPackageProbe/Program.cs)：`IsKnownModelBase` 补充 `AncientEventModel`（使新增先古之民事件模型纳入统一包元数据双向一致性校验）。

---

## 4. 构建与双版本实机验证记录（Verification Matrix）

| 验证项 | 目标版本 | 结果 | 详情 / 产物指纹 |
| --- | --- | --- | --- |
| Release 编译 + PCK 打包 + BaseLib 桥 + Harmony 校验 | `v115.0` | **PASS** | `0 warnings / 0 errors`；PCK SHA256 `8764427EE7E27AFEE75EC55CC96CD30A24453728585626EF14DD956916ED6AE2`（`761,228,772 bytes`）；`verify_pck.gd PASS`；`SavedProperty (61 types)`；`Harmony (3.3.1.0)` |
| Release 编译 + 复用 PCK + Harmony 校验 | `v111.1` | **PASS** | `0 warnings / 0 errors`；`STS2_Things.dll` SHA256 `D4A68BCC7F1CD25D93365C1F146A1C73FCC158EE4D416A9371A7E345C9EC39A3`；`SavedProperty (61 types)`；`Harmony (3.3.1.0)` |
| 四文件统一包构建与双版本元数据校验 | `unified` (`v111.1` + `v115.0`) | **PASS** | `STS2_Things.dll` SHA256 `2949905096B3424F33CD07049AD8FAEB402761908D423DEDEF3038C07A22F6B2`；`v111.1` `models=631` / `v115.0` `models=642` |
| 统一包原生启动回归 (`test-unified-startup.ps1`) | `v111.1` | **PASS** | `UNIFIED_STARTUP_LOAD_PASS (models=2291)` + Depths 事件 / 涅奥 / 药水图集 / 设置页签全绿 |
| 工程与 PCK 静态门禁 (`verify_project.py --pck`) | `unified` | **PASS** | `STS2_Things source audit: PASS`（零 `#if` / 零 `GD.Rand*()` / 零裸 `catch` / 全 `.import` 侧车齐备） |
| 全池圣诞帽 Vulkan 实机探针 (`test-christmas-hats.ps1 -Render`) | `v115.0` | **PASS** | **281 断言全过，退出码 0，0 RID 泄漏**（8 项日期边界 + 5 怪非节日 0 挂载 + 16 构装/道具负向排除 + 74 具标准怪实渲 + 11 态背景 Boss 实渲 + 66 帧物理 GIF） |
| 全池圣诞帽 Vulkan 实机探针 (`test-christmas-hats.ps1 -Render`) | `v111.1` | **PASS** | **277 断言全过，退出码 0，0 RID 泄漏**（全 74 具标准怪含原版场景复用的 `黄金甲虫`/`噬尸蛞蝓` 100% 走真实 `MonsterModel.CreateVisuals` Harmony Postfix + 11 态背景 Boss 实渲 + 66 帧物理 GIF） |
