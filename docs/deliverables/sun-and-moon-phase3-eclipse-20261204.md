# 第三幕「征程」Boss《杰作 #A0002 日 · #A0003 月》与第三阶段《未竟之作 #A???? 明》全量交付

> **最近更新**：2026-12-08（**三阶段常驻出牌节奏 Buff 天文命名定稿 + 太阳图标 AI 精绘重出**（均跨回合累计、多人按玩家独立计数、仅抽无附着手牌）：① 月 **【潮汐锁定 / Tidal Lock】**（`ThingsLunarChillCadencePower`，保留原矢量图标）：每打 `3` 张牌随机**冻结（2）** 1 张手牌（保留 ≥1 张可打牌防死锁，剩余 `1` 时蓝字高亮）；② 日 **【太阳风暴 / Solar Storm】**（`ThingsSolarEmberCadencePower`，改由 `image-generator` / `gemini-3.1-flash-image` 实出原图归档至 `source_assets/powers/things_solar_ember_cadence_power_raw.jpg`，经边界泛洪 + `#48515C` 去白边抠底导出 `256×256` / `64×64`）：每打 `2` 张牌随机**着火（3）** 1 张手牌（剩余 `1` 时红字高亮）；③ 明（日食） **【日全食 / Total Eclipse】**（`ThingsSolunarCadencePower`）：双轨独立融合，每打 `2` 牌点燃 1 / 每打 `3` 牌冻结 1，第 `6` 牌同时触发点燃+冻结各 1 张不同手牌，经 `IThingsCustomBadgeTextPower` 显示双计数徽章 `{Ignite}/{Freeze}`（双临门 `1/1` 金字高亮）；④ `月霜` / `日灼` 批量附着上限同步下调至 `min(手牌数 - 3, 2)`；⑤ `v114.0` / `v111.1` 双版本零警告构建、双版本共享同 SHA256 PCK 与双版本回归全绿）  
> **适用目标**：`STS2_Things`（尖塔：琐事）第三幕「征程」Boss 遭遇战 `ThingsSunAndMoonBossEncounter`（`v114.0` + `v111.1` 双版本零警告同步支持）  
> **核心范围**：
> 1. **全量更名对齐序列编号体系**：**`杰作 #A0002 日`**（`Masterpiece #A0002: Sun`）、**`杰作 #A0003 月`**（`Masterpiece #A0003: Moon`）、**`未竟之作 #A???? 明`**（`Unfinished #A????: Solunar`，呼应「日 + 月 = 明」）；
> 2. **5 拍死亡收场动画「日月解离 · 归序黎明」（`4.2s` 主演出 + 澄明黎明尾韵）**：骤停颤裂 → 生光钻石环与白金闪光 + 黑月向左/炽日向右真实几何分离并重现 3D 银蓝环形山满月（中轴螺旋金银光学丝带 + 4 向衍射星芒 + 28 枚升腾双色星尘）→ 左银右金双星共悬与**左银蓝/右暖金双色海面波光倒影** → 温柔双双沉海 → 晴朗拂晓海天与列车恢复巡航（`0.95×`）；
> 3. **移除阶段 3 登场浮空弹窗，改为原生血条常驻 6.50s 名字循环（`NEclipseNameplateController`）**：严格限定 `ThingsEclipseCelestial`，复用 `NCreatureStateDisplay` 常驻顶部布局（不遮挡血条与能力图标），循环呈现 `未竟之作 #A???? 明`（`2.20s`）→ 零豆腐块乱码（`0.55s`）→ 物理滑裂为左暖金 `杰作 #A0002 日` · 右冷银 `杰作 #A0003 月`（`1.80s`，呼应汉字「明」）→ 滑拢乱码融合回 `明`（`0.75s`）→ 暖白余韵（`1.20s`）；死亡解离时自动切换为**冷银 `月` 向左、暖金 `日` 向右**随双星飘散淡出；保留阶段 1 月与阶段 2 日的一次性登场展牌；
> 2. **原版极简文风对齐**：全部能力、负面附着（`燃蚀` / `Smoldering`、`着火` / `Aflame`、`冻结` / `Frozen`）、招式名、遭遇战、战败文本与新增馆藏铭牌键（`bannerCode` / `bannerTitle`）全面对齐《杀戮尖塔 2》`v0.114.0` 原版文风；
> 3. **去卡通海浪与日食 4 处出戏环彻底清理**：删除 `tidal_wave_breaker.png`，改为纯光学涌浪、地平线海雾水汽与柔和甲板焦散；移除 `dr_halo`/`dr_shock`、`sflare_ring`/`hit_ring`、360° 统一粉红塑胶圈与天空 `ecl_ring` 阶跃峰；修复 `日冕燃蚀` 地板淡紫块斑与 `日冕蚀潮` 灰雾圆团；
> 4. **真实纸张燃蚀穿孔手牌特效（`燃蚀` / `Smoldering`）**：`1.5×` 超采样透明 `SubViewportContainer`（`570×750`）包裹 `NCard.Body`（零嵌套 `CanvasGroup` 冲突），在任意卡面位置烧出真实透明穿孔（`alpha = 0` 直透实机战场），回合末自原孔洞渐进燃尽化灰；
> 5. **本轮新增全部 S 级（#1–#4）+ A 级（#5–#6）电影级演出增强 + 日冕粒子色板同步**（**零新增 Harmony 补丁**）：
>    - **S-#1 列车变速与时间膨胀**（`_dynamicSpeedScale`）：月 `1.00×`（潮汐 `0.76×`）→ 拂晓 `0.62×` → 日 `1.18×`（极昼 `1.45×`）→ 预警 `0.28×` → 合朔近乎时停 **`0.08×`** → 全食 `0.36×`（钻石环 `0.18×` / 击败恢复 `0.95×`），与导出 `ScrollSpeed` 相乘保持 `ScrollSpeed = 0` 完整冻结；
>    - **S-#2 英雄环境光染色**（仅写 `NCreature.Visuals.Modulate`，脏值跳过、绝不污染血条/意图/能力，`OnCombatEnded` & `_ExitTree` 自动复位 `Colors.White`）；
>    - **S-#3 合朔镜头与电线杆避让**：合朔推近（`1.00 → 1.052`）/ 钻石环推近（`1.028`）、空闲自动剔除的径向暗角与白金曝光闪光（位于 `FrontWaveOverlay` `ZIndex = -5`，Boss HUD 与手牌之下、非频闪反色）、合朔前黄铜壁灯接触不良闪烁、安全 BGM 轻压（`-9 dB` 并在退场恢复原 dB）及实机电线杆避让 `x = 0.50`；
>    - **S-#4 燃蚀紧迫度动态联动**（接入 `NMeltingCardOverlay.RefreshUrgency`）：本地玩家 `0` 能量（`0.85`）、当前牌费不足（`0.72`）或光标悬停结束回合按钮（`1.00`）时，烧孔微扩、余烬跳动加快并升温告警；
>    - **A-#5 博物馆馆藏编号铭牌（`NSunAndMoonArchiveBanner`）与血条残影闪烁**：顶部无遮挡衬线展牌（`SourceHanSerifSC-Bold` / `spectral_bold`），Phase 3 执行 **`#A0002` + `#A0003` 向内滑入 → 暖金/冷银色差双影 + 纯 ASCII 编号坍缩 → 锁定 `#A???? / 未竟之作 · 曀`**；同时 `NSunAndMoonProxyVisuals` 仅对 `ThingsEclipseCelestial` 开启每 `4.6s` 一次、持续 `0.13s` 的 `???? → 0002 / 0003` 残影闪烁（月/日零 `_Process` 开销）；
>    - **A-#6 天体 ↔ 英雄 / 手牌空间因果 VFX（`NSunAndMoonCelestialVfx`）**：纯 `_Draw()` 加法混合零额外着色器与预分配零 GC 缓冲——7 套非品红光学枪束（含 `DiamondRingSlash` 自 **2 点钟钻光锚点** 直击英雄胸口 `-88px`）、**日食边缘火星飞入卡牌精确烧孔位置并引爆穿孔星芒**、**回合末 3 缕香槟金灰烬沿 S 曲线回流日冕触发 `PulseCoronaAbsorb()`**、以及**寒月冰封冰蓝霜风丝带**；
>    - **粒子色板同步**：`EclipseCoronaFade` 与 `EclipseCoronaParticles` 由旧版淡紫转为珍珠象牙白 → 暖香槟金 → 余烬琥珀 → 渐隐炭灰；
> 6. **全链路 GPU / CPU / 带宽性能优化（零画质损失）**：空闲全屏特效层 `Visible` 剔除、6 枚着色器统一分支/遮挡早退、窗罩 `27 → 5` tap 复用、`StringName` 静态缓存与 `DirtyShaderCache`、`1.5×` 离屏 `SubViewport` 减负 `44%`。

