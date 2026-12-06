# `v3.0.1` 全渠道同步发布回执（2026-12-06）

- **发布版本**：`STS2_Things v3.0.1`（`尖塔：琐事 3.0.1`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `7a11b97d446fc4f2170645a8a98d6ca34830593f` · annotated tag `v3.0.1`（`988b140c9566fa310ca2a37676d24c6b55df76d3`），`origin` 与 `private` 双仓逐位一致
- **发布说明**：[release-3.0.1.md](release-3.0.1.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **发布状态**：**全部 3 个远端渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成上传与独立发后复核**

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`file_size=705,924,581 B`（四文件之和逐字节一致，`17.7 MB` 增量上传），`hcontent_file: 1038746951172908369 → 2200921196034096390`，保留青蓝 `II` 封面（`hcontent_preview=17898581317267969051`）与 10 张展示图、11 个官方标签及双语简介（`4,435` 字符精确匹配含 `3.0.1`），`time_updated=1796547526` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.1 | **VERIFIED** | `isDraft=false`、`isPrerelease=false`、已标记 **`Latest`**（`2026-12-06T09:11:58Z`）；`STS2_Things-3.0.1-unified.zip`（`502,256,251 B`）服务端 `sha256:b9e086fb...` 摘要与本地完全一致；GitHub Actions `Source audit` CI **`main`（`#47630586577`，`1m14s`）与 `v3.0.1`（`#47630587003`，`1m18s`）均 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 7a11b97d...`、`refs/tags/v3.0.1 = 988b140c...`（fast-forward 同步，与 `origin` 逐位一致） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.0.1/ | **VERIFIED** | 8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) 重定向 `→ /STS2_Things/v3.0.1/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) 重定向 `→ /webdav/STS2_Things/v3.0.1/STS2_Things-3.0.1-unified.zip`；`_latest.json` 返回 `3.0.1` / `updatedAt: 2026-12-06T09:19:25.259Z` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 确认 `SlayTheSpire2` 未运行后同步 4 文件并逐文件通过 `SHA-256` 校验 |

---

## 二、本次更新摘要（5 项面向玩家变更）

1. **《旧货回收井》（`ThingsRoadNotTaken`）选牌崩溃修复**：`ThrowingPlayerChoiceContext → BlockingPlayerChoiceContext`（修复 F2 `65d5adb9` / `63663858` `NotImplementedException`），并加入 `verify_project.py` 全仓静态门禁。
2. **《收音水母》（`ThingsRadioJellyfish`）限张重做**：改为仅计攻/技固定计数上限（开局 `2` 张，每次 `调频 +1`），不再计能力牌、移除 `频蚀`，固定 `8/10` 伤与 `10/14` 格挡（`136/152` HP）。
3. **第二幕「深处」& 盛碗虫始祖柔和平衡**：伤害下调约 `-8%~-14%`、血量 `-6%~-9%`、`FleetingEcho` `-16.7%/-17.2%`、4 位 Boss 恐惧额外血量减半。
4. **第三幕非 Boss 怪物能力描述精简**：精简 `29` 个能力 / `168` 键（`ZHS -36.2%` / `ENG -36.3%`）。
5. **《独件奇珍》（`ThingsOneItemCurio`）迁至第三幕**（`Glory` + `ThingsJourney`）。

---

## 三、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.1-unified.zip` | `502,256,251` | `478.99 MiB` | `b9e086fb1d4ed9b342ef9b5699ddb16725cae5aef01bb1efe1bd8220a9e773fb` |
| `STS2_Things.json` | `297` | `297 B` | `b0343c698991c3cca42647192773a961b85dddaee13dd5c0eef887e5ebad6a4d` |
| `STS2_Things.dll` | `14,012,928` | `13.36 MiB` | `6d408f70bb85260ce5752edb4c643ff5175668bd86e81a41ef190a04e6be29f8` |
| `STS2_Things.pck` | `691,892,924` | `659.84 MiB` | `eed21eaf6ac123906eaa866c680401541f5102ed5e79afd25acd93f141d129fa` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `3fe2acb5181655c1e71be83731e3fb046bb5162d9e13337590c7983c12ec9ad1` |
| `SHA256SUMS.txt` | `439` | `439 B` | `69944b1347206d26e0674de17f2be0dd0d8399ebb4f87ee6de96f9f742984b7b` |

- **解压四文件总大小**：`705,924,581 B`（`673.22 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`511` 模型，`6,973,440 B`，`e609d555ea9fac1fa60e372a0304e3a5d073dac3c141c655dfbc7454151b8a4a`
  - `v114.0`：`521` 模型，`7,022,080 B`，`70d296618ff3f7908a0b97932388883c3c4c4f6b1a920f7af9af2eacc6e05158`
- **PCK 内容校验**：`4,352` 项 `savepack`，**`0` 个 `.bptc.ctex`**，全套音乐分轨完整（`sun_moon=7`、`imagination=9`、`journey=8`）。
- **发前验证**：双版 `0w/0e`、`verify_project.py` & `verify_fmod.py` PASS、`JourneyEventsProbe`（`v114.0`，`4,188` 断言）PASS、`UnifiedPackageProbe` PASS、`UnifiedStartupProbe`（`v114.0` `2388` 模型 / `v111.1` `2171` 模型，`depths_events=28`）PASS、`ZIP_CRC_OK`。
- **历史产物保留**：`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）与 `dist/v3.0.0/STS2_Things-3.0.0-unified.zip`（`502,258,729 B`）原样未改动。

---

## 四、本地留证清单

`build/workshop/20261206-v3.0.1/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
