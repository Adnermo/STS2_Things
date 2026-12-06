# 尖塔：琐事 3.0.3 / STS2 Things 3.0.3

> **发布日期**：2026-12-06  
> **版本范围**：`v3.0.2`（`6d90c051`）→ **`v3.0.3`**  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版，`511` 模型）** 与 **`v0.114.0`（public-beta 恐惧 / 急速模式，`521` 模型）** —— 单一四文件统一包自动识别加载，**零 `RitsuLib` / `BaseLib` 前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.0.3`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.3) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.0.3/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

- **全仓 Godot 图层归属与 `ZIndex` 越层全量修复（对齐原版 `v0.114.0` 单层 `CanvasLayer layer=0` 合同）**：
  - **彻底修复「星夜等卡牌特效盖住原版关键词框 / 暂停菜单 / 地图 / 牌组」**：
    - 清零全仓卡牌苦痛叠层常驻 `z_index > 0`：`NScribbleSlashLayer`（`2→0`）、`NMeltingCardOverlay` 燃烧粒子（`2→0`）、`NInkBlackoutCardVeil`（`6→0`，并保证位于 `CardContainer` 末位）、`things_silk_bound/lead`（`8→0`）、`blank_space_card_effect.tscn`（`4/6[嵌套10]/5/5 → 0`）、`collaged_card_effect.tscn`（`4..6 → 0`）、`deconstructed_card_effect.tscn`（`4..6 → 0`）、`NAsciiCardOverlay`（`4/6/7 → 0`）；为拼贴/解构/字符需压在标题栏与费用球上的挂件改用 `ZIndex=0` 前景包装节点（`things_card_fg_host`，挂于 `CardContainer` 末尾并在 `_ExitTree` 与 `CardPoolCleanupGuard` 自动清理）。
    - 将 **10 处** 离卡瞬态特效（`Aflame` / `Frozen` / `Scribbled` / `BlankSpace` / `Collaged` / `Melting`×2 / `Ascii` / `Deconstructed`×3）由 `CombatVfxContainer(-9)` + `ZAsRelative=false, ZIndex=4..15` 迁移至 **`NCombatRoom.Instance.Ui`（`CombatUi`、`ZAsRelative=true, ZIndex=0`）**，与原版 `NCardExhaustVfx` 完全一致，不再盖过关键词框、顶栏、地图、暂停菜单、弹窗、F2 上报与转场黑屏；并统一改为 `ProcessMode = Inherit` 随暂停冻结。
    - 新增 **`CardAfflictionHoverTipPatch`**：悬停宽描边苦痛手牌（星夜涂鸦 `+74px`、着火 `+66px`、冻结 `+56px`、字符 `+22px`）时将原版 `NHoverTipSet` 关键词框与关联卡框成组向外避让；若贴近屏幕边缘被夹回仍与边框重叠，在无弹窗/无转场时临时同步 `tipSet.ZIndex = holder.ZIndex` 保证关键词框永远在最上层。同步内收水墨飘絮、拼贴蝴蝶/邮票、解构棱镜与着火余烬半径（`≤ ±158px`）。
  - **《想象之兽》28 处 P0 越层战斗特效 + 2 处 P1 修复**：将千禧/拼贴/水墨/极繁/立体/现实/星夜全部 28 个 `ZAsRelative=false, ZIndex=13..48` 特效统一改为 **`ZAsRelative=true, ZIndex=4..6`**（实战 `-5..-3`，严格位于 CRT `-2` 与全部 UI `0` 之下）并改 `ProcessMode = Inherit`；修复 `NMaximalistHoardBloomVfx` 绝对 `-1` 盖住本体/血条/CRT 的问题（迁回本体后方 `-11`）；修复 `NAsciiCrtScreenOverlay` 退场翻正 `+20` 并在 `FinishedCombat || RunManager.IsGameOver` 时关停。
  - **4 位巨型 Boss 与全仓战斗 VFX / 炮塔 / 人面柱 / 海鸥修复**：
    - `NAbyssalInkSprayOverlay` 移除独立 `CanvasLayer (Layer=48)` 改为普通 `Control` 挂于 `CombatUi`（`ZIndex=0`），不再盖过全局 UI、暂停菜单、关键词框与控制台；
    - 移除 `ThingsCaveGodHand.ChooseTrialAfterDraw` 抬高 `NOverlayStack` 至 `+100` 的旧逻辑（修复试炼选牌关键词框被埋）；修正囚爪脚本 `NCaveGodHandCreatureVisuals` + `BossStateDisplayLayerPatch` 跳过（消除 `+4` 血条越层）与偷牌点兜底 `z_index = -8`；
    - 墨颚水炮 `2→-2`、日月归档横幅 `18→-1`、日月星芒 `Beam/FrostWind 14→-2` 且 `MeltSpark/AshFeedback` 迁至 `CombatUi`；4 套巨型 Boss 代理 UI 从 `0`（零余量）降至 **`-6`**（洞穴之神/人面塔/墨颚）与 **`-3`**（日月明）；
    - 并行武装列车炮塔 **`NParallelTurret2D`** 改用 3-bit 脏检查 `MoveChild` 锁定在 `ZIndex=0`（有效 `-12`），彻底消除炮塔穿出车窗窗框、压过角色/VFX/血条的问题；
    - 人面柱备用石盘 `ReserveDisc*` 改相对 `Z=1` 封顶 `-7`（消除 `ReserveDisc2 = +1` 盖顶栏）；海鸥叼牌飞行 `FlightZIndexBoost 40→6`（`-4`）；8 组战斗 VFX（大理石崩塌、悬垂远程、锅炉蒸汽、颜料飞溅、错版印章、棱镜射线、异彩史莱姆分裂、护甲虹吸）全部收归安全负 Z；`NThingsCombatBackground.Layer_01` 由 `1→-1`（`-11`）。
  - **UI / 小游戏 / 休整室 / 商人修复 & 防回退门禁**：移除商人猜拳 `ZIndex=100`（改 `FullRect` 锚点自适应）、配置调参弹窗 `ZIndex=60`、配置页卡砖悬停 `ZIndex=5`、共用选框 `reticle.ZIndex=5`（同时修复原版设置页选框越层）、符文织机 `PathBadgeCanvas=10`、5 款小游戏 `FloatingPopLayer=20`（青铜鼎改挂 `stage` 位于 `_handsCanvas` 后方同坐标）与征程双休整室 `BrazierHeatHaze` `z_index=1`（消除 `hint_screen_texture` 热浪扭曲角色/UI/黑屏转场）；在 `scripts/verify_project.py` 加入静态图层防回退检查。
- **《日 · 月 · 明》阶段 1「月」转场节奏重做（2 拍直转）**：
  - 击破「月」后立即清空格挡与常规能力（保留 `ImpaledPower` 原生回收愚者箭矢）、播放 `1.95s` 沉落海面与拂晓音效/BGM 并隐藏节点与意图；下个敌方回合单次行动即可顺滑补完入海（若提前结束回合则自动加速衔接，无硬切闪烁）并立即升起「日」，玩家第 `N+1` 回合直接迎战阶段 2。
- **第三幕 8 组怪物 `IntentGraph2` 战斗内单形态 / 分阶段意图图**：
  - 零硬依赖升级第三幕 8 怪（想象之兽、日/月、铁帆海盗船、餐车侍者、四体/六体构装体、燃煤胃炉、双面星盘卫）的 `intentgraph2` v1.7.1 适配：战斗内仅展示当前形态/阶段与精简注解（想象之兽图高 `-88.6%`），图鉴完整保留总图。
- **8 件新事件遗物原版无线哑光水粉重绘**：
  - 重绘 `发条机械雀`、`超频机械雀`、`金边通票`、`星坯剑`、`压舱铁枕`、`吃撑了`、`鸣笛铜哨`、`银盖餐盒` 全套 256/85px 与白色描边图集，去除粗黑描边与油腻高光，贴合原版 `v0.114.0` 视觉质感。
- **第二幕 17 具非 Boss 怪物 Spine 4.2 骨架（`204` 片段）全量精修与武装列车炮台意图防遗物遮挡**：
  - 彻底修复 `sanguine_leech` / `water_sponge` / `mycorrhizal_bulwark` / `mycorrhizal_vanguard` / `leech_mother` 拍扁与 `fleeting_echo` 微缩僵硬，清零 `fleeting_echo`（`1→0`）与 `radio_jellyfish`（`58→0`）存量三角翻面，封堵 `silk_moth` / `mycorrhizal_*` / `reverse_salamander` / `rock_snail` 接缝并升级 `human_face_column` Track 0 贝塞尔曲线；17 份 `.spjson` 净瘦身 **`-49.7%`**，`STS2_Things.pck` 净减 **`25.95 MB`**（`692.22 MB → 666.26 MB`，零资源删减、`0` 个 `.bptc.ctex`）。
  - 武装列车炮台意图默认下移至炮座下方暗色车体 `(0, +72)`（`16:9` 净空 1–2 排遗物），并增加 3–4 排遗物动态 Canvas 避让与 `%HealthBar` 联动。

---

## English Release Notes

- **Full-Repository Godot Layer-Ownership & `ZIndex` Overhaul (Aligned With Vanilla `v0.114.0` Single-`CanvasLayer` Contract)**:
  - **Fixed Starry Night & Affliction Card Overlays Occluding Vanilla Keyword HoverTips / Menus / Map / Deck**:
    - Zeroed all persistent `z_index > 0` inside `NCard` (`NScribbleSlashLayer 2→0`, `NMeltingCardOverlay 2→0`, `NInkBlackoutCardVeil 6→0`, `things_silk_bound/lead 8→0`, `blank_space_card_effect 4/6[nested 10]/5/5 → 0`, `collaged`/`deconstructed 4..6 → 0`, `NAsciiCardOverlay 4/6/7 → 0`), moving intentional over-banner/over-cost pieces into `ZIndex = 0` foreground hosts (`things_card_fg_host`) appended to `CardContainer` with `_ExitTree` + `CardPoolCleanupGuard` cleanup.
    - Moved all **10** detached transient card VFX (`Aflame`, `Frozen`, `Scribbled`, `BlankSpace`, `Collaged`, `Melting`×2, `Ascii`, `Deconstructed`×3) from `CombatVfxContainer (-9)` + `ZAsRelative=false, ZIndex=4..15` onto **`NCombatRoom.Instance.Ui` (`CombatUi`, `ZAsRelative=true, ZIndex=0`)**, matching vanilla `NCardExhaustVfx` and switching to `ProcessMode = Inherit`.
    - Added **`CardAfflictionHoverTipPatch`** to push `NHoverTipSet` containers horizontally past wide painterly rims (`ThingsScribbled +74px`, `ThingsAflame +66px`, `ThingsFrozen +56px`, `ThingsAsciiEncoded +22px`), with a viewport-edge Z-sync fallback when clamped tips still overlap a hovered card (`ZIndex = holder.ZIndex`, reset immediately on modal/transition/no-overlap). Tucked floating motes/wisps/embers inside `±158px`.
  - ***Beast of Imagination* (28 P0 VFX + 2 P1 Fixes)**: Converted all 28 `ZAsRelative=false, ZIndex=13..48` form VFX to `ZAsRelative=true, ZIndex=4..6` (`-5..-3` live, `ProcessMode = Inherit`); reparented `NMaximalistHoardBloomVfx` behind the whale (`-11`); fixed `NAsciiCrtScreenOverlay` teardown `+20` flip and disabled CRT on `FinishedCombat || RunManager.IsGameOver`.
  - **Monumental Bosses, Combat VFX, Parallel Turret, Column & Seagull**:
    - Replaced `NAbyssalInkSprayOverlay : CanvasLayer (Layer = 48)` with a `Control` under `CombatUi` (`ZIndex = 0`).
    - Removed `NOverlayStack.ZIndex = 100` mutation in `ThingsCaveGodHand.ChooseTrialAfterDraw` (restoring trial card hover tips), fixed `ThingsCaveGodCaptiveClaw` script + skip guard (fixing `+4` HP-bar leak) and stolen-card fallback `z_index = -8`.
    - Lowered Inkmaw beam `2→-2`, Sun & Moon archive banner `18→-1`, celestial `Beam/FrostWind 14→-2` (`MeltSpark/AshFeedback` moved to `CombatUi`), and all 4 monumental proxy HUDs to `-6` (`-3` for Sun & Moon).
    - Replaced `NParallelTurret2D` `ZIndex = 1..9` with 3-bit dirty-checked `MoveChild` at `ZIndex = 0` (`-12`, properly clipped behind carriage window mullions!).
    - Capped `NHumanFaceColumnVisuals` reserve discs at `-7` (`ReserveDisc2` was `+1`), Seagull flight boost `40→6`, 8 combat VFX classes to safe negative Z, and `NThingsCombatBackground.Layer_01` `1→-1`.
  - **UI, Minigames, Rest Sites & Static Guard**: Removed `ZIndex` overrides on Merchant RPS (`100` → `0`, `FullRect`), Config tuning popup (`60` → `0`), card tile hover (`5` → `0`), shared selection reticle (`5` → `0`, including vanilla `NSettingsScreen`), Rune Loom `PathBadgeCanvas` (`10` → `0`), all 5 minigames' `FloatingPopLayer` (`20` → `0`, reparented Bronze Cauldron above `_handsCanvas`), and both Journey rest-site `BrazierHeatHaze` `z_index = 1` (`hint_screen_texture` no longer warps UI or black fades). Added static anti-regression checks in `scripts/verify_project.py`.
- ***Sun & Moon* Phase 1 Immediate Moonset (2-Beat Transition)**: Defeating the Moon immediately clears buffs (preserving `ImpaledPower` arrow returns), plays the `1.95s` moonset into dawn, and rises the Sun on the very next enemy turn (`AccelerateMoonSetToHorizon` if the player ends turn early).
- **Act III `IntentGraph2` Live Single-Form / Phase-Scoped Graphs**: Updated 8 Act III encounters so live combat shows only the active form/phase (`Beast of Imagination` graph height `-88.6%`) while Bestiary retains full graphs.
- **8 Event Relics Restyled to Vanilla Lineless Matte Gouache**: Redrew *Clockwork Finch*, *Overclocked Finch*, *Gilded Pass*, *Star Blade*, *Ballast Sleeper*, *Stuffed Stomach*, *Brass Whistle*, and *Silver Cloche* (256/85px + white outline atlas).
- **Act II Full Spine 4.2 Polish (17 Non-Boss Rigs / 204 Clips) & Armed-Train Turret Intent Clearance**:
  - Eliminated squash/shrink stiffness across *Sanguine Leech*, *Water Sponge*, *Mycorrhizal Bulwark/Vanguard*, *Leech Mother*, and *Fleeting Echo*; zeroed inverted triangles on *Fleeting Echo* (`1→0`) and *Radio Jellyfish* (`58→0`); closed rig seams; upgraded *Human Face Column* Track 0 Bezier curves; compacted all 17 `.spjson` files (`-49.7%`), shrinking `STS2_Things.pck` by **`25.95 MB`** (`692.22 → 666.26 MB`, 0 files removed, 0 `.bptc.ctex`).
  - Repositioned armed-train turret intents below the mount `(0, +72)` to clear 1–2 relic rows by default, with dynamic Canvas avoidance for 3–4 relic rows.

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.0.3-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`680,649,149` B**（`649.12 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.3-unified.zip` | `503,373,093` | `480.05 MiB` | `43775f3ac03dc7be5ee15fe526f4e1059d648155307a81746124d5515729a6ef` |
| `STS2_Things.json` | `297` | `297 B` | `f656a50cad5fb2c2f93e4d913481a741ed75742453dd091a3a98e1c06e0369a3` |
| `STS2_Things.dll` | `14,368,768` | `13.70 MiB` | `41a0af5f5d948c769c251fbeb49c87bf66f597c10b75210d25d74721b35342c3` |
| `STS2_Things.pck` | `666,261,652` | `635.40 MiB` | `1b89a16bc8813889de5688e4b36b1b70e6ad3fb96dede45cca7ce416687460ed` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `d2f169b8ad872c1e6c2022999bf2e428b9148f04299e133de50c77b5418c15d6` |

> 嵌入式目标载荷校验：`v111.1`（`511` 模型，`7,151,104 B`，`c277afdd6ccbf4b9140acd05ef4664ad2810f0f3f60614296fb3f5b88e125f87`） · `v114.0`（`521` 模型，`7,200,256 B`，`633c1559cdbb5613168a9376afda18f948eabbad00f537941f682d64e4637020`）。
