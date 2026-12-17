# `v3.3.2` 全渠道同步发布回执（2026-12-18）

> **版本**：`3.3.2`（Tag `v3.3.2` · 源码提交 `f3b00c1363b2c1efc7f2b70a98c939d70b3d9cf5` · 基于 `v3.3.1` `b3041012` 干净隔离热修，严格排除工厂 / 充能球 / 新卡牌 WIP 内容）  
> **适配游戏版本**：`v0.111.0 / v0.111.1`（正式版）与 `v0.115.0`（测试版），单包四文件零前置依赖  
> **本地 Steam 同步安装**：`D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things\`（4/4 文件 SHA-256 与 `build/unified/` 完全一致）

---

## 一、全渠道发布核验表

| 渠道 | 目标地址 | 校验结果 | 关键回执数据 |
| --- | --- | --- | --- |
| **Steam 创意工坊** | [Item `3747607944`](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) | **PASS**（Web API 实测） | `MODUPLOADER_EXIT=0`；`file_size=730,574,673`；`hcontent_file=7576936142874272974`（旧 `3562358104833041784`）；`hcontent_preview=17898581317267969051` 未变；`time_updated=1797532868`；`visibility=0`、`banned=0`、`tags=11` |
| **GitHub 源码仓（公开 + 私有）** | [`Adnermo/STS2_Things`](https://github.com/Adnermo/STS2_Things) · `Adnermo/STS2_Things_Private` | **PASS**（双仓同步 + CI 绿灯） | `main` (`f3b00c13`) 与 `v3.3.2` 标签双仓推送完成；GitHub Actions `Source audit`（`main` Run `50127929772` & `v3.3.2` Run `50127929806`）均 `success` |
| **GitHub Release (`Latest`)** | [`releases/tag/v3.3.2`](https://github.com/Adnermo/STS2_Things/releases/tag/v3.3.2) | **PASS**（API 远端摘要比对） | `draft=false`、`prerelease=false`、`Latest=v3.3.2`；`STS2_Things-3.3.2-unified.zip`（`542,948,143` B，`sha256:ad4b8688...`）与 `SHA256SUMS.txt`（`444` B，`sha256:0682445c...`）远端摘要逐字节一致 |
| **国内直链网盘（Cloudflare R2）** | [`pan.adnermo.online/STS2_Things/v3.3.2/`](https://pan.adnermo.online/STS2_Things/v3.3.2/) | **PASS**（匿名 HEAD + 跳转实测） | 全部 8 对象（统一 ZIP、四运行文件、`release-3.3.2.md`、`SHA256SUMS.txt`、`_latest.json`）匿名 HEAD `HTTP 200` 且 `Content-Length` 逐字节一致；`/STS2_Things/latest`（`302 -> /STS2_Things/v3.3.2/`）与 `/STS2_Things/latest.zip`（`302 -> /webdav/STS2_Things/v3.3.2/STS2_Things-3.3.2-unified.zip`）跳转验真 |

---

## 二、制品与 `SHA-256` 清单

- 统一包四文件解压总计 **`730,574,673` B**（`696.73 MiB`）
- 对外更新说明：[release-3.3.2.md](release-3.3.2.md)
- F2 与 8 份玩家日志排查明细：[f2-v332-icecellar-tetra-corridor-fixes-20261218.md](../reports/f2-v332-icecellar-tetra-corridor-fixes-20261218.md)

| 文件 | 大小 (Bytes) | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.3.2-unified.zip` | `542,948,143` | `ad4b8688ebe8ed35f6bcec438a5f3dd212eeaaeb1018e6b04b5413c6b2f68215` |
| `STS2_Things.json` | `297` | `3e9fb0b469c6d8c0c08c068681a278e5be2e015dd69153eee59eed183130471b` |
| `STS2_Things.dll` | `16,083,456` | `a9fa162d387e24a33ea5599a24e36438d9e26f635c2073f6e6d4bb9c0fbc771c` |
| `STS2_Things.pck` | `714,472,488` | `21c7ff7c2d1566133f5eded4dc90ab1e12992b65e56bda3949db6c51a980f163` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `2e32b6a113b2de80d7f3bae2916c245cd434f0a4f15b7fae12b811fd5740197e` |

---

## 三、发版前双版本验收摘要

- **双版本构建与纯净基线核验**：`v115.0`（`0w/0e`、`Harmony PASS 3.3.2.0`）与 `v111.1`（`0w/0e`、`Harmony PASS 3.3.2.0`）共用独立导出的纯净 `STS2_Things.pck`（`21C7FF7C...`）；`UnifiedPackageProbe` 确认 **`v111.1=532` / `v115.0=543`**（与 `v3.3.1` 精确一致、零 WIP 模型混入），`verify_project.py PASS`、`verify_pck.gd PASS`、`verify_fmod.py PASS`、`validate_mod.py --strict PASS`、ZIP 4/4 条目 CRC 与字节级 SHA-256 全过。
- **核心回归探针**：`test-things-config.ps1`（`v115.0 -BugfixOnly groups=11` / `v111.1` 全量 `groups=27 + async=2` + 联机配置 + 共享码 + 新增冰窖贴图释放重载、四体/同类敌方能力窃取及倒地移除与 `RefoldMove` 中段保活、长廊 `SpineBody` 释放防护全部 PASS）、`test-journey-map.ps1 (v111.1)` 5/5 PASS、`test-unified-startup.ps1 (v111.1)` `models=2192` 全绿。
- **`v0.115.0` 隔离实机端到端验收**：实例 `654e6dda8035` 零报错加载 `STS2_Things v3.3.2 (v115.0)`，实机复现玩家持有窃取 `ThingsTetraRefoldPower` 迎战 `ThingsTetraConstructWeak` 全流程——击杀一阶四体后顺利重构展开二阶六体（`90/90 HP`），击杀六体后正常弹出 `NRewardsScreen` 胜利界面，实拍归档见 [`v332_live_v0115_verify_20261218.png`](../previews/v332_live_v0115_verify_20261218.png)。
- **F2 队列闭环**：Worker v2 上全部 8 条 `new` 报告已完成分流（`2` 条 `fixed_in_version = 3.3.2` 并附玩家致谢回复、`4` 条 `external_mod`、`2` 条 `not_a_bug`）。
