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
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Hooks;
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
using STS2_Things.Powers;

public partial class DepthsProbeNode
{
    private async Task VerifyComputeReallocationRegressions()
    {
        // 0) Bilingual card + power metadata, 1000x760 portrait, 256x256/64x64 power icons, Focus hover tip, upgrade preview.
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var card = ModelDb.Card<ThingsComputeReallocation>();
                    Assert(card.EnergyCost.Canonical == 1
                        && card.Type == CardType.Skill
                        && card.Rarity == CardRarity.Common
                        && card.TargetType == TargetType.Self
                        && card.GainsBlock
                        && card.Pool is DefectCardPool
                        && !card.CanonicalKeywords.Any(),
                        $"Canonical ThingsComputeReallocation metadata mismatch ({lang}).");
                    Assert(card.Portrait != null
                        && card.Portrait.GetWidth() == 1000
                        && card.Portrait.GetHeight() == 760,
                        $"ThingsComputeReallocation portrait must load at 1000x760 ({lang}).");

                    string title = card.Title;
                    string baseDesc = card.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!baseDesc.Contains('{') && !baseDesc.Contains('}'),
                        $"ThingsComputeReallocation base description contains unresolved placeholder ({lang}): {baseDesc}");
                    if (lang == "zhs")
                    {
                        Assert(title == "算力重分配"
                            && baseDesc.Contains("7")
                            && baseDesc.Contains("格挡")
                            && baseDesc.Contains("本回合")
                            && baseDesc.Contains("1")
                            && baseDesc.Contains("集中"),
                            $"Unexpected zhs base card text: title='{title}', desc='{baseDesc}'.");
                    }
                    else
                    {
                        Assert(title == "Compute Reallocation"
                            && baseDesc.Contains("7")
                            && baseDesc.Contains("Block", StringComparison.OrdinalIgnoreCase)
                            && baseDesc.Contains("1")
                            && baseDesc.Contains("Focus", StringComparison.OrdinalIgnoreCase)
                            && baseDesc.Contains("this turn", StringComparison.OrdinalIgnoreCase),
                            $"Unexpected eng base card text: title='{title}', desc='{baseDesc}'.");
                    }

                    Assert(card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("FOCUS", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsComputeReallocation must expose Focus hover tip ({lang}).");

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
                        $"ThingsComputeReallocation+ must stay 1-cost with clean text ({lang}): preview='{upgradePreview}'.");
                    Assert(upgradePreview.Contains("[green]8[/green]")
                        && upgradePreview.Contains("[green]2[/green]")
                        && upgradedDesc.Contains("8")
                        && upgradedDesc.Contains("2"),
                        $"ThingsComputeReallocation+ upgrade preview must highlight 8 Block and 2 Focus ({lang}): preview='{upgradePreview}', desc='{upgradedDesc}'.");

                    var power = ModelDb.Power<ThingsComputeReallocationPower>();
                    Assert(power.Type == PowerType.Buff
                        && power.StackType == PowerStackType.Counter
                        && power.OriginModel == card
                        && power.InternallyAppliedPower == ModelDb.Power<FocusPower>(),
                        $"Canonical ThingsComputeReallocationPower metadata mismatch ({lang}).");
                    Assert(power.ResolvedBigIconPath.EndsWith("things_compute_reallocation_power.png", StringComparison.Ordinal)
                        && power.BigIcon != null && power.BigIcon.GetWidth() == 256 && power.BigIcon.GetHeight() == 256,
                        $"ThingsComputeReallocationPower BigIcon must be 256x256 ({lang}, path={power.ResolvedBigIconPath}).");
                    Assert(power.Icon != null && power.Icon.GetWidth() == 64 && power.Icon.GetHeight() == 64,
                        $"ThingsComputeReallocationPower Icon must be 64x64 ({lang}, path={power.PackedIconPath}).");
                    string powerTitle = power.Title.GetFormattedText();
                    string powerDesc = power.Description.GetFormattedText();
                    Assert(powerTitle == title
                        && !powerDesc.Contains('{') && !powerDesc.Contains('}'),
                        $"ThingsComputeReallocationPower loc mismatch ({lang}): title='{powerTitle}', desc='{powerDesc}'.");
                    Assert(power.HoverTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is ThingsComputeReallocation)
                        && power.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("FOCUS", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsComputeReallocationPower must expose origin card and Focus hover tips ({lang}).");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Base Defect play: 7 Block + 1 temporary Focus; enemy turn end does NOT revert; player turn end reverts Focus to 0.
        {
            var (_, state, player, enemies) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "compute-reallocation-base");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);
            var discard = PileType.Discard.GetPile(player);
            var card = (ThingsComputeReallocation)state.CreateCard<ThingsComputeReallocation>(player);
            await CardPileCmd.Add(card, hand, skipVisuals: true);

            await CardCmd.AutoPlay(Choice, card, null, skipCardPileVisuals: true);

            Assert(player.Creature.Block == 7,
                $"Base ThingsComputeReallocation must grant 7 Block (got {player.Creature.Block}).");
            Assert(player.Creature.GetPowerAmount<FocusPower>() == 1,
                $"Base ThingsComputeReallocation must immediately grant +1 Focus (got {player.Creature.GetPowerAmount<FocusPower>()}).");
            Assert(player.Creature.GetPowerAmount<ThingsComputeReallocationPower>() == 1,
                $"Base ThingsComputeReallocation must apply 1 stack of ThingsComputeReallocationPower (got {player.Creature.GetPowerAmount<ThingsComputeReallocationPower>()}).");
            Assert(discard.Cards.Contains(card) && !PileType.Exhaust.GetPile(player).Cards.Contains(card),
                "Played ThingsComputeReallocation must go to Discard Pile (not Exhaust).");

            // Enemy side turn end must NOT trigger player's temporary Focus revert.
            await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, enemies);
            Assert(player.Creature.GetPowerAmount<FocusPower>() == 1
                && player.Creature.GetPowerAmount<ThingsComputeReallocationPower>() == 1,
                "Enemy turn end must NOT remove player's ThingsComputeReallocationPower or revert Focus.");

