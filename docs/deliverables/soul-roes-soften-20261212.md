# 第一幕暗港精英「灵魂异鱼卵（ThingsSoulRoesEncounter）」温和回调交付（2026-12-12）

- **日期**：2026-12-12
- **版本基线**：`STS2_Things v3.2.3`（未改动版本号）；目标游戏版本 **`v0.115.0` + `v0.111.1`** 双版本 Release 构建与原生探针验收
- **需求与定位**：响应玩家/作者要求，在 [`2026-12-10` 加强档](soul-roes-balance-20261210.md) 基础上将第一幕暗港精英 **灵魂异鱼卵（`ThingsSoulRoes`）** 与裂解体 **灵魂异鱼籽（`ThingsSoulRoe`）** 温和下调约 **`-10% ~ -13%`**，精准落回 `v3.1.0` 旧值与 `2026-12-10` 强档的中位区间：缓解母体 T3「虚化连咬」在自带 2 层无实体时的双倍压迫，同时让 A0 裂解鱼籽落回 `4–6` HP、避免 `7` HP 鱼籽吃一记基础打击残 `1` 血后立刻再开无实体拖节奏；**完整保留 `6`/`4` 击 Spine 动作节奏、T1 2 张「虚无+消耗」呼唤与 `+1` 力量、T2 `3×6 = 18` 强攻层次、T3 `2` 层无实体、T4 有丝分裂 `2` 只及死亡 `6` 裂解（`1` 无实体 + `1T` 击晕）机制不变**。
- **交付边界**：纯 C# 数值调整（零 `.json`/本地化/意图图/场景/Spine/着色器改动，`-SkipPck` 复用现有共用 PCK）；未改动版本号（`3.2.3`）；未重打 `build/unified/`、未安装至 Steam `mods/` 或触碰玩家存档，未推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 灵魂异鱼卵三档对照预览图

![STS2_Things v3.2.3 灵魂异鱼卵温和回调对照（2026-12-12）](../previews/soul-roes-soften-20261212.png)

- 预览图路径：[`docs/previews/soul-roes-soften-20261212.png`](../previews/soul-roes-soften-20261212.png)（`225,776` bytes，SHA-256 `3F8681D56E1D7DE5D7ED2BC29B3780A40DC0475A8815A78F199B06E942BC113B`，已通过 `read_file` 两轮实图复核，零重叠/裁切）

### 1.2 修改文件索引（3 份代码/探针文件）

| 文件 | 修改摘要 |
| --- | --- |
| [`STS2_Things/Monsters/ThingsSoulRoes.cs`](../../STS2_Things/Monsters/ThingsSoulRoes.cs) | 生命 `76–82 / A8 86–92 →` **`70–76 / A8 80–86`**；`MultiAttack4Damage` 由 `2 / A9 3 →` **`1 / A9 2`**（T3 含 T1 `+1` 力由 `12 / 16 → 8 / 12`）；保留 `MultiAttack6Damage => 2`（T2 `18`）、全部击数、力量、无实体与召唤逻辑（零 `#if`） |
| [`STS2_Things/Monsters/ThingsSoulRoe.cs`](../../STS2_Things/Monsters/ThingsSoulRoe.cs) | 生命 `5–7 / A8 7–8 →` **`4–6 / A8 6–7`**；`BiteDamage` 由 `7 / A9 8 →` **`6 / A9 7`**（保留 `DeadlyEnemies` 进阶缩放，零 `#if`） |
| [`tools/DepthsProbe/DepthsSoulRoesRegression.cs`](../../tools/DepthsProbe/DepthsSoulRoesRegression.cs) | 同步母体与鱼籽 `A0/A20` 血量区间、T3 `MULTI4_INT_MOVE`（`8/12`）与 Phase-2 鱼籽 `DAMAGE_MOVE`（`6/7`）实机意图断言 |

### 1.3 隔离构建产物与 SHA-256 校验（`-SkipPck` 复用共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 门禁结果 |
| --- | --- | ---: | --- | --- |
| `v115.0` | `build/v115.0/STS2_Things.dll` | `7,863,808` | `EF57E7CA949F4997A85EB36FFB4E02A67D7F21354590B2DBBA6EE6413CD637B8` | `0w/0e` · Harmony `PASS (3.2.3.0)` |
| `v115.0` | `build/v115.0/STS2_Things.json` | `285` | `39850D5A0342F6F004C6BE5ACCF8EC913058A8F2833DB254D3DD24A281D7D61C` | `version = 3.2.3` |
| `v115.0` | `build/v115.0/STS2_Things.pck` *(复用)* | `691,711,392` | `85EC6D593C9ED93D4ADEA3A847DD5A8ABB4E0444496FFB1512A38B7EF3A7A51F` | 零资源改动直接复用 |
| `v115.0` | `build/v115.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `E7ED9935856A5FB88322D962D41B1CADA0B03590F620E27250D1E5FF52A6190A` | `0w/0e` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,815,168` | `E3D4AF9C99E84F2C3FA8700CAE6F8AEE4B45D50E568982E477EEDA14849005A6` | `0w/0e` · Harmony `PASS (3.2.3.0)` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `0635927B218C37577EBC6445632894BE36F7611015366753EA642FF9EEDBE6F1` | `version = 3.2.3` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(复用)* | `691,711,392` | `85EC6D593C9ED93D4ADEA3A847DD5A8ABB4E0444496FFB1512A38B7EF3A7A51F` | 与 `v115.0` 共用同 SHA-256 |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `2FADAE2BBE9CDEABE6A45FE5E31AAE955917DE421ACE8F6B14B26B64D51EAFBB` | `0w/0e` |

