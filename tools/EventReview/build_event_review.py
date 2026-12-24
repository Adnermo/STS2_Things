#!/usr/bin/env python3
"""Build a self-contained interactive review website for all STS2_Things events.

Reads live C# event definitions, ThingsSettingsCatalog, ActEventCatalogPatches,
bilingual localization JSONs (events/relics/potions/cards/enchantments/settings_ui),
and event/derivative artwork, then outputs a fast web app into build/event-review/.
"""

from __future__ import annotations

import json
import re
import shutil
from datetime import datetime
from pathlib import Path
from typing import Any

from PIL import Image

REPO_ROOT = Path(__file__).resolve().parents[2]
MOD_SRC = REPO_ROOT / "STS2_Things"
LOC_ZHS = MOD_SRC / "localization" / "zhs"
LOC_ENG = MOD_SRC / "localization" / "eng"
WEB_SRC = Path(__file__).resolve().parent / "web"
OUT_DIR = REPO_ROOT / "build" / "event-review"

ACT_LABELS_ZHS = {
    "overgrowth": "密林 (Act 1)",
    "underdocks": "暗港 (Act 1)",
    "hive": "巢穴 (Act 2)",
    "depths": "深处 (Act 2)",
    "glory": "荣耀 (Act 3)",
    "journey": "征程 (Act 3)",
}
ACT_LABELS_ENG = {
    "overgrowth": "Overgrowth (Act 1)",
    "underdocks": "Underdocks (Act 1)",
    "hive": "Hive (Act 2)",
    "depths": "The Depths (Act 2)",
    "glory": "Glory (Act 3)",
    "journey": "The Journey (Act 3)",
}

LOCKED_PATTERNS = (
    "_LOCKED",
    "_NO_CARD",
    "_NO_CARDS",
    "_LOW_HP",
    "_POOR",
    "_NO_GOLD",
    "_OWNED",
    "_DISABLED",
    "_UNAVAILABLE",
    "_FULL",
    "_EMPTY",
    "_NO_RELIC",
    "_NO_POTION",
    "_NO_CURSE",
    "_NO_TARGET",
    "_NO_UPGRADE",
    "_MAXED",
    "_CANNOT",
    "_BLOCKED",
    "_NONE",
)


def camel_to_upper_snake(name: str) -> str:
    s = re.sub(r"(.)([A-Z][a-z]+)", r"\1_\2", name)
    s = re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", s)
    return s.upper()


def load_json(path: Path) -> dict[str, str]:
    if not path.exists():
        return {}
    return json.loads(path.read_text(encoding="utf-8"))


def parse_catalog() -> list[dict[str, Any]]:
    cat_text = (MOD_SRC / "Config" / "ThingsSettingsCatalog.cs").read_text(encoding="utf-8")
    m = re.search(
        r"public static readonly IReadOnlyList<EventConfigItem> Events =\s*\[(.*?)\];",
        cat_text,
        re.S,
    )
    if not m:
        raise RuntimeError("Could not find Events list in ThingsSettingsCatalog.cs")

    block = m.group(1)
    # Match each `new(...)` entry
    entry_re = re.compile(
        r'new\(\s*"([^"]+)",\s*"([^"]+)",\s*[^,]+,\s*[^,]+,\s*\[([^\]]*)\],\s*'
        r'IsMinigame:\s*(true|false),\s*IsCoopOnly:\s*(true|false),\s*'
        r'static\s*\(\)\s*=>\s*ModelDb\.Event<([^>]+)>\(\)',
        re.S,
    )
    items: list[dict[str, Any]] = []
    for em in entry_re.finditer(block):
        slug, act_group, acts_raw, is_mini, is_coop, cls_name = em.groups()
        acts = re.findall(r'"([^"]+)"', acts_raw)
        items.append(
            {
                "slug": slug,
                "actGroupKey": act_group,
                "acts": acts,
                "isMinigame": is_mini == "true",
                "isCoopOnly": is_coop == "true",
                "className": cls_name,
                "eventId": camel_to_upper_snake(cls_name),
            }
        )
    return items


def extract_xml_summary(cs_text: str) -> str:
    m = re.search(r"///\s*<summary>(.*?)///\s*</summary>\s*(?:\[[^\]]+\]\s*)*public\s+(?:sealed\s+|abstract\s+)?class", cs_text, re.S)
    if not m:
        return ""
    lines = []
    for raw in m.group(1).splitlines():
        line = re.sub(r"^\s*///\s?", "", raw).strip()
        line = re.sub(r'<see\s+cref="([^"]+)"\s*/>', r"\1", line)
        line = re.sub(r"</?c>", "`", line)
        line = line.replace("&lt;", "<").replace("&gt;", ">").replace("&amp;", "&")
        if line:
            lines.append(line)
    return "\n".join(lines)


