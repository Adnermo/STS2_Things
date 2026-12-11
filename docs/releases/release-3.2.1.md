# 尖塔：琐事 3.2.1 / STS2 Things 3.2.1

> **发布日期**：2026-12-11  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.2.1`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.1) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.2.1/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 问题修复
- **修复专属模组配置页「常规」页面开关溢出屏幕右侧的问题**：新增卡牌后单行排布撑宽了整个页面，导致常规页面的所有开关与右侧按钮被挤出屏幕外。现已将卡牌区改为每行 5 张居中自动换行、遗物区改为每行 4 件居中自动换行，全部选项、按钮与开关均对齐显示在滚动栏内。
- **清理部分第三幕怪物出场时的多余日志警告**：移除使用自定义动作命名的第三幕怪物（如双子星盘、衔日食影兽）在入场时产生的不必要日志警告刷屏，让运行日志更干净。

---

## English Release Notes

### Bug Fixes
- **Fixed Mod Config "General" Tab Horizontal Overflow**: Adding the new custom cards widened a single horizontal row past the page width, pushing all General tab switches and buttons off the right edge of the screen. Mod Cards now wrap cleanly at 5 per centered row (and Relics at 4 per centered row), keeping all controls neatly aligned inside the scroll area.
- **Cleaned Up Spurious Monster Spawn Log Warnings**: Removed unnecessary log warning spam emitted when certain Act III enemies with custom animation sets (such as Twin Astrolabe and Eclipse Devourer) enter combat.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.2.1-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`707,236,133` B**（`674.47 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.1-unified.zip` | `527,108,611` | `502.69 MiB` | `db2c6bc2617e7c140735e3476c2bc4d5555f1c67119d0e05e1d8a9ccbc95dc3a` |
| `STS2_Things.json` | `297` | `297 B` | `ccc14676281619ec5277ad4550c8f5456cee28e0bba9921e457711335450588e` |
| `STS2_Things.dll` | `15,657,984` | `14.93 MiB` | `04b01933f87f0e9aee8b58ab68a5c030aae727a144ce93090f7ded6a278cc035` |
| `STS2_Things.pck` | `691,559,420` | `659.52 MiB` | `f775eeb78e9e67c10ddefc13ab2d7832cb9037ca414a137d240bf8b156d3ffc9` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `48953a4843794aa53845730c91fdbfacb111c12e5b806dfc2512a5a3ed5e9a20` |
