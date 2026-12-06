# `v3.0.0` Steam 创意工坊主图标与 10 张旗舰展示图重制交付

> **交付日期**：2026-12-06  
> **对应条目**：`尖塔：琐事-STS2_Things`（Steam Workshop ID `3747607944`）  
> **基线对照**：`D:/Download/ModUploader-win-x64/STS2_Things-workshop/`（现网 `v2.0.0` 时期 `1` 主图标 + `6` 展示图，生成于 `2026-11-21`）  
> **落盘目录**：`build/workshop/v3.0.0/`（**仅本地 staged 落盘，未修改 `ModUploader` 现网上传目录，未执行 Steam / GitHub / R2 推送**）  
> **可复现脚本**：[`scripts/build_v3_0_0_workshop_media.py`](../../scripts/build_v3_0_0_workshop_media.py)

---

## 一、成品（Finished Artifacts）

### 1.1 `v2.0.0 → v3.0.0` 升级总览

![v2 vs v3 对比](../previews/v3-workshop-before-after.png)

![v3.0.0 主图标与 10 张展示图总览](../previews/v3-workshop-contact-sheet.png)

### 1.2 双版 1:1 主图标（`现实之兽 × 日全食钻石环`）与多尺度 Steam 网格实景审阅

按用户要求，主图标保留官方 `Slay the SPIRE II / Things` 居中高辨识度骨架，左侧底图替换为实机 35mm **「现实之兽」**（暴风雨大西洋座头鲸完整身姿：吻部、胸鳍、尾鳍），右侧为无电杆遮挡的 **「未竟之作 #A???? 明」日全食钻石环**，两侧海平线精确对齐、由鎏金斜切光缝分隔；同步产出 **原版青蓝 `II`（主推）** 与 **宣传片纯金 `II`（备选）** 两版。

![主图标多尺度 Steam 网格审阅](../previews/v3-workshop-icon-audit.png)

| 主推：`image.png`（原版青蓝 `II`） | 备选：`image_gold.png`（宣传片纯金 `II`） |
| :---: | :---: |
| ![青蓝 II 主图标](../previews/v3-workshop-icon-cyan.png) | ![纯金 II 主图标](../previews/v3-workshop-icon-gold.png) |

### 1.3 10 张 `1920×1080` 旗舰展示图（全实机渲染）

| 序号 | 预览 | 主题 |
| :---: | --- | --- |
| `01` | ![01 征程总览](../previews/v3-workshop-01-journey.jpg) | **全新第三幕「征程」**：双线星盘铁道地图 + 海滨候车站 / 断廊悬空云海台 + 可破坏陈设 & 全模组体量金铭栏 |
| `02` | ![02 想象之兽](../previews/v3-workshop-02-imagination.jpg) | **终局首领 · 想象之兽**：星夜 / 35mm 现实双联 + 居中六叶光学快门圆徽 + 其余 6 大艺术世界 + `0%→100%` 腐蚀与径向波进度条 |
| `03` | ![03 日月明](../previews/v3-workshop-03-solunar.jpg) | **终局首领 · 日 · 月 · 明**：阶段 I 月 / 拂晓喘息（1 回合无怪喘息）/ 阶段 II 日 / 阶段 III 未竟之作 #A???? 明（日全食钻石环 + 合朔初亏小窗） |
| `04` | ![04 十首领殿堂](../previews/v3-workshop-04-ten-bosses.jpg) | **10 位原创首领 · 全员专属战曲**：`2×5` 殿堂、统一鎏金地图徽记与经源码核验的精确章节标签 |
| `05` | ![05 新精英与遭遇](../previews/v3-workshop-05-encounters.jpg) | **全新精英与跨章遭遇**：铁帆海盗船、我（瓦库之余孽，单手实机）、衔日食影兽、燃煤胃炉、司闸鬼、贪婪巨著、越框肖像画（双画完整入框）、第一幕「密林」血翼悬蛾 |
| `06` | ![06 五大小游戏](../previews/v3-workshop-06-minigames.jpg) | **五大互动联机小游戏**：铜鼎争宝、暗渠货栅、古藤刻痕盘、蚌口夹珍、古林落籽盘（全 5 款触屏适配，彻底修复 `v2` 小字断笔） |
| `07` | ![07 81 奇遇事件](../previews/v3-workshop-07-events.jpg) | **81 项跨章节奇遇事件**：星海吧台、三只说谎的乌鸦领衔，涵盖旋转装订台、海上信号楼、沉默宴桌、半幅星夜、贤者之石、倒走的挂钟、潜水钟、借牌老藤、虚荣天平 |
| `08` | ![08 药水秘牌遗物附魔](../previews/v3-workshop-08-arsenal.jpg) | **药水 · 秘牌 · 遗物与附魔**：18 瓶 `256×256` 高清药水架 + 原生 `hover_tip` 聚焦（商契半价酿 / 超荷四象浆）+ 5 张 `v3` 新/重做卡牌扇阵 + 全 9 种原创附魔 + 12 件遗物金框陈列 |
| `09` | ![09 第二幕深处](../previews/v3-workshop-09-depths.jpg) | **第二幕「深处」完整生态**：深处石板地图（`50/75/100G` 付费横路）+ 异彩史莱姆 / 刮甲石蚓 + **全 4 组专属精英**（补齐 `人面柱`） |
| `10` | ![10 原生配置页](../previews/v3-workshop-10-settings.jpg) | **原生可视化配置 · 全平台适配**：全宽无裁切 3 栏实机中文 UI（Tab 0 金框高亮 `手机模式` / `低性能模式` + Tab 1 `想象之兽` 调参弹窗 + Tab 3 `81` 奇遇实时概率） |

