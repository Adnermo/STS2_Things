# STS2_Things Potion Art Sources

All custom potion raw masters (`*_final_raw.png`), verbatim prompt archives (`prompt.txt`), shared style DNA (`SHARED_DNA.txt`), and vanilla side-by-side audit sheets live under `source_assets/potions/` (excluded from exported PCKs via `source_assets/**` in `export_presets.cfg`).

- **画风与提示词规范**：[`docs/potion-art-guidelines.md`](../../docs/potion-art-guidelines.md)
- **共享 `SHARED_DNA` 原文底座**：[`SHARED_DNA.txt`](SHARED_DNA.txt)
- **离线去描边 `2×2` 原版参考板工具**：`python scripts/build_vanilla_icon_ref_board.py potion --refs <r1> <r2> <r3> <r4> --out tmp/ref_board.png`

## Shipped Potions (25 General/Class + 13 Event Potions = 38 total / 29 unique — 100% Prompts Archived)

2026-12-04 更新（2026-12-07 补齐 29/29 逐件原文 `prompt.txt`）：
- 全部 21 瓶旧通用/职业/共享药水已基于去描边 `STS2-V111` 原版 2×2 对照板，使用 `gpt-image-2.5-sunburst` 按原版 `~42°` 对角倾角、粉质厚玻璃壁、扁平 2D 气泡与克制块面质感全量重绘完成，并与此前 `v6`（13 瓶事件药水：`source_assets/events_bar_switchbox/`）统一对齐。
- 同日新增 4 瓶新机制药水（`things_tetra_core_plasma` / 超荷四象浆、`things_clarifying_tonic` / 清澄露、`things_venom_catalyst` / 蚀脉毒萃、`things_merchants_rebate` / 商契半价酿），均经同标准原版 2×2 对照板生成并随 `build_potion_art.py --lineless-dark-bg --keep-painted-glass` 导出。

All raw masters (`<slug>_final_raw.png`) are lineless 2D matte gouache artwork on flat `#181c22` dark slate. Export produces:
- `images/potions/<slug>_packed.png` (80×80 **100% lineless**, matching vanilla `potion_atlas` so Godot's `NPotion` composites its native `(0,0,0,0.502)` outline cleanly without double-outlining)
- `images/potions/large/<slug>.png` (256×256 lineless art composited over Mega Crit's programmatic `8.0px RGBA(0,0,0,127)` outer shadow stroke)
- `images/atlases/potion_outline_atlas.sprites/<slug>_outline.png` (80×80 dilated white mask)

### 1. Pool Potions (25 total — 21 Restyled + 4 New)

| Slug | Pool | Class / Name | Post-Processing Flags | Verbatim Prompt |
|---|---|---|---|---|
| `things_sealing_wax` | `SharedPotionPool` | Shared — 封盾蜡 / Sealing Wax | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_sealing_wax/prompt.txt) |
| `things_scalding_draught` | `IroncladPotionPool` | Ironclad — 炽血烈酒 / Scalding Draught | `--lineless-dark-bg --keep-painted-glass --punch-dark-holes` | [`prompt.txt`](things_scalding_draught/prompt.txt) |
| `things_lancet_vinegar` | `IroncladPotionPool` | Ironclad — 刺血醋 / Lancet Vinegar | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_lancet_vinegar/prompt.txt) |
| `things_slick_oil` | `SilentPotionPool` | Silent — 匿影滑油 / Slick Oil | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_slick_oil/prompt.txt) |
| `things_vitreous_serum` | `DefectPotionPool` | Defect — 琉璃冷液 / Vitreous Serum | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_vitreous_serum/prompt.txt) |
| `things_knell_oil` | `NecrobinderPotionPool` | Necrobinder — 催钟露 / Knell Oil | `--lineless-dark-bg --keep-painted-glass --punch-dark-holes` | [`prompt.txt`](things_knell_oil/prompt.txt) |
| `things_sovereign_polish` | `RegentPotionPool` | Regent — 御剑星油 / Sovereign Polish | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_sovereign_polish/prompt.txt) |
| `things_porcelain_seal` | `SharedPotionPool` | Shared — 碎瓷护剂 / Porcelain Seal | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_porcelain_seal/prompt.txt) |
| `things_prism_phial` | `SharedPotionPool` | Shared — 棱镜复刻液 / Prism Phial | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_prism_phial/prompt.txt) |
| `things_hearthside_brew` | `SharedPotionPool` | Shared — 同炉暖酿 / Hearthside Brew | `--lineless-dark-bg --keep-painted-glass --punch-dark-holes` | [`prompt.txt`](things_hearthside_brew/prompt.txt) |
| `things_cinder_jar` | `SharedPotionPool` | Shared — 返灰瓶 / Cinder Jar | `--lineless-dark-bg --keep-painted-glass --punch-dark-holes` | [`prompt.txt`](things_cinder_jar/prompt.txt) |
| `things_sifting_tonic` | `SharedPotionPool` | Shared — 滤渣溶剂 / Sifting Tonic | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_sifting_tonic/prompt.txt) |
| `things_quicksilver_drop` | `SharedPotionPool` | Shared — 失衡水银 / Quicksilver Drop (+ `things_quicksilver_drop_power`) | `--lineless-dark-bg --keep-painted-glass --punch-dark-holes` | [`prompt.txt`](things_quicksilver_drop/prompt.txt) |
| `things_supercoolant` | `DefectPotionPool` | Defect — 超导冷媒 / Supercoolant | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_supercoolant/prompt.txt) |
| `things_toll_ash` | `NecrobinderPotionPool` | Necrobinder — 丧钟余灰 / Toll Ash | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_toll_ash/prompt.txt) |
| `things_starlight_quench` | `RegentPotionPool` | Regent — 淬星寒露 / Starlight Quench | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_starlight_quench/prompt.txt) |
| `things_starforge_grit` | `RegentPotionPool` | Regent — 星锻砂 / Starforge Grit | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_starforge_grit/prompt.txt) |
| `things_miasma_sac` | `SilentPotionPool` | Silent — 毒雾囊 / Miasma Sac | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_miasma_sac/prompt.txt) |
| `things_sleight_ink` | `SilentPotionPool` | Silent — 诡袖墨 / Sleight Ink | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_sleight_ink/prompt.txt) |
| `things_shared_kettle` | `SharedPotionPool` | Shared — 共鸣茶汤 / Shared Kettle (+ `things_shared_kettle_power`) | `--lineless-dark-bg --keep-painted-glass --punch-dark-holes` | [`prompt.txt`](things_shared_kettle/prompt.txt) |
| `things_negentropy` | `SharedPotionPool` | Shared — 逆熵 / Negentropy | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_negentropy/prompt.txt) |
| `things_tetra_core_plasma` | `DefectPotionPool` | Defect — 超荷四象浆 / Tetra-Core Plasma | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_tetra_core_plasma/prompt.txt) |
| `things_clarifying_tonic` | `SharedPotionPool` | Shared — 清澄露 / Clarifying Tonic | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_clarifying_tonic/prompt.txt) |
| `things_venom_catalyst` | `SilentPotionPool` | Silent — 蚀脉毒萃 / Venom Catalyst | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_venom_catalyst/prompt.txt) |
| `things_merchants_rebate` | `SharedPotionPool` | Shared — 商契半价酿 / Merchant's Rebate | `--lineless-dark-bg --keep-painted-glass` | [`prompt.txt`](things_merchants_rebate/prompt.txt) |

