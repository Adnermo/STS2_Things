using System;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;

namespace STS2_Things.Audio;

/// <summary>
/// Centralized custom SFX catalog and preload manifest for STS2_Things.
/// Extensionless stems auto-select random -01..NN variants via NativeSfxPlayer's
/// isolated presentation RNG (never touches combat/run RNG; multiplayer deterministic).
/// </summary>
public static class ThingsSfx
{
    // --- Minigames & Shared UI ---
    public const string UiClick = "res://sfx/minigames/ui_click";
    public const string PlinkoTick = "res://sfx/minigames/plinko_tick";
    public const string PlinkoDrop = "res://sfx/minigames/plinko_drop";
    public const string PlinkoPeg = "res://sfx/minigames/plinko_peg";
    public const string PlinkoBumper = "res://sfx/minigames/plinko_bumper";
    public const string ClamDrop = "res://sfx/minigames/clam_drop";
    public const string ClamClamp = "res://sfx/minigames/clam_clamp";
    public const string ClamSlip = "res://sfx/minigames/clam_slip";
    public const string ClamWinch = "res://sfx/minigames/clam_winch";
    public const string BilgeProbe = "res://sfx/minigames/bilge_probe";
    public const string BilgeFlood = "res://sfx/minigames/bilge_flood";
    public const string BilgeFlag = "res://sfx/minigames/bilge_flag";
    public const string BilgeMine = "res://sfx/minigames/bilge_mine";
    public const string LoomRuneStep1 = "res://sfx/minigames/loom_rune_step-01.wav";
    public const string LoomRuneStep2 = "res://sfx/minigames/loom_rune_step-02.wav";
    public const string LoomRuneStep3 = "res://sfx/minigames/loom_rune_step-03.wav";
    public const string LoomRuneStep4 = "res://sfx/minigames/loom_rune_step-04.wav";
    public const string LoomUndo = "res://sfx/minigames/loom_undo";
    public const string LoomWeave = "res://sfx/minigames/loom_weave";
    public const string CauldronCountdown = "res://sfx/minigames/cauldron_countdown";
    public const string CauldronGong = "res://sfx/minigames/cauldron_gong";
    public const string CauldronGrab = "res://sfx/minigames/cauldron_grab";
    public const string CauldronMiss = "res://sfx/minigames/cauldron_miss";
    public const string RpsPump = "res://sfx/minigames/rps_pump";
    public const string RpsReveal = "res://sfx/minigames/rps_reveal";
    public const string MinigameLose = "res://sfx/minigames/minigame_lose";

    // --- Approved Events ---
    public const string EventVendingDispense = "res://sfx/events/event_vending_clunk-01.wav";
    public const string EventVendingKick = "res://sfx/events/event_vending_clunk-02.wav";
    public const string EventScissorsSnip = "res://sfx/events/event_scissors_snip";
    public const string EventElectricZap = "res://sfx/events/event_electric_zap";
    public const string EventStoneDoor = "res://sfx/events/event_stone_door";
    public const string EventCoinScale = "res://sfx/events/event_coin_scale";
    public const string InkmawInkDrench = "res://sfx/abyssal_inkmaw/inkmaw_ink_drench";
    public const string InkmawInkWash = "res://sfx/abyssal_inkmaw/inkmaw_ink_wash";
    public const string CardInkWash = "res://sfx/vfx/card_ink_wash";
    public const string GravetideGoop = "res://sfx/bosses/gravetide_goop";
    public const string MycoPulse = "res://sfx/monsters/myco_pulse";
    public const string StoneCrumble = "res://sfx/monsters/stone_crumble";
    public const string TrainMgShot = "res://sfx/monsters/train_mg_shot";
    public const string TrainCarWreck = "res://sfx/monsters/train_car_wreck";
    public const string TrainCarShift = "res://sfx/monsters/train_car_shift";
    public const string TrainTurretAim = "res://sfx/monsters/train_turret_aim";
    public const string RailChestHover = "res://sfx/journey/rail_chest_hover";
    public const string RailChestOpen = "res://sfx/journey/rail_chest_open";
    public const string CorridorChestHover = "res://sfx/journey/corridor_chest_hover";
    public const string CorridorChestOpen = "res://sfx/journey/corridor_chest_open";
    public const string IceCellarRugOpen = "res://sfx/journey/ice_cellar_rug_open";
    public const string IceCellarRugClose = "res://sfx/journey/ice_cellar_rug_close";
    public const string IceCellarIceBreak = "res://sfx/journey/ice_cellar_ice_break";
    public const string IceCellarAmbience = "res://sfx/journey/ice_cellar_ambience.wav";
    public const string CorridorShopRugOpen = "res://sfx/journey/corridor_shop_rug_open";
    public const string CorridorShopRugClose = "res://sfx/journey/corridor_shop_rug_close";
    public const string CorridorShopPurchase = "res://sfx/journey/corridor_shop_purchase";
    public const string CorridorShopAmbience = "res://sfx/journey/corridor_shop_ambience.wav";