---

## 二、三规格产物清单与校验哈希（`build/workshop/v3.0.0/`）

全部 Steam 上传规格严格满足 **`< 940 KB`（`962,560 B`）**，在 `ISteamUGC` 硬上限 `1,048,576 B`（`1 MiB`）下留有充足安全裕量；完整 JSON 清单见 `build/workshop/v3.0.0/manifest_v3.json`。

| 文件名 | 无损母版 (`masters_hd/`) | Steam PNG (`steam_png/`, `< 940 KB`) | 高清 JPG (`steam_jpg_1080p/`, `q=95 4:4:4`) |
| --- | :---: | :---: | :---: |
| `image.png`（青蓝 `II`） | `1024×1024` · `955.3 KB` (`5B994327`) | **`960×960` · `879.9 KB`** (`081DB422`) | `1024×1024` · `369.3 KB` (`96BB5585`) |
| `image_gold.png`（纯金 `II`） | `1024×1024` · `939.4 KB` (`81426AE3`) | **`960×960` · `866.6 KB`** (`1A6B9B23`) | `1024×1024` · `368.1 KB` (`15B97855`) |
| `01-act3-journey-overview.png` | `1920×1080` · `1761.7 KB` (`3D65116A`) | `1280×720` · `914.4 KB` (`8AB13693`) | `1920×1080` · `702.9 KB` (`BC1A3A0C`) |
| `02-boss-imagination-beast.png` | `1920×1080` · `2374.2 KB` (`F9A44EEE`) | `1120×630` · `937.8 KB` (`19E4A7F8`) | `1920×1080` · `922.5 KB` (`8C168023`) |
| `03-boss-sun-and-moon.png` | `1920×1080` · `1706.4 KB` (`55E84545`) | `1280×720` · `885.5 KB` (`6874114D`) | `1920×1080` · `642.0 KB` (`1612200A`) |
| `04-all-ten-bosses-bgm.png` | `1920×1080` · `1907.9 KB` (`6021697A`) | `1200×675` · `905.7 KB` (`D2EF0306`) | `1920×1080` · `796.6 KB` (`B58C08C2`) |
| `05-new-elites-encounters.png` | `1920×1080` · `1878.6 KB` (`0613B6B0`) | `1200×675` · `870.8 KB` (`418161FC`) | `1920×1080` · `784.9 KB` (`CC9A7CFB`) |
| `06-five-minigame-events.png` | `1920×1080` · `1913.0 KB` (`C0D1A023`) | `1200×675` · `897.5 KB` (`AFE4F976`) | `1920×1080` · `746.1 KB` (`B447D3FD`) |
| `07-81-events-gallery.png` | `1920×1080` · `1329.2 KB` (`8AFE8183`) | `1440×810` · `863.9 KB` (`EDAC6AF7`) | `1920×1080` · `621.0 KB` (`8A6FB2B7`) |
| `08-potions-cards-relics.png` | `1920×1080` · `1256.6 KB` (`A2F5F115`) | `1440×810` · `869.1 KB` (`972E929A`) | `1920×1080` · `732.2 KB` (`CDA4F335`) |
| `09-act2-depths-ecosystem.png` | `1920×1080` · `1715.0 KB` (`77ABB907`) | `1280×720` · `910.2 KB` (`5333B771`) | `1920×1080` · `641.1 KB` (`C0D711C5`) |
| `10-settings-mobile-compat.png` | `1920×1080` · `1105.9 KB` (`5706FBF9`) | `1440×810` · `749.5 KB` (`3BEA3A42`) | `1920×1080` · `671.3 KB` (`60903E49`) |

