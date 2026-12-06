# 第二幕全量骨骼动画精修 & 武装列车炮台意图防遮挡交付（2026-12-06）

> **摘要**：针对玩家反馈的“二层怪物骨骼动画僵硬（水蛭直接瘪下去、余影魔动作僵硬）”与“三层武装列车背景炮台意图被遗物 UI 遮挡”两项问题，本轮通过 **9 路并行子代理**（文件所有权完全互斥）完成 **17 个第二幕自定义非 Boss 怪物 Spine 4.2 骨架（共 204 个动画片段）** 的源码级全量精修，以及 **`NParallelTrainCarTarget.cs`** 炮台意图锚点下移与动态 Canvas 遗物避让改造。全量通过 **`v0.114.0` 与 `v0.111.1` 双版本 `0 警告 / 0 错误` 构建**（完整导出共享 `STS2_Things.pck`，体积净减 **`24.44 MiB`**）、**双版本原生 `SlayTheSpire2.exe` (`MegaDot 4.5.1`) `17/17` 骨架 `204/204` 片段实载步进零报错** 及专项原生探针校验。未改动版本号（维持 `3.0.0`），未覆盖 Steam `mods/` 或重打 `dist/`。

---

## 1. 成品（Finished Artifacts）

### 1.1 前后核心对照总览（去“拍扁”与动作张力升级）

![第二幕 12 组核心 Before/After 对照](../previews/act2-spine-polish-20261206/act2_before_after_hero_compare.png)

### 1.2 三层武装列车炮台意图防遮挡（5 节车厢布局审计 + 原生 Godot 实景）

![武装列车 5 节车厢炮台意图与 1–4 排遗物净空审计](../previews/act2-spine-polish-20261206/turret_intent_layout_audit.png)

![武装列车原生 Godot 4.5.1 1920x1080 4P 渲染](../previews/act2-spine-polish-20261206/train_parallel_open_deck_native.png)

### 1.3 全量产物与构建指纹（双版本 `0w / 0e`）

| 目标版本 | 文件 | 字节数 | SHA256 |
| --- | --- | ---: | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,200,256` | `633C1559CDBB5613168A9376AFDA18F948EABBAD00F537941F682D64E4637020` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `7562F50F0A2FA7BC085021F62961A6F435A275E6A00ECD5B5DFB7138BEED2D20` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,151,104` | `C277AFDD6CCBF4B9140ACD05EF4664AD2810F0F3F60614296FB3F5B88E125F87` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `F656A50CAD5FB2C2F93E4D913481A741ED75742453DD091A3A98E1C06E0369A3` |
| 共享资源包 | `build/{v114.0,v111.1}/STS2_Things.pck` | `666,261,652` | `1B89A16BC8813889DE5688E4B36B1B70E6AD3FB96DEDE45CCA7CE416687460ED` |

> **瘦身收益**：17 份 `.spjson` 经无损 60 Hz 三次贝塞尔曲线拟合与紧凑序列化后，总占用由 **`49.77 MB` 降至 `25.05 MB`（`-49.7%`）**，驱动完整 `STS2_Things.pck` 从 `691,892,860 B` 缩减至 `666,261,652 B`（**`-25.63 MB` / `-24.44 MiB`**）。

### 1.4 17 具第二幕骨架精修总表（`204` 个动画片段）

