# 第三幕「征程」Boss《杰作 #A0002 日 · #A0003 月》与第三阶段《未竟之作 #A???? 曀》全量精修与 S/A 演出增强交付

> **交付日期**：2026-12-04  
> **适用目标**：`STS2_Things`（尖塔：琐事）第三幕「征程」Boss 遭遇战 `ThingsSunAndMoonBossEncounter`（`v114.0` + `v111.1` 双版本零警告同步支持）  
> **核心范围**：
> 1. **全量更名对齐序列编号体系**：**`杰作 #A0002 日`**（`Masterpiece #A0002: Sun`）、**`杰作 #A0003 月`**（`Masterpiece #A0003: Moon`）、**`未竟之作 #A???? 曀`**（`Unfinished #A????: Eclipse`，`U+66C0`）；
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

### 1.1 本轮新增 S / A 级演出增强专场验收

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

### 2.2 日落微降 → 银月合朔（推镜/暗角/闪光/铭牌/延迟转黑）→ 《曀》全招式连播（135 帧 @ 15fps，9.0s，14.10 MB）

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
| **Phase 1** | `杰作 #A0003 月`（`ThingsMoonCelestial`） | `280` | `305` | `+20` | 4 拍完整休整（`残月西沉` → `拂晓` 升日） |
| **Phase 2** | `杰作 #A0002 日`（`ThingsSunCelestial`） | `300` | `325` | `+25` | **2 拍紧迫融合**：`炽日余晖`（`?` 预警）→ `合朔`（`3.6s` 日降月升 + BGM 轻压 + 白金闪光 + 展牌坍缩） |
| **Phase 3** | `未竟之作 #A???? 曀`（`ThingsEclipseCelestial`） | `320` | `350` | `+30` | 击败即彻底结束战斗，释放 `ThingsCelestialCyclePower` 终局锁 |
| **总计** | 3 阶段 Boss | **`900`** | **`980`** | **`+75`**（合计 `1055`） | 原生多人倍率与配置缩放 |

- **固有被动【合朔蚀冠 / Syzygy Corona】**（初始 `1` 层、上限 `3` 层，每层令【钻石环蚀】每段 `+5`）：每回合抽牌后预警 `1` 张手牌（`日冕燃蚀` 强化后 `A0: 2` / `A4+: 3`），打出或离手立即熄灭清除；回合末未打出经原生 `Hook.BeforeFlush` 燃尽消耗，每张叠加 `+1` 层【合朔蚀冠】与 `+8`（`A8+: +10`）无加成格挡。
- **确定性 4 回合循环**（T1 后在 T2→T3→T4 循环）：
  - **T1【蚀暗初临】**：`18`（`A4+: 21`，Dread `+2`）+ `1` 虚弱 + `1` 易伤 + `1` 潮汐浸没 + `1` 日晒灼雾 + 蚀冠 `+1`。
  - **T2【日冕燃蚀】**：`26`（`A8+: 30`，Dread `+4`）格挡 + `1`（`A4+: 2`）力量 + 次回合额外【燃蚀】`1`（`A4+: 2`）张。
  - **T3【日冕蚀潮】**：`3 × 6`（`A4+: 3 × 7`，Dread `+1` 段）+ `1` 潮汐浸没 + `1` 日晒灼雾 + 蚀冠 `+1`。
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
| **源码审计 + FMOD 审计** | 公共 | **PASS** | `verify_project.py` + `verify_fmod.py` 0 错误（含背景 `.tscn` 0 静态 `z_index` 检查） |
| **主程序集 + BaseLib 桥编译** | `v114.0` | **PASS** | `0 警告 / 0 错误`（`STS2_Things.dll` `6,048,256` bytes，SHA256 `FE2D278DCD4DF08FD06B57C74F1664734DD304BBB5007A7A182C4B72EED00B32`） |
| **PCK 资产包** | `v114.0` | **PASS** | `STS2_Things.pck` `792,334,848` bytes，SHA256 `B33B623E46CCAEB03EEA1B028DCEC16FFA686CE63BE7807F8B396CB949370E43`（含最新 `sun_and_moon_celestial_orb.gdshader` 延迟月面转黑曲线、`.tscn` 粒子色板与中英展牌键） |
| **SavedProperty 缓存 + Harmony 探针** | `v114.0` | **PASS** | `47` 类型契约通过，`Harmony target probe: PASS (2.0.13.0)`（**0 新增 Harmony 补丁**） |
| **主程序集 + BaseLib 桥 + Harmony 探针** | `v111.1` | **PASS** | `0 警告 / 0 错误`（`STS2_Things.dll` `6,001,152` bytes，SHA256 `451E237C68BA00AC03C9ADED1CAC1B1C32F547CB43D22613CE5B61067B41F814`；共享 `STS2_Things.pck` `792,334,848` bytes，SHA256 `B33B623E46CCAEB03EEA1B028DCEC16FFA686CE63BE7807F8B396CB949370E43`），`47` 类型缓存与 `Harmony target probe: PASS (2.0.13.0)` |
| **三阶段战斗行动与本地化回归探针** | `v114.0` | **PASS** | `scripts/test-sun-and-moon.ps1` 全绿（月→拂晓→日→2 拍合朔→曀、燃蚀预警/抢救/消耗充能、Dread 领主、`TokenCardPool`、4P A9 及中英文 6 项 `bannerCode`/`bannerTitle` 含 `U+66C0`「曀」） |
| **实机渲染 + 动力学/震动/染色/锚点断言 + 图鉴路由** | `v114.0` | **PASS** | `scripts/test-sun-and-moon.ps1 -RenderPreview` **0 Godot `stderr` 错误**；验证 `DynamicSpeedScale` 减速、角色/车厢冲击震动与轨缝颠簸 `< 0.05px` 刚性同步及零漂移复位、`CurrentAllyAmbientTint` 仅作用于 `Visuals.Modulate`、`CinematicZoom/Vignette` 回读与 2 点钟钻光/日食边缘锚点；产出 **15 张 1080p 静帧**、**312 帧实机动画**（3 条 FFmpeg 循环 GIF 均经解码抽帧条带目视复核）及图鉴渲染 |
