# 想象之兽「极繁主义」怪物特有奇珍 Buff 扩充交付

- **交付日期**：2026-12-08
- **模组基线版本**：`3.0.5.0`（未改版本号、未安装至 Steam `mods/`、未发布至创意工坊 / GitHub / R2）
- **改造范围**：为第三幕「征程」Boss **想象之兽（`ThingsImaginationBeast`）** 的 **极繁主义（`MaximalistImaginationForm`）** 形态新增 **必带 3 层「滑溜」（`SlipperyPower`）** 与 **3 槽位互斥同步随机「百兽珍奇柜」怪物特有 Buff 池**（涵盖原版 STS2 + 本模组 Act 1–3 招牌怪物共 **11** 种实码安全能力），等量回调 M2 `万花筒终曲` 基础伤害与格挡以保持总强度平稳，并完成 `intentgraph.json`、双语本地化与原生回归探针全量同步。

---

## 1. 成品（Finished Artifacts）

### 1.1 运行时产物（`build/v114.0/`）

| 文件 | 大小（bytes） | SHA256 |
| --- | ---: | --- |
| `STS2_Things.dll` | `7,598,592` | `1874BCA5C5DFC4AB6BE73D72287722DE9478229C47BDAE99B16FEC13FD838D8E` |
| `STS2_Things.json` | `297` | `F3D9F6FD22D97BB6ECD15BDA1F2DA3C206865AF00E48D697C3B52497D5006FEF` |
| `STS2_Things.pck` | `676,810,736` | `CB88C1FF880BFD70C99B6055410F6B0E9F2A5863E6DF3BF4876695AA9084A3D5` |

- `v111.1` 双版本 Release 隔离编译（`scratch\v111_out\`，验后已删除）：**PASS（`0` 警告 / `0` 错误，`15.24s`，零 `#if`）**。

### 1.2 核心源码清单（5 个文件，零越权修改同仓无关改动）

- [`STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs`](../STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs)
- [`STS2_Things/intentgraph.json`](../STS2_Things/intentgraph.json)（仅在 `STS2_Things.Monsters.ThingsImaginationBeast` 条目 `0, 1, 2, 3, 18, 19` 的 `GILDED_MENAGERIE_MOVE` 补齐 `SLIPPERY_POWER: 3`，切片外逐字节一致）
- [`STS2_Things/localization/zhs/intentgraph.json`](../STS2_Things/localization/zhs/intentgraph.json)（仅更新 `things.imagination_beast.lbl_max_base` / `lbl_max_a9`）
- [`STS2_Things/localization/eng/intentgraph.json`](../STS2_Things/localization/eng/intentgraph.json)（仅更新 `things.imagination_beast.lbl_max_base` / `lbl_max_a9`）
- [`tools/CaveGodProbe/ImaginationBeastActionRegression.cs`](../tools/CaveGodProbe/ImaginationBeastActionRegression.cs)（更新 Section 12 及新增 `12f` / `12g` 4P 精确层数 + 多子池全覆盖 + 多人确定性 + 19 项零泄漏溶解验证）

---

## 2. 设计与机制口径（Design & Specs）

### 2.1 「百兽珍奇柜」双层能力结构（M1 `镀金奇观` 攻击后施加）

每次进入极繁形态并执行 M1 `GILDED_MENAGERIE_MOVE` 后，Boss 固定持有 **12 种可见能力图标**（`流笔星潮` + `极繁主义` + 6 基础增益 + **必带 `滑溜(3)`** + **3 槽随机奇珍**，0 初始力量下）：

```mermaid
flowchart LR
  M1["M1 镀金奇观 (攻击后)"] --> Core["原有 6 核心增益 (覆甲/荆棘/再生/人工/残影/活力)"]
  M1 --> Slip["必带奇珍: 滑溜 x3 (原版多人自然翻倍，4P=12)"]
  M1 --> S1["槽 1 · 原版反制 (3 选 1)"]
  M1 --> S2["槽 2 · 原版攻势/护甲 (3 选 1)"]
  M1 --> S3["槽 3 · 本模组彩蛋 (4 选 1)"]
  Core --> M2["M2 万花筒终曲 (12 图标增幅 -> 离态一拍溶解 19 项并蒸馏 +1 力)"]
  Slip --> M2
  S1 --> M2
  S2 --> M2
  S3 --> M2
```

