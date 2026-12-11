# 第三幕精英「我（瓦库之余孽）」LITE 温和微削交付（2026-12-11）

- **日期**：2026-12-11
- **版本基线**：`STS2_Things v3.1.1`（`HEAD = 085efb58`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建、共用 PCK 重导与全量原生探针验收
- **需求与用户锁定方案（LITE 温和微削 + 保持 2 攻配额）**：在不削弱方案 1A（先控鬼手 → 再打真实牌组、3 费 5 抽、36 张完整指令牌库、28 个独立 `CardModel` 与多人爪/壁/魔势能）核心博弈的前提下，将整体压力温和回调约 **`-10% ~ -15%`**，并将此前高过全部原版荣耀精英的隐性等效耐久拉回原版区间：
  1. **基础血量微降**：单人裸血 `280 / A8 300 →` **`260 / A8 280`**（`-7.1% / -6.7%`；2P `624/672`、3P `939/1,002`、4P **`1,248/1,344`**，贴合原版荣耀 4P 均值 `1,296/1,389`）。
  2. **本能反扑底线回调（保持 `2` 攻配额不变）**：漏攻惩罚 `10 / A9 12 →` **`8 / A9 10`**（开场预览上限 `20/24 → 16/20`，4P A0 精准 `2×4=8` 消除此前 `10/4→3` 的 `+20%` 取整溢价）；剩费惩罚 `6 / A9 7 →` **`5 / A9 6`**。
  3. **7 张不消耗格挡 / 愈合微降（约 `-14%`）**：`护身打击` 挡 `12/14→10/12`、`牌墙 12/14→10/12`、`残影盾 10/12→9/11`、`铁壁 22/26→18/22`、`护身符 8/10→7/9`、`死守 20/24→17/20`、`愈合 22/26→18/22`。
  4. **《震慑打击 ×3》减堵手**：塞入真实抽牌堆的眩晕数 **`2 → 1`**（伤害 `9/11` 不动），单人状态牌税直降 `-23% ~ -28%`。
  5. **2 费重攻削毛刺**：`护身打击` 伤 `15/18 → 14/16`、`猛拍 22/26 → 20/24`（保留 `挥抓 10/12`、`飞牌 6/7×2`、`风暴 7/8×3` 不动以规避 4P 四舍五入悬崖）。
- **交付边界**：纯数值、单行静态能力说明与探针断言调整（零 `#if`、零贴图/Spine/着色器/音频源改动，未触碰 `VakuuRemnantPatches.cs` 等同仓并发文件；已重导共用 PCK 打包更新后的双语 `powers.json`）；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 瓦库之余孽 LITE 温和微削四联对照图（3,000 局仿真）

![STS2_Things v3.1.1 第三幕精英「我（瓦库之余孽）」LITE 温和微削总览（2026-12-11）](../previews/vakuu-remnant-lite-nerf-20261211.png)

- 预览图路径：[`docs/previews/vakuu-remnant-lite-nerf-20261211.png`](../previews/vakuu-remnant-lite-nerf-20261211.png)（`449,604` bytes，SHA-256 `5D613C6D929F0FE7AAFEFC129AD2198C023CDC7B26B7BC3A4C4C1A095EDE3AB8`，经两轮实图目视核验，四联面板零重叠/裁切）

### 1.2 修改文件索引（共 6 份源码/本地化/探针文件 + 3 份文档/预览）

