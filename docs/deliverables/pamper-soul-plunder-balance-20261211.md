# 亡灵契约师职业牌《呵护》与《灵魂掠夺》数值平衡交付（2026-12-11）

- **日期**：2026-12-11
- **版本基线**：`STS2_Things v3.1.1`（未改动模组版本号、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建（复用共用 PCK）与全套原生探针验收
- **需求**：结合原版 `v0.114.0` 卡池数值审计结果，按确认方案对两张新亡灵契约师职业牌实施定点微调：
  1. **《呵护 / `ThingsPamper`》**：移除强化时的 `-1` 自身灾厄，升级后保持给予自身 **`2`** 层灾厄（仅召唤 `7 → 8`）。
  2. **《灵魂掠夺 / `ThingsSoulPlunder`》**：伤害由 `9 → 12` 回调至 **`8 → 11`**（仍维持 2 费罕见攻击与对标《拳斗》的 `TotalDamage + OverkillDamage` 等额召唤口径）。
- **交付边界**：纯 C# 卡牌数值、静态源码合同与回归探针更新（零 `#if` 条件编译、零本地化 JSON / 贴图 / 场景 / 音频变动，复用既有 `STS2_Things.pck`）；严格保留同仓既有并发改动（《基因重编程》《算力重分配》维持原数值不变）。

---

## 一、成品（Finished Artifacts）

### 1.1 中英文双卡 8 态实机 `NCard` 验收图

![亡灵契约师《呵护》与《灵魂掠夺》中英基础与强化态实机 NCard 验收图（2026-12-11）](../previews/pamper-soul-plunder-tune-20261211.png)

- 预览图路径：[`docs/previews/pamper-soul-plunder-tune-20261211.png`](../previews/pamper-soul-plunder-tune-20261211.png)（`758,622` B，SHA-256 `D577176A9A564AF6FF70A7B257C1293BABFF2BF6321261D587BB801C178CAA92`，经原版 Godot 4.5.1 `NCard` 离屏实渲并实图目视核验：`呵护+ / Pamper+` 保持 `2` 灾厄 + `召唤 8`，`灵魂掠夺 / Soul Plunder` 为 `8` → `11`）

### 1.2 修改文件索引（共 6 份源码/审计/探针文件 + 3 份文档/预览）

| 类别 | 文件 | 核心变更摘要 |
| --- | --- | --- |
| 卡牌源码 | [`STS2_Things/Cards/ThingsPamper.cs`](../../STS2_Things/Cards/ThingsPamper.cs) | `OnUpgrade()` 移除 `DynamicVars.Doom.UpgradeValueBy(-1m);`，仅保留 `DynamicVars.Summon.UpgradeValueBy(1m);`（基础 `2` 灾厄 / `召唤 7`，升级 `2` 灾厄 / `召唤 8`） |
| 卡牌源码 | [`STS2_Things/Cards/ThingsSoulPlunder.cs`](../../STS2_Things/Cards/ThingsSoulPlunder.cs) | `CanonicalVars` 初始伤害 `new DamageVar(9m, ValueProp.Move) →` **`new DamageVar(8m, ValueProp.Move)`**，`OnUpgrade()` 保持 `+3m`（基础 `8` 伤，升级 `11` 伤，等额召唤口径不变） |
| 静态契约 | [`scripts/verify_project.py`](../../scripts/verify_project.py) | 同步 `ThingsPamper.cs` 片段校验（移除 `-1m` 灾厄行）与 `ThingsSoulPlunder.cs` 片段校验（`9m → 8m`） |
| 原生回归探针 | [`tools/DepthsProbe/DepthsPamperRegression.cs`](../../tools/DepthsProbe/DepthsPamperRegression.cs) | 更新升级预览断言（确认 `2` 灾厄不再绿字高亮为 `1`、仅 `8` 召唤绿字高亮）、单人强化出牌断言（`DoomPower == 2`）与 2P 联机隔离强化断言（`DoomPower == 2`） |
| 原生回归探针 | [`tools/DepthsProbe/DepthsSoulPlunderRegression.cs`](../../tools/DepthsProbe/DepthsSoulPlunderRegression.cs) | 同步基础 `8` 伤/召唤 `8`、力量 `+3 → 11`、易伤 `8×1.5 → 12`、虚弱 `8×0.75 → 6`、升级 `11` 伤含 `20` 格挡剩 `9` 与 `3` 血斩杀溢出均召 `11` 及 2P 联机断言 |
| 原生回归探针 | [`tools/DepthsProbe/DepthsLocalizationSweep.cs`](../../tools/DepthsProbe/DepthsLocalizationSweep.cs) | 同步 `ThingsPamper+`（保 `2` 灾厄 + 绿字 `8` 召唤）与 `ThingsSoulPlunder+`（绿字 `11` 伤）升级预览断言 |

