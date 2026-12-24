using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;
using STS2_Things.Platform;

namespace STS2_Things.Monsters;

/// <summary>
/// Non-lethal 3-turn golden DPS trial scarab spawned by 「逃跑的黄金甲虫 / The Gilded Scarab」
/// (<see cref="Events.ThingsGildedScarabEvent"/>). Reuses vanilla <c>shrinker_beetle</c> Spine visuals
/// tinted radiant hammered gold, has exact HP <c>500 * playerCount</c>, NEVER attacks, and burrows away
/// via <see cref="CreatureCmd.Escape"/> on Turn 3.
/// </summary>
public sealed class ThingsGildedScarab : ThingsMonsterModel
{
    public const int BaseHpPerPlayer = 500;
    public const string DigPrepMoveId = "DIG_PREP";
    public const string ShakeGoldMoveId = "SHAKE_GOLD";
    public const string BurrowEscapeMoveId = "BURROW_ESCAPE";

    private static readonly Color GoldTint = new(1.48f, 1.22f, 0.42f, 1f);

    private int _totalDamageTaken;

    public override int MinInitialHp => BaseHpPerPlayer;

    public override int MaxInitialHp => BaseHpPerPlayer;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Insect;

    protected override string CastSfx => "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_cast";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_die";

    protected override string AssetSlug => "shrinker_beetle";

    public int TotalDamageTaken => _totalDamageTaken;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _totalDamageTaken = 0;
    }

    public override Task AfterAddedToRoom()
    {
        int playerCount = Math.Max(1, CombatState?.Players.Count ?? 1);
        int exactHp = BaseHpPerPlayer * playerCount;
        Creature.SetMaxHpInternal(exactHp);
        Creature.SetCurrentHpInternal(exactHp);

        if (CombatState?.Encounter is ThingsGildedScarabEncounter encounter)
            encounter.SetParticipantCount(playerCount);

        var node = Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode();
        if (node?.Visuals is CanvasItem visuals && GodotObject.IsInstanceValid(visuals))
            visuals.Modulate = GoldTint;

        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Creature && result.UnblockedDamage > 0)
        {
            _totalDamageTaken += result.UnblockedDamage;
            SyncEncounterProgress(wasKilled: Creature.IsDead);
        }

        return Task.CompletedTask;
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Creature && !wasRemovalPrevented)
        {
            _totalDamageTaken = Math.Max(_totalDamageTaken, Creature.MaxHp);
            SyncEncounterProgress(wasKilled: true);
        }

        return BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState digPrep = new(DigPrepMoveId, DigPrepMoveAsync, new UnknownIntent());
        MoveState shakeGold = new(ShakeGoldMoveId, ShakeGoldMoveAsync, new UnknownIntent());
        MoveState burrowEscape = new(BurrowEscapeMoveId, BurrowEscapeMoveAsync, new EscapeIntent());

        digPrep.FollowUpState = shakeGold;
        shakeGold.FollowUpState = burrowEscape;
        burrowEscape.FollowUpState = burrowEscape;

        return new MonsterMoveStateMachine([digPrep, shakeGold, burrowEscape], digPrep);
    }

    private async Task DigPrepMoveAsync(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.35f);
    }

    private async Task ShakeGoldMoveAsync(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(CastSfx);
        await CreatureCmd.TriggerAnim(Creature, "Cast", 0.35f);
    }

    private async Task BurrowEscapeMoveAsync(IReadOnlyList<Creature> targets)
    {
        SyncEncounterProgress(wasKilled: false, escaped: true);
        await CreatureCmd.Escape(Creature);
    }

    internal void SyncEncounterProgress(bool wasKilled, bool escaped = false)
    {
        int missingHp = Math.Max(0, Creature.MaxHp - Creature.CurrentHp);
        int effectiveDamage = Math.Max(_totalDamageTaken, missingHp);
        if (CombatState?.Encounter is ThingsGildedScarabEncounter encounter)
            encounter.RecordProgress(effectiveDamage, wasKilled, escaped);
    }
}
