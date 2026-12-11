# 第三幕「征程（ThingsJourney）」双 Boss 二轮温和补强与极繁移除「难以杀灭」交付（2026-12-10）

- **日期**：2026-12-10
- **版本基线**：`STS2_Things v3.1.1`（`HEAD = 085efb58`，未改动版本号）；目标游戏版本 **`v0.114.0` + `v0.111.1`** 双版本隔离构建、共用 PCK 重导与全量原生探针验收
- **需求与用户锁定三项拍板（`A1 + A2 + A3`）**：在 `v3.1.1` 基础上再对第三幕「征程」双 Boss 进行一轮温和补强，并顺带清理极繁形态的高随机受挫词条：
  - **A1（温和加码，单回合峰值不越界）**：双 Boss 综合有效压力再抬约 **`+12%~+17%`**，同步补强偏软的阶段起手与非尖刺下限，全程无额外突发秒杀刺点。
  - **A2（日·月·明三阶段血量 `+7%` + 补齐起手/A9 缩放/明相高潮梯度）**：月 `200/216 →` **`220/238`**、日 `235/254 →` **`250/270`**、明 `265/285 →` **`280/302`**（总血 **`700/755 → 750/810 (+7.1%/+7.3%)`**，`+35D` 维持 → `785/845`，4P `3,900/4,211`）；抬升三阶段 T1/T5（涨潮 `20/24`、退潮 `24/28`、光束 `22/26`、黄昏 `26/31`、日食 `23/27`），补齐 `潮汐涌动 2×12/A9 13` 与 `大漩涡 2×16/A9 17` 的 A9 缩放，血月基伤 `9/10`（`38/46`）、钻石环基伤 `10/11`（`46/54`），修正此前 P3 钻石环（`50`）反低于 P2 正午（`52`）的阶段倒挂，正午与全防技格挡/力量/恐惧加成保持不动。
  - **A3（想象之兽封顶尖刺态 + 移除极繁「难以杀灭」）**：血量 **`565/605 → 600/645 (+6.2%/+6.6%)`**（`+25D` 维持 → `625/670`，4P `3,120/3,354` 对齐原版 `TestSubject`），各形态 M2 格挡温和 `+2`（`8T eHP +6.6%~+6.8%`），非尖刺 2 连击/单段收尾各 `+1/+2`（净单回峰值稳锁 **`32 / 39`，`+0` 刺点**）；**锁死极繁伤害/活力、现实裸伤、全 3 连击与全部力量成长不动**；**从极繁槽 2「百兽珍奇柜」奇珍池、预载图标与离态溶解列表中彻底移除「难以杀灭（`HardToKillPower`）」**（槽 2 改为在 `SuckPower` / `TerritorialPower` 间 2 选 1，三槽共 `3 + 2 + 4 = 9` 种怪物奇珍，离态单拍无泄漏溶解 `18` 项临时能力）。
- **交付边界**：零 `#if` 条件编译、零贴图/Spine/着色器/音频源改动（已重导共用 PCK 打包更新后的双语 `intentgraph.json`，注：Godot 4.5.1 无头导出顺带刷新了 `music/*.wav.import` 的自动 `uid`，音频内容零变化）；未改动版本号（`3.1.1`）、未重打 `build/unified/`、未安装至 Steam `mods/` 或推送外部平台。

---

## 一、成品（Finished Artifacts）

### 1.1 第三幕「征程」双 Boss 二轮温和补强四联对照图

![STS2_Things v3.1.1 第三幕「征程」双 Boss 二轮温和补强总览（2026-12-10）](../previews/journey-bosses-balance-20261210.png)

- 预览图路径：[`docs/previews/journey-bosses-balance-20261210.png`](../previews/journey-bosses-balance-20261210.png)（`505,694` bytes，SHA-256 `2C18B68B406A9E5A0C125ED60C291AEC668E8F762E3FE061EAA6342B3A9AEA3C`，经两轮实图目视核验并加高不透明背板 `zorder=10`，四面板零重叠/裁切/虚线穿字）

### 1.2 修改文件索引（共 15 份源码/本地化/探针文件 + 3 份文档/预览）

