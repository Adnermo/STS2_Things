# 第二幕全量骨骼动画 V3「反廉价动效 & 物种专属死亡演出」精修交付

- **日期**：`2026-12-07`
- **前序交付**：[`act2-spine-polish-and-turret-intent-20261206.md`](act2-spine-polish-and-turret-intent-20261206.md)（V2 首轮去拍扁 + 武装列车炮台意图防遗物遮挡；本次完整保留 `NParallelTrainCarTarget.cs` 改动不变）
- **范围**：第二幕「深处」全部 **17 具自定义非 Boss 怪物 Spine 4.2 骨架（`204` 条动画片段）** + [`NWaterSpongeVisuals.cs`](../../STS2_Things/Visuals/NWaterSpongeVisuals.cs) 死亡排水 3 行联动
- **原样保留未动**：`quirky_hopper`（原版二进制 `.skel`）、`chromatic_slime_{large,medium,small}`（已有零缩放/零旋转流体剪切套件与探针不变量）、第二幕 4 位 Boss（`CaveGod`、`BowlbugProgenitor`、`AbyssalInkmaw`、`HumanFaceTower`）、模组版本号（当前 `3.0.3`）、Steam `mods/` 与 `dist/` 发布包

---

## 1. 精修目标与 V3「反廉价」硬性准则

针对玩家/作者复审 V2 后的核心反馈——**「不要廉价的平移 旋转 拉伸，每个死亡动画都要符合怪物的特征」**，8 路并行子代理对照 `BowlbugProgenitorRig/anims.py` 与 `ChromaticSlimeRig` 标准，对 17 具骨架全部从 V1 原始干净基线重新导出 `animations`（`skeleton / bones / slots / skins / events` 与原版事件时间戳 **100% 保持不变**）：

1. **斩断整躯刚性大滑移（Slide）**：把攻击与死亡中的主骨水平大平移压低 **-40% ~ -85%**，用分节脊椎蓄力、肢体探出、头颈鞭打与重心沉降替代「整张贴图滑过去」。
2. **斩断整躯刚性翻倒（Tip / Flip）**：彻底移除 V2 遗留的整身歪倒死亡——`water_sponge` `die` 终角 **`-78° → +2.6°`**（双脚原地锁死 `y=0`）、`lantern_fish` **`+40° → +8.5°`**（缓沉平卧）、`radio_jellyfish` **`+27.5° → -1.2°`**（正姿降落伞缓沉，`dx 203 → 16.4px`）、`scale_peeler` **`+30° → +10.5°`**（直立凿喙插土）。
3. **斩断橡皮泥整体缩放（Stretch / Squash）**：主躯干缩放严格锁死在 `|s - 1| ≤ 0.040`（`fleeting_echo`、`silk_moth`、`great_silk_moth`、`reverse_salamander`、`human_face_column` 均为 **`0.000`**）；`human_face_column` 的 `die` 彻底废弃线性 `1→0` 圆柱缩水，改为 **`0.19s` `curve: "stepped"` 瞬时脆裂置换** + 8 块真实等重力抛物线翻滚弹跳碎石。
4. **17 只怪物 17 套独有物种特征 `die` 演出**：每只均有明确起承转合、多拍延迟/跟随与神经余颤，且除全隐/碎裂收尾（`fleeting_echo` 22 槽位全 `alpha=0x00`、`human_face_column` 碎石淡出）外，`die(end) == revive(0.0)` 精确零跳变（`t=0.0, r≤0.1°, s=0.00`）。

### V1 基线 vs V3 核心死亡对照板

![V1 基线 vs V3 核心 12 怪死亡对照板](../previews/act2-spine-v3-20261207/act2_v3_hero_compare.png)

---

## 2. 全 17 只怪物 V3 量化审计与专属死亡演出总表

总 `.spjson` 体积由 V1 基线 **`49.77 MB` → `25.86 MB`（`-48.0%`）**，`17/17` 骨架、`204/204` 片段基线契约 `ALL_OK = True`，全循环片段闭合零缺口，全三角网格 **`flips = 0`**。

