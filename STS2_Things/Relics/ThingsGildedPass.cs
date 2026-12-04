using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsGildedPass : ThingsRelicModel
{
    public const int BonusGold = 300;
    public const int GoldPerHp = 10;
    public const int KeepHp = 1;

    private bool _wasUsed;

    public override RelicRarity Rarity => RelicRarity.Event;

    public override bool IsUsedUp => _wasUsed;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(BonusGold),
        new DynamicVar("GoldPerHp", GoldPerHp),
    ];

    [SavedProperty]
    public bool WasUsed
    {
        get => _wasUsed;
        set
        {
            AssertMutable();
            _wasUsed = value;
            if (IsUsedUp)
                Status = RelicStatus.Disabled;
        }
    }

    public override bool ShouldDieLate(Creature creature)
    {
        return creature != Owner.Creature || WasUsed;
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Owner.Creature || WasUsed)
            return;

        Flash();
        WasUsed = true;

        await CreatureCmd.SetCurrentHp(creature, KeepHp);
        await PlayerCmd.GainGold(DynamicVars.Gold.BaseValue, Owner);

        int totalGold = Owner.Gold;
        int goldPerHp = Math.Max(1, DynamicVars["GoldPerHp"].IntValue);
        int convertHp = totalGold / goldPerHp;

        if (totalGold > 0)
            await PlayerCmd.LoseGold(totalGold, Owner);

        if (convertHp > 0)
            await CreatureCmd.Heal(creature, convertHp);
    }
}