| 怪物 Slug | 中文名 | 片段数 | 体积变化（KB） | 最低非眼部 `scaleY`（部位） | 网格翻面（前→后） | 核心精修亮点 |
| --- | --- | ---: | ---: | --- | --- | --- |
| `sanguine_leech` | 嗜血水蛭 | 10 | `1,363 → 569` | **`0.83`**（`die/body`，原 `0.35`） | `0 → 0` | 彻底消除“拍扁薄饼”死亡，改为痉挛仰口→圆管饱满伏地；待机最大角幅 `2.8°→28.8°`，眼镜蛇式蓄力扑咬、`curl` 紧缩护盾、`feed` 吞咽食团波 |
| `leech_mother` | 水蛭母体 | 12 | `1,794 → 719` | **`0.82`**（`die/body`，原 `0.61`） | `0 → 0` | 消除 `die` 压瘪与 4 骨僵硬桩；`idle` 角幅 `0.9°→24.5°`；育儿囊重力贴地；`cast` 与 `summon` 彻底拆分；`crush` 高抬猛压 |
| `fleeting_echo` | 余影魔 | 12 | `3,203 → 2,098` | **`0.76`**（`pulse/core`；`die` `0.34→0.90`） | **`1 → 0`** | 解析式二连杆下臂落地求解修复原 `attack` FABRIK 翻面；释放全部 85 骨（四臂/指节/肋板/双飘带）；`die` 取消 `0.40×0.34` 微缩改为全尺寸嘶嚎垂落消散；60fps `1,199` 帧零翻面 |
| `water_sponge` | 吸水海绵 | 9 | `1,141 → 481` | **`0.82`**（`die/body`，原 `0.38`） | `0 → 0` | 消除 `sy=0.38` 拍扁，改为饱满俏皮的右侧醉倒 `r=-78°` + 统一踝部锁定；水腹晃动、三冠错相摇摆、`soak` 胀圆、`cast` 高压喷水反冲抖动 |
| `lantern_fish` | 提灯鱼 | 10 | `2,404 → 755` | **`0.89`**（`die/body`，原 `0.75`） | `0 → 0` | 原 58 行极简脚本全量重写并启用全 20 骨协同；8 节提灯茎连续摆浪；新增 `export_from_spjson.py` 无 `parts/` 可复现导出；`power_up` 独立于 `cast`；`die` 熄灯俯冲触底 |
| `silk_moth` | 丝蛾 | 9 | `1,217 → 613` | **`0.88`**（`die/wing_near`，原 `0.65`） | `0 → 0` | 修正翼拍极性与丝带迎风方向；2.4× 非对称振翅（慢回程→快下扑→滑翔）；新增 `wing_tuck()` 封堵肩部斜切缝；`die` 旋翼自然垂落 |
| `great_silk_moth` | 大丝蛾 | 9 | `3,791 → 1,292` | **`0.88`**（`die/wing_near`，原 `0.73`） | `0 → 0` | 1.20s 沉稳三平面视差翼拍（较丝蛾慢 1.5×）；`cast` 清晰双拍交替放丝（`0.62s/0.78s`）；修掉首版触角尖端 2 处微翻面 |
| `mycorrhizal_bulwark` | 菌根壁垒 | 14 | `1,125 → 613` | **`0.84`**（`summon`；`die` `0.58→0.91`） | `0 → 0` | 消除 `sy=0.58` 拍扁，改为重木枯萎侧倒；`seat_cap()` 封堵菌盖额缝；重盾式 `guard` 与头槌 `attack`，保留 `cap_posture` Track 1 叠加 |
| `mycorrhizal_vanguard` | 菌根先锋 | 14 | `1,309 → 669` | **`0.84`**（`summon`；`die` `0.58→0.91`） | `0 → 0` | 与壁垒拆出鲜明个性：警觉修长摆动、长臂连鞭 `attack/double_attack`、`exchange` 朝右伸臂传液；同步更新双子 `anims.py` 副本 |
| `cave_maw` | 洞穴巨口 | 11 | `3,817 → 1,861` | **`0.77`**（`die/tongue_0`，原 `0.61`） | `0 → 0` | 正弦拱形唇廓与咽喉反向补偿；待机上颚呼吸幅值 `4.2px → 54.2px`；滚舌/瞄视/双眨眼；`devour` 巨口真空吸入；`die` 紧闭收舌 |
| `scale_peeler` | 剥鳞虫 | 10 | `989 → 481` | **`0.82`**（`die/trunk_base`） | `0 → 0` | 锁定 `trunk_base max_y == 0` 解决土堆 14px 边缘露底并修正 `summon` 下潜穿底；眼镜蛇式高抬 `attack/slam`、高低双咬 `flurry`、背晶震颤 |
| `crystal_snail` | 水晶蜗牛 | 11 | `2,245 → 1,034` | **`0.80`**（`retreat/stalk_0_socket`） | `0 → 0` | 适配 Godot `0.22×` 缩放倍率；机警嗅探与惊跳回收；修正 `retreat` 缩壳反向倾角（前倾护头）；叠合手绘水晶壳复核零缝 |
| `rock_snail` | 岩石蜗牛 | 11 | `2,269 → 1,010` | **`0.80`**（`retreat/stalk_0_socket`） | `0 → 0` | 沉重负壳喘息与攻城槌冲撞（`impact@0.62`）；收紧后仰 `shell -r` 消除首版岩壳前檐暗缝；60fps 全帧零翻面 |
| `slime_snail` | 史莱姆蜗牛 | 11 | `3,335 → 1,757` | **`0.80`**（`retreat/stalk_0_socket`） | `0 → 0` | 湿滑背肋蠕动与滑稽咽喉吞咽；`drool_0..2` 改为向下湿润拉伸并前扇展开，挥击/吐液呈湿润钟摆甩动 |
| `reverse_salamander` | 逆流蝾螈 | 12 | `3,748 → 1,439` | **`0.89`**（`die/belly`） | `0 → 0` | 唤醒原 `0.30°` 冻结待机（7 节大尾 S 波 + 3 对金鳃拂动）；修复后臀接缝裂缝（`52px→1..6px`）；拆分 `cast`/`recall`；`die` 巨尾 `-102°` 展开伏地 |
| `radio_jellyfish` | 电台水母 | 24 | `15,107 → 9,533` | **`0.84`**（`die/mouth`，原 `0.50`） | **`58 → 0`** | 清除原版 `die`(40)/`revive`(58) 全部触手翻面；两拍喷射游动与 6 触手拖尾；16 支 `playback_{0..3}_{0..3}` 节奏增强；`die` 断电倾斜 `27.5°` 飘落 |
| `human_face_column` | 人面石柱 | 15 | `2,103 → 725` | **`1.00`**（Track 0 `motion`） | 字节一致 | 严格保留 Track 1 `rotate_cw/ccw` 与 `die` 碎裂字节一致；12 支 Track 0 线性位移升级为 98 枚 Spine 4.2 贝塞尔关键帧（蓄力/2 帧卡肉/阻尼回弹，`0px` 抬升缝） |

