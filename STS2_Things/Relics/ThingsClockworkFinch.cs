using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;
using STS2_Things.RestSite;

namespace STS2_Things.Relics;

public sealed class ThingsClockworkFinch : ThingsRelicModel
{
    public const int EndTurnDamage = 8;
    public const int EndTurnBlock = 6;
    public const int StageAttack = 1;
    public const int StageDefense = 2;

    private int _upgradeStage = StageAttack;

    public override RelicRarity Rarity => RelicRarity.Event;

    public override bool ShowCounter => true;

    public override int DisplayAmount => UpgradeStage;

    [SavedProperty]
    public int UpgradeStage
    {
        get => _upgradeStage;
        set
        {
            AssertMutable();
            _upgradeStage = Math.Clamp(value, StageAttack, StageDefense);
            RefreshStagePresentation();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(EndTurnDamage, ValueProp.Unpowered),
        new BlockVar(EndTurnBlock, ValueProp.Unpowered),
        new LocalizedStringVar(
            "Terms",
            static owner => FormatTermsFor(owner is ThingsClockworkFinch finch ? finch.UpgradeStage : StageAttack)),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IHoverTip.RemoveDupes(
            HoverTipFactory.FromRelic<ThingsClockworkFinchOverclocked>()
                .Prepend(HoverTipFactory.Static(StaticHoverTip.Block)));

    private static string FormatTermsFor(int stage)
    {
        var terms = new LocString(
            "relics",
            stage >= StageDefense ? "THINGS_CLOCKWORK_FINCH.stage2Terms" : "THINGS_CLOCKWORK_FINCH.stage1Terms");
        terms.Add("Damage", EndTurnDamage);
        terms.Add("Block", EndTurnBlock);
        return terms.GetFormattedText();
    }

    private void RefreshStagePresentation()
    {
        if (LocManager.Instance != null)
        {
            ((StringVar)DynamicVars["Terms"]).StringValue = FormatTermsFor(UpgradeStage);
        }

        InvokeDisplayAmountChanged();
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner.Creature) || Owner.Creature.IsDead)
            return;

        ICombatState? combatState = Owner.Creature.CombatState;
        if (combatState == null)
            return;

        Flash();

        Creature? target = Owner.RunState.Rng.CombatTargets.NextItem(combatState.HittableEnemies);
        if (target != null && target.IsAlive)
        {
            await CreatureCmd.Damage(choiceContext, target, DynamicVars.Damage, Owner.Creature);
        }

        if (UpgradeStage >= StageDefense && !Owner.Creature.IsDead)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
        }
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner || options.Any(o => o is ThingsOverclockFinchRestSiteOption))
            return false;

        options.Add(new ThingsOverclockFinchRestSiteOption(player));
        return true;
    }
}
