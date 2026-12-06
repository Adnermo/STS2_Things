# `v3.0.3` 全渠道同步发布回执（2026-12-06）

- **发布版本**：`STS2_Things v3.0.3`（`尖塔：琐事 3.0.3`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `fcfd411aed56c9b4b5ed4636361994ff1e846499`（`238` 文件，`+19,733 / -2,515,197`）· annotated tag `v3.0.3`（`fe700367c27057f6487b0c93240f3c9e328b45ce`），`origin` 与 `private` 双仓逐位一致
- **发布说明**：[release-3.0.3.md](release-3.0.3.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付**：[全仓 Godot 图层归属与 ZIndex 越层修复](../deliverables/full-repo-layer-ownership-overhaul-20261206.md) · [日与月阶段 1 转场](../deliverables/sun-and-moon-phase3-eclipse-20261204.md) · [第三幕 IntentGraph2 实时单形态](../deliverables/intentgraph2-act3-live-form-only-20261206.md) · [第二幕 17 怪 Spine 4.2 精修与炮台意图避让](../deliverables/act2-spine-polish-and-turret-intent-20261206.md) · [8 件事件遗物原版重绘](../deliverables/event-relics-8-vanilla-restyle-20261206.md)
- **协同等待**：已完整等待同工作区会话 `7ded4ecd-99a1-41bb-b4fb-47104e84e1d2`（日与月）与 `fe2c5fc3-eb4f-4cd9-9424-47981f8aa14f`（怪物）均进入 `RUN_STATE_IDLE`，并核验全部 `.cs` / `.tscn` / `.spjson` 修改时间早于编译产物（`MAX source 00:33:11` < `v114.dll 00:45:59` < `pck 00:46:22` < `v111.dll 00:48:36` < `uni.dll 01:01:44`）。
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓均已完成上传与独立发后复核**；**本地 Steam `mods/STS2_Things` 因宿主 `SlayTheSpire2.exe`（PID `5548`）运行中已安全跳过**（未强杀进程、未覆盖运行期文件）。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 706,554,421 → 680,649,149 B`（四文件之和逐字节一致，`62,330,109 B` / `59.44 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 9216789467865222402 → 6318213829465685794`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,436` 字符 / `6,381` UTF-8 字节逐字匹配含 `3.0.3`），更新日志 `3,112` 字符（`4,492` UTF-8 字节），未改动依赖，`time_updated: 1796558615 → 1796577113`，`subscriptions=36,735` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.3 | **VERIFIED** | Release `#471376521`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-06T17:24:46Z`）；`STS2_Things-3.0.3-unified.zip`（`503,373,093 B`，资产 `#841817538`）服务端 `sha256:43775f3a...` 与 `SHA256SUMS.txt`（`439 B`，资产 `#841817537`）`sha256:aba0f127...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#47677567424`，`17:12:38Z`）与 `v3.0.3`（`#47677567502`，`17:13:00Z`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = fcfd411a...`、`refs/tags/v3.0.3 = fe700367...`（`git ls-remote` 确认与 `origin` 逐位一致） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.0.3/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.0.3/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.0.3/STS2_Things-3.0.3-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.0.3"` / `updatedAt: "2026-12-06T17:32:40.516Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **SKIPPED** | 宿主实查 `SlayTheSpire2.exe`（PID `5548`，启动于 `2026-12-06 20:32:38 +08:00`）仍在运行，按规范跳过覆盖；关闭游戏后复制 `build/unified/` 4 文件或重启 Steam 触发创意工坊更新即可 |

---

## 二、本次更新摘要（5 项核心变更）

1. **全仓 Godot 图层归属与 `ZIndex` 越层全量修复（`L1`–`L5`，68 文件 + 新增 `CardAfflictionHoverTipPatch.cs`）**：
   - 基于原版 `v0.114.0` 单层 `CanvasLayer (layer=0)` 合同，清零全仓卡牌苦痛叠层常驻 `z_index > 0`，将 3 套前景挂件迁入 `CardContainer` 末位 `ZIndex=0` 的 `things_card_fg_host`（含 `_ExitTree` + `CardPoolCleanupGuard` 清理），并将 **10 处**离卡瞬态特效迁至 `NCombatRoom.Instance.Ui`（`CombatUi`，`ZIndex=0, Inherit`）。
   - 新增 `CardAfflictionHoverTipPatch`：悬停宽描边苦痛手牌（星夜 `+74px` / 着火 `+66px` / 冻结 `+56px` / 字符 `+22px`）时将原版关键词框成组外推避让；贴边夹回重叠时在无弹窗/无转场前提下局部同步 `tipSet.ZIndex = holder.ZIndex`；同步内收飘絮/蝴蝶/邮票/棱镜/余烬半径（`≤ ±158px`）。
   - 《想象之兽》28 处 P0 `abs Z=13..48` 改相对 `Z=4..6`（`-5..-3`）+ `ProcessMode=Inherit`；`HoardBloom` 迁回本体后 `-11`；`NAsciiCrtScreenOverlay` 修复退场翻正 `+20` 并在战毕/失败时停用。
   - 巨型 Boss & 战斗 VFX：`NAbyssalInkSprayOverlay` 去 `CanvasLayer(48)` 改挂 `CombatUi`；移除 `ThingsCaveGodHand` `NOverlayStack.ZIndex = 100` 篡改；囚爪脚本与 `BossStateDisplayLayerPatch` 跳过补齐；4 套代理 HUD 降至 `-6`（日月 `-3`）；`NParallelTurret2D` 3-bit 脏检查 `MoveChild` 锁定 `-12`；人面柱 `ReserveDisc*` 封顶 `-7`；海鸥 `40→6`；8 组战斗 VFX 归入安全负 Z；`Layer_01 1→-1`。
   - UI / 小游戏 / 休整室与门禁：清除商人猜拳 `100`、调参弹窗 `60`、卡砖 `5`、共用选框 `5`、织机 `10`、5 小游戏 `20` 与双休整室 `BrazierHeatHaze z_index=1`；`scripts/verify_project.py` 新增全仓静态防回退门禁。
2. **《日 · 月 · 明》阶段 1「月」2 拍直转（合入 `7ded4ecd`）**：击破「月」后立即清空格挡/常规能力（保留 `ImpaledPower` 原生回收箭矢）并播放 `1.95s` 沉落入海；下个敌方回合单次行动直转「日」升起（提前结束回合由 `AccelerateMoonSetToHorizon` 顺滑衔接）。
3. **第三幕 8 怪 `IntentGraph2` 战斗内单形态 / 分阶段意图图（合入 `fe2c5fc3`）**：战斗内仅展示当前形态/阶段（想象之兽图高 `-88.6%`），图鉴保留完整总图。
4. **8 件新事件遗物原版无线哑光水粉重绘**：重绘 256/85px 与白色描边图集（24 张 PNG）。
5. **第二幕 17 具非 Boss Spine 4.2 骨架（`204` 片段）全量精修与武装列车炮台意图避让（合入 `fe2c5fc3`）**：清零 `fleeting_echo`（`1→0`）与 `radio_jellyfish`（`58→0`）三角翻面，17 份 `.spjson` 净瘦身 **`-49.7%`**，`STS2_Things.pck` 净减 **`25.95 MB`**（`692.22 → 666.26 MB`）；炮台意图移至 `(0, +72)` 并支持 3–4 排遗物动态避让。

---

## 三、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.3-unified.zip` | `503,373,093` | `480.05 MiB` | `43775f3ac03dc7be5ee15fe526f4e1059d648155307a81746124d5515729a6ef` |
| `STS2_Things.json` | `297` | `297 B` | `f656a50cad5fb2c2f93e4d913481a741ed75742453dd091a3a98e1c06e0369a3` |
| `STS2_Things.dll` | `14,368,768` | `13.70 MiB` | `41a0af5f5d948c769c251fbeb49c87bf66f597c10b75210d25d74721b35342c3` |
| `STS2_Things.pck` | `666,261,652` | `635.40 MiB` | `1b89a16bc8813889de5688e4b36b1b70e6ad3fb96dede45cca7ce416687460ed` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `d2f169b8ad872c1e6c2022999bf2e428b9148f04299e133de50c77b5418c15d6` |
| `SHA256SUMS.txt` | `439` | `439 B` | `aba0f127c7814cafd3564a0a0d388ce3a8cd4b002c6c5d8ccca9e9c9d59d33c6` |

- **解压四文件总大小**：`680,649,149 B`（`649.12 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`511` 模型，`7,151,104 B`，`c277afdd6ccbf4b9140acd05ef4664ad2810f0f3f60614296fb3f5b88e125f87`
  - `v114.0`：`521` 模型，`7,200,256 B`，`633c1559cdbb5613168a9376afda18f948eabbad00f537941f682d64e4637020`
- **PCK 内容校验**：`4,356` 项 `savepack`（`removed=0`），**`0` 个 `.bptc.ctex`**，音乐分轨完整（`sun_moon=7`、`imag=9`、`journey=8`），含 `steady=3` 稳态着色器与 `luts=2`。
- **发前验证**：`v114.0` / `v111.1` 双版 **`0w/0e`**；`verify_project.py`（含新增图层门禁）、`verify_fmod.py`、`SavedProperty`（47 类）、`HarmonyTargetProbe`（`3.0.3.0`）、25+ 项行为/渲染探针（双版 `imagination`/`sunmoon`、`cavegod_actions`/`cavegod_ui` `-6`、`journey_train`、`DepthsProbe` 4 项定向套件、`5/5` 卡牌叠层展示及 GIF 中点帧实解码复核）、`UnifiedPackageProbe`、`UnifiedStartupProbe`（`v114.0` `2388` 模型 Hash `3235850801` / `v111.1` `2171` 模型 Hash `259608082`，`depths_events=28`、`potion_atlas=38`、`settings_tabs=1,2,3,0,2`）与 `ZIP_CRC_OK` 全部通过。
  - *既有无关探针说明*：`test-column-rules.ps1`（相对拷贝路径损坏，已由 `test-depths.ps1 -ColumnRulesOnly` 191 项覆盖通过）、全量 `test-depths.ps1`（Act 3 替换校验既有失败，4 项定向均通过）、`test-crossroads.ps1`（既有横路漂移）、`test-act1-minigame-events.ps1`（探针沙箱 `eng/acts.json` 解析失败，正式 PCK 内 `1,861 B` JSON 合法且 `UnifiedStartupProbe` 通过）、`test-depths-relic-art.ps1`（既有渲染失败，346 遗物图集加载通过）、`test-things-config.ps1`（11 组断言全绿，仅因原版 `Packet writer growing 1024→2048` `[WARN]` 返回 exit 1）。
- **历史产物保留**：`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）、`dist/v3.0.0/STS2_Things-3.0.0-unified.zip`（`502,258,729 B`）、`dist/v3.0.1/STS2_Things-3.0.1-unified.zip`（`502,256,251 B`）与 `dist/v3.0.2/STS2_Things-3.0.2-unified.zip`（`502,576,378 B`）均原样未改动。

---

## 四、本地留证清单

`build/workshop/20261206-v3.0.3/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
