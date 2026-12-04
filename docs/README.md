# 文档目录 · Documentation Index

本目录集中存放 **尖塔：琐事（`STS2_Things`）** 的技术文档、制作规范、版本迁移记录与历史归档。

## 核心维护与使用文档

| 文档 | 说明 |
| --- | --- |
| [配置说明 (`CONFIGURATION.md`)](CONFIGURATION.md) | 全部配置键、权重/强制冲突规则、BaseLib/RitsuLib 可选入口与联机同步机制 |
| [双版本支持合同 (`DUAL_VERSION_SUPPORT.md`)](DUAL_VERSION_SUPPORT.md) | `v0.111.1` 与 `v0.113.1` 游戏 API 差异、版本隔离缝隙与发布要求 |
| [统一订阅包架构 (`UNIFIED_PACKAGE.md`)](UNIFIED_PACKAGE.md) | 四文件统一引导 DLL、运行时指纹选择与验证门禁 |
| [目录与清理约定 (`WORKSPACE_LAYOUT.md`)](WORKSPACE_LAYOUT.md) | 工程目录职责、编辑源隔离及 `clean_workspace.ps1` 清理规则 |
| [F2 诊断上报系统 (`bug-reporting-system.md`)](bug-reporting-system.md) | 内置反馈收集、战斗/手牌快照、脱敏存档与后台架构 |

## 美术与内容制作规范

| 文档 | 适用范围 |
| --- | --- |
| [怪物画风规范 (`monster-art-guidelines.md`)](monster-art-guidelines.md) | 怪物原画风格、提示词与 Spine 切分规范 |
| [战斗背景美术规范 (`background-art-guidelines.md`)](background-art-guidelines.md) | 战斗背景原画、原创地板与多画幅站位验收标准 |
| [事件美术规范 (`event-art-guidelines.md`)](event-art-guidelines.md) | 全幅事件插画构图、渐暗边界与 UI 安全区规范 |
| [事件设计规范 (`event-design-guidelines.md`)](event-design-guidelines.md) | 事件机制、奖励/代价梯度、多人流程与原版风味文案规范 |

## 最新精修与交付归档（Deliverables）

