# 固定体型防缩小、垂吊茧血条/覆甲、异彩史莱姆分裂击晕与第三幕「征程」宽松削弱交付

- **日期**：2026-12-06
- **版本基线**：`STS2_Things v3.0.0`（未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本同步构建
- **交付边界**：未安装至玩家 Steam `mods/` 目录，未重新打包 `dist/`，未推送 Steam 工坊 / GitHub / Cloudflare R2，未触碰仓库内其余无关并发改动。

---

## 一、成品（Finished Artifacts）

### 1.1 垂吊家族 1080p 实机预览（Godot 4.5.1 `gl_compatibility`）

| 倒悬茧待机（无覆甲 + 血条上移） | 倒悬茧硬化（5 格挡 + 2 力量） |
| :---: | :---: |
| ![倒悬茧待机](../previews/hanging-cocoon-idle-20261206.png) | ![倒悬茧硬化](../previews/hanging-cocoon-harden-20261206.png) |

| 倒挂绒虫 ×2（左右血条错峰清晰） | 血翼悬蛾（血条与能力栏贴身清晰） |
| :---: | :---: |
| ![倒挂绒虫](../previews/hanging-worms-idle-20261206.png) | ![血翼悬蛾](../previews/hanging-moth-idle-20261206.png) |

### 1.2 最终隔离构建产物与 SHA-256（含全部 4 项改动）

| 目标版本 | 文件 | 大小 (Bytes) | SHA-256 |
| --- | --- | ---: | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `6,790,144` | `9806DAF497A5D635F39FDFC5A38F5E7BABFF505B72D1144D021C59B0BE8E9155` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `A57C3BD95555244F7F404BE905186D9D998E2A1F6A67973922BBAFFEE475694B` |
| `v114.0` | `build/v114.0/STS2_Things.pck`（共用） | `810,570,664` | `C310653ED3A86791652D3CEDA9421D9ADABC0123DEB88220E3CC3CDDD502F364` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `6,742,528` | `1F13D796909BAD6EFB8A2661A7A14B52C74B8A9FFEED0369AB253545A51BB4FA` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` |
| `v111.1` | `build/v111.1/STS2_Things.pck`（共用） | `810,570,664` | `C310653ED3A86791652D3CEDA9421D9ADABC0123DEB88220E3CC3CDDD502F364` |

---

## 二、设计（Design & Exact Changes）

### 2.1 固定体型 Boss / 场景锚定单位防甲虫汁缩小（保留 `-30%` 攻击减伤）

- **规则对齐**：遵循原版 `DecimillipedeSegment` 合同——重写 `CanChangeScale => false` 仅屏蔽 `NCreature.ScaleTo` / `SetDefaultScaleTo` 视觉与受击框缩小，完整保留甲虫汁（`BeetleJuice` → `ShrinkPower`）的 `0.70×`（`-30%`）攻击伤害减益。
- **本轮新增锁定（8 个类 / 9 个具体怪物）**：
  - `Monsters/ThingsCoalbellyFurnace.cs`（燃煤胃炉 / 锅炉）
  - `Monsters/ThingsCaveGodBody.cs`（活体巨岩 · 本体）
  - `Monsters/ThingsCaveGodHand.cs`（活体巨岩 · 左/右臂）
  - `Monsters/ThingsCaveGodCaptiveClaw.cs`（活体巨岩 · 抓取石爪）
  - `Monsters/ThingsCorsairGalleon.cs`（铁帆海盗船）
  - `Monsters/ThingsCorsairZipline.cs`（滑索锚座）
  - `Monsters/ThingsCombatPropMonster.cs`（列车场景道具）
  - `Monsters/ThingsImaginationBeast.cs`（想象之兽）
- **既有已锁定核验（13 个类 / 18 个具体怪物，合计 27 个具体固定体型怪）**：日月曀 3 态（`Sun`/`Moon`/`EclipseCelestial`）、深渊墨喉及全部 5 种触手（`AbyssalInkmaw`、`Crushing`/`Ink`/`Gland`/`Shell`/`SpikeTentacle`）、人面高塔 4 面、人面石柱、崩岩柱、以及 3 种垂吊生物（`BloodwingMoth`、`HangingWorm`、`HangingCocoon`）。`ThingsScaleBeetle` 保持 `CanChangeScale => true`。
- **双层兜底守卫**：
  - `Powers/ThingsScaleDownPower.cs`：`SafeScale` 增加 `CanChangeScale: false` 早退（与 `ThingsScaleUpPower` 对称）。
  - `Hooks/BossStateDisplayLayerPatch.cs`：新增 `FixedScaleMonsterSetScaleAndHuePatch`（Prefix `NCreature.SetScaleAndHue(float, float)`），仅对 `IsMonster && Monster.CanChangeScale == false` 将 `scale` 钳制为 `1f`（防止同种双怪如双滑索锚座被 `RandomizeEnemyScalesAndHues` 扭曲体型；不触碰玩家友军的宏大 Boss 缩放）。

### 2.2 第一幕倒悬茧移除覆甲 Buff & 垂吊家族血条上移

- **移除开局覆甲**：`Monsters/ThingsHangingCocoon.cs` 移除 `AfterAddedToRoom()` 施加的 `PlatingPower`（`5 A0 / 6 A8`）、移除 `AssetPaths` 中 `PlatingPower` 预载与未用常量；保留 `HARDEN_MOVE`（`+5/6` 单回合格挡 + `+2` 力量）。同步精简 `localization/{zhs,eng}/intentgraph.json` 的 `things.cocoon.note_a0` / `note_a8`。
- **血条上移（`Visuals/NHangingCreatureVisuals.cs`）**：
  - 根因：原版 `NCreatureStateDisplay.SetCreatureBounds` 仅同步水平 `X`，默认贴地 `Y = 0`，而 3 种垂吊怪的 `Bounds.OffsetBottom` 分别位于 `-176`（倒悬茧）、`-196` / `-216`（左右倒挂绒虫）与 `-106`（血翼悬蛾）。
  - 修复：新增 `AlignStateDisplayVertical`，在 `_Ready()`（早于 `NCreature._Ready()` 的 `AnimateIn`）及 `RefreshHostBounds()` 中按 `_initialStateDisplayPos.Y + Bounds.OffsetBottom` 对齐 `%HealthBar`，跨版本同步 `_originalPosition`（`#if STS2_V113_1` 调用 `Reposition`，`v111.1` 写 `Position` + `_originalPosition`）。
  - **审图拦截修补**：初版 1080p 复验发现首帧树枝轻摆（`1~2px`）触发了 `AnimateIn(SpawnedAtCombatStart)` 重建，导致预览血条滞留在 `-20px` 淡入起点；已放宽重定阈值至 `|ΔY| >= 4px` 忽略树枝微摆，并按原版 `NCreature._Ready` 的 `CreatedMsec < 1000` 区分 `SpawnedAtCombatStart` / `SpawnedDuringCombat`，复渲 1080p 截图全部与铁甲战士间距与淡入一致。

