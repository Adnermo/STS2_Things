#!/usr/bin/env python3
"""Fast, deterministic source checks for STS2_Things."""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "STS2_Things"
BOOTSTRAP = ROOT / "bootstrap"

# 可选配置页集成层：字符串/反射接入外部模组配置框架，豁免其源码扫描规则
# （禁依赖扫描与旧类名扫描），但仍禁止编译期引用（见 verify_config_contract）。
CONFIG_DIR = SOURCE / "Config"
CONFIG_PATHS = {p.resolve() for p in CONFIG_DIR.rglob("*.cs")} if CONFIG_DIR.is_dir() else set()


# ModelDb derives IDs from the concrete class name, not the namespace, assembly,
# or manifest. Keep this table explicit so generic names cannot quietly return.
MODEL_ID_NAMESPACE_EXPECTATIONS = (
    ("Cards/ThingsReuse.cs", "ThingsReuse", "CardModel", "CARD", "REUSE", "THINGS_REUSE", "cards", "title"),
    ("Cards/ThingsSurrender.cs", "ThingsSurrender", "CardModel", "CARD", "SURRENDER", "THINGS_SURRENDER", "cards", "title"),
    ("Cards/ThingsPackUp.cs", "ThingsPackUp", "CardModel", "CARD", "PACK_UP", "THINGS_PACK_UP", "cards", "title"),
    ("Enchantments/ThingsDisperse.cs", "ThingsDisperse", "EnchantmentModel", "ENCHANTMENT", "DISPERSE", "THINGS_DISPERSE", "enchantments", "title"),
    ("Events/ThingsBackrooms.cs", "ThingsBackrooms", "EventModel", "EVENT", "BACKROOMS", "THINGS_BACKROOMS", "events", "title"),
    ("Events/ThingsMedusa.cs", "ThingsMedusa", "EventModel", "EVENT", "MEDUSA", "THINGS_MEDUSA", "events", "title"),
    ("Relics/ThingsAlmondWater.cs", "ThingsAlmondWater", "RelicModel", "RELIC", "ALMOND_WATER", "THINGS_ALMOND_WATER", "relics", "title"),
    ("Relics/ThingsCurseRemover.cs", "ThingsCurseRemover", "RelicModel", "RELIC", "CURSE_REMOVER", "THINGS_CURSE_REMOVER", "relics", "title"),
    ("Relics/ThingsMagicGlove.cs", "ThingsMagicGlove", "RelicModel", "RELIC", "MAGIC_GLOVE", "THINGS_MAGIC_GLOVE", "relics", "title"),
    ("Relics/ThingsMedusaHair.cs", "ThingsMedusaHair", "RelicModel", "RELIC", "MEDUSA_HAIR", "THINGS_MEDUSA_HAIR", "relics", "title"),
    ("Relics/ThingsWhiteFlag.cs", "ThingsWhiteFlag", "RelicModel", "RELIC", "WHITE_FLAG", "THINGS_WHITE_FLAG", "relics", "title"),
    ("Powers/ThingsDazedPower.cs", "ThingsDazedPower", "PowerModel", "POWER", "DAZED_POWER", "THINGS_DAZED_POWER", "powers", "title"),
    ("Powers/ThingsOriginPower.cs", "ThingsOriginPower", "PowerModel", "POWER", "ORIGIN_POWER", "THINGS_ORIGIN_POWER", "powers", "title"),
    ("Powers/ThingsQuirkPower.cs", "ThingsQuirkPower", "PowerModel", "POWER", "QUIRK_POWER", "THINGS_QUIRK_POWER", "powers", "title"),
    ("Powers/ThingsReusePower.cs", "ThingsReusePower", "PowerModel", "POWER", "REUSE_POWER", "THINGS_REUSE_POWER", "powers", "title"),
    ("Powers/ThingsScaleBeetlePower.cs", "ThingsScaleBeetlePower", "PowerModel", "POWER", "SCALE_BEETLE_POWER", "THINGS_SCALE_BEETLE_POWER", "powers", "title"),
    ("Powers/ThingsScaleDownPower.cs", "ThingsScaleDownPower", "PowerModel", "POWER", "SCALE_DOWN_POWER", "THINGS_SCALE_DOWN_POWER", "powers", "title"),
    ("Powers/ThingsScaleUpPower.cs", "ThingsScaleUpPower", "PowerModel", "POWER", "SCALE_UP_POWER", "THINGS_SCALE_UP_POWER", "powers", "title"),
    ("Monsters/ThingsScaleBeetle.cs", "ThingsScaleBeetle", "MonsterModel", "MONSTER", "SCALE_BEETLE", "THINGS_SCALE_BEETLE", "monsters", "name"),
    ("Monsters/ThingsTheLegacy.cs", "ThingsTheLegacy", "MonsterModel", "MONSTER", "THE_LEGACY", "THINGS_THE_LEGACY", "monsters", "name"),
)

MODEL_RESOURCE_RENAMES = (
    ("images/packed/card_portraits/defect/reuse.png", "images/packed/card_portraits/defect/things_reuse.png"),
    ("images/packed/card_portraits/event/surrender.png", "images/packed/card_portraits/event/things_surrender.png"),
    ("images/packed/card_portraits/silent/pack_up.png", "images/packed/card_portraits/silent/things_pack_up.png"),
    ("images/atlases/card_atlas.sprites/event/surrender.tres", "images/atlases/card_atlas.sprites/event/things_surrender.tres"),
    ("images/enchantments/disperse.png", "images/enchantments/things_disperse.png"),
    ("images/events/backrooms.png", "images/events/things_backrooms.png"),
    ("images/events/medusa.png", "images/events/things_medusa.png"),
    ("images/relics/almond_water.png", "images/relics/things_almond_water.png"),
    ("images/relics/curse_remover.png", "images/relics/things_curse_remover.png"),
    ("images/relics/magic_glove.png", "images/relics/things_magic_glove.png"),
    ("images/relics/medusa_hair.png", "images/relics/things_medusa_hair.png"),
    ("images/relics/white_flag.png", "images/relics/things_white_flag.png"),
    ("images/powers/dazed_power.png", "images/powers/things_dazed_power.png"),
    ("images/powers/origin_power.png", "images/powers/things_origin_power.png"),
    ("images/powers/quirk_power.png", "images/powers/things_quirk_power.png"),
    ("images/powers/reuse_power.png", "images/powers/things_reuse_power.png"),
    ("images/powers/scale_beetle_power.png", "images/powers/things_scale_beetle_power.png"),
    ("images/powers/scale_down_power.png", "images/powers/things_scale_down_power.png"),
    ("images/powers/scale_up_power.png", "images/powers/things_scale_up_power.png"),
    ("scenes/creature_visuals/scale_beetle.tscn", "scenes/creature_visuals/things_scale_beetle.tscn"),
    ("scenes/creature_visuals/the_legacy.tscn", "scenes/creature_visuals/things_the_legacy.tscn"),
)


def fail(errors: list[str], message: str) -> None:
    errors.append(message)


REQUIRED_THINGS_CFG_KEYS = (
    "THINGS_CFG_ENTRY_TITLE",
    "THINGS_CFG_ENTRY_BUTTON",
    "THINGS_CFG_ENTRY_DESC",
    "THINGS_CFG_LAUNCHER_TITLE",
    "THINGS_CFG_LAUNCHER_DESC",
    "THINGS_CFG_LAUNCHER_BUTTON",
    "THINGS_CFG_PAGE_TITLE",
    "THINGS_CFG_TAB_GENERAL",
    "THINGS_CFG_TAB_ENCOUNTERS",
    "THINGS_CFG_TAB_ITEMS",
    "THINGS_CFG_TAB_EVENTS",
    "THINGS_CFG_HINT_ENCOUNTERS",
    "THINGS_CFG_HINT_ITEMS",
    "THINGS_CFG_HINT_EVENTS",
    "THINGS_CFG_MP_CLIENT_READONLY",
    "THINGS_CFG_MP_HOST_LOCKED",
    "THINGS_CFG_MP_HOST_LOBBY",
    "THINGS_CFG_SEC_SYSTEM",
    "THINGS_CFG_SEC_CARDS",
    "THINGS_CFG_SEC_BOSSES",
    "THINGS_CFG_SEC_VANILLA_ENCOUNTERS",
    "THINGS_CFG_SEC_DEPTHS_WEAK",
    "THINGS_CFG_SEC_DEPTHS_REGULAR",
    "THINGS_CFG_SEC_DEPTHS_ELITE",
    "THINGS_CFG_SEC_JOURNEY_WEAK",
    "THINGS_CFG_SEC_JOURNEY_REGULAR",
    "THINGS_CFG_SEC_JOURNEY_TRAIN",
    "THINGS_CFG_SEC_JOURNEY_ELITE",
    "THINGS_CFG_SEC_RELICS",
    "THINGS_CFG_SEC_POTIONS",
    "THINGS_CFG_ACT_ACT1_SHARED",
    "THINGS_CFG_ACT_OVERGROWTH",
    "THINGS_CFG_ACT_UNDERDOCKS",
    "THINGS_CFG_ACT_HIVE",
    "THINGS_CFG_ACT_DEPTHS",
    "THINGS_CFG_ACT_GLORY",
    "THINGS_CFG_ACT_JOURNEY",
    "THINGS_CFG_ACT_JOURNEY_TRAIN",
    "THINGS_CFG_ACT_COOP_SHARED",
    "THINGS_CFG_ACT_ALL_SHARED",
    "THINGS_CFG_ROLE_WEAK",
    "THINGS_CFG_ROLE_REGULAR",
    "THINGS_CFG_ROLE_ELITE",
    "THINGS_CFG_TAG_MINIGAME",
    "THINGS_CFG_TAG_COOP",
    "THINGS_CFG_TAG_NEOW",
    "THINGS_CFG_STATE_OFF",
    "THINGS_CFG_BADGE_FORCED",
    "THINGS_CFG_BADGE_WEIGHT",
    "THINGS_CFG_BADGE_STAT",
    "THINGS_CFG_EVENT_WEIGHT_SUB",
    "THINGS_CFG_POPUP_WEIGHT",
    "THINGS_CFG_POPUP_WEIGHT_DESC",
    "THINGS_CFG_POPUP_STAT",
    "THINGS_CFG_POPUP_STAT_DESC",
    "THINGS_CFG_POPUP_FORCED",
    "THINGS_CFG_POPUP_FORCED_CONFLICT",
    "THINGS_CFG_POPUP_EVENT_SHARE",
    "THINGS_CFG_POPUP_RESET_ITEM",
    "THINGS_CFG_POPUP_CLOSE",
    "THINGS_CFG_RESET_ALL",
    "THINGS_CFG_RESET_CONFIRM_TITLE",
    "THINGS_CFG_RESET_CONFIRM_BODY",
    "THINGS_CFG_RESET_YES",
    "THINGS_CFG_RESET_NO",
    "THINGS_CFG_STAT_SCALING_POLICY",
)


# 可配置项（ThingsModConfig 键常量）与统一可视化配置入口（BaseLib 启动器桥、
# RitsuLib 启动器互操作、settings_ui 本地化与零依赖边界）的一致性合同。
def verify_config_contract(errors: list[str]) -> None:
    config_path = SOURCE / "Config" / "ThingsModConfig.cs"
    provider_path = SOURCE / "Config" / "RitsuLibInteropProvider.cs"
    integration_path = SOURCE / "Config" / "LibraryIntegration.cs"
    for path, label in (
        (config_path, "config model"),
        (provider_path, "RitsuLib interop provider"),
        (integration_path, "library integration"),
    ):
        if not path.is_file():
            fail(errors, f"config contract: {label} source is missing: {path.relative_to(ROOT)}")

    if config_path.is_file():
        config_text = config_path.read_text(encoding="utf-8")
        # 键常量表 = Entries 列表中引用的常量名（不含 SchemaVersion/槽位等辅助常量）。
        entries_region = config_text[config_text.index("public static readonly IReadOnlyList<Entry> Entries"):]
        entries_region = entries_region[: entries_region.index("];")]
        key_names = set(re.findall(r"new(?:\s+Entry)?\(\s*(\w+)\s*,", entries_region))
        if not key_names:
            fail(errors, "config contract: ThingsModConfig.Entries parsed zero keys")
        # 键名与其字符串值必须一致（JSON 键 = 常量名）。
        for name in sorted(key_names):
            if not re.search(rf'public const string {re.escape(name)} = "{re.escape(name)}";', config_text):
                fail(errors, f"config contract: key constant {name} must equal its JSON key string")

    # 1) BaseLib 启动器桥：ThingsBaseLibConfig 直接继承 ModConfig（0 静态配置属性，不重复持久化），
    #    BridgeEntry.cs 存在并经反射接入 ThingsSettingsNavigator.OpenActive。
    bridge_dir = ROOT / "bridges" / "STS2_Things.BaseLibBridge"
    bridge_config_path = bridge_dir / "ThingsBaseLibConfig.cs"
    bridge_entry_path = bridge_dir / "BridgeEntry.cs"
    if bridge_config_path.is_file():
        bridge_text = bridge_config_path.read_text(encoding="utf-8")
        if re.search(r"\bclass\s+ThingsBaseLibConfig\s*:\s*ModConfig\b", bridge_text) is None:
            fail(errors, "config contract: ThingsBaseLibConfig must inherit directly from ModConfig (launcher mode)")
        if "SimpleModConfig" in bridge_text:
            fail(errors, "config contract: ThingsBaseLibConfig must not inherit or reference SimpleModConfig")
        duplicated_props = re.findall(r"public\s+static\s+(?:bool|int)\s+(\w+)\s*\{", bridge_text)
        if duplicated_props:
            fail(
                errors,
                "config contract: BaseLib launcher config must not duplicate static config properties: "
                + ", ".join(sorted(duplicated_props)),
            )
    else:
        fail(errors, "config contract: BaseLib bridge ThingsBaseLibConfig.cs is missing")

    if bridge_entry_path.is_file():
        entry_text = bridge_entry_path.read_text(encoding="utf-8")
        if "ThingsSettingsNavigator" not in entry_text or "OpenActive" not in entry_text:
            fail(errors, "config contract: BridgeEntry.cs must wire ThingsSettingsNavigator.OpenActive")
    else:
        fail(errors, "config contract: BaseLib bridge BridgeEntry.cs is missing")

    # 2) RitsuLib 启动器互操作提供器：声明双去重 AssemblyMetadata、提供 InvokeRitsuLibSettingAction、
    #    调用 ThingsSettingsNavigator.OpenActive，且禁用旧 zh-CN 语言码。
    if provider_path.is_file():
        provider_text = provider_path.read_text(encoding="utf-8")
        if (
            '"RitsuLib.ModSettingsMirror.Mod.STS2_Things.DisableSources"' not in provider_text
            or '"baselib"' not in provider_text
        ):
            fail(
                errors,
                'config contract: RitsuLib provider must declare AssemblyMetadata '
                'RitsuLib.ModSettingsMirror.Mod.STS2_Things.DisableSources = "baselib"',
            )
        if (
            '"RitsuLib.BaseLibShortcut.Mod.STS2_Things.Enabled"' not in provider_text
            or '"false"' not in provider_text
        ):
            fail(
                errors,
                'config contract: RitsuLib provider must declare AssemblyMetadata '
                'RitsuLib.BaseLibShortcut.Mod.STS2_Things.Enabled = "false"',
            )
        if re.search(r"public\s+static\s+void\s+InvokeRitsuLibSettingAction\s*\(\s*string\s+\w+\s*\)", provider_text) is None:
            fail(errors, "config contract: RitsuLib provider must expose public static void InvokeRitsuLibSettingAction(string)")
        if "ThingsSettingsNavigator.OpenActive" not in provider_text:
            fail(errors, "config contract: RitsuLib provider must call ThingsSettingsNavigator.OpenActive")
        # RitsuLib 文本映射必须用游戏语言码（zhs/zht/en），禁用旧的 zh-CN 键（不匹配会退回英文）。
        if '"zh-CN"' in provider_text:
            fail(errors, "config contract: RitsuLib provider must use game language codes, not zh-CN")

    # 3) 可视化配置与启动器本地化：eng 与 zhs 的 settings_ui.json 均为合法 JSON，
    #    包含 STS2_THINGS.mod_title、STS2_THINGS-MULTIPLAYER_POLICY 与全部必填 THINGS_CFG_* 键，
    #    且两语言的 THINGS_CFG_* 键集完全对齐。
    required_labels = {
        "STS2_THINGS.mod_title",
        "STS2_THINGS-MULTIPLAYER_POLICY",
        *REQUIRED_THINGS_CFG_KEYS,
    }
    cfg_keys_by_lang: dict[str, set[str]] = {}
    for language in ("eng", "zhs"):
        loc_path = SOURCE / "localization" / language / "settings_ui.json"
        if not loc_path.is_file():
            fail(errors, f"config contract: {language} settings_ui localization is missing")
            continue
        try:
            loc = json.loads(loc_path.read_text(encoding="utf-8"))
        except json.JSONDecodeError as exception:
            fail(errors, f"config contract: {language} settings_ui is invalid JSON: {exception}")
            continue
        missing_labels = sorted(
            key for key in required_labels if not isinstance(loc.get(key), str) or not loc[key].strip()
        )
        if missing_labels:
            fail(
                errors,
                f"config contract: {language} settings_ui misses required non-empty labels: "
                + ", ".join(missing_labels),
            )
        cfg_keys_by_lang[language] = {key for key in loc if key.startswith("THINGS_CFG_")}

    if "eng" in cfg_keys_by_lang and "zhs" in cfg_keys_by_lang:
        parity_diff = sorted(cfg_keys_by_lang["eng"] ^ cfg_keys_by_lang["zhs"])
        if parity_diff:
            fail(
                errors,
                "config contract: THINGS_CFG_* key parity mismatch between eng and zhs settings_ui.json: "
                + ", ".join(parity_diff),
            )

    # 4) 主 csproj 必须排除桥目录；PCK 导出必须排除 bridges/**。
    project_text = (ROOT / "STS2_Things.csproj").read_text(encoding="utf-8")
    if 'bridges\\**\\*.cs' not in project_text:
        fail(errors, "config contract: main csproj must exclude bridges\\**\\*.cs")
    export_preset = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    if "bridges/**" not in export_preset:
        fail(errors, "config contract: PCK export must exclude bridges/**")



def slugify_class_name(name: str) -> str:
    # 与游戏 StringHelper.Slugify 一致：仅在小写后接大写处断词，再大写并压缩空白。
    return re.sub(r"(?<=[a-z])(?=[A-Z])", "_", name).upper().replace(" ", "_")


def audit_model_id_namespace(errors: list[str], pck: Path | None) -> None:
    localization_root = SOURCE / "localization"
    legacy_class_names: list[str] = []

    for (
        relative,
        type_name,
        base_type,
        category,
        legacy_entry,
        entry,
        table,
        suffix,
    ) in MODEL_ID_NAMESPACE_EXPECTATIONS:
        path = SOURCE / relative
        if not path.is_file():
            fail(errors, f"namespaced model source is missing: {relative}")
            continue
        text = path.read_text(encoding="utf-8")
        # v2.0.0 content models inherit through Things*Model base classes or ThingsSpineMonster.
        base_patterns = {
            "CardModel": "(?:CardModel|ThingsCardModel)",
            "EventModel": "(?:EventModel|ThingsEventModel)",
            "RelicModel": "(?:RelicModel|ThingsRelicModel)",
            "PowerModel": "(?:PowerModel|ThingsPowerModel)",
            "MonsterModel": "(?:MonsterModel|ThingsMonsterModel|ThingsSpineMonster)",
        }
        base_pattern = base_patterns.get(base_type, re.escape(base_type))
        if re.search(
            rf"public\s+sealed\s+(?:partial\s+)?class\s+{re.escape(type_name)}\s*:\s*{base_pattern}\b",
            text,
        ) is None:
            fail(errors, f"{relative} does not declare {type_name} : {base_type}")
        if not type_name.startswith("Things"):
            fail(errors, f"{relative} model type lacks the Things token: {type_name}")
        if slugify_class_name(type_name) != entry:
            fail(
                errors,
                f"{type_name} derives {slugify_class_name(type_name)}, expected {entry}",
            )
        expected_category = base_type.removesuffix("Model").upper()
        if category != expected_category:
            fail(errors, f"{type_name} category contract is {category}, expected {expected_category}")
        legacy_class_names.append(type_name.removeprefix("Things"))

        for language in ("eng", "zhs"):
            table_path = localization_root / language / f"{table}.json"
            if not table_path.is_file():
                fail(errors, f"missing {language} localization table: {table_path.relative_to(ROOT)}")
                continue
            values = json.loads(table_path.read_text(encoding="utf-8"))
            expected_key = f"{entry}.{suffix}"
            if not values.get(expected_key):
                fail(errors, f"{table_path.relative_to(ROOT)} missing non-empty {expected_key}")
            stale_keys = sorted(key for key in values if key.startswith(f"{legacy_entry}."))
            if stale_keys:
                fail(
                    errors,
                    f"{table_path.relative_to(ROOT)} retains legacy keys: {stale_keys}",
                )

    for legacy_relative, namespaced_relative in MODEL_RESOURCE_RENAMES:
        legacy_path = ROOT / legacy_relative
        namespaced_path = ROOT / namespaced_relative
        if legacy_path.exists():
            fail(errors, f"legacy ModelId resource remains: {legacy_relative}")
        if not namespaced_path.is_file():
            fail(errors, f"namespaced ModelId resource is missing: {namespaced_relative}")

    # Historical docs and art prompts retain original display names intentionally.
    # Runtime source and probe sources must not refer to the retired class symbols.
    source_paths = list(SOURCE.rglob("*.cs"))
    probe_paths = [
        path
        for path in (ROOT / "tools").rglob("*.cs")
        if "ThingsModelIdProbe" not in path.parts
    ]
    for path in sorted([*source_paths, *probe_paths]):
        text = path.read_text(encoding="utf-8")
        # 配置集成层（Config/）只含 UI 标签与键字符串，不是模型源码；显示名
        # （如 Backrooms/Medusa）天然包含旧类名词形，跳过旧类名扫描。
        if path.resolve() in CONFIG_PATHS:
            continue
        # Animation labels and comments are not model type references (e.g. "Recall").
        symbol_text = re.sub(r'(?s)/\*.*?\*/|//[^\n]*|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"', '', text)
        for legacy_class in legacy_class_names:
            # CacheMode.Reuse is an unrelated Godot enum member, so only reject
            # standalone class-symbol use rather than a dotted API member.
            if re.search(rf"(?<!\.)\b{re.escape(legacy_class)}\b", symbol_text):
                fail(errors, f"{path.relative_to(ROOT)} still uses legacy model type {legacy_class}")

    if pck is None:
        return
    if not pck.is_file():
        fail(errors, f"final PCK is missing: {pck}")
        return

    payload = pck.read_bytes()
    for (
        _relative,
        _type_name,
        _base_type,
        category,
        legacy_entry,
        entry,
        _table,
        suffix,
    ) in MODEL_ID_NAMESPACE_EXPECTATIONS:
        legacy_model_id = f"{category}.{legacy_entry}".encode("ascii")
        legacy_localization_key = f'"{legacy_entry}.'.encode("ascii")
        expected_localization_key = f'"{entry}.{suffix}"'.encode("ascii")
        if legacy_model_id in payload:
            fail(errors, f"final PCK retains legacy ModelId {legacy_model_id.decode('ascii')}")
        if legacy_localization_key in payload:
            fail(errors, f"final PCK retains legacy localization entry {legacy_entry}")
        if expected_localization_key not in payload:
            fail(errors, f"final PCK is missing localization entry {entry}.{suffix}")
    for legacy_relative, namespaced_relative in MODEL_RESOURCE_RENAMES:
        legacy_bytes = legacy_relative.encode("utf-8")
        namespaced_bytes = namespaced_relative.encode("utf-8")
        if legacy_bytes in payload:
            fail(errors, f"final PCK retains legacy ModelId resource {legacy_relative}")
        if namespaced_bytes not in payload:
            fail(errors, f"final PCK is missing namespaced ModelId resource {namespaced_relative}")


# 活体巨岩（Living Megalith / cave_god）合同：手臂 MoveState 走 MoveId() 映射、核心用目标类型
# new(...)，通用 bestiary 正则都覆盖不到，这里单独校验本地化键、显示名、打击帧与新增资源。
CAVE_GOD_TIMING_EVENTS = {
    # const name: (spine animation, event name, occurrence index)
    "JabsHit1": ("alternating_jabs", "central_hit", 0),
    "JabsHit2": ("alternating_jabs", "central_hit", 1),
    "JabsHit3": ("alternating_jabs", "central_hit", 2),
    "CentralSlamHit": ("central_slam", "central_hit", 0),
    "DoubleFistCrushHit": ("double_fist_crush", "central_hit", 0),
    "FrontSweepHit": ("front_sweep", "central_hit", 0),
    "HeavyPunchHit": ("leftpunch", "central_hit", 0),
    "CardSnatchTouch": ("card_snatch", "central_hit", 0),
    "CardSnatchClose": ("card_snatch", "card_snatch", 0),
}
CAVE_GOD_TIMING_TOLERANCE = 0.05


def _spine_clip_length(animation: dict) -> float:
    length = 0.0
    stack = [animation]
    while stack:
        node = stack.pop()
        if isinstance(node, dict):
            if isinstance(node.get("time"), (int, float)):
                length = max(length, float(node["time"]))
            stack.extend(node.values())
        elif isinstance(node, list):
            stack.extend(node)
    return length


