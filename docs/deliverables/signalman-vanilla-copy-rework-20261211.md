# 第三幕「征程」列车遭遇《信号灯守》原版文风重铸与动态变量精简交付（`2026-12-11`）

## 1. 概述与依据

接续前一会话（`4659100a-6751-42f8-a107-c749abb7598f`）对《尖塔：琐事》词条原版化的推进，对照实包抽取的 **《杀戮尖塔 2》原版 `v0.114.0`** 全量 `92` 份中英本地化语料（`powers.json`、`monsters.json`、`encounters.json`、`cards.json`、`static_hover_tips.json`）及原版 C# 源码（`PowerModel.cs`、`HoverTip.cs`），对《信号灯守（`ThingsFoghornSignalman`）》全套本地化文本、动态变量契约与回归断言实施重铸；**未改动模组版本号（`3.1.1.0`）、`dist/`、`Steam/mods/` 或任何并发工作区修改**。

## 2. 诊断出的 5 项原版文风失真根因

| # | 问题 | 重铸前（`4659100a`）表现 | `v0.114.0` 原版实证对照 |
|---|---|---|---|
| 1 | **静态基伤与真实意图脱节** | `绿灯行` 写死 `"改为造成{ClearDamage}点伤害"`（静态 `16`/`19`） | 信号灯守每轮红灯叠加 `+2` 永久力量，且受虚弱/易伤影响；从第 3 回合起实伤变为 `18`/`20`+，原版 `BURROWED`/`FLUTTER`/`PLOW` 等机制状态仅交代状态与条件，不虚报不随力量同步的招式基伤 |
| 2 | **句长膨胀与说明书式拆句** | `绿灯行`/`红灯停` 中文字数达 `57–83` 字、分 `3–4` 段短句（独立尾注 `"被格挡的伤害也会计入。"`、`"...切换为红灯停。"` 重复出现、多人 `"再打出{RemainingAttacks}张触发。"` 碎句） | 原版怪 `powers.json` 均值仅 `18.4–19.4` 字（最长 `44` 字），`CACOPHONY_POWER` 直接以 `"所有玩家再抽{Cards}张牌，就能..."` 自然承接多人计数 |
| 3 | **全原版零例的括号上限注记** | 3 处使用 `"（最多4层）"` / `"(max 4 stacks)"` | 原版 `v0.114.0` 全库零 `（最多X层）` 括号写法；且英语牌库/能力说明中不以 `"stacks"` 作为括号后缀，改为正文自然衔接（`"至多叠加[blue]4[/blue]层"`） |
| 4 | **与相连 `HoverTip` 机制重复** | `红灯停` `ExtraHoverTips` 已附带 `闯红灯` 悬停提示，正文仍重复解释 `+4/+5` 伤与 `4` 层上限 | 对齐原版 `ENRAGE_POWER`（仅交代触发并获得 `[gold]力量[/gold]`，具体效果交由联动 `HoverTip` 阐明）与 `PowerModel.GetDumbHoverTip`（静态 `Description` 仅注入 `Amount`，不注入自定义 `DynamicVars`） |
| 5 | **四字生造复合招式与旧名残余** | 招式全为四字复合（`抢道撞笛` / `放行长笛` / `红灯警鸣`，英语 `Red Warning Horn`）；阵亡语仍留旧名 `"震耳雾笛声"` | 原版 `monsters.json` `62.8%` 招式为 `1–2` 字动词/短语（如 `撞击` / `Ram`、`冲锋`、`怒吼`）；信号灯守已更名去「雾笛」 |

## 3. 核心改动清单

### 3.1 中英双语文本重铸

- **能力（`STS2_Things/localization/{zhs,eng}/powers.json`）**：
  - **`绿灯行 / Green Signal`**（`THINGS_GREEN_SIGNAL_POWER`）：移除静态 `{ClearDamage}`，将 `"（含被格挡伤害）"` / `"(including blocked)"` 自然嵌入条件从句，改用原版口吻 `"在其回合结束时转为[gold]红灯停[/gold]"` / `"At the end of its turn, it switches to [gold]Red Signal[/gold]."`（中文可见字数：`description` `48`、`smartDescription` `55`、`clearedDescription` `35`）。
  - **`红灯停 / Red Signal`**（`THINGS_RED_SIGNAL_POWER`）：精简为纯粹触发 + 获得 `[blue]1[/blue]` 层 `[gold]闯红灯[/gold]` + 回合末切换（中文 `description` `33`、`smartDescription` `37`）；多人态 `multiplayerDescription` 复刻 `CACOPHONY_POWER` 原生句式 `"所有玩家再打出[blue]{RemainingAttacks}[/blue]张攻击牌，[gold]{OwnerName}[/gold]就会获得[blue]1[/blue]层[gold]闯红灯[/gold]..."` / `"After [blue]{RemainingAttacks}[/blue] more {RemainingAttacks:plural:Attack is played by ANY player|Attacks are played across ALL players}, ..."`（中文 `40` 可见字）。
  - **`闯红灯 / Signal Violation`**（`THINGS_SIGNAL_VIOLATION_POWER`）：消除 `"（最多4层）"` 括号，改以正文 `"至多叠加[blue]4[/blue]层"` 与动态 `"至多叠加[blue]{MaxStacks}[/blue]层"` 收束（中文 `description` `33`、`smartDescription` `34`；英文 `description` 使用 `"Increases this creature's attack damage this turn by [blue]4[/blue], stacking up to [blue]4[/blue] times."`，`.smartDescription` 标明 `up to [blue]{MaxStacks}[/blue] stacks` 防算术歧义）。
