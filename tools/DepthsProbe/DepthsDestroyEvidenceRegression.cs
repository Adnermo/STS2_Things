using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Godot.Bridge;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Powers;

public partial class DepthsProbeNode
{
    private async Task VerifyDestroyEvidenceRegressions()
    {
        // 0) Bilingual card/power metadata, descriptions, upgrade 1 -> 0, HoverTips, portrait & icons.
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var card = ModelDb.Card<ThingsDestroyEvidence>();
                    Assert(card.EnergyCost.Canonical == 1
                        && card.Type == CardType.Skill
                        && card.Rarity == CardRarity.Uncommon
                        && card.TargetType == TargetType.Self
                        && card.CanonicalKeywords.SequenceEqual([CardKeyword.Retain]),
                        $"Canonical ThingsDestroyEvidence metadata mismatch ({lang}).");
                    Assert(card.Portrait != null
                        && card.Portrait.GetWidth() == 1000
                        && card.Portrait.GetHeight() == 760,
                        $"ThingsDestroyEvidence portrait must load at 1000x760 ({lang}).");

                    string title = card.Title;
                    string desc = card.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!desc.Contains('{') && !desc.Contains('}'),
                        $"ThingsDestroyEvidence description contains unresolved placeholder ({lang}): {desc}");
                    if (lang == "zhs")
                    {
                        Assert(title == "销毁证据"
                            && desc.Contains("本回合")
                            && desc.Contains("奇巧")
                            && desc.Contains("消耗"),
                            $"Unexpected zhs card text: title='{title}', desc='{desc}'.");
                    }
                    else
                    {
                        Assert(title == "Destroy Evidence"
                            && desc.Contains("This turn", StringComparison.OrdinalIgnoreCase)
                            && desc.Contains("Sly")
                            && desc.Contains("Exhaust"),
                            $"Unexpected eng card text: title='{title}', desc='{desc}'.");
                    }