| 槽位 | 能力 C# 类名 | 中文名 | 来源怪物 | 层数 (`A0 / A8–A9`) | 多人联机缩放 |
| --- | --- | --- | --- | --- | --- |
| **必带旗舰** | `SlipperyPower` | **滑溜** | 原版 · 墨宝 / 墨影幻灵 | **`3`**（4P：`12`） | ✅ 原版 `PowerCmd.Apply` 按人数翻倍（`3 × 人数`） |
| **槽 1（3 选 1）** | `EnragePower` | **激怒** | 原版 · 实验体（Boss） | `1` | 原生 `false` |
| **槽 1（3 选 1）** | `CurlUpPower` | **蜷身** | 原版 · 虱虫之祖 | `10 / 12` | ✅ 原版 `PowerCmd.Apply` 多人自然缩放 |
| **槽 1（3 选 1）** | `SkittishPower` | **胆小** | 原版 · 花园幽灵鳗 | `8 / 10`（4P：`20 / 25`） | ✅ 原版 `PowerCmd.Apply` 多人自然缩放（`1 + 0.5×(P-1)`） |
| **槽 2（3 选 1）** | `SuckPower` | **吮吸** | 原版 · 化石追踪者 | `1 / 2` | 原生 `false` |
| **槽 2（3 选 1）** | `TerritorialPower` | **领地意识** | 原版 · 多尼斯异鸟 | `1` | 原生 `false` |
| **槽 2（3 选 1）** | `HardToKillPower` | **难以杀灭** | 原版 · 外骨骼虫 | `22 / 20` | 原生 `false` |
| **槽 3（4 选 1）** | `ThingsBoilingShellPower` | **沸壳** | 本模组 Act 3 · 茶壶寄居蟹 | `1` | 原生 `false` |
| **槽 3（4 选 1）** | `ThingsTotalEclipsePower` | **食冕** | 本模组 Act 3 · 衔日食影兽 | `3 / 4` | 原生 `false` |
| **槽 3（4 选 1）** | `ThingsInvertedSuspendPower` | **倒悬** | 本模组 Act 1 · 血翼悬蛾 | `1` (`Single`) | 原生 `false` |
| **槽 3（4 选 1）** | `ThingsScaleUpPower` | **放大** | 本模组 Act 1 · 放缩巨甲虫 | `10 / 15` (`%`) | 原生 `false`（`CanChangeScale => false` 不撑大巨鲸） |

### 2.2 关键安全与平衡保障

1. **双版源码排雷**：全量实码核对 `STS2-V114.0` 与 `STS2-V111.1` 后主动排除了存在 `v111.1` 死亡软锁的 `PainfulStabsPower`、硬强转崩溃的 `FlutterPower`、离态清甲的 `BurrowedPower` 以及离态会永久泄漏力量的 `ITemporaryPower` 家族；所有 11 项入选能力均零 `#if`、无怪物类型强转、且具备真实独立图标（已全部加入 `GetAssetPaths()` 预载）。
2. **多人确定性与无状态设计**：`MaximalistImaginationForm` 保持 **100% 无状态**，3 个奇珍槽均由同步战斗随机源 `boss.RunRng?.MonsterAi` 抽取（无 `RunRng` 时退回 `boss.FormSwitchCount % N` 确定性兜底），杜绝联机不同步。
3. **总强度精准持平（零暴毙）**：
   - 新增 4 个可见图标（`滑溜` + 3 槽奇珍）使 `ThingsMaximalismPower` 计数由 `8 → 12`（`+4` 攻防）。
   - 同步回调 M2 `KaleidoscopeFinaleDamage`（`12/14 → 8/10 +2D`）与 `KaleidoscopeFinaleBlock`（`16/20 → 12/16 +3D`）：
     - **A0 终曲基准总伤**：`8 + 12 + 3(活力) = 23`（改动前 `12 + 8 + 3 = 23`）
     - **A9 终曲基准总伤**：`10 + 12 + 4(活力) = 26`（改动前 `14 + 8 + 4 = 26`）
     - **A0 / A8+ 终曲格挡（活力消耗后）**：`12 + 11 = 23` / `16 + 11 = 27`（改动前 `16 + 7 = 23` / `20 + 7 = 27`）
   - 若玩家在 T2 打穿 3 层滑溜或击破蜷身，还会即时扣减 Boss 极繁计数（`-1 ~ -2` 终曲伤与挡），放大主动破招正反馈。