def extract_constants(cs_text: str, class_prefix: str = "") -> dict[str, Any]:
    consts: dict[str, Any] = {}
    pending: list[tuple[str, str]] = []
    for m in re.finditer(
        r"(?:public|private|internal|protected)\s+(?:const|static\s+readonly)\s+"
        r"(?:int|decimal|float|double|string)\s+([^;]+);",
        cs_text,
    ):
        decl_body = m.group(1)
        # Support comma-separated declarations like `public const int A = 10, B = 8, C = 3;`
        parts = re.split(r",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)", decl_body)
        for part in parts:
            assign = re.match(r"\s*(\w+)\s*=\s*(.+)$", part.strip())
            if not assign:
                continue
            name, raw = assign.group(1), assign.group(2).strip()
            num_m = re.fullmatch(r"(-?\d+(?:\.\d+)?)[mfdMFD]?", raw)
            if num_m:
                val_str = num_m.group(1)
                val: Any = float(val_str) if "." in val_str else int(val_str)
                consts[name] = val
                if class_prefix:
                    consts[f"{class_prefix}.{name}"] = val
            else:
                str_m = re.fullmatch(r'"([^"]*)"', raw)
                if str_m:
                    consts[name] = str_m.group(1)
                    if class_prefix:
                        consts[f"{class_prefix}.{name}"] = str_m.group(1)
                else:
                    pending.append((name, raw))
    for name, raw in pending:
        consts[f"__expr__:{name}"] = raw
    return consts


def build_global_constants() -> dict[str, Any]:
    """Scan Mod Relics, Minigames, Events, Cards, Potions, Enchantments for ClassName.Const constants."""
    glob: dict[str, Any] = {}
    folders = [
        MOD_SRC / "Events" / "Minigames",
        MOD_SRC / "Events",
        MOD_SRC / "Relics",
        MOD_SRC / "Potions",
        MOD_SRC / "Cards",
        MOD_SRC / "Enchantments",
    ]
    for folder in folders:
        if not folder.exists():
            continue
        for cs in folder.glob("*.cs"):
            txt = cs.read_text(encoding="utf-8", errors="ignore")
            prefixes = {cs.stem}
            for cm in re.finditer(r"\bclass\s+(\w+)", txt):
                prefixes.add(cm.group(1))
            local = extract_constants(txt)
            for k, v in local.items():
                if not k.startswith("__expr__:"):
                    for pref in prefixes:
                        glob[f"{pref}.{k}"] = v
    return glob


def resolve_expr(expr: str, consts: dict[str, Any], global_consts: dict[str, Any] | None = None) -> Any:
    e = expr.strip()
    if e in consts and not e.startswith("__expr__:"):
        return consts[e]
    if global_consts and e in global_consts:
        return global_consts[e]
    num_m = re.fullmatch(r"(-?\d+(?:\.\d+)?)[mfdMFD]?", e)
    if num_m:
        s = num_m.group(1)
        return float(s) if "." in s else int(s)
    str_m = re.fullmatch(r'"([^"]*)"', e)
    if str_m:
        return str_m.group(1)
    # Simple arithmetic with local + global Class.Const constants
    merged: dict[str, Any] = {}
    if global_consts:
        merged.update(global_consts)
    for k, v in consts.items():
        if not k.startswith("__expr__:"):
            merged[k] = v
    expr_sub = e
    for k, v in sorted(merged.items(), key=lambda kv: -len(kv[0])):
        if isinstance(v, (int, float)):
            expr_sub = re.sub(rf"(?<![\w.]){re.escape(k)}(?![\w.])", str(v), expr_sub)
    expr_sub = re.sub(r"(\d+(?:\.\d+)?)[mfdMFD]\b", r"\1", expr_sub)
    if re.fullmatch(r"[\d\s+\-*/().]+", expr_sub):
        try:
            res = eval(expr_sub, {"__builtins__": {}}, {})
            if isinstance(res, float) and res.is_integer():
                return int(res)
            return round(res, 2) if isinstance(res, float) else res
        except Exception:
            pass
    return None


