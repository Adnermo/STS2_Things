# 第二幕「深处（ThingsDepths）」5 战状态机错峰与全二层温和回调交付（2026-12-11）

- **日期**：2026-12-11
- **版本基线**：`STS2_Things v3.2.1`（未改动版本号）；目标游戏版本 **`v0.115.0` + `v0.111.1`** 双版本 Release 构建、共享 PCK 导出与原生探针验收
- **需求来源**：
  1. 全面审核第二幕「深处」全部 10 组常规遭遇的怪物状态机配合，经用户确认实施 **P0 4 战 + P1 1 战（共 5 组遭遇）** 的状态机错峰与**水蛭保相再寄生**（保留 4 招循环、将 `REINFEST_MOVE` 由“插队移相 `+1`”改为“保相顶替当前循环槽位”，彻底杜绝 3 只血蛭同回合齐咬、并让清 1 张寄生后的 T2 变为“1 打 + 2 塞牌”）；
  2. 同步响应“二层强度稍大”的玩家反馈，在保留已回调过的 4 位 Boss、收音水母及 3 组原本偏柔和物种的前提下，对二层高危常规/弱怪与 3 组非水母精英执行一次精准温和回调（血量约 `-3% ~ -6%`、伤害约 `-8% ~ -12%`），为深处独有的状态/控制税留出合理缓冲空间。
- **交付边界**：保持版本号 **`3.2.1`** 不变；未改动任何 Boss、收音水母、洞胃、七彩史莱姆、晶蜗/泥蜗；未重新打包 `build/unified/`，未安装至 Steam `mods/` 或触碰玩家存档，未推送 Steam 工坊 / GitHub / Cloudflare R2。

---

## 一、成品（Finished Artifacts）

### 1.1 四联可视化对比总览图

![STS2_Things v3.2.1 第二幕「深处」5 战状态机错峰 + 全二层温和回调综合对比（2026-12-11）](../previews/depths-choreography-soften-20261211.png)

- 预览图路径：[`docs/previews/depths-choreography-soften-20261211.png`](../previews/depths-choreography-soften-20261211.png)（`476,203` bytes，SHA-256 `A876816BDC4150E963D21E8E45C8330A0841F0C93EF4D27CE8A1846F6AE552EF`，已通过 `read_file` 两轮目视复核，零重叠/零裁切）

