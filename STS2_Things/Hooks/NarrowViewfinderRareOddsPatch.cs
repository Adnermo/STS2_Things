using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Relics;

namespace STS2_Things.Hooks;

internal readonly struct NarrowViewfinderScopeState(
    bool pushedRarityScope,
    bool pushedCountScope,
    bool previousCountReduced)
{
    public bool PushedRarityScope { get; } = pushedRarityScope;

    public bool PushedCountScope { get; } = pushedCountScope;

    public bool PreviousCountReduced { get; } = previousCountReduced;
}

internal static class NarrowViewfinderRareOddsContext
{
    private static readonly AsyncLocal<int> ActiveDepth = new();
    private static readonly AsyncLocal<int> SuppressDoubleDepth = new();
    private static readonly AsyncLocal<int> CountScopeDepth = new();
    private static readonly AsyncLocal<bool> CountReducedInScope = new();

    private static readonly Func<CardRarityOddsType, CardRarity, float> BaseOddsAccessor =
        (Func<CardRarityOddsType, CardRarity, float>)Delegate.CreateDelegate(
            typeof(Func<CardRarityOddsType, CardRarity, float>),
            AccessTools.DeclaredMethod(typeof(CardRarityOdds), "GetBaseOdds")
                ?? throw new MissingMethodException(typeof(CardRarityOdds).FullName, "GetBaseOdds"));

    private static readonly Func<CardRarityOdds, CardRarityOddsType, float, Rng?, CardRarity> RollWithoutChangingDelegate =
        CreateRollWithoutChangingDelegate();

    private static Func<CardRarityOdds, CardRarityOddsType, float, Rng?, CardRarity> CreateRollWithoutChangingDelegate()
    {
        MethodInfo? withRng = AccessTools.Method(
            typeof(CardRarityOdds),
            nameof(CardRarityOdds.RollWithoutChangingFutureOdds),
            [typeof(CardRarityOddsType), typeof(float), typeof(Rng)]);
        if (withRng != null)
        {
            return (Func<CardRarityOdds, CardRarityOddsType, float, Rng?, CardRarity>)Delegate.CreateDelegate(
                typeof(Func<CardRarityOdds, CardRarityOddsType, float, Rng?, CardRarity>), withRng);
        }

        MethodInfo legacy = AccessTools.Method(
            typeof(CardRarityOdds),
            nameof(CardRarityOdds.RollWithoutChangingFutureOdds),
            [typeof(CardRarityOddsType), typeof(float)])
            ?? throw new MissingMethodException(typeof(CardRarityOdds).FullName,
                nameof(CardRarityOdds.RollWithoutChangingFutureOdds));
        var legacyDelegate = (Func<CardRarityOdds, CardRarityOddsType, float, CardRarity>)Delegate.CreateDelegate(
            typeof(Func<CardRarityOdds, CardRarityOddsType, float, CardRarity>), legacy);
        return (instance, type, offset, _) => legacyDelegate(instance, type, offset);
    }

    public static bool IsDoublingActive => ActiveDepth.Value > 0 && SuppressDoubleDepth.Value == 0;

    public static bool IsInsideCreateForRewardCountScope => CountScopeDepth.Value > 0;

    public static bool WasCardCountReducedInScope => CountScopeDepth.Value > 0 && CountReducedInScope.Value;

    public static void PushScope() => ActiveDepth.Value++;

    public static void PopScope() => ActiveDepth.Value = Math.Max(0, ActiveDepth.Value - 1);

    public static bool PushCountScope(bool reduced)
    {
        bool previousReduced = CountReducedInScope.Value;
        CountScopeDepth.Value++;
        CountReducedInScope.Value = reduced;
        return previousReduced;
    }

    public static void PopCountScope(bool previousReduced)
    {
        int nextDepth = Math.Max(0, CountScopeDepth.Value - 1);
        CountScopeDepth.Value = nextDepth;
        CountReducedInScope.Value = nextDepth > 0 && previousReduced;
    }

    public static float ComputeDoubledOffset(CardRarityOddsType type, float originalOffset)
    {
        float baseRare = BaseOddsAccessor(type, CardRarity.Rare);
        float effectiveRare = Math.Max(0f, baseRare + originalOffset);
        float doubledRare = Math.Clamp(effectiveRare * 2f, 0f, 1f);
        return doubledRare - baseRare;
    }

    public static CardRarity RollDoubledWithBaseOdds(CardRarityOdds instance, CardRarityOddsType type, Rng? rngOverride)
    {
        float doubledOffset = ComputeDoubledOffset(type, 0f);
        SuppressDoubleDepth.Value++;
        try
        {
            return RollWithoutChangingDelegate(instance, type, doubledOffset, rngOverride);
        }
        finally
        {
            SuppressDoubleDepth.Value = Math.Max(0, SuppressDoubleDepth.Value - 1);
        }
    }
}