> **本轮按设计保留未动项**：`quirky_hopper`（原生二进制 `.skel`）、`chromatic_slime_{large,medium,small}`（既有 589–886 行零缩放流体剪切体系，守 `ChromaticSlimeProbe` 硬约束）、第二幕 Boss（`CaveGod` 本会话刚重构、`BowlbugProgenitor` 为规范标杆、`AbyssalInkmaw` 与 `HumanFaceTower` 属大型 Boss 骨架）。

---

## 2. 设计与规格（Design & Specs）

### 2.1 骨骼动画安全合并与物理约束

- **零贴图/UV/契约漂移**：全部 17 具怪物均在对应 `tools/*Rig/anims*.py` 维护源上编写与导出，合并写回 `STS2_Things/animations/monsters/<slug>/<slug>.spjson` 时**仅替换 `animations`**，保证 `skeleton`、`bones`（含 `ARROW_HIT`）、`slots`（含 `ARROW_HIT_BACK`/`ARROW_HIT_FRONT`）、`skins`、顶层及逐片段 `events`（与 C# `WaitForPose` 命中时刻）100% 与基线相等。
- **反“拍扁”体积守恒**：禁止对主躯干使用 uncompensated `scaleY` 压扁（`die` 均通过关节旋转、前倒、侧翻、蜷缩、垂尾、低明度着色表达失能，全部非眼部骨骼 `min_sy >= 0.76`，主躯干死亡 `min_sy = 0.82..0.91`）。
- **网格翻面门禁**：通过 `spine42_tool.py` 在密集采样下对比每枚加权三角形相对 setup pose 的有向面积符号，确保全部 17 具怪物 `flips = 0`（同时顺带修复原版 `fleeting_echo/attack` 1 处与 `radio_jellyfish/die,revive` 40/58 处存量翻面）。
- **无缝循环与 3 拍打击节奏**：所有 `*_loop` 片段首尾值及切线闭合（误差 `0`）；攻击/施法遵循 **可读蓄力 → 对齐原事件时刻的爆发命中与 2–4 帧顿帧 → 错相惯性跟随与弹性回位**。