---

## 一、成品展示（实机 Godot 4.5.1 `gl_compatibility` 1080p 渲染）

### 1.0c 三阶段常驻出牌节奏 Buff（潮汐锁定 / 太阳风暴 / 日全食）与批量上限平衡（2026-12-08）

| 阶段 / Boss | 新增常驻 Buff | 触发规则（跨回合累计 · 多人独立计数） | 徽章显示与高亮 |
| --- | --- | --- | --- |
| **Phase 1 · 月** | **潮汐锁定 / Tidal Lock**（`ThingsLunarChillCadencePower`） | 每打 **3** 张牌，随机**冻结（2）** 1 张无附着手牌（至少保留 1 张可打牌防死锁） | `3 → 2 → 1 → 3`（`1` 时 `StsColors.blue`） |
| **Phase 2 · 日** | **太阳风暴 / Solar Storm**（`ThingsSolarEmberCadencePower`） | 每打 **2** 张牌，随机**着火（3）** 1 张无附着手牌 | `2 → 1 → 2`（`1` 时 `_debuffAmountLabelColor`） |
| **Phase 3 · 明** | **日全食 / Total Eclipse**（`ThingsSolunarCadencePower`） | **双轨独立融合**：每打 **2** 张牌随机**着火（3）** 1 张、每打 **3** 张牌随机**冻结（2）** 1 张（第 6 张同时触发点燃+冻结各 1 张不同手牌，绝不覆盖 `燃蚀`） | `2/3 → 1/2 → 2/1 → 1/3 → 2/2 → 1/1 → 2/3`（双临门 `1/1` `StsColors.gold`） |

- **招式平衡同步下调**：为避免常驻节奏与批量招式叠加过猛，`ThingsLunarFrostPower`（霜月）与 `ThingsSolarScorchPower`（灼锋）的回合初手牌附着由 `min(手牌数 - 2, 4)` 同步下调至 **`min(手牌数 - 3, 2)`**（`HandReserveCount = 3`、`MaxAfflictedCardsInHand = 2`）。
- **底层健壮性**：使用 `LocalContext.GetMe(combatState.Players)` 避免合成/图鉴场景异常；`FreezeCardNowAsync` / `IgniteCardNowAsync` 引入可选 `CardPlay? sourceCardPlay` 引用去重（`_justFrozenByPlay` / `_justIgnitedByPlay` + `_lastProcessedFirstPlay`），无论 `Hook.AfterCardPlayed` 正序或逆序执行均不自减且重抽零残留；`PlayIndex > 0`（回响/双发重复）不重复计数；`ThingsEclipseCelestial` 阵亡同步清理 `ThingsLunarFrostPower` 与 `ThingsSolarScorchPower`。
- **3 枚能力图标对照**（太阳「太阳风暴」由 `image-generator` / `gemini-3.1-flash-image` 实出并经无白边透明抠底，原图归档至 `source_assets/powers/things_solar_ember_cadence_power_raw.jpg`；月亮「潮汐锁定」与明「日全食」保留原平涂矢量版；统一 `#48515C–#4B535E` 贴纸外描边，`256×256` + `64×64` `_packed` + `power_atlas.sprites/*.tres`）：

