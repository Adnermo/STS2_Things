# 尖塔：琐事 3.4.1 / STS2 Things 3.4.1

> **发布日期**：2026-12-26  
> **版本范围**：事件安全退路补丁与圣诞帽日期调整（不含开发中的第一幕构装工厂与算力球内容）  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.4.1`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.4.1) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.4.1/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 问题修复
- **修复《会咬人的宝箱》无安全离开选项、残血进房被迫必死或赌命的问题**：现在始终提供无伤「离开」选项，单人低血量或多人局残血无药水队友都不会再被困死在两个致死选项之间。
- **修复另外 4 处事件在极端低血量或资源不足时被迫必死／软锁的隐患**：
  - **《晨昏分界线》**：牌组无可升级牌且最大生命不足以承受日光／月影代价时，提供无伤「离开」选项。
  - **《日食下的日晷》**：前方已无精英房间且队伍中有玩家最大生命不足以承受重影代价时，为全队提供无伤「离开」选项，并避免在全队均无法安全抉择时触发该事件。
  - **《漏风的拱窗》**：无法执行撬冰取金且当前生命不足以承受拓印伤害（或无合法目标牌）时，提供无伤「离开」选项。
  - **《遗物工坊》**：无任何可交易遗物与可变化牌且生命不高于离场烫伤时，自动提供无伤「贴墙离开」选项。

### 节日限定调整
- **调整圣诞帽生效时间**：全池怪物圣诞季限定圣诞帽的自动生效日期改为每年 **12 月 25 日至 12 月 26 日**。

---

## English Release Notes

### Bug Fixes
- **Fixed "Biting Chest" Trapping Low-HP Players with Only Lethal Choices**: Added a permanent, zero-damage **Leave** option so low-HP players (especially co-op teammates with no potions) are never forced between two lethal options.
- **Fixed Four Additional Unavoidable-Death / Softlock Event Edge Cases**:
  - **Line of Dawn and Dusk**: Adds a safe **Leave** option when no upgradable cards remain and Max HP cannot survive the Sun/Moon cost.
  - **Eclipsed Sundial**: Adds a shared safe **Leave** option when no reachable Elite remains ahead and any living teammate cannot survive the Max HP cost, and prevents spawning when no living player can safely pick any option.
  - **Drafty Window**: Adds a safe **Leave** option when *Pry the Ice* is unavailable and current HP cannot survive *Frost Rubbing* (or when no eligible cards remain).
  - **Relic Workshop**: Replaces the damaging exit with a zero-damage **Slip Out** option when the player has no tradable relics, no transformable cards, and lethal HP.

### Seasonal Adjustment
- **Adjusted Seasonal Santa Hat Dates**: Monsters now automatically wear Santa hats on **December 25 – December 26** each year.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.4.1-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`735,759,957` B**（`701.68 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.4.1-unified.zip` | `547,859,499` | `522.48 MiB` | `8dab4594abf6152cf5de9847d80000972af55d2cef93f0520f753cd2f3e34f8e` |
| `STS2_Things.json` | `297` | `297 B` | `b46febd5a4911ed4df44335e715692f54aaf79a2f23dc361f1c37562f6fe1c4a` |
| `STS2_Things.dll` | `16,310,272` | `15.55 MiB` | `c8fd8c9c1c0fe96692fbab9d8c325044598a5fe61d05c6231ec0617cbe6a61f9` |
| `STS2_Things.pck` | `719,430,956` | `686.10 MiB` | `68b3f8927a1a24b7e51585c221ec53e48c512edef17d04139bdd2cbe41256a6c` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `bb2ee54170cf1152dd0980c1541dfb70a5175aabba94268fb9181df62c271d46` |