### 2.2 武装列车炮台意图防遮挡规格（`NParallelTrainCarTarget.cs`）

- **根因**：`NThingsBackgroundViewportFitter` 在 `1920×1080` 下缩放 `s = 0.845833`（居中 `(960, 540)`）。旧锚点 `_turretLocalOffset + (-175, -68)` 叠加 `NIntent._Process` 向上浮动 `-18` 本地像素后，意图顶边高达 **`y = 117.2px`**（`21:9` 更是 `81.5px`），直接被第一排遗物（`82..150px`）半遮、被第二排遗物（`150..218px`）完全淹没。
- **改动**：
  1. 将默认意图锚点改为 `DefaultIntentOffsetFromTurretBase = new(0f, 72f)`（炮塔转座正下方暗色车体上沿，避开两侧暖黄壁灯、炮口激光、左侧 4 名玩家与右侧敌人），并以 `DefaultIntentHeightLocalPx = 64f` 消除 `Size.Y = 40 → 64` 延迟跳动。
  2. 新增 `SyncIntentAndHealthBarVerticalClearance` + `TryGetTopHudBottomCanvasY`：绕开 `NTopBar`/`NRelicInventory` `anchors_preset = 15` 全屏矩形陷阱，实时读取 `TopBar/BgImage` 底边、`NRelicInventory.GetBottomOfInventory()` 与零 GC `for` 循环可见 `RelicNodes` 底边，将意图浮动顶边钳制在 `hudBottomCanvasY + 14f` 下方（最大下移 `MaxIntentLocalY = -215f`），并联动 `%HealthBar` 保持 `>= 14.4px`（`16:9`）净空，双版本 API（`v114.0` 与 `v111.1`）完全一致。
- **`1920×1080` 净空（以 `GrandPassenger` 为例，车厢栏杆 `y = 532.7px`）**：
  - 1 排遗物（`150px`）：默认顶边 `235.6px`（**`+85.6px`**）
  - 2 排遗物（`218px`）：默认顶边 `235.6px`（**`+17.6px`**）
  - 3 排遗物（`286px`）：动态钳制顶边 `300.0px`（**`+14.0px`**，名牌距栏杆 `+97.3px`）
  - 4 排遗物（`354px`）：动态钳制顶边 `368.0px`（**`+14.0px`**，名牌距栏杆 `+29.3px`）
  - `21:9`（`2560×1080`）：1 排 `+51.8px`，2–3 排动态钳制 `+14.0px`，4 排 `+6.4px`。

---

## 3. 衍生物与可复现维护源（Derivatives & Intermediate Assets）

### 3.1 修改/新增源码与脚本清单

- **C# 视觉控制**：`STS2_Things/Visuals/NParallelTrainCarTarget.cs`
- **维护源脚本（16 份）**：
  - `tools/SanguineLeechRig/anims.py`、`tools/LeechMotherRig/anims.py`、`tools/FleetingEchoRig/anims.py`
  - `tools/WaterSpongeRig/anims.py`、`tools/LanternFishRig/anims.py`、`tools/LanternFishRig/export_from_spjson.py`（新增）
  - `tools/SilkMothRig/anims.py`、`tools/GreatSilkMothRig/anims.py`
  - `tools/MycorrhizalTwinsRig/anims_shared.py`（同步至 `mycorrhizal_bulwark/anims.py` 与 `mycorrhizal_vanguard/anims.py`）
  - `tools/CaveMawRig/anims.py`、`tools/ScalePeelerRig/anims.py`、`tools/DepthsSnailsRig/snail_anims.py`
  - `tools/ReverseSalamanderRig/anims.py`、`tools/RadioJellyfishRig/anims.py`
  - `tools/HumanFaceColumnRig/polish_track0.py`（新增）
- **运行时骨架（17 份）**：`STS2_Things/animations/monsters/<slug>/<slug>.spjson`

### 3.2 关键定格与专项接触表（节选，全套 40 份归档于 `docs/previews/act2-spine-polish-20261206/`）

