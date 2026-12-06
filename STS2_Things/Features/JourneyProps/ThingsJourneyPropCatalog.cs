using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Audio;

namespace STS2_Things.Features.JourneyProps;

public enum JourneyPropSceneKind
{
    CorridorIntact = 0,
    CorridorWorn = 1,
    CorridorRuined = 2,
    TrainIntact = 3,
    TrainRuined = 4,
    SunAndMoonRuinedTrain = 5,
    TrainParallelForest = 6,
}

public enum JourneyCorridorLayoutVariant
{
    ThreePier01 = 0,
    FivePier02 = 1,
    ArchitectGate = 2,
}

public enum JourneyPropSceneFamily
{
    Corridor = 0,
    Train = 1,
}

public enum JourneyPropSizeTier
{
    Small = 0,
    Medium = 1,
    Large = 2,
}

public enum JourneyPropMaterial
{
    Wood = 0,
    Stone = 1,
    Metal = 2,
    Glass = 3,
    Fabric = 4,
    Ceramic = 5,
    Paper = 6,
}

public enum JourneyFloorPickupKind
{
    None = 0,
    RandomPotion = 1,
    GoldPouch = 2,
    EnergyCore = 3,
    TeaPot = 4,
    WaterPitcher = 5,
}

/// <summary>
/// Semantic architectural placement zones so every wall-flush fixture, column, window bench,
/// dining table, breach balustrade, carriage railing, and wall-mounted Spire painting snaps
/// onto its exact natural spot in the underlying room background plate.
/// </summary>
[Flags]
public enum JourneyPropPlacementZone
{
    None = 0,
    CorridorPier = 1 << 0,
    CorridorPierFlank = 1 << 1,
    CorridorWindowBay = 1 << 2,
    CorridorRubbleEdge = 1 << 3,
    CorridorFloorNiche = 1 << 4,

    TrainPillar = 1 << 5,
    TrainWindowBay = 1 << 6,
    TrainAisleFlank = 1 << 7,
    TrainRuinedWallRemnant = 1 << 8,
    TrainRuinedSeaEdge = 1 << 9,

    CorridorWallMount = 1 << 10,
    TrainWallMount = 1 << 11,
    CorridorWallMountFlat = 1 << 12,
}

public sealed record ThingsJourneyPropSpec(
    string Id,
    string LocKey,
    JourneyPropSceneFamily Family,
    JourneyPropSizeTier SizeTier,
    JourneyPropMaterial Material,
    int MinHp,
    int MaxHp,
    float NominalHeightPx,
    float ShadowWidthRatio,
    string TexturePath,
    JourneyFloorPickupKind GuaranteedDrop,
    bool IsFunctional,
    bool AllowRuined,
    float IntactWeight,
    float WornWeight,
    float RuinedWeight,
    float AmbientSurpriseGoldChance,
    Color DebrisPrimaryColor,
    Color DebrisSecondaryColor,
    Color FlashTint,
    JourneyPropPlacementZone AllowedZones,
    bool IsArchitecture = false,
    bool AllowFlipX = true,
    bool RequiresWallBacking = false,
    bool IsWallMounted = false,
    bool IsParallelTrainCar = false,
    int ParallelCarIndex = -1,
    int MachineGunDamage = 0,
    int MachineGunBaseHits = 0,
    int MachineGunAscensionHits = 0)
{
    public DamageSfxType DamageSfxType => Material switch
    {
        JourneyPropMaterial.Stone or JourneyPropMaterial.Ceramic => DamageSfxType.Stone,
        JourneyPropMaterial.Metal or JourneyPropMaterial.Glass => DamageSfxType.Armor,
        JourneyPropMaterial.Wood => DamageSfxType.Armor,
        JourneyPropMaterial.Fabric or JourneyPropMaterial.Paper => DamageSfxType.Fur,
        _ => DamageSfxType.Stone,
    };

    public float GetWeightForScene(JourneyPropSceneKind sceneKind)
    {
        if (sceneKind is JourneyPropSceneKind.CorridorRuined or JourneyPropSceneKind.TrainRuined or JourneyPropSceneKind.SunAndMoonRuinedTrain)
        {
            return AllowRuined ? RuinedWeight : 0f;
        }

        if (sceneKind == JourneyPropSceneKind.CorridorWorn)
            return WornWeight;

        return IntactWeight;
    }
}

public readonly record struct JourneyPropAnchorCandidate(
    Vector2 NominalLocalPos,
    JourneyPropSizeTier MaxSizeTier,
    JourneyPropPlacementZone Zone,
    bool PreferFlipX = false,
    float DepthScale = 1.0f,
    bool HasWallBacking = true);

/// <summary>
/// Authoritative catalog of the 31 pure 0-degree front-elevation destructible Act 3 Journey
/// architecture, wall-mounted non-cartoon STS2 gallery artworks, and props (18 Corridor + 13 Train),
/// 4 custom floor pickup sprites, pixel-audited background rubble/obstacle no-go rectangles,
/// and exact measured pier/window/wall-mount anchor sets in nominal 2764.8x1296.0 space.
/// </summary>
public static class ThingsJourneyPropCatalog
{
    public const string AssetDir = "res://images/rooms/journey_props/";

    public const string PickupGoldPouchTexture = AssetDir + "pickup_gold_pouch.png";
    public const string PickupEnergyCoreTexture = AssetDir + "pickup_energy_core.png";
    public const string PickupTeaPotTexture = AssetDir + "pickup_tea_pot.png";
    public const string PickupWaterPitcherTexture = AssetDir + "pickup_water_pitcher.png";

    public const string ParallelTurretIntactTexture = "res://images/rooms/journey_train/journey_train_parallel_turret.png";
    public const string ParallelTurretWreckedTexture = "res://images/rooms/journey_train/journey_train_parallel_turret_wrecked.png";

    public const int ParallelCarMinHp = 40;
    public const int ParallelCarMaxHp = 50;
    public const int ParallelCarMgDamage = 2;
    public const int ParallelCarMgBaseHits = 2;
    public const int ParallelCarMgAscensionHits = 3;

    public const int FunctionalGoldMin = 12;
    public const int FunctionalGoldMax = 20;
    public const int AmbientSurpriseGoldMin = 4;
    public const int AmbientSurpriseGoldMax = 6;
    public const int TeaPotHealAmount = 6;
    public const int WaterPitcherBlockAmount = 10;
    public const int EnergyCoreGainAmount = 1;

