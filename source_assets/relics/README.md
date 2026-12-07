# STS2_Things Relic Art Sources

All custom relic raw masters (`*_final_raw.png`), verbatim prompt archives (`prompt.txt`), reusable template (`SHARED_STYLE_TEMPLATE.txt`), and vanilla side-by-side audit sheets live under `source_assets/relics/` (excluded from exported PCKs via `source_assets/**` in `export_presets.cfg`).

- **画风与提示词规范**：[`docs/relic-art-guidelines.md`](../../docs/relic-art-guidelines.md)
- **可复用无线水粉提示词模板**：[`SHARED_STYLE_TEMPLATE.txt`](SHARED_STYLE_TEMPLATE.txt)
- **离线原版参考板工具**：`python scripts/build_vanilla_icon_ref_board.py relic --out tmp/ref_relic_board.png`

## Vanilla Export Spec (`scripts/build_relic_art.py`)

Measured directly from official `SlayTheSpire2.pck` vanilla relics (`relic.tscn` + `images/relics/*.png` + `relic_atlas` / `relic_outline_atlas`):
- `images/relics/<slug>.png` (256×256 RGBA: 100% lineless art fitted to `max=232` composited over Mega Crit's programmatic `10.0px RGBA(0, 0, 0, 128)` outer shadow stroke)
- `images/relics/<slug>_packed.png` (85×85 RGBA: **100% lineless** art fitted to `max=78`, so Godot's `NRelic` composites its native `Outline` at `(0, 0, 0, 0.502)` cleanly without double-outlining)
- `images/atlases/relic_outline_atlas.sprites/<slug>_outline.png` (85×85 white silhouette mask dilated `3.16px`)

## 1. Early Restyled Relics (15 total — Lineless Dry-Gouache Spec)

> Raw masters (`*_final_raw.png`) are all archived below. The verbatim lineless restyle prompts from the earlier session are not retained in local logs; legacy pre-lineless dark-outline `.txt` files are linked only for subject notes (**outline clauses deprecated**).

| Slug | Chinese / English Name | Post-Processing Flags | Legacy Prompt (Subject Only) |
|---|---|---|---|
| `things_almond_water` | 杏仁水 / Almond Water | standard | — |
| `things_amber_comb_core` | 琥珀脾核 / Amber Comb Core | standard | — |
| `things_anesthetic_chart` | 麻醉记录 / Anesthetic Chart | standard | [`prompt.txt`](anesthetic_chart_20261010/prompt.txt) |
| `things_borrowed_ember` | 余烬约定 / Ember Pact | `--punch-dark-holes` | [`borrowed_ember.txt`](depths_event_refresh_20261009/prompts/borrowed_ember.txt) |
| `things_bottled_echo` | 瓶中回声 / Bottled Echo | standard | [`bottled_echo.txt`](depths_event_refresh_20261009/prompts/bottled_echo.txt) |
| `things_chilled_wax_parcel` | 冰镇的蜡封匣 / Chilled Wax Parcel | standard | [`things_chilled_wax_parcel.txt`](returns_wax_20261116/prompts/things_chilled_wax_parcel.txt) |
| `things_curse_remover` | 黄符 / Yellow Talisman | standard | — |
| `things_hot_wax_parcel` | 发烫的蜡封匣 / Hot Wax Parcel | standard | [`things_hot_wax_parcel.txt`](returns_wax_20261116/prompts/things_hot_wax_parcel.txt) |
| `things_magic_glove` | 断袖 / Severed Sleeve | standard | — |
| `things_medusa_hair` | 美杜莎之发 / Medusa's Hair | standard | [`things_medusa_hair.txt`](depths_event_refresh_20261009/prompts/things_medusa_hair.txt) |
| `things_mycelial_deposit` | 菌根存单 / Mycelial Deposit | `--punch-dark-holes` | [`mycelial_deposit.txt`](depths_event_refresh_20261009/prompts/mycelial_deposit.txt) |
| `things_narrow_viewfinder` | 窄口取景器 / Narrow Viewfinder | standard | [`things_narrow_viewfinder.txt`](returns_wax_20261116/prompts/things_narrow_viewfinder.txt) |
| `things_return_receipt` | 退货收据 / Return Receipt | standard | [`things_return_receipt.txt`](returns_wax_20261116/prompts/things_return_receipt.txt) |
| `things_shadow_claim_ticket` | 寄存收据 / Claim Ticket | `--punch-dark-holes` | [`shadow_claim_ticket.txt`](depths_event_refresh_20261009/prompts/shadow_claim_ticket.txt) |
| `things_white_flag` | 白旗 / White Flag | `--punch-dark-holes` | — |

## 2. 2026-12-06 Event Relic Vanilla Restyle Batch (8 redrawn — Verbatim Prompts)

| Slug | Chinese / English Name | Post-Processing Flags | Verbatim Prompt |
|---|---|---|---|
| `things_clockwork_finch` | 发条机械雀 / Clockwork Rail-Finch | `--punch-dark-holes` | [`prompt.txt`](things_clockwork_finch/prompt.txt) |
| `things_clockwork_finch_overclocked` | 超频机械雀 / Overclocked Rail-Finch | `--punch-dark-holes` | [`prompt.txt`](things_clockwork_finch_overclocked/prompt.txt) |
| `things_gilded_pass` | 金边通票 / Gilded All-Line Pass | standard | [`prompt.txt`](things_gilded_pass/prompt.txt) |
| `things_star_blade` | 星坯剑 / Star-Forged Blade | standard | [`prompt.txt`](things_star_blade/prompt.txt) |
| `things_ballast_sleeper` | 压舱铁枕 / Ballast Sleeper | standard | [`prompt.txt`](things_ballast_sleeper/prompt.txt) |
| `things_stuffed_stomach` | 吃撑了 / Stuffed Stomach | standard | [`prompt.txt`](things_stuffed_stomach/prompt.txt) |
| `things_whistle_brass` | 鸣笛铜哨 / Brass Whistle | `--punch-dark-holes` | [`prompt.txt`](things_whistle_brass/prompt.txt) |
| `things_silver_cloche` | 银盖餐盒 / Silver Cloche | `--punch-dark-holes` | [`prompt.txt`](things_silver_cloche/prompt.txt) |

## 3. Other Archived Event Relic Prompts (3 Active + 2 Retired)

| Slug | Chinese / English Name | Status | Verbatim Prompt |
|---|---|---|---|
| `things_overrun_ticket` | 超速罚单 / Overrun Ticket | Active (`events_bar_switchbox/raw/`) | [`things_overrun_ticket.txt`](../events_bar_switchbox/prompts/things_overrun_ticket.txt) |
| `things_star_rail_timetable` | 星轨时刻表 / Star-Rail Timetable | Active (`events_bar_switchbox/raw/`) | [`things_star_rail_timetable.txt`](../events_bar_switchbox/prompts/things_star_rail_timetable.txt) |
| `things_lingering_stopper` | 余香瓶塞 / Lingering Stopper | Active (Tier-2 optional polish) | [`prompt.txt`](things_lingering_stopper/prompt.txt) |
| `things_lead_card_clip` | 沉铅牌夹 / Lead Card Clip | Retired (`ThingsStackedDeck` -> Enchantment) | [`prompt.txt`](things_lead_card_clip/prompt.txt) |
| `things_second_turn_sleeve` | 顺手暗牌 / Second-Turn Sleeve | Retired (`ThingsStackedDeck` -> Enchantment) | [`prompt.txt`](things_second_turn_sleeve/prompt.txt) |

> Remaining **12** shipped Act 3 event relics (`things_one_way_ticket`, `things_full_moon_dial`, `things_lunar_mark`, `things_solar_mark`, `things_blur_sundial`, `things_everlit_wick`, `things_eccentric_ring`, `things_eclipse_gnomon`, `things_star_mirror`, `things_star_aegis`, `things_ember_lamp_oil`, `things_wet_oil_paint`) do not have archived prompts or `*_final_raw.png` copies in `source_assets/relics/`; for any future redraw use [`SHARED_STYLE_TEMPLATE.txt`](SHARED_STYLE_TEMPLATE.txt) and [`docs/relic-art-guidelines.md`](../../docs/relic-art-guidelines.md).

## Audit Boards
- Full 15-vs-15 Vanilla Cohesion Audit Board (256×256 interleaved on dark UI): `compare_all15_relics_vs_vanilla.png`
- Full 15 Lineless Alpha/Hole/Outline Audit Board (light `#e4e0d8` bg + 85×85 Relic Collection + 60×60 Top-Bar): `compare_all15_relics_lineless_audit.png`
- 2026-12-06 8-Relic Before/After + Light `_packed` + `NRelic` Audit Board: `before_after_8relics_20261206.png`
- 2026-12-06 8-vs-8 Official Vanilla Interleaved Cohesion + 52px Top-Bar Board: `compare_8redrawn_vs_vanilla_20261206.png`

## Rebuild Command
```powershell
python scripts/build_relic_art.py --slug <slug> --source source_assets/relics/<slug>/<slug>_final_raw.png [--punch-dark-holes]
```
