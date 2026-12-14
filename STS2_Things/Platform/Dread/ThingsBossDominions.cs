#if STS2_V113_1
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Models.Dread.Dominions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;

namespace STS2_Things.Platform.Dread;

public sealed class ThingsOriginFogmogDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromPowerWithPowerHoverTips<RegenPower>(2);

    protected override async Task AfterEnemiesEnteredCombat(IEnumerable<Creature> creatures)
    {
        AssertMutable();
        Creature[] aliveEnemies = creatures
            .Where(c => c.IsAlive && c.Side == CombatSide.Enemy && !c.IsSecondaryEnemy)
            .ToArray();
        if (aliveEnemies.Length == 0)
            return;

        RoomType? roomType = aliveEnemies[0].CombatState?.Encounter?.RoomType
            ?? (aliveEnemies[0].CombatState?.RunState?.CurrentRoom as CombatRoom)?.Encounter?.RoomType
            ?? (RunState?.CurrentRoom as CombatRoom)?.Encounter?.RoomType;
        decimal amount = roomType == RoomType.Elite ? 3m : 2m;
        foreach (Creature creature in aliveEnemies)
        {
            if (!creature.IsAlive)
                continue;
            await PowerCmd.Apply<RegenPower>(new ThrowingPlayerChoiceContext(), creature, amount, null, null);
        }
    }
}

public sealed class ThingsScaleBeetleDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThingsScaleUpPower>()
    ];

    protected override async Task AfterEnemiesEnteredCombat(IEnumerable<Creature> creatures)
    {
        AssertMutable();
        Creature[] aliveEnemies = creatures.Where(c => c.IsAlive && c.Side == CombatSide.Enemy).ToArray();
        if (aliveEnemies.Length == 0)
            return;

        await PowerCmd.Apply<ThingsScaleUpPower>(new ThrowingPlayerChoiceContext(), aliveEnemies, 10m, null, null);
    }
}

public sealed class ThingsSnappingJaxtreeDominion : DominionModel
{
    private const decimal SapHealAmount = 6m;
    private const decimal SapStrengthAmount = 1m;
    private bool _triggered;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        AssertMutable();
        _triggered = false;
        return base.AfterRoomEntered(room);
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        AssertMutable();
        if (_triggered || side != CombatSide.Enemy || combatState.RoundNumber != 2)
            return;

        _triggered = true;
        Creature[] aliveEnemies = combatState.Enemies.Where(c => c.IsAlive && !c.IsSecondaryEnemy).ToArray();
        if (aliveEnemies.Length == 0)
            return;

        var choiceContext = new ThrowingPlayerChoiceContext();
        foreach (Creature enemy in aliveEnemies)
        {
            if (!enemy.IsAlive)
                continue;
            await CreatureCmd.Heal(enemy, SapHealAmount);
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, SapStrengthAmount, null, null);
        }
    }
}

public sealed class ThingsBowlbugProgenitorDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        await base.AfterRoomEntered(room);
        if (room is CombatRoom combatRoom)
        {
            Creature[] enemies = combatRoom.Enemies.ToArray();
            if (enemies.Length == 1 && enemies[0].IsAlive)
            {
                await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), enemies[0], 2m, null, null);
            }
        }
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        AssertMutable();
        if (CombatManager.Instance.IsOverOrEnding || wasRemovalPrevented || creature.Side != CombatSide.Enemy || creature.CombatState is not { } combat)
            return;

        Creature[] livingAllies = combat.Enemies.Where(e => e.IsAlive && e != creature).ToArray();
        if (livingAllies.Length == 0)
            return;

        await PowerCmd.Apply<StrengthPower>(choiceContext, livingAllies, 1m, null, null);
    }
}

public sealed class ThingsCaveGodDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromCardWithCardHoverTips<Debris>();

    protected override async Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players)
    {
        AssertMutable();
        foreach (Player player in players)
        {
            await CardPileCmd.AddToCombatAndPreview<Debris>(
                player.Creature, PileType.Draw, 2, player, CardPilePosition.Random);
        }
    }
}

