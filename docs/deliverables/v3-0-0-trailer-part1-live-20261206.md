# `STS2_Things`（尖塔：琐事）`v3.0.0` 实机渲染更新宣传片 · 上篇（Part 1）交付记录

- **交付日期**：`2026-12-06`
- **范围约定**：严格按最新分镜执导制作 **上篇（Part 1，不含终局 Boss）**，在药水展示后于 `62.000s` 留出干净的「未完待续 · 终局 BOSS 即将揭晓」收尾衔接点，便于后续直接续接 Boss 下篇（音轨 `abyssal_inkmaw_boss_master.wav` 亦在 `src=75.77s` 处自然预留后段 `75.77–123.20s`）。
- **核心原则**：**零复用工作区既有预览视频/GIF**，全部动态地图、22 场新遭遇攻击定格与双专属 60fps 休息处均基于当前正式 `build/v114.0/STS2_Things.{dll,pck}` 在 **Godot 4.5.1** 中重新实机渲染；UI 框体、字体、地图节点图标、粒子与音效均复用解包原版《杀戮尖塔 2》素材；全片剔除所有出戏的开发/工程术语（零「原版画风重绘」「零覆盖原版」「骨骼数」「FPS」等字样）。

---

## 1. 成品文件与封装验收

| 项目 | 指标 / 路径 |
| --- | --- |
| **正式成品 MP4** | `build/trailer/sts2_things_v3_0_0_trailer_part1_1080p60.mp4` |
| **保留旧版（未覆盖）** | `build/trailer/sts2_things_v3_0_0_trailer_1080p60.mp4`（`v1` 120s 版完整保留） |
| **文件体积** | `79,719,531 bytes`（**`76.03 MiB`**） |
| **SHA-256** | `BB53EF058DD8917E408C9F0D29A2A58D4F313BFD58028918E37D6DA9178493F7` |
| **视频流** | `H.264 High@L4.2` · `1920×1080` · **`60/1 fps`（exact `3,720` 帧 / `62.000000s`）** · `yuv420p` · `BT.709`（`primaries / transfer / matrix` 全标，`tv` range）· `CRF 15` / `aq-mode=3` · 平均码率 `9.95 Mbps` |
| **音频流** | `AAC-LC` `48,000 Hz` Stereo · `319.5 kbps` · `62.000000s` · **音画漂移 `0.0000s`** |
| **MP4 原子序** | `ftyp (0) → moov (32) → free (93404) → mdat (93412)`（标准 `+faststart`） |
| **实解码响度（EBUR128）** | 两遍 **`linear` 纯线性模式** `loudnorm` · **`I = -15.4 LUFS`** · **`LRA = 7.5 LU`** · **`True Peak = -1.5 dBFS`**（无动态压缩抽吸） |

### 16 格全片实解码总览

![Part 1 16 格全片实解码总览](../previews/v3-trailer-p1-showcase-16grid.png)

---

## 2. 分镜设计与原版素材复用

全程锁定 `abyssal_inkmaw_boss_master.wav` **`102.0 BPM`**（`1 beat = 0.588235s`，`1 bar = 2.352941s`），Bar 6 交响重音（`src = 14.1176s`）精准对齐 `T0 = 0.350s`：

