# 六大独特机制事件、附魔原生化与全 18 事件原版文风对齐交付

本交付归档 **6 项全新独特机制事件**（`ThingsStackedDeck`、`ThingsRoadNotTaken`、`ThingsPhilosopherStoneEvent`、`ThingsGildedScarabEvent`、`ThingsLingeringAlembic`、`ThingsVolunteersBurden`）、**#11《鹬蚌相争》正式专属插画补绘**、**`#1《老千的洗牌台》` 原生 `EnchantmentModel` 附魔重构**、**`#2《旧货回收井》` `v2` 接地插画重绘**，以及 **本轮全部 18 项新增事件对照官方 `v0.114.0` `SlayTheSpire2.pck` 的中英文风与选择风全量对齐**。

> [!IMPORTANT]
> **未安装至 Steam `mods/`**：全程未向 `build.ps1` 传入 `-Install`，亦未调用 `export_pck.ps1`。全部新增源码保持 **零 `#if` 条件编译、零新增 Harmony 补丁**，通过原生 STS2 API 跨 `v0.111.1` 与 `v0.114.0` 双版本运行。

---

## 一、成品展示：实机 `NEventLayout` 全界面渲染（Godot 4.5.1 · 1920×1080）

### 1.1 #1《老千的洗牌台》、#2《旧货回收井（v2 接地）》与 #3《贤者之石》

````carousel
![老千的洗牌台 · 初始页（已重构为原生附魔：沉铅 / 暗藏）](../previews/events_unique_batch_20261205/stacked-deck-initial-zhs.png)
<!-- slide -->
![旧货回收井 · 初始页（v2 重绘：去除漂浮卡牌与飞天木桶，橡木桶稳坐湿润井沿）](../previews/events_unique_batch_20261205/road-not-taken-initial-zhs.png)
<!-- slide -->
![贤者之石 · 初始页（严格 2 选项：带走 / 饲以诅咒，无选项 3）](../previews/events_unique_batch_20261205/philosopher-stone-initial-zhs.png)
````

### 1.2 #6《黄金甲虫》、#7《余香蒸馏器》与 #11《鹬蚌相争（补绘终版）》

````carousel
![黄金甲虫 · 初始页（单行三档非致命试炼说明，零孤字换行）](../previews/events_unique_batch_20261205/gilded-scarab-initial-zhs.png)
<!-- slide -->
![余香蒸馏器 · 初始页（蒸馏药水 / 随机获得 1 瓶药水 / 回复 16 点生命）](../previews/events_unique_batch_20261205/lingering-alembic-initial-zhs.png)
<!-- slide -->
![鹬蚌相争 · 初始页（补绘专属原版水粉终版，替换此前 HTTP 429 临时占位）](../previews/events_non_template_batch_20261204/bitter-quarrel-initial-zhs.png)
````

### 1.3 #9《烫手诅咒盒》联机三态流转（初始盲选 · 等待栅栏 · 3 人揭晓账本 · 英文版）

