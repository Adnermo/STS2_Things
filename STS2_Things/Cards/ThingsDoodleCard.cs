using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// 【潦草涂鸦】 (Sloppy Doodle) — Whimsical Status card created by 想象之兽 (Beast of Imagination).
/// Costs 1 Energy to Exhaust. Deterministically pre-rolls one of three fixed outcomes as soon as
/// the card is created in combat so the card face directly displays its resolved effect:
///   GainBlock    -> Gain 7 Block
///   DrawCards    -> Draw 1 card
///   RandomDamage -> Deal 7 damage to a random enemy
/// If left unplayed in Hand at Turn End while Beast of Imagination is alive, queues +1 extra
/// active-style card affliction (Scribbled / Collaged / Deconstructed / Blank Space / Encoded)
/// or Boss self-empowerment (Aero / Maximalist) for this player's next turn!
/// </summary>
public sealed class ThingsDoodleCard : ThingsCardModel
{
    public enum DoodleOutcome
    {
        Unrolled = 0,
        GainBlock = 1,
        DrawCards = 2,
        RandomDamage = 3,
    }

    public const int DoodleBlockAmount = 7;
    public const int DoodleDrawAmount = 1;
    public const int DoodleDamageAmount = 7;

    private int _rolledOutcomeRaw = (int)DoodleOutcome.Unrolled;

    public ThingsDoodleCard()
        : base(1, CardType.Status, CardRarity.Status, TargetType.None)
    {
    }

    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public int RolledOutcomeRaw
    {
        get => _rolledOutcomeRaw;
        set
        {
            AssertMutable();
            _rolledOutcomeRaw = value;
        }
    }

    public DoodleOutcome RolledOutcome
    {
        get => Enum.IsDefined(typeof(DoodleOutcome), _rolledOutcomeRaw)
            ? (DoodleOutcome)_rolledOutcomeRaw
            : DoodleOutcome.Unrolled;
        private set => RolledOutcomeRaw = (int)value;
    }

    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool HasTurnEndInHandEffect => true;

    protected override IEnumerable<string> ExtraRunAssetPaths => [PortraitPath];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(DoodleBlockAmount, ValueProp.Unpowered),
        new CardsVar(DoodleDrawAmount),
        new DamageVar(DoodleDamageAmount, ValueProp.Unpowered),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        RolledOutcome is DoodleOutcome.Unrolled or DoodleOutcome.GainBlock
            ? [HoverTipFactory.Static(StaticHoverTip.Block)]
            : [];

    public override void AfterCreated()
    {
        base.AfterCreated();
        if (IsMutable && RolledOutcome == DoodleOutcome.Unrolled && Owner?.Creature.CombatState != null)
        {
            RollOutcomeIfNeeded();
        }
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card == this && IsMutable && RolledOutcome == DoodleOutcome.Unrolled)
        {
            RollOutcomeIfNeeded();
        }

        return Task.CompletedTask;
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        string effectKey = RolledOutcome switch
        {
            DoodleOutcome.GainBlock => "Block",
            DoodleOutcome.DrawCards => "Draw",
            DoodleOutcome.RandomDamage => "Damage",
            _ => "Unrolled",
        };
        description.Add("DoodleEffect", effectKey);
    }

    private DoodleOutcome RollOutcomeIfNeeded()
    {
        if (RolledOutcome != DoodleOutcome.Unrolled)
            return RolledOutcome;

        if (!IsMutable || Owner?.RunState == null)
            return DoodleOutcome.Unrolled;

        RolledOutcome = Owner.RunState.Rng.CombatCardSelection.NextInt(3) switch
        {
            0 => DoodleOutcome.GainBlock,
            1 => DoodleOutcome.DrawCards,
            _ => DoodleOutcome.RandomDamage,
        };
        return RolledOutcome;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || Owner.Creature.IsDead)
            return;

        DoodleOutcome outcome = RollOutcomeIfNeeded();
        switch (outcome)
        {
            case DoodleOutcome.GainBlock:
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, cardPlay);
                break;

            case DoodleOutcome.DrawCards:
                await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
                break;

            case DoodleOutcome.RandomDamage:
            {
                List<Creature> livingEnemies = CombatState.HittableEnemies.ToList();
                if (livingEnemies.Count > 0)
                {
                    Creature target = Owner.RunState.Rng.CombatTargets.NextItem(livingEnemies)!;
                    await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                        .FromCard(this, cardPlay)
                        .Targeting(target)
                        .Unpowered()
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                }
                break;
            }
        }
    }

    protected override Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (CombatState == null || Owner.Creature.IsDead)
            return Task.CompletedTask;

        foreach (Creature enemy in CombatState.Enemies)
        {
            if (enemy.IsAlive &&
                enemy.Monster is ThingsImaginationBeast &&
                enemy.GetPower<ThingsFlowingScribblesPower>() is { } scribbles)
            {
                scribbles.QueuePendingActiveFormAffliction(Owner, 1, flash: true);
                break;
            }
        }

        return Task.CompletedTask;
    }
}
