# 全模组事件插画 Anima LoRA 全量重绘交付（73 张重绘 + 2 张保留原图 = 75 张）

- **日期**：2026-12-04
- **执行口径**（全部按用户确认）：
  - **覆盖范围**：全模组顶层共 **75 张** `3440×1616` 事件图（`minigames/` UI 子贴图不改动）——本轮新重绘 **68 张**（含多页开箱态 `things_unclaimed_freight_02` 及原垂柳占位图 `things_bitter_quarrel`《鹬蚌相争》）+ 首批已确认主推 **5 张**（`crowded_ward s1 / potion_tasting s0 / corridor_lantern s2 / hot_wax_box s0 / cracked_brazier s2`）= **73 张重绘成品**；**保留 2 张特殊超现实亮色原图**（`things_backrooms`《跌倒／后室》、`things_reality_aligned_houses`《对齐之屋》）。
  - **抽卡与超分**：**3 种子 Best-of-3**（`68 × 3 = 204` 张初抽 + 针对 12 项缺陷的 **`12 × 3 = 36` 张定向补抽** = **`240` 张 `1024×576` 候选**）→ 68 张最终胜出稿全量经 **`FacehugmanIII/4x_foolhardy_Remacri.pth`** 纯像素 4× 超分（`4096×2304 → 2480×1399` 超采样对齐 `DefaultEventLayout` 精确 16:9 视口）。
  - **非破坏性落盘**：全部 75 张现网旧图已完整备份至 `source_assets/event_lora_training/full_repaint_20261204/backup_live_75/`（含 `backup_sha256_manifest.json`）。**`images/events/things_*.png` 零修改（SHA-256 校验 `LIVE_MODIFIED_COUNT = 0`）**，所有 73 份新图暂存于 `packed_3440x1616/` 并附一键合入／回滚脚本 `apply_selected_repaints.py`。
- **算力与停机核验**：全程通过本机 `colab.exe` CLI（无浏览器）在 **2 台并行 Tesla T4**（`sts2-ev-w1` + `sts2-ev-w2`）上运行；两台会话已全部终止，核实 **`No active sessions found`、`Usage rate: 0.00/hr`、余额 `2442.54 CU`**（本轮 68 事件 240 张生图 + 68 张 4× 超分耗 **`7.52 CU`**，平均 **`0.11 CU/张`**；含首批 5 事件 `0.85 CU` 合计 **`8.37 CU`**）。

---

## 1. 成品（Finished Artifacts）

### 1.1 全局量化总览

| 指标 | 实测结果 |
| :--- | :--- |
| 重绘定稿总数 | **73 张**（Model A `minimal` **`30`** 张 + Model B `scenic` **`43`** 张；`R1=57`、`R2 补抽升级=11`、`首批确认=5`） |
| 保留超现实原图 | **2 张**（`things_backrooms.png`、`things_reality_aligned_houses.png`） |
| 分辨率与透明通道 | **73 / 73** 精确 `3440×1616` RGBA（`Alpha = 255` 全不透明，合计 `98.53 MB`） |
| 右侧 UI 对比度 `Wmin@48`（单像素最坏值 vs `#FFF6E2`） | **`70/73` AAA（≥ 7.0，95.9%）+ `3/73` AA（6.18–6.83，4.1%）+ `0/73` 不合格**（**`100.0%` 达标**） |
| 右侧 UI 对比度 `Wp995@48` | **`73 / 73`（100.0%）AAA（≥ 7.0）** |
| 红通道死黑截断 `max(r0)` | **`0.00%`（73/73 零截断）** |
| `PngInfo` 溯源元数据 | 每张保留 **`19–21` 项**完整键值（底模、LoRA、权重、CFG、步数、种子、正负提示词、Remacri 超分与打包偏移） |
| 现网 `images/events/` 改动 | **`0` 个文件改动**（经全量 75 份 SHA-256 对比验证） |

> 仅有的 3 项 `AA`（均 `> 6.1` 且 `Wp995` 全为 `AAA`）：`things_polite_maw`（`Wmin=6.18, Wp995=8.18`）、`things_ant_sorting_table`（`Wmin=6.42, Wp995=15.17`）、`things_potion_tasting`（`Wmin=6.83, Wp995=12.33`）。

### 1.2 全模组 75 张事件图总览（1080p 中文排版缩略矩阵）

![全模组 75 张事件图总览](../previews/event_lora_full_repaint_20261204/board_master_all_75_overview.jpg)

### 1.3 68 张新重绘 1920×1080 中文排版新旧直出分页对照（第 1–7 页）

> 左列：现网旧图（`images/events/things_*.png`）｜ 右列：新图候选（`Anima LoRA + 4× Remacri` 打包 `3440×1616` RGBA，原生思源宋体与 `event_button.png` 离线排版预览）。首批 5 张详细对照另见 [event-lora-workflow-and-repaints-20261204.md](event-lora-workflow-and-repaints-20261204.md)。

#### 第 1 / 7 页（#01–#10）
![新旧对照第 1 页](../previews/event_lora_full_repaint_20261204/board_compare_page_01.jpg)

#### 第 2 / 7 页（#11–#20）
![新旧对照第 2 页](../previews/event_lora_full_repaint_20261204/board_compare_page_02.jpg)

#### 第 3 / 7 页（#21–#30）
![新旧对照第 3 页](../previews/event_lora_full_repaint_20261204/board_compare_page_03.jpg)