                    Assert(card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("RETAIN", StringComparison.OrdinalIgnoreCase))
                        && card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("SLY", StringComparison.OrdinalIgnoreCase))
                        && card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("EXHAUST", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsDestroyEvidence must expose Retain, Sly, and Exhaust hover tips ({lang}).");

                    var upgraded = (CardModel)card.MutableClone();
                    upgraded.UpgradeInternal();
                    Assert(upgraded.EnergyCost.WasJustUpgraded
                        && upgraded.EnergyCost.GetWithModifiers(CostModifiers.None) == 0,
                        $"Upgraded ThingsDestroyEvidence+ must cost 0 Energy and flag WasJustUpgraded ({lang}, got {upgraded.EnergyCost.GetWithModifiers(CostModifiers.None)}).");
                    upgraded.FinalizeUpgradeInternal();
                    Assert(upgraded.EnergyCost.GetWithModifiers(CostModifiers.None) == 0,
                        $"Finalized ThingsDestroyEvidence+ must stay 0 Energy ({lang}).");

                    var power = ModelDb.Power<ThingsDestroyEvidencePower>();
                    Assert(power.ResolvedBigIconPath.EndsWith("things_destroy_evidence_power.png", StringComparison.Ordinal)
                        && power.BigIcon != null && power.BigIcon.GetWidth() == 256 && power.BigIcon.GetHeight() == 256,
                        $"ThingsDestroyEvidencePower BigIcon must be 256x256 ({lang}, path={power.ResolvedBigIconPath}).");
                    Assert(power.Icon != null && power.Icon.GetWidth() == 64 && power.Icon.GetHeight() == 64,
                        $"ThingsDestroyEvidencePower Icon must be 64x64 ({lang}, path={power.PackedIconPath}).");
                    string powerDesc = power.Description.GetFormattedText();
                    Assert(!powerDesc.Contains('{') && !powerDesc.Contains('}'),
                        $"ThingsDestroyEvidencePower description contains unresolved placeholder ({lang}): {powerDesc}");
                    Assert(power.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("SLY", StringComparison.OrdinalIgnoreCase))
                        && power.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("EXHAUST", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsDestroyEvidencePower must expose Sly and Exhaust hover tips ({lang}).");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Base & Upgraded play, Retain behavior, non-Sly discard exhausts & decrements,
        //    subsequent discard goes to Discard normally, and smartDescription renders cleanly at Amount=1 and Amount=2.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "destroy-ev-core");
            Player player = b.Players[0];
            player.PlayerCombatState!.Energy = 5;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            var card1 = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            var card2 = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            CardCmd.Upgrade(card2);
            Assert(card1.EnergyCost.GetAmountToSpend() == 1 && card2.EnergyCost.GetAmountToSpend() == 0,
                "Base ThingsDestroyEvidence must cost 1 and upgraded must cost 0.");
            Assert(card1.ShouldRetainThisTurn && card2.ShouldRetainThisTurn,
                "Both base and upgraded ThingsDestroyEvidence must Retain.");

            await CardPileCmd.Add(card1, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card1, null, skipCardPileVisuals: true);
            Assert(discard.Cards.Contains(card1) && !exhaust.Cards.Contains(card1),
                "Playing ThingsDestroyEvidence itself must send it to Discard Pile (not Exhaust).");

            ThingsDestroyEvidencePower? power = player.Creature.GetPower<ThingsDestroyEvidencePower>();
            Assert(power != null && power.Amount == 1,
                "Playing base ThingsDestroyEvidence must grant 1 stack of ThingsDestroyEvidencePower.");

            // Check live smartDescription at Amount=1 and Amount=2 in zhs & eng.
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    string s1 = power!.HoverTips.OfType<HoverTip>().First().Description;
                    Assert(!s1.Contains('{') && !s1.Contains('}'),
                        $"SmartDescription at Amount=1 unresolved ({lang}): {s1}");
                    if (lang == "zhs")
                        Assert(s1.Contains("下一张"), $"Expected singular zhs smartDescription, got: {s1}");
                    else
                        Assert(s1.Contains("next non-"), $"Expected singular eng smartDescription, got: {s1}");
                }

                await CardPileCmd.Add(card2, hand, skipVisuals: true);
                await CardCmd.AutoPlay(Choice, card2, null, skipCardPileVisuals: true);
                Assert(power!.Amount == 2,
                    $"Playing second ThingsDestroyEvidence+ must stack power to 2 (got {power.Amount}).");

                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    string s2 = power.HoverTips.OfType<HoverTip>().First().Description;
                    Assert(!s2.Contains('{') && !s2.Contains('}') && s2.Contains("2"),
                        $"SmartDescription at Amount=2 mismatch ({lang}): {s2}");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }

            // Discard 3 non-Sly cards: first 2 exhaust (consuming 2 stacks), 3rd lands in Discard.
            var strike1 = b.State.CreateCard<StrikeSilent>(player);
            var strike2 = b.State.CreateCard<StrikeSilent>(player);
            var defend1 = b.State.CreateCard<DefendSilent>(player);
            await CardPileCmd.Add(strike1, hand, skipVisuals: true);
            await CardPileCmd.Add(strike2, hand, skipVisuals: true);
            await CardPileCmd.Add(defend1, hand, skipVisuals: true);

            await CardCmd.Discard(Choice, strike1);
            Assert(exhaust.Cards.Contains(strike1) && !discard.Cards.Contains(strike1)
                && player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "First non-Sly discard must Exhaust and decrement power 2 -> 1.");

            await CardCmd.Discard(Choice, strike2);
            Assert(exhaust.Cards.Contains(strike2) && !discard.Cards.Contains(strike2)
                && player.Creature.GetPower<ThingsDestroyEvidencePower>() == null,
                "Second non-Sly discard must Exhaust and remove depleted power.");

            await CardCmd.Discard(Choice, defend1);
            Assert(discard.Cards.Contains(defend1) && !exhaust.Cards.Contains(defend1),
                "Third discard after stacks are exhausted must go to Discard Pile normally.");

            DeactivateSyntheticCombat();
        }

        // 2) Sly cards (both innate Reflex and single-turn Sly via CardCmd.ApplySingleTurnSly)
        //    must NOT exhaust and must NOT consume stacks; DiscardAndDraw skips Sly and exhausts the next non-Sly card.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "destroy-ev-sly");
            Player player = b.Players[0];
            player.PlayerCombatState!.Energy = 5;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            var card = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            await CardPileCmd.Add(card, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, null, skipCardPileVisuals: true);
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "Precondition: 1 stack of ThingsDestroyEvidencePower.");

            // Innate Sly card (Reflex): discarding must auto-play (draw 2), NOT exhaust, and keep 1 stack.
            var drawFiller1 = b.State.CreateCard<StrikeSilent>(player);
            var drawFiller2 = b.State.CreateCard<DefendSilent>(player);
            await CardPileCmd.Add(drawFiller1, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(drawFiller2, draw, CardPilePosition.Top, skipVisuals: true);
            var reflex = b.State.CreateCard<Reflex>(player);
            await CardPileCmd.Add(reflex, hand, skipVisuals: true);
            await CardCmd.Discard(Choice, reflex);

            Assert(!exhaust.Cards.Contains(reflex) && discard.Cards.Contains(reflex),
                "Discarding innate Sly Reflex must NOT Exhaust it.");
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "Discarding innate Sly Reflex must preserve ThingsDestroyEvidencePower stack.");

            // Single-turn Sly card (HandTrick style via CardCmd.ApplySingleTurnSly): must also skip and preserve stack.
            var slyDefend = b.State.CreateCard<DefendSilent>(player);
            await CardPileCmd.Add(slyDefend, hand, skipVisuals: true);
            CardCmd.ApplySingleTurnSly(slyDefend);
            Assert(slyDefend.IsSlyThisTurn, "Precondition: ApplySingleTurnSly sets IsSlyThisTurn.");
            await CardCmd.Discard(Choice, slyDefend);

            Assert(!exhaust.Cards.Contains(slyDefend) && discard.Cards.Contains(slyDefend),
                "Discarding single-turn Sly card must NOT Exhaust it.");
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "Discarding single-turn Sly card must preserve ThingsDestroyEvidencePower stack.");

            // DiscardAndDraw (Calculated Gamble flow) over [Reflex, Strike, Defend] with 1 stack:
            // Reflex skips & auto-plays, Strike exhausts (stack 1 -> 0), Defend goes to Discard.
            var gambleReflex = b.State.CreateCard<Reflex>(player);
            var gambleStrike = b.State.CreateCard<StrikeSilent>(player);
            var gambleDefend = b.State.CreateCard<DefendSilent>(player);
            await CardPileCmd.Add(gambleReflex, hand, skipVisuals: true);
            await CardPileCmd.Add(gambleStrike, hand, skipVisuals: true);
            await CardPileCmd.Add(gambleDefend, hand, skipVisuals: true);
            await CardCmd.DiscardAndDraw(Choice, [gambleReflex, gambleStrike, gambleDefend], 0);

            Assert(!exhaust.Cards.Contains(gambleReflex) && discard.Cards.Contains(gambleReflex),
                "DiscardAndDraw must not exhaust Sly Reflex.");
            Assert(exhaust.Cards.Contains(gambleStrike) && !discard.Cards.Contains(gambleStrike),
                "DiscardAndDraw must exhaust the first non-Sly card (Strike).");
            Assert(discard.Cards.Contains(gambleDefend) && !exhaust.Cards.Contains(gambleDefend),
                "DiscardAndDraw must send the second non-Sly card (Defend) to Discard once stack is spent.");
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>() == null,
                "ThingsDestroyEvidencePower must be depleted after exhausting Strike.");

            // Draw-pile discard (ThingsPackUp synergy): discarding a non-Sly card from Draw Pile exhausts it.
            var cardForDrawDiscard = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            await CardPileCmd.Add(cardForDrawDiscard, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, cardForDrawDiscard, null, skipCardPileVisuals: true);
            var drawStrike = b.State.CreateCard<StrikeSilent>(player);
            await CardPileCmd.Add(drawStrike, draw, CardPilePosition.Top, skipVisuals: true);
            await CardCmd.Discard(Choice, drawStrike);
            Assert(exhaust.Cards.Contains(drawStrike) && !discard.Cards.Contains(drawStrike)
                && player.Creature.GetPower<ThingsDestroyEvidencePower>() == null,
                "Discarding a non-Sly card from Draw Pile (ThingsPackUp synergy) must Exhaust it.");

            DeactivateSyntheticCombat();
        }

        // 3) End-of-turn flush does NOT exhaust flushed hand cards;
        //    Enemy AfterSideTurnEnd does NOT clear player's power; Player AfterSideTurnEnd removes remaining stacks.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "destroy-ev-eot");
            Player player = b.Players[0];
            player.PlayerCombatState!.Energy = 5;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            var playedCard = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            await CardPileCmd.Add(playedCard, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, playedCard, null, skipCardPileVisuals: true);

            var retainedCopy = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            var flushedStrike = b.State.CreateCard<StrikeSilent>(player);
            await CardPileCmd.Add(retainedCopy, hand, skipVisuals: true);
            await CardPileCmd.Add(flushedStrike, hand, skipVisuals: true);

            // Enemy turn end must not clear player's Buff.
            await Hook.AfterSideTurnEnd(b.State, CombatSide.Enemy, b.Enemies.ToArray());
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "Enemy AfterSideTurnEnd must not remove player's ThingsDestroyEvidencePower.");

            // Native end-of-turn FlushPlayerHand flow: Retain copy stays in hand, Strike flushes to Discard without exhausting.
            CardModel[] cardsToRetain = hand.Cards.Where(c => c.ShouldRetainThisTurn).ToArray();
            CardModel[] cardsToFlush = hand.Cards.Where(c => !c.ShouldRetainThisTurn).ToArray();
            Assert(cardsToRetain.Contains(retainedCopy) && cardsToFlush.Contains(flushedStrike),
                "Unplayed ThingsDestroyEvidence must be retained while Strike is marked for end-of-turn flush.");

            await CardPileCmd.Add(cardsToFlush, PileType.Discard);
            await Hook.AfterFlush(b.State, player, Choice, cardsToFlush, cardsToRetain);

            Assert(discard.Cards.Contains(flushedStrike) && !exhaust.Cards.Contains(flushedStrike),
                "End-of-turn hand flush must NOT trigger ThingsDestroyEvidencePower or exhaust flushed cards.");
            Assert(hand.Cards.Contains(retainedCopy),
                "Retained ThingsDestroyEvidence must remain in Hand after end-of-turn flush.");
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "End-of-turn hand flush must NOT consume ThingsDestroyEvidencePower stacks.");

            // Native AfterSideTurnEnd for Player side cleans up unused remaining stacks.
            await Hook.AfterSideTurnEnd(b.State, CombatSide.Player, [player.Creature]);
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>() == null,
                "Player AfterSideTurnEnd must remove remaining ThingsDestroyEvidencePower.");

            DeactivateSyntheticCombat();
        }

        // 4) Multiplayer isolation: Player 2 discarding a non-Sly card must not trigger or consume Player 1's power.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 2, ascension: 0, seed: "destroy-ev-mp");
            Player p1 = b.Players[0];
            Player p2 = b.Players[1];
            p1.PlayerCombatState!.Energy = 5;
            p2.PlayerCombatState!.Energy = 5;

            var p1Card = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(p1);
            await CardPileCmd.Add(p1Card, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, p1Card, null, skipCardPileVisuals: true);

            var p2Strike = b.State.CreateCard<StrikeSilent>(p2);
            await CardPileCmd.Add(p2Strike, PileType.Hand.GetPile(p2), skipVisuals: true);
            await CardCmd.Discard(Choice, p2Strike);

            Assert(PileType.Discard.GetPile(p2).Cards.Contains(p2Strike)
                && !PileType.Exhaust.GetPile(p2).Cards.Contains(p2Strike),
                "Teammate discarding a card must NOT exhaust under Player 1's ThingsDestroyEvidencePower.");
            Assert(p1.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "Teammate discarding a card must NOT consume Player 1's ThingsDestroyEvidencePower.");

            var p1Strike = b.State.CreateCard<StrikeSilent>(p1);
            await CardPileCmd.Add(p1Strike, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardCmd.Discard(Choice, p1Strike);
            Assert(PileType.Exhaust.GetPile(p1).Cards.Contains(p1Strike)
                && p1.Creature.GetPower<ThingsDestroyEvidencePower>() == null,
                "Player 1's own subsequent non-Sly discard must still exhaust and consume Player 1's power.");

            DeactivateSyntheticCombat();
        }

        await VerifyPackUpSlyRegressions();

        GD.Print("DESTROY_EVIDENCE_REGRESSION_PASS ThingsDestroyEvidence + ThingsDestroyEvidencePower + ThingsPackUp(Sly) fully verified.");
    }

    private sealed class TargetCardSelector(CardModel target) : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(
            IEnumerable<CardModel> options,
            int minSelect,
            int maxSelect)
        {
            CardModel[] list = options.ToArray();
            if (list.Contains(target))
                return Task.FromResult<IEnumerable<CardModel>>([target]);
            int take = Math.Clamp(1, minSelect, maxSelect);
            return Task.FromResult<IEnumerable<CardModel>>(list.Take(take).ToArray());
        }

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives) =>
            throw new NotSupportedException();
    }

    private static IDisposable PushTargetCardSelector(RunState runState, Player player, CardModel target)
    {
        var selector = new TargetCardSelector(target);
        System.Reflection.PropertyInfo? stackProp = typeof(RunManager).GetProperty(
            "CardSelectorStack", BindingFlags.Instance | BindingFlags.Public);
        if (stackProp is not null)
        {
            object stack = Activator.CreateInstance(stackProp.PropertyType, [runState])
                ?? throw new InvalidOperationException("Failed to construct CardSelectorStack.");
            stackProp.SetValue(RunManager.Instance, stack);
            System.Reflection.MethodInfo push = stack.GetType().GetMethod(
                "PushSelector", BindingFlags.Instance | BindingFlags.Public, [typeof(Player), typeof(ICardSelector)])
                ?? throw new MissingMethodException(stack.GetType().FullName, "PushSelector");
            return (IDisposable)push.Invoke(stack, [player, selector])!;
        }

        System.Reflection.PropertyInfo? netServiceProp = typeof(RunManager).GetProperty(
            "NetService", BindingFlags.Instance | BindingFlags.Public);
        if (netServiceProp is not null && netServiceProp.GetValue(RunManager.Instance) is null)
        {
            netServiceProp.SetValue(RunManager.Instance, new NetSingleplayerGameService());
        }

        System.Reflection.MethodInfo legacyPush = typeof(CardSelectCmd).GetMethod(
            "PushSelector", BindingFlags.Static | BindingFlags.Public, [typeof(ICardSelector), typeof(bool)])
            ?? throw new MissingMethodException(typeof(CardSelectCmd).FullName, "PushSelector");
        return (IDisposable)legacyPush.Invoke(null, [selector, false])!;
    }

    private async Task VerifyPackUpSlyRegressions()
    {
        // 0) Bilingual ThingsPackUp metadata, Sly wording & HoverTips.
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var packUp = ModelDb.Card<ThingsPackUp>();
                    string desc = packUp.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!desc.Contains('{') && !desc.Contains('}'),
                        $"ThingsPackUp description contains unresolved placeholder ({lang}): {desc}");
                    if (lang == "zhs")
                        Assert(packUp.Title == "整顿" && desc.Contains("奇巧"), $"Unexpected zhs Pack Up text: {desc}");
                    else
                        Assert(packUp.Title == "Pack Up" && desc.Contains("Sly"), $"Unexpected eng Pack Up text: {desc}");

                    Assert(packUp.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("SLY", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsPackUp must expose Sly hover tip ({lang}).");
                    Assert(packUp.CanonicalKeywords.SequenceEqual([CardKeyword.Exhaust]),
                        $"Base ThingsPackUp must have Exhaust keyword ({lang}).");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Playing ThingsPackUp and discarding Sly cards from Draw Pile triggers Sly (Tactician, Reflex, FlickFlack, SoulfyshDisease, dynamic Sly),
        //    while discarding a non-Sly card (Strike) only discards without playing.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "packup-sly");
            Player player = b.Players[0];
            var enemy = b.Enemies[0];
            player.PlayerCombatState!.Energy = 3;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            // Case 1a: Innate Sly Tactician in Draw Pile -> +1 Energy when discarded by ThingsPackUp.
            var drawTop1 = b.State.CreateCard<DefendSilent>(player);
            var tactician = b.State.CreateCard<Tactician>(player);
            await CardPileCmd.Add(tactician, draw, CardPilePosition.Bottom, skipVisuals: true);
            await CardPileCmd.Add(drawTop1, draw, CardPilePosition.Top, skipVisuals: true);
            var packUp1 = (ThingsPackUp)b.State.CreateCard<ThingsPackUp>(player);
            await CardPileCmd.Add(packUp1, hand, skipVisuals: true);

            int energyBefore = player.PlayerCombatState.Energy;
            using (PushTargetCardSelector(b.Run, player, tactician))
            {
                await CardCmd.AutoPlay(Choice, packUp1, null, skipCardPileVisuals: true);
            }
            Assert(hand.Cards.Contains(drawTop1), "ThingsPackUp must draw 1 card before draw-pile discard.");
            Assert(player.PlayerCombatState.Energy == energyBefore + 1,
                $"Discarding Sly Tactician via ThingsPackUp must trigger Sly (+1 Energy; before={energyBefore}, after={player.PlayerCombatState.Energy}).");
            Assert(discard.Cards.Contains(tactician) && exhaust.Cards.Contains(packUp1),
                "Tactician must finish in Discard Pile and base ThingsPackUp must Exhaust.");

            // Case 1b: Innate Sly Attack FlickFlack in Draw Pile -> deals 7 damage to enemy.
            var drawTop2 = b.State.CreateCard<DefendSilent>(player);
            var flickFlack = b.State.CreateCard<FlickFlack>(player);
            await CardPileCmd.Add(flickFlack, draw, CardPilePosition.Bottom, skipVisuals: true);
            await CardPileCmd.Add(drawTop2, draw, CardPilePosition.Top, skipVisuals: true);
            var packUp2 = (ThingsPackUp)b.State.CreateCard<ThingsPackUp>(player);
            CardCmd.Upgrade(packUp2);
            await CardPileCmd.Add(packUp2, hand, skipVisuals: true);

            int enemyHpBefore = enemy.CurrentHp;
            using (PushTargetCardSelector(b.Run, player, flickFlack))
            {
                await CardCmd.AutoPlay(Choice, packUp2, null, skipCardPileVisuals: true);
            }
            Assert(enemyHpBefore - enemy.CurrentHp == 7,
                $"Discarding Sly FlickFlack via ThingsPackUp must trigger Sly and deal 7 damage (delta={enemyHpBefore - enemy.CurrentHp}).");
            Assert(discard.Cards.Contains(flickFlack) && discard.Cards.Contains(packUp2) && !exhaust.Cards.Contains(packUp2),
                "Upgraded ThingsPackUp+ must go to Discard Pile (not Exhaust).");

            // Case 1c: Dynamic Sly (ApplyKeyword Sly on DefendSilent) -> gains 5 Block when discarded from Draw Pile.
            var drawTop3 = b.State.CreateCard<StrikeSilent>(player);
            var slyDefend = b.State.CreateCard<DefendSilent>(player);
            CardCmd.ApplyKeyword(slyDefend, CardKeyword.Sly);
            await CardPileCmd.Add(slyDefend, draw, CardPilePosition.Bottom, skipVisuals: true);
            await CardPileCmd.Add(drawTop3, draw, CardPilePosition.Top, skipVisuals: true);
            var packUp3 = (ThingsPackUp)b.State.CreateCard<ThingsPackUp>(player);
            await CardPileCmd.Add(packUp3, hand, skipVisuals: true);

            int blockBefore = player.Creature.Block;
            using (PushTargetCardSelector(b.Run, player, slyDefend))
            {
                await CardCmd.AutoPlay(Choice, packUp3, null, skipCardPileVisuals: true);
            }
            Assert(player.Creature.Block == blockBefore + 5,
                $"Discarding dynamically-Sly Defend via ThingsPackUp must grant +5 Block (before={blockBefore}, after={player.Creature.Block}).");

            // Case 1d: Non-Sly StrikeSilent in Draw Pile -> goes to Discard WITHOUT playing (enemy HP unchanged).
            var drawTop4 = b.State.CreateCard<DefendSilent>(player);
            var plainStrike = b.State.CreateCard<StrikeSilent>(player);
            await CardPileCmd.Add(plainStrike, draw, CardPilePosition.Bottom, skipVisuals: true);
            await CardPileCmd.Add(drawTop4, draw, CardPilePosition.Top, skipVisuals: true);
            var packUp4 = (ThingsPackUp)b.State.CreateCard<ThingsPackUp>(player);
            await CardPileCmd.Add(packUp4, hand, skipVisuals: true);

            int enemyHpBeforePlain = enemy.CurrentHp;
            using (PushTargetCardSelector(b.Run, player, plainStrike))
            {
                await CardCmd.AutoPlay(Choice, packUp4, null, skipCardPileVisuals: true);
            }
            Assert(enemy.CurrentHp == enemyHpBeforePlain && discard.Cards.Contains(plainStrike) && !exhaust.Cards.Contains(plainStrike),
                "Discarding a non-Sly Strike via ThingsPackUp must NOT auto-play it.");

            // Case 1e: Synergy with ThingsDestroyEvidencePower:
            //   - Selecting Sly Tactician -> triggers Sly (+1 Energy), does NOT exhaust, preserves Destroy Evidence stack.
            //   - Selecting non-Sly Strike -> exhausts Strike and consumes Destroy Evidence stack.
            var deCard = (ThingsDestroyEvidence)b.State.CreateCard<ThingsDestroyEvidence>(player);
            await CardPileCmd.Add(deCard, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, deCard, null, skipCardPileVisuals: true);
            Assert(player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "Precondition: Destroy Evidence active for Pack Up synergy test.");

            var drawTop5 = b.State.CreateCard<DefendSilent>(player);
            var synTactician = b.State.CreateCard<Tactician>(player);
            await CardPileCmd.Add(synTactician, draw, CardPilePosition.Bottom, skipVisuals: true);
            await CardPileCmd.Add(drawTop5, draw, CardPilePosition.Top, skipVisuals: true);
            var packUp5 = (ThingsPackUp)b.State.CreateCard<ThingsPackUp>(player);
            await CardPileCmd.Add(packUp5, hand, skipVisuals: true);

            int energyBeforeSyn = player.PlayerCombatState.Energy;
            using (PushTargetCardSelector(b.Run, player, synTactician))
            {
                await CardCmd.AutoPlay(Choice, packUp5, null, skipCardPileVisuals: true);
            }
            Assert(player.PlayerCombatState.Energy == energyBeforeSyn + 1
                && discard.Cards.Contains(synTactician)
                && !exhaust.Cards.Contains(synTactician)
                && player.Creature.GetPower<ThingsDestroyEvidencePower>()?.Amount == 1,
                "With Destroy Evidence active, Pack Up discarding Sly Tactician must trigger Sly without exhausting or spending Destroy Evidence.");

            var drawTop6 = b.State.CreateCard<DefendSilent>(player);
            var synStrike = b.State.CreateCard<StrikeSilent>(player);
            await CardPileCmd.Add(synStrike, draw, CardPilePosition.Bottom, skipVisuals: true);
            await CardPileCmd.Add(drawTop6, draw, CardPilePosition.Top, skipVisuals: true);
            var packUp6 = (ThingsPackUp)b.State.CreateCard<ThingsPackUp>(player);
            await CardPileCmd.Add(packUp6, hand, skipVisuals: true);

            using (PushTargetCardSelector(b.Run, player, synStrike))
            {
                await CardCmd.AutoPlay(Choice, packUp6, null, skipCardPileVisuals: true);
            }
            Assert(exhaust.Cards.Contains(synStrike)
                && !discard.Cards.Contains(synStrike)
                && player.Creature.GetPower<ThingsDestroyEvidencePower>() == null,
                "With Destroy Evidence active, Pack Up discarding non-Sly Strike must Exhaust Strike and spend Destroy Evidence.");

            DeactivateSyntheticCombat();
        }
    }

    private async Task RenderDestroyEvidencePreviewAsync()
    {
        string outDir = Path.Combine(_output, "destroy_evidence_cards");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsDestroyEvidence).Assembly); } catch { }

        var silent = Player.CreateForNewRun<Silent>(UnlockState.all, 2UL);
        var run = NativeRun(
            [silent],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "destroy-evidence-render");

        var viewport = new SubViewport
        {
            Size = new Vector2I(540, 720),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);
        GetTree().Root.Size = viewport.Size;

        var backdrop = new ColorRect
        {
            Color = new Color(0.075f, 0.088f, 0.122f, 1.0f),
            Size = new Vector2(540, 720),
        };
        viewport.AddChild(backdrop);

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for Destroy Evidence card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        string prevLang = LocManager.Instance.Language;
        TestMode.IsOn = false;
        try
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                var baseCard = run.CreateCard<ThingsDestroyEvidence>(silent);
                var upgradedCard = run.CloneCard(baseCard);
                upgradedCard.UpgradeInternal();
                upgradedCard.FinalizeUpgradeInternal();
                upgradedCard.UpgradePreviewType = CardUpgradePreviewType.Deck;

                var packUpBase = run.CreateCard<ThingsPackUp>(silent);
                var packUpUpgraded = run.CloneCard(packUpBase);
                packUpUpgraded.UpgradeInternal();
                packUpUpgraded.FinalizeUpgradeInternal();
                packUpUpgraded.UpgradePreviewType = CardUpgradePreviewType.Deck;

                foreach (var (fileName, cardModel, isUpgrade) in new[]
                {
                    ($"things_destroy_evidence_{lang}_base.png", (CardModel)baseCard, false),
                    ($"things_destroy_evidence_{lang}_upgraded.png", upgradedCard, true),
                    ($"things_pack_up_{lang}_base.png", (CardModel)packUpBase, false),
                    ($"things_pack_up_{lang}_upgraded.png", packUpUpgraded, true),
                })
                {
                    NCard nCard = cardScene!.Instantiate<NCard>();
                    nCard.Model = cardModel;
                    nCard.Position = new Vector2(276f, 368f);
                    nCard.Scale = new Vector2(1.44f, 1.44f);
                    viewport.AddChild(nCard);

                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    if (isUpgrade)
                        nCard.ShowUpgradePreview();
                    else
                        nCard.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);

                    for (int f = 0; f < 4; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                    Assert(cardModel.Portrait != null, $"Native NCard loaded portrait for {fileName}");
                    using Image img = viewport.GetTexture().GetImage();
                    string dst = Path.Combine(outDir, fileName);
                    Error err = img.SavePng(dst);
                    Assert(err == Error.Ok, $"Saved card preview PNG {dst} ({err}).");
                    GD.Print($"[RenderDestroyEvidence] Saved {fileName}");

                    viewport.RemoveChild(nCard);
                    nCard.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }
        }
        finally
        {
            LocManager.Instance.SetLanguage(prevLang);
            TestMode.IsOn = prevTestMode;
            RemoveChild(viewport);
            viewport.QueueFree();
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
        }
    }
}