| 类别 | 文件 | 修改摘要 |
| --- | --- | --- |
| **日·月·明本体（3 份）** | [`ThingsMoonCelestial.cs`](../../STS2_Things/Monsters/ThingsMoonCelestial.cs)、[`ThingsSunCelestial.cs`](../../STS2_Things/Monsters/ThingsSunCelestial.cs)、[`ThingsEclipseCelestial.cs`](../../STS2_Things/Monsters/ThingsEclipseCelestial.cs) | 生命提至 `220/238`、`250/270`、`280/302`（`+10/+12/+13D` 不变）；月 `LunarPull 20/24`、`TidalSurgeHitCount 12/A9 13`、`BloodMoonBase 9/10`、`WaningEbb 24/28`；日 `SolarRay 22/26`、`SolarDusk 26/31`；明 `TotalityDescent 23/27`、`CoronalMaelstromHitCount 16/A9 17`、`DiamondRingBase 10/11`；保留日珥/正午/全部格挡/力量/高潮每层增伤与恐惧加成不动；零 `#if` |
| **想象之兽本体与 7 形态（8 份）** | [`ThingsImaginationBeast.cs`](../../STS2_Things/Monsters/ThingsImaginationBeast.cs)、[`CollageImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/CollageImaginationForm.cs)、[`PicassoImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/PicassoImaginationForm.cs)、[`InkWashImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/InkWashImaginationForm.cs)、[`AeroImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/AeroImaginationForm.cs)、[`MaximalistImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/MaximalistImaginationForm.cs)、[`AsciiImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/AsciiImaginationForm.cs)、[`RealismImaginationForm.cs`](../../STS2_Things/Monsters/ImaginationForms/RealismImaginationForm.cs) | 生命 `565/605 → 600/645`（`+25D` 不变）；开篇 `BrushSweep 17/21`、`StarTailSlam 11/12×2`+`18/22` 挡；星夜 `ImpastoTide` `26/30` 挡、`StarryDeluge 23/27`；拼贴 `10/11×2`、`22/26`+`26/30` 挡；立体 `22/25`+`26/30` 挡；水墨 `21/24`、`24/28`+`26/30` 挡；千禧 `22/25`+`28/32` 挡；字符 `10/11×2`、`23/26`+`26/30` 挡；现实 `11/13` & `18/22` 挡；**极繁 `KaleidoscopeFinaleBlock 14/18` 并彻底移除 `HardToKillPower`（删除 `CuriosityHardToKill`、图标预载、离态溶解项及槽 2 分支，槽 2 改为 `Suck`/`Territorial` 2 选 1）**；锁死极繁/现实伤害与全 3 连击；零 `#if` |
| **双语意图图文案（2 份）** | [`STS2_Things/localization/zhs/intentgraph.json`](../../STS2_Things/localization/zhs/intentgraph.json)、[`STS2_Things/localization/eng/intentgraph.json`](../../STS2_Things/localization/eng/intentgraph.json) | 精确行级同步 `12` 键/语种（月相 `note*` / `note_live*` `8` 键血月基伤 `8/9/10 → 9/10/11`；明相 `note*` `4` 键钻石环基伤 `8/9/10 → 10/11/12`）；`intentgraph.json` 零结构变动 |
| **Boss 回归探针（2 份）** | [`tools/CaveGodProbe/SunAndMoonActionRegression.cs`](../../tools/CaveGodProbe/SunAndMoonActionRegression.cs)、[`tools/CaveGodProbe/ImaginationBeastActionRegression.cs`](../../tools/CaveGodProbe/ImaginationBeastActionRegression.cs) | 同步双 Boss 全量 A0 / A9 / 4P / Dread 生命、攻击、格挡、多段击数（`TidalSurge 12/13`、`Maelstrom 16/17`）断言；为极繁槽位检查显式新增 **`!creature.HasPower<HardToKillPower>()`** 防回退守卫，同步 `12g` 多随机种子奇珍池覆盖为 `3+2+4=9` 项与离态 `18` 项零泄漏溶解 |

