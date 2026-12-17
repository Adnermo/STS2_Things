using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 【日月轮替】 (Celestial Cycle) — Multi-phase celestial relay passive on “日与月” ("Sun and Moon").
/// Orchestrates BOTH phase transitions across the complete 3-Phase encounter:
///   - Phase 1 (<see cref="ThingsMoonCelestial"/>) -> Phase 2 (<see cref="ThingsSunCelestial"/>):
///       2-beat serene transition (0 HP triggers immediate Moonset into dawn twilight + hidden unhittable state ->
///       next enemy turn colossal Sun rises and spawns <see cref="ThingsSunCelestial"/>).
///   - Phase 2 (<see cref="ThingsSunCelestial"/>) -> Phase 3 (<see cref="ThingsEclipseCelestial"/>):
///       2-beat urgent Solar Eclipse convergence (0 HP ? intent + Sun dip &amp; deep-sea lunar glow -> next enemy turn
///       Sun descends slightly while Moon rises back in front of it, slowly merging through Baily's Beads &amp;
///       Diamond Ring into Total Solar Eclipse!).
/// </summary>
public sealed class ThingsCelestialCyclePower : ThingsPowerModel
{
    private bool _isTransitioning;
    private bool _transitionComplete;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool ShouldScaleInMultiplayer => false;

    public bool IsTransitioning => _isTransitioning;
    public bool TransitionComplete => _transitionComplete;

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (!IsMutable)
                return base.SmartDescriptionLocKey;

            if (Owner?.Monster is ThingsSunCelestial)
            {
                return _isTransitioning
                    ? "THINGS_CELESTIAL_CYCLE_POWER.sunTransitionDescription"
                    : "THINGS_CELESTIAL_CYCLE_POWER.sunSmartDescription";
            }

            return _isTransitioning
                ? "THINGS_CELESTIAL_CYCLE_POWER.moonTransitionDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isTransitioning = false;
        _transitionComplete = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _isTransitioning = false;
        _transitionComplete = false;
        return Task.CompletedTask;
    }

    public void CompleteTransition()
    {
        AssertMutable();
        _isTransitioning = false;
        _transitionComplete = true;
    }

    private bool CanTransition() =>
        IsMutable &&
        Owner is { Side: CombatSide.Enemy, CombatState: { } combatState } &&
        combatState.Enemies.Contains(Owner) &&
        Owner.Monster is ThingsMoonCelestial { EnableSunPhaseTransition: true, HasSpawnedSun: false }
            or ThingsSunCelestial { EnableEclipsePhaseTransition: true, HasSpawnedEclipse: false };

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || creature != Owner || _isTransitioning || _transitionComplete)
            return;

        if (Owner.Monster is ThingsMoonCelestial moon && moon.EnableSunPhaseTransition)
        {
            AssertMutable();
            _isTransitioning = true;
            Flash();
            await moon.TriggerImmediateMoonSetAsync(this);
            return;
        }

        if (Owner.Monster is ThingsSunCelestial sun && sun.EnableEclipsePhaseTransition)
        {
            AssertMutable();
            _isTransitioning = true;
            Flash();
            await sun.TriggerEclipsePendingAsync(this);
            return;
        }

        AssertMutable();
        _isTransitioning = false;
        _transitionComplete = true;
    }

    public override bool ShouldAllowHitting(Creature creature)
    {
        if (creature != Owner)
            return true;
        return !_isTransitioning && !_transitionComplete;
    }

    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature)
    {
        if (creature != Owner)
            return true;
        return !(!_transitionComplete && CanTransition());
    }

    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => !(!_transitionComplete && CanTransition());

    public override bool ShouldStopCombatFromEnding() => !_transitionComplete && CanTransition();

    public override bool ShouldOwnerDeathTriggerFatal() => !(!_transitionComplete && CanTransition());
}
