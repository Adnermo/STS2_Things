using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2_Things.Encounters;
using STS2_Things.Monsters;

namespace STS2_Things.Compatibility.Mods;

/// <summary>
/// Optional zero-compile-dependency interoperability with Workshop mod <c>intentgraph2</c>
/// (verified against v1.7.1 and v1.8.0 across STS2 v0.111.1 <c>intentgraph2core-lt-0.113.0</c>
/// and v0.115.0 <c>intentgraph2core</c>).
///
/// Enhances <see cref="ThingsImaginationBeast"/> in two focused, purely visual ways:
///   1. Live combat: immediately refreshes open or pinned <c>NIntentGraphPanel</c> instances
///      and syncs the panel's <c>%MonsterName</c> title whenever the Beast switches forms or
///      updates its style display name.
///   2. In-game Bestiary: splits <see cref="ThingsImaginationBeast"/> across 10 clean per-form
///      pages (Opening + 8 art forms, with Frutiger Aero split into first visit &amp; Purity revisit)
///      using <c>NIntentGraphBestiary</c>'s native previous/next page arrows.
/// </summary>
internal static class IntentGraph2Compatibility
{
    private static readonly object InstallGate = new();
    private static bool _installed;

    private static MethodInfo? _genAndCacheForCreature;
    private static MethodInfo? _genForBestiary;
    private static FieldInfo? _availableIntentGraphsField;
    private static MethodInfo? _hostUpdateGraphMethod;
    private static PropertyInfo? _itemPanelProp;
    private static FieldInfo? _overAscField;
    private static FieldInfo? _overDreadField;

    private static FieldInfo? _bestiaryMonsterField;
    private static FieldInfo? _bestiaryEncounterField;
    private static FieldInfo? _bestiaryGraphsField;
    private static FieldInfo? _bestiaryIndexField;
    private static FieldInfo? _bestiaryPrevField;
    private static FieldInfo? _bestiaryNextField;
    private static FieldInfo? _bestiaryAsc9Field;
    private static FieldInfo? _bestiaryDreadField;
    private static MethodInfo? _bestiarySetGraphMethod;

    private static PropertyInfo? _graphWidthProp;
    private static PropertyInfo? _graphLabelsProp;
    private static ConstructorInfo? _labelCtor;
    private static PropertyInfo? _labelXProp;
    private static PropertyInfo? _labelYProp;
    private static PropertyInfo? _labelTextProp;
    private static PropertyInfo? _labelAlignProp;
    private static PropertyInfo? _labelFontSizeProp;
    private static PropertyInfo? _labelRelativeToProp;

    internal static bool IsInstalled => _installed;

