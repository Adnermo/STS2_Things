# 「诈降」改 1 费、「发条机械雀」三阶营火强化与「未冷的星坯」随机铸星交付（2026-12-10）

- **日期**：2026-12-10
- **版本基线**：`STS2_Things v3.1.1`（`HEAD = 085efb58`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建、共用 PCK 重导与全量原生探针验收
- **需求与用户锁定设计（`A1 + A2 + A3`）**：
  1. **诈降（`ThingsSurrender`）**：基础与强化费用均改为 **`1` 费**（`OnUpgrade()` 保持仅添加 `CardKeyword.Retain` 保留、不减费；回血 `3` 与改意图施 `1` 虚弱不动）。
  2. **发条机械雀（`ThingsClockworkFinch`）**：采用 **双遗物三阶混编**（零新美术资产、零废弃 `ModelId`、100% 兼容 `v3.1.1` 旧存档），拆分为 3 次营火分阶段解锁：
     - **第 1 次营火（上弦：任务牌 → `发条机械雀` 1 阶）**：回合结束随机对敌造成 **`8`** 点无属性伤害（**`0` 格挡**，计数器标 `1`）；
     - **第 2 次营火（强化：`发条机械雀` 原地升 2 阶）**：`[SavedProperty] UpgradeStage` `1 → 2`（计数器标 `2`），回合结束随机造成 **`8`** 点伤害 + 获得 **`6`** 点格挡，营火按钮动态提示下阶强化与超频；
     - **第 3 次营火（超频：`RelicCmd.Replace` 进化为发光【超频机械雀】满阶）**：回合结束随机造成 **`12`** 点伤害 + 获得 **`8`** 点格挡 + **每场战斗第 1 回合额外抽 `1` 张牌**，营火强化按钮自动隐藏。
  3. **未冷的星坯（`ThingsStarBlank` / `ThingsForgeStarBlankRestSiteOption`）**：移除营火「铸星」的三选一弹窗，改为使用双版本一致的玩家独立随机流 **`Owner.PlayerRng.Rewards`** 从三件星坯遗物（`星铸之刃` / `星铸之盾` / `星铸之镜`）中随机抽取 1 件（优先抽取未拥有项，全拥有时安全回退全池；并发点击顺序无关，多人联机 0 不同步）；保留任务牌与事件选项的三件遗物悬停预览，并同步中英双语文本与联机远端闪光表现。