def verify_cave_god_contract(errors: list[str]) -> None:
    monsters = SOURCE / "Monsters"
    body_text = "\n".join(
        path.read_text(encoding="utf-8") for path in sorted(monsters.glob("ThingsCaveGodBody*.cs"))
    )
    hand_text = "\n".join(
        path.read_text(encoding="utf-8") for path in sorted(monsters.glob("ThingsCaveGodHand*.cs"))
    )

    constants = dict(re.findall(r'\b(\w+Id)\s*=\s*"([A-Z0-9_]+)"', body_text))
    body_moves = {constants[name] for name in re.findall(r"\bnew\(\s*(\w+Id)\s*,", body_text) if name in constants}
    hand_moves = set(re.findall(r'Action\.\w+\s*=>\s*"([A-Z0-9_]+)"', hand_text))
    if len(body_moves) != 14:
        fail(errors, f"cave_god: expected 14 body move states, parsed {len(body_moves)}: {sorted(body_moves)}")
    if len(hand_moves) != 11:
        fail(errors, f"cave_god: ThingsCaveGodHand.MoveId must map all 11 actions, parsed {sorted(hand_moves)}")
    if "nameof(Action." in hand_text or "action.ToString()" in hand_text:
        fail(errors, "cave_god: hand move ids must come from MoveId(), not enum names")
    # Native CreatureCmd.Stun inserts a STUNNED state into any monster.
    hand_moves.add("STUNNED")
    expected = {f"THINGS_CAVE_GOD_BODY.moves.{m}.title" for m in body_moves}
    expected.add("THINGS_CAVE_GOD_BODY.moves.STUNNED.title")
    for part in ("LEFT_HAND", "RIGHT_HAND"):
        expected |= {f"THINGS_CAVE_GOD_{part}.moves.{m}.title" for m in hand_moves}

    display_names = {
        "zhs": {"THINGS_CAVE_GOD_BODY.name": "活体巨岩", "THINGS_CAVE_GOD_LEFT_HAND.name": "巨岩左臂",
                "THINGS_CAVE_GOD_RIGHT_HAND.name": "巨岩右臂"},
        "eng": {"THINGS_CAVE_GOD_BODY.name": "Living Megalith", "THINGS_CAVE_GOD_LEFT_HAND.name": "Megalith Left Arm",
                "THINGS_CAVE_GOD_RIGHT_HAND.name": "Megalith Right Arm"},
    }
    encounter_titles = {"zhs": "活体巨岩", "eng": "Living Megalith"}
    for lang in ("eng", "zhs"):
        loc = SOURCE / "localization" / lang
        table = json.loads((loc / "monsters.json").read_text(encoding="utf-8-sig"))
        for key in sorted(expected - set(table)):
            fail(errors, f"cave_god: {lang}/monsters.json missing {key}")
        stale = sorted(
            key for key in table
            if re.match(r"THINGS_CAVE_GOD_(BODY|LEFT_HAND|RIGHT_HAND)\.moves\.", key) and key not in expected
        )
        if stale:
            fail(errors, f"cave_god: {lang}/monsters.json has stale move keys: {stale}")
        legacy = sorted(key for key in table if key.startswith("THINGS_CAVE_GOD."))
        if legacy:
            fail(errors, f"cave_god: {lang}/monsters.json keeps unused legacy entry keys: {legacy}")
        for key, value in display_names[lang].items():
            if table.get(key) != value:
                fail(errors, f"cave_god: {lang} {key} must be {value!r}, got {table.get(key)!r}")
        encounters = json.loads((loc / "encounters.json").read_text(encoding="utf-8-sig"))
        if encounters.get("THINGS_CAVE_GOD_BOSS_ENCOUNTER.title") != encounter_titles[lang]:
            fail(errors, f"cave_god: {lang} encounter title must be {encounter_titles[lang]!r}")
        powers = json.loads((loc / "powers.json").read_text(encoding="utf-8-sig"))
        for power in (
            "THINGS_CAVE_GOD_ANCIENT_CORE_POWER",
            "THINGS_CAVE_GOD_AGING_POWER",
            "THINGS_CAVE_GOD_BROKEN_BLADE_POWER",
            "THINGS_CAVE_GOD_SHATTERED_SHIELD_POWER",
            "THINGS_CAVE_GOD_PENDING_TRIAL_POWER",
        ):
            for suffix in ("title", "description", "smartDescription"):
                if not powers.get(f"{power}.{suffix}"):
                    fail(errors, f"cave_god: {lang}/powers.json missing {power}.{suffix}")
        cards = json.loads((loc / "cards.json").read_text(encoding="utf-8-sig"))
        for trial_card in ("THINGS_CAVE_GOD_BROKEN_BLADE_TRIAL", "THINGS_CAVE_GOD_SHATTERED_SHIELD_TRIAL"):
            for suffix in ("title", "description"):
                if not cards.get(f"{trial_card}.{suffix}"):
                    fail(errors, f"cave_god: {lang}/cards.json missing {trial_card}.{suffix}")

    # Core & trial power icons: 256px source + 64px packed + atlas entry, all RGBA.
    for power in (
        "things_cave_god_ancient_core_power",
        "things_cave_god_aging_power",
        "things_cave_god_broken_blade_power",
        "things_cave_god_shattered_shield_power",
    ):
        for suffix, size in (("", (256, 256)), ("_packed", (64, 64))):
            icon = ROOT / "images" / "powers" / f"{power}{suffix}.png"
            if not icon.is_file():
                fail(errors, f"cave_god: missing power icon {icon.relative_to(ROOT)}")
                continue
            with Image.open(icon) as image:
                if image.mode != "RGBA" or image.size != size:
                    fail(errors, f"cave_god: {icon.relative_to(ROOT)} must be RGBA {size}, got {image.mode} {image.size}")
        atlas = ROOT / "images" / "atlases" / "power_atlas.sprites" / f"{power}.tres"
        if not atlas.is_file() or f"res://images/powers/{power}_packed.png" not in atlas.read_text(encoding="utf-8"):
            fail(errors, f"cave_god: atlas entry {atlas.relative_to(ROOT)} missing or not pointing at the packed icon")

    # Gameplay impact waits must match the Spine hit events they drive.
    timing_text = (SOURCE / "Visuals" / "CaveGodAnimTiming.cs").read_text(encoding="utf-8")
    timings = {name: float(value) for name, value in re.findall(r"const float (\w+) = ([0-9.]+)f;", timing_text)}
    spine = json.loads((ROOT / "animations/monsters/cave_god/cave_god.spjson").read_text(encoding="utf-8"))
    animations = spine.get("animations", {})
    for name, (clip, event, index) in CAVE_GOD_TIMING_EVENTS.items():
        times = [float(e.get("time", 0.0)) for e in animations.get(clip, {}).get("events", []) if e.get("name") == event]
        if name not in timings:
            fail(errors, f"cave_god: CaveGodAnimTiming.{name} is missing")
        elif index >= len(times):
            fail(errors, f"cave_god: spine clip {clip} lacks {event} #{index + 1}")
        elif abs(timings[name] - times[index]) > CAVE_GOD_TIMING_TOLERANCE:
            fail(errors, f"cave_god: CaveGodAnimTiming.{name}={timings[name]} drifts from {clip}/{event} at {times[index]}")
    sweep_length = _spine_clip_length(animations.get("front_sweep", {}))
    if abs(timings.get("FrontSweepLength", -1.0) - sweep_length) > CAVE_GOD_TIMING_TOLERANCE:
        fail(errors, f"cave_god: FrontSweepLength must match front_sweep clip length {sweep_length:.2f}")
    punch_length = _spine_clip_length(animations.get("leftpunch", {}))
    if abs(timings.get("HeavyPunchLength", -1.0) - punch_length) > CAVE_GOD_TIMING_TOLERANCE:
        fail(errors, f"cave_god: HeavyPunchLength must match leftpunch clip length {punch_length:.2f}")
    for clip in ("card_snatch", "card_snatch_angry", "card_snatch_right", "card_snatch_right_angry"):
        if abs(timings.get("CardSnatchLength", -1.0) - _spine_clip_length(animations.get(clip, {}))) > CAVE_GOD_TIMING_TOLERANCE:
            fail(errors, f"cave_god: {clip} must match CardSnatchLength")
    snatch_motion = json.loads((ROOT / "source_assets/monsters/cave_god_motion/card_snatch_motion.json").read_text(encoding="utf-8"))
    for field, constant in {"launch": "Launch", "touch": "Touch", "close": "Close", "retract": "Retract", "settled": "Settled", "duration": "Length"}.items():
        if abs(timings.get("CardSnatch" + constant, -1) - snatch_motion[field]) > 0.001:
            fail(errors, f"cave_god: CardSnatch{constant} disagrees with the authored motion")
    for literal in ("Cmd.Wait(0.90f)", "Cmd.Wait(1.98f)", "Cmd.Wait(0.64f)", "Cmd.Wait(1.25f)"):
        if literal in body_text or literal in hand_text:
            fail(errors, f"cave_god: hard-coded impact wait {literal} bypasses CaveGodAnimTiming")



def verify_origin_fogmog_motion(errors: list[str]) -> None:
    model = (SOURCE / "Monsters/ThingsOriginFogmog.cs").read_text(encoding="utf-8")
    rig = json.loads((SOURCE / "animations/monsters/origin_fogmog/origin_fogmog.spjson").read_text(encoding="utf-8"))
    times = {name: float(value) for name, value in re.findall(r"const float (\w+) = ([0-9.]+)f;", model)}
    for constant, clip, event in (
        ("SwipeContact", "attack", "attack_hit"), ("HeadbuttContact", "headbutt", "attack_hit"),
        ("SummonRelease", "summon", "thrust_start"), ("HealRelease", "power_up", "spores_start"),
    ):
        events = [e["time"] for e in rig["animations"][clip].get("events", []) if e["name"] == event]
        if len(events) != 1 or abs(events[0] - times.get(constant, -1)) > .001:
            fail(errors, f"Origin Fogmog {constant} does not match {clip}/{event}")
    match = re.search(r"TripleContacts = \[([^]]+)\]", model)
    triple = [float(v) for v in re.findall(r"([0-9.]+)f", match.group(1))] if match else []
    hits = [e["time"] for e in rig["animations"]["triple_attack"].get("events", []) if e["name"] == "attack_hit"]
    if triple != hits or len(hits) != 3:
        fail(errors, "Origin Fogmog triple attack contact frames disagree with gameplay")


def verify_v2_architectural_invariants(errors: list[str]) -> None:
    content_dirs = (
        "Acts",
        "Afflictions",
        "Cards",
        "Enchantments",
        "Encounters",
        "Events",
        "Modifiers",
        "Monsters",
        "Potions",
        "Powers",
        "Relics",
    )
    for folder in content_dirs:
        folder_path = SOURCE / folder
        if not folder_path.is_dir():
            continue
        for cs_path in sorted(folder_path.rglob("*.cs")):
            text = cs_path.read_text(encoding="utf-8")
            if re.search(r"^\s*#if\b", text, re.MULTILINE):
                fail(
                    errors,
                    f"v2 invariant: {cs_path.relative_to(ROOT)} embeds #if preprocessor directive in content layer",
                )

    for cs_path in sorted(SOURCE.rglob("*.cs")):
        text = cs_path.read_text(encoding="utf-8")
        if re.search(r"\bTestMode\.IsOn\s*=", text):
            fail(
                errors,
                f"v2 invariant: {cs_path.relative_to(ROOT)} mutates global TestMode.IsOn",
            )
        stripped = re.sub(r'(?s)/\*.*?\*/|//[^\n]*|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"', "", text)
        if re.search(r"\bcatch\s*\{", stripped):
            fail(
                errors,
                f"v2 invariant: {cs_path.relative_to(ROOT)} contains bare catch {{}} without exception type",
            )

    for cs_path in sorted((SOURCE / "Monsters").rglob("*.cs")):
        text = cs_path.read_text(encoding="utf-8")
        if re.search(r"Cmd\.Wait\([^;\n]*GetTrackTime\s*\(", text):
            fail(
                errors,
                f"v2 invariant: {cs_path.relative_to(ROOT)} passes non-deterministic GetTrackTime() into Cmd.Wait",
            )

    retired_paths = (
        SOURCE / "Encounters" / "HumanFaceColumnWeak.cs",
        SOURCE / "Encounters" / "ThingsHumanFaceColumnWeak.cs",
        SOURCE / "Encounters" / "ThingsSpongeLeechWeak.cs",
        SOURCE / "Encounters" / "ThingsSilkMothWeak.cs",
        SOURCE / "Encounters" / "ThingsSilkMothEncounter.cs",
        SOURCE / "Encounters" / "ThingsCaveMawEncounter.cs",
        SOURCE / "Encounters" / "ThingsCaveMawSnailEncounter.cs",
        SOURCE / "Encounters" / "ThingsSpongeSnailEncounter.cs",
        SOURCE / "Encounters" / "ThingsLanternMothEncounter.cs",
        SOURCE / "Cards" / "CaveGodMartialTrial.cs",
        SOURCE / "Cards" / "CaveGodArcaneTrial.cs",
        SOURCE / "Cards" / "ThingsCaveGodCrystalShard.cs",
        SOURCE / "Cards" / "ThingsRecall.cs",
        SOURCE / "Powers" / "CaveGodMartialPower.cs",
        SOURCE / "Powers" / "CaveGodArcanePower.cs",
        SOURCE / "Powers" / "ThingsCaveGodCrystalVeinPower.cs",
        SOURCE / "Powers" / "ThingsCaveGodFissurePower.cs",
        SOURCE / "Powers" / "ThingsRecallPower.cs",
        SOURCE / "Powers" / "ThingsSoulfyshDiseasePower.cs",
        SOURCE / "Hooks" / "DrawFromDiscardPatch.cs",
        SOURCE / "Visuals" / "NThingsCreatureVisuals.cs",
        SOURCE / "Visuals" / "GeneratedCutoutRigData.cs",
    )
    for retired in retired_paths:
        if retired.exists():
            fail(errors, f"v2 invariant: retired file still exists: {retired.relative_to(ROOT)}")

    migrator_path = SOURCE / "Platform" / "LegacyIdMigrator.cs"
    if not migrator_path.is_file():
        fail(errors, "v2 invariant: Platform/LegacyIdMigrator.cs is missing")
    else:
        migrator_text = migrator_path.read_text(encoding="utf-8")
        entries = re.findall(
            r'new\(\s*"[A-Z_]+"\s*,\s*"[A-Z0-9_]+"\s*,\s*"[A-Z0-9_]+"\s*,\s*(?:true|false)\s*\)',
            migrator_text,
        )
        if len(entries) != 139:
            fail(
                errors,
                f"v2 invariant: LegacyIdMigrator declares {len(entries)} mappings, expected 139",
            )


def _parse_encounter_slots(
    path: Path,
    text: str,
    str_consts: dict[tuple[str, str], str],
    int_consts: dict[tuple[str, str], int],
) -> list[str]:
    match = re.search(
        r"public\s+override\s+IReadOnlyList<string>\s+Slots\s*=>\s*(.*?);",
        text,
        re.DOTALL,
    )
    if match is None:
        return []
    expr = match.group(1)
    helpers = {
        hm.group(1): (hm.group(2), hm.group(3))
        for hm in re.finditer(
            r'string\s+(\w+)\(\s*int\s+(\w+)\s*\)\s*\{[^}]*return\s+\$"([^"]+)"\s*;',
            text,
            re.DOTALL,
        )
    }
    token_re = re.compile(
        r'Enumerable\.Range\(\s*(\w+)\s*,\s*(\w+)\s*\)\.Select\(\s*(?:(\w+)\s*=>\s*\$"([^"]+)"|(\w+))\s*\)'
        r'|"([^"]+)"'
        r"|\b([A-Za-z_]\w*)\.([A-Za-z_]\w*)\b"
        r"|\b([A-Za-z_]\w*)\b"
    )

    def resolve_int(tok: str) -> int:
        return int(tok) if tok.isdigit() else int_consts[(path.name, tok)]

    slots: list[str] = []
    for tm in token_re.finditer(expr):
        if tm.group(1) is not None:
            start = resolve_int(tm.group(1))
            count = resolve_int(tm.group(2))
            if tm.group(3) is not None:
                var_name, tpl = tm.group(3), tm.group(4)
            else:
                var_name, tpl = helpers[tm.group(5)]
            for value in range(start, start + count):
                slots.append(
                    tpl.replace(f"{{{var_name}}}", str(value)).replace(
                        f"{{{var_name} + 1}}", str(value + 1)
                    )
                )
        elif tm.group(6) is not None:
            slots.append(tm.group(6))
        elif tm.group(7) is not None:
            const_key = (tm.group(7), tm.group(8))
            if const_key in str_consts:
                slots.append(str_consts[const_key])
        elif tm.group(9) is not None:
            const_key = (path.name, tm.group(9))
            if const_key in str_consts:
                slots.append(str_consts[const_key])
    return slots


def verify_encounters_localization_and_scripts(errors: list[str]) -> None:
    loc_root = SOURCE / "localization"
    placeholder_re = re.compile(r"\{([A-Za-z0-9_]+)(?:[:}|])")
    invalid_bbcode_n = re.compile(r"\[n\]", re.IGNORECASE)

    # 1) Reject literal [n] invalid BBCode tags across localization/{eng,zhs}/*.json.
    for lang in ("eng", "zhs"):
        for json_path in sorted((loc_root / lang).glob("*.json")):
            data = json.loads(json_path.read_text(encoding="utf-8-sig"))
            for key, value in data.items():
                if isinstance(value, str) and invalid_bbcode_n.search(value):
                    fail(
                        errors,
                        f"{json_path.relative_to(ROOT)}:{key} contains invalid literal [n] BBCode tag",
                    )

    # 2) Every concrete EncounterModel has <ID>.loss in eng & zhs with matching {Placeholder} sets,
    #    and every HasScene => true encounter has scenes/encounters/<slug>.tscn whose Marker2D child names match Slots.
    eng_enc = json.loads((loc_root / "eng" / "encounters.json").read_text(encoding="utf-8-sig"))
    zhs_enc = json.loads((loc_root / "zhs" / "encounters.json").read_text(encoding="utf-8-sig"))

    str_consts: dict[tuple[str, str], str] = {}
    int_consts: dict[tuple[str, str], int] = {}
    for const_source in [
        *sorted((SOURCE / "Encounters").glob("*.cs")),
        *sorted((SOURCE / "Monsters").glob("*.cs")),
    ]:
        cs_text = const_source.read_text(encoding="utf-8")
        cls_match = re.search(
            r"(?:public|internal)\s+(?:sealed\s+|static\s+|abstract\s+)?(?:partial\s+)?class\s+(\w+)",
            cs_text,
        )
        cls_prefix = cls_match.group(1) if cls_match else ""
        for name, val in re.findall(r'\bconst\s+string\s+(\w+)\s*=\s*"([^"]+)"', cs_text):
            str_consts[(const_source.name, name)] = val
            if cls_prefix:
                str_consts[(cls_prefix, name)] = val
        for name, val in re.findall(r"\bconst\s+int\s+(\w+)\s*=\s*(\d+)", cs_text):
            int_consts[(const_source.name, name)] = int(val)
            if cls_prefix:
                int_consts[(cls_prefix, name)] = int(val)

    for enc_path in sorted((SOURCE / "Encounters").glob("*.cs")):
        text = enc_path.read_text(encoding="utf-8")
        cls_match = re.search(
            r"public\s+(?!abstract\b)(?:sealed\s+)?(?:partial\s+)?class\s+(\w+)\s*:\s*(?:EncounterModel|ModBossEncounter)\b",
            text,
        )
        if cls_match is None:
            continue

        class_name = cls_match.group(1)
        encounter_id = slugify_class_name(class_name)
        loss_key = f"{encounter_id}.loss"
        eng_loss = eng_enc.get(loss_key)
        zhs_loss = zhs_enc.get(loss_key)
        if not isinstance(eng_loss, str) or not eng_loss.strip():
            fail(errors, f"eng/encounters.json missing non-empty {loss_key} for {class_name}")
        if not isinstance(zhs_loss, str) or not zhs_loss.strip():
            fail(errors, f"zhs/encounters.json missing non-empty {loss_key} for {class_name}")
        if isinstance(eng_loss, str) and isinstance(zhs_loss, str):
            eng_vars = set(placeholder_re.findall(eng_loss))
            zhs_vars = set(placeholder_re.findall(zhs_loss))
            if eng_vars != zhs_vars:
                fail(
                    errors,
                    f"encounters.json {loss_key} placeholder mismatch between eng {sorted(eng_vars)} and zhs {sorted(zhs_vars)}",
                )

        if re.search(r"\bHasScene\s*=>\s*true\b", text):
            scene_path = ROOT / "scenes" / "encounters" / f"{encounter_id.lower()}.tscn"
            if not scene_path.is_file():
                fail(
                    errors,
                    f"{class_name} declares HasScene => true but {scene_path.relative_to(ROOT)} is missing",
                )
                continue
            scene_text = scene_path.read_text(encoding="utf-8")
            markers = re.findall(
                r'\[node name="([^"]+)" type="Marker2D"\s+parent="\."\]',
                scene_text,
            )
            slots = _parse_encounter_slots(enc_path, text, str_consts, int_consts)
            if not slots:
                fail(errors, f"{class_name} declares HasScene => true without resolvable Slots")
            elif set(markers) != set(slots) or len(markers) != len(slots):
                fail(
                    errors,
                    f"{scene_path.relative_to(ROOT)} Marker2D children {markers} do not match {class_name}.Slots {slots}",
                )

    # 3) Every .ps1 file under scripts/ and services/ containing non-ASCII bytes begins with UTF-8 BOM.
    ps1_paths = sorted([*(ROOT / "scripts").rglob("*.ps1"), *(ROOT / "services").rglob("*.ps1")])
    for ps1_path in ps1_paths:
        raw = ps1_path.read_bytes()
        if any(byte >= 0x80 for byte in raw) and not raw.startswith(b"\xef\xbb\xbf"):
            fail(
                errors,
                f"{ps1_path.relative_to(ROOT)} contains non-ASCII bytes without UTF-8 BOM (EF BB BF)",
            )


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--pck",
        type=Path,
        help="scan the final exported PCK for retired ModelId entries and resources",
    )
    return parser.parse_args()


def verify_intentgraph_contract(errors: list[str]) -> None:
    def_path = ROOT / "STS2_Things" / "intentgraph.json"
    if not def_path.is_file():
        fail(errors, f"missing IntentGraph2 definitions file: {def_path}")
        return
    try:
        defs = json.loads(def_path.read_text(encoding="utf-8"))
    except Exception as exc:
        fail(errors, f"invalid JSON in {def_path}: {exc}")
        return
    if not isinstance(defs, dict):
        fail(errors, f"{def_path} root must be a JSON object")
        return

    source_dir = ROOT / "STS2_Things"
    monsters_dir = source_dir / "Monsters"
    cls_pat = re.compile(
        r"^\s*(?:public|internal)\s+(?:(?P<mods>(?:sealed|abstract|partial|static)\s+)*)class\s+(?P<name>[A-Za-z0-9_]+)\s*(?::\s*(?P<bases>[^{]+))?",
        re.M,
    )
    base_map: dict[str, str] = {}
    for cs in sorted(source_dir.rglob("*.cs")):
        for m in cls_pat.finditer(cs.read_text(encoding="utf-8")):
            name = m.group("name")
            bases = [b.strip().split("<")[0] for b in (m.group("bases") or "").split(",") if b.strip()]
            if bases or name not in base_map:
                base_map[name] = bases[0] if bases else ""

    def inherits_monster_model(cls_name: str) -> bool:
        cur = cls_name
        seen: set[str] = set()
        while cur and cur not in seen:
            seen.add(cur)
            parent = base_map.get(cur, "")
            if parent == "MonsterModel":
                return True
            cur = parent
        return False

    expected: set[str] = set()
    for cs in sorted(monsters_dir.glob("*.cs")):
        for m in cls_pat.finditer(cs.read_text(encoding="utf-8")):
            mods = (m.group("mods") or "").split()
            name = m.group("name")
            if "abstract" not in mods and "static" not in mods and inherits_monster_model(name):
                expected.add(f"STS2_Things.Monsters.{name}")

    missing = sorted(expected - set(defs.keys()))
    extra = sorted(set(defs.keys()) - expected)
    if missing:
        fail(errors, f"intentgraph.json missing concrete MonsterModel classes: {missing}")
    if extra:
        fail(errors, f"intentgraph.json contains unexpected monster keys: {extra}")

    export_cfg = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    if "STS2_Things/intentgraph.json" not in export_cfg:
        fail(errors, "export_presets.cfg include_filter does not include STS2_Things/intentgraph.json")

    forbidden_powers = {
        "THINGS_BOWLBUG_SEQUENCE_POWER",
        "THINGS_CAVE_GOD_PENDING_TRIAL_POWER",
        "THINGS_GRAVETIDE_MINION_POWER",
        "THINGS_LEGACY_PROGRESS_POWER",
        "THINGS_RADIO_RECEPTION_STATE_POWER",
        "THINGS_REVERSE_SURGE_POWER",
        "THINGS_ROCK_CRAWL_STATE_POWER",
        "THINGS_SHIFTY_PARTNERS_POWER",
        "THINGS_SPONGE_DAMAGE_PROGRESS_POWER",
        "THINGS_ABYSSAL_SURGE_POWER",
        "THINGS_SOLAR_MARK_POWER",
    }
    loc_tables: dict[str, dict[str, str]] = {}
    for lang in ("eng", "zhs"):
        lp = ROOT / "STS2_Things" / "localization" / lang / "intentgraph.json"
        if not lp.is_file():
            fail(errors, f"missing IntentGraph2 localization table: {lp}")
            return
        parsed = json.loads(lp.read_text(encoding="utf-8"))
        if not isinstance(parsed, dict):
            fail(errors, f"{lp} must be a JSON object")
            return
        loc_tables[lang] = parsed
    if set(loc_tables["eng"].keys()) != set(loc_tables["zhs"].keys()):
        fail(errors, "eng/zhs localization/intentgraph.json keysets differ")
    builtin_ig2_keys = {"ui.Otherwise"}
    all_loc_keys = set(loc_tables["eng"].keys()) | builtin_ig2_keys
    monsters_loc_zhs = json.loads((ROOT / "STS2_Things" / "localization" / "zhs" / "monsters.json").read_text(encoding="utf-8"))
    monsters_loc_eng = json.loads((ROOT / "STS2_Things" / "localization" / "eng" / "monsters.json").read_text(encoding="utf-8"))
    known_monster_move_keys = set(monsters_loc_zhs.keys()) | set(monsters_loc_eng.keys())
    powers_loc_eng = json.loads((ROOT / "STS2_Things" / "localization" / "eng" / "powers.json").read_text(encoding="utf-8"))
    cards_loc_eng = json.loads((ROOT / "STS2_Things" / "localization" / "eng" / "cards.json").read_text(encoding="utf-8"))
    known_things_powers = {k.split(".", 1)[0] for k in powers_loc_eng if k.startswith("THINGS_")}
    known_things_cards = {k.split(".", 1)[0] for k in cards_loc_eng if k.startswith("THINGS_")}

    allowed_entry_keys = {
        "condition", "alternativeMonsterId", "upToDateCondition",
        "graph", "graphPatch", "stateMachine", "secondaryInitialStates", "moveReplacements",
    }
    allowed_graph_patch_keys = {"width", "height", "icons", "iconGroups", "labels", "arrows", "moves", "expand"}
    allowed_label_keys = {"x", "y", "text", "align", "fontSize", "relativeTo"}
    allowed_aligns = {"left", "center", "right"}
    allowed_mr_keys = {"intentOverrides", "arrowOverride", "currentMoveCondition"}
    allowed_io_keys = {"details", "valueText", "timesText", "volatileValueText"}
    allowed_detail_keys = {"type", "id", "value", "valueText"}
    allowed_node_keys = {
        "name", "node", "moveName", "alternativeMoveNames", "followUpState",
        "children", "label", "offset", "isInitialState", "initialStatePriority",
        "horizontalLayout", "notSimpleLoopStart", "placeholderIntentCount",
    }

    referenced_loc: set[str] = set()

    def check_node(node: object, ctx: str, sm_ids: set[str], prefix: str = "") -> None:
        if not isinstance(node, dict):
            return
        bad = set(node.keys()) - allowed_node_keys
        if bad:
            fail(errors, f"{ctx} stateMachine node has unknown keys: {sorted(bad)}")
        lbl = node.get("label")
        if isinstance(lbl, str):
            if lbl not in all_loc_keys:
                fail(errors, f"{ctx} stateMachine node missing loc key {lbl!r}")
            else:
                referenced_loc.add(lbl)
        nid = node.get("name") or node.get("moveName")
        cur_path = f"{prefix}/{nid}" if isinstance(nid, str) and nid else prefix
        if cur_path:
            sm_ids.add(cur_path)
        for ch in node.get("children") or []:
            if isinstance(ch, dict):
                clbl = ch.get("label")
                if isinstance(clbl, str):
                    if clbl not in all_loc_keys:
                        fail(errors, f"{ctx} stateMachine child missing loc key {clbl!r}")
                    else:
                        referenced_loc.add(clbl)
                inner = ch.get("node")
                if isinstance(inner, dict):
                    check_node(inner, ctx, sm_ids, cur_path)
                else:
                    check_node(ch, ctx, sm_ids, cur_path)

    for mkey, val in defs.items():
        if isinstance(val, list):
            entries = val
        elif isinstance(val, dict):
            entries = [val]
        else:
            fail(errors, f"intentgraph.json[{mkey}] must be a dict or list of dicts")
            continue
        if isinstance(val, list) and any(isinstance(e, dict) and e.get("condition") == "true" for e in val):
            if not isinstance(val[0], dict) or val[0].get("condition") != "true":
                fail(errors, f"intentgraph.json[{mkey}] must place condition='true' first")
        seen_conds: set[str] = set()
        for ei, entry in enumerate(entries):
            ctx = f"intentgraph.json[{mkey}][{ei}]"
            if not isinstance(entry, dict):
                fail(errors, f"{ctx} must be a JSON object")
                continue
            bad_entry = set(entry.keys()) - allowed_entry_keys
            if bad_entry:
                fail(errors, f"{ctx} has unknown keys: {sorted(bad_entry)}")
            cond = entry.get("condition")
            if isinstance(cond, str):
                if cond in seen_conds:
                    fail(errors, f"{ctx} duplicate condition {cond!r}")
                seen_conds.add(cond)

            sm_ids: set[str] = set()
            sm = entry.get("stateMachine")
            if isinstance(sm, list):
                for n in sm:
                    check_node(n, ctx, sm_ids)
            elif isinstance(sm, dict):
                check_node(sm, ctx, sm_ids)

            gp = entry.get("graphPatch")
            if isinstance(gp, dict):
                bad_gp = set(gp.keys()) - allowed_graph_patch_keys
                if bad_gp:
                    fail(errors, f"{ctx}.graphPatch has unknown keys: {sorted(bad_gp)}")
                labels = gp.get("labels") or []
                if labels and gp.get("expand") is not True:
                    fail(errors, f"{ctx}.graphPatch with labels must set expand=true")
                for li, lbl in enumerate(labels):
                    if not isinstance(lbl, dict):
                        fail(errors, f"{ctx}.graphPatch.labels[{li}] must be an object")
                        continue
                    bad_lbl = set(lbl.keys()) - allowed_label_keys
                    if bad_lbl:
                        fail(errors, f"{ctx}.graphPatch.labels[{li}] has unknown keys: {sorted(bad_lbl)}")
                    align = lbl.get("align")
                    if align is not None and align not in allowed_aligns:
                        fail(errors, f"{ctx}.graphPatch.labels[{li}] invalid align {align!r}")
                    rel = lbl.get("relativeTo")
                    if rel is not None:
                        if not isinstance(rel, str) or not rel.startswith("/") or rel == "/NODE":
                            fail(errors, f"{ctx}.graphPatch.labels[{li}] invalid relativeTo {rel!r}")
                        elif sm_ids and rel not in sm_ids:
                            fail(errors, f"{ctx}.graphPatch.labels[{li}] relativeTo {rel!r} not in custom stateMachine")
                    ltxt = lbl.get("text")
                    if isinstance(ltxt, str):
                        if ltxt not in all_loc_keys:
                            fail(errors, f"{ctx} missing loc key {ltxt!r}")
                        else:
                            referenced_loc.add(ltxt)

            mr = entry.get("moveReplacements")
            if mr is not None:
                if not isinstance(mr, dict):
                    fail(errors, f"{ctx}.moveReplacements must be a JSON object")
                else:
                    for mid, ov in mr.items():
                        if isinstance(ov, list):
                            ios = ov
                        elif isinstance(ov, dict):
                            bad_mr = set(ov.keys()) - allowed_mr_keys
                            if bad_mr:
                                fail(errors, f"{ctx}.moveReplacements[{mid!r}] has unknown keys: {sorted(bad_mr)}")
                            ios = ov.get("intentOverrides") or []
                        else:
                            fail(errors, f"{ctx}.moveReplacements[{mid!r}] must be a list or object")
                            continue
                        for ii, io in enumerate(ios):
                            if io is None:
                                continue
                            if not isinstance(io, dict):
                                fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}] must be null or object")
                                continue
                            bad_io = set(io.keys()) - allowed_io_keys
                            if bad_io:
                                fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}] has unknown keys: {sorted(bad_io)}")
                            for tk in ("valueText", "timesText", "volatileValueText"):
                                tv = io.get(tk)
                                if isinstance(tv, str) and (tv.startswith("things.") or tv.startswith("branch.")):
                                    if tv not in all_loc_keys:
                                        fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}].{tk} missing loc key {tv!r}")
                                    else:
                                        referenced_loc.add(tv)
                            for di, det in enumerate(io.get("details") or []):
                                if not isinstance(det, dict):
                                    fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}].details[{di}] must be object")
                                    continue
                                bad_det = set(det.keys()) - allowed_detail_keys
                                if bad_det:
                                    fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}].details[{di}] unknown keys: {sorted(bad_det)}")
                                dtype = det.get("type")
                                did = det.get("id")
                                if dtype not in ("power", "card"):
                                    fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}].details[{di}] invalid type {dtype!r}")
                                if did in forbidden_powers:
                                    fail(errors, f"{ctx} references iconless power {did!r}")
                                if isinstance(did, str) and did.startswith("THINGS_"):
                                    if dtype == "power" and did not in known_things_powers:
                                        fail(errors, f"{ctx} references unknown custom power {did!r}")
                                    elif dtype == "card" and did not in known_things_cards:
                                        fail(errors, f"{ctx} references unknown custom card {did!r}")
                                dvt = det.get("valueText")
                                if isinstance(dvt, str) and (dvt.startswith("things.") or dvt.startswith("branch.")):
                                    if dvt not in all_loc_keys:
                                        fail(errors, f"{ctx}.moveReplacements[{mid!r}][{ii}].details[{di}].valueText missing loc key {dvt!r}")
                                    else:
                                        referenced_loc.add(dvt)

    move_title_pat = re.compile(r"^[A-Z0-9_]+\.moves\.[A-Z0-9_]+\.title$")
    for k in sorted(loc_tables["eng"].keys()):
        if k in referenced_loc or k.startswith("branch."):
            continue
        if move_title_pat.match(k):
            if k in known_monster_move_keys:
                fail(errors, f"localization/intentgraph.json duplicates monsters.json key {k!r}")
            elif k.endswith("_MOVE.title"):
                fail(errors, f"localization/intentgraph.json has dead unstripped move title key {k!r}")
        else:
            fail(errors, f"localization/intentgraph.json has unreferenced orphan key {k!r}")


