using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;

namespace STS2_Things.Events;

public sealed class ThingsRobberyFakeMerchant : ThingsEventModel
{
    public const int GoldsCount = 60;
    public const int FakeRelicsCount = 2;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }
    // 改为懒加载，避免类首次访问时 ModelDb 尚未初始化
    private static RelicModel[]? _fakeRelicPool;
    private static RelicModel[] FakeRelicPool => _fakeRelicPool ??= new RelicModel[] //所有假遗物
    {
        ModelDb.Relic<FakeAnchor>(),
        ModelDb.Relic<FakeBloodVial>(),
        ModelDb.Relic<FakeHappyFlower>(),
        ModelDb.Relic<FakeLeesWaffle>(),
        ModelDb.Relic<FakeMango>(),
        ModelDb.Relic<FakeOrichalcum>(),
        ModelDb.Relic<FakeSneckoEye>(),
        ModelDb.Relic<FakeStrikeDummy>(),
        ModelDb.Relic<FakeVenerableTeaSet>()
    };

    public override EventLayoutType LayoutType => EventLayoutType.Combat;

    public override EncounterModel CanonicalEncounter => ModelDb.Encounter<ThingsRobberyFakeMerchantEncounter>();

    public override bool IsShared => true;

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(p => !p.Creature.IsDead);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("GoldsCount", GoldsCount),
        new IntVar("FakeRelicsCount", FakeRelicsCount),
    ];

    private Rng CreatePlayerEventRng(ulong salt)
    {
        IRunState runState = EventOwner.RunState;
        int playerIndex = 0;
        for (int i = 0; i < runState.Players.Count; i++)
        {
            if (ReferenceEquals(runState.Players[i], EventOwner) || runState.Players[i].NetId == EventOwner.NetId)
            {
                playerIndex = i;
                break;
            }
        }

        ulong z = runState.Rng.Seed
            ^ ((ulong)(uint)(playerIndex + 1) * 0x9E3779B97F4A7C15UL)
            ^ ((ulong)(uint)(runState.TotalFloor + 1) * 0xBF58476D1CE4E5B9UL)
            ^ salt;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x9E3779B97F4A7C15UL;
        ulong mixed = z ^ (z >> 31);
        uint seed32 = unchecked((uint)(mixed ^ (mixed >> 32)));
        return new Rng(seed32);
    }

    private List<RelicModel> RollUnownedRelics(IReadOnlyList<RelicModel> pool, int count, Rng rng)
    {
        var unowned = pool
            .Where(candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id))
            .ToList()
            .UnstableShuffle(rng);
        if (unowned.Count >= count)
            return unowned.Take(count).ToList();

        RelicModel circlet = ModelDb.Relic<Circlet>();
        while (unowned.Count < count)
            unowned.Add(circlet);
        return unowned;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            new EventOption(this, BeginFight, InitialOptionKey("BEGINFIGHT")),
            new EventOption(this, TakeGolds, InitialOptionKey("TAKEGOLDS")),
        ];
    }

    private async Task TakeGolds()
    {
        if (IsFinished || _settling) return;
        _settling = true;
        if (!EventOwner.Creature.IsDead)
            await PlayerCmd.GainGold((int)DynamicVars["GoldsCount"].BaseValue, EventOwner);
        SetEventFinished(L10NLookup("THINGS_ROBBERY_FAKE_MERCHANT.pages.TAKEGOLDS.description"));
    }

    private Task BeginFight()
    {
        if (IsFinished || _settling) return Task.CompletedTask;
        SetEventState(L10NLookup("THINGS_ROBBERY_FAKE_MERCHANT.pages.BEGINFIGHT.description"),
            [new EventOption(this, Fight, "THE_LANTERN_KEY.pages.KEEP_THE_KEY.options.FIGHT")]); //别动这个 用自带的文本会卡住
        return Task.CompletedTask;
    }

    private async Task Fight()
    {
        if (IsFinished || _settling) return;
        _settling = true;
        // 两名原版假商人各为原版三分之一生命、攻击伤害降低 40%，合起来接近一层精英；共享场景只调整一次。
        var combatState = CombatLayoutState;
        await ((ThingsRobberyFakeMerchantEncounter)combatState.Encounter!).PrepareForFight(combatState);

        var chosenRelics = RollUnownedRelics(
            FakeRelicPool,
            (int)DynamicVars["FakeRelicsCount"].BaseValue,
            CreatePlayerEventRng(0xFA4E5EED01UL));
        foreach (var relic in chosenRelics)
        {
            EventOwner.RelicGrabBag.Remove(relic);
            EventOwner.RunState.SharedRelicGrabBag.Remove(relic);
        }

        var extraRewards = chosenRelics
            .Select(relic => (Reward)new RelicReward(relic.ToMutable(), EventOwner))
            .ToList();
        EnterCombatWithoutExitingEvent<ThingsRobberyFakeMerchantEncounter>(extraRewards, false);
    }
}
