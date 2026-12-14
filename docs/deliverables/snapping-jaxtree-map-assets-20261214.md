# 第一幕 Boss《闪光贾克斯树》原版风味地图节点与历史头像重制交付 (`2026-12-14`)

- **交付日期**：`2026-12-14`
- **归属模块**：`ThingsSnappingJaxtreeBossEncounter`（Act 1A `Overgrowth` 繁茂丛林 Boss 节点与顶栏 / 生涯记录头像）
- **版本与改动边界**：保持 `v3.2.3`、**100% 零 `#if`**；仅替换贾克斯树 4 枚地图/历史记录贴图及其 `.import` 缓存并保存原始生图于 `source_assets/monsters/snapping_jaxtree/`，未触碰 Steam `mods/`、`dist/` 或无关资产。

---

## 1. 成品（Finished Artifacts）：原版风味大地图双贴图与 `88×88` 徽章对位实测

针对旧版 `snapping_jaxtree_boss_icon.png` 实墨占比过低（仅 `15.7%`）、充满铜版细密木纹排线且主体为对称橡树配刺果、历史记录缩略图过暗发糊（亮度 `13.4`）的问题，全面对齐原版 `STS2-V111` `Overgrowth` Boss（`the_kin` / `waterfall_giant` / `vantom` / `ceremonial_beast`）及模组同章 Boss（`origin_fogmog` / `scale_beetle`）重制两套双贴图资产：

- **地图节点双贴图（`352×300` RGBA，RGB 全白 `255,255,255` + Alpha 通道编码）**：
  - [`images/map/snapping_jaxtree_boss_icon.png`](../../images/map/snapping_jaxtree_boss_icon.png)（`13,229` B）：实体墨印实占 **`30.5%`**（精准落入原版 `the_kin 27.4%`、`waterfall_giant 29.5%`、`origin_fogmog 29.0%` 区间），主体呈非对称向右盘踞弧垂巨树＋树洞与锐利空白流萤裂隙＋三枚光面四萼纵棱贾克斯果＋左下盘绕带倒刺尖矛巨藤；
  - [`images/map/snapping_jaxtree_boss_icon_outline.png`](../../images/map/snapping_jaxtree_boss_icon_outline.png)（`6,679` B）：基于墨线 `Alpha > 20` 执行半径 `4px` 圆盘形态学膨胀与内部孔洞封闭（`binary_fill_holes`），再施 `σ=0.75` 抗锯齿平滑，实机由 `Overgrowth.MapBgColor` (`#A78A67`) 与 `MapTraveledColor` (`#28231D`) / `MapUntraveledColor` (`#877256`) 实时乘法调色，干净挖空底层地图路线。
- **顶栏 / 历史记录双贴图（`88×88` RGBA）**：
  - [`images/ui/run_history/things_snapping_jaxtree_boss_encounter.png`](../../images/ui/run_history/things_snapping_jaxtree_boss_encounter.png)（`15,040` B）：改用紧凑近景胸像徽章（橄榄褐裂隙树干＋亮珊瑚色赤汁脉纹＋紫红棱纹贾克斯果＋尖矛红萼藤，主体净距各留 `5px` 安全边距，有效像素平均亮度由 `13.4` 跃升至 **`55.5 / 86.1`**，在 `48×48` 顶栏下依然清晰可辨）；
  - [`images/ui/run_history/things_snapping_jaxtree_boss_encounter_outline.png`](../../images/ui/run_history/things_snapping_jaxtree_boss_encounter_outline.png)（`858` B）：`3px` 圆盘膨胀＋孔洞封闭纯白外轮廓（`255,255,255`）。

