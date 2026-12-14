# 《反客为主（THINGS_VAKUU_PROXY_POWER）》文案精简与双语重构交付（`2026-12-13`）

- **交付日期**：`2026-12-13`
- **对应基线**：`STS2_Things` `v3.2.3.0` 工作区（零 `#if`，未改动模组版本号、未修改 `dist/` 或 Steam `mods/`）
- **线上贡献站**：[`https://text.adnermo.online`](https://text.adnermo.online)（Worker 版本 `4b04e655-c770-44f7-a664-2b2cd472e95f`，已重建并部署最新 `catalog.json`）

---

## 1. 精简范围与最终文本

按照用户最终确认的简洁句式（移除下回合怪物能量及额外能量提示、移除「点击开始出牌」「见紫色预警」「减去已打出数」「无法出牌时」「固定」「打出可抵消」等冗词），同步更新 [`powers.json`](../../STS2_Things/localization/zhs/powers.json#L225-L227) 与 [`eng/powers.json`](../../STS2_Things/localization/eng/powers.json#L225-L227) 中 `THINGS_VAKUU_PROXY_POWER` 的全部三条描述：

| 键名 | 最终 `zhs` | 最终 `eng` |
|---|---|---|
| `.description` | `每回合先操控鬼手（[blue]3[/blue]点能量、抽[blue]5[/blue]张指令牌，不触发你的遗物和能力），耗尽后切回你的[gold]手牌[/gold]。至多[blue]2[/blue]张未打出的攻击指令，每张造成[blue]8[/blue]点伤害；每点剩余能量造成[blue]5[/blue]点伤害。` | `Each turn starts in Command Hand ([blue]3[/blue] Energy, draw [blue]5[/blue]; Command cards don't trigger your relics or powers). Spend all Monster Energy, then switch to your [gold]Hand[/gold]. Up to [blue]2[/blue] unplayed Attack commands deal [blue]8[/blue] damage each; each leftover Energy deals [blue]5[/blue] damage.` |
| `.smartDescription` | `每回合先操控鬼手耗尽怪物能量后切回你的[gold]手牌[/gold]。\n至多[blue]{BacklashQuota}[/blue]张未打出的攻击指令，每张造成[blue]{UnplayedAttackBacklash}[/blue]点伤害；每点剩余能量造成[blue]{UnspentEnergyBacklash}[/blue]点伤害。` | `Each turn starts in Command Hand. Spend all Monster Energy, then switch to your [gold]Hand[/gold].\nUp to [blue]{BacklashQuota}[/blue] unplayed Attack commands deal [blue]{UnplayedAttackBacklash}[/blue] damage each; each leftover Energy deals [blue]{UnspentEnergyBacklash}[/blue] damage.` |
| `.monsterPhaseDescription` | `耗尽怪物能量后切回你的[gold]手牌[/gold]。\n至多[blue]{BacklashQuota}[/blue]张未打出的攻击指令，每张造成[blue]{UnplayedAttackBacklash}[/blue]点伤害；每点剩余能量造成[blue]{UnspentEnergyBacklash}[/blue]点伤害。` | `Spend all Monster Energy, then switch to your [gold]Hand[/gold].\nUp to [blue]{BacklashQuota}[/blue] unplayed Attack commands deal [blue]{UnplayedAttackBacklash}[/blue] damage each; each leftover Energy deals [blue]{UnspentEnergyBacklash}[/blue] damage.` |

---

## 2. 验证与线上部署记录（全部于最终编辑后执行）

| 验证项目 | 范围/目标 | 实测结果 |
|---|---|---|
| `sts2_localization_audit` | `powers.json`（`469` 键）中英比对 | **`valid: true`，`issue_count: 0`** |
| JSON 对称 / 标签 / 编码检查 | `zhs/powers.json` & `eng/powers.json` | **PASS**（键集一致、BBCode 闭合、UTF-8 无 BOM、纯 LF） |
| `scripts/verify_project.py`（含 `--pck`） | 源码静态审计与打包 `STS2_Things.pck` 契约 | **PASS**（`STS2_Things source audit: PASS`） |
| `scripts/build.ps1 -TargetVersion v115.0` | `Release` DLL（`7,888,384 B`，`AAF68747...`）+ PCK（`693,973,644 B`，`C25466D7...`） | **0w / 0e**；`SavedProperty (48 types) PASS`；`Harmony 3.2.3.0 PASS`；`verify_pck.gd PASS` |
| `scripts/build.ps1 -TargetVersion v111.1 -ReusePck` | 共用 PCK 的 `v111.1 Release` DLL（`7,838,208 B`，`F546C359...`） | **0w / 0e**；`SavedProperty (48 types) PASS`；`Harmony 3.2.3.0 PASS` |
| `test-vakuu-remnant.ps1`（`v115.0` & `v111.1`） | 瓦库之余孽全行动、双语 `THINGS_VAKUU_PROXY_POWER`、反扑配额与升阶回归 | **`v115.0: PASS (1392 assertions)`**；**`v111.1: PASS (1391 assertions)`** |
| `DepthsProbe --loc-sweep-only`（`v115.0` & `v111.1`） | 全模组双语 SmartFormat + HoverTips 全扫测 | **`v115.0: PASS (7481 assertions)`**；**`v111.1: PASS (7389 assertions)`** |
| `build_assets_and_catalog.py --skip-fonts` & `worker.test.mjs` | 贡献站目录重建与 Worker 集成测试 | **`4,428` 键 / `577` 视觉组 / `24` 分区**（`2608.3 KB` / `372.4 KB` gzip）；**`12/12 PASS`** |
| `wrangler deploy` | [`https://text.adnermo.online`](https://text.adnermo.online) | Worker `4b04e655-c770-44f7-a664-2b2cd472e95f` 已上线，线上 `catalog.json` 直查验证一致 |
