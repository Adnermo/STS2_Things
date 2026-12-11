using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Cards;
using STS2_Things.Enchantments;
using STS2_Things.Map;
using STS2_Things.Modifiers;
using STS2_Things.Config;
using STS2_Things.Relics;

internal static class NeowOptionRegression
{
    public static async Task Run()
    {
        string nativePck = System.Environment.GetEnvironmentVariable("STS2_NEOW_NATIVE_PCK")
            ?? throw new InvalidOperationException("STS2_NEOW_NATIVE_PCK must name the native game pack.");
        Require(ProjectSettings.LoadResourcePack(nativePck, replaceFiles: false), "Native localization pack did not load.");
        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "eng";
        LocManager.Initialize();
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        RunState run = RunState.CreateForTest([player], seed: "NEOW_CROSSROADS_REGRESSION");
        Require(Crossroads.Ledger(run) is not null && !run.Modifiers.Any(m => m is ThingsCrossroads),
            "Normal run creation must attach the saved crossroads ledger without polluting RunState.Modifiers.");
        var neow = (Neow)ModelDb.Event<Neow>().ToMutable();
        MethodInfo begin = typeof(EventModel).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(method => method.Name == nameof(EventModel.BeginEvent));
        object?[] args = begin.GetParameters().Select(parameter => parameter.ParameterType == typeof(Player)
            ? (object)player : parameter.ParameterType == typeof(bool) ? false : null).ToArray();
        await (Task)begin.Invoke(neow, args)!;
        GD.Print($"NEOW_OPTIONS modifiers={string.Join(',', run.Modifiers.Select(m => m.Id))} " +
                 $"choices={neow.CurrentOptions.Count} relics={neow.CurrentOptions.Count(o => o.Relic != null)} finished={neow.IsFinished}");
        Require(neow.CurrentOptions.Count == 3 && neow.CurrentOptions.All(option => option.Relic != null),
            "NEOW_OPTIONS_MISSING: a standard run must offer three starting relic choices, not only Proceed.");
        Require(!neow.IsFinished, "Neow must wait for a relic choice.");

        int checkedChoices = 1;
        string[] configKeys = [ThingsModConfig.NeowRelicCurseRemoverEnabled,
            ThingsModConfig.NeowRelicWhiteFlagEnabled, ThingsModConfig.NeowRelicMagicGloveEnabled];
        Type[] relicTypes = [typeof(ThingsCurseRemover), typeof(ThingsWhiteFlag), typeof(ThingsMagicGlove)];
        try
        {
            // Compare against the real native event without the internal ledger.
            // Each player's RNG and the configured relic pool must remain identical.
            foreach (int mask in Enumerable.Range(0, 8))
            foreach (int players in new[] { 1, 4 })
            {
                for (int i = 0; i < configKeys.Length; i++)
                    ThingsModConfig.SetValue(configKeys[i], (mask & (1 << i)) != 0);
                var withLedger = CreateRun(players, $"neow-{mask}-{players}");
                var native = CreateRun(players, $"neow-{mask}-{players}");
                typeof(RunState).GetProperty(nameof(RunState.Modifiers))!.SetValue(native, Array.Empty<ModifierModel>());
                foreach (int slot in Enumerable.Range(0, players))
                {
                    Neow actual = await Start(withLedger.Players[slot]);
                    Neow expected = await Start(native.Players[slot]);
                    Require(actual.CurrentOptions.Count == 3 && !actual.IsFinished,
                        $"Starting choices missing for mask={mask}, players={players}, slot={slot}.");
                    Require(actual.CurrentOptions.Select(o => o.Relic?.Id).SequenceEqual(expected.CurrentOptions.Select(o => o.Relic?.Id)),
                        "The route ledger changed the native seeded relic selection.");
                    Require(actual.InitialDescription.LocEntryKey == expected.InitialDescription.LocEntryKey,
                        "The route ledger selected the custom-run greeting.");
                    var pool = actual.AllPossibleOptions.Select(o => o.Relic?.GetType()).ToArray();
                    for (int i = 0; i < relicTypes.Length; i++)
                        Require(pool.Contains(relicTypes[i]) == ((mask & (1 << i)) != 0),
                            $"Neow relic switch failed: {configKeys[i]}.");
                    checkedChoices++;
                }
                Require(Crossroads.Ledger(withLedger) is not null && !withLedger.Modifiers.Any(m => m is ThingsCrossroads),
                    "Generating Neow options removed the saved route ledger or leaked it into RunState.Modifiers.");
            }

            // Genuine custom rules must retain their original Neow branch, even
            // when a rule itself does not offer a Neow choice (Vintage).
            foreach (ModifierModel rule in new ModifierModel[] { ModelDb.Modifier<Specialized>(), ModelDb.Modifier<Vintage>() })
            {
                var withLedger = CreateRun(1, "neow-custom", rule.ToMutable());
                var native = CreateRun(1, "neow-custom", rule.ToMutable());
                typeof(RunState).GetProperty(nameof(RunState.Modifiers))!.SetValue(native,
                    native.Modifiers.Where(m => m is not ThingsCrossroads).ToArray());
                Neow actual = await Start(withLedger.Players[0]);
                Neow expected = await Start(native.Players[0]);
                Require(actual.CurrentOptions.Select(o => o.TextKey).SequenceEqual(expected.CurrentOptions.Select(o => o.TextKey)) &&
                    actual.IsFinished == expected.IsFinished && actual.InitialDescription.LocEntryKey == expected.InitialDescription.LocEntryKey,
                    $"Real custom-rule behavior changed: {rule.Id}.");
                checkedChoices++;
            }

            var restoredLedger = (ThingsCrossroads)ModifierModel.FromSerializable(Crossroads.Ledger(run)!.ToSerializable());
            var restoredRun = CreateRun(1, "neow-restored", restoredLedger);
            Require(!restoredRun.Modifiers.Any(m => m is ThingsCrossroads) && ReferenceEquals(Crossroads.Ledger(restoredRun), restoredLedger),
                "Restoring a legacy ThingsCrossroads modifier must attach it without leaving it in RunState.Modifiers.");
            string savedData = restoredLedger.Data;
            Neow restored = await Start(restoredRun.Players[0]);
            Require(restored.CurrentOptions.Count == 3 && !restored.IsFinished && restoredLedger.Data == savedData,
                "A deserialized ledger suppressed Neow or was changed by option generation.");
            checkedChoices++;
        }
        finally
        {
            foreach (string key in configKeys) ThingsModConfig.SetValue(key, true);
        }

        // Verify Neow pool placement & live pickup/persistence contracts for Yellow Talisman and White Flag.
        {
            var poolRun = CreateRun(1, "neow-pool-split-check");
            Neow poolNeow = await Start(poolRun.Players[0]);
            PropertyInfo posProp = typeof(Neow).GetProperty("PositiveOptions", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Neow.PositiveOptions property not found.");
            PropertyInfo curseProp = typeof(Neow).GetProperty("CurseOptions", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Neow.CurseOptions property not found.");
            Type?[] posRelics = ((IEnumerable<EventOption>)posProp.GetValue(poolNeow)!).Select(o => o.Relic?.GetType()).ToArray();
            Type?[] curseRelics = ((IEnumerable<EventOption>)curseProp.GetValue(poolNeow)!).Select(o => o.Relic?.GetType()).ToArray();
            Require(posRelics.Contains(typeof(ThingsCurseRemover)) && !curseRelics.Contains(typeof(ThingsCurseRemover)),
                "Yellow Talisman (ThingsCurseRemover) must be in Neow.PositiveOptions and NOT in Neow.CurseOptions.");
            Require(curseRelics.Contains(typeof(ThingsWhiteFlag)) && !posRelics.Contains(typeof(ThingsWhiteFlag)),
                "White Flag (ThingsWhiteFlag) must stay in Neow.CurseOptions and NOT in Neow.PositiveOptions.");
            Require(curseRelics.Contains(typeof(ThingsMagicGlove)) && !posRelics.Contains(typeof(ThingsMagicGlove)),
                "Severed Sleeve (ThingsMagicGlove) must stay in Neow.CurseOptions and NOT in Neow.PositiveOptions.");

            // Yellow Talisman: passive (no pickup HP or Max HP loss), enchants first 2 obtained Curses with ThingsDisperse.
            Player talismanOwner = CreateRun(1, "neow-curse-remover-pickup").Players[0];
            int hpBefore = talismanOwner.Creature.CurrentHp;
            int maxHpBefore = talismanOwner.Creature.MaxHp;
            ThingsCurseRemover talisman = (ThingsCurseRemover)ModelDb.Relic<ThingsCurseRemover>().ToMutable();
            Require(!talisman.HasUponPickupEffect, "Yellow Talisman must have HasUponPickupEffect = false.");
            await RelicCmd.Obtain(talisman, talismanOwner);
            Require(talismanOwner.Creature.CurrentHp == hpBefore && talismanOwner.Creature.MaxHp == maxHpBefore,
                $"Yellow Talisman pickup must not deduct HP or Max HP (expected {hpBefore}/{maxHpBefore}, got {talismanOwner.Creature.CurrentHp}/{talismanOwner.Creature.MaxHp}).");
            CardModel curse1 = talismanOwner.RunState.CreateCard<Shame>(talismanOwner);
            CardModel curse2 = talismanOwner.RunState.CreateCard<Regret>(talismanOwner);
            CardModel curse3 = talismanOwner.RunState.CreateCard<Doubt>(talismanOwner);
            await CardPileCmd.Add(curse1, PileType.Deck);
            await CardPileCmd.Add(curse2, PileType.Deck);
            await CardPileCmd.Add(curse3, PileType.Deck);
            Require(curse1.Enchantment is ThingsDisperse && curse2.Enchantment is ThingsDisperse && curse3.Enchantment is null && talisman.IsUsedUp,
                "Yellow Talisman must enchant exactly the first 2 non-Ethereal Curses with ThingsDisperse and then mark IsUsedUp.");

            // White Flag: adds Surrender + Eternal Shame (!IsRemovable), Eternal preview/hover tip, and save/load persistence.
            Player flagOwner = CreateRun(1, "neow-white-flag-pickup").Players[0];
            ThingsWhiteFlag whiteFlag = (ThingsWhiteFlag)ModelDb.Relic<ThingsWhiteFlag>().ToMutable();
            Require(whiteFlag.HasUponPickupEffect, "White Flag must keep HasUponPickupEffect = true.");
            IHoverTip[] flagTips = whiteFlag.HoverTips.ToArray();
            Require(flagTips.OfType<CardHoverTip>().Any(t => t.Card.CanonicalInstance is Shame && t.Card.Keywords.Contains(CardKeyword.Eternal))
                && flagTips.OfType<HoverTip>().Any(t => t.Id.Contains("ETERNAL", StringComparison.OrdinalIgnoreCase)),
                "White Flag hover tips must show Eternal Shame and the Eternal keyword tip.");
            await RelicCmd.Obtain(whiteFlag, flagOwner);
            CardModel? addedSurrender = flagOwner.Deck.Cards.FirstOrDefault(c => c is ThingsSurrender);
            CardModel? addedShame = flagOwner.Deck.Cards.FirstOrDefault(c => c is Shame);
            Require(addedSurrender != null && addedShame != null,
                "White Flag pickup must add both ThingsSurrender and Shame to the player's Deck.");
            Require(addedSurrender!.EnergyCost.Canonical == 1
                && addedSurrender.EnergyCost.GetWithModifiers(CostModifiers.None) == 1
                && !addedSurrender.Keywords.Contains(CardKeyword.Retain),
                $"Base ThingsSurrender must cost 1 Energy without Retain (got canonical={addedSurrender.EnergyCost.Canonical}, base={addedSurrender.EnergyCost.GetWithModifiers(CostModifiers.None)}).");
            CardModel upgradedSurrender = ModelDb.Card<ThingsSurrender>().ToMutable();
            upgradedSurrender.UpgradeInternal();
            upgradedSurrender.FinalizeUpgradeInternal();
            Require(upgradedSurrender.EnergyCost.Canonical == 1
                && upgradedSurrender.EnergyCost.GetWithModifiers(CostModifiers.None) == 1
                && upgradedSurrender.Keywords.Contains(CardKeyword.Retain),
                $"Upgraded ThingsSurrender must keep 1 Energy cost and gain Retain (got canonical={upgradedSurrender.EnergyCost.Canonical}, base={upgradedSurrender.EnergyCost.GetWithModifiers(CostModifiers.None)}, retain={upgradedSurrender.Keywords.Contains(CardKeyword.Retain)}).");
            Require(addedShame!.Keywords.Contains(CardKeyword.Eternal) && !addedShame.IsRemovable,
                "Shame granted by White Flag must have CardKeyword.Eternal and IsRemovable == false.");
            CardModel restoredShame = CardModel.FromSerializable(addedShame.ToSerializable());
            Require(restoredShame.Keywords.Contains(CardKeyword.Eternal) && !restoredShame.IsRemovable,
                "Eternal keyword on White Flag's Shame must survive ToSerializable -> FromSerializable round-trip.");

            // Bilingual (zhs + eng) formatted relic descriptions & event descriptions.
            string prevLang = SaveManager.Instance.SettingsSave.Language ?? "eng";
            try
            {
                foreach (string lang in new[] { "zhs", "eng" })
                {
                    SaveManager.Instance.SettingsSave.Language = lang;
                    LocManager.Initialize();
                    var cr = ModelDb.Relic<ThingsCurseRemover>();
                    var wf = ModelDb.Relic<ThingsWhiteFlag>();
                    string crDesc = cr.DynamicDescription.GetFormattedText();
                    string crEvt = cr.DynamicEventDescription.GetFormattedText();
                    string wfDesc = wf.DynamicDescription.GetFormattedText();
                    string wfEvt = wf.DynamicEventDescription.GetFormattedText();
                    Require(!crDesc.Contains('{') && !crEvt.Contains('{') && !wfDesc.Contains('{') && !wfEvt.Contains('{'),
                        $"Unresolved SmartFormat placeholder in relic descriptions ({lang}).");
                    Require(crDesc.Contains('2') && crEvt.Contains('2')
                        && !crDesc.Contains("失去", StringComparison.Ordinal) && !crDesc.Contains("Lose", StringComparison.OrdinalIgnoreCase)
                        && !crEvt.Contains("失去", StringComparison.Ordinal) && !crEvt.Contains("Lose", StringComparison.OrdinalIgnoreCase),
                        $"Yellow Talisman description must remove HP loss and preserve 2 curses ({lang}): desc='{crDesc}', evt='{crEvt}'.");
                    string eternalWord = lang == "zhs" ? "永恒" : "Eternal";
                    Require(wfDesc.Contains(eternalWord, StringComparison.Ordinal) && wfEvt.Contains(eternalWord, StringComparison.Ordinal),
                        $"White Flag description must mention {eternalWord} ({lang}): desc='{wfDesc}', evt='{wfEvt}'.");
                }
            }
            finally
            {
                SaveManager.Instance.SettingsSave.Language = prevLang;
                LocManager.Initialize();
            }
            checkedChoices += 5;
        }

        GD.Print($"NEOW_REGRESSION_PASS cases={checkedChoices}; native choices, 1/4 players, 8 relic-switch combinations, custom rules, restored ledger, curse-remover passive/positive-pool, white-flag eternal-shame");
    }

    private static RunState CreateRun(int players, string seed, params ModifierModel[] modifiers) =>
        RunState.CreateForTest(Enumerable.Range(1, players)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToArray(),
            modifiers: modifiers, seed: seed);

    private static async Task<Neow> Start(Player player)
    {
        var neow = (Neow)ModelDb.Event<Neow>().ToMutable();
        MethodInfo begin = typeof(EventModel).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(method => method.Name == nameof(EventModel.BeginEvent));
        object?[] args = begin.GetParameters().Select(parameter => parameter.ParameterType == typeof(Player)
            ? (object)player : parameter.ParameterType == typeof(bool) ? false : null).ToArray();
        await (Task)begin.Invoke(neow, args)!;
        return neow;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