| # | 怪物（Slug） | 片段 | 主骨 | 攻击 `dx`（V1 → V3） | `die` 终角（V1 → V3） | `die` 主骨 `\|s-1\|` | 全片非眼睑 `min_sy` | 体积（KB） | V3 物种专属 `die` 演出亮点 |
| :-: | :--- | :-: | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| 01 | `sanguine_leech` | 10 | `body` | `64.0 → 39.0` | `+0.0° → +2.2°` | `0.038` | `0.860` | `1363 → 630` | **撒盐抽搐 + 呕血蜷僵**：惊弓反拱 → 两次逆向蠕动痉挛 → 分节 S 形贴地僵蜷（死虫勾尾）→ `1.33s` 尾尖神经余颤与失血褪色 |
| 02 | `leech_mother` | 12 | `body` | `69.0 → 34.0` | `+0.0° → +3.1°` | `0.036` | `0.830` | `1794 → 778` | **母巢失压 / 育儿囊翻涌瘫伏**：底座锁死 `y=0`（消除合页翘底），异相幼囊躁动 → 逐囊塌垂 → 自前向后泄气与 `tail_0..4` 逐节摊平 → `1.49s` 中囊微颤 |
| 03 | `water_sponge` | 9 | `body` | `129.4 → 48.0` | `+0.0° → +2.6°` | `0.038` | `0.868` | `1141 → 497` | **原地咳水拧干 / 枯萎海绵壳**：废除 V2 `-78°` 翻倒；双足钉地，3 连高压咳水扭干 → 3 座烟囱朝 3 个方向垂萎 → `1.34s` 干喘褪赭色 + **C# 着色器同步排水** |
| 04 | `lantern_fish` | 10 | `body` | `140.0 → 74.0` | `+15.0° → +8.5°` | `0.031` | `0.917` | `2404 → 787` | **深海灯灭 / 落叶失浮缓沉**：废除 V2 `+40°` 翘头；双口喘息 + SOS 亮闪 → 落叶 S 曲线失浮下沉（鳍尾受流体上拖）→ 8 节钓竿级联垂落 + 灯丝 3 闪彻底熄灭 |
| 05 | `fleeting_echo` | 12 | `torso` | `49.9 → 50.5` | `+0.0° → +8.0°` | `0.000` | `0.880` | `3203 → 2091` | **残影逐肢剥离 + 星核熄灭**：22 槽位分层青色 `rgba` 消散（13 指尖 → 上臂 → 下臂 → 躯干 → 外壳碎片 → **孤立靛蓝四角星 `core` 悬停 `1.63s` 闪灭于 `1.87s`**），`summon` 精确逆凝聚 |
| 06 | `mycorrhizal_bulwark` | 14 | `body` | `92.0 → 27.0` | `-4.0° → +1.5°` | `0.036` | `0.945` | `1125 → 629` | **石盔闭盖 / 菌盾坐沉**：足部锚定 `y=0`，圆顶菌盖如丧钟石盔垂直扣落遮面，双臂内敛撑地；保留 Track 1 `robust`/`withered` `cap_posture` |
| 07 | `mycorrhizal_vanguard` | 14 | `body` | `79.0 → 26.5` | `-4.0° → -8.5°` | `0.032` | `0.945` | `1309 → 692` | **折茎枯萎 / 鞭根垂死**：中茎 S 形折断（`body -8.5°` 对冲 `neck +34.0°`），菌盖侧挂、双臂垂直垂死摆荡 → `1.58s` `hand_near` 抽搐 |
| 08 | `silk_moth` | 9 | `thorax` | `175.0 → 85.5` | `+16.0° → +9.5°` | `0.000` | `0.940` | `1217 → 649` | **折翼失速螺旋坠落 + 昆虫蜷足**：远翼卡死失速、近翼绝望拍打 1.5 下 → 昆虫式蜷足 → 异形覆翼着地 + `1.40s` 翅尖余颤 |
| 09 | `great_silk_moth` | 9 | `thorax` | `252.0 → 97.6` | `+14.0° → +8.2°` | `0.000` | `0.940` | `3791 → 1327` | **华幔缓坠 + 护茧蜷翼**：足爪紧拢悬丝茧 → 庄重两段式挂毯滑降 → 三层丝绒幕布逐层折叠（`wing_far → wing_hind → wing_near`） |
| 10 | `cave_maw` | 11 | `root` | `0.0 → 0.0` | `+0.0° → +0.0°` | `0.000` | `0.802` | `3817 → 2003` | **岩窟非对称塌方 / 噎舌闭颌**：废除对称活塞颌，改左右独立 `jaw_lr()`；噎咳甩舌 → **左岩棚率先塌落（`0.78s` 差 `162.1px`）右颌仍撑开** → `1.30s` 右颌砸闭、异拍闭眼 |
| 11 | `scale_peeler` | 10 | `trunk_base` | `30.5 → 22.1` | `+28.0° → +10.5°` | `0.040` | `0.900` | `989 → 495` | **蜕甲熄晶 / 凿喙插土**：`max_y=0.0` 零洞口缝隙；口光双闪嘶鸣 → **`plate_3→2→1→0` 逐片折平并熄晶为 `#6e7880ff`** → 颈环直落将白凿喙插入土缘；`revive` 逐片复燃 |
| 12 | `crystal_snail` | 11 | `root` | `69.6 → 59.9` | `+0.0° → +0.0°` | `0.000` | `0.805` | `2245 → 1090` | **脆晶共鸣缩壳**：18Hz 晶振颤栗 + 冰青色闪光 → 异拍闭眼 → 深度缩入晶簇外壳（攻击 `dx` 较 V2 `205.6` 压降 **`-70.9%`**） |
| 13 | `rock_snail` | 11 | `root` | `132.7 → 69.4` | `+0.0° → +0.0°` | `0.000` | `0.805` | `2269 → 1083` | **巨岩双震坠压 / 老龟异拍闭目**：两段重岩震地砸落 + 橙头前倾瘫出 + 后眼滞留半睁（攻击 `dx` 较 V2 `254.5` 压降 **`-72.7%`**） |
| 14 | `slime_snail` | 11 | `root` | `35.6 → 35.9` | `+0.0° → +0.0°` | `0.000` | `0.805` | `3335 → 1877` | **黏液双喷嚏瘫融 / 歪倒眼柄**：两次湿喷嚏甩飞 `drool_0..2` → 背部瘫融 + 双眼柄朝相反方向滑稽歪倒（攻击 `dx` 较 V2 `149.7` 压降 **`-76.0%`**） |
| 15 | `reverse_salamander` | 12 | `body` | `0.0 → 0.0` | `+1.2° → +2.5°` | `0.000` | `0.898` | `3748 → 1476` | **颌触地瘫伏 + 尾鳍行波拍平**：前肢先软（`0.72s` 下巴轻磕地）→ 后肢摊开 → 7 节 `tail_0..6` 行波级联（`-181°`、每节滞后 `0.065s`）拍平贴地 + 鳃羽逐片枯垂，胯部 `0.0px` 接缝 |
| 16 | `radio_jellyfish` | 24 | `root` | `37.3 → 57.0` | `+0.0° → -1.2°` | `0.000` | `0.917` | `15107 → 9616` | **电子管异拍爆灯 + 降落伞正姿沉底**：废除 V2 `+27.5°` 翻倒与 `203px` 漂移；22Hz 静电卡顿 → **双真空管眼错峰熄灭（`0.38s` / `0.86s` `#222a30ff`）** → 正姿缓沉触底、双天线折垂（同步清零 2 处 V2 `antenna_right` 翻面） |
| 17 | `human_face_column` | 15 | `motion` | `72.0 → 71.0` | `+0.0° → +0.0°` | `0.000` | `1.000` | `2103 → 757` | **砌石环错动 + `stepped` 瞬裂抛物弹跳**：Track 1 `rotate_cw`/`rotate_ccw` **逐字节不变**且与 Track 0 骨骼完全不相交；`row_0/1/2` 异相水平错缝摩擦 → **`0.19s` `stepped` `(1,1)→(0,0)` 零缩水瞬裂** → 8 块碎石真实等重力抛物线弹跳（`y ∈ [-171,-193]`，含 Godot `(0.41, 1.04)` 非均匀缩放补偿） |

