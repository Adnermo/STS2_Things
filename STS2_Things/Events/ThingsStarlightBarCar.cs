using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Core.Models;
using STS2_Things.Potions;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey Railway-exclusive event: 「餐车调酒师的星海吧台 / The Starlight Bar Car」.
/// - MIX_COCKTAIL: 3-stage custom modular cocktail builder (3 Base Spirits -> 3-of-4 rolled Sea-Salt Garnishes)
///   producing 1 of 12 concrete <see cref="ThingsStarlightCocktailBase"/> event potions.
///   Uses direct procure when belt has space, falling back cleanly to <see cref="RewardsCmd.OfferCustom"/> when full.
/// - SOBER_SODA: Permanently gain +1 Max Potion Slot and procure 1 random out-of-combat potion
///   (heals 15 HP if potion procurement is blocked by Sozu).
/// </summary>
public sealed class ThingsStarlightBarCar : ThingsEventModel
{
    public const int OfferedGarnishCount = 3;
    public const int SlotGainAmount = 1;
    public const int SodaFallbackHealAmount = 15;

    private bool _settling;
    private ThingsStarlightCocktailBase.CocktailBase _chosenBase = ThingsStarlightCocktailBase.CocktailBase.SunRum;

    public override bool IsShared => false;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
        _chosenBase = ThingsStarlightCocktailBase.CocktailBase.SunRum;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar("RumEnergy", ThingsStarlightCocktailBase.RumEnergy),
        new IntVar("GinBlock", ThingsStarlightCocktailBase.GinBlock),
        new IntVar("AbsintheDraw", ThingsStarlightCocktailBase.AbsintheDraw),
        new IntVar("ChiliStrength", ThingsStarlightCocktailBase.ChiliStrength),
        new IntVar("IceReduction", ThingsStarlightCocktailBase.IceCostReduction),
        new IntVar("SugarStacks", ThingsStarlightCocktailBase.SugarDebuffStacks),
        new HealVar("HoneyHeal", ThingsStarlightCocktailBase.HoneyHeal),
        new IntVar("HoneyBlur", ThingsStarlightCocktailBase.HoneyBlur),
        new IntVar("SlotGain", SlotGainAmount),
        new HealVar("SodaFallbackHeal", SodaFallbackHealAmount),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is ThingsJourney
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "MIX_COCKTAIL", "SOBER_SODA");

    public override IEnumerable<string> GetAssetPaths(IRunState runState)
    {
        List<string> paths = [.. base.GetAssetPaths(runState)];
        foreach (ThingsStarlightCocktailBase.CocktailBase b in Enum.GetValues<ThingsStarlightCocktailBase.CocktailBase>())
        {
            foreach (ThingsStarlightCocktailBase.CocktailGarnish g in ThingsStarlightCocktailBase.AllGarnishes)
            {
                PotionModel p = ThingsStarlightCocktailBase.ResolveCanonical(b, g);
                paths.Add(p is ThingsPotionModel thingsPotion ? thingsPotion.DirectPackedImagePath : p.ImagePath);
                paths.Add(p.LargeImagePath);
            }
        }
        return paths.Distinct();
    }

    public override void OnRoomEnter()
    {
        base.OnRoomEnter();
        if (Node?.GetNodeOrNull<Control>("%EventDescription") is { } description)
            description.CustomMinimumSize = new Vector2(description.CustomMinimumSize.X, 144);
    }

    private static bool CanProcureAnyPotion(Player player)
    {
        PotionModel sample = ModelDb.Potion<ThingsCocktailRumChili>().ToMutable();
        return Hook.ShouldProcurePotion(player.RunState, player.Creature.CombatState, sample, player);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canProcure = CanProcureAnyPotion(EventOwner);
        EventOption mixOption = canProcure
            ? new EventOption(this, OpenChooseBaseAsync, InitialOptionKey("MIX_COCKTAIL"))
            : new EventOption(this, null, InitialOptionKey("MIX_COCKTAIL_LOCKED"));

        EventOption sodaOption = new(this, OrderSoberSodaAsync, InitialOptionKey("SOBER_SODA"));
        return [mixOption, sodaOption];
    }

    private Task OpenChooseBaseAsync()
    {
        if (_settling)
            return Task.CompletedTask;

        SetEventState(
            PageDescription("CHOOSE_BASE"),
            [
                new EventOption(
                    this,
                    () => SelectBaseAsync(ThingsStarlightCocktailBase.CocktailBase.SunRum),
                    $"{Id.Entry}.pages.CHOOSE_BASE.options.SUN_RUM"),
                new EventOption(
                    this,
                    () => SelectBaseAsync(ThingsStarlightCocktailBase.CocktailBase.TideGin),
                    $"{Id.Entry}.pages.CHOOSE_BASE.options.TIDE_GIN",
                    HoverTipFactory.Static(StaticHoverTip.Block)),
                new EventOption(
                    this,
                    () => SelectBaseAsync(ThingsStarlightCocktailBase.CocktailBase.AbyssAbsinthe),
                    $"{Id.Entry}.pages.CHOOSE_BASE.options.ABYSS_ABSINTHE"),
            ]);
        return Task.CompletedTask;
    }

    private Task SelectBaseAsync(ThingsStarlightCocktailBase.CocktailBase baseSpirit)
    {
        if (_settling)
            return Task.CompletedTask;

        _chosenBase = baseSpirit;
        List<ThingsStarlightCocktailBase.CocktailGarnish> rolled = ThingsStarlightCocktailBase.AllGarnishes
            .TakeRandom(OfferedGarnishCount, Rng)
            .ToList();

        List<EventOption> options = [];
        foreach (ThingsStarlightCocktailBase.CocktailGarnish garnish in rolled)
        {
            ThingsStarlightCocktailBase.CocktailGarnish captured = garnish;
            PotionModel canonical = ThingsStarlightCocktailBase.ResolveCanonical(_chosenBase, captured);
            List<IHoverTip> tips = [HoverTipFactory.FromPotion(canonical)];
            tips.AddRange(canonical.ExtraHoverTips);
            options.Add(new EventOption(
                this,
                () => FinishMixAsync(captured),
                $"{Id.Entry}.pages.CHOOSE_GARNISH.options.{GarnishKey(captured)}",
                tips));
        }

        SetEventState(PageDescription("CHOOSE_GARNISH"), options);
        return Task.CompletedTask;
    }

    private async Task FinishMixAsync(ThingsStarlightCocktailBase.CocktailGarnish garnish)
    {
        if (_settling)
            return;

        _settling = true;
        try
        {
            PotionModel crafted = ThingsStarlightCocktailBase.ResolveCanonical(_chosenBase, garnish).ToMutable();
            await GrantCraftedPotionAsync(EventOwner, crafted);
            SetEventFinished(PageDescription("MIXED"));
        }
        finally
        {
            _settling = false;
        }
    }

    private async Task OrderSoberSodaAsync()
    {
        if (_settling)
            return;

        _settling = true;
        try
        {
            await PlayerCmd.GainMaxPotionCount(SlotGainAmount, EventOwner);
            PotionModel? randomPotion = PlayerCanModifyPotions && CanProcureAnyPotion(EventOwner)
                ? ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(EventOwner, Rng)?.ToMutable()
                : null;
            if (randomPotion != null)
            {
                await GrantCraftedPotionAsync(EventOwner, randomPotion);
                SetEventFinished(PageDescription("SOBER_SODA"));
            }
            else
            {
                await CreatureCmd.Heal(EventOwner.Creature, SodaFallbackHealAmount);
                SetEventFinished(PageDescription("SOBER_SODA_HEAL"));
            }
        }
        finally
        {
            _settling = false;
        }
    }

    private async Task GrantCraftedPotionAsync(Player player, PotionModel potion)
    {
        if (!PlayerCanModifyPotions)
            return;

        if (player.HasOpenPotionSlots)
        {
            PotionProcureResult result = await PotionCmd.TryToProcure(potion, player);
            if (result.success)
                return;
        }

        if (Hook.ShouldProcurePotion(player.RunState, player.Creature.CombatState, potion, player))
            await RewardsCmd.OfferCustom(player, [new PotionReward(potion, player)]);
    }

    private LocString PageDescription(string page) =>
        L10NLookup($"{Id.Entry}.pages.{page}.description");

    private static string GarnishKey(ThingsStarlightCocktailBase.CocktailGarnish garnish) => garnish switch
    {
        ThingsStarlightCocktailBase.CocktailGarnish.MoltenChili => "MOLTEN_CHILI",
        ThingsStarlightCocktailBase.CocktailGarnish.MistIce => "MIST_ICE",
        ThingsStarlightCocktailBase.CocktailGarnish.StarSugar => "STAR_SUGAR",
        ThingsStarlightCocktailBase.CocktailGarnish.AmberHoney => "AMBER_HONEY",
        _ => throw new ArgumentOutOfRangeException(nameof(garnish), garnish, null),
    };
}