| 序号 | 段落 | 时间轴（秒） | 时长 | 画面与声音设计 |
| --- | --- | --- | --- | --- |
| 1 | **开场标题卡** | `0.000 → 5.056` | `5.06s` | 沿用参考图暗色日食星夜 + 原版 `relic_inspect_frame.png` 无拉伸金线角花 + 双 Boss 烫金徽章；上方 **`Slay the SPIRE II`** 与从 `archive/media/LOGO.png` 精准八连通提取的 **`Things`** 手写字标**同款象牙金渐变并排呈现**；**已移除底部「自 v2.0.13 以来最大规模内容更新」**。配 `cauldron_gong` + `toss_impact` + 原版 `logo_echo.wav`。 |
| 2 | **实机地图自上而下巡礼** | `5.056 → 12.115` | `7.06s` | Godot `NMapScreen` 现渲第三幕双线九列星盘地图（`1367×3055`），**严格自上而下滚动**（顶部双 Boss → 铁路/走廊交织节点 → 底部起点）；右侧复用原版 `reward_panel.png` + `reward_banner.png` 面板，全纯世界观文案。 |
| 3 | **地图 UI 抽离转场 #1：`map_monster`** | `12.115 → 13.585` | `1.47s` | 镜头平滑从地图底部推至目视核准的怪物节点 `(445, 2052)`，原版手绘笔刷环 `map_circle_1` 落环后，提取原版 `ui_atlas_0` `map_monster` 勋章（笔刷环压于图标底层零遮挡）悬浮放大并径向冲镜切入战斗。 |
| 4 | **16 场新普通/弱敌攻击峰值闪回** | `13.585 → 22.997` | `9.41s` | **16 场全新遭遇 × 1 拍（`0.588s`）**，每场 `24` 帧实机序列均在 `.spjson` 精确受击帧（`f_011`）触发 **3 帧顿帧（Hitstop）+ 铁甲战士受击硬直 + 微闪 + 镜头震动**，**零血条/意图/充能球 UI**，4 位不同官方英雄（故障、静默、储君、铁甲）同框，左下角原版 `hover_tip.png` 铭牌采用 `localization/zhs/encounters.json` 精确译名。 |
| 5 | **地图 UI 抽离转场 #2：`map_elite`** | `22.997 → 24.468` | `1.47s` | 切回实机地图锁定铁路精英节点 `(932, 1393)`，紫金光晕提取原版 `map_elite` 双角骷髅勋章冲镜入场。 |
| 6 | **6 场新精英攻击峰值闪回** | `24.468 → 31.526` | `7.06s` | **6 场第三幕精英 × 2 拍（`1.176s`）**（`衔日食影兽`、**首次实机渲染的 `贪婪巨著`**、**单只 `我（瓦库之余孽）`（已修正 3 手→1 手居中甩牌）**、`司闸鬼`、`燃煤胃炉`、`铁帆海盗船`含双滑索与 3 登船机兵），`36` 帧实机序列在 `f_016` 触发 **4 帧重顿帧**与专属重击音效。 |
| 7 | **地图 UI 抽离转场 #3：`map_rest`** | `31.526 → 32.997` | `1.47s` | 锁定火堆节点 `(682, 1212)`，提取 `map_rest` 火焰勋章后沿 `y = 540` **水平金色裂隙上下拉幕**；交响乐柔和低通 `-7.2 dB` 并叠入 `depths_a1_explore.wav` 独奏氛围。 |
| 8 | **双专属 60fps 休息处上下同屏** | `32.997 → 40.056` | `7.06s` | 上半屏 `live_corridor_dusk_1080p60.mp4`（`断廊悬空云海台`）、下半屏 `live_station_1080p60.mp4`（`海滨候车站`），均取精准 `537px` 等比视窗（**0% 拉伸变形**），中线 `6px` 熔金菱形分隔条，双标签左对齐于留白云海/海面零遮挡角色。 |
| 9 | **地图 UI 抽离转场 #4：`map_unknown`** | `40.056 → 41.526` | `1.47s` | 锁定问号节点 `(682, 1719)`，提取 `map_unknown` 冲镜切入暖色胡桃木桌面。 |
| 10 | **43 个新事件：左右加速洗牌堆叠 → 真 3D 弯曲牛皮纸包装 → 火漆与盖章** | `41.526 → 49.762` | `8.24s` | 暖色**胡桃木拼接书桌**上预先平铺展开的复古档案牛皮纸折页内，将全部 **43 张全新实装事件原画**（排除 `*_02.png` 及未合入暂存 LoRA）制成象牙白边明信片，**严格左→右→左→右交替**加速洗牌堆叠（立体声左右声像）；随后 4 片双面材质斜切折翼（内侧深色粗棉麻衬里 / 外侧压纹星盘蜂蜜牛皮纸 + 纤维细丝 + 微皱法线起伏 + 复古角花压印 + 右翼缝线与随纸 **实时 3D 翻转** 的 `PARCEL NO. 043` 标签）以 **真 3D 针孔透视 + 12 段平滑 Gouraud 弯曲网格**（零接缝线、顶端受光泛白、随高度动态扩散的左上台灯投射阴影、落纸 `4.8°` 阻尼气垫回弹）按 **下→上→左→右** 完整包覆（`940×622` 零露角）；两条 **4× 超采样双股螺旋编织麻绳** 从上下外缘向内拉紧并伴轻弹微颤；封口底部压印 **手浇酒红烫金高光火漆印章**（内嵌尖塔菱徽）；最终随逼近木柄印章投影重重盖下正片叠底干刷朱红 **「43 个新事件」** 印章（跨过右翼搭接缝处带 `1.5px` 真实物理断墨错位与 `2.2%` 纸包受压微陷）！ |
| 11 | **药水独立掉落波浪阵列 + 原生提示框** | `49.762 → 57.997` | `8.24s` | 暗色石廊地面透视铺设原版 `shop_rug.png`：主角瓶 `商契半价酿` 居中重力坠落+挤压弹跳+原版 `globby_spark` 溅射 → 其余 28 瓶去重模组药水径向波浪瀑布雨落定 `10+10+9` 多列阵列 → 底部原版 `hover_tip.png` 九宫格精确 `[gold]/[blue]` 依次展示 `商契半价酿`、`超荷四象浆`、`棱镜复刻液`（**完全清除「原版画风重绘」「零覆盖原版」「v3.0.0 新增」等出戏措辞**）。 |
| 12 | **Part 1 收尾衔接卡** | `57.997 → 62.000` | `4.00s` | `Slay the SPIRE II  Things` 金色锁标 + `未完待续 · 终局 BOSS 即将揭晓`，平滑淡出至纯黑与静音尾音。 |