> 注：`cave_maw` 的内部喉部 `throat` 在吼叫/吞咽时保留 `scale` 扩张（`root` 全程绝对静止 `(0,0)`）；`MycorrhizalTwinsRig/anims_shared.py` 已与 `mycorrhizal_bulwark/anims.py`、`mycorrhizal_vanguard/anims.py` 同步至完全一致（SHA256 `8449c956cf59`）。

### 代码联动：`NWaterSpongeVisuals.cs`（3 行）

在 [`STS2_Things/Visuals/NWaterSpongeVisuals.cs`](../../STS2_Things/Visuals/NWaterSpongeVisuals.cs#L53-L56) 中，当 `_creature?.Entity is { IsAlive: false }` 时将目标水量置为 `0f` 并以速率 `3.5f` 平滑插值，使蓝色水位着色器、膨胀缩放与接触阴影在 `1.50s` 三连咳水拧干死亡动画期间同步排空。

---

## 3. 全 17 怪 8 帧死亡总览与实解码 GIF 审计

### 3.1 全 17 只怪物 8 帧 `die` 分解总览板

![全 17 怪 8 帧 V3 死亡总览板](../previews/act2-spine-v3-20261207/act2_v3_all_17_die_montage.png)

### 3.2 全 17 支循环 `.gif` 双相位实解码复核板（`loop = 0`）

![全 17 支 V3 GIF 解码审计拼图](../previews/act2-spine-v3-20261207/all_17_v3_gifs_decoded_audit.png)

### 3.3 人面柱（`human_face_column`）Track 0 砌石错动与抛物线曲线审计图

![人面柱 V3 曲线与动作审计](../previews/act2-spine-v3-20261207/human_face_column_v3.png)

### 3.4 全 17 支循环预览 `.gif` 与独立 8 帧 `die` 分解条索引

| 怪物 | 循环预览 `.gif`（`loop=0`） | 8 帧死亡分解条 | 怪物 | 循环预览 `.gif`（`loop=0`） | 8 帧死亡分解条 |
| :--- | :---: | :---: | :--- | :---: | :---: |
| `sanguine_leech` | ![sanguine_leech](../previews/act2-spine-v3-20261207/sanguine_leech_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/sanguine_leech_die_strip.png) | `cave_maw` | ![cave_maw](../previews/act2-spine-v3-20261207/cave_maw_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/cave_maw_die_strip.png) |
| `leech_mother` | ![leech_mother](../previews/act2-spine-v3-20261207/leech_mother_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/leech_mother_die_strip.png) | `scale_peeler` | ![scale_peeler](../previews/act2-spine-v3-20261207/scale_peeler_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/scale_peeler_die_strip.png) |
| `water_sponge` | ![water_sponge](../previews/act2-spine-v3-20261207/water_sponge_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/water_sponge_die_strip.png) | `crystal_snail` | ![crystal_snail](../previews/act2-spine-v3-20261207/crystal_snail_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/crystal_snail_die_strip.png) |
| `lantern_fish` | ![lantern_fish](../previews/act2-spine-v3-20261207/lantern_fish_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/lantern_fish_die_strip.png) | `rock_snail` | ![rock_snail](../previews/act2-spine-v3-20261207/rock_snail_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/rock_snail_die_strip.png) |
| `fleeting_echo` | ![fleeting_echo](../previews/act2-spine-v3-20261207/fleeting_echo_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/fleeting_echo_die_strip.png) | `slime_snail` | ![slime_snail](../previews/act2-spine-v3-20261207/slime_snail_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/slime_snail_die_strip.png) |
| `mycorrhizal_bulwark` | ![mycorrhizal_bulwark](../previews/act2-spine-v3-20261207/mycorrhizal_bulwark_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/mycorrhizal_bulwark_die_strip.png) | `reverse_salamander` | ![reverse_salamander](../previews/act2-spine-v3-20261207/reverse_salamander_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/reverse_salamander_die_strip.png) |
| `mycorrhizal_vanguard` | ![mycorrhizal_vanguard](../previews/act2-spine-v3-20261207/mycorrhizal_vanguard_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/mycorrhizal_vanguard_die_strip.png) | `radio_jellyfish` | ![radio_jellyfish](../previews/act2-spine-v3-20261207/radio_jellyfish_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/radio_jellyfish_die_strip.png) |
| `silk_moth` | ![silk_moth](../previews/act2-spine-v3-20261207/silk_moth_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/silk_moth_die_strip.png) | `human_face_column` | ![human_face_column](../previews/act2-spine-v3-20261207/human_face_column_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/human_face_column_die_strip.png) |
| `great_silk_moth` | ![great_silk_moth](../previews/act2-spine-v3-20261207/great_silk_moth_v3.gif) | [8 帧条](../previews/act2-spine-v3-20261207/great_silk_moth_die_strip.png) | — | — | — |

---

## 4. 构建产物哈希、原生验证与诚实边界

### 4.1 双版本构建产物（未安装至 Steam `mods/`）

| 产物 | 字节数 | SHA-256 |
| :--- | ---: | :--- |
| `build/v114.0/STS2_Things.dll` | `7,267,840` | `8FB9FDD92867560BB1455DBA3B155D6DA1496AC38153262390DF148202D54E6E` |
| `build/v111.1/STS2_Things.dll` | `7,221,760` | `E0A0A42582DB149308B9225EFE0ACF7800E5A2F37D604E26755813A6A037015E` |
| `build/{v114.0,v111.1}/STS2_Things.pck`（共用全量导出） | `669,266,572` | `08552FC71C26991CC175D891C862F43EF42C8F32D18C2466D641FF144075B26F` |

### 4.2 已通过的真机与工具验证

- **双版本 `dotnet build -c Release -t:Rebuild`**：`v114.0`（`20.62s`）与 `v111.1`（`15.29s`）均 **`0 警告 / 0 错误`**（含 `NWaterSpongeVisuals.cs` 与既有 `NParallelTrainCarTarget.cs`）。
- **Godot 4.5.1 Mono 全量 `--import` + `--export-pack 'STS2 PCK'`**：`godot-import.log` 与 `godot-export.log` 经 `rg` 全文扫描 **`0 ERROR / 0 WARNING / 0 SCRIPT ERROR`**，零违禁构建目录条目。
- **`scripts/verify_pck.gd`**：`STS2_Things PCK runtime asset contract: PASS`（`EXIT=0`）。
- **双版本 `scripts/verify-harmony-targets.ps1`**：`v114.0` 与 `v111.1` 均通过 `Merchant bargain presence: PASS`、`Unified SavedProperty cache contract: PASS (47 types)`、`Harmony target probe: PASS (3.0.3.0)`。
- **双版本原生 `SlayTheSpire2.exe`（`MegaDot v4.5.1.m.14.mono.custom_build`）17 骨架 / 204 片段实载步进**：
  - `v0.114.0`：`EXIT=0`、`stderr=0 B`、**`SUMMARY rigs=17 anims=204 failures=0`**
  - `v0.111.1`：`EXIT=0`、`stderr=0 B`、**`SUMMARY rigs=17 anims=204 failures=0`**
- **7 组原生怪物行为探针（显式指向本次全新 `build/{ver}/STS2_Things.{dll,pck}`，合计 `1,353` 断言，全部 `stderr = 0 B`）**：
  - `test-water-sponge.ps1`（`v114.0`）：**`PASS (278 assertions)`**
  - `test-water-sponge.ps1`（`v111.1`）：**`PASS (278 assertions)`**
  - `test-sanguine-leech.ps1`（`v114.0`）：**`PASS (279 assertions)`**
  - `test-leech-mother.ps1`（`v114.0`）：**`PASS (121 assertions)`**
  - `test-mycorrhizal-twins.ps1`（`v114.0`）：**`PASS (107 assertions)`**
  - `test-silk-moth.ps1`（`v114.0`）：**`PASS (236 assertions)`**
  - `test-scale-peeler.ps1`（`v114.0`）：**`PASS (54 assertions)`**
- **独立结构与几何复核**：17 份 `.spjson` 基线契约 `ALL_OK = True`、`reverse_salamander.spjson` 经 `spine42_tool.py validate --samples 25` `12/12` 片段 `flips=0 [OK]`、`fleeting_echo` `die` 末帧与 `revive` 首帧 22/22 槽位均为 `alpha=0x00`。

### 4.3 诚实边界与已知现象

1. **`verify_project.py` 存在 1 条无关并发改动报错**：工作区并发修改了 `STS2_Things/Powers/ThingsOriginPower.cs:45`（改用 `ThingsSurrender.ResolveEffectiveMoveId(origin) == ThingsOriginFogmog.IllusionMoveId`），而 `scripts/verify_project.py:4133` 仍匹配旧字符串 `origin.NextMove.StateId == ThingsOriginFogmog.IllusionMoveId`。因该文件不属于本次任务范围，未越权修改；本次所有改动文件零告警，且 `dotnet build`、Godot 全量重导/导出、`verify_pck.gd`、双版 Harmony、双版 `MegaDot` 实载与 7 组探针均独立跑通。
2. **旧版独立探针退出码**：`test-{water-sponge,sanguine-leech,leech-mother,mycorrhizal-twins,silk-moth,scale-peeler}.ps1` 在无 `DOTNET_ROOT=.tmp/dotnet9` 时于 CoreCLR 10 退出阶段返回 `rc=1`，均发生在打印 `PASS (... assertions)` 之后且 `stderr = 0 B`。
3. **未改动发布项**：未修改版本号（仍为 `3.0.3`）、未覆盖 Steam `mods/`、未重打 `dist/` 统一包、未推送远端仓库。
4. **本次归属改动文件**：`STS2_Things/Visuals/NWaterSpongeVisuals.cs`、17 份 `STS2_Things/animations/monsters/<slug>/<slug>.spjson`、16 份 `tools/*Rig/*.py`（含同步后的 `MycorrhizalTwinsRig/{anims_shared.py,mycorrhizal_bulwark/anims.py,mycorrhizal_vanguard/anims.py}`）及本次交付文档/预览；既有并发修改（`ThingsHumanFaceColumn.cs`、`ThingsRadioJellyfish.cs`、`ThingsOriginPower.cs`、`journey_rail_treasure` 等）均原样保留未动。