| 文件 | 修改摘要 |
| --- | --- |
| [`STS2_Things/Monsters/ThingsVakuuRemnant.cs`](../../STS2_Things/Monsters/ThingsVakuuRemnant.cs) | `BaseSoloHp`: `280 / A8 300 →` **`260 / A8 280`**（零 `#if`） |
| [`STS2_Things/Powers/ThingsVakuuProxyPower.cs`](../../STS2_Things/Powers/ThingsVakuuProxyPower.cs) | 保持 `BacklashAttackQuota = 2` 不动；`Base/AscensionUnplayedAttackBacklash` `10/12 →` **`8/10`**，`Base/AscensionUnspentEnergyBacklash` `6/7 →` **`5/6`** |
| [`STS2_Things/Cards/ThingsVakuuCommandCards.cs`](../../STS2_Things/Cards/ThingsVakuuCommandCards.cs) | 精准回调 9 张指令牌：`GuardedStrike` 伤 `15/18→14/16` & 挡 `12/14→10/12`、`DeckSlam` `22/26→20/24`、`DazeCascade` 眩晕 `2→1`、`StackedWall` `12/14→10/12`、`FoldedBulwark` `10/12→9/11`、`IronboundStack` `22/26→18/22`、`SealedWard` `8/10→7/9`、`BrittleBastion` `20/24→17/20`、`SiphonVitality` `22/26→18/22`（其余 19 张与 36 张牌库结构不动） |
| [`STS2_Things/localization/zhs/powers.json`](../../STS2_Things/localization/zhs/powers.json) | 仅行级更新 L225 `THINGS_VAKUU_PROXY_POWER.description` 静态反扑基值（`10→8`、`6→5`），完整保留并发会话新增能力条目 |
| [`STS2_Things/localization/eng/powers.json`](../../STS2_Things/localization/eng/powers.json) | 1:1 同步英文 L225 `THINGS_VAKUU_PROXY_POWER.description`（`10→8`、`6→5`） |
| [`tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs`](../../tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs) | 同步 1P–4P A0/A8 血量（含新增 3P A8 `1,002` 校验）、1P–8P `ScaleBacklashForPlayers` 完整映射表、方案 1A 反扑封顶（`16/20`）与卡费（`5/6`）、全 9 张调整牌与 `StatusIntent(3)` 等全部回归断言 |

### 1.3 双版本隔离构建产物与 SHA-256 校验（已重导共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,832,576` | `4435C018A00873A80E0F16B0CE8BCD4900C4AFF4DCB034A012064ED4EB435F94` | `2026-12-11 00:43:01` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `5A517304A5F6196077325739608CB30057419CED75286C957A20F12D4D69BEEA` | `2026-12-10 09:35:19` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(重导共用)* | `689,864,656` | `0211D2ACF31F2912AF93DB41C6C6373BF68735CAF15EDC963196A1261EACD7B4` | `2026-12-11 00:43:39` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `CA7980285992A9AC79671D94B0F57607F418D8258D4B6279914B2BB3E9285B56` | `2026-12-11 00:43:02` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,784,448` | `1A00037E252EC3470C6C6146B6A2651AD2A7CF1F476A518D9E4E4136B2CEB4B8` | `2026-12-11 00:43:19` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `D77A5A4059CC7A6804983B327BFA1A801C07D308C379D91BE68CEBEF39ED2187` | `2026-12-10 09:35:19` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(重导共用)* | `689,864,656` | `0211D2ACF31F2912AF93DB41C6C6373BF68735CAF15EDC963196A1261EACD7B4` | `2026-12-11 00:43:39` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `BFC1B2F5CB4DE468F8B6ADFBEF8921069F468D7F70BE216ABA6A85DF34FF9566` | `2026-12-11 00:43:20` |

---

## 二、设计（3,000 局蒙特卡洛仿真对照，`seed=20261211`）

