# 第三章征程·列车专属事件交付：《餐车调酒师的星海吧台》与《海上信号楼与扳道闸》

本交付归档第三章「征程（`ThingsJourney`）」新增的两项列车专属事件（`ThingsJourney.AllTrainEvents` 扩容至 **8** 项）、全部 **2** 件新增事件遗物、**13** 瓶新增事件药水（1 瓶信号烟雾弹 + 12 瓶模块化星海特调鸡尾酒），以及双版本编译、3634 项原生探针回归与全量 Godot 实机截图验收结果。

---

## 一、事件 #1：《餐车调酒师的星海吧台 / The Starlight Bar Car》

- **类型与路由**：`ThingsStarlightBarCar`（`IsShared => false`，仅加入 `ThingsJourney.AllTrainEvents`，不会混入长廊或荣耀事件池）
- **核心机制（已按需求移除原 B 项，仅保留 A / C 双分支）**：
  - **亲调「星海特调」（`MIX_COCKTAIL` / 添水锁定 `MIX_COCKTAIL_LOCKED`）**：三阶段定制调酒流程——先在 **3 种基酒**（烈日朗姆 `+2` 能量 / 潮汐金酒 `+20` 格挡 / 深潜苦艾 抽 `4` 张牌）中选 1，再从 **4 种海盐辅料**中随机滚出 3 选 1（熔金辣油 `+3` 力量 / 雾海冰晶 本回合手牌耗能 `-1` / 星霜海盐 全体敌人 `2` 易伤 + `2` 虚弱 / 琥珀回甘 回复 `15` 生命 + `2` 残影），产出 12 个独立 `EventPotionPool` 具体药水类之一；药水栏满时自动回退至 `RewardsCmd.OfferCustom`（玩家可丢弃旧药水后再领特调）。
  - **点一杯清醒苏打（`SOBER_SODA`）**：永久获得 `+1` 药水栏位（`PlayerCmd.GainMaxPotionCount`）并获得 1 瓶随机战斗外药水；若被「添水」等效果禁止获取药水，则回退为回复 `15` 点生命。

### 1.1 实机 `NEventLayout` 全界面（1920×1080）

````carousel
![餐车调酒师的星海吧台 · 初始页（中文）](../previews/journey_bar_switchbox/bar-event-initial-zhs.png)
<!-- slide -->
![The Starlight Bar Car · Initial Page (English)](../previews/journey_bar_switchbox/bar-event-initial-eng.png)
<!-- slide -->
![餐车调酒师的星海吧台 · 阶段二：选择星海基酒](../previews/journey_bar_switchbox/bar-event-choose_base-zhs.png)
<!-- slide -->
![餐车调酒师的星海吧台 · 阶段三：三选一海盐辅料](../previews/journey_bar_switchbox/bar-event-choose_garnish-zhs.png)
````

---

## 二、事件 #2：《海上信号楼与扳道闸 / The Sea-Signal Switchbox》

- **类型与路由**：`ThingsSeaSignalSwitchbox`（**`IsShared => true`**，联机共享决议；地图节点改写由首位共享行动者执行一次，避免多人重复翻倍改图）
- **核心机制（原生修改 `MapPoint.PointType` + 实时调用 `NMapScreen.Instance?.RefreshAllPointVisuals()` + `SerializableActMap` 原生读档持久化 + 严格保护已贴任务节点 `Quests.Count == 0`）**：
  - **强扳快车红闸（`RED_LEVER` / 无前方可改怪物时锁定 `RED_LEVER_LOCKED`）**：将前方可达的随机至多 2 个未访问可修改普通怪物节点改写为 **1 处休息处 + 1 处宝箱**；每人获得事件遗物 **《超速罚单》**（`ThingsOverrunTicket`：下 `2` 场战斗敌人开局获得 `+2` 力量，获胜后额外获得 `+65` 金币，逃跑不误扣次数，耗尽转 `Disabled`）。
  - **锁死雾海蓝闸（`BLUE_LEVER` / 无前方可改精英时锁定 `BLUE_LEVER_LOCKED`）**：将前方可达的随机 1 个未访问可修改精英节点改写为 **宝箱**；每人获得事件药水 **《信号烟雾弹》**（`ThingsSignalSmokePotion`：获得 `12` 点格挡，本回合所有敌人通过原生 `ShacklingPotionPower` 失去 `4` 点力量；禁止获取药水时回退 `+55` 金币）。
  - **拉响星轨金闸（`GOLD_LEVER`，常驻解锁）**：不改道；每人获得事件遗物 **《星轨时刻表》**（`ThingsStarRailTimetable`：进入征程列车站点回复 `6` 生命并得 `25` 金币；进入征程长廊房间则在当前或下场战斗第 1 回合额外抽 `1` 张牌；同层重载防重复触发；重复获取回退 `+100` 金币）。

### 2.1 实机 `NEventLayout` 全界面（1920×1080）

````carousel
![海上信号楼与扳道闸 · 初始页（中文）](../previews/journey_bar_switchbox/switchbox-event-initial-zhs.png)
<!-- slide -->
![The Sea-Signal Switchbox · Initial Page (English)](../previews/journey_bar_switchbox/switchbox-event-initial-eng.png)
````

### 2.2 原生地图节点实时改写对比（`NNormalMapPoint`）

![海上信号楼与扳道闸 · 地图节点实时改写对比](../previews/journey_bar_switchbox/switchbox-map-mutation-zhs.png)

---

## 三、全部衍生物实机渲染总览