### 2. Event Potions (`v6`, 4 Unique Bases -> 13 Shipped Potions in `source_assets/events_bar_switchbox/`)

| Base Key | Covers | Raw Master | Verbatim Prompt |
|---|---|---|---|
| `things_signal_smoke_potion` | 信号烟雾弹 / Signal Smoke Canister (×1) | `raw/things_signal_smoke_potion_v6.png` | [`things_signal_smoke_potion.txt`](../events_bar_switchbox/prompts/things_signal_smoke_potion.txt) |
| `things_cocktail_rum` | 炽烈/冰雾/星霜/琥珀朗姆 (×4) | `raw/things_cocktail_rum_v6.png` | [`things_cocktail_rum.txt`](../events_bar_switchbox/prompts/things_cocktail_rum.txt) |
| `things_cocktail_gin` | 炽烈/冰雾/星霜/琥珀金酒 (×4) | `raw/things_cocktail_gin_v6.png` | [`things_cocktail_gin.txt`](../events_bar_switchbox/prompts/things_cocktail_gin.txt) |
| `things_cocktail_absinthe` | 炽烈/冰雾/星霜/琥珀苦艾 (×4) | `raw/things_cocktail_absinthe_v6.png` | [`things_cocktail_absinthe.txt`](../events_bar_switchbox/prompts/things_cocktail_absinthe.txt) |

## Audit Boards
- 2026-12-04 New 4 Potions vs Vanilla Side-by-Side Board (256×256 dark UI + light `#e4e0d8` + 60×60 HUD): `docs/previews/potions_new4_20261204/compare_new4_vs_vanilla.png`
- 2026-12-04 21-vs-Vanilla Cohesive Audit Board (256×256 interleaved dark UI + 60×60 HUD belt): `compare_all21_vs_vanilla_v2.png`
- Full Mod 25-Unique / 34-Potion Overview (21 Restyled + 13 `v6` Event Potions): `compare_all25_unique_overview.png`
- Full Mod 29-Unique / 38-Potion Overview (25 Pool + 13 `v6` Event Potions): `compare_all29_unique_overview.png`
- Legacy historical boards: `compare_all15_vs_vanilla.png`, `compare_all15_lineless_audit.png`, `compare_new4_class_audit.png`, `compare_new2_shared_rare_audit.png`
- Quicksilver Drop Power Icon Audit: `things_quicksilver_drop/audit_power_icon.png`

## Rebuild Command
```powershell
python scripts/build_potion_art.py --slug <slug> --source source_assets/potions/<slug>/<slug>_final_raw.png --lineless-dark-bg --keep-painted-glass [--punch-dark-holes]
```