[HarmonyPatch(typeof(CardFactory), nameof(CardFactory.CreateForReward),
    typeof(Player), typeof(int), typeof(CardCreationOptions))]
internal static class NarrowViewfinderCreateForRewardScopePatch
{
    private static void Prefix(
        Player? player,
        ref int cardCount,
        CardCreationOptions? options,
        out NarrowViewfinderScopeState __state)
    {
        __state = default;
        if (player == null || options == null || !options.Flags.HasFlag(CardCreationFlags.IsCardReward))
            return;

        int viewfinderCount = 0;
        IReadOnlyList<RelicModel> relics = player.Relics;
        for (int i = 0; i < relics.Count; i++)
        {
            if (relics[i] is ThingsNarrowViewfinder)
                viewfinderCount++;
        }
        if (viewfinderCount == 0)
            return;

        bool pushRarityScope = !options.Flags.HasFlag(CardCreationFlags.NoRarityModification)
            && options.RarityOdds is not (CardRarityOddsType.Uniform or CardRarityOddsType.BossEncounter);
        if (pushRarityScope)
            NarrowViewfinderRareOddsContext.PushScope();

        bool pushCountScope = !options.Flags.HasFlag(CardCreationFlags.NoCardModelModifications)
            && !options.Flags.HasFlag(CardCreationFlags.NoModifyHooks);
        bool previousCountReduced = false;
        if (pushCountScope)
        {
            bool reduced = false;
            if (cardCount > 1)
            {
                cardCount = Math.Max(1, cardCount - viewfinderCount);
                reduced = true;
            }
            previousCountReduced = NarrowViewfinderRareOddsContext.PushCountScope(reduced);
        }

        __state = new NarrowViewfinderScopeState(pushRarityScope, pushCountScope, previousCountReduced);
    }

    private static void Finalizer(NarrowViewfinderScopeState __state)
    {
        if (__state.PushedCountScope)
            NarrowViewfinderRareOddsContext.PopCountScope(__state.PreviousCountReduced);
        if (__state.PushedRarityScope)
            NarrowViewfinderRareOddsContext.PopScope();
    }
}

[HarmonyPatch]
internal static class NarrowViewfinderRollWithoutChangingPatch
{
    private static MethodBase TargetMethod() =>
        AccessTools.Method(
            typeof(CardRarityOdds),
            nameof(CardRarityOdds.RollWithoutChangingFutureOdds),
            [typeof(CardRarityOddsType), typeof(float), typeof(Rng)])
        ?? AccessTools.Method(
            typeof(CardRarityOdds),
            nameof(CardRarityOdds.RollWithoutChangingFutureOdds),
            [typeof(CardRarityOddsType), typeof(float)])
        ?? throw new MissingMethodException(typeof(CardRarityOdds).FullName,
            nameof(CardRarityOdds.RollWithoutChangingFutureOdds));

    private static void Prefix(CardRarityOddsType type, ref float offset)
    {
        if (!NarrowViewfinderRareOddsContext.IsDoublingActive)
            return;
        offset = NarrowViewfinderRareOddsContext.ComputeDoubledOffset(type, offset);
    }
}

[HarmonyPatch]
internal static class NarrowViewfinderRollWithBaseOddsWithRngPatch
{
    private static MethodInfo? ResolveTarget() =>
        AccessTools.Method(
            typeof(CardRarityOdds),
            nameof(CardRarityOdds.RollWithBaseOdds),
            [typeof(CardRarityOddsType), typeof(Rng)]);

    private static bool Prepare() => ResolveTarget() != null;

    private static MethodBase TargetMethod() => ResolveTarget()!;

    private static bool Prefix(
        CardRarityOdds __instance,
        CardRarityOddsType type,
        Rng? rngOverride,
        ref CardRarity __result)
    {
        if (!NarrowViewfinderRareOddsContext.IsDoublingActive)
            return true;

        __result = NarrowViewfinderRareOddsContext.RollDoubledWithBaseOdds(__instance, type, rngOverride);
        return false;
    }
}

[HarmonyPatch]
internal static class NarrowViewfinderRollWithBaseOddsLegacyPatch
{
    private static MethodInfo? ResolveTarget() =>
        AccessTools.Method(
            typeof(CardRarityOdds),
            nameof(CardRarityOdds.RollWithBaseOdds),
            [typeof(CardRarityOddsType)]);

    private static bool Prepare() => ResolveTarget() != null;

    private static MethodBase TargetMethod() => ResolveTarget()!;

    private static bool Prefix(
        CardRarityOdds __instance,
        CardRarityOddsType type,
        ref CardRarity __result)
    {
        if (!NarrowViewfinderRareOddsContext.IsDoublingActive)
            return true;

        __result = NarrowViewfinderRareOddsContext.RollDoubledWithBaseOdds(__instance, type, null);
        return false;
    }
}
