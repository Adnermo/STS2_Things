# STS2_Things Relic Art Sources

All custom relic raw masters (`*_final_raw.png`) and vanilla side-by-side audit sheets live under `source_assets/relics/` (excluded from exported PCKs via `source_assets/**` in `export_presets.cfg`).

## Shipped Relics (15 total — Lineless Dry-Gouache Vanilla Spec)

Measured directly from official `SlayTheSpire2.pck` vanilla relics (`relic.tscn` + `images/relics/*.png` + `relic_atlas` / `relic_outline_atlas`):
- `images/relics/<slug>.png` (256×256 RGBA: 100% lineless art fitted to `max=232` composited over Mega Crit's programmatic `10.0px RGBA(0, 0, 0, 128)` outer shadow stroke)
- `images/relics/<slug>_packed.png` (85×85 RGBA: **100% lineless** art fitted to `max=78`, so Godot's `NRelic` composites its native `Outline` at `(0, 0, 0, 0.502)` cleanly without double-outlining)
- `images/atlases/relic_outline_atlas.sprites/<slug>_outline.png` (85×85 white silhouette mask dilated `3.16px`)

| Slug | Chinese / English Name | Post-Processing Flags |
|---|---|---|
| `things_almond_water` | 杏仁水 / Almond Water | standard |
| `things_amber_comb_core` | 琥珀脾核 / Amber Comb Core | standard |
| `things_anesthetic_chart` | 麻醉记录 / Anesthetic Chart | standard |
| `things_borrowed_ember` | 余烬约定 / Borrowed Ember | `--punch-dark-holes` |
| `things_bottled_echo` | 瓶中回声 / Bottled Echo | standard |
| `things_chilled_wax_parcel` | 冰镇的蜡封匣 / Chilled Wax Parcel | standard |
| `things_curse_remover` | 黄符 / Yellow Talisman | standard |
| `things_hot_wax_parcel` | 发烫的蜡封匣 / Hot Wax Parcel | standard |
| `things_magic_glove` | 断袖 / Cut Sleeve | standard |
| `things_medusa_hair` | 美杜莎之发 / Medusa's Hair | standard |
| `things_mycelial_deposit` | 菌根存单 / Mycelial Deposit | `--punch-dark-holes` |
| `things_narrow_viewfinder` | 窄口取景器 / Narrow Viewfinder | standard |
| `things_return_receipt` | 退货收据 / Return Receipt | standard |
| `things_shadow_claim_ticket` | 寄存收据 / Shadow Claim Ticket | `--punch-dark-holes` |
| `things_white_flag` | 白旗 / White Flag | `--punch-dark-holes` |

### 2026-12-06 Event Relic Vanilla Restyle Batch (8 redrawn — Lineless Dry-Gouache Spec)

| Slug | Chinese / English Name | Post-Processing Flags |
|---|---|---|
| `things_clockwork_finch` | 发条机械雀 / Clockwork Rail-Finch | `--punch-dark-holes` |
| `things_clockwork_finch_overclocked` | 超频机械雀 / Overclocked Rail-Finch | `--punch-dark-holes` |
| `things_gilded_pass` | 金边通票 / Gilded All-Line Pass | standard |
| `things_star_blade` | 星坯剑 / Star-Forged Blade | standard |
| `things_ballast_sleeper` | 压舱铁枕 / Ballast Sleeper | standard |
| `things_stuffed_stomach` | 吃撑了 / Stuffed Stomach | standard |
| `things_whistle_brass` | 鸣笛铜哨 / Brass Whistle | `--punch-dark-holes` |
| `things_silver_cloche` | 银盖餐盒 / Silver Cloche | `--punch-dark-holes` |

## Audit Boards
- Full 15-vs-15 Vanilla Cohesion Audit Board (256×256 interleaved on dark UI): `compare_all15_relics_vs_vanilla.png`
- Full 15 Lineless Alpha/Hole/Outline Audit Board (light `#e4e0d8` bg + 85×85 Relic Collection + 60×60 Top-Bar): `compare_all15_relics_lineless_audit.png`
- 2026-12-06 8-Relic Before/After + Light `_packed` + `NRelic` Audit Board: `before_after_8relics_20261206.png`
- 2026-12-06 8-vs-8 Official Vanilla Interleaved Cohesion + 52px Top-Bar Board: `compare_8redrawn_vs_vanilla_20261206.png`

## Rebuild Command
```powershell
python scripts/build_relic_art.py --slug <slug> --source source_assets/relics/<slug>/<slug>_final_raw.png [--punch-dark-holes]
```