#### 第 4 / 7 页（#31–#40）
![新旧对照第 4 页](../previews/event_lora_full_repaint_20261204/board_compare_page_04.jpg)

#### 第 5 / 7 页（#41–#50）
![新旧对照第 5 页](../previews/event_lora_full_repaint_20261204/board_compare_page_05.jpg)

#### 第 6 / 7 页（#51–#60，含 `things_splice_booth` 等比 `0.72×` 精调）
![新旧对照第 6 页](../previews/event_lora_full_repaint_20261204/board_compare_page_06.jpg)

#### 第 7 / 7 页（#61–#68，含同种子锁机位 `things_unclaimed_freight` / `_02`）
![新旧对照第 7 页](../previews/event_lora_full_repaint_20261204/board_compare_page_07.jpg)

### 1.4 全部 73 份打包成品清单与 SHA-256

| # | 事件 | 标识 | 档位 | 轮次 | `shift_x` | `Wmin@48` | `Wp995` | `FullSol` | 大小 | SHA-256（前 12 位） | 评审与偏差记录 |
| :---: | :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- | :--- |
| 01 | 突兀的牌堆 | `things_abrupt_deck` | A (`min`) | R2 | `-65px` | **14.65** AAA | 14.83 | 92.4% | 0.89M | `309783b337cc` | R2补抽s3（AAA 15.2）：修正为矮宽厚叠金边暗面矩形牌堆、泛冷青光半探顶牌与散落空白牌，彻底消除蜡烛柱感。 |
| 02 | 未打烊的餐车后厨 | `things_after_hours_galley` | B (`sce`) | R1 | `0px` | **14.15** AAA | 15.68 | 73.5% | 1.59M | `7a474e69a014` | s2木质车厢后厨吧台、暖琥珀吊灯、紫铜锅、黄铜壶、银盖餐盘与暗青蒸汽层次最精致，主体紧收于x≤41%且右半近乎纯黑（W=15.… |
| 03 | 兵蚁分拣台 | `things_ant_sorting_table` | B (`sce`) | R1 | `0px` | **6.42** AA | 15.17 | 75.4% | 1.44M | `67e22115a58f` | 仅s2正确绘出两只红褐琥珀甲壳兵蚁（s0/s1均退化为戴盔/面具人形兵），蜂巢暖洞、提灯、甲胶池与碎牌桌构图紧凑且右半全黑（W… |
| 04 | 星盘岔路 | `things_astrolabe_fork` | B (`sce`) | R1 | `0px` | **9.38** AAA | 14.06 | 41.3% | 1.62M | `e22ab81c7879` | s1完整呈现三道石拱岔厅（左暖光青铜大门与黄铜星盘徽、中暗红诡异枝影、右书库木梯），无s0多余第三扇门叶缺陷且右半足够暗（W=… |
| 05 | 倒走的挂钟 | `things_backward_clock` | B (`sce`) | R1 | `0px` | **17.31** AAA | 17.34 | 83.9% | 0.87M | `fd1ce214c424` | s2冷蓝石柱挂钟盘面大而极简无乱码，垂链重锤与黄铜发条钥清晰，右半纯黑无干扰（W=17.7/17.8，优于s0底部怪异翻盖碟盒… |
| 06 | 暗渠货栅 | `things_bilge_mines` | B (`sce`) | R2 | `0px` | **14.61** AAA | 16.39 | 88.1% | 0.91M | `0509e159ce2f` | R2补抽s5（AAA 15.9）：木灯柱稳固接地、暗渠排水铁栅与木箱紫毒囊紧收于x<38%，右半暗水极净。 |
| 07 | 会咬人的宝箱 | `things_biting_chest` | A (`min`) | R1 | `-87px` | **12.13** AAA | 16.01 | 90.3% | 1.47M | `ade368621a73` | s1弧盖尖牙利落分明、满箱金币饱满且前景含翡翠金饰与木楔（s2箱盖无牙反在前板长出横向假牙，不可用），平涂厚绘质感出众且背景为… |
| 08 | 鹬蚌相争 | `things_bitter_quarrel` | B (`sce`) | R1 | `0px` | **8.19** AAA | 13.35 | 30.2% | 1.45M | `001f0ae183d7` | 选用R1 s2（AAA 9.1）保障右半UI全暗安全并替换原垂柳占位图；小瑕为两兽偏哺乳类（R2补抽虽画出苔兽vs巨型独角仙但… |
| 09 | 打翻的盲蟹墨缸 | `things_blind_crab_inkwell` | A (`min`) | R1 | `-123px` | **15.55** AAA | 15.58 | 93.8% | 1.03M | `028e786be569` | s0紫蟹背甲圆穹光滑严格无眼无眼柄（s1退化为带黄喙眼点的怪虫，s2完全缺蟹），倾倒青瓷缸、浓紫墨摊、空白湿纸与木盆完整且虚空… |
| 10 | 悬赏通缉令 | `things_bounty_poster` | A (`min`) | R1 | `4px` | **16.40** AAA | 16.40 | 93.9% | 1.08M | `cc931eac01fe` | s2木牌架、暖琥珀提灯、卷边空白牛皮纸、暗灰角兽头骨剪影、暗红火漆印与斜插短匕完整无任何乱码文字，无s0缺提灯问题，平涂笔触与… |
| 11 | 铜鼎争宝 | `things_bronze_cauldron` | A (`min`) | R1 | `-205px` | **14.61** AAA | 14.76 | 89.0% | 1.18M | `62e3a0d3a64f` | s2精准呈现三足双耳青铜大鼎（s0多出第四足且顶部金币悬空，s1碎石散乱），鼎口金币、青绿药水、琥珀、红绳钱袋与空白卷轴丰富扎… |
| 12 | 发条调速仪 | `things_chronometer_rig` | A (`min`) | R1 | `-130px` | **14.22** AAA | 14.36 | 93.6% | 1.24M | `67e744f024b2` | s0圆阶梯石座、双层黄铜环架、裸露表芯、双机械臂与底座油壶备件比例最贴近旧图，蓝宝石点缀清晰、剪影挺拔且右半纯色虚空干净无杂边。 |
| 13 | 蚌口夹珍 | `things_clam_claw` | A (`min`) | R1 | `-191px` | **13.79** AAA | 13.92 | 92.7% | 1.93M | `b243797360f5` | s0倒悬淡灰紫褶皱巨蚌、铰链珊瑚簇与暗紫软体水滴直落翠绿金币水池，配左侧木天车与右侧暖灯，远胜s1螺壳与s2怪异池中蓝块，虚空… |
| 14 | 发条机械雀 | `things_clockwork_finch_event` | A (`min`) | R2 | `38px` | **16.40** AAA | 16.40 | 93.7% | 1.19M | `a376b7f8e033` | R2补抽s5（AAA 16.9）：精准呈现圆润黄铜发条机械雀侧影、尖喙、羽片与暖琥珀油灯，红绒布与纯暗底干净。 |
| 15 | 煤斗炉膛 | `things_coal_tender` | B (`sce`) | R1 | `0px` | **11.22** AAA | 13.12 | 53.2% | 1.45M | `e36f748cbc7a` | 仅s0忠实延续铆接锅炉墙、敞开炉门几何煤火与铆钉铁板地面（s1/s2误画成整台微型蒸汽机车），右半暗度充裕（W=11.8/13… |
| 16 | 拱廊午夜竞拍 | `things_corridor_auction` | B (`sce`) | R1 | `0px` | **16.65** AAA | 16.84 | 48.9% | 0.93M | `8544734de473` | s0兜帽面具收藏家高举空白象牙号牌、紧握钱袋，立于冷灰蓝石廊提灯与藏青展示柱旁，右半极暗无干扰（W=17.1/17.3，远胜s… |
| 17 | 廊边提灯 | `things_corridor_lantern` | B (`sce`) | SHOWCASE_5 | `0px` | **12.43** AAA | 13.23 | 49.4% | 1.74M | `0afe4ac93cc3` | 首批已确认主推 s2（拱门石砖长廊） |
| 18 | 裂开的浑天仪 | `things_cracked_armillary` | A (`min`) | R1 | `96px` | **14.17** AAA | 15.59 | 89.9% | 1.05M | `f0e4e5e5587e` | s0裂开黄铜浑天仪造型最舒展，暖昼金与冷星蓝双色球芯对比鲜明，偏斜松脱的外圈铜环及石座散落弧形碎片清晰利落，纯色虚空极净（W=… |
| 19 | 裂纹琉璃火盆 | `things_cracked_brazier` | A (`min`) | SHOWCASE_5 | `-180px` | **11.29** AAA | 14.45 | 91.4% | 1.04M | `5ba6f109bf54` | 首批已确认主推 s2（重心左齐） |
| 20 | 歪掉的砝码秤 | `things_crooked_counterweight` | A (`min`) | R1 | `-149px` | **13.50** AAA | 13.66 | 94.7% | 0.80M | `ccfe252dba79` | s2为唯一双盘完整且明显左低右高歪斜的旧铜秤（s0缺左秤盘，s1双盘过窄近乎持平且全空），右高盘稳放空白怀表、苔石台配铁块与黄… |
| 21 | 满员的病房 | `things_crowded_ward` | B (`sce`) | SHOWCASE_5 | `0px` | **7.56** AAA | 14.55 | 66.9% | 1.88M | `3fab38029f04` | 首批已确认主推 s1（含空担架/贴绷带） |
| 22 | 命悬一线 | `things_cutting_it_close` | B (`sce`) | R1 | `0px` | **8.55** AAA | 10.41 | 52.4% | 1.64M | `47daf07c0bf9` | s0圆锯破槽飞溅橙金火花、苔砖锁链与纯暗右廊层次扎实且主体远离48%UI线（r0=0.0），小瑕是飞起空白卡牌略多于两张（3至… |
| 23 | 晨昏分界线 | `things_dawn_dusk_line` | B (`sce`) | R1 | `0px` | **8.45** AAA | 13.91 | 59.0% | 1.52M | `a2bc23b8c08b` | s0左暖金日雕与右冷暗弯月对比鲜明、笔直晨昏分界干脆且右半深紫暗廊极净（d6=6），小瑕是日月石雕位于墙面而非地面。 |
| 24 | 潜水钟 | `things_diving_bell` | A (`min`) | R1 | `76px` | **15.84** AAA | 15.84 | 92.8% | 1.00M | `c9c47ed8b642` | s1铆钉铜潜水钟、铁链、暖黄舷窗与墨绿同心水纹质感饱满且浮标网金币袋最清晰、纯暗底极净（W=16.2），小瑕是水下微光药瓶存在… |
| 25 | 漏风的拱窗 | `things_drafty_window` | B (`sce`) | R1 | `0px` | **16.59** AAA | 18.32 | 78.3% | 1.17M | `eda93103486e` | s1斜视角高拱星夜窗、蓝冰碎晶内圆顶淡金遗物牌与撕裂垂幔构图最具张力且右半极暗（W=17.3/18.7），小瑕是底边暗蓝窗影极… |
| 26 | 收音井 | `things_echoing_well` | A (`min`) | R1 | `-62px` | **16.01** AAA | 16.04 | 93.5% | 1.30M | `c9a2681fc103` | s0精准呈现两只巴掌大淡蓝半透明水母悬停苔石圆井沿，碧蓝涡旋水纹、金币与玻璃瓶齐全且纯暗底极净（W=16.5），小瑕是井壁涡旋… |
| 27 | 日食下的日晷 | `things_eclipsed_sundial` | A (`min`) | R1 | `-72px` | **17.24** AAA | 17.28 | 93.4% | 0.71M | `5ab8498389b4` | s2漆黑日食金白日冕完整留白舒适，锥形光束直落斜置石柱日晷且无描边厚涂干净、底色绝对纯净（W=17.6），小瑕是盘面两道重径黑… |
| 28 | 褪色路碑 | `things_faded_milestone` | A (`min`) | R1 | `-66px` | **15.54** AAA | 15.57 | 90.9% | 1.17M | `bb55fc255a5b` | s2暖灰风化路碑造型最正且彻底无乱码字迹，皮行囊、微光铜灯、三瓶药水与半块干粮齐全，小瑕是行囊位于右侧、三瓶配色为两红一青且最… |
| 29 | 古林落籽盘 | `things_forest_plinko` | B (`sce`) | R1 | `-100px` | **13.07** AAA | 15.71 | 63.8% | 1.77M | `e781fd147eaa` | s1唯一保留树干正面三角形交错木桩落籽盘且右侧深林极暗，底部6只圆木碗加中槽近似7格，但右端绿苔与末只木碗擦碰48%线（约至5… |
| 30 | 漏墨的镀金印台 | `things_gilded_press` | A (`min`) | R1 | `-89px` | **10.66** AAA | 15.87 | 88.8% | 1.75M | `a5674fe899f7` | s2完整延续木桌、双辊镀金印台、暖光弯颈铜灯、发条铜印与木板地面且纯暗底干净（W=13.2），唯一小瑕是溢流紫墨竖向褶皱略似丝… |
| 31 | 记仇的贩卖机 | `things_grudge_vending_machine` | A (`min`) | R1 | `-56px` | **15.89** AAA | 15.91 | 92.0% | 1.29M | `8e0217ff116e` | s1青灰掉漆铁皮机身、黄铜包角、顶层小木箱与暖光玻璃橱窗比例最正且零乱码、纯暗底极净（W=16.4），无s2顶部长角穿帮，小瑕… |
| 32 | 半幅星夜 | `things_half_starry_night` | A (`min`) | R2 | `-684px` | **15.99** AAA | 16.16 | 88.9% | 1.18M | `ef7168c952f0` | R2补抽s4：严格实现居中50/50垂直分割画布（左半钴蓝金月星夜、右半素白亚麻布），木画架与纯暗虚空极净。 |
| 33 | 发烫的蜡封匣 | `things_hot_wax_box` | A (`min`) | SHOWCASE_5 | `-402px` | **13.58** AAA | 13.93 | 91.4% | 1.04M | `fd4a04c07153` | 首批已确认主推 s0（重心左齐） |
| 34 | 借牌老藤 | `things_lending_vine` | B (`sce`) | R1 | `0px` | **8.98** AAA | 13.11 | 70.0% | 1.62M | `e10eedcfd9d8` | s2淡灰绿鹿角木藤异兽破土姿态与凌厉木面眼缝最贴旧版，枝爪精准捏举红金卡牌、底丘琥珀药水瓶齐全且右半幽林极暗（d6=3），小瑕… |
| 35 | 失物招领行李架 | `things_luggage_rack` | B (`sce`) | R1 | `0px` | **18.31** AAA | 18.39 | 87.7% | 0.90M | `5674ff5f2bca` | s0红木拱顶车厢、夜色车窗、暗紫垂幔与双叠皮箱/湿润灰蓝大衣/空白失物签构图最合理，无s1/s2皮箱悬空穿帮且右半纯黑（W=1… |
| 36 | 蛇发女妖 | `things_medusa` | B (`sce`) | R2 | `0px` | **12.86** AAA | 14.86 | 56.7% | 1.60M | `d63bda4dedd4` | R2补抽s5（AAA 13.7）：消除硬切白纸条光柱，暗绿废墟柱廊、清晰蛇发女妖、双灰石像与脚边空浅碟完整。 |
| 37 | 错页编目台 | `things_misfiled_catalog` | B (`sce`) | R1 | `0px` | **11.67** AAA | 13.46 | 62.0% | 1.92M | `dd6d37577f9e` | s2圆形暖暗橡木书架、木梯、立式歪抽屉索引柜、带铜扣暗红巨著与散落空白卡片（零乱码）最忠实完整且右半极暗（W=13.1），小瑕… |
| 38 | 月相石井 | `things_moonphase_well` | A (`min`) | R1 | `-9px` | **17.08** AAA | 17.11 | 91.1% | 1.28M | `41a822cf4c17` | s1冷灰石井内银白满月倒影与深蓝水纹极具氛围，井沿古金月相石盘与小铜排水嘴清晰突出且纯暗底极净（W=17.4），小瑕是井身为圆… |
| 39 | 古藤刻痕盘 | `things_moss_rune_loom` | A (`min`) | R1 | `-23px` | **14.57** AAA | 14.57 | 87.9% | 1.94M | `a0a6395ea4ae` | s0厚涂无描边苔藓方石盘、暖金琥珀刻痕方格槽、荆棘藤与倾倒木罐细节出众且纯暗底极净（W=15.1），小瑕是树汁偏纯金缺少微绿调… |
| 40 | 菌根借贷所 | `things_mycelial_bank` | B (`sce`) | R1 | `0px` | **7.97** AAA | 13.83 | 82.8% | 1.49M | `1e084f698e92` | s0精准呈现双蘑菇借贷员（左棕红伞捧空白账本、右灰青斑伞抱红种子罐）与金币树桩，神态生动且无s1/s2多余巨伞与圆形裁切框、右… |
| 41 | 窄门 | `things_narrow_gate` | B (`sce`) | R1 | `0px` | **15.32** AAA | 15.58 | 51.8% | 1.21M | `eb23fc95bbc3` | s2尖拱石廊自然渐暗且右侧对比极佳（W=15.3/16.0），门楣睁眼石脸与卡缝棕色背包扯出三张空白卡牌干净无糊块（优于s0卡… |
| 42 | 只卖一件的古董亭 | `things_one_item_curio` | B (`sce`) | R1 | `0px` | **10.79** AAA | 11.80 | 70.9% | 1.55M | `e2aea6453b00` | s0歪斜灰蓝木铁亭造型最稳，准确画出红宝金勋章（s1偏橙、s2偏黄）、三张利落空白挂签与无乱码哑光水粉质感且右侧深暗，小瑕是未… |
| 43 | 海风敞窗 | `things_open_sea_window` | B (`sce`) | R1 | `-100px` | **10.51** AAA | 17.88 | 83.0% | 1.15M | `076821012257` | s1胡桃木车厢纵深透视与暗红飞舞窗帘、压暗暮色海浪、漫天空白卡牌氛围极佳且右侧几近纯黑，仅走廊灭点与两张碎牌轻擦48%线（至约… |
| 44 | 过饱育婴室 | `things_overstuffed_brood` | B (`sce`) | R1 | `0px` | **14.61** AAA | 15.39 | 69.5% | 1.71M | `b30db003107f` | s2唯一严格满足一大两小共三只琥珀肉囊（s0多出第四只），主囊金核蜷虫与三囊底裂壳滴落酸液清晰、右侧暗紫几丁质脉络稳妥过渡至纯… |
| 45 | 礼貌的洞胃 | `things_polite_maw` | B (`sce`) | R2 | `0px` | **6.18** AA | 8.18 | 65.6% | 1.62M | `6202a61ee82d` | R2补抽s4（AA 6.6）：修正为真正平嵌于地砖裂口的巨型钝牙洞胃、粉舌与白餐巾刀叉金币红药水，零蟾蜍化。 |
| 46 | 药水试饮会 | `things_potion_tasting` | B (`sce`) | SHOWCASE_5 | `-115px` | **6.83** AA | 12.33 | 46.0% | 1.90M | `9ae28ec8a65e` | 首批已确认主推 s0（热汤+6瓶药水） |
| 47 | 未寄出的挂号信 | `things_registered_mail` | B (`sce`) | R1 | `0px` | **17.51** AAA | 17.56 | 68.2% | 1.59M | `c87df2380e8a` | s2木格柜、红火漆信件、暖黄铜灯、曲铜护栏及破邮袋绿瓶冒烟齐备且完整收于47%以内（W=17.8/17.9），远胜s0墓碑状糊… |
| 48 | 遗物修补摊 | `things_relic_workshop` | B (`sce`) | R1 | `0px` | **16.08** AAA | 16.25 | 77.2% | 1.62M | `21c0a05b6281` | s0木拱修补摊结构完整、暖灯与铁砧断金环/圆金遗物及护目镜橙甲虫水粉笔触统一且右侧纯黑（避开s2工作台铺白布像病床及左上飞出灰… |
| 49 | 退货柜台 | `things_returns_counter` | B (`sce`) | R1 | `0px` | **8.75** AAA | 13.58 | 46.1% | 1.76M | `5fd2461418a7` | s1苔藓石拱转角柜台道具最全，满格无乱码空白纸条、台面与左侧黄铜戳印、台后细链圆环/钟摆及铁链退货丝筐俱全且右侧深暗回廊过渡自… |
| 50 | 旋转书库的活字装订台 | `things_rotating_bindery` | B (`sce`) | R1 | `-120px` | **7.42** AAA | 12.74 | 59.8% | 2.20M | `383746e06193` | s1环形旋转书架、鹅颈黄铜灯、斜木格铅块、星形铜印章、绿皮书与冷钢锯齿断纸铡刀还原度最高（避开s2贯穿右底的亮灰栏杆），仅亮白… |
| 51 | 虚荣天平 | `things_scales_of_vanity` | B (`sce`) | R1 | `0px` | **13.78** AAA | 18.49 | 66.0% | 0.94M | `1e462738ecd2` | s2唯一正确呈现左盘金币、右盘滴血的双盘黄铜秤（s0双盘皆红晶、s1缺左盘）与背靠背蒙眼石像，锥形暮色光束右侧纯黑（W=14.… |
| 52 | 海上信号楼与扳道闸 | `things_sea_signal_switchbox` | B (`sce`) | R2 | `0px` | **14.53** AAA | 15.94 | 67.4% | 0.78M | `3a57cb6e5387` | R2补抽s3（AAA 15.1）：左缘雾海铁门+紧凑铆铁三闸机箱+分岔指示板与铜表全收于x<40%，右半暗舱壁极净。 |
| 53 | 影子寄存处 | `things_shadow_cloakroom` | B (`sce`) | R1 | `0px` | **9.10** AAA | 15.13 | 54.7% | 1.37M | `f4e113fafc22` | s0岩壁石拱、紫红小壁灯、兜帽暗影柜员、单名瘦长紫黑影子与木钩旧风衣最贴合文本且右侧渐暗稳妥（避开s1影子头部畸变糊块与s2多… |
| 54 | 沉默分饼桌 | `things_silent_banquet` | B (`sce`) | R1 | `0px` | **9.51** AAA | 17.50 | 75.8% | 1.42M | `d6f2128776cd` | s2猩红圆桌、暗红帷幕、吊灯与双烛台光影氛围最浓郁，银餐盖金属造型自然（优于s1像褶皱台灯罩）且左右暗处探出的试探黑手套手清晰… |
| 55 | 淤泥绞盘台 | `things_silt_winch` | A (`min`) | R1 | `-114px` | **13.09** AAA | 13.14 | 93.1% | 0.98M | `d3ba8606cfeb` | s2高视角八角苔藓石砌黑水潭水质深沉、油灯暖光与粗绳绑结鼓囊零钱袋笔触利落且底色纯黑蓝均匀（避开s0凭空半截袖手与s1铁臂直插… |
| 56 | 镀银试衣镜 | `things_silvered_gallery` | B (`sce`) | R1 | `0px` | **15.94** AAA | 16.99 | 60.0% | 1.29M | `7f9e56018a9a` | s2唯一严格三面蒙灰微斜立镜、红丝绒垫稀有遗物配暖光小铜灯且中镜隐现单眼眨眼微光倒影，帷幕柱廊自然渐暗至纯黑（优于s0误画四镜… |
| 57 | 谁去推门 | `things_spiked_door` | A (`min`) | R2 | `-437px` | **15.80** AAA | 15.82 | 90.2% | 1.25M | `8eb884e0c4d6` | R2补抽s3：彻底消除液体/熔浆误画，黑铁双开门微开透出干爽金色光楔，石阶配翻倒木签杯与干签。 |
| 58 | 过载接线亭 | `things_splice_booth` | A (`min`) | R1 | `433px` | **14.16** AAA | 14.21 | 93.9% | 0.95M | `4ded3313c8bc` | s1铆钉铁皮亭、红针圆表盘、浅青白发光敞开侧门、绕铜线木工具箱与双根连通冒火花焦断铜夹线还原精准且纯色底干净无乱码（优于s0闭… |
| 59 | 错印的集章册 | `things_stamp_book_event` | A (`min`) | R1 | `-31px` | **16.33** AAA | 16.46 | 90.6% | 1.09M | `1982e6405f2a` | s1完整保留木质检票台、无乱码发光集章册、红印泥、印章、短轨、铁艺护栏与黄铜剪票钳且成功移除背景石拱、纯色底干净紧凑（优于s2… |
| 60 | 未冷的星坯 | `things_star_blank` | A (`min`) | R1 | `-52px` | **16.53** AAA | 16.53 | 93.5% | 1.15M | `524aa9a777a6` | s0 完整保留单块裂石孤岛、粗糙石砧、炽缘剑坯、锻钳、矿渣与热烟火星且全主体严守 x≤44% 纯色暗底（s1 错成双剑、s2 … |
| 61 | 餐车调酒师的星海吧台 | `things_starlight_bar_car` | B (`sce`) | R2 | `0px` | **14.33** AAA | 17.13 | 53.8% | 1.64M | `cbadadc23ddf` | R2补抽s5（AAA 14.9）：去除clockwork桌钟歧义，精准绘出穿暗背心的铁铸人形机械调酒师、星海拱窗与三色微光酒瓶。 |
| 62 | 晒干的月光 | `things_sun_dried_moonlight` | A (`min`) | R1 | `-212px` | **14.93** AAA | 14.93 | 92.6% | 1.40M | `ab6fe9ade77f` | s0 双柱木架结构稳固、三片冰蓝半透明月光布与底部铜火盆忠实度最高且无多余杂物（s1 缺木架、s2 缺右立柱且悬空锅盖配汤碗像… |
| 63 | 漂流邮筒 | `things_sunken_postbox` | A (`min`) | R1 | `-63px` | **13.01** AAA | 15.54 | 89.7% | 1.39M | `3d125047b287` | s1 红铁剥漆邮筒笔触最锐利、顶盖恰好单只白鸟、皮包倾出双发光火漆漂流瓶与卷轴且主亮部稳居 x≤40% 纯暗底（d>40 止于… |
| 64 | 三只说谎的乌鸦 | `things_three_lying_crows` | B (`sce`) | R2 | `0px` | **10.65** AAA | 12.18 | 71.2% | 1.18M | `8523c1963fd2` | R2补抽s5（AAA 11.7）：精准锁定恰好3只乌鸦（眼镜/张嘴/缩翅）与3只倒扣金银铜圆碗，右半森林暗景自然。 |
| 65 | 潮汐走私暗道 | `things_tidal_smuggler_tunnel` | B (`sce`) | R1 | `-100px` | **8.44** AAA | 17.45 | 64.9% | 1.17M | `b90a307f5748` | 仅 s2 忠实呈现三座低矮水际石砌涵洞且中洞带菱格铁栅，配暖光油灯、吊链海图、浮木排与红柄撬棍（s0 仅单洞无铁栅、s1 墙上… |
| 66 | 头等车厢暗拍 | `things_train_auction` | B (`sce`) | R1 | `0px` | **16.95** AAA | 18.59 | 75.9% | 1.71M | `2f1c393ae04e` | s1 唯一同时做到拱窗深蓝星海、红丝绒餐桌与单名压帽礼帽客高举空白号牌，且全场景干净收束于 x≤46% 零 UI 侵入（s0 … |
| 67 | 日月双讲台 | `things_twin_lecterns` | B (`sce`) | R1 | `-110px` | **9.39** AAA | 11.81 | 47.8% | 1.74M | `12ac75d43482` | s0 左金日右银月双讲台造型极佳、吊铃与绷直金银细丝俱全且双台主体稳居 x=16%–42%（s1/s2 右台深侵入 x≈69%… |
| 68 | 铅封货柜 | `things_unclaimed_freight` | B (`sce`) | R1 | `-100px` | **11.88** AAA | 13.69 | 49.5% | 1.32M | `bcd0a8c068f9` | 与 _02 同选 s0（seed 70187）配对，顶部三条吊链与冷暗木板车厢机位衔接最严密，封箱铁带、锁扣、签牌与左侧撬棍完… |
| 69 | 铅封货柜 | `things_unclaimed_freight_02` | B (`sce`) | R1 | `-100px` | **11.56** AAA | 12.46 | 44.5% | 1.67M | `0c50fa7b60c6` | 与封箱态 s0 同种子配对，三条吊链与冷色调地板高度一致，单扇掀盖内金光草堆饱满且散落金币与空白清单严守 x≤43%（s1 箱… |
| 70 | 还没烧起来的火 | `things_unlit_fire` | A (`min`) | R1 | `-94px` | **15.90** AAA | 16.03 | 94.1% | 0.89M | `e23f865de7d9` | s0 严格无明火（仅冷焦木柴配微红余烬与零星火星），是唯一完整保留熏黑空白木牌的种子（s1 木牌变断枝、s2 缺失），浅青沙漏… |
| 71 | 墙缝账房 | `things_wall_crack_ledger` | B (`sce`) | R1 | `-130px` | **7.81** AAA | 13.36 | 46.3% | 1.44M | `e5d2e148bd9d` | s1 单只发青枯手自然自湿润石砖竖缝伸出并指尖滴水落向敞开空白账簿，远胜 s0（手腕齐平悬空切断且反指裂缝内）与 s2（账簿金… |
| 72 | 温热的育王巢房 | `things_warm_royal_cell` | B (`sce`) | R2 | `0px` | **11.71** AAA | 12.45 | 47.0% | 1.07M | `c0c7b637ca58` | R2补抽s3（AAA 12.6）：消除白泡山与怪脸，呈现温暖六角蜂巢壁、平浅发光金黄王浆池与双琥珀王茧，右半纵深达58%。 |
| 73 | 失重石秤 | `things_weightless_scale` | A (`min`) | R1 | `-45px` | **13.29** AAA | 13.47 | 83.6% | 1.31M | `7721b8db688c` | s0 唯一忠实呈现石秤力学结构与左沉右浮倾角，右盘高浮并伴冰蓝发光白羽与卷曲风带，主体收束于 x≤44.1%（s1 无秤杆错成… |

