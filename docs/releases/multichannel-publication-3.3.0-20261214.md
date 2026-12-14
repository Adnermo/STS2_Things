# `v3.3.0` 全渠道同步发布回执（2026-12-14）

> **版本**：`3.3.0`（Tag `v3.3.0` · 源码提交 `a3daad7288f2f98da97eabc8604d550b703ccd92`）  
> **适配游戏版本**：`v0.111.0 / v0.111.1`（正式版）与 `v0.115.0`（测试版），单包四文件零前置依赖  
> **本地 Steam 同步安装**：`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`（4/4 文件 SHA-256 与 `build/unified/` 完全一致）

---

## 一、全渠道发布核验表

| 渠道 | 目标地址 | 校验结果 | 关键回执数据 |
| --- | --- | --- | --- |
| **Steam 创意工坊** | [Item `3747607944`](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) | **PASS**（Web API 实测） | `MODUPLOADER_EXIT=0`；`file_size=711,863,973`；`hcontent_file=4642464445268414093`（旧 `7057248584608897648`）；`hcontent_preview=17898581317267969051` 未变；`time_updated=1797245180`；`visibility=0`、`banned=0`、`tags=11` |
| **GitHub 源码仓（公开 + 私有）** | [`Adnermo/STS2_Things`](https://github.com/Adnermo/STS2_Things) · `Adnermo/STS2_Things_Private` | **PASS**（双仓同步 + CI 绿灯） | `main` (`a3daad72`) 与 `v3.3.0` 标签双仓推送完成；GitHub Actions `Source audit`（Run `49268036272`）`success` |
| **GitHub Release (`Latest`)** | [`releases/tag/v3.3.0`](https://github.com/Adnermo/STS2_Things/releases/tag/v3.3.0) | **PASS**（API 远端摘要比对） | `isDraft=false`、`isPrerelease=false`、`Latest=v3.3.0`；`STS2_Things-3.3.0-unified.zip`（`530,186,821` B，`sha256:5b9a83d4...`）与 `SHA256SUMS.txt`（`444` B）远端摘要逐字节一致 |
| **国内直链网盘（Cloudflare R2）** | [`pan.adnermo.online/STS2_Things/v3.3.0/`](https://pan.adnermo.online/STS2_Things/v3.3.0/) | **PASS**（匿名 HEAD + 跳转实测） | 全部 8 对象（统一 ZIP、四运行文件、`RELEASE_NOTES.md`、`SHA256SUMS.txt`、`_latest.json`）匿名 HEAD `HTTP 200` 且 `Content-Length` 逐字节一致；`/STS2_Things/latest` 与 `/STS2_Things/latest.zip` 均 `302` 指向 `v3.3.0` |

---

## 二、制品与 `SHA-256` 清单

- 离线归档：`dist/v3.3.0/STS2_Things-3.3.0-unified.zip`（解压四文件合计 **`711,863,973` B** / `678.89 MiB`）
- 发布说明：[release-3.3.0.md](release-3.3.0.md)

| 文件 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.3.0-unified.zip` | `530,186,821` | `5b9a83d4edb6d7aca5a305f5644a204526f49b5d5dc8867965d8b45f8f0f8a13` |
| `STS2_Things.json` | `297` | `7756c72b112db4b0530cd3a9cb0da21088ce2b996d1e740429ac85246c564e02` |
| `STS2_Things.dll` | `15,818,240` | `5255352739f828afd1c5433351e3b775f05d5699e40b84bde14b482996ea34cd` |
| `STS2_Things.pck` | `696,027,004` | `b6ccb8e297f6cf7f864255c6377a090939f4498270afa6ea2c97d96e9b7c7048` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `0651926bbf4b8d31189b3a1fdf872cba01e369c96ad9730c56c3a1160ea6fe61` |

---

## 三、发版前双版本验收摘要

- **双版本构建与统一引导**：`v115.0`（`0w/0e`、`Harmony PASS 3.3.0.0`）与 `v111.1`（`0w/0e`、`Harmony PASS 3.3.0.0`）共用 `STS2_Things.pck`（`B6CCB8E2...`）；`UnifiedPackageProbe`（`v111.1=532` / `v115.0=543`）、`verify_project.py --pck PASS`、`verify_fmod.py PASS`、`validate_mod.py --strict PASS`。
- **核心专项回归**：`test-journey-map.ps1`（`v111.1` 5/5 PASS，20 种子均值：全图 `98.5` 格，宝箱 `13.9` 格双整行必经，内格火堆 `15.7` 格 + 顶行约 `21.9%`，问号 `27.9` 格 / 内格 `38.6%`，普通战 `25.4%`，`replaceTreasureWithElites` 同步双行替换精英）、`test-snapping-jaxtree.ps1`（`v115.0: 169` / `v111.1: 160` PASS）、`test-things-config.ps1`（`v115.0` `groups=8` + `GOD_BYRD_WEIGHTED_VERIFY` / `v111.1` `groups=24 + async=1` + MP + 共享码 PASS）、`test-unified-startup.ps1`（`v111.1` 38 药水 + 4 标签 UI 全绿，`v115.0` `models=2411` 加载与 Neow/深处事件全绿）。
- **`v0.115.0` 隔离实机验收**：实例 `c4feef0a4e16` 零报错加载 `STS2_Things v3.3.0 (v115.0)`（`0` 缺失图集警告），实机进入《闪光贾克斯树》首回合战斗（Spine `8/8`、开局 `1` 脆弱与 `14 + 虚弱` 意图正常），实拍存档见 [`v330_live_v0115_verify_20261214.png`](../previews/v330_live_v0115_verify_20261214.png)，验收后实例已干净关闭。
