using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 构图锚点 (Composition Anchor) — Signature innate power on <see cref="ThingsStillLifeFrame"/>.
/// Sustains <see cref="ThingsUnframedPortrait"/>'s <see cref="ThingsCanvasRetreatPower"/>.
/// When the last living Still-Life Frame is destroyed, permanently removes Canvas Retreat from every living
/// Portrait; if a Portrait is currently hiding inside its frame, immediately wrenches it out, strips
/// <see cref="IntangiblePower"/>, and applies 1 <see cref="VulnerablePower"/>.
/// </summary>
public sealed class ThingsCompositionAnchorPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThingsCanvasRetreatPower>(),
        HoverTipFactory.FromPower<IntangiblePower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
    ];

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner ||
            wasRemovalPrevented ||
            !IsMutable ||
            Owner == null ||
            CombatState == null ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
        {
            return;
        }

        // Only shatter the gallery anchor when no other living Still-Life Frame remains.
        bool hasOtherLivingStillLife = CombatState.Enemies.Any(e =>
            e != Owner &&
            e.IsAlive &&
            e.Monster is ThingsStillLifeFrame);
        if (hasOtherLivingStillLife)
            return;

        List<ThingsUnframedPortrait> livingPortraits = CombatState.Enemies
            .Where(e => e.IsAlive && e.Monster is ThingsUnframedPortrait)
            .Select(e => (ThingsUnframedPortrait)e.Monster!)
            .ToList();

        if (livingPortraits.Count == 0)
            return;

        Flash();
        foreach (ThingsUnframedPortrait portrait in livingPortraits)
        {
            if (!portrait.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await portrait.OnStillLifeDestroyedAsync(choiceContext);
        }
    }
}
