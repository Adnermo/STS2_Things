# 第三幕精英《我（瓦库之余孽）》方案 1A 重铸交付（先控鬼手 + 2 攻配额反扑 + 牌库去消耗螺旋 + 双态紫标意图）

- **日期**：`2026-12-08`
- **需求来源**：玩家实机反馈 `v3.0.5` 存在四大痛点：① 进阶段瞬间头顶跳出 `64`（A0）/ `78`（A9）超高攻击数字且「每打一张只降一点」；② 先出完自己牌再切入鬼手等于彻底盲防，抽 4–5 攻单回合掉 50 血；③ 14 张消耗技能导致中后期牌库被压缩成 63.6% 纯攻；④ 待定反扑与正常排入攻击在头顶视觉上无法区分。同步合入 F2 分流转交的 **`PaelsEye` 额外回合 `RoundNumber` 门控需求**（报告 `b2f90420`）。
- **交付边界**：未改版本号（保持 `3.0.5`）、未覆盖 Steam `mods/`、未重打 `dist/` 统一包、未推送远端仓库。

---

## 1. 四维重构方案与核心变动

### 1.1 方案 1A：双阶段顺序反转（先操控鬼手 → 再打玩家真实牌组）
- **自动切入 Phase 1（操控鬼手）**：在 [`VakuuRemnantPatches.cs`](../../STS2_Things/Hooks/VakuuRemnantPatches.cs) 新增 `EnterMonsterPhaseAfterAutoPrePlayPatch`（`Hook.AfterAutoPrePlayPhaseEntered` Postfix），严格晚于原版开局能量重置、固有抽牌、充能球、`Mayhem` 及瓦库自身遗物 `WhisperingEarring` 自动出牌（确保这些效果全部作用于玩家真实手牌），又早于 `PlayerTurnPhase.Play` 与按钮激活。
- **Phase 1 → Phase 2 平滑切换**：耗尽怪物能量（或卡费无牌可打）后，点击底部 **`开始出牌`（`Play Hand`）** 按钮，由 `EndPlayerTurnActionGuardPatch` 拦截第一次 `EndPlayerTurnAction`，一次性锁定鬼手意图与反扑、无损还原玩家真实四牌堆与真实能量、并切回原生 `结束回合` 按钮。玩家随后在 Phase 2 **看清全部鬼手最终意图**再决定如何攻防。
- **清理冗余与边界闭环**：
  - 删除旧顺序才需要的 `VoidFormSuppressDirectEndTurnPatch` / `VoidFormEnterMonsterPhasePatch`（Phase 2 打出 `虚空形态` 直接自然结束回合）。
  - 新增 `EndTurnButtonTurnStartedSyncPatch`（`NEndTurnButton.OnTurnStarted` Postfix），防止开局事件覆盖 Phase 1 按钮文字与锁灰状态。
  - [`ThingsVakuuCommandCards.cs`](../../STS2_Things/Cards/ThingsVakuuCommandCards.cs) 的 `ApplyHandVulnerableAsync` **移除 `SkipNextDurationTick = true`**（因 Phase 2 紧接在本回合内执行，1 层易伤现精确覆盖本回合 Phase 2 并在敌方回合末自然消退）。
  - [`ThingsVakuuProxyPower.cs`](../../STS2_Things/Powers/ThingsVakuuProxyPower.cs#L596-L625) 的 `OnCreatureDeathAsync` 修复了「唯一/最后一只鬼手在 Phase 1 中途阵亡时 `IsOverOrEnding` 为真导致未立刻还原真实牌堆」的边界。
  - **额外回合（`PaelsEye` / `ExtraTurnPower` / `AmbergrisPower`）`RoundNumber` 门控**：`ThingsVakuuProxyPower` 改用 `_lastMonsterPhaseRoundNumber`、`ThingsVakuuRemnant.BeforeSideTurnStart` 改用 `_lastResetRoundNumber`（仅在 `AfterSideTurnEnd(Enemy)` 后清零），确保触发额外回合（同 `RoundNumber`、跳过敌方回合）时不重复进入鬼手阶段，且完好保留单人/多人全队鬼手已编排意图。

### 1.2 「2 攻配额」本能反扑 + 隐藏未耗能进场恐吓
- 在 [`ThingsVakuuProxyPower.cs`](../../STS2_Things/Powers/ThingsVakuuProxyPower.cs) 新增每回合计数 `CommandAttacksPlayedThisTurn` 与定额 `BacklashAttackQuota = 2`：
  - **未打出攻击反扑**：每张 `10`（A9+ `12`）点，但至多计 **`min(手牌未打攻击数, max(0, 2 - 本回合已打攻击指令数))`** 张。只要本回合打出 2 张攻击指令，哪怕手牌还剩 2–3 张攻击，反扑直接归 **`0`**；进场瞬间头顶最高只显示 **`20`（A0）/ `24`（A9）**，彻底消灭 `64`/`78`/`90` 恐吓与 50+ 核爆。
  - **剩余能量反扑**：由 `8/10` 回调至 **`6`（A9+ `7`）** 点，且在仍可出牌（按钮锁定）期间**不再计入头顶实时预览**，仅在被迫卡费解锁或提交结算时计入（`includeEnergyWhileBlocked: true`），多人沿用 `2–4P` `1/N` 四舍五入、`5P+` 向下取整 `≥1`。

### 1.3 36 张指令牌库结构平衡（去消耗死亡螺旋）
- 保持 **36 张牌 / 全部 28 个独立 `CardModel`**（零模型增删、100% 存档兼容）：
  - 攻击组合由 6 张 2 费压至 5 张 2 费：**`震慑打击` `×2 → ×3`**、**`卡牌风暴` `×2 → ×1`**，并微调两张 2 费高伤毛刺：**`护身打击` `16/19 → 15/18`**（格挡维持 `12/14`）、**`猛拍` `24/28 → 22/26`**。
  - 移除 **`护身符`（`ThingsVakuuSealedWard`）** 与 **`死守`（`ThingsVakuuBrittleBastion`）** 的 `消耗` 关键词（非消耗技能 `8 → 10` 张，消耗技能 `14 → 12` 张），牌库理论极限攻击占比从 `63.6%` 降至 `58.3%`，实盘第 6–8 回合稳在 **`45–47%`**。

### 1.4 视觉与文本清晰区分
- 在 [`ThingsVakuuRemnant.cs`](../../STS2_Things/Monsters/ThingsVakuuRemnant.cs#L1157-L1251) 以 `InstinctiveBacklashIntent : SingleAttackIntent` 替换匿名 `UnpoweredSingleAttackIntent`：
  - 新建双语 [`localization/zhs/intents.json`](../../STS2_Things/localization/zhs/intents.json) 与 [`localization/eng/intents.json`](../../STS2_Things/localization/eng/intents.json)（各 6 键）：区分 **「本能反扑（待定）」**（淡紫 `[color=#D9A6FF]{Damage}[/color]`，悬停写明剩余需打攻击配额与未耗能量）与 **「本能反扑」**（紫红 `[color=#FF78B8]{Damage}[/color]`，Phase 2 已锁定提示）；覆写 `GetAnimation` 返回原生 `"attack_1".."attack_5"` 防止 `IntentAnimData` 查表异常。
  - 在 [`VakuuRemnantPatches.cs`](../../STS2_Things/Hooks/VakuuRemnantPatches.cs) 新增 `TintVakuuBacklashIntentPatch`（`NIntent.UpdateVisuals` Postfix，复用节点前先复位 `Colors.White`），分别对 `_intentSprite` 着淡紫 `(0.76, 0.50, 1.0, 0.90)` 与紫红 `(0.96, 0.44, 0.84, 1.0)`。
  - 同步更新双语 `powers.json`、`monsters.json`（开局台词 *「先替我出招……再打你自己的牌。」*）与 `intentgraph.json`。

---

## 2. 蒙特卡洛仿真对照（`3,000` 局 × `6–8` 回合，真实策略）

![瓦库之余孽 v3.0.5 → 方案 1A 四联仿真对照](../previews/vakuu-1a-rework-20261208.png)

| 指标 | A0 `v3.0.5` | A0 **方案 1A** | A9 `v3.0.5` | A9 **方案 1A** | 变化解读 |
| :--- | :---: | :---: | :---: | :---: | :--- |
| 进场头顶反扑预览 `p90 / 上限` | `54 / 82` | **`20 / 20`** | `66 / 100` | **`24 / 24`** | 彻底消除 `64/78` 视觉恐吓 |
| 实际回合均伤 `DPT` | `20.69` | **`16.78`** | `25.13` | **`20.27`** | 搭配格挡/减益/状态保持精英压迫 |
| 伤害 `p90 / p99` | `38 / 51` | **`27 / 37`** | `45 / 61` | **`32 / 43`** | 尾部方差大幅收敛 |
| `≥40` / `≥50` 伤极端回合占比 | `8.1% / 1.4%` | **`0.5% / 0.1%`** | `15.9% / 5.5%` | **`2.1% / 0.2%`** | `50+` 暴毙回合几乎清零 |
| 玩家防御视野 | 先打牌后看鬼手（盲防） | **先控鬼手后打牌（明牌防）** | 先打牌后看鬼手（盲防） | **先控鬼手后打牌（明牌防）** | 回归杀戮尖塔核心攻防决策 |

---

## 3. 构建产物哈希、双版本真机验证与边界

### 3.1 隔离构建产物（未安装至 Steam `mods/`）

| 产物 | 字节数 | SHA-256 |
| :--- | ---: | :--- |
| `build/v114.0/STS2_Things.dll` | `7,481,344` | `150CEADDD8182D7514F1A48B99841AC7E72798F3B5F29A1860FF320167DD7E17` |
| `build/v111.1/STS2_Things.dll` | `7,442,944` | `F5F66D0C5BA3AEDD2AD086751BC244CFECFF06F727B8A2B797E079032F50F446` |
| `build/{v114.0,v111.1}/STS2_Things.pck`（共用全量导出） | `669,456,696` | `8E2BAED2771E2D41AA4295A9C081ED914A67CD63F8763466AAD6E74C7D44B611` |

### 3.2 全部验证门禁
- **双语本地化审计（`sts2_localization_audit`）**：`intents.json`（6 键）、`powers.json`（444 键）、`monsters.json`（546 键）、`intentgraph.json`（400 键）全部 **`valid: true, 0 issues`**，LF 无 BOM；Godot 导出日志证实双语 `intents.json` 已打包入 PCK 且真机合并进原版词库。
- **项目与资源门禁**：`verify_project.py --pck` **`PASS`**；`godot-import.log` & `godot-export.log` **`0 ERROR / 0 WARNING / 0 SCRIPT ERROR`**；`verify_pck.gd` **`PASS`**；双版本 `dotnet build -c Release -t:Rebuild` **`0 警告 / 0 错误`**；双版本 `verify-harmony-targets.ps1` 均 **`PASS (3.0.5.0, SavedProperty 47 types)`**。
- **双版本全套 27 组原生探针（`scripts/test-vakuu-remnant.ps1`，显式指向终版 `build/{ver}/STS2_Things.{dll,pck}`）**：
  - `v114.0`：`rc=0`、`stderr=0 B`、**`VakuuRemnant probe: PASS (1197 assertions)`**
  - `v111.1`：`rc=0`、`stderr=0 B`、**`VakuuRemnant probe: PASS (1196 assertions)`**（双版合计 **`2,393`** 项断言，含 5 组新增回归：4–5 攻配额封顶与双态 `InstinctiveBacklashIntent`、`WhisperingEarring` 先于 Phase 1 执行、1P/2P 鬼手中途阵亡即时退场、1P/2P `PaelsEye` 额外回合 `RoundNumber` 门控与意图保留、Phase 2 易伤 1 回合时效与回合末兜底还原）

### 3.3 诚实边界与动效说明
- 本轮为纯机制、回合流程、意图着色与本地化/探针改造，未改动任何 Spine 骨骼动画或贴图，按规范无需录制 `.gif`，以 2 节四联仿真对照图验收。
- `NIntent.UpdateVisuals` 与 `NEndTurnButton.OnTurnStarted` 补丁已在双版 `HarmonyTargetProbe` 通过签名与目标解析，实际战斗节点着色效果基于静态源码核对与 headless 断言验证，尚未另启带桌面窗口的实机对局截屏。
- 仅修改 `STS2_Things/{Powers/ThingsVakuuProxyPower,Monsters/ThingsVakuuRemnant,Cards/ThingsVakuuCommandCards,Hooks/VakuuRemnantPatches}.cs`、双语 `localization/{zhs,eng}/{intents,powers,monsters,intentgraph}.json`、`tools/VakuuRemnantProbe/VakuuRemnantProbeNode.cs` 及本次交付文档/图表；未触碰任何无关文件、版本号（`3.0.5`）、`dist/` 或 Steam `mods/`。
