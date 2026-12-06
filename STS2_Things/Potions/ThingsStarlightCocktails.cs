using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Shared base for the 12 modular custom cocktails crafted in 餐车调酒师的星海吧台 (The Starlight Bar Car).
/// Each Base x Garnish combination is a concrete EventPotionPool model so native SerializablePotion
/// (which serializes only ModelId + SlotIndex) preserves exact identity across Save/Load and Multiplayer.
/// </summary>
public abstract class ThingsStarlightCocktailBase : ThingsPotionModel
{
    public enum CocktailBase
    {
        SunRum = 0,
        TideGin = 1,
        AbyssAbsinthe = 2,
    }

    public enum CocktailGarnish
    {
        MoltenChili = 0,
        MistIce = 1,
        StarSugar = 2,
        AmberHoney = 3,
    }

    public const int RumEnergy = 2;
    public const int GinBlock = 20;
    public const int AbsintheDraw = 4;

    public const int ChiliStrength = 3;
    public const int IceCostReduction = 1;
    public const int SugarDebuffStacks = 2;
    public const int HoneyHeal = 15;
    public const int HoneyBlur = 2;

    public abstract CocktailBase BaseSpirit { get; }
    public abstract CocktailGarnish Garnish { get; }

    public override PotionRarity Rarity => PotionRarity.Event;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override bool CanBeGeneratedInCombat => false;

    public static IReadOnlyList<CocktailGarnish> AllGarnishes { get; } =
    [
        CocktailGarnish.MoltenChili,
        CocktailGarnish.MistIce,
        CocktailGarnish.StarSugar,
        CocktailGarnish.AmberHoney,
    ];

    public static PotionModel ResolveCanonical(CocktailBase baseSpirit, CocktailGarnish garnish) =>
        (baseSpirit, garnish) switch
        {
            (CocktailBase.SunRum, CocktailGarnish.MoltenChili) => ModelDb.Potion<ThingsCocktailRumChili>(),
            (CocktailBase.SunRum, CocktailGarnish.MistIce) => ModelDb.Potion<ThingsCocktailRumIce>(),
            (CocktailBase.SunRum, CocktailGarnish.StarSugar) => ModelDb.Potion<ThingsCocktailRumSugar>(),
            (CocktailBase.SunRum, CocktailGarnish.AmberHoney) => ModelDb.Potion<ThingsCocktailRumHoney>(),
            (CocktailBase.TideGin, CocktailGarnish.MoltenChili) => ModelDb.Potion<ThingsCocktailGinChili>(),
            (CocktailBase.TideGin, CocktailGarnish.MistIce) => ModelDb.Potion<ThingsCocktailGinIce>(),
            (CocktailBase.TideGin, CocktailGarnish.StarSugar) => ModelDb.Potion<ThingsCocktailGinSugar>(),
            (CocktailBase.TideGin, CocktailGarnish.AmberHoney) => ModelDb.Potion<ThingsCocktailGinHoney>(),
            (CocktailBase.AbyssAbsinthe, CocktailGarnish.MoltenChili) => ModelDb.Potion<ThingsCocktailAbsintheChili>(),
            (CocktailBase.AbyssAbsinthe, CocktailGarnish.MistIce) => ModelDb.Potion<ThingsCocktailAbsintheIce>(),
            (CocktailBase.AbyssAbsinthe, CocktailGarnish.StarSugar) => ModelDb.Potion<ThingsCocktailAbsintheSugar>(),
            (CocktailBase.AbyssAbsinthe, CocktailGarnish.AmberHoney) => ModelDb.Potion<ThingsCocktailAbsintheHoney>(),
            _ => throw new ArgumentOutOfRangeException(nameof(baseSpirit)),
        };

    protected override IEnumerable<DynamicVar> CanonicalVars
    {
        get
        {
            List<DynamicVar> vars = [];
            switch (BaseSpirit)
            {
                case CocktailBase.SunRum:
                    vars.Add(new EnergyVar(RumEnergy));
                    break;
                case CocktailBase.TideGin:
                    vars.Add(new BlockVar(GinBlock, ValueProp.Unpowered));
                    break;
                case CocktailBase.AbyssAbsinthe:
                    vars.Add(new CardsVar(AbsintheDraw));
                    break;
            }

            switch (Garnish)
            {
                case CocktailGarnish.MoltenChili:
                    vars.Add(new PowerVar<StrengthPower>(ChiliStrength));
                    break;
                case CocktailGarnish.MistIce:
                    vars.Add(new IntVar("CostReduction", IceCostReduction));
                    break;
                case CocktailGarnish.StarSugar:
                    vars.Add(new PowerVar<VulnerablePower>("SugarStacks", SugarDebuffStacks));
                    break;
                case CocktailGarnish.AmberHoney:
                    vars.Add(new HealVar(HoneyHeal));
                    vars.Add(new PowerVar<BlurPower>("HoneyBlur", HoneyBlur));
                    break;
            }

            return vars;
        }
    }

    public override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = [];
            if (BaseSpirit == CocktailBase.SunRum)
                tips.Add(HoverTipFactory.ForEnergy(this));
            else if (BaseSpirit == CocktailBase.TideGin)
                tips.Add(HoverTipFactory.Static(StaticHoverTip.Block));