public sealed class ThingsHumanFaceTowerDominion : DominionModel
{
    private Dictionary<ulong, CardType> _lastCardType = new();
    private Dictionary<ulong, int> _consecutiveCount = new();
    private HashSet<ulong> _triggeredPlayersThisTurn = new();

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _lastCardType = new Dictionary<ulong, CardType>(_lastCardType);
        _consecutiveCount = new Dictionary<ulong, int>(_consecutiveCount);
        _triggeredPlayersThisTurn = new HashSet<ulong>(_triggeredPlayersThisTurn);
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        AssertMutable();
        _lastCardType.Clear();
        _consecutiveCount.Clear();
        _triggeredPlayersThisTurn.Clear();
        await base.AfterRoomEntered(room);
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            AssertMutable();
            _lastCardType.Clear();
            _consecutiveCount.Clear();
            _triggeredPlayersThisTurn.Clear();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        AssertMutable();
        if (CombatManager.Instance.IsOverOrEnding)
            return;
        if (cardPlay.Card.Owner is not { } player || player.Creature.CombatState is not { } combat)
            return;

        ulong playerId = player.NetId;
        if (_triggeredPlayersThisTurn.Contains(playerId))
            return;

        CardType cardType = cardPlay.Card.Type;
        int count = _lastCardType.TryGetValue(playerId, out CardType lastType) && lastType == cardType
            ? _consecutiveCount.GetValueOrDefault(playerId) + 1
            : 1;

        if (count >= 3)
        {
            _triggeredPlayersThisTurn.Add(playerId);
            _consecutiveCount[playerId] = 0;
            _lastCardType.Remove(playerId);

            foreach (Creature enemy in combat.Enemies.Where(e => e.IsAlive).ToArray())
            {
                if (enemy.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                {
                    await CreatureCmd.GainBlock(enemy, 4m, ValueProp.Unpowered, null);
                }
            }
            return;
        }

        _lastCardType[playerId] = cardType;
        _consecutiveCount[playerId] = count;
    }
}

public sealed class ThingsAbyssalInkmawDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromPowerWithPowerHoverTips<WeakPower>(1)
            .Concat(HoverTipFactory.FromPowerWithPowerHoverTips<FrailPower>(1))
            .Concat(HoverTipFactory.FromCardWithCardHoverTips<Slimed>());

    protected override async Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players)
    {
        AssertMutable();
        Creature[] alivePlayers = players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
        if (alivePlayers.Length > 0)
        {
            await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), alivePlayers, 1m, null, null);
            await PowerCmd.Apply<FrailPower>(new ThrowingPlayerChoiceContext(), alivePlayers, 1m, null, null);
        }

        foreach (Player player in players)
        {
            await CardPileCmd.AddToCombatAndPreview<Slimed>(
                player.Creature, PileType.Draw, 1, player, CardPilePosition.Random);
        }
    }
}

public sealed class ThingsGravetideSlugDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromCardWithCardHoverTips<Slimed>();

    protected override async Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players)
    {
        AssertMutable();
        foreach (Player player in players)
        {
            await CardPileCmd.AddToCombatAndPreview<Slimed>(
                player.Creature, PileType.Draw, 2, player, CardPilePosition.Random);
        }
    }
}

public sealed class ThingsTheLegacyDominion : DominionModel
{
    private const int FreeCardsPerTurn = 3;
    private Dictionary<ulong, int> _cardsPlayedThisTurn = new();

