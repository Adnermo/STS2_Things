# `v3.0.0` 安卓闪退日志排查、F2 彩窗释放异常修复与储君「倒映」回归合入报告（2026-12-05）

> **关联来源**：玩家安卓日志 [godot(1) (1).log](file:///c:/Users/adner/Downloads/godot(1)%20(1).log) / [sts2(1) (1).log](file:///c:/Users/adner/Downloads/sts2(1)%20(1).log) · F2 上报 `40dbe1c5-b395-4649-98a0-bf915149c2a9` · 储君「倒映（`ReflectPower`）」vs 墓潮蛞蝓口头反馈  
> **状态**：✅ 全部诊断、修复、双版本构建、原生探针与成品 ZIP 校验完成（未触碰 Steam `mods/`、玩家存档、F2 后台工单状态或公开远端）

---

## 一、核心结论速览

| 项目 | 结论 | 处理动作 |
| --- | --- | --- |
| **安卓 `THINGS_STAINED_GLASS_SPARROWS_WEAK` 闪退** | 玩家运行的是 **Batch 1 修复前的旧版 `v3.0.0`**（3 条独立警告指纹吻合）；无托管异常 / 无 Godot 着色器报错，属 OpenGL ES 3.2（Adreno 642L、着色器缓存 `off`）下 **11 模组高显存基线（`1.5 GB`）+ 旧重型着色器同步编译 + 预挂载 7 个想象之兽剧场舞台**触发的原生内存飙升（`848 → 1,486 MiB`，`+669 MB`）与进程静默终止（LMKD / OOM / 编译卡死）。 | Batch 1 已完成 `*_base.gdshader` 轻量化拆分与 `MountTheatreStages()` 懒加载（核查 0 处 `.tscn`/`.tres` 残余直引全量着色器）；本轮补充 [journey_tyndall_rays.gdshader](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_tyndall_rays.gdshader#L10-L12) 缺失的 `hint_default_black` 采样器默认提示，并在 `--rendering-method gl_compatibility` 下双版本实测 0 字节 `stderr`。 |
| **F2 `40dbe1c5` 彩窗 `ObjectDisposedException`** | 确认**现网仍存**：`QuickSL` / `AssetCache` 清理释放 `Godot.CompressedTexture2D` 后，[NJourneyCorridorBackground.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyCorridorBackground.cs) 的 `EnsureStainedGlassBindings()` 及同文件/道具节点多处直接将失效句柄传入 `SetShaderParameter`，在 `40dbe1c5` 中 3.5 分钟内连报 **36 次**。 | 为 `NJourneyCorridorBackground.cs` 与 [NJourneyPropNode.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyPropNode.cs) 补齐 `GodotObject.IsInstanceValid` 守卫、失效自动重载（含 `CacheMode.Reuse` 返回已释放 C# 包装时的 `CacheMode.Ignore` 兜底）与重绑，并缓存 `_frontVeilMaterials` 纹理绑定消除每帧重复上传；新增 `TEST 11` 回归测试。 |
| **储君「倒映（`Reflect`）」击杀小蛞蝓卡回合** | 历史软锁已于 `v2.0.11`（`250a6ead`）修复，本轮 9 项敌方回合反伤击杀场景均正常推进。 | 将 9 项回归用例正式并入 [GravetideSlugProbeNode.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/GravetideSlugProbe/GravetideSlugProbeNode.cs)，`v114.0` 与 `v111.1` 双版本 **9/9 PASS**。 |

---

## 二、安卓闪退日志取证（`2026-12-05 19:52:41–19:57:00 CST`）

### 1. 运行环境
- **宿主**：Android ARM64，`STS2Mobile` `v0.8.0` 兼容包（`v0.114.0`，`.NET 9.0.7`），Godot `4.5.1 Mono` **OpenGL ES 3.2 Compatibility** 渲染器
- **GPU / 驱动**：`Qualcomm - Adreno (TM) 642L`（`V@0530.57`，`EV031.35.01.12`），`sts2(1) (1).log:82` 显示 `GLES shader cache policy: renderer=opengl_es3 requested=off`
- **已加载模组**：共 11 个（含 `sts2_lan_connect`、`RitsuLib 0.6.16`、`Merchant2CuteII`、`RandomForeseer 0.17.1`、`AncientWaifus 0.3.7`、`BaseLib 3.4.9`、`HextechRunes 0.10.3`、`BonModConfig`、`FreeLoadout 0.15.1`、`STS2_Things 3.0.0`）

### 2. 三条铁证：玩家仍使用 Batch 1 修复前的旧版 `v3.0.0`
1. `godot(1) (1).log:365`：`[WARN] STS2_Things: Expected 1 CardModel.OnPlay call in OnPlayWrapper, patched 0.`（Batch 1 已修复）
2. `godot(1) (1).log:507`：`[WARN] [BaseLib] SavedProperty DelayDigestionUntilNextEnemyTurn will not work on type ThingsGravetideSlugCorpse`（Batch 1 已移除死属性）
3. `godot(1) (1).log:508`：`[WARN] [BaseLib] SavedProperty ThingsEternalKeyword will not work on type ThingsCrackedBrazier`（Batch 1 已迁移至 `ThingsDisperse`）

### 3. 崩溃时间线与内存/贴图核查
- `sts2:1693`：主菜单加载完成 `VRAM=1.2GB`；`sts2:1924`：`native bytes: 889,581,825`（约 `848.4 MiB`）
- `sts2:2138`：Android 安全预载完成 `VRAM=1.5GB`（`CachedAssets=990`）
- `sts2:2257–2266`：`Preloading 'Act=THINGS_JOURNEY'`（10 项，`403ms`）与 `Combat Room`（18 项，`1,922ms`）完成
- `sts2:2268–2272`：进入 `THINGS_STAINED_GLASS_SPARROWS_WEAK`，3 只 `StainedGlassSparrow` Spine 全部就绪（`native SpineSprite ready; animations=8; canvasItem=single`），`Scaled BgContainer by 1.018`
- `sts2:2275`：**`native bytes: 1,558,665,433`（约 `1,486.5 MiB` / `1.56 GB`，单次进房飙升 `+669.1 MB`）**
- `sts2:2285–2288`：`HighRefresh{state=cancelled ... reason=onPause}` 后 `pid=1312` 静默终止（无 C# 异常栈、无 Godot `ERROR:`），`19:57:00.843` 重启为 `pid=10211` 导出日志
- **走廊场景与贴图体积审计**：
  - 核查 `scenes/backgrounds/things_stained_glass_sparrows_weak/` 下全部层场景均直接复用 `journey_corridor_{01,02,worn_01}_bg_00_a.tscn`；全仓 `scenes/` 与 `materials/` 已 **0 处**直引全量 `journey_corridor_lighting.gdshader` / `journey_sky_backdrop.gdshader`（仅 `NJourneyCorridorBackground.cs` 懒升级与 `ThingsImaginationBeastBossEncounter.cs` 预载）。
  - `images/rooms/journey_corridor/` 全部 27 张贴图合计磁盘 `15.55 MB`（`stained_glass_pane_*.png` 为 `2048×960` / `7.50 MB` RGBA，`stained_glass_light_*.png` 为 `1024×480` / `1.88 MB` RGBA，6 张彩窗合计 `28.1 MB` 未压缩 RGBA，并非 `669 MB` 峰值元凶；元凶正是旧版同步编译未拆分重型着色器 + 预挂载全部 7 个剧场舞台叠加 11 模组高内存基线）。
- **同期日志中的无关第三方/宿主噪声**：`RandomForeseer.Loader`（`godot:250`）、`FreeLoadout` 4 个失败补丁（`godot:348-351`）、`NPatchNotesScreen` 缺 `res://localization/eng/patch_notes`（`godot:1550-1629`）、`DEFECT` Spine `.tres` 无效 UID 回退告警（`godot:1639-2586`，耗时 `9,285ms` 已正常完成）。

---

## 三、本轮代码与测试改动清单

| 文件 | 改动说明 |
| --- | --- |
| [journey_tyndall_rays.gdshader](file:///d:/Things/Things-Workspace/STS2_Things/shaders/backgrounds/journey_tyndall_rays.gdshader#L10-L12) | 为 `window_mask`、`left_window_mask`、`right_window_mask` 补充 `hint_default_black`，与 `journey_corridor_lighting_base.gdshader` / `journey_actor_lighting.gdshader` / `journey_prop_lighting.gdshader` 保持一致，避免 GLES 3.2 未绑定邻接遮罩时回退为默认白贴图。 |
| [NJourneyCorridorBackground.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyCorridorBackground.cs) | 新增 `IsValidObject`、`LoadValidResource`（`CacheMode.Reuse` 失效时回退 `CacheMode.Ignore` 重建有效 C# 包装）、`EnsureValidShader`、`TryGetValidTextureParam`、`EnsureValidWindowMask` 与 `FrontVeilTextureCache`；全面加固 `EnsureStainedGlassBindings`（检测 `StainedGlassLight` / `WindowMask` / `StainedGlassPaneNode` / `Texture` / `Material` / `Shader` 释放并自动重载重绑，且 `_frontVeilMaterials` 改为变化或失效时才上传）、`LinkChainedNeighborMasks`、`EnsurePropLayerMounted`、`EnsureImaginationShadersUpgraded`、`CollectRecursive`、`LoadStyleTextureCached`、`ApplyAllParameters`（含 Van Gogh / PrevStyle / `skyOccluder` / 道具光照传参）、`SyncActorLighting` 与 `TryBindActor`。 |
| [NJourneyPropNode.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Visuals/NJourneyPropNode.cs#L229-L364) | 在走廊 / 列车 / 日月 Boss 三套光照同步中为 `WindowMask`、`StainedGlassLight`、`ForestCanopyTex`、`StoneArchTex` 增加 `GodotObject.IsInstanceValid` 守卫与失效重绑检查。 |
| [GravetideSlugProbeNode.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/GravetideSlugProbe/GravetideSlugProbeNode.cs) | 合入 9 项储君「倒映（`ReflectPower`）」敌方回合击杀回归用例（C1 鞭笞首击击杀+待动兄弟眩晕跨 3 回合、C2 次击击杀+已动兄弟眩晕、C3 Boss 同回合召唤新蛞蝓+啃咬击杀、C4 Boss 黏液延迟尸体+同回合击杀、C5 最后一只小蛞蝓反死、C6 双人双储君倒映、C7 `GremlinHorn` 敌方回合抽牌、C8 Boss 被倒映击杀终战无尸体、C9 兄弟预先眩晕），兼容 `_turnState` 与旧 `_state`。 |
| [StainedGlassSparrowsActionRegression.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/CaveGodProbe/StainedGlassSparrowsActionRegression.cs#L579-L669) | 新增 **TEST 11**（`verified_stained_glass_disposal_recovery`）：直接对已绑定的 `StainedGlassLight`、`WindowMask`、`StainedGlassPane.Texture`、`_stainedGlassPaneShader` 调用 `.Dispose()` 并 `Free()` 彩窗节点，断言连续 `_Process` 零 `ObjectDisposedException` 且全部资源与前层丁达尔面纱参数完整恢复、节点重建在 `CorridorInterior` 之后。 |

---

## 四、构建与探针验证结果

| 验证项 | 目标版本 / 渲染器 | 结果 | 关键摘要 |
| --- | --- | --- | --- |
| `scripts/build-all.ps1 -Configuration Release -SkipBehaviorProbe -SkipVisualProbe` | `v114.0` + `v111.1` + `unified` | ✅ PASS | 全目标 **0 警告 / 0 错误**；含 Godot 4.5.1 全量资源导入与共用 PCK 导出、源码审计、FMOD 审计、音频审计、`SavedProperty`（47 类）、`HarmonyTargetProbe (3.0.0.0)`、`UnifiedPackageProbe`（`v111.1: 511 models` / `v114.0: 521 models`） |
| `scripts/test-gravetide-slug.ps1` | `v114.0` | ✅ PASS | **0 警告 / 0 错误**；`Gravetide Slug Regent Reflect regression: 9/9 PASS` |
| `scripts/test-gravetide-slug.ps1` | `v111.1` | ✅ PASS | **0 警告 / 0 错误**；`Gravetide Slug Regent Reflect regression: 9/9 PASS` |
| `scripts/test-stained-glass-sparrows.ps1` | `v114.0` / `gl_compatibility` | ✅ PASS | **0 警告 / 0 错误**；`refract=19/40`；`verified_stained_glass_disposal_recovery: true`；`stderr` 0 字节 |
| `scripts/test-stained-glass-sparrows.ps1` | `v111.1` / `gl_compatibility` | ✅ PASS | **0 警告 / 0 错误**；`refract=19/40`；`verified_stained_glass_disposal_recovery: true`；`stderr` 0 字节 |

---

## 五、成品压缩包与 SHA-256 校验

- **新成品 ZIP**：[STS2_Things-3.0.0-unified.zip](file:///d:/Things/Things-Workspace/STS2_Things/dist/v3.0.0/STS2_Things-3.0.0-unified.zip)（`430,442,636 B` / `410.50 MiB`，全量 `testzip()` CRC 与 4 文件流式 SHA-256 校验通过）
- **校验清单**：[SHA256SUMS.txt](file:///d:/Things/Things-Workspace/STS2_Things/dist/v3.0.0/SHA256SUMS.txt)
- **说明**：目录内既有重命名包 `STS2_Things-3.0.0-fixed.zip`（`430,431,318 B`，Batch 1）已完整保留未改动。

| 文件 | 大小（Bytes） | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.0.0-unified.zip` | `430,442,636` | `20F91BB413D0A1A4000B119406C6671D4A6C83D2F597C70B09B49646C96AE811` |
| `STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` |
| `STS2_Things.dll`（双版统一引导） | `13,299,200` | `9DD8A1075A4C102D82209C7F7EF261DD6C94ADC965AEB1D9E5EA63443537CA89` |
| `STS2_Things.pck`（共用资源包） | `819,939,640` | `762F08738E7506D29B7B61828D8059FA45ED0F88783F3BCF974407FD6C567A6C` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0` |
| *(内嵌)* `build/v114.0/STS2_Things.dll` | — | `51843221A8B3458D7FE3E253194E0411C7C845BDCD02750ED9B34CF2D8008F48` |
| *(内嵌)* `build/v111.1/STS2_Things.dll` | `6,617,088` | `FC2394423822D35348CC3FE627BCC8199633E5764832F2942C133B286A89C210` |

### 给安卓玩家的升级提示
请让该安卓玩家替换为本次新版 `STS2_Things-3.0.0-unified.zip`（同时确认同时开启的 11 个大型模组是否留足设备可用内存；如在 `STS2Mobile` 启动器中支持开启 GLES 着色器缓存，开启后可进一步降低首次进房编译峰值）。如替换后仍出现闪退，请补充新包日志继续排查。

---

## 六、追加排查与修复：`20:47:44` / `20:54:38` 两份 PC 5 人联机日志（21:12 CST 更新）

> **关联日志**：[godot2026-12-05T20.47.44.log](file:///c:/Users/adner/Downloads/godot2026-12-05T20.47.44.log)（`8,317` 行，`20:39:24–20:47:44`） · [godot2026-12-05T20.54.38.log](file:///c:/Users/adner/Downloads/godot2026-12-05T20.54.38.log)（`8,581` 行，`20:47:47–20:54:38`）  
> **环境**：Windows 11 / RTX 4090 / D3D12 / `v0.114.0` / 5 人联机房（`DEFECT, SILENT, REGENT, FOOL, FOOL`），`THINGS_SUN_AND_MOON_BOSS_ENCOUNTER`

### 1. 主崩溃结论：仍为 **Batch 1 修复前的旧版 `v3.0.0`**
- 两份日志均命中旧版 `NMeltingCardOverlay._ExitTree` 同步调用 `DetachBurnViewport()` → **7 参数旧签名** `RestoreCardBodyStatic(NCard, Control, SubViewportContainer, SubViewport, Control, Node, Vector2)`（现网 Batch 1 后 `_ExitTree` 已改为 `Callable.From(ResolveDeferredExit).CallDeferred()` 且 `RestoreCardBodyStatic` 为 8 参数含 `retryCount`），并同时打印旧告警 `Expected 1 CardModel.OnPlay call in OnPlayWrapper, patched 0.`（`20.47.44:201`、`20.54.38:148`）。
  - `20.47.44:8140–8317`：击杀日月 P3 Boss 触发 `ThingsSyzygyCoronaPower.ClearOwnedMeltingCards` → `NCard.ReloadOverlay` → `RemoveChildSafely` → 旧版同步 `_ExitTree` 引发 `Parameter "get_viewport()" is null` + `release_focus (!is_inside_tree)` 后进程中断退出（无 `Steamworks: shutting down`）。
  - `20.54.38:8210–8559`：拖动/打出燃蚀手牌触发 `NPlayerHand.StartCardPlay` → `Reparent` → 旧版同步 `_ExitTree` 引发 `Parent node is busy adding/removing children`、误销毁 `viewportHost` 连带释放 `NCardHighlight`，随后 `NCardHighlight.AnimFlash()` 抛出 `ObjectDisposedException`；以上均已在 Batch 1 彻底修复。
- **同期非 `STS2_Things` 外部噪声**：
  - `20.47.44:204` / `20.54.38:151`：`ThingsMpSlBridge` 缺少前置 `QuickSlAndRerollStart`（玩家装的是 `QuickSL 1.9.0`）。
  - `20.47.44:1010–1013` / `20.54.38:991`：`first byte 254` 未知非玩法消息（`L882` 显示远端装有 `BaseLib 3.4.9` / `DamageMeter` / `TeamHandView`，房主未装）。
  - `20.47.44:1120` / `20.54.38:1100`：`Nndx.Scripts.NndxVideoOverlay.BuildSpriteFrames` 重复添加 `'default'` 动画（`sts_nndx`）。

### 2. 新发现并已修复的现网联机竞态 Bug（`20.47.44:884–903`）
- **根因**：`NetHostGameService.HandshakeSucceeded` 触发 `ClientConnected` 多播事件时，先注册的原版 `LoadRunLobby` / `StartRunLobby` / `RunLobby` 若同步拒绝该客户端（如 `RunInProgress` / `NotInSaveGame` / `LobbyFull`）并调用 `DisconnectClient`，`SteamHost.CloseConnectionAndRemove` 会立即从 `_connections` 移除该 peer 并触发 `OnPeerDisconnected`。随后轮到模组订阅者：
  - [MultiplayerConfig.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Config/MultiplayerConfig.cs#L249-L295) 的 `SendToJoiningPlayer(playerId)` 直接调用 `service.SendMessage(..., playerId)`，抛出 `System.InvalidOperationException: Could not find connection for peer 76561198113179780!`。
  - [ThingsEventMinigameSync.cs](file:///d:/Things/Things-Workspace/STS2_Things/STS2_Things/Events/Minigames/ThingsEventMinigameSync.cs#L704-L711) 的 `HandleClientConnected(peerId)` 会在 `ClientDisconnected` 之后误将其从 `DisconnectedPeers` 移除。
- **修复**：新增共享守卫 `MultiplayerConfig.IsPeerStillConnected(INetHostGameService, ulong)`（校验 `host.NetHost.IsConnected` + `ConnectedPeerIds` / `NetHostGameService.ConnectedPeers`，保留无传输层测试桩兼容），在 `SendToJoiningPlayer` 发包前后校验并对瞬时断线 `InvalidOperationException` 打 `Warn` 兜底；同步在 `ThingsEventMinigameSync.State.HandleClientConnected` 接入同一守卫。
- **回归测试**：[ConfigNetworkFakes.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/ThingsConfigProbe/ConfigNetworkFakes.cs) 新增跨版本 `ConfigFakeHostTransport`（`#if STS2_V113_1` 兼容 3/4 参 `DisconnectClient`），[MultiplayerConfigChecks.cs](file:///d:/Things/Things-Workspace/STS2_Things/tools/ThingsConfigProbe/MultiplayerConfigChecks.cs#L156-L180) 模拟先序订阅者以 `RunInProgress` 同步踢出 `76561198113179780`，断言 0 异常、0 发包且正常连入 peer 仍能收到快照。

### 3. 追加验证与最新成品包（`21:12 CST`，含工作区 `20:19–20:49` 并行想象之兽更新与 `20:51:12` 共用 PCK）
- `build-all.ps1 -Configuration Release -SkipPck -SkipBehaviorProbe -SkipVisualProbe` + `build-unified.ps1`：`v111.1` / `v114.0` / `BaseLibBridge` / `Bootstrap` 全 **0 警告 / 0 错误**；`UnifiedPackageProbe` PASS（`v111.1: 511 models` / `v114.0: 521 models`）；已同步 `build/v114.0/STS2_Things.pck` 至 `build/v111.1/STS2_Things.pck`。
- `ThingsConfigProbe`（`v114.0` & `v111.1`）：**0 警告 / 0 错误**，全部断言通过（含 `rejected-peer guard`、`BUGFIX_REGRESSIONS_PASS groups=11`、`Things config probe: PASS`；仅脚本正则误匹配原版 `[WARN] Warning: Packet writer is growing from 1024 bytes to 2048 bytes!`，日志其余 0 报错）。
- `StainedGlassSparrows`（`v114.0`, `gl_compatibility`）在合并最新构建上复测：**0 警告 / 0 错误**，`PASS (refract=19/40)`（确认先前的 `NJourneyCorridorBackground` 与 `journey_tyndall_rays.gdshader` 修复未被并行修改覆盖）。

| 最新成品文件（`dist/v3.0.0/`） | 大小（Bytes） | SHA-256 |
| --- | ---: | --- |
| `STS2_Things-3.0.0-unified.zip` | `430,478,526` | `A5BA8D1D101AF2701A3735F1ACDDBEF8CB587B640EC6656FF67D0750DCF97E2B` |
| `STS2_Things.json` | `297` | `96FF9F131FAE834712230A25915846D2C68A10FF7788A6FEFA1FDFC0784B4972` |
| `STS2_Things.dll` | `13,412,352` | `D5360A76CC348E4B9A33E0AEB14F0942D6B0474B03501894B47023BCB89886CD` |
| `STS2_Things.pck` | `819,945,368` | `4643D0F28495337BE0D4C948383A7D948815273ECED9D54637BAE6EAECEAC873` |
| `STS2_Things.BaseLibBridge.dll` | `18,432` | `32A617F6E1F39E76A1498058CEC0C1AE93CC5E26DF1DA7A97D7508B86FB77EA0` |
| *(内嵌)* `build/v114.0/STS2_Things.dll` | `6,721,024` | `C626FC31CF2B104630577065F58035CC20CF75A105CB4325812AC603126A66C1` |
| *(内嵌)* `build/v111.1/STS2_Things.dll` | `6,673,920` | `421F97924DD742165C554159130484A73073B2480D90AC84FEB750DBA207CD4D` |