---

## 二、设计（Design & Numeric Specs）

### 2.1 三档完整数值对照表（`1P`, `A0 / A8–A9`）

| 指标 | `v3.1.0` 旧值 | `2026-12-10` 强档（改前） | **`2026-12-12` 本轮回调** | 较改前 / 较 `v3.1.0` |
| --- | --- | --- | --- | --- |
| **母体生命** (`ThingsSoulRoes`) | `66–72 (69)` / `74–80 (77)` | `76–82 (79)` / `86–92 (89)` | **`70–76 (73)` / `80–86 (83)`** | `-7.6% / -6.7%`（仍较旧档 `+5.8% / +7.8%`） |
| **鱼籽生命** (`ThingsSoulRoe`, ×6) | `3–5 (24)` / `5–6 (33)` | `5–7 (36)` / `7–8 (45)` | **`4–6 (30)` / `6–7 (39)`** | `-16.7% / -13.3%`（仍较旧档 `+25.0% / +18.2%`） |
| **遭遇合计均值生命** | `93 / 110` | `115 / 134` | **`103 / 122`** | **`-10.4% / -9.0%`**（计入双重无实体后贴合原版暗港「幻影园丁×4」`114/118`） |
| **母体 T2 `MULTI6_MOVE`** *(含 `+1` 力)* | `12 (2×6)` / `12` | `18 (3×6)` / `18` | **`18 (3×6)` / `18`** | 保留纯攻主爆发，与 T3 形成清晰层次 |
| **母体 T3 `MULTI4_INT_MOVE`** *(含 `+1` 力)* | `8 (2×4)` / `8` | `12 (3×4)` / `16 (4×4)` | **`8 (2×4)` / `12 (3×4)`** | **`-33.3% / -25.0%`**（缓解附带 2 层无实体回合的双重压迫，保留 A9 缩放） |
| **母体前 4 回合总伤（DPT）** | `20 / 20` (`5.0`) | `30 / 34` (`7.5 / 8.5`) | **`26 / 30` (`6.5 / 7.5`)** | **`-13.3% / -11.8%`**（仍较旧档 `+30% / +50%`） |
| **鱼籽啃咬** (`DAMAGE_MOVE`, 2 只齐咬) | `6 / 6` (`12 / 12`) | `7 / 8` (`14 / 16`) | **`6 / 7` (`12 / 14`)** | **`-14.3% / -12.5%`**（保留 A9 进阶缩放） |

---

## 三、衍生物与验证（Derivatives & Verification）

| 验证项 | `v115.0` | `v111.1` | 说明 |
| --- | :-: | :-: | --- |
| `python scripts/verify_project.py` | **PASS** | — | `STS2_Things source audit: PASS` |
| `verify_fmod.py` + Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 双版主 DLL 与桥接 DLL 零警告零错误 |
| `Merchant bargain` + `SavedProperty (48)` + `HarmonyTargetProbe` | **PASS (`3.2.3.0`)** | **PASS (`3.2.3.0`)** | 全部构建门禁一次通过 |
| `DepthsProbe --soul-roes-only` | **PASS (`119`, `0B stderr`)** | **PASS (`119`, `0B stderr`)** | 实载 `v3.2.3 (v115.0)/(v111.1)`；覆盖 A0/A20 × 1P/4P 母体 `70–76/80–86`、T2 `18`、T3 `8/12`、鱼籽 `4–6/6–7` 与 `6/7` 伤害、虚无消耗呼唤与 6 裂解 |
| `DepthsProbe --modes-only` | **PASS (`388`, `124B`*)** | **PASS (`9`, `0B stderr`)** | 双版合计 **`635` 项断言全绿**；验证 `WaterfallGiantDominion` 与 `GravetideSlugDominion` 对母体与 6 鱼籽零回归 |

- `*` `v115.0` `Modes` stderr（`124B`）仅为既有的 Godot 退出提示 `WARNING: ObjectDB instances leaked at exit`（零引擎报错）。
- **诚实验证边界**：未重导 PCK（零 JSON/资源变动）；未重打 `build/unified/`、未安装至 Steam `mods/` 或做实机完整通关试玩。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮为**纯数值回调**（仅调整 2 份怪物 C# 数值属性与 1 份回归探针，未修改任何立绘、Spine 骨骼、动画时序、Shader 或粒子 VFX），按交付规范无需另行录制新的 `.gif` 动图；三档数值对照详见 1.1 节 [`soul-roes-soften-20261212.png`](../previews/soul-roes-soften-20261212.png)。
