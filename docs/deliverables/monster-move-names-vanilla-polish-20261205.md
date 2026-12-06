# 全模组怪物招式名称原版文风优化交付（89 怪 / 420 招）

- **日期**：2026-12-05
- **范围**：全量 `89` 个具体 `MonsterModel` 的 **`420`** 条招式本地化键（`THINGS_*.moves.*.title`），保持所有内部招式 ID 零改动；同步更新双语 `powers.json`、`intentgraph.json` 全部引用与 `ImaginationBeastActionRegression.cs` 双语断言。
- **参照基准**：原版《杀戮尖塔 2》`localization/{zhs,eng}/monsters.json`（`358` 招：短促直白动作词为主、口语/感叹号点缀、仅在字面直白时用 4 字，杜绝仙侠/中二四字造词）。

---

## 1. 成品与字长分布对比（Finished Artifacts & Distribution）

| 指标 | 原版 STS2（`358` 招） | 优化前模组（`420` 招） | **优化后模组（`420` 招）** | 变化 |
| --- | ---: | ---: | ---: | --- |
| **中文 1–2 字** | `225` (`62.8%`) | `142` (`33.8%`) | **`325` (`77.4%`)** *(不含尾叹号 `329`)* | **`+183` 招** |
| **中文 3 字（含感叹号）** | `19` (`5.3%`) | `3` (`0.7%`) | **`41` (`9.8%`)** | **`+38` 招** |
| **中文 4 字** | `105` (`29.3%`) | `270` (`64.3%`) | **`54` (`12.9%`)** *(48 个全为直白口语)* | **`-216` 招** |
| **中文 5–6 字** | `9` (`2.5%`) | `5` (`1.2%`) | **`0` (`0.0%`)** | **`-5` 招** |
| **英文 1 词** | `225` (`62.8%`) | `131` (`31.2%`) | **`250` (`59.5%`)** | **`+119` 招** |
| **英文 2 词** | `116` (`32.4%`) | `263` (`62.6%`) | **`167` (`39.8%`)** | **`-96` 招** |
| **英文 3+ 词** | `17` (`4.7%`) | `26` (`6.2%`) | **`3` (`0.7%`)** | **`-23` 招** |

- **改动汇总**：共调整 **`278`** 条招式（中文修改 **`273`** 条、英文修改 **`228`** 条，保留 `142` 条原本即合乎原版风格的一/二幕简洁招式）；`powers.json` 同步 **`43` 中 / `34` 英**（仅更新描述内招式引用，保留 4 个同名能力 `.title` 不动）；`intentgraph.json` 同步 **`156` 中 / `83` 英**（旧招式残留 `0`）；`tools/CaveGodProbe/ImaginationBeastActionRegression.cs` 更新 7 组双语断言。
- **修改文件清单**：
  - `STS2_Things/localization/zhs/monsters.json` · `STS2_Things/localization/eng/monsters.json`
  - `STS2_Things/localization/zhs/powers.json` · `STS2_Things/localization/eng/powers.json`
  - `STS2_Things/localization/zhs/intentgraph.json` · `STS2_Things/localization/eng/intentgraph.json`
  - `tools/CaveGodProbe/ImaginationBeastActionRegression.cs`（L3329–L3330）

---

## 2. 设计原则与同步纠正的机制误差（Design & Accuracy Fixes）

1. **短促直给、拒绝 AI 四字套话**：全面替换 `灼锋烙日 / 寒月霜寂 / 曜昼降临 / 镇岳蓄压 / 荧脉滋养 / 鎏金罩染 / 六面固垒 / 沸壳压境 / 水光三漪 / 双弧连斩 / 突刺格架` 等生造四字格；保留的 48 个 4 字招式全部为直白口语或原版同构词（如 `摸黑乱挥`、`躲进画里`、`破框而出`、`大笔一挥`、`全炮齐射`、`强力护盾`、`伸出尖刺`、`钻洞逃跑`、`帽子戏法`）。
2. **保留怪物个性与冷幽默**：如检票员（`查票 / 补票 / 逃票！ / 剪票 / 罚款`）、餐车侍者（`上菜 / 掀桌！ / 加菜 / 添茶 / 买单 / 翻车 / 泼茶 / 砸盘子`）、熄灯吏（`熄灯 / 再熄灯 / 全黑了 / 摸黑乱挥 / 刺眼`）、海盗船家族（`跳帮！ / 齐射 / 放索 / 断缆 / 开火！ / 点引信 / 爆炸 / 吹雾号 / 敲钟`）、想象之兽 8 大画风世界（`剪开 / 拼贴 / 装订`、`泼墨 / 云雾 / 墨瀑`、`水波 / 极光 / 泡泡潮`、`炫宝 / 囤积 / 万花筒`、`脉冲 / 编译 / 溢出`）。
3. **顺带修正的 10 处旧名称与真实 C# 机制偏差**：
   - `灵魂异鱼卵.MULTI4_INT`：旧英文 `Four Intangibles` 误导为 4 层无实体（实为 4 段攻击 + **2 层**无实体）→ `虚化连咬 / Fading Bites`。
   - `苍碧史莱姆（小）.BUBBLE_SPIT`：旧称 `毒泡溅射` 实际**无中毒**（仅洗入 `黏液`）→ `吐泡泡 / Bubble Spit`。
   - `铁帆海盗船.RIGGING_BOARD`：旧称 `绞盘急攻` 实际**无攻击**（仅召唤 + 格挡）→ `放索 / Drop Lines`。
   - `铁帆海盗船.FURY_BROADSIDE`：旧称 `狂怒双齐射` 实际为 **4 段**（非 2 段）→ `全炮齐射 / Full Broadside`。
   - `餐车侍者.TEA_REFILL`：旧称 `添茶蓄势` 实际**无任何增益/格挡**（纯 2 段攻击 + 上菜）→ `添茶 / Tea Refill`。
   - `司闸鬼.EMERGENCY_BRAKE`：旧称 `紧急急刹` 语义重复 → `急刹 / Brake!`。
   - `日/月之图腾`（`SOLAR_CHARGE` / `LUNAR_GATHER`）：旧称 `蓄耀 / 月华凝势` 实际**仅加格挡、不加力量** → `固守 / 抵御`；`日之图腾.EMBER_RECEDE` 单日不切夜色 → `收光 / Dim`。
   - `刮甲石蚓.BURROW_SCRAPE`：实际不钻地（2 段连击 + 格挡）→ `刮擦 / Scrape`。
   - `活体巨岩.WEAK_UNKNOWN_3`：旧称 `苏醒预兆` 实际当回合直接执行双臂复原 → `复原 / Recover`。
   - `想象之兽.CLOUD_BLANK`：不施加 `留白` 词条（仅云雾特效 + 格挡力量）→ `云雾 / Cloud Mist`。

