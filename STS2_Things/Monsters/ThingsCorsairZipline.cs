using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Encounters;
using STS2_Things.Visuals;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 索道锚桩 (Zip-line Anchor) — Permanently severable deck pulley anchor bolted to the ruined carriage
/// rail (<c>zipline_a</c> = lane <c>0</c>, <c>zipline_b</c> = lane <c>1</c>).
/// Performs no attacks (<see cref="HiddenIntent"/>); solely keeps its boarding zip-line taut.
/// Destroying it permanently snaps its cable and notifies <see cref="ThingsCorsairGalleon"/>.
/// </summary>
public sealed class ThingsCorsairZipline : ThingsSpineMonster
{
    public const string CableHoldMoveId = "CABLE_HOLD";

    public const int BaseMinInitialHp = 56;
    public const int AscensionMinInitialHp = 62;
    public const int BaseMaxInitialHp = 62;
    public const int AscensionMaxInitialHp = 68;

    private int _laneIndex;
    private bool _laneIndexExplicit;
    private bool _deathNotified;

    protected override string AssetSlug => "corsair_zipline";

    /// <summary>
    /// Lane index (<c>0</c> = <c>zipline_a</c>, <c>1</c> = <c>zipline_b</c>).
    /// Automatically infers <c>1</c> when mounted in <c>zipline_b</c> without an explicit assignment.
    /// </summary>
    public int LaneIndex
    {
        get => ResolvedLaneIndex;
        set
        {
            _laneIndex = Math.Clamp(value, 0, ThingsCorsairGalleon.InitialLineCount - 1);
            _laneIndexExplicit = true;
        }
    }

    public int ResolvedLaneIndex
    {
        get
        {
            if (_laneIndexExplicit)
                return _laneIndex;

            return string.Equals(TryGetCreature()?.SlotName, ThingsCorsairGalleonEncounter.ZiplineBSlot, StringComparison.Ordinal)
                ? 1
                : 0;
        }
    }

    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMinInitialHp, BaseMinInitialHp);

    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, AscensionMaxInitialHp, BaseMaxInitialHp);

    public override bool CanChangeScale => false;

    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Armor;

    public override string HurtSfx => "event:/sfx/enemy/enemy_attacks/mechaknight/mechaknight_hurt";

    public override string DeathSfx => "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<MinionPower>().ResolvedBigIconPath,
    ]);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _laneIndex = 0;
        _laneIndexExplicit = false;
        _deathNotified = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature != null && Creature.IsAlive && !Creature.HasPower<MinionPower>())
        {
            await PowerCmd.Apply<MinionPower>(
                new ThrowingPlayerChoiceContext(),
                Creature,
                1m,
                Creature,
                null);
        }

        if (Creature != null && TestMode.IsOff)
        {
            NCreature? node = GetCreatureNode(Creature) ?? Creature.GetCreatureNode();
            if (node != null && NCorsairZiplineCable.Active is { } cable)
            {
                cable.RegisterAnchorNode(ResolvedLaneIndex, node);
            }
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var hold = new MoveState(
            CableHoldMoveId,
            CableHoldMove,
            new HiddenIntent());
        hold.FollowUpState = hold;
        return new MonsterMoveStateMachine([hold], hold);
    }

    private static Task CableHoldMove(IReadOnlyList<Creature> targets) => Task.CompletedTask;

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await BaseAfterDeathAsync(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
        if (creature != Creature || wasRemovalPrevented || creature.IsAlive || _deathNotified)
            return;

        _deathNotified = true;
        int lane = ResolvedLaneIndex;

        if (CombatState != null)
        {
            foreach (Creature enemy in CombatState.Enemies)
            {
                if (enemy.Monster is ThingsCorsairGalleon ship)
                {
                    await ship.OnZiplineAnchorDiedAsync(choiceContext, lane);
                    return;
                }
            }
        }

        NCorsairZiplineCable.Active?.SnapLane(lane);
    }
}
