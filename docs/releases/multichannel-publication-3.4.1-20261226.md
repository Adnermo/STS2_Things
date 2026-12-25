# `v3.4.1` 全渠道同步发布回执（2026-12-26）

> **版本**：`3.4.1`（Tag `v3.4.1` · 源码提交 `de01c4f8d9bde9ebaf22d2fa19bb3e01ee8657ab` · 基于 `v3.4.0` `a922cb0c` 干净隔离工作树构建，严格排除未合入的第一幕构装工厂与算力球/算力扩张 WIP 内容）  
> **适配游戏版本**：`v0.111.0 / v0.111.1`（正式版）与 `v0.115.0`（测试版），单包四文件零前置依赖  
> **本地 Steam 同步安装**：`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`（4/4 文件 SHA-256 与 `build/unified/` 完全一致）

---

## 一、全渠道发布核验表

| 渠道 | 目标地址 | 校验结果 | 关键回执数据 |
| --- | --- | --- | --- |
| **Steam 创意工坊** | [Item `3747607944`](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) | **PASS**（Web API 实测） | `MODUPLOADER_EXIT=0`（增量上传 `20,317,893` B / `25s`）；`file_size=735,759,957`（四文件之和逐字节一致）；`hcontent_file=4103481132058941041`（旧 `3781678245813070265`）；`hcontent_preview=17898581317267969051` 未变；`time_updated=1798220473`；`visibility=0`、`banned=0`、`tags=11`、`has_341_desc=true`、`has_340_desc=false`、`subscriptions=76,297` |
| **GitHub 源码仓（公开 + 私有）** | [`Adnermo/STS2_Things`](https://github.com/Adnermo/STS2_Things) · `Adnermo/STS2_Things_Private` | **PASS**（双仓同步 + CI 绿灯） | `main` (`de01c4f8`) 与 `v3.4.1` 标签双仓推送完成；GitHub Actions `Source audit`（`main` Run `51823404363` & `v3.4.1` Run `51823404239`）均 `success` |
| **GitHub Release (`Latest`)** | [`releases/tag/v3.4.1`](https://github.com/Adnermo/STS2_Things/releases/tag/v3.4.1) | **PASS**（API 远端摘要比对） | `draft=false`、`prerelease=false`、`Latest=v3.4.1`；`STS2_Things-3.4.1-unified.zip`（`547,859,499` B，`sha256:8dab4594...`）与 `SHA256SUMS.txt`（`444` B，`sha256:5ecadf34...`）远端摘要逐字节一致 |
| **国内直链网盘（Cloudflare R2）** | [`pan.adnermo.online/STS2_Things/v3.4.1/`](https://pan.adnermo.online/STS2_Things/v3.4.1/) | **PASS**（匿名 HEAD + 跳转实测） | 全部 8 对象（统一 ZIP、四运行文件、`release-3.4.1.md`、`SHA256SUMS.txt`、`_latest.json`）匿名 HEAD `HTTP 200` 且 `Content-Length` 逐字节一致；`/STS2_Things/latest`（`302 -> /STS2_Things/v3.4.1/`）与 `/STS2_Things/latest.zip`（`302 -> /webdav/STS2_Things/v3.4.1/STS2_Things-3.4.1-unified.zip`）跳转验真 |

---

## 二、制品与 `SHA-256` 清单

- 统一包四文件解压总计 **`735,759,957` B**（`701.68 MiB`）
- 对外更新说明：[release-3.4.1.md](release-3.4.1.md)
- 技术排查与普查报告：[v341-event-safe-exit-and-christmas-window-20261226.md](../reports/v341-event-safe-exit-and-christmas-window-20261226.md)

| 文件 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.4.1-unified.zip` | `547,859,499` | `8dab4594abf6152cf5de9847d80000972af55d2cef93f0520f753cd2f3e34f8e` |
| `STS2_Things.json` | `297` | `b46febd5a4911ed4df44335e715692f54aaf79a2f23dc361f1c37562f6fe1c4a` |
| `STS2_Things.dll` | `16,310,272` | `c8fd8c9c1c0fe96692fbab9d8c325044598a5fe61d05c6231ec0617cbe6a61f9` |
| `STS2_Things.pck` | `719,430,956` | `68b3f8927a1a24b7e51585c221ec53e48c512edef17d04139bdd2cbe41256a6c` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `bb2ee54170cf1152dd0980c1541dfb70a5175aabba94268fb9181df62c271d46` |

---

## 三、发版前双版本与探针验收摘要

- **双版本构建与零泄漏隔离核验**：`v115.0`（`0w/0e`、`Harmony PASS 3.4.1.0`、`SavedProperty 49 types`、`verify_pck.gd PASS`）与 `v111.1`（`0w/0e`、`Harmony PASS 3.4.1.0`、`SavedProperty 49 types`）共用全新导出的纯净 `STS2_Things.pck`（`68B3F892...`）；`UnifiedPackageProbe` 确认 **`v111.1=533` / `v115.0=544`**（与 `v3.4.0` 严格一致，零构装工厂/算力球模型混入）；`events.json` 中英 `1,846/1,846` 键完全对称；`verify_project.py --pck PASS`；ZIP 4/4 CRC 与字节级 SHA-256 全过。
- **全套回归探针全绿**：`UnifiedStartupProbe (v111.1)` `models=2193 PASS`；`DepthsRiskEventsProbe (v115.0)` **`2,004` 断言 PASS**（含 7 血 0 药水《会咬人的宝箱》安全离开与《遗物工坊》0 伤 `LEAVE_SAFE` 回归）；`JourneyEventsProbe (v115.0)` **`4,301` 断言 PASS**（含《晨昏分界线》《日食下的日晷》《漏风的拱窗》低血/低上限安全离开回归）；`ChristmasHatProbe`（`v115.0` **`173`** / `v111.1` **`169`** 断言，含 11 项 12/25–12/26 日期边界 + 74 标准怪 + 4 巨型 Boss）PASS。
- **F2 队列核查**：`reports.adnermo.online` 全链路健康（`/health` `200`、`/api/reports` 校验正常、`/api/reports/status` `200`），12 月 24–26 日 `0` 新增上报，并将遗留队首的外部模组重复报告 `564155ea` 分流为 `duplicate`（关联 `df7edecf`）。
