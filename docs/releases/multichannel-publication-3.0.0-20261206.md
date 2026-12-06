# `v3.0.0` 全渠道同步发布回执（2026-12-06）

- **发布版本**：`STS2_Things v3.0.0`（`尖塔：琐事 3.0.0 — 征程 / The Journey`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `01c0b6012d948305a0ab957f64ca9f9b33b522ca` · annotated tag `v3.0.0`（`c6fe7c21ad05a6d75ef159560be488c656e991fe`），`origin` 与 `private` 双仓逐位一致
- **发布说明**：[release-3.0.0.md](release-3.0.0.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **发布状态**：**全部 3 个远端渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成上传与独立发后复核**

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`file_size=705,967,285 B`（四文件之和逐字节一致），`hcontent_file: 8800132032338308023 → 1038746951172908369`，`hcontent_preview: 13017408422473010226 → 17898581317267969051`（青蓝 `II` `960×960`），新增 `10` 张 `v3.0.0` 展示图 / 移除 `6` 张旧图，双语简介 `4,435` 字符完全一致，保留全部 `11` 个官方标签，零强制依赖；`time_updated=1796534023` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.0 | **VERIFIED** | `isDraft=false`、`isPrerelease=false`、已标记 **`Latest`**（`2026-12-06T05:41:19Z`）；`STS2_Things-3.0.0-unified.zip`（`502,258,729 B`）服务端 `sha256` 摘要与本地完全一致；`SHA256SUMS.txt`（`439 B`）直链回读一致；GitHub Actions `Source audit` CI **`main`（`#47613919120`）与 `v3.0.0`（`#47613919075`）均 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 01c0b601...`、`refs/tags/v3.0.0 = c6fe7c21...`（fast-forward 同步，与 `origin` 逐位一致） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.0.0/ | **VERIFIED** | 目录页 `HTTP 200 OK`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.0.0/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.0.0/STS2_Things-3.0.0-unified.zip`；`_latest.json` 更新于 `2026-12-06T05:34:46.465Z` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 确认 `SlayTheSpire2` 未运行后同步 4 文件并逐文件通过 `SHA-256` 校验 |

> **注**：
> - `steamcommunity.com` 公开网页原始 `urllib` GET 触发速率限制 `HTTP 429`；条目状态、内容大小/句柄、封面句柄、标签与双语简介已通过官方 `ISteamRemoteStorage/GetPublishedFileDetails/v1` API 逐项核验，10 张新图与 6 张旧图变更已由 `ModUploader.exe`（退出码 `0`）实时日志留证（`build/workshop/20261206-v3.0.0/upload.log`）。
> - `source_assets/event_lora_training/`（`2,845` 文件 / `6.58 GB` LoRA `.safetensors` 权重）已加入 `.gitignore` 排除推送，零敏感文件（`.dev.vars` 等）入库。
> - 既有历史压缩包 `dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`，`2026-12-05 18:48:30`）保持原样未改动。
> - 旧版 `D:\Download\ModUploader-win-x64\STS2_Things-workshop` 已完整备份至 `build/workshop/20261206-v3.0.0/previous-uploader-workspace/`。

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.0-unified.zip` | `502,258,729` | `479.00 MiB` | `3ba7be91ec3ad1a1e64c684d664491d6779c17b5e45425aaed7c61d58c4515e2` |
| `STS2_Things.json` | `297` | `297 B` | `96ff9f131fae834712230a25915846d2c68a10ff7788a6fefa1fdfc0784b4972` |
| `STS2_Things.dll` | `14,014,976` | `13.37 MiB` | `7b77b2f812100452b59d2dd94c48bf3431bebeeceb027a9d2cd1b883643952e3` |
| `STS2_Things.pck` | `691,933,580` | `659.88 MiB` | `0d71f25acc9fa1d94b0f6e33cc60942b8890938c3e75009d901027f91942f2c6` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `32a617f6e1f39e76a1498058cec0c1ae93cc5e26df1da7a97d7508b86fb77ea0` |
| `SHA256SUMS.txt` | `439` | `439 B` | `ec5136b632f71735f16b63a08c1ec7eb73f581700afb1501a4391793e3debcf2` |

- **解压四文件总大小**：`705,967,285` B（`673.26 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`511` 模型，`6,974,464 B`，`8025a5f3fb093003bff9547548fef912290e337b3b1b7cc78eca9e4e350c5262`
  - `v114.0`：`521` 模型，`7,023,104 B`，`55b0d55e01d9c1b3a9abd1c3febefc128454961f1db74dc38ef75ad9a5c56bee`
- **PCK 内容校验**：`4,352` 项 `savepack`，**`0` 个 `.bptc.ctex`**，全套 `35` 轨音乐（含征程双路线 7 轨 + 休息处 1 轨 + 想象之兽 9 轨 + 日月明 7 轨）。

---

## 三、发前构建与验证摘要

1. `scripts/build-unified.ps1 -Configuration Release`：`0` 警告 `0` 错误；`UnifiedPackageProbe` 双版本通过（`v111.1` `511` 模型 / `v114.0` `521` 模型）。
2. `python scripts/verify_project.py --pck build/unified/STS2_Things.pck`：`PASS`。
3. `scripts/test-unified-startup.ps1 -TargetVersion v114.0`：`PASS`（`models=2388`，Hash `3235850801`）。
4. `scripts/test-unified-startup.ps1 -TargetVersion v111.1`：`PASS`（`models=2171`，Hash `259608082`，`potion_atlas=38`，四分页点击 `1,2,3,0,2`）。
5. ZIP 打包与 CRC 校验：`zipfile.testzip() is None`，4 个根目录平铺文件无嵌套子目录。

---

## 四、本地留证清单

`build/workshop/20261206-v3.0.0/`：
- `previous-uploader-workspace/`（`v2.1.2` 旧上传工作区完整备份）
- `workshop-before.json` / `workshop-after.json`（Steam 公开 API 发前/发后快照）
- `workshop.staged.json` / `description.bbcode.txt` / `changenote.txt`
- `upload.log`（`ModUploader.exe` 完整日志，退出码 `0`）
- `publication-report.json`（结构化全渠道发布回执）
