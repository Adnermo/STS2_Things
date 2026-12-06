# 尖塔：琐事 3.0.1 / STS2 Things 3.0.1

> **发布日期**：2026-12-06  
> **版本范围**：`v3.0.0`（`01c0b601`）→ **`v3.0.1`**  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版，`511` 模型）** 与 **`v0.114.0`（public-beta 恐惧 / 急速模式，`521` 模型）** —— 单一四文件统一包自动识别加载，**零 `RitsuLib` / `BaseLib` 前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.0.1`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.1) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.0.1/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

- **修复奇遇事件《旧货回收井》（`ThingsRoadNotTaken`）选项一直接跳过 Bug（F2 `65d5adb9` / `63663858`）**：
  - 将 `RecoverSkippedAsync` 调用 `CardSelectCmd.FromSimpleGrid(...)` 时误传的 `ThrowingPlayerChoiceContext` 修正为 **`BlockingPlayerChoiceContext`**，彻底解决单人/联机下点击第一选项「摇起吊桶」抛出 `NotImplementedException`（`SignalPlayerChoiceBegun`）、不弹出 3 选 1 选牌界面而直接跳过的问题；
  - 新增 `verify_project.py` 全仓静态防回退检查（禁止 `CardSelectCmd.*` 传入 `ThrowingPlayerChoiceContext`），并补齐不绕过 `SignalPlayerChoiceBegun` 的原生探针回归（含取消重选）。
- **重做第二幕精英《收音水母》（`ThingsRadioJellyfish`）为固定张数上限 + 调频扩容**：
  - 移除每层 `+2` 固定基础伤/盾成长，`回放` 固定为 **`8`（A9+ `10`）** 基础伤害、`调频` 固定为 **`10`（A8+ `14`）** 基础格挡，保留本次回调后的基础生命 **`136`（A8+ `152`）**；
  - `收音` 层数改为**每名玩家每回合可计数的攻击/技能牌张数上限 `X`**（开局 **`2`** 层，每次 `调频` **`+1`** 层扩容 `2 → 3 → 4 → …`），满额后停止计数且不播收音特效；
  - **完全忽略能力牌**（不占上限槽位、不再施加持久减益「频蚀」；`ThingsRadioStaticPower` 类与图标休眠保留以兼容旧战斗中存档）；同步更新中英文 `powers.json` 与 `intentgraph.json`。
- **第二幕「深处（`ThingsDepths`）」& 巢穴《盛碗虫始祖》整体柔和回调**：
  - 承接第三幕柔和平衡节奏，对 10 种弱/常规怪、4 组精英与 4 位 Boss 执行温和回调：**伤害约 `-8% ~ -14%`、血量约 `-6% ~ -9%`**、平滑 `A9` 爆发刺点；
  - **余影魔** 5 回合生存总额降至 `[18,21,24,27,30]` / `[24,27,31,34,38]`（`-16.7% / -17.2%`）；**4 位 Boss 恐惧模式（`Dread`）额外血量全部减半**；`盛碗虫始祖` 虫群甲壳回调至 `5/7`；5 组原本已柔和的遭遇（吸血血蛭、馋嘴洞胃、异彩史莱姆、怪癖草蜢、黄金甲虫）保持原样；同步更新 `intentgraph.json` 与 15 份回归探针。
- **第三幕「征程」非 Boss 怪物 Buff 描述原版简洁化**：
  - 精简第三幕全部 19 组非 Boss 遭遇中 **29 个能力 / `168` 键（中英各 `84` 键）**（零标题/内部 ID/数值改动），`smartDescription` 中位数由 **`48 → 33` 字（`-31%`）**、最长由 **`97 → 56` 字（`-42%`）**，中英累计字符分别减少 **`-36.2%` / `-36.3%`**，显著减轻战斗阅读负担。
- **调整奇遇事件《独件古董亭》（`ThingsOneItemCurio`）出现章节**：
  - 由全章共享池移入 **第三幕专属池（`荣耀` + `征程`）**，同步 `IsAllowed` 守卫与原生可视化配置页 Tab 3 归属分组。

---

## English Release Notes

- **Fixed *The Road Not Taken* (`ThingsRoadNotTaken`) Option 1 Skipping Without Card Picker (F2 `65d5adb9` / `63663858`)**:
  - Replaced `ThrowingPlayerChoiceContext` with **`BlockingPlayerChoiceContext`** in `CardSelectCmd.FromSimpleGrid(...)`, fixing the 100%-reproducible `NotImplementedException` in `SignalPlayerChoiceBegun` in both singleplayer and multiplayer;
  - Added a repo-wide static check in `verify_project.py` preventing `CardSelectCmd.*` from ever passing `ThrowingPlayerChoiceContext`, plus a live `UseLocalSelector` probe regression covering cancel & re-select.
- **Reworked Act II Elite *Receiver Jellyfish* (`ThingsRadioJellyfish`) to Capped Counter + Scaling Limit**:
  - Removed flat `+2/stack` scaling; fixed base values at **`8` (`10` A9+)** Playback damage and **`10` (`14` A8+)** Tune Block with **`136` (`152` A8+)** HP;
  - *Reception* stacks now represent each player's **per-turn Attack/Skill card cap `X`** (starts at **`2`**, `+1` per *Tune*: `2 → 3 → 4 → …`); stops counting and playing VFX once capped;
  - **Power cards are now ignored completely** (no longer count toward the cap or apply *Static Taint*; legacy `ThingsRadioStaticPower` remains dormant for mid-combat save compatibility). Synced bilingual `powers.json` and `intentgraph.json`.
- **Gentle Act II (*The Depths*) & Hive *Bowlbug Progenitor* Balance Pass**:
  - Softened 10 weak/regular enemies, 4 elites, and 4 bosses by roughly **`-8% to -14%` damage** and **`-6% to -9%` HP**, trimming A9 spikes; lowered *Fleeting Echo*'s 5-turn survival total by **`-16.7% / -17.2%`**, **halved Dread bonus HP across all 4 bosses**, and trimmed *Bowlbug Progenitor* Carapace (`6/8 → 5/7`). Five already-gentle encounters remain unchanged.
- **Condensed Act III Non-Boss Monster Power Descriptions**:
  - Tightened **29 powers / 168 keys** (`84` ZHS + `84` ENG) across all 19 Act III non-boss encounters with zero title, ID, or mechanic changes — cutting total characters by **`-36.2%` (ZHS) / `-36.3%` (ENG)** (`smartDescription` median `48 → 33`, max `97 → 56`).
- **Moved *One-Item Curio* (`ThingsOneItemCurio`) Event to Act III Only**:
  - Moved from the all-act shared pool into **Act III (`Glory` + `ThingsJourney`)** with matching `IsAllowed` guard and Settings Tab 3 grouping.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.0.1-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`705,924,581` B**（`673.22 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.1-unified.zip` | `502,256,251` | `478.99 MiB` | `b9e086fb1d4ed9b342ef9b5699ddb16725cae5aef01bb1efe1bd8220a9e773fb` |
| `STS2_Things.json` | `297` | `297 B` | `b0343c698991c3cca42647192773a961b85dddaee13dd5c0eef887e5ebad6a4d` |
| `STS2_Things.dll` | `14,012,928` | `13.36 MiB` | `6d408f70bb85260ce5752edb4c643ff5175668bd86e81a41ef190a04e6be29f8` |
| `STS2_Things.pck` | `691,892,924` | `659.84 MiB` | `eed21eaf6ac123906eaa866c680401541f5102ed5e79afd25acd93f141d129fa` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `3fe2acb5181655c1e71be83731e3fb046bb5162d9e13337590c7983c12ec9ad1` |

> 嵌入式目标载荷校验：`v111.1`（`511` 模型，`6,973,440 B`，`e609d555ea9fac1fa60e372a0304e3a5d073dac3c141c655dfbc7454151b8a4a`） · `v114.0`（`521` 模型，`7,022,080 B`，`70d296618ff3f7908a0b97932388883c3c4c4f6b1a920f7af9af2eacc6e05158`）。