### 1.5 一键合入／按需排除／一键回滚脚本

脚本路径：[apply_selected_repaints.py](../../source_assets/event_lora_training/full_repaint_20261204/apply_selected_repaints.py)（默认 **Dry Run**，必须显式传 `--apply` 才会写入 `images/events/`，合入前校验备份存在并自动调用 `scripts/verify_project.py`）：

```powershell
# 预览将替换的 73 个文件（默认不写入）
python STS2_Things/source_assets/event_lora_training/full_repaint_20261204/apply_selected_repaints.py

# 全量合入 73 张（自动跳过 backrooms 与 reality_aligned_houses）
python STS2_Things/source_assets/event_lora_training/full_repaint_20261204/apply_selected_repaints.py --apply

# 合入时排除个别想保留旧图或另行精修的事件
python STS2_Things/source_assets/event_lora_training/full_repaint_20261204/apply_selected_repaints.py --apply --exclude things_bitter_quarrel

# 如需回滚全部 75 张现网原图
python STS2_Things/source_assets/event_lora_training/full_repaint_20261204/apply_selected_repaints.py --restore-all --apply
```

---

## 2. 设计与质量闭环（Design, Multi-Agent QA & Round-2 Reroll）

1. **多代理并行提示词编纂 + 严格自动清洗**：
   - 4 个并行 `research` 子代理（各 17 事件）逐张对照 `events_slice_{0..3}.json` 中英文案与 `old_live_slice_{0..3}.jpg` 旧图，严格划分 **Model A `v5`（`@sts2_ev_min`, `m=0.88, cfg=3.10`）** 与 **Model B `v4-R6`（`@sts2_ev_scenic`, `m=0.825`［越界重抽项提至 `0.85`］`, cfg=3.15`）**，`flow_shift=1.0`，`steps=36`。
   - 经 `47_validate_and_shard_prompts.py` 全量校验 **0 错误**：零 Danbooru 质量词、零正向否定词（如 `no/without/blind/eyeless/unlit/glossy/neon/outline`）、零 `minimal` 教堂窗触发词（`arched window/mullions/cathedral`）、全部看板／牌面／账本禁文字防乱码。
   - **多页连续性锁定**：`things_unclaimed_freight`（封箱态）与 `things_unclaimed_freight_02`（`OpenedPortraitPath` 开箱态）锁定同一 `scenic` 档位、同一组 3 种子（`70187` 胜出）及相同 `shift_x=-100px`，切页时三条吊链、冷暗木板车厢与箱位保持高度衔接。
