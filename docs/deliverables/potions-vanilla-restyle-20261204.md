# 全模组药水原版画风重绘与视觉统一交付（21 瓶全量重绘 + 13 瓶事件药水对齐）

本交付记录基于剥除 `8px RGBA(0,0,0,127)` 外黑边的 `STS2-V111` 原版药水 2×2 无边框对照板，使用 `gpt-image-2.5-sunburst` 将《尖塔：琐事（`STS2_Things`）》全部 **21 瓶早期通用／职业／共享药水**（9 共享 + 2 铁甲 + 3 静默 + 2 故障 + 2 亡灵 + 3 储君）全量重绘至原版 Mega Crit 二维哑光水粉规范，并与先前完成的 **`v6` 13 瓶列车／信号楼事件药水**汇总统一（全模组共计 **34 瓶 / 25 款独立原画**）。

---

## 一、原版对照、总览与亮底抠图验收

````carousel
![21 瓶重绘药水与 STS2-V111 原版药水 256×256 交错对照及 60×60 实机 HUD 栏位总览](../previews/potions_vanilla_restyle_20261204/potions-21-vs-vanilla-v2.png)
<!-- slide -->
![全模组 25 款独立原画（34 瓶药水：21 瓶新绘 + 13 瓶 v6 事件药水）统一风格总览](../previews/potions_vanilla_restyle_20261204/potions-all25-unique-overview.png)
<!-- slide -->
![21 瓶重绘药水亮底 (#e4e0d8) 抠图边缘、镂空孔洞与透明区核验](../previews/potions_vanilla_restyle_20261204/potions-21-light-bg-audit.png)
````

---

## 二、核心重绘改进清单（21 瓶）

| 归属池 | 药水 Slug（中/英） | 原版重绘要点与问题修复 |
| --- | --- | --- |
| `SharedPotionPool` | `things_sealing_wax`（封盾蜡） | 从原贴合过紧/暗线粗重的块面改绘为 `~42°` 斜向菱盾瓶身，肩部贴合一枚 2 阶平涂哑光朱红盾章火漆，消除重黑线 |
| `SharedPotionPool` | `things_porcelain_seal`（碎瓷护剂） | 从“纯白不透明瓷球”改造为**上段透光青蓝玻璃＋下段金缮开裂白瓷底座**的 `~42°` 瓶体，药水辨识度清晰 |
| `SharedPotionPool` | `things_prism_phial`（棱镜复刻液） | 补齐标准 `~42°` 六棱折面瓶身、石英晶塞与明快平涂粉彩三色液波 |
| `SharedPotionPool` | `things_hearthside_brew`（同炉暖酿） | 彻底摆脱原 `+6°` 直立厚铜圆盘质感，改绘为 `~42°` 斜向暖陶铜领大视窗酒壶，提手真实镂空、蜂蜜琥珀液面饱满 |
| `SharedPotionPool` | `things_cinder_jar`（返灰瓶） | 修正旧版烟雾内误抠 `33px` 透底洞缺陷，改绘为双短耳双色调灰烬卷云＋扁平哑光余烬煤块 |
| `SharedPotionPool` | `things_sifting_tonic`（滤渣溶剂） | 简化上腔木炭碎砾为 3–4 块大号折面炭晶，消除小尺寸碎噪点，保留干净双球滤筛比例 |
| `SharedPotionPool` | `things_quicksilver_drop`（失衡水银） | 纯净银灰粉质玻璃滴管瓶，猩红胶头配实心金铃吊坠，三阶扁平液态水银与 2D 银珠 |
| `SharedPotionPool` | `things_shared_kettle`（共鸣茶汤） | 摆脱旧版扁平惨白矢量茶壶贴纸感，改为接近 `entropic_brew` 动态倾角的青瓷砂釉水粉茶壶，开放大玻璃茶窗 |
| `SharedPotionPool` | `things_negentropy`（逆熵） | 纠正旧版 `+14°` 竖直僵姿与黑描边，重绘为 `~42°` 斜向对角沙漏瓶，采用接近 `entropic_brew` 的粉质彩虹带＋中心金星 |
| `IroncladPotionPool` | `things_scalding_draught`（炽血烈酒） | 独立于 `blood_potion` 的方形铁甲锻炉军壶造型，拉环真镂空，炽红沸血与 2D 橙红气泡对比鲜明 |
| `IroncladPotionPool` | `things_lancet_vinegar`（刺血醋） | 首轮试绘发现瓶口铜片偏像丝带后二次定向重绘，定型为干净锐利的三角铜导流嘴＋通透樱桃红液面 |
| `SilentPotionPool` | `things_slick_oil`（匿影滑油） | 维持弯角革带油壶特色，提亮翠绿毒油明度（在深色 HUD 不融黑），干净保留壶嘴悬挂青油滴 |
| `SilentPotionPool` | `things_miasma_sac`（毒雾囊） | 消除旧版皮革领暗部镂空碎斑与柔光泥糊，改绘为干净双色调麻绳革领＋锋利 2D `snecko_oil` 式碧绿毒雾纹 |
| `SilentPotionPool` | `things_sleight_ink`（诡袖墨） | 提亮墨水为通透孔雀蓝绿双色调漩涡墨汁，配合简化双色羽毛笔塞，告别小栏位死黑 |
| `DefectPotionPool` | `things_vitreous_serum`（琉璃冷液） | 双球琉璃瓶身去除柔和粉红喷枪渐层，改用干净冰青三阶水粉平面液波与棱角白晶塞 |
| `DefectPotionPool` | `things_supercoolant`（超导冷媒） | 对齐 `focus_potion` 工业冷灰金属质感与清澈冰蓝冷媒液面 |
| `NecrobinderPotionPool` | `things_knell_oil`（催钟露） | 去除旧版暗沉 3D 恐怖风骷髅与重黑裙边，保留敞口锡铜摇铃挂环与扁平 2D 骨质钟锤骷髅＋紫堇液面 |
| `NecrobinderPotionPool` | `things_toll_ash`（丧钟余灰） | 淡紫幽灵骨灰罐配缺口骨塞、2D 锐利灰青卷烟与简洁骨灰碎晶 |
| `RegentPotionPool` | `things_sovereign_polish`（御剑星油） | 补齐 `~42°` 对角倾角，翼形铜领配蓝绿宝石塞与蜂蜜金平涂星光油面 |
| `RegentPotionPool` | `things_starlight_quench`（淬星寒露） | 调整为 `~42°` 冰紫棱镜瓶，提亮宝石蓝液面与插入瓶中的金剑刃高光对比 |
| `RegentPotionPool` | `things_starforge_grit`（星锻砂） | 彻底重塑旧版 `0°` 圆形航海罗盘遗物观感，改为 **`~42°` 斜向八角星锻坩埚瓶**，平涂折面金砂丘替代噪点砂砾 |

---

## 三、抠图管线优化与变更清单

- **`scripts/build_potion_art.py`**：新增 `--keep-painted-glass` 选项。保留生图时已精确手绘的深灰透底玻璃腔体色阶（仅在显式指定 `--punch-dark-holes` 时打通如 `cinder_jar`、`hearthside_brew`、`knell_oil`、`quicksilver_drop`、`scalding_draught`、`shared_kettle` 等金属/陶土真拉环或提手孔洞），杜绝 `glass_cavity_mask` 将皮带扣暗部、暗蓝宝石液shadow等小面积暗区误替换为亮灰白块。
- **母版与索引归档**：
  - `source_assets/potions/<slug>/<slug>_final_raw.png`（全 21 瓶 `gpt-image-2.5-sunburst` 原画母版）
  - `source_assets/potions/README.md`、`source_assets/potions/compare_all21_vs_vanilla_v2.png`、`source_assets/potions/compare_all25_unique_overview.png`
  - 导出产物：`images/potions/large/*.png`（256×256 + 原生 `8px RGBA(0,0,0,127)` 外描边）、`images/potions/*_packed.png`（80×80 无描边图集源）、`images/atlases/potion_outline_atlas.sprites/*_outline.png`（80×80 白模描边）及对应 `.tres`

---

## 四、编译、探针与验收状态（未安装至玩家 Steam `mods/` 目录）

| 验证项 | 结果与说明 |
| --- | --- |
| `scripts/verify_project.py` 源码/本地化/资产契约审计 | **PASS**（`STS2_Things source audit: PASS`） |
| `scripts/build.ps1 -TargetVersion v114.0`（未传 `-Install`） | **PASS**（0 警告 / 0 错误，21 瓶新图全部重新导出导入 PCK `SHA256 5D0EC35E...`） |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck ...`（未传 `-Install`） | **PASS**（0 警告 / 0 错误，Unified `SavedProperty` 47 类型、Harmony 探针全绿） |
| `scripts/test-things-config.ps1 -TargetVersion v114.0 -PotionsOnly` | **PASS**（`Things potions probe: PASS`） |
| `scripts/test-things-config.ps1 -TargetVersion v111.1 -PotionsOnly` | **PASS**（`Things potions probe: PASS`） |
| `scripts/test-journey-events.ps1 -TargetVersion v114.0 -RenderBarSwitchbox` | **PASS（29 项断言）**，已同步重跑验证 13 瓶 `v6` 事件药水完好且无冲突 |
| 注：`scripts/build-unified.ps1` 包一致性探针 | `build\unified\STS2_Things.pck` 已更新；`UnifiedPackageProbe` 当前在 `v111.1` 上报同仓并发新增的 `STS2_Things.Powers.ThingsOysterAgilityPower` 未注册差异（与本药水重绘无关，未改动他人代码） |