### 1.3 双版本隔离构建产物与 SHA-256 校验（已重导共用 PCK，未安装至 Steam）

| 目标版本 | 文件 | 大小 (B) | SHA-256 | 构建时间 |
| --- | --- | ---: | --- | --- |
| `v114.0` | `build/v114.0/STS2_Things.dll` | `7,774,208` | `3BAEBC30EB23F4271B305B768223EE65CF78F49A40D9F6480FB352E5448C24CF` | `2026-12-10 12:47:01` |
| `v114.0` | `build/v114.0/STS2_Things.json` | `297` | `5A517304A5F6196077325739608CB30057419CED75286C957A20F12D4D69BEEA` | `2026-12-10 09:35:19` |
| `v114.0` | `build/v114.0/STS2_Things.pck` *(重导共用)* | `687,979,732` | `D26CEE435B3BD280F90E91B03D6B9F2017C1339645FE8A483BC060BE81C6A63D` | `2026-12-10 12:47:48` |
| `v114.0` | `build/v114.0/STS2_Things.BaseLibBridge.dll` | `18,432` | `CA7980285992A9AC79671D94B0F57607F418D8258D4B6279914B2BB3E9285B56` | `2026-12-10 12:47:03` |
| `v111.1` | `build/v111.1/STS2_Things.dll` | `7,726,080` | `FCCBBAD1A9FE0ACBB1E5D24712B11B87D8A66D3E58C954506D4FDCF7808E8D18` | `2026-12-10 12:47:19` |
| `v111.1` | `build/v111.1/STS2_Things.json` | `297` | `D77A5A4059CC7A6804983B327BFA1A801C07D308C379D91BE68CEBEF39ED2187` | `2026-12-10 09:35:19` |
| `v111.1` | `build/v111.1/STS2_Things.pck` *(重导共用)* | `687,979,732` | `D26CEE435B3BD280F90E91B03D6B9F2017C1339645FE8A483BC060BE81C6A63D` | `2026-12-10 12:47:48` |
| `v111.1` | `build/v111.1/STS2_Things.BaseLibBridge.dll` | `18,432` | `BFC1B2F5CB4DE468F8B6ADFBEF8921069F468D7F70BE216ABA6A85DF34FF9566` | `2026-12-10 12:47:21` |

---

## 二、设计（Design & Numeric Alignment）

### 2.1 双 Boss `v3.1.1 → 2026-12-10` 全局指标 vs 原版 `v0.114.0`「荣耀（`Glory`）」（1P）

*(原版 `v0.114.0` 荣耀三 Boss `Aeonglass` / `Queen+Amalgam` / `TestSubject` 区间：原始 HP `512–600 / A8 535–636`、4P `2,662–3,120 / 2,782–3,306`、T1 `20–26 / 22–32`、T1–T8 均 DPT `20.3–28.6 / 23.6–31.4`、单回峰值 `36–50 / 42–60`。)*

