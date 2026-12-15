# 尖塔：琐事 3.3.1 / STS2 Things 3.3.1

> **发布日期**：2026-12-15  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.3.1`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.3.1) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.3.1/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 全新视觉与场景内容
- **第三幕「征程」铁路线专属冰窖商店皮肤《铁道冷藏车厢 · 剧场蓝冰地窖》**：铁路线商人房间升级为复古木质冷藏快车车厢，配备五扇结霜拱窗与四层纵深动态冰原夜行窗景、蓝冰地窖商品盘、薄冰霜膜包裹、悬停枝状冰裂以及购卡破冰飞入牌堆的专属演出与音效（不改动商人本体，兼容第三方商人皮肤与砍价机制）。
- **第三幕「征程」双路线专属宝箱完善**：走廊线新增方形建筑风专属宝箱《馆藏星盘画匣》（配备日月星盘旋转解锁、彩窗棱镜光束、落件贴地与专属音效），并同步微调铁路线行李箱透视表现，与铁路线《海风黄铜行李箱》组成完整的双路线宝箱体验。
- **第一幕 Boss《闪光贾克斯树》专属战斗背景**：新增「古藤残碑林隙」多层手绘丛林圣坛战斗背景与林间薄雾浮尘氛围，完整适配 16:9 / 21:9 / 4:3 画幅及单人 / 四人联机站位。

### 文案优化
- **精修事件《歪掉的砝码秤》中英双语文案**：依据社区玩家反馈，全面校准怀表指针、黑铁砧称呼、刻纹石座与灰石垫片、两枚散落金币等原画细节与天平配平主题。

### 问题修复与兼容加固
- **修复战斗中偶发敌方攻击意图图标不显示的问题**：解决预载图集异步退回同步加载时缓存卡死导致敌方意图等图标整局丢失的回归问题，并在预载阶段预先完成图集加载。
- **修复第三幕「征程」列车战斗在部分第三方统计 / 日志类模组下进入或读档黑屏的问题**：确保已启用的列车普通与精英遭遇在游戏运行态遭遇目录中正常可见，同时保持走廊线不会抽到列车专属怪物。
- **优化内置 F2 联机不同步诊断记录**：修复异步通知延迟导致不同步反馈中偶发错位记录后续状态的问题。

---

## English Release Notes

### New Visuals & Scenes
- **Act III "The Journey" Railway-Exclusive Ice Cellar Shop Skin**: Railway Merchant rooms now take place inside a vintage refrigerated train car featuring five frosted arched windows with a 4-layer scrolling midnight tundra vista, a blue-ice cellar tray, thin frost veils over wares with branching hover cracks, and a two-beat ice-shatter card purchase animation with custom SFX (leaves the Merchant untouched for third-party skin and bargaining compatibility).
- **Act III "The Journey" Dual-Route Treasure Chests**: Added an exclusive square architectural chest for the Corridor route — "Corridor Reliquary Astrolabe Coffer" — complete with a rotating sun-moon astrolabe dial, stained-glass prism rays, landed keepsakes, and custom SFX, alongside perspective polish for the Railway trunk.
- **Act I Boss "Snapping Jaxtree" Custom Combat Background**: Added the multi-layer hand-painted "Ancient Overgrowth Sanctuary Glade" combat arena with drifting forest mist and spores, supporting 16:9 / 21:9 / 4:3 and 1P–4P party layouts.

### Text Polish
- **Refined "Crooked Counterweight" Event Bilingual Text**: Updated both English and Simplified Chinese text from community feedback to match all artwork details (frozen pocket watch hands, iron anvil naming, carved stone base & grey stone shims, two stray gold coins) and the scale-balancing theme.

### Bug Fixes & Compatibility
- **Fixed Missing Enemy Attack Intent Icons in Combat**: Resolved a regression where a failed background atlas preload could lock texture fallback caches for the rest of a session, and added main-thread atlas prewarming during scene preloads.
- **Fixed Act III "The Journey" Train Combat Black Screens with Third-Party Tracking/Logging Mods**: Exposed enabled train regular and elite encounters in the standard runtime encounter catalog on combat entry and run load while keeping train enemies strictly isolated from Corridor room generation.
- **Improved Built-in F2 Desync Report Alignment**: Fixed local state sampling in delayed multiplayer desync notifications so reports align accurately with the triggering action instead of drifting to a later state.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.3.1-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`724,995,537` B**（`691.41 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.3.1-unified.zip` | `542,858,565` | `517.71 MiB` | `bb76c21531757cdd40141254a0c952b723ebb2dd5ec0afea125f01610a0a8e99` |
| `STS2_Things.json` | `297` | `297 B` | `8ebe72d5855637dad23a0524c0b813e958dc47bafe38d3b0ac6660955397b5d3` |
| `STS2_Things.dll` | `16,073,216` | `15.33 MiB` | `37e3bbc109377f10f70652653d00cae2da761c6b92ca49cfc023ca23b95d109a` |
| `STS2_Things.pck` | `708,903,592` | `676.06 MiB` | `af0a4c76699b22f37d8106a2c49716759e9dfc2edbddf242d7a6d17e83b7d975` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `696569fbc484ec9bb6b92c589262fba462e8e489797a955ff27067fe3b07a385` |