| 角色 | 定格接触表 |
| --- | --- |
| 嗜血水蛭 / 水蛭母体 | ![嗜血水蛭](../previews/act2-spine-polish-20261206/sanguine_leech_after.png) ![水蛭母体](../previews/act2-spine-polish-20261206/leech_mother_after.png) |
| 余影魔（A/B 全 8 招） | ![余影魔 A](../previews/act2-spine-polish-20261206/fleeting_echo_after_a.png) ![余影魔 B](../previews/act2-spine-polish-20261206/fleeting_echo_after_b.png) |
| 水晶/岩石蜗牛（叠合手绘外壳复核） | ![水晶蜗牛带壳](../previews/act2-spine-polish-20261206/crystal_snail_with_shell.png) ![岩石蜗牛带壳](../previews/act2-spine-polish-20261206/rock_snail_with_shell.png) |
| 人面石柱（3 层叠柱 + 贝塞尔前后曲线） | ![人面石柱](../previews/act2-spine-polish-20261206/human_face_column_after.png) |

<details>
<summary>展开查看其余 11 张单怪定格接触表</summary>

- ![吸水海绵](../previews/act2-spine-polish-20261206/water_sponge_after.png)
- ![提灯鱼](../previews/act2-spine-polish-20261206/lantern_fish_after.png)
- ![丝蛾](../previews/act2-spine-polish-20261206/silk_moth_after.png)
- ![大丝蛾](../previews/act2-spine-polish-20261206/great_silk_moth_after.png)
- ![菌根壁垒](../previews/act2-spine-polish-20261206/mycorrhizal_bulwark_after.png)
- ![菌根先锋](../previews/act2-spine-polish-20261206/mycorrhizal_vanguard_after.png)
- ![洞穴巨口](../previews/act2-spine-polish-20261206/cave_maw_after.png)
- ![剥鳞虫](../previews/act2-spine-polish-20261206/scale_peeler_after.png)
- ![水晶蜗牛本体](../previews/act2-spine-polish-20261206/crystal_snail_after.png)
- ![岩石蜗牛本体](../previews/act2-spine-polish-20261206/rock_snail_after.png)
- ![史莱姆蜗牛](../previews/act2-spine-polish-20261206/slime_snail_after.png)
- ![逆流蝾螈](../previews/act2-spine-polish-20261206/reverse_salamander_after.png)
- ![电台水母](../previews/act2-spine-polish-20261206/radio_jellyfish_after.png)

</details>

---

## 4. 动画渲染 GIF（16 支循环 `.gif`，已离线加权网格采样编码并解帧复核）

> 说明：以下 16 支 `.gif` 由离线 Spine 4.2 加权三角网格光栅器直接读取最终部署 `.spjson` + `.atlas` + `.png` 渲染编码（`loop=0`，`16–18 fps`，非 `human_face_column` 全覆盖；`human_face_column` 见上方 3 层叠柱与贝塞尔曲线对比图）。全部 16 支已逐一解码抽帧复核，无调色板坏块、空帧或残影：

![16 支循环 GIF 解码抽帧总检](../previews/act2-spine-polish-20261206/all_16_gifs_decoded_audit.png)