### 2.3 第二幕异彩史莱姆（`ThingsChromaticSlime*`）分裂后眩晕 1 回合

- `Powers/ThingsChromaticFissionPower.cs`：玩家回合内（`CombatState.CurrentSide != CombatSide.Enemy`）击杀大型/中型异彩史莱姆分裂出的子代（大→2 中、中→2 小），立即调用原生 `await CreatureCmd.Stun(child, child.Monster?.NextMove?.Id)`：
  - 紧接着的敌方回合显示 `StunIntent` 并跳过行动（`0` 伤害），下一回合恢复交错 `StartMovePhase` 首招。
  - 敌方回合死亡（如中毒）仍由原版 `SpawnedThisTurn` 跳过当回合，避免双回合眩晕（与 `ThingsBowlbugProgenitor` 合同一致）。

### 2.4 第三幕「征程」8 组偏高遭遇宽松削弱 & 时扭怀表 24:00 午夜重做

> 范围按用户确认锁定为 **#1 海盗船、#2 越框肖像、#3 检票员组、#4 廊柱石匠、#6 彩窗雀、#7 错版铅字魔、#8 熄灯者、#9 蚀日吞噬者**（不动 #5 茶壶蟹与 #10 胃炉/刹车），采用 **宽松偏爽** 档位。表内 HP/格挡为 `A0 / A8`，伤害/力量为 `A0 / A9`。