![三阶段常驻节奏Buff图标与既有图标对照图](../previews/sun_and_moon_phase3/cadence_power_icons_sheet.png)

- **三阶段徽章 6 牌周期演示循环 GIF**（基于实机渲染背景与最终能力图标合成，23 优化帧 / `6.3s` / `2.09 MB`）：

![三阶段常驻节奏Buff徽章6牌周期循环演示](../previews/sun_and_moon_phase3/cadence_badge_cycle.gif)

- **2×2 解码复核条带**（初始 / 第 2 牌 / 第 5 牌双临门 `1/1` / 第 6 牌双触发）：

![三阶段常驻节奏Buff解码复核条带](../previews/sun_and_moon_phase3/cadence_badge_contact_sheet.png)

### 1.0b 阶段 1「月」击败立即月落 → 次回合召唤「日」2 拍转场（2026-12-06）

- **状态机与节奏改造**：取消旧版 4 拍（0 HP 悬停待机 `?` → 敌方回合月落 → 空出 1 个完整拂晓回合 → 再下回合升日），改为 **2 拍直转**（对齐阶段 2「日 → 明」与原版实验体）：
  1. **拍 1（第 N 回合击破月）**：`ThingsCelestialCyclePower.OnCreatureDeathAsync` 调用 `ThingsMoonCelestial.TriggerImmediateMoonSetAsync`——立即清除格挡、`TemporaryStrengthPower` 与其余能力（跳过 `ImpaledPower` 避免与同快照原生回收重复移除），触发 `BeginMoonSetToDawn(1.95f)`（`_targetDawnProgress = 0.68f`，入海后自动转 `DawnRest` 缓暖至 `0.86f`）、`MoonSetSfx` 与 `BossPhase.DawnHold` 音乐渐切；队列直接锁定 `DAWN_REST_MOVE`（`HiddenIntent`），并通过 `Sts2VersionSeam.HideDeadCreatureNodeAfterArrowVfx` 立即隐藏血条/意图/交互（若有活体愚者箭矢在途则待其 `TreeExited` 后隐藏节点）。期间 `HittableEnemies.Count == 0`，战斗由 `ThingsCelestialCyclePower.ShouldStopCombatFromEnding()` 保持开启。
  2. **拍 2（第 N 回合敌方阶段）**：单次 `DawnRestMove` 先清理多人阵亡愚者残留箭矢；若玩家在 `1.95s` 月落动画尚未播完时提前点下结束回合，自动调用 `NSunAndMoonBossBackground.AccelerateMoonSetToHorizon(1.05f)` 顺滑补完入海再衔接 `BeginSunRise(2.8f)`（连续继承 `_dawnProgress`，`Δ < 0.03` 无亮度跳变），召唤 `ThingsSunCelestial` 并移除沉睡月节点。玩家**第 `N+1` 回合直接迎战「日」**。
  3. **边界与兼容**：若月死于自身敌方回合（如荆棘/火焰屏障），`AdvanceDawnGlow` 亦不再硬切 `_moonRiseProgress = 0`；保留 `MoonSetMoveId`（图鉴隐藏）回退委托至 `DawnRestMove` 与 `IsMoonSetPending => false` 兼容属性；重复伤害与重复 `PerformMove()` 严格幂等。

- **实机循环转场动画**（48 帧 @ 12fps，`4.0s`，`854×480`，`7.31 MB`，`probe-v114.0.stderr.log = 0` 字节）：

![月击败立即沉落至次回合日出循环动画](../previews/sun_and_moon_phase3/moon_immediate_set_to_sunrise.gif)

- **6 帧解码条带复核**（帧 `0 / 12 / 20 / 26 / 35 / 47`）：

![月落至日出6帧解码复核条带](../previews/sun_and_moon_phase3/moon_transition_contact_sheet.png)

| 关键定格 | 实机截图 | 验收要点 |
| --- | --- | --- |
| **击败即刻沉落** | ![击败即刻沉落](../previews/sun_and_moon_phase3/moon_transition_01_immediate_set.png) | 满月直接沉入无接缝海面，天空转入紫玫预拂晓，无残留 0 HP 血条或 `?` 意图 |
| **拂晓空场海平线** | ![拂晓空场海平线](../previews/sun_and_moon_phase3/moon_transition_02_dawn_horizon.png) | 月完全入海后自动转入 `DawnRest`，金桃色扇形晨光缓暖至 `0.86`，英雄获得暖色环境边缘光 |
| **次回合巨日升起** | ![次回合巨日升起](../previews/sun_and_moon_phase3/moon_transition_03_next_turn_sun.png) | 下个敌方回合平滑日出（`_dawnProgress` 连续无跳变），玩家第 `N+1` 回合直接迎战 `杰作 #A0002 日` |

### 1.0a 最新精修：海面水体接缝根治、光学质感打磨与性能升级（2026-12-05）

