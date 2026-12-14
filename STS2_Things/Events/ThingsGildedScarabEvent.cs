using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;
using STS2_Things.Monsters;

namespace STS2_Things.Events;

/// <summary>
/// Act 2 Hive-exclusive shared 3-turn non-lethal DPS trial event: 「逃跑的黄金甲虫 / The Gilded Scarab」.
/// - AMBUSH_SCARAB: Enters <see cref="ThingsGildedScarabEncounter"/> (reuses vanilla Hive beetle tinted gold,
///   HP = 500 * P, NEVER attacks, escapes via <see cref="CreatureCmd.Escape"/> on Turn 3).
///   On <see cref="Resume"/> (whether escaped OR killed early), grants every alive player tiered loot
///   based on total cumulative damage dealt:
///   - &lt; 50 * P: 45 Gold
///   - 50 * P .. 120 * P - 1: 100 Gold + 1 random Potion (+40g fallback if blocked)
///   - &gt;= 120 * P (or killed): 1 Rare Relic (+150g fallback) + 120 Gold
/// - SWEEP_DUST: Skip combat; each alive player gains 50 Gold.
/// </summary>
public sealed class ThingsGildedScarabEvent : ThingsEventModel
{
    public const int TrialTurns = 3;
    public const int Tier2DamagePerPlayer = 50;
    public const int Tier3DamagePerPlayer = 120;
    public const int Tier1Gold = 45;
    public const int Tier2Gold = 100;
    public const int Tier2PotionFallbackGold = 40;
    public const int Tier3Gold = 120;
    public const int Tier3RelicFallbackGold = 150;
    public const int SweepDustGold = 50;

    private bool _settling;
    private int _resolvedTier;

    public override bool IsShared => true;

    public int ResolvedTier => _resolvedTier;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
        _resolvedTier = 0;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Turns", TrialTurns),
        new IntVar("ScarabHp", ThingsGildedScarab.BaseHpPerPlayer),
        new IntVar("Tier2Dmg", Tier2DamagePerPlayer),
        new IntVar("Tier3Dmg", Tier3DamagePerPlayer),
        new GoldVar("Tier1Gold", Tier1Gold),
        new GoldVar("Tier2Gold", Tier2Gold),
        new GoldVar("Tier3Gold", Tier3Gold),
        new GoldVar("SweepGold", SweepDustGold),
        new IntVar("DamageDealt", 0),
        new StringVar("BonusReward"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is Hive
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "AMBUSH_SCARAB", "SWEEP_DUST");

    public override void CalculateVars()
    {
        int p = Math.Max(1, Owner?.RunState.Players.Count ?? 1);
        DynamicVars["ScarabHp"].BaseValue = ThingsGildedScarab.BaseHpPerPlayer * p;
        DynamicVars["Tier2Dmg"].BaseValue = Tier2DamagePerPlayer * p;
        DynamicVars["Tier3Dmg"].BaseValue = Tier3DamagePerPlayer * p;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        CalculateVars();
        return
        [
            new EventOption(this, AmbushScarabAsync, InitialOptionKey("AMBUSH_SCARAB")),
            new EventOption(this, SweepDustAsync, InitialOptionKey("SWEEP_DUST")),
        ];
    }

    public static int EvaluateTier(int totalDamage, bool wasKilled, int playerCount)
    {
        int p = Math.Max(1, playerCount);
        if (wasKilled || totalDamage >= Tier3DamagePerPlayer * p)
            return 3;
        if (totalDamage >= Tier2DamagePerPlayer * p)
            return 2;
        return 1;
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private Task AmbushScarabAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        EnterCombatWithoutExitingEvent(
            ModelDb.Encounter<ThingsGildedScarabEncounter>(),
            Array.Empty<Reward>(),
            shouldResumeAfterCombat: true);
        return Task.CompletedTask;
    }

    private async Task SweepDustAsync()
    {
        if (!BeginSettlement())
            return;

        if (!EventOwner.Creature.IsDead)
            await PlayerCmd.GainGold(SweepDustGold, EventOwner);

        Finish("SWEEP_DUST");
    }

    public override async Task Resume(AbstractRoom exitedRoom)
    {
        Player player = EventOwner;
        int playerCount = Math.Max(1, player.RunState.Players.Count);
        int damageDealt = 0;
        bool wasKilled = false;

        if (exitedRoom is CombatRoom combatRoom
            && combatRoom.Encounter is ThingsGildedScarabEncounter scarabEncounter)
        {
            playerCount = Math.Max(1, scarabEncounter.ParticipantCount);
            damageDealt = scarabEncounter.TotalDamageDealt;
            wasKilled = scarabEncounter.WasKilled;

            if (combatRoom.CombatState != null)
            {
                foreach (var enemy in combatRoom.CombatState.Enemies)
                {
                    if (enemy.Monster is ThingsGildedScarab scarab)
                    {
                        int missing = Math.Max(0, enemy.MaxHp - enemy.CurrentHp);
                        damageDealt = Math.Max(damageDealt, Math.Max(scarab.TotalDamageTaken, missing));
                        if (enemy.IsDead)
                            wasKilled = true;
                    }
                }
            }
        }

        CalculateVars();
        DynamicVars["DamageDealt"].BaseValue = damageDealt;

        int tier = EvaluateTier(damageDealt, wasKilled, playerCount);
        _resolvedTier = tier;

        List<Reward> deferredRewards = [];
        string bonusText = string.Empty;

        if (!player.Creature.IsDead)
        {
            if (tier == 3)
            {
                await PlayerCmd.GainGold(Tier3Gold, player);
                RelicModel pulled = RelicFactory.PullNextRelicFromFront(
                    player,
                    RelicRarity.Rare,
                    candidate => player.Relics.All(owned => owned.Id != candidate.Id));
                if (pulled is Circlet)
                {
                    await PlayerCmd.GainGold(Tier3RelicFallbackGold, player);
                    bonusText = $"+{Tier3RelicFallbackGold}G";
                }
                else
                {
                    RelicModel mutableRelic = pulled.ToMutable();
                    await RelicCmd.Obtain(mutableRelic, player);
                    bonusText = mutableRelic.Title.GetFormattedText();
                }
            }
            else if (tier == 2)
            {
                await PlayerCmd.GainGold(Tier2Gold, player);
                PotionModel? potion = ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng)?.ToMutable();
                if (potion == null || !Hook.ShouldProcurePotion(player.RunState, null, potion, player))
                {
                    await PlayerCmd.GainGold(Tier2PotionFallbackGold, player);
                    bonusText = $"+{Tier2PotionFallbackGold}G";
                }
                else if (player.HasOpenPotionSlots)
                {
                    await PotionCmd.TryToProcure(potion, player);
                    bonusText = potion.Title.GetFormattedText();
                }
                else
                {
                    deferredRewards.Add(new PotionReward(potion, player));
                    bonusText = potion.Title.GetFormattedText();
                }
            }
            else
            {
                await PlayerCmd.GainGold(Tier1Gold, player);
            }
        }

        ((StringVar)DynamicVars["BonusReward"]).StringValue = bonusText;
        string pageKey = tier switch
        {
            3 => wasKilled ? "REWARD_KILLED" : "REWARD_TIER3",
            2 => "REWARD_TIER2",
            _ => "REWARD_TIER1",
        };
        if (deferredRewards.Count > 0 && !player.Creature.IsDead)
            await RewardsCmd.OfferCustom(player, deferredRewards);

        Finish(pageKey);
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