| # | 遭遇 | 核心数值调整（前 → 后） | 机制 / 规则修正 |
| :-: | --- | --- | --- |
| **1** | **铁帆海盗船**（车精） | 船 HP `248–264/268–286 → 210–224/228–244`；跳帮射 `8/10→6/8`、齐射 `6/7×3→5/6×3`、放索盾 `14/18→11/14`、狂怒齐射 `5/6×4→4/5×4`、重炮掩护 `18/21 + 16/20盾 → 14/17 + 12/15盾`。<br>双滑索锚座 HP `58–64/64–72 → 40–44/44–50 →` **追改上调至 `66–72/72–80`**（双缆合计 `132–144/144–160`，略高于初版以补偿铁盾不再给锚座贴盾）。<br>机兵 HP/攻/盾约 `-28~32%`：弯刀 `34–38/38–42→24–27/27–30`（`4/5×2`、`8/10+4/6盾`）；火枪 `30–34/34–38→21–24/24–27`（`7/9`、`6/7盾`）；火药桶 `26–30/30–34→18–21/21–24`（`4/6盾`、自爆 `13/16`）；铁盾 `38–42/42–46→26–30/30–34`（修舱 `7/9盾`、盾击 `6/7`）；水手长 `34–38/38–42→24–27/27–30`（敲钟 `5/7`） | ① 新增 **`MaxLivingBots = 3`**（对齐原版 `Fabricator`；满员不阻断船体伤害/格挡，`SpawnDebugBotOnLaneAsync` 保留不设上限）；<br>② 铁盾机兵 `HULL_PATCH` **仅贴船体 + 血量最低其他存活机兵**（不再给滑索锚座或自身贴盾）；<br>③ 水手长 `FOGHORN_RALLY` A9 力量 **`+2 → +1`**；<br>④ **保留**火药桶提前击杀反伤 `24` / 溅射 `10`（联机 `×P×1.2`） |
| **2** | **越框肖像 + 陪框**（廊常） | 肖像 HP `175–185/190–200 → 145–155/158–168`；劈 `15/17→12/14`、甩颜料 `7/8×2+8/10盾 → 6/7×2+6/8盾`、入画 `10/12→8/10`、狂乱 `10/11×2→8/9×2`、破框 `22/25→18/21`。<br>陪框 HP `58–62/66–70 → 46–50/52–56`；涂金 `12/15→9/12盾`、腐坏 `8/10→6/8`、刷漆 `7/9+8/10全盾 → 6/7+6/8全盾` | 保留入画阈值 `55`（多人 `ScaleHpForMultiplayer`） |
| **3** | **检票员 + 售票员**（车常） | 检票 HP `162–172/174–184 → 134–142/144–154`；查票 `10/14→8/11盾`、逃票 `16/18→13/15`、剪票 `8/9×2→7/8×2`、罚款 `14/16+12/15盾 → 11/13+9/12盾`、急刹 `20/24→16/20`；**杂票首轮塞手牌 `3 → 2` 张（后续罚款/售票员狂印保持 `2` 张），每张留手扣金 `30 → 20G`**。<br>售票 HP `88–96/96–104 → 72–80/80–88`；备票 `8/10→6/8全盾`、盖章 `10/14→8/11盾`、狂印 `9/11→7/9`、摇铃 `10/12→8/10全盾` | 保留 `150G` 和平离场；同步 `intentgraph.json` 6 处 `THINGS_SCRAP_TICKET` (`3→2`) 与双语 `powers`/`intentgraph` |
| **4** | **廊柱石匠 + 崩岩柱**（廊常） | 石匠 HP `165–170/178–184 → 138–144/150–156`；凿击 `18/20→14/16`、连锤 `9/10×2→7/8×2`、补石柱盾 `12/15→9/12` / 自盾 `10/12→8/10`（无柱 `14/16→12/14`）、修柱自盾 `10/12→8/10`。<br>崩岩柱 HP `62/68 → 50/55`；重建 `50/55→40/44→36/40` 改为 **`40/44→32/36→28/32`**；崩塌砸击 **`30/34 → 22/26`** | 消除 T3 叠出 `52/58` 单回合爆发 |
| **6** | **彩窗雀群 ×3**（廊弱） | 单只 HP `38–42/42–46 → 31–35/35–39`；啄击 `10/12→8/10`、旋风 `4/5×2→3/4×2`、齐鸣盾 `6/8→5/6` | 保留折射与 `+1` 全队力 |
| **7** | **错版铅字魔 ×2**（廊弱） | 单只 HP `60–64/66–70 → 50–54/55–59`；猛砸 `13/15→11/13`、滚轮 `5/6×2→4/5×2`、校对 `7/8+8/10盾 → 6/7+6/8盾`；`ShieldTypeStamp` `4/5→3/4` 格挡 | **`BladeTypeStamp` 移除 `Players.Count > 1` 限制，单人与多人均限每回合至多触发 `3` 次**（保留 `MaxTriggersPerTurnMultiplayer` 别名兼容 `ExtendedPartyProbe`） |
| **8** | **熄灯者**（廊常） | HP `205/220 → 172/186`；三熄 `14/16/12 (A9 16/18/14) → 11/13/10 (A9 13/15/12)`、T3 盾 `12/15→10/12`、T3 力 `3/4→2/3`；乱挥 `8/9×2→6/7×2`；T6 `14/16+12/15盾 → 11/13+10/12盾`；T7 `14/16`→`11/13`、力 `5/7→4/5` | 保留晦暗层数与 T5 强光击晕 |
| **9** | **蚀日吞噬者**（廊精） | HP `330/355 → 270/292`；T1 `18/21+14/18盾 → 15/17+11/14盾`、T2 `20/23+16/20盾 → 16/19+13/16盾`、T3 `15/18+18/22盾 → 12/15+14/18盾`、T4 `13/15×2+14/18盾 → 11/13×2+11/14盾`、T5 `28/32→23/27`；T3 临时力与食冕 **`5/6 → 4/5`** | 保留全食前 `1.5×` 攻击易伤 |
| **怀表** | **时扭怀表**（廊常） | 血量/招式/格挡/力量不变 | **`Powers/ThingsTimewarpClockPower.cs` 24:00 午夜重做**：将 `ClearDebuffsSafelyAsync` 替换为 `AttenuateDebuffsAtMidnightAsync`——① 计数型负面（`PowerStackType.Counter`）层数向零取整减半（`10→5`、`5→2`、`2→1`、`1→0` 移除）；② 无层数负面（`Single`/`None`）直接移除；③ **`DoomPower`（灾厄）完全免疫（不移除、不减半）**；④ 先隔离 `TemporaryStrengthPower` 再计算永久负力量，杜绝重复减半、误削正力量或回合末力量泄漏（自身正面增益 `StrengthPower > 0` 与 `TimewarpClockPower` 保持不变） |