| 嗜血水蛭 (`sanguine_leech`) | 水蛭母体 (`leech_mother`) |
| :---: | :---: |
| ![sanguine_leech](../previews/act2-spine-polish-20261206/sanguine_leech_after.gif) | ![leech_mother](../previews/act2-spine-polish-20261206/leech_mother_after.gif) |
| **余影魔 (`fleeting_echo`)** | **吸水海绵 (`water_sponge`)** |
| ![fleeting_echo](../previews/act2-spine-polish-20261206/fleeting_echo_after.gif) | ![water_sponge](../previews/act2-spine-polish-20261206/water_sponge_after.gif) |
| **提灯鱼 (`lantern_fish`)** | **丝蛾 (`silk_moth`)** |
| ![lantern_fish](../previews/act2-spine-polish-20261206/lantern_fish_after.gif) | ![silk_moth](../previews/act2-spine-polish-20261206/silk_moth_after.gif) |
| **大丝蛾 (`great_silk_moth`)** | **菌根壁垒 (`mycorrhizal_bulwark`)** |
| ![great_silk_moth](../previews/act2-spine-polish-20261206/great_silk_moth_after.gif) | ![mycorrhizal_bulwark](../previews/act2-spine-polish-20261206/mycorrhizal_bulwark_after.gif) |
| **菌根先锋 (`mycorrhizal_vanguard`)** | **洞穴巨口 (`cave_maw`)** |
| ![mycorrhizal_vanguard](../previews/act2-spine-polish-20261206/mycorrhizal_vanguard_after.gif) | ![cave_maw](../previews/act2-spine-polish-20261206/cave_maw_after.gif) |
| **剥鳞虫 (`scale_peeler`)** | **水晶蜗牛 (`crystal_snail`)** |
| ![scale_peeler](../previews/act2-spine-polish-20261206/scale_peeler_after.gif) | ![crystal_snail](../previews/act2-spine-polish-20261206/crystal_snail_after.gif) |
| **岩石蜗牛 (`rock_snail`)** | **史莱姆蜗牛 (`slime_snail`)** |
| ![rock_snail](../previews/act2-spine-polish-20261206/rock_snail_after.gif) | ![slime_snail](../previews/act2-spine-polish-20261206/slime_snail_after.gif) |
| **逆流蝾螈 (`reverse_salamander`)** | **电台水母 (`radio_jellyfish`)** |
| ![reverse_salamander](../previews/act2-spine-polish-20261206/reverse_salamander_after.gif) | ![radio_jellyfish](../previews/act2-spine-polish-20261206/radio_jellyfish_after.gif) |

---

## 5. 验证记录与诚实边界

| 验证层级 | 结果 | 说明 |
| --- | --- | --- |
| 源码与资源静态审计 (`verify_project.py` / `verify_fmod.py` / PCK contract) | **PASS** | 零违规、零 Godot 导入 `ERROR`/`WARNING` |
| 父级 17 具骨架基线一致性 + 循环闭合 + `scaleY` 审计 | **PASS** | 17/17 骨架 `204/204` 片段结构/事件 100% 一致，总大小 `-49.7%` |
| 密集三角翻面校验 (`spine42_tool.py` / 60fps 检查) | **PASS** | 17/17 骨架全部 `flips = 0` |
| 双版本完整构建 (`build.ps1` `v114.0` 全量 PCK + `v111.1` `-ReusePck`) | **PASS (`0w/0e`)** | 均通过 `Merchant bargain`、`SavedProperty (47)` 与 `Harmony target probe (3.0.3.0)` |
| **原生 `SlayTheSpire2.exe` (`MegaDot 4.5.1`) 实载 17 骨架步进（`v114.0` & `v111.1`）** | **PASS (`exit 0`)** | 挂载最终 `STS2_Things.pck`，`17/17` 骨架、`204/204` 片段按 `[0..100%]` 步进 `update_world_transform()`，`failures=0` |
| 原生武装列车背景探针 (`test-journey-train.ps1 -OnlyParallel -SkipAnimations`) | **PASS (`exit 0`)** | `v114.0` **50 断言**（`3.54 ms/f`）；`v111.1` **50 断言**（`3.43 ms/f`） |
| 原生怪物行为探针（`v114.0`） | **PASS (`err=0B`)** | `SanguineLeech` 279、`LeechMother` 121、`MycorrhizalTwins` 107、`WaterSponge` 278、`SilkMoth` 236、`ScalePeeler` 54 断言全通过，均 `stderr=0B`（旧版独立脚本在 CoreCLR 10 退出阶段返回非零退码，与断言无关） |
| **未执行项（诚实声明）** | — | 未启动交互式完整对局实机录屏（列车炮台意图与 2–4 排遗物动态避让已通过双版本 API 核对 + `1920×1080` 精确坐标叠图 + 原生 `JourneyTrain` 探针验证）；`test-column-rules.ps1` 存在既有脚本路径缺 `../ProbeSupport/ProbeRuntimeApi.cs` 编译问题（`human_face_column` 骨架已通过双版本原生 `MegaDot` 实载与字节校验）；未安装到 Steam `mods/`、未重打 `dist/` 统一包、未推送远端 |
