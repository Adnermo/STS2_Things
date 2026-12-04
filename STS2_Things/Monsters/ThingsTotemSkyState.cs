using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Monsters;

/// <summary>
/// Per-combat sky mood state shared by 日之图腾 (Sun Totem) and 月之图腾 (Moon Totem).
/// Stored in a <see cref="ConditionalWeakTable{TKey, TValue}"/> keyed by <see cref="ICombatState"/>
/// so every combat run and headless probe stays strictly isolated without leaking across runs.
/// Synchronizes live <see cref="NJourneyCorridorBackground"/> sky moods and notifies living
/// Solar/Lunar Dominion powers immediately on every transition.
/// </summary>
public static class ThingsTotemSkyState
{
    private sealed class Box
    {
        public JourneySkyMood Mood = JourneySkyMood.StarryNight;
    }

    private static readonly ConditionalWeakTable<ICombatState, Box> Table = new();

    public static void Initialize(ICombatState? state, JourneySkyMood mood = JourneySkyMood.StarryNight)
    {
        if (state != null && state is not NullCombatState)
        {
            Box box = Table.GetOrCreateValue(state);
            box.Mood = mood;
        }

        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            bg.SetMood(mood, instant: true);
        }

        if (state != null && state is not NullCombatState)
        {
            NotifyDominionPowers(state);
        }
    }

    public static void SetMood(
        ICombatState? state,
        JourneySkyMood mood,
        bool instant = false,
        float fadeSeconds = 1.8f)
    {
        if (state != null && state is not NullCombatState)
        {
            Box box = Table.GetOrCreateValue(state);
            box.Mood = mood;
        }

        if (NCombatRoom.Instance?.Background is NJourneyCorridorBackground bg &&
            GodotObject.IsInstanceValid(bg))
        {
            bg.SetMood(mood, instant, fadeSeconds);
        }

        if (state != null && state is not NullCombatState)
        {
            NotifyDominionPowers(state);
        }
    }

    public static JourneySkyMood GetMood(ICombatState? state)
    {
        if (state == null || state is NullCombatState)
            return JourneySkyMood.StarryNight;

        return Table.TryGetValue(state, out Box? box)
            ? box.Mood
            : JourneySkyMood.StarryNight;
    }

    private static void NotifyDominionPowers(ICombatState state)
    {
        bool refreshLiveIntents = TestMode.IsOff && state.IsLiveCombat();
        foreach (Creature enemy in state.Enemies)
        {
            if (!enemy.IsAlive)
                continue;

            bool notified = false;
            if (enemy.GetPower<ThingsSolarDominionPower>() is { } solar)
            {
                solar.NotifySkyChanged();
                notified = true;
            }

            if (enemy.GetPower<ThingsLunarDominionPower>() is { } lunar)
            {
                lunar.NotifySkyChanged();
                notified = true;
            }

            if (notified && refreshLiveIntents)
            {
                Sts2VersionSeam.RefreshMonsterIntentsUi(enemy);
            }
        }
    }
}
