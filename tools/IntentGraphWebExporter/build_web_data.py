#!/usr/bin/env python3
"""Post-processes raw_export.json from IntentGraphWebExporter into docs/intentgraph-web/data.js."""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path


def find_monster_line_numbers(ig_json_text: str) -> dict[str, int]:
    """Find 1-based line number of each monster key in STS2_Things/intentgraph.json."""
    lines: dict[str, int] = {}
    pat = re.compile(r'^\s*"(STS2_Things\.Monsters\.[^"]+)"\s*:')
    for idx, line in enumerate(ig_json_text.splitlines(), start=1):
        m = pat.match(line)
        if m:
            lines[m.group(1)] = idx
    return lines


def extract_referenced_loc_keys(obj, all_loc_keys: set[str], out: set[str]) -> None:
    """Recursively collect every string matching an intentgraph.json localization key."""
    if isinstance(obj, str):
        if obj in all_loc_keys:
            out.add(obj)
        else:
            # Handle embedded key patterns inside expressions/templates if any
            for token in re.findall(r"[A-Za-z0-9_.\-]+", obj):
                if token in all_loc_keys:
                    out.add(token)
    elif isinstance(obj, list):
        for item in obj:
            extract_referenced_loc_keys(item, all_loc_keys, out)
    elif isinstance(obj, dict):
        for v in obj.values():
            extract_referenced_loc_keys(v, all_loc_keys, out)