- **招式与遇敌（`monsters.json`、`encounters.json`）**：
  - `STALL_RAM`：`抢道撞笛 / Signal Ram` → **`冲撞 / Ram`**
  - `CLEAR_WHISTLE`：`放行长笛 / Clear Whistle` → **`鸣哨 / Clear Whistle`**
  - `RED_HORN`：`红灯警鸣 / Red Warning Horn` → **`警笛 / Red Horn`**
  - `THINGS_FOGHORN_SIGNALMAN_ENCOUNTER.loss`：`"{character}无视信号，在刺耳警笛中败给了[gold]{encounter}[/gold]。"` / `"{character} ignored the signals and fell to the [gold]{encounter}[/gold]."`
- **意图图笔记（`zhs/intentgraph.json`）**：将 `things.foghorn_signalman.note_a0` / `note_a8` / `note_a9` 中的 `"最多4层"` 统一为 `"至多4层"`，保持与能力表用词一致。

### 3.2 C# `DynamicVars` 死变量清理与回归断言加固

| 文件 | 变更 |
|---|---|
| [`ThingsGreenSignalPower.cs`](../../STS2_Things/Powers/ThingsGreenSignalPower.cs) | 从 `CanonicalVars` 与 `UpdateDynamicVars()` 移除已弃用的 `Threshold`、`ClearDamage`，仅保留 `Remaining` |
| [`ThingsRedSignalPower.cs`](../../STS2_Things/Powers/ThingsRedSignalPower.cs) | 从 `CanonicalVars` 与 `UpdateDynamicVars()` 移除已弃用的 `BonusDamage`、`MaxStacks`、`AttacksPerStack`，仅保留 `RemainingAttacks` |
| [`ThingsSignalViolationPower.cs`](../../STS2_Things/Powers/ThingsSignalViolationPower.cs) | 移除未使用的 `BonusPerStack`，保留 `TotalBonus`、`MaxStacks` |
| [`FoghornSignalmanActionRegression.cs`](../../tools/CaveGodProbe/FoghornSignalmanActionRegression.cs) | `AssertPowerTipClean` 扩展至遍历全部 `HoverTips`（含 `ExtraHoverTips`），校验无 `{}` 残留、无 `"（最多"`/`"(max "` 括号，且绿灯提示不含静态 `16`/`19`；Suite 0 增加双语 `冲撞/鸣哨/警笛` 与 `Ram/Clear Whistle/Red Horn` 精确断言及去「雾笛」阵亡语断言 |

## 4. 全量验证记录（均在最终编辑后运行）

| 验证项 | 目标 | 结果 |
|---|---|---|
| `sts2_localization_audit` | `powers.json` (`467`)、`monsters.json` (`558`)、`encounters.json` (`116`)、`intentgraph.json` (`406`) | **`4/4 valid: true`，`issue_count = 0`** |
| 本地化结构脚本核查 | 中英键名对称、UTF-8 无 BOM、`[gold]`/`[blue]`/`[]` 闭合平衡 | **PASS（4/4 表）** |
| `scripts/verify_project.py`（含 `--pck`） | 源码与打包 PCK 静态契约审计 | **PASS（exit 0）** |
| `scripts/build.ps1 -TargetVersion v114.0` | `Release` 构建 + 完整 PCK 导出 + `verify_pck.gd` + `verify_fmod.py` + Harmony + SavedProperty | **0 警告 0 错误**；`Harmony target probe: PASS (3.1.1.0)`；`PCK SHA256 18C2877A...`（`690,929,300 B`）；`DLL SHA256 DFEA6D95...` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck` | 复用共用 PCK 的 `v111.1` Release 构建 + Harmony + SavedProperty | **0 警告 0 错误**；`Harmony target probe: PASS (3.1.1.0)`；`DLL SHA256 E61408C3...` |
| `scripts/test-foghorn-signalman.ps1 -TargetVersion v114.0` | 信号灯守全套本地化 + 7 组战斗动作与悬停提示原生运行时探针 | **`PASS (179 checks)`，`stderr 0 B`** |
| `scripts/test-foghorn-signalman.ps1 -TargetVersion v111.1` | 同上，针对 `v111.1` 运行时 | **`PASS (179 checks)`，`stderr 0 B`** |

> 本次为纯本地化文案与 `DynamicVar` 精简，未修改 Spine 骨骼、着色器或场景视觉元素，故未重录动态预览图。
