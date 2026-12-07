# `v3.0.4` 全渠道同步发布回执（2026-12-07）

- **发布版本**：`STS2_Things v3.0.4`（`尖塔：琐事 3.0.4`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `814b23e456a25c09ba4f797720cb841553f8c564`（父提交 `b5d04dee466aee251e7be73ff844547b1c34ddd9`，`310` 文件，`+23,444 / -8,014`，与 `Q-xuan` PR #4/#5 提交零重叠抖动）· annotated tag `v3.0.4`（`6587d704e474f46735b0da5e3a6b7499cf38f5b5`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推）
- **发布说明**：[release-3.0.4.md](release-3.0.4.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付与报告**：[第三幕低性能模式默认开启与演出补回](../deliverables/act3-low-perf-default-and-content-restore-20261207.md) · [诈降状态机/PR/F2 修复报告](../reports/surrender-pr-and-f2-fixes-20261207.md) · [第二幕 Spine V3](../deliverables/act2-spine-v3-anti-cheapness-20261207.md) · [二/三幕战斗文本精简](../deliverables/act2-act3-combat-text-condense-20261207.md) · [第三幕 6 精英回调](../deliverables/journey-elites-balance-20261207.md) · [铁路专属宝箱《海风黄铜行李箱》](../deliverables/journey-rail-treasure-chest-20261207.md) · [遗物/药水画风规范与提示词库](../deliverables/relic-and-potion-prompt-guidelines-20261207.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 680,649,149 → 683,845,621 B`（四文件之和逐字节一致，`57,590,053 B` / `54.92 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 6318213829465685794 → 8112211221471548099`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,457` 字符 / `6,415` UTF-8 字节逐字匹配含 `3.0.4`），更新日志 `3,811` 字符（`5,707` UTF-8 字节），未改动依赖，`time_updated: 1796579260 → 1796631568`，`subscriptions=37,850` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.4 | **VERIFIED** | Release `#471984150`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-07T08:26:24Z`）；`STS2_Things-3.0.4-unified.zip`（`505,773,457 B`，资产 `#844563488`）服务端 `sha256:05ee2a5c...` 与 `SHA256SUMS.txt`（`444 B`，资产 `#844563485`）`sha256:cba5835c...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#47778643627`）与 `v3.0.4`（`#47778644017`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 814b23e4...`、`refs/tags/v3.0.4 = 6587d704...`（`git ls-remote` 与 `origin` 逐位一致；PR #5 `84977a6b` + 精修 `05e3a692` + PR #4 精选 `b5d04dee` 完整保留；CI `main` `#47778730466` 与 `v3.0.4` `#47778727524` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.0.4/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.0.4/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.0.4/STS2_Things-3.0.4-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.0.4"` / `updatedAt: "2026-12-07T08:37:41.819Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，已复制 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验 |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.4-unified.zip` | `505,773,457` | `482.34 MiB` | `05ee2a5c3902d94104f094cb68abb764e011a66a8312a87d719204e4ac2e6b64` |
| `STS2_Things.json` | `297` | `297 B` | `89a2e248cfea2c4ce87d216b5f036898d71258039c0d5dd65cb88ed8a5c38b48` |
| `STS2_Things.dll` | `14,549,504` | `13.88 MiB` | `83438ac571877349415e4173177c016b1915a01d82d52aff23d5ec03a8714d8b` |
| `STS2_Things.pck` | `669,277,388` | `638.27 MiB` | `06ea8697f0b49be4afacb1f8b9271fef1bb8ac21e9a5ff70c244850d36e47bb3` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `52ab65c69e97347ccffcc56ea7206a273667c5a03f69df642d4f713d5ed1b91e` |
| `SHA256SUMS.txt` | `444` | `444 B` | `cba5835c4b6ff0c00bd49e62b58a8399159c52faefe1fedb552f11f55e021b5c` |

- **解压四文件总大小**：`683,845,621 B`（`652.17 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`511` 模型，`7,241,728 B`，`29392303af7e7581cf4ad2757a3e2b8d05cb2d4deb5349dfe896bcddfe80aa29`
  - `v114.0`：`521` 模型，`7,290,368 B`，`2df84c2af03f3034ade8ed90c28c163baf05c84d81e33f76c2b9857dde46020f`
- **PCK 内容校验**：`4,400` 项 `savepack`（较 `v3.0.3` `+44`），**`0` 个 `.bptc.ctex`**，`17` 套 `*_lowperf` + `2` 套 `*_mobile` + `3` 套 `steady` 着色器、`2` 张 LUT、`15` 张铁路宝箱分层贴图、`4` 条 QOA 开箱音效、全套音乐分轨（`sun_moon=7` / `imag=9` / `journey=8`），零 Godot 导入/导出 `ERROR/WARNING`。
- **F2 反馈更新**：`cb9bf731`、`27775660`、`c20a032c` 已升级为 `fixed_in_version: 3.0.4`（另 5 条 `external_mod` 与 1 条 `3.0.2` 已完成分流）。*注：`services/bug-reports` 中的 `readBoundedBytes` 已合入仓库并通过 `13/13` 单测，线上 Cloudflare Worker 如需生效请另行执行 `wrangler deploy`。*
- **历史产物保留**：`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）、`dist/v3.0.0/STS2_Things-3.0.0-unified.zip`（`502,258,729 B`）、`dist/v3.0.1/STS2_Things-3.0.1-unified.zip`（`502,256,251 B`）、`dist/v3.0.2/STS2_Things-3.0.2-unified.zip`（`502,576,378 B`）与 `dist/v3.0.3/STS2_Things-3.0.3-unified.zip`（`503,373,093 B`）均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261207-v3.0.4/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