- **共享文本与意图图同步**：更新 `STS2_Things/intentgraph.json` 6 处 `moveReplacements`（`EclipseDevourer`、`LanternSnuffer`、`CorsairBosunBot`），双语 `localization/{zhs,eng}/powers.json` 3 组能力文案（`TIMEWARP_CLOCK`、`CORSAIR_LINES`、`BLADE_TYPE_STAMP`），以及双语 `localization/{zhs,eng}/intentgraph.json` 各 `39` 行（1:1 键值同步，JSON 校验 `intentgraph_monsters=89, ig_loc=356, powers_loc=414`）。

---

## 三、衍生物（Verification & Derivatives）

### 3.1 构建与静态门禁

| 项目 | 结果 | 详情 |
| --- | --- | --- |
| JSON 语法与双语键一致性 | **PASS** | `intentgraph_monsters=89`, `ig_loc=356`, `powers_loc=414` |
| `v114.0` 全量 `build.ps1`（含新 PCK 导出） | **PASS** | `0` 警告 `0` 错误；`BaseLibBridge` `0w/0e`；PCK 资产合同 / source audit / FMOD audit / Merchant bargain / `SavedProperty`（47 类）/ `Harmony target probe`（`3.0.0.0`）全绿 |
| `v111.1` `build.ps1 -ReusePck` | **PASS** | `0` 警告 `0` 错误；`BaseLibBridge` `0w/0e`；source audit / FMOD audit / Merchant bargain / `SavedProperty`（47 类）/ `Harmony target probe`（`3.0.0.0`）全绿 |

### 3.2 `v114.0` 原生 Godot 4.5.1 探针验收（12/12 PASS）

