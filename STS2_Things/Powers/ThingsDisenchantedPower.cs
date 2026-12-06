using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 祛魅 (Disenchanted) — Signature Boss buff granted by 想象之兽 (Beast of Imagination)
/// during its Realism documentary form (【现实形态】).
///
/// While any living creature in combat holds <see cref="ThingsDisenchantedPower"/>,
/// all 7 core stat modifiers across ALL creatures (<see cref="StrengthPower"/>,
/// <see cref="DexterityPower"/>, <see cref="FocusPower"/>, <see cref="VigorPower"/>,
/// <see cref="VulnerablePower"/>, <see cref="WeakPower"/>, and <see cref="FrailPower"/>)
/// are temporarily neutralized without mutating or deleting stacks (and <see cref="VigorPower"/>
/// stacks are preserved instead of wasted while suppressed to 0). When removed or when the
/// Boss dies, all original stacks resume full effect immediately.
/// </summary>
public sealed class ThingsDisenchantedPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromPower<FocusPower>(),
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<FrailPower>(),
    ];

    /// <summary>
    /// Zero-allocation check returning <c>true</c> iff any living creature in
    /// <paramref name="combatState"/> currently holds an active <see cref="ThingsDisenchantedPower"/>.
    /// </summary>
    public static bool IsActiveInCombat(ICombatState? combatState)
    {
        if (combatState == null)
            return false;

        IReadOnlyList<Creature> creatures = combatState.Creatures;
        for (int i = 0; i < creatures.Count; i++)
        {
            Creature creature = creatures[i];
            if (creature == null || !creature.IsAlive)
                continue;

            IReadOnlyList<PowerModel> powers = creature.Powers;
            for (int j = 0; j < powers.Count; j++)
            {
                if (powers[j] is ThingsDisenchantedPower { Amount: > 0 })
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Fast zero-allocation guard used by Harmony prefixes on vanilla stat powers.
    /// Safe on canonical/detached prototypes because <see cref="AbstractModel.IsMutable"/>
    /// is verified before accessing <see cref="PowerModel.Owner"/>.
    /// </summary>
    public static bool IsActiveForPower(PowerModel? power)
    {
        if (power == null || !power.IsMutable)
            return false;

        ICombatState? combatState = power.Owner?.CombatState;
        return combatState != null && IsActiveInCombat(combatState);
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshCombatUi(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        RefreshCombatUi(oldOwner);
        return Task.CompletedTask;
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Owner && !wasRemovalPrevented)
        {
            RefreshCombatUi(Owner);
        }

        return Task.CompletedTask;
    }

    private static void RefreshCombatUi(Creature? referenceCreature)
    {
        if (referenceCreature == null ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(referenceCreature))
        {
            return;
        }

        ICombatState? combatState = referenceCreature.CombatState;
        if (combatState == null)
            return;

        IReadOnlyList<Creature> enemies = combatState.Enemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            Creature enemy = enemies[i];
            if (enemy.IsAlive && enemy.IsMonster)
            {
                Sts2VersionSeam.RefreshMonsterIntentsUi(enemy);
            }
        }

        IReadOnlyList<Player> players = combatState.Players;
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            player.PlayerCombatState?.RecalculateCardValues();

            if (Sts2VersionSeam.GetCreatureNode(player.Creature) is { OrbManager: { } orbManager } &&
                GodotObject.IsInstanceValid(orbManager))
            {
                orbManager.UpdateVisuals(OrbEvokeType.None);
            }
        }
    }
}
