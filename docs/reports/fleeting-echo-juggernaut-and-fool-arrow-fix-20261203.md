# 2026-12-03 玩家反馈修复报告：余影魔「借影」×「势不可挡」无限循环 与 人面塔愚者箭矢异常拉伸

## 一、问题概览与根因定位

### 1. 二层「余影魔」× 战士「势不可挡」无限循环（多人主机无响应）

- **玩家反馈**：对二层怪物余影魔（`ThingsFleetingEcho`）造成伤害时，其能力「借影」（`ThingsBorrowedShadowPower`）会给予等量格挡；当铁甲战士拥有「势不可挡」（`JuggernautPower`）时，获得格挡会立刻再次造成伤害 → 再次触发借影给予格挡 → 无限嵌套递归。联机 4 人局中余影魔血量翻倍至 `4,795 HP`，快速模式下会在单帧内同步递归结算近千次，直接导致主机卡死无响应。
- **根因**：
  - 原版 `JuggernautPower.AfterBlockGained` 在每次玩家获得格挡时以 `ValueProp.Unpowered`、`dealer = Owner` 对随机敌人造成伤害。
  - `ThingsBorrowedShadowPower.GiveBlock` 缺少重入保护，并且使用 `fast: true` 调用 `CreatureCmd.GainBlock`。在快速 / 瞬间模式（`FastModeType.Fast` / `Instant`）下，`Cmd.CustomScaledWait(0f, 0.03f)` 零帧让出，整条递归链在单帧调用栈内同步跑穿，直到余影魔血量归零。
  - 余影魔原始设计文档（`docs/archive/fleeting-echo-design.md`）明确要求「借影自身不会因获得格挡再次触发」；同时排查了全库其余全部 Power / Relic / Monster / Card，确认仅有 `ThingsBorrowedShadowPower` 存在伤害↔格挡递归闭环。

### 2. 人面塔 Boss 愚者（Fool）箭矢被异常横向拉长

- **玩家反馈**：愚者向第二章 Boss 人面塔（`ThingsHumanFaceTowerBossEncounter`）悲叹面（`ThingsHumanFaceTowerLament`）射出箭矢后，插在石面上的箭矢被严重横向放大拉长，几乎横穿整个左半屏幕。
- **根因**：
  - `STS2_Things/animations/monsters/human_face_tower/human_face_tower.spjson` 中，挂点骨骼 `ARROW_HIT_F1`（悲叹）、`ARROW_HIT_F2`（壁垒）、`ARROW_HIT_F3`（讥讽）在 setup pose 中硬编码了 `"scaleX": 4.1667`（试图抵消父骨骼 `f{1..3}_lat_4_2` 在装配姿态背面的 `scaleX: 0.24`）。
  - 但在 Spine 4.2 中，各正面定格动画 `hold_slot_1` / `hold_slot_2` / `hold_slot_3` 的 `scale` 轨道已经将父骨骼乘以 `4.167`，把正面中心时的父骨骼缩放还原到了 `0.24 × 4.167 = 1.00008`。叠加子骨骼的 `4.1667` 后，插在 F1/F2/F3 上的箭矢水平缩放变成了 `1.00008 × 4.1667 = 4.1670`（而垂直保持 `1.0`），直接把箭矢横向拉长 `4.17` 倍；仅怒面（`ARROW_HIT_F0`）因无 `scaleX` 覆写而表现正常。
  - 同步巡检全库 76 个怪物 `.tscn`、全部 `.spjson` 骨架和全部箭矢挂载代码：仅 `ARROW_HIT_F1..F3` 存在非单位 setup 缩放；顺带补齐了 `FoolArrowTargetabilityPatch.CustomMonsterBoneCandidates` 对 3 个无槽位怪物（`hanging_cocoon`、`dining_cart`、`teapot_hermit_crab`）的核心骨骼候选（`body_root`、`shell_core`、`cart_base`），避免回退到脚底 `root`。

---

## 二、修复内容

