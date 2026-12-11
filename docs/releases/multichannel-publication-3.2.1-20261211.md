# `v3.2.1` 全渠道同步发布回执（2026-12-11）

- **发布版本**：`STS2_Things v3.2.1`（`尖塔：琐事 3.2.1`，`min_game_version: v0.111.0`，单包适配 `v0.111.0 / v0.111.1` 与 `v0.115.0`，零前置依赖）
- **Git 提交 / 标签**：commit `ccb0cc7809e44298820788dd8061bca4a5478908`（父提交 `3586e017dd224f45c0a3591d78ce6f94711739bf`，`18` 文件，`+268 / -32`）· annotated tag `v3.2.1`（`e86661134894666cd3e0d0def773fcaeed9c3bf2`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推；未纳入独立服务 `services/text-contrib/` 与 `tools/LagavulinHatchlingRig/scratch/`）
- **发布说明**：[release-3.2.1.md](release-3.2.1.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付**：[`v3.2.1` 配置页横向溢出修复与 Spine 日志降噪交付](../deliverables/f2-v320-config-ui-overflow-fix-20261211.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 707,235,109 → 707,236,133 B`（四文件之和逐字节一致，`15,676,713 B` / `14.95 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 667450957340117295 → 6736085373314830429`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,665` 字符 / `6,738` UTF-8 字节逐字匹配含 `3.2.1`），简洁玩家向更新日志 `590` 字符（`844` UTF-8 字节），未改动依赖，`time_updated: 1796975717 → 1796986459`，`subscriptions=51,899` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.2.1 | **VERIFIED** | Release `#478045208`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-11T11:01:47Z`）；`STS2_Things-3.2.1-unified.zip`（`527,108,611 B`，资产 `#864980041`）服务端 `sha256:db2c6bc2...` 与 `SHA256SUMS.txt`（`439 B`，资产 `#864980042`）`sha256:8ba7d879...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#48767948186`）与 `v3.2.1`（`#48767948229`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = ccb0cc78...`、`refs/tags/v3.2.1 = e8666113...`（与 `origin` 逐位一致；CI `main` `#48767958886` 与 `v3.2.1` `#48767958622` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.2.1/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.2.1/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.2.1/STS2_Things-3.2.1-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.2.1"` / `updatedAt: "2026-12-11T10:59:01.956Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，经 `sts2_package_install` 安装 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验（备份于 `STS2-MCP/.state/install-backups/STS2_Things-20261211T105259-bf4ed2`） |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.2.1-unified.zip` | `527,108,611` | `502.69 MiB` | `db2c6bc2617e7c140735e3476c2bc4d5555f1c67119d0e05e1d8a9ccbc95dc3a` |
| `STS2_Things.json` | `297` | `297 B` | `ccc14676281619ec5277ad4550c8f5456cee28e0bba9921e457711335450588e` |
| `STS2_Things.dll` | `15,657,984` | `14.93 MiB` | `04b01933f87f0e9aee8b58ab68a5c030aae727a144ce93090f7ded6a278cc035` |
| `STS2_Things.pck` | `691,559,420` | `659.52 MiB` | `f775eeb78e9e67c10ddefc13ab2d7832cb9037ca414a137d240bf8b156d3ffc9` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `48953a4843794aa53845730c91fdbfacb111c12e5b806dfc2512a5a3ed5e9a20` |
| `SHA256SUMS.txt` | `439` | `439 B` | `8ba7d8797005e90733145cbd99c60a4731dbdda4bae93b93093ce76c73d1afcf` |

- **解压四文件总大小**：`707,236,133 B`（`674.47 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`529` 模型，`7,795,200 B`，`93524ee86612bc782debe13a332008daf4ae848c8c141fb7c4bf61c898afa6d5`
  - `v115.0`：`539` 模型，`7,843,840 B`，`0b34e5b91232381f2059e8445def5ad55dcfcbbcae38e25e5b65017be8be28da`
- **构建与验证**：复用零 `.bptc.ctex` 的 `4,514` 项 `STS2_Things.pck`，`verify_project.py --pck PASS`、`verify_fmod.py PASS`、双版 `0w/0e` + `Harmony 3.2.1.0` + `SavedProperty (48 types) PASS` + `UnifiedPackageProbe (v111.1=529 / v115.0=539)` + `ThingsConfigProbe (v111.1, groups=14)` + `UnifiedStartupProbe (v111.1 全量含四标签宽度≤1121px / v115.0 -LoadOnly)` + `TwinAstrolabe (v115.0)` + `EclipseDevourer (v111.1, 0 Spine 告警)` + `v0.115.0` 隔离实机配置页四联视觉与节点几何核验（已关闭 `remaining_pids: []`）。
- **F2 反馈更新**：`dc0b9655` 已归档 `status: resolved`、`fixed_in_version: 3.2.1`；旧版 `v3.1.1.0` 报告 `cd87c64c`、`f947a07e` 已归档 `status: resolved`、`fixed_in_version: 3.2.0`；无复现日志主菜单截屏报告 `e479fbd0` 已分流 `status: needs_info`。
- **历史产物保留**：`dist/v1.25.x` – `dist/v3.2.0` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261211-v3.2.1/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