### 3.1 新增事件遗物（2 件 · 原生 `NRelic` / `NRelicInventoryHolder`）

![海上信号楼与扳道闸 · 2 件新增事件遗物实机渲染](../previews/journey_bar_switchbox/bar-switchbox-relics-zhs.png)

| 遗物 ID | 中文名 / 英文名 | 池归属 | 机制摘要 |
| --- | --- | --- | --- |
| `THINGS_OVERRUN_TICKET` | 超速罚单 / Overrun Ticket | `EventRelicPool` | 计数 `2`：下 2 战敌人开局 `+2` 力量，胜场额外 `+65` 金币，逃跑不扣次数，归零禁用 |
| `THINGS_STAR_RAIL_TIMETABLE` | 星轨时刻表 / Star-Rail Timetable | `EventRelicPool` | 列车站点回复 `6` HP + `25` 金币；长廊房间令当前/下战首回合额外抽 `1` 张牌 |

### 3.2 新增事件药水（13 瓶 · 原生 `NPotion` / `PotionAtlas`）

````carousel
![星海吧台与海上信号楼 · 全部 13 瓶新增事件药水实机渲染](../previews/journey_bar_switchbox/bar-switchbox-potions-all13-zhs.png)
<!-- slide -->
![v6 原版 2D 哑光水粉药水 × STS2-V111 原版药水并排与 HUD 60×60 实测对比](../previews/journey_bar_switchbox/potions-v6-vanilla-audit.png)
<!-- slide -->
![全部 13 瓶新增事件药水 256×256 / 80×80 图集导出总览](../previews/journey_bar_switchbox/potions-all13-sheet.png)
````

| 类别 | 数量 | 池归属与序列化 | 资产与设计说明 |
| --- | --- | --- | --- |
| **信号烟雾弹** (`ThingsSignalSmokePotion`) | 1 瓶 | `EventPotionPool` (`CanBeGeneratedInCombat => false`) | 12 格挡 + 原生 `ShacklingPotionPower(4)` 全敌本回合 `-4` 力量；`v6` 重绘：哑光暗铜罐身搭配深褐凹槽笔触、顶部拉环真实镂空透底、灰绿半透玻璃与扁平 2D 旋涡烟雾，原生倾角 `+41.9°`，`256/80/outline/.tres` 齐备 |
| **星海特调系列** (`ThingsCocktail{Rum,Gin,Absinthe}{Chili,Ice,Sugar,Honey}`) | 12 瓶 | 12 个独立 `sealed` 子类注册于 `EventPotionPool` | 原生 `SerializablePotion` 仅序列化 `ModelId + SlotIndex`，12 独立子类确保读档/联机/药水图鉴 100% 原生保真；4 款 `v6` 原版画风均按 `STS2-V111` 剥除 `8px RGBA(0,0,0,127)` 描边后的 2×2 原画参考重绘，还原微粉质感薄雾玻璃壁、近水平液面、扁平 2D 气泡（无柔光光晕）与厚实软木塞，无角标、原生对角倾角 `37.1°–42.9°`（`pack_assets.py` 移除二次旋转以避免液面歪斜） |

---

## 四、关键实现文件与验证矩阵

- **新增 C# 源码（零 `#if` 条件编译，原生跨 `v111.1` & `v114.0`）**：
  - `STS2_Things/Events/ThingsStarlightBarCar.cs`
  - `STS2_Things/Events/ThingsSeaSignalSwitchbox.cs`
  - `STS2_Things/Relics/ThingsOverrunTicket.cs`
  - `STS2_Things/Relics/ThingsStarRailTimetable.cs`
  - `STS2_Things/Potions/ThingsSignalSmokePotion.cs`
  - `STS2_Things/Potions/ThingsStarlightCocktails.cs`
- **接入与配置**：`STS2_ThingsInit.cs`、`Acts/ThingsJourney.cs`、`Config/ThingsModConfig.cs`、`Hooks/EventSelectionPolicy.cs`、`Config/ThingsSettingsCatalog.cs`、`localization/{zhs,eng}/{events,relics,potions}.json`
- **原画归档与打包脚本**：`source_assets/events_bar_switchbox/pack_assets.py`（两张事件图 `v7` 纯官方原版硬切折面风格，`FullSol = 86.93% / 88.01%`，`ui_leak = 0.0195% / 0.0%`；4 款 `v6` 药水原画归档于 `raw/things_*_v6.png`，无角标、原生倾角 `+37.1°..+42.9°` 直出不旋转）

| 验证项 | 结果 |
| --- | --- |
| `scripts/verify_project.py` 源码/本地化/资产审计 | **PASS** |
| `scripts/build.ps1 -TargetVersion v114.0`（未安装至 Steam `mods/`） | **PASS**（0 警告 / 0 错误，PCK 合同、Unified SavedProperty 47 类型、Harmony 探针全绿） |
| `scripts/build.ps1 -TargetVersion v111.1`（未安装至 Steam `mods/`） | **PASS**（0 警告 / 0 错误，源码/Harmony/SavedProperty 全绿，复用同步 PCK `SHA256 1A7C898E...`） |
| `scripts/test-journey-events.ps1 -TargetVersion v114.0` | **PASS（3634 项断言）**，覆盖双人联机、地图改写持久化、12 种调酒战斗实测与全部回退分支 |
| `scripts/test-journey-events.ps1 -TargetVersion v114.0 -RenderBarSwitchbox` | **PASS（29 项渲染断言）**，全部 9 张实机截图逐张目检通过 |