def extract_dynamic_vars(
    cs_text: str,
    consts: dict[str, Any],
    global_consts: dict[str, Any],
    loc_cards_zhs: dict[str, str],
    loc_cards_eng: dict[str, str],
    loc_relics_zhs: dict[str, str],
    loc_relics_eng: dict[str, str],
    loc_ench_zhs: dict[str, str],
    loc_ench_eng: dict[str, str],
) -> tuple[dict[str, str], dict[str, str]]:
    """Extract canonical DynamicVars into separate ZHS and ENG substitution dicts."""
    zhs_vars: dict[str, str] = {}
    eng_vars: dict[str, str] = {}

    # Resolve any deferred local constants referencing ClassName.Const
    for k, raw in list(consts.items()):
        if k.startswith("__expr__:"):
            cname = k.split(":", 1)[1]
            val = resolve_expr(str(raw), consts, global_consts)
            if val is not None:
                consts[cname] = val

    # Known vanilla LocString card/enchantment titles fallback
    vanilla_titles = {
        ("cards", "BURN.title"): ("灼伤", "Burn"),
        ("cards", "WOUND.title"): ("伤口", "Wound"),
        ("cards", "DAZED.title"): ("晕眩", "Dazed"),
        ("cards", "SLIMED.title"): ("黏液", "Slimed"),
        ("cards", "INJURY.title"): ("受伤", "Injury"),
        ("cards", "CLUMSY.title"): ("笨拙", "Clumsy"),
        ("cards", "DECAY.title"): ("腐朽", "Decay"),
        ("cards", "DOUBT.title"): ("疑虑", "Doubt"),
        ("cards", "REGRET.title"): ("悔恨", "Regret"),
        ("cards", "SHAME.title"): ("羞耻", "Shame"),
        ("cards", "PAIN.title"): ("疼痛", "Pain"),
        ("cards", "DEBT.title"): ("债务", "Debt"),
        ("cards", "FOLLY.title"): ("愚行", "Folly"),
        ("cards", "GUILTY.title"): ("愧疚", "Guilty"),
        ("cards", "BAD_LUCK.title"): ("厄运", "Bad Luck"),
        ("cards", "CURSE_OF_THE_BELL.title"): ("铃铛的诅咒", "Curse of the Bell"),
        ("cards", "ASCENDERS_BANE.title"): ("进阶之灾", "Ascender's Bane"),
        ("enchantments", "TEZCATARAS_EMBER.title"): ("特兹卡塔拉的余烬", "Tezcatara's Ember"),
        ("enchantments", "SHARP.title"): ("锋利", "Sharp"),
        ("enchantments", "NIMBLE.title"): ("灵巧", "Nimble"),
        ("enchantments", "SWIFT.title"): ("迅捷", "Swift"),
        ("enchantments", "MOMENTUM.title"): ("势头", "Momentum"),
    }

    def lookup_loc(table: str, key: str) -> tuple[str, str] | None:
        if (table, key) in vanilla_titles:
            return vanilla_titles[(table, key)]
        if table == "cards" and key in loc_cards_zhs:
            return (loc_cards_zhs[key], loc_cards_eng.get(key, loc_cards_zhs[key]))
        if table == "relics" and key in loc_relics_zhs:
            return (loc_relics_zhs[key], loc_relics_eng.get(key, loc_relics_zhs[key]))
        if table == "enchantments" and key in loc_ench_zhs:
            return (loc_ench_zhs[key], loc_ench_eng.get(key, loc_ench_zhs[key]))
        return None

    # Default var names when 1-arg constructor is used
    default_var_names = {
        "GoldVar": "Gold",
        "MaxHpVar": "MaxHp",
        "HealVar": "Heal",
        "DamageVar": "Damage",
        "HpLossVar": "HpLoss",
        "CardsVar": "Cards",
        "BlockVar": "Block",
        "EnergyVar": "Energy",
    }

    # Find CanonicalVars block
    m_can = re.search(r"CanonicalVars\s*=>\s*\[(.*?)\];", cs_text, re.S)
    search_region = m_can.group(1) if m_can else cs_text

    # Helper: DepthsEventDefaults.SmallGoldVar()
    if "SmallGoldVar()" in search_region and "DepthsEventDefaults.SmallGold" in global_consts:
        sg = str(global_consts["DepthsEventDefaults.SmallGold"])
        zhs_vars["SmallGold"] = sg
        eng_vars["SmallGold"] = sg

    # Pattern 1: Named numeric var `new XxxVar("Name", expr[, ...])`
    for m in re.finditer(
        r'new\s+(IntVar|GoldVar|MaxHpVar|HealVar|DamageVar|HpLossVar|CardsVar|BlockVar|EnergyVar|DynamicVar)\s*\(\s*"([^"]+)"\s*,\s*([^,)]+)',
        search_region,
    ):
        _, vname, expr = m.groups()
        val = resolve_expr(expr, consts, global_consts)
        if val is not None:
            zhs_vars[vname] = str(val)
            eng_vars[vname] = str(val)

    # Pattern 2: Single-arg numeric var `new MaxHpVar(TemperMaxHpLoss)` / `new DamageVar(expr, ValueProp...)`
    for m in re.finditer(
        r"new\s+(GoldVar|MaxHpVar|HealVar|DamageVar|HpLossVar|CardsVar|BlockVar|EnergyVar)\s*\(\s*([^\",)][^,)]*)",
        search_region,
    ):
        vtype, expr = m.groups()
        vname = default_var_names[vtype]
        val = resolve_expr(expr, consts, global_consts)
        if val is not None and vname not in zhs_vars:
            zhs_vars[vname] = str(val)
            eng_vars[vname] = str(val)

    # Pattern 3: LocalizedStringVar("Name", ... new LocString("table", "key") ...)
    for m in re.finditer(
        r'new\s+LocalizedStringVar\s*\(\s*"([^"]+)"[^;]*?new\s+LocString\s*\(\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\)',
        search_region,
        re.S,
    ):
        vname, table, key = m.groups()
        found = lookup_loc(table, key)
        if found:
            zhs_vars[vname], eng_vars[vname] = found

    # Pattern 4: StringVar("Name", ...) with ModelDb.<Type><Class>().Title
    for m in re.finditer(
        r'new\s+(?:StringVar|LocalizedStringVar)\s*\(\s*"([^"]+)"[^;\n]*?ModelDb\.(Card|Relic|Enchantment)<([^>]+)>',
        search_region,
    ):
        vname, mkind, cls = m.groups()
        tbl = {"Card": "cards", "Relic": "relics", "Enchantment": "enchantments"}[mkind]
        key = f"{camel_to_upper_snake(cls)}.title"
        found = lookup_loc(tbl, key)
        if found:
            zhs_vars[vname], eng_vars[vname] = found

    # Pattern 5: DynamicVars["Name"] = ... anywhere in file (numeric or ModelDb.<Kind><Class>().Title)
    for m in re.finditer(r'DynamicVars\["([^"]+)"\]\)?\.(?:BaseValue|StringValue)\s*=\s*([^;]+);', cs_text):
        vname, expr = m.groups()
        if vname in zhs_vars:
            continue
        mm = re.search(r"ModelDb\.(Card|Relic|Enchantment)<([^>]+)>", expr)
        if mm:
            mkind, cls = mm.groups()
            tbl = {"Card": "cards", "Relic": "relics", "Enchantment": "enchantments"}[mkind]
            key = f"{camel_to_upper_snake(cls)}.title"
            found = lookup_loc(tbl, key)
            if found:
                zhs_vars[vname], eng_vars[vname] = found
                continue
        val = resolve_expr(expr, consts, global_consts)
        if val is not None:
            zhs_vars[vname] = str(val)
            eng_vars[vname] = str(val)

    # Also resolve common curse/card StringVar assignments like `ModelDb.Card<Clumsy>()`
    for m in re.finditer(r'StringVar\s*\(\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\)', search_region):
        vname, lit = m.groups()
        if lit:
            zhs_vars.setdefault(vname, lit)
            eng_vars.setdefault(vname, lit)

    # Fallback: match exact constant name to var name if still missing
    return zhs_vars, eng_vars


