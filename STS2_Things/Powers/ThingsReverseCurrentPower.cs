using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Monsters;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>Native history supplies the real card; native afflictions carry the visible offer.</summary>
public sealed class ThingsReverseCurrentPower : ThingsPowerModel
{
    public const int MultiplayerStrengthPerPlay = 1;

    private int _pendingCarryBlock;
    private int _lastRecallPoseRound = -1;
    private int _strengthGainedRound = -1;
    private int _strengthGainedThisRound;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.None;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("StrengthAmount", 2), new IntVar("UnplayedBlock", 10)];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pendingCarryBlock = 0;
        _lastRecallPoseRound = -1;
        _strengthGainedRound = -1;
        _strengthGainedThisRound = 0;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        DynamicVars["StrengthAmount"].BaseValue = Owner.Monster is ThingsReverseSalamander monster ? monster.GrowthAmount : Math.Max(1, Amount);
        DynamicVars["UnplayedBlock"].BaseValue = Owner.Monster is ThingsReverseSalamander m ? m.UnplayedRecallBlock : 10;
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
            DynamicVars["StrengthAmount"].BaseValue = Math.Max(0, Amount);
        return Task.CompletedTask;
    }
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [new HoverTip(new LocString("powers", "THINGS_REVERSE_CURRENT_POWER.refluxTitle"),
            new LocString("powers", "THINGS_REVERSE_CURRENT_POWER.refluxDescription")),
         new HoverTip(new LocString("powers", "THINGS_REVERSE_CURRENT_POWER.surgeTitle"),
            new LocString("powers", "THINGS_REVERSE_CURRENT_POWER.surgeDescription")),
         HoverTipFactory.FromPower<StrengthPower>(),
         HoverTipFactory.Static(StaticHoverTip.Block),
         HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];
    private bool IsReturnSource => Owner.IsAlive && CombatState.Enemies
        .FirstOrDefault(c=>c.IsAlive&&c.GetPower<ThingsReverseCurrentPower>()!=null)==Owner;
    internal void FlashSurge() => Flash();

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card.Affliction is not ThingsUpstreamRecall || !IsReturnSource ||
            card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0 || originalCost <= 0m)
        {
            modifiedCost = originalCost;
            return false;
        }
        modifiedCost = Math.Max(0m, originalCost - 1m);
        return true;
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext,Player player)
    {
        if(!IsReturnSource||!player.Creature.IsAlive||player.PlayerCombatState==null)return;
        ClearFor(player);
        bool surging=false;
        if(player.Creature.GetPower<ThingsReverseSurgePower>() is { } surge)
        {
            surging=true;
            await PowerCmd.Remove(surge);
        }
        if(!Owner.IsAlive||!player.Creature.IsAlive)return;

        // Same history predicate as vanilla HistoryCourse. Drawing/autoplay at
        // the start of this turn cannot overwrite the previous turn's history.
        var returned=CombatManager.Instance.History.CardPlaysFinished.LastOrDefault(e=>
            e.Actor==player.Creature&&e.CardPlay.Card.Owner==player&&e.HappenedLastPlayerTurn(player)&&!e.CardPlay.Card.IsDupe&&
            IsReturnEligible(e.CardPlay.Card))?.CardPlay.Card;

        bool posed=false;
        if(returned!=null&&(returned.Pile?.Type==PileType.Hand||player.PlayerCombatState.Hand.Cards.Count<CardPile.MaxCardsInHand))
        {
            FlashRecallOncePerExtendedRound();
            if(Owner.Monster is ThingsReverseSalamander monster)await monster.RecallPose();
            posed=true;
            if(!Owner.IsAlive||!player.Creature.IsAlive)return;
            if(IsReturnEligible(returned)&&returned.Pile?.Type!=PileType.Hand)
                await CardPileCmd.Add(returned,PileType.Hand);
        }
        if(!Owner.IsAlive||!player.Creature.IsAlive)return;

        List<CardModel> targets;
        if(surging)
        {
            targets=player.PlayerCombatState.Hand.Cards
                .Where(c=>ModelDb.Affliction<ThingsUpstreamRecall>().CanAfflict(c))
                .ToList();
        }
        else
        {
            targets=returned!=null&&returned.Pile?.Type==PileType.Hand&&
                    ModelDb.Affliction<ThingsUpstreamRecall>().CanAfflict(returned)
                ?[returned]:[];
        }
        if(targets.Count==0)return;

        if(!posed)
        {
            FlashRecallOncePerExtendedRound();
            if(Owner.Monster is ThingsReverseSalamander monster)await monster.RecallPose();
            if(!Owner.IsAlive||!player.Creature.IsAlive)return;
            targets=targets
                .Where(c=>c.Pile?.Type==PileType.Hand&&ModelDb.Affliction<ThingsUpstreamRecall>().CanAfflict(c))
                .ToList();
            if(targets.Count==0)return;
        }

        int displayStrength = CombatState.Players.Count > 1
            ? Math.Min(MultiplayerStrengthPerPlay, Math.Max(0, Amount))
            : Amount;
        await CardCmd.AfflictAndPreview<ThingsUpstreamRecall>(targets,displayStrength,CardPreviewStyle.None);
        foreach(var card in targets)
            if(card.Affliction is ThingsUpstreamRecall)
                card.InvokeEnergyCostChanged();
    }

    private void FlashRecallOncePerExtendedRound()
    {
        if (MultiplayerCompat.IsExtendedParty(CombatState))
        {
            int round = CombatState.RoundNumber;
            if (_lastRecallPoseRound == round) return;
            _lastRecallPoseRound = round;
        }
        Flash();
    }

    private int ConsumeStrengthGainForPlay(int roundNumber, bool isMultiplayer)
    {
        int cap = Math.Max(0, Amount);
        if (cap <= 0)
            return 0;

        if (!isMultiplayer)
            return cap;

        if (_strengthGainedRound != roundNumber)
        {
            _strengthGainedRound = roundNumber;
            _strengthGainedThisRound = 0;
        }

        int remaining = cap - _strengthGainedThisRound;
        if (remaining <= 0)
            return 0;

        int grant = Math.Min(MultiplayerStrengthPerPlay, remaining);
        _strengthGainedThisRound += grant;
        return grant;
    }

    private static bool IsReturnEligible(CardModel card) =>
        card.Pile?.Type is PileType.Hand or PileType.Draw or PileType.Discard &&
        card.Type is CardType.Attack or CardType.Skill &&
        !card.EnergyCost.CostsX && card.EnergyCost.Canonical>=0 &&
        !card.Keywords.Contains(CardKeyword.Exhaust) &&
        ModelDb.Affliction<ThingsUpstreamRecall>().CanAfflict(card);

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if(cardPlay.Card.Affliction is not ThingsUpstreamRecall||cardPlay.Card.IsDupe||!IsReturnSource)
            return Task.CompletedTask;
        // Playing any Reflux card immediately cancels Reflux (and its -1 cost) on all other cards.
        ClearFor(GetCardPlayActor(cardPlay),except:cardPlay.Card);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext,CardPlay cardPlay)
    {
        if(cardPlay.Card.Affliction is not ThingsUpstreamRecall||cardPlay.Card.IsDupe||!IsReturnSource)return;
        // Clearing all copies of the offer also limits the growth to once per
        // owning player per turn, without unsynchronized card-reference caches.
        var actor=GetCardPlayActor(cardPlay);
        ClearFor(actor);
        if(cardPlay.Card.Affliction is ThingsUpstreamRecall)
        {
            CardCmd.ClearAffliction(cardPlay.Card);
            cardPlay.Card.InvokeEnergyCostChanged();
        }
        bool isMultiplayer=CombatState.Players.Count>1;
        int roundNumber=CombatState.RoundNumber;
        foreach(var enemy in CombatState.Enemies.Where(c=>c.IsAlive&&c.GetPower<ThingsReverseCurrentPower>()!=null).ToArray())
        {
            var current=enemy.GetPower<ThingsReverseCurrentPower>()!;
            int gain=current.ConsumeStrengthGainForPlay(roundNumber,isMultiplayer);
            if(gain<=0)
                continue;
            current.Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext,enemy,gain,enemy,null);
            if(enemy.IsAlive)await CreatureCmd.TriggerAnim(enemy,"PowerUp",.18f);
        }
    }

    public override Task AfterCardChangedPiles(CardModel card,PileType oldPileType,AbstractModel? clonedBy)
    {
        if(card.Affliction is ThingsUpstreamRecall&&card.Pile?.Type==PileType.Exhaust&&oldPileType!=PileType.Play&&IsReturnSource)
        {
            CardCmd.ClearAffliction(card);
            card.InvokeEnergyCostChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext,CombatSide side,IEnumerable<Creature> participants)
    {
        if(!IsReturnSource||side!=CombatSide.Player)return;
        int unplayedOffers=0;
        foreach(var creature in participants)
        {
            if(creature.Player is not { } player)continue;
            if(creature.IsAlive&&player.PlayerCombatState?.AllCards.Any(c=>c.Affliction is ThingsUpstreamRecall)==true)
                unplayedOffers++;
            ClearFor(player);
        }
        if(unplayedOffers<=0)return;
        if(MultiplayerCompat.IsExtendedParty(CombatState))
        {
            int rawPlayers=MultiplayerCompat.GetRawPlayerCount(CombatState);
            int effectivePlayers=MultiplayerCompat.GetEffectivePlayerCount(CombatState);
            int effectiveUnplayed=Math.Max(1,(unplayedOffers*effectivePlayers+rawPlayers-1)/rawPlayers);
            foreach(var enemy in CombatState.Enemies.Where(c=>c.IsAlive&&c.GetPower<ThingsReverseCurrentPower>()!=null).ToArray())
            {
                if(CombatManager.Instance.IsOverOrEnding)return;
                await enemy.GetPower<ThingsReverseCurrentPower>()!.GrantUnplayedRecallBlockAsync(effectiveUnplayed);
            }
            return;
        }
        for(int i=0;i<unplayedOffers;i++)
        {
            foreach(var enemy in CombatState.Enemies.Where(c=>c.IsAlive&&c.GetPower<ThingsReverseCurrentPower>()!=null).ToArray())
            {
                if(CombatManager.Instance.IsOverOrEnding)return;
                await enemy.GetPower<ThingsReverseCurrentPower>()!.GrantUnplayedRecallBlockAsync();
            }
        }
    }

    private async Task GrantUnplayedRecallBlockAsync(int offerCount = 1)
    {
        int unplayedBlock=Owner.Monster is ThingsReverseSalamander m?m.UnplayedRecallBlock:DynamicVars["UnplayedBlock"].IntValue;
        Flash();
        decimal gained=await CreatureCmd.GainBlock(Owner,unplayedBlock*offerCount,ValueProp.Unpowered,null);
        _pendingCarryBlock+=(int)gained;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,CombatSide side,IReadOnlyList<Creature> participants,ICombatState combatState)
    {
        if(side==CombatSide.Enemy&&participants.Contains(Owner))
            _pendingCarryBlock=Math.Clamp(_pendingCarryBlock,0,(int)Owner.Block);
        else if(side==CombatSide.Player)
            _pendingCarryBlock=0;
        return Task.CompletedTask;
    }

    public override async Task AfterBlockCleared(Creature creature)
    {
        if(creature!=Owner||_pendingCarryBlock<=0)return;
        int carry=Math.Max(0,_pendingCarryBlock-(int)Owner.Block);
        _pendingCarryBlock=0;
        if(carry>0&&Owner.IsAlive)
            await CreatureCmd.GainBlock(Owner,carry,ValueProp.Unpowered,null,fast:true);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _pendingCarryBlock=0;
        var state=oldOwner.CombatState;
        if(state!=null&&!state.Enemies.Any(c=>c.IsAlive&&c.GetPower<ThingsReverseCurrentPower>()!=null))
            foreach(var player in state.Players)ClearFor(player);
        return Task.CompletedTask;
    }

    private static void ClearFor(Player player, CardModel? except = null)
    {
        foreach(var card in player.PlayerCombatState?.AllCards.ToArray()??[])
        {
            if(ReferenceEquals(card,except)||card.Affliction is not ThingsUpstreamRecall)continue;
            CardCmd.ClearAffliction(card);
            card.InvokeEnergyCostChanged();
        }
    }
}
