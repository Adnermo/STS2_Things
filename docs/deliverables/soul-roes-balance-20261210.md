# 第一幕暗港精英「灵魂异鱼团（ThingsSoulRoesEncounter）」温和补强交付（2026-12-10）

- **日期**：2026-12-10
- **版本基线**：`STS2_Things v3.1.0`（`HEAD = d634b102`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本构建与原生探针验收
- **需求与锁定档位**：响应需求将第一幕暗港（`Underdocks`）精英 **灵魂异鱼团（`ThingsSoulRoesEncounter`）** 轻度加强（约 **`+18%~+22%`**），补齐此前母体与鱼籽在 `A9+ (DeadlyEnemies)` 完全无增伤缩放的空缺，并将总生命均值抬升至贴近同池原版暗港精英（`幻影园丁 ×4` `114/118`）；**完整保留 `6`/`4` 击 Spine 动作节奏、T1 `BECKON_STR_MOVE` 2 张「虚无+消耗」呼唤与 `+1` 力量、T3 `2` 层无实体、T4 有丝分裂 `2` 只及死亡裂解 `6` 只带 `1` 无实体 + `1T` 击晕机制不变**。
- **交付边界**：纯 C# 数值调整（零 `.json`/本地化/意图图/场景/Spine/着色器改动，复用现有共用 PCK）；未改动版本号（`3.1.0`）；未触碰工作区内无关并发文件；未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 灵魂异鱼团温和补强双联对照图

![STS2_Things v3.1.0 灵魂异鱼团温和补强总览（2026-12-10）](../previews/soul-roes-balance-20261210.png)

- 预览图路径：[`docs/previews/soul-roes-balance-20261210.png`](../previews/soul-roes-balance-20261210.png)（`267,152` bytes，SHA-256 `0BEA4A6DCC221EBD5616036CEA5C7B02DC1ECDE9E1AC5DA0C59041FC76324CCD`，已通过 `read_file` 实图目视核验，零重叠/裁切）

### 1.2 修改文件索引（共 3 份代码/探针文件 + 3 份文档/预览）

| 文件 | 修改摘要 |
| --- | --- |
| [`STS2_Things/Monsters/ThingsSoulRoes.cs`](../../STS2_Things/Monsters/ThingsSoulRoes.cs) | 生命 `66–72 / A8 74–80 →` **`76–82 / A8 86–92`**；新增 `public int MultiAttack6Damage => 2`（T2 含 T1 `+1` 力为 `3×6 = 18`）与 `public int MultiAttack4Damage => DeadlyEnemies ? 3 : 2`（T3 含 T1 `+1` 力为 `3×4 = 12 / A9 4×4 = 16`）；保留全部击数、力量、无实体与召唤逻辑（零 `#if`） |
| [`STS2_Things/Monsters/ThingsSoulRoe.cs`](../../STS2_Things/Monsters/ThingsSoulRoe.cs) | 生命 `3–5 / A8 5–6 →` **`5–7 / A8 7–8`**；将固定常量 `_damage = 6` 替换为 `public int BiteDamage => DeadlyEnemies ? 8 : 7`（`SingleAttackIntent` 与 `DamageCmd.Attack` 同步引用，零 `#if`） |
| [`tools/DepthsProbe/DepthsSoulRoesRegression.cs`](../../tools/DepthsProbe/DepthsSoulRoesRegression.cs) | 同步母体与鱼籽 `A0/A20` 血量区间断言；新增母体 T2 `MULTI6_MOVE`（`18`）、T3 `MULTI4_INT_MOVE`（`12/16`）与 Phase-2 鱼籽 `DAMAGE_MOVE`（`7/8`）实机意图伤害断言 |

### 1.3 隔离构建产物与 SHA-256 校验（复用共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,773,184` | `1C3523027E5A93A29A97AFF1F367DDA06299C41DEEC971181CD2A8FF46564468` | `2026-12-10 01:08:19` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `1CC4B617ACF5B8B1DE6DC1C34A33A46BFF1FE06EB3C41BE12224733620B3C772` | `2026-12-09 16:39:35` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(复用)* | `687,977,636` | `A2FDB5D0BDC722FD312057B02BB85EF0B70899FBC193431492DF8F618D831508` | `2026-12-09 16:42:07` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `0ABA73DB50293EF506E227E9C2FD4E5892378A90656002513A7693144D1D7BC9` | `2026-12-10 01:08:20` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,725,056` | `B4FCF330AEB4BF95552392616A341E4498F40A45CE56E44AE87C42E98DD59BEB` | `2026-12-10 01:08:37` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `0ADB6190DFA5839C38B774C6A4C9D8E05A5FC51FD9218818B47D0CA3EF3D3682` | `2026-12-09 16:39:34` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(复用)* | `687,977,636` | `A2FDB5D0BDC722FD312057B02BB85EF0B70899FBC193431492DF8F618D831508` | `2026-12-09 16:42:07` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `FE7D574BD68DAF87600682E92992EB103B26E83B87049BD772E9DC5CE477936C` | `2026-12-10 01:08:38` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 调优前后 vs 原版 `v0.114.0` 第一幕暗港 / 分裂精英对照（`1P`, `A0 / A8–A9`）

