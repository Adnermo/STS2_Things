# 尖塔：琐事 3.3.0 / STS2 Things 3.3.0

> **发布日期**：2026-12-14  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.3.0`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.3.0) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.3.0/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 全新内容
- **第一幕「繁茂丛林」新增单体 Boss《闪光贾克斯树》**：配备完整骨骼动画、地底四藤破土演出、专属「硕果累累」吸果成长机制、恐惧模式专属章节支配、原版风味大地图节点与历史徽章、独立配置开关与 Intent Graph 意图图。

### 玩法、地图、事件与文案优化
- **调整第三幕「征程」地图房间分布**：额外增加 1 整行固定宝箱（每条路线必经宝箱由 1 个提升至 2 个，遇替换宝箱为精英词条时同步处理），并显著提高了问号房与休息处的占比。
- **全模组 81 个事件选项整治与 12 项精修**：移除 10 个事件中不合理的无损离开选项（保留资源不足或防自杀场景的防软锁兜底），并优化 12 个事件的选项与定价（含对齐之屋、收音井、遗物修补摊、满员病房、退货柜台、过载接线亭、漏墨镀金印台、歪掉砝码秤、记仇贩卖机、裂纹琉璃火盆、发条调速仪与黄金甲虫）。
- **Boss 与精英机制平衡**：第三幕 Boss《想象之兽》「千禧形态」改为整场战斗仅切入一次，并同步收口图鉴与意图图显示；温和下调第一幕暗港精英《灵魂异鱼卵》的生命值与伤害。
- **附魔、状态栏与社区文案精修**：附魔「配重」新增支持进化异鸟猛击与捉魂牌；隐藏渊墨巨蛸内部机制图标以保持状态栏整洁；合入百余条社区中英文润色，《列车长便当》与《海绵储水》现会实时显示动态数值。

### 问题修复与兼容加固
- **兼容「内容过滤器」模组修改局内药水出现**：修复禁用全部或大部分药水后进入商店闪退、本模组职业药水被禁用后仍漏出、以及药水池为空时触发本模组发药水事件报错的问题。
- **修复图集递归闪退与切房共享图标误释放**：修复移动端移植与修改端预载贴图时无限递归导致的闪退；修复切换房间后本模组共享图标被误释放导致的联机不同步与图标异常。
- **联机与界面稳定性修复**：修复第三幕 Boss《想象之兽》在搭配第三方预览模组时的联机不同步问题；加固《瓦库之余孽》一阶段与第三方模组共存、铜鼎争宝联机手牌清理、配置页稳定性以及低显存设备下「征程」铁道地图的绘制表现。

---

## English Release Notes

### New Content
- **New Act I Overgrowth Boss — "Snapping Jaxtree"**: Complete with custom skeletal animation, subterranean vine ambush VFX, fruit-draining growth mechanics, Dread Dominion, vanilla-style map & run-history icons, config options, and Intent Graph support.

### Gameplay, Map, Events & Text Polish
- **Act III "The Journey" Map Rebalance**: Added a second guaranteed Treasure row (2 Treasure chests per route instead of 1, synced when Treasure-to-Elite modifiers apply) and noticeably increased Unknown (?) and Rest Site room ratios.
- **All 81 Events Cleanup & 12 Revisions**: Removed unintended lossless "Leave" choices across 10 events (preserving softlock/anti-suicide fallbacks where needed) and refined choices and costs across 12 events (Aligned Houses, Echoing Well, Relic Workshop, Crowded Ward, Returns Counter, Splice Booth, Gilded Press, Crooked Counterweight, Grudge Vending Machine, Cracked Brazier, Chronometer Rig, and Gilded Scarab).
- **Boss & Elite Adjustments**: Act III Boss "Beast of Imagination" now enters its Aero form strictly once per combat (synced with bestiary and Intent Graph); gently softened Act I Underdocks Elite "Soul Roes" HP and damage.
- **Enchantment, Buff Bar & Community Text Polish**: "Weighted" enchantment now supports Evolved Byrd Swoop and Capture Spirit; hid internal Abyssal Surge power for cleaner buff bars; merged 100+ community bilingual text refinements with live dynamic values on Conductor's Bento and Sponge Reservoir.

### Bug Fixes & Compatibility
- **Content Filter Mod Potion Compatibility**: Fixed shop crashes when all or most potions are disabled, prevented blocked mod class potions from leaking back into pools, and hardened all 19 potion-granting mod events against empty potion pools.
- **Fixed Atlas Recursion Crashes & Premature Shared Icon Unloading**: Prevented infinite-recursion crashes during texture fallback loading on unofficial mobile ports/custom loaders, and protected shared mod icons from being unloaded between rooms (fixing co-op checksum desyncs and missing icons).
- **Multiplayer & Stability Hardening**: Fixed Act III Boss "Beast of Imagination" co-op desyncs alongside third-party preview mods, hardened Vakuu Remnant Phase 1 mod coexistence, fixed Cauldron minigame co-op cleanup, and reduced low-VRAM draw pressure on The Journey railway map.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.3.0-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`711,863,973` B**（`678.89 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.3.0-unified.zip` | `530,186,821` | `505.63 MiB` | `5b9a83d4edb6d7aca5a305f5644a204526f49b5d5dc8867965d8b45f8f0f8a13` |
| `STS2_Things.json` | `297` | `297 B` | `7756c72b112db4b0530cd3a9cb0da21088ce2b996d1e740429ac85246c564e02` |
| `STS2_Things.dll` | `15,818,240` | `15.09 MiB` | `5255352739f828afd1c5433351e3b775f05d5699e40b84bde14b482996ea34cd` |
| `STS2_Things.pck` | `696,027,004` | `663.78 MiB` | `b6ccb8e297f6cf7f864255c6377a090939f4498270afa6ea2c97d96e9b7c7048` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `0651926bbf4b8d31189b3a1fdf872cba01e369c96ad9730c56c3a1160ea6fe61` |