    internal static void Install(Assembly assembly, Harmony harmony)
    {
        lock (InstallGate)
        {
            if (_installed)
                return;

            Type? genType = assembly.GetType("IntentGraph2.Utils.GraphGenerator.IntentGraphGenerator", false);
            Type? hostType = assembly.GetType("IntentGraph2.Utils.IntentGraphHost", false);
            Type? bestiaryType = assembly.GetType("IntentGraph2.Scenes.NIntentGraphBestiary", false);
            Type? ascPatchType = assembly.GetType("IntentGraph2.Patches.HasAscensionLevelPatches", false);
            Type? dreadPatchType = assembly.GetType("IntentGraph2.Patches.IsDreadPatches", false);
            Type? graphType = assembly.GetType("IntentGraph2.Models.Graph", false);
            Type? labelType = assembly.GetType("IntentGraph2.Models.Label", false);

            if (genType is null || hostType is null || bestiaryType is null || ascPatchType is null || graphType is null)
                throw new NotSupportedException("IntentGraph2 core types differ from the verified contract.");

            MethodInfo? genAndCache = genType.GetMethod(
                "GenerateAndCacheGraphForCreature",
                BindingFlags.Public | BindingFlags.Static,
                [typeof(Creature)]);
            MethodInfo? genForBestiary = genType.GetMethod(
                "GenerateGraphForBestiary",
                BindingFlags.Public | BindingFlags.Static,
                [typeof(MonsterModel), typeof(EncounterModel), typeof(string)]);

            FieldInfo? availField = hostType.GetField("availableIntentGraphs", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo? hostCreate = hostType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static, [typeof(NCreature)]);
            MethodInfo? hostUpdateGraph = hostType.GetMethod("UpdateGraph", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

            // Check both upstream spelling ("OverwriteAsensionLevel") and corrected spelling.
            FieldInfo? overAsc = ascPatchType.GetField("OverwriteAsensionLevel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? ascPatchType.GetField("OverwriteAscensionLevel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo? overDread = dreadPatchType?.GetField("OverwriteIsDread", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            MethodInfo? bestiaryGen = bestiaryType.GetMethod("GenerateGraphs", BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes);
            MethodInfo? bestiarySetGraph = bestiaryType.GetMethod("SetGraph", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            FieldInfo? bMonster = bestiaryType.GetField("monster", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bEncounter = bestiaryType.GetField("encounter", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bGraphs = bestiaryType.GetField("graphs", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bIdx = bestiaryType.GetField("currentGraphIndex", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bPrev = bestiaryType.GetField("previousGraph", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bNext = bestiaryType.GetField("nextGraph", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bAsc9 = bestiaryType.GetField("ascension9", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? bDread = bestiaryType.GetField("dread", BindingFlags.Instance | BindingFlags.NonPublic);

            if (genAndCache is null || genForBestiary is null || availField is null || hostCreate is null ||
                hostUpdateGraph is null || overAsc is null || bestiaryGen is null || bestiarySetGraph is null ||
                bMonster is null || bEncounter is null || bGraphs is null || bIdx is null || bAsc9 is null)
            {
                throw new NotSupportedException("IntentGraph2 core members differ from the verified contract.");
            }

            Type? itemType = availField.FieldType.IsGenericType
                ? availField.FieldType.GetGenericArguments().ElementAtOrDefault(1)
                : null;
            PropertyInfo? itemPanelProp = itemType?.GetProperty("IntentGraphPanel", BindingFlags.Public | BindingFlags.Instance);
            if (itemPanelProp is null)
                throw new NotSupportedException("IntentGraphHost.IntentGraphItem.IntentGraphPanel not found.");

            _genAndCacheForCreature = genAndCache;
            _genForBestiary = genForBestiary;
            _availableIntentGraphsField = availField;
            _hostUpdateGraphMethod = hostUpdateGraph;
            _itemPanelProp = itemPanelProp;
            _overAscField = overAsc;
            _overDreadField = overDread;

            _bestiaryMonsterField = bMonster;
            _bestiaryEncounterField = bEncounter;
            _bestiaryGraphsField = bGraphs;
            _bestiaryIndexField = bIdx;
            _bestiaryPrevField = bPrev;
            _bestiaryNextField = bNext;
            _bestiaryAsc9Field = bAsc9;
            _bestiaryDreadField = bDread;
            _bestiarySetGraphMethod = bestiarySetGraph;

            _graphWidthProp = graphType.GetProperty("Width", BindingFlags.Public | BindingFlags.Instance);
            _graphLabelsProp = graphType.GetProperty("Labels", BindingFlags.Public | BindingFlags.Instance);
            if (labelType != null)
            {
                _labelCtor = labelType.GetConstructor([typeof(float), typeof(float), typeof(string), typeof(string), typeof(int), typeof(string)]);
                _labelXProp = labelType.GetProperty("X", BindingFlags.Public | BindingFlags.Instance);
                _labelYProp = labelType.GetProperty("Y", BindingFlags.Public | BindingFlags.Instance);
                _labelTextProp = labelType.GetProperty("Text", BindingFlags.Public | BindingFlags.Instance);
                _labelAlignProp = labelType.GetProperty("Align", BindingFlags.Public | BindingFlags.Instance);
                _labelFontSizeProp = labelType.GetProperty("FontSize", BindingFlags.Public | BindingFlags.Instance);
                _labelRelativeToProp = labelType.GetProperty("RelativeTo", BindingFlags.Public | BindingFlags.Instance);
            }

            harmony.Patch(
                hostCreate,
                postfix: new HarmonyMethod(typeof(IntentGraph2Compatibility), nameof(OnHostCreatePostfix)));
            harmony.Patch(
                bestiaryGen,
                postfix: new HarmonyMethod(typeof(IntentGraph2Compatibility), nameof(OnBestiaryGenerateGraphsPostfix)));

            _installed = true;
        }
    }

    /// <summary>
    /// Refreshes IntentGraph2's cached graph and any open or pinned combat panel for
    /// <see cref="ThingsImaginationBeast"/> immediately upon form/phase transitions.
    /// No-op when <c>intentgraph2</c> is not installed.
    /// </summary>
    internal static void NotifyImaginationBeastFormChanged(ThingsImaginationBeast? boss)
    {
        if (!_installed || boss is null)
            return;

        Creature? creature = boss.TryGetCreature();
        if (creature is null || !creature.IsAlive)
            return;

        try
        {
            object? newGraph = _genAndCacheForCreature?.Invoke(null, [creature]);
            if (newGraph is null)
                return;

            if (_availableIntentGraphsField?.GetValue(null) is not IDictionary avail || avail.Count == 0)
                return;

            foreach (DictionaryEntry entry in avail)
            {
                if (entry.Key is not NCreature nCreature || !GodotObject.IsInstanceValid(nCreature))
                    continue;
                if (!ReferenceEquals(nCreature.Entity?.Monster, boss))
                    continue;
                if (entry.Value is null)
                    continue;

                if (_itemPanelProp?.GetValue(entry.Value) is not Control panel || !GodotObject.IsInstanceValid(panel))
                    continue;

                SyncPanelMonsterName(panel, creature);
                Node? intentGraphNode = panel.GetNodeOrNull(new NodePath("%IntentGraph"));
                if (intentGraphNode != null && GodotObject.IsInstanceValid(intentGraphNode))
                {
                    _hostUpdateGraphMethod?.Invoke(null, [panel, intentGraphNode, newGraph]);
                    panel.ResetSize();
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn("STS2_Things: IntentGraph2 live form refresh skipped: " + ex.Message);
        }
    }

    private static void OnHostCreatePostfix(NCreature nCreature)
    {
        if (!_installed || nCreature is null || !GodotObject.IsInstanceValid(nCreature))
            return;

        Creature? entity = nCreature.Entity;
        if (entity?.Monster is not ThingsImaginationBeast)
            return;

        try
        {
            if (_availableIntentGraphsField?.GetValue(null) is not IDictionary avail || !avail.Contains(nCreature))
                return;
            object? item = avail[nCreature];
            if (item is null || _itemPanelProp?.GetValue(item) is not Control panel || !GodotObject.IsInstanceValid(panel))
                return;

            SyncPanelMonsterName(panel, entity);
        }
        catch (Exception ex)
        {
            Log.Warn("STS2_Things: IntentGraph2 panel title sync skipped: " + ex.Message);
        }
    }

    private static void SyncPanelMonsterName(Control panel, Creature creature)
    {
        if (panel.GetNodeOrNull<Label>(new NodePath("%MonsterName")) is not { } nameLabel ||
            !GodotObject.IsInstanceValid(nameLabel))
        {
            return;
        }

        string expected = creature.Name;
        if (!string.Equals(nameLabel.Text, expected, StringComparison.Ordinal))
            nameLabel.Text = expected;
    }

    private static void OnBestiaryGenerateGraphsPostfix(object __instance)
    {
        if (!_installed || __instance is null)
            return;

        try
        {
            object? monsterObj = _bestiaryMonsterField?.GetValue(__instance);
            object? encounterObj = _bestiaryEncounterField?.GetValue(__instance);
            bool isBeastMonster = monsterObj is ThingsImaginationBeast;
            bool isBeastEncounter = encounterObj is ThingsImaginationBeastBossEncounter;
            if (!isBeastMonster && !isBeastEncounter)
                return;

            if (_bestiaryGraphsField?.GetValue(__instance) is not IList graphsList)
                return;

            bool asc9 = _bestiaryAsc9Field?.GetValue(__instance) is true;
            bool dread = _bestiaryDreadField?.GetValue(__instance) is true;

            ThingsImaginationBeast canonicalBoss = monsterObj is ThingsImaginationBeast b
                ? (ThingsImaginationBeast)b.CanonicalInstance
                : ModelDb.Monster<ThingsImaginationBeast>();
            EncounterModel canonicalEnc = encounterObj is EncounterModel e
                ? e.CanonicalInstance
                : ModelDb.Encounter<ThingsImaginationBeastBossEncounter>();

            object? prevAsc = _overAscField?.GetValue(null);
            object? prevDread = _overDreadField?.GetValue(null);
            _overAscField?.SetValue(null, asc9 ? AscensionLevel.DeadlyEnemies : AscensionLevel.None);
            _overDreadField?.SetValue(null, dread);
            try
            {
                var splitGraphs = new List<object>(ThingsImaginationBeast.BestiaryFormPageCount);
                for (int page = 0; page < ThingsImaginationBeast.BestiaryFormPageCount; page++)
                {
                    var mutableBoss = (ThingsImaginationBeast)canonicalBoss.ToMutable();
                    mutableBoss.ConfigureIntentGraphPreviewState(page);
                    object? g = _genForBestiary?.Invoke(null, [mutableBoss, canonicalEnc, ""]);
                    if (g != null)
                    {
                        AnnotateBestiaryPageBadge(g, page + 1, ThingsImaginationBeast.BestiaryFormPageCount);
                        splitGraphs.Add(g);
                    }
                }

                if (splitGraphs.Count == 0)
                    return;

                graphsList.Clear();
                foreach (object g in splitGraphs)
                    graphsList.Add(g);

                int curIdx = _bestiaryIndexField?.GetValue(__instance) is int idx ? idx : 0;
                curIdx = Math.Clamp(curIdx, 0, graphsList.Count - 1);
                _bestiaryIndexField?.SetValue(__instance, curIdx);
                _bestiarySetGraphMethod?.Invoke(__instance, [graphsList[curIdx]]);

                bool showGraph = true;
                if (__instance is Node bestiaryNode &&
                    bestiaryNode.GetNodeOrNull<NTickbox>(new NodePath("%ShowIntentGraph")) is { } showTick &&
                    GodotObject.IsInstanceValid(showTick))
                {
                    showGraph = showTick.IsTicked;
                }

                bool showArrows = showGraph && graphsList.Count > 1;
                if (_bestiaryPrevField?.GetValue(__instance) is CanvasItem prevBtn && GodotObject.IsInstanceValid(prevBtn))
                    prevBtn.Visible = showArrows;
                if (_bestiaryNextField?.GetValue(__instance) is CanvasItem nextBtn && GodotObject.IsInstanceValid(nextBtn))
                    nextBtn.Visible = showArrows;
            }
            finally
            {
                _overAscField?.SetValue(null, prevAsc);
                _overDreadField?.SetValue(null, prevDread);
            }
        }
        catch (Exception ex)
        {
            Log.Warn("STS2_Things: IntentGraph2 Bestiary split skipped: " + ex.Message);
        }
    }

    private static void AnnotateBestiaryPageBadge(object graph, int pageNumber, int totalPages)
    {
        if (_graphLabelsProp?.GetValue(graph) is not IList labels || _labelCtor is null)
            return;

        string prefix = $"[{pageNumber}/{totalPages}] ";
        for (int i = 0; i < labels.Count; i++)
        {
            object? lbl = labels[i];
            if (lbl is null)
                continue;
            int fs = _labelFontSizeProp?.GetValue(lbl) is int f ? f : 18;
            string text = _labelTextProp?.GetValue(lbl) as string ?? string.Empty;
            if (fs > 14 || string.IsNullOrWhiteSpace(text) || text.StartsWith("[", StringComparison.Ordinal))
                continue;

            float x = _labelXProp?.GetValue(lbl) is float fx ? fx : 0f;
            float y = _labelYProp?.GetValue(lbl) is float fy ? fy : 0f;
            string align = _labelAlignProp?.GetValue(lbl) as string ?? "left";
            string? rel = _labelRelativeToProp?.GetValue(lbl) as string;
            labels[i] = _labelCtor.Invoke([x, y, prefix + text, align, fs, rel]);

            if (_graphWidthProp?.GetValue(graph) is float w)
                _graphWidthProp.SetValue(graph, w + 0.7f);
            break;
        }
    }
}
