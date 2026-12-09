# STS2_Things 配置说明（`v3.0.5+`）

本模组提供原生四页签可视化配置界面（**常规 / 遭遇 / 遗物与药水 / 事件**），配置统一保存在
`user://mod_configs/STS2_Things.cfg`（JSON 字符串键值，Schema `v5`；Windows 下通常位于
`%APPDATA%\SlayTheSpire2\mod_configs\STS2_Things.cfg`），首次启动自动生成，读取遇到瞬时 IO/权限异常时不覆写磁盘，JSON 损坏时自动备份并回退默认值。

> **当前规模（共 381 项配置键，379 项随房主联机同步 + 2 项仅本地设置；零新增键，完全兼容既有 `SchemaVersion 5` 与联机协议 `Protocol 3`）**：
> 系统与章节开关 `12` 项 · Boss `10` 位（启用/强制/权重 `0–1000`/数值 `50–300%`）· 非 Boss 遭遇 `44` 组（启用/权重/数值，含列车 6 组加权抽取）· 事件 `81` 个（启用/权重，征程长廊 `18` 与列车专属 `9` 分组展示）· 职业牌 `5` 张（+总开关）· 药水 `25` 瓶（+总开关）· 涅奥起始遗物 `3` 件。
>
> **快捷配置工具**：
> - **配置共享码（常规页）**：`THINGS1:<base64url>` 稀疏差异编码（Deflate 压缩 + IEEE 802.3 CRC32 校验），**仅导出/导入 379 项联机同步玩法与内容配置**，绝不覆盖本地手机模式与低性能模式；支持带聊天前后缀/换行文本自动提取、未知未来键优雅跳过、剪贴板一键复制与空框/刚导出码直读剪贴板导入；联机队员仍可导出房主当前生效配置，但锁定态禁止导入。
> - **一键开关本模组全内容（常规页）**：提供 `一键全开 / 一键全关` 与实时计数徽章（`已开启 X / 176`），原子切换全部 `176` 项内容/玩法启用开关（2 幕 + 10 Boss + 44 遭遇 + 81 事件 + 6 卡牌开关 + 26 药水开关 + 3 涅奥起始遗物 + 3 扩展玩法 + 1 自定义音乐）；全关时同步清空 `BossOnlyModBosses`、`FeatureGuaranteedDepthsEnabled`、`FeatureGuaranteedJourneyEnabled` 及 10 项 `Boss*Forced` 以防冲突裁决强行拉起，并严格保留 `FeatureDefensiveEngineGuardsEnabled`、2 项本地设备模式以及全部 `135` 项权重与 `54` 项倍率数值。
> - **全部遭遇总缩放（遭遇页）**：在遭遇页顶部提供 `50%–300%`（步进 `5%`）原生滑块 + `75% / 100% / 125% / 150% / 200%` 快捷预设 + `恢复 100%`，一键批量写入全部 `54` 项 `*StatPercent`（10 Boss + 44 遭遇）后仍可右键单卡微调；各项不一致时徽章自动展示 `自定义 (min%–max%)`。

## 四套入口（共用同一原生配置页与同一文件）

| 入口 | 条件 | 说明 |
|---|---|---|
| **原版设置 → 模组设置（推荐）** | 无需任何前置 | 原生嵌入 `NSettingsScreen` 常规页，直接打开 `NThingsSettingsSubmenu` 四页签可视化面板 |
| **BaseLib 模组设置** | 已安装 BaseLib | 由可选桥 `STS2_Things.BaseLibBridge.dll` 提供启动器卡片并跳转至同一原生面板 |
| **RitsuLib 设置页** | 已安装 RitsuLib | 经零依赖 `AssemblyMetadata` 互操作提供启动器按钮并跳转至同一原生面板 |
| **手动编辑文件** | 无需配置库 | 退出游戏后编辑 `STS2_Things.cfg`，下次启动加载 |

### 常规页系统与章节开关（Tab 0）

