# 尖塔：琐事 3.1.1 / STS2 Things 3.1.1

> **发布日期**：2026-12-10  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.114.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.1.1`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.1.1) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.1.1/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 玩法与平衡调整
- **《潦草涂鸦》改为发牌即明牌固定效果**：入战或发牌时即提前确定为单一固定效果（获得 7 点格挡、抽 1 张牌，或对一名随机敌人造成 7 点伤害）并直接展示于卡面，不再需要盲打猜测，同时移除无关提示。
- **第三幕「征程」常规与弱怪池温和补强**：适度提升 10 组偏冷遭遇（纵火犯、日月双图腾、熄灯者、时光怀表、双子星盘、长廊石匠、无框肖像、四面构体、错印铅字精、餐车侍者）的生命与攻击节奏，其余遭遇、精英、并行武装车厢与双 Boss 维持不变，并同步更新 `Intent Graph` 意图图。
- **第一幕「暗港」精英《灵魂异鱼团》温和补强**：适度提升母体与鱼籽的生命及攻击数值，并补齐高进阶伤害缩放。

### 性能优化
- **《想象之兽》ASCII 形态切态流畅度与帧率优化**：提前在首回合后台预热字形图集消除切换瞬间的卡顿，大幅降低手牌字符浮层与舞台渲染开销并错峰刷新；桌面端低性能模式完整保留全部视觉演出。

### 问题修复与社区文案润色
- **修复《猩红水蛭》多人联机不同步**：修复联机中单侧装有意图预告类模组时，房主与队友间猩红水蛭意图或行动可能分叉的问题。
- **修复《日 · 月 · 明》与崩塌岩柱在外部回血模组下的战斗卡死**：修复转阶段休眠或崩塌期间被第三方模组回血后残留不可见、无法击杀敌人的软锁问题。
- **修复《日 · 月 · 明》Boss 战全程无背景音乐**：修复进入战斗准备阶段时专属多阶段 BGM 被提前清空导致静音的问题。
- **采纳社区文本贡献站首轮文案润色**：合入 17 条玩家提交的事件与能力文案润色，修正多处笔误与色标，并澄清《整顿》丢弃奇巧牌同样触发其效果。

---

## English Release Notes

### Gameplay & Balance
- ***Scribbled Doodle* Rework**: Now rolls its effect upon creation (Gain 7 Block, Draw 1 card, or Deal 7 damage to a random enemy) and displays the exact outcome directly on the card instead of guessing blindly; removed an unrelated hover tip.
- **Act III *The Journey* Regular & Weak Pool Warm-Up**: Gently buffed 10 under-tuned encounters (*Arsonist*, *Sun & Moon Totems*, *Lantern Snuffer*, *Timewarp Pocketwatch*, *Twin Astrolabe*, *Corridor Mason*, *Unframed Portrait*, *Tetra Construct*, *Misprint Type Imps*, and *Dining Car Waiter*), keeping other encounters, elites, parallel armored train cars, and bosses unchanged; updated `Intent Graph` data to match.
- **Act I *Underdocks* Elite *Soul Roes* Buff**: Gently increased host and spawn HP/damage and added high-Ascension damage scaling.

### Performance
- ***Beast of Imagination* ASCII Form Optimization**: Eliminated the morph-frame hitch via Turn 1 background atlas pre-baking and sharply reduced ASCII hand-card overlay and stage rendering cost with staggered layer updates, while keeping 100% full desktop visuals in Low-Perf Mode.

### Bug Fixes & Text Polish
- **Fixed Act II *Sanguine Leech* Multiplayer Desync**: Prevented single-sided intent-preview mods from diverging Host and Client move selection.
- **Fixed *Sun & Moon* / *Crumbling Pillar* Combat Softlock with External Healing Mods**: Guaranteed clean detachment when dormant transitioning or collapsing units are healed above 0 HP by third-party mods.
- **Fixed *Sun & Moon* Silent Boss Fight**: Preserved pending custom BGM across combat startup setup so the multi-phase boss theme plays reliably.
- **Community Text Polish**: Merged 17 community-contributed event and power text refinements, fixed typos and color tags, and clarified that *Pack Up* still triggers *Sly* effects on discarded cards.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.1.1-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`703,518,701` B**（`670.93 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.1.1-unified.zip` | `523,957,346` | `499.68 MiB` | `9abfd67add7e8145bcd7a096fef9d560c979137ec850e7eff0f92982780a5031` |
| `STS2_Things.json` | `297` | `297 B` | `d77a5a4059cc7a6804983b327bfa1a801c07d308c379d91be68cebef39ed2187` |
| `STS2_Things.dll` | `15,520,256` | `14.80 MiB` | `b9554ad2c5e21bc27d2161d7f59a4631beceba89e8ba5d52e07bb1e246d4ba2c` |
| `STS2_Things.pck` | `687,979,716` | `656.11 MiB` | `b4db4ea7b07ff3ce1e4aa395c172373fa44e6f2d9c5eaa4a9cecc7bec37da6f0` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `a8505113d84a35e31bac610ea09c87b523eb63ecc93f0700de8cb03c4e21d9b3` |