| 文件 | 修改说明 |
| --- | --- |
| `STS2_Things/Powers/ThingsBorrowedShadowPower.cs` | 引入 `AsyncLocal<int> GivingBlockDepth` 重入深度守卫，在 `GiveBlock` 入口拦截 `depth > 0` 的递归调用，并用 `try/finally` 包裹 `Flash` / VFX / `CreatureCmd.GainBlock`（同时覆盖直接伤害、末日、中毒三条入口，且跨 `Normal` 模式异步 `await` 帧切换与 `Fast`/`Instant` 同步递归均生效）。 |
| `STS2_Things/animations/monsters/human_face_tower/human_face_tower.spjson` | 移除 `ARROW_HIT_F1`、`ARROW_HIT_F2`、`ARROW_HIT_F3` 骨骼的 `"scaleX": 4.1667` 覆写，使四面挂点骨骼与 `ARROW_HIT_F0` 一致保持单位缩放 `(1.0, 1.0)`。 |
| `tools/HumanFaceTowerRig/build_rig.py` | 同步补充生成 `ARROW_HIT_F0..F3` 单位缩放骨骼与 `ARROW_HIT_F{0..3}_BACK` / `ARROW_HIT_F{0..3}_FRONT` 插槽，防止后续重新构建人面塔骨架时丢失或引入缩放覆写。 |
| `STS2_Things/Hooks/FoolArrowTargetabilityPatch.cs` | 在 `CustomMonsterBoneCandidates` 中位于 `root` 前补入 `body_root`、`shell_core`、`cart_base`。 |
| `scripts/verify_project.py` | 新增静态守卫：扫描全库所有 `.spjson`，禁止任何 `ARROW_HIT*` 骨骼声明非单位 `scaleX`/`scaleY`。 |
| `tools/DepthsProbe/DepthsFleetingEcho.cs` | 新增 `VerifyFleetingEchoJuggernaut()`：覆盖 `Fast` 与 `Normal` 两种模式、4 人联机高血量局、攻击 / 防御 / 后续攻击恢复、`BeaconOfHopePower` + 4× `JuggernautPower` 联机联动、末日 + 势不可挡、中毒 + 势不可挡。 |
| `tools/DepthsProbe/DepthsFoolArrowRegression.cs` | 新增用例 11 `HumanFaceTower.AllFourFacesIsotropicArrowsAndPreview`：实例化真实 `NHumanFaceTowerBossBackground` Spine 场景与 `NImpaledArrowVfx`，遍历怒/悲/盾/讽四面各挂载 2 支箭（0° 水平 + -20° 散射），断言四面均为原生 `SpineSlotNode`、横纵比 `< 1.05`、与 F0 基准缩放一致，并在非 headless 模式下截取四面实机渲染图。 |

---

## 三、人面塔四面愚者箭矢实机渲染验收

下图由 `DepthsProbe --fool-arrows-only` 在 Godot 4.5.1 `gl_compatibility` 原生渲染管线下对人面塔四面依次切换 `hold_slot_0..3` 并挂载 0° / -20° 双愚者箭矢实拍合成：

![人面塔四面愚者箭矢修复实机验收](../previews/human-face-tower-fool-arrow-fix-20261203.png)

实测四面箭矢全局缩放（均严格各向同性，无任何 4.17× 横向拉伸）：

- `F0 Wrath` (`hold_slot_0`): `GlobalScale = (0.677, 0.677)`（横纵比 `1.000`）
- `F1 Lament` (`hold_slot_1`，原反馈面): `GlobalScale = (0.688, 0.688)`（横纵比 `1.000`）
- `F2 Bastion` (`hold_slot_2`): `GlobalScale = (0.675, 0.674)`（横纵比 `1.000`）
- `F3 Mockery` (`hold_slot_3`): `GlobalScale = (0.664, 0.664)`（横纵比 `1.000`）

---

## 四、双版本验证矩阵

| 验证项 | `v0.114.0` | `v0.111.1` | 结果与证据 |
| --- | --- | --- | --- |
| 源码静态审核 (`scripts/verify_project.py`，含新增 `ARROW_HIT*` 单位缩放校验) | PASS | PASS | `STS2_Things source audit: PASS` |
| 主工程 Release 编译 (`STS2_Things.csproj`) | PASS | PASS | 0 warnings, 0 errors |
| Harmony 目标与 SavedProperty 探针 (`HarmonyTargetProbe`) | PASS | PASS | `Harmony target probe: PASS (2.0.13.0)`，`47 types` |
| PCK 资源重打包 (`STS2_Things.pck`) | PASS | — | 已核验包内 `ARROW_HIT_F1..F3` 无 `scaleX` 覆写 |
| 余影魔战斗与势不可挡回归 (`DepthsProbe --fleeting-echo-combat-only`) | PASS (117 断言) | PASS (117 断言) | `Fast`/`Normal` 模式、攻击/防御/后续恢复、4 人 `BeaconOfHope` + 4× `Juggernaut`、末日、中毒全部有限收敛 |
| 愚者箭矢回归（实机 GPU 渲染 + 4 面截图，`DepthsProbe --fool-arrows-only`） | PASS (109 断言) | PASS (3 断言跳过) | 11 项回归全过，四面实机渲染截图人工复核通过 |
| 愚者箭矢回归（无头 CI 模式，`--headless -- --fool-arrows-only`） | PASS (105 断言) | PASS (3 断言跳过) | 无头模式无挂起、全部断言通过 |

> 说明：本次仅在隔离构建与原生探针目录验证，未覆盖玩家 Steam 游戏 `mods/` 目录，也未执行 Steam / GitHub / R2 正式发布。