| Boss | 档位 | 总 HP (`v3.1.1 → 新`) | 4P HP (`×5.2` 截断) | 首回合 `T1` (`旧 → 新`) | 场均 DPT (`旧 → 新`) | 首轮峰值 (`旧 → 新`) | `eHP×DPT` 综合增幅 |
| --- | --- | --- | ---: | --- | --- | --- | :-: |
| **日·月·明** *(14 活 T / 16 总 T)* | `A0` | `700 →` **`750`** *(+7.1%)* | `3,900` | `17/19/18 →` **`20/22/23`** | `22.00 →` **`23.79`** *(16T: `20.81`)* | `48 →` **`48`** *(血/正/钻 `38/42/46`)* | **`+15.8%`** *(HP×DPT)* |
| **日·月·明** | `A9` | `755 →` **`810`** *(+7.3%)* | `4,211` | `20/23/21 →` **`24/26/27`** | `25.36 →` **`27.79`** *(16T: `24.31`)* | `52 →` **`54`** *(血/正/钻 `46/52/54`)* | **`+17.6%`** *(HP×DPT)* |
| **日·月·明** | `A0+D` | `735 →` **`785`** *(+6.8%)* | `4,081` | `19/21/20 →` **`22/24/25`** | `23.43 →` **`25.21`** *(16T: `22.06`)* | `48 →` **`48`** *(血/正/钻 `40/44/48`)* | `+14.9%` |
| **日·月·明** | `A9+D` | `790 →` **`845`** *(+7.0%)* | `4,393` | `22/25/23 →` **`26/28/29`** | `26.79 →` **`29.21`** *(16T: `25.56`)* | `54 →` **`56`** *(血/正/钻 `48/54/56`)* | `+16.7%` |
| **想象之兽** *(T1–T8 6! 期望)* | `A0` | `565 →` **`600`** *(+6.2%)* | `3,120` | `16 →` **`17`** | `22.16 →` **`23.54`** *(含现实T7: `23.41`)* | 净 **`32 → 32`** *(+0 刺点)* | **`+13.2%`** *(含现实 `+11.7%`)* |
| **想象之兽** | `A9` | `605 →` **`645`** *(+6.6%)* | `3,354` | `19 →` **`21`** | `26.52 →` **`28.04`** *(含现实T7: `27.59`)* | 净 **`39 → 39`** *(+0 刺点)* | **`+12.8%`** *(含现实 `+11.6%`)* |
| **想象之兽** | `A0+D` | `590 →` **`625`** *(+5.9%)* | `3,250` | `18 →` **`19`** | `24.28 →` **`25.67`** *(含现实T7: `25.50`)* | 净 **`34 → 34`** *(+0 刺点)* | `+12.3%` *(含现实 `+10.9%`)* |
| **想象之兽** | `A9+D` | `630 →` **`670`** *(+6.3%)* | `3,484` | `21 →` **`23`** | `28.66 →` **`30.17`** *(含现实T7: `29.68`)* | 净 **`41 → 41`** *(+0 刺点)* | `+12.0%` *(含现实 `+10.9%`)* |

### 2.2 日·月·明（`A1 + A2`）逐招改动明细（全格挡、力量、高潮每层增伤与恐惧加成均维持不变）

| 阶段 | 指标 / 招式 | `v3.1.1` (`A0 / A8–A9`, `+D`) | `2026-12-10` (`A0 / A8–A9`, `+D`) | 说明 |
| --- | --- | --- | --- | --- |
| **月 (P1)** | 初始生命 | `200 / 216` (`+10D`) | **`220 / 238`** (`+10D`) | 防强构筑首轮跳阶段 |
| 月 | `涨潮 LUNAR_PULL` | `17 / 20` (`+2D`) | **`20 / 24`** (`+2D`) | 追平荣耀首回合下限 |
| 月 | `潮汐涌动 TIDAL_SURGE` | `2 × 11` *(固定)* | **`2 × 12 / A9 13`** | 补齐 A9 缩放（T2 `24/26`，T6 `36/39`，易伤 `48/52`） |
| 月 | `血月 BLOOD_MOON` 基伤 | `8 / 9` (`+1D`) ×2 | **`9 / 10`** (`+1D`) ×2 | T4 `38 / 46`（D `40 / 48`）；每层 `+3/4` 不变 |
| 月 | `退潮 WANING_EBB` 伤害 | `21 / 24` (`+2D`) | **`24 / 28`** (`+2D`) | T5 含力 `25 / 29`；格挡 `14/18` 不变 |
| **日 (P2)** | 初始生命 | `235 / 254` (`+12D`) | **`250 / 270`** (`+12D`) | 日珥 `3×6/7`、日晕 `25/30` 挡、`+1/2` 力、正午 `42/52` 均不动 |
| 日 | `太阳光束 SOLAR_RAY` | `19 / 23` (`+2D`) | **`22 / 26`** (`+2D`) | 惩罚拂晓零伤空窗过度贪发育 |
| 日 | `黄昏 SOLAR_ECLIPSE_DUSK` 伤害 | `23 / 27` (`+3D`) | **`26 / 31`** (`+3D`) | T5 含力 `27 / 33`；格挡 `20/24` 不变 |
| **明 (P3)** | 初始生命 | `265 / 285` (`+13D`) | **`280 / 302`** (`+13D`) | 三阶段总血 `750 / 810` |
| 明 | `日食 TOTALITY_DESCENT` | `18 / 21` (`+2D`) | **`23 / 27`** (`+2D`) | 终章入场压迫感到位 |
| 明 | `大漩涡 CORONAL_MAELSTROM` | `2 × 16` *(固定)* | **`2 × 16 / A9 17`** | T3 `48 / 51`，T6 `64 / 68`（不堆力量防秒杀崖） |
| 明 | `钻石环 DIAMOND_RING` 基伤 | `8 / 9` (`+1D`) ×2 | **`10 / 11`** (`+1D`) ×2 | T4 **`46 / 54`**（D `48 / 56`），正式超越正午 `42/52` |

