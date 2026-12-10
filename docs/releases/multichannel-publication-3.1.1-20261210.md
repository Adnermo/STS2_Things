# `v3.1.1` 全渠道同步发布回执（2026-12-10）

- **发布版本**：`STS2_Things v3.1.1`（`尖塔：琐事 3.1.1`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `761e86dac51bdacfff1b14df55348201a4af1e47`（父提交 `d634b102184c7c6203699d7293e973989a842c99`，`74` 文件，`+2,162 / -738`）· annotated tag `v3.1.1`（`bf1f3b93e6aad8d228db69be9922dbf6cec3e354`），`origin` 与 `private` 双仓快进同步且逐位一致（零强推；未纳入独立服务 `services/text-contrib/` 与 `tools/LagavulinHatchlingRig/scratch/`）
- **发布说明**：[release-3.1.1.md](release-3.1.1.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付与报告**：[`v3.1.0` F2 玩家反馈排查与修复报告](../reports/f2-v310-bugfixes-20261210.md) · [社区贡献站首轮玩家建议采纳与《潦草涂鸦》预掷固定效果改造](../deliverables/community-feedback-round1-20261210.md) · [第三幕「征程」常规与弱怪池温和回暖平衡](../deliverables/journey-warmth-20261210.md) · [第一幕暗港精英「灵魂异鱼团」温和补强](../deliverables/soul-roes-balance-20261210.md)
- **发布状态**：**全部 3 个远端公开渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成部署与独立发后复核**。

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`result=1`，`file_size: 703,502,285 → 703,518,701 B`（四文件之和逐字节一致，`19,734,989 B` / `18.82 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 1788038489575088437 → 7899573308964148760`，保留封面（`hcontent_preview=17898581317267969051`）、11 个官方标签及双语简介（`4,634` 字符 / `6,689` UTF-8 字节逐字匹配含 `3.1.1`），简洁玩家向更新日志 `2,160` 字符（`3,192` UTF-8 字节），未改动依赖，`time_updated: 1796810919 → 1796867660`，`subscriptions=48,070` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.1.1 | **VERIFIED** | Release `#476064290`，`draft=false`、`prerelease=false`、已标记 **`Latest`**（`2026-12-10T01:56:22Z`）；`STS2_Things-3.1.1-unified.zip`（`523,957,346 B`，资产 `#858191439`）服务端 `sha256:9abfd67a...` 与 `SHA256SUMS.txt`（`439 B`，资产 `#858191437`）`sha256:f2489236...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#48452064269`）与 `v3.1.1`（`#48452064296`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 761e86da...`、`refs/tags/v3.1.1 = bf1f3b93...`（`git ls-remote` 与 `origin` 逐位一致；CI `main` `#48452078305` 与 `v3.1.1` `#48452078516` 双 `success`） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.1.1/ | **VERIFIED** | 文件夹页 `HTTP 200`；8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `302 → /STS2_Things/v3.1.1/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `302 → /webdav/STS2_Things/v3.1.1/STS2_Things-3.1.1-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.1.1"` / `updatedAt: "2026-12-10T02:00:08.350Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 实查 `SlayTheSpire2.exe` 未运行，已复制 `build/unified/` 全部 4 个终版文件并完成 `SHA-256` 逐位一致性校验 |

---

## 二、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.1.1-unified.zip` | `523,957,346` | `499.68 MiB` | `9abfd67add7e8145bcd7a096fef9d560c979137ec850e7eff0f92982780a5031` |
| `STS2_Things.json` | `297` | `297 B` | `d77a5a4059cc7a6804983b327bfa1a801c07d308c379d91be68cebef39ed2187` |
| `STS2_Things.dll` | `15,520,256` | `14.80 MiB` | `b9554ad2c5e21bc27d2161d7f59a4631beceba89e8ba5d52e07bb1e246d4ba2c` |
| `STS2_Things.pck` | `687,979,716` | `656.11 MiB` | `b4db4ea7b07ff3ce1e4aa395c172373fa44e6f2d9c5eaa4a9cecc7bec37da6f0` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `a8505113d84a35e31bac610ea09c87b523eb63ecc93f0700de8cb03c4e21d9b3` |
| `SHA256SUMS.txt` | `439` | `439 B` | `f24892366b5740be572507c5eecf761f171668f883482cd61e0d9f5dd910aed1` |

- **解压四文件总大小**：`703,518,701 B`（`670.93 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`519` 模型，`7,727,616 B`，`ec158ac5199ab683eaa4ed9e955ab5b3644413ac503766d1f62706546b1e42b1`（`UnsafeAccessorAttribute = 0`）
  - `v114.0`：`529` 模型，`7,775,232 B`，`436db57bed18d938d138cc4c0799c903fe09267b2a4240b95eccec40ba1bae09`（`UnsafeAccessorAttribute = 0`）
- **PCK 与探针校验**：`4,465` 项 `savepack`，**`0` 个 `.bptc.ctex`**，`verify_pck.gd PASS`，`verify_project.py --pck PASS`，`verify_fmod.py PASS`，双版 `Harmony 3.1.1.0` + `48` 类 `SavedProperty` 契约 + 统一包校验/双版启动 + 工坊 `BaseLib`/`RitsuLib` 互操作 + `SanguineLeech`（`1,254`）、`SunAndMoon`（含 Section 10/11）、`ImaginationBeast`（含 `ThingsDoodleCard` 3 态预掷 + ASCII 预览/GPU 基准）、`CorridorMason`、`DiningCarWaiter`（`232`）、`SoulRoes`（`119`）、`ThingsConfig`（`13` 组）全绿。
- **F2 反馈更新**：4 条已修复报告已归档 `status: resolved`、`fixed_in_version: 3.1.1`（`02272dd9`、`e9c7d118`、`949745dd`、`c86b9ded`）；2 条外部模组报告已分流 `external_mod`（`4580a403` `DanmakuSpire`、`cbc14e2f` `STS2_WineFox`）。
- **历史产物保留**：`dist/v1.25.x` – `dist/v3.1.0` 均原样未改动。

---

## 三、本地留证清单

`build/workshop/20261210-v3.1.1/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