![原版 Overgrowth 与模组同章 Boss 实景羊皮纸 (#A78A67 / #28231D) 六格对比、缩微辨识度及 88×88 历史徽章审核板](../previews/snapping-jaxtree-20261213/jaxtree_boss_map_audit.png)

---

## 2. 设计（Design & Specs）：量化风味基准与原版引擎染色逆向

1. **原版 `STS2-V111` 资产量化扫描与风味诊断**：
   - 核查 [`NBossMapPoint.cs`](../../STS2_Things/Encounters/ModBossEncounter.cs) 与 `NTopBarBossIcon.cs` / `ImageHelper.cs` 渲染链路，并对原版 `waterfall_giant`（`29.5%`）、`the_kin`（`27.4%`）、`vantom`（`39.7%`）及同章 `origin_fogmog`（`29.0%`）、`scale_beetle`（`37.7%`）统计 `Alpha > 128` 实墨占比；旧版贾克斯树仅有 **`15.7%`**，主因是木刻细排线多、实心黑影块太少，在地图缩微视图下与 `NBossMapPoint` 底线揉混；
   - 新版坚持「**~30% 大块纯黑剪影暗面 ＋ 大面积无排线受光羊皮纸留白 ＋ 粗壮有弹性的美漫毛笔轮廓**」，彻底禁止细密平行木纹与锯齿小叶。
2. **`88×88` 顶栏 / 历史徽章重构规范**：
   - 对标 `waterfall_giant_boss`、`the_kin_boss`、`vantom_boss`、`ceremonial_beast_boss`、`origin_fogmog` 与 `scale_beetle`，摒弃全身微缩剪影，改为单焦点的「裂隙树桩＋贾克斯果＋刺藤矛头」特写徽章，保证 `NTopBarBossIcon`（`~48px`）零糊块。

---

## 3. 衍生物（Derivatives & Intermediate Assets）

- **纯一手零废稿参考板**：
  - 地图墨印参照板 [`ref_jaxtree_map_ink_board.png`](../previews/snapping-jaxtree-20261213/ref_jaxtree_map_ink_board.png)（提取自原版 `the_kin` / `waterfall_giant` / `vantom` 与 `origin_fogmog` 的纯白底黑墨通道）；
  - 历史徽章参照板 [`ref_jaxtree_run_history_board.png`](../previews/snapping-jaxtree-20261213/ref_jaxtree_run_history_board.png)（原版 4 枚＋同章 2 枚 `88×88` 徽章拼板）。
- **无损母带生图留档（零二次 AI 洗图）**：
  - [`source_assets/monsters/snapping_jaxtree/snapping_jaxtree_boss_icon_raw.png`](../../source_assets/monsters/snapping_jaxtree/snapping_jaxtree_boss_icon_raw.png)
  - [`source_assets/monsters/snapping_jaxtree/things_snapping_jaxtree_boss_encounter_raw.png`](../../source_assets/monsters/snapping_jaxtree/things_snapping_jaxtree_boss_encounter_raw.png)

![纯一手原版与同章 Boss 墨印参考板（ref_jaxtree_map_ink_board.png）](../previews/snapping-jaxtree-20261213/ref_jaxtree_map_ink_board.png)

![纯一手原版与同章 88×88 历史徽章参考板（ref_jaxtree_run_history_board.png）](../previews/snapping-jaxtree-20261213/ref_jaxtree_run_history_board.png)

---

## 4. 动画渲染 GIF 与最终验收

- 渲染 `40` 帧 `20fps` Overgrowth 羊皮纸态切换与 `NBossMapPoint` 悬停脉冲（`1.0× ↔ 1.13×`）及右上 `88×88` / `48×48` 顶栏徽章轮廓高光对比动图，并经 `5` 帧抽帧实图解码确认文字、轮廓与挖空线整洁无断线。

![Overgrowth 羊皮纸未经过/已到达双态悬停脉冲与 88×88 / 48×48 顶栏徽章演示动图（40 帧）](../previews/snapping-jaxtree-20261213/jaxtree_map_node_hover.gif)

![40 帧 GIF 解码 5 帧完整性复核条](../previews/snapping-jaxtree-20261213/jaxtree_map_gif_decoded.png)

### 验证结果（均在最终贴图替换与最后构建后实测）
- **Godot 资源导出与 `verify_project.py`**：
  - `build.ps1 -TargetVersion v115.0 -Configuration Release`（`0` 警告 `0` 错误）完成 4 枚 `.png` `.ctex` 重导与 PCK 打包；
  - 当前最终双版本二进制校验：
    - `build/v115.0/STS2_Things.dll`：`7,923,200` B（`SHA256 312A5E4DD7800C40991E6855ACC3AE85EFC1F1FD36141F0143A82651AE04231E`）
    - `build/v111.1/STS2_Things.dll`：`7,873,024` B（`SHA256 3BAF2DBB697A8F0231A7E286675852A6A542C6FAF0D9C3C01D4BB12EDBD18958`）
    - 共用 `STS2_Things.pck`：`696,026,972` B（`SHA256 1EDBA1B4E3BCC2A94E71E95BFE6CCCD0AE5770B51415154A79B053B76C1E5DEA`）
  - `python scripts/verify_project.py --pck build/v115.0/STS2_Things.pck`：**`STS2_Things source audit: PASS`**。
- **双版本原生无头探针实测（加载 `res://images/map/snapping_jaxtree_boss_icon*.png` 与 `res://images/ui/run_history/things_snapping_jaxtree_boss_encounter*.png` 全断言通过）**：
  - `scripts/test-snapping-jaxtree.ps1 -TargetVersion v115.0`：**`ThingsSnappingJaxtree action regression: PASS (162 checks)`**（`0` 错误 `0` 警告）
  - `scripts/test-snapping-jaxtree.ps1 -TargetVersion v111.1`：**`ThingsSnappingJaxtree action regression: PASS (155 checks)`**（`0` 错误 `0` 警告）
