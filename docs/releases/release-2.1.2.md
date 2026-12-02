# 尖塔：琐事 2.1.2 / STS2 Things 2.1.2

- **调整异彩史莱姆死亡裂变比例与血量／格挡数值**：
  - 保留原版 2 层多人血量缩放公式（4 人 `×4.8`），将「异彩裂变」死亡继承比例由 `1/2` 调整为 **`1/3`**（`SplitHpDivisor = 3`），并下调异彩大史莱姆基础血量至 **`64–70`（A7+ `72–78`）**、同步更新中／小史莱姆图鉴基础血量及中英文能力说明；
  - 同步回调大史莱姆「折射凝胶」格挡（`12/16 → 9/12`）与琥金中／小史莱姆入场及招式格挡（入场盾 `8/10 → 6/8`、`5/7 → 3/5`）；
  - 全战总有效血量（大 + 2 中 + 4 小）由原先 1P `336–437`／4P `1,609–2,113` 回归至 **1P `134–162`／2P `323–391`／4P `647–786`**，贴齐原版第二幕常规怪区间。
- **修复金币横路锁图标穿透牌组等顶层界面的图层 Bug**：
  - 移除 `NCrossroadButton` 的 `ZIndex = 1`（改以相对 `ZIndex = 0` 与 `MoveChild(dot, 0)` 纯子节点顺序确保路径虚线点仍位于锁图标下方），彻底修复打开地图后再查看牌组／弃牌堆／设置等顶层界面时，金币横路锁图标穿透遮挡卡牌的问题；
  - 在 `NCrossroadLayer.CanInteract` 补充 `!(NCapstoneContainer.Instance?.InUse ?? false)` 保护，防止顶层界面打开期间底层锁误触发交互。
- **Steam 创意工坊包体修正与官方标签补全（含全部 `2.1.1` 修复）**：
  - 修正 Steam 创意工坊上传目标至 `content/` 目录，确保创意工坊订阅玩家同步获取 `2.1.1` 的**原生配置页四分页正常切换**与**全部 21 瓶本模组药水双版本贴图修复**以及本次 `2.1.2` 全部更新；
  - 补齐 Steam 创意工坊官方分类与语言标签（`Expansion`、`Acts`、`Monsters`、`Events`、`Potions`、`Relics`、`Cards`、`Audio`、`Modifiers`、`English`、`Simplified Chinese`）。

---

- **Rebalanced Chromatic Slime Fission Ratio, Base HP & Block**:
  - Kept vanilla Act 2 multiplayer scaling (`4.8×` in 4P), adjusted **Chromatic Fission** death-split inheritance from `1/2` to **`1/3`** (`SplitHpDivisor = 3`), lowered Large Chromatic Slime base HP to **`64–70` (`72–78` on A7+)**, synced Medium/Small Bestiary HP and bilingual tooltips, and trimmed Large `Refractive Gel` Block (`12/16 → 9/12`) plus Amber Medium/Small Block (`OpeningBlock 8/10 → 6/8` and `5/7 → 3/5`).
  - Total effective HP across the full encounter (Large + 2 Medium + 4 Small) now scales cleanly to **`134–162` (1P)**, **`323–391` (2P)**, and **`647–786` (4P)** — aligned with vanilla Act 2 regular encounters instead of exceeding Act 2 bosses.
- **Fixed Toll Crossroads Lock Icon Bleeding Over Deck View & Capstone Screens**:
  - Removed `ZIndex = 1` from `NCrossroadButton` (keeping both road dots and lock buttons at relative `ZIndex = 0` with `MoveChild(dot, 0)` so dots still render underneath locks) and added `!(NCapstoneContainer.Instance?.InUse ?? false)` to `CanInteract`, eliminating lock icon bleed-through over Deck View, Card Piles, Pause Menu, and Settings.
- **Steam Workshop Content Fix & Official Tags (Includes All `2.1.1` Fixes)**:
  - Fixed Workshop staging to update the `content/` folder directly so Steam subscribers receive both `2.1.1` fixes (clickable visual config tabs + all 21 mod potion textures on `v0.111.1` & `v0.114.0`) and all `2.1.2` fixes together, and populated official Steam Workshop content & language tags.
