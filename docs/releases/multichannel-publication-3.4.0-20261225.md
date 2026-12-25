# `v3.4.0` 全渠道同步发布回执（2026-12-25）

> **版本**：`3.4.0`（Tag `v3.4.0` · 源码提交 `16d7eb1e1810b895bf54e05420578e60af85d435` · 基于 `v3.3.2` `498f0fa8` 干净隔离工作树构建，严格排除未合入的第一幕构装工厂与算力球/算力扩张 WIP 内容）  
> **适配游戏版本**：`v0.111.0 / v0.111.1`（正式版）与 `v0.115.0`（测试版），单包四文件零前置依赖  
> **本地 Steam 同步安装**：`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`（4/4 文件 SHA-256 与 `build/unified/` 完全一致）

---

## 一、全渠道发布核验表

| 渠道 | 目标地址 | 校验结果 | 关键回执数据 |
| --- | --- | --- | --- |
| **Steam 创意工坊** | [Item `3747607944`](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) | **PASS**（Web API 实测） | `MODUPLOADER_EXIT=0`（增量上传 `34,839,445` B / `22s`）；`file_size=735,755,557`（四文件之和逐字节一致）；`hcontent_file=3781678245813070265`（旧 `7576936142874272974`）；`hcontent_preview=17898581317267969051` 未变；`time_updated=1798161504`；`visibility=0`、`banned=0`、`tags=11`、`has_340_desc=true`、`subscriptions=74,519` |
| **GitHub 源码仓（公开 + 私有）** | [`Adnermo/STS2_Things`](https://github.com/Adnermo/STS2_Things) · `Adnermo/STS2_Things_Private` | **PASS**（双仓同步 + CI 绿灯） | `main` (`16d7eb1e`) 与 `v3.4.0` 标签双仓推送完成；GitHub Actions `Source audit`（`main` Run `51688198433` & `v3.4.0` Run `51688198642`）均 `success` |
| **GitHub Release (`Latest`)** | [`releases/tag/v3.4.0`](https://github.com/Adnermo/STS2_Things/releases/tag/v3.4.0) | **PASS**（API 远端摘要比对） | `draft=false`、`prerelease=false`、`Latest=v3.4.0`；`STS2_Things-3.4.0-unified.zip`（`547,859,027` B，`sha256:88c211a1...`）与 `SHA256SUMS.txt`（`444` B，`sha256:7af8ad37...`）远端摘要逐字节一致 |
| **国内直链网盘（Cloudflare R2）** | [`pan.adnermo.online/STS2_Things/v3.4.0/`](https://pan.adnermo.online/STS2_Things/v3.4.0/) | **PASS**（匿名 HEAD + 跳转实测） | 全部 8 对象（统一 ZIP、四运行文件、`release-3.4.0.md`、`SHA256SUMS.txt`、`_latest.json`）匿名 HEAD `HTTP 200` 且 `Content-Length` 逐字节一致；`/STS2_Things/latest`（`302 -> /STS2_Things/v3.4.0/`）与 `/STS2_Things/latest.zip`（`302 -> /webdav/STS2_Things/v3.4.0/STS2_Things-3.4.0-unified.zip`）跳转验真 |

---

## 二、制品与 `SHA-256` 清单

- 统一包四文件解压总计 **`735,755,557` B**（`701.67 MiB`）
- 对外更新说明：[release-3.4.0.md](release-3.4.0.md)
- F2 与玩家日志 6 项修复明细：[f2-and-logs-fixes-20261225.md](../reports/f2-and-logs-fixes-20261225.md)

| 文件 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.4.0-unified.zip` | `547,859,027` | `88c211a175ea8ebb9b0ab1f396d9b8a6ea226a07b6e57861fb08cefac40bcf59` |
| `STS2_Things.json` | `297` | `27f128ea5847c2831b6e5cc129ce7c95b2211aef147b661e0b0a42f0048471f1` |
| `STS2_Things.dll` | `16,308,224` | `636560887a1e80ca5f2b399ff1c21f203d07b97d768961753934f1837731fbdb` |
| `STS2_Things.pck` | `719,428,604` | `84cd59bd3cefac41ee67bd75f54b580769fa2213f558eadef87c60282cb80b3f` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `ca3fcc78d751c8fc0f7914b0a30131453445df14564ca2b66829caf555a75ef7` |

---

## 三、发版前双版本与实机验收摘要

- **双版本构建与零泄漏隔离核验**：`v115.0`（`0w/0e`、`Harmony PASS 3.4.0.0`）与 `v111.1`（`0w/0e`、`Harmony PASS 3.4.0.0`）共用独立导出的纯净 `STS2_Things.pck`（`84CD59BD...`）；`UnifiedPackageProbe` 确认 **`v111.1=533` / `v115.0=544`**（相对 `v3.3.2` `532/543` 严格仅新增 `ThingsShopStamp` +1 模型，零构装工厂/算力球模型混入）；17 张双语本地化表 `4,274/4,274` 键完全对称；`verify_project.py --pck PASS`、`verify_pck.gd PASS`、`verify_fmod.py PASS`、Worker 单测 `20/20 PASS`、ZIP 4/4 CRC 与字节级 SHA-256 全过。
- **全套双版本探针回归**：`UnifiedStartupProbe (v111.1)` `models=2193 PASS`；`ThingsConfigProbe`（`v115.0 -BugfixOnly` / `-BugfixAsyncOnly` & `v111.1` 全量 `groups=29 + async=5` + 碎瓷护剂 6 例）PASS；`BaseLibBridgeProbe (v111.1)` PASS；`DepthsProbe --loc-sweep-only (v115.0)` **`7,501` 断言 PASS**（覆盖全部非工厂 Buff/卡牌/事件/遗物/药水）；`ChristmasHatProbe`（`v115.0` `170` / `v111.1` `166` 断言，74 标准怪 + 4 巨型 Boss）PASS；`BugReportProbe`（`v115.0` `205` / `v111.1` `205`）PASS；`QuirkyHopperProbe (v115.0)` PASS；`JourneyEventsProbe (v115.0)` `4,291` PASS；`DepthsRiskEventsProbe (v115.0)` `1,872` PASS；`FiveEventsProbe (v111.1)` PASS；`HiveDepthsEventsProbe (v111.1)` PASS；`Act1MinigameEventsProbe (v111.1)` `1,536` PASS；`TetraConstruct (v115.0)` PASS；`ChromaticSlime (v115.0)` `201` PASS；`SnappingJaxtree (v115.0)` `180` PASS；`JourneyMap (v111.1)` `5/5` PASS。
- **`v0.115.0` 隔离实机端到端验收**：实例 `2fb7371f3eed` 零模组报错加载 `STS2_Things v3.4.0 (v115.0)` 与全部 `16+16` 张双语表，实机进入第三幕「征程」长廊星夜战斗遭遇 `THINGS_TETRA_CONSTRUCT_WEAK`，12/25 圣诞帽自动挂载渲染无误，实拍归档见 [`v340_live_v0115_verify_20261225.png`](../previews/v340_live_v0115_verify_20261225.png)。
- **F2 致谢通知闭环**：Worker v2 上 3 条已修复报告（`c12c58af` 皮草大衣 vs 四体/异彩史莱姆、`95b1a67f` 集章册提前完成与残留、`1eb77c42` 第三幕列车遭遇第三方背景遮挡）均已标记 `status = fixed_in_version`、`fixed_in_version = 3.4.0` 并附玩家致谢回复。