| 键 | 默认 | 联机同步 | 说明 |
|---|---|---|---|
| `FeatureCustomBgmEnabled` | `true` | 是（局内可实时切换） | 启用模组自定义 Boss/章节音乐；关闭恢复原版音乐，保留战斗音效 |
| `ActDepthsEnabled` | `true` | 是 | 启用第二幕「深处」；关闭后不再随机进入并自动关闭 `FeatureGuaranteedDepthsEnabled` 与防连歪保底（不影响既有存档） |
| `FeatureGuaranteedDepthsEnabled` | `false` | 是 | 第二幕固定为「深处」（自动启用 `ActDepthsEnabled`，保留原版 RNG 消费顺序） |
| `ActJourneyEnabled` | `true` | 是 | 启用第三幕「征程」；关闭后不再随机进入并自动关闭 `FeatureGuaranteedJourneyEnabled`（不影响既有存档） |
| `FeatureGuaranteedJourneyEnabled` | `false` | 是 | 第三幕固定为「征程」（自动启用 `ActJourneyEnabled`，保留原版 RNG 消费顺序） |
| `BossOnlyModBosses` | `false` | 是 | 对应地图仅从已启用的本模组 Boss 中抽取（无可用项时回退原版池） |
| `FeatureMerchantBargainEnabled` | `true` | 是 | 商人猜拳讨价还价 |
| `FeatureCrossroadsEnabled` | `true` | 是 | 地图金币横路（每幕最多 3 条 50/75/100g 付费同层捷径；新开局生效，既有存档保留账本） |
| `FeatureJourneyCombatPropsEnabled` | `true` | 是 | 第三幕「征程」战场可破坏背景物件与地面拾取物 |
| `FeatureDefensiveEngineGuardsEnabled` | `true` | 是 | 防御性 UI 与生命周期防崩保护 |
| `FeatureMobileModeEnabled` | `false` | 否（仅本地） | 手机模式触屏适配（独立调参按钮、长按提示、小游戏触屏键） |
| `FeatureLowPerfModeEnabled` | `true` | 否（仅本地，局内可实时切换） | 第三幕「征程」低性能模式（`v3.0.4` / `SchemaVersion 5` 起默认开启，旧版存档一次性迁移；后续手动关闭严格保留）：切换 `19` 套轻量着色器、零全屏 `BackBufferCopy`/`hint_screen_texture` 回读、按需加载与流式淘汰贴图、适度缩减粒子；桌面端完整保留 8 态想象之兽死亡闪回（移动端按已访形态）、零回读 ASCII CRT 弧面外框/消磁波纹、休整室暖流微光、ASCII 舞台装饰与燃蚀牌真实透明烧孔；Android/移动 GPU 自动启用 |

> 下方历史 v1.x 详细键值说明供参考；完整单一来源请以 `STS2_Things/Config/ThingsModConfig.cs` 与 `ThingsSettingsCatalog.cs` 为准。

---

## 三套配置入口（同一份文件）

| 入口 | 条件 | 说明 |
|---|---|---|
| **游戏内配置页（BaseLib）** | 已订阅并启用 BaseLib | BaseLib 的"模组设置"页出现「尖塔：琐事」，由可选桥 `STS2_Things.BaseLibBridge.dll` 提供（随包安装，无 BaseLib 时不被加载） |
| **游戏内配置页（RitsuLib）** | 已订阅并启用 RitsuLib（v0.5.12+） | RitsuLib 设置页出现「尖塔：琐事」页，经零依赖互操作契约注册 |
| **手动编辑文件** | 无需配置库 | 退出游戏后编辑 `STS2_Things.cfg`，下次启动加载 |

BaseLib 与 RitsuLib **都不是前置依赖**；两者都未安装时模组以默认配置独立运行。
模组本身从不引用两个库（无编译期依赖，源码审计强制校验）。

### 显示语言

两套配置页的显示语言跟随游戏语言自动切换：游戏为简体中文（`zhs`）或繁体中文（`zht`）时
显示中文，其余语言回退英文。BaseLib 标签经游戏 `settings_ui` 表解析（缺键自动回退
`eng` 表）；RitsuLib 文本映射使用游戏语言码 `zhs`/`zht`/`en`。

## 可配置项

### 背景音乐

| 键 | 默认 | 说明 |
|---|---|---|
| `FeatureCustomBgmEnabled` | true | 启用模组指定的 Boss 音乐；关闭后恢复原版地图音乐，保留战斗音效 |

六个 Boss 共用此开关，包含墓潮蛞蝓的 WAV 音乐和其余 Boss 的 FMOD 曲目。
战斗中切换也会生效：关闭时停止当前模组音乐并恢复原版曲目，重新开启时恢复当前 Boss 音乐与阶段参数。联机时由房主操作，队员自动跟随。

### 章节

| 键 | 默认 | 说明 |
|---|---|---|
| `FeatureGuaranteedDepthsEnabled` | false | 开启后，第二幕固定为「深处」，不再与「蜂巢」随机抽取；保留原版随机数消费顺序，新开局生效，多人时由房主设置决定 |