    public static void Play(string resPath, float volumeDb = 6f, bool allowCombatEnding = false)
    {
        NativeSfxPlayer.Play(resPath, volumeDb: volumeDb, allowCombatEnding: allowCombatEnding);
    }

    public static void PlayUi(string resPath, float volumeDb = 4f)
    {
        NativeSfxPlayer.Play(resPath, volumeDb: volumeDb, allowCombatEnding: true);
    }

    public static void PlayForLocal(Player? owner, string resPath, float volumeDb = 4.5f)
    {
        if (owner == null || LocalContext.IsMe(owner))
            NativeSfxPlayer.Play(resPath, volumeDb: volumeDb, allowCombatEnding: true);
    }

    public static string GetLoomRuneStepPath(int stepIndex1Based)
    {
        return Math.Clamp(stepIndex1Based, 1, 4) switch
        {
            1 => LoomRuneStep1,
            2 => LoomRuneStep2,
            3 => LoomRuneStep3,
            _ => LoomRuneStep4,
        };
    }

    public static readonly string[] PlinkoAssetPaths =
    [
        "res://sfx/minigames/ui_click-01.wav",
        "res://sfx/minigames/ui_click-02.wav",
        "res://sfx/minigames/plinko_tick-01.wav",
        "res://sfx/minigames/plinko_tick-02.wav",
        "res://sfx/minigames/plinko_drop-01.wav",
        "res://sfx/minigames/plinko_peg-01.wav",
        "res://sfx/minigames/plinko_peg-02.wav",
        "res://sfx/minigames/plinko_peg-03.wav",
        "res://sfx/minigames/plinko_bumper-01.wav",
        "res://sfx/minigames/plinko_bumper-02.wav",
    ];

    public static readonly string[] ClamClawAssetPaths =
    [
        "res://sfx/minigames/ui_click-01.wav",
        "res://sfx/minigames/ui_click-02.wav",
        "res://sfx/minigames/plinko_tick-01.wav",
        "res://sfx/minigames/plinko_tick-02.wav",
        "res://sfx/minigames/clam_drop-01.wav",
        "res://sfx/minigames/clam_clamp-01.wav",
        "res://sfx/minigames/clam_clamp-02.wav",
        "res://sfx/minigames/clam_slip-01.wav",
        "res://sfx/minigames/clam_winch-01.wav",
    ];

    public static readonly string[] BilgeSweepAssetPaths =
    [
        "res://sfx/minigames/ui_click-01.wav",
        "res://sfx/minigames/ui_click-02.wav",
        "res://sfx/minigames/plinko_tick-01.wav",
        "res://sfx/minigames/plinko_tick-02.wav",
        "res://sfx/minigames/bilge_probe-01.wav",
        "res://sfx/minigames/bilge_probe-02.wav",
        "res://sfx/minigames/bilge_flood-01.wav",
        "res://sfx/minigames/bilge_flag-01.wav",
        "res://sfx/minigames/bilge_flag-02.wav",
        "res://sfx/minigames/bilge_mine-01.wav",
    ];

    public static readonly string[] RuneLoomAssetPaths =
    [
        "res://sfx/minigames/ui_click-01.wav",
        "res://sfx/minigames/ui_click-02.wav",
        "res://sfx/minigames/plinko_tick-01.wav",
        "res://sfx/minigames/plinko_tick-02.wav",
        LoomRuneStep1,
        LoomRuneStep2,
        LoomRuneStep3,
        LoomRuneStep4,
        "res://sfx/minigames/loom_undo-01.wav",
        "res://sfx/minigames/loom_weave-01.wav",
    ];

    public static readonly string[] BronzeCauldronAssetPaths =
    [
        "res://sfx/minigames/ui_click-01.wav",
        "res://sfx/minigames/ui_click-02.wav",
        "res://sfx/minigames/cauldron_countdown-01.wav",
        "res://sfx/minigames/cauldron_gong-01.wav",
        "res://sfx/minigames/cauldron_grab-01.wav",
        "res://sfx/minigames/cauldron_grab-02.wav",
        "res://sfx/minigames/cauldron_miss-01.wav",
    ];

