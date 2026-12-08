# `v3.0.5` 全渠道同步发布回执（2026-12-08）

- **发布版本**：`STS2_Things v3.0.5`（`尖塔：琐事 3.0.5`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `e21c4a7ad5930b9a281b8c676a40936c0357b519`（父提交 `b15c07f3ef30dc72dfc16ed67c4ac27b229a25a3`，`116` 文件，`+14,563 / -2,204`）· annotated tag `v3.0.5`（`e90cd6318b9979f1901203803f57390c5a8c82e0`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推）
- **发布说明**：[release-3.0.5.md](release-3.0.5.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付与报告**：[F2 玩家反馈全量排查、缺陷修复与 `v3.0.5` 发布验收报告](../reports/f2-bugfix-and-v305-release-20261208.md) · [多人商店横路 2PC、瓦库隔离、海盗船分层与 F2 修复交付](../deliverables/mp-crossroads-vakuu-corsair-f2-fixes-20261207.md) · [想象之兽全形态 2 回合切换浓缩交付](../deliverables/imagination-beast-2turn-cycle-20261207.md) · [日 · 月 · 明三阶段常驻出牌节奏 Buff 交付](../deliverables/sun-and-moon-phase3-eclipse-20261204.md) · [原版自然文风回归与全表术语统一交付](../deliverables/vanilla-voice-and-term-unification-20261208.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 683,845,621 → 684,341,801 B`（四文件之和逐字节一致，`23,400,937 B` / `22.32 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 8112211221471548099 → 9016159467372449992`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,458` 字符 / `6,415` UTF-8 字节逐字匹配含 `3.0.5`），更新日志 `3,806` 字符（`5,466` UTF-8 字节），未改动依赖，`time_updated: 1796633247 → 1796693690`，`subscriptions=40,792` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.5 | **VERIFIED** | Release `#473114735`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-08T01:35:00Z`）；`STS2_Things-3.0.5-unified.zip`（`506,018,440 B`，资产 `#848203493`）服务端 `sha256:c316e62c...` 与 `SHA256SUMS.txt`（`444 B`，资产 `#848203492`）`sha256:6b6cae86...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#47963180364`）与 `v3.0.5`（`#47963180386`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = e21c4a7a...`、`refs/tags/v3.0.5 = e90cd631...`（`git ls-remote` 与 `origin` 逐位一致；CI `main` `#47963240560` 与 `v3.0.5` `#47963240799` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.0.5/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.0.5/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.0.5/STS2_Things-3.0.5-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.0.5"` / `updatedAt: "2026-12-08T01:38:07.497Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，已复制 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验 |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.5-unified.zip` | `506,018,440` | `482.58 MiB` | `c316e62c8af69177cb1b8a04f96d55962032d03d988dbe75e2e1fcf6449d2eb1` |
| `STS2_Things.json` | `297` | `297 B` | `a8fa848d8cb0d03325295b29b9d3b7714b5db121739d2c5d7629d6db6132becc` |
| `STS2_Things.dll` | `14,870,016` | `14.18 MiB` | `58e765b7b7ee48f99e7928b55e77d1d98fdcc5be5dc96f08dd390cce764d26e3` |
| `STS2_Things.pck` | `669,453,056` | `638.44 MiB` | `59c3b0cabfd57779e0df2642ae07e1a3d049cb82ae7d4f7614149852dbe43a55` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `548fe92a659c0f2b21bb677a3f61b8a7b188642bd4ba25176e9435db96455bf3` |
| `SHA256SUMS.txt` | `444` | `444 B` | `6b6cae86e56c49799c24b42d1a5556671a4d70ec1c3e5aee4dd8bea10a8fa5b4` |

- **解压四文件总大小**：`684,341,801 B`（`652.64 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`514` 模型，`7,402,496 B`，`0c2dc7a9d7a2c50c232fa932fce1ecd40c3a51e52b8d80938f7332361fc94393`
  - `v114.0`：`524` 模型，`7,450,112 B`，`c74365fee17c9778fe2233e52bd0d1a77300e0d6fc570a42a3392667f7f38922`
- **PCK 内容校验**：`4,422` 项 `savepack`（较 `v3.0.4` `+22`），**`0` 个 `.bptc.ctex`**，`verify_pck.gd PASS`，`19/19` 项双版原生回归探针全绿。
- **F2 反馈更新（28 条）**：`9` 条升级为 `fixed_in_version: 3.0.5`（`11891e91`、`37506b58`、`10c621cd`、`c695f0ac`、`429be25f`、`828a43a7`、`41f5f570`、`87788902`、`01a88317`），`5` 条归因 `external_mod`（`bbe18c31`、`aaff058c`、`7d55a0e9`、`6ab2aef0`、`a97266ed`），`5` 条归档 `fixed_in_version: 3.0.1`，`8` 条归档 `fixed_in_version: 3.0.2`，另有 `2026-12-08 08:45 CST` 构建期间新进的 `1` 条有效反馈 `f4a0cd2d`（《执迷》被《冻结》导致单回合锁定）已置为 `triaged` 列入下一补丁队列。
- **历史产物保留**：`dist/v3.0.{0,1,2,3,4}/*` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261208-v3.0.5/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
