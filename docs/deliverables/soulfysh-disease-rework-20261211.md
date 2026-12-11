# 静默猎手稀有技能牌《异鱼症》数值与消耗机制调整交付报告

- **日期**：2026-12-11
- **适用版本**：`STS2_Things v3.1.1`（未改动模组版本号、未写入 `dist/`、未安装至 Steam `mods/STS2_Things`、未推送远端）
- **版本兼容性**：零 Harmony 改动、零 `#if` 条件编译，`v0.114.0` 与 `v0.111.1` 双版本共用同一份源码与 `STS2_Things.pck`

---

## 一、成品实机 4 态预览（Finished Artifacts）

![异鱼症中英文基础与升级态实机 NCard 四联预览](../previews/soulfysh_disease_rework_ingame_sheet.png)

> 本轮调整不涉及原画重绘、骨骼动画或自定义着色器，沿用既有卡面 `images/packed/card_portraits/silent/things_soulfysh_disease.png`，无新增循环 `.gif`；四态原生 `NCard` 排版已离屏实渲复核无溢出。

---

## 二、改动前后规格对照（Design & Specs）

| 属性 | 调整前 | 调整后 |
| --- | --- | --- |
| 模型 ID / 所属池 | `CARD.THINGS_SOULFYSH_DISEASE` / `SilentCardPool` | 不变（静默猎手稀有技能牌） |
| 费用 | 基础 `2` 费 → 升级 `1` 费 | 基础 **`3` 费** → 升级保持 **`3` 费** |
| 关键词 | 基础 `[Sly]` → 升级 `[Sly]` | 基础 **`[Sly, Exhaust]`** → 升级 **`RemoveKeyword(CardKeyword.Exhaust)`**（仅保留 `Sly`、可重复触发） |
| 副作用《呼唤》 | `1` 张（硬编码单卡添加） | **`2` 张**（`new CardsVar(2)` + `CardPileCmd.AddGeneratedCardsToCombat` 批量加入手牌） |
| 无实体层数 | `1` 层 `IntangiblePower` | 不变（`1` 层 `IntangiblePower`） |
| 中文文案 | `获得{IntangiblePower:diff()}层[gold]无实体[/gold]。\n将1张[gold]呼唤[/gold]加入你的[gold]手牌[/gold]。` | `获得{IntangiblePower:diff()}层[gold]无实体[/gold]。\n将{Cards:diff()}张[gold]呼唤[/gold]加入你的[gold]手牌[/gold]。`（`奇巧。`/`消耗。` 由引擎自动渲染） |
| 英文文案 | `Gain {IntangiblePower:diff()} [gold]Intangible[/gold].\nAdd a [gold]Beckon[/gold] into your [gold]Hand[/gold].` | `Gain {IntangiblePower:diff()} [gold]Intangible[/gold].\nAdd {Cards:diff()} [gold]{Cards:plural:Beckon|Beckons}[/gold] into your [gold]Hand[/gold].` |

### 代码与测试改动清单（Derivatives & Code Scope）

| 模块 | 文件路径 | 说明 |
| --- | --- | --- |
| 卡牌模型 | `STS2_Things/Cards/ThingsSoulfyshDisease.cs` | 改为 `3` 费、`[CardKeyword.Sly, CardKeyword.Exhaust]`、`new CardsVar(2)` 批量加入 2 张 `Beckon`，`OnUpgrade()` 改为仅 `RemoveKeyword(CardKeyword.Exhaust)` |
| 中英本地化 | `STS2_Things/localization/{zhs,eng}/cards.json` | 更新《异鱼症 / Soulfysh Disease》动态张数与英文复数格式（`{Cards:plural:Beckon|Beckons}`） |
| 静态契约与探针 | `scripts/verify_project.py`<br>`tools/DepthsProbe/DepthsReuseRegression.cs`<br>`tools/DepthsProbe/DepthsLocalizationSweep.cs`<br>`tools/DepthsProbe/DepthsProbeNode.cs` | 补齐 `ThingsSoulfyshDisease.cs` 源码契约，扩展 `DepthsReuseRegression` 覆盖基础态正常打出与奇巧弃牌均消耗且塞 2 张《呼唤》、升级态保 3 费去消耗后正常与奇巧均可重复入弃牌堆，并新增 `--render-soulfysh-disease` 四态原生渲染入口 |

---

## 三、双版本构建与原生探针验证

| 验证项 | 目标版本 | 结果 |
| --- | --- | --- |
| 静态源码与本地化契约（`scripts/verify_project.py`） | 全仓 | **PASS** |
| Release 构建与 PCK 打包（`scripts/build.ps1 -TargetVersion v114.0`） | `v114.0` | **0 警告 / 0 错误**，`verify_pck.gd PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| Release 构建复用 PCK（`scripts/build.ps1 -TargetVersion v111.1 -ReusePck`） | `v111.1` | **0 警告 / 0 错误**，`Merchant bargain presence: PASS`，`SavedProperty (48 types) PASS`，`Harmony target probe: PASS (3.1.1.0)` |
| 机制与奇巧／消耗回归（`DepthsProbe --reuse-only`） | `v114.0` | **PASS（53 assertions）**（基础 3 费奇巧+消耗正常打与奇巧弃牌均塞 2 张普通《呼唤》并进消耗堆；升级保 3 费去消耗，正常打与奇巧弃牌均塞 2 张《呼唤》并回弃牌堆可复用） |
| 实机 4 态原生 `NCard` 渲染（`DepthsProbe --render-soulfysh-disease`） | `v114.0` | **PASS（12 assertions）**，中英文基础／升级态排版无溢出、无截断 |

### 产物校验（`build/`）

| 版本 | 文件 | 大小 | SHA256 |
| --- | --- | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,841,280` bytes | `E0E7F24CAD836FE2604F8BAF77A88F3CBC6E5669036198713997DCC0EF3C39E9` |
| `v114.0` & `v111.1` | `STS2_Things.pck`（共用） | `691,559,420` bytes | `F775EEB78E9E67C10DDEFC13AB2D7832CB9037CA414A137D240BF8B156D3FFC9` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,793,152` bytes | `0DEACC87C4273B19F86E9488AEFDED0190ED63ACF90BFDA602B2D66AA0D359D2` |