| 场景（6 回合现实策略） | 裸血 (`旧 → 新`) | 6T 等效耐久 `eHP` | 场均 `DPT` (`Δ`) | `p90` 伤害 | `≥30` 伤高爆占比 | 场均反扑 (`BL/T`) | 场均状态牌 (`Stat/T`) |
| --- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **1P A0** | `280 →` **`260`** (`-7.1%`) | `345 →` **`320`** (`-7.4%`) | `19.39 →` **`17.33`** (**`-10.6%`**) | `30 →` **`28`** | `10.8% →` **`8.6%`** | `7.20 →` **`6.42`** | `0.61 →` **`0.47`** (`-23.0%`) |
| **1P A9** | `300 →` **`280`** (`-6.7%`) | `376 →` **`355`** (`-5.5%`) | `23.81 →` **`21.70`** (**`-8.9%`**) | `37 →` **`34`** | `24.7% →` **`17.3%`** (`-30%`) | `7.89 →` **`7.17`** | `0.76 →` **`0.54`** (`-28.9%`) |
| **4P A0** | `1,344 →` **`1,248`** (`-7.1%`) | `1,564 →` **`1,465`** (`-6.3%`) | `29.71 →` **`25.64`** (**`-13.7%`**) | `41 →` **`36`** | `47.8% →` **`28.1%`** (`-41%`) | `6.21 →` **`5.00`** | `1.64 →` **`1.41`** (`-14.0%`) |
| **4P A9** | `1,440 →` **`1,344`** (`-6.7%`) | `1,687 →` **`1,583`** (`-6.1%`) | `32.65 →` **`31.14`** (`-4.6%`) | `45 →` **`43`** | `60.4% →` **`54.5%`** | `6.54 →` **`6.27`** | `1.55 →` **`1.43`** (`-7.7%`) |

- **原版 `v0.114.0` 荣耀三精英对标**：`MechaKnight`（1P eHP `315/335`、4P `1,440/1,536`）、`Knights ×3`（1P eHP `~290/310`、4P `1,324/1,411`）、`SoulNexus`（1P `234/254`、4P `1,123/1,219`）；微削后瓦库之余孽 1P 耐久与 4P 压力均精准落回第三幕精英舒适区间。

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计与双版本构建门禁

| 检查项 | `v114.0` | `v111.1` | 详情 |
| --- | :-: | :-: | --- |
| `sts2_localization_audit` (`powers.json`) | **PASS** | — | `464` 键 `0` missing / `0` extra / `0` issues（`valid: true`） |
| `verify_project.py` & `--pck` | **PASS** | — | `STS2_Things source audit: PASS` |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误，零 `#if` 增量 |
| `HarmonyTargetProbe` + `SavedProperty` | **PASS (`3.1.1.0`)** | **PASS (`3.1.1.0`)** | `SavedProperty cache: PASS (48 types)`、`Merchant bargain: PASS` |
| Godot 4.5.1 共用 PCK & `verify_pck.gd` | **PASS (`0 errors`)** | *(共用)* | `STS2_Things PCK runtime asset contract: PASS` |

### 3.2 双版本原生 Godot 探针全量验收（`6 / 6` 一次全绿 · 全部 `0B` stderr · `12,115` 项断言）

| 探针套件 | `v114.0` | `v111.1` | 覆盖重点 |
| --- | :-: | :-: | --- |
| `VakuuRemnant` | **PASS (`1,366` assertions, `err=0B`)** | **PASS (`1,365` assertions, `err=0B`)** | 覆盖全部 27 组套件：1P–4P A0/A8 血量、1P–8P 反扑映射表、方案 1A 封顶 `16/20` 与卡费 `5/6`、9 张调整牌实战数值与 `YUICore` 兼容补丁 |
| `JourneyEvents` | **PASS (`4,288` assertions, `err=0B`)** | **PASS (`4,288` assertions, `err=0B`)** | 全征程事件与综合回归；实载确认 `[INFO] STS2_Things v3.1.1 (v114.0) / (v111.1) - 加载成功!` |
| `ExtendedParty` | **PASS (`404` assertions, `err=0B`)** | **PASS (`404` assertions, `err=0B`)** | >4P 多人兼容与反扑下限全绿 |

- **诚实验证边界**：本轮全部验证在无头原生 Godot 4.5.1 环境下完成，搭配 3,000 局蒙特卡洛仿真；未执行实机带图形界面的多人通刷；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或发布至外部平台。

---

## 四、动效 GIF 说明

本轮为**纯数值与单行静态能力文案微削**（未改动任何贴图、Spine 骨骼、动画片段、着色器或粒子 VFX），按仓库交付规范无需录制 `.gif`；3,000 局仿真对照与全项数值对比见 1.1 节四联图 [`vakuu-remnant-lite-nerf-20261211.png`](../previews/vakuu-remnant-lite-nerf-20261211.png)。
