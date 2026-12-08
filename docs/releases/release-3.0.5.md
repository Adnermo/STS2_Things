# 尖塔：琐事 3.0.5 / STS2 Things 3.0.5

> **发布日期**：2026-12-08  
> **版本范围**：`v3.0.4`（`814b23e4` / 回执 `b15c07f3`）→ **`v3.0.5`**  
> **适配游戏版本**：**`v0.111.0 / v0.111.1`（正式版，`514` 模型）** 与 **`v0.114.0`（public-beta 恐惧 / 急速模式，`524` 模型）** —— 单一四文件统一包自动识别加载，**零 `RitsuLib` / `BaseLib` 前置依赖**  
> **分发渠道**：[Steam 创意工坊 (`3747607944`)](https://steamcommunity.com/sharedfiles/filedetails/?id=3747607944) · [GitHub Releases (`v3.0.5`)](https://github.com/Adnermo/STS2_Things/releases/tag/v3.0.5) · [国内直链网盘 (`pan.adnermo.online`)](https://pan.adnermo.online/STS2_Things/v3.0.5/)（[最新版入口](https://pan.adnermo.online/STS2_Things/latest)）

---

## 中文更新说明

- **多人模式地图横路零不同步重构（`v0.114.0` & `v0.111.1`）**：
  - 新增 **4 个位置缓冲 `Reliable` `INetMessage` 结构体** 的 **2PC 投票 + 本地临时锁店**协议（支持 2P–32P 及 `>64P`，`AgreedPayerIds` 采用 1-bit 紧凑位图，32P 仅 ~285 B `<1024 B` 零扩容告警），保持 **`GameActionType.NonCombat`** 杜绝开战边界触发 `SendPostActionChecksum` 断连。
  - 修复多人商店 / 假商人房间内静默禁点、战后 `SetTravelEnabled(true)` 早于 `SetCombatState(NotInCombat)` 导致动作被延迟取消、断线队友永久卡住凑钱与战后 `RewardsSetSynchronizer` 缓冲金币竞态：`v114` 拦截 `MerchantSynchronizer.PurchaseLocalEntry`，`v111.1` 同时拦截 2 参商品购买与被遮蔽的 3 参删牌购买并在锁店期间锁定本地药水；Host 权威签发规范付款人（自动豁免断线队友、剥离伪造标志），同意后取消继续持锁直至 Host 确认或提交落地。
  - 新增纯 `Control`（`ZIndex = 0`、零 `CanvasLayer`）非侵入式 `NCrossroadProposalHud` 投票卡片与自动消退提示条，双语 `settings_ui.json` 补齐 42 键（`317/317` 零问题）。
- **玩家 F2 反馈 Bug 全量修复与防御加固**：
  - **`#37506b58` + 环绕轨道反馈 · 《瓦库之余孽》Phase 2 全量隔离 & 奥斯提承伤修复**：
    - 新增 **30 个零 `#if` 跨版本一致 Harmony 补丁**，全面隔离 Phase 2 `Hook.AfterEnergySpent`（修复 `OrbitPower` 累计怪物耗能并误加怪物费）、`ModifyEnergyCostInCombat`（`BorrowedTimePower` 误加费与 `FreeAttack`/`FreeSkill`/`VoidForm`/`BrilliantScarf`/`Ensemble` 永久 0 费锁死）、`CardCostHelper.TryModify{Energy,Star}CostWithHooks`、`ShouldPlay`、`ModifyEnergyGain`、`ModifyCardPlayResultLocation`、`AfterShuffle`、`AfterHandEmptied`、`AfterCardDiscarded`、`GremlinHorn`、8 项 `CombatHistory` 及 10 项防御性 `Hook.*`；二阶段外部 `PlayerCmd.GainEnergy` 安全重定向至 `_stashedPlayerEnergy`（6 张合法回费指令牌保留每玩家引用计数作用域）；5 处减益 `applier` 由 `Owner.Creature` 改为 `hand.Creature`。
    - **「本能反扑」**移除 `.Unpowered()`（改用 `ValueProp.Move`），并通过 Android ARM64 安全无 `out` 参数的 `Hook.ModifyDamageInternal` 前缀在反扑作用域内仅允许 `ModifyDamageHookType.Cap`（保留 `IntangiblePower` 压伤上限，屏蔽力量/易伤/虚弱缩放），恢复亡灵契约师**奥斯提 `DieForYouPower`**、荆棘、火焰屏障等原生承伤与触发机制。
  - **`#11891e91` · 《星坯盾》（`ThingsStarAegis`）非格挡技能不再浪费充能**：按原版 `PaelsLegion` / `Vambrace` 模式重构为 `AfterModifyingBlockAmount` 消耗，打出《电击》《冰冷》等不提供格挡的技能牌不再浪费本回合首张 `+6` 格挡充能，并同步更新中英文遗物描述。
  - **`#10c621cd` · 第三幕「征程」长廊路线渗出列车专属怪（如检票员 / 茶壶蟹）修复**：定位到 `STS2-RitsuLib` 启动期在 `UnfilteredCatalogScope` 下急切 `.ToArray()` 冻结 `ThingsJourney` / `ThingsDepths` `GenerateAllEncounters()` 导致全部 6 组列车专属非 Boss 遭遇永久混入长廊池（并使深处配置开关失效），叠加 `EncounterSelectionPolicy.DrawEncounter` 空袋回退误入未过滤池；现改为 `[HarmonyPriority(Priority.Last)]` 实时延迟封装池、硬性排除列车专属非 Boss 遭遇，并在 `GenerateRooms` 与 `ValidateRoomsAfterLoad` 确定性清理被 `v3.0.4.0` 污染的未访房间（零 RNG 改动）。
  - **`#c695f0ac` · 第三幕联机 S/L `NMapScreen.SetMap` 已释放 `Godot.Control` 防护**：新增 `MapScreenLifecycleGuard`（由 `FeatureDefensiveEngineGuardsEnabled` 控制）守卫外部快刷/重开模组（如 `QuickSlAndRerollStart`）销毁 `NRun` 时跳过 `NMapScreen.CleanUp()` 引发的原版 `MapChanged` 残留事件订阅与 `PeerInputSynchronizer._cursorTranslator` 悬挂，同步加固 `CrossroadPatches`、`NCrossroadLayer`、`JourneyMapVisualPatches` 的 `IsInstanceValid` 校验。
  - **`#87788902` / `#01a88317` / `#429be25f` / `#828a43a7` / `#41f5f570` · 小游戏、拱柱与想象之兽修复**：全 5 款小游戏 `_ExitTree` 无条件退订、`OnConfigChanged` 有效性守卫与隐藏期延迟刷新 + 纹理有效性校验，根除 `ReturnToMainMenu` 写入已释放 `CompressedTexture2D`；`ThingsCrumblingPillar.CollapseCrushMove` 缺节点 0 血倒塌不再报错；《想象之兽》进场与死亡改为受控 `LoadThreadedRequest` 异步预热/前瞻、全景去重、跳拍裁剪及暂停感知 `Stopwatch` 真实时钟锚定，消除进场 2s / 死亡 20s 卡顿。
  - **`#aaff058c` / `#7d55a0e9` / `#64302603` · 第三方容错与日志零报错加固**：休整室《风雀组装》《锻造星坯》先调用 `RelicCmd.Obtain` 再移除任务牌，避免第三方卡面美化模组（`CardArtMod` 等）抛出异常导致吞卡无遗物；`ThingsHotWaxParcel` 过期扣血在切房 `ScreenshakeTarget == null` 时挂接临时无副作用 `Control` 接收节点，消除 `Missing screenShake target!`；`DepthsActMusicController` 补齐 `IsInstanceValid(threadedStream)` 校验。
- **铁帆海盗船遭遇战负 Z 图层修复**：
  - 将海盗船战斗场景改用严格负 Z 分层（`Layer_00 -18` → 船体 `-17` → 窗台遮挡片 `-16` → 丁达尔光束/灯晕/尘埃 `-15` 消除垂直接缝 → 锚座 `-14` → 缆绳 `-13` → 滑行机器人 `-12` → 角色脚影 `-11` → 原版 `AllyContainer` 玩家、落地机器人与船体 `StateDisplay` `-10` → `CombatVfxContainer -9` → `Foreground -7`），彻底修复多人靠右玩家头部被窗台横切与落地机器人越层遮挡。
- **第三幕双终局 Boss 体验与节奏升级**：
  - **《想象之兽》全 9 序列浓缩为 2 回合/形态**：星夜开篇 + 8 大画风循环统一由 3 回合 → **2 回合切换**（活跃 `MoveState 27 → 18`，8–12 回合可完整体验 4–6 个画风世界；基础 DPT 略微上调 `A0 15.12→15.19 (+0.4%)` / `A9 17.08→17.62 (+3.2%)`；侵蚀队列前移至 M1，保留全部标志演出与 9 个兼容方法），同步 `intentgraph.json` 22 个条件变体与双语。
  - **《杰作 #A0002 日 · #A0003 月 · #A???? 明》三阶段常驻出牌节奏 Buff**：新增跨回合累计、多人按玩家独立计数（不计回响重复、不覆盖既有附着）的 **【潮汐锁定】**（月：每打 3 牌随机冻结 1 张手牌，至少保留 1 张可打牌防死锁）、**【太阳风暴】**（日：每打 2 牌随机着火 1 张手牌，配全新实绘无白边太阳图标）与 **【日全食】**（明：双轨独立融合，每 2 牌着火 / 每 3 牌冻结，双计数徽章 `{Ignite}/{Freeze}` 临门高亮）；同步将 `月霜` / `日灼` 回合初批量上限回调至 `min(手牌数 - 3, 2)`。
- **原版自然文风回归与全表术语统一**：
  - 响应玩家对 `v3.0.4` 电报体与一义多词（「每留一张 / 有残留 / 留手」）的反馈，按「**结构删冗，句式不阉割**」纯本地化润色全部 5 张战斗表（`powers` / `afflictions` / `cards` / `relics` / `intentgraph`）共 **`317` 键/语种（`634` 条）**：**21/21 原版零漂移门禁全部归零**，修复 `盛碗甲壳` 主语反转、`墨蔽` 洗牌歧义、`锅炉气压/跳帮滑索/渊墨护盾` 施易伤误解、`车速` 主语切换等 10 处语义偏差，`金边通票` 完全对齐原版 `蜥蜴尾巴`，`intentgraph.json` 补全 `司闸鬼` 红线双分支并同步 `v3.0.4` 5 精英数值（较 `v3.0.3` 仍净精简 `-16.7% / -15.1%`）。

---

## English Release Notes

- **Zero-Desync Multiplayer Map Crossroads Overhaul (`v0.114.0` & `v0.111.1`)**:
  - Introduced a **4-packet `Reliable` / `ShouldBuffer` 2PC vote & temporary local shop-lock protocol** (scales 2P–32P+ with a 1-bit `AgreedPayerIds` bitmap `<1024B`), preserving `GameActionType.NonCombat` to prevent `SendPostActionChecksum` disconnects.
  - Fixes silent shop/FakeMerchant click-blocks, `v114` post-combat `SetTravelEnabled` vs `SetCombatState` races, disconnected-ally softlocks (host-authoritative payer list auto-exempts disconnected peers & strips spoofed flags), and `RewardsSetSynchronizer` buffered-gold races; locks `v114` `MerchantSynchronizer.PurchaseLocalEntry`, `v111.1` 2-arg purchase + shadowed 3-arg `MerchantCardRemovalEntry` purchase, and local potions during voting; adds non-intrusive pure-`Control` (`ZIndex=0`, zero `CanvasLayer`) `NCrossroadProposalHud` vote card & toast (`settings_ui.json` `317/317`).
- **F2 Player Bug Fixes & Defensive Hardening**:
  - **`#37506b58` + Orbit Report — *Vakuu's Remnant* Phase 2 Full Isolation & Osty Interception**:
    - Added **30 zero-`#if` Harmony patches** isolating Phase 2 `Hook.AfterEnergySpent` (*Orbit* energy leak), `ModifyEnergyCostInCombat` (*Borrowed Time* / free-cost locks), `CardCostHelper`, `ShouldPlay`, `ModifyEnergyGain`, `ModifyCardPlayResultLocation`, `AfterShuffle`, `AfterHandEmptied`, `AfterCardDiscarded`, `GremlinHorn`, 8 `CombatHistory` hooks, and 10 defensive `Hook.*` guards; redirects external Phase 2 `PlayerCmd.GainEnergy` to `_stashedPlayerEnergy` while scoping the 6 legitimate energy-granting command cards; fixes 5 debuff `applier` leaks to `hand.Creature`.
    - Refactored *Instinctive Backlash* off `.Unpowered()` (`ValueProp.Move` + Android-ARM64-safe `Hook.ModifyDamageInternal` prefix restricting `modifyDamageHookType` to `Cap` during backlash), restoring Necrobinder **Osty `DieForYouPower`**, Thorns, Flame Barrier, and Intangible cap without Strength/Vulnerable scaling.
  - **`#11891e91` — *Star Aegis* (`ThingsStarAegis`)**: Refactored to vanilla `PaelsLegion` / `Vambrace` `AfterModifyingBlockAmount` consumption so non-block Skills (*Zap*, *Chill*) no longer waste the `+6` Block charge; updated bilingual descriptions.
  - **`#10c621cd` — Act III Corridor Leaking Train-Exclusive Encounters**: Fixed `STS2-RitsuLib` eagerly materializing `.ToArray()` on `ThingsJourney` / `ThingsDepths` `GenerateAllEncounters()` during startup `UnfilteredCatalogScope` (permanently leaking all 6 Train-exclusive non-boss encounters into Corridor and freezing runtime Depths config) plus `EncounterSelectionPolicy` empty-bag fallback; added `[HarmonyPriority(Priority.Last)]` live deferred pool wrappers, hard Train-exclusive exclusion, and deterministic `RoomSet` scrubbing on `GenerateRooms` & `ValidateRoomsAfterLoad` (zero RNG impact).
  - **`#c695f0ac` — Act III MP S/L `NMapScreen.SetMap` Disposed `Godot.Control` Guard**: Added `MapScreenLifecycleGuard` (gated by `FeatureDefensiveEngineGuardsEnabled`) protecting against external fast-reload mods (`QuickSlAndRerollStart`) tearing down `NRun` without `NMapScreen.CleanUp()`, plus `IsInstanceValid` hardening across crossroad & Journey map hooks.
  - **`#87788902` / `#429be25f` / `#828a43a7` / `#41f5f570` / `#aaff058c` / `#7d55a0e9` / `#64302603`**: Hardened all 5 minigames against disposed textures on `ReturnToMainMenu`, guarded `ThingsCrumblingPillar` missing-node 0-HP collapse, moved *Beast of Imagination* prewarm & death flashback to threaded async loading + pause-aware `Stopwatch` pacing (eliminating 2s entry / 20s death stalls), reordered Rest Site quest options (`RelicCmd.Obtain` before `CardPileCmd.RemoveFromDeck` to survive third-party card-art mod exceptions), bound a detached temporary screenshake sink for `ThingsHotWaxParcel` expiry when `ScreenshakeTarget == null`, and added `IsInstanceValid(threadedStream)` parity check in `DepthsActMusicController`.
- ***Ironsail Corsair* Encounter Negative-Z Layering Fix**:
  - Moved the ship encounter to strict negative Z-order (`Layer_00 -18` → Ship `-17` → Sill `-16` → Back Tyndall rays `-15` eliminating the vertical seam → Anchors/Lines/Sliding bots `-14..-12` → Foot shadows `-11` → Vanilla `AllyContainer` players, landed bots & ship `StateDisplay` `-10`), fixing right-side player heads getting clipped by the window sill and bots overlapping players/VFX.
- **Act III Twin Final Boss Enhancements**:
  - ***Beast of Imagination* 2-Turn Form Cycle**: Streamlined all 9 sequences (Starry Opening + 8 art worlds) from 3 turns → **2 turns per form** (`27 → 18` active `MoveState`s; 4–6 worlds seen in an 8–12 turn fight; slight DPT bump `A0 +0.4% / A9 +3.2%`), synced all 22 `intentgraph.json` variants & localization.
  - ***Sun & Moon* Persistent Play-Cadence Powers**: Added cross-turn, per-player **Tidal Lock** (Moon: every 3 cards randomly Freezes 1 unafflicted card in hand, keeping ≥1 playable), **Solar Storm** (Sun: every 2 cards randomly Afflicts 1 with Aflame; custom hand-painted icon), and **Total Eclipse** (Solunar: independent dual-track `{Ignite}/{Freeze}` badge), and reduced start-of-turn *Lunar Frost* / *Solar Scorch* batch caps to `min(hand - 3, 2)`.
- **Vanilla Natural Voice & Terminology Unification**:
  - Polished **`317` keys/lang (`634` entries)** across `powers`, `afflictions`, `cards`, `relics`, and `intentgraph` to restore natural Slay the Spire 2 phrasing & strict one-concept-one-term consistency (**21/21 vanilla lint gates at zero**), fixed 10 wording/subject bugs, completed *Brake Fiend*'s missing redline IntentGraph branches, and synced `v3.0.4` 5-elite values (still `-16.7% / -15.1%` leaner than `v3.0.3`).

---

## 安装与校验（`SHA-256`）

将 `STS2_Things-3.0.5-unified.zip` 解压后，把 **全部 4 个文件** 放入 `<Slay the Spire 2>/mods/STS2_Things/`（或直接订阅 Steam 创意工坊自动更新）。四文件解压总计 **`684,341,801` B**（`652.64 MiB`）。

| 文件 | 大小 (Bytes) | 大小 | SHA-256 |
| --- | ---: | ---: | --- |
| `STS2_Things-3.0.5-unified.zip` | `506,018,440` | `482.58 MiB` | `c316e62c8af69177cb1b8a04f96d55962032d03d988dbe75e2e1fcf6449d2eb1` |
| `STS2_Things.json` | `297` | `297 B` | `a8fa848d8cb0d03325295b29b9d3b7714b5db121739d2c5d7629d6db6132becc` |
| `STS2_Things.dll` | `14,870,016` | `14.18 MiB` | `58e765b7b7ee48f99e7928b55e77d1d98fdcc5be5dc96f08dd390cce764d26e3` |
| `STS2_Things.pck` | `669,453,056` | `638.44 MiB` | `59c3b0cabfd57779e0df2642ae07e1a3d049cb82ae7d4f7614149852dbe43a55` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `18.0 KiB` | `548fe92a659c0f2b21bb677a3f61b8a7b188642bd4ba25176e9435db96455bf3` |

> 嵌入式目标载荷校验：`v111.1`（`514` 模型，`7,402,496 B`，`0c2dc7a9d7a2c50c232fa932fce1ecd40c3a51e52b8d80938f7332361fc94393`） · `v114.0`（`524` 模型，`7,450,112 B`，`c74365fee17c9778fe2233e52bd0d1a77300e0d6fc570a42a3392667f7f38922`）。