### 2.3 想象之兽（`A1 + A3`）全 9 序列改动与极繁奇珍池瘦身明细

| 序列 | M1 变动 (`旧 → 新`, `+D` 不变) | M2 伤害变动 (`旧 → 新`) | M2 / 形态格挡变动 (`旧 → 新`) | 封顶 / 机制说明 |
| --- | --- | --- | --- | --- |
| **开篇粉刷** (`T1–T2`) | `大笔一挥 16/19 →` **`17/21`** | `甩尾 10/11×2 →` **`11/12×2`** | `16/20 →` **`18/22`** | `RewriteStrength 1/2` 不变 |
| **星夜循环** | `厚涂 6/7×3` *(锁)* · 挡 `24/28 →` **`26/30`** | `星潮 21/25 →` **`23/27`** | — | 锁 3 连击与 `ManicDraftStrength` |
| **拼贴** | `剪开 9/10×2 →` **`10/11×2`** | `装订 20/24 →` **`22/26`** | `24/28 →` **`26/30`** | `2T` 均 `19/22 → 21/24` |
| **立体** | `错位斩 6/7×3` *(锁)* | `折射 20/23 →` **`22/25`** | `24/28 →` **`26/30`** | 锁 3 连击 |
| **水墨** | `泼墨 19/22 →` **`21/24`** | `墨瀑 22/26 →` **`24/28`** | `24/28 →` **`26/30`** | `2T` 均 `20.5/24 → 22.5/26` |
| **千禧 (Aero)** | `水波 6/7×3` *(锁)* · 重访活力 `2/5` *(锁)* | `泡泡潮 20/23 →` **`22/25`** | `26/30 →` **`28/32`** | 锁 3 连击与净洗/活力 |
| **极繁** *(去「难以杀灭」)* | `炫宝 7/8×2` *(锁)* · 活力 `3/5` *(锁)* | `万花筒 14/17` *(锁)* | `12/16 →` **`14/18`** | **移除槽 2 `HardToKillPower`**：槽 2 仅抽 `Suck`/`Territorial`（三槽 `3+2+4=9` 奇珍，离态溶解 `18` 项） |
| **字符 (ASCII)** | `脉冲 9/10×2 →` **`10/11×2`** | `溢出 21/24 →` **`23/26`** | `24/28 →` **`26/30`** | `2T` 均 `19.5/22 → 21.5/24` |
| **现实 (祛魅)** | `寒潮 13/15×2` *(锁)* · 挡 `10/12 →` **`11/13`** | `沉没 26/30` *(锁)* | `16/20 →` **`18/22`** | 锁全部祛魅裸伤，只温和微抬格挡 |

---

## 三、衍生物（Verification & Evidence）

### 3.1 静态审计、双版本构建与 PCK 契约门禁

