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
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;

public partial class DepthsProbeNode
{
    private static async Task<(RunState Run, CombatState State, Player Player, List<MegaCrit.Sts2.Core.Entities.Creatures.Creature> Enemies)> StartCharacterBattleAsync<TChar>(
        EncounterModel canonical,
        string seed)
        where TChar : CharacterModel
    {
        DeactivateSyntheticCombat();
        var player = Player.CreateForNewRun<TChar>(UnlockState.all, 1UL);
        var run = NativeRun(
            [player],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            seed);
        run.CurrentActIndex = 1;
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, NativeAscension(0));
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());

        var encounter = canonical.ToMutable();
        run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, encounter.Id);
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);

        player.ResetCombatState();
        room.CombatState.AddPlayer(player);
        player.PopulateCombatState(run.Rng.Shuffle, room.CombatState);

        encounter.GenerateMonstersWithSlots(run);
        foreach (var (monster, slot) in encounter.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            monster.SetUpForCombat();
            monster.RollMove([player.Creature]);
        }

        room.CombatState.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(room.CombatState);
        await Hook.BeforeCombatStart(run, room.CombatState);
        return (run, room.CombatState, player, room.CombatState.Enemies.ToList());
    }

    private async Task VerifyGeneReprogrammingRegressions()
    {
        // 0) Bilingual card metadata, 1000x760 portrait, 2-cost base & upgraded, Exhaust + Transform hover tips, upgrade preview.
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var card = ModelDb.Card<ThingsGeneReprogramming>();
                    Assert(card.EnergyCost.Canonical == 2
                        && card.Type == CardType.Skill
                        && card.Rarity == CardRarity.Rare
                        && card.TargetType == TargetType.Self
                        && card.Pool is DefectCardPool
                        && !card.CanonicalKeywords.Contains(CardKeyword.Exhaust),
                        $"Canonical ThingsGeneReprogramming metadata mismatch ({lang}).");
                    Assert(card.Portrait != null
                        && card.Portrait.GetWidth() == 1000
                        && card.Portrait.GetHeight() == 760,
                        $"ThingsGeneReprogramming portrait must load at 1000x760 ({lang}).");

                    string title = card.Title;
                    string baseDesc = card.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!baseDesc.Contains('{') && !baseDesc.Contains('}'),
                        $"ThingsGeneReprogramming base description contains unresolved placeholder ({lang}): {baseDesc}");
                    if (lang == "zhs")
                    {
                        Assert(title == "基因重编程"
                            && baseDesc.Contains("状态牌")
                            && !baseDesc.Contains("故障机器人")
                            && baseDesc.Contains("免费的普通牌")
                            && baseDesc.Contains("消耗")
                            && !baseDesc.Contains("已升级"),
                            $"Unexpected zhs base card text: title='{title}', desc='{baseDesc}'.");
                    }
                    else
                    {
                        Assert(title == "Gene Reprogramming"
                            && baseDesc.Contains("Status", StringComparison.OrdinalIgnoreCase)
                            && !baseDesc.Contains("Defect", StringComparison.OrdinalIgnoreCase)
                            && baseDesc.Contains("free Common cards", StringComparison.OrdinalIgnoreCase)
                            && baseDesc.Contains("Exhaust", StringComparison.OrdinalIgnoreCase)
                            && !baseDesc.Contains("Upgraded", StringComparison.OrdinalIgnoreCase),
                            $"Unexpected eng base card text: title='{title}', desc='{baseDesc}'.");
                    }

                    Assert(card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("EXHAUST", StringComparison.OrdinalIgnoreCase))
                        && card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("TRANSFORM", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsGeneReprogramming must expose Exhaust and Transform hover tips ({lang}).");

                    var upgraded = (CardModel)card.MutableClone();
                    upgraded.UpgradeInternal();
                    upgraded.FinalizeUpgradeInternal();
                    upgraded.UpdateDynamicVarPreview(CardPreviewMode.Upgrade, null, card.DynamicVars);
                    string upgradePreview = upgraded.GetDescriptionForUpgradePreview();
                    string upgradedDesc = upgraded.GetDescriptionForPile(PileType.Hand, null);
                    Assert(upgraded.EnergyCost.GetWithModifiers(CostModifiers.None) == 2
                        && upgraded.IsUpgraded
                        && !upgradePreview.Contains('{') && !upgradePreview.Contains('}')
                        && !upgradedDesc.Contains('{') && !upgradedDesc.Contains('}'),
                        $"ThingsGeneReprogramming+ must stay 2-cost with clean text ({lang}): preview='{upgradePreview}'.");
                    if (lang == "zhs")
                    {
                        Assert(upgradePreview.Contains("[green]已升级的") && upgradedDesc.Contains("已升级的") && upgradedDesc.Contains("免费的普通牌") && !upgradedDesc.Contains("故障机器人"),
                            $"ThingsGeneReprogramming+ zhs upgrade preview mismatch: preview='{upgradePreview}', desc='{upgradedDesc}'.");
                    }
                    else
                    {
                        Assert(upgradePreview.Contains("[green]Upgraded [/green]") && upgradedDesc.Contains("Upgraded free Common cards") && !upgradedDesc.Contains("Defect", StringComparison.OrdinalIgnoreCase),
                            $"ThingsGeneReprogramming+ eng upgrade preview mismatch: preview='{upgradePreview}', desc='{upgradedDesc}'.");
                    }
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Base Defect play: transforms Status cards across Hand, Draw, and Discard into un-upgraded Defect Common cards
        //    with Exhaust; leaves ExhaustPile Status & non-Status cards (including Curse) untouched; playing a transformed card exhausts it.
        {
            var (_, state, player, enemies) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsSanguineLeechWeak>(), "gene-reprog-base");
            player.PlayerCombatState!.Energy = 10;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            // Clear starter piles so every card is explicitly accounted for.
            foreach (CardPile pile in new[] { hand, draw, discard, exhaust })
            {
                foreach (CardModel c in pile.Cards.ToArray())
                    c.RemoveFromCurrentPile();
            }

            var handStatus1 = state.CreateCard<Dazed>(player);
            var handStatus2 = state.CreateCard<Wound>(player);
            var handKeep = state.CreateCard<StrikeDefect>(player);
            var drawStatus1 = state.CreateCard<Burn>(player);
            var drawStatus2 = state.CreateCard<Slimed>(player);
            var drawKeep = state.CreateCard<DefendDefect>(player);
            var discardStatus1 = state.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(player);
            var discardStatus2 = state.CreateCard<Dazed>(player);
            var discardKeepCurse = state.CreateCard<Decay>(player);
            var exhaustStatusUntouched = state.CreateCard<Burn>(player);

            await CardPileCmd.Add(handStatus1, hand, skipVisuals: true);
            await CardPileCmd.Add(handStatus2, hand, skipVisuals: true);
            await CardPileCmd.Add(handKeep, hand, skipVisuals: true);
            await CardPileCmd.Add(drawStatus1, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(drawStatus2, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(drawKeep, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(discardStatus1, discard, skipVisuals: true);
            await CardPileCmd.Add(discardStatus2, discard, skipVisuals: true);
            await CardPileCmd.Add(discardKeepCurse, discard, skipVisuals: true);
            await CardPileCmd.Add(exhaustStatusUntouched, exhaust, skipVisuals: true);

            var geneCard = (ThingsGeneReprogramming)state.CreateCard<ThingsGeneReprogramming>(player);
            await CardPileCmd.Add(geneCard, hand, skipVisuals: true);
            Assert(geneCard.EnergyCost.GetAmountToSpend() == 2,
                "Base ThingsGeneReprogramming must cost 2 Energy.");

            await CardCmd.AutoPlay(Choice, geneCard, null, skipCardPileVisuals: true);

            Assert(discard.Cards.Contains(geneCard) && !exhaust.Cards.Contains(geneCard),
                "Playing ThingsGeneReprogramming must send itself to Discard Pile (NOT Exhaust).");
            Assert(exhaust.Cards.Contains(exhaustStatusUntouched) && exhaustStatusUntouched.Type == CardType.Status,
                "Status card already in Exhaust Pile must NOT be transformed.");

            Assert(hand.Cards.Count == 3 && hand.Cards.Contains(handKeep),
                $"Hand must keep StrikeDefect and replace 2 Status cards in place (count={hand.Cards.Count}).");
            Assert(draw.Cards.Count == 3 && draw.Cards.Contains(drawKeep),
                $"Draw Pile must keep DefendDefect and replace 2 Status cards in place (count={draw.Cards.Count}).");
            Assert(discard.Cards.Count == 4 && discard.Cards.Contains(discardKeepCurse) && discard.Cards.Contains(geneCard),
                $"Discard Pile must contain Decay Curse, 2 transformed Status cards, and played ThingsGeneReprogramming (count={discard.Cards.Count}).");

            CardModel[] transformedCards = hand.Cards.Where(c => c != handKeep)
                .Concat(draw.Cards.Where(c => c != drawKeep))
                .Concat(discard.Cards.Where(c => c != discardKeepCurse && c != geneCard))
                .ToArray();
            Assert(transformedCards.Length == 6,
                $"Expected exactly 6 transformed cards across Hand/Draw/Discard (got {transformedCards.Length}).");

            foreach (CardModel c in transformedCards)
            {
                Assert(c.Type != CardType.Status, $"Transformed card {c.Id.Entry} must not be a Status.");
                Assert(c.Pool is DefectCardPool, $"Transformed card {c.Id.Entry} must belong to DefectCardPool (got {c.Pool.GetType().Name}).");
                Assert(c.Rarity == CardRarity.Common, $"Transformed card {c.Id.Entry} must be Common (got {c.Rarity}).");
                Assert(!c.IsUpgraded, $"Base ThingsGeneReprogramming must produce un-upgraded cards ({c.Id.Entry}).");
                Assert(c.EnergyCost.GetWithModifiers(CostModifiers.All) == 0 && c.EnergyCost.GetAmountToSpend() == 0,
                    $"Transformed card {c.Id.Entry} must be free (0 Energy) this combat (got {c.EnergyCost.GetAmountToSpend()}).");
                Assert(c.Keywords.Contains(CardKeyword.Exhaust),
                    $"Transformed card {c.Id.Entry} must gain CardKeyword.Exhaust.");
            }

            // Actually play one transformed card from Hand: verify it costs 0 Energy and moves to Exhaust Pile!
            CardModel playableTransformed = hand.Cards.First(c => c != handKeep);
            MegaCrit.Sts2.Core.Entities.Creatures.Creature? target =
                playableTransformed.TargetType == TargetType.AnyEnemy ? enemies[0] : null;
            int energyBeforeFreePlay = player.PlayerCombatState.Energy;
            await CardCmd.AutoPlay(Choice, playableTransformed, target, skipCardPileVisuals: true);
            Assert(player.PlayerCombatState.Energy == energyBeforeFreePlay,
                $"Playing free transformed card {playableTransformed.Id.Entry} must spend 0 Energy (before={energyBeforeFreePlay}, after={player.PlayerCombatState.Energy}).");
            Assert(exhaust.Cards.Contains(playableTransformed) && !discard.Cards.Contains(playableTransformed),
                $"Playing transformed card {playableTransformed.Id.Entry} must actually Exhaust it.");

            // Remaining Draw/Discard transformed cards stay free across turn end (this combat, not just this turn).
            CardModel remainingDrawTransformed = draw.Cards.First(c => c != drawKeep);
            remainingDrawTransformed.EnergyCost.EndOfTurnCleanup();
            Assert(remainingDrawTransformed.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
                $"Transformed card {remainingDrawTransformed.Id.Entry} must stay 0-cost after EndOfTurnCleanup.");

            DeactivateSyntheticCombat();
        }

        // 2) Upgraded ThingsGeneReprogramming+: stays 2-cost, transforms 12 Status cards (exercising >5 MessyLayout branch)
        //    into UPGRADED Defect Common cards that ALL have Exhaust (plus explicit Hologram+ Exhaust ordering invariant).
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsSanguineLeechWeak>(), "gene-reprog-upgraded");
            player.PlayerCombatState!.Energy = 10;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            foreach (CardPile pile in new[] { hand, draw, discard, exhaust })
            {
                foreach (CardModel c in pile.Cards.ToArray())
                    c.RemoveFromCurrentPile();
            }

            for (int i = 0; i < 4; i++)
            {
                await CardPileCmd.Add(state.CreateCard<Dazed>(player), hand, skipVisuals: true);
                await CardPileCmd.Add(state.CreateCard<Burn>(player), draw, CardPilePosition.Top, skipVisuals: true);
                await CardPileCmd.Add(state.CreateCard<Slimed>(player), discard, skipVisuals: true);
            }

            var upgradedGene = (ThingsGeneReprogramming)state.CreateCard<ThingsGeneReprogramming>(player);
            CardCmd.Upgrade(upgradedGene);
            Assert(upgradedGene.IsUpgraded && upgradedGene.EnergyCost.GetAmountToSpend() == 2,
                "Upgraded ThingsGeneReprogramming+ must stay 2 Energy.");

            await CardPileCmd.Add(upgradedGene, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, upgradedGene, null, skipCardPileVisuals: true);

            Assert(discard.Cards.Contains(upgradedGene) && !exhaust.Cards.Contains(upgradedGene),
                "Upgraded ThingsGeneReprogramming+ must go to Discard Pile (NOT Exhaust).");
            CardModel[] allTransformed = hand.Cards
                .Concat(draw.Cards)
                .Concat(discard.Cards.Where(c => c != upgradedGene))
                .ToArray();
            Assert(hand.Cards.Count == 4 && draw.Cards.Count == 4 && discard.Cards.Count == 5 && allTransformed.Length == 12,
                $"Expected 4+4+4=12 transformed cards plus played upgradedGene in Discard (got {hand.Cards.Count}+{draw.Cards.Count}+{discard.Cards.Count}).");

            foreach (CardModel c in allTransformed)
            {
                Assert(c.Pool is DefectCardPool && c.Rarity == CardRarity.Common,
                    $"Upgraded transformed card {c.Id.Entry} must be a Defect Common.");
                Assert(c.IsUpgraded,
                    $"Upgraded ThingsGeneReprogramming+ must produce Upgraded cards ({c.Id.Entry} was not upgraded).");
                Assert(c.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
                    $"Upgraded transformed card {c.Id.Entry} must be free (0 Energy) this combat.");
                Assert(c.Keywords.Contains(CardKeyword.Exhaust),
                    $"Upgraded transformed card {c.Id.Entry} must still carry CardKeyword.Exhaust.");
            }

            // Explicit Hologram+ Exhaust ordering invariant (Hologram.OnUpgrade removes Exhaust,
            // so upgrading before ApplyKeyword(Exhaust) guarantees even Hologram+ keeps Exhaust).
            var hologram = state.CreateCard<Hologram>(player);
            CardCmd.Upgrade(hologram);
            Assert(!hologram.Keywords.Contains(CardKeyword.Exhaust),
                "Precondition: vanilla Hologram+ removes Exhaust on upgrade.");
            CardCmd.ApplyKeyword(hologram, CardKeyword.Exhaust);
            Assert(hologram.IsUpgraded && hologram.Keywords.Contains(CardKeyword.Exhaust),
                "Applying Exhaust after CardCmd.Upgrade must keep Exhaust on Hologram+.");

            DeactivateSyntheticCombat();
        }

        // 3) Zero-Status edge case: completes cleanly with no errors and exhausts itself.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsSanguineLeechWeak>(), "gene-reprog-zero");
            player.PlayerCombatState!.Energy = 5;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            int nonStatusBefore = hand.Cards.Count + draw.Cards.Count + discard.Cards.Count;
            var geneCard = (ThingsGeneReprogramming)state.CreateCard<ThingsGeneReprogramming>(player);
            await CardPileCmd.Add(geneCard, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, geneCard, null, skipCardPileVisuals: true);

            Assert(discard.Cards.Contains(geneCard) && !exhaust.Cards.Contains(geneCard),
                "Zero-Status ThingsGeneReprogramming must go to Discard Pile.");
            Assert(hand.Cards.Count + draw.Cards.Count + discard.Cards.Count == nonStatusBefore + 1,
                "Zero-Status ThingsGeneReprogramming must leave all non-Status cards untouched plus itself in Discard.");

            DeactivateSyntheticCombat();
        }

        // 4) Cross-class (Silent playing ThingsGeneReprogramming): follows vanilla Owner.Character.CardPool (Silent Common cards with Exhaust).
        {
            var (_, state, silentPlayer, _) = await StartCharacterBattleAsync<Silent>(
                ModelDb.Encounter<ThingsSanguineLeechWeak>(), "gene-reprog-crossclass");
            silentPlayer.PlayerCombatState!.Energy = 5;
            CardPile hand = PileType.Hand.GetPile(silentPlayer);
            CardPile draw = PileType.Draw.GetPile(silentPlayer);
            CardPile discard = PileType.Discard.GetPile(silentPlayer);

            foreach (CardPile pile in new[] { hand, draw, discard })
            {
                foreach (CardModel c in pile.Cards.ToArray())
                    c.RemoveFromCurrentPile();
            }

            await CardPileCmd.Add(state.CreateCard<Dazed>(silentPlayer), hand, skipVisuals: true);
            await CardPileCmd.Add(state.CreateCard<Wound>(silentPlayer), draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(state.CreateCard<Burn>(silentPlayer), discard, skipVisuals: true);

            var geneCard = (ThingsGeneReprogramming)state.CreateCard<ThingsGeneReprogramming>(silentPlayer);
            await CardPileCmd.Add(geneCard, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, geneCard, null, skipCardPileVisuals: true);

            Assert(discard.Cards.Contains(geneCard), "Cross-class played ThingsGeneReprogramming must go to Discard Pile.");
            CardModel[] crossTransformed = hand.Cards
                .Concat(draw.Cards)
                .Concat(discard.Cards.Where(c => c != geneCard))
                .ToArray();
            Assert(crossTransformed.Length == 3, $"Cross-class expected 3 transformed cards (got {crossTransformed.Length}).");
            foreach (CardModel c in crossTransformed)
            {
                Assert(c.Pool is SilentCardPool && c.Rarity == CardRarity.Common && c.EnergyCost.GetWithModifiers(CostModifiers.All) == 0 && c.Keywords.Contains(CardKeyword.Exhaust),
                    $"Cross-class Silent play must generate owner's free Silent Common Exhaust cards (got {c.Id.Entry}, pool={c.Pool.GetType().Name}).");
            }

            DeactivateSyntheticCombat();
        }

        // 5) Multiplayer 2-player isolation: Player 1 playing ThingsGeneReprogramming must NOT transform Player 2's Status cards.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 2, ascension: 0, seed: "gene-reprog-mp");
            Player p1 = b.Players[0];
            Player p2 = b.Players[1];
            p1.PlayerCombatState!.Energy = 5;
            p2.PlayerCombatState!.Energy = 5;

            var p1Status = b.State.CreateCard<Dazed>(p1);
            var p2HandStatus = b.State.CreateCard<Wound>(p2);
            var p2DrawStatus = b.State.CreateCard<Burn>(p2);
            var p2DiscardStatus = b.State.CreateCard<Slimed>(p2);
            await CardPileCmd.Add(p1Status, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardPileCmd.Add(p2HandStatus, PileType.Hand.GetPile(p2), skipVisuals: true);
            await CardPileCmd.Add(p2DrawStatus, PileType.Draw.GetPile(p2), CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(p2DiscardStatus, PileType.Discard.GetPile(p2), skipVisuals: true);

            var p1Card = (ThingsGeneReprogramming)b.State.CreateCard<ThingsGeneReprogramming>(p1);
            await CardPileCmd.Add(p1Card, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, p1Card, null, skipCardPileVisuals: true);

            Assert(!PileType.Hand.GetPile(p1).Cards.Contains(p1Status)
                && PileType.Hand.GetPile(p1).Cards.Any(c => c.Pool == p1.Character.CardPool && c.Rarity == CardRarity.Common && c.Keywords.Contains(CardKeyword.Exhaust)),
                "Player 1's Status card must transform into an owner-pool Common Exhaust card.");
            Assert(PileType.Hand.GetPile(p2).Cards.Contains(p2HandStatus)
                && PileType.Draw.GetPile(p2).Cards.Contains(p2DrawStatus)
                && PileType.Discard.GetPile(p2).Cards.Contains(p2DiscardStatus),
                "Player 2's Status cards across Hand/Draw/Discard must remain completely untouched.");

            DeactivateSyntheticCombat();
        }

        GD.Print("GENE_REPROGRAMMING_REGRESSION_PASS ThingsGeneReprogramming fully verified across base, upgraded, Hologram+, zero-status, cross-class, and multiplayer isolation.");
    }

    private async Task RenderGeneReprogrammingPreviewAsync()
    {
        string outDir = Path.Combine(_output, "gene_reprogramming_cards");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsGeneReprogramming).Assembly); } catch { }

        var defect = Player.CreateForNewRun<Defect>(UnlockState.all, 2UL);
        var run = NativeRun(
            [defect],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "gene-reprogramming-render");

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
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for Gene Reprogramming card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        string prevLang = LocManager.Instance.Language;
        TestMode.IsOn = false;
        try
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                var baseCard = run.CreateCard<ThingsGeneReprogramming>(defect);
                var upgradedCard = run.CloneCard(baseCard);
                upgradedCard.UpgradeInternal();
                upgradedCard.FinalizeUpgradeInternal();
                upgradedCard.UpgradePreviewType = CardUpgradePreviewType.Deck;

                foreach (var (fileName, cardModel, isUpgrade) in new[]
                {
                    ($"things_gene_reprogramming_{lang}_base.png", (CardModel)baseCard, false),
                    ($"things_gene_reprogramming_{lang}_upgraded.png", upgradedCard, true),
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
                    GD.Print($"[RenderGeneReprogramming] Saved {fileName}");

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