- **交付边界**：零 `#if` 条件编译、零贴图/Spine/着色器/音频源改动（已重导共用 PCK 打包更新后的 8 份双语 JSON）；严格未触碰工作区内无关并发文件（如 `ThingsFoghornSignalman*`）；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 修改文件索引（共 15 份源码/本地化/探针文件 + 2 份文档）

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **诈降本体（1 份）** | [`STS2_Things/Cards/ThingsSurrender.cs`](../../STS2_Things/Cards/ThingsSurrender.cs) | 构造函数基础费用 `0 → 1`；`OnUpgrade()` 保持仅添加 `CardKeyword.Retain`，强化后维持 `1` 费 |
| **发条机械雀三阶（2 份）** | [`STS2_Things/Relics/ThingsClockworkFinch.cs`](../../STS2_Things/Relics/ThingsClockworkFinch.cs)、[`STS2_Things/RestSite/ThingsOverclockFinchRestSiteOption.cs`](../../STS2_Things/RestSite/ThingsOverclockFinchRestSiteOption.cs) | `EndTurnDamage = 8`、`EndTurnBlock = 6`、`StageAttack = 1`、`StageDefense = 2`；新增 `[SavedProperty] UpgradeStage`（默认 `1`，兼容旧档 `Props == null`）、`ShowCounter => true`、`DisplayAmount => UpgradeStage`、`LocalizedStringVar("Terms", ...)` 动态切分 1/2 阶描述、`BeforeSideTurnEnd` 仅 2 阶起给格挡；`ThingsOverclockFinchRestSiteOption` 覆写 `Description` 区分 1→2 阶（加防）与 2→3 阶（超频），1→2 原地升阶并 `Flash()`，2→3 `RelicCmd.Replace` 进化为 `ThingsClockworkFinchOverclocked`，并补全 `DoRemotePostSelectVfx()` 联机闪光 |
| **星胚随机铸星（1 份）** | [`STS2_Things/RestSite/ThingsForgeStarBlankRestSiteOption.cs`](../../STS2_Things/RestSite/ThingsForgeStarBlankRestSiteOption.cs) | 移除 `RelicSelectCmd.FromChooseARelicScreen` 三选一弹窗，改用每名玩家独立流 `Owner.PlayerRng.Rewards.NextItem(pool)` 随机抽取 1 件星坯遗物（优先过滤已拥有、全拥有回退全池，维持「先发遗物后删任务牌」防崩溃顺序），并补全 `DoRemotePostSelectVfx()` 联机闪光 |
| **双语本地化（8 份）** | `STS2_Things/localization/{zhs,eng}/` 下 [`events.json`](../../STS2_Things/localization/zhs/events.json)、[`cards.json`](../../STS2_Things/localization/zhs/cards.json)、[`relics.json`](../../STS2_Things/localization/zhs/relics.json)、[`rest_site_ui.json`](../../STS2_Things/localization/zhs/rest_site_ui.json) | 同步星坯事件/任务牌/铸星选项的「随机获得 3 件星坯遗物之一」表述；同步发条机械雀事件/任务牌/上弦/超频分阶段描述，并新增 `THINGS_CLOCKWORK_FINCH.{stage1Terms,stage2Terms}` 与 `OPTION_THINGS_OVERCLOCK_FINCH.descriptionStage2` |
| **原生回归探针（3 份）** | [`tools/JourneyEventsProbe/DepthsProbeNode.cs`](../../tools/JourneyEventsProbe/DepthsProbeNode.cs)、[`tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs`](../../tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs)、[`tools/ThingsConfigProbe/NeowOptionRegression.cs`](../../tools/ThingsConfigProbe/NeowOptionRegression.cs) | `JourneyEventsProbe` 新增星胚随机 `OnSelect()`/同种确定性/三件全覆盖/去重与全拥有回退/2P 并发顺序无关断言 + 机械雀三阶全链路（8/0 → 8/6 + 序列化往返 & 旧档回退 → 超频 12/8/+1 抽）与双语动态描述断言（`+83` 断言至 `4,288`）；`VakuuRemnantProbe` 同步 4 处 1 费《诈降》能量前置与文案；`NeowOptionRegression` 新增《诈降》基础 `1` 费与强化 `1` 费+保留断言 |

### 1.2 双版本隔离构建产物与 SHA-256 校验（已重导共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,819,776` | `0D745A587C4A5F8AA409BF369FAF8A08E39A536B945E0DD40F01B61B7287F43C` | `2026-12-10 20:14:26` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `5A517304A5F6196077325739608CB30057419CED75286C957A20F12D4D69BEEA` | `2026-12-10 09:35:19` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(重导共用)* | `689,548,692` | `9314BE306B8CFCA13335A95C997EC740BE881AA9770887CC9E0D39FF86410674` | `2026-12-10 20:15:11` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `CA7980285992A9AC79671D94B0F57607F418D8258D4B6279914B2BB3E9285B56` | `2026-12-10 20:14:28` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,771,648` | `10669D7DA51AF0B8E3A35A362850EFCD2E6F5580EC1D23ED3C03B6CFFD71A906` | `2026-12-10 20:14:45` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `D77A5A4059CC7A6804983B327BFA1A801C07D308C379D91BE68CEBEF39ED2187` | `2026-12-10 09:35:19` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(重导共用)* | `689,548,692` | `9314BE306B8CFCA13335A95C997EC740BE881AA9770887CC9E0D39FF86410674` | `2026-12-10 20:15:11` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `BFC1B2F5CB4DE468F8B6ADFBEF8921069F468D7F70BE216ABA6A85DF34FF9566` | `2026-12-10 20:14:46` |

---

## 二、设计（Design & Before/After）

