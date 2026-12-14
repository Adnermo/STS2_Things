#!/usr/bin/env python3
"""Build all vanilla STS2 UI chrome, subsetted WOFF2 fonts, mod WebP art, and the 4,336-key
catalog.json for the STS2_Things Contributor Studio (https://text.adnermo.online).

Reuses official Slay the Spire 2 UI extraction & YIQ HSV tinting patterns from
`promo_v2/tools/sts2_chrome.py` directly against `STS2-V111/` and `STS2_Things/`.
"""
from __future__ import annotations

import gzip
import json
import math
import os
import re
import shutil
import sys
from collections import defaultdict
from datetime import datetime, timezone
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter, ImageOps

SCRIPT_DIR = Path(__file__).resolve().parent
SERVICE_DIR = SCRIPT_DIR.parent
MOD_ROOT = SERVICE_DIR.parent.parent
WORKSPACE = MOD_ROOT.parent
V111 = WORKSPACE / "STS2-V111"
LOC_ZHS = MOD_ROOT / "STS2_Things" / "localization" / "zhs"
LOC_ENG = MOD_ROOT / "STS2_Things" / "localization" / "eng"
MOD_IMAGES = MOD_ROOT / "images"
PUBLIC_DIR = SERVICE_DIR / "public"
ASSETS_UI = PUBLIC_DIR / "assets" / "ui"
ASSETS_CARDS_UI = ASSETS_UI / "cards"
ASSETS_FONTS = PUBLIC_DIR / "assets" / "fonts"
ASSETS_MOD = PUBLIC_DIR / "assets" / "mod"
DATA_DIR = PUBLIC_DIR / "data"

ALL_17_TABLES = [
    "acts",
    "afflictions",
    "ascension",
    "card_reward_ui",
    "cards",
    "enchantments",
    "encounters",
    "events",
    "intentgraph",
    "intents",
    "merchant_room",
    "monsters",
    "potions",
    "powers",
    "relics",
    "rest_site_ui",
    "settings_ui",
]

# 11 unconditionally hidden internal powers (`IsVisibleInternal => false`)
HIDDEN_INTERNAL_POWERS = {
    "THINGS_ABYSSAL_SURGE_POWER",
    "THINGS_BOWLBUG_SEQUENCE_POWER",
    "THINGS_CAVE_GOD_PENDING_TRIAL_POWER",
    "THINGS_GRAVETIDE_MINION_POWER",
    "THINGS_LEGACY_PROGRESS_POWER",
    "THINGS_RADIO_RECEPTION_STATE_POWER",
    "THINGS_REVERSE_SURGE_POWER",
    "THINGS_ROCK_CRAWL_STATE_POWER",
    "THINGS_SHIFTY_PARTNERS_POWER",
    "THINGS_SPONGE_DAMAGE_PROGRESS_POWER",
    "THINGS_LEECH_INFESTATION_POWER",
}

# Verified 63-card metadata from C# sources
CARD_META = {
    "THINGS_BOUND_FOLIO": {"cardType": "Attack", "rarity": "Event", "pool": "event", "cost": 1, "portrait": "packed/card_portraits/event/things_bound_folio_attack.png", "variants": {"Skill": "packed/card_portraits/event/things_bound_folio_skill.png", "Power": "packed/card_portraits/event/things_bound_folio_power.png"}},
    "THINGS_BOUNTY_NOTICE": {"cardType": "Quest", "rarity": "Quest", "pool": "quest", "cost": None, "portrait": "packed/card_portraits/quest/things_bounty_notice.png"},
    "THINGS_BROKEN_FINCH_QUEST": {"cardType": "Quest", "rarity": "Quest", "pool": "quest", "cost": None, "portrait": "packed/card_portraits/quest/things_broken_finch_quest.png"},
    "THINGS_CARAMEL_CUSTARD": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_caramel_custard.png"},
    "THINGS_CAVE_GOD_BROKEN_BLADE_TRIAL": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": None, "portrait": "packed/card_portraits/token/things_cave_god_broken_blade_trial.png"},
    "THINGS_CAVE_GOD_SHATTERED_SHIELD_TRIAL": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": None, "portrait": "packed/card_portraits/token/things_cave_god_shattered_shield_trial.png"},
    "THINGS_COAL_FIRED_SKEWER": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_coal_fired_skewer.png"},
    "THINGS_COASTAL_OYSTERS": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_coastal_oysters.png"},
    "THINGS_COLLISION": {"cardType": "Attack", "rarity": "Uncommon", "pool": "ironclad", "cost": 1, "portrait": "packed/card_portraits/ironclad/things_collision.png"},
    "THINGS_CONDUCTORS_BENTO": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_conductors_bento.png"},
    "THINGS_DAYLIGHT": {"cardType": "Attack", "rarity": "Event", "pool": "event", "cost": 1, "portrait": "packed/card_portraits/event/things_daylight.png"},
    "THINGS_DESTROY_EVIDENCE": {"cardType": "Skill", "rarity": "Uncommon", "pool": "silent", "cost": 1, "portrait": "packed/card_portraits/silent/things_destroy_evidence.png"},
    "THINGS_DOODLE_CARD": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_doodle_card.png"},
    "THINGS_ESPRESSO_SHOT": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_espresso_shot.png"},
    "THINGS_EXPRESS_MAIL": {"cardType": "Quest", "rarity": "Quest", "pool": "quest", "cost": None, "portrait": "packed/card_portraits/quest/things_express_mail.png"},
    "THINGS_EXPRESS_VINTAGE": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_express_vintage.png"},
    "THINGS_FLAMBE_CREPE": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_flambe_crepe.png"},
    "THINGS_ICED_CITRUS_FIZZ": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_iced_citrus_fizz.png"},
    "THINGS_LAMENT_TEAR": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_lament_tear.png"},
    "THINGS_LEECH_PARASITE": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "cards/things_leech_parasite.png"},
    "THINGS_NIGHTFALL": {"cardType": "Skill", "rarity": "Event", "pool": "event", "cost": 1, "portrait": "packed/card_portraits/event/things_nightfall.png"},
    "THINGS_PACK_UP": {"cardType": "Skill", "rarity": "Uncommon", "pool": "silent", "cost": 1, "portrait": "packed/card_portraits/silent/things_pack_up.png"},
    "THINGS_PHILOSOPHER_STONE_CARD": {"cardType": "Skill", "rarity": "Event", "pool": "event", "cost": None, "portrait": "packed/card_portraits/event/things_philosopher_stone_card.png"},
    "THINGS_REUSE": {"cardType": "Power", "rarity": "Uncommon", "pool": "defect", "cost": 1, "portrait": "packed/card_portraits/defect/things_reuse.png"},
    "THINGS_SCRAP_TICKET": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_scrap_ticket.png"},
    "THINGS_SEA_SALT_BISQUE": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_sea_salt_bisque.png"},
    "THINGS_SLAG_COAL": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_slag_coal.png"},
    "THINGS_SNAIL_CRYSTAL_CHIP": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 0, "portrait": "packed/card_portraits/token/things_snail_crystal_chip.png"},
    "THINGS_SOULFYSH_DISEASE": {"cardType": "Skill", "rarity": "Rare", "pool": "silent", "cost": 2, "portrait": "packed/card_portraits/silent/things_soulfysh_disease.png"},
    "THINGS_STAMP_BOOK_QUEST": {"cardType": "Quest", "rarity": "Quest", "pool": "quest", "cost": None, "portrait": "packed/card_portraits/quest/things_stamp_book_quest.png"},
    "THINGS_STAR_BLANK_QUEST": {"cardType": "Quest", "rarity": "Quest", "pool": "quest", "cost": None, "portrait": "packed/card_portraits/quest/things_star_blank_quest.png"},
    "THINGS_STICKY_BEESWAX": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 0, "portrait": "packed/card_portraits/token/things_sticky_beeswax.png"},
    "THINGS_SUNSTROKE_CARD": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_sunstroke_card.png"},
    "THINGS_SURRENDER": {"cardType": "Skill", "rarity": "Ancient", "pool": "event", "cost": 0, "portrait": "packed/card_portraits/event/things_surrender.png", "isAncient": True},
    "THINGS_TIDAL_DRENCH_CARD": {"cardType": "Status", "rarity": "Status", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_tidal_drench_card.png"},
    "THINGS_VAKUU_BRITTLE_BASTION": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_brittle_bastion.png"},
    "THINGS_VAKUU_CARD_FLURRY": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_card_flurry.png"},
    "THINGS_VAKUU_CARD_STORM": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_card_storm.png"},
    "THINGS_VAKUU_CASUAL_SWIPE": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_casual_swipe.png"},
    "THINGS_VAKUU_COILED_RESTRAINT": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_coiled_restraint.png"},
    "THINGS_VAKUU_DAZE_CASCADE": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_daze_cascade.png"},
    "THINGS_VAKUU_DECK_SLAM": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_deck_slam.png"},
    "THINGS_VAKUU_DEMON_WHISPER": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_demon_whisper.png"},
    "THINGS_VAKUU_DRAW_POWER": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_draw_power.png"},
    "THINGS_VAKUU_EXPOSE_FLAW": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_expose_flaw.png"},
    "THINGS_VAKUU_FEED_VAKUU": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_feed_vakuu.png"},
    "THINGS_VAKUU_FOLDED_BULWARK": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_folded_bulwark.png"},
    "THINGS_VAKUU_FORBIDDEN_RITUAL": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_forbidden_ritual.png"},
    "THINGS_VAKUU_GILDED_BINDING": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_gilded_binding.png"},
    "THINGS_VAKUU_GUARDED_STRIKE": {"cardType": "Attack", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_guarded_strike.png"},
    "THINGS_VAKUU_INK_MIRE": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_ink_mire.png"},
    "THINGS_VAKUU_IRONBOUND_STACK": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_ironbound_stack.png"},
    "THINGS_VAKUU_LEND_ENERGY": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 0, "portrait": "packed/card_portraits/token/things_vakuu_lend_energy.png"},
    "THINGS_VAKUU_OVERDRAW_SURGE": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_overdraw_surge.png"},
    "THINGS_VAKUU_SCORCHED_SURGE": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_scorched_surge.png"},
    "THINGS_VAKUU_SEALED_WARD": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_sealed_ward.png"},
    "THINGS_VAKUU_SHATTERED_PACT": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_shattered_pact.png"},
    "THINGS_VAKUU_SIPHON_VITALITY": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 2, "portrait": "packed/card_portraits/token/things_vakuu_siphon_vitality.png"},
    "THINGS_VAKUU_SLACK_GRIP": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_slack_grip.png"},
    "THINGS_VAKUU_SLIP_BURNS": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_slip_burns.png"},
    "THINGS_VAKUU_STACKED_WALL": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_stacked_wall.png"},
    "THINGS_VAKUU_THORNED_DECK": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 1, "portrait": "packed/card_portraits/token/things_vakuu_thorned_deck.png"},
    "THINGS_VAKUU_THROTTLE_FLOW": {"cardType": "Skill", "rarity": "Token", "pool": "token", "cost": 0, "portrait": "packed/card_portraits/token/things_vakuu_throttle_flow.png"},
}

