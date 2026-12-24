# 尖塔：琐事 3.4.0 / STS2 Things 3.4.0

> **发布日期**：2026-12-25  
> **版本范围**：非构装工厂全量新内容、文风精修与问题修复更新（不含开发中的第一幕构装工厂与算力球内容）  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.4.0`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.4.0) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.4.0/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 新增内容与节日限定
- **第三幕「征程」长廊线专属商店皮肤《高塔天桥》**：长廊路线现已实装专属露天云海廊桥商店、云端古玩绒毯陈列台与星盘金环购牌动效，随当前长廊同步切换晴昼 / 暮色 / 星夜三天气与专属音效；同步校准了铁路线冰窖商店的地板冰窖位置。
- **全池怪物圣诞季限定圣诞帽**：每年 12 月 20 日至次年 1 月 5 日自动生效，本模组全部已实装的普通、精英、事件怪物及四大背景式巨型 Boss（含实战与怪物图鉴）都会戴上随动作摇摆的手绘圣诞帽。
- **F2 反馈修复致谢通知**：通过游戏内 F2 提交过 Bug 反馈的玩家，在对应问题修复并更新后，回到主菜单时将收到一次简洁的修复致谢提醒。

### 玩法、事件与文案优化
- **全模组事件、状态能力与卡牌双语文风精修**：对照《杀戮尖塔 2》原版规范，全面重构润色了全部已实装事件、状态能力与卡牌的中英文描述，精简冗余括号与说明，术语与阅读手感更贴近原版。
- **29 项事件精修与《错印的集章册》重构**：按多轮审查优化 29 个事件的选项结构、代价梯度与准入门槛；《错印的集章册》重做为「休息处盖章 + 商店 150 金币购买《商铺印章》」双轨收集流程，集齐 2 枚印章即可换取《金边通票》，并配套新增专属休息处盖章图标与遗物图标。
- **部分怪物与附魔数值微调**：调整第一幕 Boss《闪光贾克斯树》部分招式伤害与《菌根双生》联机覆甲数值；附魔《日灼》默认层数调整为 1 层。

### 问题修复与兼容加固
- **修复「碎瓷护剂」被「噬甲蚯蚓」偷甲强制浪费的问题**：噬甲蚯蚓在回合结束时偷取玩家剩余格挡，不再错误触发并消耗碎瓷护剂。
- **修复「怪癖草蜢」不优先偷取「进阶之灾」等永恒诅咒牌的问题**：现在会正确将带有「永恒」关键词的诅咒牌纳入优先偷取范围，不再跳过进阶之灾而偷取其他手牌。
- **修复「皮草大衣」对「四体」二阶与「异彩史莱姆」分裂体不生效的问题**：携带皮草大衣击杀一阶四体后，二阶六体会正确以 1 点生命值展开；异彩史莱姆分裂出的子体也会正确保留 1 血效果。
- **修复《错印的集章册》异常提前完成或完成后任务牌残留的问题**：重构为非战斗双轨盖章，并补全完成后清理牌组及战斗牌堆残留任务牌的保护。
- **修复第三幕列车战斗搭配第三方背景模组时怪物不可见的问题**：当第三方背景模组隐藏或替换列车背景时，空中掠袭舰与信号灯守等单位会自动保持在可见层级，不再被背景遮挡。
- **修复部分怪物音效告警、资源加载杂音与连发打牌能力重复触发问题**。

---

## English Release Notes

### New Content & Seasonal Feature
- **Act III "The Journey" Corridor Shop Skin — "Skybridge Pavilion"**: Added a dedicated open-air cloud-bridge merchant room, antique velvet shop rug, astrolabe purchase VFX, deterministic Daylight/Dusk/Starry Night skies, and custom audio for the Corridor route; also repositioned the Railway Ice Cellar floor pit away from under the merchant.
- **Seasonal Santa Hats for All Shipped Monsters**: Automatically active each year from December 20 through January 5 across all shipped regular, elite, event monsters and all four giant background bosses (in both combat and the Bestiary), complete with physics-driven swinging pompoms.
- **F2 Bug-Fix Thank-You Notice**: Players who submit F2 bug reports now receive a one-time thank-you popup on the main menu once their reported issue has been fixed in a release.

### Gameplay, Events & Localization Polish
- **Full Bilingual Text Upgrade (Events, Powers & Cards)**: Rewrote and polished all shipped event, power, and card descriptions in both English and Simplified Chinese to closely match vanilla *Slay the Spire 2* phrasing, terminology, and conciseness.
- **29 Event Revisions & "Misprinted Stamp Book" Rework**: Refined choices, costs, and entry conditions across 29 events. Reworked *Misprinted Stamp Book* into a 2-stamp progression (Rest Site "Stamp" option + 150 Gold *Merchant's Stamp* in shops) with dedicated Rest Site and relic art.
- **Minor Balance Tweaks**: Tuned *Snapping Jaxtree* sweep damage and *Mycorrhizal Twins* multiplayer Plating scaling; adjusted default *Sunscorched* enchantment stacks to 1.

### Bug Fixes & Compatibility
- **Fixed "Porcelain Seal" Being Wasted by "Armor Siphon"**: Wyrm's end-of-turn Block steal no longer triggers and consumes *Porcelain Seal*.
- **Fixed "Quirky Hopper" Skipping Eternal Curses Like "Ascender's Bane"**: Curses with *Eternal* are now properly prioritized instead of being skipped in favor of other cards.
- **Fixed "Fur Coat" vs. "Tetra Construct" Phase 2 & "Chromatic Slime" Splits**: *Tetra Construct*'s Phase 2 Hexa now unfolds at 1 HP when *Fur Coat* is active, and *Chromatic Slime* split children also preserve the 1 HP effect.
- **Fixed "Misprinted Stamp Book" Early Completion & Lingering Quest Cards**: Eliminated premature combat-room completion and added cleanup for leftover quest copies in combat piles.
- **Fixed Invisible Act III Train Monsters with Third-Party Background Mods**: Added automatic depth fail-safes so enemies such as the *Corsair Galleon* and *Foghorn Signalman* remain visible even when third-party mods replace or hide the train background.
- **Fixed Minor Monster Audio Warnings, Asset Reference Noise, and Multi-Play Power Double-Triggers**.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.4.0-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`735,755,557` B**（`701.67 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.4.0-unified.zip` | `547,859,027` | `522.48 MiB` | `88c211a175ea8ebb9b0ab1f396d9b8a6ea226a07b6e57861fb08cefac40bcf59` |
| `STS2_Things.json` | `297` | `297 B` | `27f128ea5847c2831b6e5cc129ce7c95b2211aef147b661e0b0a42f0048471f1` |
| `STS2_Things.dll` | `16,308,224` | `15.55 MiB` | `636560887a1e80ca5f2b399ff1c21f203d07b97d768961753934f1837731fbdb` |
| `STS2_Things.pck` | `719,428,604` | `686.10 MiB` | `84cd59bd3cefac41ee67bd75f54b580769fa2213f558eadef87c60282cb80b3f` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `ca3fcc78d751c8fc0f7914b0a30131453445df14564ca2b66829caf555a75ef7` |