            // Player side turn end removes ThingsComputeReallocationPower and reverts Focus back to 0.
            await Hook.AfterSideTurnEnd(state, CombatSide.Player, [player.Creature]);
            Assert(player.Creature.GetPower<ThingsComputeReallocationPower>() == null,
                "Player turn end must remove ThingsComputeReallocationPower.");
            Assert(player.Creature.GetPowerAmount<FocusPower>() == 0,
                $"Player turn end must revert temporary Focus back to 0 (got {player.Creature.GetPowerAmount<FocusPower>()}).");
            DeactivateSyntheticCombat();
        }

        // 2) Block scaling with Dexterity (+2 -> 9 Block) and Frail (floor(7 * 0.75) -> 5 Block).
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "compute-reallocation-block-scaling");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);

            await PowerCmd.Apply<DexterityPower>(Choice, player.Creature, 2m, player.Creature, null);
            var cardDex = (ThingsComputeReallocation)state.CreateCard<ThingsComputeReallocation>(player);
            await CardPileCmd.Add(cardDex, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, cardDex, null, skipCardPileVisuals: true);
            Assert(player.Creature.Block == 9,
                $"ThingsComputeReallocation with +2 Dexterity must grant 9 Block (got {player.Creature.Block}).");

            await CreatureCmd.LoseBlock(Choice, player.Creature, player.Creature.Block, null);
            await PowerCmd.Remove(player.Creature.GetPower<DexterityPower>()!);
            await PowerCmd.Apply<FrailPower>(Choice, player.Creature, 1m, player.Creature, null);
            var cardFrail = (ThingsComputeReallocation)state.CreateCard<ThingsComputeReallocation>(player);
            await CardPileCmd.Add(cardFrail, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, cardFrail, null, skipCardPileVisuals: true);
            Assert(player.Creature.Block == 5,
                $"ThingsComputeReallocation while Frail must grant 5 Block (got {player.Creature.Block}).");
            DeactivateSyntheticCombat();
        }

        // 3) Upgraded play (+8 Block, +2 Temp Focus), double-play stacking (+4 Temp Focus), preserving existing permanent Focus (+2).
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "compute-reallocation-upgraded-stack");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);
            await PowerCmd.Apply<FocusPower>(Choice, player.Creature, 2m, player.Creature, null);

            var c1 = (ThingsComputeReallocation)state.CreateCard<ThingsComputeReallocation>(player);
            var c2 = (ThingsComputeReallocation)state.CreateCard<ThingsComputeReallocation>(player);
            CardCmd.Upgrade(c1);
            CardCmd.Upgrade(c2);
            await CardPileCmd.Add(c1, hand, skipVisuals: true);
            await CardPileCmd.Add(c2, hand, skipVisuals: true);

            await CardCmd.AutoPlay(Choice, c1, null, skipCardPileVisuals: true);
            Assert(player.Creature.Block == 8
                && player.Creature.GetPowerAmount<FocusPower>() == 4
                && player.Creature.GetPowerAmount<ThingsComputeReallocationPower>() == 2,
                $"First upgraded ThingsComputeReallocation+ mismatch: Block={player.Creature.Block}, Focus={player.Creature.GetPowerAmount<FocusPower>()}, Temp={player.Creature.GetPowerAmount<ThingsComputeReallocationPower>()}.");

            await CardCmd.AutoPlay(Choice, c2, null, skipCardPileVisuals: true);
            Assert(player.Creature.Block == 16
                && player.Creature.GetPowerAmount<FocusPower>() == 6
                && player.Creature.GetPowerAmount<ThingsComputeReallocationPower>() == 4,
                $"Second upgraded ThingsComputeReallocation+ mismatch: Block={player.Creature.Block}, Focus={player.Creature.GetPowerAmount<FocusPower>()}, Temp={player.Creature.GetPowerAmount<ThingsComputeReallocationPower>()}.");

            await Hook.AfterSideTurnEnd(state, CombatSide.Player, [player.Creature]);
            Assert(player.Creature.GetPower<ThingsComputeReallocationPower>() == null,
                "Player turn end must clear stacked ThingsComputeReallocationPower.");
            Assert(player.Creature.GetPowerAmount<FocusPower>() == 2,
                $"Player turn end must revert only the +4 temporary Focus and preserve +2 permanent Focus (got {player.Creature.GetPowerAmount<FocusPower>()}).");
            DeactivateSyntheticCombat();
        }

        // 4) Artifact synergy: Artifact blocks the end-of-turn Focus loss so the +2 Focus becomes permanent.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Defect>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "compute-reallocation-artifact");
            player.PlayerCombatState!.Energy = 5;
            var hand = PileType.Hand.GetPile(player);
            await PowerCmd.Apply<ArtifactPower>(Choice, player.Creature, 1m, player.Creature, null);

            var card = (ThingsComputeReallocation)state.CreateCard<ThingsComputeReallocation>(player);
            CardCmd.Upgrade(card);
            await CardPileCmd.Add(card, hand, skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, null, skipCardPileVisuals: true);

            Assert(player.Creature.GetPowerAmount<FocusPower>() == 2
                && player.Creature.GetPowerAmount<ArtifactPower>() == 1,
                "Upgraded ThingsComputeReallocation+ must grant +2 Focus without consuming Artifact on apply.");

            await Hook.AfterSideTurnEnd(state, CombatSide.Player, [player.Creature]);
            Assert(player.Creature.GetPower<ThingsComputeReallocationPower>() == null
                && player.Creature.GetPower<ArtifactPower>() == null
                && player.Creature.GetPowerAmount<FocusPower>() == 2,
                $"Artifact must block end-of-turn Focus revert, keeping +2 permanent Focus (Focus={player.Creature.GetPowerAmount<FocusPower>()}, Artifact={player.Creature.GetPowerAmount<ArtifactPower>()}).");
            DeactivateSyntheticCombat();
        }

        // 5) Multiplayer 2-player isolation: Player 1 playing ThingsComputeReallocation+ must not affect Player 2.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 2, ascension: 0, seed: "compute-reallocation-mp");
            Player p1 = b.Players[0];
            Player p2 = b.Players[1];
            p1.PlayerCombatState!.Energy = 5;
            p2.PlayerCombatState!.Energy = 5;
            var p1Card = (ThingsComputeReallocation)b.State.CreateCard<ThingsComputeReallocation>(p1);
            CardCmd.Upgrade(p1Card);
            await CardPileCmd.Add(p1Card, PileType.Hand.GetPile(p1), skipVisuals: true);

            await CardCmd.AutoPlay(Choice, p1Card, null, skipCardPileVisuals: true);

            Assert(p1.Creature.Block == 8
                && p1.Creature.GetPowerAmount<FocusPower>() == 2
                && p1.Creature.GetPowerAmount<ThingsComputeReallocationPower>() == 2,
                "Player 1 must receive 8 Block and +2 temporary Focus.");
            Assert(p2.Creature.Block == 0
                && p2.Creature.GetPowerAmount<FocusPower>() == 0
                && p2.Creature.GetPower<ThingsComputeReallocationPower>() == null,
                "Player 2 must remain completely unaffected by Player 1's ThingsComputeReallocation.");

            await Hook.AfterSideTurnEnd(b.State, CombatSide.Player, [p1.Creature, p2.Creature]);
            Assert(p1.Creature.GetPowerAmount<FocusPower>() == 0
                && p1.Creature.GetPower<ThingsComputeReallocationPower>() == null
                && p2.Creature.GetPowerAmount<FocusPower>() == 0,
                "Multiplayer player turn end must cleanly revert Player 1's temporary Focus without affecting Player 2.");
            DeactivateSyntheticCombat();
        }

        GD.Print("COMPUTE_REALLOCATION_REGRESSION_PASS ThingsComputeReallocation + ThingsComputeReallocationPower fully verified across base, upgraded, Dex/Frail scaling, stacking, Artifact, and multiplayer isolation.");
    }

    private async Task RenderComputeReallocationPreviewAsync()
    {
        string outDir = Path.Combine(_output, "compute_reallocation_cards");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsComputeReallocation).Assembly); } catch { }

        var defect = Player.CreateForNewRun<Defect>(UnlockState.all, 2UL);
        var run = NativeRun(
            [defect],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "compute-reallocation-render");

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
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for Compute Reallocation card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        string prevLang = LocManager.Instance.Language;
        TestMode.IsOn = false;
        try
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                var baseCard = run.CreateCard<ThingsComputeReallocation>(defect);
                var upgradedCard = run.CloneCard(baseCard);
                upgradedCard.UpgradeInternal();
                upgradedCard.FinalizeUpgradeInternal();
                upgradedCard.UpgradePreviewType = CardUpgradePreviewType.Deck;

                foreach (var (fileName, cardModel, isUpgrade) in new[]
                {
                    ($"things_compute_reallocation_{lang}_base.png", (CardModel)baseCard, false),
                    ($"things_compute_reallocation_{lang}_upgraded.png", upgradedCard, true),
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
                    GD.Print($"[RenderComputeReallocation] Saved {fileName}");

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