def extract_is_allowed(cs_text: str) -> str:
    m = re.search(r"public\s+override\s+bool\s+IsAllowed\s*\([^)]*\)\s*(=>[^;]+;|\{(?:[^{}]|\{[^{}]*\})*\})", cs_text, re.S)
    if not m:
        return ""
    body = re.sub(r"\s+", " ", m.group(1)).strip()
    if len(body) > 260:
        body = body[:257] + "..."
    return body


def detect_initial_fallback_keys(cs_text: str) -> tuple[set[str], set[str]]:
    """Return (fallback_keys, cs_referenced_keys) from an event's C# source."""
    cs_strings = set(re.findall(r'"([A-Z0-9_]+)"', cs_text))
    for m in re.finditer(r"\.options\.([A-Z0-9_]+)", cs_text):
        cs_strings.add(m.group(1))

    m_gen = re.search(
        r"protected\s+override\s+IReadOnlyList<EventOption>\s+GenerateInitialOptions\(\)(.*?)(?=\n    (?:private|protected|public|internal)\s|\n\}\s*$)",
        cs_text,
        re.S,
    )
    gen_code = m_gen.group(1) if m_gen else ""

    m_gi = re.search(r"GameInfoOptions\s*=>\s*([^;]+);", cs_text, re.S)
    gi_text = m_gi.group(1) if m_gi else ""
    in_game_info = set(re.findall(r'"([A-Z0-9_]+)"', gi_text))

    fallback_keys: set[str] = set()
    for fk in ("LEAVE", "LEAVE_EMPTY", "TAKE_POTION", "WARM_HANDS"):
        if f'"{fk}"' not in gen_code:
            continue
        if fk in in_game_info:
            continue
        lines = gen_code.splitlines()
        for idx, ln in enumerate(lines):
            if f'"{fk}"' in ln:
                window = "\n".join(lines[max(0, idx - 6) : idx + 1])
                if re.search(r"\bif\s*\(", window):
                    fallback_keys.add(fk)
    return fallback_keys, cs_strings