    public override IEnumerable<IHoverTip> ExtraHoverTips => [];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _cardsPlayedThisTurn = new Dictionary<ulong, int>(_cardsPlayedThisTurn);
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        AssertMutable();
        _cardsPlayedThisTurn.Clear();
        await base.AfterRoomEntered(room);
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            AssertMutable();
            _cardsPlayedThisTurn.Clear();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        AssertMutable();
        if (CombatManager.Instance.IsOverOrEnding)
            return;
        if (cardPlay.Card.Owner is not { } player || player.Creature is not { IsAlive: true } creature || creature.CombatState == null)
            return;

        ulong playerId = player.NetId;
        int played = _cardsPlayedThisTurn.GetValueOrDefault(playerId) + 1;
        _cardsPlayedThisTurn[playerId] = played;

        if (played > FreeCardsPerTurn)
        {
            await CreatureCmd.Damage(choiceContext, creature, 1m, ValueProp.Unpowered, null, null);
        }
    }
}

public sealed class ThingsImaginationBeastDominion : DominionModel
{
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromPowerWithPowerHoverTips<VulnerablePower>(2)
            .Concat(HoverTipFactory.FromCardWithCardHoverTips<Dazed>());

    protected override async Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players)
    {
        AssertMutable();
        Creature[] alivePlayers = players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
        if (alivePlayers.Length > 0)
        {
            await PowerCmd.Apply<VulnerablePower>(new ThrowingPlayerChoiceContext(), alivePlayers, 2m, null, null);
        }

        foreach (Player player in players)
        {
            await CardPileCmd.AddToCombatAndPreview<Dazed>(
                player.Creature, PileType.Draw, 2, player, CardPilePosition.Random);
        }
    }
}

public sealed class ThingsSunAndMoonDominion : DominionModel
{
    public const int EntryArtifactAmount = 1;
    public const int EntryBlockAmount = 8;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromPowerWithPowerHoverTips<ArtifactPower>(EntryArtifactAmount)
            .Append(HoverTipFactory.Static(StaticHoverTip.Block))
            .Concat(HoverTipFactory.FromCardWithCardHoverTips<Burn>());

    protected override async Task AfterEnemiesEnteredCombat(IEnumerable<Creature> creatures)
    {
        AssertMutable();
        Creature[] aliveEnemies = creatures
            .Where(c => c.IsAlive && c.Side == CombatSide.Enemy && !c.IsSecondaryEnemy)
            .ToArray();
        if (aliveEnemies.Length == 0)
            return;

        // Dominions apply in non-boss rooms during Act 3 Dread runs (DreadRunModel clears them on boss room entry).
        // Grants exact 1 Artifact (no +(P-1) co-op inflation) + 8 Move Block (scales naturally in multiplayer via MultiplayerScalingModel).
        var ctx = new ThrowingPlayerChoiceContext();
        foreach (Creature enemy in aliveEnemies)
        {
            if (!enemy.IsAlive)
                continue;
            int beforeArtifact = enemy.GetPowerAmount<ArtifactPower>();
            ArtifactPower? applied = await PowerCmd.Apply<ArtifactPower>(ctx, enemy, EntryArtifactAmount, null, null);
            if (applied != null && applied.Amount != beforeArtifact + EntryArtifactAmount)
            {
                applied.SetAmount(beforeArtifact + EntryArtifactAmount, silent: true);
            }
            if (enemy.IsAlive)
                await CreatureCmd.GainBlock(enemy, EntryBlockAmount, ValueProp.Move, null);
        }
    }

    protected override async Task AfterPlayersEnteredCombat(IReadOnlyList<Player> players)
    {
        AssertMutable();
        foreach (Player player in players)
        {
            await CardPileCmd.AddToCombatAndPreview<Burn>(
                player.Creature, PileType.Draw, 2, player, CardPilePosition.Random);
        }
    }
}