- **根因排查与修复**：
  1. **长局梯形/水平块状切缝（`mobile` / `gl_compatibility` FP16 精度退化）**：原 `travel_offset` / `time_sec` 无界累积传入未标注 `highp` 的 `value_noise` 与 `hash21(p * vec2(127.1, 311.7))`，在 5–15 分钟三阶段战斗后 FP16 ULP 超过有限差分步长 `eps = 0.075` 且 `i * 311.7` 逼近/溢出 `65504`。现全面采用 `highp` 坐标/相位、`mod(..., 256.0)` / `mod(..., TAU_VAL)` 周期包裹与 Dave Hoskins 小常数周期哈希（最大中间值 `< 22,000`，即使 10 小时长局 `t = 36,000s` 亦零溢出、零漂移）。
  2. **单遍解析梯度 C2 五次 Hermite 旋转噪声（提质 + 降载 `-66.7%`）**：以单遍 `ocean_height_and_grad` 替代 3 次有限差分 `ocean_height` 采样，升级为二阶导数连续的五次 Hermite（`6t⁵-15t⁴+10t³`），3 层各向异性波纹（宽长比约 `1:2.3`）分别离轴旋转 `+19° / -27° / +37°`（第 1 层零额外采样域扭曲第 2 层并带精确雅可比梯度），彻底消除轴对齐水平/放射状网格折痕与椭圆波块；每像素海面噪声哈希由 **`36 → 12`（`-66.7%`）**、三角函数约降 **`58%`**，并以 `sqrt` / 平方乘替代 Fresnel、`sea_t` 与闪烁 `pow()`，泡沫与海雾由 `fbm3` 精简为旋转 `fbm2`。
  3. **日食底缘细缝消除**：同步 `sun_and_moon_celestial_orb.gdshader` `wave_line` 与 `sun_and_moon_sea_backdrop.gdshader` `split_y` 为完全一致的双谐波公式（`24.0` + `13.5`），并在日食正下方叠加柔暗暮影海雾与左右日冕根部珍珠金水际吻光。
  4. **全量裁切边界羽化与质感升级**：对 6 处 `sea_t` 条件分支（月/日水下预亮、预警冷蓝暗涌原 `0.72` 16.5% 跳变、日食微光原 `0.52` 硬切、月/日水际项圈）统一在剔除阈值前 `smoothstep` 衰减至 `0`；`ocean_glint_layer` 增加斜切与真实波高 `y` 扭曲消除水平星点条纹；日食海面抬升深蓝靛波谷并加入暮紫玫瑰中调过渡与高架石栏柔和接触阴影。
  5. **潮汐甲板焦散同步加固**：`sun_and_moon_tidal_wave.gdshader` 同步升级 `highp` 周期五次 C2 噪声。

- **修改前后 5 场景近景对比（含实机截图 vs 10 小时 Vulkan Forward Mobile 压测）**：

![水体修改前后对比图](../previews/sun_and_moon_phase3/water_before_after_comparison.png)

- **全食海面动态波光近景循环 GIF**（78 帧 @ 14fps，4.72 MB）：

![全食海面动态波光循环动画](../previews/sun_and_moon_phase3/water_eclipse_motion.gif)

- **双渲染后端（`Vulkan 1.4.341 Forward Mobile` / `OpenGL 3.3.0 Compatibility`）长局 10h 精度压测合图**：

![海面长局精度压测合图](../previews/sun_and_moon_phase3/water_longrun_precision_sheet.png)

### 1.0 5 拍死亡收场「日月解离 · 归序黎明」与原生血条名牌 6.50s 循环

#### 实机循环动画（均经 FFmpeg 解码抽帧条带目视复核）

- **5 拍死亡收场动画「日月解离 · 归序黎明」**（76 帧 @ 16fps，4.75s，11.22 MB）：

![5拍死亡收场动画：日月解离·归序黎明](../previews/sun_and_moon_phase3/eclipse_death_finale.gif)

- **原生血条常驻名牌 6.50s 无缝循环**（`明 → 乱码 → 日 · 月 → 融合 → 明`｜78 帧 @ 12fps，6.50s，6.68 MB）：

![原生血条名牌6.50s循环动画](../previews/sun_and_moon_phase3/eclipse_nameplate_cycle.gif)

- **1:1 近景 2×2 名牌循环细节合图**（`HoldMing` / `GlitchOut` / `SplitHold` / `GlitchMerge`）：

![原生血条名牌2x2近景合图](../previews/sun_and_moon_phase3/eclipse_nameplate_cycle_sheet.png)

#### 5 拍死亡收场 1080p 定格逐拍验收

| 节拍 | 实机定格 | 光学、VFX 与名牌验收 |
| --- | --- | --- |
| **拍 1 · 失衡骤停（`0.00–0.55s`）** | ![死亡拍1骤停颤裂](../previews/sun_and_moon_phase3/eclipse_death_01_shudder.png) | 列车急刹 `0.04×`、BGM 轻压、推镜 `1.046×`；黑月高频随机方向颤动漏出贝利珠裂光，血条名牌同步高频乱码抖动 |
| **拍 2 · 日月撕裂（`0.55–1.65s`）** | ![死亡拍2日月撕裂](../previews/sun_and_moon_phase3/eclipse_death_02_unbinding.png) | 白金裂解曝光闪光后黑月向左、炽日向右真实几何分离；3 道金银交织螺旋光学丝带 + 中轴 4 向衍射星芒（显式双三角形 0 报错）；名牌同步切换**冷银 `杰作 #A0003 月` 随左月、暖金 `杰作 #A0002 日` 随右日**飘散淡出 |
| **拍 3 · 双星共悬（`1.65–2.30s`）** | ![死亡拍3双星共悬](../previews/sun_and_moon_phase3/eclipse_death_03_twin_stars.png) | 3D 银蓝环形山满月（左）与炽金太阳（右）短暂对称相望；`sun_and_moon_sea_backdrop.gdshader` 呈现**左银蓝 / 右暖金双色天空光晕与双色海面波光倒影**，28 枚金银星尘缓缓升腾 |
| **拍 4 · 温柔归海（`2.30–3.82s`）** | ![死亡拍4温柔归海](../previews/sun_and_moon_phase3/eclipse_death_04_sinking.png) | 银月与金日同步缓缓沉入海平线，左月冰青水际弯月面与右日熔金水下余晖自然衔接，零黑烟与廉价圆环 |
| **拍 5 · 澄明黎明（`3.82s+` 持续至领奖）** | ![死亡拍5澄明黎明](../previews/sun_and_moon_phase3/eclipse_death_05_dawn_aftermath.png) | 晴朗金蓝晨空与扇形黎明丁达尔光束，壁灯温和熄暗，镜头退回 `1.00×`、英雄恢复自然白光，列车恢复 `0.95×` 巡航 |

### 1.1 S / A 级演出增强验收

