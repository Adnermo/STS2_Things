# 尖塔：琐事 3.2.3 / STS2 Things 3.2.3

> **发布日期**：2026-12-12  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.2.3`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.3) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.2.3/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 问题修复
- **修复第二幕 Boss《人面塔》偶发击败后不结算战斗的问题**：当某面石像碎裂但仍有其余石像存活时，现会自动恢复可受击的正面朝向与出招，不再出现剩余石像永久隐藏导致战斗卡死的情况。
- **修复《瓷封药水》与部分第三方伤害修改模组同装时的兼容冲突**：调整伤害结算兼容逻辑，避免与同时改写伤害流程的模组（如角色扩展模组）同装时报错或失效。
- **补充图集回退加载的递归保护**：为修改版客户端或移动端移植环境增加防循环加载保护，避免资源回退异常时触发无限递归崩溃。

### 意图图（Intent Graph）适配升级与显示校准
- **第三幕 Boss《想象之兽》拆分为 10 张独立形态意图图**：搭配 `Intent Graph` 模组时，图鉴页支持原生翻页清晰浏览全部 10 个形态，战斗中固定或悬停意图图面板也会随 Boss 切换形态自动刷新并同步形态标题。
- **整理多组怪物意图图并校准《想象之兽》高进阶显示**：梳理 12 组怪物的意图图分支连线以提升可读性，补齐《想象之兽》极繁形态进阶 8 数值档位，并修正开篇阶段切换时机与千禧形态首次进入的意图显示。

---

## English Release Notes

### Bug Fixes
- **Fixed Act II Boss "The Visage Tower" Occasionally Failing to End Combat**: When a stone face shatters while another face is still alive, the tower now reliably restores an active targetable face and intent instead of leaving a surviving face permanently hidden.
- **Fixed Porcelain Seal Compatibility with Third-Party Damage Mods**: Improved damage-settlement coexistence so Porcelain Seal works cleanly alongside other mods that modify damage calculation.
- **Added Recursive Load Protection for Atlas Fallback Textures**: Prevents infinite recursion crashes during texture fallback loading on modified loaders or unofficial mobile ports.

### Intent Graph Integration & Display Polish
- **Split Act III Boss "Beast of Imagination" into 10 Independent Per-Form Intent Graphs**: When used with `Intent Graph`, the bestiary now pages cleanly through all 10 forms, and pinned or hovered combat intent panels automatically refresh and update the boss title whenever the form shifts.
- **Untangled 12 Monsters' Intent Graphs & Calibrated Beast of Imagination Displays**: Cleaned up branching layouts across 12 monsters for readability, added missing Ascension 8 values for the Maximalism form, and fixed Opening phase transition timing and Aero first-visit display.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.2.3-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`707,428,041` B**（`674.66 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.3-unified.zip` | `527,131,202` | `502.71 MiB` | `bc5d09b1623536dd96419d25ba2ab140a22376875bd54a09a846789a68140343` |
| `STS2_Things.json` | `297` | `297 B` | `0635927b218c37577ebc6445632894be36f7611015366753ea642ff9eedbe6f1` |
| `STS2_Things.dll` | `15,697,920` | `14.97 MiB` | `1031ffc0fc0a4198a77262ef3581215c82d760c7a13d3ce3be7e6efb5f4d5003` |
| `STS2_Things.pck` | `691,711,392` | `659.67 MiB` | `85ec6d593c9ed93d4adea3a847dd5a8abb4e0444496ffb1512a38b7ef3a7a51f` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `dd1a786c95b158975a973ddd58e3a554daaa36b68a5791a0236a4f7e5d35729f` |