    private static readonly ThingsJourneyPropSpec[] AllProps =
    [
        // =========================================================================
        // CORRIDOR FUNCTIONAL REWARD PROPS (5, ALL 0° FRONT ELEVATION) — HP 18–36
        // =========================================================================
        new(
            Id: "corridor_potion_rack",
            LocKey: "THINGS_PROP_CORRIDOR_POTION_RACK",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Wood,
            MinHp: 26,
            MaxHp: 32,
            NominalHeightPx: 208f,
            ShadowWidthRatio: 0.92f,
            TexturePath: AssetDir + "corridor_potion_rack.png",
            GuaranteedDrop: JourneyFloorPickupKind.RandomPotion,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.0f,
            WornWeight: 1.0f,
            RuinedWeight: 0.95f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.55f, 0.39f, 0.25f),
            DebrisSecondaryColor: new Color(0.45f, 0.82f, 0.88f),
            FlashTint: new Color(1.0f, 0.95f, 0.85f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier | JourneyPropPlacementZone.CorridorPierFlank,
            IsArchitecture: false,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "corridor_coin_coffer",
            LocKey: "THINGS_PROP_CORRIDOR_COIN_COFFER",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Small,
            Material: JourneyPropMaterial.Metal,
            MinHp: 18,
            MaxHp: 22,
            NominalHeightPx: 148f,
            ShadowWidthRatio: 0.95f,
            TexturePath: AssetDir + "corridor_coin_coffer.png",
            GuaranteedDrop: JourneyFloorPickupKind.GoldPouch,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.0f,
            WornWeight: 1.05f,
            RuinedWeight: 1.0f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.50f, 0.42f, 0.31f),
            DebrisSecondaryColor: new Color(0.95f, 0.78f, 0.32f),
            FlashTint: new Color(1.0f, 0.92f, 0.72f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier | JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorWindowBay | JourneyPropPlacementZone.CorridorFloorNiche,
            IsArchitecture: false,
            AllowFlipX: false),
        new(
            Id: "corridor_aether_lantern",
            LocKey: "THINGS_PROP_CORRIDOR_AETHER_LANTERN",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Glass,
            MinHp: 24,
            MaxHp: 28,
            NominalHeightPx: 226f,
            ShadowWidthRatio: 0.86f,
            TexturePath: AssetDir + "corridor_aether_lantern.png",
            GuaranteedDrop: JourneyFloorPickupKind.EnergyCore,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 0.95f,
            WornWeight: 0.95f,
            RuinedWeight: 0.95f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.66f, 0.56f, 0.31f),
            DebrisSecondaryColor: new Color(0.42f, 0.88f, 0.98f),
            FlashTint: new Color(0.84f, 0.96f, 1.0f),
            AllowedZones: JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorWindowBay | JourneyPropPlacementZone.CorridorFloorNiche,
            IsArchitecture: false,
            AllowFlipX: false),
        new(
            Id: "corridor_stone_amphora",
            LocKey: "THINGS_PROP_CORRIDOR_STONE_AMPHORA",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Small,
            Material: JourneyPropMaterial.Ceramic,
            MinHp: 30,
            MaxHp: 36,
            NominalHeightPx: 186f,
            ShadowWidthRatio: 0.80f,
            TexturePath: AssetDir + "corridor_stone_amphora.png",
            GuaranteedDrop: JourneyFloorPickupKind.WaterPitcher,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.0f,
            WornWeight: 1.05f,
            RuinedWeight: 1.10f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.56f, 0.60f, 0.62f),
            DebrisSecondaryColor: new Color(0.54f, 0.82f, 0.96f),
            FlashTint: new Color(0.90f, 0.96f, 1.0f),
            AllowedZones: JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorWindowBay | JourneyPropPlacementZone.CorridorRubbleEdge | JourneyPropPlacementZone.CorridorFloorNiche,
            IsArchitecture: false,
            AllowFlipX: false),
        new(
            Id: "corridor_candelabra_arch",
            LocKey: "THINGS_PROP_CORRIDOR_CANDELABRA_ARCH",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Metal,
            MinHp: 28,
            MaxHp: 32,
            NominalHeightPx: 262f,
            ShadowWidthRatio: 0.80f,
            TexturePath: AssetDir + "corridor_candelabra_arch.png",
            GuaranteedDrop: JourneyFloorPickupKind.EnergyCore,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.10f,
            WornWeight: 1.05f,
            RuinedWeight: 0.78f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.28f, 0.27f, 0.30f),
            DebrisSecondaryColor: new Color(0.96f, 0.84f, 0.56f),
            FlashTint: new Color(1.0f, 0.94f, 0.78f),
            AllowedZones: JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorPier,
            IsArchitecture: true,
            AllowFlipX: false),

        // =========================================================================
        // CORRIDOR WALL-MOUNTED NON-CARTOON STS2 ARTWORKS & TAPESTRY (5) — Low HP (10–16)
        // =========================================================================
        new(
            Id: "corridor_painting_cultist",
            LocKey: "THINGS_PROP_CORRIDOR_PAINTING_CULTIST",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Wood,
            MinHp: 12,
            MaxHp: 15,
            NominalHeightPx: 216f,
            ShadowWidthRatio: 0.85f,
            TexturePath: AssetDir + "corridor_painting_cultist.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.35f,
            WornWeight: 1.40f,
            RuinedWeight: 1.10f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.42f, 0.30f, 0.18f),
            DebrisSecondaryColor: new Color(0.28f, 0.44f, 0.68f),
            FlashTint: new Color(1.0f, 0.95f, 0.84f),
            AllowedZones: JourneyPropPlacementZone.CorridorWallMount | JourneyPropPlacementZone.CorridorWallMountFlat,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),
        new(
            Id: "corridor_painting_slime_boss",
            LocKey: "THINGS_PROP_CORRIDOR_PAINTING_SLIME_BOSS",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Wood,
            MinHp: 12,
            MaxHp: 15,
            NominalHeightPx: 218f,
            ShadowWidthRatio: 0.85f,
            TexturePath: AssetDir + "corridor_painting_slime_boss.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.30f,
            WornWeight: 1.35f,
            RuinedWeight: 1.00f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.68f, 0.56f, 0.30f),
            DebrisSecondaryColor: new Color(0.36f, 0.78f, 0.46f),
            FlashTint: new Color(0.92f, 1.0f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorWallMount | JourneyPropPlacementZone.CorridorWallMountFlat,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),
        new(
            Id: "corridor_painting_lagavulin",
            LocKey: "THINGS_PROP_CORRIDOR_PAINTING_LAGAVULIN",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Wood,
            MinHp: 13,
            MaxHp: 16,
            NominalHeightPx: 216f,
            ShadowWidthRatio: 0.85f,
            TexturePath: AssetDir + "corridor_painting_lagavulin.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.30f,
            WornWeight: 1.35f,
            RuinedWeight: 1.15f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.46f, 0.31f, 0.20f),
            DebrisSecondaryColor: new Color(0.66f, 0.24f, 0.24f),
            FlashTint: new Color(1.0f, 0.90f, 0.84f),
            AllowedZones: JourneyPropPlacementZone.CorridorWallMount | JourneyPropPlacementZone.CorridorWallMountFlat,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),
        new(
            Id: "corridor_banner_spire",
            LocKey: "THINGS_PROP_CORRIDOR_BANNER_SPIRE",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Fabric,
            MinHp: 10,
            MaxHp: 14,
            NominalHeightPx: 222f,
            ShadowWidthRatio: 0.72f,
            TexturePath: AssetDir + "corridor_banner_spire.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.25f,
            WornWeight: 1.30f,
            RuinedWeight: 1.25f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.54f, 0.18f, 0.22f),
            DebrisSecondaryColor: new Color(0.88f, 0.72f, 0.34f),
            FlashTint: new Color(1.0f, 0.92f, 0.82f),
            AllowedZones: JourneyPropPlacementZone.CorridorWallMountFlat,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),
        new(
            Id: "corridor_painting_heart",
            LocKey: "THINGS_PROP_CORRIDOR_PAINTING_HEART",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 13,
            MaxHp: 16,
            NominalHeightPx: 218f,
            ShadowWidthRatio: 0.85f,
            TexturePath: AssetDir + "corridor_painting_heart.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.25f,
            WornWeight: 1.35f,
            RuinedWeight: 1.25f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.42f, 0.45f, 0.48f),
            DebrisSecondaryColor: new Color(0.56f, 0.22f, 0.24f),
            FlashTint: new Color(1.0f, 0.88f, 0.86f),
            AllowedZones: JourneyPropPlacementZone.CorridorWallMount | JourneyPropPlacementZone.CorridorWallMountFlat,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),

        // =========================================================================
        // CORRIDOR DECORATIVE ARCHITECTURE (8, ALL 0° FRONT ELEVATION, 1:1 SCALE) — Low HP (11–18)
        // =========================================================================
        new(
            Id: "corridor_stone_column",
            LocKey: "THINGS_PROP_CORRIDOR_STONE_COLUMN",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 14,
            MaxHp: 18,
            NominalHeightPx: 440f,
            ShadowWidthRatio: 0.92f,
            TexturePath: AssetDir + "corridor_stone_column.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.35f,
            WornWeight: 1.25f,
            RuinedWeight: 0.90f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.76f, 0.71f, 0.62f),
            DebrisSecondaryColor: new Color(0.58f, 0.54f, 0.47f),
            FlashTint: new Color(1.0f, 0.96f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "corridor_gothic_statue",
            LocKey: "THINGS_PROP_CORRIDOR_GOTHIC_STATUE",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 14,
            MaxHp: 18,
            NominalHeightPx: 385f,
            ShadowWidthRatio: 0.94f,
            TexturePath: AssetDir + "corridor_gothic_statue.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.25f,
            WornWeight: 1.20f,
            RuinedWeight: 0.92f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.64f, 0.61f, 0.54f),
            DebrisSecondaryColor: new Color(0.78f, 0.74f, 0.66f),
            FlashTint: new Color(0.98f, 0.95f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "corridor_stone_brazier",
            LocKey: "THINGS_PROP_CORRIDOR_STONE_BRAZIER",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Stone,
            MinHp: 12,
            MaxHp: 15,
            NominalHeightPx: 224f,
            ShadowWidthRatio: 0.90f,
            TexturePath: AssetDir + "corridor_stone_brazier.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.15f,
            WornWeight: 1.20f,
            RuinedWeight: 1.15f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.74f, 0.70f, 0.62f),
            DebrisSecondaryColor: new Color(0.96f, 0.52f, 0.22f),
            FlashTint: new Color(1.0f, 0.90f, 0.72f),
            AllowedZones: JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorWindowBay | JourneyPropPlacementZone.CorridorRubbleEdge,
            IsArchitecture: true,
            AllowFlipX: false),
        new(
            Id: "corridor_broken_balustrade",
            LocKey: "THINGS_PROP_CORRIDOR_BROKEN_BALUSTRADE",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 12,
            MaxHp: 16,
            NominalHeightPx: 148f,
            ShadowWidthRatio: 0.98f,
            TexturePath: AssetDir + "corridor_broken_balustrade.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 0.55f,
            WornWeight: 1.30f,
            RuinedWeight: 1.75f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.75f, 0.70f, 0.61f),
            DebrisSecondaryColor: new Color(0.62f, 0.58f, 0.51f),
            FlashTint: new Color(0.98f, 0.95f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorRubbleEdge | JourneyPropPlacementZone.CorridorWindowBay,
            IsArchitecture: true,
            AllowFlipX: true),
        new(
            Id: "corridor_stone_arch_shrine",
            LocKey: "THINGS_PROP_CORRIDOR_STONE_ARCH_SHRINE",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 14,
            MaxHp: 18,
            NominalHeightPx: 445f,
            ShadowWidthRatio: 0.94f,
            TexturePath: AssetDir + "corridor_stone_arch_shrine.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.35f,
            WornWeight: 1.30f,
            RuinedWeight: 0.95f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.72f, 0.67f, 0.58f),
            DebrisSecondaryColor: new Color(0.46f, 0.43f, 0.38f),
            FlashTint: new Color(1.0f, 0.96f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "corridor_spire_obelisk",
            LocKey: "THINGS_PROP_CORRIDOR_SPIRE_OBELISK",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 14,
            MaxHp: 18,
            NominalHeightPx: 435f,
            ShadowWidthRatio: 0.92f,
            TexturePath: AssetDir + "corridor_spire_obelisk.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.25f,
            WornWeight: 1.30f,
            RuinedWeight: 1.20f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.75f, 0.71f, 0.63f),
            DebrisSecondaryColor: new Color(0.54f, 0.52f, 0.45f),
            FlashTint: new Color(0.98f, 0.96f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier | JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorRubbleEdge,
            IsArchitecture: true,
            AllowFlipX: false),
        new(
            Id: "corridor_stone_lectern",
            LocKey: "THINGS_PROP_CORRIDOR_STONE_LECTERN",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Stone,
            MinHp: 11,
            MaxHp: 15,
            NominalHeightPx: 235f,
            ShadowWidthRatio: 0.88f,
            TexturePath: AssetDir + "corridor_stone_lectern.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.25f,
            WornWeight: 1.15f,
            RuinedWeight: 0.85f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.73f, 0.68f, 0.59f),
            DebrisSecondaryColor: new Color(0.42f, 0.28f, 0.20f),
            FlashTint: new Color(1.0f, 0.95f, 0.86f),
            AllowedZones: JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorWindowBay | JourneyPropPlacementZone.CorridorFloorNiche,
            IsArchitecture: true,
            AllowFlipX: false),
        new(
            Id: "corridor_gargoyle_plinth",
            LocKey: "THINGS_PROP_CORRIDOR_GARGOYLE_PLINTH",
            Family: JourneyPropSceneFamily.Corridor,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Stone,
            MinHp: 14,
            MaxHp: 18,
            NominalHeightPx: 330f,
            ShadowWidthRatio: 0.94f,
            TexturePath: AssetDir + "corridor_gargoyle_plinth.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.25f,
            WornWeight: 1.30f,
            RuinedWeight: 1.15f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.62f, 0.58f, 0.51f),
            DebrisSecondaryColor: new Color(0.48f, 0.45f, 0.40f),
            FlashTint: new Color(0.98f, 0.95f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.CorridorPier | JourneyPropPlacementZone.CorridorPierFlank | JourneyPropPlacementZone.CorridorRubbleEdge,
            IsArchitecture: true,
            AllowFlipX: false),

        // =========================================================================
        // TRAIN FUNCTIONAL REWARD PROPS (4, ALL 0° FRONT ELEVATION) — HP 18–38
        // =========================================================================
        new(
            Id: "train_potion_cabinet",
            LocKey: "THINGS_PROP_TRAIN_POTION_CABINET",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Wood,
            MinHp: 26,
            MaxHp: 32,
            NominalHeightPx: 214f,
            ShadowWidthRatio: 0.94f,
            TexturePath: AssetDir + "train_potion_cabinet.png",
            GuaranteedDrop: JourneyFloorPickupKind.RandomPotion,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.05f,
            WornWeight: 1.0f,
            RuinedWeight: 0.95f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.46f, 0.28f, 0.20f),
            DebrisSecondaryColor: new Color(0.42f, 0.86f, 0.94f),
            FlashTint: new Color(1.0f, 0.94f, 0.84f),
            AllowedZones: JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainRuinedWallRemnant,
            IsArchitecture: false,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "train_fare_box",
            LocKey: "THINGS_PROP_TRAIN_FARE_BOX",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Small,
            Material: JourneyPropMaterial.Metal,
            MinHp: 18,
            MaxHp: 22,
            NominalHeightPx: 148f,
            ShadowWidthRatio: 0.95f,
            TexturePath: AssetDir + "train_fare_box.png",
            GuaranteedDrop: JourneyFloorPickupKind.GoldPouch,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.0f,
            WornWeight: 1.0f,
            RuinedWeight: 1.15f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.44f, 0.27f, 0.20f),
            DebrisSecondaryColor: new Color(0.95f, 0.78f, 0.32f),
            FlashTint: new Color(1.0f, 0.93f, 0.74f),
            AllowedZones: JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainAisleFlank | JourneyPropPlacementZone.TrainRuinedWallRemnant | JourneyPropPlacementZone.TrainRuinedSeaEdge,
            IsArchitecture: false,
            AllowFlipX: false),
        new(
            Id: "train_dynamo_lamp",
            LocKey: "THINGS_PROP_TRAIN_DYNAMO_LAMP",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Small,
            Material: JourneyPropMaterial.Glass,
            MinHp: 24,
            MaxHp: 28,
            NominalHeightPx: 202f,
            ShadowWidthRatio: 0.84f,
            TexturePath: AssetDir + "train_dynamo_lamp.png",
            GuaranteedDrop: JourneyFloorPickupKind.EnergyCore,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 1.0f,
            WornWeight: 1.0f,
            RuinedWeight: 1.15f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.68f, 0.54f, 0.30f),
            DebrisSecondaryColor: new Color(0.46f, 0.89f, 0.98f),
            FlashTint: new Color(0.84f, 0.96f, 1.0f),
            AllowedZones: JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainAisleFlank | JourneyPropPlacementZone.TrainRuinedWallRemnant | JourneyPropPlacementZone.TrainRuinedSeaEdge,
            IsArchitecture: false,
            AllowFlipX: false),
        new(
            Id: "train_dining_booth_table",
            LocKey: "THINGS_PROP_TRAIN_DINING_BOOTH_TABLE",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Wood,
            MinHp: 32,
            MaxHp: 38,
            NominalHeightPx: 214f,
            ShadowWidthRatio: 0.92f,
            TexturePath: AssetDir + "train_dining_booth_table.png",
            GuaranteedDrop: JourneyFloorPickupKind.TeaPot,
            IsFunctional: true,
            AllowRuined: false,
            IntactWeight: 1.35f,
            WornWeight: 0f,
            RuinedWeight: 0f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.44f, 0.25f, 0.17f),
            DebrisSecondaryColor: new Color(0.93f, 0.88f, 0.78f),
            FlashTint: new Color(1.0f, 0.95f, 0.86f),
            AllowedZones: JourneyPropPlacementZone.TrainWindowBay,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),

        // =========================================================================
        // TRAIN WALL-MOUNTED NON-CARTOON STS2 CABIN ARTWORKS (3) — Low HP (10–14)
        // =========================================================================
        new(
            Id: "train_painting_whale",
            LocKey: "THINGS_PROP_TRAIN_PAINTING_WHALE",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Wood,
            MinHp: 11,
            MaxHp: 14,
            NominalHeightPx: 162f,
            ShadowWidthRatio: 0.78f,
            TexturePath: AssetDir + "train_painting_whale.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: false,
            IntactWeight: 1.40f,
            WornWeight: 0f,
            RuinedWeight: 0f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.42f, 0.25f, 0.17f),
            DebrisSecondaryColor: new Color(0.48f, 0.72f, 0.88f),
            FlashTint: new Color(0.94f, 0.97f, 1.0f),
            AllowedZones: JourneyPropPlacementZone.TrainWallMount,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),
        new(
            Id: "train_painting_spire_map",
            LocKey: "THINGS_PROP_TRAIN_PAINTING_SPIRE_MAP",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Wood,
            MinHp: 10,
            MaxHp: 14,
            NominalHeightPx: 162f,
            ShadowWidthRatio: 0.78f,
            TexturePath: AssetDir + "train_painting_spire_map.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: false,
            IntactWeight: 1.35f,
            WornWeight: 0f,
            RuinedWeight: 0f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.44f, 0.26f, 0.16f),
            DebrisSecondaryColor: new Color(0.90f, 0.83f, 0.64f),
            FlashTint: new Color(1.0f, 0.95f, 0.84f),
            AllowedZones: JourneyPropPlacementZone.TrainWallMount,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),
        new(
            Id: "train_painting_time_eater",
            LocKey: "THINGS_PROP_TRAIN_PAINTING_TIME_EATER",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Wood,
            MinHp: 11,
            MaxHp: 14,
            NominalHeightPx: 164f,
            ShadowWidthRatio: 0.78f,
            TexturePath: AssetDir + "train_painting_time_eater.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: false,
            IntactWeight: 1.35f,
            WornWeight: 0f,
            RuinedWeight: 0f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.42f, 0.26f, 0.18f),
            DebrisSecondaryColor: new Color(0.42f, 0.34f, 0.50f),
            FlashTint: new Color(0.95f, 0.92f, 1.0f),
            AllowedZones: JourneyPropPlacementZone.TrainWallMount,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true,
            IsWallMounted: true),

        // =========================================================================
        // TRAIN DECORATIVE ARCHITECTURE & FURNITURE (6, ALL 0° FRONT, TRAIN-AUTHENTIC) — Low HP (10–17)
        // =========================================================================
        new(
            Id: "train_brass_clock_pillar",
            LocKey: "THINGS_PROP_TRAIN_BRASS_CLOCK_PILLAR",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Wood,
            MinHp: 12,
            MaxHp: 16,
            NominalHeightPx: 325f,
            ShadowWidthRatio: 0.92f,
            TexturePath: AssetDir + "train_brass_clock_pillar.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.40f,
            WornWeight: 0f,
            RuinedWeight: 0.95f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.36f, 0.22f, 0.15f),
            DebrisSecondaryColor: new Color(0.84f, 0.70f, 0.36f),
            FlashTint: new Color(1.0f, 0.93f, 0.78f),
            AllowedZones: JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainRuinedWallRemnant,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "train_luggage_rack_stand",
            LocKey: "THINGS_PROP_TRAIN_LUGGAGE_RACK_STAND",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Wood,
            MinHp: 12,
            MaxHp: 16,
            NominalHeightPx: 285f,
            ShadowWidthRatio: 0.94f,
            TexturePath: AssetDir + "train_luggage_rack_stand.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.15f,
            WornWeight: 0f,
            RuinedWeight: 1.25f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.42f, 0.25f, 0.17f),
            DebrisSecondaryColor: new Color(0.52f, 0.25f, 0.28f),
            FlashTint: new Color(1.0f, 0.93f, 0.85f),
            AllowedZones: JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainRuinedWallRemnant,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "train_iron_railing_post",
            LocKey: "THINGS_PROP_TRAIN_IRON_RAILING_POST",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Metal,
            MinHp: 12,
            MaxHp: 16,
            NominalHeightPx: 144f,
            ShadowWidthRatio: 0.98f,
            TexturePath: AssetDir + "train_iron_railing_post.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 0f,
            WornWeight: 0f,
            RuinedWeight: 1.85f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.26f, 0.28f, 0.30f),
            DebrisSecondaryColor: new Color(0.82f, 0.68f, 0.36f),
            FlashTint: new Color(0.92f, 0.95f, 1.0f),
            AllowedZones: JourneyPropPlacementZone.TrainRuinedSeaEdge,
            IsArchitecture: true,
            AllowFlipX: true,
            RequiresWallBacking: false),
        new(
            Id: "train_velvet_bench",
            LocKey: "THINGS_PROP_TRAIN_VELVET_BENCH",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Fabric,
            MinHp: 13,
            MaxHp: 17,
            NominalHeightPx: 212f,
            ShadowWidthRatio: 0.96f,
            TexturePath: AssetDir + "train_velvet_bench.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: false,
            IntactWeight: 1.45f,
            WornWeight: 0f,
            RuinedWeight: 0f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.48f, 0.24f, 0.28f),
            DebrisSecondaryColor: new Color(0.44f, 0.28f, 0.20f),
            FlashTint: new Color(1.0f, 0.90f, 0.88f),
            AllowedZones: JourneyPropPlacementZone.TrainWindowBay,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
        new(
            Id: "train_umbrella_stand",
            LocKey: "THINGS_PROP_TRAIN_UMBRELLA_STAND",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Small,
            Material: JourneyPropMaterial.Metal,
            MinHp: 10,
            MaxHp: 13,
            NominalHeightPx: 194f,
            ShadowWidthRatio: 0.78f,
            TexturePath: AssetDir + "train_umbrella_stand.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 0.95f,
            WornWeight: 1.0f,
            RuinedWeight: 1.20f,
            AmbientSurpriseGoldChance: 0.15f,
            DebrisPrimaryColor: new Color(0.56f, 0.56f, 0.38f),
            DebrisSecondaryColor: new Color(0.44f, 0.22f, 0.28f),
            FlashTint: new Color(0.96f, 0.96f, 0.84f),
            AllowedZones: JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainAisleFlank | JourneyPropPlacementZone.TrainRuinedWallRemnant | JourneyPropPlacementZone.TrainRuinedSeaEdge,
            IsArchitecture: false,
            AllowFlipX: false),
        new(
            Id: "train_steam_radiator",
            LocKey: "THINGS_PROP_TRAIN_STEAM_RADIATOR",
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Medium,
            Material: JourneyPropMaterial.Metal,
            MinHp: 12,
            MaxHp: 16,
            NominalHeightPx: 162f,
            ShadowWidthRatio: 0.96f,
            TexturePath: AssetDir + "train_steam_radiator.png",
            GuaranteedDrop: JourneyFloorPickupKind.None,
            IsFunctional: false,
            AllowRuined: true,
            IntactWeight: 1.40f,
            WornWeight: 0f,
            RuinedWeight: 1.05f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.30f, 0.28f, 0.26f),
            DebrisSecondaryColor: new Color(0.66f, 0.56f, 0.34f),
            FlashTint: new Color(0.98f, 0.94f, 0.84f),
            AllowedZones: JourneyPropPlacementZone.TrainWindowBay | JourneyPropPlacementZone.TrainPillar | JourneyPropPlacementZone.TrainRuinedWallRemnant,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: true),
    ];

    // =========================================================================
    // PARALLEL FOREST TRAIN ARMED CARRIAGES (6-CAR ARTICULATED CONSIST)
    // Exclusive destructible building entities for JourneyPropSceneKind.TrainParallelForest.
    // Mounted with rooftop automatic machine-gun turrets firing 2x2 (2x3 on DeadlyEnemies) each turn;
    // when destroyed, the currently aligned carriage transforms into a charred smoking wreck and drops
    // a Gold Pouch, then after 1-2 turns the consist shifts smoothly to an undamaged armed carriage.
    // =========================================================================
    private static readonly ThingsJourneyPropSpec[] ParallelTrainCarSpecs =
    [
        CreateParallelTrainCarSpec(0, "parallel_train_car_caboose", "THINGS_PROP_PARALLEL_CAR_CABOOSE"),
        CreateParallelTrainCarSpec(1, "parallel_train_car_boxcar_a", "THINGS_PROP_PARALLEL_CAR_BOXCAR"),
        CreateParallelTrainCarSpec(2, "parallel_train_car_cargo", "THINGS_PROP_PARALLEL_CAR_CARGO"),
        CreateParallelTrainCarSpec(3, "parallel_train_car_armored", "THINGS_PROP_PARALLEL_CAR_ARMORED"),
        CreateParallelTrainCarSpec(4, "parallel_train_car_boxcar_b", "THINGS_PROP_PARALLEL_CAR_BOXCAR"),
        CreateParallelTrainCarSpec(5, "parallel_train_car_locomotive", "THINGS_PROP_PARALLEL_CAR_LOCOMOTIVE"),
    ];

    private static ThingsJourneyPropSpec CreateParallelTrainCarSpec(int carIndex, string id, string locKey) =>
        new(
            Id: id,
            LocKey: locKey,
            Family: JourneyPropSceneFamily.Train,
            SizeTier: JourneyPropSizeTier.Large,
            Material: JourneyPropMaterial.Metal,
            MinHp: ParallelCarMinHp,
            MaxHp: ParallelCarMaxHp,
            NominalHeightPx: 420f,
            ShadowWidthRatio: 1.0f,
            TexturePath: ParallelTurretIntactTexture,
            GuaranteedDrop: JourneyFloorPickupKind.GoldPouch,
            IsFunctional: true,
            AllowRuined: true,
            IntactWeight: 0f,
            WornWeight: 0f,
            RuinedWeight: 0f,
            AmbientSurpriseGoldChance: 0f,
            DebrisPrimaryColor: new Color(0.24f, 0.28f, 0.30f),
            DebrisSecondaryColor: new Color(0.72f, 0.58f, 0.32f),
            FlashTint: new Color(1.0f, 0.90f, 0.70f),
            AllowedZones: JourneyPropPlacementZone.TrainRuinedSeaEdge,
            IsArchitecture: true,
            AllowFlipX: false,
            RequiresWallBacking: false,
            IsWallMounted: false,
            IsParallelTrainCar: true,
            ParallelCarIndex: carIndex,
            MachineGunDamage: ParallelCarMgDamage,
            MachineGunBaseHits: ParallelCarMgBaseHits,
            MachineGunAscensionHits: ParallelCarMgAscensionHits);

    private static readonly Dictionary<string, ThingsJourneyPropSpec> ById = BuildById();

    // =========================================================================
    // PIXEL-AUDITED BACKGROUND OBSTACLE NO-GO ZONES (Nominal 2764.8 x 1296.0)
    // Prevents any prop or architecture from overlapping painted rubble piles,
    // fallen armillaries, broken arches, built-in pedestals, floor lanterns,
    // the Architect's central bronze gate, or torn carriage bulkhead stubs!
    // =========================================================================

    private static readonly Rect2[] NoObstacles = [];

    private static readonly Rect2[] Corridor01WornObstacles =
    [
        new(120f, -110f, 135f, 44f),
        new(490f, -110f, 135f, 44f),
    ];

    private static readonly Rect2[] Corridor01RuinedObstacles =
    [
        // Left-center diagonal stone slab + fallen block + fallen bronze armillary sphere
        new(-335f, -245f, 430f, 225f),
        // Right fallen pointed gothic arch + leaning stone pillar + stone blocks
        new(590f, -295f, 425f, 260f),
    ];

    private static readonly Rect2[] Corridor02IntactObstacles =
    [
        new(-600f, -325f, 190f, 240f),
        new(350f, -325f, 200f, 240f),
        new(-1045f, -185f, 60f, 100f),
        new(-115f, -185f, 65f, 100f),
        new(825f, -185f, 65f, 100f),
    ];

    private static readonly Rect2[] Corridor02WornObstacles =
    [
        new(-600f, -325f, 190f, 240f),
        new(-115f, -185f, 65f, 100f),
        new(345f, -295f, 385f, 250f),
    ];

    private static readonly Rect2[] Corridor02RuinedObstacles =
    [
        // Massive collapsed fluted column + broken arch + fallen armillary rubble mound
        new(-870f, -275f, 700f, 270f),
        // Right surviving floor lantern
        new(770f, -190f, 65f, 105f),
    ];

    private static readonly Rect2[] CorridorArchitectGateObstacles =
    [
        new(-315f, -600f, 630f, 575f),
    ];

    private static readonly Rect2[] TrainRuinedObstacles =
    [
        new(-765f, -195f, 180f, 145f),
        new(620f, -205f, 235f, 155f),
        new(1035f, -210f, 345f, 200f),
    ];

    // =========================================================================
    // EXACT MEASURED ARCHITECTURAL & WALL-MOUNT ANCHORS (Nominal 2764.8 x 1296.0)
    // =========================================================================

    private static readonly JourneyPropAnchorCandidate[] Corridor01Anchors =
    [
        new(new Vector2(-699f, -262f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(0f, -262f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(698f, -262f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-699f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(0f, -54f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: true),
        new(new Vector2(698f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-345f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(344f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-975f, -44f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(975f, -44f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-545f, -44f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-168f, -46f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.91f, HasWallBacking: true),
        new(new Vector2(168f, -46f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.91f, HasWallBacking: true),
        new(new Vector2(545f, -44f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-855f, -38f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(855f, -38f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-835f, 68f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(-340f, 50f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(-28f, 56f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(410f, 50f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(875f, 74f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 1.00f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] Corridor01WornAnchors = BuildCorridor01WornAnchors();

    private static JourneyPropAnchorCandidate[] BuildCorridor01WornAnchors()
    {
        var list = (JourneyPropAnchorCandidate[])Corridor01Anchors.Clone();
        list[0] = new(new Vector2(-699f, -248f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.95f, HasWallBacking: true);
        return list;
    }

    private static readonly JourneyPropAnchorCandidate[] Corridor01RuinedAnchors =
    [
        new(new Vector2(-705f, -248f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.95f, HasWallBacking: true),
        new(new Vector2(-705f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(345f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorRubbleEdge, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(215f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorRubbleEdge, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(475f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorRubbleEdge, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(-465f, -50f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-560f, -44f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-860f, -38f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-835f, 68f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(-455f, 52f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(345f, 52f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(840f, 76f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 1.00f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] Corridor02Anchors =
    [
        new(new Vector2(-925f, -250f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(0f, -250f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(925f, -250f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-921f, -46f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(0f, -54f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(922f, -46f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-715f, -50f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-245f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: false, DepthScale: 0.91f, HasWallBacking: true),
        new(new Vector2(215f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: true, DepthScale: 0.91f, HasWallBacking: true),
        new(new Vector2(692f, -50f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-815f, -42f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: true),
        new(new Vector2(-315f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(145f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(645f, -42f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: true),
        new(new Vector2(-835f, 68f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(-335f, 50f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(380f, 52f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(875f, 74f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 1.00f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] Corridor02RuinedAnchors =
    [
        new(new Vector2(-935f, -250f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(935f, -250f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(0f, -54f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: true),
        new(new Vector2(935f, -46f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(435f, -52f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorRubbleEdge, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(245f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorRubbleEdge, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(610f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorRubbleEdge, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(155f, -46f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-945f, -42f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-835f, 72f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(-360f, 64f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(380f, 52f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 0.97f, HasWallBacking: false),
        new(new Vector2(875f, 74f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 1.00f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] CorridorArchitectGateAnchors =
    [
        new(new Vector2(-835f, -248f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.95f, HasWallBacking: true),
        new(new Vector2(835f, -248f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorWallMountFlat, PreferFlipX: false, DepthScale: 0.95f, HasWallBacking: true),
        new(new Vector2(-835f, -48f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(835f, -48f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPier, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-508f, -50f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(508f, -50f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-620f, -48f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(620f, -48f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorWindowBay, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(-955f, -40f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(955f, -40f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorPierFlank, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-860f, 68f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(860f, 68f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.CorridorFloorNiche, PreferFlipX: true, DepthScale: 0.99f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] TrainIntactAnchors =
    [
        new(new Vector2(-922f, -176f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-461f, -176f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(0f, -176f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(460f, -176f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(921f, -176f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainWallMount, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-922f, -24f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainPillar, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-461f, -26f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainPillar, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(0f, -28f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainPillar, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(460f, -26f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainPillar, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(921f, -24f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainPillar, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-690f, -26f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainWindowBay, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: true),
        new(new Vector2(-231f, -28f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainWindowBay, PreferFlipX: false, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(231f, -28f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainWindowBay, PreferFlipX: true, DepthScale: 0.92f, HasWallBacking: true),
        new(new Vector2(690f, -26f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainWindowBay, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: true),
        new(new Vector2(-575f, 4f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: false),
        new(new Vector2(575f, 4f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: false),
        new(new Vector2(-815f, 90f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(-335f, 78f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: false, DepthScale: 0.98f, HasWallBacking: false),
        new(new Vector2(145f, 80f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: true, DepthScale: 0.98f, HasWallBacking: false),
        new(new Vector2(755f, 92f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: true, DepthScale: 1.00f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] TrainRuinedAnchors =
    [
        new(new Vector2(-945f, -16f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedWallRemnant, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(945f, -16f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedWallRemnant, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-415f, -24f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedSeaEdge, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(-125f, -24f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedSeaEdge, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(175f, -24f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedSeaEdge, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(445f, -24f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedSeaEdge, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(-835f, 108f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(845f, 108f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: true, DepthScale: 1.00f, HasWallBacking: false),
    ];

    private static readonly JourneyPropAnchorCandidate[] SunAndMoonAnchors =
    [
        new(new Vector2(-945f, -14f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedWallRemnant, PreferFlipX: false, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(945f, -14f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedWallRemnant, PreferFlipX: true, DepthScale: 0.94f, HasWallBacking: true),
        new(new Vector2(-435f, -22f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedSeaEdge, PreferFlipX: false, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(455f, -22f), JourneyPropSizeTier.Large, JourneyPropPlacementZone.TrainRuinedSeaEdge, PreferFlipX: true, DepthScale: 0.93f, HasWallBacking: false),
        new(new Vector2(-840f, 128f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: false, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(840f, 128f), JourneyPropSizeTier.Medium, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: true, DepthScale: 0.99f, HasWallBacking: false),
        new(new Vector2(-645f, 120f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: false, DepthScale: 0.98f, HasWallBacking: false),
        new(new Vector2(645f, 120f), JourneyPropSizeTier.Small, JourneyPropPlacementZone.TrainAisleFlank, PreferFlipX: true, DepthScale: 0.98f, HasWallBacking: false),
    ];

    private static Dictionary<string, ThingsJourneyPropSpec> BuildById()
    {
        var map = new Dictionary<string, ThingsJourneyPropSpec>(StringComparer.Ordinal);
        foreach (ThingsJourneyPropSpec spec in AllProps)
            map[spec.Id] = spec;
        foreach (ThingsJourneyPropSpec spec in ParallelTrainCarSpecs)
            map[spec.Id] = spec;
        return map;
    }

    public static IReadOnlyList<ThingsJourneyPropSpec> All => AllProps;

    public static IReadOnlyList<ThingsJourneyPropSpec> ParallelTrainCars => ParallelTrainCarSpecs;

    public static ThingsJourneyPropSpec? FindById(string? id) =>
        id != null && ById.TryGetValue(id, out ThingsJourneyPropSpec? spec) ? spec : null;

    public static JourneyPropSceneFamily GetFamily(JourneyPropSceneKind kind) => kind switch
    {
        JourneyPropSceneKind.CorridorIntact
            or JourneyPropSceneKind.CorridorWorn
            or JourneyPropSceneKind.CorridorRuined => JourneyPropSceneFamily.Corridor,
        _ => JourneyPropSceneFamily.Train,
    };

    public static IReadOnlyList<ThingsJourneyPropSpec> GetEligibleProps(
        JourneyPropSceneKind sceneKind,
        bool? functionalFilter = null,
        JourneyPropSizeTier? maxSize = null,
        bool? architectureFilter = null,
        bool? wallMountedFilter = null)
    {
        if (sceneKind == JourneyPropSceneKind.TrainParallelForest)
            return Array.Empty<ThingsJourneyPropSpec>();

        JourneyPropSceneFamily family = GetFamily(sceneKind);
        var list = new List<ThingsJourneyPropSpec>();
        foreach (ThingsJourneyPropSpec spec in AllProps)
        {
            if (spec.Family != family)
                continue;
            if (functionalFilter.HasValue && spec.IsFunctional != functionalFilter.Value)
                continue;
            if (architectureFilter.HasValue && spec.IsArchitecture != architectureFilter.Value)
                continue;
            if (wallMountedFilter.HasValue && spec.IsWallMounted != wallMountedFilter.Value)
                continue;
            if (maxSize.HasValue && spec.SizeTier > maxSize.Value)
                continue;
            if (spec.GetWeightForScene(sceneKind) <= 0f)
                continue;
            list.Add(spec);
        }
        return list;
    }

    public static IReadOnlyList<Rect2> GetBackgroundObstacles(
        JourneyPropSceneKind sceneKind,
        JourneyCorridorLayoutVariant corridorLayout = JourneyCorridorLayoutVariant.ThreePier01)
    {
        if (sceneKind is JourneyPropSceneKind.CorridorIntact or JourneyPropSceneKind.CorridorWorn or JourneyPropSceneKind.CorridorRuined)
        {
            if (corridorLayout == JourneyCorridorLayoutVariant.ArchitectGate)
                return CorridorArchitectGateObstacles;

            if (corridorLayout == JourneyCorridorLayoutVariant.FivePier02)
            {
                return sceneKind switch
                {
                    JourneyPropSceneKind.CorridorRuined => Corridor02RuinedObstacles,
                    JourneyPropSceneKind.CorridorWorn => Corridor02WornObstacles,
                    _ => Corridor02IntactObstacles,
                };
            }

            return sceneKind switch
            {
                JourneyPropSceneKind.CorridorRuined => Corridor01RuinedObstacles,
                JourneyPropSceneKind.CorridorWorn => Corridor01WornObstacles,
                _ => NoObstacles,
            };
        }

        return sceneKind is JourneyPropSceneKind.TrainRuined or JourneyPropSceneKind.SunAndMoonRuinedTrain
            ? TrainRuinedObstacles
            : NoObstacles;
    }

    public static IReadOnlyList<JourneyPropAnchorCandidate> GetAnchors(
        JourneyPropSceneKind sceneKind,
        JourneyCorridorLayoutVariant corridorLayout = JourneyCorridorLayoutVariant.ThreePier01)
    {
        if (sceneKind is JourneyPropSceneKind.CorridorIntact or JourneyPropSceneKind.CorridorWorn or JourneyPropSceneKind.CorridorRuined)
        {
            if (corridorLayout == JourneyCorridorLayoutVariant.ArchitectGate)
                return CorridorArchitectGateAnchors;

            if (sceneKind == JourneyPropSceneKind.CorridorRuined)
            {
                return corridorLayout == JourneyCorridorLayoutVariant.FivePier02
                    ? Corridor02RuinedAnchors
                    : Corridor01RuinedAnchors;
            }

            if (corridorLayout == JourneyCorridorLayoutVariant.FivePier02)
                return Corridor02Anchors;

            return sceneKind == JourneyPropSceneKind.CorridorWorn
                ? Corridor01WornAnchors
                : Corridor01Anchors;
        }

        return sceneKind switch
        {
            JourneyPropSceneKind.TrainIntact => TrainIntactAnchors,
            JourneyPropSceneKind.TrainRuined => TrainRuinedAnchors,
            JourneyPropSceneKind.SunAndMoonRuinedTrain => SunAndMoonAnchors,
            _ => Corridor01Anchors,
        };
    }

    public static string? GetPickupTexturePath(JourneyFloorPickupKind kind) => kind switch
    {
        JourneyFloorPickupKind.GoldPouch => PickupGoldPouchTexture,
        JourneyFloorPickupKind.EnergyCore => PickupEnergyCoreTexture,
        JourneyFloorPickupKind.TeaPot => PickupTeaPotTexture,
        JourneyFloorPickupKind.WaterPitcher => PickupWaterPitcherTexture,
        _ => null,
    };
}