| 演出模块 | 实机定格 | 构图、字形与锚点验收 |
| --- | --- | --- |
| **A-#5 馆藏铭牌 · 编号坍缩瞬间** | ![馆藏铭牌故障融合](../previews/sun_and_moon_phase3/eclipse_banner_fusion.png) | `#A0002`（暖金）与 `#A0003`（冷银）向中轴对撞，经柔化色差双影与纯 ASCII 故障序列（`#A?002`/`#A0?03`/`#A?0?3`）坍缩，杜绝任何缺字方块；合朔推近（`1.036×`）+ 径向暗角（`0.54`）同步包裹画面 |
| **A-#5 馆藏铭牌 · 锁定 `未竟之作 · 曀`** | ![馆藏铭牌锁定曀](../previews/sun_and_moon_phase3/eclipse_banner_resolved.png) | **`U+66C0「曀」` 在 `SourceHanSerifSC-Bold` 中锐利清晰、零豆腐块**；`#A????` 宽字距编号 + 渐细香槟金分割线与菱形芯自然嵌入纯黑日食暗盘内部，与顶部 HUD 及下方 `1408/1408` Boss 血条零重叠 |
| **A-#6 `DiamondRingSlash` 白金光枪** | ![钻石环白金光枪](../previews/sun_and_moon_phase3/eclipse_beam_diamond_slash.png) | **4 道锐利白金钻石光枪（`WidthScale = 0.94×`）像素级精准源自 2 点钟钻光锚点**，呈扇形直击 4 名铁甲战士胸口（`-88px`）并爆发 4 向衍射星芒；英雄同步获得 `(1.12, 1.08, 0.98)` 暖白闪光提亮，`1408/1408` 血条清晰可读 |
| **A-#6 手牌火星穿孔 & 灰烬回流闭环** | ![手牌火星穿孔与灰烬回流](../previews/sun_and_moon_phase3/melting_spark_and_ash.png) | **左《痛击》**：日食日冕抛出的炽橙火星弧线正中真实透明烧孔中心并引爆 5 针穿孔星芒；**右《防御》**：燃尽仅余锯齿火边残角（透出后方铁甲战士），**3 缕香槟金灰烬沿交错 S 曲线升空回流日食本体** |

### 1.2 月阶段去卡通海浪 & 英雄冷银月光染色验收

| 实机定格 | 光学与染色验收 |
| --- | --- |
| ![月相潮汐涌动无卡通浪](../previews/sun_and_moon_phase3/moon_tidal_surge_clean.png) | **彻底删除 `tidal_wave_breaker.png`**：银蓝光学涌浪 + 地平线微光海雾 + 柔和半透明甲板焦散；4 名角色 `Visuals.Modulate` 自动沐浴冷银月光 `(0.86, 0.91, 1.00)`，同时 `80/80` / `1232/1232` 血条保持纯正高对比原色 |

### 1.3 两拍日食合朔融合演变（含镜头推近、暗角、白金闪光与环境光过渡）

| 阶段节拍 | 实机定格 | 光学与舞台表现 |
| --- | --- | --- |
| **节拍 1：炽日余晖（`SunDying`）** | ![日食预警](../previews/sun_and_moon_phase3/eclipse_01_warning.png) | `杰作 #A0002 日` 归零不死，列车减速至 `0.28×`，天顶转紫黯、暗角轻起（`0.22`），海面下暗涌冷银蓝月晕，英雄由暖金日照过渡向暮紫预警色 |
| **节拍 2a：合朔偏食（`EclipseConverging` 62%）** | ![日食偏食合朔](../previews/sun_and_moon_phase3/eclipse_02_partial_merge.png) | 列车渐降至近乎时停 **`0.08×`**，镜头缓推（`1.044×`）；外月晕柔和淡出（`overlap ∈ [0.45, 0.90]`），**3D 银蓝环形山月面保持清晰可辨**地自海面**前方**升起遮挡下沉日轮，仅上缘迎日侧渐起柔和背光暮影与暖金日缘微光 |
| **节拍 2b：贝利珠与钻石环（91% 重合）** | ![日食钻石环瞬间](../previews/sun_and_moon_phase3/eclipse_03_diamond_ring.png) | 穿过 `0.90` 自动触发柔和平滑白金曝光闪光（非频闪反色）与 2 点钟锋利衍射星芒，午间暮空浮现针尖群星 |
| **阶段 3 常态：全食四人群像（`Eclipse`）** | ![全食常态 4P](../previews/sun_and_moon_phase3/eclipse_04_totality_4p.png) | **零出戏环 + 深度接地**：纯黑月面直切丝绸珍珠白内日冕与珍珠金日冕粒子；4 名角色染上深靛银全食环境光 `(0.76, 0.75, 0.87)` 真正融入暗化车厢，不再像白昼贴纸；左侧重燃黄铜壁灯 |
| **受击偏离回正（`PlayEclipseHurt`）** | ![受击月球偏离回正](../previews/sun_and_moon_phase3/eclipse_hurt_recoil.png) | **纯黑月盘零紫色受击圈 + 真实露日新月**：受击时仅月球沿随机 360° 等距方向受冲偏离并经阻尼弹簧顺滑回正；日轮保持锚定，在偏离对侧瞬间露出炽白金日冕新月与定向贝利珠衍射星芒 |

### 1.4 《未竟之作 #A???? 曀》招牌招式与分层验收

| 招式 | 实机定格 | 视觉与层级验证 |
| --- | --- | --- |
| **【日冕燃蚀 / Coronal Sear】** | ![日冕燃蚀](../previews/sun_and_moon_phase3/eclipse_05_coronal_melt.png) | 炽红金余烬日冕湍流 + 透视拉伸暖金微光热波（彻底消除旧版地板淡紫块斑），次回合扩增【燃蚀】手牌（`A0` 2 张 / `A4+` 3 张） |
| **【日冕蚀潮 / Coronal Surge】** | ![日冕蚀潮](../previews/sun_and_moon_phase3/eclipse_06_coronal_maelstrom.png) | 黑曜香槟翻涌海面 + 柔和香槟银甲板焦散 + 暮蓝暖金日冕光枪同屏驱动；前景层 `ZIndex = -5` 严格位于玩家脚前且**绝不遮挡 Boss 血条与意图（`0`）** |
| **【钻石环蚀 / Diamond Ring】** | ![钻石环蚀](../previews/sun_and_moon_phase3/eclipse_07_diamond_ring_strike.png) | 2 点钟局部炽白钻石耀斑、针细 4 向光学衍射星芒、柔和白金爆闪、微幅推镜（`1.028×`）与列车刹缓（`0.18×`）；实机打击帧同步叠加 `DiamondRingSlash` 四道白金光枪 |

