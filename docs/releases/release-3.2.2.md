# 尖塔：琐事 3.2.2 / STS2 Things 3.2.2

> **发布日期**：2026-12-11  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.2.2`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.2) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.2.2/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 问题修复
- **修复选牌预览界面空选或快速连点取消时的报错中断**：在附魔、卡牌选择、变化与升级等界面中，若未选牌时触发取消预览（或连点取消按钮），界面现会安全退回选牌列表并恢复返回按钮，不再触发报错。
- **修复内置 F2 反馈界面切换分类时残留默认重发文本的问题**：先切到「重发待提交报告」再切回普通反馈或其他分类时，会自动清空默认填充文字，避免误发占位文本（玩家自己输入的文字不受影响）。

### 第二幕「深处」战斗节奏与平衡优化
- **优化 5 组常规遭遇的出招错峰**：调整吸血血蛭的再寄生节奏（清除寄生后改为顺延顶替当前招式而非推迟循环，彻底消除 3 只血蛭同回合齐咬），并错开水蛭母体唤子、海绵与血蛭、丝蛾与蜗牛、刮甲石蚓与蜗牛的高压爆发回合。
- **温和回调二层高危常规怪与 3 组精英数值**：小幅下调灯笼鱼、血蛭、水蛭母体、大小丝蛾、海绵、刮甲石蚓、岩蜗、流逝回影，以及菌根双生子、逆流蝾螈、人面石柱的血量与伤害（保留全部机制特色，Boss 与收音水母保持不变），改善第二幕整体推图体感。

---

## English Release Notes

### Bug Fixes
- **Fixed Empty-Selection Preview Cancel Crashes**: Cancelling a preview with no cards selected (or double-clicking Cancel) in Enchant, Card Select, Transform, and Upgrade screens now cleanly returns to the card grid and restores the back button instead of throwing an error.
- **Fixed Stale Retry Placeholder in F2 Feedback Screen**: Switching away from the "Retry pending Things reports" category to regular bug feedback or vanilla categories now automatically clears the auto-filled retry text while leaving any user-typed text untouched.

### Act II "The Depths" Pacing & Balance Polish
- **Staggered 5 Regular Encounters to Eliminate Synced Damage Spikes**: Sanguine Leech re-infest now replaces the current cycle beat in place instead of shifting phase (eliminating triple-bite turns), and opening phases are staggered across Leech Mother, Sponge + Leeches, Silk Moth + Snails, and Scale Peeler + Snails.
- **Gentle Act II Corridor & Elite Tuning**: Mildly softened HP and damage on high-pressure Act II regular enemies (Lantern Fish, Sanguine Leech, Leech Mother, Silk Moths, Water Sponge, Scale Peeler, Rock Snail, Fleeting Echo) and 3 elites (Mycorrhizal Twins, Reverse Salamander, Human Face Column) while keeping all mechanics, bosses, and Radio Jellyfish unchanged.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.2.2-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`707,248,389` B**（`674.49 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.2-unified.zip` | `527,110,356` | `502.69 MiB` | `cd0c0504d6494055e269e73c44099c05b98479249e8c0892bf9ed32e2129c6c1` |
| `STS2_Things.json` | `297` | `297 B` | `128443284f9e0586dbf1bac1e61b4f0c980f75bdec1580be8a8dd817b3c0c1c9` |
| `STS2_Things.dll` | `15,668,736` | `14.94 MiB` | `80da6c52db4e584941e76046576557ec7c00393e8ce3eb65f927ee73b9f81485` |
| `STS2_Things.pck` | `691,560,924` | `659.52 MiB` | `e96ec37aeff29fc395a5129478d7083bbb97998d8ffc3219871d7bb5969f0f42` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `53b2cae7f4d06e1eb1874711a3d7f54dfd11e8b0e933e2f119c55e4f764a3a0d` |