| # | 探针 / 套件 | 结果 | `stderr` | 关键断言摘要 |
| :-: | --- | --- | --- | --- |
| 1 | `ChromaticSlimeProbe` | **PASS** | `0` 错 | **201 断言**（含玩家回合大→中、中→小 `STUNNED` + `0` 伤 + 次回合恢复交错首招；敌方回合毒杀不双晕） |
| 2 | `TimewarpPocketwatchProbe` | **PASS** | `0` 错 | **8 套件**（含 A0/A9 48 牌双日、计数负面减半、`ConfusedPower` 无层数移除、`DoomPower` 77/1 完全保留、`DarkShackles`/`PiercingWail` 与正负永久力量零泄漏） |
| 3 | `CaveGodProbe`（默认） | **PASS** | `0 B` | **22/22**（含 **27** 个固定体型怪 `CanChangeScale == false`、`ThingsScaleBeetle == true`、甲虫汁 `0.70×`、`ScaleTo`/`SetDefaultScaleTo` 零缩放及 `FixedScaleMonsterSetScaleAndHuePatch` 三分支） |
| 4 | `CaveGodProbe --overgrowth-hanging-verify` | **PASS** | `0 B` | **402 断言**（含倒悬茧 A0/A8 无 `PlatingPower`、硬化 `5/6` 挡及 3 垂吊怪 `%HealthBar` 纵坐标上移） |
| 5 | `CaveGodProbe --overgrowth-hanging-preview` | **PASS** | `0` 错 | **9 张 1080p 截图**（修正 `>= 4px` 微摆阈值后复渲并逐张目视确认） |
| 6 | `CaveGodProbe --corsair-galleon-actions` | **PASS** | `0 B` | **722 断言**（含滑索锚座追改 **`66–72 / A8 72–80`**、`MaxLivingBots = 3`、铁盾跳过锚座/自身、水手长 A9 `+1` 力、火药桶 `24/10` 反噬；基于隔离 `v114.0` DLL 重跑通过） |
| 7 | `CaveGodProbe --unframed-portrait-actions` | **PASS** | `0 B` | **371 断言** |
| 8 | `CaveGodProbe --ticket-inspector-actions` | **PASS** | `0 B` | **73 项双人校验**（含 `150G` 和平、首轮 `2` 张杂票、留手 `-20G`、T4 易伤急刹 `27`、A9+4P，追改后已重跑通过） |
| 9 | `CaveGodProbe --corridor-mason-actions` | **PASS** | `0 B` | `50%` 减伤、悬停 `22` 伤坍塌、重建 `40→32`、A9+4P |
| 10 | `CaveGodProbe --stained-glass-sparrows-actions` | **PASS** | `0 B` | A0/A9 新血量与招式、折射 `19/40` |
| 11 | `CaveGodProbe --misprint-type-imps-actions` | **PASS** | `0 B` | **214 断言**（含单人 1P 刃字印每回合 `3` 次上限） |
| 12 | `CaveGodProbe --lantern-snuffer-actions` | **PASS** | `0` `ERROR`* | A0/A9 8 回合循环与虚弱向下取整（*仅既有 Spine 缺 `power_up` 动画 `WARNING`） |
| 13 | `CaveGodProbe --eclipse-devourer-actions` | **PASS** | 既有夹具日志* | A0/A9 5 回合循环、食冕 `4/5` 与临时力剥离（*`stderr` 含既有 Spine 缺 `cast` `WARNING` 及 `EclipseDevourerActionRegression.cs:631` 合成无网络夹具下 `NCreature.AnimDie -> RunManager.get_IsSingleplayerOrFakeMultiplayer()` 的 18 条 `NullReferenceException` 日志，与本轮数值改动无关，进程 `exit=0` 且全断言通过） |

### 3.3 诚实边界与未执行项

- **已执行**：`v114.0` 全量构建含新 PCK、`v111.1` 构建含 Harmony/SavedProperty 探针、上述 12 组 `v114.0` 行为探针 + 9 张 1080p 垂吊预览目视验收。
- **未执行 / 当前阻塞**：
  - **滑索锚座 `66–72 / A8 72–80` 追改尚未经 `build.ps1` 重新打包写入 `build/`**（上表 1.2 为检票员追改后的上一轮绿灯 `build.ps1` 快照）：纯源码改动已完成双版本 `dotnet build -t:Rebuild -c Release` 严格编译（`v111.1` 与 `v114.0` 均 **0 警告 0 错误**）及 `CaveGodProbe --corsair-galleon-actions`（**722 断言 PASS，`stderr=0 B`**）；`build.ps1` 停在 `scripts/verify_project.py` 源码审计，唯一失败项为无关文件 `STS2_Things/Powers/ThingsPrismRefractionPower.cs:401-408`（修改于 `2026/12/6 9:27:42`）在内容层嵌入 `#if STS2_V113_1`（`Platform/Sts2VersionSeam.cs:221` 已有 `ModifyDamageMultiplicativeLate` 平台封装），待处理后再补跑双版本 `build.ps1 -ReusePck`。
  - `v111.1` 侧单独重跑上述 12 组无头探针（所有改动均仅使用已核验的双版本共有 API 且 `v111.1` Release 编译全绿）、Steam 完整客户端实局手玩与真实多人联机测试、`dist/` 统一包重打与 Steam `mods/` 覆盖安装。
- **时扭怀表口径说明**：24:00 衰减作用于怀表自身的**负面效果**（替换原 `ClearDebuffsSafelyAsync`），保留其自身正面 `StrengthPower > 0` 与 `ThingsTimewarpClockPower`；若希望连同前一日午夜自加的正力量也一并减半，可再微调。

---

## 四、动效 GIF 说明（Animation / GIF Note）

本轮改动为体型缩放守卫、血条静态竖直偏移、开局覆甲移除、原生击晕状态接入、数值平衡与午夜减益衰减规则调整，未修改任何 Spine 骨骼关键帧、立绘贴图、着色器或粒子 VFX，故以 4 张 1080p 静态实机复验图替代新录 GIF。
