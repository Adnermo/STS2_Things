# `v3.1.0` 全渠道同步发布回执（2026-12-09）

- **发布版本**：`STS2_Things v3.1.0`（`尖塔：琐事 3.1.0`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `bdc7dec5c965ea474642cc6ff356103132cd4e20`（父提交 `ad14062e07ff4746140c664923aaf53f55eddff1`，`531` 文件，`+37,101 / -8,319`）· annotated tag `v3.1.0`（`435b76f2a57b28dd0a31747ca6ed13e0b8788b77`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推；未纳入独立服务 `services/text-contrib/`）
- **发布说明**：[release-3.1.0.md](release-3.1.0.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付与报告**：[第一幕暗港弱怪《乐加维林幼体》](../deliverables/lagavulin-hatchling-underdocks-weak-20261208.md) · [第三幕精英《我（瓦库之余孽）》方案 1A 重铸](../deliverables/vakuu-remnant-scheme-1a-rework-20261208.md) · [配置页三项新功能（配置共享码 / 一键全开关 / 遭遇总缩放）](../deliverables/config-share-toggle-global-scale-20261208.md) · [想象之兽「极繁主义」怪物特有奇珍 Buff 扩充](../deliverables/imagination-beast-maximalist-curiosities-20261208.md) · [第三幕「征程」双 Boss 强度回调（约 1.2×）](../deliverables/journey-bosses-balance-20261209.md) · [想象之兽全量帧率优化与桌面低性能完整体验](../deliverables/imagination-beast-perf-optimization-20261208.md) · [第三幕全其余场景、Boss、休整处与手牌特效帧率优化](../deliverables/act3-other-scenes-perf-optimization-20261208.md) · [第四幕模组（`Act4Heart`）征程进阶 10 双 Boss 兼容修复](../deliverables/act4-heart-journey-a10-double-boss-fix-20261208.md) · [F2 与 Steam 反馈 P0/P1/P2 全量 8 项缺陷修复](../deliverables/f2-steam-p0-p1-p2-bugfixes-20261208.md) · [玩家日志（6 份 + docx）与 F2 新反馈全量排查及修复](../deliverables/logs-and-f2-fixes-20261209.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 684,341,801 → 703,502,285 B`（四文件之和逐字节一致，`110,328,221 B` / `105.22 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 9016159467372449992 → 1788038489575088437`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,634` 字符 / `6,689` UTF-8 字节逐字匹配含 `3.1.0`），简洁玩家向更新日志 `2,874` 字符（`4,228` UTF-8 字节），未改动依赖，`time_updated: 1796695223 → 1796806912`，`subscriptions=45,580` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.1.0 | **VERIFIED** | Release `#474909999`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-09T09:07:03Z`）；`STS2_Things-3.1.0-unified.zip`（`523,952,387 B`，资产 `#854563841`）服务端 `sha256:6eefbf4c...` 与 `SHA256SUMS.txt`（`439 B`，资产 `#854563838`）`sha256:370bef9d...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#48266163041`）与 `v3.1.0`（`#48266163371`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = bdc7dec5...`、`refs/tags/v3.1.0 = 435b76f2...`（`git ls-remote` 与 `origin` 逐位一致；CI `main` `#48266171774` 与 `v3.1.0` `#48266172531` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.1.0/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.1.0/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.1.0/STS2_Things-3.1.0-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.1.0"` / `updatedAt: "2026-12-09T09:08:10.280Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，已复制 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验 |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.1.0-unified.zip` | `523,952,387` | `499.68 MiB` | `6eefbf4c188e3f9d8448b50671c5ab0f1bc7a65dd684ff6015d8cd242ca92fb2` |
| `STS2_Things.json` | `297` | `297 B` | `0adb6190dfa5839c38b774c6a4c9d8e05a5fc51fd9218818b47d0ca3ef3d3682` |
| `STS2_Things.dll` | `15,505,920` | `14.79 MiB` | `d187a7ba23c02c325c15e890b6141565aa2038fc908795bddf517c81ddfb4c3a` |
| `STS2_Things.pck` | `687,977,636` | `656.11 MiB` | `a2fdb5d0bdc722fd312057b02bb85ef0b70899fbc193431492df8f618d831508` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `278f9b7bfd09a1ff6db50308ff66e4c9a8426e0dffa462387235461b4739889f` |
| `SHA256SUMS.txt` | `439` | `439 B` | `370bef9d910955170ac74bce2fe22fb11098201725352847c23b512f203abfe4` |

- **解压四文件总大小**：`703,502,285 B`（`670.91 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`519` 模型，`7,720,448 B`，`6f10ae5388af28902a34c6e14762c6315d6a509904842e7b83cb52cf8af89352`（`UnsafeAccessorAttribute = 0`）
  - `v114.0`：`529` 模型，`7,768,064 B`，`4b4c5c31b15782a2572241c0606957d6bc8f4136b0f70c5c4a654b7a88663048`（`UnsafeAccessorAttribute = 0`）
- **PCK 内容校验**：`4,464` 项 `savepack`（较 `v3.0.5` `+42`），**`0` 个 `.bptc.ctex`**，`verify_pck.gd PASS`，`verify_project.py --pck PASS`，双版 `Harmony 3.1.0.0` + 统一包启动 + 双版全量原生回归探针（含配置页 13 组回归、瓦库 `1,197/1,196`、想象之兽、乐加维林幼体 `125/125`、征程地图含 Suite 4b `Act4Heart`、日·月·明、司闸鬼 `106`、5 款小游戏 `1,561`、深处 `191`、并行列车 `50`、工坊实装 `BaseLib` 与 `RitsuLib` 互操作）全绿。
- **F2 反馈更新（7 条已归档 `fixed_in_version: 3.1.0`）**：`f4a0cd2d`（《执迷》×《冻结》）、`8b251f91`（司闸鬼×奇巧牌）、`b2f90420`（瓦库×佩尔之眼额外回合）、`483b3706`（想象之兽字符形态×《无处可逃》与临时能力缩放）、`e7ed90d7`（武装并行列车炮台血条与交互）、`08f97ea1` & `ae1284de`（多人模式瓷封药水闪退）。另有 `1` 条美术观感建议 `e3b8fda3`（关于第三幕列车战电线杆视野的建议，非 Bug）保持 `new` 留档供后续参考。
- **历史产物保留**：`dist/v1.25.x` – `dist/v3.0.5` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261209-v3.1.0/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