### 遭遇战·Boss（启用 + 强制 + 权重）

| 键 | 默认 | 说明 |
|---|---|---|
| `BossOriginFogmogEnabled` / `BossOriginFogmogForced` | true / false | 始源雾菇（Overgrowth） |
| `BossScaleBeetleEnabled` / `BossScaleBeetleForced` | true / false | 放缩巨甲虫（Overgrowth） |
| `BossGravetideSlugEnabled` / `BossGravetideSlugForced` | true / false | 墓潮蛞蝓（Underdocks） |
| `BossTheLegacyEnabled` / `BossTheLegacyForced` | true / false | 腐化之遗（Underdocks） |
| `BossBowlbugProgenitorEnabled` / `BossBowlbugProgenitorForced` | true / false | 盛碗虫族母（Hive） |
| `BossCaveGodEnabled` / `BossCaveGodForced` | true / false | 活体巨岩（Hive / Depths；强制项只参与 Hive 的互斥选择） |
| `BossOnlyModBosses` | false | 对应地图仅从本模组可用 Boss 中抽取 |


- `Enabled=false`：该 Boss 从对应 Act 的遭遇池与 Boss 候选移除（不会随机到）。
- `Forced=true`：对应地图幕末**必定遭遇**该 Boss，包括已发现该 Boss 的存档；优先于权重与仅模组模式，且隐含 `Enabled=true`。
- `BossOnlyModBosses=true`：Overgrowth、Underdocks、Hive 分别只抽取上表对应的两个模组 Boss，不把 Boss 移到其他地图。若两者都禁用或权重为 0，则回退原有可用 Boss 池，避免空池。
- 双 Boss 规则下，优先选择其他可用 Boss；若强制/仅模组筛选后只剩一个，就再次遭遇它，保留第二场战斗。
- **冲突规则**：同一 Act 的 Boss 槽位最多一个强制项。加载配置或写入时自动裁决——
  规范顺序（上表顺序）先到先得，其余强制项降级为普通启用，并记录警告；
  两套配置页中同槽位的后续强制开关也会被隐藏（BaseLib `[ConfigVisibleIf]` /
  RitsuLib `visibleWhenMethod`）。

### 出现权重

七个滑块范围均为 **0–1000**，默认 **100**。`0` 表示不出现，`100` 表示默认权重，`200` 表示两倍权重。
这是相对权重，不是固定出现概率：只有两个候选且权重为 200 与 100 时，前者被抽中的概率为 2/3。
原版及其他模组的候选保持原有权重。关闭 `Enabled` 也会移除该候选；强制 Boss 的权重即使为 0，仍按强制设置出现。

| 键 | 对应内容 |
|---|---|
| `BossOriginFogmogWeightPercent` | 始源雾菇 |
| `BossScaleBeetleWeightPercent` | 放缩巨甲虫 |
| `BossGravetideSlugWeightPercent` | 墓潮蛞蝓 |
| `BossTheLegacyWeightPercent` | 腐化之遗 |
| `BossBowlbugProgenitorWeightPercent` | 盛碗虫族母 |
| `BossCaveGodWeightPercent` | 活体巨岩 |
| `EncounterSoulRoesWeightPercent` | 灵魂鱼子团（精英） |

自定义 Boss 权重或仅模组模式生效时，原版的“优先发现未见 Boss”不会覆盖抽取结果。
默认配置保留原版的发现顺序与随机数消费方式。
精英使用非默认正权重时，按权重重复抽取，并保留原版避免连续相同遭遇/标签的规则；因此较高权重也不保证连续出现。
默认权重、权重为 0 或地图中没有灵魂鱼子团时，沿用原版精英抽取方式。

### 遭遇战·其他

| 键 | 默认 | 说明 |
|---|---|---|
| `EncounterSoulRoesEnabled` | true | 灵魂鱼子团（Underdocks 精英） |
| `EncounterQuirkyHopperEnabled` | true | 怪癖草蜢（Hive 遭遇；同时控制其偷窃奖励策略） |

### 事件

| 键 | 默认 | 说明 |
|---|---|---|
| `EventRobberyFakeMerchantEnabled` | true | 假商人抢劫（Overgrowth/Underdocks） |
| `EventBackroomsEnabled` | true | Backrooms（Overgrowth/Underdocks） |
| `EventMedusaEnabled` | true | 美杜莎（Hive） |
| `EventCuttingItCloseEnabled` | true | 命悬一线（Overgrowth/Underdocks） |
| `EventRelicWorkshopEnabled` | true | 遗物修补摊（深处） |
| `EventPotionTastingEnabled` | true | 药水试饮会（深处） |
| `EventNarrowGateEnabled` | true | 窄门（深处） |

