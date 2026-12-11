# 涅奥遗物「黄符」与「白旗」机制调整交付（2026-12-10）

- **日期**：2026-12-10
- **版本基线**：`STS2_Things v3.1.1`（`HEAD = 085efb58`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建、共用 PCK 重导与全量原生探针验收
- **需求与用户锁定两项拍板（`A1 + A2`）**：
  - **黄符（`ThingsCurseRemover`）**：彻底移除拾起时扣除 `11` 点生命的负面效果与 `HpLossVar(11m)`，改回与原版计次被动涅奥遗物（如 `WingedBoots`）一致的 `HasUponPickupEffect = false`，并**从 `Neow.CurseOptions`（第 3 槽代价池）迁入 `Neow.PositiveOptions`（第 1/2 槽纯正面祝福池）**，完整保留「前 2 张获得的诅咒自动附魔『消散』」机制与既有开关配置键 `NeowRelicCurseRemoverEnabled`；同池「断袖（`ThingsMagicGlove`）」的 9 点扣最大生命保持不动。
  - **白旗（`ThingsWhiteFlag`）**：维持在 `Neow.CurseOptions` 与 `HasUponPickupEffect = true`，拾起时加入牌组的《羞耻（`Shame`）》附加原版关键词 **`永恒（CardKeyword.Eternal）`**（不可移出牌组，`IsRemovable == false`），直接复用既有 `EternalCardKeywordPersistencePatch`（`ThingsEternalKeyword`）保障存读档与多人联机序列化不丢词条；同步升级悬停提示 `ExtraHoverTips` 展示带有「永恒」词条的《羞耻》预览卡面及「永恒」关键词说明，并同步中英双语文本。
- **交付边界**：纯遗物逻辑、涅奥池补丁、双语文本与探针回归改动（零 `#if`、零贴图/Spine/着色器/音频改动；已重导共用 PCK 打包更新后的双语 `relics.json`）；严格未触碰工作区内无关并发文件（如 `ThingsFoghornSignalman*`）；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 修改文件索引（共 7 份代码/本地化/探针文件 + 2 份文档）

| 文件 | 修改摘要 |
| --- | --- |
| [`STS2_Things/Relics/ThingsCurseRemover.cs`](../../STS2_Things/Relics/ThingsCurseRemover.cs) | 移除 `HasUponPickupEffect => true`、`new HpLossVar(11m)`、`AfterObtained()` 扣 11 生命逻辑及未用 `using`；保留 `CardsVar(2)` 计次与 `AfterCardChangedPiles` 前 2 张诅咒附魔 `ThingsDisperse` |
| [`STS2_Things/Relics/ThingsWhiteFlag.cs`](../../STS2_Things/Relics/ThingsWhiteFlag.cs) | `AfterObtained()` 对创建的 `Shame` 调用 `shame.AddKeyword(CardKeyword.Eternal)`；新增 `CreateEternalShamePreview()` 与 `IHoverTip.RemoveDupes(...)` 让悬停白旗直接展示带「永恒」的《羞耻》卡面及「永恒」关键词提示 |
| [`STS2_Things/Hooks/NeowCurseOptionsPatch.cs`](../../STS2_Things/Hooks/NeowCurseOptionsPatch.cs) | 将 `ThingsCurseRemover` 从 `NeowCurseOptionsPatch` 移出，同文件新增 `NeowPositiveOptionsPatch` 挂载至 `Neow.PositiveOptions`（`v0.111.1` / `v0.114.0` 签名一致，零 `#if`）；保留 `ThingsWhiteFlag`、`ThingsMagicGlove` 及 `PRECARIOUS_SHEARS` 冲突规则在 `Neow.CurseOptions` |
| [`STS2_Things/localization/zhs/relics.json`](../../STS2_Things/localization/zhs/relics.json) | 同步 `THINGS_CURSE_REMOVER.{description,eventDescription}`（去掉拾起失去生命句）与 `THINGS_WHITE_FLAG.{description,eventDescription}`（补齐 `带有[gold]永恒[/gold]的[red]羞耻[/red]`，对齐 `THINGS_CRACKED_BRAZIER` 术语风格） |
| [`STS2_Things/localization/eng/relics.json`](../../STS2_Things/localization/eng/relics.json) | 1:1 同步英文 `THINGS_CURSE_REMOVER` 与 `THINGS_WHITE_FLAG` 的 `description` 与 `eventDescription`（`[gold]Eternal[/gold] [red]Shame[/red]`） |
| [`tools/ThingsConfigProbe/NeowOptionRegression.cs`](../../tools/ThingsConfigProbe/NeowOptionRegression.cs) | 新增涅奥 `PositiveOptions` / `CurseOptions` 分池断言、`ThingsCurseRemover` 实机 `RelicCmd.Obtain` 零扣血/零扣血上限且精准附魔前 2 张非虚无诅咒（第 3 张 `Doubt` 不附魔）、`ThingsWhiteFlag` 实机赋予永恒《羞耻》（`!IsRemovable`）+ `ToSerializable → FromSerializable` 持久化往返 + 中英双语 SmartFormat 渲染与悬停提示断言（总计 `49` 组用例） |
| [`tools/DepthsProbe/DepthsLocalizationSweep.cs`](../../tools/DepthsProbe/DepthsLocalizationSweep.cs) | 同步 `ThingsCurseRemover.HasUponPickupEffect == false` 断言，并新增 `ThingsWhiteFlag` 悬停提示包含 `ThingsSurrender`、带 `CardKeyword.Eternal` 的 `Shame` 及 `ETERNAL` 关键词断言 |