### 1.5 【燃蚀 / Smoldering】真实纸张烧孔预警与燃尽消散 + 专属图鉴展示器

| 实机展示 | 说明 |
| --- | --- |
| ![燃蚀警戒穿孔](../previews/sun_and_moon_phase3/melting_card_warning.png) | **左：普通《打击》｜中/右：燃蚀中《痛击》《防御》** —— 任意位置真实透明纸洞（`alpha = 0` 直透背后日食与角色），具备银灰卷曲纸灰边、哑光黑炭圈、烤焦热晕与间歇性游走阴燃火线；`0` 能量 / 费不足 / 悬停结束回合时自动升温微扩 |
| ![燃蚀渐进燃尽](../previews/sun_and_moon_phase3/melting_card_dissolve.png) | **回合末未打出触发 `melt_away`**：自原烧孔向外加速撕裂整张卡牌并 100% 燃尽消耗（零残影、零黑边），同时发射 3 缕香槟金灰烬回流日食本体 |
| ![专属图鉴日食视图](../previews/sun_and_moon_phase3/bestiary_eclipse.png) | **`NBestiaryLayoutSunAndMoon`**：严格保持 `32:15`（`2048×960`）纵横比，正圆纯黑日食直切珍珠白丝绸内日冕（无 360° 粉红圈），支持三形态招式交互预览 |

---

## 二、实机动画渲染（三段 GIF 循环演示）

> 以下三段 GIF 均由 Godot 4.5.1 `gl_compatibility` 实时逐帧渲染后经 FFmpeg 自适应调色板（`bayer:bayer_scale=3:diff_mode=rectangle`）封装，并已逐条生成解码抽帧条带完成目视复核，无色偏、无撕裂、无缺字。

### 2.1 S / A 级演出增强专场（馆藏铭牌坍缩 → 钻石环白金光枪 → 火星穿孔与灰烬回流｜65 帧 @ 18fps，3.6s，7.22 MB）

![S/A 演出增强专场循环动画](../previews/sun_and_moon_phase3/eclipse_cinematic_fx.gif)

### 2.2 日落微降 → 银月合朔（推镜/暗角/闪光/延迟转黑）→ 《明》全招式连播（135 帧 @ 15fps，9.0s，20.76 MB）

![日食融合与全招式实机循环动画](../previews/sun_and_moon_phase3/eclipse_convergence_and_moves.gif)

### 2.3 【燃蚀】纸面穿孔点火 → 阴燃警戒 → 回合末渐进烧尽化灰（60 帧 @ 20fps，3.0s，0.57 MB）

![手牌燃蚀穿孔与燃尽化灰实机循环动画](../previews/sun_and_moon_phase3/melting_card_vfx.gif)

---

## 三、S / A 级演出增强工程清单（零新增 Harmony 补丁）

| 编号 | 增强项 | 改动 / 新增文件 | 核心实现与安全约束 |
| --- | --- | --- | --- |
| **S-#1** | 列车变速、时间膨胀与角色同步震动 | `Visuals/NSunAndMoonBossBackground.cs` | `_dynamicSpeedScale` 平滑追随相位目标（月 `1.00` / 潮汐 `0.76` / 沉月 `0.78` / 拂晓 `0.62` / 升日 `0.95` / 日 `1.18` / 极昼 `1.45` / 预警 `0.28` / 合朔 `0.28→0.08` / 全食 `0.36` / 钻石环 `0.18` / 击败恢复 `0.95`），与 `ScrollSpeed` 相乘保持 `0` 速冻结；**`AllyContainer`（全员、宠物/奥斯提与血条）与 `CarriageMotionRoot` 冲击震动（`_cameraShakeIntensity`）、铁轨接缝微颠、微小倾角地毯位移及推镜地板下移（`zoomFloorDeltaY`）像素级刚性同步（实测滑步 `< 0.05px`），退场自动复位** |
| **S-#2** | 英雄大气环境染色 | `Visuals/NSunAndMoonBossBackground.cs` | 按月银 → 霜青 → 血红 → 拂晓 → 暖金 → 极昼 → 暮紫预警 → 全食深靛银 → 钻石环暖白闪光顺序插值；**仅写入 `NCreature.Visuals.Modulate`**，脏值跳过零稳态 interop；`GetCachedAllyContainer` 兼容实机 `%AllyContainer` 与离屏 `SubViewport`；`OnCombatEnded` / `_ExitTree` 复位 `Colors.White` |
| **S-#3** | 合朔镜头演出与杆避让 | `Visuals/NSunAndMoonBossBackground.cs` | 推镜（合朔 `1.052×` / 钻石环 `1.028×`，UI 保持未缩放）、空闲自动 `Visible = false` 的 `CinematicVignetteOverlay` 与 `CinematicFlashOverlay`（挂载 `FrontWaveOverlay` `ZIndex = -5`）、合朔前壁灯多正弦闪烁、`TriggerConvergenceAudioDuck`（`-9 dB` 优先 `BGM → Music → Master`，退场恢复原 dB）、实机电线杆自动避开 `x = 0.50 ± 0.20` |
| **S-#4** | 燃蚀紧迫度动态联动 | `Visuals/NMeltingCardOverlay.cs`<br>`Powers/ThingsSyzygyCoronaPower.cs` | `_Process` 与 `RefreshUrgency` 联动本地玩家能量（`Energy <= 0` → `0.85`、当前牌费不足 → `0.72`）及 `NCombatRoom.Instance.Ui.EndTurnButton` 矩形悬停（`1.00`），驱动烧孔半径微扩（`0.062..0.118`）、呼吸/闪烁频率提速与余烬升温（上限 `1.38`） |
| **A-#5** | 馆藏编号铭牌 & 血条残影 | **新** `Visuals/NSunAndMoonArchiveBanner.cs`<br>`Visuals/NSunAndMoonProxyVisuals.cs`<br>`localization/{zhs,eng}/monsters.json` | 顶部 `ZIndex = 18` 非阻塞展牌（月/日 `1.85s`，日食融合 `2.55s` 含 `#A0002 + #A0003` 滑入、柔化色差双影、纯 ASCII 坍缩、香槟金浮烬）；`NSunAndMoonProxyVisuals` 仅对 `ThingsEclipseCelestial` 开启 `_Process`，每 `4.6s` 在 `%NameplateLabel` 闪现 `0.13s` 的 `0002` / `0003` 残影并在 `_ExitTree` 复原 |
| **A-#6** | 天体 ↔ 英雄/手牌空间 VFX | **新** `Visuals/NSunAndMoonCelestialVfx.cs`<br>`Monsters/Things{Moon,Sun,Eclipse}Celestial.cs`<br>`Powers/Things{SyzygyCorona,LunarFrost}Power.cs` | 纯 `_Draw()` 共享 `BlendModeEnum.Add` 材质 + 预分配数组零 GC：7 套光学光束（胸口 `-88px` 命中，`DiamondRingSlash` 源自 `GetDiamondRingGlobalPosition()`）、火星弧线追踪 `GetBurnHoleGlobalPosition(card)`、3 缕灰烬回流触发 `PulseCoronaAbsorb()`、寒月冰蓝霜风丝带 |
| **受击击退** | 月球受击随机偏离回正 | `Visuals/NSunAndMoonBossBackground.cs`<br>`Monsters/Things{Moon,Eclipse}Celestial.cs` | 阶段 1 `PlayMoonHurt` 与阶段 3 `PlayEclipseHurt` 受扣血触发（伤害开方缩放 `0.80..1.35`）；本地视觉 SplitMix32（绝不触碰 `RunState.Rng` 与 `Random.Shared`）360° 等距方向冲量（连击自动偏转 `75°..285°`）+ 子步阻尼弹簧（`k = 78`, `c = 14.5`, 静止归零零空闲上传）；日食期仅移月球不移日轮、关闭黑月紫色受击波纹仅点亮露出日冕新月 |
| **色板同步** | 日冕粒子去紫 | `scenes/backgrounds/.../things_sun_and_moon_boss_encounter_background.tscn` | `EclipseCoronaFade` 与 `EclipseCoronaParticles` 统一为珍珠象牙白 → 香槟金 → 余烬琥珀 → 炭灰（保持 0 条静态 `z_index`） |

