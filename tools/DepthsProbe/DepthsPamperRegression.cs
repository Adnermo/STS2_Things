using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Bridge;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;

public partial class DepthsProbeNode
{
    private async Task VerifyPamperRegressions()
    {
        // 0) Bilingual metadata, 1000x760 portrait, Doom + Summon hover tips, inverseDiff green upgrade preview.
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var card = ModelDb.Card<ThingsPamper>();
                    Assert(card.EnergyCost.Canonical == 1
                        && card.Type == CardType.Skill
                        && card.Rarity == CardRarity.Common
                        && card.TargetType == TargetType.Self
                        && card.Pool is NecrobinderCardPool
                        && !card.CanonicalKeywords.Any(),
                        $"Canonical ThingsPamper metadata mismatch ({lang}).");
                    Assert(card.Portrait != null
                        && card.Portrait.GetWidth() == 1000
                        && card.Portrait.GetHeight() == 760,
                        $"ThingsPamper portrait must load at 1000x760 ({lang}).");

                    string title = card.Title;
                    string baseDesc = card.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!baseDesc.Contains('{') && !baseDesc.Contains('}'),
                        $"ThingsPamper base description contains unresolved placeholder ({lang}): {baseDesc}");
                    if (lang == "zhs")
                    {
                        Assert(title == "呵护"
                            && baseDesc.Contains("2")
                            && baseDesc.Contains("灾厄")
                            && baseDesc.Contains("召唤")
                            && baseDesc.Contains("7"),
                            $"Unexpected zhs base card text: title='{title}', desc='{baseDesc}'.");
                    }
                    else
                    {
                        Assert(title == "Pamper"
                            && baseDesc.Contains("2")
                            && baseDesc.Contains("Doom", StringComparison.OrdinalIgnoreCase)
                            && baseDesc.Contains("Summon", StringComparison.OrdinalIgnoreCase)
                            && baseDesc.Contains("7"),
                            $"Unexpected eng base card text: title='{title}', desc='{baseDesc}'.");
                    }