# 10 Boss Continuous Zone definitions
BOSS_SPECS = [
    {
        "id": "boss-origin-fogmog",
        "slug": "origin_fogmog",
        "navGroup": "bosses-act1",
        "title": "始源雾菇",
        "enTitle": "Origin Fogmog",
        "actBadge": "第一幕 · 密林首领",
        "accent": "#7ec699",
        "bg": "backgrounds/origin_fogmog_bg_1.png",
        "icon": "map/origin_fogmog_boss_icon.png",
        "encounters": ["THINGS_ORIGIN_FOGMOG_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_ORIGIN_FOGMOG", "THINGS_ORIGIN_EYE_WITH_TEETH"],
        "powers": ["THINGS_ORIGIN_POWER", "THINGS_ORIGIN_GAIN_ENERGY_POWER"],
        "afflictions": [],
        "cards": [],
        "ascension": ["DREAD.THINGS_ORIGIN_FOGMOG.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_ORIGIN_FOGMOG_",
        "igClasses": ["ThingsOriginFogmog", "ThingsOriginEyeWithTeeth"],
        "igKeyPrefixes": ["things.fogmog.", "things.eye."],
    },
    {
        "id": "boss-scale-beetle",
        "slug": "scale_beetle",
        "navGroup": "bosses-act1",
        "title": "放缩巨甲虫",
        "enTitle": "Scale Beetle",
        "actBadge": "第一幕 · 密林首领",
        "accent": "#c8b36b",
        "bg": "backgrounds/scale_beetle_remake/backdrop.png",
        "icon": "map/scale_beetle_boss_icon.png",
        "encounters": ["THINGS_SCALE_BEETLE_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_SCALE_BEETLE"],
        "powers": ["THINGS_SCALE_BEETLE_POWER", "THINGS_SCALE_UP_POWER", "THINGS_SCALE_DOWN_POWER"],
        "afflictions": [],
        "cards": [],
        "ascension": ["DREAD.THINGS_SCALE_BEETLE.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_SCALE_BEETLE_",
        "igClasses": ["ThingsScaleBeetle"],
        "igKeyPrefixes": ["things.scale_beetle.", "branch.STS2_Things.Monsters.ThingsScaleBeetle."],
    },
    {
        "id": "boss-gravetide-slug",
        "slug": "gravetide_slug",
        "navGroup": "bosses-act1",
        "title": "墓潮蛞蝓",
        "enTitle": "Gravetide Slug",
        "actBadge": "第一幕 · 暗港首领",
        "accent": "#76b3b0",
        "bg": "backgrounds/gravetide_slug/gravetide_slug_far.png",
        "icon": "map/gravetide_slug_boss_icon.png",
        "encounters": ["THINGS_GRAVETIDE_SLUG_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_GRAVETIDE_SLUG", "THINGS_GRAVETIDE_CORPSE_SLUG", "THINGS_GRAVETIDE_SLUG_CORPSE"],
        "powers": ["THINGS_GRAVETIDE_DIGESTION_POWER", "THINGS_GRAVETIDE_MINION_POWER"],
        "afflictions": [],
        "cards": [],
        "ascension": ["DREAD.THINGS_GRAVETIDE_SLUG.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_GRAVETIDE_SLUG_",
        "igClasses": ["ThingsGravetideSlug", "ThingsGravetideCorpseSlug", "ThingsGravetideSlugCorpse"],
        "igKeyPrefixes": ["things.gravetide.", "things.corpse_slug.", "branch.STS2_Things.Monsters.ThingsGravetideSlug."],
    },
    {
        "id": "boss-the-legacy",
        "slug": "the_legacy",
        "navGroup": "bosses-act1",
        "title": "腐化之遗",
        "enTitle": "The Legacy",
        "actBadge": "第一幕 · 暗港首领",
        "accent": "#b987d1",
        "bg": "backgrounds/the_legacy_bg_1.png",
        "icon": "map/the_legacy_boss_icon.png",
        "encounters": ["THINGS_THE_LEGACY_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_THE_LEGACY"],
        "powers": ["THINGS_LEGACY_BEAT_OF_DEATH_POWER", "THINGS_DAZED_POWER", "THINGS_LEGACY_PROGRESS_POWER"],
        "afflictions": [],
        "cards": [],
        "ascension": ["DREAD.THINGS_THE_LEGACY.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_THE_LEGACY_",
        "igClasses": ["ThingsTheLegacy"],
        "igKeyPrefixes": ["things.legacy."],
    },
    {
        "id": "boss-bowlbug-progenitor",
        "slug": "bowlbug_progenitor",
        "navGroup": "bosses-act2",
        "title": "盛碗虫族母",
        "enTitle": "Bowlbug Progenitor",
        "actBadge": "第二幕 · 巢穴首领",
        "accent": "#d4a85d",
        "bg": "backgrounds/bowlbug_progenitor_bg.png",
        "icon": "map/bowlbug_progenitor_boss_icon.png",
        "encounters": ["THINGS_BOWLBUG_PROGENITOR_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_BOWLBUG_PROGENITOR"],
        "powers": [
            "THINGS_BOWLBUG_PROGENITOR_POWER",
            "THINGS_PROTECT_THE_MASTER_POWER",
            "THINGS_BOWLBUG_SIPHON_POWER",
            "THINGS_BOWLBUG_VIGOR_POWER",
            "THINGS_BOWLBUG_CARAPACE_POWER",
            "THINGS_BOWLBUG_SEQUENCE_POWER",
        ],
        "afflictions": [],
        "cards": [],
        "ascension": ["DREAD.THINGS_BOWLBUG_PROGENITOR.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_BOWLBUG_PROGENITOR_",
        "igClasses": ["ThingsBowlbugProgenitor"],
        "igKeyPrefixes": ["things.progenitor."],
    },
    {
        "id": "boss-cave-god",
        "slug": "cave_god",
        "navGroup": "bosses-act2",
        "title": "活体巨岩",
        "enTitle": "Living Megalith",
        "actBadge": "第二幕 · 巢穴 & 深处首领",
        "accent": "#e07b58",
        "bg": "rooms/cave_god_boss/cavegod_bg_far.png",
        "icon": "map/cave_god_boss_icon.png",
        "encounters": ["THINGS_CAVE_GOD_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_CAVE_GOD_BODY", "THINGS_CAVE_GOD_LEFT_HAND", "THINGS_CAVE_GOD_RIGHT_HAND", "THINGS_CAVE_GOD_CAPTIVE_CLAW"],
        "powers": [
            "THINGS_CAVE_GOD_ANCIENT_CORE_POWER",
            "THINGS_CAVE_GOD_MAGMA_SEAL_POWER",
            "THINGS_CAVE_GOD_AGING_POWER",
            "THINGS_CAVE_GOD_BROKEN_BLADE_POWER",
            "THINGS_CAVE_GOD_SHATTERED_SHIELD_POWER",
            "THINGS_CAVE_GOD_PENDING_TRIAL_POWER",
        ],
        "afflictions": [],
        "cards": ["THINGS_CAVE_GOD_BROKEN_BLADE_TRIAL", "THINGS_CAVE_GOD_SHATTERED_SHIELD_TRIAL"],
        "ascension": ["DREAD.THINGS_CAVE_GOD.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_CAVE_GOD_",
        "igClasses": ["ThingsCaveGodBody", "ThingsCaveGodLeftHand", "ThingsCaveGodRightHand", "ThingsCaveGodCaptiveClaw"],
        "igKeyPrefixes": ["things.cave_god_"],
    },
    {
        "id": "boss-human-face-tower",
        "slug": "human_face_tower",
        "navGroup": "bosses-act2",
        "title": "人面塔",
        "enTitle": "Human-Faced Tower",
        "actBadge": "第二幕 · 深处首领",
        "accent": "#9bb3c7",
        "bg": "rooms/human_face_tower/tower_bg_chamber.png",
        "icon": "map/human_face_tower_boss_icon.png",
        "encounters": ["THINGS_HUMAN_FACE_TOWER_BOSS_ENCOUNTER"],
        "monsters": [
            "THINGS_HUMAN_FACE_TOWER_WRATH",
            "THINGS_HUMAN_FACE_TOWER_LAMENT",
            "THINGS_HUMAN_FACE_TOWER_BASTION",
            "THINGS_HUMAN_FACE_TOWER_MOCKERY",
        ],
        "powers": [
            "THINGS_TOWER_PIVOT_POWER",
            "THINGS_WRATH_GLARE_POWER",
            "THINGS_LAMENT_SIGH_POWER",
            "THINGS_LAMENT_SORROW_POWER",
            "THINGS_BASTION_SEAL_POWER",
            "THINGS_MOCKERY_ECHO_POWER",
        ],
        "afflictions": [],
        "cards": ["THINGS_LAMENT_TEAR"],
        "ascension": ["DREAD.THINGS_HUMAN_FACE_TOWER.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_HUMAN_FACE_TOWER_",
        "igClasses": ["ThingsTowerWrath", "ThingsTowerLament", "ThingsTowerBastion", "ThingsTowerMockery"],
        "igKeyPrefixes": ["things.tower_"],
    },
    {
        "id": "boss-abyssal-inkmaw",
        "slug": "abyssal_inkmaw",
        "navGroup": "bosses-act2",
        "title": "渊墨巨蛸",
        "enTitle": "Abyssal Inkmaw",
        "actBadge": "第二幕 · 深处首领",
        "accent": "#58b7d4",
        "bg": "rooms/abyssal_inkmaw/abyssal_inkmaw_bg_water.png",
        "icon": "map/abyssal_inkmaw_boss_icon.png",
        "encounters": ["THINGS_ABYSSAL_INKMAW_BOSS_ENCOUNTER"],
        "monsters": [
            "THINGS_ABYSSAL_INKMAW",
            "THINGS_ABYSSAL_CRUSHING_TENTACLE",
            "THINGS_ABYSSAL_INK_TENTACLE",
            "THINGS_ABYSSAL_SPIKE_TENTACLE",
            "THINGS_ABYSSAL_SHELL_TENTACLE",
            "THINGS_ABYSSAL_GLAND_TENTACLE",
        ],
        "powers": [
            "THINGS_ABYSSAL_COVER_POWER",
            "THINGS_ABYSSAL_TIDE_LOCK_POWER",
            "THINGS_INK_BLACKOUT_POWER",
            "THINGS_ABYSSAL_SURGE_POWER",
            "THINGS_ABYSSAL_TEMP_STRENGTH_POWER",
            "THINGS_ABYSSAL_TEMP_THORNS_POWER",
            "THINGS_ABYSSAL_TEMP_WARD_POWER",
        ],
        "afflictions": [],
        "cards": [],
        "ascension": ["DREAD.THINGS_ABYSSAL_INKMAW.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_ABYSSAL_INKMAW_",
        "igClasses": [
            "ThingsAbyssalInkmaw",
            "ThingsAbyssalCrushingTentacle",
            "ThingsAbyssalInkTentacle",
            "ThingsAbyssalSpikeTentacle",
            "ThingsAbyssalShellTentacle",
            "ThingsAbyssalGlandTentacle",
        ],
        "igKeyPrefixes": ["things.inkmaw.", "things.tentacle."],
    },
    {
        "id": "boss-imagination-beast",
        "slug": "imagination_beast",
        "navGroup": "bosses-act3",
        "title": "想象之兽",
        "enTitle": "Beast of Imagination",
        "actBadge": "第三幕 · 征程长廊首领",
        "accent": "#efb95a",
        "bg": "rooms/imagination_beast/van_gogh_oil_corridor.png",
        "icon": "map/imagination_beast_boss_icon.png",
        "encounters": ["THINGS_IMAGINATION_BEAST_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_IMAGINATION_BEAST"],
        "powers": [
            "THINGS_FLOWING_SCRIBBLES_POWER",
            "THINGS_PURITY_POWER",
            "THINGS_MAXIMALISM_POWER",
            "THINGS_DISENCHANTED_POWER",
        ],
        "afflictions": [
            "THINGS_SCRIBBLED",
            "THINGS_COLLAGED",
            "THINGS_DECONSTRUCTED",
            "THINGS_BLANK_SPACE",
            "THINGS_ASCII_ENCODED",
        ],
        "cards": ["THINGS_DOODLE_CARD"],
        "ascension": ["DREAD.THINGS_IMAGINATION_BEAST.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_IMAGINATION_BEAST_",
        "igClasses": ["ThingsImaginationBeast"],
        "igKeyPrefixes": ["things.imagination_beast."],
    },
    {
        "id": "boss-sun-and-moon",
        "slug": "sun_and_moon",
        "navGroup": "bosses-act3",
        "title": "杰作 #A0002 日 · #A0003 月",
        "enTitle": "Sun, Moon & Unfinished Solunar",
        "actBadge": "第三幕 · 征程铁道首领",
        "accent": "#f0a958",
        "bg": "rooms/journey_rest_site/journey_rest_site_bg.png",
        "icon": "map/sun_and_moon_boss_icon.png",
        "encounters": ["THINGS_SUN_AND_MOON_BOSS_ENCOUNTER"],
        "monsters": ["THINGS_MOON_CELESTIAL", "THINGS_SUN_CELESTIAL", "THINGS_ECLIPSE_CELESTIAL"],
        "powers": [
            "THINGS_CELESTIAL_CYCLE_POWER",
            "THINGS_LUNAR_TIDE_POWER",
            "THINGS_LUNAR_FROST_POWER",
            "THINGS_LUNAR_CHILL_CADENCE_POWER",
            "THINGS_SOLAR_CORONA_POWER",
            "THINGS_SOLAR_SCORCH_POWER",
            "THINGS_SOLAR_EMBER_CADENCE_POWER",
            "THINGS_SYZYGY_CORONA_POWER",
            "THINGS_SOLUNAR_CADENCE_POWER",
        ],
        "afflictions": ["THINGS_AFLAME", "THINGS_FROZEN", "THINGS_MELTING"],
        "cards": ["THINGS_SUNSTROKE_CARD", "THINGS_TIDAL_DRENCH_CARD"],
        "ascension": ["DREAD.THINGS_SUN_AND_MOON.description"],
        "settingsPrefix": "STS2_THINGS-BOSS_SUN_AND_MOON_",
        "igClasses": ["ThingsMoonCelestial", "ThingsSunCelestial", "ThingsEclipseCelestial"],
        "igKeyPrefixes": ["things.sun_celestial.", "things.moon_celestial.", "things.eclipse_celestial."],
    },
]

# Non-boss encounter clusters grouped by Act / Route
ENCOUNTER_ZONES = [
    {
        "id": "encounters-vanilla-acts",
        "title": "原版章节新增遭遇",
        "enTitle": "Overgrowth · Underdocks · Hive",
        "actBadge": "一 / 二幕原版章节",
        "accent": "#87c995",
        "clusters": [
            {
                "id": "enc-hanging-family",
                "title": "垂挂群落 · 血翼蛾",
                "subtitle": "密林常规遭遇",
                "encounters": ["THINGS_HANGING_WORMS_WEAK", "THINGS_HANGING_COCOON_WEAK", "THINGS_BLOODWING_MOTH_NORMAL"],
                "monsters": ["THINGS_HANGING_WORM", "THINGS_HANGING_COCOON", "THINGS_BLOODWING_MOTH"],
                "powers": ["THINGS_INVERTED_SUSPEND_POWER", "THINGS_COCOON_WEAVE_POWER"],
            },
            {
                "id": "enc-lagavulin-hatchling",
                "title": "乐加维林幼体",
                "subtitle": "暗港常规遭遇",
                "encounters": ["THINGS_LAGAVULIN_HATCHLING_WEAK"],
                "monsters": ["THINGS_LAGAVULIN_HATCHLING"],
                "powers": ["THINGS_JUVENILE_SLEEP_POWER", "THINGS_JUVENILE_SIPHON_POWER", "THINGS_SHELL_MOLTING_POWER"],
            },
            {
                "id": "enc-soul-roes",
                "title": "魂籽群（精英）",
                "subtitle": "暗港精英遭遇",
                "encounters": ["THINGS_SOUL_ROES_ENCOUNTER"],
                "monsters": ["THINGS_SOUL_ROES", "THINGS_SOUL_ROE"],
                "powers": ["THINGS_SOUL_ROES_POWER"],
            },
            {
                "id": "enc-quirky-hopper",
                "title": "怪异跳虫",
                "subtitle": "巢穴常规遭遇",
                "encounters": ["THINGS_QUIRKY_HOPPER_WEAK"],
                "monsters": ["THINGS_QUIRKY_HOPPER"],
                "powers": ["THINGS_QUIRK_POWER", "THINGS_QUIRKY_FLUTTER_POWER"],
            },
        ],
    },
    {
        "id": "encounters-depths",
        "title": "第二幕「深处」精英与怪物",
        "enTitle": "Act II: The Depths Elites & Enemies",
        "actBadge": "第二幕 · 深处",
        "accent": "#6ec5d8",
        "clusters": [
            {
                "id": "enc-mycorrhizal-twins",
                "title": "菌根双生子（精英）",
                "subtitle": "深处精英",
                "encounters": ["THINGS_MYCORRHIZAL_TWINS_ELITE"],
                "monsters": ["THINGS_MYCORRHIZAL_VANGUARD", "THINGS_MYCORRHIZAL_BULWARK"],
                "powers": ["THINGS_MYCORRHIZAL_BOND_POWER", "THINGS_MYCORRHIZAL_FURY_POWER"],
            },
            {
                "id": "enc-reverse-salamander",
                "title": "逆流蝾螈（精英）",
                "subtitle": "深处精英",
                "encounters": ["THINGS_REVERSE_SALAMANDER_ELITE"],
                "monsters": ["THINGS_REVERSE_SALAMANDER"],
                "powers": ["THINGS_REVERSE_CURRENT_POWER", "THINGS_REVERSE_SURGE_POWER"],
                "afflictions": ["THINGS_UPSTREAM_RECALL"],
            },
            {
                "id": "enc-radio-jellyfish",
                "title": "收音水母（精英）",
                "subtitle": "深处精英",
                "encounters": ["THINGS_RADIO_JELLYFISH_ELITE"],
                "monsters": ["THINGS_RADIO_JELLYFISH"],
                "powers": ["THINGS_RADIO_RECEPTION_POWER", "THINGS_RADIO_RECEPTION_STATE_POWER", "THINGS_RADIO_STATIC_POWER"],
            },
            {
                "id": "enc-human-face-column",
                "title": "人面柱（精英）",
                "subtitle": "深处精英",
                "encounters": ["THINGS_HUMAN_FACE_COLUMN_ENCOUNTER"],
                "monsters": ["THINGS_HUMAN_FACE_COLUMN"],
                "powers": ["THINGS_HUMAN_FACE_COLUMN_POWER"],
            },
            {
                "id": "enc-lantern-sponge",
                "title": "灯笼鱼 & 吸水海绵",
                "subtitle": "深处遭遇",
                "encounters": ["THINGS_LANTERN_FISH_WEAK", "THINGS_LANTERN_FISH_ENCOUNTER", "THINGS_LANTERN_SPONGE_ENCOUNTER", "THINGS_SPONGE_LEECH_ENCOUNTER"],
                "monsters": ["THINGS_LANTERN_FISH", "THINGS_WATER_SPONGE"],
                "powers": ["THINGS_LANTERN_BLINDNESS_POWER", "THINGS_ABSORBENT_SPONGE_POWER", "THINGS_SPONGE_DAMAGE_PROGRESS_POWER", "THINGS_SPONGE_RESERVOIR_POWER", "THINGS_SPONGE_RINSE_POWER"],
            },
            {
                "id": "enc-leech-family",
                "title": "吸血血蛭 & 蛭母",
                "subtitle": "深处遭遇",
                "encounters": ["THINGS_SANGUINE_LEECH_WEAK", "THINGS_SANGUINE_LEECH_ENCOUNTER", "THINGS_LEECH_MOTHER_ENCOUNTER"],
                "monsters": ["THINGS_SANGUINE_LEECH", "THINGS_LEECH_MOTHER"],
                "powers": ["THINGS_LEECH_INFESTATION_POWER", "THINGS_LEECH_TAINT_POWER", "THINGS_LEECH_MOTHER_SLUMBER_POWER"],
                "cards": ["THINGS_LEECH_PARASITE"],
            },
            {
                "id": "enc-silk-moths",
                "title": "吐丝蛾 & 巨吐丝蛾",
                "subtitle": "深处遭遇",
                "encounters": ["THINGS_SILK_MOTH_TRIO"],
                "monsters": ["THINGS_SILK_MOTH", "THINGS_GREAT_SILK_MOTH"],
                "powers": ["THINGS_SILK_THREAD_POWER"],
                "afflictions": ["THINGS_SILK_LEAD", "THINGS_SILK_BOUND"],
            },
            {
                "id": "enc-snails",
                "title": "深处三蜗牛",
                "subtitle": "深处遭遇",
                "encounters": ["THINGS_SNAIL_TRIO_WEAK", "THINGS_SILK_SNAIL_ENCOUNTER"],
                "monsters": ["THINGS_CRYSTAL_SNAIL", "THINGS_ROCK_SNAIL", "THINGS_SLIME_SNAIL"],
                "powers": ["THINGS_SNAIL_SHELL_POWER", "THINGS_ROCK_CRAWL_STATE_POWER"],
                "cards": ["THINGS_SNAIL_CRYSTAL_CHIP"],
            },
            {
                "id": "enc-chromatic-slime",
                "title": "异彩史莱姆群",
                "subtitle": "深处遭遇",
                "encounters": ["THINGS_CHROMATIC_SLIME_WEAK"],
                "monsters": [
                    "THINGS_CHROMATIC_SLIME_LARGE",
                    "THINGS_CHROMATIC_SLIME_CRIMSON_MED", "THINGS_CHROMATIC_SLIME_COBALT_MED", "THINGS_CHROMATIC_SLIME_AMBER_MED",
                    "THINGS_CHROMATIC_SLIME_CRIMSON_SMALL", "THINGS_CHROMATIC_SLIME_COBALT_SMALL", "THINGS_CHROMATIC_SLIME_AMBER_SMALL",
                ],
                "powers": ["THINGS_CHROMATIC_FISSION_POWER"],
            },
            {
                "id": "enc-depths-others",
                "title": "洞窟巨口 · 瞬逝余影 · 刮甲石蚓",
                "subtitle": "深处遭遇",
                "encounters": [
                    "THINGS_CAVE_MAW_WEAK", "THINGS_CAVE_MAW_LANTERN_ENCOUNTER",
                    "THINGS_FLEETING_ECHO_WEAK",
                    "THINGS_SCALE_PEELER_WEAK", "THINGS_SCALE_PEELER_ENCOUNTER",
                ],
                "monsters": ["THINGS_CAVE_MAW", "THINGS_FLEETING_ECHO", "THINGS_SCALE_PEELER"],
                "powers": ["THINGS_CAVE_MAW_APPETITE_POWER", "THINGS_BORROWED_SHADOW_POWER", "THINGS_FLEETING_FADE_POWER", "THINGS_ARMOR_SIPHON_POWER"],
            },
        ],
    },
    {
        "id": "encounters-journey-corridor",
        "title": "第三幕「征程长廊」精英与怪物",
        "enTitle": "Act III: Journey Corridor Elites & Enemies",
        "actBadge": "第三幕 · 征程长廊",
        "accent": "#d8a962",
        "clusters": [
            {
                "id": "enc-vakuu-remnant",
                "title": "瓦库之余孽（精英 · 含全部 28 张指令牌与专属意图）",
                "subtitle": "征程长廊精英",
                "encounters": ["THINGS_VAKUU_REMNANT_ELITE"],
                "monsters": ["THINGS_VAKUU_REMNANT"],
                "powers": ["THINGS_VAKUU_PROXY_POWER", "THINGS_VAKUU_HAND_STANCE_POWER"],
                "intents": ["THINGS_VAKUU_BACKLASH", "THINGS_VAKUU_BACKLASH_PENDING"],
                "cards": [k for k in sorted(CARD_META) if k.startswith("THINGS_VAKUU_")],
            },
            {
                "id": "enc-eclipse-devourer",
                "title": "衔日食影兽（精英）",
                "subtitle": "征程长廊精英",
                "encounters": ["THINGS_ECLIPSE_DEVOURER_ENCOUNTER"],
                "monsters": ["THINGS_ECLIPSE_DEVOURER"],
                "powers": ["THINGS_SOLAR_ECLIPSE_POWER", "THINGS_TOTAL_ECLIPSE_POWER"],
            },
            {
                "id": "enc-greedy-tome",
                "title": "贪婪巨著（精英）",
                "subtitle": "征程长廊精英",
                "encounters": ["THINGS_GREEDY_TOME_ELITE"],
                "monsters": ["THINGS_GREEDY_TOME"],
                "powers": ["THINGS_GREEDY_TOME_POWER", "THINGS_GREEDY_COUNT_POWER"],
            },
            {
                "id": "enc-corridor-weak",
                "title": "构装体 · 彩窗雀 · 错版活字偶",
                "subtitle": "征程长廊常规遭遇",
                "encounters": ["THINGS_TETRA_CONSTRUCT_WEAK", "THINGS_STAINED_GLASS_SPARROWS_WEAK", "THINGS_MISPRINT_TYPE_IMPS_WEAK"],
                "monsters": ["THINGS_TETRA_CONSTRUCT", "THINGS_STAINED_GLASS_SPARROW", "THINGS_MISPRINT_TYPE_IMP"],
                "powers": ["THINGS_TETRA_REFOLD_POWER", "THINGS_PRISM_REFRACTION_POWER", "THINGS_BLADE_TYPE_STAMP_POWER", "THINGS_SHIELD_TYPE_STAMP_POWER", "THINGS_MISPRINT_TEMP_STRENGTH_POWER"],
            },
            {
                "id": "enc-corridor-sunmoon",
                "title": "纵火狂 · 日月图腾 · 双面星盘卫",
                "subtitle": "征程长廊常规遭遇",
                "encounters": ["THINGS_ARSONIST_ENCOUNTER", "THINGS_SUN_MOON_TOTEMS_ENCOUNTER", "THINGS_TWIN_ASTROLABE_ENCOUNTER"],
                "monsters": ["THINGS_ARSONIST", "THINGS_SUN_TOTEM", "THINGS_MOON_TOTEM", "THINGS_TWIN_ASTROLABE"],
                "powers": ["THINGS_ARSONIST_PYRO_POWER", "THINGS_ARSONIST_EMBER_POWER", "THINGS_SOLAR_DOMINION_POWER", "THINGS_LUNAR_DOMINION_POWER", "THINGS_FROST_BIND_POWER", "THINGS_ASTROLABE_SUN_FACE_POWER", "THINGS_ASTROLABE_MOON_FACE_POWER"],
            },
            {
                "id": "enc-corridor-regulars",
                "title": "熄灯巡夜人 · 时光怀表 · 长廊石匠 · 离框画",
                "subtitle": "征程长廊常规遭遇",
                "encounters": ["THINGS_LANTERN_SNUFFER_ENCOUNTER", "THINGS_TIMEWARP_POCKETWATCH_ENCOUNTER", "THINGS_CORRIDOR_MASON_ENCOUNTER", "THINGS_UNFRAMED_PORTRAIT_ENCOUNTER"],
                "monsters": ["THINGS_LANTERN_SNUFFER", "THINGS_TIMEWARP_POCKETWATCH", "THINGS_CORRIDOR_MASON", "THINGS_CRUMBLING_PILLAR", "THINGS_UNFRAMED_PORTRAIT", "THINGS_STILL_LIFE_FRAME"],
                "powers": ["THINGS_NIGHTWATCH_POWER", "THINGS_GLOOM_POWER", "THINGS_TIMEWARP_CLOCK_POWER", "THINGS_CRUMBLING_PILLAR_POWER", "THINGS_CANVAS_RETREAT_POWER", "THINGS_COMPOSITION_ANCHOR_POWER"],
            },
        ],
    },
    {
        "id": "encounters-journey-train",
        "title": "第三幕「海滨铁道」精英与怪物",
        "enTitle": "Act III: Coastal Railway Elites & Enemies",
        "actBadge": "第三幕 · 海滨铁道",
        "accent": "#6aa8d8",
        "clusters": [
            {
                "id": "enc-brake-fiend",
                "title": "司闸鬼（精英）",
                "subtitle": "铁道精英",
                "encounters": ["THINGS_BRAKE_FIEND_ENCOUNTER"],
                "monsters": ["THINGS_BRAKE_FIEND"],
                "powers": ["THINGS_TRAIN_SPEED_POWER"],
            },
            {
                "id": "enc-coalbelly-furnace",
                "title": "燃煤胃炉（精英）",
                "subtitle": "铁道精英",
                "encounters": ["THINGS_COALBELLY_FURNACE_ENCOUNTER"],
                "monsters": ["THINGS_COALBELLY_FURNACE"],
                "powers": ["THINGS_BOILER_PRESSURE_POWER"],
                "cards": ["THINGS_SLAG_COAL"],
            },
            {
                "id": "enc-corsair-galleon",
                "title": "铁帆海盗船与跳帮机兵（精英）",
                "subtitle": "铁道精英",
                "encounters": ["THINGS_CORSAIR_GALLEON_ENCOUNTER"],
                "monsters": [
                    "THINGS_CORSAIR_GALLEON", "THINGS_CORSAIR_ZIPLINE",
                    "THINGS_CORSAIR_CUTLASS_BOT", "THINGS_CORSAIR_CANNON_BOT", "THINGS_CORSAIR_RIGGER_BOT",
                    "THINGS_CORSAIR_KEG_BOT", "THINGS_CORSAIR_ANCHOR_BOT",
                ],
                "powers": ["THINGS_CORSAIR_LINES_POWER", "THINGS_VOLATILE_KEG_POWER"],
            },
            {
                "id": "enc-ticket-inspector",
                "title": "列车查票员 & 售票员",
                "subtitle": "铁道遭遇",
                "encounters": ["THINGS_TICKET_INSPECTOR_ENCOUNTER"],
                "monsters": ["THINGS_TICKET_INSPECTOR", "THINGS_TICKET_SELLER"],
                "powers": ["THINGS_FARE_INSPECTION_POWER"],
                "cards": ["THINGS_SCRAP_TICKET"],
            },
            {
                "id": "enc-dining-car",
                "title": "餐车侍者（含全部 9 道菜肴牌）",
                "subtitle": "铁道遭遇",
                "encounters": ["THINGS_DINING_CAR_WAITER_ENCOUNTER"],
                "monsters": ["THINGS_DINING_CAR_WAITER", "THINGS_DINING_CART"],
                "powers": ["THINGS_TABLE_MANNERS_POWER", "THINGS_SERVICE_CART_POWER", "THINGS_SKEWER_SPICE_POWER", "THINGS_OYSTER_AGILITY_POWER"],
                "cards": [
                    "THINGS_SEA_SALT_BISQUE", "THINGS_COAL_FIRED_SKEWER", "THINGS_CARAMEL_CUSTARD",
                    "THINGS_COASTAL_OYSTERS", "THINGS_ICED_CITRUS_FIZZ", "THINGS_FLAMBE_CREPE",
                    "THINGS_ESPRESSO_SHOT", "THINGS_EXPRESS_VINTAGE", "THINGS_CONDUCTORS_BENTO",
                ],
            },
            {
                "id": "enc-teapot-crab",
                "title": "茶壶寄居蟹 & 煤烟海鸥",
                "subtitle": "铁道遭遇",
                "encounters": ["THINGS_TEAPOT_CRAB_SEAGULL_ENCOUNTER"],
                "monsters": ["THINGS_TEAPOT_HERMIT_CRAB", "THINGS_SOOT_SEAGULL"],
                "powers": ["THINGS_BOILING_SHELL_POWER", "THINGS_BEAK_SNATCH_POWER"],
            },
        ],
    },
    {
        "id": "encounters-props",
        "title": "事件战斗与战场地物",
        "enTitle": "Event Combats & Journey Battlefield Props",
        "actBadge": "特殊遭遇与互动地物",
        "accent": "#9aa8b8",
        "clusters": [
            {
                "id": "enc-event-combats",
                "title": "抢劫假商人 · 黄金甲虫",
                "subtitle": "事件触发战斗",
                "encounters": ["THINGS_ROBBERY_FAKE_MERCHANT_ENCOUNTER", "THINGS_GILDED_SCARAB_ENCOUNTER"],
                "monsters": ["THINGS_GILDED_SCARAB"],
                "powers": ["THINGS_SHIFTY_PARTNERS_POWER"],
            },
        ],
    },
]

EVENT_GROUPS_MAP = {
    "Act1Shared": ("events-act1", "第一幕通用", ["THINGS_ROBBERY_FAKE_MERCHANT", "THINGS_BACKROOMS", "THINGS_CUTTING_IT_CLOSE", "THINGS_BLIND_CRAB_INKWELL", "THINGS_STACKED_DECK"]),
    "Act1Overgrowth": ("events-act1", "第一幕 · 密林", ["THINGS_MOSS_RUNE_LOOM", "THINGS_FOREST_PLINKO", "THINGS_LENDING_VINE", "THINGS_THREE_LYING_CROWS", "THINGS_BITTER_QUARREL"]),
    "Act1Underdocks": ("events-act1", "第一幕 · 暗港", ["THINGS_BILGE_MINES", "THINGS_CLAM_CLAW", "THINGS_DIVING_BELL", "THINGS_SUNKEN_POSTBOX", "THINGS_TIDAL_SMUGGLER_TUNNEL"]),
    "Act2Hive": ("events-act2", "第二幕 · 巢穴", ["THINGS_MEDUSA", "THINGS_WARM_ROYAL_CELL", "THINGS_ANT_SORTING_TABLE", "THINGS_OVERSTUFFED_BROOD", "THINGS_PHILOSOPHER_STONE_EVENT", "THINGS_GILDED_SCARAB_EVENT", "THINGS_LINGERING_ALEMBIC"]),
    "Act2Depths": ("events-act2", "第二幕 · 深处（21 事件）", ["THINGS_REALITY_ALIGNED_HOUSES", "THINGS_SHADOW_CLOAKROOM", "THINGS_ECHOING_WELL", "THINGS_POLITE_MAW", "THINGS_MYCELIAL_BANK", "THINGS_UNLIT_FIRE", "THINGS_RELIC_WORKSHOP", "THINGS_POTION_TASTING", "THINGS_NARROW_GATE", "THINGS_BITING_CHEST", "THINGS_CROWDED_WARD", "THINGS_RETURNS_COUNTER", "THINGS_HOT_WAX_BOX", "THINGS_SPLICE_BOOTH", "THINGS_GILDED_PRESS", "THINGS_CROOKED_COUNTERWEIGHT", "THINGS_GRUDGE_VENDING_MACHINE", "THINGS_CRACKED_BRAZIER", "THINGS_SILT_WINCH", "THINGS_BRONZE_CAULDRON", "THINGS_WALL_CRACK_LEDGER"]),
    "Act3Glory": ("events-act3-corridor", "第三幕 · 荣耀", ["THINGS_CHRONOMETER_RIG", "THINGS_SILVERED_GALLERY", "THINGS_SCALES_OF_VANITY", "THINGS_ONE_ITEM_CURIO"]),
    "Act3JourneyCorridor": ("events-act3-corridor", "第三幕 · 征程长廊（18 事件）", ["THINGS_ABRUPT_DECK", "THINGS_CRACKED_ARMILLARY", "THINGS_FADED_MILESTONE", "THINGS_HALF_STARRY_NIGHT", "THINGS_CORRIDOR_LANTERN", "THINGS_DRAFTY_WINDOW", "THINGS_ECLIPSED_SUNDIAL", "THINGS_MISFILED_CATALOG", "THINGS_ASTROLABE_FORK", "THINGS_DAWN_DUSK_LINE", "THINGS_MOONPHASE_WELL", "THINGS_TWIN_LECTERNS", "THINGS_SUN_DRIED_MOONLIGHT", "THINGS_BACKWARD_CLOCK", "THINGS_STAMP_BOOK_EVENT", "THINGS_ROTATING_BINDERY", "THINGS_WEIGHTLESS_SCALE", "THINGS_CORRIDOR_AUCTION"]),
    "Act3JourneyTrain": ("events-act3-train-shared", "第三幕 · 海滨铁道（9 事件）", ["THINGS_LUGGAGE_RACK", "THINGS_AFTER_HOURS_GALLEY", "THINGS_COAL_TENDER", "THINGS_OPEN_SEA_WINDOW", "THINGS_UNCLAIMED_FREIGHT", "THINGS_REGISTERED_MAIL", "THINGS_STARLIGHT_BAR_CAR", "THINGS_SEA_SIGNAL_SWITCHBOX", "THINGS_TRAIN_AUCTION"]),
    "CoopShared": ("events-act3-train-shared", "联机专属", ["THINGS_SPIKED_DOOR"]),
    "AllActShared": ("events-act3-train-shared", "全幕通用", ["THINGS_BOUNTY_POSTER", "THINGS_STAR_BLANK", "THINGS_CLOCKWORK_FINCH_EVENT", "THINGS_SILENT_BANQUET", "THINGS_ROAD_NOT_TAKEN", "THINGS_VOLUNTEERS_BURDEN"]),
}

NEOW_RELICS = {"THINGS_CURSE_REMOVER", "THINGS_WHITE_FLAG", "THINGS_MAGIC_GLOVE"}
QUEST_RELICS = {"THINGS_STAR_BLADE", "THINGS_STAR_AEGIS", "THINGS_STAR_MIRROR", "THINGS_CLOCKWORK_FINCH", "THINGS_CLOCKWORK_FINCH_OVERCLOCKED", "THINGS_GILDED_PASS"}

POTION_POOLS = {
    "Shared": {"THINGS_SEALING_WAX", "THINGS_SIFTING_TONIC", "THINGS_CLARIFYING_TONIC", "THINGS_HEARTHSIDE_BREW", "THINGS_CINDER_JAR", "THINGS_QUICKSILVER_DROP", "THINGS_MERCHANTS_REBATE", "THINGS_PORCELAIN_SEAL", "THINGS_PRISM_PHIAL", "THINGS_SHARED_KETTLE", "THINGS_NEGENTROPY"},
    "Ironclad": {"THINGS_LANCET_VINEGAR", "THINGS_SCALDING_DRAUGHT"},
    "Silent": {"THINGS_MIASMA_SAC", "THINGS_SLICK_OIL", "THINGS_VENOM_CATALYST", "THINGS_SLEIGHT_INK"},
    "Defect": {"THINGS_SUPERCOOLANT", "THINGS_VITREOUS_SERUM", "THINGS_TETRA_CORE_PLASMA"},
    "Necrobinder": {"THINGS_TOLL_ASH", "THINGS_KNELL_OIL"},
    "Regent": {"THINGS_STARFORGE_GRIT", "THINGS_STARLIGHT_QUENCH", "THINGS_SOVEREIGN_POLISH"},
}

VAR_TOKEN_RE = re.compile(r"\{([A-Za-z_][A-Za-z0-9_]*)(?::[^}]*)?\}")
BBCODE_TAG_RE = re.compile(r"\[(gold|blue|red|green|purple|aqua|orange|sine|jitter|b|i)\]")


# ---------------------------------------------------------------------------
# Authentic STS2 Atlas & YIQ HSV Engine (ported from promo_v2/tools/sts2_chrome.py)
# ---------------------------------------------------------------------------

def apply_yiq_hsv(im: Image.Image, h: float = 1.0, s: float = 1.0, v: float = 1.0) -> Image.Image:
    rgba = np.asarray(im.convert("RGBA"), dtype=np.float32) / 255.0
    rgb = rgba[..., :3]
    m_rgb_to_yiq = np.array([
        [0.2989, 0.5870, 0.1140],
        [0.5959, -0.2774, -0.3216],
        [0.2115, -0.5229, 0.3114],
    ], dtype=np.float32)
    m_yiq_to_rgb = np.linalg.inv(m_rgb_to_yiq)
    yiq = rgb @ m_rgb_to_yiq.T
    hue = (1.0 - float(h)) * 6.28318530718
    ch, sh = math.cos(hue), math.sin(hue)
    m_hue = np.array([[1.0, 0.0, 0.0], [0.0, ch, sh], [0.0, -sh, ch]], dtype=np.float32)
    yiq = yiq @ m_hue
    yiq[..., 1] *= float(s)
    yiq[..., 2] *= float(s)
    yiq *= float(v)
    out_rgb = np.clip(yiq @ m_yiq_to_rgb.T, 0.0, 1.0)
    out = np.concatenate([out_rgb, rgba[..., 3:4]], axis=-1)
    return Image.fromarray((out * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def tint_multiply(im: Image.Image, rgb: tuple[int, int, int]) -> Image.Image:
    arr = np.asarray(im.convert("RGBA"), dtype=np.float32)
    arr[..., 0] = np.clip(arr[..., 0] * (rgb[0] / 255.0), 0, 255)
    arr[..., 1] = np.clip(arr[..., 1] * (rgb[1] / 255.0), 0, 255)
    arr[..., 2] = np.clip(arr[..., 2] * (rgb[2] / 255.0), 0, 255)
    return Image.fromarray(arr.astype(np.uint8), mode="RGBA")


def tint_alpha_solid(im: Image.Image, rgb: tuple[int, int, int]) -> Image.Image:
    """Colorize white-on-alpha icons cleanly (like official Boss map icons & map node outlines)."""
    arr = np.asarray(im.convert("RGBA"), dtype=np.float32)
    lum = (0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]) / 255.0
    # Preserve dark shading inside non-white icons (e.g. cave_god / gravetide) while tinting pure-white icons cleanly
    boost = np.where(lum > 0.72, 1.0, 0.35 + 0.65 * lum)
    out = np.zeros_like(arr)
    out[..., 0] = np.clip(rgb[0] * boost, 0, 255)
    out[..., 1] = np.clip(rgb[1] * boost, 0, 255)
    out[..., 2] = np.clip(rgb[2] * boost, 0, 255)
    out[..., 3] = arr[..., 3]
    return Image.fromarray(out.astype(np.uint8), mode="RGBA")


_ATLAS_CACHE: dict[str, Image.Image] = {}


def load_atlas_tres(rel_tres_path: str) -> Image.Image:
    tres_path = V111 / rel_tres_path
    txt = tres_path.read_text(encoding="utf-8")
    m_atlas = re.search(r'path="res://([^"]+)"', txt)
    m_reg = re.search(r"region\s*=\s*Rect2\(\s*([-\d.]+)\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*\)", txt)
    if not m_atlas or not m_reg:
        raise ValueError(f"Cannot parse AtlasTexture: {tres_path}")
    atlas_rel = m_atlas.group(1)
    if atlas_rel not in _ATLAS_CACHE:
        _ATLAS_CACHE[atlas_rel] = Image.open(V111 / atlas_rel).convert("RGBA")
    atlas_im = _ATLAS_CACHE[atlas_rel]
    rx, ry, rw, rh = [int(round(float(m_reg.group(i)))) for i in range(1, 5)]
    crop = atlas_im.crop((rx, ry, rx + rw, ry + rh))
    m_mar = re.search(r"margin\s*=\s*Rect2\(\s*([-\d.]+)\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*\)", txt)
    if m_mar:
        mx, my, mw, mh = [int(round(float(m_mar.group(i)))) for i in range(1, 5)]
        full = Image.new("RGBA", (rw + mw, rh + mh), (0, 0, 0, 0))
        full.paste(crop, (mx, my))
        return full
    return crop


def load_card_material_hsv(mat_name: str, folder: str = "frames") -> tuple[float, float, float]:
    txt = (V111 / "materials/cards" / folder / f"{mat_name}.tres").read_text(encoding="utf-8")
    def _g(k: str) -> float:
        m = re.search(rf"shader_parameter/{k}\s*=\s*([-\d.]+)", txt)
        return float(m.group(1)) if m else 1.0
    return (_g("h"), _g("s"), _g("v"))


def save_webp(im: Image.Image, out_path: Path, quality: int = 86, lossless: bool = False) -> None:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    im.save(out_path, format="WEBP", quality=quality, lossless=lossless, method=5)


def fit_square_or_width(im: Image.Image, max_w: int, max_h: int) -> Image.Image:
    scale = min(max_w / im.width, max_h / im.height, 1.0)
    if scale >= 0.999:
        return im
    return im.resize((max(1, int(round(im.width * scale))), max(1, int(round(im.height * scale)))), Image.Resampling.LANCZOS)


def cover_crop(im: Image.Image, target_w: int, target_h: int, cx_frac: float = 0.5, cy_frac: float = 0.5) -> Image.Image:
    sw, sh = im.size
    target_ar = target_w / target_h
    src_ar = sw / sh
    if src_ar > target_ar:
        cw = int(round(sh * target_ar))
        ch = sh
    else:
        cw = sw
        ch = int(round(sw / target_ar))
    cx = int(round(sw * cx_frac))
    cy = int(round(sh * cy_frac))
    x0 = max(0, min(sw - cw, cx - cw // 2))
    y0 = max(0, min(sh - ch, cy - ch // 2))
    return im.crop((x0, y0, x0 + cw, y0 + ch)).resize((target_w, target_h), Image.Resampling.LANCZOS)


# ---------------------------------------------------------------------------
# Step 1: Extract Authentic Vanilla STS2 UI Chrome
# ---------------------------------------------------------------------------

def build_vanilla_ui_assets() -> None:
    print("[1/4] Extracting authentic vanilla STS2 UI chrome from STS2-V111...")
    ASSETS_UI.mkdir(parents=True, exist_ok=True)
    ASSETS_CARDS_UI.mkdir(parents=True, exist_ok=True)

    # 9-slice native PNGs (keep PNG for crisp CSS border-image slicing!)
    shutil.copy2(V111 / "images/ui/hover_tip.png", ASSETS_UI / "hover_tip.png")
    dlg = Image.open(V111 / "images/ui/dialogue_nine_patch.png").convert("RGBA")
    tint_multiply(dlg, (46, 70, 80)).save(ASSETS_UI / "dialogue_panel_slate.png", optimize=True)
    tint_multiply(dlg, (40, 69, 79)).save(ASSETS_UI / "dialogue_panel_teal.png", optimize=True)
    tint_multiply(dlg, (116, 36, 32)).save(ASSETS_UI / "dialogue_panel_crimson.png", optimize=True)
    tint_multiply(dlg, (82, 62, 34)).save(ASSETS_UI / "dialogue_panel_gold.png", optimize=True)

    # Compact 9-patch surfaces (tiny_nine_patch.png 48x48, exact margins 12px)
    tiny9 = Image.open(V111 / "images/ui/tiny_nine_patch.png").convert("RGBA")
    tint_multiply(tiny9, (20, 35, 43)).save(ASSETS_UI / "tiny_panel_deep.png", optimize=True)
    tint_multiply(tiny9, (34, 62, 72)).save(ASSETS_UI / "tiny_panel_teal.png", optimize=True)
    tint_multiply(tiny9, (52, 46, 34)).save(ASSETS_UI / "tiny_panel_gold.png", optimize=True)
    tint_multiply(tiny9, (68, 28, 26)).save(ASSETS_UI / "tiny_panel_crimson.png", optimize=True)

    # Carved Stone Slab Panel (reward_panel.png 1128x1436 -> 564x718 crisp 9-slice)
    rpanel = Image.open(V111 / "images/ui/reward_screen/reward_panel.png").convert("RGBA").resize((564, 718), Image.Resampling.LANCZOS)
    rpanel.save(ASSETS_UI / "reward_panel.png", optimize=True)
    # Deeper dark slate stone slab for outer studio containers so foreground cards pop cleanly
    rpanel_dark = apply_yiq_hsv(rpanel, 1.0, 0.92, 0.72)
    rpanel_dark.save(ASSETS_UI / "reward_panel_dark.png", optimize=True)

    # Vertical Wood/Stone Modal Popup (vanilla vertical_popup.tscn HSV(0.505, 1.0, 0.75))
    vpop = load_atlas_tres("images/atlases/ui_atlas.sprites/popup_vertical.tres")
    vpop = apply_yiq_hsv(vpop, 0.505, 1.0, 0.75).resize((537, 612), Image.Resampling.LANCZOS)
    vpop.save(ASSETS_UI / "popup_vertical_slate.png", optimize=True)

    # Authentic Full-Width Top Bar & Slot 9-Patch
    top_bar_raw = load_atlas_tres("images/atlases/ui_atlas.sprites/top_bar/top_bar.tres")
    top_bar_raw.save(ASSETS_UI / "top_bar_bg.png", optimize=True)
    top_slot = load_atlas_tres("images/atlases/ui_atlas.sprites/top_bar/top_bar_char_backdrop.tres")
    top_slot.save(ASSETS_UI / "top_bar_slot.png", optimize=True)

    # Authentic Hand-Painted Buttons (PNG for crisp 9-slice / full button skinning)
    rskip = Image.open(V111 / "images/ui/reward_screen/reward_skip_button.png").convert("RGBA")
    rskip.resize((276, 67), Image.Resampling.LANCZOS).save(ASSETS_UI / "reward_skip_button.png", optimize=True)

    proc_btn = load_atlas_tres("images/atlases/ui_atlas.sprites/proceed_button.tres")
    proc_btn.resize((262, 128), Image.Resampling.LANCZOS).save(ASSETS_UI / "proceed_button_9p.png", optimize=True)
    pop_ok = load_atlas_tres("images/atlases/ui_atlas.sprites/popup_confirm_button.tres")
    pop_ok.save(ASSETS_UI / "popup_confirm_btn.png", optimize=True)
    pop_no = load_atlas_tres("images/atlases/ui_atlas.sprites/popup_cancel_button.tres")
    pop_no.save(ASSETS_UI / "popup_cancel_btn.png", optimize=True)
    # Burnished antique gold cloth ribbon CTA & deep sea-teal ribbon CTA
    apply_yiq_hsv(pop_no, 0.115, 0.92, 1.18).save(ASSETS_UI / "btn_ribbon_gold.png", optimize=True)
    apply_yiq_hsv(pop_ok, 0.90, 0.92, 0.96).save(ASSETS_UI / "btn_ribbon_teal.png", optimize=True)

    # Pre-composited Chipped Stone Tabs (normal, cyan-glow active #B1F8FF, gold-glow active #EFC851)
    tab_base = Image.open(V111 / "images/packed/common_ui/settings_tab_selected.png").convert("RGBA").resize((258, 91), Image.Resampling.LANCZOS)
    tab_stroke = Image.open(V111 / "images/packed/common_ui/settings_tab_stroke.png").convert("RGBA").resize((258, 91), Image.Resampling.LANCZOS)
    tab_cyan = tint_multiply(tab_stroke, (177, 248, 255))
    tab_gold = tint_multiply(tab_stroke, (239, 200, 81))
    tab_cyan.save(ASSETS_UI / "settings_tab_cyan_stroke.png", optimize=True)
    tab_gold.save(ASSETS_UI / "settings_tab_gold_stroke.png", optimize=True)

    def compose_tab_glow(stroke_im: Image.Image, inner_v: float = 1.14) -> Image.Image:
        out = Image.new("RGBA", (270, 101), (0, 0, 0, 0))
        big = stroke_im.resize((266, 97), Image.Resampling.LANCZOS)
        out.alpha_composite(big, (2, 2))
        inner = apply_yiq_hsv(tab_base, 1.0, 1.05, inner_v).resize((254, 87), Image.Resampling.LANCZOS)
        out.alpha_composite(inner, (8, 7))
        return out

    compose_tab_glow(tab_cyan, 1.14).save(ASSETS_UI / "settings_tab_active_cyan.png", optimize=True)
    compose_tab_glow(tab_gold, 1.18).save(ASSETS_UI / "settings_tab_active_gold.png", optimize=True)
    apply_yiq_hsv(tab_base, 1.0, 0.85, 0.78).save(ASSETS_UI / "settings_tab_idle.png", optimize=True)

    # Event Button Octagon + Cyan Hover Glow + Emerald-Gold Endorsed Variant
    ev_btn = Image.open(V111 / "images/packed/common_ui/event_button.png").convert("RGBA")
    ev_out = Image.open(V111 / "images/packed/common_ui/event_button_outline.png").convert("RGBA")
    ev_glow_cyan = tint_multiply(ev_out, (120, 255, 254))
    ev_glow_cyan.save(ASSETS_UI / "event_button_glow.png", optimize=True)
    ev_endorsed = Image.new("RGBA", ev_out.size, (0, 0, 0, 0))
    ev_endorsed.alpha_composite(tint_multiply(ev_out, (239, 200, 81)), (0, 0))
    ev_endorsed.alpha_composite(apply_yiq_hsv(ev_btn, 0.94, 1.25, 1.12), (0, 1))
    ev_endorsed.save(ASSETS_UI / "event_button_endorsed.png", optimize=True)

    # Golden Ornamental Relic Inspect Frame & Keycap 9-Patch & Weathered Parchment Submenu Short
    shutil.copy2(V111 / "images/packed/inspect_relic_screen/relic_inspect_frame.png", ASSETS_UI / "relic_inspect_frame.png")
    shutil.copy2(V111 / "images/ui/keyboard_icon_ninepatch.png", ASSETS_UI / "keyboard_keycap.png")
    sub_short = Image.open(V111 / "images/packed/common_ui/submenu_panel_short.png").convert("RGBA")
    sub_short.resize((368, 495), Image.Resampling.LANCZOS).save(ASSETS_UI / "submenu_panel_short.png", optimize=True)

    # Authentic Seamless Full-Page Atmospheric Backdrop:
    # Glory midnight starry flagstones blended with soft warm amber Spire sky glow (zero seams!)
    glory_bg = Image.open(V111 / "images/rooms/glory/glory_00.png").convert("RGB").resize((1920, 1080), Image.Resampling.LANCZOS)
    mm_bot = Image.open(V111 / "animations/backgrounds/mainmenu/bottom/main_menu_bottom.png").convert("RGBA")
    clouds_crop = mm_bot.crop((400, 250, 3000, 1050)).resize((1920, 640), Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(radius=14))
    g_arr = np.asarray(glory_bg, dtype=np.float32) * 0.56
    c_arr = np.asarray(clouds_crop.convert("RGB"), dtype=np.float32)
    yy, xx = np.mgrid[0:1080, 0:1920]
    # Soft radial mist mask centered in upper-mid sky so zero rectangular edges ever appear
    rad = np.exp(-(((xx[:640, :] - 960.0) / 760.0) ** 2 + ((yy[:640, :] - 180.0) / 340.0) ** 2))
    c_blend = (rad * 0.34)[..., None]
    g_arr[:640, :, :] = g_arr[:640, :, :] * (1.0 - c_blend) + c_arr * c_blend
    # Gentle edge vignette into deep Spire teal-obsidian
    dx = (xx - 960.0) / 1140.0
    dy = (yy - 420.0) / 800.0
    vig = np.clip(1.0 - 0.32 * (dx * dx + dy * dy), 0.55, 1.0)[..., None]
    final_bg = np.clip(g_arr * vig, 0, 255).astype(np.uint8)
    Image.fromarray(final_bg, "RGB").save(ASSETS_UI / "bg_spire_sky.webp", "WEBP", quality=82, method=5)

    glory_arr = np.clip(np.asarray(glory_bg, dtype=np.float32) * 0.48, 0, 255).astype(np.uint8)
    Image.fromarray(glory_arr, "RGB").save(ASSETS_UI / "bg_glory_flagstone.webp", "WEBP", quality=80, method=5)

    # Native 32x32 Spire Mouse Cursors (PNG for CSS cursor: url(...))
    for src_cur, dst_cur in [
        ("images/packed/common_ui/cursor_default.png", "cur_default.png"),
        ("images/packed/common_ui/cursor_tilted.png", "cur_pointer.png"),
        ("images/packed/common_ui/cursor_quill.png", "cur_quill.png"),
    ]:
        Image.open(V111 / src_cur).convert("RGBA").resize((32, 32), Image.Resampling.LANCZOS).save(ASSETS_UI / dst_cur, optimize=True)

    # Direct UI panels, buttons & ornaments
    direct_copies = [
        ("images/packed/common_ui/event_button.png", "event_button.png"),
        ("images/packed/common_ui/event_button_outline.png", "event_button_outline.png"),
        ("images/packed/common_ui/ancient_event_option_button.png", "ancient_event_option_button.png"),
        ("images/packed/common_ui/submenu_panel.png", "submenu_panel.png"),
        ("images/packed/common_ui/settings_tab_selected.png", "settings_tab_selected.png"),
        ("images/packed/common_ui/settings_tab_stroke.png", "settings_tab_stroke.png"),
        ("images/packed/common_ui/cursor_quill.png", "cursor_quill.png"),
        ("images/packed/common_ui/bestiary_pointer.png", "bestiary_pointer.png"),
        ("images/ui/reward_screen/reward_banner.png", "reward_banner.png"),
        ("images/ui/reward_screen/reward_item_button.png", "reward_item_button.png"),
        ("images/ui/combat/combat_reticle.png", "combat_reticle.png"),
        ("images/ui/combat/combat_nameplate_background.png", "combat_nameplate_background.png"),
        ("images/ui/main_menu/submenu_bestiary.png", "submenu_bestiary.png"),
        ("images/ui/main_menu/submenu_card_library.png", "submenu_card_library.png"),
    ]
    for src_rel, dst_name in direct_copies:
        im = Image.open(V111 / src_rel).convert("RGBA")
        if dst_name.endswith(".png") and dst_name in ("hover_tip.png", "event_button.png", "event_button_outline.png", "ancient_event_option_button.png", "submenu_panel.png", "settings_tab_selected.png", "settings_tab_stroke.png", "reward_banner.png", "reward_item_button.png", "combat_reticle.png", "combat_nameplate_background.png"):
            if dst_name == "reward_banner.png":
                im = im.resize((750, 135), Image.Resampling.LANCZOS)
            elif dst_name == "settings_tab_selected.png":
                im = im.resize((258, 91), Image.Resampling.LANCZOS)
            im.save(ASSETS_UI / dst_name, optimize=True)
        else:
            save_webp(fit_square_or_width(im, 160, 160), ASSETS_UI / dst_name.replace(".png", ".webp"), quality=90)

    # 100% Authentic Hand-Painted Game Icons (zero Unicode emojis anywhere in the UI!)
    direct_game_icons = [
        ("images/ui/emote/thumb_up.png", "ico_thumb_up.webp", 56, None),
        ("images/ui/emote/thumb_down.png", "ico_thumb_down.webp", 56, None),
        ("images/ui/emote/exclaim.png", "ico_exclaim.webp", 56, None),
        ("images/ui/emote/heart.png", "ico_heart_emote.webp", 56, None),
        ("images/packed/common_ui/cursor_quill.png", "ico_quill.webp", 56, None),
        ("images/packed/common_ui/cursor_inspect.png", "ico_search.webp", 56, None),
        ("images/ui/combat/block.png", "ico_shield.webp", 56, None),
        ("images/ui/language_warning.png", "ico_warn.webp", 40, None),
        ("images/packed/main_menu/delete_button.png", "ico_trash.webp", 56, None),
        ("images/ui/main_menu/patch_notes_icon.png", "ico_scroll.webp", 64, None),
        ("images/packed/statistics_screen/stats_achievements.png", "ico_medal.webp", 64, None),
        ("images/packed/statistics_screen/stats_cards.png", "ico_cards.webp", 64, None),
        ("images/packed/statistics_screen/stats_swords.png", "ico_swords.webp", 64, None),
        ("images/packed/statistics_screen/stats_questionmark.png", "ico_question.webp", 64, None),
        ("images/packed/common_ui/settings_tiny_left_arrow.png", "ico_arrow_left.webp", 48, None),
        ("images/packed/common_ui/settings_tiny_right_arrow.png", "ico_arrow_right.webp", 48, None),
        ("images/packed/common_ui/notification_dot2.png", "ico_dot.webp", 32, None),
    ]
    for src_rel, out_name, sz, tint_rgb in direct_game_icons:
        im = Image.open(V111 / src_rel).convert("RGBA")
        if tint_rgb:
            im = tint_alpha_solid(im, tint_rgb)
        save_webp(fit_square_or_width(im, sz, sz), ASSETS_UI / out_name, quality=92)

    # Dropdown caret rotated 90 deg clockwise from little_arrow.png (which points right)
    caret_im = Image.open(V111 / "images/packed/common_ui/little_arrow.png").convert("RGBA").rotate(-90, expand=True)
    save_webp(fit_square_or_width(caret_im, 32, 32), ASSETS_UI / "ico_caret_down.webp", quality=92)

    # Energy Star tinted antique gold (#EFC851) for featured/sparkle icon
    estar = Image.open(V111 / "images/ui/combat/energy_star.png").convert("RGBA")
    estar_gold = apply_yiq_hsv(estar, 0.56, 1.05, 1.05)
    save_webp(fit_square_or_width(estar_gold, 56, 56), ASSETS_UI / "ico_star_gold.webp", quality=92)

    # Authentic Speech Bubble Icon composited from dialogue_nine_patch + dialogue_tail
    sb = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    sb_body = tint_multiply(dlg.resize((108, 78), Image.Resampling.LANCZOS), (242, 232, 206))
    sb_tail = tint_multiply(Image.open(V111 / "images/ui/dialogue_tail.png").convert("RGBA").resize((30, 34), Image.Resampling.LANCZOS), (242, 232, 206))
    # Subtle dark outline shadow behind speech bubble
    sb_shadow_body = tint_alpha_solid(sb_body, (16, 26, 32))
    sb_shadow_tail = tint_alpha_solid(sb_tail, (16, 26, 32))
    for ox, oy in ((-3, 0), (3, 0), (0, -3), (0, 3), (2, 4)):
        sb.alpha_composite(sb_shadow_body, (10 + ox, 14 + oy))
        sb.alpha_composite(sb_shadow_tail, (26 + ox, 80 + oy))
    sb.alpha_composite(sb_body, (10, 14))
    sb.alpha_composite(sb_tail, (26, 80))
    save_webp(fit_square_or_width(sb, 56, 56), ASSETS_UI / "ico_comment.webp", quality=92)

    # Glowing Lightbulb cropped cleanly from ftue_popup.png with dark stone flood-keyed out cleanly
    ftue = Image.open(V111 / "images/ftue/ftue_popup.png").convert("RGBA").crop((30, 22, 72, 72))
    fa = np.asarray(ftue, dtype=np.float32).copy()
    # Keep warm lightbulb glow/glass/base + dark ink rim immediately bordering warm yellow; drop cool slate-blue stone
    warmth = fa[..., 0] - fa[..., 2]  # bulb is warm gold/yellow/orange; stone is cool blue-teal (R < B)
    lum = 0.299 * fa[..., 0] + 0.587 * fa[..., 1] + 0.114 * fa[..., 2]
    is_bulb = (warmth > 8.0) | (lum < 34.0) | (lum > 155.0)
    # Remove isolated corner slate pixels via flood-fill from border
    h_f, w_f = is_bulb.shape
    visited = np.zeros((h_f, w_f), dtype=bool)
    stack = [(y, x) for y in range(h_f) for x in (0, w_f - 1)] + [(y, x) for y in (0, h_f - 1) for x in range(w_f)]
    while stack:
        cy, cx = stack.pop()
        if cy < 0 or cy >= h_f or cx < 0 or cx >= w_f or visited[cy, cx]:
            continue
        if not is_bulb[cy, cx]:
            visited[cy, cx] = True
            stack.extend([(cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)])
    fa[visited, 3] = 0.0
    bulb = Image.fromarray(fa.astype(np.uint8), "RGBA")
    save_webp(fit_square_or_width(bulb, 48, 48), ASSETS_UI / "ico_tip.webp", quality=92)

    # Atlas sprites (buttons, icons, map markers)
    atlas_icons = [
        ("images/atlases/ui_atlas.sprites/confirm_button.tres", "confirm_button.webp", 160, None),
        ("images/atlases/ui_atlas.sprites/proceed_button.tres", "proceed_button.webp", 220, None),
        ("images/atlases/ui_atlas.sprites/back_button.tres", "back_button.webp", 160, None),
        ("images/atlases/ui_atlas.sprites/compendium.tres", "compendium.webp", 128, None),
        ("images/atlases/ui_atlas.sprites/checkbox_ticked.tres", "checkbox_ticked.webp", 64, None),
        ("images/atlases/ui_atlas.sprites/checkbox_unticked.tres", "checkbox_unticked.webp", 64, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_ascension.tres", "top_bar_ascension.webp", 72, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_deck.tres", "top_bar_deck.webp", 72, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_map.tres", "top_bar_map.webp", 72, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_settings.tres", "top_bar_settings.webp", 72, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_gold.tres", "ico_gold.webp", 56, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_heart.tres", "ico_heart.webp", 56, None),
        ("images/atlases/ui_atlas.sprites/top_bar/top_bar_floor.tres", "ico_floor.webp", 56, None),
        ("images/atlases/compressed.sprites/confirm_button_tick.tres", "ico_tick_green.webp", 48, (151, 213, 148)),
        ("images/atlases/compressed.sprites/confirm_button_tick.tres", "ico_tick_gold.webp", 48, (239, 200, 81)),
        ("images/atlases/compressed.sprites/back_button_x.tres", "ico_close_x.webp", 48, (255, 246, 226)),
        ("images/atlases/compressed.sprites/back_button_x.tres", "ico_close_red.webp", 48, (239, 133, 132)),
        ("images/atlases/compressed.sprites/map/map_elite_outline.tres", "map_elite.webp", 72, (239, 200, 81)),
        ("images/atlases/compressed.sprites/map/map_monster_outline.tres", "map_monster.webp", 72, (214, 224, 232)),
        ("images/atlases/compressed.sprites/map/map_rest_outline.tres", "map_rest.webp", 72, (242, 165, 92)),
        ("images/atlases/compressed.sprites/map/map_chest_outline.tres", "map_chest.webp", 72, (239, 200, 81)),
        ("images/atlases/compressed.sprites/map/map_shop_outline.tres", "map_shop.webp", 72, (151, 213, 148)),
    ]
    for tres_rel, out_name, sz, tint_rgb in atlas_icons:
        im = load_atlas_tres(tres_rel)
        if tint_rgb:
            im = tint_alpha_solid(im, tint_rgb)
        save_webp(fit_square_or_width(im, sz, sz), ASSETS_UI / out_name, quality=90)

    # Use crisp hand-painted golden "?" icon for map_unknown.webp (instead of solid circle outline knockout)
    q_im = Image.open(V111 / "images/packed/statistics_screen/stats_questionmark.png").convert("RGBA")
    save_webp(fit_square_or_width(q_im, 72, 72), ASSETS_UI / "map_unknown.webp", quality=92)

    # Pre-tinted authentic STS2 Card Frames (exact card.tscn 300x422 ratio!)
    pool_to_mat = {
        "ironclad": "card_frame_red_mat",
        "silent": "card_frame_green_mat",
        "defect": "card_frame_blue_mat",
        "colorless": "card_frame_colorless_mat",
    }
    rarity_mats = [
        ("common", "card_banner_common_mat"),
        ("uncommon", "card_banner_uncommon_mat"),
        ("rare", "card_banner_rare_mat"),
        ("event", "card_banner_event_mat"),
        ("status", "card_banner_status_mat"),
        ("quest", "card_banner_quest_mat"),
    ]
    rarity_hsvs = {r: load_card_material_hsv(mat, "banners") for r, mat in rarity_mats}

    for kind in ("attack", "skill", "power"):
        raw_frame = load_atlas_tres(f"images/atlases/ui_atlas.sprites/card/card_frame_{kind}_s.tres").resize((300, 422), Image.Resampling.LANCZOS)
        for pool, mat in pool_to_mat.items():
            hsv = load_card_material_hsv(mat, "frames")
            tinted = apply_yiq_hsv(raw_frame, *hsv)
            save_webp(tinted, ASSETS_CARDS_UI / f"frame_{kind}_{pool}.webp", quality=88)
        raw_pb = load_atlas_tres(f"images/atlases/ui_atlas.sprites/card/card_portrait_border_{kind}_s.tres").resize((275, 210), Image.Resampling.LANCZOS)
        save_webp(raw_pb, ASSETS_CARDS_UI / f"pborder_{kind}.webp", quality=88)
        for rarity, hsv in rarity_hsvs.items():
            save_webp(apply_yiq_hsv(raw_pb, *hsv), ASSETS_CARDS_UI / f"pborder_{kind}_{rarity}.webp", quality=88)

    # Quest & Ancient card frames
    q_raw = load_atlas_tres("images/atlases/ui_atlas.sprites/card/card_frame_quest_s.tres").resize((300, 422), Image.Resampling.LANCZOS)
    save_webp(apply_yiq_hsv(q_raw, *load_card_material_hsv("card_frame_quest_mat", "frames")), ASSETS_CARDS_UI / "frame_quest.webp", quality=88)
    anc_raw = load_atlas_tres("images/atlases/ui_atlas.sprites/card/card_frame_ancient_s.tres").resize((300, 422), Image.Resampling.LANCZOS)
    save_webp(anc_raw, ASSETS_CARDS_UI / "frame_ancient.webp", quality=88)

    # Card banners & type plaques tinted by rarity (exact NCard.cs: Banner, PortraitBorder, AND TypePlaque share BannerMaterial!)
    ban_raw = load_atlas_tres("images/atlases/ui_atlas.sprites/card/card_banner.tres").resize((327, 83), Image.Resampling.LANCZOS)
    plaque_raw = Image.open(V111 / "images/ui/cards/card_portrait_border_plaque2.png").convert("RGBA").resize((90, 44), Image.Resampling.LANCZOS)
    save_webp(plaque_raw, ASSETS_CARDS_UI / "plaque.webp", quality=90)
    for rarity, hsv in rarity_hsvs.items():
        save_webp(apply_yiq_hsv(ban_raw, *hsv), ASSETS_CARDS_UI / f"banner_{rarity}.webp", quality=88)
        save_webp(apply_yiq_hsv(plaque_raw, *hsv), ASSETS_CARDS_UI / f"plaque_{rarity}.webp", quality=90)
    anc_ban = load_atlas_tres("images/atlases/ui_atlas.sprites/card/ancient_banner.tres").resize((327, 83), Image.Resampling.LANCZOS)
    save_webp(anc_ban, ASSETS_CARDS_UI / "banner_ancient.webp", quality=88)
    save_webp(plaque_raw, ASSETS_CARDS_UI / "plaque_ancient.webp", quality=90)

    # Energy orbs & unplayable icon
    for ekey in ("colorless", "ironclad", "silent", "defect", "quest"):
        eim = load_atlas_tres(f"images/atlases/ui_atlas.sprites/card/energy_{ekey}.tres").resize((68, 68), Image.Resampling.LANCZOS)
        save_webp(eim, ASSETS_CARDS_UI / f"energy_{ekey}.webp", quality=90)
    unp = load_atlas_tres("images/atlases/ui_atlas.sprites/card/card_unplayable_icon.tres").resize((52, 52), Image.Resampling.LANCZOS)
    save_webp(unp, ASSETS_CARDS_UI / "unplayable.webp", quality=90)


# ---------------------------------------------------------------------------
# Step 2: Convert & Subset Official STS2 Fonts to WOFF2
# ---------------------------------------------------------------------------

def collect_cjk_charset(zhs_tables: dict[str, dict[str, str]]) -> set[int]:
    chars: set[str] = set()
    # All ASCII printable
    for cp in range(0x20, 0x7F):
        chars.add(chr(cp))
    # All characters from all 17 mod ZHS tables
    for tbl in zhs_tables.values():
        for val in tbl.values():
            chars.update(val)
    # Common CJK punctuation, symbols & arrows
    chars.update("，。、；：？！“”‘’（）【】《》〈〉—…·～＋－×÷＝≤≥≠→←↑↓★☆✦◇◈●○◎✓✕▲▼▶◀①②③④⑤⑥⑦⑧⑨⑩「」『』｜％　")
    # GB2312 Level-1 common Simplified Chinese Hanzi (3,755 chars: 0xB0A1..0xD7F9)
    for b1 in range(0xB0, 0xD8):
        for b2 in range(0xA1, 0xFF):
            if b1 == 0xD7 and b2 > 0xF9:
                break
            try:
                ch = bytes([b1, b2]).decode("gb2312")
                chars.add(ch)
            except UnicodeDecodeError:
                pass
    return {ord(c) for c in chars if ord(c) >= 0x20}


def build_fonts(zhs_tables: dict[str, dict[str, str]]) -> None:
    print("[2/4] Converting & subsetting official STS2 fonts to WOFF2...")
    ASSETS_FONTS.mkdir(parents=True, exist_ok=True)
    from fontTools.subset import Options, Subsetter
    from fontTools.ttLib import TTFont

    # 1. Full Latin STS2 fonts -> WOFF2 (tiny!)
    latin_fonts = [
        ("kreon_bold.ttf", "kreon_bold.woff2"),
        ("kreon_regular.ttf", "kreon_regular.woff2"),
        ("spectral_bold.ttf", "spectral_bold.woff2"),
        ("source_code_pro_medium.ttf", "source_code_pro_medium.woff2"),
    ]
    for src_name, dst_name in latin_fonts:
        dst = ASSETS_FONTS / dst_name
        if dst.exists() and dst.stat().st_size > 5000:
            continue
        font = TTFont(str(V111 / "fonts" / src_name))
        font.flavor = "woff2"
        font.save(str(dst))
        font.close()

    # 2. Subset SourceHanSerifSC Bold & Medium to mod + GB2312 Level-1 Hanzi -> WOFF2
    unicodes = collect_cjk_charset(zhs_tables)
    print(f"      CJK subset glyph budget: {len(unicodes):,} codepoints (all mod text + GB2312 L1)")
    for src_rel, dst_name in [
        ("zhs/SourceHanSerifSC-Bold.otf", "source_han_serif_bold.woff2"),
        ("zhs/SourceHanSerifSC-Medium.otf", "source_han_serif_medium.woff2"),
    ]:
        dst = ASSETS_FONTS / dst_name
        if dst.exists() and dst.stat().st_size > 100000:
            print(f"      cached {dst_name} ({dst.stat().st_size / 1024:.1f} KB)")
            continue
        opts = Options()
        opts.flavor = "woff2"
        opts.desubroutinize = False
        opts.layout_features = ["kern", "liga", "palt"]
        font = TTFont(str(V111 / "fonts" / src_rel))
        subsetter = Subsetter(options=opts)
        subsetter.populate(unicodes=unicodes)
        subsetter.subset(font)
        font.save(str(dst))
        font.close()
        print(f"      wrote {dst_name} ({dst.stat().st_size / 1024:.1f} KB)")


# ---------------------------------------------------------------------------
# Step 3: Convert Mod Artwork to Compact WebP
# ---------------------------------------------------------------------------

def build_mod_art_assets() -> dict[str, dict[str, str]]:
    print("[3/4] Converting STS2_Things mod art to compact WebP...")
    art_index: dict[str, dict[str, str]] = {
        "boss_bgs": {},
        "boss_icons": {},
        "powers": {},
        "cards": {},
        "relics": {},
        "potions": {},
        "enchantments": {},
        "events": {},
    }

    # 10 Boss hero backdrops & gold-tinted map icons
    for b in BOSS_SPECS:
        slug = b["slug"]
        bg_src = MOD_IMAGES / b["bg"]
        bg_dst = ASSETS_MOD / "boss_bgs" / f"{slug}.webp"
        if not bg_dst.exists():
            im = Image.open(bg_src).convert("RGB")
            save_webp(cover_crop(im, 1120, 360, 0.50, 0.48), bg_dst, quality=80)
        art_index["boss_bgs"][slug] = f"/assets/mod/boss_bgs/{slug}.webp"

        ic_src = MOD_IMAGES / b["icon"]
        ic_dst = ASSETS_MOD / "boss_icons" / f"{slug}.webp"
        if not ic_dst.exists():
            im = Image.open(ic_src).convert("RGBA")
            im = tint_alpha_solid(im, (242, 206, 118))
            save_webp(fit_square_or_width(im, 144, 144), ic_dst, quality=90)
        art_index["boss_icons"][slug] = f"/assets/mod/boss_icons/{slug}.webp"

    # Powers (base non-_packed PNGs)
    pdir = MOD_IMAGES / "powers"
    for p in sorted(pdir.glob("*.png")):
        if p.stem.endswith("_packed"):
            continue
        key = p.stem.upper()
        dst = ASSETS_MOD / "powers" / f"{p.stem}.webp"
        if not dst.exists():
            save_webp(fit_square_or_width(Image.open(p).convert("RGBA"), 84, 84), dst, quality=86)
        art_index["powers"][key] = f"/assets/mod/powers/{p.stem}.webp"

    # Cards (all 63)
    for cid, meta in CARD_META.items():
        src = MOD_IMAGES / meta["portrait"]
        slug = cid.lower()
        dst = ASSETS_MOD / "cards" / f"{slug}.webp"
        if not dst.exists():
            im = Image.open(src).convert("RGBA")
            if meta.get("isAncient"):
                im = fit_square_or_width(im, 214, 300)
            else:
                im = fit_square_or_width(im, 280, 213)
            save_webp(im, dst, quality=84)
        art_index["cards"][cid] = f"/assets/mod/cards/{slug}.webp"

    # Relics (38 base PNGs)
    for p in sorted((MOD_IMAGES / "relics").glob("*.png")):
        if p.stem.endswith("_packed"):
            continue
        key = p.stem.upper()
        dst = ASSETS_MOD / "relics" / f"{p.stem}.webp"
        if not dst.exists():
            save_webp(fit_square_or_width(Image.open(p).convert("RGBA"), 112, 112), dst, quality=88)
        art_index["relics"][key] = f"/assets/mod/relics/{p.stem}.webp"

    # Potions (38 large PNGs)
    for p in sorted((MOD_IMAGES / "potions" / "large").glob("*.png")):
        key = p.stem.upper()
        dst = ASSETS_MOD / "potions" / f"{p.stem}.webp"
        if not dst.exists():
            save_webp(fit_square_or_width(Image.open(p).convert("RGBA"), 112, 112), dst, quality=88)
        art_index["potions"][key] = f"/assets/mod/potions/{p.stem}.webp"

    # Enchantments (9)
    for p in sorted((MOD_IMAGES / "enchantments").glob("*.png")):
        key = p.stem.upper()
        dst = ASSETS_MOD / "enchantments" / f"{p.stem}.webp"
        if not dst.exists():
            save_webp(fit_square_or_width(Image.open(p).convert("RGBA"), 112, 112), dst, quality=88)
        art_index["enchantments"][key] = f"/assets/mod/enchantments/{p.stem}.webp"

    # Events (80 mod illustrations cropped cleanly around left diorama cx=0.30, cy=0.50!)
    for p in sorted((MOD_IMAGES / "events").glob("*.png")):
        key = p.stem.upper()
        dst = ASSETS_MOD / "events" / f"{p.stem}.webp"
        if not dst.exists():
            im = Image.open(p).convert("RGB")
            w, h = im.size
            if w >= 2400 and w / h > 1.9:
                # Official 3440x1616 STS2 event layout puts the painted diorama around x=0.08..0.52!
                crop = im.crop((int(w * 0.05), int(h * 0.05), int(w * 0.54), int(h * 0.94)))
                im = cover_crop(crop, 440, 276, 0.50, 0.50)
            else:
                im = cover_crop(im, 440, 276, 0.50, 0.50)
            save_webp(im, dst, quality=80)
        art_index["events"][key] = f"/assets/mod/events/{p.stem}.webp"

    # Vanilla fallback for THINGS_ROBBERY_FAKE_MERCHANT (shop rug / merchant)
    rob_dst = ASSETS_MOD / "events" / "things_robbery_fake_merchant.webp"
    if not rob_dst.exists():
        cand = V111 / "images/events/shop_rug.png"
        if not cand.exists():
            cands = list((V111 / "images/rooms/merchant").glob("*.png"))
            cand = cands[0] if cands else None
        if cand and cand.exists():
            save_webp(cover_crop(Image.open(cand).convert("RGB"), 440, 276, 0.5, 0.5), rob_dst, quality=80)
            art_index["events"]["THINGS_ROBBERY_FAKE_MERCHANT"] = "/assets/mod/events/things_robbery_fake_merchant.webp"
    else:
        art_index["events"]["THINGS_ROBBERY_FAKE_MERCHANT"] = "/assets/mod/events/things_robbery_fake_merchant.webp"

    return art_index


# ---------------------------------------------------------------------------
# Step 4: Build 100%-Verified 4,336-Key Catalog JSON
# ---------------------------------------------------------------------------

def human_field_label(table: str, key: str) -> tuple[str, str]:
    """Return (role, Chinese human-readable label) for any localization key."""
    if table == "powers":
        suffix = key.split(".", 1)[1] if "." in key else key
        mapping = {
            "title": ("title", "能力名称"),
            "description": ("description", "图鉴/基础说明"),
            "smartDescription": ("smartDescription", "战斗内动态悬浮说明"),
            "activeDescription": ("smartDescription", "激活态说明"),
            "activeMultiDescription": ("smartDescription", "激活态（多人）说明"),
            "activePendingDescription": ("smartDescription", "双态叠加说明"),
            "pendingDescription": ("smartDescription", "待触发态说明"),
            "robustDescription": ("smartDescription", "丰盛态说明"),
            "witheredDescription": ("smartDescription", "枯萎态说明"),
            "dormantDescription": ("smartDescription", "休眠态说明"),
            "revivingDescription": ("smartDescription", "重构复活态说明"),
            "ghostHandDescription": ("smartDescription", "鬼手态说明"),
            "litDescription": ("smartDescription", "持灯态说明"),
            "unlitDescription": ("smartDescription", "熄灯态说明"),
            "daylightDescription": ("smartDescription", "白昼态说明"),
            "duskDescription": ("smartDescription", "黄昏态说明"),
            "dawnDescription": ("smartDescription", "破晓过渡说明"),
            "eclipseDescription": ("smartDescription", "日食态说明"),
            "starryOpenDescription": ("smartDescription", "星夜开篇说明"),
            "starryDescription": ("smartDescription", "星夜画风说明"),
            "collageDescription": ("smartDescription", "拼贴画风说明"),
            "picassoDescription": ("smartDescription", "立体画风说明"),
            "inkwashDescription": ("smartDescription", "水墨画风说明"),
            "aeroDescription": ("smartDescription", "千禧画风说明"),
            "maximalistDescription": ("smartDescription", "极繁画风说明"),
            "asciiDescription": ("smartDescription", "字符画风说明"),
            "realismDescription": ("smartDescription", "现实画风说明"),
            "prototypeDescription": ("smartDescription", "原型态说明"),
        }
        return mapping.get(suffix, ("extra", f"扩展字段 ({suffix})"))
    if table == "afflictions":
        suffix = key.split(".", 1)[1] if "." in key else key
        if suffix == "title":
            return ("title", "附着名称")
        if suffix == "description":
            return ("description", "附着悬浮框说明")
        if suffix == "extraCardText":
            return ("extraCardText", "卡面附加简短文案")
        return ("extra", f"附着扩展 ({suffix})")
    if table == "cards":
        suffix = key.split(".", 1)[1] if "." in key else key
        return ("title", "卡牌名称") if suffix == "title" else ("description", "卡牌效果描述")
    if table == "relics":
        suffix = key.split(".", 1)[1] if "." in key else key
        return {
            "title": ("title", "遗物名称"),
            "description": ("description", "遗物效果描述"),
            "flavor": ("flavor", "遗物风味斜体文案"),
        }.get(suffix, ("extra", f"遗物扩展 ({suffix})"))
    if table == "potions":
        suffix = key.split(".", 1)[1] if "." in key else key
        return ("title", "药水名称") if suffix == "title" else ("description", "药水效果描述")
    if table == "enchantments":
        suffix = key.split(".", 1)[1] if "." in key else key
        return {
            "title": ("title", "附魔名称"),
            "description": ("description", "附魔效果说明"),
            "extraCardText": ("extraCardText", "卡面附魔标签"),
        }.get(suffix, ("extra", suffix))
    if table == "encounters":
        suffix = key.split(".", 1)[1] if "." in key else key
        return ("title", "遭遇战名称") if suffix == "title" else ("loss", "战败提示文本")
    if table == "monsters":
        suffix = key.split(".", 1)[1] if "." in key else key
        if suffix == "name":
            return ("title", "怪物名称")
        if suffix.startswith("moves."):
            mv = suffix.split(".")[1]
            return ("move", f"招式名 ({mv})")
        if suffix.startswith("formName."):
            fm = suffix.split(".")[1]
            return ("form", f"画风形态名 ({fm})")
        if "dialogue" in suffix.lower() or "speech" in suffix.lower() or "talk" in suffix.lower():
            return ("dialogue", f"战斗台词 ({suffix})")
        return ("extra", f"怪物文本 ({suffix})")
    if table == "ascension":
        return ("ascension", "进阶恐惧强化说明（Dread）")
    if table == "intents":
        suffix = key.split(".", 1)[1] if "." in key else key
        return {"title": ("title", "意图标题"), "label": ("label", "意图数字标签"), "description": ("description", "意图悬浮说明")}.get(suffix, ("extra", suffix))
    if table == "intentgraph":
        if key.startswith("branch."):
            return ("branch", f"分支条件 ({key.split('.')[-1]})")
        tail = key.split(".")[-1]
        if "lbl_" in tail:
            return ("intentgraph", f"阶段标签 ({tail})")
        return ("intentgraph", f"意图图注解 ({tail})")
    if table == "events":
        parts = key.split(".")
        if len(parts) == 2 and parts[1] == "title":
            return ("title", "事件标题")
        if len(parts) >= 4 and parts[1] == "pages":
            page = parts[2]
            if parts[3] == "description":
                return ("event_page", f"页面正文 · {page}")
            if len(parts) >= 6 and parts[3] == "options":
                opt = parts[4]
                field = parts[5]
                return ("event_option_title" if field == "title" else "event_option_desc", f"选项 [{page} / {opt}] · {'标题' if field == 'title' else '描述'}")
        return ("event_extra", f"事件文本 ({'.'.join(parts[1:])})")
    if table == "settings_ui":
        return ("settings", f"配置界面 ({key})")
    if table == "acts":
        return ("act", f"章节文本 ({key})")
    if table == "rest_site_ui":
        return ("rest_site", f"火堆选项 ({key})")
    if table == "merchant_room":
        return ("merchant", f"商店文本 ({key})")
    if table == "card_reward_ui":
        return ("ui", f"选牌界面 ({key})")
    return ("text", key)


def parse_intentgraph_monster_map() -> dict[str, set[str]]:
    """Parse STS2_Things/intentgraph.json to map each localization/intentgraph key -> monster class names."""
    ig_struct = json.loads((MOD_ROOT / "STS2_Things" / "intentgraph.json").read_text(encoding="utf-8"))
    key_to_monsters: dict[str, set[str]] = defaultdict(set)

    def walk(obj, mon_short: str):
        if isinstance(obj, dict):
            for k, v in obj.items():
                if isinstance(v, str) and (v.startswith("things.") or v.startswith("branch.")):
                    key_to_monsters[v].add(mon_short)
                else:
                    walk(v, mon_short)
        elif isinstance(obj, list):
            for it in obj:
                walk(it, mon_short)

    for full_name, spec in ig_struct.items():
        short = full_name.split(".")[-1]
        walk(spec, short)
    return key_to_monsters


def camel_to_upper_snake(name: str) -> str:
    s1 = re.sub(r"(.)([A-Z][a-z]+)", r"\1_\2", name)
    return re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", s1).upper()


def build_catalog(zhs_tables: dict[str, dict[str, str]], eng_tables: dict[str, dict[str, str]], art_index: dict[str, dict[str, str]]) -> dict:
    print("[4/4] Building 100%-coverage 4,336-key catalog.json...")

    claimed: set[tuple[str, str]] = set()
    entries: list[dict] = []
    groups: list[dict] = []
    zones: list[dict] = []

    ig_key_to_monsters = parse_intentgraph_monster_map()

    def add_group(
        zone_id: str,
        sub_section: str,
        group_id: str,
        title: str,
        subtitle: str,
        kind: str,
        key_pairs: list[tuple[str, str]],
        art: str | None = None,
        meta: dict | None = None,
        is_internal: bool = False,
    ) -> None:
        eids = []
        for tbl, k in key_pairs:
            if (tbl, k) in claimed:
                continue
            if k not in zhs_tables[tbl]:
                continue
            claimed.add((tbl, k))
            eid = f"{tbl}::{k}"
            zhs_val = zhs_tables[tbl][k]
            eng_val = eng_tables[tbl][k]
            role, label = human_field_label(tbl, k)
            vars_found = sorted(set(VAR_TOKEN_RE.findall(zhs_val)))
            tags_found = sorted(set(BBCODE_TAG_RE.findall(zhs_val)))
            entries.append({
                "id": eid,
                "table": tbl,
                "key": k,
                "zoneId": zone_id,
                "groupId": group_id,
                "subSection": sub_section,
                "role": role,
                "label": label,
                "zhs": zhs_val,
                "eng": eng_val,
                "vars": vars_found,
                "tags": tags_found,
                "isInternal": is_internal,
            })
            eids.append(eid)
        if not eids:
            return
        groups.append({
            "id": group_id,
            "zoneId": zone_id,
            "subSection": sub_section,
            "title": title,
            "subtitle": subtitle,
            "kind": kind,
            "art": art,
            "meta": meta or {},
            "isInternal": is_internal,
            "entryIds": eids,
        })

    def keys_with_prefix(table: str, prefix: str) -> list[tuple[str, str]]:
        # Prioritize title -> description -> smartDescription -> flavor -> others
        prio = {"title": 0, "name": 0, "description": 1, "smartDescription": 2, "extraCardText": 3, "flavor": 4}
        matched = [k for k in zhs_tables[table] if k == prefix or k.startswith(prefix + ".")]
        def sort_key(k: str):
            tail = k.split(".", 1)[1] if "." in k else ""
            return (prio.get(tail, 50), k)
        return [(table, k) for k in sorted(matched, key=sort_key)]

    def add_entity_groups(zone_id: str, spec: dict, group_prefix: str = "") -> None:
        # 1. Encounter
        for enc in spec.get("encounters", []):
            title = zhs_tables["encounters"].get(f"{enc}.title", enc)
            en_title = eng_tables["encounters"].get(f"{enc}.title", "")
            add_group(zone_id, "encounter", f"{group_prefix}enc-{enc}", f"遭遇 · {title}", en_title, "encounter", keys_with_prefix("encounters", enc))
        # 2. Ascension (Dread)
        for asc_k in spec.get("ascension", []):
            add_group(zone_id, "ascension", f"{group_prefix}asc-{asc_k}", "进阶恐惧强化（Dread）", asc_k, "ascension", [("ascension", asc_k)], art="/assets/ui/top_bar_ascension.webp")
        # 3. Monsters
        for mon in spec.get("monsters", []):
            title = zhs_tables["monsters"].get(f"{mon}.name", mon)
            en_title = eng_tables["monsters"].get(f"{mon}.name", "")
            add_group(zone_id, "monsters", f"{group_prefix}mon-{mon}", title, en_title, "monster", keys_with_prefix("monsters", mon))
        # 4. Powers
        for pwr in spec.get("powers", []):
            title = zhs_tables["powers"].get(f"{pwr}.title", pwr)
            en_title = eng_tables["powers"].get(f"{pwr}.title", "")
            art = art_index["powers"].get(pwr)
            is_int = pwr in HIDDEN_INTERNAL_POWERS
            add_group(zone_id, "powers", f"{group_prefix}pwr-{pwr}", title, en_title + (" · 内部隐藏能力" if is_int else ""), "power", keys_with_prefix("powers", pwr), art=art, is_internal=is_int)
        # 5. Afflictions
        for aff in spec.get("afflictions", []):
            title = zhs_tables["afflictions"].get(f"{aff}.title", aff)
            en_title = eng_tables["afflictions"].get(f"{aff}.title", "")
            add_group(zone_id, "afflictions", f"{group_prefix}aff-{aff}", title, f"{en_title} · 卡牌附着（Affliction）", "affliction", keys_with_prefix("afflictions", aff), meta={"isAffliction": True})
        # 6. Custom Intents (e.g. Vakuu Backlash)
        for it in spec.get("intents", []):
            title = zhs_tables["intents"].get(f"{it}.title", it)
            en_title = eng_tables["intents"].get(f"{it}.title", "")
            add_group(zone_id, "intents", f"{group_prefix}int-{it}", f"专属意图 · {title}", en_title, "intent", keys_with_prefix("intents", it))
        # 7. Derivative / Boss Cards
        for cid in spec.get("cards", []):
            title = zhs_tables["cards"].get(f"{cid}.title", cid)
            en_title = eng_tables["cards"].get(f"{cid}.title", "")
            cmeta = dict(CARD_META.get(cid, {}))
            cmeta["cardId"] = cid
            add_group(zone_id, "cards", f"{group_prefix}crd-{cid}", title, en_title, "card", keys_with_prefix("cards", cid), art=art_index["cards"].get(cid), meta=cmeta)

    # ---------------- A. 10 CONTINUOUS BOSS ZONES ----------------
    for b in BOSS_SPECS:
        zid = b["id"]
        add_entity_groups(zid, b)

        # IntentGraph entries belonging to this Boss
        ig_keys = []
        boss_classes = set(b["igClasses"])
        for k in sorted(zhs_tables["intentgraph"]):
            if ("intentgraph", k) in claimed:
                continue
            if any(k.startswith(pref) for pref in b["igKeyPrefixes"]) or (ig_key_to_monsters.get(k, set()) & boss_classes):
                ig_keys.append(("intentgraph", k))
        if ig_keys:
            add_group(zid, "intentgraph", f"ig-{b['slug']}", f"意图状态机注解（IntentGraph2 · {len(ig_keys)} 项）", "战斗内/图鉴意图图分支与注释", "intentgraph", ig_keys, art="/assets/ui/map_elite.webp")

        # Settings UI entries belonging to this Boss
        set_keys = [("settings_ui", k) for k in sorted(zhs_tables["settings_ui"]) if k.startswith(b["settingsPrefix"])]
        if set_keys:
            add_group(zid, "settings", f"cfg-{b['slug']}", f"模组配置项（{len(set_keys)} 项）", "设置界面中的首领开关与权重说明", "settings", set_keys, art="/assets/ui/top_bar_settings.webp")

        zones.append({
            "id": zid,
            "navGroup": b["navGroup"],
            "kind": "boss",
            "title": b["title"],
            "subtitle": b["enTitle"],
            "actBadge": b["actBadge"],
            "accent": b["accent"],
            "heroBg": art_index["boss_bgs"][b["slug"]],
            "icon": art_index["boss_icons"][b["slug"]],
        })

    # ---------------- B. ENCOUNTER & ELITE ZONES ----------------
    for ez in ENCOUNTER_ZONES:
        zid = ez["id"]
        for cl in ez["clusters"]:
            sub = cl["id"]
            # Group each cluster continuously!
            add_entity_groups(zid, cl, group_prefix=f"{sub}__")
            # Attach IntentGraph keys matching any monster in this cluster
            mon_classes = set()
            for mon_id in cl.get("monsters", []):
                # Build class name candidates from THINGS_X_Y -> ThingsXY
                camel = "".join(p.capitalize() for p in mon_id.split("_"))
                mon_classes.add(camel)
            ig_keys = []
            for k in sorted(zhs_tables["intentgraph"]):
                if ("intentgraph", k) in claimed:
                    continue
                if ig_key_to_monsters.get(k, set()) & mon_classes:
                    ig_keys.append(("intentgraph", k))
            if ig_keys:
                add_group(zid, sub, f"{sub}__ig", f"{cl['title']} · 意图图注解 ({len(ig_keys)} 项)", "IntentGraph2", "intentgraph", ig_keys, art="/assets/ui/map_monster.webp")

        # Put all remaining Journey props + unclaimed intentgraph monster notes into encounters-props
        if zid == "encounters-props":
            prop_prefixes = sorted({k.split(".", 1)[0] for k in zhs_tables["monsters"] if ("monsters", k) not in claimed})
            if prop_prefixes:
                # Split into 3 tidy groups: Parallel Car, Corridor Props, Train Props & Pickups
                buckets = defaultdict(list)
                for pref in prop_prefixes:
                    if "PARALLEL_CAR" in pref:
                        buckets["并行装甲车厢炮台与部件"].extend(keys_with_prefix("monsters", pref))
                    elif "CORRIDOR" in pref:
                        buckets["征程长廊战场物件"].extend(keys_with_prefix("monsters", pref))
                    elif "TRAIN" in pref:
                        buckets["海滨铁道战场物件"].extend(keys_with_prefix("monsters", pref))
                    elif "FLOOR_PICKUP" in pref:
                        buckets["地面拾取物"].extend(keys_with_prefix("monsters", pref))
                    else:
                        buckets["其他战场地物与怪物文本"].extend(keys_with_prefix("monsters", pref))
                for idx, (btitle, bkeys) in enumerate(buckets.items()):
                    add_group(zid, "props", f"props-grp-{idx}", btitle, f"monsters.json · {len(bkeys)} 项", "monster", bkeys)

            rem_ig = [("intentgraph", k) for k in sorted(zhs_tables["intentgraph"]) if ("intentgraph", k) not in claimed]
            if rem_ig:
                add_group(zid, "intentgraph-rem", "ig-remaining", f"其余遭遇意图图注解（{len(rem_ig)} 项）", "IntentGraph2 通用或共享注释", "intentgraph", rem_ig, art="/assets/ui/map_monster.webp")

        zones.append({
            "id": zid,
            "navGroup": "encounters",
            "kind": "encounters",
            "title": ez["title"],
            "subtitle": ez["enTitle"],
            "actBadge": ez["actBadge"],
            "accent": ez["accent"],
            "icon": "/assets/ui/map_elite.webp" if "journey" in zid or "depths" in zid else "/assets/ui/map_monster.webp",
        })

    # ---------------- C. CARDS / RELICS / POTIONS / ENCHANTMENTS ----------------
    # Remaining Playable, Event & Quest Cards + card-owned powers
    card_zone = "cards-playable-event"
    card_powers = {
        "THINGS_DESTROY_EVIDENCE": ["THINGS_DESTROY_EVIDENCE_POWER"],
        "THINGS_REUSE": ["THINGS_REUSE_POWER"],
        "THINGS_BOUND_FOLIO": ["THINGS_MARGIN_WARD_POWER", "THINGS_INK_VOLLEY_POWER", "THINGS_LIVING_ERRATA_POWER"],
    }
    rem_card_ids = sorted({k.split(".", 1)[0] for k in zhs_tables["cards"] if ("cards", k) not in claimed})
    pool_order = {"ironclad": 0, "silent": 1, "defect": 2, "event": 3, "quest": 4, "token": 5}
    rem_card_ids.sort(key=lambda cid: (pool_order.get(CARD_META.get(cid, {}).get("pool", "token"), 9), cid))
    for cid in rem_card_ids:
        cmeta = dict(CARD_META.get(cid, {}))
        cmeta["cardId"] = cid
        sub = cmeta.get("pool", "other")
        title = zhs_tables["cards"].get(f"{cid}.title", cid)
        en_title = eng_tables["cards"].get(f"{cid}.title", "")
        add_group(card_zone, sub, f"crd-{cid}", title, en_title, "card", keys_with_prefix("cards", cid), art=art_index["cards"].get(cid), meta=cmeta)
        for pwr in card_powers.get(cid, []):
            ptitle = zhs_tables["powers"].get(f"{pwr}.title", pwr)
            pen = eng_tables["powers"].get(f"{pwr}.title", "")
            add_group(card_zone, sub, f"pwr-{pwr}", f"{title} · 附带能力：{ptitle}", pen, "power", keys_with_prefix("powers", pwr), art=art_index["powers"].get(pwr))

    zones.append({
        "id": card_zone,
        "navGroup": "items",
        "kind": "cards",
        "title": "职业 · 事件 · 任务牌",
        "subtitle": "Playable, Event & Quest Cards",
        "actBadge": "卡牌图鉴（Boss/精英衍生牌已归入对应首领与遭遇分区）",
        "accent": "#e0b35e",
        "icon": "/assets/ui/submenu_card_library.webp",
    })

    # Relics (38)
    relic_zone = "relics-all"
    relic_ids = sorted({k.split(".", 1)[0] for k in zhs_tables["relics"]})
    relic_ids.sort(key=lambda r: (0 if r in NEOW_RELICS else (1 if r in QUEST_RELICS else 2), r))
    for rid in relic_ids:
        sub = "neow" if rid in NEOW_RELICS else ("quest" if rid in QUEST_RELICS else "event")
        sub_lbl = {"neow": "涅奥开局遗物", "quest": "任务锻造遗物", "event": "奇遇事件遗物"}[sub]
        title = zhs_tables["relics"].get(f"{rid}.title", rid)
        en_title = eng_tables["relics"].get(f"{rid}.title", "")
        add_group(relic_zone, sub, f"rel-{rid}", title, f"{en_title} · {sub_lbl}", "relic", keys_with_prefix("relics", rid), art=art_index["relics"].get(rid), meta={"pool": sub})

    zones.append({
        "id": relic_zone,
        "navGroup": "items",
        "kind": "relics",
        "title": "遗物陈列（38 件）",
        "subtitle": "Neow, Quest & Event Relics",
        "actBadge": "含效果描述与风味文案",
        "accent": "#d9b468",
        "icon": "/assets/ui/map_chest.webp",
    })

    # Potions (38) + potion-owned powers
    potion_zone = "potions-all"
    potion_powers = {"THINGS_QUICKSILVER_DROP": "THINGS_QUICKSILVER_DROP_POWER", "THINGS_SHARED_KETTLE": "THINGS_SHARED_KETTLE_POWER"}
    potion_ids = sorted({k.split(".", 1)[0] for k in zhs_tables["potions"]})
    def potion_bucket(pid: str) -> tuple[int, str, str]:
        if pid in POTION_POOLS["Shared"]:
            return (0, "shared", "通用药水池")
        for idx, cls in enumerate(["Ironclad", "Silent", "Defect", "Necrobinder", "Regent"], start=1):
            if pid in POTION_POOLS[cls]:
                cn = {"Ironclad": "铁甲战士", "Silent": "静默猎手", "Defect": "故障机器人", "Necrobinder": "亡灵契约师", "Regent": "储君"}[cls]
                return (idx, cls.lower(), f"{cn}专属药水")
        if pid.startswith("THINGS_COCKTAIL_"):
            return (6, "cocktail", "星光吧台特调")
        return (7, "event", "事件专属药水")
    potion_ids.sort(key=lambda p: (potion_bucket(p)[0], p))
    for pid in potion_ids:
        _, sub, sub_lbl = potion_bucket(pid)
        title = zhs_tables["potions"].get(f"{pid}.title", pid)
        en_title = eng_tables["potions"].get(f"{pid}.title", "")
        add_group(potion_zone, sub, f"pot-{pid}", title, f"{en_title} · {sub_lbl}", "potion", keys_with_prefix("potions", pid), art=art_index["potions"].get(pid), meta={"pool": sub})
        if pid in potion_powers:
            pwr = potion_powers[pid]
            ptitle = zhs_tables["powers"].get(f"{pwr}.title", pwr)
            add_group(potion_zone, sub, f"pwr-{pwr}", f"{title} · 附带状态：{ptitle}", eng_tables["powers"].get(f"{pwr}.title", ""), "power", keys_with_prefix("powers", pwr), art=art_index["powers"].get(pwr))

    zones.append({
        "id": potion_zone,
        "navGroup": "items",
        "kind": "potions",
        "title": "药水与特调（38 瓶）",
        "subtitle": "Shared, Class & Starlight Bar Car Potions",
        "actBadge": "含 12 款星光吧台特调",
        "accent": "#6fd1c4",
        "icon": "/assets/ui/map_shop.webp",
    })

    # Enchantments (9)
    ench_zone = "enchantments-all"
    for eid in sorted({k.split(".", 1)[0] for k in zhs_tables["enchantments"]}):
        title = zhs_tables["enchantments"].get(f"{eid}.title", eid)
        en_title = eng_tables["enchantments"].get(f"{eid}.title", "")
        add_group(ench_zone, "enchantments", f"encm-{eid}", title, en_title, "enchantment", keys_with_prefix("enchantments", eid), art=art_index["enchantments"].get(eid))

    zones.append({
        "id": ench_zone,
        "navGroup": "items",
        "kind": "enchantments",
        "title": "卡牌附魔（9 种）",
        "subtitle": "Card Enchantments",
        "actBadge": "附魔效果与卡面徽记",
        "accent": "#c89adb",
        "icon": "/assets/ui/compendium.webp",
    })

    # ---------------- D. 81 EVENTS BY ACT ----------------
    event_zone_defs = [
        ("events-act1", "第一幕奇遇事件（15 个）", "Act I: Shared · Overgrowth · Underdocks", "第一幕事件", "#87c995"),
        ("events-act2", "第二幕奇遇事件（28 个）", "Act II: Hive · The Depths", "第二幕事件", "#6ec5d8"),
        ("events-act3-corridor", "第三幕荣耀 & 长廊事件（22 个）", "Act III: Glory · Journey Corridor", "第三幕长廊事件", "#d8a962"),
        ("events-act3-train-shared", "第三幕铁道 & 通用/联机事件（16 个）", "Act III Train · Co-op · All-Act Shared", "铁道与通用事件", "#6aa8d8"),
    ]
    for grp_key, (ezid, sub_lbl, ev_list) in EVENT_GROUPS_MAP.items():
        for evid in ev_list:
            title = zhs_tables["events"].get(f"{evid}.title", evid)
            en_title = eng_tables["events"].get(f"{evid}.title", "")
            # Order event keys naturally: title -> INITIAL description -> INITIAL options -> other pages
            raw_keys = [k for k in zhs_tables["events"] if k == evid or k.startswith(evid + ".")]
            def ev_sort(k: str):
                parts = k.split(".")
                if len(parts) == 2 and parts[1] == "title":
                    return (0, "", 0, "")
                if len(parts) >= 4 and parts[1] == "pages":
                    p = parts[2]
                    p_ord = 1 if p == "INITIAL" else 2
                    f_ord = 0 if parts[3] == "description" else (1 if len(parts) >= 6 and parts[5] == "title" else 2)
                    return (p_ord, p, f_ord, k)
                return (3, "", 0, k)
            ordered = [("events", k) for k in sorted(raw_keys, key=ev_sort)]
            add_group(ezid, grp_key, f"ev-{evid}", title, f"{en_title} · {sub_lbl}", "event", ordered, art=art_index["events"].get(evid), meta={"subLabel": sub_lbl})

    for ezid, etitle, esub, ebadge, eacc in event_zone_defs:
        zones.append({
            "id": ezid,
            "navGroup": "events",
            "kind": "events",
            "title": etitle,
            "subtitle": esub,
            "actBadge": ebadge,
            "accent": eacc,
            "icon": "/assets/ui/map_unknown.webp",
        })

    # ---------------- E. ACTS / REST / SHOP / SETTINGS UI + ANY REMAINING ----------------
    sys_zone = "ui-acts-settings"
    add_group(sys_zone, "acts", "sys-acts", "章节与地图路线说明（acts.json）", "深处、征程、铁道双路线与进阶地图悬浮提示", "ui", [("acts", k) for k in sorted(zhs_tables["acts"])], art="/assets/ui/top_bar_map.webp")
    add_group(sys_zone, "rest-shop", "sys-rest", "火堆休息处选项（rest_site_ui.json）", "借来余烬、锻星、机械雀上弦/超频", "ui", [("rest_site_ui", k) for k in sorted(zhs_tables["rest_site_ui"])], art="/assets/ui/map_rest.webp")
    add_group(sys_zone, "rest-shop", "sys-merchant", "商店与选牌界面（merchant_room / card_reward_ui）", "快问快答遗物位、退货回单与返利对话", "ui", [("merchant_room", k) for k in sorted(zhs_tables["merchant_room"])] + [("card_reward_ui", k) for k in sorted(zhs_tables["card_reward_ui"])], art="/assets/ui/map_shop.webp")

    # Split remaining settings_ui into clean functional groups
    rem_settings = [k for k in sorted(zhs_tables["settings_ui"]) if ("settings_ui", k) not in claimed]
    set_buckets = [
        ("settings-crossroad", "联机横路投票 HUD · 启动公告 · F2 反馈面板", lambda k: k.startswith(("THINGS_CROSSROAD_", "THINGS_STARTUP_", "THINGS_PAUSE_"))),
        ("settings-cfg-panel", "模组可视化设置面板（THINGS_CFG_*）", lambda k: k.startswith("THINGS_CFG_")),
        ("settings-toggles", "章节 / 遭遇 / 事件 / 药水 / 遗物开关项（STS2_THINGS-*）", lambda k: True),
    ]
    used_set = set()
    for bid, btitle, pred in set_buckets:
        bkeys = [("settings_ui", k) for k in rem_settings if k not in used_set and pred(k)]
        used_set.update(k for _, k in bkeys)
        if bkeys:
            add_group(sys_zone, bid, bid, f"{btitle}（{len(bkeys)} 项）", "settings_ui.json", "settings", bkeys, art="/assets/ui/top_bar_settings.webp")

    # Catch-all safety net so NEVER a single key is dropped across all 17 tables!
    for tbl in ALL_17_TABLES:
        unclaimed = [(tbl, k) for k in sorted(zhs_tables[tbl]) if (tbl, k) not in claimed]
        if unclaimed:
            print(f"      [catch-all] routing {len(unclaimed)} remaining keys from {tbl}.json -> {sys_zone}")
            add_group(sys_zone, f"other-{tbl}", f"sys-other-{tbl}", f"其他 {tbl}.json 词条（{len(unclaimed)} 项）", tbl, "ui", unclaimed)

    zones.append({
        "id": sys_zone,
        "navGroup": "system",
        "kind": "system",
        "title": "章节 · 火堆 · 商店 · 设置界面",
        "subtitle": "Acts, Rest Site, Shop & Settings UI",
        "actBadge": "系统与全局界面",
        "accent": "#9bb3c7",
        "icon": "/assets/ui/top_bar_settings.webp",
    })

    # Compute per-zone counts & verify 100% exact 4,336-key parity
    zone_counts: dict[str, int] = defaultdict(int)
    zone_vis_counts: dict[str, int] = defaultdict(int)
    for e in entries:
        zone_counts[e["zoneId"]] += 1
        if not e["isInternal"]:
            zone_vis_counts[e["zoneId"]] += 1
    for z in zones:
        z["keyCount"] = zone_counts[z["id"]]
        z["visibleKeyCount"] = zone_vis_counts[z["id"]]

    expected_total = sum(len(t) for t in zhs_tables.values())
    assert len(entries) == expected_total, f"Coverage mismatch: catalog={len(entries)} vs disk={expected_total}"
    assert len(claimed) == expected_total, f"Duplicate/missing keys: claimed={len(claimed)} vs disk={expected_total}"

    # Verify every referenced /assets/... path exists in public/
    missing_assets = []
    for z in zones:
        for k in ("heroBg", "icon"):
            if z.get(k) and not (PUBLIC_DIR / z[k].lstrip("/")).exists():
                missing_assets.append(z[k])
    for g in groups:
        if g.get("art") and not (PUBLIC_DIR / g["art"].lstrip("/")).exists():
            missing_assets.append(g["art"])
    assert not missing_assets, f"Missing built assets: {missing_assets[:10]}"

    nav_groups = [
        {"id": "bosses-act1", "title": "第一幕首领（4 位）", "badge": "ACT I BOSSES"},
        {"id": "bosses-act2", "title": "第二幕首领（4 位）", "badge": "ACT II BOSSES"},
        {"id": "bosses-act3", "title": "第三幕首领（2 位）", "badge": "ACT III BOSSES"},
        {"id": "encounters", "title": "精英与常规遭遇", "badge": "ENCOUNTERS"},
        {"id": "items", "title": "卡牌 · 遗物 · 药水 · 附魔", "badge": "COMPENDIUM"},
        {"id": "events", "title": "81 奇遇事件", "badge": "EVENTS"},
        {"id": "system", "title": "章节与系统界面", "badge": "SYSTEM & UI"},
    ]

    attach_sample_vars(entries, zones, groups, zhs_tables, eng_tables)


    manifest = json.loads((MOD_ROOT / "STS2_Things.json").read_text(encoding="utf-8"))
    catalog = {
        "schemaVersion": 1,
        "generatedAt": datetime.now(timezone.utc).isoformat(),
        "modId": manifest.get("id", "STS2_Things"),
        "modVersion": manifest.get("version", "3.0.5"),
        "totalKeys": len(entries),
        "totalTables": len(ALL_17_TABLES),
        "tableCounts": {t: len(zhs_tables[t]) for t in ALL_17_TABLES},
        "navGroups": nav_groups,
        "zones": zones,
        "groups": groups,
        "entries": entries,
    }
    DATA_DIR.mkdir(parents=True, exist_ok=True)
    out_path = DATA_DIR / "catalog.json"
    raw_bytes = json.dumps(catalog, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    out_path.write_bytes(raw_bytes)
    gz_len = len(gzip.compress(raw_bytes, compresslevel=9))
    print(f"      wrote catalog.json: {len(entries):,} keys, {len(groups):,} visual groups, {len(zones)} zones | {len(raw_bytes)/1024:.1f} KB raw ({gz_len/1024:.1f} KB gzip)")
    return catalog


def _camel_to_upper_snake(name: str) -> str:
    s1 = re.sub(r"(.)([A-Z][a-z]+)", r"\1_\2", name)
    return re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", s1).upper()


def _clean_cs_num(val: str) -> str:
    val = val.strip().rstrip("mMfFdD")
    try:
        f = float(val)
        return str(int(round(f))) if abs(f - round(f)) < 1e-9 else str(f)
    except ValueError:
        return val


def extract_csharp_sample_vars() -> dict[str, dict[str, str]]:
    """Extract real per-entity DynamicVar values directly from STS2_Things C# sources."""
    cs_root = MOD_ROOT / "STS2_Things"
    global_consts: dict[str, str] = {}
    deferred_consts: list[tuple[str, str, str]] = []  # (cname, constName, rhs)
    class_entries: list[tuple[str, str, str]] = []  # (cname, baseClass, body)

    for cs in sorted(cs_root.rglob("*.cs")):
        txt = cs.read_text(encoding="utf-8", errors="ignore")
        matches = list(re.finditer(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)(?:\s*:\s*([A-Za-z_][A-Za-z0-9_]*))?", txt))
        for i, m in enumerate(matches):
            cname = m.group(1)
            base_cls = m.group(2) or ""
            start = m.start()
            end = matches[i + 1].start() if i + 1 < len(matches) else len(txt)
            body = txt[start:end]
            class_entries.append((cname, base_cls, body))

            for cm in re.finditer(r"\b(?:const|static\s+readonly)\s+(?:int|decimal|float|double)\s+([A-Za-z_]\w*)\s*=\s*([^;]+);", body):
                rhs = cm.group(2).strip()
                if re.fullmatch(r"-?\d+(?:\.\d+)?[mMfFdD]?", rhs):
                    global_consts[f"{cname}.{cm.group(1)}"] = _clean_cs_num(rhs)
                else:
                    deferred_consts.append((cname, cm.group(1), rhs))
            for cm in re.finditer(r"\b(?:const|static\s+readonly)\s+string\s+([A-Za-z_]\w*)\s*=\s*\"([^\"]+)\"\s*;", body):
                global_consts[f"{cname}.{cm.group(1)}"] = cm.group(2)
            for cm in re.finditer(r"\b(?:int|decimal)\s+([A-Za-z_]\w*)\s*=>\s*([-\d.]+)[mMfFdD]?\s*;", body):
                global_consts.setdefault(f"{cname}.{cm.group(1)}", _clean_cs_num(cm.group(2)))
            for cm in re.finditer(r"\b(?:int|decimal)\s+([A-Za-z_]\w*)\s*=>\s*AscensionHelper\.GetValueIfAscension\([^,]+,\s*([-\d.]+)[mMfFdD]?\s*,\s*([-\d.]+)[mMfFdD]?\s*\)", body):
                global_consts.setdefault(f"{cname}.{cm.group(1)}", _clean_cs_num(cm.group(3)))

    # 3-pass resolution for chained constants (e.g. DefaultThawPlays = ThingsMoonTotem.FrozenThawPlays)
    for _ in range(3):
        for cname, kname, rhs in deferred_consts:
            fkey = f"{cname}.{kname}"
            if fkey in global_consts:
                continue
            cleaned = re.sub(r"^\((?:int|decimal|float|double)\)\s*", "", rhs).strip()
            if cleaned in global_consts:
                global_consts[fkey] = global_consts[cleaned]
            elif f"{cname}.{cleaned}" in global_consts:
                global_consts[fkey] = global_consts[f"{cname}.{cleaned}"]

    def resolve_expr(cname: str, raw: str, local_consts: dict[str, str]) -> str | None:
        s = raw.strip()
        if s.startswith('"') and s.endswith('"'):
            return s[1:-1]
        if re.fullmatch(r"-?\d+(?:\.\d+)?[mMfFdD]?", s):
            return _clean_cs_num(s)
        if s in local_consts:
            return local_consts[s]
        if s in global_consts:
            return global_consts[s]
        m_cast = re.fullmatch(r"\((?:int|decimal|float|double)\)\s*([A-Za-z_][\w.]*)", s)
        if m_cast:
            return resolve_expr(cname, m_cast.group(1), local_consts)
        m_asc = re.search(r"AscensionHelper\.GetValueIfAscension\([^,]+,\s*([^,]+),\s*([^)]+)\)", s)
        if m_asc:
            return resolve_expr(cname, m_asc.group(2), local_consts)
        return None

    def resolve_key(cname: str, raw_key: str, local_consts: dict[str, str]) -> str | None:
        s = raw_key.strip()
        if s.startswith('"') and s.endswith('"'):
            return s[1:-1]
        if s in local_consts:
            return local_consts[s]
        if s in global_consts:
            return global_consts[s]
        return None

    single_var_ctors = {
        "DamageVar": "Damage",
        "BlockVar": "Block",
        "HealVar": "Heal",
        "GoldVar": "Gold",
        "CardsVar": "Cards",
        "EnergyVar": "Energy",
        "MaxHpVar": "MaxHp",
        "HpLossVar": "HpLoss",
        "ForgeVar": "Forge",
        "RepeatVar": "Repeat",
        "StarsVar": "Stars",
        "OstyDamageVar": "OstyDamage",
    }
    ctor_pat = "|".join(single_var_ctors.keys())

    by_class: dict[str, dict[str, str]] = {}
    base_map: dict[str, str] = {}
    entity_vars: dict[str, dict[str, str]] = {}

    for cname, base_cls, body in class_entries:
        if base_cls:
            base_map[cname] = base_cls
        local_consts = {k.split(".", 1)[1]: v for k, v in global_consts.items() if k.startswith(cname + ".")}
        found: dict[str, str] = {}

        for m in re.finditer(r"new\s+PowerVar<([A-Za-z_]\w*)>\s*\(([^)]+)\)", body):
            pcls = m.group(1)
            args = [a.strip() for a in m.group(2).split(",")]
            if len(args) == 1:
                v = resolve_expr(cname, args[0], local_consts)
                if v is not None:
                    found[pcls] = v
            elif len(args) >= 2:
                k = resolve_key(cname, args[0], local_consts)
                v = resolve_expr(cname, args[1], local_consts)
                if k and v is not None:
                    found[k] = v

        for m in re.finditer(rf"new\s+({ctor_pat})\s*\(([^)]+)\)", body):
            kind = m.group(1)
            args = [a.strip() for a in m.group(2).split(",")]
            k0 = resolve_key(cname, args[0], local_consts) if len(args) >= 2 and (args[0].startswith('"') or args[0].endswith("Key")) else None
            if k0:
                v = resolve_expr(cname, args[1], local_consts)
                if v is not None:
                    found[k0] = v
            else:
                v = resolve_expr(cname, args[0], local_consts)
                if v is not None:
                    found.setdefault(single_var_ctors[kind], v)

        for m in re.finditer(r"new\s+(?:IntVar|DynamicVar|DecimalVar|StringVar)\s*\(([^,)]+),\s*([^)]+)\)", body):
            k = resolve_key(cname, m.group(1), local_consts)
            v = resolve_expr(cname, m.group(2), local_consts)
            if k and v is not None:
                found[k] = v

        for m in re.finditer(r"\bnew\s*\(\s*(\"[^\"]+\"|[A-Za-z_]\w*Key)\s*,\s*([^,)]+)(?:,[^)]*)?\)", body):
            k = resolve_key(cname, m.group(1), local_consts)
            v = resolve_expr(cname, m.group(2), local_consts)
            if k and v is not None:
                found.setdefault(k, v)

        for m in re.finditer(r"\.Add\s*\(\s*\"([A-Za-z_]\w*)\"\s*,\s*([^,)]+)\)", body):
            v = resolve_expr(cname, m.group(2), local_consts)
            if v is not None:
                found.setdefault(m.group(1), v)

        for m in re.finditer(r"DynamicVars\[([^\]]+)\]\.BaseValue\s*=\s*([^;]+);", body):
            k = resolve_key(cname, m.group(1), local_consts)
            v = resolve_expr(cname, m.group(2), local_consts)
            if k and v is not None:
                found.setdefault(k, v)

        for m in re.finditer(r"PowerCmd\.Apply<([A-Za-z_]\w*)>\s*\([^,]+,\s*([^,]+),", body):
            p_id = _camel_to_upper_snake(m.group(1))
            v = resolve_expr(cname, m.group(2), local_consts)
            if v is not None and re.fullmatch(r"\d+(?:\.\d+)?", v):
                entity_vars.setdefault(p_id, {}).setdefault("Amount", v)

        by_class[cname] = found

    # Inherit base class vars (e.g. all 12 Starlight Cocktail potions inherit ThingsStarlightCocktailBase!)
    for cname in by_class:
        merged: dict[str, str] = {}
        chain = []
        cur = cname
        seen = set()
        while cur and cur not in seen:
            seen.add(cur)
            chain.append(cur)
            cur = base_map.get(cur, "")
        for ancestor in reversed(chain):
            merged.update(by_class.get(ancestor, {}))
        if not merged:
            continue
        eid_upper = _camel_to_upper_snake(cname)
        aliases = {eid_upper}
        for suf in ("_EVENT", "_CARD", "_RELIC", "_POTION", "_ENCHANTMENT"):
            if eid_upper.endswith(suf):
                aliases.add(eid_upper[:-len(suf)])
        for alias in aliases:
            entity_vars[alias] = {**entity_vars.get(alias, {}), **merged}

    return entity_vars


def attach_sample_vars(
    entries: list[dict],
    zones: list[dict],
    groups: list[dict],
    zhs_tables: dict[str, dict[str, str]],
    eng_tables: dict[str, dict[str, str]],
) -> None:
    """Attach accurate per-entry real C# & contextual sample vars (`sv` ZHS, `sve` ENG diffs)."""
    cs_vars = extract_csharp_sample_vars()
    zone_by_id = {z["id"]: z for z in zones}

    # Explicit OwnerName overrides for multi-face / non-boss powers
    owner_overrides: dict[str, tuple[str, str]] = {
        "powers::THINGS_LAMENT_SIGH_POWER.smartDescription": ("悲叹面", "Lament Face"),
        "powers::THINGS_TOWER_PIVOT_POWER.finalStandDescription": ("人面塔", "Human Face Tower"),
        "powers::THINGS_SNAIL_SHELL_POWER.smartDescription": ("晶壳蜗牛", "Crystal Snail"),
        "powers::THINGS_TOTAL_ECLIPSE_POWER.smartDescription": ("蚀日使徒", "Eclipse Herald"),
        "powers::THINGS_MISPRINT_TEMP_STRENGTH_POWER.smartDescription": ("错印小鬼", "Misprint Imp"),
        "powers::THINGS_QUICKSILVER_DROP_POWER.smartDescription": ("目标敌人", "the enemy"),
        "powers::THINGS_SHARED_KETTLE_POWER.smartDescription": ("该玩家", "this player"),
    }

    # Parse collaged scrap numbers directly from key suffixes like `allDamage4Weak1`, `block3Regen2`
    scrap_token_map = {
        "alldamage": "Damage",
        "damage": "Damage",
        "block": "Block",
        "weak": "Weak",
        "vulnerable": "Vulnerable",
        "regen": "Regen",
        "artifact": "Artifact",
        "draw": "Cards",
        "thorns": "Thorns",
        "plating": "Plating",
        "poison": "Poison",
        "strength": "Strength",
        "vigor": "Vigor",
        "heal": "Heal",
        "energy": "Energy",
        "nextturnenergy": "Energy",
        "blur": "Blur",
        "gold": "Gold",
    }

    resolved_refs = 0
    total_refs = 0
    for e in entries:
        vnames = [m.split(":")[0].strip() for m in re.findall(r"\{([^{}]+)\}", e["zhs"] + " " + e["eng"])]
        if not vnames:
            continue
        uniq_vnames = list(dict.fromkeys(vnames))
        prefix = e["key"].split(".")[0]
        src_vars = cs_vars.get(prefix, {})
        sv: dict[str, str] = {}
        sve: dict[str, str] = {}
        zone = zone_by_id.get(e["zoneId"])

        # Scrap key parser for THINGS_COLLAGED.scrap.*
        scrap_vars: dict[str, str] = {}
        if e["key"].startswith("THINGS_COLLAGED.scrap."):
            slug = e["key"].split(".")[-1]
            for sm in re.finditer(r"([A-Za-z]+?)(\d+)", slug):
                tok = sm.group(1).lower()
                if tok in scrap_token_map:
                    scrap_vars[scrap_token_map[tok]] = sm.group(2)

        for v in uniq_vnames:
            if v in ("IfUpgraded", "IsMultiplayer", "0", "1", "GoldIcon"):
                continue
            total_refs += 1
            if v == "OwnerName":
                if e["id"] in owner_overrides:
                    sv[v], sve[v] = owner_overrides[e["id"]]
                elif zone and zone.get("kind") == "boss":
                    sv[v] = zone["title"]
                    sve[v] = zone.get("subtitle") or zone["title"]
                else:
                    sv[v] = "自身"
                    sve[v] = "this creature"
                resolved_refs += 1
            elif v == "encounter":
                ez = zhs_tables.get("encounters", {}).get(f"{prefix}.title")
                ee = eng_tables.get("encounters", {}).get(f"{prefix}.title")
                if ez:
                    sv[v] = ez
                    sve[v] = ee or ez
                    resolved_refs += 1
            elif v == "event":
                ez = zhs_tables.get("events", {}).get(f"{prefix}.title")
                ee = eng_tables.get("events", {}).get(f"{prefix}.title")
                if ez:
                    sv[v] = ez
                    sve[v] = ee or ez
                    resolved_refs += 1
            elif v in scrap_vars:
                sv[v] = scrap_vars[v]
                resolved_refs += 1
            elif v in src_vars:
                sv[v] = src_vars[v]
                resolved_refs += 1

        if sv:
            e["sv"] = sv
        if sve:
            # Store only keys where ENG differs from ZHS
            diff_eng = {k: v for k, v in sve.items() if sv.get(k) != v}
            if diff_eng:
                e["sve"] = diff_eng

    print(f"      attached real C# & context sample vars: {resolved_refs}/{total_refs} var slots resolved from source.")


def main() -> None:
    ui_only = "--ui-only" in sys.argv[1:]
    build_vanilla_ui_assets()
    if ui_only:
        files = [p for p in ASSETS_UI.rglob("*") if p.is_file()]
        tot_bytes = sum(p.stat().st_size for p in files)
        print(f"DONE (--ui-only): assets/ui/ has {len(files)} files, {tot_bytes / (1024 * 1024):.2f} MiB total.")
        return

    zhs_tables = {t: json.loads((LOC_ZHS / f"{t}.json").read_text(encoding="utf-8")) for t in ALL_17_TABLES}
    eng_tables = {t: json.loads((LOC_ENG / f"{t}.json").read_text(encoding="utf-8")) for t in ALL_17_TABLES}
    for t in ALL_17_TABLES:
        assert set(zhs_tables[t]) == set(eng_tables[t]), f"ZHS/ENG parity mismatch in {t}.json"

    if "--skip-fonts" not in sys.argv[1:]:
        build_fonts(zhs_tables)
    art_index = build_mod_art_assets()
    build_catalog(zhs_tables, eng_tables, art_index)

    # Total public/ footprint summary
    files = [p for p in PUBLIC_DIR.rglob("*") if p.is_file()]
    tot_bytes = sum(p.stat().st_size for p in files)
    print(f"DONE: public/ has {len(files)} files, {tot_bytes / (1024 * 1024):.2f} MiB total.")


if __name__ == "__main__":
    main()