def extract_pages_for_event(
    event_id: str,
    zhs_events: dict[str, str],
    eng_events: dict[str, str],
    combined_cs: str = "",
) -> tuple[str, str, str, str, list[dict[str, Any]], list[dict[str, Any]]]:
    prefix = event_id + "."
    z_keys = [k for k in zhs_events if k.startswith(prefix)]
    title_zhs = zhs_events.get(f"{event_id}.title", event_id)
    title_eng = eng_events.get(f"{event_id}.title", title_zhs)
    loss_zhs = zhs_events.get(f"{event_id}.loss", "")
    loss_eng = eng_events.get(f"{event_id}.loss", "")

    pages_order: list[str] = []
    pages_map: dict[str, dict[str, Any]] = {}
    extra_keys: list[dict[str, Any]] = []

    def ensure_page(pname: str) -> dict[str, Any]:
        if pname not in pages_map:
            pages_order.append(pname)
            pages_map[pname] = {
                "id": pname,
                "description": {"zhs": "", "eng": ""},
                "loss": {"zhs": "", "eng": ""},
                "optionsOrder": [],
                "optionsMap": {},
                "extra": [],
            }
        return pages_map[pname]

    for k in z_keys:
        rel = k[len(prefix) :]
        if rel in ("title", "loss"):
            continue
        if rel.startswith("pages."):
            rest = rel[len("pages.") :]
            parts = rest.split(".")
            pname = parts[0]
            page = ensure_page(pname)
            if len(parts) == 2 and parts[1] == "description":
                page["description"]["zhs"] = zhs_events.get(k, "")
                page["description"]["eng"] = eng_events.get(k, "")
            elif len(parts) == 2 and parts[1] == "loss":
                page["loss"]["zhs"] = zhs_events.get(k, "")
                page["loss"]["eng"] = eng_events.get(k, "")
            elif len(parts) >= 4 and parts[1] == "options":
                okey = parts[2]
                field = ".".join(parts[3:])
                if okey not in page["optionsMap"]:
                    page["optionsOrder"].append(okey)
                    page["optionsMap"][okey] = {
                        "key": okey,
                        "title": {"zhs": "", "eng": ""},
                        "description": {"zhs": "", "eng": ""},
                    }
                if field == "title":
                    page["optionsMap"][okey]["title"]["zhs"] = zhs_events.get(k, "")
                    page["optionsMap"][okey]["title"]["eng"] = eng_events.get(k, "")
                elif field == "description":
                    page["optionsMap"][okey]["description"]["zhs"] = zhs_events.get(k, "")
                    page["optionsMap"][okey]["description"]["eng"] = eng_events.get(k, "")
                else:
                    page["extra"].append(
                        {"key": rest, "zhs": zhs_events.get(k, ""), "eng": eng_events.get(k, "")}
                    )
            else:
                page["extra"].append(
                    {"key": rest, "zhs": zhs_events.get(k, ""), "eng": eng_events.get(k, "")}
                )
        else:
            extra_keys.append({"key": rel, "zhs": zhs_events.get(k, ""), "eng": eng_events.get(k, "")})

    pages: list[dict[str, Any]] = []
    # Sort pages: INITIAL first, then pages with options, then result pages
    def page_sort_key(pname: str) -> tuple[int, int]:
        idx = pages_order.index(pname)
        if pname == "INITIAL":
            return (0, idx)
        if pages_map[pname]["optionsOrder"]:
            return (1, idx)
        return (2, idx)

    fallback_keys, cs_refs = detect_initial_fallback_keys(combined_cs) if combined_cs else (set(), set())

    for pname in sorted(pages_order, key=page_sort_key):
        p = pages_map[pname]
        opts = []
        for okey in p["optionsOrder"]:
            o = p["optionsMap"][okey]
            if pname == "INITIAL" and combined_cs:
                base_k = re.sub(
                    r"(_LOCKED|_NO_GOLD|_NO_CARD|_NO_CARDS|_LOW_HP|_OWNED|_NO_RELIC|_NO_POTION|_NO_TARGET|_NO_ELITE|_BOSS_NEAR|_NO_ALTERNATIVES)$",
                    "",
                    okey,
                )
                is_live = (
                    okey in cs_refs
                    or (base_k in cs_refs and ("_LOCKED" in combined_cs or "_NO_" in combined_cs))
                )
                if not is_live:
                    continue
            tz = o["title"]["zhs"].strip()
            te = o["title"]["eng"].strip()
            is_locked = (
                tz in ("锁定", "已锁定")
                or te.lower() == "locked"
                or any(okey.endswith(suf) for suf in LOCKED_PATTERNS)
            )
            o["isLocked"] = is_locked
            o["isFallback"] = pname == "INITIAL" and okey in fallback_keys
            opts.append(o)
        pages.append(
            {
                "id": pname,
                "hasOptions": len(opts) > 0,
                "description": p["description"],
                "loss": p["loss"],
                "options": opts,
                "extra": p["extra"],
            }
        )

    return title_zhs, title_eng, loss_zhs, loss_eng, pages, extra_keys