| 检查项 | `v114.0` | `v111.1` | 详情 |
| --- | :-: | :-: | --- |
| `sts2_localization_audit` (`intentgraph.json`) | **PASS** | — | `403` 键 `0` missing / `0` extra / `0` issues（`valid: true`） |
| `verify_project.py` & `--pck` | **PASS** | — | `STS2_Things source audit: PASS`（源码与打包后 PCK 双过检） |
| `verify_fmod.py` | **PASS** | — | `STS2_Things FMOD audit: PASS` |
| Release 构建 + `BaseLibBridge` | **`0w/0e`** | **`0w/0e`** | 均零警告零错误，零 `#if` 增量 |
| `HarmonyTargetProbe` + `SavedProperty` + `Merchant` | **PASS (`3.1.1.0`)** | **PASS (`3.1.1.0`)** | `SavedProperty cache: PASS (48 types)`、`Merchant bargain: PASS` |
| Godot 4.5.1 共用 PCK 导出 | **PASS (`0 errors`)** | *(共用)* | `687,979,732` B，导出日志错误行 `0` |
| 隔离空目录 `verify_pck.gd` | **PASS** | *(共用)* | `STS2_Things PCK runtime asset contract: PASS` |

### 3.2 双版本原生 Godot 探针全量验收（`12 / 12` 一次全绿 · `15,624` 项显式计数 + `6` 套 Boss/地图全量套件）

| 探针套件 | `v114.0` | `v111.1` | 实证摘要 / `stderr` |
| --- | :-: | :-: | --- |
| `SunAndMoon` (`--sun-and-moon-actions`) | **PASS** (`err=3,994B`*) | **PASS** (`err=3,994B`*) | 验证 `Moon 220 → Sun 250 → Eclipse 280`、A9 `TidalSurge 13` / `Maelstrom 17`、`BloodMoon 38/46`、`DiamondRing 46/54`、4P/Dread 全绿 |
| `ImaginationBeast` (`--imagination-beast-actions`) | **PASS (`err=0B`)** | **PASS (`err=0B`)** | 验证 `HP 600/645/625/670`、全 9 序列攻防、A9 `StarTailSlam 24dmg/22Blk/+2Str`、**`!HasPower<HardToKillPower>()` + 9 奇珍全覆盖 + 18 项零泄漏溶解** |
| `JourneyMap` (`--journey-map-verify`) | **PASS** (`err=124B`†) | **PASS** (`err=124B`†) | 铁路/双 Boss/A10/Act4 路由全绿 |
| `ExtendedParty` | **PASS (`404` assertions, `err=0B`)** | **PASS (`404` assertions, `err=0B`)** | 多人（>4P）兼容全绿 |
| `JourneyEvents` | **PASS (`4,205` assertions, `err=0B`)** | **PASS (`4,205` assertions, `err=0B`)** | 全征程事件与遭遇回归全绿；两版实载确认 `[INFO] STS2_Things v3.1.1 (v114.0) / (v111.1) - 加载成功!` |
| `JourneyProps` (`opengl3`) | **PASS (`3,203` checks, `err=244B`†)** | **PASS (`3,203` checks, `err=244B`†)** | 征程全场景道具与图层契约全绿 |

- `*` `SunAndMoon.err`（`3,994 B`）已核查为既有桩测行 `SunAndMoonActionRegression.cs:1493` 实例化无骨架 `NHangingCreatureVisuals` 时触发的 1 条 `WARNING: native STS2_Things SpineSprite did not load its skeleton data`，零报错。
- `†` `JourneyMap.err`（`124 B`）与 `JourneyProps.err`（`244 B`）均为既有 Godot 退出清理提示（`ObjectDB instances leaked at exit` / `3 RIDs of type "CanvasItem"`），零报错。
- **诚实验证边界**：本轮完成了双版本隔离构建、共用 PCK 重导与契约验证、`12/12` 无头/OpenGL 3 原生探针全绿及全部静态审计；未执行带界面人工实机长局通关与多机实网联机测试，未改动版本号（`3.1.1`），未重打 `build/unified/`，未安装至 Steam `mods/` 或推送外部平台。

---

## 四、动效 GIF 说明

本轮为**纯数值补强、极繁奇珍池移除 `HardToKillPower` 与意图图文案同步**（未改动任何贴图、Spine 骨骼、动画片段、着色器或粒子 VFX），按仓库交付规范无需录制 `.gif`；双 Boss 调优前后数据与原版荣耀基准对比见 1.1 节四联总览图 [`journey-bosses-balance-20261210.png`](../previews/journey-bosses-balance-20261210.png)。
