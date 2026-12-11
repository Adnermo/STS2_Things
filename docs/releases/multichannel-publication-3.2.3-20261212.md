# `v3.2.3` 全渠道同步发布回执（2026-12-12）

- **发布版本**：`STS2_Things v3.2.3`（`尖塔：琐事 3.2.3`，`min_game_version: v0.111.0`，单包适配 `v0.111.0 / v0.111.1` 与 `v0.115.0`，零前置依赖）
- **Git 提交 / 标签**：commit `19fd7cc36bf4fdcf0d862ef4eddc40522d1bfd7f`（父提交 `71c27ba5b04518525cba8c73d43628ea09f6d21b`，`137` 文件，`+13,750 / -968`）· annotated tag `v3.2.3`（`62bf4608f0dd9272164aaa7d4332050b2b828799`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推；未纳入独立服务 `services/text-contrib/` 与 `tools/LagavulinHatchlingRig/scratch/`）
- **发布说明**：[release-3.2.3.md](release-3.2.3.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付**：[`v3.2.3` 玩家日志排查、F2 全量分流与人面塔 / 瓷封药水 / 图集防护 / IntentGraph2 合并交付](../reports/f2-v323-tower-porcelain-intentgraph-20261212.md) · [想象之兽 IntentGraph2 十形态独立状态机拆分交付](../deliverables/imagination-beast-intentgraph-split-20261211.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 707,248,389 → 707,428,041 B`（四文件之和逐字节一致，`20,085,977 B` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 2091972708774166498 → 7057248584608897648`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,665` 字符 / `6,738` UTF-8 字节含 `3.2.3`），简洁玩家向更新日志 `1,346` 字符（`1,938` UTF-8 字节），未改动依赖，`time_updated: 1796997845 → 1797009453`，`subscriptions=53,266` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.3 | **VERIFIED** | Release `#478557959`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-11T17:22:43Z`）；`STS2_Things-3.2.3-unified.zip`（`527,131,202 B`，资产 `#866394320`）服务端 `sha256:bc5d09b1...` 与 `SHA256SUMS.txt`（`444 B`，资产 `#866394319`）`sha256:c538d2ef...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#48834077992`）与 `v3.2.3`（`#48834078067`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 19fd7cc3...`、`refs/tags/v3.2.3 = 62bf4608...`（与 `origin` 逐位一致；CI `main` `#48834215860` 与 `v3.2.3` `#48834213804` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.2.3/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.2.3/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.2.3/STS2_Things-3.2.3-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.2.3"` / `updatedAt: "2026-12-11T17:22:17.384Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，经 `sts2_package_install` 安装 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验 |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.3-unified.zip` | `527,131,202` | `502.71 MiB` | `bc5d09b1623536dd96419d25ba2ab140a22376875bd54a09a846789a68140343` |
| `STS2_Things.json` | `297` | `297 B` | `0635927b218c37577ebc6445632894be36f7611015366753ea642ff9eedbe6f1` |
| `STS2_Things.dll` | `15,697,920` | `14.97 MiB` | `1031ffc0fc0a4198a77262ef3581215c82d760c7a13d3ce3be7e6efb5f4d5003` |
| `STS2_Things.pck` | `691,711,392` | `659.67 MiB` | `85ec6d593c9ed93d4adea3a847dd5a8abb4e0444496ffb1512a38b7ef3a7a51f` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `dd1a786c95b158975a973ddd58e3a554daaa36b68a5791a0236a4f7e5d35729f` |
| `SHA256SUMS.txt` | `444` | `444 B` | `c538d2ef5247da74fd1abccc9fe582eae6f95311cbc6d3df76c8d356b3af2a34` |

- **解压四文件总大小**：`707,428,041 B`（`674.66 MiB`）
- **包指纹**：`4ed38803e301629fb7ff6ce43f5788b1702cf615ec88171d0074501a7bdb05f5`
- **内嵌双版本载荷**：
  - `v111.1`：`529` 模型，`7,815,168 B`，`cef2b51695c4db4955de015d08376c8ab0c7e42e96afc153201b876da3168c07`
  - `v115.0`：`539` 模型，`7,863,808 B`，`152b061b252cf7d255568865b881d2aff356a14974e01850e8835ad69098a2e9`
- **构建与验证**：全新导出 `STS2_Things.pck`（`PCK runtime asset contract: PASS`）、`verify_project.py --pck PASS`、双版 `0w/0e` + `Harmony 3.2.3.0` + `SavedProperty (48 types) PASS` + `Merchant bargain presence: PASS` + `UnifiedPackageProbe (v111.1=529 / v115.0=539)` + `ThingsConfigProbe (v111.1, groups=17 + async=1)` + `ImaginationBeast action regression PASS` + `UnifiedStartupProbe (v111.1 全量 / v115.0 -LoadOnly)` + `v0.115.0` 隔离实机（`02c5524c0aad`，已关闭 `remaining_pids: []`）全补丁挂载与启动零错验证。
- **F2 反馈全量分流（5 条）**：`b318ff59` → `fixed_in_version` (`3.2.3`)；`8c8d6d2a` → `external_mod` (`Kafka`, 同步修复 `PorcelainSeal` 与 `figure_Saya` 同装兼容，标记 `fixed_in_version: 3.2.3`)；`186c98f5` → `external_mod` (`No color cards lewd full feminization complete version`)；`80dfd891` / `e2c278d8` → `external_mod` (`CombatSolver`)。
- **历史产物保留**：`dist/v1.25.x` – `dist/v3.2.2` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261212-v3.2.3/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`。