def index_mod_derivatives(
    global_consts: dict[str, Any],
    loc_cards_zhs: dict[str, str],
    loc_cards_eng: dict[str, str],
    loc_relics_zhs: dict[str, str],
    loc_relics_eng: dict[str, str],
    loc_ench_zhs: dict[str, str],
    loc_ench_eng: dict[str, str],
) -> dict[str, dict[str, dict[str, Any]]]:
    """Index all mod Relics, Potions, Cards, and Enchantments by class name."""
    result: dict[str, dict[str, dict[str, Any]]] = {
        "relic": {},
        "potion": {},
        "card": {},
        "enchantment": {},
    }

    loc_files = {
        "relic": (load_json(LOC_ZHS / "relics.json"), load_json(LOC_ENG / "relics.json")),
        "potion": (load_json(LOC_ZHS / "potions.json"), load_json(LOC_ENG / "potions.json")),
        "card": (load_json(LOC_ZHS / "cards.json"), load_json(LOC_ENG / "cards.json")),
        "enchantment": (load_json(LOC_ZHS / "enchantments.json"), load_json(LOC_ENG / "enchantments.json")),
    }

    # Build card portrait lookup by stem
    card_portraits: dict[str, Path] = {}
    for base_dir in (REPO_ROOT / "images/packed/card_portraits", REPO_ROOT / "images/cards"):
        if base_dir.exists():
            for png in base_dir.rglob("*.png"):
                card_portraits.setdefault(png.stem.lower(), png)

    def scan_classes(kind: str, folder: Path) -> None:
        if not folder.exists():
            return
        lz, le = loc_files[kind]
        for cs in folder.glob("*.cs"):
            txt = cs.read_text(encoding="utf-8", errors="ignore")
            for m in re.finditer(r"public\s+(?:sealed\s+)?class\s+(Things\w+)\s*:", txt):
                cls = m.group(1)
                mid = camel_to_upper_snake(cls)
                slug = mid.lower()
                tz = lz.get(f"{mid}.title")
                if not tz:
                    continue
                te = le.get(f"{mid}.title", tz)
                dz = lz.get(f"{mid}.smartDescription") or lz.get(f"{mid}.description", "")
                de = le.get(f"{mid}.smartDescription") or le.get(f"{mid}.description", "")
                fz = lz.get(f"{mid}.flavor", "")
                fe = le.get(f"{mid}.flavor", "")

                icon_src: Path | None = None
                if kind == "relic":
                    cand = REPO_ROOT / "images/relics" / f"{slug}.png"
                    if cand.is_file():
                        icon_src = cand
                elif kind == "potion":
                    cand = REPO_ROOT / "images/potions/large" / f"{slug}.png"
                    if cand.is_file():
                        icon_src = cand
                elif kind == "enchantment":
                    cand = REPO_ROOT / "images/enchantments" / f"{slug}.png"
                    if cand.is_file():
                        icon_src = cand
                elif kind == "card":
                    icon_src = card_portraits.get(slug)

                d_consts = extract_constants(txt)
                d_zhs_vars, d_eng_vars = extract_dynamic_vars(
                    txt,
                    d_consts,
                    global_consts,
                    loc_cards_zhs,
                    loc_cards_eng,
                    loc_relics_zhs,
                    loc_relics_eng,
                    loc_ench_zhs,
                    loc_ench_eng,
                )

                result[kind][cls] = {
                    "kind": kind,
                    "className": cls,
                    "id": mid,
                    "slug": slug,
                    "title": {"zhs": tz, "eng": te},
                    "description": {"zhs": dz, "eng": de},
                    "flavor": {"zhs": fz, "eng": fe},
                    "vars": {"zhs": d_zhs_vars, "eng": d_eng_vars},
                    "iconSrc": icon_src,
                }

    scan_classes("relic", MOD_SRC / "Relics")
    scan_classes("potion", MOD_SRC / "Potions")
    scan_classes("card", MOD_SRC / "Cards")
    scan_classes("enchantment", MOD_SRC / "Enchantments")
    return result