---

## 3. 构建、探针验证与诚实边界

| 检查项 | 结果 | 产物 / 证据 |
| --- | --- | --- |
| 静态门禁 & IntentGraph2 合同 | **PASS** | `verify_project.py`（源码 + `--pck`）、`verify_fmod.py` 全绿；中英键 1:1 对齐，BBCode/花括号错配 `0`，`powers.json`/`intentgraph.json` 旧招式残留 `0` |
| `v114.0` 完整 `build.ps1` | **0 警告 / 0 错误** | `build/v114.0/STS2_Things.dll` (`6,458,880 B`, SHA256 `F0C315D16E191CF51C17F07766706DF60296EAA2A6CDD674B2A139208EC71103`) + 共享 `STS2_Things.pck` (`819,839,924 B`, SHA256 `8614865BDF72DE7D4776FA43ED5F09053B9B868D067DC02415DE23A6F110FBC9`)；PCK 契约 / BaseLib 桥 / `SavedProperty` (48 类) / Harmony 探针全绿 |
| `v111.1` 完整 `build.ps1 -ReusePck` | **0 警告 / 0 错误** | `build/v111.1/STS2_Things.dll` (`6,411,776 B`, SHA256 `8A4A0E0D4AE4BD182D90173B3A4C774C818D417A6671CBD46055962E278E1794`) + 共享 `STS2_Things.pck` (`8614865B...`)；全门禁通过 |
| `v114.0` 运行时本地化与行为探针 | **PASS** | `test-imagination-beast.ps1` **PASS**（含更新后的 7 组双语招式断言）；`test-corsair-galleon.ps1` **`688 / 688` PASS** |

- **验证边界**：未升版、未覆盖 Steam `mods/` 或发布三端；本轮为纯文本本地化改动，不涉及动画/着色器画面变化故未新增 GIF；仅运行了受断言改动影响的 `ImaginationBeast` 与最新 `CorsairGalleon` 探针，其余怪物由 `verify_project.py` 全量 JSON/IntentGraph2/PCK 校验覆盖；未在 Steam 客户端内实机启动对局。

---

## 4. 全量 278 条招式改动对照表（Derivatives & Diff Reference）

> 未列出的 142 条招式（一/二幕早期简洁词如 `啃咬`、`横扫`、`头槌`、`鞭打`、`黏液`、`回放`、`缩壳`、`爬行`、`倒挂绒虫/倒悬茧` 及 `钟摆重击`、`潮汐涌动`、`拂晓`、`合朔` 等）保持不变。