---

## 四、更名、原版文风、三阶段数值与性能优化摘要

### 4.1 更名与本地化对照（含新增馆藏铭牌键）

| 条目 | 中文（`zhs`） | 英文（`eng`） |
| --- | --- | --- |
| 遭遇战标题 | **`杰作 #A0002 日 · #A0003 月`** | **`Masterpieces #A0002 & #A0003`** |
| Phase 1（`ThingsMoonCelestial`） | **`杰作 #A0003 月`**（展牌：`#A0003` / `杰作 · 月`） | **`Masterpiece #A0003: Moon`**（`#A0003` / `Masterpiece · Moon`） |
| Phase 2（`ThingsSunCelestial`） | **`杰作 #A0002 日`**（展牌：`#A0002` / `杰作 · 日`） | **`Masterpiece #A0002: Sun`**（`#A0002` / `Masterpiece · Sun`） |
| Phase 3（`ThingsEclipseCelestial`） | **`未竟之作 #A???? 曀`**（展牌：`#A????` / `未竟之作 · 曀`） | **`Unfinished #A????: Eclipse`**（`#A????` / `Unfinished · Eclipse`） |
| 负面附着（`ThingsMelting`） | **`燃蚀`**（牌面追加：`回合结束时燃尽消耗。`） | **`Smoldering`**（`Burns and Exhausts at end of turn.`） |
| 负面附着（`ThingsAflame` / `ThingsFrozen`） | **`着火`** / **`冻结`** | **`Aflame`** / **`Frozen`** |

### 4.2 三阶段全局血量与《曀》确定性循环

| 阶段 | 名称 / 类 | `A0` 血量 | `A8+` 血量 | Dread 额外血量 | 阶段切换节拍 |
| --- | --- | ---: | ---: | ---: | --- |
| **Phase 1** | `杰作 #A0003 月`（`ThingsMoonCelestial`） | `160` | `172` | `+10`（`182`） | **2 拍立即月落**：归零即沉海入拂晓（`DAWN_REST_MOVE` 隐藏意图）→ 下个敌方回合顺滑升日 |
| **Phase 2** | `杰作 #A0002 日`（`ThingsSunCelestial`） | `190` | `204` | `+12`（`216`） | **2 拍紧迫融合**：`炽日余晖`（`?` 预警）→ `合朔`（`3.6s` 日降月升 + BGM 轻压 + 白金闪光） |
| **Phase 3** | `未竟之作 #A???? 明`（`ThingsEclipseCelestial`） | `210` | `224` | `+13`（`237`） | 击败触发 5 拍「日月解离 · 归序黎明」收场动画，释放 `ThingsCelestialCyclePower` 终局锁 |
| **总计** | 3 阶段 Boss | **`560`** | **`600`** | **`+35`**（合计 **`635`**） | 原生多人倍率与配置缩放（与 `v3.0.2` 现行 `HEAD` 一致） |

- **专属状态牌（`1` 费、消耗、`TokenCardPool`）**：
  - **【潮汐浸没 / Tidal Drench】**：打出时随机使 `1` 张手牌陷入**冻结（`2`）**（不计自身，与待机【寒月冰封】安全共存）；回合末留在手牌获得 `1` 层**脆弱**并消耗。
  - **【日晒灼雾 / Sunstroke】**：打出时随机使 `1` 张手牌陷入**着火**（`3` 牌倒计时后消耗，不计自身且末跳不秒烧新牌）；回合末留在手牌受到 `5` 点伤害并消耗。