### 关键 1080p 实解码静态图

![开场标题卡](../previews/v3-trailer-p1-title-hero.png)

![实机地图顶部与精英节点抽离勋章](../previews/v3-trailer-p1-map-and-portal.png)

![单只《我（瓦库之余孽）》攻击峰值实解码帧](../previews/v3-trailer-p1-vakuu-solo.png)

![双专属 60fps 休息处上下同屏](../previews/v3-trailer-p1-rest-split.png)

![真 3D 12 段弯曲牛皮纸折翼过程双联图](../previews/v3-trailer-p1-events-fold3d-2up.png)

![43 个新事件牛皮纸包装、编织麻绳、火漆与朱红印章](../previews/v3-trailer-p1-events-parcel.png)

![药水多列阵列与纯净原生提示框](../previews/v3-trailer-p1-potions-clean.png)

---

## 3. 新增 / 改动脚本与实机渲染衍生物

- **视频合成器**：`scripts/build_v3_0_0_trailer_part1.py`（支持 `--preview-keyframes` 快速校验与全量 BT.709 `CRF 15` 编码）
- **节拍音频母带器**：`scripts/build_v3_0_0_trailer_part1_audio.py`（与视频共享精确节拍常量，两遍 `linear` 模式 `loudnorm` 输出 `build/trailer/v3_trailer_part1_audio_master.wav`）
- **22 遭遇统一实机渲染探针**：
  - `tools/CaveGodProbe/TrailerLiveCaptureRegression.cs`（4 位不同官方英雄、全隐藏 HP/意图/球 UI、Spine `UpdateMode_Manual` 精准对齐 `.spjson` 受击帧与自定义 VFX）
  - `tools/CaveGodProbe/CaveGodProbeNode.cs`（新增 `--trailer-live-capture` 入口分发）
  - `scripts/render-trailer-live-monsters.ps1`（支持 `-Only <slug>` 定向补渲）
