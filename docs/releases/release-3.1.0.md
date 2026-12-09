# 尖塔：琐事 3.1.0 / STS2 Things 3.1.0

> **发布日期**：2026-12-09  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.114.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.1.0`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.1.0) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.1.0/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 新增内容
- **第一幕「暗港」新怪物《乐加维林幼体》**：补充暗港弱怪池，具备开场沉睡与破甲惊醒晕眩、蜕壳破盾打断与完整手绘骨骼动画。
- **模组配置页三项新功能**：
  - **配置共享码**：一键生成与导入配置码，发给好友即可快速同步相同设置（仅同步玩法与内容选项，不改动本地画面/手机模式）。
  - **一键开关全内容**：支持一键开启或关闭本模组全部内容与玩法开关。
  - **遭遇页总缩放**：在遭遇战配置页新增总倍率滑条与快捷档位，可一键统一缩放全部怪物与 Boss 强度，仍支持单项微调。

### 玩法重做与平衡调整
- **第三幕精英《我（瓦库之余孽）》重做**：改为每回合先操控鬼手出牌、锁定敌方意图后再回到本体明牌攻防；「本能反扑」改为 2 攻配额（打出至多 2 张攻击牌即可清零），大幅降低首回合恐吓与盲防掉血压力，并扩充其牌库与双态紫标意图提示。
- **第三幕双终局 Boss 调整**：《想象之兽》极繁形态新增「滑溜」与随机怪物奇珍 Buff 组合；《日 · 月 · 明》与《想象之兽》整体强度适度上调，提升终局战斗节奏与挑战感。

### 性能优化
- **第三幕全场景帧率优化**：大幅降低《想象之兽》及第三幕其余全部场景、Boss、休整处与手牌特效的显卡与处理器开销。
- **桌面端低性能完整体验**：桌面设备开启默认「低性能模式」时保留 100% 完整画面与 8 形态死亡闪回演出，仅真实移动硬件启用极简降级。

### 问题修复与兼容改进
- **兼容第四幕心脏模组（`Act4Heart`）**：修复在第三幕「征程」进阶 10 打完首个 Boss 就直接跳过第二场 Boss 进入第四层的问题。
- **修复《执迷》被《冻结》附着锁死**：原版诅咒《执迷》不再被《冻结》附着，避免单回合无法出牌卡死。
- **修复多项战斗与奇遇缺陷**：
  - 修复司闸鬼弃置「狡猾」手牌触发战斗软锁。
  - 修复《窄口取景器》与《吃不完的糖》同持时吞掉额外能力牌或浪费稀有度保底的问题。
  - 修复全部 5 款奇遇小游戏途中保存并退出导致黑屏，以及小游戏界面按 `Esc` 无法呼出暂停菜单的问题。
  - 修复《瓷封药水》在多人联机破盾时可能出现的房主与队友血量不同步问题。
  - 修复 ASCII 编码对《无路可逃》等动态数值牌的缩放遗漏，以及部分临时增益牌被放大后泄漏为永久属性的问题。
  - 优化武装平行列车可视化辨识：活跃车厢常驻显示居中紧凑深蓝血条，并支持鼠标悬停查看名称与说明，击碎后立即隐藏意图。
  - 修复燃煤胃炉遮挡顶部遗物与底部手牌/结束回合按钮、活体巨岩抓取遮挡玩家血条与护盾、第三幕休整室打开覆盖层时画面发糊，以及手牌特效偶发报错。
  - 改进与 `HiroMod`、`TheArchitect` 等第三方模组同装时的兼容性，加固人面柱异常状态保护，并润色多处双语文本。

---

## English Release Notes

### New Content
- **New Act I Underdocks Enemy — *Lagavulin Hatchling***: Fills out the Underdocks weak encounter pool with a 2-turn sleep & armor-break stun opener, interruptible shell-molting cycle, and custom hand-painted skeletal animation.
- **Three New Mod Settings Features**:
  - **Config Share Code**: Export and import a compact share code to copy setups with friends (gameplay & content options only; leaves local performance/mobile settings untouched).
  - **One-Click Toggle All Mod Content**: Enable or disable all mod content switches in one click.
  - **Global Encounter Stat Scale**: Batch-scale all monsters and bosses from 50% to 300% with quick presets while keeping per-encounter overrides available.

### Reworks & Balance
- ***Vakuu's Remnant* Rework**: Reversed turn flow so you play the enemy's ghost hand first to lock its turn before playing your own hand with full information; *Instinctive Backlash* now caps at 2 Attacks to clear, eliminating Turn 1 blind-damage spikes, alongside a larger deck and clearer two-state purple intent visuals.
- **Act III Twin Bosses**: *Beast of Imagination*'s Maximalist form now pairs *Slippery* with randomized monster-signature curiosity buffs; both *Sun & Moon* and *Beast of Imagination* received a moderate difficulty bump for a tighter Act III finale.

### Performance
- **Act III Full-Scene Optimization**: Major GPU and CPU frame-time improvements across *Beast of Imagination* and all remaining Act III rooms, bosses, rest sites, and card effects.
- **Full Desktop Visuals in Low-Perf Mode**: Desktop players keep 100% full visuals and the 8-form death flashback under default Low-Perf Mode, reserving aggressive cuts strictly for mobile hardware.

### Bug Fixes & Compatibility
- **Act 4 Heart Mod (`Act4Heart`) Compatibility**: Fixed Act III *The Journey* at Ascension 10 advancing straight to Act 4 after defeating only the first boss.
- **Fixed *Enthralled* + *Frozen* Lockout**: *Enthralled* can no longer be afflicted with *Frozen*, preventing single-turn unplayable hand lockouts.
- **Combat, UI & Mod Compatibility Fixes**:
  - Fixed *Brake Fiend* softlocking when discarding *Sly* cards.
  - Fixed *Narrow Viewfinder* conflicting with *Lasting Candy* on card rewards.
  - Fixed all 5 co-op minigames causing black screens on Save & Quit or blocking `Esc` / pause menu input.
  - Fixed a multiplayer desync when *Porcelain Seal* intercepted block breaks across Host and Client.
  - Fixed *ASCII Encoded* mis-scaling dynamic calculation cards (such as *No Escape*) and prevented temporary buff cards from leaking permanent stats.
  - Added an always-visible compact deep-blue HP bar, hover nameplate/tooltip, and clean break teardown for active *Armed Parallel Train* carriages so turret intents are immediately clear.
  - Fixed *Coalbelly Furnace* overlapping relics/hand/End Turn UI, *Living Megalith* grab obscuring the player HP bar and Block, Act III rest site heat-haze blurring overlays, and card overlay errors.
  - Improved compatibility alongside third-party mods such as `HiroMod` and `TheArchitect`, hardened *Human Face Column* edge cases, and polished bilingual wording.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.1.0-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`703,502,285` B**（`670.91 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.1.0-unified.zip` | `523,952,387` | `499.68 MiB` | `6eefbf4c188e3f9d8448b50671c5ab0f1bc7a65dd684ff6015d8cd242ca92fb2` |
| `STS2_Things.json` | `297` | `297 B` | `0adb6190dfa5839c38b774c6a4c9d8e05a5fc51fd9218818b47d0ca3ef3d3682` |
| `STS2_Things.dll` | `15,505,920` | `14.79 MiB` | `d187a7ba23c02c325c15e890b6141565aa2038fc908795bddf517c81ddfb4c3a` |
| `STS2_Things.pck` | `687,977,636` | `656.11 MiB` | `a2fdb5d0bdc722fd312057b02bb85ef0b70899fbc193431492df8f618d831508` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `278f9b7bfd09a1ff6db50308ff66e4c9a8426e0dffa462387235461b4739889f` |