### 1.3 双版本隔离构建产物与 SHA-256 校验（复用共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,840,256` | `DDF28E4166B1476C5F01572DA6D46086275234C9A4F8EA84FDAE2E45925613E7` | `2026-12-11 12:28:10` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `5A517304A5F6196077325739608CB30057419CED75286C957A20F12D4D69BEEA` | `2026-12-10 09:35:19` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(复用共用)* | `691,559,372` | `2C96C98A4E3EBC178B0E0F8774967B92CD5D7B82D23DA478F3ADCB90F38D1C09` | `2026-12-11 11:42:10` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `CA7980285992A9AC79671D94B0F57607F418D8258D4B6279914B2BB3E9285B56` | `2026-12-11 12:28:11` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,791,616` | `464F7C9B84D619ABD786ED86393E43C3533DE7EA3608DA16AFC80EB308D370F6` | `2026-12-11 12:28:25` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `D77A5A4059CC7A6804983B327BFA1A801C07D308C379D91BE68CEBEF39ED2187` | `2026-12-10 09:35:19` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(复用共用)* | `691,559,372` | `2C96C98A4E3EBC178B0E0F8774967B92CD5D7B82D23DA478F3ADCB90F38D1C09` | `2026-12-11 11:42:10` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `BFC1B2F5CB4DE468F8B6ADFBEF8921069F468D7F70BE216ABA6A85DF34FF9566` | `2026-12-11 12:28:27` |

---

## 二、设计（Design & Numeric Alignment）

| 卡牌 | 调前 (`基础 / 升级`) | 调后 (`基础 / 升级`) | 平衡目的与对标 |
| --- | --- | --- | --- |
| **呵护** (`1E` 普通技能) | 自给 `2 / 1` 灾厄 + 召唤 `7 / 8` | 自给 **`2 / 2`** 灾厄 + 召唤 **`7 / 8`** | 保留「以自身灾厄换高额不消耗召唤」的牌面身份，避免升级将灾厄压缩至 `1` 层后彻底消除代价感；`{DoomPower:inverseDiff()}` 在不变时自然渲染白色 `2`、无需修改本地化 |
| **灵魂掠夺** (`2E` 罕见攻击) | `9 / 12` 伤 + 等额召唤（含格挡与溢出） | **`8 / 11`** 伤 + 等额召唤（含格挡与溢出） | 收缩裸打与易伤/`Debilitate`/`Lethality` 叠乘下的永久召唤峰值（易伤 `13/18 → 12/16`），拉大与 3 费稀有消耗牌 `Reanimate (20/25)` 的阶梯差距，同时保留对标《拳斗》的爽感与 `+3` 升级幅度 |

---

## 三、衍生物（Verification & Evidence）

| 验证项 | `v114.0` | `v111.1` | 实证结果 |
| --- | :-: | :-: | --- |
| `verify_project.py --pck` | **PASS** | — | `STS2_Things source audit: PASS`（源码与打包 PCK 双过检） |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` + `HarmonyTargetProbe` | **`0w/0e` · PASS** | **`0w/0e` · PASS** | 零 `#if` 增量，`SavedProperty (48 types)`、`Merchant bargain`、`Harmony 3.1.1.0` 全绿 |
| `DepthsProbe --pamper-only` | **PASS (`28` assertions, `err=0B`)** | **PASS (`28` assertions, `err=0B`)** | 基础/升级（`2` 灾厄 + `8` 召唤）、升级预览无绿字 `1`、人工制品挡灾厄、2P 隔离全绿 |
| `DepthsProbe --soul-plunder-only` | **PASS (`30` assertions, `err=0B`)** | **PASS (`30` assertions, `err=0B`)** | 基础 `8` / 升级 `11`、力量 `+3→11` / 易伤 `12` / 虚弱 `6`、满盾/斩杀溢出召 `11`、0 伤守卫与 2P 隔离全绿 |
| `DepthsProbe --render-pamper` & `--render-soul-plunder` | **PASS (`12 + 12` assertions)** | — | 8 态原生 `NCard` 实渲并通过实图目视核验（渲染 stderr 仅含原版 `card_atlas.sprites` 预设探测日志，零渲染异常） |
| `ThingsConfigProbe` | **PASS (`groups=13`, `Neow=49`)** | **PASS (`groups=13`, `Neow=49`)** | 全卡池开关门控、联机同步与共享码全绿 |

- **诚实验证边界**：本轮完成了双版本隔离构建、`verify_project.py --pck` / `verify_fmod.py`、8 项双版本原生探针与 8 态实机 `NCard` 实渲验收；未执行带界面人工长局通刷，未改版本号（`3.1.1`），未重导 PCK（零资源/文案变更），未重打 `build/unified/`，未安装至 Steam `mods/` 或发布外部平台。

---

## 四、动效 GIF 说明

本轮为**纯卡牌数值微调**（仅修改两张牌 C# 数值、源码审计片段与回归探针，零贴图/Spine/着色器/粒子 VFX 改动），按仓库交付规范无需录制 `.gif`；最新 8 态实机 `NCard` 静态渲染见 1.1 节 [`pamper-soul-plunder-tune-20261211.png`](../previews/pamper-soul-plunder-tune-20261211.png)。