| 怪物 | 招式 ID | 原中文 | 新中文 | 原英文 | 新英文 |
| --- | --- | --- | --- | --- | --- |
| 始源利齿之眼 | `BITE` | 双噬 | **两连咬** | Double Bite | Double Bite |
| 始源利齿之眼 | `HEAL_BOSS` | 孢子滋养 | **滋养** | Spore Nourish | Nourish |
| 灵魂异鱼卵 | `MULTI4_INT` | 四连虚化 | **虚化连咬** | Four Intangibles | Fading Bites |
| 放缩巨甲虫 | `SIPHON` | 汲缩 | **汲取** | Shrink Siphon | Siphon |
| 活体巨岩 | `ALTERNATING_JABS` | 交替重拳 | **三连拳** | Alternating Jabs | Triple Jab |
| 活体巨岩 | `P1_REST_SWEEP` | 探掌窃牌 | **夺牌** | Grasping Theft | Snatch |
| 活体巨岩 | `ROCK_SWEEP` | 裂石横扫 | **横扫** | Rending Sweep | Sweep |
| 活体巨岩 | `HEAVY_PUNCH` | 崩岩重拳 | **重拳** | Boulder Punch | Heavy Punch |
| 活体巨岩 | `MOUNTAIN_GUARD` | 磐石守势 | **戒备重击** | Granite Guard | Guarded Slam |
| 活体巨岩 | `DOUBLE_FIST_CRUSH` | 巨拳夹击 | **双拳夹** | Double Fist Crush | Double Crush |
| 活体巨岩 | `P2_REST_GRAB` | 巨爪擒拿 | **抓取** | Seize | Seize |
| 活体巨岩 | `P2_REST_SLAM` | 凌空暴扣 | **高空猛摔** | Sky Slam | Sky Slam |
| 活体巨岩 | `P2_CENTRAL_SLAM` | 狂暴崩山 | **大力猛砸** | Cataclysmic Slam | Big Slam |
| 活体巨岩 | `WEAK_PRONE_1` | 伏地虚弱 | **暴露** | Prone Weakness | Exposed |
| 活体巨岩 | `WEAK_PRONE_2` | 伏地虚弱 | **暴露** | Prone Weakness | Exposed |
| 活体巨岩 | `WEAK_UNKNOWN_3` | 苏醒预兆 | **复原** | Awakening Omen | Recover |
| 活体巨岩 | `ENRAGE_ROAR` | 狂暴苏醒 | **苏醒** | Magma Awakening | Awaken |
| 活体巨岩 | `ENRAGE_RECOVER` | 狂暴苏醒 | **苏醒** | Magma Awakening | Awaken |
| 活体巨岩 | `STUNNED` | 力竭瘫痪 | **晕眩** | Incapacitated | Stunned |
| 巨岩左臂 | `REST` | 蓄势静候 | **待命** | Poised | Wait |
| 巨岩左臂 | `DOWN_STATE` | 伏地休眠 | **倒地** | Grounded | Downed |
| 巨岩左臂 | `FRONT_SWEEP` | 探掌窃牌 | **夺牌** | Grasping Theft | Snatch |
| 巨岩左臂 | `CLEAVE_SWEEP` | 裂石横扫 | **横扫** | Rending Sweep | Sweep |
| 巨岩左臂 | `HEAVY_PUNCH` | 崩岩重拳 | **重拳** | Boulder Punch | Heavy Punch |
| 巨岩左臂 | `GRAB_PLAYER` | 巨爪擒拿 | **抓取** | Seize | Seize |
| 巨岩左臂 | `AIR_SLAM` | 凌空暴扣 | **高空猛摔** | Sky Slam | Sky Slam |
| 巨岩左臂 | `WEAK_STUN` | 震荡眩晕 | **失衡** | Staggered | Staggered |
| 巨岩左臂 | `WEAK_ATTACK` | 迟缓重锤 | **迟缓砸击** | Sluggish Blow | Slow Slam |
| 巨岩左臂 | `RECOVER` | 碎臂复原 | **复原** | Mending Arm | Recover |
| 巨岩左臂 | `GRAB_STUNNED` | 手臂受创 | **受创** | Arm Battered | Battered |
| 巨岩右臂 | `REST` | 蓄势静候 | **待命** | Poised | Wait |
| 巨岩右臂 | `DOWN_STATE` | 伏地休眠 | **倒地** | Grounded | Downed |
| 巨岩右臂 | `FRONT_SWEEP` | 探掌窃牌 | **夺牌** | Grasping Theft | Snatch |
| 巨岩右臂 | `CLEAVE_SWEEP` | 裂石横扫 | **横扫** | Rending Sweep | Sweep |
| 巨岩右臂 | `HEAVY_PUNCH` | 崩岩重拳 | **重拳** | Boulder Punch | Heavy Punch |
| 巨岩右臂 | `GRAB_PLAYER` | 巨爪擒拿 | **抓取** | Seize | Seize |
| 巨岩右臂 | `AIR_SLAM` | 凌空暴扣 | **高空猛摔** | Sky Slam | Sky Slam |
| 巨岩右臂 | `WEAK_STUN` | 震荡眩晕 | **失衡** | Staggered | Staggered |
| 巨岩右臂 | `WEAK_ATTACK` | 迟缓重锤 | **迟缓砸击** | Sluggish Blow | Slow Slam |
| 巨岩右臂 | `RECOVER` | 碎臂复原 | **复原** | Mending Arm | Recover |
| 巨岩右臂 | `GRAB_STUNNED` | 手臂受创 | **受创** | Arm Battered | Battered |
| 岩之手 | `CAPTIVE_HOLD` | 死死封禁 | **紧握** | Tight Grip | Tight Grip |
| 灯笼鱼 | `BITE` | 啮咬 | **啃咬** | Bite | Bite |
| 灯笼鱼 | `FLASH` | 耀闪 | **闪光** | Dazzle | Dazzle |
| 垂丝蛾 | `FLUTTER` | 连振 | **扑翅** | Ragged Flurry | Wing Flurry |
| 菌根长兄 | `WAR_SPORES` | 战孢 | **力量孢子** | War Spores | War Spores |
| 菌根长兄 | `RAGE_SPORES` | 怒孢 | **狂怒孢子** | Rage Spores | Rage Spores |
| 菌根幼弟 | `RAMPART` | 壁垒冲撞 | **重撞** | Rampart Bash | Heavy Bash |
| 织茧巨蛾 | `FLUTTER` | 连振 | **扑翅** | Ragged Flurry | Wing Flurry |
| 嗔怒面 | `HEAVY_MALLET` | 裂石重槌 | **重槌** | Stone-Splitter Mallet | Heavy Mallet |
| 嗔怒面 | `DOUBLE_JAW` | 碎颌双震 | **两连咬** | Jaw-Shatter Tremor | Double Chomp |
| 悲叹面 | `WEATHERED_WAIL` | 风化悲鸣 | **悲鸣** | Weathered Wail | Wail |
| 悲叹面 | `BLOOD_RAIN` | 泣血石雨 | **碎石雨** | Weeping Stone Rain | Stone Rain |
| 缄默面 | `BULWARK_PRESS` | 镇岳蓄压 | **上栓** | Bulwark Press | Rebolt |
| 缄默面 | `COLOSSUS_DROP` | 万钧崩落 | **巨石砸落** | Colossus Drop | Stone Drop |
| 诡笑面 | `SNEER_STAB` | 冷笑刺击 | **冷笑连刺** | Sneering Stab | Sneering Stabs |
| 诡笑面 | `WHIRLING_FANG` | 回旋利齿 | **回旋咬** | Whirling Fang | Spinning Bite |
| 嗔怒面 | `HIDDEN` | 隐入塔壁 | **隐藏** | Recessed in Wall | Hidden |
| 嗔怒面 | `EMERGENCY_STUN` | 震荡失衡 | **晕眩** | Shaken Off-Balance | Stunned |
| 嗔怒面 | `CYCLE_CLIMAX` | 塔魂共鸣 | **共鸣** | Tower Resonance | Resonance |
| 嗔怒面 | `COMBO_ROTATE` | 转向连击 | **转向连击** | Rotational Combo | Turn Combo |
| 悲叹面 | `HIDDEN` | 隐入塔壁 | **隐藏** | Recessed in Wall | Hidden |
| 悲叹面 | `EMERGENCY_STUN` | 震荡失衡 | **晕眩** | Shaken Off-Balance | Stunned |
| 悲叹面 | `CYCLE_CLIMAX` | 塔魂共鸣 | **共鸣** | Tower Resonance | Resonance |
| 悲叹面 | `COMBO_ROTATE` | 转向连击 | **转向连击** | Rotational Combo | Turn Combo |
| 缄默面 | `HIDDEN` | 隐入塔壁 | **隐藏** | Recessed in Wall | Hidden |
| 缄默面 | `EMERGENCY_STUN` | 震荡失衡 | **晕眩** | Shaken Off-Balance | Stunned |
| 缄默面 | `CYCLE_CLIMAX` | 塔魂共鸣 | **共鸣** | Tower Resonance | Resonance |
| 缄默面 | `COMBO_ROTATE` | 转向连击 | **转向连击** | Rotational Combo | Turn Combo |
| 诡笑面 | `HIDDEN` | 隐入塔壁 | **隐藏** | Recessed in Wall | Hidden |
| 诡笑面 | `EMERGENCY_STUN` | 震荡失衡 | **晕眩** | Shaken Off-Balance | Stunned |
| 诡笑面 | `CYCLE_CLIMAX` | 塔魂共鸣 | **共鸣** | Tower Resonance | Resonance |
| 诡笑面 | `COMBO_ROTATE` | 转向连击 | **转向连击** | Rotational Combo | Turn Combo |
| 刮甲石蚓 | `CHISEL_BITE` | 凿壳啃咬 | **啃咬** | Chisel Bite | Bite |
| 刮甲石蚓 | `PLATED_SLAM` | 震甲重砸 | **带甲猛砸** | Plated Slam | Plated Slam |
| 刮甲石蚓 | `BURROW_SCRAPE` | 掘石蓄甲 | **刮擦** | Burrow Scrape | Scrape |
| 异彩史莱姆（大） | `PRISM_SPLASH` | 棱光溅射 | **黏液喷溅** | Prism Splash | Slime Splash |
| 异彩史莱姆（大） | `CHROMATIC_SLAM` | 异彩重砸 | **猛砸** | Chromatic Slam | Smash |
| 异彩史莱姆（大） | `REFRACTIVE_GEL` | 折光凝胶 | **硬化** | Refractive Gel | Harden |
| 炽红史莱姆（中） | `CRIMSON_REND` | 绯晶双撕 | **撕扯** | Crimson Rend | Thrash |
| 炽红史莱姆（中） | `CRYSTAL_SURGE` | 炽晶涌动 | **涌动** | Crystal Surge | Surge |
| 琥金史莱姆（中） | `AMBER_BASH` | 琥晶撞击 | **撞击** | Amber Bash | Bash |
| 琥金史莱姆（中） | `STONE_SHELL` | 岩壳固守 | **石壳** | Stone Shell | Stone Shell |
| 苍碧史莱姆（中） | `CAUSTIC_DRIZZLE` | 蚀液喷淋 | **酸性喷吐** | Caustic Drizzle | Acid Spit |
| 苍碧史莱姆（中） | `TIDE_MIST` | 酸雾涌潮 | **酸雾** | Tide Mist | Acid Mist |
| 炽红史莱姆（小） | `RUBY_PRICK` | 赤刺突击 | **戳刺** | Ruby Prick | Prick |
| 琥金史莱姆（小） | `GEO_TACKLE` | 岩帽冲撞 | **冲撞** | Geo Tackle | Tackle |
| 苍碧史莱姆（小） | `BUBBLE_SPIT` | 毒泡溅射 | **吐泡泡** | Bubble Spit | Bubble Spit |
| 苍碧史莱姆（小） | `ACID_DROP` | 酸液飞滴 | **吐酸** | Acid Drop | Acid Drop |
| 渊墨巨蛸 | `ABYSSAL_UNDERTOW` | 深渊暗流 | **暗流** | Abyssal Undertow | Undertow |
| 渊墨巨蛸 | `ABYSSAL_PRESSURE` | 深海威压 | **水压** | Abyssal Pressure | Pressure |
| 渊墨巨蛸 | `INK_CHARGE` | 渊墨蓄力 | **蓄墨** | Abyssal Swell | Charge Up |
| 渊墨巨蛸 | `INK_SPRAY` | 高压渊墨扫射 | **大墨柱** | Abyssal Ink Jet | Ink Jet |
| 渊墨巨蛸 | `POST_SPRAY_STUN` | 力竭眩晕 | **晕眩** | Exhausted | Stunned |
| 渊墨巨蛸 | `TIDAL_CRASH` | 暗潮压境 | **巨浪拍击** | Tidal Crash | Tidal Crash |
| 渊墨巨蛸 | `SUMMON_TENTACLE` | 深渊召腕 | **召唤** | Abyssal Beckon | Summon |
| 渊墨巨蛸 | `PHASE2_SURGE` | 暗潮狂涌 | **涨潮** | Abyssal Surge | Tidal Surge |
| 渊墨巨蛸 | `PHASE2_SURGE_NO_SUMMON` | 暗潮狂涌 | **涨潮** | Abyssal Surge | Tidal Surge |
| 重砸巨腕 | `HEAVY_SLAM` | 崩桥重砸 | **重砸** | Bridge Slam | Slam |
| 重砸巨腕 | `GUARD_COIL` | 盘踞护主 | **守护** | Shielding Coil | Guard |
| 重砸巨腕 | `CHARGE_BUFF` | 潮壁蓄护 | **强力护盾** | Tidewall Brace | Power Shield |
| 重砸巨腕 | `POST_SPRAY_STUN` | 力竭眩晕 | **晕眩** | Exhausted | Stunned |
| 墨腺触腕 | `WHIP_LASH` | 墨鞭连抽 | **墨水鞭打** | Ink Whip Lash | Ink Lash |
| 墨腺触腕 | `INK_BOLSTER` | 墨囊增压 | **增压** | Gland Bolster | Pressurize |
| 墨腺触腕 | `CHARGE_BUFF` | 墨涌蓄力 | **注墨** | Ink Surge Channel | Pump Ink |
| 墨腺触腕 | `POST_SPRAY_STUN` | 力竭眩晕 | **晕眩** | Exhausted | Stunned |
| 尖刺幼触 | `SPIKE_SLAM` | 棘拍蚀防 | **带刺拍击** | Barbed Slam | Barbed Slam |
| 尖刺幼触 | `DOUBLE_SLAP` | 疾鞭双拍 | **两连拍** | Double Slap | Double Slap |
| 尖刺幼触 | `CHARGE_BUFF` | 棘刺灌注 | **伸出尖刺** | Barbed Infusion | Raise Spikes |
| 尖刺幼触 | `POST_SPRAY_STUN` | 力竭眩晕 | **晕眩** | Exhausted | Stunned |
| 甲壳幼触 | `SHELL_GUARD` | 岩壳护主 | **护壳** | Carapace Guard | Shell Guard |
| 甲壳幼触 | `SHELL_SLAP` | 重壳拍击 | **拍击** | Shell Slap | Slap |
| 甲壳幼触 | `CHARGE_BUFF` | 岩壳覆护 | **加固** | Carapace Ward | Reinforce |
| 甲壳幼触 | `POST_SPRAY_STUN` | 力竭眩晕 | **晕眩** | Exhausted | Stunned |
| 荧光幼触 | `GLAND_SURGE` | 荧脉滋养 | **滋养** | Biolume Surge | Nourish |
| 荧光幼触 | `GLAND_SLAP` | 荧触轻拍 | **轻拍** | Luminous Slap | Slap |
| 荧光幼触 | `CHARGE_BUFF` | 荧脉蓄能 | **蓄能** | Biolume Vigor | Energize |
| 荧光幼触 | `POST_SPRAY_STUN` | 力竭眩晕 | **晕眩** | Exhausted | Stunned |
| 我（瓦库之余孽） | `WAITING` | 静待操弄 | **待命** | Awaiting Command | Stand By |
| 我（瓦库之余孽） | `COMPOSED` | 余孽演武 | **出招** | Remnant's Play | Play Hand |
| 我（瓦库之余孽） | `FUMBLE` | 僵指失手 | **失手** | Fumbled Grip | Fumble |
| 贪婪巨著 | `PAGE_BITE` | 扉页啃噬 | **啃咬** | Frontispiece Bite | Bite |
| 贪婪巨著 | `SPINE_SLAM` | 书脊重压 | **砸书脊** | Spine Slam | Spine Slam |
| 贪婪巨著 | `PAPER_FLURRY` | 页刃连斩 | **书页连击** | Paper-Blade Flurry | Paper Cuts |
| 贪婪巨著 | `GREEDY_INDEX` | 贪婪编目 | **编目** | Avaricious Index | Catalog |
| 纵火者 | `IGNITE_HAND` | 引火焚手 | **烧手牌** | Ignite Hand | Ignite Hand |
| 纵火者 | `FLAME_SWEEP` | 炙流扫射 | **喷火扫射** | Flame Sweep | Flame Sweep |
| 纵火者 | `PRESSURIZE` | 加压助燃 | **增压** | Pressurize | Pressurize |
| 纵火者 | `FLAME_BURST` | 烈焰连喷 | **喷火** | Twin Flameburst | Flame Burst |
| 日之图腾 | `SOLAR_DAWN` | 曜昼降临 | **日出** | Solar Dawn | Sunrise |
| 日之图腾 | `SOLAR_FLARE` | 日冕灼击 | **耀斑** | Solar Flare | Flare |
| 日之图腾 | `EMBER_RECEDE` | 余晖敛芒 | **收光** | Ember Recede | Dim |
| 日之图腾 | `SOLAR_CHARGE` | 蓄耀 | **固守** | Solar Charge | Brace |
| 月之图腾 | `STARLIGHT_WARD` | 星幕护持 | **星光护盾** | Starlight Ward | Star Shield |
| 月之图腾 | `LUNAR_GATHER` | 月华凝势 | **抵御** | Lunar Gather | Fend Off |
| 月之图腾 | `LUNAR_NIGHTFALL` | 永夜寒临 | **入夜** | Lunar Nightfall | Nightfall |
| 月之图腾 | `LUNAR_CLEAVE` | 寒月凛斩 | **月光斩击** | Lunar Cleave | Moon Slash |
| 巡夜熄灯吏 | `SNUFF_FIRST` | 初熄灯火 | **熄灯** | First Snuff | Snuff |
| 巡夜熄灯吏 | `SNUFF_SECOND` | 再熄孤灯 | **再熄灯** | Second Snuff | Snuff Again |
| 巡夜熄灯吏 | `SNUFF_FINAL` | 终熄全廊 | **全黑了** | Final Blackout | Lights Out |
| 巡夜熄灯吏 | `BLACKOUT_THRASH` | 漆黑乱挥 | **摸黑乱挥** | Blackout Thrash | Blind Thrash |
| 巡夜熄灯吏 | `DAWN_STUN` | 破晓炫目 | **刺眼** | Dawn Dazzle | Dazzled |
| 巡夜熄灯吏 | `DAYLIGHT_DEFEND` | 眯眼抵挡 | **眯眼抵挡** | Squint & Guard | Squint and Guard |
| 巡夜熄灯吏 | `NIGHT_FALL_DARK` | 无灯入夜 | **再次入夜** | Pitch-Black Nightfall | Pitch Dark |
| 衔日食影兽 | `SOLAR_PECK_ONE` | 初蚀啄日 | **啄日** | First Solar Bite | Sun Peck |
| 衔日食影兽 | `SOLAR_PECK_TWO` | 深蚀吞阳 | **深咬** | Deepening Eclipse | Deep Bite |
| 衔日食影兽 | `ECLIPSE_DESCENT` | 吞日全食 | **吞日** | Total Eclipse | Total Eclipse |
| 衔日食影兽 | `ECLIPSE_REND` | 黑日双蚀 | **双重撕裂** | Umbral Twin Rend | Twin Rend |
| 衔日食影兽 | `SOLAR_EXHALE` | 倾吐余晖 | **吐余光** | Solar Exhale | Solar Exhale |
| 失败作#C1001 四体 | `TETRA_STRIKE` | 尖棱撞击 | **撞击** | Apex Strike | Slam |
| 失败作#C1001 四体 | `TETRA_FORTIFY` | 棱面镀甲 | **镀甲** | Facet Guard | Fortify |
| 失败作#C1001 四体 | `REFOLD` | 几何重构 | **折叠** | Refold | Refold |
| 失败作#C1001 四体 | `HEXA_STRIKE` | 六棱压击 | **重压** | Hexa Crush | Crush |
| 失败作#C1001 四体 | `HEXA_FORTIFY` | 六面固垒 | **六面护盾** | Hexa Bastion | Hexa Guard |
| 时间扭曲之怀表 | `REVERBERATE` | 时光回响 | **回响** | Temporal Reverberation | Reverberate |
| 时间扭曲之怀表 | `TIME_RIPPLE` | 时序涟漪 | **涟漪** | Time Ripple | Ripple |
| 想象之兽 | `BRUSH_SWEEP` | 初笔横扫 | **大笔一挥** | Brush Sweep | Brush Sweep |
| 想象之兽 | `REWRITE_SURGE` | 逆笔重绘 | **重绘** | Overpaint | Overpaint |
| 想象之兽 | `STAR_TAIL_SLAM` | 星尾拍击 | **甩尾** | Starry Fluke | Tail Slam |
| 想象之兽 | `STARRY_DELUGE` | 星夜鲸吞 | **星潮** | Starry Deluge | Starry Deluge |
| 想象之兽 | `IMPASTO_TIDE` | 厚涂叠浪 | **厚涂** | Impasto Tide | Impasto |
| 想象之兽 | `MANIC_DRAFT` | 狂想重稿 | **打草稿** | Manic Draft | Rough Draft |
| 想象之兽 | `SCISSOR_SNIP` | 剪影裁切 | **剪开** | Scissor Snip | Snip |
| 想象之兽 | `SCRAP_PATCHWORK` | 碎纸拼贴 | **拼贴** | Scrap Patchwork | Patchwork |
| 想象之兽 | `CUTOUT_REBIND` | 错页重装 | **装订** | Cutout Rebind | Rebind |
| 想象之兽 | `PERSPECTIVE_CLEAVE` | 透视裂切 | **错位斩** | Perspective Cleave | Skew Slash |
| 想象之兽 | `CUBIST_FACET` | 多面重构 | **切面** | Cubist Facets | Facets |
| 想象之兽 | `PRISM_REFRACT` | 棱镜折射 | **折射** | Prism Refract | Refract |
| 想象之兽 | `INK_CALLIGRAPHY` | 泼墨挥毫 | **泼墨** | Ink Calligraphy | Ink Splash |
| 想象之兽 | `CLOUD_BLANK` | 留白云岚 | **云雾** | Cloud Blank | Cloud Mist |
| 想象之兽 | `WATERFALL_INK` | 飞瀑泼墨 | **墨瀑** | Waterfall Ink | Ink Torrent |
| 想象之兽 | `AQUA_RIPPLE` | 水光三漪 | **水波** | Aqua Ripple | Ripple |
| 想象之兽 | `GLASS_AURORA` | 玻璃极光 | **极光** | Glass Aurora | Aurora |
| 想象之兽 | `BUBBLE_CASCADE` | 虹泡涌潮 | **泡泡潮** | Bubble Cascade | Bubble Wave |
| 想象之兽 | `GILDED_MENAGERIE` | 鎏金奇珍 | **炫宝** | Gilded Menagerie | Show Off |
| 想象之兽 | `WUNDERKAMMER_HOARD` | 百宝叠藏 | **囤积** | Cabinet Hoard | Hoard |
| 想象之兽 | `KALEIDOSCOPE_FINALE` | 万花终幕 | **万花筒** | Kaleidoscope Finale | Kaleidoscope |
| 想象之兽 | `ASCII_PULSE` | 字符脉冲 | **脉冲** | ASCII Pulse | Pulse |
| 想象之兽 | `SYNTAX_COMPILE` | 语法编译 | **编译** | Syntax Compile | Compile |
| 想象之兽 | `TERMINAL_OVERFLOW` | 终端溢出 | **溢出** | Terminal Overflow | Overflow |
| 想象之兽 | `REALITY_CRUSH` | 现实重压 | **重压** | Cold Impact | Cold Impact |
| 想象之兽 | `COLD_TIDE` | 寒潮连拍 | **寒潮** | Cold Tide | Cold Tide |
| 想象之兽 | `ABYSSAL_BREACH` | 深海倾覆 | **沉没** | Abyssal Breach | Breach |
| 彩窗残翼 | `SHARD_PECK` | 碎晶啄击 | **啄击** | Shard Peck | Peck |
| 彩窗残翼 | `GLASS_FLURRY` | 彩羽连掠 | **玻璃旋风** | Glass Flurry | Glass Flurry |
| 彩窗残翼 | `PRISM_CHIME` | 折光共鸣 | **齐鸣** | Prism Chime | Chime |
| 双面星盘卫 | `SOLAR_SEAR` | 烈日焚斩 | **灼烧** | Solar Sear | Scorch |
| 双面星盘卫 | `SUN_GLANCE` | 灼光掠影 | **闪光** | Solar Glance | Glint |
| 双面星盘卫 | `LUNAR_VEIL` | 静月障幕 | **月光屏障** | Lunar Veil | Lunar Veil |
| 双面星盘卫 | `MOON_GLANCE` | 月影轻掠 | **月影** | Lunar Glance | Moon Shadow |
| 残廊石匠 | `CHISEL_STRIKE` | 石凿重击 | **敲凿** | Chisel Strike | Chisel |
| 残廊石匠 | `BOLSTER_ARCH` | 嵌石加固 | **补石** | Bolster Arch | Bolster |
| 残廊石匠 | `MALLET_FLURRY` | 铁锤连凿 | **敲两下** | Mallet Flurry | Double Tap |
| 残廊石匠 | `REBUILD_PILLAR` | 立柱重修 | **修柱** | Hoist New Pillar | Raise Pillar |
| 残破拱柱 | `STAND_GUARD` | 静立掩护 | **掩护** | Standing Cover | Guard |
| 残破拱柱 | `COLLAPSE_CRUSH` | 石柱倾塌 | **倒塌** | Column Collapse | Collapse |
| 杰作 #A0003 月 | `LUNAR_PULL` | 引力初潮 | **涨潮** | Tidal Pull | Tidal Pull |
| 杰作 #A0003 月 | `FROST_MOON` | 寒月霜寂 | **霜月** | Frostbound Moon | Frost Moon |
| 杰作 #A0003 月 | `BLOOD_MOON` | 血月高悬 | **血月** | Blood Moon Rising | Blood Moon |
| 杰作 #A0003 月 | `WANING_EBB` | 残月退潮 | **退潮** | Waning Ebb | Ebb |
| 杰作 #A0003 月 | `MOON_SET` | 残月西沉 | **月落** | Moonset | Moonset |
| 杰作 #A0002 日 | `SOLAR_RAY` | 初阳炽芒 | **太阳光束** | First Sunbeam | Solar Beam |
| 杰作 #A0002 日 | `SOLAR_PROMINENCE` | 耀斑日珥 | **日珥喷发** | Solar Prominence | Prominence |
| 杰作 #A0002 日 | `SCORCHING_HALO` | 灼锋烙日 | **日晕** | Scorching Halo | Solar Halo |
| 杰作 #A0002 日 | `ZENITH_BLAZE` | 正午极昼 | **正午** | Zenith Blaze | Zenith |
| 杰作 #A0002 日 | `SOLAR_ECLIPSE_DUSK` | 炽日余晖 | **黄昏** | Blazing Afterglow | Dusk |
| 未竟之作 #A???? 曀 | `TOTALITY_DESCENT` | 蚀暗初临 | **日食** | Umbral Descent | Totality |
| 未竟之作 #A???? 曀 | `CORONAL_MELT` | 日冕燃蚀 | **日冕** | Coronal Sear | Corona |
| 未竟之作 #A???? 曀 | `CORONAL_MAELSTROM` | 日冕蚀潮 | **大漩涡** | Coronal Surge | Maelstrom |
| 未竟之作 #A???? 曀 | `DIAMOND_RING` | 钻石环蚀 | **钻石环** | Diamond Ring | Diamond Ring |
| 列车检票员 | `TICKET_CHECK` | 查验车票 | **查票** | Ticket Check | Tickets! |
| 列车检票员 | `COLLECT_FARE` | 补票放行 | **补票** | Collect Fare | Collect Fare |
| 列车检票员 | `FARE_EVASION` | 逃票惩戒 | **逃票！** | Fare Evasion | No Ticket! |
| 列车检票员 | `PUNCH_CLIP` | 铁钳连剪 | **剪票** | Puncher Clip | Punch |
| 列车检票员 | `CONDUCTOR_FINING` | 加收罚金 | **罚款** | Conductor's Fine | Fine |
| 列车检票员 | `EMERGENCY_BRAKE_SLAM` | 急刹重撞 | **急刹撞击** | Emergency Brake Slam | Brake Slam |
| 列车售票员 | `PREPARE_RECEIPT` | 备好票据 | **备票** | Prepare Receipt | Prep Receipt |
| 列车售票员 | `ISSUE_RECEIPT_ESCAPE` | 开票离场 | **开票** | Issue Receipt | Receipt |
| 列车售票员 | `STAMP_SURCHARGE` | 加盖罚戳 | **盖章** | Stamp Surcharge | Stamp |
| 列车售票员 | `PRINT_SCRAP_TICKETS` | 狂印杂票 | **印杂票** | Print Scrap Tickets | Print Tickets |
| 列车售票员 | `RING_ALARM_BELL` | 摇铃催缴 | **摇铃** | Ring Alarm Bell | Alarm Bell |
| 餐车侍者 | `OPENING_SERVICE` | 迎宾上菜 | **上菜** | Opening Course | Serve |
| 餐车侍者 | `SCALDING_OUTRAGE` | 差评掀桌 | **掀桌！** | Scalding Outrage | Flip Table! |
| 餐车侍者 | `SERVE_NEXT_COURSE` | 续呈佳肴 | **加菜** | Next Course | Next Course |
| 餐车侍者 | `TEA_REFILL` | 添茶蓄势 | **添茶** | Tea Refill | Tea Refill |
| 餐车侍者 | `PRESENT_THE_BILL` | 呈上账单 | **买单** | Present the Bill | The Bill |
| 餐车侍者 | `CART_SHATTERED` | 餐车掀翻 | **翻车** | Shattered Service | Cart Flipped |
| 餐车侍者 | `CARTLESS_TEA_WHIP` | 空手甩茶 | **泼茶** | Barehanded Tea Whip | Tea Splash |
| 餐车侍者 | `CARTLESS_PLATTER_SLAM` | 银盘重砸 | **砸盘子** | Silver Platter Slam | Platter Slam |
| 特快餐车 | `WARM_PLATTER` | 温盘护持 | **暖盘** | Warm Platters | Warm Plates |
| 司闸鬼 | `THROTTLE_SURGE` | 提速汽冲 | **提速** | Throttle Surge | Throttle Up |
| 司闸鬼 | `CHAIN_WHIP` | 链轮疾击 | **甩链** | Chain Whip | Chain Whip |
| 司闸鬼 | `PRESSURE_STROKE` | 铁闸压进 | **高压撞击** | Pressure Stroke | Pressure Slam |
| 司闸鬼 | `EMERGENCY_BRAKE` | 紧急急刹 | **急刹** | Emergency Brake | Brake! |
| 司闸鬼 | `REPRESSURIZE` | 重新增压 | **增压** | Repressurize | Repressurize |
| 燃煤胃炉 | `STOKER_SHOVEL` | 喷渣压盖 | **喷渣** | Slag Belch | Slag Belch |
| 燃煤胃炉 | `CINDER_RAKE` | 余烬连喷 | **溅火星** | Cinder Volley | Cinder Spray |
| 燃煤胃炉 | `WHISTLE_CANNON` | 汽笛高压炮 | **汽笛炮** | Whistle Cannon | Whistle Cannon |
| 燃煤胃炉 | `PRESSURE_VENT` | 炉门泄压 | **泄压** | Pressure Vent | Vent |
| 铁帆海盗船 | `BOARDING_ORDER` | 跳帮哨令 | **跳帮！** | Boarding Order | Board! |
| 铁帆海盗船 | `BROADSIDE_VOLLEY` | 侧舷齐射 | **齐射** | Broadside Volley | Broadside |
| 铁帆海盗船 | `RIGGING_BOARD` | 绞盘急攻 | **放索** | Rigging Surge | Drop Lines |
| 铁帆海盗船 | `ADRIFT_REEL` | 断缆失衡 | **断缆** | Adrift & Reeling | Adrift |
| 铁帆海盗船 | `FURY_BROADSIDE` | 狂怒双齐射 | **全炮齐射** | Fury Broadside | Full Broadside |
| 铁帆海盗船 | `CANNON_WALL` | 铁甲压阵 | **重炮掩护** | Ironclad Barrage | Cannon Wall |
| 滑索锚座 | `CABLE_HOLD` | 绷索稳锚 | **拉紧滑索** | Taut Cable | Taut Cable |
| 弯刀登船机 | `DOUBLE_SLASH` | 双弧连斩 | **二连斩** | Twin Cutlass | Double Slash |
| 弯刀登船机 | `LUNGE_PARRY` | 突刺格架 | **格挡突刺** | Lunge & Parry | Guarded Lunge |
| 火铳炮手机 | `BLUNDERBUSS` | 霰弹轰鸣 | **开火！** | Blunderbuss | Fire! |
| 火铳炮手机 | `PACK_POWDER` | 装药架炮 | **装药** | Pack Powder | Reload |
| 火药桶工兵机 | `LIGHT_FUSE` | 点燃引信 | **点引信** | Light Fuse | Light Fuse |
| 火药桶工兵机 | `KEG_DETONATE` | 桶爆冲锋 | **爆炸** | Detonate | Explode |
| 铁盾修舱机 | `HULL_PATCH` | 铁盾修舱 | **修舱** | Hull Patch | Hull Patch |
| 铁盾修舱机 | `SHIELD_BASH` | 舷窗盾击 | **盾击** | Porthole Bash | Shield Bash |
| 号角水手长机 | `FOGHORN_RALLY` | 雾号集结 | **吹雾号** | Foghorn Rally | Foghorn |
| 号角水手长机 | `BELL_TOLL` | 敲钟破阵 | **敲钟** | Bell Toll | Bell Toll |
| 茶壶寄居蟹 | `BREW_SHELL` | 沸壳压境 | **烧开** | Brew Shell | Boil |
| 茶壶寄居蟹 | `SCALDING_POUR` | 滚茶护壳 | **倒热茶** | Scalding Pour | Hot Pour |
| 茶壶寄居蟹 | `CLAW_PINCH` | 沸壳夹击 | **猛夹** | Claw Pinch | Pinch |
| 煤烟海鸥 | `SNATCH_SWOOP` | 俯冲叼牌 | **叼走** | Snatch Swoop | Snatch |
| 煤烟海鸥 | `SOOT_GALE` | 煤烟疾风 | **扇煤灰** | Soot Gale | Soot Gust |
| 煤烟海鸥 | `BEAK_PECK` | 尖喙猛啄 | **啄击** | Beak Peck | Peck |
| 场边陈设 | `PARALLEL_MG_VOLLEY` | 自动机枪扫射 | **自动扫射** | Auto-Turret Volley | Turret Fire |
| 血翼悬蛾 | `RAZOR_WING` | 利翼撕裂 | **翼斩** | Razor Wing | Razor Wing |
| 错印活字偶 | `TYPE_SLAM` | 铅字撞印 | **压印** | Type Slam | Stamp |
| 错印活字偶 | `INK_ROLLER` | 墨辊连拍 | **滚墨** | Ink Roller | Ink Roll |
| 错印活字偶 | `PROOF_PRESS` | 错版校对 | **校对** | Proof Press | Proofread |
| 越框肖像画 | `PALETTE_CLEAVE` | 调色刀横劈 | **调色刀** | Palette Cleave | Palette Knife |
| 越框肖像画 | `PIGMENT_DRIP` | 流彩双斩 | **甩颜料** | Pigment Drip | Splatter |
| 越框肖像画 | `CANVAS_WITHDRAW` | 敛影入画 | **躲进画里** | Canvas Withdraw | Duck Inside |
| 越框肖像画 | `UNBOUND_FRENZY` | 脱框狂挥 | **乱砍** | Unbound Frenzy | Thrash |
| 越框肖像画 | `FRAME_BREACH` | 破框挥刀 | **破框而出** | Frame Breach | Break Out |
| 静物陪框 | `GILDED_GLAZE` | 鎏金罩染 | **涂金** | Gilded Glaze | Gild |
| 静物陪框 | `ROTTEN_STILL_LIFE` | 腐果泼彩 | **扔烂果** | Rotten Still Life | Rotten Fruit |
| 静物陪框 | `VARNISH_COAT` | 上光护漆 | **刷漆** | Varnish Coat | Varnish |
| 黄金甲虫 | `DIG_PREP` | 刨土蓄势 | **刨土** | Scratch Burrow | Dig |
| 黄金甲虫 | `SHAKE_GOLD` | 抖落金粉 | **抖金粉** | Shed Gold Dust | Shake Gold |
| 黄金甲虫 | `BURROW_ESCAPE` | 钻地遁逃 | **钻洞逃跑** | Burrow Escape | Burrow Away |