[HarmonyPatch(typeof(EncounterModel), nameof(EncounterModel.GetDominion))]
internal static class ThingsEncounterDominionPatch
{
    [HarmonyPostfix]
    private static void Postfix(EncounterModel __instance, ref DominionModel? __result)
    {
        if (__result != null)
            return;

        __result = __instance switch
        {
            ThingsOriginFogmogBossEncounter => ModelDb.Dominion<ThingsOriginFogmogDominion>(),
            ThingsScaleBeetleBossEncounter => ModelDb.Dominion<ThingsScaleBeetleDominion>(),
            ThingsSnappingJaxtreeBossEncounter => ModelDb.Dominion<ThingsSnappingJaxtreeDominion>(),
            ThingsBowlbugProgenitorBossEncounter => ModelDb.Dominion<ThingsBowlbugProgenitorDominion>(),
            ThingsCaveGodBossEncounter => ModelDb.Dominion<ThingsCaveGodDominion>(),
            ThingsHumanFaceTowerBossEncounter => ModelDb.Dominion<ThingsHumanFaceTowerDominion>(),
            ThingsAbyssalInkmawBossEncounter => ModelDb.Dominion<ThingsAbyssalInkmawDominion>(),
            ThingsGravetideSlugBossEncounter => ModelDb.Dominion<ThingsGravetideSlugDominion>(),
            ThingsTheLegacyBossEncounter => ModelDb.Dominion<ThingsTheLegacyDominion>(),
            ThingsImaginationBeastBossEncounter => ModelDb.Dominion<ThingsImaginationBeastDominion>(),
            ThingsSunAndMoonBossEncounter => ResolveSunAndMoonDominion(),
            _ => null
        };
    }

    private static DominionModel ResolveSunAndMoonDominion()
    {
        // DreadRunModel resolves the Act dominion from (SecondBossEncounter ?? BossEncounter), and
        // ThingsJourney always assigns SunAndMoon to SecondBossEncounter when both bosses are active.
        // Deterministically split 50/50 by run seed so ThingsImaginationBeastDominion is reachable too;
        // outside an active paired ThingsJourney run (e.g., compendium/tests), return SunAndMoon directly.
        RunState? runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState != null &&
            runState.Rng is { } runRng &&
            runState.CurrentActIndex >= 0 &&
            runState.CurrentActIndex < runState.Acts.Count &&
            runState.Acts[runState.CurrentActIndex] is ThingsJourney journey &&
            journey.BossEncounter is ThingsImaginationBeastBossEncounter &&
            journey.SecondBossEncounter is ThingsSunAndMoonBossEncounter)
        {
            return new Rng(runRng.Seed, "things_journey_dread_dominion").NextBool()
                ? ModelDb.Dominion<ThingsImaginationBeastDominion>()
                : ModelDb.Dominion<ThingsSunAndMoonDominion>();
        }

        return ModelDb.Dominion<ThingsSunAndMoonDominion>();
    }
}

/// <summary>
/// Prevents vanilla <see cref="WaterfallGiantDominion"/> from stamping full elite-tier
/// <see cref="ExplosivePower"/> (7) onto spawned <see cref="ThingsSoulRoe"/> fragments
/// (which would total 49-63 unavoidable death-explosion damage in an Act 1 Underdocks elite)
/// or onto mod secondary enemies using custom minion powers (e.g. <see cref="ThingsGravetideMinionPower"/>).
/// The mother <see cref="ThingsSoulRoes"/> still receives full <see cref="ExplosivePower"/> (7) on room entry.
/// </summary>
[HarmonyPatch(typeof(WaterfallGiantDominion), "AfterEnemiesEnteredCombat", [typeof(IEnumerable<Creature>)])]
internal static class ThingsWaterfallGiantDominionSpawnPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ref IEnumerable<Creature> creatures, ref Task __result)
    {
        Creature[] filtered = creatures
            .Where(c => c.IsAlive && !c.IsSecondaryEnemy && c.Monster is not ThingsSoulRoe)
            .ToArray();
        if (filtered.Length == 0)
        {
            __result = Task.CompletedTask;
            return false;
        }

        creatures = filtered;
        return true;
    }
}
#endif