def canonical_graph_key(g: dict) -> str:
    return json.dumps(g, ensure_ascii=False, sort_keys=True, separators=(",", ":"))


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo-root", required=True)
    parser.add_argument("--raw-json", required=True)
    parser.add_argument("--out-web-dir", required=True)
    args = parser.parse_args()

    repo_root = Path(args.repo_root).resolve()
    raw_path = Path(args.raw_json).resolve()
    out_web_dir = Path(args.out_web_dir).resolve()
    out_web_dir.mkdir(parents=True, exist_ok=True)

    # Ensure Godot never scans docs/intentgraph-web
    gdignore = out_web_dir / ".gdignore"
    if not gdignore.exists():
        gdignore.write_text("", encoding="utf-8")

    raw = json.loads(raw_path.read_text(encoding="utf-8"))

    ig_json_path = repo_root / "STS2_Things" / "intentgraph.json"
    ig_json_text = ig_json_path.read_text(encoding="utf-8")
    ig_defs = json.loads(ig_json_text)
    line_map = find_monster_line_numbers(ig_json_text)

    zhs_loc = json.loads((repo_root / "STS2_Things" / "localization" / "zhs" / "intentgraph.json").read_text(encoding="utf-8"))
    eng_loc = json.loads((repo_root / "STS2_Things" / "localization" / "eng" / "intentgraph.json").read_text(encoding="utf-8"))
    all_loc_keys = set(zhs_loc.keys()) | set(eng_loc.keys())

    # Deduplicate Graph pool
    graph_pool: list[dict] = []
    graph_index: dict[str, int] = {}

    def intern_graph(g: dict) -> int:
        k = canonical_graph_key(g)
        idx = graph_index.get(k)
        if idx is None:
            idx = len(graph_pool)
            graph_index[k] = idx
            graph_pool.append(g)
        return idx

    act_sort_order = {
        "act1": 1,
        "act2_hive": 2,
        "act2_depths": 3,
        "act3_glory": 4,
        "act3_journey_corridor": 5,
        "act3_journey_train": 6,
        "event_special": 7,
    }
    room_sort_order = {
        "Boss": 1,
        "Elite": 2,
        "Normal": 3,
        "Weak": 4,
        "Event": 5,
        "Minion": 6,
        "Prop": 7,
    }

    total_errors = 0
    total_warns = 0
    monsters_with_issues = 0
    processed_monsters = []

    for mon in raw["monsters"]:
        cls = mon["cls"]
        full_name = mon["fullName"]
        cs_rel = f"STS2_Things/Monsters/{cls}.cs"
        if not (repo_root / cs_rel).is_file():
            # Fallback search if defined in a shared file
            matches = list((repo_root / "STS2_Things" / "Monsters").glob("*.cs"))
            found = None
            pat = re.compile(rf"\bclass\s+{re.escape(cls)}\b")
            for p in matches:
                if pat.search(p.read_text(encoding="utf-8", errors="ignore")):
                    found = p.relative_to(repo_root).as_posix()
                    break
            cs_rel = found or cs_rel

        raw_def_entry = ig_defs.get(full_name)
        if isinstance(raw_def_entry, dict):
            def_list = [raw_def_entry]
        elif isinstance(raw_def_entry, list):
            def_list = raw_def_entry
        else:
            def_list = []

        ref_keys: set[str] = set()
        extract_referenced_loc_keys(def_list, all_loc_keys, ref_keys)
        loc_rows = [
            {
                "key": k,
                "zhs": zhs_loc.get(k, ""),
                "eng": eng_loc.get(k, ""),
            }
            for k in sorted(ref_keys)
        ]

        # Intern variant graphs & compute audit summary
        mon_err_count = 0
        mon_warn_count = 0
        mon_codes: set[str] = set()
        seen_audit_sigs: set[str] = set()
        compact_variants = []

        for v in mon["variants"]:
            g_refs: dict[str, dict[str, int]] = {"zhs": {}, "eng": {}}
            for lang in ("zhs", "eng"):
                for mode in ("a0", "a8", "a9", "dread"):
                    g_obj = v["graphs"][lang][mode]
                    idx = intern_graph(g_obj)
                    g_refs[lang][mode] = idx
                    for item in g_obj.get("audit", []):
                        sig = f"{v['id']}:{lang}:{mode}:{item['code']}:{item['msg']}"
                        if sig not in seen_audit_sigs:
                            seen_audit_sigs.add(sig)
                            mon_codes.add(item["code"])
                            if item.get("severity") == "error":
                                mon_err_count += 1
                            else:
                                mon_warn_count += 1
            compact_variants.append({
                "id": v["id"],
                "label": v["label"],
                "inBestiary": v["inBestiary"],
                "accent": v.get("accent"),
                "isOverview": bool(v.get("isOverview")),
                "g": g_refs,
            })

        # Compute difficulty diff flags across ALL variants (prefer default, also track if any variant differs)
        def any_diff(mode_a: str, mode_b: str) -> bool:
            for cv in compact_variants:
                if cv["g"]["zhs"][mode_a] != cv["g"]["zhs"][mode_b] or cv["g"]["eng"][mode_a] != cv["g"]["eng"][mode_b]:
                    return True
            return False

        diffs = {
            "a8": any_diff("a0", "a8"),
            "a9": any_diff("a8", "a9"),
            "dread": any_diff("a9", "dread"),
            "hasVariants": len(compact_variants) > 1,
            "entryCount": len(def_list),
        }

        if mon_err_count > 0 or mon_warn_count > 0:
            monsters_with_issues += 1
            total_errors += mon_err_count
            total_warns += mon_warn_count

        processed_monsters.append({
            "cls": cls,
            "fullName": full_name,
            "id": mon["id"],
            "csPath": cs_rel,
            "name": mon["name"],
            "act": mon["act"],
            "actLabel": mon["actLabel"],
            "roomType": mon["roomType"],
            "isBoss": mon["isBoss"],
            "hp": mon["hp"],
            "splitForms": bool(mon.get("splitForms")),
            "encounters": mon["encounters"],
            "variants": compact_variants,
            "diffs": diffs,
            "igJsonLine": line_map.get(full_name, 1),
            "igJsonRaw": def_list,
            "locKeys": loc_rows,
            "auditSummary": {
                "errors": mon_err_count,
                "warns": mon_warn_count,
                "codes": sorted(mon_codes),
            },
        })

    # Sort logically: Act -> RoomType (Boss/Elite/Normal/Weak/Event/Minion/Prop) -> Class name
    processed_monsters.sort(
        key=lambda m: (
            act_sort_order.get(m["act"], 99),
            room_sort_order.get(m["roomType"], 99),
            m["cls"],
        )
    )

    meta = dict(raw["meta"])
    meta["graphPoolCount"] = len(graph_pool)
    meta["auditSummary"] = {
        "totalErrors": total_errors,
        "totalWarns": total_warns,
        "monstersWithIssues": monsters_with_issues,
        "ig2Warns": len(meta.get("ig2Warns", [])),
        "ig2Errors": len(meta.get("ig2Errors", [])),
    }

    web_data = {
        "meta": meta,
        "icons": raw["icons"],
        "details": raw["details"],
        "graphs": graph_pool,
        "monsters": processed_monsters,
    }

    out_data_js = out_web_dir / "data.js"
    serialized = json.dumps(web_data, ensure_ascii=False, separators=(",", ":"))
    out_data_js.write_text(
        "// Auto-generated by tools/IntentGraphWebExporter/build_web_data.py — do not edit by hand.\n"
        f"window.IG2_WEB_DATA = {serialized};\n",
        encoding="utf-8",
    )
    size_kb = out_data_js.stat().st_size / 1024.0
    print(
        f"BUILD_WEB_DATA_OK monsters={len(processed_monsters)} "
        f"graphPool={len(graph_pool)} icons={len(raw['icons'])} "
        f"details={len(raw['details'])} errors={total_errors} warns={total_warns} "
        f"dataJs={size_kb:.1f}KB"
    )


if __name__ == "__main__":
    main()