| 条目 | 改前 (`v3.1.1`) | 改后 (`2026-12-10`) | 联机 / 存档合同 |
| --- | --- | --- | --- |
| **诈降** (`ThingsSurrender`) | `0` 费消耗（强化：`0` 费 + 保留） | **`1` 费消耗（强化：`1` 费 + 保留）** | 零协议变动 |
| **发条机械雀 · 第 1 次营火** | 任务牌 → `发条机械雀`（`6` 伤 + `4` 挡） | 任务牌 → **`发条机械雀` 1 阶（计数器 `1`，回合末 `8` 伤、`0` 挡）** | 旧档 `Props=null` 自动回退 1 阶 |
| **发条机械雀 · 第 2 次营火** | `发条机械雀` → `超频机械雀`（`12` 伤 + `8` 挡 + T1 `+1` 抽） | **`发条机械雀` 原地升 2 阶（计数器 `2`，回合末 `8` 伤 + `6` 挡）** | `[SavedProperty] UpgradeStage` 经 `ModelIdSerializationCache` 同步 |
| **发条机械雀 · 第 3 次营火** | *(无)* | **`RelicCmd.Replace` → 发光【超频机械雀】（`12` 伤 + `8` 挡 + T1 `+1` 抽，按钮隐藏）** | 复用既有双图标，实时换图、零废弃 ID |
| **未冷的星坯 · 营火铸星** | 弹窗 3 选 1（刃 / 盾 / 镜） | **玩家独立随机流 `Owner.PlayerRng.Rewards` 随机 3 抽 1（优先未拥有项）** | 多人并发点击顺序无关，零校验和漂移 |

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计与双版本构建门禁

| 检查项 | `v114.0` | `v111.1` | 详情 |
| --- | :-: | :-: | --- |
| `sts2_localization_audit` | **PASS** | — | `cards.json`（`126` 键 `0` 错）、`relics.json`（`129` 键 `0` 错）、`rest_site_ui.json`（`9` 键 `0` 错）、`events.json`（`2,008` 键 `0` 缺键/多键，唯一提示为既有空分隔符） |
| `verify_project.py` & `--pck` | **PASS** | — | `STS2_Things source audit: PASS` |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误，零 `#if` 增量 |
| `HarmonyTargetProbe` + `SavedProperty` | **PASS (`3.1.1.0`)** | **PASS (`3.1.1.0`)** | `SavedProperty cache: PASS (48 types)`（含 `ThingsClockworkFinch.UpgradeStage` 序列化与 NetId 校验） |
| Godot 4.5.1 共用 PCK & `verify_pck.gd` | **PASS (`0 errors`)** | *(共用)* | `STS2_Things PCK runtime asset contract: PASS` |

### 3.2 双版本原生 Godot 探针全量验收（`8 / 8` 一次全绿 · 全部 `0B` stderr）

| 探针套件 | `v114.0` | `v111.1` | 覆盖重点 |
| --- | :-: | :-: | --- |
| `JourneyEvents` | **PASS (`4,288` assertions, `err=0B`)** | **PASS (`4,288` assertions, `err=0B`)** | 星胚随机铸星/确定性/3 件全覆盖/去重回退/2P 顺序无关 + 机械雀 3 阶全链路/旧档回退/序列化往返/双语描述；实载确认 `v3.1.1 (v114.0)/(v111.1)` |
| `VakuuRemnant` | **PASS (`1,197` assertions, `err=0B`)** | **PASS (`1,196` assertions, `err=0B`)** | 覆盖全部 8 组 1 费《诈降》实战边界与 27 组瓦库余孽套件 |
| `ThingsConfigNeow` (`--neow-only`) | **PASS (`49` cases, `err=0B`)** | **PASS (`49` cases, `err=0B`)** | 含《诈降》基础 `1` 费与强化 `1` 费+保留断言、白旗永恒羞耻、黄符正面池 |
| `ThingsModelId` | **PASS (`err=0B`)** | **PASS (`err=0B`)** | 含 `ThingsClockworkFinch` `MutableClone()` 隔离与全 `ModelId` 契约 |

- **合计**：**`8 / 8` 原生探针一次全绿且全为 `0B` stderr**（显式断言 **`10,969` 项** + `98` 组涅奥用例 + `2` 组完整模型命名空间套件）。
- **诚实验证边界**：全部测试在无头原生 Godot 4.5.1 环境下完成；未运行图形界面实机营火交互与实网双人局；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或发布至外部平台。

---

## 四、动效 GIF 说明

本轮为**纯卡牌费用、遗物三阶机制、营火随机抽取与双语文本调整**（复用现有两套发条机械雀遗物图标与三件星坯遗物图标，未改动任何贴图、Spine 骨骼、着色器或新粒子 VFX），按仓库交付规范无需录制 `.gif`。
