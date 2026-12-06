# `v3.0.2` 全渠道同步发布回执（2026-12-06）

- **发布版本**：`STS2_Things v3.0.2`（`尖塔：琐事 3.0.2`，`min_game_version: v0.111.0`，零前置依赖）
- **Git 提交 / 标签**：commit `6d90c0510a44707b1b83c872fb58faf99cc80eef`（`92` 文件，`+13,287 / -4,170`）· annotated tag `v3.0.2`（`7a955255fd831261ed5ea235305672f0db89be41`），`origin` 与 `private` 双仓逐位一致
- **发布说明**：[release-3.0.2.md](release-3.0.2.md) · 更新日志：[CHANGELOG.md](../../CHANGELOG.md)
- **专项交付**：[想象之兽性能优化与 F2 崩溃修复](../deliverables/imagination-beast-perf-and-f2-fixes-20261206.md) · [第三幕 Buff 按阶段动态说明与悬浮框裁剪](../deliverables/act3-phase-scoped-power-tooltips-20261206.md)
- **发布状态**：**全部 3 个远端渠道 + `private` 私有仓 + 本地 Steam `mods/STS2_Things` 均已完成上传与独立发后复核**

---

## 一、三渠道对外链接与复核结果

| 渠道 | 公开链接 | 发后复核结果 | 关键回执 |
| --- | --- | :---: | --- |
| **Steam 创意工坊** | https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944 | **VERIFIED** | `ID 3747607944`，`visibility=0`（公开），`banned=0`，`file_size=706,554,421 B`（四文件之和逐字节一致，`20,356,709 B` / `19.41 MiB` 增量上传，`MODUPLOADER_EXIT=0`），`hcontent_file: 2200921196034096390 → 9216789467865222402`，保留青蓝 `II` 封面（`hcontent_preview=17898581317267969051`）与 10 张展示图、11 个官方标签及双语简介（`4,436` 字符 / `6,381` UTF-8 字节逐字匹配含 `3.0.2`），未改动依赖，`time_updated=1796556887` |
| **GitHub Release（`origin`）** | https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.2 | **VERIFIED** | `isDraft=false`、`isPrerelease=false`、已标记 **`Latest`**（`2026-12-06T11:34:59Z`）；`STS2_Things-3.0.2-unified.zip`（`502,576,378 B`，资产 `#840668524`）服务端 `sha256:7df90726...` 与 `SHA256SUMS.txt`（`439 B`，资产 `#840668526`）`sha256:5aa2f7bc...` 均与本地逐位一致；GitHub Actions `Source audit` CI **`main`（`#47644214497`，`2m03s`）与 `v3.0.2`（`#47644214489`，`2m33s`）双 `success`** |
| **GitHub 私有仓（`private`）** | https://github.com/Adnermo/STS2_Things_Private | **VERIFIED** | `refs/heads/main = 6d90c051...`、`refs/tags/v3.0.2 = 7a955255...`（`git ls-remote` 确认与 `origin` 逐位一致） |
| **Cloudflare R2 网盘（FlareDrive）** | https://pan.adnermo.online/STS2_Things/v3.0.2/ | **VERIFIED** | 8/8 对象公开无鉴权 `HEAD 200` 且 `Content-Length` 精确匹配；[`latest`](https://pan.adnermo.online/STS2_Things/latest) `Location: /STS2_Things/v3.0.2/`；[`latest.zip`](https://pan.adnermo.online/STS2_Things/latest.zip) `Location: /webdav/STS2_Things/v3.0.2/STS2_Things-3.0.2-unified.zip`；`_latest.json`（`145 B`）返回 `version: "3.0.2"` / `updatedAt: "2026-12-06T11:36:33.885Z"` |
| **本地 Steam `mods/`** | `D:\Steam\steamapps\common\Slay the Spire 2\mods\STS2_Things` | **VERIFIED** | 确认 `SlayTheSpire2` 未运行后同步 4 文件并逐文件通过 `SHA-256` 校验 |

---

## 二、本次更新摘要（5 项核心变更）

1. **《想象之兽（鲸鱼 Boss）》全链路 GPU + CPU + 音频深度性能优化（F2 `#512ec1d6`）**：
   - 拆出 3 套轻量稳态着色器（`steady_starry` `395 L` / `steady_art` `754 L` / `steady_realism` `941 L`），1080p Vulkan 世界 1–6 GPU 耗时 **`0.887–1.100 ms → 0.068–0.131 ms`（`8.3×–14.0×` / `-88.0% ~ -92.8%`，`MAE=0.000%`）**；
   - 修复现实海洋 `sw_end = 4` 双倍重复 swash（精确仿射 Porter-Duff 2 趟合批）+ 预烘焙精确 `vg_hash21` 无缝 `256×256` `realism_noise_lut.png`（`compress/mode=0`），耗时 **`1.285/1.402 ms → 0.441/0.437 ms`（`-65.7% / -68.8%`）**；优化丁达尔光柱、天空/光柱遮挡剔除与转场波纹领口裁剪，跳过 7 份未用 `*_sky_flow.png`（`-13.1 MiB` 显存）；
   - 8 态舞台/配饰 CPU 合批与 `SetProcess(false)` 休眠 + 7 舞台懒挂载（ASCII 量化 + 有界字体度量缓存清零 HarfBuzz 开销、现实 `~750–950 → ~28–36` icalls 并消除 ~38 万次 `MathF.Sin` 入战卡顿、极繁万花筒 `576 → 1` icall、拼贴/立体去空刷、千禧/水墨飘带合批），并接入 `ThingsPerfProfile.IsLowPerfEnabled`；
   - 手牌叠层与音频：`NAsciiCardOverlay` 锁 `10 FPS`、去 `ThingsAsciiEncoded` 级联重算、`NScribbleSlashLayer` 休眠零分配、`ThingsDisenchantedPower` `O(1)` 弱表快路径、修复 `paint_surge` 衰减、Boss BGM 非阻塞轮询预载。
