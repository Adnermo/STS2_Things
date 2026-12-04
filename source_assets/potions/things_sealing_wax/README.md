# ThingsSealingWax (封盾蜡 / Sealing Wax) Art Source Notes

- **Selected Raw Master**: `sealing_wax_final_raw.png` (polished Candidate B: stout beveled hexagonal glass jar tilted ~40° upper-right, smoky dark slate-blue translucent glass headspace `#506170`, chunky pale icy-blue glass rim, STS2 Block sky-blue liquid with 5 flat round bubbles, rich crimson-vermilion sealing wax cap with 3 chunky rounded drips, upright 2-tone flat heraldic shield wax seal stamp, uniform thick `#1d2128` dark charcoal outer sticker contour).
- **Post-Processing Command**:
  ```powershell
  python scripts/build_potion_art.py --slug things_sealing_wax --source source_assets/potions/things_sealing_wax/sealing_wax_final_raw.png
  ```
- **Shipped Assets**:
  - `images/potions/large/things_sealing_wax.png` (`256×256` RGBA)
  - `images/potions/things_sealing_wax_packed.png` (`80×80` RGBA)
  - `images/atlases/potion_outline_atlas.sprites/things_sealing_wax_outline.png` (`80×80` pure white dilated silhouette RGBA)
  - `images/atlases/potion_atlas.sprites/things_sealing_wax.tres`
  - `images/atlases/potion_outline_atlas.sprites/things_sealing_wax.tres`
- **Visual Audit**: Verified side-by-side in `compare_vanilla.png` against vanilla `block_potion`, `ship_in_a_bottle`, `fortifier`, `heart_of_iron`, `kings_courage`, and `strength_potion` at `256×256`, `80×80` (with dark `NPotion` outline, cyan Lab outline, and unseen silhouette), and `60×60` top-bar belt scale on both dark (`#101419`) and light (`#dfe5ec`) backgrounds.
