using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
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
    private async Task VerifyReuseCardRegressions()
    {
        // 0) Bilingual card/power description, upgrade preview, and HoverTips checks (zhs & eng).
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var canonicalReuse = ModelDb.Card<ThingsReuse>();
                    Assert(canonicalReuse.EnergyCost.Canonical == 1
                        && canonicalReuse.Type == CardType.Power
                        && canonicalReuse.Rarity == CardRarity.Uncommon,
                        $"Canonical ThingsReuse must be 1-cost Uncommon Power ({lang}).");
                    string baseDesc = canonicalReuse.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!baseDesc.Contains('{') && !baseDesc.Contains('}')
                        && (baseDesc.Contains("燃料") || baseDesc.Contains("Fuel"))
                        && !baseDesc.Contains("燃料+") && !baseDesc.Contains("Fuel+")
                        && !baseDesc.Contains("煤灰") && !baseDesc.Contains("Soot"),
                        $"Base Reuse description mismatch ({lang}): {baseDesc}");
                    Assert(canonicalReuse.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Fuel && !t.Card.IsUpgraded)
                        && !canonicalReuse.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Soot)
                        && canonicalReuse.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("TRANSFORM", StringComparison.OrdinalIgnoreCase)),
                        $"Base Reuse must expose base Fuel and Transform hover tips without Soot ({lang}).");

                    var previewReuse = (CardModel)canonicalReuse.MutableClone();
                    previewReuse.UpgradeInternal();
                    previewReuse.FinalizeUpgradeInternal();
                    previewReuse.UpdateDynamicVarPreview(CardPreviewMode.Upgrade, null, canonicalReuse.DynamicVars);
                    string upgradePreview = previewReuse.GetDescriptionForUpgradePreview();
                    string upgradedDesc = previewReuse.GetDescriptionForPile(PileType.Hand, null);
                    Assert(previewReuse.EnergyCost.Canonical == 1
                        && (upgradePreview.Contains("[green]燃料+[/green]") || upgradePreview.Contains("[green]Fuel+[/green]"))
                        && (upgradedDesc.Contains("燃料+") || upgradedDesc.Contains("Fuel+"))
                        && previewReuse.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Fuel && t.Card.IsUpgraded),
                        $"Upgraded Reuse+ preview/description/tips mismatch ({lang}): preview='{upgradePreview}', desc='{upgradedDesc}'.");

                    var canonicalPower = ModelDb.Power<ThingsReusePower>();
                    string powerDesc = canonicalPower.Description.GetFormattedText();
                    Assert(!powerDesc.Contains('{') && !powerDesc.Contains('}')
                        && !powerDesc.Contains("煤灰") && !powerDesc.Contains("Soot"),
                        $"Canonical Reuse power description mismatch ({lang}): {powerDesc}");
                    Assert(canonicalPower.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Fuel && !t.Card.IsUpgraded)
                        && !canonicalPower.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Soot),
                        $"Canonical Reuse power hover tips mismatch ({lang}).");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Base Reuse (1-cost Uncommon Power): first Status drawn each turn transforms into Fuel (no Soot),
        //    second Status stays unchanged, next turn resets, and Void loses no Energy when transformed.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "reuse-base");
            Player player = b.Players[0];
            player.PlayerCombatState!.Energy = 5;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);

            var reuse = (ThingsReuse)b.State.CreateCard<ThingsReuse>(player);
            Assert(reuse.EnergyCost.GetAmountToSpend() == 1
                && reuse.Type == CardType.Power
                && reuse.Rarity == CardRarity.Uncommon,
                "Base ThingsReuse must be a 1-cost Uncommon Power.");

            await CardPileCmd.Add(reuse, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, reuse, null, skipCardPileVisuals: true);

            ThingsReusePower[] powers = player.Creature.Powers.OfType<ThingsReusePower>().ToArray();
            Assert(powers.Length == 1 && powers[0].Amount == 1 && !powers[0].UpgradesFuel,
                $"Playing base Reuse must apply 1 unupgraded ThingsReusePower (count={powers.Length}).");

            var dazed = b.State.CreateCard<Dazed>(player);
            var wound = b.State.CreateCard<Wound>(player);
            await CardPileCmd.Add(wound, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(dazed, draw, CardPilePosition.Top, skipVisuals: true);

            await CardPileCmd.Draw(Choice, 1, player);
            Fuel[] handFuels = hand.Cards.OfType<Fuel>().ToArray();
            Assert(handFuels.Length == 1 && !handFuels[0].IsUpgraded,
                "First Status drawn this turn must transform into unupgraded Fuel.");
            Assert(dazed.HasBeenRemovedFromState && !hand.Cards.Contains(dazed),
                "Original Status card must be removed from state and hand after Transform.");
            Assert(!discard.Cards.Any(c => c is Soot),
                "Reworked Reuse must not add Soot into Discard Pile.");

            await CardPileCmd.Draw(Choice, 1, player);
            Assert(hand.Cards.Contains(wound) && hand.Cards.OfType<Fuel>().Count() == 1,
                "Second Status drawn in the same turn must not transform at 1 stack.");

            // Next player turn resets per-turn counter; Void transformed by Reuse must not drain Energy.
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            int energyBeforeVoid = player.PlayerCombatState.Energy;
            var voidCard = b.State.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(player);
            await CardPileCmd.Add(voidCard, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Draw(Choice, 1, player);

            Assert(voidCard.HasBeenRemovedFromState && hand.Cards.OfType<Fuel>().Count() == 2,
                "Next turn must reset Reuse and transform Void into Fuel.");
            Assert(player.PlayerCombatState.Energy == energyBeforeVoid,
                $"Void transformed on draw must not lose Energy (before={energyBeforeVoid}, after={player.PlayerCombatState.Energy}).");

            DeactivateSyntheticCombat();
        }

        // 2) Stacking multiple base copies merges into a single power instance (Amount 1 -> 2 -> 3),
        //    and playing upgraded + unupgraded mixes cleanly with separate instances and distinct HoverTips.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "reuse-stack-mix");
            Player player = b.Players[0];
            player.PlayerCombatState!.Energy = 10;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile draw = PileType.Draw.GetPile(player);

            var base1 = (ThingsReuse)b.State.CreateCard<ThingsReuse>(player);
            var base2 = (ThingsReuse)b.State.CreateCard<ThingsReuse>(player);
            var upg1 = (ThingsReuse)b.State.CreateCard<ThingsReuse>(player);
            CardCmd.Upgrade(upg1);
            Assert(upg1.IsUpgraded && upg1.EnergyCost.GetAmountToSpend() == 1,
                "Upgraded ThingsReuse+ must stay 1-cost.");

            await CardPileCmd.Add(base1, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, base1, null, skipCardPileVisuals: true);
            await CardPileCmd.Add(base2, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, base2, null, skipCardPileVisuals: true);

            ThingsReusePower[] afterBase = player.Creature.Powers.OfType<ThingsReusePower>().ToArray();
            Assert(afterBase.Length == 1 && afterBase[0].Amount == 2 && !afterBase[0].UpgradesFuel,
                "Two base Reuse plays must stack into one power instance with Amount=2.");

            await CardPileCmd.Add(upg1, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, upg1, null, skipCardPileVisuals: true);

            ThingsReusePower[] mixed = player.Creature.Powers.OfType<ThingsReusePower>().ToArray();
            Assert(mixed.Length == 2
                && mixed[0].Amount == 2 && !mixed[0].UpgradesFuel
                && mixed[1].Amount == 1 && mixed[1].UpgradesFuel,
                "Mixed base + upgraded Reuse must keep 2 distinct power instances (base=2, upgraded=1).");

            // Verify smart descriptions and Fuel / Fuel+ card hover tips for both instances in zhs and eng.
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var baseTips = mixed[0].HoverTips.ToArray();
                    var upgTips = mixed[1].HoverTips.ToArray();
                    string baseDesc = baseTips.OfType<HoverTip>().First().Description;
                    string upgDesc = upgTips.OfType<HoverTip>().First().Description;
                    Assert(baseTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Fuel && !t.Card.IsUpgraded)
                        && upgTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Fuel && t.Card.IsUpgraded),
                        $"Mixed Reuse powers must expose base Fuel and upgraded Fuel+ hover cards ({lang}).");
                    Assert(!baseDesc.Contains("燃料+") && !baseDesc.Contains("Fuel+")
                        && (upgDesc.Contains("燃料+") || upgDesc.Contains("Fuel+")),
                        $"Mixed Reuse smart descriptions must distinguish Fuel vs Fuel+ ({lang}): base='{baseDesc}', upg='{upgDesc}'.");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }

            // Draw 4 statuses in one turn: #1 -> Fuel, #2 -> Fuel, #3 -> Fuel+, #4 -> unchanged.
            var s1 = b.State.CreateCard<Dazed>(player);
            var s2 = b.State.CreateCard<Dazed>(player);
            var s3 = b.State.CreateCard<Wound>(player);
            var s4 = b.State.CreateCard<Burn>(player);
            await CardPileCmd.Add(s4, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(s3, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(s2, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Add(s1, draw, CardPilePosition.Top, skipVisuals: true);

            await CardPileCmd.Draw(Choice, 4, player);
            Fuel[] fuels = hand.Cards.OfType<Fuel>().ToArray();
            Assert(fuels.Length == 3
                && fuels.Count(f => !f.IsUpgraded) == 2
                && fuels.Count(f => f.IsUpgraded) == 1
                && hand.Cards.Contains(s4),
                $"Expected 2 base Fuel + 1 Fuel+ + 1 untouched Burn (got base={fuels.Count(f => !f.IsUpgraded)}, upg={fuels.Count(f => f.IsUpgraded)}, burnInHand={hand.Cards.Contains(s4)}).");

            // Playing a second Reuse+ merges onto the upgraded instance (Amount 1 -> 2) and allows 1 more transform this turn.
            var upg2 = (ThingsReuse)b.State.CreateCard<ThingsReuse>(player);
            CardCmd.Upgrade(upg2);
            await CardPileCmd.Add(upg2, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, upg2, null, skipCardPileVisuals: true);

            ThingsReusePower[] afterSecondUpg = player.Creature.Powers.OfType<ThingsReusePower>().ToArray();
            Assert(afterSecondUpg.Length == 2 && afterSecondUpg[1].Amount == 2 && afterSecondUpg[1].UpgradesFuel,
                "Second Reuse+ must stack onto existing upgraded Reuse power instance.");

            var s5 = b.State.CreateCard<Slimed>(player);
            await CardPileCmd.Add(s5, draw, CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Draw(Choice, 1, player);
            Assert(hand.Cards.OfType<Fuel>().Count(f => f.IsUpgraded) == 2,
                "Newly stacked Reuse+ must immediately allow transforming one more Status into Fuel+ this turn.");

            // Playing Fuel+ grants 2 Energy.
            Fuel upgradedFuel = hand.Cards.OfType<Fuel>().First(f => f.IsUpgraded);
            int energyBeforeFuel = player.PlayerCombatState.Energy;
            await CardCmd.AutoPlay(Choice, upgradedFuel, null, skipCardPileVisuals: true);
            Assert(player.PlayerCombatState.Energy == energyBeforeFuel + 2,
                $"Fuel+ must grant +2 Energy (before={energyBeforeFuel}, after={player.PlayerCombatState.Energy}).");

            DeactivateSyntheticCombat();
        }

        // 3) Multiplayer owner isolation: teammate drawing a Status must not trigger owner's Reuse.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 2, ascension: 0, seed: "reuse-mp");
            Player p1 = b.Players[0];
            Player p2 = b.Players[1];
            p1.PlayerCombatState!.Energy = 5;
            p2.PlayerCombatState!.Energy = 5;

            var upg = (ThingsReuse)b.State.CreateCard<ThingsReuse>(p1);
            CardCmd.Upgrade(upg);
            await CardPileCmd.Add(upg, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, upg, null, skipCardPileVisuals: true);

            var p2Dazed = b.State.CreateCard<Dazed>(p2);
            await CardPileCmd.Add(p2Dazed, PileType.Draw.GetPile(p2), CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Draw(Choice, 1, p2);
            Assert(PileType.Hand.GetPile(p2).Cards.Contains(p2Dazed)
                && !PileType.Hand.GetPile(p2).Cards.OfType<Fuel>().Any(),
                "Teammate drawing Status must not trigger Player 1's Reuse.");

            var p1Dazed = b.State.CreateCard<Dazed>(p1);
            await CardPileCmd.Add(p1Dazed, PileType.Draw.GetPile(p1), CardPilePosition.Top, skipVisuals: true);
            await CardPileCmd.Draw(Choice, 1, p1);
            Assert(PileType.Hand.GetPile(p1).Cards.OfType<Fuel>().Count(f => f.IsUpgraded) == 1,
                "Player 1's Reuse+ must remain intact after teammate draws Status and transform Player 1's own Status into Fuel+.");

            DeactivateSyntheticCombat();
        }

        // 4) Reworked ThingsSoulfyshDisease: 3-cost (stays 3 upgraded) Rare Skill with Sly + Exhaust (upgraded removes Exhaust),
        //    grants 1 IntangiblePower and adds 2 plain Beckons into Hand; base exhausts on normal play & Sly discard, upgraded stays repeatable.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "soulfysh-disease-rework");
            Player player = b.Players[0];
            player.PlayerCombatState!.Energy = 10;
            CardPile hand = PileType.Hand.GetPile(player);
            CardPile discard = PileType.Discard.GetPile(player);
            CardPile exhaust = PileType.Exhaust.GetPile(player);

            var diseaseBasePlay = (ThingsSoulfyshDisease)b.State.CreateCard<ThingsSoulfyshDisease>(player);
            Assert(diseaseBasePlay.EnergyCost.Canonical == 3
                && diseaseBasePlay.Type == CardType.Skill
                && diseaseBasePlay.Rarity == CardRarity.Rare
                && diseaseBasePlay.CanonicalKeywords.SequenceEqual([CardKeyword.Sly, CardKeyword.Exhaust]),
                "Reworked ThingsSoulfyshDisease must be a 3-cost Rare Sly+Exhaust Skill.");
            Assert(diseaseBasePlay.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("INTANGIBLE", StringComparison.OrdinalIgnoreCase))
                && diseaseBasePlay.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Beckon),
                "ThingsSoulfyshDisease must expose Intangible and Beckon hover tips.");

            // Base normal play -> +1 Intangible, +2 plain Beckons in Hand, moves to Exhaust Pile.
            await CardPileCmd.Add(diseaseBasePlay, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, diseaseBasePlay, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPower<IntangiblePower>()?.Amount == 1,
                "Playing base ThingsSoulfyshDisease must immediately grant 1 Intangible.");
            Beckon[] handBeckons = hand.Cards.OfType<Beckon>().ToArray();
            Assert(handBeckons.Length == 2 && handBeckons.All(c => c.Enchantment == null),
                $"Playing base ThingsSoulfyshDisease must add 2 plain Beckons into Hand (got {handBeckons.Length}).");
            Assert(exhaust.Cards.Contains(diseaseBasePlay) && !discard.Cards.Contains(diseaseBasePlay),
                "Base ThingsSoulfyshDisease must Exhaust after play.");

            // Base Sly discard auto-play -> +1 Intangible (stacked to 2), +2 more plain Beckons (4 total), moves to Exhaust Pile.
            var diseaseBaseSly = (ThingsSoulfyshDisease)b.State.CreateCard<ThingsSoulfyshDisease>(player);
            await CardPileCmd.Add(diseaseBaseSly, hand, skipVisuals: true);
            await CardCmd.Discard(Choice, diseaseBaseSly);

            Assert(player.Creature.GetPower<IntangiblePower>()?.Amount == 2,
                $"Discarding base Sly ThingsSoulfyshDisease must auto-play and stack Intangible to 2 (got {player.Creature.GetPower<IntangiblePower>()?.Amount ?? 0}).");
            Assert(hand.Cards.OfType<Beckon>().Count() == 4 && hand.Cards.OfType<Beckon>().All(c => c.Enchantment == null),
                $"Base Sly ThingsSoulfyshDisease must add 2 more plain Beckons into Hand (got {hand.Cards.OfType<Beckon>().Count()}).");
            Assert(exhaust.Cards.Contains(diseaseBaseSly) && !discard.Cards.Contains(diseaseBaseSly),
                "Base Sly-triggered ThingsSoulfyshDisease must Exhaust.");

            // Clear hand Beckons so upgraded tests have plenty of hand room.
            foreach (CardModel c in hand.Cards.ToArray())
                await CardPileCmd.Add(c, discard, skipVisuals: true);

            // Upgrade keeps 3 Energy and removes Exhaust (retains Sly).
            var diseaseUpgraded = (ThingsSoulfyshDisease)b.State.CreateCard<ThingsSoulfyshDisease>(player);
            CardCmd.Upgrade(diseaseUpgraded);
            Assert(diseaseUpgraded.EnergyCost.GetAmountToSpend() == 3
                && diseaseUpgraded.Keywords.Contains(CardKeyword.Sly)
                && !diseaseUpgraded.Keywords.Contains(CardKeyword.Exhaust),
                "Upgraded ThingsSoulfyshDisease+ must stay 3 Energy, keep Sly, and remove Exhaust.");

            // Upgraded normal play -> +1 Intangible (3), +2 plain Beckons, moves to Discard Pile (not Exhaust).
            await CardPileCmd.Add(diseaseUpgraded, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, diseaseUpgraded, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPower<IntangiblePower>()?.Amount == 3,
                $"Playing upgraded ThingsSoulfyshDisease+ must grant +1 Intangible (got {player.Creature.GetPower<IntangiblePower>()?.Amount ?? 0}).");
            Assert(hand.Cards.OfType<Beckon>().Count() == 2 && hand.Cards.OfType<Beckon>().All(c => c.Enchantment == null),
                $"Playing upgraded ThingsSoulfyshDisease+ must add 2 plain Beckons into Hand (got {hand.Cards.OfType<Beckon>().Count()}).");
            Assert(discard.Cards.Contains(diseaseUpgraded) && !exhaust.Cards.Contains(diseaseUpgraded),
                "Upgraded ThingsSoulfyshDisease+ must go to Discard Pile (not Exhaust).");

            // Upgraded Sly discard auto-play -> +1 Intangible (4), +2 more plain Beckons (4), returns to Discard Pile (repeatable).
            await CardPileCmd.Add(diseaseUpgraded, hand, skipVisuals: true);
            await CardCmd.Discard(Choice, diseaseUpgraded);

            Assert(player.Creature.GetPower<IntangiblePower>()?.Amount == 4,
                $"Discarding upgraded Sly ThingsSoulfyshDisease+ must auto-play and stack Intangible to 4 (got {player.Creature.GetPower<IntangiblePower>()?.Amount ?? 0}).");
            Assert(hand.Cards.OfType<Beckon>().Count() == 4 && hand.Cards.OfType<Beckon>().All(c => c.Enchantment == null),
                $"Upgraded Sly ThingsSoulfyshDisease+ must add 2 more plain Beckons into Hand (got {hand.Cards.OfType<Beckon>().Count()}).");
            Assert(discard.Cards.Contains(diseaseUpgraded) && !exhaust.Cards.Contains(diseaseUpgraded),
                "Upgraded Sly-triggered ThingsSoulfyshDisease+ must remain repeatable in Discard Pile.");

            DeactivateSyntheticCombat();
        }

        // 5) Reworked ThingsCollision: 1-cost Uncommon Exhaust Attack, 10 dmg, enemy loses 2 (3 upgraded) Strength, actor loses 0 Strength.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 1, ascension: 0, seed: "collision-rework");
            Player player = b.Players[0];
            var enemy = b.Enemies[0];
            await PowerCmd.Apply<StrengthPower>(Choice, enemy, 5m, enemy, null, silent: true);

            var baseCard = (ThingsCollision)b.State.CreateCard<ThingsCollision>(player);
            int hpBefore = enemy.CurrentHp;
            await CardPileCmd.Add(baseCard, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, baseCard, enemy, skipCardPileVisuals: true);
            Assert(hpBefore - enemy.CurrentHp == 10
                && (player.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0
                && enemy.GetPower<StrengthPower>()?.Amount == 3
                && baseCard.Pile?.Type == PileType.Exhaust,
                "Base ThingsCollision must deal 10 damage, reduce enemy Strength by 2, leave player Strength unchanged, and Exhaust.");

            var upgCard = (ThingsCollision)b.State.CreateCard<ThingsCollision>(player);
            CardCmd.Upgrade(upgCard);
            int hpBeforeUpg = enemy.CurrentHp;
            await CardPileCmd.Add(upgCard, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, upgCard, enemy, skipCardPileVisuals: true);
            Assert(hpBeforeUpg - enemy.CurrentHp == 10
                && (player.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0
                && (enemy.GetPower<StrengthPower>()?.Amount ?? 0) == 0
                && upgCard.Pile?.Type == PileType.Exhaust,
                "Upgraded ThingsCollision+ must deal 10 damage, reduce enemy Strength by 3, leave player Strength unchanged, and Exhaust.");

            DeactivateSyntheticCombat();
        }

        GD.Print("REUSE_REGRESSION_PASS Reuse + SoulfyshDisease + Collision + Recall retirement verified.");
    }

    private async Task RenderReworkedCardsPreviewAsync()
    {
        string outDir = Path.Combine(_output, "cards_zhs");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsReuse).Assembly); } catch { }

        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");

        var defect = Player.CreateForNewRun<Defect>(UnlockState.all, 1UL);
        var silent = Player.CreateForNewRun<Silent>(UnlockState.all, 2UL);
        var ironclad = Player.CreateForNewRun<Ironclad>(UnlockState.all, 3UL);
        var run = NativeRun(
            [defect, silent, ironclad],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "reworked-cards-render");

        var reuseBase = run.CreateCard<ThingsReuse>(defect);
        var diseaseBase = run.CreateCard<ThingsSoulfyshDisease>(silent);
        var collisionBase = run.CreateCard<ThingsCollision>(ironclad);

        CardModel MakeUpgradedPreview(CardModel src)
        {
            CardModel clone = run.CloneCard(src);
            clone.UpgradeInternal();
            clone.UpgradePreviewType = CardUpgradePreviewType.Deck;
            return clone;
        }

        (string FileName, CardModel Card, bool IsUpgradePreview)[] cardsToRender =
        [
            ("00_things_reuse_base.png", reuseBase, false),
            ("01_things_soulfysh_disease_base.png", diseaseBase, false),
            ("02_things_collision_base.png", collisionBase, false),
            ("03_things_reuse_upgraded.png", MakeUpgradedPreview(reuseBase), true),
            ("04_things_soulfysh_disease_upgraded.png", MakeUpgradedPreview(diseaseBase), true),
            ("05_things_collision_upgraded.png", MakeUpgradedPreview(collisionBase), true),
        ];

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
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for reworked card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        TestMode.IsOn = false;
        try
        {
            foreach (var (fileName, cardModel, isUpgradePreview) in cardsToRender)
            {
                NCard nCard = cardScene!.Instantiate<NCard>();
                nCard.Model = cardModel;
                nCard.Position = new Vector2(276f, 368f);
                nCard.Scale = new Vector2(1.44f, 1.44f);
                viewport.AddChild(nCard);

                for (int f = 0; f < 3; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                if (isUpgradePreview)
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
                Assert(err == Error.Ok, $"Saved reworked card PNG {dst} ({err}).");
                GD.Print($"[RenderReworkedCards] Saved {fileName}");

                viewport.RemoveChild(nCard);
                nCard.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        finally
        {
            TestMode.IsOn = prevTestMode;
            RemoveChild(viewport);
            viewport.QueueFree();
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
        }
    }

    private async Task RenderSoulfyshDiseasePreviewAsync()
    {
        string outDir = Path.Combine(_output, "soulfysh_disease_cards");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsSoulfyshDisease).Assembly); } catch { }

        var silent = Player.CreateForNewRun<Silent>(UnlockState.all, 2UL);
        var run = NativeRun(
            [silent],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "soulfysh-disease-render");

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
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for Soulfysh Disease card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        string prevLang = LocManager.Instance.Language;
        TestMode.IsOn = false;
        try
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                var baseCard = run.CreateCard<ThingsSoulfyshDisease>(silent);
                var upgradedCard = run.CloneCard(baseCard);
                upgradedCard.UpgradeInternal();
                upgradedCard.FinalizeUpgradeInternal();
                upgradedCard.UpgradePreviewType = CardUpgradePreviewType.Deck;

                foreach (var (fileName, cardModel, isUpgrade) in new[]
                {
                    ($"things_soulfysh_disease_{lang}_base.png", (CardModel)baseCard, false),
                    ($"things_soulfysh_disease_{lang}_upgraded.png", upgradedCard, true),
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
                    GD.Print($"[RenderSoulfyshDisease] Saved {fileName}");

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