````carousel
![烫手诅咒盒 · 中文初始页（明牌展示每位存活队友的具体稀有遗物）](../previews/events_unique_batch_20261205/volunteers-burden-initial-zhs.png)
<!-- slide -->
![烫手诅咒盒 · 等待队友选择页（1 枚锁定占位钮维持 IsFinished=false）](../previews/events_unique_batch_20261205/volunteers-burden-waiting-zhs.png)
<!-- slide -->
![烫手诅咒盒 · 3 人同步揭晓账本页](../previews/events_unique_batch_20261205/volunteers-burden-reveal-zhs.png)
<!-- slide -->
![The Volunteer's Burden · 英文初始页（完整展示各玩家稀有遗物名与三选项）](../previews/events_unique_batch_20261205/volunteers-burden-initial-eng.png)
````

---

## 二、设计与规格（含原生 API 对齐与用户定制项）

### 2.1 六大新事件总览矩阵

| 编号 / 类名 / 中文名 | 英文名 | 投放池 | 联机模式 | 核心机制与定制规格 |
| --- | --- | --- | --- | --- |
| **#1** `ThingsStackedDeck`<br>**《老千的洗牌台》** | The Stacked Deck | 第一幕共享（`Overgrowth` + `Underdocks`） | `IsShared => false` | **开局牌序原生附魔**（对齐原版 `FieldOfManSizedHoles` / `PerfectFit`）：① **压底**：为最多 `3` 张牌附魔 **`[purple]沉铅[/purple]`**（`ThingsBottomDecked`，开局首洗沉底，拒绝 `固有`）；② **藏袖**：为 `1` 张牌附魔 **`[purple]暗藏[/purple]`**（`ThingsSecondTurn`，开局沉底，第 2 回合抽牌前置顶并可自弃牌堆捞回）；③ **掀开暗格**：加入 1 张预滚跨职业 `0` 费牌 |
| **#2** `ThingsRoadNotTaken`<br>**《旧货回收井》** | The Road Not Taken | 全幕共享池 | `IsShared => false` | **真实局内历史回溯**（读取原生 `MapPointHistory`）：① **摇起吊桶**：从最多 `3` 张本局实际跳过牌中选 `1` 张升级加入牌组；② **拾起井边铜钱**：每经过 `1` 个未知房间得 `15` 金币；③ **投入井中**：移除最近获得的 1 张可移除牌 |
| **#3** `ThingsPhilosopherStoneEvent`<br>**《贤者之石》** | The Philosopher's Stone | 第二幕 `Hive` | `IsShared => false` | **严格 2 选项（无选项 3）**：① **带走**：获得不可打出事件牌 **`贤者之石`**（`ThingsPhilosopherStoneCard`，战斗中位于抽牌/手牌/弃牌堆时，每 `2` 个玩家回合随机升级牌库中另一张可升级牌至战斗结束；消耗后停转）；② **饲以诅咒**：使用原生 `FromDeckForRemoval` 移除 `1` 张诅咒牌并失去 **`7`** 点最大生命 |
| **#6** `ThingsGildedScarabEvent`<br>**《黄金甲虫》** | The Gilded Scarab | 第二幕 `Hive` | `IsShared => true` | **非致命 3 回合 DPS 试炼**（`ThingsGildedScarab`，`500 × 人数` HP，零攻击意图，`DIG_PREP → SHAKE_GOLD → BURROW_ESCAPE` 原生 `CreatureCmd.Escape`）：`ShouldGiveRewards => false`，经 `Resume(AbstractRoom)` 按总伤结算（`<50×P` 得 `45g`；`50..119×P` 得 `100g` + 随机药水；`≥120×P` 或击杀得 `120g` + 稀有遗物）；选项 2 **清扫金粉** 直接得 `50g` |
| **#7** `ThingsLingeringAlembic`<br>**《余香蒸馏器》** | The Lingering Alembic | 第二幕 `Hive` + 第三幕 `Glory` | `IsShared => false` | ① **蒸馏药水**：弃置 1 瓶预滚的当前腰带可用战斗药水（已修复为读取 `EventOwner.Potions`），换取计数（`3`）事件遗物 **`余香瓶塞`**（`ThingsLingeringStopper`，接下来 `3` 场战斗第 1 回合自动克隆触发该药水效果且不占药水格）；② **拿走药瓶**：**随机获得 `1` 瓶药水**（腰带满则走 `RewardsCmd.OfferCustom`，被禁则 `+40g` 保底）；③ **啜饮冷凝液**：回复 `16` 点生命 |
| **#9** `ThingsVolunteersBurden`<br>**《烫手诅咒盒》** | The Volunteer's Burden | 全幕通用共享（**仅联机 `Players.Count > 1` 且 ≥2 存活**） | `IsShared => false`（秘密盲选 + 同步栅栏） | **明牌稀有遗物 · 秘密志愿者困境**：房间确定性为每位存活玩家预滚互不重复的具体稀有遗物，在正文 `{TeamRelics}` 与选项 `{MyRelic}`（附原生遗物悬浮提示）中**明确展示每个人能拿到哪件遗物**；① **揭锁**（随机 1 名揭锁者 `-10` 最大生命 + `悔恨` + `笨拙`，得 `150g` + 全部份子钱）；② **凑份子**（有人揭锁时付 `40g` 补贴对方并得遗物）；③ **旁观**（免费蹭遗物，无人揭锁则全员空手） |

### 2.2 原生 STS2 实现方式对齐

- **#1《老千的洗牌台》附魔重构**：彻底废弃初版 2 件事件遗物（`ThingsLeadCardClip` / `ThingsSecondTurnSleeve`，已删除 `.cs`/`.uid`、图集 `.tres`、贴图及 `relics.json` 中 6 条键，原始母版保留于 `source_assets/relics/`），改为两枚原生 `EnchantmentModel`：
  - `ThingsBottomDecked`（`沉铅 / Lead-Clipped`）：重写 `ModifyShuffleOrder(Player, List<CardModel>, bool isInitialShuffle)`，严格镜像原版 `PerfectFit.cs`；`CanEnchant` 排除 `Innate`。
  - `ThingsSecondTurn`（`暗藏 / Sleeved`）：`ModifyShuffleOrder` 首洗沉底 + `BeforeHandDraw` 第 2 回合将该 exact `Card` 移至抽牌堆顶（若位于弃牌堆则经 `CardPileCmd.Add` 捞回）。
  - 选牌与反馈改用原生 `CardSelectCmd.FromDeckForEnchantment`、`CardSelectorPrefs.EnchantSelectionPrompt`、`CardCmd.Enchant<T>`、`NCardEnchantVfx.Create` 与 `HoverTipFactory.FromEnchantment<T>`。
- **#3《贤者之石》选牌原生化**：选项 2 改用 `CardSelectCmd.FromDeckForRemoval` + `CardSelectorPrefs.RemoveSelectionPrompt`。
- **原生资产预载 `GetAssetPaths`**：为 `ThingsStackedDeck`（双附魔 `IconPath`）、`ThingsPhilosopherStoneEvent`（事件卡 `AllPortraitPaths`）、`ThingsLingeringAlembic`（遗物 `PackedIconPath`）补齐 `GetAssetPaths(IRunState)` 重写，对齐仓库既有事件预载契约。
- **全 18 项事件 API 审计**：确认早期 12 项事件同样零 `FromDeckGeneric`、零 `FromSimpleGrid`、零反射、零新增 Harmony（`ThingsSunkenPostbox` 已原生使用 `FromDeckForRemoval`）。

### 2.3 `#2《旧货回收井》` 插画 `v2` 重绘

按反馈移除旧版所有飘浮卡牌特效与飞天悬空木桶，重新生成并打包 `v2` 母版（`things_road_not_taken_v2_1796408587840.jpg`）：带铁箍橡木桶安稳搁在湿润苔藓石井沿上并由麻绳系于木绞盘，井内呈平静淡青水面反光，旁侧无字木路牌悬暖琥珀油灯，旧皮包、钥匙与铜钱平放石板地面。

### 2.4 全 18 项新增事件 `v0.114.0` 原版文风与选择风对齐

直接从 `v0.114.0` 官方 `SlayTheSpire2.pck` 提取 `zhs` / `eng` `events.json` 与 `enchantments.json` 作为基线，统一重写 **323 条**事件本地化键（清理 3 条冗余键），同步更新 `enchantments.json`（+6 键）、`cards.json`（精修 2 键）、`relics.json`（精修 3 键 / 移除 6 条退役键），并经双向占位符一致性校验（`100%` 零差异）：

- **锁定态统一**：标题一律为 **`锁定` / `Locked`**（不再重复动作名），描述改为直接条件句（移除 `[red]锁定[/red]：` 前缀）。
- **选项标题与色标**：去括号副注与 `·` 复合前缀，采用简洁情境动词短语；数字 `[blue]`、金币/药水/遗物/牌组/升级 `[gold]`、扣费/失血/降最大生命/诅咒 `[red]`、回血/加最大生命 `[green]`、附魔固定为 **`[gold]附魔[/gold]：[purple]{Enchantment}[/purple]。`**；离开选项统一 `什么都不做。` / `Do nothing.`。
- **已对齐全部 18 项事件**：
  1. `THINGS_STARLIGHT_BAR_CAR`（星海吧台）
  2. `THINGS_SEA_SIGNAL_SWITCHBOX`（海上信号楼）
  3. `THINGS_DIVING_BELL`（潜水钟）
  4. `THINGS_ONE_ITEM_CURIO`（独件古董亭）
  5. `THINGS_SUNKEN_POSTBOX`（漂流邮筒）
  6. `THINGS_WEIGHTLESS_SCALE`（失重石秤）
  7. `THINGS_TRAIN_AUCTION`（车厢暗拍）
  8. `THINGS_CORRIDOR_AUCTION`（拱廊竞拍）
  9. `THINGS_TIDAL_SMUGGLER_TUNNEL`（走私暗道）
  10. `THINGS_THREE_LYING_CROWS`（三只说谎的乌鸦）
  11. `THINGS_SILENT_BANQUET`（沉默宴桌）
  12. `THINGS_BITTER_QUARREL`（鹬蚌相争）
  13. `THINGS_STACKED_DECK`（老千的洗牌台）
  14. `THINGS_ROAD_NOT_TAKEN`（旧货回收井）
  15. `THINGS_PHILOSOPHER_STONE_EVENT`（贤者之石）
  16. `THINGS_GILDED_SCARAB_EVENT`（黄金甲虫）
  17. `THINGS_LINGERING_ALEMBIC`（余香蒸馏器）
  18. `THINGS_VOLUNTEERS_BURDEN`（烫手诅咒盒）

---

## 三、衍生物与中间资产盘点

### 3.1 衍生物成品展示板（1 卡面 + 2 附魔图标 + 1 计数遗物）

![衍生物展示板：贤者之石卡面、沉铅/暗藏 64×64 附魔图标、余香瓶塞遗物](../previews/events_unique_batch_20261205/derivatives_showcase.png)

| 类型 | 成品路径 | 规格 | 说明 |
| --- | --- | --- | --- |
| 事件卡面 | `images/packed/card_portraits/event/things_philosopher_stone_card.png` | `1000×760` RGBA | Mega Crit `c/d` 硬切多边形水粉风格；母版归档于 `source_assets/cards/things_philosopher_stone_card/` |
| 原生附魔图标 | `images/enchantments/things_bottom_decked.png` | `64×64` RGBA | 匹配原版与 `things_weighted.png` `#181e27` 贴纸外描边，由 `ModelDb` 自动发现 |
| 原生附魔图标 | `images/enchantments/things_second_turn.png` | `64×64` RGBA | 青色暗袖夹菱形牌，匹配 `#181e27` 贴纸外描边 |
| 计数事件遗物 | `images/relics/things_lingering_stopper.png`（及 `_packed.png`、`relic_atlas` / `relic_outline_atlas` `.tres`） | `256×256` / `85×85` RGBA + 白色描边 | `3` 场战斗计数遗物，软木塞配翠绿/琥珀旋涡玻璃球 |

### 3.2 六幅事件插画 UI 安全区质检板（`3440×1616` RGBA）

![六项新事件插画安全区审计总览（contact_zones_6pack）](../previews/events_unique_batch_20261205/contact_zones_6pack.jpg)

| 资产文件 (`images/events/`) | 母版 | `FullSol` | `16:9Act` | `cx` | `x_right` | `ui_leak` | SHA-256（前 12 位） |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |
| `things_stacked_deck.png` | `things_stacked_deck_v1_1796405156816.jpg` | `91.60%` | `13.46%` | `30.83%` | `46.05%` | **`0.0%`** | `7015d5bef133` |
| `things_road_not_taken.png`（**v2**） | `things_road_not_taken_v2_1796408587840.jpg` | `84.17%` | `25.38%` | `30.90%` | `45.78%` | **`0.0%`** | `4545f9551372` |
| `things_philosopher_stone_event.png` | `things_philosopher_stone_event_v1_1796405288854.jpg` | `87.56%` | `19.90%` | `29.97%` | `46.86%` | **`0.0%`** | `a47e79721fc0` |
| `things_gilded_scarab_event.png` | `things_gilded_scarab_event_v1_1796405427889.jpg` | `85.13%` | `23.83%` | `30.81%` | `46.37%` | **`0.0%`** | `e88ea9d1ee89` |
| `things_lingering_alembic.png` | `things_lingering_alembic_v1_1796405386457.jpg` | `92.69%` | `11.72%` | `30.78%` | `45.12%` | **`0.0%`** | `ab9376777f42` |
| `things_volunteers_burden.png` | `things_volunteers_burden_v1_1796405522905.jpg` | `85.99%` | `22.46%` | `30.90%` | `46.25%` | **`0.0%`** | `6b6e6bfd6537` |
| `things_bitter_quarrel.png`（**#11 补绘**） | `things_bitter_quarrel_v1_1796405182836.jpg` | `85.93%` | `22.10%` | `28.47%` | `46.89%` | **`0.0%`** | `bf2fac36be34` |

### 3.3 动画与着色器说明

本批次**未新增自定义 Spine 骨骼动画或 GLSL 着色器**：`#6《黄金甲虫》`（`ThingsGildedScarab`）直接复用原版 `creature_visuals/shrinker_beetle` 骨骼视觉资产并施加鎏金 `Modulate` 染色；其余 5 项事件均采用原生静态 `NEventLayout` 与原生 `NCardEnchantVfx`，因此无需额外录制骨骼循环 GIF。

---

## 四、核心文件与双版本验证矩阵

- **新增 / 重构 C# 源码（零 `#if`，零新增 Harmony）**：
  - 附魔：`STS2_Things/Enchantments/ThingsBottomDecked.cs`、`ThingsSecondTurn.cs`
  - 卡牌 / 遗物：`STS2_Things/Cards/ThingsPhilosopherStoneCard.cs`、`STS2_Things/Relics/ThingsLingeringStopper.cs`
  - 怪物 / 遭遇：`STS2_Things/Monsters/ThingsGildedScarab.cs`、`STS2_Things/Encounters/ThingsGildedScarabEncounter.cs`
  - 事件：`STS2_Things/Events/ThingsStackedDeck.cs`、`ThingsRoadNotTaken.cs`、`ThingsPhilosopherStoneEvent.cs`、`ThingsGildedScarabEvent.cs`、`ThingsLingeringAlembic.cs`、`ThingsVolunteersBurden.cs`
  - 接入与配置：`STS2_ThingsInit.cs`、`Hooks/ActEventCatalogPatches.cs`、`Hooks/EventSelectionPolicy.cs`、`Config/ThingsModConfig.cs`（+12 键）、`Config/ThingsSettingsCatalog.cs`（`volunteers_burden` 标 `IsCoopOnly: true`）
  - 探针与打包：`tools/JourneyEventsProbe/DepthsProbeNode.cs`、`scripts/test-journey-events.ps1`（`-RenderUniqueBatch`）、`source_assets/events_unique_batch_20261205/pack_assets.py`
  - 已清理退役遗物：`ThingsLeadCardClip.cs(.uid)`、`ThingsSecondTurnSleeve.cs(.uid)` 及其贴图、图集 `.tres` 与 `relics.json` 6 条键。

| 验证项 | 目标 / 产物 | 结果 |
| --- | --- | --- |
| **`v114.0` Release 构建 + PCK 导出** | `build/v114.0/STS2_Things.dll` (`6,458,880 B`, SHA256 `F0C315D16E191CF51C17F07766706DF60296EAA2A6CDD674B2A139208EC71103`)<br>`STS2_Things.pck` (`819,847,412 B`, SHA256 `F7AA3208DD046F0BB8175B9A4B36AD86F473802201CC19A351F154F1318B1F54`) | **0 警告 / 0 错误**（BaseLib 桥 `0` 警告）；PCK 挂载契约 **`PASS`** |
| **`v111.1` Release 构建（复用 PCK）** | `build/v111.1/STS2_Things.dll` (`6,411,776 B`, SHA256 `8A4A0E0D4AE4BD182D90173B3A4C774C818D417A6671CBD46055962E278E1794`)<br>`STS2_Things.pck`（同上 SHA256 `F7AA3208...`） | **0 警告 / 0 错误**（BaseLib 桥 `0` 警告）；双版 DLL 哈希独立 |
| **源码 / FMOD / Harmony / SavedProperty** | `verify_project.py` + `verify_fmod.py` + `verify-harmony-targets.ps1` | 双版全 **`PASS`**（`SavedProperty` 由 50 精简至 **48** 类，`Harmony 2.0.13.0` 全绿） |
| **`v114.0` 全事件原生行为探针** | `scripts/test-journey-events.ps1 -TargetVersion v114.0` | **`PASS`（4,120 / 4,120 断言）** |
| **`v111.1` 全事件原生行为探针** | `scripts/test-journey-events.ps1 -TargetVersion v111.1` | **`PASS`（4,120 / 4,120 断言）** |
| **`1080p` 实机 `NEventLayout` 渲染验收** | `scripts/test-journey-events.ps1 -TargetVersion v114.0 -RenderUniqueBatch` | **`PASS`（41 / 41 断言，10 张 1080p 截图逐张目视复核）** |
| **Steam `mods/` 安装状态** | — | **未安装**（严格保留于 `build/`） |
