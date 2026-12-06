using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Act 3 Elite encounter: 「我（瓦库之余孽）」 (Me (Remnant of Vakuu)).
/// Spawns one Ghost Hand per player (1..4), splitting base HP across hands so vanilla Act 3 Elite
/// multiplayer scaling produces exact 2P/3P/4P total HP targets, and assigns distinct stances in multiplayer.
/// </summary>
public sealed class ThingsVakuuRemnantElite : EncounterModel
{
    private static readonly AsyncLocal<bool> SuppressLiveRunPlayersInBestiary = new();

    public override RoomType RoomType => RoomType.Elite;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => ["hand_0", "hand_1", "hand_2", "hand_3"];

    public override IEnumerable<MonsterModel> AllPossibleMonsters => [ModelDb.Monster<ThingsVakuuRemnant>()];

    internal static bool EnterNullRunBestiaryScope()
    {
        bool previous = SuppressLiveRunPlayersInBestiary.Value;
        SuppressLiveRunPlayersInBestiary.Value = true;
        return previous;
    }

    internal static void ExitNullRunBestiaryScope(bool previous) => SuppressLiveRunPlayersInBestiary.Value = previous;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        IReadOnlyList<Player>? players = SuppressLiveRunPlayersInBestiary.Value
            ? null
            : RunManager.Instance?.DebugOnlyGetState()?.Players ??
              CombatManager.Instance?.DebugOnlyGetState()?.Players;

        int playerCount = players?.Count ?? 0;
        int handCount = Math.Clamp(playerCount > 0 ? playerCount : 1, 1, Slots.Count);

        VakuuHandStance[] stances = AssignStances(handCount);
        var result = new List<(MonsterModel, string?)>(handCount);

        for (int i = 0; i < handCount; i++)
        {
            var hand = (ThingsVakuuRemnant)ModelDb.Monster<ThingsVakuuRemnant>().ToMutable();
            hand.PartyCountForHpSplit = handCount;
            hand.BoundPlayerIndex = i;
            hand.BoundPlayerNetId = players != null && i < players.Count ? players[i].NetId : null;
            hand.Stance = handCount > 1 ? stances[i] : VakuuHandStance.None;
            result.Add((hand, Slots[i]));
        }

        return result;
    }

    private VakuuHandStance[] AssignStances(int handCount)
    {
        var assigned = new VakuuHandStance[handCount];
        if (handCount <= 1)
        {
            assigned[0] = VakuuHandStance.None;
            return assigned;
        }

        VakuuHandStance[] pool =
        [
            VakuuHandStance.Claw,
            VakuuHandStance.Bastion,
            VakuuHandStance.Hex,
        ];

        // Deterministic Fisher-Yates shuffle using the encounter's seeded RNG.
        if (Rng != null)
        {
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = Rng.NextInt(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
        }

        for (int i = 0; i < handCount; i++)
        {
            if (i < pool.Length)
            {
                assigned[i] = pool[i];
            }
            else
            {
                int extraIdx = Rng != null ? Rng.NextInt(pool.Length) : (i % pool.Length);
                assigned[i] = pool[extraIdx];
            }
        }

        return assigned;
    }
}

[HarmonyPatch(typeof(EncounterModel), nameof(EncounterModel.GenerateMonstersWithSlots))]
internal static class VakuuRemnantBestiaryRunScopePatch
{
    private static void Prefix(EncounterModel __instance, IRunState runState, out (bool Entered, bool Previous) __state)
    {
        __state = default;
        if (__instance is ThingsVakuuRemnantElite && runState is NullRunState)
        {
            __state = (true, ThingsVakuuRemnantElite.EnterNullRunBestiaryScope());
        }
    }

    private static void Finalizer((bool Entered, bool Previous) __state)
    {
        if (__state.Entered)
        {
            ThingsVakuuRemnantElite.ExitNullRunBestiaryScope(__state.Previous);
        }
    }
}