### 商人猜拳

| 键 | 默认 | 说明 |
|---|---|---|
| `FeatureMerchantBargainEnabled` | true | 商人处的猜拳讨价还价小游戏（v107.1／v111；多人由房主决定，各玩家独立交易） |

### 涅奥起始遗物

| 键 | 默认 | 说明 |
|---|---|---|
| `NeowRelicCurseRemoverEnabled` | true | 诅咒清除器（涅奥起始选项） |
| `NeowRelicWhiteFlagEnabled` | true | 白旗（涅奥起始选项） |
| `NeowRelicMagicGloveEnabled` | true | 魔法手套（涅奥起始选项） |

> 说明：卡牌、事件遗物（杏仁水、美杜莎之发）与附魔（分裂、虚无）**不是**可配置项——
> 它们是事件/遗物/附魔内容的一部分，随所属事件与遗物启用。

## 生效时机与限制

- 游戏内修改会更新共享内存配置。Boss 筛选和权重在**下一次幕的房间生成时**生效；已经生成的地图、遭遇队列和存档不重新抽取。原版可能提前生成后续幕，测试配置建议开始新局。
- 音乐开关在当前战斗中也可生效。手动编辑文件需重启游戏加载。
- 禁用内容**不改变 ModelId 与存档/联机 ABI**：模型仍被 ModelDb 发现（只不进池），旧存档与
  联机哈希保持稳定。
- 联机配置由房主同步，队员无需手动保持本地配置一致。具体规则见下一节。

## 多人配置权限

- 房主决定全部设置，包括音乐、Boss 筛选、出现权重、事件、商人猜拳和涅奥选项。
- 新局在准备界面接受房主修改，开局前通过游戏可靠通道发送最终配置，然后各端开始生成房间。玩法配置在本局内锁定，防止中途改变随机数或奖励规则。
- 读档时采用房主打开存档前的配置并锁定；已经保存的地图和遭遇队列不重抽。进行中的游戏发生断线重连时，队员重新取得该局已锁定的配置。
- 音乐由房主在局内实时调整并同步给队员，音效保留。
- 队员的个人设置文件始终保留；断开、取消加入、退出房间或返回单人模式时恢复自己的设置。BaseLib 的延迟保存也不会把房主临时配置写进队员的文件。
- BaseLib 将不可编辑的控件置灰；RitsuLib 隐藏不可编辑的控件，设置页保留权限说明。底层写入也会校验权限。
- 所有玩家须使用相同游戏版本及 **1.10.2 或后续相同构建**的模组。此次增加网络消息，版本号同步升级，让原版握手阻止与旧包混连。配置不兼容或缺少最终房主配置时停止进入游戏，不退回各自设置继续运行。

## 文件格式与升级

为与 BaseLib 的文件读取器兼容，保存时统一使用 JSON 字符串值，例如
`"FeatureCustomBgmEnabled": "False"`、`"BossScaleBeetleWeightPercent": "200"`。
旧版的布尔值、数字和字符串值都可读取，已有偏好会保留，新增键补入默认值。
权重会限制在 0–1000 之间，非法值使用默认值。两套配置页同步共享状态，延迟保存不会覆盖另一入口的修改。

## 校验

- `scripts/verify_project.py` 校验：键常量表（单一来源）与 BaseLib 桥属性名、
  RitsuLib schema 引用、`settings_ui` 本地化键（`STS2_THINGS-<SLUG>.title`，eng+zhs）三者一致；
  Config/ 集成层禁止编译期引用两个库。
- 探针：`tools/ThingsConfigProbe` 验证迁移、限值、实际房间生成、指定 Boss、空池回退、双 Boss、权重统计、种子复现和音乐开关；
  `tools/BaseLibBridgeProbe` 验证真实 BaseLib 的即时写入、反向同步和共享文件；
  `tools/RitsuLibInteropProbe` 验证真实 RitsuLib 注册后生成的七个滑块及新开关绑定。
- 多人配置探针额外验证权限、数据包往返、冲突配置下的房间/RNG 一致性、锁定、音乐、重连、退出恢复与文件隔离。
- `scripts/test-config-network.ps1` 启动三个隔离 Godot 进程，通过真实 ENet 通道检查房主与两个队员的一致性、消息时序、音乐同步和实际断线重连。