def export_event_images(src_png: Path, slug_name: str, out_full_dir: Path, out_thumb_dir: Path) -> tuple[str, str, int, int]:
    """Export fast web-optimized full (1720x808) and 16:9 visible-art thumbnail (320x180)."""
    full_rel = f"assets/events/full/{slug_name}.jpg"
    thumb_rel = f"assets/events/thumb/{slug_name}.jpg"
    full_dst = out_full_dir / f"{slug_name}.jpg"
    thumb_dst = out_thumb_dir / f"{slug_name}.jpg"

    with Image.open(src_png) as im:
        orig_w, orig_h = im.size
        src_mtime = src_png.stat().st_mtime
        need_full = (not full_dst.exists()) or (full_dst.stat().st_mtime < src_mtime)
        need_thumb = (not thumb_dst.exists()) or (thumb_dst.stat().st_mtime < src_mtime)
        if need_full or need_thumb:
            rgb = im.convert("RGB")
            if need_full:
                if orig_w > 1720:
                    nh = max(1, int(round(orig_h * (1720 / orig_w))))
                    resized = rgb.resize((1720, nh), Image.Resampling.LANCZOS)
                else:
                    resized = rgb
                resized.save(full_dst, format="JPEG", quality=88, optimize=True)
            if need_thumb:
                # Crop to the left-side lit subject inside the 16:9 visible frame (x=13.9%..54%, y=6.3%..92.9%)
                if orig_w >= 2000 and orig_h >= 1000:
                    x0 = int(round(orig_w * 0.1394))
                    x1 = int(round(orig_w * 0.56))
                    y0 = int(round(orig_h * 0.0633))
                    y1 = int(round(orig_h * 0.9287))
                    crop = rgb.crop((x0, y0, x1, y1))
                else:
                    crop = rgb
                crop.thumbnail((320, 200), Image.Resampling.LANCZOS)
                bg = Image.new("RGB", (320, 180), (14, 18, 26))
                # Center-fit
                scale = min(320 / crop.width, 180 / crop.height)
                nw, nh = max(1, int(round(crop.width * scale))), max(1, int(round(crop.height * scale)))
                fitted = crop.resize((nw, nh), Image.Resampling.LANCZOS)
                bg.paste(fitted, ((320 - nw) // 2, (180 - nh) // 2))
                bg.save(thumb_dst, format="JPEG", quality=85, optimize=True)

    return full_rel, thumb_rel, orig_w, orig_h


def export_deriv_icon(src_png: Path | None, kind: str, slug: str, out_deriv_dir: Path) -> str:
    if src_png is None or not src_png.is_file():
        return ""
    ext = ".png"
    dst = out_deriv_dir / f"{kind}_{slug}{ext}"
    rel = f"assets/derivs/{kind}_{slug}{ext}"
    if (not dst.exists()) or (dst.stat().st_mtime < src_png.stat().st_mtime):
        with Image.open(src_png) as im:
            rgba = im.convert("RGBA")
            max_dim = 220 if kind == "card" else 128
            if max(rgba.size) > max_dim:
                rgba.thumbnail((max_dim, max_dim), Image.Resampling.LANCZOS)
            rgba.save(dst, format="PNG", optimize=True)
    return rel


def main() -> int:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out_full = OUT_DIR / "assets" / "events" / "full"
    out_thumb = OUT_DIR / "assets" / "events" / "thumb"
    out_deriv = OUT_DIR / "assets" / "derivs"
    out_full.mkdir(parents=True, exist_ok=True)
    out_thumb.mkdir(parents=True, exist_ok=True)
    out_deriv.mkdir(parents=True, exist_ok=True)

    zhs_events = load_json(LOC_ZHS / "events.json")
    eng_events = load_json(LOC_ENG / "events.json")
    zhs_settings = load_json(LOC_ZHS / "settings_ui.json")
    eng_settings = load_json(LOC_ENG / "settings_ui.json")
    loc_cards_zhs = load_json(LOC_ZHS / "cards.json")
    loc_cards_eng = load_json(LOC_ENG / "cards.json")
    loc_relics_zhs = load_json(LOC_ZHS / "relics.json")
    loc_relics_eng = load_json(LOC_ENG / "relics.json")
    loc_ench_zhs = load_json(LOC_ZHS / "enchantments.json")
    loc_ench_eng = load_json(LOC_ENG / "enchantments.json")

    global_consts = build_global_constants()
    deriv_index = index_mod_derivatives(
        global_consts,
        loc_cards_zhs,
        loc_cards_eng,
        loc_relics_zhs,
        loc_relics_eng,
        loc_ench_zhs,
        loc_ench_eng,
    )
    catalog = parse_catalog()

    auction_base_cs = ""
    auction_base_path = MOD_SRC / "Events" / "ThingsAuctionEventBase.cs"
    if auction_base_path.is_file():
        auction_base_cs = auction_base_path.read_text(encoding="utf-8")

    # Build act groups in canonical order
    act_groups_order: list[str] = []
    act_groups_meta: list[dict[str, Any]] = []
    for item in catalog:
        gk = item["actGroupKey"]
        if gk not in act_groups_order:
            act_groups_order.append(gk)
            act_groups_meta.append(
                {
                    "key": gk,
                    "title": {
                        "zhs": zhs_settings.get(gk, gk),
                        "eng": eng_settings.get(gk, gk),
                    },
                }
            )

    events_out: list[dict[str, Any]] = []
    for idx, item in enumerate(catalog, 1):
        cls = item["className"]
        eid = item["eventId"]
        slug_lower = eid.lower()
        cs_path = MOD_SRC / "Events" / f"{cls}.cs"
        cs_text = cs_path.read_text(encoding="utf-8") if cs_path.is_file() else ""
        # Merge base class text for auctions so constants/vars/summary resolve
        combined_cs = cs_text + ("\n" + auction_base_cs if "ThingsAuctionEventBase" in cs_text else "")

        summary = extract_xml_summary(cs_text)
        consts = extract_constants(combined_cs)
        zhs_vars, eng_vars = extract_dynamic_vars(
            combined_cs,
            consts,
            global_consts,
            loc_cards_zhs,
            loc_cards_eng,
            loc_relics_zhs,
            loc_relics_eng,
            loc_ench_zhs,
            loc_ench_eng,
        )
        is_shared = bool(re.search(r"public\s+override\s+bool\s+IsShared\s*=>\s*true", combined_cs))
        layout_m = re.search(r"EventLayoutType\.(\w+)", combined_cs)
        layout_type = layout_m.group(1) if layout_m else "Default"
        is_allowed = extract_is_allowed(combined_cs)

        title_zhs, title_eng, loss_zhs, loss_eng, pages, extra_keys = extract_pages_for_event(
            eid, zhs_events, eng_events, combined_cs
        )

        # Resolve primary portrait + secondary portraits (e.g. things_unclaimed_freight_02.png)
        primary_png = REPO_ROOT / "images" / "events" / f"{slug_lower}.png"
        art_full, art_thumb, orig_w, orig_h = "", "", 0, 0
        if primary_png.is_file():
            art_full, art_thumb, orig_w, orig_h = export_event_images(primary_png, slug_lower, out_full, out_thumb)

        alt_portraits: dict[str, dict[str, Any]] = {}
        for pm in re.finditer(r'res://images/events/(things_[a-z0-9_]+)\.png', cs_text):
            alt_slug = pm.group(1)
            if alt_slug == slug_lower:
                continue
            alt_png = REPO_ROOT / "images" / "events" / f"{alt_slug}.png"
            if alt_png.is_file():
                af, at, aw, ah = export_event_images(alt_png, alt_slug, out_full, out_thumb)
                alt_portraits["OPENED" if "unclaimed_freight" in alt_slug else alt_slug] = {
                    "slug": alt_slug,
                    "full": af,
                    "thumb": at,
                    "width": aw,
                    "height": ah,
                    "sourcePath": f"images/events/{alt_slug}.png",
                }

        # Find referenced mod derivatives in C#
        derivatives: list[dict[str, Any]] = []
        seen_derivs: set[tuple[str, str]] = set()
        for kind in ("relic", "potion", "card", "enchantment"):
            for dcls, dinfo in deriv_index[kind].items():
                if re.search(rf"\b{re.escape(dcls)}\b", cs_text):
                    key_pair = (kind, dcls)
                    if key_pair in seen_derivs:
                        continue
                    seen_derivs.add(key_pair)
                    icon_rel = export_deriv_icon(dinfo["iconSrc"], kind, dinfo["slug"], out_deriv)
                    derivatives.append(
                        {
                            "kind": kind,
                            "className": dcls,
                            "slug": dinfo["slug"],
                            "title": dinfo["title"],
                            "description": dinfo["description"],
                            "flavor": dinfo["flavor"],
                            "vars": dinfo.get("vars", {"zhs": {}, "eng": {}}),
                            "icon": icon_rel,
                        }
                    )
        # Special case: ThingsStarlightBarCar creates the 12 cocktail subclasses dynamically by base/garnish
        if cls == "ThingsStarlightBarCar":
            for rep_cls in ("ThingsCocktailRumChili", "ThingsCocktailGinIce", "ThingsCocktailAbsintheHoney"):
                if rep_cls in deriv_index["potion"] and ("potion", rep_cls) not in seen_derivs:
                    dinfo = deriv_index["potion"][rep_cls]
                    icon_rel = export_deriv_icon(dinfo["iconSrc"], "potion", dinfo["slug"], out_deriv)
                    derivatives.append(
                        {
                            "kind": "potion",
                            "className": rep_cls,
                            "slug": dinfo["slug"],
                            "title": dinfo["title"],
                            "description": dinfo["description"],
                            "flavor": dinfo["flavor"],
                            "vars": dinfo.get("vars", {"zhs": {}, "eng": {}}),
                            "icon": icon_rel,
                        }
                    )

        # Compact numeric constants (exclude portrait paths / internal saved property names)
        display_consts = {
            k: v
            for k, v in consts.items()
            if isinstance(v, (int, float)) and not k.startswith("_")
        }

        events_out.append(
            {
                "index": idx,
                "slug": item["slug"],
                "eventId": eid,
                "className": cls,
                "sourcePath": f"STS2_Things/Events/{cls}.cs",
                "actGroupKey": item["actGroupKey"],
                "actGroupTitle": {
                    "zhs": zhs_settings.get(item["actGroupKey"], item["actGroupKey"]),
                    "eng": eng_settings.get(item["actGroupKey"], item["actGroupKey"]),
                },
                "acts": item["acts"],
                "actLabels": {
                    "zhs": [ACT_LABELS_ZHS.get(a, a) for a in item["acts"]],
                    "eng": [ACT_LABELS_ENG.get(a, a) for a in item["acts"]],
                },
                "isMinigame": item["isMinigame"],
                "isCoopOnly": item["isCoopOnly"],
                "isShared": is_shared,
                "layoutType": layout_type,
                "title": {"zhs": title_zhs, "eng": title_eng},
                "loss": {"zhs": loss_zhs, "eng": loss_eng},
                "summary": summary,
                "isAllowed": is_allowed,
                "constants": display_consts,
                "vars": {"zhs": zhs_vars, "eng": eng_vars},
                "art": {
                    "hasPortrait": bool(art_full),
                    "full": art_full,
                    "thumb": art_thumb,
                    "origWidth": orig_w,
                    "origHeight": orig_h,
                    "sourcePath": f"images/events/{slug_lower}.png" if primary_png.is_file() else "",
                    "altPortraits": alt_portraits,
                },
                "pages": pages,
                "extraKeys": extra_keys,
                "derivatives": derivatives,
            }
        )

    payload = {
        "generatedAt": datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
        "totalEvents": len(events_out),
        "actGroups": act_groups_meta,
        "events": events_out,
    }

    js_text = "window.STS2_EVENTS_DATA = " + json.dumps(payload, ensure_ascii=False, indent=2) + ";\n"
    (OUT_DIR / "events-data.js").write_text(js_text, encoding="utf-8", newline="\n")
    (OUT_DIR / "events-data.json").write_text(
        json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n"
    )

    # Copy static web app files
    for fname in ("index.html", "style.css", "app.js"):
        src = WEB_SRC / fname
        if src.is_file():
            shutil.copy2(src, OUT_DIR / fname)

    total_derivs = sum(len(e["derivatives"]) for e in events_out)
    total_pages = sum(len(e["pages"]) for e in events_out)
    print(
        f"Built event review site in {OUT_DIR}: "
        f"{len(events_out)} events, {total_pages} pages, {total_derivs} derivative links."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
