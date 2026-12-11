using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Bridge;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;

public partial class DepthsProbeNode
{
    private async Task VerifySoulPlunderRegressions()
    {
        // 0) Bilingual metadata, 1000x760 portrait, SummonStatic hover tip, green upgrade preview (8 -> 11).
        {
            string prevLang = LocManager.Instance.Language;
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    LocManager.Instance.SetLanguage(lang);
                    var card = ModelDb.Card<ThingsSoulPlunder>();
                    Assert(card.EnergyCost.Canonical == 2
                        && card.Type == CardType.Attack
                        && card.Rarity == CardRarity.Uncommon
                        && card.TargetType == TargetType.AnyEnemy
                        && card.Pool is NecrobinderCardPool
                        && !card.CanonicalKeywords.Any(),
                        $"Canonical ThingsSoulPlunder metadata mismatch ({lang}).");
                    Assert(card.Portrait != null
                        && card.Portrait.GetWidth() == 1000
                        && card.Portrait.GetHeight() == 760,
                        $"ThingsSoulPlunder portrait must load at 1000x760 ({lang}).");

                    string title = card.Title;
                    string baseDesc = card.GetDescriptionForPile(PileType.Hand, null);
                    Assert(!baseDesc.Contains('{') && !baseDesc.Contains('}'),
                        $"ThingsSoulPlunder base description contains unresolved placeholder ({lang}): {baseDesc}");
                    if (lang == "zhs")
                    {
                        Assert(title == "灵魂掠夺"
                            && baseDesc.Contains("8")
                            && baseDesc.Contains("召唤"),
                            $"Unexpected zhs base card text: title='{title}', desc='{baseDesc}'.");
                    }
                    else
                    {
                        Assert(title == "Soul Plunder"
                            && baseDesc.Contains("8")
                            && baseDesc.Contains("Summon", StringComparison.OrdinalIgnoreCase),
                            $"Unexpected eng base card text: title='{title}', desc='{baseDesc}'.");
                    }

                    Assert(card.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("SUMMON", StringComparison.OrdinalIgnoreCase)),
                        $"ThingsSoulPlunder must expose Summon hover tip ({lang}).");

                    var upgraded = (CardModel)card.MutableClone();
                    upgraded.UpgradeInternal();
                    upgraded.UpdateDynamicVarPreview(CardPreviewMode.Upgrade, null, card.DynamicVars);
                    string upgradePreview = upgraded.GetDescriptionForUpgradePreview();
                    upgraded.FinalizeUpgradeInternal();
                    string upgradedDesc = upgraded.GetDescriptionForPile(PileType.Hand, null);
                    Assert(upgraded.EnergyCost.GetWithModifiers(CostModifiers.None) == 2
                        && upgraded.IsUpgraded
                        && !upgradePreview.Contains('{') && !upgradePreview.Contains('}')
                        && !upgradedDesc.Contains('{') && !upgradedDesc.Contains('}'),
                        $"ThingsSoulPlunder+ must stay 2-cost with clean text ({lang}): preview='{upgradePreview}'.");
                    Assert(upgradePreview.Contains("[green]11[/green]")
                        && upgradedDesc.Contains("11"),
                        $"ThingsSoulPlunder+ upgrade preview must highlight 11 damage ({lang}): preview='{upgradePreview}', desc='{upgradedDesc}'.");
                }
            }
            finally
            {
                LocManager.Instance.SetLanguage(prevLang);
            }
        }

        // 1) Base Necrobinder play: deals 8 damage -> Summons 8 (spawns Osty or +8 HP/MaxHP); goes to Discard.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-base");
            player.PlayerCombatState!.Energy = 5;
            Creature target = state.HittableEnemies[0];
            int initEnemyHp = target.CurrentHp;
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initOstyCur = player.IsOstyAlive ? player.Osty!.CurrentHp : 0;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(target.CurrentHp == initEnemyHp - 8,
                $"Base ThingsSoulPlunder must deal 8 damage (expected {initEnemyHp - 8}, got {target.CurrentHp}).");
            Assert(player.IsOstyAlive
                && player.Osty!.MaxHp == initOstyMax + 8
                && player.Osty!.CurrentHp == initOstyCur + 8,
                $"Base ThingsSoulPlunder must Summon 8 (expected MaxHp={initOstyMax + 8}/Cur={initOstyCur + 8}, got alive={player.IsOstyAlive} MaxHp={player.Osty?.MaxHp}/Cur={player.Osty?.CurrentHp}).");
            Assert(PileType.Discard.GetPile(player).Cards.Contains(card)
                && !PileType.Exhaust.GetPile(player).Cards.Contains(card),
                "Played ThingsSoulPlunder must go to Discard Pile (not Exhaust).");
            DeactivateSyntheticCombat();
        }

        // 2) Scaling with Strength (+3 -> 11), Vulnerable (8*1.5 -> 12), and Weak (8*0.75 -> 6).
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-strength");
            player.PlayerCombatState!.Energy = 6;
            Creature target = state.HittableEnemies[0];
            await PowerCmd.Apply<StrengthPower>(Choice, player.Creature, 3m, player.Creature, null);
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initEnemyHp = target.CurrentHp;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(target.CurrentHp == initEnemyHp - 11 && player.Osty!.MaxHp == initOstyMax + 11,
                $"With +3 Strength, base Soul Plunder must deal 11 and Summon 11 (enemyHp={target.CurrentHp}/{initEnemyHp}, ostyMax={player.Osty?.MaxHp}/{initOstyMax}).");
            DeactivateSyntheticCombat();
        }
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-vuln");
            player.PlayerCombatState!.Energy = 6;
            Creature target = state.HittableEnemies[0];
            await PowerCmd.Apply<VulnerablePower>(Choice, target, 2m, player.Creature, null);
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initEnemyHp = target.CurrentHp;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(target.CurrentHp == initEnemyHp - 12 && player.Osty!.MaxHp == initOstyMax + 12,
                $"Against Vulnerable target, base Soul Plunder must deal 12 and Summon 12 (enemyHp={target.CurrentHp}/{initEnemyHp}, ostyMax={player.Osty?.MaxHp}/{initOstyMax}).");
            DeactivateSyntheticCombat();
        }
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-weak");
            player.PlayerCombatState!.Energy = 6;
            Creature target = state.HittableEnemies[0];
            await PowerCmd.Apply<WeakPower>(Choice, player.Creature, 2m, player.Creature, null);
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initEnemyHp = target.CurrentHp;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(target.CurrentHp == initEnemyHp - 6 && player.Osty!.MaxHp == initOstyMax + 6,
                $"While Weak, base Soul Plunder must deal 6 and Summon 6 (enemyHp={target.CurrentHp}/{initEnemyHp}, ostyMax={player.Osty?.MaxHp}/{initOstyMax}).");
            DeactivateSyntheticCombat();
        }

        // 3) Fisticuffs parity: fully Blocked damage AND Overkill damage on upgraded card (11) BOTH summon full 11.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-blocked");
            player.PlayerCombatState!.Energy = 6;
            Creature target = state.HittableEnemies[0];
            await CreatureCmd.GainBlock(target, 20m, ValueProp.Unpowered, null);
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            int initEnemyHp = target.CurrentHp;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            CardCmd.Upgrade(card);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(target.CurrentHp == initEnemyHp && target.Block == 9,
                $"Upgraded Soul Plunder+ against 20 Block must leave 9 Block and full HP (got hp={target.CurrentHp}, block={target.Block}).");
            Assert(player.IsOstyAlive && player.Osty!.MaxHp == initOstyMax + 11,
                $"Fisticuffs parity: fully blocked 11 damage must still Summon 11 (expected {initOstyMax + 11}, got {player.Osty?.MaxHp}).");
            DeactivateSyntheticCombat();
        }
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-overkill");
            player.PlayerCombatState!.Energy = 6;
            Creature target = state.HittableEnemies[0];
            target.SetCurrentHpInternal(3);
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            CardCmd.Upgrade(card);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(target.IsDead, "Target at 3 HP must die to upgraded Soul Plunder+ (11).");
            Assert(player.IsOstyAlive && player.Osty!.MaxHp == initOstyMax + 11,
                $"Fisticuffs parity: overkill damage (3 HP + 8 overkill = 11) must still Summon full 11 (expected {initOstyMax + 11}, got {player.Osty?.MaxHp}).");
            DeactivateSyntheticCombat();
        }

        // 4) Zero-damage guard: -10 Strength deals 0 -> must not Summon or throw.
        {
            var (_, state, player, _) = await StartCharacterBattleAsync<Necrobinder>(
                ModelDb.Encounter<ThingsLanternFishWeak>(),
                "soul-plunder-zero");
            player.PlayerCombatState!.Energy = 6;
            Creature target = state.HittableEnemies[0];
            await PowerCmd.Apply<StrengthPower>(Choice, player.Creature, -10m, player.Creature, null);
            int initOstyMax = player.IsOstyAlive ? player.Osty!.MaxHp : 0;
            bool initOstyAlive = player.IsOstyAlive;

            var card = (ThingsSoulPlunder)state.CreateCard<ThingsSoulPlunder>(player);
            await CardPileCmd.Add(card, PileType.Hand.GetPile(player), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, card, target, skipCardPileVisuals: true);

            Assert(player.IsOstyAlive == initOstyAlive && (player.IsOstyAlive ? player.Osty!.MaxHp : 0) == initOstyMax,
                $"0 damage dealt must not Summon (expected alive={initOstyAlive}/max={initOstyMax}, got alive={player.IsOstyAlive}/max={player.Osty?.MaxHp}).");
            DeactivateSyntheticCombat();
        }

        // 5) Multiplayer 2-player isolation: Player 1 playing ThingsSoulPlunder+ must summon only for Player 1.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSanguineLeechWeak>(), players: 2, ascension: 0, seed: "soul-plunder-mp");
            Player p1 = b.Players[0];
            Player p2 = b.Players[1];
            p1.PlayerCombatState!.Energy = 6;
            p2.PlayerCombatState!.Energy = 6;
            Creature target = b.State.HittableEnemies[0];
            int p1InitMax = p1.IsOstyAlive ? p1.Osty!.MaxHp : 0;
            int p2InitMax = p2.IsOstyAlive ? p2.Osty!.MaxHp : 0;

            var p1Card = (ThingsSoulPlunder)b.State.CreateCard<ThingsSoulPlunder>(p1);
            CardCmd.Upgrade(p1Card);
            await CardPileCmd.Add(p1Card, PileType.Hand.GetPile(p1), skipVisuals: true);
            await CardCmd.AutoPlay(Choice, p1Card, target, skipCardPileVisuals: true);

            Assert(p1.IsOstyAlive && p1.Osty!.MaxHp == p1InitMax + 11,
                $"Player 1 must Summon 11 from ThingsSoulPlunder+ (expected {p1InitMax + 11}, got {p1.Osty?.MaxHp}).");
            Assert((p2.IsOstyAlive ? p2.Osty!.MaxHp : 0) == p2InitMax,
                "Player 2 must remain completely unaffected by Player 1's ThingsSoulPlunder.");
            DeactivateSyntheticCombat();
        }

        GD.Print("SOUL_PLUNDER_REGRESSION_PASS ThingsSoulPlunder fully verified across base, upgraded, Strength/Vulnerable/Weak, blocked/overkill Fisticuffs parity, 0-damage guard, and multiplayer isolation.");
    }

    private async Task RenderSoulPlunderPreviewAsync()
    {
        string outDir = Path.Combine(_output, "soul_plunder_cards");
        Directory.CreateDirectory(outDir);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsSoulPlunder).Assembly); } catch { }

        var necro = Player.CreateForNewRun<Necrobinder>(UnlockState.all, 2UL);
        var run = NativeRun(
            [necro],
            [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<ThingsDepths>().ToMutable(), ModelDb.Act<Glory>().ToMutable()],
            GameMode.Standard,
            0,
            "soul-plunder-render");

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
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for Soul Plunder card preview rendering.");

        bool prevTestMode = TestMode.IsOn;
        string prevLang = LocManager.Instance.Language;
        TestMode.IsOn = false;
        try
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                var baseCard = run.CreateCard<ThingsSoulPlunder>(necro);
                var upgradedCard = run.CloneCard(baseCard);
                upgradedCard.UpgradeInternal();
                upgradedCard.FinalizeUpgradeInternal();
                upgradedCard.UpgradePreviewType = CardUpgradePreviewType.Deck;

                foreach (var (fileName, cardModel, isUpgrade) in new[]
                {
                    ($"things_soul_plunder_{lang}_base.png", (CardModel)baseCard, false),
                    ($"things_soul_plunder_{lang}_upgraded.png", upgradedCard, true),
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
                    GD.Print($"[RenderSoulPlunder] Saved {fileName}");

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