                    Assert(card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("DOOM", StringComparison.OrdinalIgnoreCase))
                        && card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("SUMMON", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsPamper must expose Doom and Summon hover tips ({lang}).");

                    var upgraded = (CardModel)card.MutableClone();
                    upgraded.UpgradeInternal();
                    upgraded.UpdateDynamicVarPreview(CardPreviewMode.Upgrade, null, card.DynamicVars);
                    string upgradePreview = upgraded.GetDescriptionForUpgradePreview();
                    upgraded.FinalizeUpgradeInternal();
                    string upgradedDesc = upgraded.GetDescriptionForPile(PileType.Hand, null);
                    Assert(upgraded.EnergyCost.GetWithModifiers(CostModifiers.None) == 1
                        && upgraded.IsUpgraded
                        && !upgradePreview.Contains('{') && !upgradePreview.Contains('}')
                        && !upgradedDesc.Contains('{') && !upgradedDesc.Contains('}'),
                        $"ThingsPamper+ must stay 1-cost with clean text ({lang}): preview='{upgradePreview}'.");
                    Assert(!upgradePreview.Contains("[green]1[/green]")
                        && !upgradePreview.Contains("[green]2[/green]")
                        && upgradePreview.Contains("2")
                        && upgradePreview.Contains("[green]8[/green]")
                        && upgradedDesc.Contains("2")
                        && upgradedDesc.Contains("8"),
                        $"ThingsPamper+ upgrade preview must keep 2 Doom unhighlighted and highlight 8 Summon ({lang}): preview='{upgradePreview}', desc='{upgradedDesc}'.");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Base Necrobinder play: applies 2 Doom to self and Summons 7 (Osty spawned or +7 HP/MaxHP); second play stacks 4 Doom and +7 more.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "pamper-base");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);
            var discard = PileType.Discard.GetPile(player);

            int initialOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initialOstyCur = player.IsOstyAlive ? player.Osty!.CurrentHp : 0;

            var c1 = (ThingsPamper)state.CreateCard<ThingsPamper>(player);
            await CardPileCmd.Add(c1, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, c1, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPowerAmount<DoomPower>() == 2,
                $"Base ThingsPamper must apply 2 Doom to self (got {player.Creature.GetPowerAmount<DoomPower>()}).");
            Assert(player.IsOstyAlive
                && player.Osty!.MaxHp == initialOstyMax + 7
                && player.Osty!.CurrentHp == initialOstyCur + 7,
                $"Base ThingsPamper must Summon 7 (expected MaxHp={initialOstyMax + 7}/Cur={initialOstyCur + 7}, got alive={player.IsOstyAlive} MaxHp={player.Osty?.MaxHp}/Cur={player.Osty?.CurrentHp}).");
            Assert(discard.Cards.Contains(c1) && !PileType.Exhaust.GetPile(player).Cards.Contains(c1),
                "Played ThingsPamper must go to Discard Pile (not Exhaust).");

            var c2 = (ThingsPamper)state.CreateCard<ThingsPamper>(player);
            await CardPileCmd.Add(c2, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, c2, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPowerAmount<DoomPower>() == 4,
                $"Second base ThingsPamper must stack self Doom to 4 (got {player.Creature.GetPowerAmount<DoomPower>()}).");
            Assert(player.Osty!.MaxHp == initialOstyMax + 14 && player.Osty!.CurrentHp == initialOstyCur + 14,
                $"Second base ThingsPamper must add +7 more Osty HP (got MaxHp={player.Osty?.MaxHp}/Cur={player.Osty?.CurrentHp}).");
            DeactivateSyntheticCombat();
        }

        // 2) Upgraded play: keeps 2 Doom to self and Summons 8.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "pamper-upgraded");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);
            int initialOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initialOstyCur = player.IsOstyAlive ? player.Osty!.CurrentHp : 0;

            var card = (ThingsPamper)state.CreateCard<ThingsPamper>(player);
            CardCmd.Upgrade(card);
            await CardPileCmd.Add(card, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPowerAmount<DoomPower>() == 2,
                $"Upgraded ThingsPamper+ must keep 2 Doom to self (got {player.Creature.GetPowerAmount<DoomPower>()}).");
            Assert(player.IsOstyAlive
                && player.Osty!.MaxHp == initialOstyMax + 8
                && player.Osty!.CurrentHp == initialOstyCur + 8,
                $"Upgraded ThingsPamper+ must Summon 8 (expected MaxHp={initialOstyMax + 8}/Cur={initialOstyCur + 8}, got MaxHp={player.Osty?.MaxHp}/Cur={player.Osty?.CurrentHp}).");
            DeactivateSyntheticCombat();
        }

        // 3) Artifact synergy: Artifact blocks self-Doom while Summon 7 still triggers cleanly.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "pamper-artifact");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);
            await PowerCmd.Apply<ArtifactPower>(Choice, player.Creature, 1m, player.Creature, null);
            int initialOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;

            var card = (ThingsPamper)state.CreateCard<ThingsPamper>(player);
            await CardPileCmd.Add(card, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPowerAmount<DoomPower>() == 0
                && player.Creature.GetPowerAmount<ArtifactPower>() == 0,
                $"Artifact must negate self-Doom and be consumed (Doom={player.Creature.GetPowerAmount<DoomPower>()}, Artifact={player.Creature.GetPowerAmount<ArtifactPower>()}).");
            Assert(player.IsOstyAlive && player.Osty!.MaxHp == initialOstyMax + 7,
                $"Even when Artifact negates self-Doom, ThingsPamper must still Summon 7 (got alive={player.IsOstyAlive}, MaxHp={player.Osty?.MaxHp}).");
            DeactivateSyntheticCombat();
        }

        // 4) Multiplayer 2-player isolation: Player 1 playing ThingsPamper+ must not apply Doom to or summon for Player 2.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 2, ascension: 0, seed: "pamper-mp");
            Player p1 = b.Players[0];
            Player p2 = b.Players[1];
            p1.PlayerCombatState!.Energy = 5;
            p2.PlayerCombatState!.Energy = 5;
            int p1InitMax = p1.IsOstyAlive ? p1.Osty!.MaxHp : 0;
            int p2InitMax = p2.IsOstyAlive ? p2.Osty!.MaxHp : 0;

            var p1Card = (ThingsPamper)b.State.CreateCard<ThingsPamper>(p1);
            CardCmd.Upgrade(p1Card);
            await CardPileCmd.Add(p1Card, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, p1Card, null, skipCardPileVisuals: true);

            Assert(p1.Creature.GetPowerAmount<DoomPower>() == 2
                && p1.IsOstyAlive
                && p1.Osty!.MaxHp == p1InitMax + 8,
                "Player 1 must gain 2 Doom and Summon 8.");
            Assert(p2.Creature.GetPowerAmount<DoomPower>() == 0
                && (p2.IsOstyAlive ? p2.Osty!.MaxHp : 0) == p2InitMax,
                "Player 2 must remain completely unaffected by Player 1's ThingsPamper.");
            DeactivateSyntheticCombat();
        }

        GD.Print("PAMPER_REGRESSION_PASS ThingsPamper fully verified across base, upgraded, inverseDiff preview, Artifact, and multiplayer isolation.");
    }

    private async Task RenderPamperPreviewAsync()
    {
        string outDir = Path.Combine(_output, "pamper_cards");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsPamper).Assembly); } catch { }

        var necro = Player.CreateForNewRun<Necrobinder>(UnlockState.all, 2UL);
        var run = NativeRun(
            [necro],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "pamper-render");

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
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for Pamper card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        string prevLang = LocManager.Instance.Language;
        TestMode.IsOn = false;
        try
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                var baseCard = run.CreateCard<ThingsPamper>(necro);
                var upgradedCard = run.CloneCard(baseCard);
                upgradedCard.UpgradeInternal();
                upgradedCard.FinalizeUpgradeInternal();
                upgradedCard.UpgradePreviewType = CardUpgradePreviewType.Deck;

                foreach (var (fileName, cardModel, isUpgrade) in new[]
                {
                    ($"things_pamper_{lang}_base.png", (CardModel)baseCard, false),
                    ($"things_pamper_{lang}_upgraded.png", upgradedCard, true),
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
                    GD.Print($"[RenderPamper] Saved {fileName}");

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