2. **修复《日 · 月 · 明》P3 燃蚀耗尽崩溃 / `NCard` 对象池二次释放（F2 `#64302603` / `#82928353` / `#10d16007`）**：`NMeltingCardOverlay.PlayMeltAway` 全档统一零回读 GPU `TryTransferFrozenViewportHost`（移除全仓唯一运行时 `ViewportTexture.GetImage()`），在 `PlayMeltAway` / `PlayStabilize` / `NCard.OnAfflictionChanged` Prefix 同步解包 `NCard.Body`，并增加 `NCardExhaustQuickVfx` 活跃守卫。
3. **修复第三幕章节音乐异步加载异常（F2 `#64302603`）**：`JourneyActMusicController` 补齐 `try/catch`、`LoadThreadedGetStatus` 预检、`IsInstanceValid` 与 `StopImmediate` 安全排空；4 套音乐控制器统一增加 `ResourceLoader.HasCached` 去重。
4. **优化《旧货回收井》（`ThingsRoadNotTaken`）选项一选牌**：切换至原生三卡横排 `CardSelectCmd.FromChooseACardScreen(..., canSkip: true)`，过滤 `DeprecatedCard`，完整保留附魔与 `FinalizeUpgradeInternal()`。
5. **第三幕 14 个怪物能力按阶段动态说明与悬浮框裁剪**（合入会话 `4659100a`）：`流笔星潮`（10 态动态描述，副框 `10→1–3/0`）、`祛魅`（`7→0`）、`日月轮替` 等 14 个能力按当前阶段动态切换，更新 17 键 `ZHS -39.6% / ENG -41.0%`（`432` 键审计 `0` 问题）。

---

## 三、全渠道一致产物与 `SHA-256`

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.2-unified.zip` | `502,576,378` | `479.29 MiB` | `7df90726c4450b891972bbc40c3f4332e734a138b77c46b5ac5f4bc661c8e8a1` |
| `STS2_Things.json` | `297` | `297 B` | `abaeb6040c28df1aeaf66bb80bc20c23068e4be57eaa3406472607eb4d1ff809` |
| `STS2_Things.dll` | `14,320,128` | `13.66 MiB` | `8ed1ec2f11f603675a3e72f4e5822a8878dc95d7cedbc510695d6d4f7a7c4ce2` |
| `STS2_Things.pck` | `692,215,564` | `660.15 MiB` | `b4a73b5997d36399c19682629e18730a8655f795145500814d01eef0dbb57184` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `dafefe29e95360d2ed6d6131f3d5fea03a0cd66be7e30f57f69f337d54f8eb70` |
| `SHA256SUMS.txt` | `439` | `439 B` | `5aa2f7bc37c40d6b2e3bb36a91a2a1fb31f1a8d6d6c4b1c705d400e0fe33e7fb` |

- **解压四文件总大小**：`706,554,421 B`（`673.82 MiB`）
- **内嵌双版本载荷**：
  - `v111.1`：`511` 模型，`7,127,040 B`，`0876c31d04b15f6e60d95b4a54bd0dc72dcbaa109d06c7acc4dbecb269234823`
  - `v114.0`：`521` 模型，`7,175,680 B`，`4ff2965b4d448cb796282f4ba8f8ef50eca452f52a5cf8c5c897384d7e1128a0`
- **PCK 内容校验**：`4,357` 项 `savepack`，**`0` 个 `.bptc.ctex`**，全套音乐分轨完整（`sun_moon=7`、`imagination=9`、`journey=8`），含 `steady=3` 稳态着色器与 `lut=2`（`frozen_voronoi_lut` + `realism_noise_lut`）。
- **发前验证**：`83/83` `.gdshader` Vulkan 1.4 & OpenGL 3.3 双后端全绿；`v114.0`/`v111.1` 双版 `0w/0e`；`verify_project.py`、`verify_fmod.py`、`SavedProperty`（47 类）、`HarmonyTargetProbe`（`3.0.2.0`）、`test-imagination-beast`（双版）、`test-sun-and-moon`（双版含 `NCardExhaustQuickVfx` 守卫）、`test-journey-events`（`4,189` 断言）、`test-journey-corridor`（`224` 断言）、`AsciiPreview`/`AsciiCardPreview`/`MaximalistPreview`/`RealismOceanPreview`/`MobilePreview`/`Act3LowPerfCompareProbe`（`17/17` 着色器）、`UnifiedPackageProbe`、`UnifiedStartupProbe`（`v114.0` `2388` 模型 Hash `3235850801` / `v111.1` `2171` 模型 Hash `259608082`）与 `ZIP_CRC_OK` 全部通过。
- **历史产物保留**：`dist/v3.0.0/STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`）、`dist/v3.0.0/STS2_Things-3.0.0-unified.zip`（`502,258,729 B`）与 `dist/v3.0.1/STS2_Things-3.0.1-unified.zip`（`502,256,251 B`）均原样未改动。

---

## 四、本地留证清单

`build/workshop/20261206-v3.0.2/`：`previous-uploader-workspace/`、`workshop-before.json`、`workshop-after.json`、`workshop.staged.json`、`description.bbcode.txt`、`changenote.txt`、`upload.log`、`publication-report.json`。
