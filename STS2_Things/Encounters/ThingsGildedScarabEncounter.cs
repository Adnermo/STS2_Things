using System;
using System.Collections.Generic;
using System.Globalization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Event-only 3-turn non-lethal DPS trial encounter for 「逃跑的黄金甲虫 / The Gilded Scarab」.
/// Sets <see cref="ShouldGiveRewards"/> to <c>false</c> so combat completion (either via Turn-3 escape
/// or early kill) returns cleanly to <see cref="Events.ThingsGildedScarabEvent.Resume"/> with zero Harmony patches.
/// </summary>
public sealed class ThingsGildedScarabEncounter : EncounterModel
{
    private const string DamageKey = "TotalDamageDealt";
    private const string KilledKey = "WasKilled";
    private const string EscapedKey = "Escaped";
    private const string PlayersKey = "ParticipantCount";

    private int _totalDamageDealt;
    private bool _wasKilled;
    private bool _escaped;
    private int _participantCount = 1;

    public override RoomType RoomType => RoomType.Monster;

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => [ModelDb.Monster<ThingsGildedScarab>()];

    public int TotalDamageDealt => _totalDamageDealt;

    public bool WasKilled => _wasKilled;

    public bool Escaped => _escaped;

    public int ParticipantCount => Math.Max(1, _participantCount);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _totalDamageDealt = 0;
        _wasKilled = false;
        _escaped = false;
        _participantCount = 1;
    }

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
    [
        (ModelDb.Monster<ThingsGildedScarab>().ToMutable(), null),
    ];

    internal void SetParticipantCount(int count)
    {
        AssertMutable();
        _participantCount = Math.Max(1, count);
    }

    public void RecordProgress(int damageDealt, bool wasKilled, bool escaped = false)
    {
        AssertMutable();
        if (damageDealt > _totalDamageDealt)
            _totalDamageDealt = damageDealt;
        if (wasKilled)
            _wasKilled = true;
        if (escaped)
            _escaped = true;
    }

    public override Dictionary<string, string> SaveCustomState() => new()
    {
        [DamageKey] = _totalDamageDealt.ToString(CultureInfo.InvariantCulture),
        [KilledKey] = _wasKilled.ToString(),
        [EscapedKey] = _escaped.ToString(),
        [PlayersKey] = _participantCount.ToString(CultureInfo.InvariantCulture),
    };

    public override void LoadCustomState(Dictionary<string, string> state)
    {
        AssertMutable();
        if (state.TryGetValue(DamageKey, out string? dmg) && int.TryParse(dmg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedDmg))
            _totalDamageDealt = Math.Max(0, parsedDmg);
        if (state.TryGetValue(KilledKey, out string? killed) && bool.TryParse(killed, out bool parsedKilled))
            _wasKilled = parsedKilled;
        if (state.TryGetValue(EscapedKey, out string? escaped) && bool.TryParse(escaped, out bool parsedEscaped))
            _escaped = parsedEscaped;
        if (state.TryGetValue(PlayersKey, out string? players) && int.TryParse(players, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedPlayers))
            _participantCount = Math.Max(1, parsedPlayers);
    }
}