### 1.2 核心修改文件清单（34 份：17 源码 + 3 意图图/本地化 + 14 探针）

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **5 战错峰与保相** | [`ThingsSanguineLeech.cs`](../../STS2_Things/Monsters/ThingsSanguineLeech.cs)、[`ThingsLeechMother.cs`](../../STS2_Things/Monsters/ThingsLeechMother.cs)、[`ThingsSpongeLeechEncounter.cs`](../../STS2_Things/Encounters/ThingsSpongeLeechEncounter.cs)、[`ThingsSilkSnailEncounter.cs`](../../STS2_Things/Encounters/ThingsSilkSnailEncounter.cs)、[`ThingsRockSnail.cs`](../../STS2_Things/Monsters/ThingsRockSnail.cs)、[`ThingsScalePeelerEncounter.cs`](../../STS2_Things/Encounters/ThingsScalePeelerEncounter.cs) | 水蛭新增纯只读 `EffectiveResumeState` 与 `NextCycleState`，`Reinfest()` 推进 `_resumeState` 1 拍实现**保相顶替**（零三连咬 + 预览/实机严格一致 + 分支谓词零副作用）；母蛭唤子与海绵血蛭后排相位 `(0,2) → (0,3)`；丝蛾双蜗丝蛾开场相位 `0 → 2`；岩蜗新增 `SetOpeningCrawls(int)`（`AfterCloned()` 重置），石蚓双蜗遭遇内显式设 `rock.SetOpeningCrawls(2)` 消除 A9 T2 `52+` 双砸刺点 |
| **二层高危走廊温和回调** | [`ThingsLanternFish.cs`](../../STS2_Things/Monsters/ThingsLanternFish.cs)、[`ThingsSanguineLeech.cs`](../../STS2_Things/Monsters/ThingsSanguineLeech.cs)、[`ThingsLeechMother.cs`](../../STS2_Things/Monsters/ThingsLeechMother.cs)、[`ThingsSilkMoth.cs`](../../STS2_Things/Monsters/ThingsSilkMoth.cs)、[`ThingsGreatSilkMoth.cs`](../../STS2_Things/Monsters/ThingsGreatSilkMoth.cs)、[`ThingsWaterSponge.cs`](../../STS2_Things/Monsters/ThingsWaterSponge.cs)、[`ThingsScalePeeler.cs`](../../STS2_Things/Monsters/ThingsScalePeeler.cs)、[`ThingsRockSnail.cs`](../../STS2_Things/Monsters/ThingsRockSnail.cs)、[`ThingsFleetingEcho.cs`](../../STS2_Things/Monsters/ThingsFleetingEcho.cs) | 灯笼鱼 `34–38/38–42` HP、`Bite 13/15`、`Tail 5×2/4×3`；血蛭 `34–38/38–42` HP、`Bite 10/12`；母蛭 `62/68` HP、`11/13 & 15/17`；大小丝蛾 `33–37/37–41` & `46–52/52–58` HP、`Swoop 10/12`；海绵 `38–42/42–46` HP、`12/14 & 16/20`；石蚓 `58–62/64–68` HP、`10/12, 8/9+甲, 4/5×2`；岩蜗 `25–29/29–33` HP、`Crush 20/22`；流逝回影 `[16..28]` / `[21..34]`（`110/136`） |
| **3 组非水母精英温和回调** | [`MycorrhizalTwin.cs`](../../STS2_Things/Monsters/MycorrhizalTwin.cs)、[`ThingsMycorrhizalVanguard.cs`](../../STS2_Things/Monsters/ThingsMycorrhizalVanguard.cs)、[`ThingsMycorrhizalBulwark.cs`](../../STS2_Things/Monsters/ThingsMycorrhizalBulwark.cs)、[`ThingsReverseSalamander.cs`](../../STS2_Things/Monsters/ThingsReverseSalamander.cs)、[`ThingsHumanFaceColumn.cs`](../../STS2_Things/Monsters/ThingsHumanFaceColumn.cs) | 双生子 `66/74` HP、全招 `-1`（多段 `6/7×2`）；逆流蝾螈 `142/156` HP、`15/17, 18/21, 6/7×3, 13/15`；人面石柱单层 `26–32/30–36` HP（6 层均 `174/198`）、`Knock 12/14`（峰值预算 `36/42`）；完整保留全部格挡/镀层/力量成长与联机系数 |
| **意图图与本地化** | [`intentgraph.json`](../../STS2_Things/intentgraph.json)、[`localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | `ThingsRockSnail` 补增 `ascension >= 9 && mm.startsWith_CRAWL_2_MOVE` 末位规则并校正 `m.MaxInitialHp >= 33`；同步 `things.scale_peeler.slam_{a0,a9}`（`8+甲/9+甲`、`8+Blk/9+Blk`）及 `ThingsSanguineLeech` 保相再寄生注记与 `REINFEST_GATE` 分支标签（中英 `406/406` 键对称） |
| **回归探针（14 份）** | `SanguineLeechProbeNode.cs`（新增 `VerifyPhasePreservingNoTripleBite` 全 8 掩码验证）、`LeechMotherProbeNode.cs`、`WaterSpongeProbeNode.cs`、`SilkMothProbeNode.cs`、`GreatMothRules.cs`、`LanternFishProbeNode.cs`、`ScalePeelerProbeNode.cs`（新增 A20 石蚓双蜗 `CRAWL_2_MOVE` 断言）、`MycorrhizalTwinsProbeNode.cs`、`DepthsFleetingEcho.cs`、`DepthsColumnRules.cs`、`DepthsColumnTracks.cs`、`DepthsBalanceReview.cs`、`DepthsStrongVariety.cs`、`DepthsLeechSurrenderZIndexRegression.cs` | 完整同步全部状态机错峰、保相续接、A20 岩蜗开场倒计时、血量与伤害断言 |

### 1.3 双版本构建产物与 SHA-256 校验（隔离构建，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 门禁结果 |
| --- | --- | ---: | --- | --- |
| `v115.0` | `build/v115.0/STS2_Things.dll` | `7,844,352` | `966EF5C5D23466C68A245F4D022A2A9369F2E159FB7BA4873A8B395D85FE4C89` | `0w/0e` · Harmony `PASS (3.2.1.0)` |
| `v115.0` | `build/v115.0/STS2_Things.json` | `285` | `967CC9FED707AD212123958BC74C9F7C1FFDAE3703FE2E6968B252AFD069E8C7` | `version = 3.2.1` |
| `v115.0` | `build/v115.0/STS2_Things.pck` | `691,560,924` | `E96EC37AEFF29FC395A5129478D7083BBB97998D8FFC3219871D7BB5969F0F42` | `PCK runtime asset contract: PASS` |
| `v115.0` | `build/v115.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `87F541F9A3F4DCB8826DDCD95CAD59D65CB010B4C2F218239F1E15F1B47AFDC6` | `0w/0e` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,795,712` | `F0F95880A78982F8D11A783E15792DE1F2D28FD7BA675897E316D1B726A8AE23` | `0w/0e` · Harmony `PASS (3.2.1.0)` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `CCC14676281619EC5277AD4550C8F5456CEE28E0BBA9921E457711335450588E` | `version = 3.2.1` |
| `v111.1` | `build/v111.1/STS2_Things.pck` | `691,560,924` | `E96EC37AEFF29FC395A5129478D7083BBB97998D8FFC3219871D7BB5969F0F42` | 共用 PCK（SHA-256 完全一致） |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `6C3F881C1C134BF7083A0F873BF9EAB755906E3B8B40724E203EA28498E2EA80` | `0w/0e` |

---

## 二、设计（Design & Numeric Specs）

### 2.1 五组常规遭遇状态机错峰方案与刺点收敛

全 10 组深处常规遭遇均采用 100% 确定性循环或条件分支（零 `RandomBranchState`）。本次精准修复其中 5 组存在同步叠伤刺点的遭遇，其余 5 组（`#1 灯笼鱼×3`、`#4 丝蛾三重奏`、`#5 七彩史莱姆`、`#7 海绵灯笼鱼`、`#10 洞胃灯笼鱼`）编排本来合理、保持原节奏不变。

| # | 遭遇 | 原状态机缺陷 | 本轮修复机制 | A0 / A9 核心刺点变化（基础伤） |
| :-: | --- | --- | --- | --- |
| **#2** | **吸血血蛭 ×3** `SanguineLeechEncounter` | 旧 `REINFEST_MOVE` 插入后暂停循环并把个体相位整体推迟 `+1`，T1 清掉 `{#0}` 或 `{#1,#2}`（`2/8` 掩码）会在 T3/T4 撞出**3 只同回合齐咬**（`33/39` 基础、含血蚀 `45–69`） | **保相再寄生**：`Reinfest()` 推进 `_resumeState = NextCycleState(_resumeState)`，使再寄生**顶替**原定循环槽位而非移相；`REINFEST_GATE` 通过只读 `EffectiveResumeState` 保证预览与实机 100% 一致 | 全部 8 种清寄生掩码 × 6 回合最大同时撕咬数 **`3 → 2`**（**`0/8` 三连咬**）；清 `#1` 后 T2 变为 **1 咬(`10/12`) + 2 塞牌** |
| **#3** | **水蛭母体** `LeechMotherEncounter` | `ThingsLeechMother.cs:217` 为两只召唤血蛭分配相位 `(0, 2)`，而相位 `0 (SIP)` 与 `2 (SIP_AGAIN)` **全是攻击招**，导致唤醒后次回合（T2）**100% 触发 3 怪齐攻**（`34/40` 基础，手握 2 寄生时 `42/48`） | 后排召唤相位 `(0, 2) → (0, 3)`（`brood_front = SIP`、`brood_rear = CURL`，且不在 T2 额外塞寄生）+ 保相再寄生 | 唤醒 T2 刺点 **`34/40 → 21/25`**（`-38%`），全回合任意清寄生组合最大同时攻击数 `3 → 2` |
| **#6** | **海绵 + 2 血蛭** `SpongeLeechEncounter` | 同 `(0, 2)` 缺陷：T1 双血蛭齐咬（`22/26`）压着 2 张开局寄生；若清掉两张寄生则把双血蛭移相到 T4 与海绵 A9 自动 `SPRAY(22)` 撞车（`35/48` 基础、`43/56` 含血蚀） | 后排血蛭相位 `second.SetOpeningPhase(3)`（`SIP` + `CURL`）+ 保相再寄生 | T1 **`22/26 → 10/12`**（`-54%`），A9 T4 清寄生峰值 **`48 → 32`**（`-33%`） |
| **#8** | **丝蛾 + 2 蜗牛** `SilkSnailEncounter` | 丝蛾默认相位 `0 (WEAVE)` 起手，T1 空攻 `0`，A9 T2 与岩蜗 `CRUSH(24)` 撞出 **`38` 伤 + 2 层虚弱 + 牵丝锁手牌** | 遭遇内显式 `moth.SetOpeningPhase(2)`（`T1 FLUTTER → T2 WEAVE → T3 SWOOP`） | T1 `0 → 10`，**A9 T2 `38 → 22`**（`-42%`，且 T2 无牵丝锁手牌） |
| **#9** | **刮甲石蚓 + 2 蜗牛** `ScalePeelerEncounter` | 二层最猛爆发刺点：A9 岩蜗 `OpeningCrawls` 由 `2 → 1`，T2 `CRUSH(24)` 正面撞上石蚓 T2 `PLATED_SLAM(28+窃甲)` + 泥蜗 `2` 虚弱 = **`52+` 伤**（超原版蜂巢 T2 上限 `34` 达 `+53%`） | `ThingsRockSnail` 新增 `SetOpeningCrawls(int)`，仅在 `ThingsScalePeelerEncounter` 内显式 `rock.SetOpeningCrawls(2)`（弱池 `SnailTrioWeak` 保持 A9 `1` 爬不变）；`intentgraph.json` 补增 `ascension >= 9 && mm.startsWith_CRAWL_2_MOVE` 规则 | **A9 T2 `52+ → 27`**（`-48%`），T1 破岩蜗 `7` 盾即可如 A0 一样直接击晕 |

### 2.2 全二层各分池温和回调收敛表（对照原版 `Hive`）

| 分池 | 原版 `Hive` 均值 (`A0 / A8–A9`) | 改前 `v3.2.1` (`A0 / A8–A9`) | **本轮改后 (`A0 / A8–A9`)** | 变化与设计取向 |
| --- | --- | --- | --- | --- |
| **弱池（5 战不含回影）** | 血 `79.9 / 84.5` · DPT `17.9 / 20.2` | 血 `73.2 / 81.2` · DPT `12.9 / 16.0` | **血 `71.4 / 79.4`** · **DPT `12.0 / 15.0`** | 仅随共享走廊种自然微降（`-2.5%` HP / `-6.3%` DPT），保留洞胃/晶蜗/泥蜗不变 |
| **流逝回影（5T 生存弱战）** | — | 5T 总额 `120 / 154`（`24.0 / 30.8` DPT） | **5T 总额 `110 / 136`（`22.0 / 27.2` DPT）** | `[18..30]→[16..28]` / `[24..38]→[21..34]`（`-8.3% / -11.7%`），减轻防御/慢热卡组弱战掉血 |
| **常规池（全部 10 战）** | 血 `126.6 / 131.7` · DPT `19.6 / 22.3` | 血 `117.4 / 130.5` · DPT `18.7 / 22.6` | **血 `114.0 / 127.0`** · **DPT `17.0 / 20.3`** | **A9 均伤由 `+1.4%` 高于蜂巢收敛至 `-9.0%`（`-10.2%` 降幅）**，T1/T2/T3 全员稳落蜂巢上限 `27/34/43` 内，为致盲/寄生/牵丝/碎屑/窃甲留出合理预算 |
| **精英池（4 战全计 / 3 非石柱）** | 血 `145.0 / 161.0` · DPT `20.2 / 22.9` | 4 战血 `153.0 / 171.0` · 3 战血 `142.0 / 158.0` · DPT `16.4 / 18.9` | **4 战血 `146.0 / 163.5`** · **3 战血 `136.7 / 152.0`** · **DPT `15.4 / 17.7`** | 双生子/蝾螈/石柱血量 `-5% ~ -6.5%`、均伤 `-8% ~ -11%`；4 精英平均血量贴齐原版 `145/161`；收音水母（`136/152`, `13.3/14.7`）保持不变 |
| **Boss（3 深处 + 1 蜂巢）** | 血 `369.3 / 389.3` · DPT `20.3 / 23.3` | 4 本体均 `294.5 / 319.5`（Dread `335`） | **保持不变** | `2026-12-06` 已整体削减 `-7%` 血量、`-10.5%` 恐惧血量与 `-8%~-13%` 伤害，现已明显低于原版蜂巢 Boss 原始均值 |

---

## 三、衍生物与验证（Derivatives & Verification）

### 3.1 静态审计、本地化核验与 PCK 内容校验

| 检查项 | 结果 | 详情 |
| --- | --- | --- |
| `sts2_localization_audit`（`zhs ↔ eng` `intentgraph.json`） | **PASS** | 双向 **`406` 键，`0` 缺失，`0` 多余，`0` 问题** |
| `python scripts/verify_project.py` | **PASS** | `STS2_Things source audit: PASS`（退出码 `0`） |
| `verify_fmod.py`（由 `build.ps1` 双版自动执行） | **PASS** | `STS2_Things FMOD audit: PASS` |
| `STS2_Things.pck` 字节解包内容校验 | **PASS** | 全部 8 项新规则与中英注记（`ascension >= 9 && mm.startsWith_CRAWL_2_MOVE`、`8+甲`/`9+甲`/`8+Blk`/`9+Blk`、`消耗后顶替下招再寄生`、`Exhaust replaces next move with Reinfest`、`按节拍续接循环`）均确认写入 `build/{v115.0,v111.1}/STS2_Things.pck` |
| `build.ps1 -TargetVersion v115.0` & `-TargetVersion v111.1 -ReusePck` | **PASS** | 双版主 DLL + `BaseLibBridge` 全 **`0` 警告 `0` 错误**；PCK 路径契约 / `Merchant bargain` / `SavedProperty (48 types)` / `HarmonyTargetProbe (3.2.1.0)` 全绿 |

### 3.2 双版本全量二层原生 Godot 探针回归（11 套件 × 2 版本 = 22 次运行）

> 合计 **`21 / 22` 全套件 `0B stderr` 全绿通过（`21,739` 项断言 `PASS`）**，另加 `v115.0 / Depths_LeechSurrender` 内全部 **10/10 项水蛭/投降行为回归 `PASS`**（唯一失败为与本轮无关的 `v115.0` `NCreature` 离屏挂件测试项，同套件在 `v111.1` 为 `101/101 PASS, 0B stderr`）。

| # | 探针套件 | `v115.0` 结果 | `v111.1` 结果 | 关键验证覆盖 |
| :-: | --- | --- | --- | --- |
| 1 | `SanguineLeechProbe` | **PASS · 1,303** (`0B`) | **PASS · 1,303** (`0B`) | **全 8 掩码 6T `0%` 三连咬**、清 `#1` T2 `1咬+2塞牌`、保相续接、谓词纯度、`34–38/38–42` HP、`10/12` 伤害 |
| 2 | `LeechMotherProbe` | **PASS · 125** (`0B`) | **PASS · 125** (`0B`) | 唤子 `(0,3)` 错峰（`SIP_MOVE / CURL_MOVE`）、`62/68` HP、`11/13 & 15/17`、1–4P 沉眠/唤醒/眩晕 |
| 3 | `WaterSpongeProbe` | **PASS · 278** (`0B`) | **PASS · 278** (`0B`) | 海绵血蛭 `(0,3)` 错峰、全 4 相位保相再寄生 + 眩晕 3 连再寄生 + 连续清牌、`38–42/42–46` HP、`12/14 & 16/20`、易伤喷淋 `24` |
| 4 | `SilkMothProbe` | **PASS · 236** (`0B`) | **PASS · 236** (`0B`) | 丝蛾双蜗 `FLUTTER → WEAVE → SWOOP`（相位 `2`）、小蛾 `33–37/37–41`、大蛾 `46–52/52–58`、`Swoop 10/12` |
| 5 | `LanternFishProbe` | **PASS · 78** (`0B`) | **PASS · 78** (`0B`) | `34–38/38–42` HP、`Bite 13/15`、`Tail 5×2 / 4×3`、致盲与多人抽牌 |
| 6 | `ScalePeelerProbe` | **PASS · 55** (`0B`) | **PASS · 55** (`0B`) | **A20 `ScalePeelerEncounter` 岩蜗 `CRAWL_2_MOVE` 错峰**、`58–62/64–68` HP、`Chisel 10/12`、`Slam 8/9+甲`、`Scrape 4/5×2`、1/2/4P |
| 7 | `MycorrhizalTwinsProbe` | **PASS · 107** (`0B`) | **PASS · 107** (`0B`) | `66/74` HP、双生回调后全招与萎蔫 `11` 伤、换血回复、4P 镀层 `9/14` |
| 8 | `Depths_ColumnRules` | **PASS · 191** (`0B`) | **PASS · 191** (`0B`) | 单层 `26–32/30–36` HP、`Knock 12/14`、完整态 `10–22/12–26`、对齐峰值 `36/42` |
| 9 | `Depths_Balance` | **PASS · 8,329** (`0B`) | **PASS · 8,329** (`0B`) | 全二层 8T 轨迹、逆流蝾螈 `142/156` HP、弱池 `SnailTrioWeak` A20 保持 `CRAWL_1_MOVE`、洞胃与收音水母零回归 |
| 10 | `Depths_Echo` | **PASS · 117** (`0B`) | **PASS · 117** (`0B`) | 流逝回影 5T `[16,19,22,25,28]` / `[21,24,27,30,34]`、间接伤害/灾厄/势不可挡递归保护 |
| 11 | `Depths_LeechSurrender` | **10/10 水蛭/投降 PASS** *(1 项既有 `v115.0` `NCreature` Z-index 挂件失败)* | **PASS · 101** (`0B`) | `SanguineLeech` 投降/眩晕 + 保相再寄生跨回合续接全绿（`v115.0` 仅既有 `BossStateDisplayLayerPatch` 离屏 `Godot.Control → NCreature` 强转失败，与本轮改动无关） |

### 3.3 中间脚本与诚实验证边界

- 中间脚本（位于会话 `scratch/`）：`sim_depths_choreography.py`、`sim_depths_act2_soften.py`、`render_depths_choreography_soften_20261211.py`、`run_depths_probes_20261211.ps1`。
- **未执行范围**：未进行 Steam 完整客户端实机试玩、真实网络联机验证、统一包（`build/unified/`）重打包及三端发布；`Depths_LeechSurrender` 中 `BossStateDisplayLayerPatch` 的 `v115.0` `NCreature` 离屏挂件强转属 `v115.0` 探针环境既有差异（`v111.1` 同用例 `101/101 PASS`）。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮改动仅涵盖**怪物状态机相位与再寄生保相逻辑、数值参数回调、`intentgraph.json` 规则及探针断言**，未修改任何立绘贴图、Spine 骨骼、Shader、粒子 VFX 或动画时序，因此不另行录制新的循环动效 `.gif`；各怪物动画基线继续沿用既有交付归档。