| 指标 | `v3.1.0` 旧值 (`A0 / A8–A9`) | **`2026-12-10` 新值 (`A0 / A8–A9`)** | 增幅 / 同池对照 |
| --- | --- | --- | --- |
| **母体生命** (`ThingsSoulRoes`) | `66–72 (69)` / `74–80 (77)` | **`76–82 (79)` / `86–92 (89)`** | `+14.5% / +15.6%`（4P 约 `348 / 392`） |
| **鱼籽生命** (`ThingsSoulRoe`, ×6) | `3–5 (4)` / `5–6 (5.5)`（合 `24 / 33`） | **`5–7 (6)` / `7–8 (7.5)`**（合 **`36 / 45`**） | 避开一层未升级 `5` 伤 AOE 无条件一刀全清 |
| **遭遇合计均值血量** | `93 / 110` | **`115 / 134`** | `+23.7% / +21.8%`（原版幻影园丁 `114/118`、蛙虫 `138.5/147`、骇鳗 `140/150`） |
| **母体 T2 `MULTI6_MOVE`** *(含 T1 `+1` 力)* | `12 (2×6)` / `12 (2×6)` | **`18 (3×6)` / `18 (3×6)`** | 基础 `1 → 2`；循环二（`+2` 力）`24` |
| **母体 T3 `MULTI4_INT_MOVE`** *(含 T1 `+1` 力)* | `8 (2×4)` / `8 (2×4)` | **`12 (3×4)` / `16 (4×4)`** | 基础 `1 → 2 / A9 3`；补齐 `DeadlyEnemies` 缩放 |
| **母体前 4 回合累计伤害** | `20 / 20` (`5.0` DPT) | **`30 / 34`** (`7.5 / 8.5` DPT) | 平稳低于原版蛙虫母体 (`32 / 40`) 与潜行虫群 (`55 / 67`) |
| **鱼籽攻击** (`DAMAGE_MOVE`) | `6 / 6`（2 只齐攻 `12 / 12`） | **`7 / 8`**（2 只齐攻 **`14 / 16`**） | `+16.7% / +33.3%`（补齐 A9 缩放；无蛙虫幼体 `+2` 力成长） |

---

## 三、衍生物（Verification & Evidence）

| 验证项 | `v114.0` | `v111.1` | 说明 |
| --- | :-: | :-: | --- |
| `verify_project.py` | **PASS** | — | `STS2_Things source audit: PASS`（零警告零报错） |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误 |
| `HarmonyTargetProbe` + `SavedProperty` + `Merchant` | **PASS (`3.1.0.0`)** | **PASS (`3.1.0.0`)** | `SavedProperty cache: PASS (47 types)` |
| `DepthsProbe --soul-roes-only` | **PASS (`119` assertions, `err=0B`)** | **PASS (`119` assertions, `err=0B`)** | 覆盖 A0/A20 × 1P/4P 血量、T2 `18`/T3 `12/16`、鱼籽 `7/8`、虚无消耗呼唤、6 裂解、1 无实体与 1T 击晕；实载确认 `v3.1.0 (v114.0)/(v111.1)` |
| `DepthsProbe --modes-only` | **PASS (`388` assertions, `err=124B`*)** | **PASS (`9` assertions, `err=0B`)** | 验证 `WaterfallGiantDominion`（母体 `Explosive(7)`、6 鱼籽 `0`）与 `GravetideSlugDominion`（`0` 再生）；双版合计 **`635` 项断言全绿** |

- `*` `v114.0` `Modes.err`（`124B`）仅为既有的 Godot 退出提示 `WARNING: ObjectDB instances leaked at exit`。
- **诚实验证边界**：`DepthsProbe --layout-only` 在 `--headless` 模式下因需 GPU 渲染超时（本轮零场景/布局/骨骼改动，已取消该项）；未重导 PCK（零资源/JSON 改动）、未重打 `build/unified/`、未安装至 Steam `mods/` 或做实机完整通关测试。

---

## 四、动效 GIF 说明

本轮为**纯数值回调**（仅改动 2 份怪物 C# 数值属性与 1 份回归探针，未改动任何贴图、Spine 骨骼、动画片段、着色器或 VFX），按仓库交付规范无需录制 `.gif`；可视化对照见 1.1 节 [`soul-roes-balance-20261210.png`](../previews/soul-roes-balance-20261210.png)。