### 1.2 双版本隔离构建产物与 SHA-256 校验（已重导共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,815,168` | `F1AF6D662C45A3A08C480F1F2BA2C240D4D296284364ADAF9425187E5FB84EB8` | `2026-12-10 17:24:43` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `5A517304A5F6196077325739608CB30057419CED75286C957A20F12D4D69BEEA` | `2026-12-10 09:35:19` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(重导共用)* | `689,547,348` | `3454BF60491E0319B8E41498B393C368BCF7CA5E0D981508CA6C545ED425019D` | `2026-12-10 17:25:40` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `CA7980285992A9AC79671D94B0F57607F418D8258D4B6279914B2BB3E9285B56` | `2026-12-10 17:24:45` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,766,528` | `5E1AB611E0E07A2395FC15CCA9AFDD8002F40AB0DD5C1142C090738670CA7621` | `2026-12-10 17:25:00` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `D77A5A4059CC7A6804983B327BFA1A801C07D308C379D91BE68CEBEF39ED2187` | `2026-12-10 09:35:19` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(重导共用)* | `689,547,348` | `3454BF60491E0319B8E41498B393C368BCF7CA5E0D981508CA6C545ED425019D` | `2026-12-10 17:25:40` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `BFC1B2F5CB4DE468F8B6ADFBEF8921069F468D7F70BE216ABA6A85DF34FF9566` | `2026-12-10 17:25:02` |

---

## 二、设计（Design & Before/After）

| 遗物 | 变更维度 | 改前 (`v3.1.1`) | 改后 (`2026-12-10`) |
| --- | --- | --- | --- |
| **黄符** (`ThingsCurseRemover`) | 拾起代价 | 失去 `11` 点生命（`HasUponPickupEffect = true`） | **零扣血 / 零扣最大生命**（`HasUponPickupEffect = false`，对齐 `WingedBoots`） |
| **黄符** (`ThingsCurseRemover`) | 涅奥槽位 | `Neow.CurseOptions`（第 3 槽代价池） | **`Neow.PositiveOptions`（第 1/2 槽纯正面池）** |
| **黄符** (`ThingsCurseRemover`) | 核心效果 & 文本 | 拾起时失去 11 生命；前 2 张诅咒附魔消散 | **你获得的前 `2` 张诅咒将被附魔：消散。** |
| **白旗** (`ThingsWhiteFlag`) | 赋予《羞耻》 | 普通可移除《羞耻》（`IsRemovable == true`） | **带有 `CardKeyword.Eternal`（永恒）的《羞耻》（`IsRemovable == false`），跨存读档与联机自动持久化** |
| **白旗** (`ThingsWhiteFlag`) | 悬停预览 & 文本 | 预览普通《羞耻》；`将 1 张诈降和 1 张羞耻加入你的牌组。` | **预览带「永恒」的《羞耻》+ 永恒关键词说明；`将 1 张诈降和 1 张带有永恒的羞耻加入你的牌组。`** |

- **交互兼容性确认**：若玩家同时持有「黄符」并拾取「白旗」，带 `CardKeyword.Eternal` 的《羞耻》仍可被 `ThingsDisperse` 正常附魔（成为同时具备「永恒 + 虚无」的诅咒，行为与原版 `AscendersBane` 一致）。

---

## 三、衍生物（Verification & Evidence）

| 验证项 | `v114.0` | `v111.1` | 实证结果 |
| --- | :-: | :-: | --- |
| `sts2_localization_audit` (`relics.json`) | **PASS** | — | `127` 键 `0` missing / `0` extra / `0` issues（`valid: true`） |
| `verify_project.py` & `--pck` | **PASS** | — | `STS2_Things source audit: PASS` |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误，零 `#if` |
| `HarmonyTargetProbe` + `SavedProperty` + `Merchant` | **PASS (`3.1.1.0`)** | **PASS (`3.1.1.0`)** | `SavedProperty cache: PASS (48 types)`；覆盖新增 `NeowPositiveOptionsPatch` 目标验证 |
| Godot 4.5.1 共用 PCK 导出 & `verify_pck.gd` | **PASS (`0 errors`)** | *(共用)* | `STS2_Things PCK runtime asset contract: PASS` |
| `ThingsConfigProbe --neow-only` | **PASS (`49` cases, `err=0B`)** | **PASS (`49` cases, `err=0B`)** | 验证 `PositiveOptions`/`CurseOptions` 分池、8 开关×1P/4P、黄符零扣血+前 2 张诅咒消散、白旗永恒《羞耻》+序列化往返+中英双语 SmartFormat；实载确认 `v3.1.1 (v114.0)/(v111.1)` |
| `ThingsModelIdProbe` | **PASS (`err=0B`)** | **PASS (`err=0B`)** | 全部模型 ID 与 `EventRelicPool` 契约全绿 |

- **诚实验证边界**：
  1. 独立试跑 `DepthsProbe --loc-sweep-only` 时，探针在既有无关用例 `DepthsLocalizationSweep.cs:62`（`Soulfysh Disease+ must cost 1 Energy`）提前中断（未触达 L157）；已将该处断言同步至 `DepthsLocalizationSweep.cs`，并将黄符/白旗完整中英双语 SmartFormat 与悬停提示回归直接内置于双版本全绿的 `ThingsConfigProbe --neow-only` 中实测通过。
  2. 未运行带图形界面的实机开局交互测试；未改动版本号（`3.1.1`），未重打 `build/unified/`，未安装至 Steam `mods/` 或发布至外部平台。

---

## 四、动效 GIF 说明

本轮为**纯遗物机制、涅奥槽位补丁与双语文本调整**（未改动任何贴图、Spine 骨骼、动画片段、着色器或粒子 VFX），按仓库交付规范无需录制 `.gif`。
