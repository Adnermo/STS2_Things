# `v3.2.0` 全渠道同步发布回执（2026-12-11）

- **发布版本**：`STS2_Things v3.2.0`（`尖塔：琐事 3.2.0`，`min_game_version: v0.111.0`，单包适配 `v0.111.0 / v0.111.1` 与 `v0.115.0`，零前置依赖）
- **Git 提交 / 标签**：commit `933e9699a7cf101cf28dcef82e70f7252486a402`（父提交 `085efb581ff29becf4ade1aeb1f4ca2cd39f9c11`，`398` 文件，`+13,114 / -1,381`）· annotated tag `v3.2.0`（`9721f1443bbd87194618b652f8f0d8e2418f1122`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推；未纳入独立服务 `services/text-contrib/` 与 `tools/LagavulinHatchlingRig/scratch/`）
- **发布说明**：[release-3.2.0.md](release-3.2.0.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付与报告**：[`v0.115.0` 全链路适配与 `v3.2.0` 双版本统一包验证交付](../deliverables/v0115-adaptation-20261211.md) · [第三幕铁道遭遇《信号灯守》](../deliverables/foghorn-signalman-journey-train-20261210.md) · [《基因重编程》](../deliverables/gene-reprogramming-card-20261210.md) · [《算力重分配》](../deliverables/compute-reallocation-card-20261211.md) · [《呵护》](../deliverables/pamper-card-20261211.md) · [《灵魂掠夺》](../deliverables/soul-plunder-card-20261211.md) · [《异鱼症》重做](../deliverables/soulfysh-disease-rework-20261211.md) · [诈降/机械雀/星坯重做](../deliverables/surrender-finch-starblank-rework-20261210.md) · [涅奥黄符与白旗调整](../deliverables/neow-relics-talisman-whiteflag-20261210.md) · [征程双 Boss 补强](../deliverables/journey-bosses-balance-20261210.md) · [瓦库之余孽 LITE 微削](../deliverables/vakuu-remnant-lite-nerf-20261211.md) · [F2 全量修复与日食分裂演出](../deliverables/f2-v311-full-fixes-20261210.md) · [低配漏口封堵与诊断加固](../deliverables/f2-v311-lowperf-diag-hardening-20261211.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 703,518,701 → 707,235,109 B`（四文件之和逐字节一致，`33,897,957 B` / `32.33 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 7899573308964148760 → 667450957340117295`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,665` 字符 / `6,738` UTF-8 字节逐字匹配含 `3.2.0` / `v0.115.0`），简洁玩家向更新日志 `2,740` 字符（`4,140` UTF-8 字节），未改动依赖，`time_updated: 1796871203 → 1796970617`，`subscriptions=51,313` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.0 | **VERIFIED** | Release `#477760109`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-11T06:33:57Z`）；`STS2_Things-3.2.0-unified.zip`（`527,107,936 B`，资产 `#864064403`）服务端 `sha256:5cd05f8d...` 与 `SHA256SUMS.txt`（`444 B`，资产 `#864064413`）`sha256:57bcebef...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#48728564164`）与 `v3.2.0`（`#48728564389`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 933e9699...`、`refs/tags/v3.2.0 = 9721f144...`（与 `origin` 逐位一致；CI `main` `#48728671921` 与 `v3.2.0` `#48728671882` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.2.0/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.2.0/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.2.0/STS2_Things-3.2.0-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.2.0"` / `updatedAt: "2026-12-11T06:34:19.579Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，经 `sts2_package_install` 安装 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验（备份于 `STS2-MCP/.state/install-backups/STS2_Things-20261211T063012-9de255`） |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.0-unified.zip` | `527,107,936` | `502.69 MiB` | `5cd05f8d527cbbbaa93de6b28256a57ef0917236a4ce25680b7ac2d034caf3cc` |
| `STS2_Things.json` | `297` | `297 B` | `6166dd778bd7c7f15b6679c24054af6052ba561d8646c6decbb9adfd7fc0254d` |
| `STS2_Things.dll` | `15,656,960` | `14.93 MiB` | `90e78a280f0f7f83b82db4ba56de5f16f536f7b0d8132d16665f0a3263299c80` |
| `STS2_Things.pck` | `691,559,420` | `659.52 MiB` | `f775eeb78e9e67c10ddefc13ab2d7832cb9037ca414a137d240bf8b156d3ffc9` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `5d2c91813b5b52292a9becc7ff485cd6cea13b044b6eaff436d24609d13b64d3` |
| `SHA256SUMS.txt` | `444` | `444 B` | `57bcebef3433d4f510663cf6ef4640c40f233ea90255aac4d67a4fe4415d71b7` |

- **解压四文件总大小**：`707,235,109 B`（`674.47 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`529` 模型，`7,794,688 B`，`1de84f44902205943c2def476e67e8f1c223a3dec7bc183062bb632839b4c6ea`
  - `v115.0`：`539` 模型，`7,843,328 B`，`f7f8a6c7dded611938f4d7c2687da04ab90b9226919d5e0236f91ea8b66e03a0`
- **PCK 与探针校验**：`4,514` 项 `savepack`，**`0` 个 `.bptc.ctex`**，`verify_pck.gd PASS`，`verify_project.py --pck PASS`，`verify_fmod.py PASS`，双版 `Harmony 3.2.0.0` + `48` 类 `SavedProperty` 契约 + 统一包双版/负向 ABI 拒载 + `UnifiedStartup`（`v111.1` 全量 / `v115.0` `-LoadOnly`）+ `BaseLibBridge`（`v111.1`）+ `MerchantBargain`（`v115.0 132` + `v111.1 224`）+ `Crossroads`（`v115.0 360 maps`）+ `FleetingEcho (117)` + `HumanFaceTower (267)` + `AbyssalInkmaw (415)` + `VakuuRemnant (1,366)` + `SanguineLeech (1,254)` + `FoghornSignalman (179)` + `BugReport (60)` + `v0.115.0` 隔离实机全链路零报错验收。
- **F2 反馈更新**：12 条已修复报告已归档 `status: resolved`、`fixed_in_version: 3.2.0`（含 3 条 `v0.115.0` 报错 `09e5c508`/`44c3912a`/`3077b682` 及 9 条 `v3.1.1` 缺陷 `916691f2`/`24d2ca64`/`7eea0ea1`/`be35661d`/`89806466`/`74bbc5e2`/`73594217`/`2ce23eff`/`69747e4d`）；2 条外部模组 `v0.115.0` 报告已分流 `external_mod`（`7aa77358` `NightMustStay`、`b5e0f651` `OrnnCharacterDemo`）。
- **历史产物保留**：`dist/v1.25.x` – `dist/v3.1.1` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261211-v3.2.0/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