2. **4 个独立视觉评审子代理逐张盲审 204 张初抽**：
   - 首轮 **`56/68`（`82.4%`）** 直接通过（`46 PASS + 10 SHIFT`）；**`12/68`（`17.6%`）** 检出真实语义／构图缺陷进入定向补抽（每项 3 新种子 = `36` 张，耗 `~18 分钟`）。
   - **11 / 12 补抽彻底升级**：修正 `abrupt_deck`（蜡烛→矮宽矩形牌堆）、`clockwork_finch_event`（畸形→黄铜机械雀配油灯）、`half_starry_night`（→精准 50/50 左星夜右素白亚麻画布）、`spiked_door`（熔浆液体→干爽石阶金色光楔）、`bilge_mines`（越界断柱→稳固接地 `AAA 14.6`）、`medusa`（硬白纸条光柱→柔和暗绿柱廊清晰蛇发）、`polite_maw`（蟾蜍→平嵌地砖裂口钝牙洞胃）、`sea_signal_switchbox`（越界→紧收左三分之一 `AAA 14.5`）、`starlight_bar_car`（`clockwork` 桌钟歧义→人形铁铸机械调酒师）、`three_lying_crows`（4 鸦正碗→恰好 3 鸦 + 3 倒扣金银铜碗）、`warm_royal_cell`（白泡山怪脸→平浅金黄六角王浆池 + 双琥珀王茧）。
   - **唯一诚实保留项**：`things_bitter_quarrel`《鹬蚌相争》的 R2 补抽虽精准画出苔兽对峙巨型独角仙，但右侧甲虫伸入 `x=60%–88%` UI 按钮区；因此主推保留右半极净的 **R1 `s2`（`AAA 8.2`）** 替代原垂柳占位图，R2 候选仍完整归档在 `candidates_1024x576/` 备查。