- **休息处探针微修**：`tools/JourneyRestSiteProbe/DepthsProbeNode.cs`（`dusk_shimmer` → `dusk_shimmer || wave_strength`）
- **现渲中间资产目录（`export_presets.cfg` 已排除，不进 PCK）**：
  - `build/trailer_live/map/live_journey_map_full.png`（`1367×3055`，裁剪净羊皮纸无侧栏文字）
  - `build/trailer_live/rest/live_corridor_dusk_1080p60.mp4`（`480` 帧 / `8.000s` Vulkan 60fps，`551` 断言 PASS）
  - `build/trailer_live/rest/live_station_1080p60.mp4`（`480` 帧 / `8.000s` Vulkan 60fps，`549` 断言 PASS）
  - `build/trailer_live/monsters/<slug>/f_000.png..` + `manifest.json`（`16×24 + 6×36 = 600` 张 `1920×1080` 无 UI 实机帧）
- **零侵入确认**：未改动 `STS2_Things/` 游戏本体 C# 代码、未改动 `dist/v3.0.0/`、未写入 Steam `mods/` 或个人存档，已清理 `build/trailer/audition_*.mp3` 临时试听文件。

---

## 4. 动画渲染循环预览（实解码自成品 MP4）

### 地图节点抽离冲镜 & 怪物 / 精英攻击峰值闪回

![地图节点抽离与攻击峰值闪回](../previews/v3-trailer-p1-portals-monsters.gif)

### 真 3D 弯曲牛皮纸折叠 → 编织麻绳 → 火漆印章 → 盖章特写（720p · 20fps）

![真 3D 牛皮纸折叠与火漆盖章特写](../previews/v3-trailer-p1-parcel-fold-closeup.gif)

### 43 个新事件左右加速洗牌堆叠 → 3D 牛皮纸包装 → 「43 个新事件」盖章

![43 个新事件洗牌堆叠包装盖章](../previews/v3-trailer-p1-events-shuffle-stamp.gif)

### 双休息处水平拉幕分屏 & 药水坠落弹跳波浪阵列

![双休息处分屏与药水波浪掉落](../previews/v3-trailer-p1-rest-and-potions.gif)

---

## 5. 验证记录

- **Godot 4.5.1 实机渲染**：`render-trailer-live-monsters.ps1` 零警告编译，`[TRAILER_CAPTURE_ALL_DONE] shots=22` 退出码 `0`；22 帧受击接触点拼图全数目视核验通过（零血条/意图泄漏、4 英雄齐全、全部处于真实攻击瞬间）；双 Vulkan 休息处探针分别通过 `551` / `549` 项断言；`test-journey-map.ps1 -RenderPreview` 零报错。
- **两轮关键帧 QA 打磨**：首轮抽检修复 4 项细节——扩大包装纸至 `928×616` 完整包覆 43 张微倾卡片并将麻绳移至双侧留空居中印章、右上角邮戳标签印字 `PARCEL NO. 043`、提亮地图节点勋章并将手绘笔刷环移至图标底层防遮挡精英犄角、双休息处标签统一左对齐于空白云海/海面零压角色、微调精英击中闪光保持轮廓锐利、将 `kreon_bold` 中圆点改为 `—`。
- **本地化一致性**：22 场遭遇中文名 100% 核对 `STS2_Things/localization/zhs/encounters.json`（含 `巡夜熄灯吏`、`双面星盘卫`、`残廊石匠与拱柱`、`失败作#C1001 四体`、`血翼悬蛾`、`倒挂绒虫`、`倒悬茧`、`贪婪巨著`）；3 瓶药水说明与数值核对 `potions.json`。
- **音视频封装与听感验收**：`ffprobe` 全断言通过（`0.0000s` 音画漂移、`BT.709`×3、`moov < mdat`）；4 段试听片段均经人工听感检查，响度两遍 `linear` 模式输出 `-15.4 LUFS / LRA 7.5 LU / -1.5 dBFS`。