            switch (Garnish)
            {
                case CocktailGarnish.MoltenChili:
                    tips.Add(HoverTipFactory.FromPower<StrengthPower>());
                    break;
                case CocktailGarnish.StarSugar:
                    tips.Add(HoverTipFactory.FromPower<VulnerablePower>());
                    tips.Add(HoverTipFactory.FromPower<WeakPower>());
                    break;
                case CocktailGarnish.AmberHoney:
                    tips.Add(HoverTipFactory.FromPower<BlurPower>());
                    break;
            }

            return tips;
        }
    }

    private Color GetSplashTint() => BaseSpirit switch
    {
        CocktailBase.SunRum => new Color("f7a831"),
        CocktailBase.TideGin => new Color("4fd2db"),
        _ => new Color("5ce07f"),
    };

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        Creature playerCreature = Owner.Creature;
        Color tint = GetSplashTint();
        NCombatRoom.Instance?.PlaySplashVfx(playerCreature, tint);

        switch (BaseSpirit)
        {
            case CocktailBase.SunRum:
                await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
                break;
            case CocktailBase.TideGin:
                await CreatureCmd.GainBlock(playerCreature, DynamicVars.Block, null);
                break;
            case CocktailBase.AbyssAbsinthe:
                await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
                break;
        }

        if (!playerCreature.IsAlive)
            return;

        switch (Garnish)
        {
            case CocktailGarnish.MoltenChili:
                await PowerCmd.Apply<StrengthPower>(
                    choiceContext,
                    playerCreature,
                    DynamicVars.Strength.BaseValue,
                    playerCreature,
                    null);
                break;

            case CocktailGarnish.MistIce:
                foreach (CardModel card in PileType.Hand.GetPile(Owner).Cards.ToList())
                {
                    if (!card.EnergyCost.CostsX && card.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
                        card.EnergyCost.AddThisTurn(-DynamicVars["CostReduction"].IntValue, reduceOnly: true);
                }
                break;

            case CocktailGarnish.StarSugar:
                if (playerCreature.CombatState is { } combatState)
                {
                    IReadOnlyList<Creature> enemies = combatState.HittableEnemies;
                    foreach (Creature enemy in enemies)
                        NCombatRoom.Instance?.PlaySplashVfx(enemy, new Color("f6d465"));

                    decimal stacks = DynamicVars["SugarStacks"].BaseValue;
                    await PowerCmd.Apply<VulnerablePower>(choiceContext, enemies, stacks, playerCreature, null);
                    await PowerCmd.Apply<WeakPower>(choiceContext, enemies, stacks, playerCreature, null);
                }
                break;

            case CocktailGarnish.AmberHoney:
                await CreatureCmd.Heal(playerCreature, DynamicVars.Heal.BaseValue);
                if (playerCreature.IsAlive)
                {
                    await PowerCmd.Apply<BlurPower>(
                        choiceContext,
                        playerCreature,
                        DynamicVars["HoneyBlur"].BaseValue,
                        playerCreature,
                        null);
                }
                break;
        }
    }
}

public sealed class ThingsCocktailRumChili : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.SunRum;
    public override CocktailGarnish Garnish => CocktailGarnish.MoltenChili;
}

public sealed class ThingsCocktailRumIce : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.SunRum;
    public override CocktailGarnish Garnish => CocktailGarnish.MistIce;
}

public sealed class ThingsCocktailRumSugar : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.SunRum;
    public override CocktailGarnish Garnish => CocktailGarnish.StarSugar;
}

public sealed class ThingsCocktailRumHoney : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.SunRum;
    public override CocktailGarnish Garnish => CocktailGarnish.AmberHoney;
}

public sealed class ThingsCocktailGinChili : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.TideGin;
    public override CocktailGarnish Garnish => CocktailGarnish.MoltenChili;
}

public sealed class ThingsCocktailGinIce : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.TideGin;
    public override CocktailGarnish Garnish => CocktailGarnish.MistIce;
}

public sealed class ThingsCocktailGinSugar : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.TideGin;
    public override CocktailGarnish Garnish => CocktailGarnish.StarSugar;
}

public sealed class ThingsCocktailGinHoney : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.TideGin;
    public override CocktailGarnish Garnish => CocktailGarnish.AmberHoney;
}

public sealed class ThingsCocktailAbsintheChili : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.AbyssAbsinthe;
    public override CocktailGarnish Garnish => CocktailGarnish.MoltenChili;
}

public sealed class ThingsCocktailAbsintheIce : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.AbyssAbsinthe;
    public override CocktailGarnish Garnish => CocktailGarnish.MistIce;
}

public sealed class ThingsCocktailAbsintheSugar : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.AbyssAbsinthe;
    public override CocktailGarnish Garnish => CocktailGarnish.StarSugar;
}

public sealed class ThingsCocktailAbsintheHoney : ThingsStarlightCocktailBase
{
    public override CocktailBase BaseSpirit => CocktailBase.AbyssAbsinthe;
    public override CocktailGarnish Garnish => CocktailGarnish.AmberHoney;
}