4. **单拍零泄漏溶解**：`OnExitFormAsync` 同步收集全部 **19 种** 临时极繁增益与奇珍一拍溶解，并保留永久的 `ThingsPurityPower` 与已获得的 `StrengthPower`，随后蒸馏 `+1` 永久力量。

---

## 3. 衍生物与资产复用（Derivatives & Intermediate Assets）

- 本轮全部复用原版 STS2 与 `STS2_Things` 既有正式能力图标与特效，**未新增**外部贴图、着色器或音频资产，但已在 `MaximalistImaginationForm.GetAssetPaths()` 补齐全部 11 项新增能力的 `ResolvedBigIconPath` 预载。
- `intentgraph.json` 在全部 6 个包含 `GILDED_MENAGERIE_MOVE` 的变体（`0..3` 图鉴 + `18..19` 战斗内极繁）末尾追加 `SLIPPERY_POWER: 3`，同时双语 `lbl_max_base` / `lbl_max_a9` 凝练至 ~46 字写明 `+3滑溜+3随机怪物奇珍`。

---

## 4. 动画渲染 GIF 与验证结果

- **GIF 说明**：本轮为极繁形态能力池与数值/图谱逻辑扩展，未修改 Spine 骨骼动画、着色器或舞台 VFX，因此无新增录屏 GIF。
- **已执行验证**：
  - `python scripts/verify_project.py`：`STS2_Things source audit: PASS`（`0` 错误，双语 `intentgraph.json` 键完全对齐）
  - `scripts/build.ps1 -TargetVersion v114.0`：**PASS（`0` 警告 / `0` 错误）** — `source audit`、`FMOD audit`、`PCK runtime asset contract`、`BaseLibBridge (0w/0e)`、`Merchant bargain presence`、`Unified SavedProperty (47 types)`、`Harmony target probe (3.0.5.0)` 全绿
  - `v111.1` Release 隔离编译：**PASS（`0` 警告 / `0` 错误，`15.24s`，零 `#if`，临时目录已清理）**
  - `scripts/test-imagination-beast.ps1 -TargetVersion v114.0`：**PASS（`0` 警告 / `0` 错误，`TreatWarningsAsErrors=true`，`ThingsImaginationBeast action regression: PASS`）** — 包含：
    - `1P A0` 必带 3 层滑溜、1+1+1 互斥奇珍槽、12 项追踪计数、终曲伤害/格挡（兼容 `Territorial`、`ScaleUp`、`Suck` 实时交互）与 19 项零泄漏溶解；
    - `12f` `4P Co-op A9` 联机缩放验证（`Plating/Regen/Artifact` 保持精确，`Slippery == 12` 按 4× 正常缩放、`CurlUp`/`Skittish` 按原版多人公式缩放、`tracked == 12`）；
    - `12g` 多随机种子池全覆盖（遍历验证全部 `3 + 3 + 4 = 10` 项随机奇珍 + 必带 4P 滑溜 `12` 层 + 同种子 2 遍确定性一致 + 全种子 19 项零泄漏）。
- **未测边界**：均为离线构建与原生探针验证，**未**启动 Steam 实机/联机对局、**未**运行真实 `intentgraph2` UI 截图排版检查、**未**改版本号（`3.0.5.0`）、**未**安装至 Steam `mods/` 或发布。