def main() -> int:
    args = parse_args()
    errors: list[str] = []

    audit_model_id_namespace(errors, args.pck)
    verify_config_contract(errors)
    verify_cave_god_contract(errors)
    verify_origin_fogmog_motion(errors)
    verify_v2_architectural_invariants(errors)
    verify_encounters_localization_and_scripts(errors)
    verify_intentgraph_contract(errors)

    def source_text(relative: str) -> str:
        return (SOURCE / relative).read_text(encoding="utf-8")

    def require_snippets(relative: str, snippets: list[str], contract: str) -> None:
        text = source_text(relative)
        for snippet in snippets:
            if snippet not in text:
                fail(errors, f"{relative} violates {contract}: missing {snippet!r}")

    root_manifest = json.loads((ROOT / "STS2_Things.json").read_text(encoding="utf-8"))
    target_manifest_paths = {
        "v111.1": ROOT / "manifests" / "v111.1" / "STS2_Things.json",
        "v115.0": ROOT / "manifests" / "v115.0" / "STS2_Things.json",
    }
    target_manifests: dict[str, dict] = {}
    for target, path in target_manifest_paths.items():
        if not path.is_file():
            fail(errors, f"target manifest missing: {path.relative_to(ROOT)}")
            continue
        target_manifests[target] = json.loads(path.read_text(encoding="utf-8"))
    project_root = ET.parse(ROOT / "STS2_Things.csproj").getroot()
    godot_project_text = (ROOT / "project.godot").read_text(encoding="utf-8")

    def project_value(name: str) -> str | None:
        node = project_root.find(f".//{name}")
        return node.text.strip() if node is not None and node.text else None

    release_version = root_manifest.get("version")
    if not isinstance(release_version, str) or not re.fullmatch(r"\d+\.\d+\.\d+", release_version):
        fail(errors, "unified manifest version must be a three-part semantic version")
        release_version = ""
    expected_min_versions = {"v111.1": "v0.111.0", "v115.0": "v0.115.0"}
    if project_value("Version") != release_version:
        fail(errors, f"implementation version must be {release_version}")
    for target, manifest in target_manifests.items():
        if manifest.get("version") != project_value("Version"):
            fail(errors, f"{target} manifest and assembly versions differ")
        if manifest.get("min_game_version") != expected_min_versions[target]:
            fail(errors, f"{target} manifest has the wrong min_game_version")
        if manifest.get("affects_gameplay") is not True:
            fail(errors, f"{target} manifest must set affects_gameplay=true")
        if manifest.get("dependencies"):
            fail(errors, f"{target} native build must not declare third-party dependencies")
    if root_manifest.get("version") != project_value("Version"):
        fail(errors, "unified manifest and implementation versions differ")
    if root_manifest.get("min_game_version") != "v0.111.0":
        fail(errors, "unified manifest must use the lowest supported game version")
    if root_manifest.get("affects_gameplay") is not True:
        fail(errors, "unified manifest must set affects_gameplay=true")
    if root_manifest.get("dependencies"):
        fail(errors, "unified native package must not declare third-party dependencies")
    for target, manifest in target_manifests.items():
        for field in ("id", "name", "author", "description", "version", "has_pck", "has_dll"):
            if manifest.get(field) != root_manifest.get(field):
                fail(errors, f"{target} manifest differs from unified manifest field {field}")
    if project_value("Nullable") != "enable":
        fail(errors, "Nullable must be enable")
    if project_value("TreatWarningsAsErrors") != "true":
        fail(errors, "TreatWarningsAsErrors must be true")
    project_text = (ROOT / "STS2_Things.csproj").read_text(encoding="utf-8")
    for required in (
        "Sts2TargetVersion",
        "STS2_V111_1",
        "STS2_V113_1",
        "STS2_V114_0",
        "STS2_V115_0",
        "<AssemblyName>STS2_Things</AssemblyName>",
        "Unsupported Sts2TargetVersion",
        '<Compile Remove="tools\\**\\*.cs" />',
        '<Compile Remove="bootstrap\\**\\*.cs" />',
        '<Compile Remove=".tmp\\**\\*.cs" />',
        '<Compile Remove="tmp\\**\\*.cs" />',
    ):
        if required not in project_text:
            fail(errors, f"dual-version project contract missing {required!r}")
    if "export/convert_text_resources_to_binary=false" not in godot_project_text:
        fail(
            errors,
            "project.godot must keep text resources unconverted so BackgroundAssets "
            "enumerates .tscn rather than unloadable .tscn.remap entries",
        )

    export_preset = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    if "binary_format/convert_text_resources_to_binary=false" not in export_preset:
        fail(
            errors,
            "PCK export must preserve text-resource filenames; BackgroundAssets enumerates "
            "layer directories and cannot load exported .tscn.remap entries",
        )
    if "source_assets/**" not in export_preset:
        fail(errors, "editable monster source art must be excluded from the shipping PCK")
    if "bootstrap/**" not in export_preset:
        fail(errors, "bootstrap build outputs must be excluded from the shipping PCK")
    if "dotnet/include_scripts_content=false" not in export_preset:
        fail(errors, "PCK export must strip C# source content")
    if "**/*.cs," in export_preset:
        fail(
            errors,
            "PCK export must retain empty C# path placeholders for ScriptPath resolution",
        )
    if '<Compile Remove="STS2_Things\\Cards\\ThingsCollision.cs" />' in project_text:
        fail(errors, "published Things Collision is still excluded from compilation")
    if "images/packed/card_portraits/ironclad/things_collision.png" in export_preset:
        fail(errors, "published Things Collision card art is still excluded from the PCK")
    if "output/**" not in export_preset:
        fail(errors, "ImageGen working outputs must stay excluded from the shipping PCK")
    if "**/shell-offset.json" not in export_preset:
        fail(errors, "shell-offset.json authoring metadata must stay excluded from the shipping PCK")
    if not (ROOT / "output" / ".gdignore").is_file():
        fail(errors, "output/.gdignore must prevent Godot from importing ImageGen iterations")
    if not (ROOT / "source_assets" / ".gdignore").is_file():
        fail(errors, "source_assets/.gdignore must prevent Godot from importing build-time art")

    forbidden_patterns = {
        r"\bRandom\.Shared\b": "Random.Shared",
        r"\bSystem\.Random\b": "System.Random",
        r"\bGD\.Rand\w*\b": "Godot global RNG",
        r"\basync\s+void\b": "async void",
        r"\bRitsuLib\b": "RitsuLib dependency",
        r"\bBaseLib\b": "BaseLib dependency",
        r"\bMonsterRegistrar\b": "legacy global MonsterRegistrar",
        r"creature_visuals/fallback": "fallback creature visuals",
    }
    # 可选配置页集成层（Config/）用字符串与反射接入 BaseLib/RitsuLib，允许在注释与
    # 常量中提到两库；但绝不允许编译期引用（using/类型引用）。主目录的禁令不变。
    config_using_pattern = re.compile(
        r"^\s*using\s+(STS2RitsuLib|BaseLib)(\.|;|\s)", re.MULTILINE)
    for path in sorted([*SOURCE.rglob("*.cs"), *BOOTSTRAP.rglob("*.cs")]):
        text = path.read_text(encoding="utf-8")
        for pattern, label in forbidden_patterns.items():
            if path.resolve() in CONFIG_PATHS and pattern in (r"\bRitsuLib\b", r"\bBaseLib\b"):
                continue
            if re.search(pattern, text):
                fail(errors, f"{path.relative_to(ROOT)} contains forbidden {label}")
        if path.resolve() in CONFIG_PATHS and config_using_pattern.search(text):
            fail(errors, f"{path.relative_to(ROOT)} must not compile-reference BaseLib/RitsuLib")

    bootstrap_project_path = BOOTSTRAP / "STS2_Things.Bootstrap.csproj"
    bootstrap_source_path = BOOTSTRAP / "UnifiedBootstrap.cs"
    if not bootstrap_project_path.is_file():
        fail(errors, "unified bootstrap project is missing")
    else:
        bootstrap_project = ET.parse(bootstrap_project_path).getroot()

        def bootstrap_value(name: str) -> str | None:
            node = bootstrap_project.find(f".//{name}")
            return node.text.strip() if node is not None and node.text else None

        if bootstrap_value("AssemblyName") != "STS2_Things.Bootstrap":
            fail(errors, "bootstrap internal assembly name must not collide with the selected implementation")
        if bootstrap_value("Version") != project_value("Version"):
            fail(errors, "bootstrap and implementation versions differ")
        bootstrap_project_text = bootstrap_project_path.read_text(encoding="utf-8")
        for required in (
            "STS2_Things.Implementations.v111.1.dll",
            "STS2_Things.Implementations.v115.0.dll",
            "ImplementationV1111",
            "ImplementationV1150",
        ):
            if required not in bootstrap_project_text:
                fail(errors, f"bootstrap embedding contract missing {required!r}")
    if not bootstrap_source_path.is_file():
        fail(errors, "unified bootstrap source is missing")
    else:
        bootstrap_text = bootstrap_source_path.read_text(encoding="utf-8")
        for required in (
            "DetectTarget",
            "STS2_Things.Implementations.",
            "AssociateAssemblyWithMod",
            "v111.1",
            "v115.0",
        ):
            if required not in bootstrap_text:
                fail(errors, f"bootstrap runtime contract missing {required!r}")

    seam_text = source_text("Platform/Sts2VersionSeam.cs")
    for snippet in (
        "TargetTag",
        "v111.1",
        "v115.0",
    ):
        if snippet not in seam_text:
            fail(errors, f"dual-version compatibility seam missing {snippet!r}")
    if "#if STS2_V111_1" not in seam_text and "#if STS2_V113_1" not in seam_text:
        fail(
            errors,
            "dual-version compatibility seam missing '#if STS2_V111_1' or '#if STS2_V113_1'",
        )

    # Guard against third-party card portrait interference (c3a2716c) and missed-cache disposal (b053fbd6).
    seam_code = re.sub(r"(?s)/\*.*?\*/|//[^\n]*", "", seam_text)
    for forbidden_seam_call in (".BigPortrait", "PreloadManager.Cache.GetTexture2D"):
        if forbidden_seam_call in seam_code:
            fail(
                errors,
                f"Platform/Sts2VersionSeam.cs must not call {forbidden_seam_call} (pollutes PreloadManager.Cache._missedCacheAssets)",
            )
    if "ResourceLoader.Load<Texture2D>(pngPath, null, ResourceLoader.CacheMode.Reuse)" not in seam_code:
        fail(
            errors,
            "Platform/Sts2VersionSeam.cs TryGetBigCardPortrait must load PortraitPngPath via ResourceLoader.Load<Texture2D>(..., CacheMode.Reuse)",
        )
    forbidden_portrait_patch_re = re.compile(
        r"\[HarmonyPatch\(\s*typeof\(\s*(?:NUpgradePreview|NPreviewCardHolder|NCardGridSelectionScreen|NGridCardHolder|NCardHolder|NEnchantPreview|NTransformPreview)\s*\)"
        r'|\[HarmonyPatch\(\s*typeof\(\s*CardCmd\s*\)\s*,\s*(?:"PreviewInternal"|nameof\([^)]*PreviewInternal\))'
    )
    for cs_path in sorted(SOURCE.rglob("*.cs")):
        cs_code = re.sub(r"(?s)/\*.*?\*/|//[^\n]*", "", cs_path.read_text(encoding="utf-8", errors="replace"))
        if forbidden_portrait_patch_re.search(cs_code):
            fail(
                errors,
                f"{cs_path.relative_to(ROOT)} must not register Harmony patches on card preview/grid/holder UI (breaks third-party portrait mods)",
            )

    build_text = (ROOT / "scripts" / "build.ps1").read_text(encoding="utf-8-sig")
    for required in (
        "build_quirky_hopper_texture.py",
        "build_static_monster_scenes.py",
        "Sts2TargetVersion=$TargetVersion",
        "manifests\\$TargetVersion\\STS2_Things.json",
        "verify-harmony-targets.ps1",
        ".godot\\mono\\temp\\bin\\$Configuration\\STS2_Things.dll",
        "ReusePck",
        "--pck $Pck",
    ):
        if required not in build_text:
            fail(errors, f"target-aware build script missing {required!r}")

    build_all_text = (ROOT / "scripts" / "build-all.ps1").read_text(encoding="utf-8-sig")
    for required in (
        "build-unified.ps1",
        "build\\unified",
        "DataDirV1111",
        "DataDirV1150",
        "test-gravetide-slug.ps1",
        "test-merchant-bargain.ps1",
        "test-quirky-hopper.ps1",
        "test-things-collision.ps1",
        "test-things-split.ps1",
        "test-model-id-namespace.ps1",
    ):
        if required not in build_all_text:
            fail(errors, f"unified build orchestration missing {required!r}")
    unified_build_text = (ROOT / "scripts" / "build-unified.ps1").read_text(encoding="utf-8-sig")
    for required in (
        "STS2_Things.Bootstrap.csproj",
        "verify-unified-package.ps1",
        "DataDirV1111",
        "DataDirV1150",
        "build\\v111.1\\STS2_Things.dll",
        "build\\v115.0\\STS2_Things.dll",
        "build\\unified",
    ):
        if required not in unified_build_text:
            fail(errors, f"unified package build missing {required!r}")
    for stale in (
        "Building image-generated semantic monster cutout rigs",
        "Building native Spine 4.2 monster assets",
        "SPINE_RUNTIME_PASS",
    ):
        if stale in build_text:
            fail(errors, f"static build script still executes old rig step {stale!r}")

    localization = SOURCE / "localization"

    if "ModHelper.AddModelToPool<IroncladCardPool, ThingsCollision>();" not in source_text(
        "STS2_ThingsInit.cs"
    ):
        fail(errors, "Things Collision is not registered in the Ironclad card pool")

    require_snippets(
        "Cards/ThingsCollision.cs",
        [
            "public sealed class ThingsCollision : ThingsCardModel",
            "CardRarity.Uncommon",
            "CardKeyword.Exhaust",
            "new DamageVar(10m, ValueProp.Move)",
            "new DynamicVar(StrengthLossKey, 2m)",
            "AttackFromCard(DynamicVars.Damage.BaseValue, cardPlay)",
            "cardPlay.Target, -strengthLoss",
            "DynamicVars[StrengthLossKey].UpgradeValueBy(1m)",
        ],
        "Things Collision gameplay and dual-version contract",
    )

    require_snippets(
        "Cards/ThingsGeneReprogramming.cs",
        [
            "public sealed class ThingsGeneReprogramming : ThingsCardModel",
            "CardRarity.Rare",
            "StaticHoverTip.Transform",
            "HoverTipFactory.FromKeyword(CardKeyword.Exhaust)",
            "Owner.Character.CardPool",
            "CardRarity.Common",
            "CardFactory.GetForCombat(",
            "replacement.SetToFreeThisCombat();",
            "CardCmd.ApplyKeyword(replacement, CardKeyword.Exhaust);",
            "CardCmd.Transform(",
        ],
        "Things Gene Reprogramming gameplay and dual-version contract",
    )

    require_snippets(
        "Cards/ThingsComputeReallocation.cs",
        [
            "public sealed class ThingsComputeReallocation : ThingsCardModel",
            "public override bool GainsBlock => true;",
            "new BlockVar(7m, ValueProp.Move)",
            "new PowerVar<FocusPower>(1m)",
            "HoverTipFactory.FromPower<FocusPower>()",
            "base(1, CardType.Skill, CardRarity.Common, TargetType.Self)",
            "CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay)",
            "PowerCmd.Apply<ThingsComputeReallocationPower>(",
            "DynamicVars.Block.UpgradeValueBy(1m);",
            "DynamicVars[\"FocusPower\"].UpgradeValueBy(1m);",
        ],
        "Things Compute Reallocation gameplay and dual-version contract",
    )

    require_snippets(
        "Powers/ThingsComputeReallocationPower.cs",
        [
            "public sealed class ThingsComputeReallocationPower : TemporaryFocusPower",
            "public override AbstractModel OriginModel => ModelDb.Card<ThingsComputeReallocation>();",
        ],
        "Things Compute Reallocation temporary focus power contract",
    )

    require_snippets(
        "Cards/ThingsPamper.cs",
        [
            "public sealed class ThingsPamper : ThingsCardModel",
            "new PowerVar<DoomPower>(2m)",
            "new SummonVar(7m)",
            "HoverTipFactory.FromPower<DoomPower>()",
            "HoverTipFactory.Static(StaticHoverTip.SummonDynamic, DynamicVars.Summon)",
            "base(1, CardType.Skill, CardRarity.Common, TargetType.Self)",
            "PowerCmd.Apply<DoomPower>(",
            "OstyCmd.Summon(choiceContext, Owner, DynamicVars.Summon.BaseValue, this);",
            "DynamicVars.Summon.UpgradeValueBy(1m);",
        ],
        "Things Pamper gameplay and dual-version contract",
    )

    require_snippets(
        "Cards/ThingsSoulPlunder.cs",
        [
            "public sealed class ThingsSoulPlunder : ThingsCardModel",
            "new DamageVar(8m, ValueProp.Move)",
            "HoverTipFactory.Static(StaticHoverTip.SummonStatic)",
            "base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)",
            "DamageCmd.Attack(DynamicVars.Damage.BaseValue)",
            "r.TotalDamage + r.OverkillDamage",
            "OstyCmd.Summon(choiceContext, Owner, summonAmount, this);",
            "DynamicVars.Damage.UpgradeValueBy(3m);",
        ],
        "Things Soul Plunder gameplay and dual-version contract",
    )

    require_snippets(
        "Cards/ThingsSoulfyshDisease.cs",
        [
            "public sealed class ThingsSoulfyshDisease : ThingsCardModel",
            "[CardKeyword.Sly, CardKeyword.Exhaust]",
            "new PowerVar<IntangiblePower>(1m)",
            "new CardsVar(2)",
            "base(3, CardType.Skill, CardRarity.Rare, TargetType.Self)",
            "CardPileCmd.AddGeneratedCardsToCombat(beckons, PileType.Hand, Owner);",
            "RemoveKeyword(CardKeyword.Exhaust);",
        ],
        "Things Soulfysh Disease gameplay and dual-version contract",
    )

    card_portraits = {
        "ThingsReuse": ROOT / "images/packed/card_portraits/defect/things_reuse.png",
        "ThingsGeneReprogramming": ROOT / "images/packed/card_portraits/defect/things_gene_reprogramming.png",
        "ThingsComputeReallocation": ROOT / "images/packed/card_portraits/defect/things_compute_reallocation.png",
        "Things Collision": ROOT / "images/packed/card_portraits/ironclad/things_collision.png",
        "ThingsPackUp": ROOT / "images/packed/card_portraits/silent/things_pack_up.png",
        "ThingsDestroyEvidence": ROOT / "images/packed/card_portraits/silent/things_destroy_evidence.png",
        "ThingsPamper": ROOT / "images/packed/card_portraits/necrobinder/things_pamper.png",
        "ThingsSoulPlunder": ROOT / "images/packed/card_portraits/necrobinder/things_soul_plunder.png",
        "Soulfysh Disease": ROOT / "images/packed/card_portraits/silent/things_soulfysh_disease.png",
    }
    for card_name, portrait_path in card_portraits.items():
        if not portrait_path.is_file():
            fail(errors, f"{card_name} shipping portrait is missing")
            continue
        with Image.open(portrait_path) as image:
            if image.size != (1000, 760) or image.mode not in {"RGB", "RGBA"}:
                fail(
                    errors,
                    f"{card_name} portrait must be RGB/RGBA 1000x760, "
                    f"got {image.mode} {image.size}",
                )
    if "ModHelper.AddModelToPool<DefectCardPool, ThingsGeneReprogramming>();" not in source_text(
        "STS2_ThingsInit.cs"
    ):
        fail(errors, "ThingsGeneReprogramming is not registered in the Defect card pool")
    if "ModHelper.AddModelToPool<DefectCardPool, ThingsComputeReallocation>();" not in source_text(
        "STS2_ThingsInit.cs"
    ):
        fail(errors, "ThingsComputeReallocation is not registered in the Defect card pool")
    if "ModHelper.AddModelToPool<SilentCardPool, ThingsDestroyEvidence>();" not in source_text(
        "STS2_ThingsInit.cs"
    ):
        fail(errors, "ThingsDestroyEvidence is not registered in the Silent card pool")
    if "ModHelper.AddModelToPool<NecrobinderCardPool, ThingsPamper>();" not in source_text(
        "STS2_ThingsInit.cs"
    ):
        fail(errors, "ThingsPamper is not registered in the Necrobinder card pool")
    if "ModHelper.AddModelToPool<NecrobinderCardPool, ThingsSoulPlunder>();" not in source_text(
        "STS2_ThingsInit.cs"
    ):
        fail(errors, "ThingsSoulPlunder is not registered in the Necrobinder card pool")
    for power_label, power_slug in (
        ("Destroy Evidence", "things_destroy_evidence_power"),
        ("Compute Reallocation", "things_compute_reallocation_power"),
    ):
        for suffix, size in (("", (256, 256)), ("_packed", (64, 64))):
            icon = ROOT / "images" / "powers" / f"{power_slug}{suffix}.png"
            if not icon.is_file():
                fail(errors, f"{power_label} missing power icon {icon.relative_to(ROOT)}")
            else:
                with Image.open(icon) as image:
                    if image.mode != "RGBA" or image.size != size:
                        fail(
                            errors,
                            f"{power_label} {icon.relative_to(ROOT)} must be RGBA {size}, got {image.mode} {image.size}",
                        )
        power_atlas = ROOT / "images/atlases/power_atlas.sprites" / f"{power_slug}.tres"
        if (
            not power_atlas.is_file()
            or f"res://images/powers/{power_slug}_packed.png"
            not in power_atlas.read_text(encoding="utf-8")
        ):
            fail(errors, f"{power_label} power atlas entry missing or not pointing at packed icon")
    for language in ("eng", "zhs"):
        cards_table = json.loads(
            (localization / language / "cards.json").read_text(encoding="utf-8")
        )
        for key in (
            "THINGS_COLLISION.title",
            "THINGS_COLLISION.description",
            "THINGS_GENE_REPROGRAMMING.title",
            "THINGS_GENE_REPROGRAMMING.description",
            "THINGS_COMPUTE_REALLOCATION.title",
            "THINGS_COMPUTE_REALLOCATION.description",
            "THINGS_DESTROY_EVIDENCE.title",
            "THINGS_DESTROY_EVIDENCE.description",
            "THINGS_PAMPER.title",
            "THINGS_PAMPER.description",
            "THINGS_SOUL_PLUNDER.title",
            "THINGS_SOUL_PLUNDER.description",
            "THINGS_SOULFYSH_DISEASE.title",
            "THINGS_SOULFYSH_DISEASE.description",
        ):
            if not cards_table.get(key):
                fail(errors, f"{language}/cards.json missing {key}")
        powers_table = json.loads(
            (localization / language / "powers.json").read_text(encoding="utf-8")
        )
        for key in (
            "THINGS_DESTROY_EVIDENCE_POWER.title",
            "THINGS_DESTROY_EVIDENCE_POWER.description",
            "THINGS_DESTROY_EVIDENCE_POWER.smartDescription",
        ):
            if not powers_table.get(key):
                fail(errors, f"{language}/powers.json missing {key}")

    require_snippets(
        "Events/ThingsCuttingItClose.cs",
        [
            "public sealed class ThingsCuttingItClose : ThingsEventModel",
            "public override bool IsAllowed(IRunState runState)",
            "runState.Players.Any(player =>",
            "player.Deck.Cards.Any(card => IsSplitCandidate(split, card))",
            "ModelDb.Enchantment<ThingsSplit>()",
            "CardSelectCmd.FromDeckForEnchantment(",
            "card => card is not null && IsSplitCandidate(split, card)",
            "card.Type == CardType.Attack",
            "EventOwner.RunState.CloneCard(selected)",
            "CardCmd.Enchant<ThingsSplit>(copy, 1m);",
            "await CardPileCmd.RemoveFromDeck(selected);",
            "await CardPileCmd.Add(copies, PileType.Deck);",
            "CardSelectCmd.FromDeckForRemoval(",
            "FinishWithoutCard();",
            'L10NLookup("THINGS_CUTTING_IT_CLOSE.pages.ABORTED.description")',
        ],
        "native synchronized split/remove event flow",
    )
    require_snippets(
        "Hooks/CuttingItCloseConsoleReentryPatch.cs",
        [
            "RunManager.Instance.EventSynchronizer.Events",
            "mutableEvents.Any(mutableEvent =>",
            "ShouldPrepareScreens(",
            "NOverlayStack.Instance?.Clear();",
            "NCapstoneContainer.Instance?.Close();",
            "NMapScreen.Instance?.Close(animateOut: false);",
        ],
        "Cutting It Close console screen cleanup",
    )
    cutting_source = source_text("Events/ThingsCuttingItClose.cs")
    if cutting_source.count("if (selected is null)") != 2:
        fail(
            errors,
            "Cutting It Close must close safely when either deck selector returns no card",
        )
    require_snippets(
        "Enchantments/ThingsSplit.cs",
        [
            "public sealed class ThingsSplit : EnchantmentModel",
            "[SavedProperty]",
            "public string SplitState",
            "SplitValueCalculator.HasFixedEnergyCost(card)",
            "!card.HasStarCostX;",
            "private int? _unsplitStarCost;",
            "state.UnsplitDynamicValues.GetValueOrDefault(",
        ],
        "split permanent-card mutation contract",
    )
    require_snippets(
        "Enchantments/Split/SplitValueCalculator.cs",
        [
            "public static decimal SplitDynamicValue(decimal value)",
            "return decimal.Ceiling(value / 2m);",
            "public static int SplitEnergyCost(int value)",
            "return value < 0 ? value : value / 2;",
        ],
        "split rounding math contract",
    )
    require_snippets(
        "Enchantments/Split/SplitStateCodec.cs",
        [
            'public const string CurrentVersion = "2";',
        ],
        "split state codec version contract",
    )
    require_snippets(
        "Hooks/ThingsSplitPatches.cs",
        [
            "nameof(CardModel.BaseStarCost)",
            '[HarmonyPatch(typeof(CardModel), "UpgradeStarCostBy")]',
            '[HarmonyPatch(typeof(TheScythe), "CurrentDamage", MethodType.Setter)]',
            "nameof(CardModel.ClearEnchantmentInternal)",
            "nameof(CardModel.FromSerializable)",
            "[HarmonyFinalizer]",
        ],
        "split Harmony lifecycle hooks contract",
    )

    event_catalog_text = source_text("Hooks/ActEventCatalogPatches.cs")
    cutting_registration = "ModelDb.Event<ThingsCuttingItClose>()"
    # 事件目录：Overgrowth/Underdocks 各自调用独立目录函数（内部复用共享一幕事件并追加本幕独占事件），
    # Hive 使用独立目录函数；确定性追加合同在目录内实现。
    for act_name, catalog_call in (
        ("Overgrowth", "ThingsEventCatalog.AddOvergrowthEvents(__result)"),
        ("Underdocks", "ThingsEventCatalog.AddUnderdocksEvents(__result)"),
        ("Hive", "ThingsEventCatalog.AddHiveEvents(__result)"),
    ):
        event_patch = re.search(
            rf'\[HarmonyPatch\(typeof\({act_name}\), "get_AllEvents"\)\]'
            r"(?P<body>.*?)(?=\n\[HarmonyPatch|\Z)",
            event_catalog_text,
            re.DOTALL,
        )
        if event_patch is None:
            fail(errors, f"{act_name} event registration patch is missing")
            continue
        body = event_patch.group("body")
        if catalog_call not in body:
            fail(errors, f"{act_name} event patch must call {catalog_call}")
        if "HarmonyPriority(Priority.Last)" not in body:
            fail(errors, f"{act_name} event patch is missing HarmonyPriority(Priority.Last)")
    if event_catalog_text.count(cutting_registration) != 1:
        fail(errors, "Cutting It Close must be registered exactly once in the shared event catalog")
    catalog_region = event_catalog_text[event_catalog_text.index("ThingsEventCatalog"):]
    for deterministic_contract in (
        "DeterministicContentOrder.SortBaseThenMods(",
        ".Distinct()",
    ):
        if deterministic_contract not in catalog_region:
            fail(
                errors,
                f"event catalog is missing deterministic append contract {deterministic_contract!r}",
            )

    cutting_event_keys = {
        "THINGS_CUTTING_IT_CLOSE.title",
        "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.description",
        "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE.title",
        "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE.description",
        "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.THROW.title",
        "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.THROW.description",
        "THINGS_CUTTING_IT_CLOSE.pages.IMPROVISE.selectionScreenPrompt",
        "THINGS_CUTTING_IT_CLOSE.pages.THROW.selectionScreenPrompt",
        "THINGS_CUTTING_IT_CLOSE.pages.ABORTED.description",
        "THINGS_CUTTING_IT_CLOSE.pages.IMPROVISE.description",
        "THINGS_CUTTING_IT_CLOSE.pages.THROW.description",
    }
    expected_event_titles = {"eng": "Cutting It Close", "zhs": "命悬一线"}
    split_localization_phrases = {
        "eng": ("rounded down", "rounded up"),
        "zhs": ("向下取整", "向上取整"),
    }
    for lang in ("eng", "zhs"):
        events_table = json.loads(
            (localization / lang / "events.json").read_text(encoding="utf-8")
        )
        enchantments_table = json.loads(
            (localization / lang / "enchantments.json").read_text(encoding="utf-8")
        )
        missing_event_keys = cutting_event_keys - events_table.keys()
        if missing_event_keys:
            fail(
                errors,
                f"{lang}/events.json is missing Cutting It Close keys: "
                f"{sorted(missing_event_keys)}",
            )
        empty_event_keys = sorted(
            key for key in cutting_event_keys if not events_table.get(key)
        )
        if empty_event_keys:
            fail(
                errors,
                f"{lang}/events.json has empty Cutting It Close values: "
                f"{empty_event_keys}",
            )
        if events_table.get("THINGS_CUTTING_IT_CLOSE.title") != expected_event_titles[lang]:
            fail(errors, f"{lang}/events.json has the wrong Cutting It Close title")
        improvise_description = events_table.get(
            "THINGS_CUTTING_IT_CLOSE.pages.INITIAL.options.IMPROVISE.description", ""
        )
        if (
            "{Enchantment}" not in improvise_description
            or "[blue]2[/blue]" not in improvise_description
        ):
            fail(errors, f"{lang} improvise option must describe two Split-enchanted copies")
        selection_prompt = events_table.get(
            "THINGS_CUTTING_IT_CLOSE.pages.IMPROVISE.selectionScreenPrompt", ""
        )
        required_card_type_terms = {
            "eng": ("Attack",),
            "zhs": ("攻击牌",),
        }[lang]
        if any(
            term not in improvise_description or term not in selection_prompt
            for term in required_card_type_terms
        ):
            fail(
                errors,
                f"{lang} improvise option and prompt must limit selection to Attack cards",
            )
        excluded_term = "Skill" if lang == "eng" else "技能牌"
        if excluded_term in improvise_description or excluded_term in selection_prompt:
            fail(errors, f"{lang} split event still advertises Skill cards")

        for key in ("THINGS_SPLIT.title", "THINGS_SPLIT.description"):
            if not enchantments_table.get(key):
                fail(errors, f"{lang}/enchantments.json is missing non-empty {key}")
        split_description = enchantments_table.get("THINGS_SPLIT.description", "")
        for phrase in split_localization_phrases[lang]:
            if phrase not in split_description:
                fail(
                    errors,
                    f"{lang}/THINGS_SPLIT.description does not explain {phrase!r}",
                )

    # Shipping creature scenes use the reviewed full-texture PNGs. The local
    # Spine/cutout pipeline remains available as source material, but none of it
    # is referenced by the runtime scenes or exported into the PCK.
    rig_specs = {
        "origin_fogmog": ("origin_fogmog.tscn", 15, 16, "OriginFogmog", 1.90),
        "bowlbug_progenitor": (
            "bowlbug_progenitor.tscn", 45, 34, "BowlbugProgenitor", 0.92
        ),
        "scale_beetle": ("things_scale_beetle.tscn", 48, 29, "ThingsScaleBeetle", 1.37),
        "soul_roe_1": ("soul_roe.tscn", 4, 3, "SoulRoe", 0.58),
        "soul_roe_2": ("soul_roe_2.tscn", 4, 3, "SoulRoe", 0.58),
        "soul_roe_3": ("soul_roe_3.tscn", 4, 3, "SoulRoe", 0.58),
        "soul_roes": ("soul_roes.tscn", 12, 16, "SoulRoes", 0.78),
        "the_legacy": ("things_the_legacy.tscn", 36, 28, "ThingsTheLegacy", 0.92),
    }
    expected_total_parts = sum(spec[1] for spec in rig_specs.values())
    expected_total_bones = sum(spec[2] for spec in rig_specs.values())
    required_spine_animations = (
        "idle_loop",
        "attack",
        "cast",
        "hurt",
        "die",
        "summon",
        "power_up",
        "revive",
    )

    # The Legacy was rebuilt as a native Spine 4.2 mesh rig split from its
    # full texture; its scene is a SpineSprite instead of a static Sprite2D.
    # Bowlbug Progenitor followed the same route (tools/BowlbugProgenitorRig),
    # and so did Origin Fogmog (tools/OriginFogmogRig).
    native_spine_scene_keys = {
        "the_legacy",
        "bowlbug_progenitor",
        "origin_fogmog",
        "scale_beetle",
        "soul_roe_1",
        "soul_roe_2",
        "soul_roe_3",
        "soul_roes",
    }
    for rig_key, (name, _part_count, _bone_count, _model, _death_time) in sorted(
        rig_specs.items()
    ):
        if rig_key in native_spine_scene_keys:
            # Checked by the dedicated native Spine block below.
            continue
        path = ROOT / "scenes" / "creature_visuals" / name
        if not path.is_file():
            fail(errors, f"native creature scene missing: {path.relative_to(ROOT)}")
            continue
        text = path.read_text(encoding="utf-8")
        script_path = "res://STS2_Things/Visuals/NThingsStaticCreatureVisuals.cs"
        texture_path = f"res://images/monsters/{rig_key}.png"
        if script_path not in text:
            fail(errors, f"{path.relative_to(ROOT)} does not use NThingsStaticCreatureVisuals")
        if texture_path not in text:
            fail(errors, f"{path.relative_to(ROOT)} does not reference {texture_path}")
        sprite_nodes = re.findall(
            r'^\[node name="([^"]+)" type="Sprite2D"[^\]]*\]', text, re.MULTILINE
        )
        if sprite_nodes != ["Visuals"]:
            fail(
                errors,
                f"{path.relative_to(ROOT)} must contain exactly one Sprite2D named "
                f"%Visuals; got {sprite_nodes!r}",
            )
        visuals_block = re.search(
            r'^\[node name="Visuals" type="Sprite2D"[^\]]*\]\s*\n'
            r'(.*?)(?=^\[node |\Z)',
            text,
            re.MULTILINE | re.DOTALL,
        )
        if visuals_block is None or "texture = ExtResource" not in visuals_block.group(1):
            fail(errors, f"{path.relative_to(ROOT)} %Visuals lacks its full texture resource")
        for forbidden_node_type in ("SpineSprite", "Polygon2D", "Skeleton2D", "Bone2D"):
            if re.search(rf'type="{forbidden_node_type}"', text):
                fail(
                    errors,
                    f"{path.relative_to(ROOT)} reintroduces {forbidden_node_type} animation",
                )
        if re.search(r"^z_(?:index|as_relative)\s*=", text, re.MULTILINE):
            fail(errors, f"{path.relative_to(ROOT)} overrides the creature canvas z-order")
        bounds_block = re.search(
            r'\[node name="Bounds"[^\]]*\](.*?)(?=\n\[node |\Z)', text, re.DOTALL
        )
        if bounds_block is None or "offset_bottom" not in bounds_block.group(1):
            fail(errors, f"{path.relative_to(ROOT)} does not include texture bounds padding")
        for node_name in ("Visuals", "Bounds", "CenterPos", "IntentPos"):
            node_block = re.search(
                rf'^\[node name="{node_name}"[^\]]*\]\s*\n'
                r'(.*?)(?=^\[node |\Z)',
                text,
                re.MULTILINE | re.DOTALL,
            )
            if node_block is None or not re.search(
                r"^unique_name_in_owner\s*=\s*true\s*$",
                node_block.group(1),
                re.MULTILINE,
            ):
                fail(errors, f"{path.relative_to(ROOT)} lacks unique %{node_name}")
    legacy_scene = ROOT / "scenes" / "creature_visuals" / "things_the_legacy.tscn"
    legacy_dir = ROOT / "STS2_Things" / "animations" / "monsters" / "the_legacy"
    legacy_res = "res://STS2_Things/animations/monsters/the_legacy"
    legacy_scene_text = (
        legacy_scene.read_text(encoding="utf-8") if legacy_scene.is_file() else ""
    )
    if not legacy_scene_text:
        fail(errors, "The Legacy native Spine scene is missing")
    else:
        if "res://STS2_Things/Visuals/NThingsStaticCreatureVisuals.cs" not in legacy_scene_text:
            fail(errors, "The Legacy scene lost its creature-visuals script")
        if f'path="{legacy_res}/the_legacy_skel_data.tres"' not in legacy_scene_text:
            fail(errors, "The Legacy scene does not reference its Spine skeleton data")
        spine_nodes = re.findall(
            r'^\[node name="([^"]+)" type="SpineSprite"[^\]]*\]',
            legacy_scene_text,
            re.MULTILINE,
        )
        if spine_nodes != ["Visuals"]:
            fail(errors, f"The Legacy must have exactly one SpineSprite %Visuals; got {spine_nodes!r}")
        for forbidden_node_type in ("Sprite2D", "Polygon2D", "Skeleton2D", "Bone2D"):
            if re.search(rf'type="{forbidden_node_type}"', legacy_scene_text):
                fail(errors, f"The Legacy scene mixes in {forbidden_node_type}")
        if re.search(r"^z_(?:index|as_relative)\s*=", legacy_scene_text, re.MULTILINE):
            fail(errors, "The Legacy scene overrides the creature canvas z-order")
        for node_name in ("Visuals", "Bounds", "CenterPos", "IntentPos"):
            node_block = re.search(
                rf'^\[node name="{node_name}"[^\]]*\]\s*\n(.*?)(?=^\[node |\Z)',
                legacy_scene_text,
                re.MULTILINE | re.DOTALL,
            )
            if node_block is None or not re.search(
                r"^unique_name_in_owner\s*=\s*true\s*$", node_block.group(1), re.MULTILINE
            ):
                fail(errors, f"The Legacy scene lacks unique %{node_name}")
    legacy_files = {
        name: legacy_dir / name
        for name in (
            "the_legacy.atlas",
            "the_legacy.png",
            "the_legacy.spatlas",
            "the_legacy.spjson",
            "the_legacy_skel_data.tres",
        )
    }
    for name, path in legacy_files.items():
        if not path.is_file():
            fail(errors, f"The Legacy Spine asset missing: {path.relative_to(ROOT)}")
    if all(path.is_file() for path in legacy_files.values()):
        tres_text = legacy_files["the_legacy_skel_data.tres"].read_text(encoding="utf-8")
        for reference in (f"{legacy_res}/the_legacy.spatlas", f"{legacy_res}/the_legacy.spjson"):
            if reference not in tres_text:
                fail(errors, f"The Legacy skeleton data lacks {reference}")
        try:
            legacy_skeleton = json.loads(legacy_files["the_legacy.spjson"].read_text(encoding="utf-8"))
        except json.JSONDecodeError as exc:
            legacy_skeleton = {}
            fail(errors, f"The Legacy spjson is not valid JSON: {exc}")
        if not str(legacy_skeleton.get("skeleton", {}).get("spine", "")).startswith("4.2"):
            fail(errors, "The Legacy spjson must be Spine 4.2 data")
        legacy_animations = legacy_skeleton.get("animations", {})
        for animation_name in required_spine_animations:
            animation = legacy_animations.get(animation_name)
            if not isinstance(animation, dict) or not animation.get("bones"):
                fail(errors, f"The Legacy Spine animation missing or empty: {animation_name}")
        legacy_attachments = {
            attachment_name
            for skin in legacy_skeleton.get("skins", [])
            for slot_attachments in skin.get("attachments", {}).values()
            for attachment_name in slot_attachments
        }
        legacy_atlas_text = legacy_files["the_legacy.atlas"].read_text(encoding="utf-8")
        legacy_regions = set(
            re.findall(r"^([^\s:\r\n][^:\r\n]*)\r?\n  rotate:", legacy_atlas_text, re.MULTILINE)
        )
        if not legacy_attachments or not legacy_attachments <= legacy_regions:
            fail(
                errors,
                "The Legacy attachments lack atlas regions: "
                f"{sorted(legacy_attachments - legacy_regions)}",
            )
        if not legacy_atlas_text.startswith("the_legacy.png"):
            fail(errors, "The Legacy atlas must page the_legacy.png")
        spatlas = json.loads(legacy_files["the_legacy.spatlas"].read_text(encoding="utf-8"))
        if spatlas.get("atlas_data") != legacy_atlas_text:
            fail(errors, "The Legacy spatlas atlas_data is out of sync with the_legacy.atlas")
    export_text = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    for pattern in (
        "STS2_Things/animations/monsters/the_legacy/*.spatlas",
        "STS2_Things/animations/monsters/the_legacy/*.spjson",
        "STS2_Things/animations/monsters/the_legacy/the_legacy.png",
    ):
        if pattern not in export_text:
            fail(errors, f"export_presets.cfg does not include {pattern}")
    static_builder_text = (ROOT / "scripts" / "build_static_monster_scenes.py").read_text(
        encoding="utf-8"
    )
    if '"the_legacy": "the_legacy"' in static_builder_text:
        fail(errors, "build_static_monster_scenes.py would overwrite The Legacy Spine scene")

    # Bowlbug Progenitor: native Spine 4.2 mesh rig split from its full texture
    # (source + review renders: tools/BowlbugProgenitorRig).  The old cutout
    # source rig under animations/monsters/sts2_things stays checked above.
    bowlbug_scene = ROOT / "scenes" / "creature_visuals" / "bowlbug_progenitor.tscn"
    bowlbug_dir = ROOT / "STS2_Things" / "animations" / "monsters" / "bowlbug_progenitor"
    bowlbug_res = "res://STS2_Things/animations/monsters/bowlbug_progenitor"
    bowlbug_scene_text = (
        bowlbug_scene.read_text(encoding="utf-8") if bowlbug_scene.is_file() else ""
    )
    if not bowlbug_scene_text:
        fail(errors, "Bowlbug Progenitor native Spine scene is missing")
    else:
        if "res://STS2_Things/Visuals/NThingsStaticCreatureVisuals.cs" not in bowlbug_scene_text:
            fail(errors, "Bowlbug Progenitor scene lost its creature-visuals script")
        if f'path="{bowlbug_res}/bowlbug_progenitor_skel_data.tres"' not in bowlbug_scene_text:
            fail(errors, "Bowlbug Progenitor scene does not reference its Spine skeleton data")
        spine_nodes = re.findall(
            r'^\[node name="([^"]+)" type="SpineSprite"[^\]]*\]',
            bowlbug_scene_text,
            re.MULTILINE,
        )
        if spine_nodes != ["Visuals"]:
            fail(errors, f"Bowlbug Progenitor must have exactly one SpineSprite %Visuals; got {spine_nodes!r}")
        for forbidden_node_type in ("Sprite2D", "Polygon2D", "Skeleton2D", "Bone2D"):
            if re.search(rf'type="{forbidden_node_type}"', bowlbug_scene_text):
                fail(errors, f"Bowlbug Progenitor scene mixes in {forbidden_node_type}")
        if re.search(r"^z_(?:index|as_relative)\s*=", bowlbug_scene_text, re.MULTILINE):
            fail(errors, "Bowlbug Progenitor scene overrides the creature canvas z-order")
        for node_name in ("Visuals", "Bounds", "CenterPos", "IntentPos"):
            node_block = re.search(
                rf'^\[node name="{node_name}"[^\]]*\]\s*\n(.*?)(?=^\[node |\Z)',
                bowlbug_scene_text,
                re.MULTILINE | re.DOTALL,
            )
            if node_block is None or not re.search(
                r"^unique_name_in_owner\s*=\s*true\s*$", node_block.group(1), re.MULTILINE
            ):
                fail(errors, f"Bowlbug Progenitor scene lacks unique %{node_name}")
    bowlbug_files = {
        name: bowlbug_dir / name
        for name in (
            "bowlbug_progenitor.atlas",
            "bowlbug_progenitor.png",
            "bowlbug_progenitor.spatlas",
            "bowlbug_progenitor.spjson",
            "bowlbug_progenitor_skel_data.tres",
        )
    }
    for name, path in bowlbug_files.items():
        if not path.is_file():
            fail(errors, f"Bowlbug Progenitor Spine asset missing: {path.relative_to(ROOT)}")
    if all(path.is_file() for path in bowlbug_files.values()):
        tres_text = bowlbug_files["bowlbug_progenitor_skel_data.tres"].read_text(encoding="utf-8")
        for reference in (
            f"{bowlbug_res}/bowlbug_progenitor.spatlas",
            f"{bowlbug_res}/bowlbug_progenitor.spjson",
        ):
            if reference not in tres_text:
                fail(errors, f"Bowlbug Progenitor skeleton data lacks {reference}")
        try:
            bowlbug_skeleton = json.loads(
                bowlbug_files["bowlbug_progenitor.spjson"].read_text(encoding="utf-8")
            )
        except json.JSONDecodeError as exc:
            bowlbug_skeleton = {}
            fail(errors, f"Bowlbug Progenitor spjson is not valid JSON: {exc}")
        if not str(bowlbug_skeleton.get("skeleton", {}).get("spine", "")).startswith("4.2"):
            fail(errors, "Bowlbug Progenitor spjson must be Spine 4.2 data")
        bowlbug_animations = bowlbug_skeleton.get("animations", {})
        for animation_name in required_spine_animations:
            animation = bowlbug_animations.get(animation_name)
            if not isinstance(animation, dict) or not animation.get("bones"):
                fail(errors, f"Bowlbug Progenitor Spine animation missing or empty: {animation_name}")
        # Game timing: TriggerAnim("Summon", 0.75f) spawns the minion at 0.75s,
        # so the egg must already be pushed out (egg bones keyed before then).
        summon_bones = bowlbug_animations.get("summon", {}).get("bones", {})
        egg_times = [
            key.get("time", 0.0)
            for bone_name, timelines in summon_bones.items()
            if bone_name.startswith("egg") and isinstance(timelines, dict)
            for timeline in timelines.values()
            for key in timeline
        ]
        if not egg_times or min(egg_times) > 0.75:
            fail(errors, "Bowlbug Progenitor summon must move the egg sac before the 0.75s spawn")
        bowlbug_attachments = {
            attachment_name
            for skin in bowlbug_skeleton.get("skins", [])
            for slot_attachments in skin.get("attachments", {}).values()
            for attachment_name in slot_attachments
        }
        bowlbug_atlas_text = bowlbug_files["bowlbug_progenitor.atlas"].read_text(encoding="utf-8")
        bowlbug_regions = set(
            re.findall(r"^([^\s:\r\n][^:\r\n]*)\r?\n  rotate:", bowlbug_atlas_text, re.MULTILINE)
        )
        if not bowlbug_attachments or not bowlbug_attachments <= bowlbug_regions:
            fail(
                errors,
                "Bowlbug Progenitor attachments lack atlas regions: "
                f"{sorted(bowlbug_attachments - bowlbug_regions)}",
            )
        if not bowlbug_atlas_text.startswith("bowlbug_progenitor.png"):
            fail(errors, "Bowlbug Progenitor atlas must page bowlbug_progenitor.png")
        spatlas = json.loads(bowlbug_files["bowlbug_progenitor.spatlas"].read_text(encoding="utf-8"))
        if spatlas.get("atlas_data") != bowlbug_atlas_text:
            fail(errors, "Bowlbug Progenitor spatlas atlas_data is out of sync with its atlas")
    for pattern in (
        "STS2_Things/animations/monsters/bowlbug_progenitor/*.atlas",
        "STS2_Things/animations/monsters/bowlbug_progenitor/*.spatlas",
        "STS2_Things/animations/monsters/bowlbug_progenitor/*.spjson",
        "STS2_Things/animations/monsters/bowlbug_progenitor/bowlbug_progenitor.png",
    ):
        if pattern not in export_text:
            fail(errors, f"export_presets.cfg does not include {pattern}")
    if '"bowlbug_progenitor": "bowlbug_progenitor"' in static_builder_text:
        fail(errors, "build_static_monster_scenes.py would overwrite the Bowlbug Progenitor Spine scene")

    # Origin Fogmog (tools/OriginFogmogRig) and its exclusive illusion Eye
    # (tools/OriginEyeRig): native Spine 4.2 mesh rigs split from full paintings.
    def check_native_spine_rig(label, scene_name, key, animations, extra_scene=None):
        scene = ROOT / "scenes" / "creature_visuals" / scene_name
        res = f"res://STS2_Things/animations/monsters/{key}"
        directory = ROOT / "STS2_Things" / "animations" / "monsters" / key
        text = scene.read_text(encoding="utf-8") if scene.is_file() else ""
        if not text:
            fail(errors, f"{label} native Spine scene is missing")
        else:
            if "res://STS2_Things/Visuals/NThingsStaticCreatureVisuals.cs" not in text:
                fail(errors, f"{label} scene lost its creature-visuals script")
            if f'path="{res}/{key}_skel_data.tres"' not in text:
                fail(errors, f"{label} scene does not reference its Spine skeleton data")
            nodes = re.findall(r'^\[node name="([^"]+)" type="SpineSprite"[^\]]*\]', text, re.MULTILINE)
            if nodes != ["Visuals"]:
                fail(errors, f"{label} must have exactly one SpineSprite %Visuals; got {nodes!r}")
            for forbidden_node_type in ("Sprite2D", "Polygon2D", "Skeleton2D", "Bone2D"):
                if re.search(rf'type="{forbidden_node_type}"', text):
                    fail(errors, f"{label} scene mixes in {forbidden_node_type}")
            if re.search(r"^z_(?:index|as_relative)\s*=", text, re.MULTILINE):
                fail(errors, f"{label} scene overrides the creature canvas z-order")
            for node_name in ("Visuals", "Bounds", "CenterPos", "IntentPos"):
                node_block = re.search(
                    rf'^\[node name="{node_name}"[^\]]*\]\s*\n(.*?)(?=^\[node |\Z)',
                    text, re.MULTILINE | re.DOTALL,
                )
                if node_block is None or not re.search(
                    r"^unique_name_in_owner\s*=\s*true\s*$", node_block.group(1), re.MULTILINE
                ):
                    fail(errors, f"{label} scene lacks unique %{node_name}")
            for snippet in extra_scene or ():
                if snippet not in text:
                    fail(errors, f"{label} scene lacks {snippet!r}")
        files = {suffix: directory / f"{key}{suffix}" for suffix in
                 (".atlas", ".png", ".spatlas", ".spjson", "_skel_data.tres")}
        for path in files.values():
            if not path.is_file():
                fail(errors, f"{label} Spine asset missing: {path.relative_to(ROOT)}")
        if all(path.is_file() for path in files.values()):
            tres_text = files["_skel_data.tres"].read_text(encoding="utf-8")
            for reference in (f"{res}/{key}.spatlas", f"{res}/{key}.spjson"):
                if reference not in tres_text:
                    fail(errors, f"{label} skeleton data lacks {reference}")
            try:
                skeleton = json.loads(files[".spjson"].read_text(encoding="utf-8"))
            except json.JSONDecodeError as exc:
                skeleton = {}
                fail(errors, f"{label} spjson is not valid JSON: {exc}")
            if not str(skeleton.get("skeleton", {}).get("spine", "")).startswith("4.2"):
                fail(errors, f"{label} spjson must be Spine 4.2 data")
            for animation_name in animations:
                animation = skeleton.get("animations", {}).get(animation_name)
                if not isinstance(animation, dict) or not animation.get("bones"):
                    fail(errors, f"{label} Spine animation missing or empty: {animation_name}")
            attachments = {
                name
                for skin in skeleton.get("skins", [])
                for slot_attachments in skin.get("attachments", {}).values()
                for name, attachment in slot_attachments.items()
                # path / bounding-box / clipping / point attachments carry no texture region
                # (the Origin Eye keeps the vanilla tentacle path attachments)
                if not isinstance(attachment, dict)
                or attachment.get("type", "region") in ("region", "mesh", "linkedmesh")
            }
            atlas_text = files[".atlas"].read_text(encoding="utf-8")
            regions = set(re.findall(r"^([^\s:\r\n][^:\r\n]*)\r?\n  rotate:", atlas_text, re.MULTILINE))
            if not attachments or not attachments <= regions:
                fail(errors, f"{label} attachments lack atlas regions: {sorted(attachments - regions)}")
            if not atlas_text.startswith(f"{key}.png"):
                fail(errors, f"{label} atlas must page {key}.png")
            spatlas = json.loads(files[".spatlas"].read_text(encoding="utf-8"))
            if spatlas.get("atlas_data") != atlas_text:
                fail(errors, f"{label} spatlas atlas_data is out of sync with its atlas")
        for pattern in (
            f"STS2_Things/animations/monsters/{key}/*.atlas",
            f"STS2_Things/animations/monsters/{key}/*.spatlas",
            f"STS2_Things/animations/monsters/{key}/*.spjson",
            f"STS2_Things/animations/monsters/{key}/{key}.png",
        ):
            if pattern not in export_text:
                fail(errors, f"export_presets.cfg does not include {pattern}")
        return skeleton if all(path.is_file() for path in files.values()) else {}

    beetle_skeleton = check_native_spine_rig(
        "Scale Beetle", "things_scale_beetle.tscn", "scale_beetle",
        (*required_spine_animations, "whip", "molt"),
        extra_scene=("position = Vector2(0, 0)", "scale = Vector2(0.52, 0.52)"),
    )
    if '"scale_beetle": "scale_beetle"' in static_builder_text:
        fail(errors, "static monster builder would overwrite the Scale Beetle Spine scene")
    beetle_model = source_text("Monsters/ThingsScaleBeetle.cs")
    for snippet in (
        "ThingsScaleBeetle : ThingsSpineMonster",
        'animator.AddAnyState("Whip", new AnimState("whip")',
        'animator.AddAnyState("Molt", new AnimState("molt")',
        '.WithHitCount(3)',
        'await WaitForPose("whip", WhipContacts[beat]',
        'BeginMotion("Molt", "molt", MoltRelease)',
    ):
        if snippet not in beetle_model:
            fail(errors, f"Scale Beetle animation contract missing {snippet}")
    if beetle_skeleton and len(beetle_skeleton.get("bones", [])) < 50:
        fail(errors, "Scale Beetle lost its articulated feelers/leg rig")
    if beetle_skeleton:
        moments = {name: float(value) for name, value in re.findall(r"const float (\w+) = ([0-9.]+)f;", beetle_model)}
        for constant, clip, event in (("BiteContact", "attack", "bite_contact"),
                                      ("ReconstructRelease", "cast", "reconstruct_release"),
                                      ("MoltRelease", "molt", "molt_release")):
            times = [e["time"] for e in beetle_skeleton["animations"][clip]["events"] if e["name"] == event]
            if times != [moments.get(constant)]:
                fail(errors, f"Scale Beetle {constant} disagrees with the animation event")
        match = re.search(r"WhipContacts = \[([^]]+)\]", beetle_model)
        times = [float(v) for v in re.findall(r"([0-9.]+)f", match.group(1))] if match else []
        events = [e["time"] for e in beetle_skeleton["animations"]["whip"]["events"] if e["name"] == "whip_contact"]
        if times != events or len(events) != 3:
            fail(errors, "Scale Beetle three-hit whip timing disagrees with gameplay")

    fogmog_skeleton = check_native_spine_rig(
        "Origin Fogmog", "origin_fogmog.tscn", "origin_fogmog", required_spine_animations,
        # v3 (tools/OriginFogmogRig/v3): 1 skeleton unit = 1/0.58 painting px, so SpineSprite
        # scale 0.8966 (= 0.52 / 0.58) keeps the former in-battle size and placement
        extra_scene=("position = Vector2(-6.76, -4.68)", "scale = Vector2(0.8966, 0.8966)"),
    )
    if '"origin_fogmog": "origin_fogmog"' in static_builder_text:
        fail(errors, "build_static_monster_scenes.py would overwrite the Origin Fogmog Spine scene")
    check_native_spine_rig(
        "Origin Eye", "origin_eye_with_teeth.tscn", "origin_eye_with_teeth",
        ("idle_loop", "attack", "hurt", "die", "revive"),
        # v3: faithful conversion of the vanilla EyeWithTeeth skeleton (path-constraint tentacles,
        # exact curves) with the grey V1 re-skin (tools/OriginEyeRig/v3), placed exactly like the
        # vanilla eye_with_teeth scene
        extra_scene=("position = Vector2(6, -26)", "scale = Vector2(0.35, 0.35)"),
    )
    for idx, scene_name in ((1, "soul_roe.tscn"), (2, "soul_roe_2.tscn"), (3, "soul_roe_3.tscn")):
        key = f"soul_roe_{idx}"
        check_native_spine_rig(
            f"Soul Roe {idx}",
            scene_name,
            key,
            required_spine_animations,
            extra_scene=("position = Vector2(0, 0)", "scale = Vector2(0.46, 0.46)"),
        )
        if f'"{key}": "{key}"' in static_builder_text:
            fail(errors, f"build_static_monster_scenes.py would overwrite {scene_name}")
    check_native_spine_rig(
        "Soul Roes",
        "soul_roes.tscn",
        "soul_roes",
        (*required_spine_animations, "multi_bite_6", "multi_bite_4_intangible"),
        extra_scene=("position = Vector2(0, 0)", "scale = Vector2(0.36, 0.36)"),
    )
    if '"soul_roes": "soul_roes"' in static_builder_text:
        fail(errors, "build_static_monster_scenes.py would overwrite soul_roes.tscn")

    # Every self-owned shipping monster texture is an exact RGBA mirror of its
    # editable source.  No edge, grain, brightness, outline or palette pass may
    # alter even transparent-canvas pixels.
    source_monsters = ROOT / "source_assets" / "monsters"
    shipping_monsters = ROOT / "images" / "monsters"
    source_names = {path.name for path in source_monsters.glob("*.png")}
    shipping_names = {path.name for path in shipping_monsters.glob("*.png")}
    expected_source_textures = {
        "bowlbug_progenitor.png",
        "origin_fogmog.png",
        "scale_beetle.png",
        "soul_roe_1.png",
        "soul_roe_2.png",
        "soul_roe_3.png",
        "soul_roes.png",
        "the_legacy.png",
    }
    expected_shipping_textures = expected_source_textures | {
        # Derived from the final native Corpse Slug death-animation frame;
        # its reproducible source is the Spine render/crop pipeline rather
        # than a second editable master under source_assets/monsters.
        "gravetide_slug_corpse.png",
        # The mother uses its new Spine portrait as a native small monster image.
        "leech_mother.png",
    }
    if source_names != expected_source_textures:
        fail(
            errors,
            f"monster source-art set differs: "
            f"{sorted(source_names ^ expected_source_textures)}",
        )
    if shipping_names != expected_shipping_textures:
        fail(
            errors,
            f"shipping monster-texture set differs: "
            f"{sorted(shipping_names ^ expected_shipping_textures)}",
        )
    for name in sorted(source_names & shipping_names):
        source_path = source_monsters / name
        shipping_path = shipping_monsters / name
        with Image.open(source_path) as source_image, Image.open(shipping_path) as shipping_image:
            source_image.load()
            shipping_image.load()
            if source_image.size != shipping_image.size:
                fail(errors, f"{shipping_path.relative_to(ROOT)} changed the scene canvas size")
                continue
            if source_image.mode != "RGBA":
                fail(errors, f"{source_path.relative_to(ROOT)} must be encoded as RGBA")
                continue
            if shipping_image.mode != "RGBA":
                fail(errors, f"{shipping_path.relative_to(ROOT)} must be encoded as RGBA")
                continue
            if source_image.getchannel("A").getbbox() is None:
                fail(errors, f"{source_path.relative_to(ROOT)} has no non-transparent pixels")
                continue
            if shipping_image.getchannel("A").getbbox() is None:
                fail(errors, f"{shipping_path.relative_to(ROOT)} must be a non-empty RGBA texture")
                continue
            source_pixels = source_image.tobytes()
            shipping_pixels = shipping_image.tobytes()
            if shipping_pixels != source_pixels:
                first_pixel = next(
                    pixel_index
                    for pixel_index, offset in enumerate(range(0, len(source_pixels), 4))
                    if source_pixels[offset : offset + 4] != shipping_pixels[offset : offset + 4]
                )
                x = first_pixel % source_image.width
                y = first_pixel // source_image.width
                offset = first_pixel * 4
                fail(
                    errors,
                    f"{shipping_path.relative_to(ROOT)} changes source RGBA pixel "
                    f"({x}, {y}) from {tuple(source_pixels[offset : offset + 4])} "
                    f"to {tuple(shipping_pixels[offset : offset + 4])}",
                )

    # Spine source pipeline: semantic cutout inputs are build-time data only.
    # The shipping creature scene consumes the generated atlas/skeleton pair.
    spine_required_visual_files = (
        ROOT / "scripts" / "build_ai_cutout_rigs.py",
        ROOT / "scripts" / "build_spine_monsters.py",
        ROOT / "scripts" / "build_static_monster_scenes.py",
        ROOT / "source_assets" / "monsters" / "ai_cutout_rigs.generated.json",
        ROOT / "source_assets" / "monsters" / "ai_cutout_rigs.qa.generated.json",
        ROOT / "source_assets" / "monsters" / "spine_monsters.generated.json",
        ROOT / "STS2_Things" / "Visuals" / "NThingsStaticCreatureVisuals.cs",
        ROOT / "STS2_Things" / "Visuals" / "NThingsSpineCreatureVisuals.cs",
        ROOT / "STS2_Things" / "Monsters" / "ThingsSpineMonster.cs",
    )
    for path in spine_required_visual_files:
        if not path.is_file():
            fail(errors, f"monster Spine pipeline file missing: {path.relative_to(ROOT)}")

    expected_rig_keys = set(rig_specs)
    ai_cutout_manifest_path = (
        ROOT / "source_assets" / "monsters" / "ai_cutout_rigs.generated.json"
    )
    ai_cutout_manifest: dict[str, dict] = {}
    if ai_cutout_manifest_path.is_file():
        parsed_ai_cutout_manifest = json.loads(
            ai_cutout_manifest_path.read_text(encoding="utf-8")
        )
        if not isinstance(parsed_ai_cutout_manifest, dict):
            fail(errors, "AI cutout rig manifest root must be an object")
        else:
            ai_cutout_manifest = parsed_ai_cutout_manifest
            if set(ai_cutout_manifest) != expected_rig_keys:
                fail(
                    errors,
                    "AI cutout rig key set differs: "
                    f"{sorted(set(ai_cutout_manifest) ^ expected_rig_keys)}",
                )

    required_parent_edges = {
        "origin_fogmog": {
            "Body": "Root",
            "Face": "Body",
            "CapUnder": "Body",
            "CapTop": "CapUnder",
            "CapNeck": "Body",
            "LeftArm": "Body",
            "LeftForearm": "LeftArm",
            "LeftHand": "LeftForearm",
            "RightArm": "Body",
            "RightForearm": "RightArm",
            "RightHand": "RightForearm",
            "LeftLeg": "Body",
            "LeftFoot": "LeftLeg",
            "RightLeg": "Body",
            "RightFoot": "RightLeg",
        },
        "bowlbug_progenitor": {
            "Head": "FrontShell",
            "Mandible": "Head",
            "MandibleLower": "Head",
            "Crest": "Head",
            "FrontLeg": "FrontShell",
            "FrontLegLower": "FrontLeg",
            "FrontFoot": "FrontLegLower",
            "MidLegA": "MidShell",
            "MidLegALower": "MidLegA",
            "MidFootA": "MidLegALower",
            "MidLegB": "EggSac",
            "MidLegBLower": "MidLegB",
            "MidFootB": "MidLegBLower",
            "RearLegA": "RearShell",
            "RearLegALower": "RearLegA",
            "RearFootA": "RearLegALower",
            "RearLegB": "RearShell",
            "RearLegBLower": "RearLegB",
            "RearFootB": "RearLegBLower",
        },
        "scale_beetle": {
            "Head": "FrontShell",
            "JawUpper": "Head",
            "JawLower": "Head",
            "ForeClaw": "FrontShell",
            "ForeClawLower": "ForeClaw",
            "FrontLeg": "FrontShell",
            "FrontLegLower": "FrontLeg",
            "MidLeg": "Core",
            "MidLegLower": "MidLeg",
            "RearLeg": "RearShell",
            "RearLegLower": "RearLeg",
            "AntennaFrontBase": "Head",
            "AntennaFront1": "AntennaFrontBase",
            "AntennaFront2": "AntennaFront1",
            "AntennaFront3": "AntennaFront2",
            "AntennaFront4": "AntennaFront3",
            "AntennaFront5": "AntennaFront4",
            "AntennaFrontTip": "AntennaFront5",
            "AntennaBackBase": "Head",
            "AntennaBack1": "AntennaBackBase",
            "AntennaBack2": "AntennaBack1",
            "AntennaBack3": "AntennaBack2",
            "AntennaBack4": "AntennaBack3",
            "AntennaBack5": "AntennaBack4",
            "AntennaBackTip": "AntennaBack5",
        },
        "soul_roe_1": {"Core": "Root", "Nucleus": "Core"},
        "soul_roe_2": {"Core": "Root", "Nucleus": "Core"},
        "soul_roe_3": {"Core": "Root", "Nucleus": "Core"},
        "soul_roes": {
            "ClusterTop": "Root",
            "ClusterMiddle": "Root",
            "ClusterBottom": "Root",
            "RoeTop": "ClusterTop",
            "RoeCore": "ClusterMiddle",
            "RoeBottom": "ClusterBottom",
        },
        "the_legacy": {
            "HeartAnchor": "Root",
            "HeartCore": "HeartAnchor",
            "LeftLobe": "HeartAnchor",
            "RightLobe": "HeartAnchor",
            "TopPurple": "HeartAnchor",
            "RightTubes": "HeartAnchor",
            "RightTubesFar": "RightTubes",
            "RightTubesLower": "RightTubes",
        },
    }

    total_ai_parts = 0
    total_ai_bones = 0
    manifest_ai_textures: set[Path] = set()
    bone_maps: dict[str, dict[str, str]] = {}
    expected_slot_orders: dict[str, list[str]] = {}
    for rig_key in sorted(expected_rig_keys):
        rig = ai_cutout_manifest.get(rig_key)
        if not isinstance(rig, dict):
            fail(errors, f"AI cutout rig {rig_key} is missing or invalid")
            continue
        if rig.get("pipeline") != "ai_generated_complete_cutout_v1":
            fail(errors, f"AI cutout rig {rig_key} has the wrong pipeline provenance")
        bones = rig.get("bones")
        parts = rig.get("parts")
        if not isinstance(bones, list) or not isinstance(parts, list):
            fail(errors, f"AI cutout rig {rig_key} lacks bone/part arrays")
            continue

        _scene, expected_parts, expected_bones, _model, _death_time = rig_specs[rig_key]
        if len(parts) != expected_parts:
            fail(
                errors,
                f"cutout rig {rig_key} has {len(parts)} parts; expected {expected_parts}",
            )
        if len(bones) != expected_bones:
            fail(
                errors,
                f"cutout rig {rig_key} has {len(bones)} bones; expected {expected_bones}",
            )
        total_ai_parts += len(parts)
        total_ai_bones += len(bones)

        bone_by_name: dict[str, dict] = {}
        for bone in bones:
            if not isinstance(bone, dict):
                fail(errors, f"cutout rig {rig_key} contains a non-object bone")
                continue
            bone_name = bone.get("name")
            if (
                not isinstance(bone_name, str)
                or not bone_name
                or bone_name in bone_by_name
            ):
                fail(
                    errors,
                    f"cutout rig {rig_key} has an invalid/duplicate bone: {bone_name!r}",
                )
                continue
            parent_name = bone.get("parent")
            if not isinstance(parent_name, str):
                fail(
                    errors,
                    f"cutout rig {rig_key}/{bone_name} has invalid parent {parent_name!r}",
                )
            pivot = bone.get("pivot")
            if (
                not isinstance(pivot, list)
                or len(pivot) != 2
                or not all(isinstance(value, (int, float)) for value in pivot)
            ):
                fail(errors, f"cutout rig {rig_key}/{bone_name} has invalid bind pivot")
            bone_by_name[bone_name] = bone

        roots = [
            name for name, bone in bone_by_name.items() if bone.get("parent") == ""
        ]
        if roots != ["Root"]:
            fail(
                errors,
                f"cutout rig {rig_key} must have exactly one logical Root; got {roots!r}",
            )
        for bone_name, bone in bone_by_name.items():
            parent_name = bone.get("parent", "")
            if parent_name and parent_name not in bone_by_name:
                fail(
                    errors,
                    f"cutout rig {rig_key}/{bone_name} has missing parent {parent_name!r}",
                )
            if parent_name == bone_name:
                fail(errors, f"cutout rig {rig_key}/{bone_name} parents itself")
            visited: set[str] = set()
            cursor = bone_name
            while cursor:
                if cursor in visited:
                    fail(
                        errors,
                        f"cutout rig {rig_key} hierarchy cycle reaches {cursor!r}",
                    )
                    break
                visited.add(cursor)
                cursor = str(bone_by_name.get(cursor, {}).get("parent", ""))

        actual_parents = {
            name: str(bone.get("parent", "")) for name, bone in bone_by_name.items()
        }
        bone_maps[rig_key] = actual_parents
        for child, expected_parent in required_parent_edges.get(rig_key, {}).items():
            if actual_parents.get(child) != expected_parent:
                fail(
                    errors,
                    f"cutout rig {rig_key}/{child} parent is "
                    f"{actual_parents.get(child)!r}; expected {expected_parent!r}",
                )

        seen_parts: set[str] = set()
        indexed_parts: list[tuple[int, dict]] = []
        for source_index, part in enumerate(parts):
            if not isinstance(part, dict):
                fail(errors, f"cutout rig {rig_key} contains a non-object part")
                continue
            part_name = part.get("name")
            if (
                not isinstance(part_name, str)
                or not part_name
                or part_name in seen_parts
            ):
                fail(
                    errors,
                    f"cutout rig {rig_key} has an invalid/duplicate part: {part_name!r}",
                )
                continue
            seen_parts.add(part_name)
            indexed_parts.append((source_index, part))
            if not part_name.startswith("ai_"):
                fail(errors, f"AI cutout rig {rig_key}/{part_name} lacks the ai_ prefix")
            if part.get("ai_generated_complete_component") is not True:
                fail(
                    errors,
                    f"AI cutout rig {rig_key}/{part_name} is not a complete generated component",
                )
            source_component = part.get("source_component_path")
            if not isinstance(source_component, str) or not source_component.startswith(
                "res://source_assets/monsters/ai_cutout_parts/"
            ):
                fail(
                    errors,
                    f"AI cutout rig {rig_key}/{part_name} has invalid source provenance "
                    f"{source_component!r}",
                )
            bone_name = part.get("bone")
            if bone_name not in bone_by_name:
                fail(
                    errors,
                    f"cutout rig {rig_key}/{part_name} references unknown bone "
                    f"{bone_name!r}",
                )
            elif part.get("pivot") != bone_by_name[bone_name].get("pivot"):
                fail(
                    errors,
                    f"cutout rig {rig_key}/{part_name} pivot differs from bone "
                    f"{bone_name!r}",
                )
            if not isinstance(part.get("z"), int):
                fail(errors, f"cutout rig {rig_key}/{part_name} has invalid z order")
            for vector_name in ("pivot", "sprite_offset"):
                vector = part.get(vector_name)
                if (
                    not isinstance(vector, list)
                    or len(vector) != 2
                    or not all(isinstance(value, (int, float)) for value in vector)
                ):
                    fail(
                        errors,
                        f"cutout rig {rig_key}/{part_name} has invalid {vector_name}",
                    )

            texture = part.get("texture")
            if not isinstance(texture, str) or not texture.startswith(
                f"res://images/monsters/ai_rig_parts/{rig_key}/"
            ):
                fail(
                    errors,
                    f"cutout rig {rig_key}/{part_name} has invalid intermediate "
                    f"texture path {texture!r}",
                )
                continue
            texture_path = (ROOT / texture.removeprefix("res://")).resolve()
            manifest_ai_textures.add(texture_path)
            if not texture_path.is_file():
                fail(
                    errors,
                    f"cutout texture missing: {texture_path.relative_to(ROOT)}",
                )
                continue
            with Image.open(texture_path) as cutout_image:
                cutout_image.load()
                if (
                    cutout_image.mode != "RGBA"
                    or cutout_image.getchannel("A").getbbox() is None
                ):
                    fail(
                        errors,
                        "cutout texture is not a non-empty RGBA image: "
                        f"{texture_path.relative_to(ROOT)}",
                    )

        expected_slot_orders[rig_key] = [
            str(part["name"])
            for _source_index, part in sorted(
                indexed_parts,
                key=lambda item: (int(item[1].get("z", 0)), item[0]),
            )
        ]

    if total_ai_parts != expected_total_parts:
        fail(
            errors,
            f"AI cutout rig total is {total_ai_parts} parts; "
            f"expected {expected_total_parts} from per-rig contracts",
        )
    if total_ai_bones != expected_total_bones:
        fail(
            errors,
            f"AI cutout rig total is {total_ai_bones} bones; "
            f"expected {expected_total_bones} from per-rig contracts",
        )

    rig_parts_root = shipping_monsters / "ai_rig_parts"
    actual_ai_textures = {
        path.resolve() for path in rig_parts_root.rglob("*.png")
    }
    # The AI directory is build-time-only and excluded from the PCK.  Previous
    # approved iterations may remain for visual comparison, so only referenced
    # textures are authoritative and required to exist.
    for path in sorted(manifest_ai_textures - actual_ai_textures):
        fail(errors, f"manifest AI cutout texture missing: {path.relative_to(ROOT)}")

    ai_qa_path = (
        ROOT / "source_assets" / "monsters" / "ai_cutout_rigs.qa.generated.json"
    )
    if ai_qa_path.is_file():
        ai_qa = json.loads(ai_qa_path.read_text(encoding="utf-8"))
        if not isinstance(ai_qa, dict):
            fail(errors, "AI cutout QA report root must be an object")
        else:
            if ai_qa.get("pipeline") != "ai_generated_complete_cutout_v1":
                fail(errors, "AI cutout QA report has the wrong pipeline")
            if ai_qa.get("manifest") != (
                "source_assets/monsters/ai_cutout_rigs.generated.json"
            ):
                fail(errors, "AI cutout QA report references the wrong manifest")
            if ai_qa.get("output_root") != "images/monsters/ai_rig_parts":
                fail(errors, "AI cutout QA report references the wrong output root")

            qa_monsters = ai_qa.get("monsters")
            if not isinstance(qa_monsters, dict) or set(qa_monsters) != expected_rig_keys:
                actual_keys = set(qa_monsters) if isinstance(qa_monsters, dict) else set()
                fail(
                    errors,
                    "AI cutout QA key set differs: "
                    f"{sorted(actual_keys ^ expected_rig_keys)}",
                )
            else:
                for rig_key in sorted(expected_rig_keys):
                    entry = qa_monsters.get(rig_key, {})
                    _scene, part_count, bone_count, _model, _death_time = rig_specs[
                        rig_key
                    ]
                    if entry.get("written_parts") != part_count:
                        fail(errors, f"AI cutout QA {rig_key} part count differs")
                    if entry.get("mapped_parts") != part_count:
                        fail(errors, f"AI cutout QA {rig_key} did not write every mapped part")
                    if entry.get("bones") != bone_count:
                        fail(errors, f"AI cutout QA {rig_key} bone count differs")
                    if entry.get("errors") != []:
                        fail(errors, f"AI cutout QA {rig_key} contains build errors")
                    if entry.get("canvas") != ai_cutout_manifest.get(rig_key, {}).get("canvas"):
                        fail(errors, f"AI cutout QA {rig_key} canvas differs")
                    qa_parts = entry.get("parts")
                    if not isinstance(qa_parts, list) or len(qa_parts) != part_count:
                        fail(errors, f"AI cutout QA {rig_key} part evidence differs")

            summary = ai_qa.get("summary")
            if not isinstance(summary, dict):
                fail(errors, "AI cutout QA report lacks a summary")
            else:
                if summary.get("monsters") != len(expected_rig_keys):
                    fail(errors, "AI cutout QA monster total differs")
                if summary.get("parts") != expected_total_parts:
                    fail(errors, "AI cutout QA part total differs")
                if summary.get("bones") != expected_total_bones:
                    fail(errors, "AI cutout QA bone total differs")
                if summary.get("errors") != 0:
                    fail(errors, "AI cutout QA reports build errors")

            newest_input = max(
                (
                    path.stat().st_mtime_ns
                    for path in (ai_cutout_manifest_path, *manifest_ai_textures)
                    if path.is_file()
                ),
                default=0,
            )
            if ai_qa_path.stat().st_mtime_ns < newest_input:
                fail(errors, "AI cutout QA report is older than its generated inputs")

    def collect_frame_times(value: object) -> list[float]:
        times: list[float] = []
        if isinstance(value, dict):
            frame_time = value.get("time")
            if isinstance(frame_time, (int, float)):
                times.append(float(frame_time))
            for child in value.values():
                times.extend(collect_frame_times(child))
        elif isinstance(value, list):
            for child in value:
                times.extend(collect_frame_times(child))
        return times

    def animation_duration(animation: object) -> float:
        return max(collect_frame_times(animation), default=0.0)

    spine_report_path = (
        ROOT / "source_assets" / "monsters" / "spine_monsters.generated.json"
    )
    spine_report_entries: dict[str, dict] = {}
    if spine_report_path.is_file():
        spine_report = json.loads(spine_report_path.read_text(encoding="utf-8"))
        if not isinstance(spine_report, dict):
            fail(errors, "Spine generation report root must be an object")
        else:
            report_version = str(spine_report.get("spine_version", ""))
            if re.fullmatch(r"4\.2(?:\.\d+)?", report_version) is None:
                fail(
                    errors,
                    f"Spine generation report targets {report_version!r}, not 4.2",
                )
            if spine_report.get("source_manifest") != (
                "source_assets/monsters/ai_cutout_rigs.generated.json"
            ):
                fail(errors, "Spine generation report was not built from the AI cutout rig")
            report_rigs = spine_report.get("rigs")
            if not isinstance(report_rigs, list):
                fail(errors, "Spine generation report lacks a rigs array")
            else:
                for entry in report_rigs:
                    if not isinstance(entry, dict):
                        fail(errors, "Spine report contains a non-object rig")
                        continue
                    key = entry.get("key")
                    if not isinstance(key, str) or key in spine_report_entries:
                        fail(errors, f"Spine report has invalid/duplicate key {key!r}")
                        continue
                    spine_report_entries[key] = entry
                if set(spine_report_entries) != expected_rig_keys:
                    fail(
                        errors,
                        "Spine generation report key set differs: "
                        f"{sorted(set(spine_report_entries) ^ expected_rig_keys)}",
                    )

    total_spine_slots = 0
    total_spine_bones = 0
    for rig_key in sorted(expected_rig_keys):
        _scene, expected_parts, expected_bones, _model, expected_death = rig_specs[
            rig_key
        ]
        directory = ROOT / "animations" / "monsters" / "sts2_things" / rig_key
        spjson_path = directory / f"{rig_key}.spjson"
        atlas_path = directory / f"{rig_key}.atlas"
        spatlas_path = directory / f"{rig_key}.spatlas"
        atlas_png_path = directory / f"{rig_key}.png"
        tres_path = directory / f"{rig_key}_skel_data.tres"
        asset_paths = (
            spjson_path,
            atlas_path,
            spatlas_path,
            atlas_png_path,
            tres_path,
        )
        for path in asset_paths:
            if not path.is_file():
                fail(errors, f"Spine asset missing: {path.relative_to(ROOT)}")
        if not all(path.is_file() for path in asset_paths):
            continue

        report_entry = spine_report_entries.get(rig_key, {})
        for field, expected_path in {
            "spjson": spjson_path.relative_to(ROOT).as_posix(),
            "spatlas": spatlas_path.relative_to(ROOT).as_posix(),
            "tres": tres_path.relative_to(ROOT).as_posix(),
        }.items():
            if report_entry.get(field) != expected_path:
                fail(
                    errors,
                    f"Spine report {rig_key}/{field} does not reference {expected_path}",
                )
        if report_entry.get("bones") != expected_bones:
            fail(errors, f"Spine report {rig_key} bone count differs")
        if report_entry.get("slots") != expected_parts:
            fail(errors, f"Spine report {rig_key} slot count differs")
        if tuple(report_entry.get("animations", ())) != required_spine_animations:
            fail(errors, f"Spine report {rig_key} animation list differs")

        spine_json = json.loads(spjson_path.read_text(encoding="utf-8"))
        if not isinstance(spine_json, dict):
            fail(errors, f"{spjson_path.relative_to(ROOT)} root is not an object")
            continue
        spine_version = str(spine_json.get("skeleton", {}).get("spine", ""))
        if re.fullmatch(r"4\.2(?:\.\d+)?", spine_version) is None:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} targets Spine {spine_version!r}",
            )

        json_bones = spine_json.get("bones")
        json_slots = spine_json.get("slots")
        if not isinstance(json_bones, list) or not isinstance(json_slots, list):
            fail(errors, f"{spjson_path.relative_to(ROOT)} lacks bone/slot arrays")
            continue
        total_spine_bones += len(json_bones)
        total_spine_slots += len(json_slots)
        if len(json_bones) != expected_bones:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} has {len(json_bones)} bones; "
                f"expected {expected_bones}",
            )
        if len(json_slots) != expected_parts:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} has {len(json_slots)} slots; "
                f"expected {expected_parts}",
            )

        expected_parents = bone_maps.get(rig_key, {})
        actual_parents: dict[str, str] = {}
        seen_bones: set[str] = set()
        for bone in json_bones:
            if not isinstance(bone, dict) or not isinstance(bone.get("name"), str):
                fail(errors, f"{spjson_path.relative_to(ROOT)} has an invalid bone")
                continue
            bone_name = str(bone["name"])
            parent = str(bone.get("parent", ""))
            if bone_name in seen_bones:
                fail(errors, f"{spjson_path.relative_to(ROOT)} repeats {bone_name!r}")
            if parent and parent not in seen_bones:
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} bone {bone_name!r} appears "
                    f"before parent {parent!r}",
                )
            seen_bones.add(bone_name)
            actual_parents[bone_name] = parent
        if actual_parents != expected_parents:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} bone hierarchy differs from cutout rig",
            )
        roots = [name for name, parent in actual_parents.items() if not parent]
        root_bone = roots[0] if len(roots) == 1 else ""
        if roots != ["Root"]:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} must have one Root; got {roots!r}",
            )

        expected_slot_order = expected_slot_orders.get(rig_key, [])
        actual_slot_order = [
            str(slot.get("name", "")) if isinstance(slot, dict) else ""
            for slot in json_slots
        ]
        if actual_slot_order != expected_slot_order:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} slot draw order is not "
                "back-to-front (z, source order)",
            )
        part_by_name = {
            str(part.get("name")): part
            for part in ai_cutout_manifest.get(rig_key, {}).get("parts", [])
            if isinstance(part, dict)
        }
        for slot in json_slots:
            if not isinstance(slot, dict):
                continue
            slot_name = str(slot.get("name", ""))
            expected_part = part_by_name.get(slot_name, {})
            if slot.get("bone") != expected_part.get("bone"):
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} slot {slot_name!r} "
                    "uses the wrong bone",
                )
            if slot.get("attachment") != slot_name:
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} slot {slot_name!r} "
                    "does not use its same-name attachment",
                )

        skins = spine_json.get("skins")
        default_skin = None
        if isinstance(skins, list):
            default_skin = next(
                (
                    skin
                    for skin in skins
                    if isinstance(skin, dict) and skin.get("name") == "default"
                ),
                None,
            )
        attachments = (
            default_skin.get("attachments")
            if isinstance(default_skin, dict)
            else None
        )
        if not isinstance(attachments, dict):
            fail(errors, f"{spjson_path.relative_to(ROOT)} lacks the default skin")
        elif set(attachments) != set(expected_slot_order):
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} default-skin attachments differ "
                "from slots",
            )

        animations = spine_json.get("animations")
        if not isinstance(animations, dict):
            fail(errors, f"{spjson_path.relative_to(ROOT)} lacks animations")
            continue
        if set(animations) != set(required_spine_animations):
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} animation set differs: "
                f"{sorted(set(animations) ^ set(required_spine_animations))}",
            )
        durations: dict[str, float] = {}
        non_root_times: dict[str, list[float]] = {}
        for animation_name in required_spine_animations:
            animation = animations.get(animation_name)
            duration = animation_duration(animation)
            durations[animation_name] = duration
            if duration <= 0.0:
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} animation "
                    f"{animation_name!r} has no positive duration",
                )
            animation_bones = (
                animation.get("bones") if isinstance(animation, dict) else {}
            )
            if not isinstance(animation_bones, dict):
                animation_bones = {}
            action_times = [
                time
                for bone_name, timelines in animation_bones.items()
                if bone_name != root_bone
                for time in collect_frame_times(timelines)
            ]
            non_root_times[animation_name] = action_times
            if not action_times:
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} animation "
                    f"{animation_name!r} only contains its duration sentinel",
                )

        if not any(
            0.45 - 1e-6 <= value <= 0.50 + 1e-6
            for value in non_root_times.get("attack", [])
        ):
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} attack lacks a 0.45-0.50s "
                "contact keyframe",
            )
        for animation_name, release_time in (
            ("cast", 0.50),
            ("power_up", 0.50),
            ("summon", 0.75),
        ):
            if not any(
                abs(value - release_time) <= 1e-6
                for value in non_root_times.get(animation_name, [])
            ):
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} {animation_name} lacks its "
                    f"{release_time:.2f}s release keyframe",
                )
        if abs(durations.get("die", 0.0) - expected_death) > 1e-6:
            fail(
                errors,
                f"{spjson_path.relative_to(ROOT)} die duration is "
                f"{durations.get('die', 0.0):.3f}s; expected {expected_death:.2f}s",
            )
        if rig_key == "origin_fogmog" and abs(
            durations.get("hurt", 0.0) - 0.34
        ) > 1e-6:
            fail(errors, "Origin Fogmog Spine hurt must remain a short 0.34s")

        if rig_key == "the_legacy":
            idle_bones = animations.get("idle_loop", {}).get("bones", {})
            scale_bones = sorted(
                bone_name
                for bone_name, timelines in idle_bones.items()
                if isinstance(timelines, dict) and "scale" in timelines
            )
            if scale_bones != ["HeartAnchor"]:
                fail(
                    errors,
                    "The Legacy heartbeat must scale HeartAnchor exactly once; "
                    f"got {scale_bones!r}",
                )
            heartbeat = idle_bones.get("HeartAnchor", {}).get("scale", [])
            expected_heartbeat = {
                0.00: 1.0000,
                0.10: 0.9940,
                0.17: 1.0010,
                0.28: 0.9925,
                0.37: 1.0010,
                0.62: 1.0000,
                1.50: 1.0000,
            }
            actual_heartbeat = {
                round(float(frame.get("time", 0.0)), 4): float(frame.get("x", 0.0))
                for frame in heartbeat
                if isinstance(frame, dict)
            }
            for time_value, scale_value in expected_heartbeat.items():
                if abs(actual_heartbeat.get(time_value, -1.0) - scale_value) > 1e-6:
                    fail(
                        errors,
                        "The Legacy lost its restrained 1.5s lub-dub key at "
                        f"{time_value:.2f}s",
                    )

        atlas_text = atlas_path.read_text(encoding="utf-8")
        region_names = re.findall(
            r"^([^\s:\r\n][^:\r\n]*)\r?\n  rotate:",
            atlas_text,
            re.MULTILINE,
        )
        if set(region_names) != set(expected_slot_order) or len(
            region_names
        ) != expected_parts:
            fail(
                errors,
                f"{atlas_path.relative_to(ROOT)} regions differ from Spine slots",
            )
        if (
            not atlas_text.startswith(f"{rig_key}.png\n")
            or "format: RGBA8888" not in atlas_text
            or "filter: Linear,Linear" not in atlas_text
        ):
            fail(errors, f"{atlas_path.relative_to(ROOT)} has an invalid page header")

        spatlas = json.loads(spatlas_path.read_text(encoding="utf-8"))
        expected_atlas_resource = (
            f"res://animations/monsters/sts2_things/{rig_key}/{rig_key}.atlas"
        )
        if spatlas.get("source_path") != expected_atlas_resource:
            fail(
                errors,
                f"{spatlas_path.relative_to(ROOT)} has the wrong atlas source",
            )
        if spatlas.get("atlas_data") != atlas_text:
            fail(errors, f"{spatlas_path.relative_to(ROOT)} atlas data is stale")

        with Image.open(atlas_png_path) as atlas_image:
            atlas_image.load()
            if (
                atlas_image.mode != "RGBA"
                or atlas_image.getchannel("A").getbbox() is None
            ):
                fail(
                    errors,
                    f"{atlas_png_path.relative_to(ROOT)} is not a non-empty RGBA atlas",
                )
            atlas_size = list(atlas_image.size)
        if report_entry.get("atlas_size") != atlas_size:
            fail(errors, f"Spine report {rig_key} atlas size differs")

        tres_text = tres_path.read_text(encoding="utf-8")
        for resource_path in (
            f"res://animations/monsters/sts2_things/{rig_key}/{rig_key}.spatlas",
            f"res://animations/monsters/sts2_things/{rig_key}/{rig_key}.spjson",
        ):
            if resource_path not in tres_text:
                fail(
                    errors,
                    f"{tres_path.relative_to(ROOT)} does not reference {resource_path}",
                )
        mix_match = re.search(
            r"^default_mix\s*=\s*([0-9.]+)\s*$", tres_text, re.MULTILINE
        )
        if mix_match is None or abs(float(mix_match.group(1)) - 0.05) > 1e-6:
            fail(errors, f"{tres_path.relative_to(ROOT)} default_mix must be 0.05")

    if total_spine_slots != expected_total_parts:
        fail(
            errors,
            f"Spine skeleton total is {total_spine_slots} slots; "
            f"expected {expected_total_parts} from the AI rig set",
        )
    if total_spine_bones != expected_total_bones:
        fail(
            errors,
            f"Spine skeleton total is {total_spine_bones} bones; "
            f"expected {expected_total_bones} from the AI rig set",
        )

    require_snippets(
        "Visuals/NThingsSpineCreatureVisuals.cs",
        [
            "public partial class NThingsSpineCreatureVisuals : NCreatureVisuals",
            "SpineBody.HasAnimation(animation)",
            "SpineBody.TryGetAnimationState()",
            'state.AddAnimation("idle_loop", delay: 0f, loop: true);',
        ],
        "single-CanvasItem native Spine creature-visual contract",
    )
    spine_visuals_text = source_text("Visuals/NThingsSpineCreatureVisuals.cs")
    animation_array = re.search(
        r"_requiredAnimations\s*=\s*\[(.*?)\];",
        spine_visuals_text,
        re.DOTALL,
    )
    declared_animations = (
        tuple(re.findall(r'"([^"]+)"', animation_array.group(1)))
        if animation_array is not None
        else ()
    )
    if declared_animations != required_spine_animations:
        fail(
            errors,
            "NThingsSpineCreatureVisuals animation list differs from generated Spine",
        )
    for legacy_canvas_type in ("Skeleton2D", "Bone2D", "Sprite2D", "Polygon2D"):
        if legacy_canvas_type in spine_visuals_text:
            fail(
                errors,
                "NThingsSpineCreatureVisuals reintroduced "
                f"{legacy_canvas_type} rendering",
            )

    require_snippets(
        "Monsters/ThingsSpineMonster.cs",
        [
            'var idle = new AnimState("idle_loop", isLooping: true);',
            'var attack = ReturnToIdle("attack", idle);',
            'var cast = ReturnToIdle("cast", idle);',
            'var hurt = ReturnToIdle("hurt", idle);',
            'var summon = ReturnToIdle("summon", idle);',
            'var powerUp = ReturnToIdle("power_up", idle);',
            'var revive = ReturnToIdle("revive", idle);',
            'var die = new AnimState("die");',
            "animator.AddAnyState(CreatureAnimator.idleTrigger, idle);",
            "animator.AddAnyState(CreatureAnimator.attackTrigger, attack);",
            "animator.AddAnyState(CreatureAnimator.castTrigger, cast);",
            "animator.AddAnyState(CreatureAnimator.hitTrigger, hurt);",
            "animator.AddAnyState(CreatureAnimator.deathTrigger, die);",
            'animator.AddAnyState("Summon", summon);',
            "animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUp);",
            "animator.AddAnyState(CreatureAnimator.reviveTrigger, revive);",
        ],
        "eight-trigger native CreatureAnimator-to-Spine mapping contract",
    )

    static_models: tuple[str, ...] = ()
    for spine_roe_model in ("ThingsSoulRoe", "ThingsSoulRoes"):
        if re.search(
            rf"public sealed class\s+{spine_roe_model}\s*:\s*ThingsSpineMonster\b",
            source_text(f"Monsters/{spine_roe_model}.cs"),
        ) is None:
            fail(errors, f"Monsters/{spine_roe_model}.cs must inherit ThingsSpineMonster")
    legacy_model_text = source_text("Monsters/ThingsTheLegacy.cs")
    if re.search(
        r"public sealed class\s+ThingsTheLegacy\s*:\s*ThingsSpineMonster\b",
        legacy_model_text,
    ) is None:
        fail(errors, "Monsters/ThingsTheLegacy.cs must inherit ThingsSpineMonster")
    bowlbug_model_text = source_text("Monsters/ThingsBowlbugProgenitor.cs")
    if re.search(
        r"public sealed class\s+ThingsBowlbugProgenitor\s*:\s*ThingsSpineMonster\b",
        bowlbug_model_text,
    ) is None:
        fail(errors, "Monsters/ThingsBowlbugProgenitor.cs must inherit ThingsSpineMonster")
    if re.search(
        r"public sealed class\s+ThingsOriginFogmog\s*:\s*ThingsSpineMonster\b",
        source_text("Monsters/ThingsOriginFogmog.cs"),
    ) is None:
        fail(errors, "Monsters/ThingsOriginFogmog.cs must inherit ThingsSpineMonster")
    if 'TriggerAnim(Creature, "Summon", 0.75f)' not in bowlbug_model_text:
        fail(errors, "Monsters/ThingsBowlbugProgenitor.cs must play its Spine summon when laying eggs")
    if "DeathAnimLengthOverride" in bowlbug_model_text:
        fail(errors, "Monsters/ThingsBowlbugProgenitor.cs must not override the death animation length")
    for model_name in static_models:
        relative = f"Monsters/{model_name}.cs"
        model_text = source_text(relative)
        if re.search(
            rf"public sealed class\s+{re.escape(model_name)}\s*:\s*(?:MonsterModel|ThingsMonsterModel)\b",
            model_text,
        ) is None:
            fail(errors, f"{relative} does not inherit ThingsMonsterModel directly")
        if "ThingsSpineMonster" in model_text:
            fail(errors, f"{relative} still references ThingsSpineMonster")
        if "DeathAnimLengthOverride" in model_text:
            fail(errors, f"{relative} still waits for a removed death animation")

    death_padding_contracts = {
        "Monsters/ThingsOriginFogmog.cs": "new(1.45f, 1.75f)",
        "Monsters/ThingsBowlbugProgenitor.cs": "new(1.35f, 1.8f)",
        "Monsters/ThingsScaleBeetle.cs": "new(2.3f, 2.1f)",
        "Monsters/ThingsSoulRoe.cs": "new(2.2f, 5.0f)",
        "Monsters/ThingsSoulRoes.cs": "new(1.6f, 3.0f)",
        "Monsters/ThingsTheLegacy.cs": "new(1.4f, 1.7f)",
    }
    for relative, value in death_padding_contracts.items():
        require_snippets(
            relative,
            ["ExtraDeathVfxPadding", value],
            "static texture death VFX padding contract",
        )

    ai_cutout_builder_text = (
        ROOT / "scripts" / "build_ai_cutout_rigs.py"
    ).read_text(encoding="utf-8")
    for required_builder_snippet in (
        "never crops an assembled monster painting",
        'DEFAULT_OUTPUT_ROOT = ROOT / "images" / "monsters" / "ai_rig_parts"',
        'OUTPUT_PREFIX = "ai_"',
        '"ai_generated_complete_component": True',
        "validate_manifest_subset",
    ):
        if required_builder_snippet not in ai_cutout_builder_text:
            fail(
                errors,
                "AI cutout builder lost complete-component provenance contract: "
                f"{required_builder_snippet!r}",
            )

    exclude_match = re.search(
        r'^exclude_filter="([^"]*)"', export_preset, re.MULTILINE
    )
    export_excludes = (
        {item.strip() for item in exclude_match.group(1).split(",") if item.strip()}
        if exclude_match is not None
        else set()
    )
    for required_exclude in (
        "tools/**",
        "manifests/**",
        "source_assets/**",
        "addons/spine/**",
        "animations/monsters/sts2_things/**",
        "images/monsters/ai_rig_parts/**",
    ):
        if required_exclude not in export_excludes:
            fail(
                errors,
                f"PCK export must exclude build-time asset {required_exclude}",
            )

    # Origin Fogmog's summoned eyes use their own monochrome illusion rig
    # (tools/OriginEyeRig) so they read apart from the vanilla Fogmog's eyes;
    # the illusion lifecycle triggers are mapped to held die / revive.
    require_snippets(
        "Monsters/ThingsOriginEyeWithTeeth.cs",
        [
            'SceneHelper.GetScenePath("creature_visuals/origin_eye_with_teeth")',
            "visuals.Modulate = Colors.White;",
            'new AnimState("idle_loop", true)',
            'creatureAnimator.AddAnyState("Attack"',
            'creatureAnimator.AddAnyState("Dead"',
            "creatureAnimator.AddAnyState(CreatureAnimator.hitTrigger, hurt);",
            "creatureAnimator.AddAnyState(IllusionPower.stunTrigger, downed);",
            "creatureAnimator.AddAnyState(IllusionPower.wakeUpTrigger, revive);",
        ],
        "Origin Eye Spine material/animation contract",
    )
    if "creature_visuals/eye_with_teeth\"" in source_text("Monsters/ThingsOriginEyeWithTeeth.cs"):
        fail(errors, "ThingsOriginEyeWithTeeth still borrows the vanilla Eye With Teeth visuals")

    # EncounterModel scene/slot contract. Exact equality catches both missing runtime markers and
    # stale markers that are not represented by EncounterModel.Slots.
    encounter_slots = {
        "things_origin_fogmog_boss_encounter.tscn": {"fogmog", "illusion1", "illusion2"},
        "things_soul_roes_encounter.tscn": {"soul_roes", *(f"soul_roe_{i}" for i in range(1, 9))},
        "things_the_legacy_boss_encounter.tscn": {"the_legacy"},
        "things_scale_beetle_boss_encounter.tscn": {"scale_beetle"},
        "things_bowlbug_progenitor_boss_encounter.tscn": {
            "bowlbug_progenitor",
            *(f"bowlbug_{i}" for i in range(1, 17)),
        },
        "things_human_face_tower_boss_encounter.tscn": {"wrath", "lament", "bastion", "mockery"},
        "things_abyssal_inkmaw_boss_encounter.tscn": {
            "outer_left_tentacle",
            "left_tentacle",
            "boss",
            "right_tentacle",
            "outer_right_tentacle",
        },
    }
    for name, expected in encounter_slots.items():
        path = ROOT / "scenes" / "encounters" / name
        if not path.is_file():
            fail(errors, f"encounter scene missing: {path.relative_to(ROOT)}")
            continue
        text = path.read_text(encoding="utf-8")
        root_block = text.split("[node name=", 2)[1]
        if (
            "anchors_preset = 15" not in root_block
            or "anchor_right = 1.0" not in root_block
            or "anchor_bottom = 1.0" not in root_block
            or re.search(r"^offset_(?:left|top|right|bottom)\s*=", root_block, re.MULTILINE)
        ):
            fail(errors, f"{path.relative_to(ROOT)} root Control is not full-rect")
        actual = set(re.findall(r'\[node name="([^"]+)" type="Marker2D"', text))
        if actual != expected:
            fail(
                errors,
                f"{path.relative_to(ROOT)} marker mismatch: "
                f"missing={sorted(expected - actual)} extra={sorted(actual - expected)}",
            )

    # Native custom background contract used by EncounterModel.CreateBackground/BackgroundAssets.
    boss_backgrounds = {
        "things_gravetide_slug_boss_encounter",
        "things_origin_fogmog_boss_encounter",
        "things_scale_beetle_boss_encounter",
        "things_snapping_jaxtree_boss_encounter",
        "things_the_legacy_boss_encounter",
        "things_bowlbug_progenitor_boss_encounter",
    }
    for slug in sorted(boss_backgrounds):
        directory = ROOT / "scenes" / "backgrounds" / slug
        main_scene = directory / f"{slug}_background.tscn"
        layer_dir = directory / "layers"
        bg_layers = sorted(layer_dir.glob(f"{slug}_bg_*.tscn")) if layer_dir.is_dir() else []
        if not main_scene.is_file():
            fail(errors, f"native background scene missing: {main_scene.relative_to(ROOT)}")
        else:
            scene_text = main_scene.read_text(encoding="utf-8")
            native_script = "res://src/Core/Nodes/Rooms/NCombatBackground.cs"
            if "NThingsCombatBackground.cs" not in scene_text and native_script not in scene_text:
                fail(errors, f"{main_scene.relative_to(ROOT)} does not use the native combat background")
        if not bg_layers:
            fail(errors, f"native background layers missing for {slug}")

    gravetide_background = ROOT / "scenes/backgrounds/things_gravetide_slug_boss_encounter"
    gravetide_main = gravetide_background / "things_gravetide_slug_boss_encounter_background.tscn"
    gravetide_expected_layers = {
        "things_gravetide_slug_boss_encounter_bg_00_a.tscn",
        "things_gravetide_slug_boss_encounter_bg_01_a.tscn",
        "things_gravetide_slug_boss_encounter_bg_02_a.tscn",
        "things_gravetide_slug_boss_encounter_bg_03_a.tscn",
        "things_gravetide_slug_boss_encounter_fg_a.tscn",
    }
    gravetide_layer_dir = gravetide_background / "layers"
    if gravetide_layer_dir.is_dir():
        gravetide_actual_layers = {path.name for path in gravetide_layer_dir.iterdir()}
        if gravetide_actual_layers != gravetide_expected_layers:
            fail(
                errors,
                "Gravetide native layer set differs: "
                f"missing={sorted(gravetide_expected_layers - gravetide_actual_layers)} "
                f"extra={sorted(gravetide_actual_layers - gravetide_expected_layers)}",
            )
    if gravetide_main.is_file():
        gravetide_main_text = gravetide_main.read_text(encoding="utf-8")
        if "NGravetideSlugCombatBackground" in gravetide_main_text:
            fail(errors, "Gravetide background still uses manual _Ready layer assembly")
        for container in ("Layer_00", "Layer_01", "Layer_02", "Layer_03", "Foreground"):
            if f'[node name="{container}"' not in gravetide_main_text:
                fail(errors, f"Gravetide native background is missing {container}")

    gravetide_water_material = (
        ROOT / "materials/backgrounds/gravetide_slug_water_reflection.tres"
    )
    if not gravetide_water_material.is_file():
        fail(errors, "Gravetide water reflection material is missing")
    elif "hint_screen_texture" not in gravetide_water_material.read_text(encoding="utf-8"):
        fail(errors, "Gravetide water material does not implement background reflection")

    gravetide_art_contract = {
        "gravetide_slug_far.png": False,
        "gravetide_slug_water.png": True,
    }
    for art_name, expects_transparency in gravetide_art_contract.items():
        art_path = ROOT / "images/backgrounds/gravetide_slug" / art_name
        if not art_path.is_file():
            fail(errors, f"Gravetide background art is missing: {art_path.relative_to(ROOT)}")
            continue
        with Image.open(art_path) as image:
            image.load()
            if image.mode != "RGBA" or image.size != (2768, 1296):
                fail(
                    errors,
                    f"{art_path.relative_to(ROOT)} must be RGBA (2768, 1296), "
                    f"got {image.mode} {image.size}",
                )
                continue
            alpha_extrema = image.getchannel("A").getextrema()
            if expects_transparency and alpha_extrema == (255, 255):
                fail(errors, f"{art_path.relative_to(ROOT)} must retain transparent padding")
            if expects_transparency and image.getchannel("A").getbbox() is None:
                fail(errors, f"{art_path.relative_to(ROOT)} is fully transparent")
            if not expects_transparency and alpha_extrema != (255, 255):
                fail(errors, f"{art_path.relative_to(ROOT)} must be an opaque base layer")

    gravetide_ui_contract = {
        ROOT / "images/map/gravetide_slug_boss_icon.png": (352, 300),
        ROOT / "images/map/gravetide_slug_boss_icon_outline.png": (352, 300),
        ROOT / "images/ui/run_history/things_gravetide_slug_boss_encounter.png": (88, 88),
        ROOT / "images/ui/run_history/things_gravetide_slug_boss_encounter_outline.png": (88, 88),
        ROOT / "images/powers/things_gravetide_digestion_power.png": (256, 256),
        ROOT / "images/powers/things_gravetide_digestion_power_packed.png": (64, 64),
    }
    for ui_path, expected_size in gravetide_ui_contract.items():
        if not ui_path.is_file():
            fail(errors, f"Gravetide UI asset is missing: {ui_path.relative_to(ROOT)}")
            continue
        with Image.open(ui_path) as image:
            if image.mode != "RGBA" or image.size != expected_size:
                fail(
                    errors,
                    f"{ui_path.relative_to(ROOT)} must be RGBA {expected_size}, "
                    f"got {image.mode} {image.size}",
                )

    # 全部 Boss 遭遇的 run-history 图标契约（88x88 RGBA；缺文件会在真实游戏里报
    # “No loader found for resource: res://images/ui/run_history/things_<slug>_boss_encounter.png”）。
    boss_run_history_slugs = (
        "things_abyssal_inkmaw",
        "things_bowlbug_progenitor",
        "things_cave_god",
        "things_gravetide_slug",
        "things_human_face_tower",
        "things_origin_fogmog",
        "things_scale_beetle",
        "things_the_legacy",
    )
    for slug in boss_run_history_slugs:
        for variant in ("", "_outline"):
            icon_path = ROOT / "images/ui/run_history" / f"{slug}_boss_encounter{variant}.png"
            if not icon_path.is_file():
                fail(errors, f"boss run-history icon is missing: {icon_path.relative_to(ROOT)}")
                continue
            with Image.open(icon_path) as image:
                if image.mode != "RGBA" or image.size != (88, 88):
                    fail(
                        errors,
                        f"{icon_path.relative_to(ROOT)} must be RGBA (88, 88), "
                        f"got {image.mode} {image.size}",
                    )

    gravetide_atlas = ROOT / "STS2_Things/animations/monsters/gravetide_slug/gravetide_slug.png"
    if gravetide_atlas.is_file():
        with Image.open(gravetide_atlas) as image:
            if image.mode != "RGBA" or image.size != (3132, 608):
                fail(
                    errors,
                    "Gravetide Spine atlas must be RGBA (3132, 608) after 4x supersampling, "
                    f"got {image.mode} {image.size}",
                )
    gravetide_power = ROOT / "images/powers/things_gravetide_digestion_power.png"
    vanilla_source_root = next(
        (
            ROOT.parent / name
            for name in ("STS2-V115.0", "STS2-V113.1", "STS2-V113")
            if (ROOT.parent / name).exists()
        ),
        ROOT.parent / "STS2-V115.0",
    )
    vanilla_power = vanilla_source_root / "images/powers/ravenous_power.png"
    for candidate_power in (
        ROOT.parent / "STS2-V115.0/images/powers/ravenous_power.png",
        ROOT.parent / "STS2-V113.1/images/powers/ravenous_power.png",
        ROOT.parent / "STS2-V113/images/powers/ravenous_power.png",
        ROOT.parent / "STS2-V111/images/powers/ravenous_power.png",
    ):
        if vanilla_power.is_file():
            break
        vanilla_power = candidate_power
    if gravetide_power.is_file() and vanilla_power.is_file():
        if hashlib.sha256(gravetide_power.read_bytes()).digest() == hashlib.sha256(vanilla_power.read_bytes()).digest():
            fail(errors, "Gravetide digestion Power icon still reuses the vanilla Ravenous texture")

    gravetide_music = ROOT / "music/gravetide_slug/gravetide_slug_boss_theme.wav"
    tower_music = ROOT / "music/human_face_tower/human_face_tower_boss_theme.wav"
    overgrowth_boss_music_files = (
        ROOT / "music/origin_fogmog/origin_fogmog_boss_theme.wav",
        ROOT / "music/scale_beetle/scale_beetle_boss_theme.wav",
    )
    act2_boss_music_files = (
        ROOT / "music/cave_god/cave_god_boss_theme.wav",
        ROOT / "music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav",
        ROOT / "music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav",
    )
    sun_and_moon_boss_music_files = (
        ROOT / "music/sun_and_moon/sun_and_moon_boss_theme.wav",
        ROOT / "music/sun_and_moon/sun_and_moon_dawn_hold.wav",
        ROOT / "music/sun_and_moon/sun_and_moon_sunrise_transit.wav",
        ROOT / "music/sun_and_moon/sun_and_moon_sun_loop.wav",
        ROOT / "music/sun_and_moon/sun_and_moon_syzygy_hold.wav",
        ROOT / "music/sun_and_moon/sun_and_moon_eclipse_loop.wav",
        ROOT / "music/sun_and_moon/sun_and_moon_defeat_stinger.wav",
    )
    imagination_beast_boss_music_files = (
        ROOT / "music/imagination_beast/imagination_beast_boss_theme.wav",
        ROOT / "music/imagination_beast/imagination_beast_collage.wav",
        ROOT / "music/imagination_beast/imagination_beast_picasso.wav",
        ROOT / "music/imagination_beast/imagination_beast_inkwash.wav",
        ROOT / "music/imagination_beast/imagination_beast_aero.wav",
        ROOT / "music/imagination_beast/imagination_beast_maximalist.wav",
        ROOT / "music/imagination_beast/imagination_beast_ascii.wav",
        ROOT / "music/imagination_beast/imagination_beast_realism.wav",
        ROOT / "music/imagination_beast/imagination_beast_defeat_stinger.wav",
    )
    depths_music_files = (
        ROOT / "music/depths/depths_a1_combat.wav",
        ROOT / "music/depths/depths_a1_explore.wav",
        ROOT / "music/depths/depths_a2_combat.wav",
        ROOT / "music/depths/depths_a2_explore.wav",
    )
    journey_rest_music_file = ROOT / "music/journey/journey_rest_site_theme.wav"
    journey_act_music_files = (
        ROOT / "music/journey/journey_corridor_intro.wav",
        ROOT / "music/journey/journey_train_combat.wav",
        ROOT / "music/journey/journey_train_explore.wav",
        ROOT / "music/journey/journey_train_unknown.wav",
        ROOT / "music/journey/journey_corridor_combat.wav",
        ROOT / "music/journey/journey_corridor_explore.wav",
        ROOT / "music/journey/journey_corridor_unknown.wav",
    )
    gravetide_sfx = ROOT / "sfx/gravetide_slug"
    if not gravetide_music.is_file():
        fail(errors, "Gravetide dedicated boss theme is missing")
    if not tower_music.is_file():
        fail(errors, "Human Face Tower dedicated boss theme is missing")
    for boss_wav in (
        *overgrowth_boss_music_files,
        *act2_boss_music_files,
        *sun_and_moon_boss_music_files,
        *imagination_beast_boss_music_files,
    ):
        if not boss_wav.is_file():
            fail(errors, f"Dedicated Boss BGM asset is missing: {boss_wav.relative_to(ROOT).as_posix()}")
        if not boss_wav.with_name(boss_wav.name + ".import").is_file():
            fail(errors, f"Dedicated Boss BGM Godot .import is missing: {boss_wav.relative_to(ROOT).as_posix()}.import")
    for depths_wav in depths_music_files:
        if not depths_wav.is_file():
            fail(errors, f"Depths Act BGM asset is missing: {depths_wav.relative_to(ROOT).as_posix()}")
    if not journey_rest_music_file.is_file():
        fail(errors, f"Journey Rest Site BGM asset is missing: {journey_rest_music_file.relative_to(ROOT).as_posix()}")
    if not journey_rest_music_file.with_name(journey_rest_music_file.name + ".import").is_file():
        fail(errors, f"Journey Rest Site BGM Godot .import is missing: {journey_rest_music_file.relative_to(ROOT).as_posix()}.import")
    for journey_wav in journey_act_music_files:
        if not journey_wav.is_file():
            fail(errors, f"Journey Act BGM asset is missing: {journey_wav.relative_to(ROOT).as_posix()}")
        if not journey_wav.with_name(journey_wav.name + ".import").is_file():
            fail(errors, f"Journey Act BGM Godot .import is missing: {journey_wav.relative_to(ROOT).as_posix()}.import")
    expected_sfx_prefixes = {
        "gravetide_slug_attack_light": 3,
        "gravetide_slug_attack": 2,
        "gravetide_slug_hurt": 4,
        "gravetide_slug_die": 2,
        "gravetide_slug_devour": 2,
        "gravetide_slug_devour_end": 2,
    }
    for prefix, expected_count in expected_sfx_prefixes.items():
        actual_count = len(list(gravetide_sfx.glob(f"{prefix}-*.wav")))
        if actual_count != expected_count:
            fail(
                errors,
                f"Gravetide SFX variant count for {prefix} is {actual_count}, "
                f"expected {expected_count}",
            )

    things_sfx_cs = SOURCE / "Audio" / "ThingsSfx.cs"
    if not things_sfx_cs.is_file():
        fail(errors, "ThingsSfx.cs centralized SFX catalog is missing")
    else:
        sfx_text = things_sfx_cs.read_text(encoding="utf-8")
        for res_path in sorted(set(re.findall(r'"(res://sfx/[^"]+)"', sfx_text))):
            rel = res_path.removeprefix("res://")
            if rel.endswith((".wav", ".mp3", ".ogg")):
                target = ROOT / rel
                if not target.is_file():
                    fail(errors, f"ThingsSfx references missing audio file: {res_path}")
                elif not Path(str(target) + ".import").is_file():
                    fail(errors, f"ThingsSfx audio file missing Godot .import sidecar: {res_path}")
            else:
                stem_path = ROOT / rel
                variants = sorted(stem_path.parent.glob(f"{stem_path.name}-*.wav"))
                if not variants:
                    fail(errors, f"ThingsSfx stem has no -NN.wav variants on disk: {res_path}")
                for var in variants:
                    if not Path(str(var) + ".import").is_file():
                        fail(errors, f"ThingsSfx variant missing .wav.import: {var.relative_to(ROOT).as_posix()}")

    # Wrapped backgrounds set ordering in _Ready. The Scale Beetle remake uses
    # NCombatBackground directly and declares its reviewed layer ordering here.
    scale_beetle_main = ROOT / "scenes/backgrounds/things_scale_beetle_boss_encounter/things_scale_beetle_boss_encounter_background.tscn"
    for path in sorted((ROOT / "scenes" / "backgrounds").rglob("*.tscn")):
        if path == scale_beetle_main:
            text = path.read_text(encoding="utf-8")
            if "res://src/Core/Nodes/Rooms/NCombatBackground.cs" not in text:
                fail(errors, "Scale Beetle remake must use the original background factory")
            for node, order in (("Layer_00", -2), ("Layer_01", -1), ("Foreground", 3)):
                block = re.search(r'\[node name="' + node + r'"[^\]]*\]([^\[]*)', text)
                if not block or not re.search(rf"^z_index\s*=\s*{order}\s*$", block[1], re.MULTILINE):
                    fail(errors, f"Scale Beetle {node} has an unexpected layer order")
            continue
        if path.name.endswith("_background.tscn") or "_fg_" in path.name:
            if re.search(r"^z_index\s*=", path.read_text(encoding="utf-8"), re.MULTILINE):
                fail(errors, f"{path.relative_to(ROOT)} overrides native background z-order")

    # Static layer-ownership guards: keep card/rest-site scenes and gameplay C# on
    # vanilla layer 0 without positive scene z_index, CanvasLayer subclasses, or
    # absolute non-negative ZIndex (which leaks over HoverTips, Map, Pause, Modals, F2).
    positive_scene_z_re = re.compile(r"^z_index\s*=\s*([1-9]\d*)\s*$", re.MULTILINE)
    for rel_scene_dir in ("scenes/cards", "scenes/vfx/ui/card", "scenes/rest_site"):
        scene_dir = ROOT / rel_scene_dir
        if not scene_dir.is_dir():
            continue
        for path in sorted(scene_dir.rglob("*.tscn")):
            text = path.read_text(encoding="utf-8")
            for match in positive_scene_z_re.finditer(text):
                line_no = text.count("\n", 0, match.start()) + 1
                fail(
                    errors,
                    f"{path.relative_to(ROOT).as_posix()}:{line_no} declares positive z_index = {match.group(1)}",
                )

    cs_strip_re = re.compile(
        r"'(?:\\.|[^'\\])*'|@\"(?:\"\"|[^\"])*\"|\"(?:\\.|[^\"\\])*\"|//[^\n]*|/\*.*?\*/",
        re.DOTALL,
    )
    canvas_layer_re = re.compile(r":\s*(?:Godot\.)?CanvasLayer\b(?!\.)")
    abs_z_re = re.compile(r"\bZAsRelative\s*=\s*false\b")
    nonneg_z_re = re.compile(r"\bZIndex\s*=\s*(?:0|[1-9]\d*)\b")
    for path in sorted(SOURCE.rglob("*.cs")):
        raw_text = path.read_text(encoding="utf-8")
        stripped_text = cs_strip_re.sub(lambda m: "\n" * m.group(0).count("\n"), raw_text)
        code_lines = stripped_text.splitlines()
        rel_cs = path.relative_to(ROOT).as_posix()
        for idx, line in enumerate(code_lines):
            if canvas_layer_re.search(line):
                fail(errors, f"{rel_cs}:{idx + 1} inherits from CanvasLayer (breaks vanilla layer 0 stacking)")
        if path.name == "NAsciiTheatreStage.cs":
            # Guards inLayeredCombat ? -2 : 20 strictly for standalone non-NGame preview.
            continue
        for idx, line in enumerate(code_lines):
            if not abs_z_re.search(line):
                continue
            lo = max(0, idx - 3)
            hi = min(len(code_lines), idx + 4)
            for j in range(lo, hi):
                if nonneg_z_re.search(code_lines[j]):
                    fail(
                        errors,
                        f"{rel_cs}:{idx + 1} pairs ZAsRelative = false with non-negative ZIndex at line {j + 1}",
                    )
                    break

    # Bestiary strips the _MOVE suffix before localization lookup. Verify every concrete
    # MoveState has an eng/zhs title under that normalized key and reject stale title keys.
    monster_loc_paths = [localization / lang / "monsters.json" for lang in ("eng", "zhs")]
    monster_locs = [json.loads(path.read_text(encoding="utf-8")) for path in monster_loc_paths]
    expected_move_keys: set[str] = set()
    for path in sorted((SOURCE / "Monsters").glob("*.cs")):
        text = path.read_text(encoding="utf-8")
        class_match = re.search(
            r"public sealed (?:partial )?class\s+(\w+)\s*:\s*(?:ThingsMonsterModel|ThingsSpineMonster|DepthsSnail|MycorrhizalTwin|GravetideSlugBase|ThingsHumanFaceTowerFace|MonsterModel)\b",
            text,
        )
        if not class_match:
            continue
        entry = re.sub(r"(?<!^)(?=[A-Z])", "_", class_match.group(1)).upper()
        string_constants = dict(
            re.findall(
                r'(?:public|private|protected|internal)\s+const\s+string\s+(\w+)\s*=\s*"([A-Z0-9_]+)"',
                text,
            )
        )
        state_machine_match = re.search(
            r"MonsterMoveStateMachine\s+GenerateMoveStateMachine\s*\(\s*\)\s*\{(?P<body>.*?)\n    \}",
            text,
            re.DOTALL,
        )
        sm_body = state_machine_match.group("body") if state_machine_match else text
        state_ids: set[str] = set()
        for literal, identifier in re.findall(r'new MoveState\(\s*(?:"([A-Z0-9_]+)"|(\w+))', sm_body):
            resolved = literal or string_constants.get(identifier)
            if resolved:
                state_ids.add(resolved)
        for literal in re.findall(r'"([A-Z][A-Z0-9_]*_MOVE)"', sm_body):
            if literal != "UNSET_MOVE":
                state_ids.add(literal)
        if 'REPLAY_{a}_{b}_MOVE' in sm_body:
            for a in range(4):
                for b in range(4):
                    state_ids.add(f"REPLAY_{a}_{b}_MOVE")
                    state_ids.add(f"REPLAY_SECOND_{a}_{b}_MOVE")
        for state_id in state_ids:
            move_id = state_id[:-5] if state_id.endswith("_MOVE") else state_id
            expected_move_keys.add(f"{entry}.moves.{move_id}.title")
    for key in sorted(expected_move_keys):
        for lang, table in zip(("eng", "zhs"), monster_locs, strict=True):
            if key not in table:
                fail(errors, f"{lang}/monsters.json missing bestiary move key {key}")
    custom_entries = {key.split(".moves.", 1)[0] for key in expected_move_keys}
    for lang, table in zip(("eng", "zhs"), monster_locs, strict=True):
        stale = {
            key
            for key in table
            if key.endswith(".title")
            and ".moves." in key
            and key.split(".moves.", 1)[0] in custom_entries
            and key not in expected_move_keys
        }
        if stale:
            fail(errors, f"{lang}/monsters.json has stale move title keys: {sorted(stale)}")

    catalog = SOURCE / "Hooks" / "MonsterContentPatches.cs"
    catalog_text = catalog.read_text(encoding="utf-8") if catalog.is_file() else ""
    for encounter_type in (
        "ThingsGravetideSlugBossEncounter",
        "ThingsOriginFogmogBossEncounter",
        "ThingsQuirkyHopperWeak",
        "ThingsScaleBeetleBossEncounter",
        "ThingsSoulRoesEncounter",
        "ThingsTheLegacyBossEncounter",
        "ThingsBowlbugProgenitorBossEncounter",
    ):
        if f"ModelDb.Encounter<{encounter_type}>()" not in catalog_text:
            fail(errors, f"Act encounter catalog is missing {encounter_type}")

    overgrowth_catalog = re.search(
        r"AddOvergrowthEncounters\(.*?\)\s*\{(?P<body>.*?)\n\s*\}",
        catalog_text,
        re.DOTALL,
    )
    underdocks_catalog = re.search(
        r"AddUnderdocksEncounters\(.*?\)\s*\{(?P<body>.*?)\n\s*\}",
        catalog_text,
        re.DOTALL,
    )
    hive_catalog = re.search(
        r"AddHiveEncounters\(.*?\)\s*\{(?P<body>.*?)\n\s*\}",
        catalog_text,
        re.DOTALL,
    )
    quirky_registration = "ModelDb.Encounter<ThingsQuirkyHopperWeak>()"
    if overgrowth_catalog and quirky_registration in overgrowth_catalog.group("body"):
        fail(errors, "Quirky Hopper is incorrectly registered in Act 1 Overgrowth")
    if underdocks_catalog and quirky_registration in underdocks_catalog.group("body"):
        fail(errors, "Quirky Hopper is incorrectly registered outside Act 2 Hive")
    if not hive_catalog or quirky_registration not in hive_catalog.group("body"):
        fail(errors, "Quirky Hopper is not registered in the Act 2 Hive encounter catalog")
    for boss_catalog_name in (
        "AddOvergrowthBosses",
        "AddUnderdocksBosses",
        "AddHiveBosses",
    ):
        boss_catalog = re.search(
            rf"{boss_catalog_name}\(.*?\)\s*\{{(?P<body>.*?)\n\s*\}}",
            catalog_text,
            re.DOTALL,
        )
        if boss_catalog and quirky_registration in boss_catalog.group("body"):
            fail(errors, f"Quirky Hopper is incorrectly registered in {boss_catalog_name}")
    require_snippets(
        "Encounters/ThingsQuirkyHopperWeak.cs",
        [
            "public override RoomType RoomType => RoomType.Monster;",
            "public override bool IsWeak => true;",
        ],
        "Act 2 weak hallway encounter classification",
    )

    gravetide_registration = "ModelDb.Encounter<ThingsGravetideSlugBossEncounter>()"
    if not underdocks_catalog or gravetide_registration not in underdocks_catalog.group("body"):
        fail(errors, "Gravetide Slug is not registered in the Underdocks encounter catalog")
    for wrong_catalog_name, wrong_catalog in (
        ("Overgrowth", overgrowth_catalog),
        ("Hive", hive_catalog),
    ):
        if wrong_catalog and gravetide_registration in wrong_catalog.group("body"):
            fail(errors, f"Gravetide Slug is incorrectly registered in {wrong_catalog_name}")
    underdocks_boss_catalog = re.search(
        r"AddUnderdocksBosses\(.*?\)\s*\{(?P<body>.*?)\n\s*\}",
        catalog_text,
        re.DOTALL,
    )
    if (
        not underdocks_boss_catalog
        or gravetide_registration not in underdocks_boss_catalog.group("body")
    ):
        fail(errors, "Gravetide Slug is not registered in the Underdocks boss pool")

    require_snippets(
        "Encounters/ThingsGravetideSlugBossEncounter.cs",
        [
            "public const int CorpseSlugSlotCount = 6;",
            "private static readonly int[] OpeningSlotIndices = [0, 5];",
            "GetVacantCorpseSlugSlots(ICombatState combatState)",
            "public override RoomType RoomType => RoomType.Boss;",
            "[BossSlot, .. Enumerable.Range(0, CorpseSlugSlotCount)",
            "ModelDb.Monster<ThingsGravetideSlug>()",
            "ModelDb.Monster<ThingsGravetideCorpseSlug>()",
            "ModelDb.Monster<ThingsGravetideSlugCorpse>()",
        ],
        "one-boss/six-slot/two-attendant Gravetide encounter contract",
    )
    require_snippets(
        "Monsters/ThingsGravetideCorpseSlug.cs",
        [
            "public override int MinInitialHp => 7;",
            "public override int MaxInitialHp => 12;",
            "PowerCmd.Apply<ThingsGravetideMinionPower>",
            "PowerCmd.Apply<RavenousPower>",
            "CreatureCmd.Add<ThingsGravetideSlugCorpse>",
            "CombatState, Creature.SlotName",
        ],
        "7-12-HP, same-slot corpse replacement contract",
    )
    require_snippets(
        "Hooks/GravetideRavenousPowerPatch.cs",
        [
            "[HarmonyPatch(typeof(RavenousPower), nameof(RavenousPower.AfterDeath))]",
            "__instance.Owner.Monster is not ThingsGravetideCorpseSlug",
            "GravetideSlugBase.DevourStartTrigger",
            "PowerCmd.Apply<StrengthPower>",
        ],
        "native Ravenous compatibility contract",
    )
    require_snippets(
        "Monsters/ThingsGravetideSlugCorpse.cs",
        [
            "public override int MinInitialHp => 6;",
            "public override int MaxInitialHp => 6;",
            "PowerCmd.Apply<ThingsGravetideMinionPower>",
            "public bool DelayDigestionUntilNextEnemyTurn",
            'new AnimState("die")',
        ],
        "native-scaled 6-base-HP final-death-pose corpse contract",
    )
    require_snippets(
        "Monsters/ThingsGravetideSlug.cs",
        [
            "decimal.Ceiling(Creature.MaxHp * 0.05m)",
            "PowerCmd.Apply<ThingsGravetideDigestionPower>",
            "ModelDb.Monster<ThingsGravetideCorpseSlug>().AssetPaths",
            "GoopAndCreateCorpseMove",
            "new DebuffIntent(), new SummonIntent()",
            "DelayDigestionUntilNextEnemyTurn = true;",
            "CreatureCmd.Add(corpse, CombatState, slotName: slot)",
            "CreatureCmd.Add<ThingsGravetideCorpseSlug>",
            "new MoveState(\n            \"GROW_MOVE\"",
            "new DefendIntent(), new BuffIntent()",
            "summon.FollowUpState = growth;",
            "growth.FollowUpState = whipSlap;",
            "PowerCmd.Apply<StrengthPower>",
            "CreatureCmd.GainBlock(Creature, 10m, ValueProp.Move, null)",
        ],
        "Gravetide digestion, corpse, summon, and Growth contract",
    )
    require_snippets(
        "Powers/ThingsGravetideDigestionPower.cs",
        [
            "public override PowerStackType StackType => PowerStackType.None;",
            "side != CombatSide.Enemy || Owner.IsDead",
            "creature.IsAlive && creature.Monster is ThingsGravetideSlugCorpse",
            "DelayDigestionUntilNextEnemyTurn",
            "foreach (Creature deferredCorpse in allCorpses)",
            "CorpseGatherDuration = 0.45f",
            "CorpseGatherOffset = new(-70f, 10f)",
            "GatherCorpseVisuals(corpses);",
            "await Cmd.CustomScaledWait(CorpseGatherDuration, CorpseGatherDuration);",
            '"global_position"',
            "bossNode.GlobalPosition + CorpseGatherOffset",
            "RemoveCreatureWithoutDeathOrEscape(corpse)",
            "DevourDownDuration = 0.5f",
            "DevourUpDuration = 0.5f",
            "await CreatureCmd.Heal(Owner, Amount);",
            "PowerCmd.Apply<StrengthPower>",
            "choiceContext, Owner, 1m, Owner, null",
        ],
        "stackless single-trigger clear-all/heal/Strength Digestion contract",
    )
    digestion_source = source_text("Powers/ThingsGravetideDigestionPower.cs")
    gather_call_index = digestion_source.index("GatherCorpseVisuals(corpses);")
    gather_wait_index = digestion_source.index(
        "await Cmd.CustomScaledWait(CorpseGatherDuration, CorpseGatherDuration);"
    )
    devour_start_index = digestion_source.index("GravetideSlugBase.DevourStartTrigger")
    if not gather_call_index < gather_wait_index < devour_start_index:
        fail(
            errors,
            "Digestion must gather corpse visuals before waiting, then start the devour animation",
        )
    if "corpse.SlotName =" in digestion_source:
        fail(errors, "Digestion corpse gather must not mutate encounter slot state")
    require_snippets(
        "Powers/ThingsGravetideMinionPower.cs",
        [
            "protected override bool IsVisibleInternal => false;",
            "public override bool OwnerIsSecondaryEnemy => true;",
            "public override bool ShouldOwnerDeathTriggerFatal() => false;",
        ],
        "non-blocking attendant/corpse combat-end contract",
    )
    require_snippets(
        "Platform/Sts2VersionSeam.cs",
        [
            "RemoveCreatureWithoutDeathOrEscape(Creature creature)",
            "creature.RemoveAllPowersInternalExcept();",
            "CombatManager.Instance.RemoveCreature(creature);",
            "combatState.RemoveCreature(creature);",
        ],
        "dual-version corpse consumption without death or escape hooks",
    )

    require_snippets(
        "Monsters/ThingsQuirkyHopper.cs",
        [
            "await quirk.ResolveEscape();",
            "await CreatureCmd.Escape(Creature);",
        ],
        "Quirky Hopper escape-loss contract",
    )
    require_snippets(
        "Powers/ThingsQuirkPower.cs",
        [
            "public void RecordTheft()",
            "history?.MarkLootStolen();",
            "public async Task ResolveEscape()",
            "history.MarkLootReturned();",
        ],
        "Quirky Hopper killed/escaped reward-header split",
    )

    # Dynamic summons must preload every possible model through the summoner AssetPaths.
    dynamic_preload_contracts = {
        "Monsters/ThingsGravetideSlug.cs": [
            "ModelDb.Monster<ThingsGravetideCorpseSlug>().AssetPaths",
            "ModelDb.Monster<ThingsGravetideSlugCorpse>().AssetPaths",
        ],
        "Monsters/ThingsOriginFogmog.cs": ["ModelDb.Monster<ThingsOriginEyeWithTeeth>().AssetPaths"],
        "Monsters/ThingsSoulRoes.cs": ["ModelDb.Monster<ThingsSoulRoe>().AssetPaths"],
        "Monsters/ThingsBowlbugProgenitor.cs": [
            f"ModelDb.Monster<{name}>().AssetPaths"
            for name in ("BowlbugEgg", "BowlbugNectar", "BowlbugRock", "BowlbugSilk")
        ],
    }
    for relative, snippets in dynamic_preload_contracts.items():
        text = source_text(relative)
        for snippet in snippets:
            if snippet not in text:
                fail(errors, f"{relative} does not preload dynamic summon asset: {snippet}")

    # Power hover tips request the unpacked big icon through PreloadManager.Cache.
    # Mod textures are not part of the vanilla common set, so each owning monster
    # must contribute every visible custom power icon to the combat-room asset set.
    power_icon_preload_contracts = {
        "Monsters/ThingsGravetideSlug.cs": [
            "ThingsGravetideDigestionPower", "RavenousPower", "StrengthPower"
        ],
        "Monsters/ThingsOriginFogmog.cs": [
            "ThingsOriginPower", "ThingsOriginGainEnergyPower", "IllusionPower", "MinionPower", "StrengthPower"
        ],
        "Monsters/ThingsSoulRoes.cs": ["ThingsSoulRoesPower", "IntangiblePower", "StrengthPower"],
        "Monsters/ThingsScaleBeetle.cs": ["ThingsScaleBeetlePower", "ThingsScaleUpPower", "ThingsScaleDownPower"],
        "Monsters/ThingsQuirkyHopper.cs": [
            "ThingsQuirkPower", "ThingsQuirkyFlutterPower", "EscapeArtistPower"
        ],
        "Monsters/ThingsTheLegacy.cs": [
            "ThingsLegacyBeatOfDeathPower", "ThingsDazedPower", "HardenedShellPower",
            "ArtifactPower", "StrengthPower"
        ],
        "Monsters/ThingsBowlbugProgenitor.cs": [
            "ThingsBowlbugProgenitorPower", "ThingsProtectTheMasterPower",
            "ThingsBowlbugSiphonPower", "ThingsBowlbugVigorPower", "ThingsBowlbugCarapacePower",
            "MinionPower", "WeakPower", "StrengthPower"
        ],
        "Monsters/ThingsHumanFaceTowerFace.cs": [
            "ThingsTowerPivotPower", "StrengthPower"
        ],
        "Monsters/ThingsHumanFaceTowerWrath.cs": ["ThingsWrathGlarePower"],
        "Monsters/ThingsHumanFaceTowerLament.cs": ["ThingsLamentSighPower", "ThingsLamentSorrowPower", "WeakPower"],
        "Monsters/ThingsHumanFaceTowerBastion.cs": ["ThingsBastionSealPower", "VulnerablePower"],
        "Monsters/ThingsHumanFaceTowerMockery.cs": ["ThingsMockeryEchoPower", "VulnerablePower"],
        "Monsters/ThingsAbyssalInkmaw.cs": [
            "ThingsAbyssalCoverPower", "ThingsAbyssalTideLockPower", "ThingsInkBlackoutPower",
            "VulnerablePower", "WeakPower", "FrailPower", "StrengthPower"
        ],
        "Monsters/ThingsCaveGodBody.cs": [
            "ThingsCaveGodAncientCorePower", "ThingsCaveGodMagmaSealPower", "StrengthPower"
        ],
        "Monsters/ThingsAbyssalCrushingTentacle.cs": ["MinionPower", "VulnerablePower", "ThingsInkBlackoutPower"],
        "Monsters/ThingsAbyssalInkTentacle.cs": ["MinionPower", "StrengthPower", "VulnerablePower", "ThingsInkBlackoutPower"],
        "Monsters/ThingsAbyssalSmallTentacleBase.cs": ["MinionPower"],
        "Monsters/ThingsAbyssalSpikeTentacle.cs": ["ThingsInkBlackoutPower"],
        "Monsters/ThingsAbyssalGlandTentacle.cs": ["StrengthPower"],
    }
    for relative, power_types in power_icon_preload_contracts.items():
        text = source_text(relative)
        for power_type in power_types:
            snippet = f"ModelDb.Power<{power_type}>().ResolvedBigIconPath"
            if snippet not in text:
                fail(errors, f"{relative} does not preload visible custom power icon: {power_type}")

    require_snippets(
        "Monsters/ThingsQuirkyHopper.cs",
        [
            'SceneHelper.GetScenePath("creature_visuals/quirky_hopper")',
            "AscensionLevel.ToughEnemies, 82, 76",
            "AscensionLevel.DeadlyEnemies, 19, 17",
            "AscensionLevel.DeadlyEnemies, 23, 21",
            "AscensionLevel.DeadlyEnemies, 17, 15",
            "new CardDebuffIntent()",
            "card.Type == CardType.Curse",
            'entry.StartsWith("STRIKE_", StringComparison.Ordinal)',
            'entry.StartsWith("DEFEND_", StringComparison.Ordinal)',
            "card.Rarity == CardRarity.Common",
            "card.Rarity == CardRarity.Uncommon",
            "card.Rarity == CardRarity.Rare",
            "RunRng.CombatCardGeneration.NextItem",
            "RunRng.CombatPotionGeneration.NextItem",
            "player.DiscardPotionInternal(potion);",
            "loot.Card?.DeckVersion,",
            "loot.Potion);",
            "potionState.RecordTheft();",
            "cardState.RecordTheft();",
            "Creature.GetPowerInstances<ThingsQuirkPower>().ToList()",
            "await quirk.ResolveEscape();",
            "await CreatureCmd.Escape(Creature);",
        ],
        "Quirky Hopper priority theft/kill-return contract",
    )
    quirky_hopper_text = source_text("Monsters/ThingsQuirkyHopper.cs")
    if not re.search(
        r"PowerCmd\.Apply<ThingsQuirkyFlutterPower>\(\s*"
        r"new ThrowingPlayerChoiceContext\(\),\s*Creature,\s*3m,",
        quirky_hopper_text,
    ):
        fail(errors, "Quirky Hopper Flutter must apply exactly three base stacks")
    theft_priority_markers = (
        "card => card.Type == CardType.Curse",
        "IsStarterStrikeOrDefend,",
        "card => card.Rarity == CardRarity.Common",
        "card => card.Rarity == CardRarity.Uncommon",
        "card => card.Rarity == CardRarity.Rare",
    )
    theft_priority_positions = [quirky_hopper_text.index(marker) for marker in theft_priority_markers]
    if theft_priority_positions != sorted(theft_priority_positions):
        fail(
            errors,
            "Quirky Hopper theft tiers must be Curse, starter Strike/Defend, Common, Uncommon, Rare",
        )
    for forbidden in ("MarkLootStolen", "MarkLootReturned", "QuirkTint", ".Modulate"):
        if forbidden in quirky_hopper_text:
            fail(errors, f"Quirky Hopper still contains obsolete loot/tint behavior: {forbidden}")
    if quirky_hopper_text.index("await quirk.ResolveEscape();") > quirky_hopper_text.index(
        "await CreatureCmd.Escape(Creature);"
    ):
        fail(errors, "Quirky Hopper commits stolen loot after it has already escaped")
    if quirky_hopper_text.index("ConfigurePotionState(") > quirky_hopper_text.index(
        "ConfigureCardState("
    ):
        fail(errors, "Quirky Hopper applies visible loot state before hidden potion state")

    require_snippets(
        "Powers/ThingsQuirkPower.cs",
        [
            "private const int PotionStateFlag = 1 << 29;",
            "private const int PlayerRadix = 64;",
            "public bool IsPotionState => Amount >= PotionStateFlag;",
            "protected override bool IsVisibleInternal",
            "PotionModel? potion = _stolenPotion",
            "public int ConfigureCardState(Player player, CardModel? deckCard, PotionModel? potion)",
            "if (!IsMutable || _resolved)",
            "? RestoreStolenPotion()",
            ": ResolveStolenDeckCard()?.Pile?.Type == PileType.Deck;",
            "await CardPileCmd.RemoveFromDeck(stolenCard, showPreview: false);",
            "player.AddPotionInternal(potion, state.PotionSlotIndex)",
            "room.AddExtraReward(player, new PotionReward(potion, player));",
            "if (!IsPotionState || _stolenPotion != null)",
            "return _stolenPotion;",
        ],
        "Quirk Power synchronized card/potion resolution contract",
    )
    quirk_power_text = source_text("Powers/ThingsQuirkPower.cs")
    for forbidden in (
        "PileType.Hand",
        "CombatState.CloneCard",
        "TryModifyRewardsLate",
        "PotionFactory",
        "MarkLootReturned(history.StolenLoot)",
        "ReturnStolenItem",
        "MarkEscapeOutcome",
    ):
        if forbidden in quirk_power_text:
            fail(errors, f"Quirk Power still contains obsolete return/reward behavior: {forbidden}")

    require_snippets(
        "Modifiers/ThingsQuirkyHopperRewardPolicy.cs",
        [
            "class ThingsQuirkyHopperRewardPolicy : ThingsModifierModel",
            "public override bool TryModifyRewardsLate(",
            "combatRoom.ExtraRewards.TryGetValue(",
            "List<PotionReward> returnedPotionRewards",
            "if (returnedPotionRewards.Count == 0)",
            "ReferenceEquals(returned, reward)",
            "rewards.Remove(reward)",
        ],
        "Quirky Hopper exact-potion reward policy",
    )
    require_snippets(
        "STS2_ThingsInit.cs",
        [
            "ModHelper.SubscribeForRunStateHooks(",
            '"Adnermo.STS2_Things.QuirkyHopperRewardPolicy"',
            "ModelDb.Modifier<ThingsQuirkyHopperRewardPolicy>()",
        ],
        "Quirky Hopper exact-return reward policy subscription",
    )
    init_text = source_text("STS2_ThingsInit.cs")
    if "ModelDb.Power<ThingsQuirkPower>()" in init_text:
        fail(errors, "canonical ThingsQuirkPower is still registered as a global run hook")
    quirk_localization_contracts = {
        "eng": (r"cards|deck", r"potions|potion belt", "hand", r"death|killed", "escapes"),
        "zhs": (r"卡牌|牌库", r"药水|药水栏", "手牌", "击杀", "逃跑"),
    }
    for lang, (
        card_destination,
        potion_destination,
        forbidden_destination,
        killed_outcome,
        escaped_outcome,
    ) in quirk_localization_contracts.items():
        table = json.loads((localization / lang / "powers.json").read_text(encoding="utf-8"))
        for key in ("THINGS_QUIRK_POWER.description", "THINGS_QUIRK_POWER.smartDescription"):
            value = table.get(key, "")
            # The accepted concise copy names both item types and outcomes;
            # exact destinations are verified by the native return-policy probe.
            if not re.search(card_destination, value) or not re.search(potion_destination, value):
                fail(errors, f"{lang}/{key} does not describe both stolen item types")
            if not re.search(killed_outcome, value) or escaped_outcome not in value:
                fail(errors, f"{lang}/{key} does not distinguish kill-return from escape-loss")
            if forbidden_destination in value:
                fail(errors, f"{lang}/{key} still returns the stolen card to the hand")
    card_state_max = ((3 * 8193 + 8192) * 8193) + 8192 + 1
    potion_state_max = 500_000_000 + ((3 * 33 + 32) * 8193) + 8192 + 1
    if card_state_max >= 500_000_000:
        fail(errors, "Quirk card-state encoding overlaps the hidden potion-state range")
    if potion_state_max > 999_999_999:
        fail(errors, "Quirk potion-state encoding exceeds PowerModel.Amount's clamp")

    require_snippets(
        "Powers/ThingsQuirkyFlutterPower.cs",
        [
            "public sealed class ThingsQuirkyFlutterPower : ThingsPowerModel",
            "protected override decimal OnModifyDamageMultiplicative(",
            "await PowerCmd.Decrement(this);",
            "await CreatureCmd.Stun(Owner, StunnedMove, nextState);",
            "hopper.IsHovering = false;",
        ],
        "dual-version native Flutter behavior contract",
    )

    # Stateful monster-chain regressions. These assertions intentionally pin the
    # V110 lifecycle details that previously produced lost summons or skipped phases.
    require_snippets(
        "Powers/ThingsSoulRoesPower.cs",
        [
            "i < ThingsSoulRoesEncounter.SoulRoeSlotCount && spawned < spawnCount",
            "c.IsAlive && c.SlotName == slotName",
            "soulRoe.StartMovePhase = spawned % 3",
            "spawned++;",
            "TaskHelper.RunSafely(RevealAfterDeathAnimation",
        ],
        "eight-slot/alive-only Soul Roes death-wave contract",
    )
    require_snippets(
        "Powers/ThingsOriginPower.cs",
        [
            "target != Owner || Owner.CurrentHp > Amount",
            "result.UnblockedDamage <= 0",
            "origin.NextMove.StateId == ThingsOriginFogmog.IllusionMoveId",
            "origin.PerformInterruptedOpeningIllusionMove",
            "CreatureCmd.Stun(Owner, phaseSummon, ThingsOriginFogmog.SwipeMoveId)",
            "origin.NextMove.StateId != MonsterModel.stunnedMoveId",
            "origin.NextMove.FollowUpStateId != ThingsOriginFogmog.SwipeMoveId",
        ],
        "current-HP/interrupted-opening Origin phase threshold contract",
    )
    origin_transition = (
        source_text("Hooks/OriginFogmogStunTransitionPatch.cs")
        if (SOURCE / "Hooks" / "OriginFogmogStunTransitionPatch.cs").is_file()
        else source_text("Monsters/ThingsOriginEyeWithTeeth.cs")
    )
    if not re.search(
        r"__instance is ThingsOriginFogmog\s*"
        r"&& state\.StateId == MonsterModel\.stunnedMoveId\s*"
        r"&& state\.FollowUpStateId == ThingsOriginFogmog\.SwipeMoveId\)\s*"
        r"(?:\{\s*)?forceTransition = true;",
        origin_transition,
    ):
        fail(errors, "Origin Fogmog forced phase-two stun transition contract is missing")
    require_snippets(
        "Monsters/ThingsOriginFogmog.cs",
        [
            "return SummonIllusions(2);",
            "combatState.Enemies.All(c => c.SlotName != s)",
        ],
        "interrupted-opening double summon and revive-reserved slot contract",
    )
    require_snippets(
        "Encounters/ThingsOriginFogmogBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/origin_fogmog/origin_fogmog_boss_theme.wav")',
            '"res://music/origin_fogmog/origin_fogmog_boss_theme.wav"',
        ],
        "Origin Fogmog dedicated Boss BGM contract",
    )
    require_snippets(
        "Encounters/ThingsScaleBeetleBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/scale_beetle/scale_beetle_boss_theme.wav")',
            '"res://music/scale_beetle/scale_beetle_boss_theme.wav"',
        ],
        "Scale Beetle dedicated Boss BGM contract",
    )
    require_snippets(
        "Encounters/ThingsCaveGodBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/cave_god/cave_god_boss_theme.wav")',
            '"res://music/cave_god/cave_god_boss_theme.wav"',
        ],
        "Cave God dedicated Boss BGM contract",
    )
    require_snippets(
        "Encounters/ThingsBowlbugProgenitorBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav")',
            '"res://music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav"',
        ],
        "Bowlbug Progenitor dedicated Boss BGM contract",
    )
    require_snippets(
        "Encounters/ThingsAbyssalInkmawBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav")',
            '"res://music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav"',
        ],
        "Abyssal Inkmaw dedicated Boss BGM contract",
    )
    require_snippets(
        "Encounters/ThingsSunAndMoonBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/sun_and_moon/sun_and_moon_boss_theme.wav")',
        ],
        "Sun & Moon dedicated adaptive Boss BGM contract",
    )
    require_snippets(
        "Audio/SunAndMoonBossMusicController.cs",
        [
            'public const string BusName = "ThingsSunAndMoonBgm";',
            'public const string ProgressParameter = "sun_and_moon_progress";',
            'res://music/sun_and_moon/sun_and_moon_boss_theme.wav',
            'res://music/sun_and_moon/sun_and_moon_dawn_hold.wav',
            'res://music/sun_and_moon/sun_and_moon_sunrise_transit.wav',
            'res://music/sun_and_moon/sun_and_moon_sun_loop.wav',
            'res://music/sun_and_moon/sun_and_moon_syzygy_hold.wav',
            'res://music/sun_and_moon/sun_and_moon_eclipse_loop.wav',
            'res://music/sun_and_moon/sun_and_moon_defeat_stinger.wav',
        ],
        "Sun & Moon 7-stem adaptive Boss BGM controller contract",
    )
    require_snippets(
        "Encounters/ThingsImaginationBeastBossEncounter.cs",
        [
            'ConfiguredBgm("res://music/imagination_beast/imagination_beast_boss_theme.wav")',
        ],
        "Imagination Beast dedicated 8-form adaptive Boss BGM contract",
    )
    require_snippets(
        "Audio/ImaginationBeastBossMusicController.cs",
        [
            'public const string BusName = "ThingsImaginationBgm";',
            'public const string ProgressParameter = "imagination_beast_progress";',
            'res://music/imagination_beast/imagination_beast_boss_theme.wav',
            'res://music/imagination_beast/imagination_beast_collage.wav',
            'res://music/imagination_beast/imagination_beast_picasso.wav',
            'res://music/imagination_beast/imagination_beast_inkwash.wav',
            'res://music/imagination_beast/imagination_beast_aero.wav',
            'res://music/imagination_beast/imagination_beast_maximalist.wav',
            'res://music/imagination_beast/imagination_beast_ascii.wav',
            'res://music/imagination_beast/imagination_beast_realism.wav',
            'res://music/imagination_beast/imagination_beast_defeat_stinger.wav',
        ],
        "Imagination Beast 8-form phase-locked Boss BGM controller contract",
    )
    require_snippets(
        "Audio/JourneyActMusicController.cs",
        [
            'public const string BusName = "ThingsJourneyBgm";',
            'res://music/journey/journey_corridor_intro.wav',
            'res://music/journey/journey_train_combat.wav',
            'res://music/journey/journey_train_explore.wav',
            'res://music/journey/journey_train_unknown.wav',
            'res://music/journey/journey_corridor_combat.wav',
            'res://music/journey/journey_corridor_explore.wav',
            'res://music/journey/journey_corridor_unknown.wav',
        ],
        "Journey dual-route Act BGM controller contract",
    )
    require_snippets(
        "Monsters/ThingsSoulRoes.cs",
        ["CombatState.Enemies.Any(c => c.IsAlive && c.SlotName == slotName)"],
        "alive-only Soul Roe summon-slot contract",
    )
    require_snippets(
        "Monsters/ThingsBowlbugProgenitor.cs",
        ["enemy => !enemy.IsAlive || enemy.SlotName != candidate"],
        "alive-only Bowlbug summon-slot contract",
    )

    # V110 MultiplayerScalingModel scales enemy ValueProp.Move block. Supplying an
    # already player-count-scaled amount would multiply it a second time, while
    # ValueProp.Unpowered would skip the native 3/4-player act scaling entirely.
    for relative in (
        "Monsters/ThingsOriginFogmog.cs",
        "Monsters/ThingsBowlbugProgenitor.cs",
        "Monsters/ThingsScaleBeetle.cs",
    ):
        text = source_text(relative)
        if re.search(
            r"GainBlock\([^;\n]*(?:Players\.Count|PlayerCount)[^;\n]*ValueProp\.Move",
            text,
        ):
            fail(errors, f"{relative} pre-scales native enemy move block by player count")
    require_snippets(
        "Monsters/ThingsBowlbugProgenitor.cs",
        [
            "GainBlock(Creature, 20, ValueProp.Move",
            "GainBlock(Creature, 16, ValueProp.Move",
        ],
        "native multiplayer enemy-block scaling contract",
    )
    require_snippets(
        "Monsters/ThingsScaleBeetle.cs",
        ["GainBlock(Creature, MoltBlock, ValueProp.Move"],
        "native multiplayer Scale Beetle move-block scaling contract",
    )
    require_snippets(
        "Monsters/ThingsTheLegacy.cs",
        ["var target = Creature.MaxHp / divisor;"],
        "integer Hardened Shell divisor contract",
    )

    # Sprite2D creature scenes do not create a CreatureAnimator, so vanilla never
    # reaches SfxCmd.PlayDeath. Keep the narrow mod-only fallback and verified V110
    # event reuse explicit; invented event names fail silently at runtime.
    require_snippets(
        "Audio/SfxHooks.cs",
        [
            "monster.GetType().Assembly == typeof(SfxHooks).Assembly",
            "!monster.HasDeathSfx || __instance.HasSpineAnimation",
            "SfxCmd.PlayDeath(monster);",
            "private const float OriginFogmogHurtChance = 0.35f;",
            "NativeSfxPlayer.RollChance(OriginFogmogHurtChance)",
        ],
        "no-Spine death lifecycle and probabilistic Origin Fogmog hurt-SFX contract",
    )
    require_snippets(
        "Audio/NativeSfxPlayer.cs",
        [
            "public static bool RollChance(float chance)",
            "if (!float.IsFinite(chance) || chance <= 0f) return false;",
            "if (chance >= 1f) return true;",
            "_variantRng.Randf() < chance",
        ],
        "presentation-only audio probability contract",
    )
    require_snippets(
        "Audio/CustomMusicHooks.cs",
        [
            "StartAfterCombatSetup = true;",
            "nameof(NRunMusicController.UpdateTrack)",
            "!CustomMusicPlayPatch.IsPendingForActiveCombat()",
            'NativeSfxPlayer.PlayMusic(pendingTrack!, "Master", volumeDb);',
        ],
        "Mod WAV post-combat-setup music routing contract",
    )
    if not re.search(
        r'if \(entry == "origin_fogmog" && '
        r'!NativeSfxPlayer\.RollChance\(OriginFogmogHurtChance\)\)\s*'
        r'return true;',
        source_text("Audio/SfxHooks.cs"),
    ):
        fail(errors, "Origin Fogmog hurt-SFX miss must fall back to its native material impact")

    verified_death_sfx = {
        "Monsters/ThingsOriginFogmog.cs": "origin_fogmog/origin_fogmog_die",
        "Monsters/ThingsSoulRoe.cs": "soul_fysh/soul_fysh_die",
        "Monsters/ThingsSoulRoes.cs": "soul_fysh/soul_fysh_die",
        "Monsters/ThingsTheLegacy.cs": "vantom/vantom_die",
        "Monsters/ThingsScaleBeetle.cs": "shrinker_beetle/shrinker_beetle_die",
        "Monsters/ThingsBowlbugProgenitor.cs": "egg_layer/egg_layer_die",
    }
    for relative, event_suffix in verified_death_sfx.items():
        text = source_text(relative)
        if not re.search(
            r"public override string DeathSfx\s*=>\s*"
            + re.escape(f'"event:/sfx/enemy/enemy_attacks/{event_suffix}"'),
            text,
        ):
            fail(errors, f"{relative} lacks its verified explicit V110 DeathSfx event")
    for invalid_event in ("kaiser_crab/kaiser_crab_die", "soul_fysh/soul_fysh_summon"):
        for path in sorted((SOURCE / "Monsters").glob("*.cs")):
            if invalid_event in path.read_text(encoding="utf-8"):
                fail(errors, f"{path.relative_to(ROOT)} references nonexistent V110 event {invalid_event}")

    require_snippets(
        "Monsters/ThingsBowlbugProgenitor.cs",
        [
            "egg_layer/egg_layer_attack",
            "egg_layer/egg_layer_lay",
            "egg_layer/egg_layer_die",
        ],
        "Bowlbug Progenitor insect egg-layer sound palette",
    )
    require_snippets(
        "Monsters/ThingsScaleBeetle.cs",
        [
            "shrinker_beetle/shrinker_beetle_attack",
            "shrinker_beetle/shrinker_beetle_cast",
            "shrinker_beetle/shrinker_beetle_die",
        ],
        "Scale Beetle vanilla beetle sound palette",
    )
    if "soul_fysh/" in source_text("Monsters/ThingsBowlbugProgenitor.cs"):
        fail(errors, "Bowlbug Progenitor still reuses the spectral Soul Fysh sound palette")
    if "kaiser_crab/" in source_text("Monsters/ThingsScaleBeetle.cs"):
        fail(errors, "Scale Beetle still reuses the oversized Kaiser Crab sound palette")

    verified_damage_sfx = {
        "Monsters/ThingsOriginFogmog.cs": "Plant",
        "Monsters/ThingsOriginEyeWithTeeth.cs": "Magic",
        "Monsters/ThingsSoulRoe.cs": "Magic",
        "Monsters/ThingsSoulRoes.cs": "Magic",
        "Monsters/ThingsTheLegacy.cs": "Magic",
        "Monsters/ThingsScaleBeetle.cs": "Insect",
        "Monsters/ThingsBowlbugProgenitor.cs": "Insect",
    }
    for relative, damage_type in verified_damage_sfx.items():
        if not re.search(
            r"public override DamageSfxType TakeDamageSfxType\s*=>\s*"
            + re.escape(f"DamageSfxType.{damage_type}"),
            source_text(relative),
        ):
            fail(errors, f"{relative} lacks its style-matched {damage_type} impact sound")

    eng_files = {path.name: path for path in (localization / "eng").glob("*.json")}
    zhs_files = {path.name: path for path in (localization / "zhs").glob("*.json")}
    if eng_files.keys() != zhs_files.keys():
        fail(errors, "eng/zhs localization table sets differ")
    for name in sorted(eng_files.keys() & zhs_files.keys()):
        eng = json.loads(eng_files[name].read_text(encoding="utf-8"))
        zhs = json.loads(zhs_files[name].read_text(encoding="utf-8"))
        if eng.keys() != zhs.keys():
            fail(errors, f"eng/zhs keys differ in {name}")
        for lang, table in (("eng", eng), ("zhs", zhs)):
            placeholders = sorted(
                key
                for key, value in table.items()
                if isinstance(value, str)
                and (re.fullmatch(r"\?+", value.strip()) or "TODO" in value.upper())
            )
            if placeholders:
                fail(errors, f"{lang}/{name} has placeholder values: {placeholders}")

    required_assets = [
        ROOT / "images/events/things_cutting_it_close.png",
        ROOT / "images/enchantments/things_split.png",
        ROOT / "images/map/scale_beetle_boss_icon.png",
        ROOT / "images/map/scale_beetle_boss_icon_outline.png",
        ROOT / "images/atlases/relic_atlas.sprites/things_almond_water.tres",
        ROOT / "images/atlases/power_atlas.sprites/things_quirk_power.tres",
        ROOT / "images/atlases/power_atlas.sprites/things_quirky_flutter_power.tres",
        ROOT / "images/powers/things_quirk_power.png",
        ROOT / "images/powers/things_quirk_power_packed.png",
        ROOT / "images/powers/things_quirky_flutter_power.png",
        ROOT / "images/powers/things_quirky_flutter_power_packed.png",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.atlas",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.png",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirky_hopper_bow.png",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.skel",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.spatlas",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.spskel",
        ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirky_hopper_skel_data.tres",
        ROOT / "scenes/creature_visuals/quirky_hopper.tscn",
        ROOT / "scripts/build_quirky_hopper_texture.py",
        ROOT / "source_assets/monsters/quirky_hopper_bow/bow_transparent_full.png",
        ROOT / "source_assets/monsters/quirky_hopper_bow/thievinghopper_source.png",
        ROOT / "STS2_Things/Visuals/NQuirkyHopperVisuals.cs",
        ROOT / "STS2_Things/Visuals/NThingsStaticCreatureVisuals.cs",
        ROOT / "STS2_Things/Visuals/NThingsCombatBackground.cs",
    ]
    for path in required_assets:
        if not path.is_file():
            fail(errors, f"required asset missing: {path.relative_to(ROOT)}")

    cutting_event_art = ROOT / "images" / "events" / "things_cutting_it_close.png"
    if cutting_event_art.is_file():
        with Image.open(cutting_event_art) as image:
            image.load()
            if image.mode != "RGBA" or image.size != (3440, 1616):
                fail(
                    errors,
                    f"{cutting_event_art.relative_to(ROOT)} must be RGBA (3440, 1616), "
                    f"got {image.mode} {image.size}",
                )
            elif image.getchannel("A").getextrema() != (255, 255):
                fail(errors, "Cutting It Close event art must be fully opaque RGBA")

    split_icon = ROOT / "images" / "enchantments" / "things_split.png"
    if split_icon.is_file():
        with Image.open(split_icon) as image:
            image.load()
            if image.mode != "RGBA" or image.size != (64, 64):
                fail(
                    errors,
                    f"{split_icon.relative_to(ROOT)} must be RGBA (64, 64), "
                    f"got {image.mode} {image.size}",
                )
            elif image.getchannel("A").getextrema() == (255, 255):
                fail(errors, "Things Split enchantment icon must retain transparent padding")
            elif image.getchannel("A").getbbox() is None:
                fail(errors, "Things Split enchantment icon is fully transparent")

    power_icon_sizes = {
        "things_quirk_power.png": (256, 256),
        "things_quirk_power_packed.png": (64, 64),
        "things_quirky_flutter_power.png": (256, 256),
        "things_quirky_flutter_power_packed.png": (64, 64),
    }
    for name, expected_size in power_icon_sizes.items():
        path = ROOT / "images" / "powers" / name
        if not path.is_file():
            continue
        with Image.open(path) as image:
            if image.mode != "RGBA" or image.size != expected_size:
                fail(
                    errors,
                    f"{path.relative_to(ROOT)} must be RGBA {expected_size}, "
                    f"got {image.mode} {image.size}",
                )
            if image.getbbox() is None:
                fail(errors, f"{path.relative_to(ROOT)} is fully transparent")

    quirky_texture = ROOT / "STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.png"
    if quirky_texture.is_file():
        with Image.open(quirky_texture) as image:
            rgba = image.convert("RGBA")
            if rgba.size != (1269, 269):
                fail(errors, f"Quirky Hopper atlas must be 1269x269, got {rgba.size}")

            color_regions = {
                "blue bod 1": ((931, 54, 1055, 112), "blue"),
                "orange bod 2": ((1205, 47, 1244, 79), "orange"),
                "blue bod 3": ((1216, 81, 1261, 119), "blue"),
                "orange bod 4": ((1211, 184, 1259, 223), "orange"),
            }
            for label, (box, expected_family) in color_regions.items():
                opaque = [
                    pixel
                    for pixel in rgba.crop(box).get_flattened_data()
                    if pixel[3] >= 128
                ]
                if not opaque:
                    fail(errors, f"Quirky Hopper {label} region is empty")
                    continue
                mean_red = sum(pixel[0] for pixel in opaque) / len(opaque)
                mean_green = sum(pixel[1] for pixel in opaque) / len(opaque)
                mean_blue = sum(pixel[2] for pixel in opaque) / len(opaque)
                if expected_family == "blue" and not (
                    mean_blue > mean_red * 1.45 and mean_blue > mean_green * 1.15
                ):
                    fail(errors, f"Quirky Hopper {label} is not distinctly blue")
                if expected_family == "orange" and not (
                    mean_red > mean_blue * 1.65 and mean_red > mean_green * 1.15
                ):
                    fail(errors, f"Quirky Hopper {label} is not distinctly orange")

            native_texture_path = (
                ROOT
                / "source_assets/monsters/quirky_hopper_bow/thievinghopper_source.png"
            )
            if native_texture_path.is_file():
                native_digest = hashlib.sha256(native_texture_path.read_bytes()).hexdigest()
                if native_digest != (
                    "af9800cc5b70ea7f6efa8f0fa346169ce03d62d4a1ff0c7748128e3df9b07636"
                ):
                    fail(errors, "Quirky Hopper native texture source hash changed")
                with Image.open(native_texture_path) as native_texture_source:
                    native_head = native_texture_source.convert("RGBA").crop(
                        (1071, 2, 1132, 84)
                    )
                if rgba.crop((1071, 2, 1132, 84)).tobytes() != native_head.tobytes():
                    fail(errors, "Quirky Hopper atlas still paints the bow over its face")

    quirky_bow = (
        ROOT
        / "STS2_Things/animations/monsters/quirky_hopper/quirky_hopper_bow.png"
    )
    if quirky_bow.is_file():
        with Image.open(quirky_bow) as image:
            bow = image.convert("RGBA")
            if bow.size != (141, 91):
                fail(errors, f"Quirky Hopper rear bow must be 141x91, got {bow.size}")
            pink_pixels = sum(
                1
                for red, green, blue, alpha in bow.get_flattened_data()
                if alpha >= 128
                and red >= 160
                and red > green * 1.6
                and blue > green * 1.1
            )
            if pink_pixels < 5_000:
                fail(errors, "Quirky Hopper rear bow lacks a visible pink silhouette")

    quirky_scene_text = (ROOT / "scenes/creature_visuals/quirky_hopper.tscn").read_text(
        encoding="utf-8"
    )
    for snippet in (
        'path="res://STS2_Things/animations/monsters/quirky_hopper/quirky_hopper_bow.png"',
        '[node name="BowBoneNode" type="SpineBoneNode" parent="Visuals"]',
        'bone_name = "head"',
        'show_behind_parent = true',
        '[node name="Bow" type="Sprite2D" parent="Visuals/BowBoneNode"]',
        'position = Vector2(-45, 90)',
    ):
        if snippet not in quirky_scene_text:
            fail(errors, f"Quirky Hopper rear-bow scene contract missing {snippet!r}")

    quirky_asset_root = ROOT / "STS2_Things/animations/monsters/quirky_hopper"
    quirky_atlas = quirky_asset_root / "quirkyhopper.atlas"
    quirky_spatlas = quirky_asset_root / "quirkyhopper.spatlas"
    if quirky_atlas.is_file() and quirky_spatlas.is_file():
        imported_atlas = json.loads(quirky_spatlas.read_text(encoding="utf-8"))
        if imported_atlas.get("atlas_data") != quirky_atlas.read_text(encoding="utf-8"):
            fail(errors, "Quirky Hopper .spatlas payload differs from its source atlas")
        if imported_atlas.get("source_path") != (
            "res://STS2_Things/animations/monsters/quirky_hopper/quirkyhopper.atlas"
        ):
            fail(errors, "Quirky Hopper .spatlas source_path is incorrect")
    quirky_skel = quirky_asset_root / "quirkyhopper.skel"
    quirky_spskel = quirky_asset_root / "quirkyhopper.spskel"
    if quirky_skel.is_file() and quirky_spskel.is_file():
        if quirky_skel.read_bytes() != quirky_spskel.read_bytes():
            fail(errors, "Quirky Hopper imported skeleton differs from its source skeleton")
    native_flutter_sha256 = "06335e7ae5f46500c6d6f5e4fa9ba8136b7d0cb0e263af22dee8f8a0a54265eb"
    flutter_alias = ROOT / "images" / "powers" / "things_quirky_flutter_power.png"
    if flutter_alias.is_file() and hashlib.sha256(flutter_alias.read_bytes()).hexdigest() != native_flutter_sha256:
        fail(errors, "Quirky Flutter big icon is not the byte-exact native Flutter icon")

    for icon_name in ("origin_fogmog", "scale_beetle", "the_legacy", "bowlbug_progenitor", "human_face_tower", "abyssal_inkmaw"):
        icon = ROOT / "images" / "map" / f"{icon_name}_boss_icon.png"
        outline = ROOT / "images" / "map" / f"{icon_name}_boss_icon_outline.png"
        if icon.is_file() and outline.is_file():
            if hashlib.sha256(icon.read_bytes()).digest() == hashlib.sha256(outline.read_bytes()).digest():
                fail(errors, f"{outline.relative_to(ROOT)} duplicates the icon and cannot render an outline")

    # Godot 4.5.1 threaded ResourceLoader race/deadlock guard:
    # 1) Multiple creature_visuals scenes sharing one SpineSkeletonDataResource .tres cause
    #    WorkerThreadPool::wait_for_task_completion Invalid Task ID / native crashes / black-screen hangs
    #    when AssetLoadingSession preloads an encounter concurrently. Use one shared .tscn + MonsterModel.SetupSkins.
    spine_res_re = re.compile(
        r'\[ext_resource\s+type="SpineSkeletonDataResource"\s+(?:uid="[^"]+"\s+)?path="([^"]+)"'
    )
    packed_res_re = re.compile(
        r'\[ext_resource\s+type="PackedScene"\s+(?:uid="[^"]+"\s+)?path="([^"]+)"'
    )
    creature_spine_owners: dict[str, list[str]] = {}
    for scene_path in sorted((ROOT / "scenes" / "creature_visuals").glob("*.tscn")):
        scene_text = scene_path.read_text(encoding="utf-8", errors="replace")
        for res_path in spine_res_re.findall(scene_text):
            creature_spine_owners.setdefault(res_path, []).append(scene_path.name)
    for res_path, owners in sorted(creature_spine_owners.items()):
        if len(owners) > 1:
            fail(
                errors,
                f"multiple creature_visuals scenes share SpineSkeletonDataResource {res_path} "
                f"({', '.join(owners)}); consolidate to one scene + MonsterModel.SetupSkins to prevent Godot threaded loader deadlocks",
            )

    # 2) *_background.tscn must never embed its own layers/*.tscn via ext_resource or NBgLayerDebug;
    #    BackgroundAssets preloads background.tscn and layers/*.tscn concurrently, causing a permanent threaded loader deadlock.
    for bg_scene in sorted((ROOT / "scenes" / "backgrounds").rglob("*_background.tscn")):
        bg_text = bg_scene.read_text(encoding="utf-8", errors="replace")
        if "NBgLayerDebug" in bg_text:
            fail(errors, f"{bg_scene.relative_to(ROOT)} must not reference editor-only NBgLayerDebug")
        for dep in packed_res_re.findall(bg_text):
            if "/layers/" in dep:
                fail(
                    errors,
                    f"{bg_scene.relative_to(ROOT)} must not reference layer PackedScene {dep} via ext_resource (causes threaded loader deadlock)",
                )

    # 3) ARROW_HIT* anchor bones in Spine skeletons must keep unit setup scale (1.0, 1.0) so
    #    animation scale tracks on parent bones (e.g. Human Face Tower hold_slot_1..3) never
    #    multiply with a baked setup-pose scaleX/scaleY override and stretch Fool arrows.
    for spjson_path in sorted(ROOT.rglob("*.spjson")):
        if "build" in spjson_path.parts or ".tmp" in spjson_path.parts:
            continue
        try:
            sp_data = json.loads(spjson_path.read_text(encoding="utf-8"))
        except Exception:
            continue
        for bone in sp_data.get("bones", []):
            if not isinstance(bone, dict):
                continue
            bname = str(bone.get("name", ""))
            if not bname.startswith("ARROW_HIT"):
                continue
            sx = float(bone.get("scaleX", 1.0))
            sy = float(bone.get("scaleY", 1.0))
            if abs(sx - 1.0) > 1e-3 or abs(sy - 1.0) > 1e-3:
                fail(
                    errors,
                    f"{spjson_path.relative_to(ROOT)} bone {bname!r} has non-unit setup scale ({sx}, {sy}); "
                    "ARROW_HIT* bones must omit scaleX/scaleY overrides so Fool arrows stay isotropic",
                )

    # Prevent interactive CardSelectCmd calls from passing ThrowingPlayerChoiceContext
    # (headless test selectors bypass SignalPlayerChoiceBegun, masking live NotImplementedException).
    throwing_select_re = re.compile(
        r"CardSelectCmd\.[A-Za-z0-9_]+\s*\([^;]{0,400}?ThrowingPlayerChoiceContext",
        re.S,
    )
    for cs_path in sorted(SOURCE.rglob("*.cs")):
        cs_text = cs_path.read_text(encoding="utf-8")
        for match in throwing_select_re.finditer(cs_text):
            line_no = cs_text.count("\n", 0, match.start()) + 1
            fail(
                errors,
                f"{cs_path.relative_to(ROOT)}:{line_no} passes ThrowingPlayerChoiceContext to CardSelectCmd "
                "(use BlockingPlayerChoiceContext or HookPlayerChoiceContext so SignalPlayerChoiceBegun does not throw)",
            )

    stale_paths = [
        ROOT / "images/map/scale_bettle_boss_icon.png",
        ROOT / "images/map/scale_bettle_boss_icon_outline.png",
        ROOT / "images/atlases/relic_atlas.sprites/almod_water.tres",
        SOURCE / ".godot",
        SOURCE / "Monsters/MonsterRegistrar.cs",
        SOURCE / "Hooks/CrispCardPortraitPatch.cs",
    ]
    for path in stale_paths:
        if path.exists():
            fail(errors, f"stale path must not exist: {path.relative_to(ROOT)}")

    if errors:
        print("STS2_Things source audit failed:", file=sys.stderr)
        for error in errors:
            print(f"  - {error}", file=sys.stderr)
        return 1

    print("STS2_Things source audit: PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
