# 尖塔：琐事 3.3.2 / STS2 Things 3.3.2

> **发布日期**：2026-12-18  
> **版本类型**：纯问题修复更新（不包含开发中的新章节 / 充能球内容）  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.3.2`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.3.2) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.3.2/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 问题修复
- **修复第三幕「征程」铁路线冰窖商店再次进入时无法触发「领主阳伞」的问题**：解决同局第二次进入铁路线冰窖商店时因冰膜贴图已被释放导致报错、并中断「领主阳伞」自动掠夺商品的问题，同时加固商店与宝箱外观的异常隔离。
- **修复「四体」及同类敌方复活 / 分裂能力被第三方模组窃取或移除后战斗卡死无法结算的问题**：当第三方模组将「几何重构」等敌方专属复活或分裂能力偷取到玩家身上，或在倒地重构前移除该能力时，击败所有敌人后不再卡在战斗界面无法结算；正常遭遇下四体向六体的重构转场保持不变。
- **修复第三幕「征程」长廊 / 列车战斗中角色切换形态或退回主菜单时的偶发报错**：增强场景光照清理对已替换或已释放角色骨骼的防护，避免搭配第三方皮肤 / 形态模组或切换界面时抛出异常。

---

## English Release Notes

### Bug Fixes
- **Fixed Act III "The Journey" Railway Ice Cellar Shop Breaking "Lord's Parasol" on Repeat Visits**: Resolved an issue where visiting a second Railway Ice Cellar shop in the same run could hit released frost-veil textures and interrupt Lord's Parasol from buying out the shop, and added presentation error isolation for shop and chest skins.
- **Fixed Combat Softlocks When Enemy Revival / Split Powers Are Stolen or Removed by Third-Party Mods**: Ensured Geometric Refold (Tetra Construct) and sibling enemy-only revival or split powers never block combat victory or normal death handling if stolen onto a player or stripped mid-combat, while preserving the normal Tetra-to-Hexa phase transition.
- **Fixed Occasional Errors in Act III "The Journey" Corridor / Train Battles with Third-Party Form/Skin Mods or Menu Teardown**: Hardened combat lighting cleanup against replaced or freed character skeletons during form swaps or returning to the main menu.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.3.2-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`730,574,673` B**（`696.73 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.3.2-unified.zip` | `542,948,143` | `517.80 MiB` | `ad4b8688ebe8ed35f6bcec438a5f3dd212eeaaeb1018e6b04b5413c6b2f68215` |
| `STS2_Things.json` | `297` | `297 B` | `3e9fb0b469c6d8c0c08c068681a278e5be2e015dd69153eee59eed183130471b` |
| `STS2_Things.dll` | `16,083,456` | `15.34 MiB` | `a9fa162d387e24a33ea5599a24e36438d9e26f635c2073f6e6d4bb9c0fbc771c` |
| `STS2_Things.pck` | `714,472,488` | `681.37 MiB` | `21c7ff7c2d1566133f5eded4dc90ab1e12992b65e56bda3949db6c51a980f163` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `2e32b6a113b2de80d7f3bae2916c245cd434f0a4f15b7fae12b811fd5740197e` |