| 文档 | 内容 |
| --- | --- |
| [非模板四大创意事件交付 (`non-template-events-batch-20261204.md`)](deliverables/non-template-events-batch-20261204.md) | 4 项非传统模板创意事件（#7《潮汐走私暗道》地图下一层全联通/封口博弈、#9《三只说谎的乌鸦》648 题唯一解逻辑推理+伏击、#10《沉默分饼桌》联机专属秘密同时盲选囚徒困境、#11《鹬蚌相争》双幕三态残局战斗）、3 幅专属 `3440×1616` 水粉成品（#11 暂挂占位待 429 冷却补绘）、双版本零警告构建及 3,953 项探针 + 7 张 1080p 渲染验收 |
| [第三幕「征程」列车精英《燃煤胃炉》端到端交付 (`coalbelly-furnace-20261204.md`)](deliverables/coalbelly-furnace-20261204.md) | 第三幕列车专属精英第 2 组（`AllTrainEliteEncounters`，**首个并行森林列车 `Ruined + ParallelForestTrain` 战斗遭遇**）：定稿 V6-B 无手/无腿/无眼真一点透视车厢壁锅炉（`VP=(960,375)`、`36.4°` 前壁横跨地毯、`0.0°` 右桶身延展至 `x=2190px`）+ **V2 56 骨工业蒸汽骨骼动画深度精修**（`52` 槽 / `53` 附件 / `2048×2048` 图集、`max\|shx\|` 收紧至 `2.35°` 铸铁刚性、5 骨波浪风箱 `-27.5%` 压缩、因果链双拍待机 + 重力双弹哨盖、全 3 股双骨 S 焰 + 像素贴合铜管灼热线、`attack`/`whistle_cannon`/`blowout` 全真 3D 掀门、3 层滚动喷焰 + 炮口椭圆冲击环 + 4 枚独立弹跳炭渣 + 斜掠百叶蒸汽丝、两段式断铰砸地灰尘环与黑体暗红退火冷却、波登管 `Track 1` 气压表 `gauge_0..5`、`12/12` 项 60Hz 全绿）；`v114.0`/`v111.1` 双版零警告构建、**`351/351`** 探针全绿、5 张 `1080p` 静帧与 160 帧 `20 FPS` 全景/特写双 GIF |
| [第三幕「征程」长廊火堆休整室《断廊悬空云海台》端到端交付 (`journey-corridor-rest-site-20261204.md`)](deliverables/journey-corridor-rest-site-20261204.md) | 第三幕长廊线专属火堆休整室（`things_journey_corridor_rest_site.tscn`），与海滨候车站按 `JourneyRailwayPlan.IsRailStation` 自动双路线分流；`2520×960` 真超宽无缝外扩底图（MAE `2.9/255` 零镜像）；仅参考实机提取原版 `*_rest_site.tscn` 与 `combat_defect.png` 的 100% 无黑描边 5 位专属姿态（v5 精修：移除石长椅、重绘原版矮壮宽肩 3/4 背向鸡煲 `684×610` + 零黄铜形变多谐波披风、储君王座低俯角 `~15°` 透视校正 + 无拉伸小侍从、静默猎手 `-6.5°` 贴靠 3 号石柱实心阴面与石棱截断垂直 AO、站立烤火骨妹 + 渐深蓝鬼火/奥斯蒂、盘腿坐地铁甲）；3 枚 `4.0s` 无缝循环着色器联动晴朗/黄昏/弯月星空三时段与熄火冷却；`v114.0`/`v111.1` 双版本零警告构建、1,192 项全量原生 Vulkan 探针（含海滨车站回归、0 shader 报错）及回读审计 60 帧循环 GIF |
| [新增四瓶药水端到端交付 (`potions-new4-20261204.md`)](deliverables/potions-new4-20261204.md) | 新增 4 瓶兼顾机制深度与原版 2D 水粉画风的药水（故障稀有「超荷四象浆」四球顺次生成、共享普通「清澄露」清 Hand 可除侵蚀保解构 + 减 2 弱脆伤 + 抽 1、静默罕见「蚀脉毒萃」先毒 5 再立即触发 1 次、共享罕见「商契半价酿」斜 42° 裹红绸火漆金秤纹小方瓶，仅限非战斗真实商店投向商人享下一笔 5 折、不与猜拳叠加、购 1 件回原价、离开失效），含原版 256px/60px HUD 对照及双版本 (`v114.0`/`v111.1`) 探针全绿验收 |
| [第二幕「深处」多人联机数值缩放平衡调优交付 (`depths-multiplayer-balance-20261204.md`)](deliverables/depths-multiplayer-balance-20261204.md) | 全部 23 组深处遭遇战 1P–4P & 5P+ 联机全量审计与 7 项调优（对齐 `v0.114.0` 原版 1× 力量与 `P×M` 锚点）：吸血血蛭/水蛭母体移除全局力量改用个人减益「血蚀 / Blood Taint」+ `2P+` 多数再寄生、逆流蝾螈 `2P+` 每次 `+1` 全队封顶 `2/3`、人面塔诡笑面全人数统一 `+2`/回合、收音水母 `3P–4P` 攻频门槛 `1→2`、馋嘴洞胃人均向上取整力量与 `2P–4P` 格挡封顶、菌根双生子联机首次镀层逆缩放（4P `14/21→9/14`）、刮甲石蚓 `3P+` 重击除数与 `5P+` 吸盾归一化；`v114.0`/`v111.1` 双版本零警告构建及 16 次原生探针（双版合计 13,352 项断言）全绿 |
| [Anima 双风格原版事件插画 LoRA（`v3` 黄金校准版）端到端交付 (`anima-dual-event-lora-v3-20261204.md`)](deliverables/anima-dual-event-lora-v3-20261204.md) | 基于 `anima-base-v1.0` 与 100% 纯原版无黑线事件原画拆训两套独立事件 LoRA（**Model A `@sts2_ev_min` 极简纯色留白 21 场景** / **Model B `@sts2_ev_scenic` 丰富实景渐暗 17 场景**），历经 3 轮完整训练（`dim=24/12`, `network_dropout`, 单调暗部底色抬升, 精确 `1024×576` 零畸变分桶）与 4 轮零上下文盲审子代理验收：**Model A `4.50→8.65/10 PASS`**（`ep16, m=0.88, cfg=3.7`, `UIr=0.00%`）、**Model B `3.50→8.40/10 COND_PASS`**（`ep16, m=0.84, cfg=3.45`, `bgL=16.4` 对齐原版 `16.1`, 5/6 WCAG AAA 优于原版），含 ComfyUI 配方、SHA-256 校验与四行 24 图对比板（总耗仅 `~31.8 CU`，Colab 已归零关机） |
| [第三幕「征程」常规双怪《越框肖像画与静物陪框》端到端交付 (`unframed-portrait-20261204.md`)](deliverables/unframed-portrait-20261204.md) | 征程第 7 组走廊常规双怪战（暮色拱廊 `NJourneyCorridorBackground`）、`遁入画境`（单回合失血 `55×人数` 应急入画获 `1` 层原生 `无实体` / T3 主动入画获 `2→1` 层覆盖下整回合）与 `构图锚点` 击毁陪框震出反制、原版哑光水粉双框立绘与 2 枚原生图标、**40 骨/30 骨 2.5D 骨骼动画深度精修**（肖像画解析 2 骨抓框 IK `0.0000px` 误差 / 框后 7 圈厚涂水粉漩涡 / 顺序吸入与绝望留爪 / 4 股液态衣摆 / 4 枚重力油滴 / 下颌与领结，MAE `1.355`；陪框暗箱逆向视差 / 悬空铜壶倒漆 / 骷髅越框喷彩 / `shx` 错切器物腾空 / 熄烛青烟与全员倾倒堆叠，MAE `2.017`，全帧 0 反转 0 漂移）、手绘油画特效 `NPaintSplashVfx`、`v114.0`/`v111.1` 双版本零警告构建、367 项无头回归、0 报错 1080p 定格与 157 帧 20 FPS 双 GIF |
| [第三幕「征程」Boss《杰作 #A0002 日 · #A0003 月》与第三阶段《未竟之作 #A???? 曀》精修与 S/A 演出交付 (`sun-and-moon-phase3-eclipse-20261204.md`)](deliverables/sun-and-moon-phase3-eclipse-20261204.md) | 序列编号更名（`杰作 #A0002 日` / `杰作 #A0003 月` / `未竟之作 #A???? 曀`）与 `v0.114.0` 原版极简文风对齐、彻底移除卡通卷浪与日食 4 处出戏环、真实纸张任意位置透明烧孔与渐进燃尽化灰手牌特效（`1.5×` `570×750` 透明 `SubViewportContainer`）、**全套 S/A 级电影演出增强（零新增 Harmony 补丁）**：列车变速与合朔近时停（`1.45×→0.08×`）、英雄环境光染色（仅写 `Visuals.Modulate` 保护血条）、合朔推镜/暗角/白金闪光/壁灯闪烁/BGM 轻压/电线杆避让、`0` 能量与悬停结束回合燃蚀紧迫度联动、博物馆馆藏编号铭牌 `NSunAndMoonArchiveBanner`（`#A0002 + #A0003 → #A???? 未竟之作 · 曀` 坍缩 + 血条 `0002/0003` 残影闪烁）、零 GC 空间因果 VFX `NSunAndMoonCelestialVfx`（2 点钟钻石环白金光枪、火星精准穿孔、3 缕金灰回流日冕与寒月霜风）、日冕粒子珍珠金色板同步、全链路 GPU/CPU 性能优化、`v114.0`/`v111.1` 双版本零警告构建、0 报错 15 张 1080p 定格与 3 段实机循环 GIF |
| [第三幕「征程」新弱敌《错印活字偶 ×2》端到端交付 (`misprint-type-imps-20261204.md`)](deliverables/misprint-type-imps-20261204.md) | 征程第 3 组走廊弱敌（旋转无限木质书库双偶战）、红刃/蓝盾回合末同步翻印机制与 3 枚原生能力图标、第三幕原版哑光水粉迷你机械人设（左 3/4 头身校准）、27 骨 2.5D 动作精修（独立目镜/胸核视差/液压颈/2 骨膝弯 IK/3 段 S 曲线甩鞭/差异化红蓝待机/实感顿帧/18 动作 0 反转 0 漂移）、程序化木刻特效、`v114.0`/`v111.1` 双版本零警告构建、206 项无头回归、1080p 定格与全景+近景 20 FPS GIF |
| [原版风味六大新事件与《海上信号楼》文案精修交付 (`vanilla-flavor-events-batch-20261204.md`)](deliverables/vanilla-flavor-events-batch-20261204.md) | 6 项纯原版风味新事件（《潜水钟》《只卖一件的古董亭》《漂流邮筒》含双人顺时针换牌同步、《失重石秤》含原版愚行诅咒与迅速2附魔、《头等车厢暗拍》《拱廊午夜竞拍》15g 起拍商店遗物动态竞拍）、《海上信号楼与扳道闸》原版短句文案精修、6 幅 `3440×1616` 零渗入水粉事件图、`v114.0`/`v111.1` 双版本零警告构建及 3,708 项探针 + 10 张实机 1080p 渲染验收 |
| [第三幕「征程」海滨候车站纯氛围视频（1080p60）交付 (`journey-rest-site-ambient-video-20261204.md`)](deliverables/journey-rest-site-ambient-video-20261204.md) | 基于 `03:15` 全量正式 `STS2_Things.{dll,pck}`（含篝火热浪折射、故障机器人披风布料物理、远海滑翔海鸟与信号灯绿雾、原版斑驳暗核幽蓝鬼火与颅骨基底渐隐、湿沙波光与电线风摆）实机渲染 `v2` 全员 5 人无 UI 连续 5,640 帧 BT.709 `CRF 15` 成品，搭配《風を待った日》70 BPM 逐采样锁相无痕精剪 `94.0s` 母带与一键渲染脚本 `scripts/render-journey-rest-site-video.ps1` |
| [全模组药水原版画风重绘交付 (`potions-vanilla-restyle-20261204.md`)](deliverables/potions-vanilla-restyle-20261204.md) | 全部 21 瓶通用／职业／共享旧药水原版 2D 哑光水粉全量重绘（含 `hearthside_brew`、`starforge_grit`、`porcelain_seal`、`shared_kettle`、`negentropy`、`cinder_jar`、`lancet_vinegar` 等结构/倾角/笔触重塑），汇总对齐 `v6` 13 瓶事件药水、`--keep-painted-glass` 抠图加固、`v114.0`/`v111.1` 零警告双版本编译及药水探针全绿验收 |
| [杀戮尖塔 2 数值平衡分析与人面塔调优交付 (`human-face-tower-balance-20261203.md`)](deliverables/human-face-tower-balance-20261203.md) | `v0.114.0` 全局/二幕数值基线分析、人面塔四面血量微调（`392/422`）与力量雪球收敛（破面 `+1/+2`、取消连击加力）、F2 诈降隐身攻击等 5 项高危机制/联机 Bug 修复、中英同步、`v114.0`/`v111.1` 零警告双版本构建与 267+380 项探针验证 |
| [第三幕「征程」海滨候车站火堆休整室精致打磨交付 (`journey-rest-site-coastal-station-20261203.md`)](deliverables/journey-rest-site-coastal-station-20261203.md) | 露天哥特铁艺海滨候车站 32:15 实绘外扩底图（零镜像）、无接缝解析海面与 4s 循环暖光池着色器、鸡煲站台平视透视重修、骨妹/奥斯提拆分与实时动态黑核幽蓝鬼火、全员双层接地投影与月夜熄火联控、`v114.0`/`v111.1` 零警告双版本构建、Godot 4.5.1 459 项原生探针及 60 帧实机循环动图 GIF |
| [征程列车事件《星海吧台》与《海上信号楼》交付 (`journey-bar-car-and-switchbox-20261203.md`)](deliverables/journey-bar-car-and-switchbox-20261203.md) | 2 项第三章列车专属事件（三阶段自定义调酒 12 药水 + 联机共享地图节点改写）、2 件事件遗物（超速罚单/星轨时刻表）、13 瓶事件药水（`v6` 原版哑光水粉重绘、无角标）、原版硬切折面事件图与粉彩水粉遗物、`v114.0`/`v111.1` 零警告双版本编译及 3634 项探针验证 |
| [静默猎手罕见技能牌《销毁证据》交付 (`destroy-evidence-card-20261203.md`)](deliverables/destroy-evidence-card-20261203.md) | 1→0 费保留技能牌、本回合非奇巧弃牌消耗 Buff（零 Harmony 原生实现）、Colab Anima v2 卡面（A1）与 Buff 图标、配置开关及双版本 59 项行为回归验证 |
| [想象之兽纯字符形态精修交付 (`imagination-beast-ascii-20261203.md`)](deliverables/imagination-beast-ascii-20261203.md) | 纯字符形态资产、4 枚 GLSL 着色器、`BackBufferCopy` CRT 隔离、整手实时缩放（`[首位 ×2]` 费用上限 3 / `[其余 ÷2]`）、48 帧手牌与动态乱码铭牌 GIF 及衍生物清单 |
| [想象之兽七形态编舞、状态机与第三章 Boss 平衡重制交付 (`imagination-beast-rework-20261203.md`)](deliverables/imagination-beast-rework-20261203.md) | R1/R2/R3 重制落地、24 路零碰撞音效、4 人联机极繁精准缩放、整手字符缩放、七形态常驻乱码打字铭牌、全量原版文案对齐、动效 GIF 与回归验证矩阵 |

## 子目录分类

| 目录 | 内容 |
| --- | --- |
| [`deliverables/`](deliverables/) | 每次内容制作／精修的成品、设计、衍生物盘点与 GIF 动效交付文档（近期：[列车海滨路段海景](deliverables/journey-train-coastal-scenery-20261203.md)、[想象之兽纯字符形态](deliverables/imagination-beast-ascii-20261203.md)、[蔓生悬垂怪精修](deliverables/overgrowth-hanging-polish-20261203.md)） |
| [`releases/`](releases/) | 各正式版本的中英文更新说明与工坊发布记录（`v1.25.x` – `v2.0.2`） |
| [`migrations/`](migrations/) | 历次游戏大版本升级（`V108` – `V113`）的 API 漂移与迁移文档 |
| [`adr/`](adr/) | 架构决策记录（Architecture Decision Records） |
| [`reports/`](reports/) | 玩家 F2 反馈报告排查、复现记录与性能专题分析（近期：[2026-12-04 全仓代码审查、性能优化与真机核验落地报告](reports/repo-audit-and-perf-pass-20261204.md)、[2026-12-04 活体巨岩 Android 反射扫描彻底加固](reports/cave-god-android-reflection-hardening-20261204.md)、[2026-12-03 人面柱 Android/STS2Mobile 闪退排查与兼容性加固](reports/human-face-column-android-hardening-20261203.md)、[2026-12-03 余影魔×势不可挡无限循环与人面塔愚者箭矢修复](reports/fleeting-echo-juggernaut-and-fool-arrow-fix-20261203.md)、[2026-12-03 玩家反馈三项 Bug 排查与修复](reports/player-feedback-fixes-20261203.md)） |
| [`archive/`](archive/) | `1.x` 阶段各怪物、事件、动作精修与数值校准的历史研发记录 |
| [`previews/`](previews/) | 文档引用的 GIF 动效预览、成品定格与衍生物展示图 |