    public static readonly string[] MerchantRpsAssetPaths =
    [
        "res://sfx/minigames/ui_click-01.wav",
        "res://sfx/minigames/ui_click-02.wav",
        "res://sfx/minigames/rps_pump-01.wav",
        "res://sfx/minigames/rps_pump-02.wav",
        "res://sfx/minigames/rps_reveal-01.wav",
        "res://sfx/minigames/minigame_lose-01.wav",
    ];

    public static readonly string[] BlindCrabInkwellAssetPaths =
    [
        "res://sfx/abyssal_inkmaw/inkmaw_ink_drench-01.wav",
        "res://sfx/abyssal_inkmaw/inkmaw_ink_wash-01.wav",
        "res://sfx/abyssal_inkmaw/inkmaw_ink_wash-02.wav",
        "res://sfx/vfx/card_ink_wash-01.wav",
        "res://sfx/vfx/card_ink_wash-02.wav",
    ];

    public static readonly string[] CuttingItCloseAssetPaths =
    [
        "res://sfx/events/event_scissors_snip-01.wav",
        "res://sfx/events/event_scissors_snip-02.wav",
    ];

    public static readonly string[] GrudgeVendingMachineAssetPaths =
    [
        EventVendingDispense,
        EventVendingKick,
    ];

    public static readonly string[] MycelialBankAssetPaths =
    [
        "res://sfx/monsters/myco_pulse-01.wav",
        "res://sfx/monsters/myco_pulse-02.wav",
    ];

    public static readonly string[] OverstuffedBroodAssetPaths =
    [
        "res://sfx/bosses/gravetide_goop-01.wav",
        "res://sfx/bosses/gravetide_goop-02.wav",
    ];

    public static readonly string[] SpikedDoorAssetPaths =
    [
        "res://sfx/events/event_stone_door-01.wav",
        "res://sfx/monsters/stone_crumble-01.wav",
        "res://sfx/monsters/stone_crumble-02.wav",
        "res://sfx/events/event_coin_scale-01.wav",
        "res://sfx/events/event_coin_scale-02.wav",
    ];

    public static readonly string[] SpliceBoothAssetPaths =
    [
        "res://sfx/events/event_electric_zap-01.wav",
        "res://sfx/events/event_electric_zap-02.wav",
        "res://sfx/events/event_scissors_snip-01.wav",
        "res://sfx/events/event_scissors_snip-02.wav",
    ];

    public static readonly string[] JourneyRailChestAssetPaths =
    [
        "res://sfx/journey/rail_chest_hover-01.wav",
        "res://sfx/journey/rail_chest_hover-02.wav",
        "res://sfx/journey/rail_chest_open-01.wav",
        "res://sfx/journey/rail_chest_open-02.wav",
    ];

    public static readonly string[] JourneyCorridorChestAssetPaths =
    [
        "res://sfx/journey/corridor_chest_hover-01.wav",
        "res://sfx/journey/corridor_chest_hover-02.wav",
        "res://sfx/journey/corridor_chest_open-01.wav",
        "res://sfx/journey/corridor_chest_open-02.wav",
    ];

    public static readonly string[] JourneyRailIceCellarSfxAssetPaths =
    [
        "res://sfx/journey/ice_cellar_rug_open-01.wav",
        "res://sfx/journey/ice_cellar_rug_open-02.wav",
        "res://sfx/journey/ice_cellar_rug_close-01.wav",
        "res://sfx/journey/ice_cellar_rug_close-02.wav",
        "res://sfx/journey/ice_cellar_ice_break-01.wav",
        "res://sfx/journey/ice_cellar_ice_break-02.wav",
        IceCellarAmbience,
    ];

    public static readonly string[] JourneyCorridorShopSfxAssetPaths =
    [
        "res://sfx/journey/corridor_shop_rug_open-01.wav",
        "res://sfx/journey/corridor_shop_rug_open-02.wav",
        "res://sfx/journey/corridor_shop_rug_close-01.wav",
        "res://sfx/journey/corridor_shop_rug_close-02.wav",
        "res://sfx/journey/corridor_shop_purchase-01.wav",
        "res://sfx/journey/corridor_shop_purchase-02.wav",
        CorridorShopAmbience,
    ];
}