- **固有被动【合朔蚀冠 / Syzygy Corona】**（初始 `1` 层、上限 `3` 层，每层令【钻石环蚀】每段 `+5`）：每回合抽牌后预警 `1` 张手牌（`日冕燃蚀` 强化后 `A0: 2` / `A4+: 3`），打出或离手立即熄灭清除；回合末未打出经原生 `Hook.BeforeFlush` 燃尽消耗，每张叠加 `+1` 层【合朔蚀冠】与 `+8`（`A8+: +10`）无加成格挡。
- **确定性 4 回合循环**（T1 后在 T2→T3→T4 循环）：
  - **T1【蚀暗初临】**：`18`（`A4+: 21`，Dread `+2`）+ `1` 虚弱 + `1` 易伤 + `1` 潮汐浸没 + `1` 日晒灼雾 + 蚀冠 `+1`。
  - **T2【日冕燃蚀】**：`26`（`A8+: 30`，Dread `+4`）格挡 + `1`（`A4+: 2`）力量 + 次回合额外【燃蚀】`1`（`A4+: 2`）张。
  - **T3【日冕蚀潮】**：固定 15 段，基础 `2 × 15`（紧随 T2 `+1`/`+2` 力量后首次实打 **`3 × 15 = 45`** `A0` / **`4 × 15 = 60`** `A4+`；打击节奏 `0.095s`/段、每 `4` 段播一次音效）+ `1` 潮汐浸没 + `1` 日晒灼雾 + 蚀冠 `+1`。（注：Phase 1 月【潮汐涌动】同步为固定 **`2 × 10 = 20`**，吃寒月固定 `+1` 力量后 T6 为全难度 `3 × 10 = 30`。）
  - **T4【钻石环蚀】**：`(12 + 5 × 层数) × 2`（`A4+: (13 + 5 × 层数) × 2`，Dread `+1`/段）+ 重置蚀冠回 `1` 层。

### 4.3 全链路 GPU / CPU / 带宽性能优化保留项

- **空闲全屏层剔除**：`TidalWaveRear` / `TidalWaveFront` / `SolarFlareFront` + 新增 `CinematicVignetteOverlay` / `CinematicFlashOverlay` 空闲时均 `Visible = false` 并跳过上传。
- **着色器分支早退与采样降载**：天体黑月遮挡早退、海面地平线早退、车厢窗罩 `27 → 5` tap 复用（`-81%`）、潮汐 Voronoi 条件执行、纸张燃蚀包围域早退（跳过 `~75–80%` 像素噪声）。
- **离屏与 C# 减负**：`NMeltingCardOverlay` 采用 `CardOriginPivot` `1.5×`（`570×750`）透明 `SubViewport`（填充率与快照回读 `-44%`，零 `SubViewport.CanvasTransform` 报错）；静态 `StringName` + `DirtyShaderCache`；`NSunAndMoonProxyVisuals` 月/日关闭 `_Process`；`NSunAndMoonCelestialVfx` 预分配顶点/颜色缓冲零 GC。

---

## 五、衍生物图标与纸张燃蚀 1:1 细节合图

![能力图标与纸张燃蚀近景细节合图](../previews/sun_and_moon_phase3/phase3_derivatives_sheet.png)

---

## 六、双版本构建与实机验证记录

> 注：未覆盖安装到 Steam `mods/` 目录，也未修改模组版本号。

| 验证项 | 目标版本 | 结果 | 关键摘要 |
| --- | --- | --- | --- |
| **源码审计 + FMOD 审计** | 公共 | **PASS** | `verify_project.py` + `verify_fmod.py` 0 错误（含 `intentgraph.json` 398 键与 `powers.json` 441 键双语契约） |
| **主程序集 + BaseLib 桥编译** | `v114.0` | **PASS** | `0 警告 / 0 错误`（`STS2_Things.dll` `7,436,288` bytes，SHA256 `D70DF9CED0FEC254142A4A9516DD735D46C3EDFF9DCEBFDFBBCFC47117B1D638`） |
| **PCK 资产包** | `v114.0` | **PASS** | `STS2_Things.pck` `669,452,796` bytes，SHA256 `A30206C36DA63663CB3881E34A0EE06CB2CC9EECB35FD1A8EA491E0E06873023`（全量重导，已含新版 AI「太阳风暴」`ctex`/`import`、3 份 `power_atlas.sprites/*.tres` 及更新后的双语「潮汐锁定 / 太阳风暴 / 日全食」文案；`PCK runtime asset contract: PASS`） |
| **SavedProperty 缓存 + Harmony 探针** | `v114.0` | **PASS** | `47` 类型契约通过，`Harmony target probe: PASS (3.0.4.0)` |
| **主程序集 + BaseLib 桥 + Harmony 探针** | `v111.1` | **PASS** | `0 警告 / 0 错误`（`STS2_Things.dll` `7,388,160` bytes，SHA256 `D666F71B15209B8BE237FAF0D5D0299EAD93CD1090C999CE3C562F020B6BE713`；共享同字节同 SHA256 `STS2_Things.pck`），`47` 类型缓存与 `Harmony target probe: PASS (3.0.4.0)` |
| **日月 Boss 原生动作回归探针（双版本）** | `v114.0` & `v111.1` | **PASS** | `scripts/test-sun-and-moon.ps1` 双版本全绿：覆盖 `潮汐锁定`/`太阳风暴`/`日全食` 中英文名称、跨回合累计、第 6 牌双触发不同牌、正逆序 Hook 防自减与重抽零残留、`PlayIndex>0` 防重计、防死锁、4P 多人独立计数、阵亡清理、下调上限 `min(hand - 3, 2)`、2 拍立即月落与 PCK 图标加载校验 |
| **实机渲染 + 图标/徽章视觉复核** | `v114.0` | **PASS** | 2026-12-08 AI 实出「太阳风暴」图标完成零白边透明抠底（半透明外缘均亮 `70.8`），与保留版「潮汐锁定」「日全食」共同通过 `256/64/32px` 深浅底色对照及更新版 `cadence_badge_cycle.gif` 解码条带目视复核 |
