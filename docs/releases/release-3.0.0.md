# 尖塔：琐事 3.0.0 — 征程 / STS2 Things 3.0.0 — The Journey

> **发布日期**：2026-12-06  
> **版本范围**：`v2.1.2`（`0df428a8`，公开基线） / `v2.0.13`（`2a77a3b9`，大版本累计）→ **`v3.0.0`**  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版，`511` 模型）** 与 **`v0.114.0`（public-beta 恐惧 / 急速模式，`521` 模型）** —— 单一四文件统一包自动识别加载，**零 `RitsuLib` / `BaseLib` 前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.0.0`)](https://github.com/adnermo/STS2_Things/releases/tag/v3.0.0) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.0.0/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 核心体量总览（`v2.0.13 → v3.0.0`）

| 维度 | 变化（`2.0.13 → 3.0.0`） | 净增 / 说明 |
| --- | :---: | --- |
| **自定义章节** | `1 → 2` | **`+1`** 全新第三幕《征程 / The Journey》 |
| **专属首领（Boss）** | `8 → 10` | **`+2`** 第三幕并列双终局 Boss（**全 10 位均有专属战曲**） |
| **遭遇（`Encounters/*.cs`）** | `33 → 58` | **`+25`**（21 征程 + 3 密林倒悬 + 1 巢穴黄金甲虫） |
| **怪物源码（`Monsters/`）** | `59 → 111` `.cs` | 含 10 个想象之兽形态文件 |
| **Spine 骨骼（`.spjson`）** | `35 → 70` | **`+35`** 套全新骨骼 |
| **着色器（`.gdshader`）** | — | 共 **`80`** 套（含 **`15`** 套 `*_lowperf.gdshader` + **`2`** 套 `*_mobile.gdshader`） |
| **专属休息处场景** | `1 → 3` | **`+2`**（海滨候车站 / 断廊悬空云海台） |
| **原创音乐分轨（`music/`）** | `11 → 35` `.wav` | **`+24`** 轨（征程双路线 7 轨 + 休息处 1 轨 + 想象之兽 9 轨 + 日月明 7 轨） |
| **卡牌（具体类）** | `12 → 63` | **`+52`** 新增 / `5` 重做 / `1` 移除（`追忆`） |
| **遗物** | `15 → 38` | **`+23`** 全新事件遗物 / `15` 旧遗物图标精修 |
| **药水** | `0 → 38` | **`+38`**（25 池药水 + 13 事件药水；29 幅独立原画；零覆盖原版） |
| **奇遇事件** | `38 → 81` | **`+43`** 全新 / `38` 文案重修 / `5` 联机小游戏触屏与音效升级 |
| **能力（`Powers/*.cs`）** | `63 → 118` | 全面精修双语原版文风 |
| **附魔 / 苦痛 / 休息处选项** | `5→9` / `3→11` / `1→4` | **`+4`** 附魔 · **`+8`** 手牌苦痛 · **`+3`** 休息处动作 |
| **原生可视化配置项** | — | **`381`** 项（`379` 项联机主机同步 + `2` 项本地：手机模式 / 低性能模式） |

---

## 一、全新第三幕：《征程 / The Journey》

- **双线九列星盘羊皮纸地图（`ThingsJourneyActMap`）**：
  - 平面 **拱窗走廊** 路网与自第 3 行起交织的 **三支线 19 世纪海滨铁道**（S 弯主线、对侧快线、上层换轨环线），支持 **同层横向铁道跃迁**，严格无环、零走廊自交叉。
  - 双层程序化制图渲染（`NJourneyRailwayLayer`）：贝塞尔弯道、黄铜高光、交汇环与 A10 脉动双 Boss 跨线桥。
  - **独立双线遭遇路由（`JourneyEncounterRouter`）**：铁道站点独立抽取铁道专属常规（3）、精英（3）与事件（10）池，不消耗走廊遭遇游标；同步保护事件强制精英不被铁道站绕过。
  - **并列双终局 Boss 与进阶 10（A10）双 Boss**：走廊终局《想象之兽》与铁道终局《杰作 #A0002 日 · #A0003 月》随机左右排布；A10 击败其一后解锁跨线桥连续挑战另一终局。
  - 兼容 `ActLikeIt2` 第三幕分支，并提供「必定进入征程」开关及受电弓 / 飞翼靴 / 浴袍等遗物适配。
- **可破坏场景陈设与平行武装列车**：
  - `31` 种可破坏战斗陈设（18 走廊名画 + 13 铁道）掉落 `5` 种可点击地面拾取物（逸散能量核、散落的钱袋、散落药水、温热茶壶、清泉水罐）。
  - `5` 节可作为目标的 **平行武装列车车厢**（可动 2D 炮塔与光学瞄准光束，和平检票期间自动停火）。
- **双专属休息处与海域奇观**：
  - **海滨候车站**（铁道节点）：热浪扭曲、披风布料物理、滑翔海鸥、原版骷髅蓝火、湿沙微光、电线摆动与 11 种轮换海域奇景。
  - **断廊悬空云海台**（走廊节点）：确定性三态天色（白昼 / 黄昏 / 星夜）、7 层无缝环面云海与体积光束。
  - 适配全官方角色，并开放第三方角色扩展注册接口 `RegisterAdaptedCharacter`。

---

## 二、双终局 Boss、新遭遇（`+25`）与全章节平衡

### 全新第三幕终局 Boss（2）
1. **想象之兽 / Beast of Imagination**（走廊终局 · **`515` / A8+ `550` / 恐惧 `575` HP**）
   - 固定 3 回合《星夜》涂抹开场（`0%→33%→66%→100%`）后进入 **八大艺术世界** 实时径向波重绘循环：
     1. **星夜之兽**（梵高油画 · `涂鸦`）
     2. **拼贴之兽**（维多利亚剪报戏台 · `拼贴`）
     3. **立体之兽**（合成立体主义 · `解构` 撕裂手牌为卡面与描述两半）
     4. **水墨之兽**（宋元泼墨长卷 · `留白` 洗去副词条与消耗）
     5. **千禧之兽**（手绘 Frutiger Aero · 永久 `纯净` 加速负面状态消退）
     6. **极繁之兽**（鎏金珍奇阁 · 叠多种原版增益离场提纯为力量）
     7. **字符之兽**（ANSI BBS 曲面 CRT 终端 · `字符化` 全手牌位移缩放）
     8. **现实之兽 / Beast of Realism**（`≤50%` HP 压轴触发 · 35mm 暴风雨大西洋灯塔座头鲸 · **六叶光学快门转场** · **`祛魅`** 双向压制全场基础攻防与常见增减益，回归纯粹数值对决）
   - 配备 **`4.40s` 死亡终幕《大梦初醒》**（标准 `4.40s` / 快速 `2.80s` / 即时 `0.0s`）。
2. **杰作 #A0002 日 · #A0003 月 / Masterpieces #A0002 Sun and #A0003 Moon**（铁道终局 · 三阶段 **`160 + 190 + 210 = 560` / A8+ `600` / 恐惧 `635` HP**）
   - **阶段 I · 杰作 #A0003 月**：3D 自转巨月与漫灌海浪、`冻结` 苦痛；击破后进入 **1 回合无怪物「拂晓喘息」**。
   - **阶段 II · 杰作 #A0002 日**：3D 烈阳、日冕积热、`着火` 苦痛。
   - **阶段 III · 未竟之作 #A???? 明**：日全食合朔、贝利珠与钻石环、动态名牌故障合体、真实透明蚀洞着色器 **`燃蚀`**（`NMeltingCardOverlay`）与五拍破晓死亡终幕。

### 全新第三幕精英（6）与常规/弱敌（13）
- **走廊 / 无尽书库精英（3）**：`衔日食影兽`、`我（瓦库之余孽）`（反客为主操控 **28 张敌方指令牌** 编排敌人意图）、`贪婪巨著`。
- **海滨铁道精英（3）**：`司闸鬼`、`燃煤胃炉`、`铁帆海盗船`（7 套 Spine / 281 骨骼 / 双可斩断滑索锚座 / 5 种登船机兵与沉没终幕）。
- **走廊弱敌（2）**：`失败作 #C1001 四体`（重构为 `#C1000 六体`）、`彩窗残翼 ×3`。
- **走廊常规（7）**：`纵火者`、`日之图腾与月之图腾`、`巡夜熄灯吏`、`时间扭曲之怀表`（24:00 午夜负面减半且灾厄免疫）、`双面星盘卫`、`残廊石匠与拱柱`、`越框肖像画与静物陪框`。
- **无尽书库弱敌（1）**：`错印活字偶 ×2`（每回合触发上限 3 次）。
- **海滨铁道常规（3）**：`列车检票员与售票员`（前 2 回合可和平付费放行）、`餐车侍者`（9 款 0 费双刃料理）、`茶壶蟹与煤烟海鸥`（喙部实时叼走手牌）。

### 第一、二幕新遭遇与全章节平衡
- **密林（Act 1）倒悬三部曲（3）**：`倒挂绒虫`、`倒悬茧`（移除开局镀层，优化垂吊怪血条位置）、`血翼悬蛾`。
- **巢穴（Act 2）事件遭遇（1）**：`逃跑的黄金甲虫`（3 回合非致命输出试炼）。
- **第三幕全 21 组柔和平衡**：相对初版统一下调约 `10%–14%` 伤害与 `5%–12%` 血盾；A10 双 Boss 连战总血量由 `1,629` 回调至 **`1,150`**（4P `8,469 → 5,980`）；修复双 Boss `BeforeFlush` 格挡被清零、瓦库残骸 A8 枚举/易伤/镀层/联机治疗、贪婪巨著减员跳力等问题；同步优化 Dread 支配（`50/50` 轮选，日月支配格挡 `18 → 8`）。
- **第二幕「深处」重做与平衡**：`活体巨岩` 反转「磐岩护体」（双臂完好时本体正常承伤，任一臂倒地时本体获得 `75%` 减伤）+ 被击倒臂复原复利 `×1.2` 血量上限；`收音水母` 重做为每回合全牌类实时计数反制 + 持久减益 `频蚀`；`异彩史莱姆` 死亡 `1/3` 生命分裂且玩家回合击杀分裂施加 `1` 回合击晕；新增 27 个巨型/固定体型单位 `CanChangeScale => false` 防缩小变形。

---

## 三、全套第三幕自适应原声音乐（`+24` 轨，48 kHz QOA）

- **第三幕「征程」铁道 × 长廊双路线自适应章节 BGM（7 轨）**：仿原版 `act3_a1/a2.bank` 垂直分层架构，包含先古之民空灵云层 `Init`（`32s`）以及铁道/长廊各自逐采样等长的 **`Combat` / `Explore` / `Unknown`** 三层（奇遇房内伏击同拍回涌，双路线独立播放断点记忆，商店/精英委托原生 FMOD，稳态仅常驻 1 流）。
- **《想象之兽》全 8 形态同拍锁相自适应 Boss BGM（9 轨）**：8 个艺术形态共享 `6,507,560` 帧逐采样等长循环主体，随转阶段波纹与现实六叶快门同拍等功率淡接；配 T1–T3 渐进低通绽放与同步死亡动画的 `defeat_stinger`。
- **《杰作 #A0002 日 · #A0003 月》多阶段自适应 Boss BGM（7 轨）**：覆盖 `Intro + P1 月 / 拂晓喘息 / 日出过渡 / P2 日 / 朔望悬停 / P3 明 / 胜利尾奏` 全部阶段，支持半小节拍点量化切换。
- **专属休息处配乐**：`journey_rest_site_theme.wav`，退出休整室与 Boss 房时平滑交接，杜绝误重启原版 `荣耀` FMOD 叠播。

---

## 四、药水（`+38`）、卡牌（`+52`）、遗物（`+23`）、附魔与奇遇（`38 → 81`）

- **药水 `0 → 38`（29 幅独立原画，零覆盖原版）**：25 瓶池药水（含 `v2.1.0` 21 瓶重绘为哑光水粉画风 + `商契半价酿` / `超荷四象浆` / `蚀脉毒萃` / `清澄露` 4 瓶全新药水）+ 13 瓶事件药水（`信号烟雾弹` + 12 款星海特调鸡尾酒）。
- **卡牌 `12 → 63`**：静默猎手新牌 `销毁证据`、事件牌 `白昼 / 长夜 / 手订残卷（12 变体）/ 贤者之石`、5 张任务牌、9 款餐车料理、5 张怪物状态牌、28 张瓦库指令牌；重做 `对撞 / 再利用 / 异鱼症 / 整顿 / 寄生`，移除 `追忆`。
- **遗物 `15 → 38`（`+23` 事件遗物）**：15 件旧遗物图标同步精修；修复 `退货小票` 索引循环。
- **新增 4 种附魔**：`沉铅`、`暗藏`、`永冻`、`日炙`（全模组共 9 种）。
- **新增 8 种手牌苦痛**：`着火`、`字符化`、`留白`、`拼贴`、`解构`、`冻结`、`燃蚀`、`涂鸦`（全模组共 11 种）。
- **新增 3 种休息处动作**：`铸星`、`上弦`、`超频`（全模组共 4 种）。
- **奇遇事件 `38 → 81`（`+43` 全新）**：涵盖全章共享（7，含联机暗投 `沉默宴桌` / `烫手诅咒盒` / `旧货回收井`）、Act 1/2（9，含 `三只说谎的乌鸦` 648 道程序化逻辑谜题 / `老千的洗牌台` / `潜水钟` / `走私暗道`）、Act 3 走廊共享与专属（18，含 `旋转装订台` / `倒走的挂钟` / `半幅星夜`）、Act 3 铁道专属（10，含 `星海吧台` / `海上信号楼` / `车厢暗拍` / `铅封货柜`）；全部 38 个旧事件文案重修，5 款联机小游戏全面升级触屏与防断线恢复。

---

## 五、系统、文风对齐、低性能模式与全库 Bug 修复

- **原生可视化设置页（`381` 项）**：`379` 项联机房主同步 + **`2` 项本地开关**（`手机模式` + 新增 **`低性能模式`**），支持局内实时切换。
- **第三幕「低性能模式」与多平台极限优化**：
  - 新增 `15` 套 `*_lowperf.gdshader` + 复用 `2` 套 `*_mobile.gdshader`（Android / 移动 GPU 自动启用），在保留画面质感（含 `燃蚀` 真实透明燃烧洞）的前提下大幅降低第三幕 GPU/CPU 开销。
  - 解决 D3D12 Forward+ 走廊着色器编译卡顿（`>60s → 219–379 ms`）与 Android Adreno `EDEADLK` 渲染挂死问题。
  - 将 `120` 份 BPTC VRAM 压缩 `.import` 统一转为无损跨平台 `compress/mode=0`（`images/` `1,342/1,342` 达成 `mode=0`，PCK 体积净减 `-166.8 MB` 并修复 Android/GL Compatibility 黑图/解压异常）。
- **全库深度代码审查与修复（`133 / 134` 项落地）**：
  - 修复 **`5` 项 P0**（含事件/战斗潜在软锁）、**`32` 项 P1**（含中暑/潮浸回合末消耗补丁、联机商店期间禁用横路解锁防扣金冲突、音频生命周期防重叠/泄漏、想象之兽死亡控制器低性能防突发等）、**`46` 项 P2** 与 **`50` 项 P3**（1 项可选超宽列车视差原画保留原分辨率）。
  - 着色器清零：`176 → 0` 反向 `smoothstep`、`7 → 0` 负数底 `pow`、`3 → 0` mipmap 不匹配、`80 / 80` 着色器在 OpenGL 3.3 Compatibility 与 Vulkan 1.4 Forward+ 下均零报错通过。
- **全表本地化原版文风对齐 & `Intent Graph` 全适配**：
  - 精修 `89` 怪 / `420` 招式名与 `22` 份 JSON / `473` 词条，统一官方译名（`密林` / `暗港` / `巢穴` / `荣耀`）。
  - 零硬依赖适配 `intentgraph2` `v1.7.1`（`89/89` 怪物、`299` 条规则、`358/358` 双语词条）。
  - 金叉道费用下调为 `50 / 75 / 100` 金，新增 6 区域手绘干笔锁印并修复顶层界面穿透。
  - 暂停菜单新增 `F2` 一键脱敏问题反馈。

### 已知边界说明
- `Anima` 双风格事件 LoRA 其余 `62 / 73` 张重绘候选仍保留在本地开发目录，未替换当前运行时稳定插画。
- Android 移动端已完成桌面 `gl_compatibility` 全量着色器与启动核验，欢迎 ARM64 实机玩家通过 `F2` 反馈体验。

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.0.0-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`705,967,285` B**（`673.26 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.0-unified.zip` | `502,258,729` | `479.00 MiB` | `3ba7be91ec3ad1a1e64c684d664491d6779c17b5e45425aaed7c61d58c4515e2` |
| `STS2_Things.json` | `297` | `297 B` | `96ff9f131fae834712230a25915846d2c68a10ff7788a6fefa1fdfc0784b4972` |
| `STS2_Things.dll` | `14,014,976` | `13.37 MiB` | `7b77b2f812100452b59d2dd94c48bf3431bebeeceb027a9d2cd1b883643952e3` |
| `STS2_Things.pck` | `691,933,580` | `659.88 MiB` | `0d71f25acc9fa1d94b0f6e33cc60942b8890938c3e75009d901027f91942f2c6` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `32a617f6e1f39e76a1498058cec0c1ae93cc5e26df1da7a97d7508b86fb77ea0` |

> 嵌入式目标载荷校验：`v111.1`（`511` 模型，`8025a5f3fb093003bff9547548fef912290e337b3b1b7cc78eca9e4e350c5262`） · `v114.0`（`521` 模型，`55b0d55e01d9c1b3a9abd1c3febefc128454961f1db74dc38ef75ad9a5c56bee`）。

---

## English Summary

**STS2 Things `v3.0.0 — The Journey`** ships as a single **zero-dependency 4-file unified package** supporting both **`v0.111.0 / v0.111.1` (Stable, 511 models)** and **`v0.114.0` (public-beta Dread & Blitz, 521 models)**:

- **New Act III — The Journey (`ThingsJourney`)**: Dual-route 9-column astrolabe parchment map weaving the **Arched Corridor** with a 3-branch **Coastal Railway** (horizontal rail transfers, separate rail encounter/event pools, A10 double-boss bridge), 31 destructible combat props, 5 targetable parallel armored train cars, and 2 custom rest sites (**Coastal Station** & **Cloudsea Balcony**).
- **2 New Final Bosses & +25 Encounters (10 Original Bosses Total)**:
  - **Beast of Imagination** (`515 / 550 A8 / 575 Dread HP`): 3-turn *Starry Night* paint-over followed by **8 live shader art worlds** (Starry Night, Collage, Cubism, Ink Wash, Frutiger Aero, Maximalism, ANSI CRT, and the `≤50%` HP finale **Beast of Realism** with a 6-blade optical shutter transition and *Disenchanted*).
  - **Masterpieces #A0002 Sun and #A0003 Moon** (`160 + 190 + 210 = 560 / 600 A8 / 635 Dread HP`): 3-phase celestial encounter with a 1-turn **Dawn Respite**, culminating in **Unfinished #A????: Solunar** (total solar eclipse diamond ring + transparent burn-hole *Scorchmelt* card shader).
  - **6 new Act III elites** (incl. *Vakuu Remnant* with 28 player-ordered enemy command cards, *Ironsail Corsair* with 7 Spine rigs / 281 bones), **13 Act III regular/weak encounters**, **3 Act I Overgrowth hanging encounters**, and **1 Act II Hive event fight** — all tuned in a full 21-encounter gentle balance pass alongside Act II *Depths* reworks (*Living Megalith* inverted Bulwark + `1.2×` arm regrowth, *Receiver Jellyfish* card-type counter, *Chromatic Slime* `1/3` split + 1-turn stun on player-turn kill).
- **Full Adaptive Act III Soundtrack (`+24` QOA WAV stems, 35 total)**: 7-stem dual-route Act III BGM (`Init` + sample-locked `Combat / Explore / Unknown` for both Railway & Corridor), 9-stem beat-locked 8-form *Beast of Imagination* BGM, 7-stem phased *Sun & Moon* BGM, and dedicated rest-site theme.
- **Massive Content Expansion**: **38 custom potions** (25 pool + 13 event, zero vanilla overrides), **63 cards** (`+52` new, 5 reworked, *Recall* removed), **38 relics** (`+23`), **9 enchantments** (`+4`: *Leaden*, *Concealed*, *Permafrost*, *Sunscorched*), **11 card afflictions** (`+8`), and **81 cross-act events** (`+43`, including 5 touch-ready co-op minigames).
- **Act III Low-Perf Mode & Full-Codebase Audit (`133 / 134` Fixes)**:
  - Native in-game Settings page with **381 options** (379 multiplayer-synced + 2 local: **Mobile Mode** and new **Low-Perf Mode** featuring 15 `*_lowperf.gdshader` + 2 `*_mobile.gdshader`, auto-enabled on Android/mobile GPUs).
  - Converted 120 BPTC `.import` textures to cross-platform `compress/mode=0` (`-166.8 MB` PCK, fixing Android/GL Compatibility textures); fixed `5 P0 + 32 P1 + 46 P2 + 50 P3` audit issues; eliminated all `176` inverted `smoothstep` and `7` negative-base `pow` calls (`80/80` shaders verified clean on both OpenGL 3.3 Compatibility & Vulkan 1.4 Forward+).
  - Full bilingual vanilla-style localization polish (`89` monsters / `420` move names, `473` keys across `22` JSON tables), full `intentgraph2` `v1.7.1` support (`89/89` monsters), `50/75/100g` Crossroads with 6 regional lock icons, and built-in `F2` sanitized bug reporter.