---

## 三、设计口径与相对 `v2.0.0` 的核心缺陷修复

1. **排版防断笔升级**：改用 **2× 超采样** 渲染鎏金三段纵向渐变宋体（`SourceHanSerifSC-Bold`）与加粗 `spectral_bold` 英文副标（外描边严格位于字形填充底层、`sub_size >= 15–20px`），并用矢量绘制的 **4 角古铜金菱形 `◆`** 取代 `kreon_bold` 错位点号，彻底消除 `v2` 缩图断笔（`BILGE GPATE` → `BILGE GRATE`、`CIAM CLAW` → `CLAM CLAW`、`GPAVETIDE` → `GRAVETIDE`、`DRFAD / Bcss` 清零）。
2. **纯玩家向文案与源码级事实校准**：
   - 清除全部内部/开发向词条（`986 骨巨碑`、`FULL SPINE 4.2 RIGS`、`3440×1616 HD ART`、`原版画风重绘`、`零覆盖原版`）。
   - 对照 `STS2-V111/localization/zhs/acts.json` 统一官方译名：**`密林` / `暗港` / `巢穴` / `荣耀`**（修正 `底港` → `暗港`、`荣光` → `荣耀`）。
   - 对照 `MonsterContentPatches.cs` 校准全部 10 位 Boss 归属（`放缩巨甲虫` → `第一幕 · 密林`、`墓潮蛞蝓` & `腐化之遗` → `第一幕 · 暗港`）。
   - 对照 `enchantments.json`、`cards/*.cs`、`ThingsModConfig.cs`、`ThingsDepths.cs` 更新真实数值：`381` 配置项（`379` 同步 + `2` 本地）、`永冻` 附魔、剔除已删卡牌 `追忆`、更新 `对撞`（`1`费 `10`伤 `-2`力）/`异鱼症`（`2`费 `1`无实体+呼唤）、补齐 `深处` 第 4 精英 `人面柱` 与 `50/75/100G` 横路。
3. **两轮实图 QA 精修闭环**：
   - 封面按用户指定将左侧从「星夜想象之兽」换为 35mm **「现实之兽」**，消除首轮右上双日食重影与左侧水平接缝，并取消 `left_src` 右边界夹紧（`sc_l = 0.61`），令座头鲸从吻部到尾鳍完整呈现在左下视野。
   - 第 2 张居中校准六叶光学快门圆徽；第 3 张将 `合朔初亏瞬间` 小窗下移至右下空白区（零遮挡铁甲战士）并修正 `1 回合无怪喘息`；第 5 张右移 `越框肖像画` 完整容纳双画框；第 10 张改用顶部独立标题帽 + 全宽 `contain` 三栏（零裁切左右文字、`3.1%/3.2%` 实时概率及弹窗按钮）并按网格像素精准金框标注 `手机模式` 与 `低性能模式`（`y=728..948`）。

---

## 四、衍生物、动画说明与发布边界

- **复用母带与中间资产**：`build/trailer_live/bosses_60fps/*.mp4`、`build/trailer_live/rest/*.mp4`、`build/trailer_live/map/live_journey_map_full.png`、`build/trailer_live/monsters/*/*.png`、`images/potions/large/*.png`（`256×256`）、`images/relics/*.png`、`images/enchantments/*.png`、`images/events/*.png`、`images/map/*_boss_icon.png`、`promo_v2/renders/{bosses,creatures,minigames}/*.mp4`、`archive/media/LOGO.png`。
- **可复现命令**：
  - 全量导出：`python STS2_Things/scripts/build_v3_0_0_workshop_media.py`
  - 局部重渲（PowerShell 需加双引号）：`python STS2_Things/scripts/build_v3_0_0_workshop_media.py --only "cover,10,review"`
- **动画 GIF 说明**：本轮交付全部为 Steam 创意工坊静态主图标与展示图（无骨骼/动效代码改动），因此不另生成 `.gif`；对应 `v3.0.0` 动态演示 GIF 请参阅 [116s 实机宣传片终版交付](v3-0-0-trailer-final-live-20261206.md)。
- **验证与未发布边界**：已完成全部 12 项母版、缩图 Steam PNG 抽检及 `512/268/128/64px` 网格模拟人工目视复检；**未触碰** C# 游戏代码、`dist/v3.0.0/`、Steam `mods/`、个人配置 `STS2_Things.cfg` 及 `D:/Download/ModUploader-win-x64/STS2_Things-workshop/`（现网 `image.png` 时间戳仍为 `2026-11-21 14:33` / `713,691 B`），亦**未推送** Steam 创意工坊 / GitHub / Cloudflare R2。
