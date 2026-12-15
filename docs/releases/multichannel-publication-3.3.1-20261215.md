# `v3.3.1` 全渠道同步发布回执（2026-12-15）

> **版本**：`3.3.1`（Tag `v3.3.1` · 源码提交 `dbc68c5b56ab150800d957b88e38f4a057f6726b`）  
> **适配游戏版本**：`v0.111.0 / v0.111.1`（正式版）与 `v0.115.0`（测试版），单包四文件零前置依赖  
> **本地 Steam 同步安装**：`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`（4/4 文件 SHA-256 与 `build/unified/` 完全一致）

---

## 一、全渠道发布核验表

| 渠道 | 目标地址 | 校验结果 | 关键回执数据 |
| --- | --- | --- | --- |
| **Steam 创意工坊** | [Item `3747607944`](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) | **PASS**（Web API 实测） | `MODUPLOADER_EXIT=0`；`file_size=724,995,537`；`hcontent_file=3562358104833041784`（旧 `4642464445268414093`）；`hcontent_preview=17898581317267969051` 未变；`time_updated=1797323736`；`visibility=0`、`banned=0`、`tags=11` |
| **GitHub 源码仓（公开 + 私有）** | [`Adnermo/STS2_Things`](https://github.com/Adnermo/STS2_Things) · `Adnermo/STS2_Things_Private` | **PASS**（双仓同步 + CI 绿灯） | `main` (`dbc68c5b`) 与 `v3.3.1` 标签双仓推送完成；GitHub Actions `Source audit`（`main` Run `49498658742` & `v3.3.1` Run `49498658162`）均 `success` |
| **GitHub Release (`Latest`)** | [`releases/tag/v3.3.1`](https://github.com/Adnermo/STS2_Things/releases/tag/v3.3.1) | **PASS**（API 远端摘要比对） | `draft=false`、`prerelease=false`、`Latest=v3.3.1`；`STS2_Things-3.3.1-unified.zip`（`542,858,565` B，`sha256:bb76c215...`）与 `SHA256SUMS.txt`（`444` B，`sha256:26b2324a...`）远端摘要逐字节一致 |
| **国内直链网盘（Cloudflare R2）** | [`pan.adnermo.online/STS2_Things/v3.3.1/`](https://pan.adnermo.online/STS2_Things/v3.3.1/) | **PASS**（匿名 HEAD + 跳转实测） | 全部 8 对象（统一 ZIP、四运行文件、`release-3.3.1.md`、`SHA256SUMS.txt`、`_latest.json`）匿名 HEAD `HTTP 200` 且 `Content-Length` 逐字节一致；`/STS2_Things/latest`（`302 -> /STS2_Things/v3.3.1/`）与 `/STS2_Things/latest.zip`（`302 -> /webdav/STS2_Things/v3.3.1/STS2_Things-3.3.1-unified.zip`）跳转验真 |

---

## 二、制品与 `SHA-256` 清单

- 离线归档：`dist/v3.3.1/STS2_Things-3.3.1-unified.zip`（解压四文件合计 **`724,995,537` B** / `691.41 MiB`）
- 发布说明：[release-3.3.1.md](release-3.3.1.md)
- F2 与日志排查明细：[f2-v331-atlas-drain-and-logs-20261215.md](../reports/f2-v331-atlas-drain-and-logs-20261215.md)

| 文件 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.3.1-unified.zip` | `542,858,565` | `bb76c21531757cdd40141254a0c952b723ebb2dd5ec0afea125f01610a0a8e99` |
| `STS2_Things.json` | `297` | `8ebe72d5855637dad23a0524c0b813e958dc47bafe38d3b0ac6660955397b5d3` |
| `STS2_Things.dll` | `16,073,216` | `37e3bbc109377f10f70652653d00cae2da761c6b92ca49cfc023ca23b95d109a` |
| `STS2_Things.pck` | `708,903,592` | `af0a4c76699b22f37d8106a2c49716759e9dfc2edbddf242d7a6d17e83b7d975` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `696569fbc484ec9bb6b92c589262fba462e8e489797a955ff27067fe3b07a385` |

---

## 三、发版前双版本验收摘要

- **双版本构建与统一引导**：`v115.0`（`0w/0e`、`Harmony PASS 3.3.1.0`）与 `v111.1`（`0w/0e`、`Harmony PASS 3.3.1.0`）共用 `STS2_Things.pck`（`AF0A4C76...`）；`UnifiedPackageProbe`（`v111.1=532` / `v115.0=543`）、`verify_project.py --pck PASS`、`verify_pck.gd PASS`、`verify_fmod.py PASS`、`validate_mod.py --strict PASS`、ZIP 4/4 条目逐字节 SHA-256 校验通过。
- **核心专项回归**：`test-things-config.ps1`（`v115.0 -BugfixOnly groups=9` + `GOD_BYRD_WEIGHTED_VERIFY` / `v111.1` 全量 `groups=25 + async=1` + MP + 共享码 + 僵死令牌排空与 `intent_atlas` 预热 PASS）、`test-bug-reports.ps1`（双版各 `67` 断言 PASS，含延迟不同步对齐 3 用例）、`test-unified-startup.ps1`（`v111.1` `models=2192` + 38 药水 + 4 标签 UI 全绿，`v115.0` `models=2411` + 28 深处事件通过）、`test-journey-map.ps1`（`v111.1` 5/5 PASS）、`test-snapping-jaxtree.ps1`（`v115.0: 180` / `v111.1: 171` PASS）。
- **`v0.115.0` 隔离实机验收**：实例 `317e761d4e94` 零报错加载 `STS2_Things v3.3.1 (v115.0)`（13 组图集含 `intent_atlas 310 sprites` 零缺图告警），实机切入《闪光贾克斯树》新战斗背景（攻击 `14` + 虚弱意图清晰、古藤残碑林隙完好）及第三幕列车遭遇《雾号信号守》均零异常，实拍存档见 [`v331_live_v0115_verify_20261215.png`](../previews/v331_live_v0115_verify_20261215.png)，验收后实例已干净关闭。
