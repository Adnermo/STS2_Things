using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// 【潦草涂鸦】 (Sloppy Doodle) — Whimsical Status card created by 想象之兽 (Beast of Imagination).
/// Costs 1 Energy to Exhaust and triggers a deterministic whimsical random outcome:
///   0 -> Gain 7 Block
///   1 -> Draw 1 card
///   2 -> Deal 7 damage to a random enemy
/// If left unplayed in Hand at Turn End while Beast of Imagination is alive, queues +1 extra
/// active-style card affliction (Scribbled / Collaged / Deconstructed / Blank Space / Encoded)
/// or Boss self-empowerment (Aero / Maximalist) for this player's next turn!
/// </summary>
public sealed class ThingsDoodleCard : ThingsCardModel
{
    public const int DoodleBlockAmount = 7;
    public const int DoodleDrawAmount = 1;
    public const int DoodleDamageAmount = 7;

    public ThingsDoodleCard()
        : base(1, CardType.Status, CardRarity.Status, TargetType.None)
    {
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
    [
        ..HoverTipFactory.FromAffliction<ThingsScribbled>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || Owner.Creature.IsDead)
            return;

        int outcome = Owner.RunState.Rng.CombatCardSelection.NextInt(3);
        switch (outcome)
        {
            case 0:
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, cardPlay);
                break;

            case 1:
                await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
                break;

            default:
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
                else
                {
                    await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, cardPlay);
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
