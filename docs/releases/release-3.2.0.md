# 尖塔：琐事 3.2.0 / STS2 Things 3.2.0

> **发布日期**：2026-12-11  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版）** 与 **`v0.115.0`（测试版）** —— 单一四文件统一包自动识别加载，**零前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.2.0`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.0) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.2.0/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

### 游戏版本适配
- **适配《杀戮尖塔 2》最新测试版 `v0.115.0`**：统一包现自动识别加载正式版 **`v0.111.0 / v0.111.1`** 与最新测试版 **`v0.115.0`**，修复旧版在 `v0.115.0` 上运行时的伤害计算、剧毒血条预览、商店同步、地图横路与回合末自消耗卡牌报错。

### 全新内容
- **第三幕「征程」铁道新增常规遭遇《信号灯守》**：在并行列车舞台中加入具备「绿灯行 / 红灯停 / 闯红灯」红绿灯交替博弈机制的全新对手，配备完整重工业机械骨骼动画、意图图与独立配置选项。
- **新增 4 张原创职业牌**：
  - 故障机器人稀有技能牌 **《基因重编程》**（2 费）：将手牌、抽牌堆与弃牌堆中的所有状态牌变化为随机免费且带消耗的普通牌（升级后变为已升级牌）。
  - 故障机器人普通技能牌 **《算力重分配》**（1 费）：获得 7（升级 8）点格挡，并在本回合获得 1（升级 2）点临时集中。
  - 亡灵契约师普通技能牌 **《呵护》**（1 费）：给予自身 2 层灾厄并召唤 7（升级 8）。
  - 亡灵契约师罕见攻击牌 **《灵魂掠夺》**（2 费）：造成 8（升级 11）点伤害，并按所造成伤害等量召唤。

### 玩法、遗物与平衡调整
- **《异鱼症》调整**：费用改为 3 费，基础态带「消耗」且将 2 张《呼唤》加入手牌，升级后保持 3 费并移除「消耗」（保留「奇巧」可重复触发）。
- **《诈降》、发条机械雀与未冷的星坯调整**：《诈降》基础与升级统一改为 1 费（升级保留）；《发条机械雀》改为营火三阶渐进强化（8 伤 → 8 伤 6 挡 → 超频 12 伤 8 挡且首回合多抽 1 牌）；《未冷的星坯》营火铸星改为随机获得 3 件星坯遗物之一（优先未拥有）。
- **涅奥遗物《黄符》与《白旗》调整**：《黄符》移除拾起扣血并迁入涅奥正面祝福池；《白旗》加入牌组的《羞耻》附带「永恒」词条（不可移出牌组）。
- **第三幕 Boss 与精英平衡调整**：温和上调《日 · 月 · 明》与《想象之兽》整体强度，并从极繁形态移除「难以杀灭」词条；温和微削第三幕精英《我（瓦库之余孽）》的生命、反扑惩罚、格挡/愈合数值与塞入眩晕张数。

### 问题修复与性能稳定性优化
- **修复《日 · 月 · 明》日食击杀演出缺失**：修复正常击杀日食阶段时无法看到五拍分裂演出与名牌解离的问题。
- **修复第三方模组兼容与联机重连锁死**：修复《瓦库之余孽》与部分第三方模组同装时出牌软锁的问题；修复联机过渡异常后重连被永久锁死「发生了内部错误」的问题。
- **低性能模式流畅度与诊断稳定性加固**：封堵《想象之兽》桌面低性能模式下形态切换与开场的卡顿回落路径，大幅缩短切态耗时，并加固内置 F2 反馈工具在战斗收尾与异常状态下的稳定性。

---

## English Release Notes

### Game Compatibility
- **Slay the Spire 2 `v0.115.0` Beta Support**: The single unified package now auto-detects and loads **`v0.111.0 / v0.111.1` (Main)** and **`v0.115.0` (Beta)**, fixing damage resolution, Poison HP-bar preview clamping, Merchant sync, Map Crossroads, and turn-end exhausting card errors on `v0.115.0`.

### New Content
- **New Act III *The Journey* Railway Regular Encounter — *Signalman***: Features alternating *Green Light / Red Light / Signal Violation* mechanics on the parallel-train stage with full custom animation, `Intent Graph` support, and independent config toggles.
- **4 New Original Character Cards**:
  - Defect Rare Skill ***Gene Reprogramming*** (2 Energy): Transforms all Status cards in your Hand, Draw Pile, and Discard Pile into random free Common cards (Upgraded when upgraded) with Exhaust.
  - Defect Common Skill ***Compute Reallocation*** (1 Energy): Gain 7 (8) Block and 1 (2) temporary Focus this turn.
  - Necrobinder Common Skill ***Pamper*** (1 Energy): Apply 2 Doom to yourself and Summon 7 (8).
  - Necrobinder Uncommon Attack ***Soul Plunder*** (2 Energy): Deal 8 (11) damage and Summon equal to damage dealt.

### Gameplay, Relics & Balance
- ***Soulfysh Disease* Rework**: Now costs 3 Energy, starts with *Exhaust* and adds 2 *Beckons* to Hand; upgrading keeps 3 Energy and removes *Exhaust* (retaining repeatable *Sly* triggers).
- ***Surrender*, *Clockwork Finch* & *Star Blank* Updates**: *Surrender* now costs 1 Energy (Retain on upgrade); *Clockwork Finch* now upgrades across 3 Rest Site tiers (8 dmg → 8 dmg + 6 Block → Overclocked 12 dmg + 8 Block + Turn 1 draw); *Star Blank* forging now randomly grants 1 of the 3 unowned Star relics.
- **Neow Relics *Yellow Talisman* & *White Flag***: *Yellow Talisman* no longer costs HP on pickup and moves to Neow's positive blessings pool; *White Flag*'s *Shame* now carries *Eternal* (cannot be removed).
- **Act III Boss & Elite Tuning**: Gently buffed *Sun & Moon* and *Beast of Imagination* while removing *Hard to Kill* from Maximalist form; gently toned down *Vakuu Remnant* HP, backlash penalties, defensive card numbers, and Dazed count.

### Bug Fixes & Stability
- **Fixed *Sun & Moon* Eclipse Defeat Finale**: Defeating the Eclipse phase normally now reliably plays the full 5-beat split finale and nameplate dissolution.
- **Fixed Third-Party Mod Compatibility & Co-op Reconnect Lock**: Prevented softlocks when playing *Vakuu Remnant* alongside certain third-party mods, and fixed a permanent "internal error" lock when reconnecting after a co-op transition crash.
- **Low-Perf Mode & Diagnostics Hardening**: Eliminated heavy fallback hitches during *Beast of Imagination* opening and form morphs in desktop Low-Perf Mode, and hardened the built-in F2 bug reporter against edge-case combat teardown states.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.2.0-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`707,235,109` B**（`674.47 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.0-unified.zip` | `527,107,936` | `502.69 MiB` | `5cd05f8d527cbbbaa93de6b28256a57ef0917236a4ce25680b7ac2d034caf3cc` |
| `STS2_Things.json` | `297` | `297 B` | `6166dd778bd7c7f15b6679c24054af6052ba561d8646c6decbb9adfd7fc0254d` |
| `STS2_Things.dll` | `15,656,960` | `14.93 MiB` | `90e78a280f0f7f83b82db4ba56de5f16f536f7b0d8132d16665f0a3263299c80` |
| `STS2_Things.pck` | `691,559,420` | `659.52 MiB` | `f775eeb78e9e67c10ddefc13ab2d7832cb9037ca414a137d240bf8b156d3ffc9` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `5d2c91813b5b52292a9becc7ff485cd6cea13b044b6eaff436d24609d13b64d3` |