3. **打包精调**：`minimal` 档位自动计算亮部重心左齐至 `x=30.0%`；宽幅纯色底 `things_splice_booth` 经等比 `0.72×` 居中左齐（无裁切、保留 21 项 `PngInfo`），`Wmin@48` 从 `0.93` 跃升至 **`14.16 AAA`**，推动全量达成 **`73/73 (100.0%) AA/AAA`**。

---

## 3. 衍生物与中间资产（Derivatives & Intermediate Assets）

- **12 项定向补抽前后对照板（R1 回退稿 vs R2 三新种子）**：

![定向补抽第 1 页](../previews/event_lora_full_repaint_20261204/qa_reroll_page_01.jpg)
![定向补抽第 2 页](../previews/event_lora_full_repaint_20261204/qa_reroll_page_02.jpg)

- **暂存目录完整结构**（`source_assets/event_lora_training/full_repaint_20261204/`）：
  - `backup_live_75/`：75 张现网旧图原样备份 + `backup_sha256_manifest.json`
  - `candidates_1024x576/`：全部 **240 张**原始 `1024×576` PNG（204 初抽 + 36 补抽）+ 远端 manifest JSON
  - `remacri_2480x1399/`：全部 **68 张** `4x_foolhardy_Remacri` 超采样 `2480×1399` PNG
  - `packed_3440x1616/`：全部 **73 张** `3440×1616` RGBA 成品 PNG（含 5 张首批确认）
  - `native_1080p_zhs/`：**146 张** `1920×1080` 原生中文排版预览（73 旧 + 73 新）
  - `qa_sheets_204/`：8 页首轮四列评审板（`qa_page_01..08.jpg`）+ 2 页补抽评审板（`qa_reroll_page_01..02.jpg`）
  - `boards_final/`：7 页分页新旧 1080p 对照板 + `board_master_all_75_overview.jpg`
  - 元数据清单：`events_68_lore.json`、`prompts_68_master.json`、`prompts_reroll_12.json`、`stage1_metrics_204.json`、`stage1_metrics_r2_36.json`、`qa_round1_68.json`、`final_winners_68.json`、`packed_all_73_audit.json`
  - 一键合入／回滚工具：`apply_selected_repaints.py`

---

## 4. 动画渲染 GIF

本轮交付对象全部为**静态 `3440×1616` 事件插画原画**，不涉及骨骼动画、着色器动态脉冲／转场、粒子 VFX 或界面动效，故无适用 GIF 动图；视觉质量与实机排版已通过上述总览矩阵、7 页 1080p 中文新旧对照板及 2 页定向补抽对照板完成全量实图复核。
