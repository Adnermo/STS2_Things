# `v3.2.2` 全渠道同步发布回执（2026-12-11）

- **发布版本**：`STS2_Things v3.2.2`（`尖塔：琐事 3.2.2`，`min_game_version: v0.111.0`，单包适配 `v0.111.0 / v0.111.1` 与 `v0.115.0`，零前置依赖）
- **Git 提交 / 标签**：commit `997bb537f6fbad1625e02c3e4dc379b0c95dbaa0`（父提交 `0c3233a7a5176acf9884123c373ab9ef82644741`，`55` 文件，`+1,176 / -220`）· annotated tag `v3.2.2`（`c383e238b47ae2249ba9436097ecacefbd5d4910`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推；未纳入独立服务 `services/text-contrib/` 与 `tools/LagavulinHatchlingRig/scratch/`）
- **发布说明**：[release-3.2.2.md](release-3.2.2.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付**：[`v3.2.2` F2 反馈全量分流与选牌空选取消 / F2 重试文案修复交付](../reports/f2-v322-deck-selection-and-triage-20261211.md) · [第二幕「深处」5 战状态机错峰与全二层温和回调交付](../deliverables/depths-choreography-and-soften-20261211.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 707,236,133 → 707,248,389 B`（四文件之和逐字节一致，`19,906,325 B` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 6736085373314830429 → 2091972708774166498`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,665` 字符 / `6,738` UTF-8 字节含 `3.2.2`），简洁玩家向更新日志 `1,211` 字符（`1,773` UTF-8 字节），未改动依赖，`time_updated: 1796988710 → 1796995857`，`subscriptions=52,629` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.2 | **VERIFIED** | Release `#478236527`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-11T13:34:35Z`）；`STS2_Things-3.2.2-unified.zip`（`527,110,356 B`，资产 `#865529988`）服务端 `sha256:cd0c0504...` 与 `SHA256SUMS.txt`（`439 B`，资产 `#865529976`）`sha256:e88b363f...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#48792641285`）与 `v3.2.2`（`#48792641543`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 997bb537...`、`refs/tags/v3.2.2 = c383e238...`（与 `origin` 逐位一致；CI `main` `#48792672121` 与 `v3.2.2` `#48792671358` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.2.2/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.2.2/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.2.2/STS2_Things-3.2.2-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.2.2"` / `updatedAt: "2026-12-11T13:37:22.926Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，经 `sts2_package_install` 安装 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验（备份于 `STS2-MCP/.state/install-backups/STS2_Things-20261211T132417-c5f6dc`） |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.2-unified.zip` | `527,110,356` | `502.69 MiB` | `cd0c0504d6494055e269e73c44099c05b98479249e8c0892bf9ed32e2129c6c1` |
| `STS2_Things.json` | `297` | `297 B` | `128443284f9e0586dbf1bac1e61b4f0c980f75bdec1580be8a8dd817b3c0c1c9` |
| `STS2_Things.dll` | `15,668,736` | `14.94 MiB` | `80da6c52db4e584941e76046576557ec7c00393e8ce3eb65f927ee73b9f81485` |
| `STS2_Things.pck` | `691,560,924` | `659.52 MiB` | `e96ec37aeff29fc395a5129478d7083bbb97998d8ffc3219871d7bb5969f0f42` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `53b2cae7f4d06e1eb1874711a3d7f54dfd11e8b0e933e2f119c55e4f764a3a0d` |
| `SHA256SUMS.txt` | `439` | `439 B` | `e88b363f17945c765f4ce52d93038a8bc380233ad4385ff34625aeb6818785dd` |

- **解压四文件总大小**：`707,248,389 B`（`674.49 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`529` 模型，`7,800,832 B`，`7e931d601419bdd6c71353b0379b4f12a0f6ac0c2d51bf343b355ca70a294948`
  - `v115.0`：`539` 模型，`7,848,960 B`，`349f89a21698e0ddd538e4bc1799981ba1acb4246bdbb58dfcb129f1d3821ec7`
- **构建与验证**：全新导出 `STS2_Things.pck`（`PCK runtime asset contract: PASS`）、`verify_project.py PASS`、`verify_fmod.py PASS`、双版 `0w/0e` + `Harmony 3.2.2.0` + `SavedProperty (48 types) PASS` + `UnifiedPackageProbe (v111.1=529 / v115.0=539)` + `BugReportProbe (v115.0 & v111.1, 63 assertions ×2)` + `ThingsConfigProbe (v111.1, groups=15, 0 stderr)` + `UnifiedStartupProbe (v111.1 全量 / v115.0 -LoadOnly)` + `v0.115.0` 隔离实机（`02c5524c0aad`，已关闭 `remaining_pids: []`）全补丁挂载与启动零错验证。
- **F2 反馈全量分流（13 条）**：`27d74fbb` → `resolved` (`3.2.2`)；`000598b0`/`1b45e6c0`/`4b6ce1cd`/`396aacbf` → `duplicate` (`dc0b9655`, `3.2.1`)；`a3fb7113` → `resolved` (`3.2.0`)；`723e7b4a` (`Kafka`) / `1fc9bf86` (`Gurio.SkinChanger`) / `0d1e5b5b` (`SpireTimeMachine`) / `4fb03fb2` (`cutenecrobinder-nsfwv0.5`) / `7d65d803` (`AutoAnthony`) → `external_mod`；`aaea5954` → `needs_info`；`ac64d6e4` → `wontfix`。
- **历史产物保留**：`dist/v1.25.x` – `dist/v3.2.1` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261211-v3.2.2/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`。
