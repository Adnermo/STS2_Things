using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Hooks;
using STS2_Things.Platform;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>
/// 失败作#C1001 四体 (Failed Subject #C1001: Tetra) -> 失败作#C1000 六体 (Failed Subject #C1000: Hexa).
/// Act 3 "Journey" (征程) Weak encounter geometric polyhedron construct inspired by STS1 Deca.
///
/// Phase 1 (Tetra, 74 / A8: 80 HP):
///   - Apex Strike (22 / A9: 26 dmg + 3 / A9: 4 Strength)
///   - Facet Guard (10 / A8: 12 Block + 3 / A8: 4 Plating)
///
/// On first defeat:
///   - Collapses in place, clears ALL buffs, debuffs, and remaining Block, and queues Refold.
///   - Next enemy turn extrudes and reforges into Failed Subject #C1000: Hexa (90 / A8: 98 HP).
///
/// Phase 2 (Hexa, 90 / A8: 98 HP):
///   - Hexa Crush (26 / A9: 30 dmg + 3 / A9: 4 Strength + 2 Dazed to Draw Pile)
///   - Hexa Bastion (12 / A8: 14 Block + 3 / A8: 4 Plating + 2 Dazed to Draw Pile)
/// </summary>
public sealed class ThingsTetraConstruct : ThingsSpineMonster
{
    public const string TetraStrikeMoveId = "TETRA_STRIKE_MOVE";
    public const string TetraFortifyMoveId = "TETRA_FORTIFY_MOVE";
    public const string RefoldMoveId = "REFOLD_MOVE";
    public const string HexaStrikeMoveId = "HEXA_STRIKE_MOVE";
    public const string HexaFortifyMoveId = "HEXA_FORTIFY_MOVE";

    public const string KnockoutTrigger = "Knockout";
    public const string RefoldTrigger = "Refold";

    public const int HexaDazedCount = 2;
    public const int InitialArtifact = 2;

    public const float TetraStrikeContact = 0.54f;
    public const float TetraStrikeDuration = 1.35f;
    public const float TetraFortifyRelease = 0.58f;
    public const float TetraFortifyDuration = 1.30f;

    public const float RefoldSnapMoment = 1.12f;
    public const float RefoldDuration = 1.90f;

    public const float HexaStrikeContact = 0.56f;
    public const float HexaStrikeDuration = 1.45f;
    public const float HexaFortifyRelease = 0.62f;
    public const float HexaFortifyDuration = 1.40f;

    private const string TetraAttackSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_single";
    private const string TetraBuffSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_buff";
    private const string HexaAttackSfx = "event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_double";
    private const string HexaBuffSfx = "event:/sfx/enemy/enemy_attacks/magi_knight/magi_knight_cast_shield";
    private const string CollapseSfx = "event:/sfx/enemy/enemy_attacks/cubex_construct/cubex_construct_burrow";
    private const string RefoldSnapSfx = "event:/sfx/enemy/enemy_attacks/workbug_rock/workbug_rock_attack";
    private const string FinalDieSfx = "event:/sfx/enemy/enemy_attacks/the_kin_priest/the_kin_priest_die";

    private bool _isHexaForm;
    private bool _tetraArtifactApplied;
    private MoveState? _refoldState;

    protected override string AssetSlug => "tetra_construct";

    public bool IsHexaForm
    {
        get => _isHexaForm;
        private set
        {
            AssertMutable();
            _isHexaForm = value;
        }
    }

    // Safe read-only expression helper for intentgraph2 live phase filtering (0-HP collapsed awaiting Refold).
    internal bool IgIsReviving =>
        !_isHexaForm && (TryGetCreature()?.GetPower<ThingsTetraRefoldPower>()?.IsReviving == true
            || string.Equals(NextMove?.Id, RefoldMoveId, StringComparison.Ordinal));

    public override LocString Title =>
        IsMutable && _isHexaForm
            ? L10NMonsterLookup("THINGS_TETRA_CONSTRUCT.hexaName")
            : base.Title;

    public int FirstFormHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 80, 74);

    public int SecondFormHp => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 98, 90);

    public override int MinInitialHp => FirstFormHp;

    public override int MaxInitialHp => MinInitialHp;

    public int TetraStrikeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 26, 22);

    public int StrikeStrengthGain => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 4, 3);

    public int TetraFortifyBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 12, 10);

    public int TetraFortifyPlating => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 4, 3);

    public int HexaStrikeDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 30, 26);

    public int HexaFortifyBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 14, 12);

    public int HexaFortifyPlating => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 4, 3);

    private bool HasActiveRefoldPower() =>
        !_isHexaForm && TryGetCreature()?.HasPower<ThingsTetraRefoldPower>() == true;

    protected override string AttackSfx => _isHexaForm ? HexaAttackSfx : TetraAttackSfx;
    protected override string CastSfx => _isHexaForm ? HexaBuffSfx : TetraBuffSfx;
    public override string DeathSfx => IsMutable && HasActiveRefoldPower() ? CollapseSfx : FinalDieSfx;
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Stone;

    public override bool ShouldDisappearFromDoom => _isHexaForm || !HasActiveRefoldPower();

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(
    [
        ModelDb.Power<ThingsTetraRefoldPower>().ResolvedBigIconPath,
        ModelDb.Power<ArtifactPower>().ResolvedBigIconPath,
        ModelDb.Power<StrengthPower>().ResolvedBigIconPath,
        ModelDb.Power<PlatingPower>().ResolvedBigIconPath,
        ModelDb.Card<Dazed>().PortraitPath,
    ]).Distinct();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isHexaForm = false;
        _tetraArtifactApplied = false;
        _refoldState = null;
    }

    public override CreatureAnimator GenerateAnimator(MegaSprite controller)
    {
        var idleTetra = new AnimState("idle_loop", isLooping: true);
        var attackTetra = new AnimState("attack") { NextState = idleTetra };
        var castTetra = new AnimState("cast") { NextState = idleTetra };
        var powerUpTetra = new AnimState("power_up") { NextState = idleTetra };
        var hurtTetra = new AnimState("hurt") { NextState = idleTetra };
        var summon = new AnimState("summon") { NextState = idleTetra };

        var knockedOutLoop = new AnimState("knocked_out_loop", isLooping: true);
        var knockout = new AnimState("knockout") { NextState = knockedOutLoop };

        var idleHexa = new AnimState("idle_loop_hexa", isLooping: true);
        var refold = new AnimState("revive") { NextState = idleHexa };
        var attackHexa = new AnimState("attack_hexa") { NextState = idleHexa };
        var castHexa = new AnimState("cast_hexa") { NextState = idleHexa };
        var hurtHexa = new AnimState("hurt_hexa") { NextState = idleHexa };
        var die = new AnimState("die");

        var animator = new CreatureAnimator(idleTetra, controller);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleTetra, () => !_isHexaForm);
        animator.AddAnyState(CreatureAnimator.idleTrigger, idleHexa, () => _isHexaForm);

        animator.AddAnyState(CreatureAnimator.attackTrigger, attackTetra, () => !_isHexaForm);
        animator.AddAnyState(CreatureAnimator.attackTrigger, attackHexa, () => _isHexaForm);

        animator.AddAnyState(CreatureAnimator.castTrigger, castTetra, () => !_isHexaForm);
        animator.AddAnyState(CreatureAnimator.castTrigger, castHexa, () => _isHexaForm);

        animator.AddAnyState(CreatureAnimator.powerUpTrigger, powerUpTetra, () => !_isHexaForm);
        animator.AddAnyState(CreatureAnimator.powerUpTrigger, castHexa, () => _isHexaForm);

        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtTetra, () => !_isHexaForm);
        animator.AddAnyState(CreatureAnimator.hitTrigger, hurtHexa, () => _isHexaForm);

        animator.AddAnyState("Summon", summon);
        animator.AddAnyState(KnockoutTrigger, knockout);
        // Intentionally use RefoldTrigger instead of CreatureAnimator.reviveTrigger (like vanilla TestSubject)
        // so CreatureCmd.Heal inside RefoldMove re-enables UI/interaction without restarting the folding animation.
        animator.AddAnyState(RefoldTrigger, refold);

        animator.AddAnyState(CreatureAnimator.deathTrigger, knockout, () => HasActiveRefoldPower());
        animator.AddAnyState(CreatureAnimator.deathTrigger, die, () => !HasActiveRefoldPower());
        return animator;
    }

    protected override void OnBeforeAnimPlayedInCompendium(string id)
    {
        if (!IsMutable)
            return;

        if (id is "attack_hexa" or "cast_hexa" or "hurt_hexa" or "idle_loop_hexa" or "die")
            _isHexaForm = true;
        else if (id is "attack" or "cast" or "hurt" or "idle_loop" or "summon" or "knockout")
            _isHexaForm = false;
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await EnsureRefoldPowerAppliedAsync();
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await EnsureRefoldPowerAppliedAsync();
    }

    private async Task EnsureRefoldPowerAppliedAsync()
    {
        if (_isHexaForm || !Creature.IsAlive || CombatManager.Instance.IsEnding)
            return;

        if (!Creature.HasPower<ThingsTetraRefoldPower>())
        {
            await PowerCmd.Apply<ThingsTetraRefoldPower>(
                new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        }

        if (!_tetraArtifactApplied)
        {
            _tetraArtifactApplied = true;
            await PowerCmd.Apply<ArtifactPower>(
                new ThrowingPlayerChoiceContext(), Creature, InitialArtifact, Creature, null);
        }
    }

    internal async Task TriggerCollapsedStateAsync(ThingsTetraRefoldPower refoldPower)
    {
        AssertMutable();
        await ClearAllOtherPowersAndBlockAsync(refoldPower, skipImpaledPower: true);

        if (_refoldState != null)
        {
            SetMoveImmediate(_refoldState, forceTransition: true);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var tetraStrikeMove = new MoveState(
            TetraStrikeMoveId,
            TetraStrikeMove,
            new SingleAttackIntent(TetraStrikeDamage),
            new BuffIntent());

        var tetraFortifyMove = new MoveState(
            TetraFortifyMoveId,
            TetraFortifyMove,
            new DefendIntent(),
            new BuffIntent());

        var hexaStrikeMove = new MoveState(
            HexaStrikeMoveId,
            HexaStrikeMove,
            new SingleAttackIntent(HexaStrikeDamage),
            new BuffIntent(),
            new StatusIntent(HexaDazedCount));

        var hexaFortifyMove = new MoveState(
            HexaFortifyMoveId,
            HexaFortifyMove,
            new DefendIntent(),
            new BuffIntent(),
            new StatusIntent(HexaDazedCount));

        _refoldState = new MoveState(
            RefoldMoveId,
            RefoldMove,
            new HealIntent(),
            new BuffIntent())
        {
            MustPerformOnceBeforeTransitioning = true,
            FollowUpState = hexaStrikeMove,
        };

        tetraStrikeMove.FollowUpState = tetraFortifyMove;
        tetraFortifyMove.FollowUpState = tetraStrikeMove;

        hexaStrikeMove.FollowUpState = hexaFortifyMove;
        hexaFortifyMove.FollowUpState = hexaStrikeMove;

        return new MonsterMoveStateMachine(
            [tetraStrikeMove, tetraFortifyMove, _refoldState, hexaStrikeMove, hexaFortifyMove],
            tetraStrikeMove);
    }

    private async Task TetraStrikeMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(TetraStrikeDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack", TetraStrikeContact))
            .WithAttackerFx(null, TetraAttackSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(), Creature, StrikeStrengthGain, Creature, null);
        }

        await FinishMotion("attack", TetraStrikeDuration);
    }

    private async Task TetraFortifyMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(TetraBuffSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast", TetraFortifyRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, TetraFortifyBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await ApplyCalibratedPlatingAsync(TetraFortifyPlating);
        }

        await FinishMotion("cast", TetraFortifyDuration);
    }

    private async Task RefoldMove(IReadOnlyList<Creature> targets)
    {
        ThingsTetraRefoldPower? refoldPower = Creature.GetPower<ThingsTetraRefoldPower>();
        if (refoldPower == null)
        {
            // If an external mod stripped Geometric Refold while collapsed, do not revive into Hexa.
            if (Creature.IsDead && CombatState is { } deadCombatState && deadCombatState.ContainsCreature(Creature))
            {
                await CreatureCmd.TriggerAnim(Creature, CreatureAnimator.deathTrigger, 0f);
                CombatManager.Instance.RemoveCreature(Creature);
                if (deadCombatState.ContainsCreature(Creature))
                    deadCombatState.RemoveCreature(Creature);
            }
            return;
        }
        await ClearAllOtherPowersAndBlockAsync(refoldPower);

        SfxCmd.Play(CollapseSfx);
        await BeginMotion(RefoldTrigger, "revive", RefoldSnapMoment);

        SfxCmd.Play(RefoldSnapSfx);
        refoldPower?.Flash();

        IsHexaForm = true;

        if (CombatState is { } combatState && !CombatManager.Instance.IsOverOrEnding)
        {
            decimal scaledHexaHp = Creature.ScaleHpForMultiplayer(
                SecondFormHp,
                combatState.Encounter,
                MultiplayerCompat.GetEffectivePlayerCount(combatState),
                combatState.RunState.CurrentActIndex);
            decimal mult = MonsterStatScalingHooks.GetCombatStatMultiplier(combatState);
            if (mult != 1m)
            {
                scaledHexaHp = Math.Max(1, (int)Math.Round(scaledHexaHp * mult, MidpointRounding.AwayFromZero));
            }
            await CreatureCmd.SetMaxHp(Creature, scaledHexaHp);
            FurCoat? activeFurCoat = FindActiveFurCoat(combatState);
            if (activeFurCoat != null)
            {
                activeFurCoat.Flash();
                VfxCmd.PlayOnCreatureCenter(Creature, "vfx/vfx_bite");
                await CreatureCmd.Heal(Creature, 1m);
                if (Creature.CurrentHp != 1)
                {
                    await CreatureCmd.SetCurrentHp(Creature, 1m);
                }
            }
            else
            {
                await CreatureCmd.Heal(Creature, scaledHexaHp);
            }
        }

        // CompleteRevive must run AFTER SetMaxHp/Heal so ShouldStopCombatFromEnding stays true while HP is still 0.
        refoldPower?.CompleteRevive();

        if (refoldPower != null && Creature.Powers.Contains(refoldPower))
        {
            await PowerCmd.Remove(refoldPower);
        }

        // Belt-and-suspenders: guarantee zero lingering buffs/debuffs remain before Hexa gains its fresh Artifact.
        await ClearAllOtherPowersAndBlockAsync(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ArtifactPower>(
                new ThrowingPlayerChoiceContext(), Creature, InitialArtifact, Creature, null);
        }

        await FinishMotion("revive", RefoldDuration);
    }

    private static FurCoat? FindActiveFurCoat(ICombatState combatState)
    {
        var runState = combatState.RunState;
        var historyEntry = runState.CurrentMapPointHistoryEntry;
        MapPoint? currentMapPoint = runState.CurrentMapPoint;

        foreach (Player player in combatState.Players)
        {
            FurCoat? furCoat = player.GetRelic<FurCoat>();
            if (furCoat == null)
                continue;

            if (historyEntry != null && historyEntry.GetEntry(player.NetId).IsAffectedByFurCoat)
                return furCoat;

            if (currentMapPoint != null &&
                furCoat.GetMarkedCoords() is { } markedCoords &&
                markedCoords.Contains(currentMapPoint.coord))
            {
                return furCoat;
            }
        }

        return null;
    }

    private async Task HexaStrikeMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(HexaStrikeDamage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .AfterAttackerAnim(() => BeginMotion(CreatureAnimator.attackTrigger, "attack_hexa", HexaStrikeContact))
            .WithAttackerFx(null, HexaAttackSfx)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(null);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(), Creature, StrikeStrengthGain, Creature, null);
        }

        await FinishMotion("attack_hexa", HexaStrikeDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddDazedToLivingPlayersDrawPileAsync(targets, HexaDazedCount);
        }
    }

    private async Task HexaFortifyMove(IReadOnlyList<Creature> targets)
    {
        SfxCmd.Play(HexaBuffSfx);
        await BeginMotion(CreatureAnimator.castTrigger, "cast_hexa", HexaFortifyRelease);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Creature, HexaFortifyBlock, ValueProp.Move, null);
        }

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await ApplyCalibratedPlatingAsync(HexaFortifyPlating);
        }

        await FinishMotion("cast_hexa", HexaFortifyDuration);

        if (Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await AddDazedToLivingPlayersDrawPileAsync(targets, HexaDazedCount);
        }
    }

    private async Task ApplyCalibratedPlatingAsync(int basePlating)
    {
        if (basePlating <= 0 || !Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int rawPlayers = MultiplayerCompat.GetRawPlayerCount(CombatState);
        int effectivePlayers = MultiplayerCompat.GetEffectivePlayerCount(CombatState);
        bool isMultiplayer = CombatState != null && (effectivePlayers > 1 || rawPlayers > 1);
        int desired = basePlating;
        if (isMultiplayer && CombatState != null)
        {
            // Native PlatingPower scales first application by (2P - 1) (7x in 4P, 15x in 8P) and skips
            // multiplayer scaling on stacked ModifyAmount applications. Calibrate every multiplayer
            // application to the native Act Block factor (P * M, 4.8x in 4P Act 3), honoring
            // MultiplayerCompat effective player count for extended parties (5+ players).
            decimal scaled = ModelDb.Power<RegenPower>()
                .GetScaledAmountForMultiplayer(CombatState, Creature, basePlating, Creature, null);
            if (effectivePlayers != rawPlayers)
            {
                scaled = effectivePlayers <= 1
                    ? basePlating
                    : scaled * effectivePlayers / rawPlayers;
            }
            desired = Math.Max(basePlating, (int)Math.Floor(scaled));
        }

        int before = Creature.GetPowerAmount<PlatingPower>();
        bool hasExisting = Creature.GetPower<PlatingPower>() != null;
        int applyArg = hasExisting ? desired : basePlating;
        PlatingPower? applied = await PowerCmd.Apply<PlatingPower>(
            new ThrowingPlayerChoiceContext(), Creature, applyArg, Creature, null);
        if (isMultiplayer && applied != null && applied.Amount != before + desired)
        {
            applied.SetAmount(before + desired, silent: true);
        }
    }

    private async Task ClearAllOtherPowersAndBlockAsync(ThingsTetraRefoldPower? keepPower, bool skipImpaledPower = false)
    {
        if (Creature.Block > 0)
        {
            if (Creature.IsAlive)
            {
                await Sts2VersionSeam.LoseBlock(
                    new ThrowingPlayerChoiceContext(), Creature, Creature.Block, Creature);
            }
            if (Creature.Block > 0)
            {
                // CreatureCmd.LoseBlock skips dead creatures; clear remaining Block directly on collapse.
                Creature.LoseBlockInternal(Creature.Block);
            }
        }

        if (skipImpaledPower)
        {
            // During AfterDeath, leave ImpaledPower for its own AfterDeath listener (live Fool applier)
            // or RemoveAllPowersAfterDeath (dead Fool applier) so PowerRemoved never fires twice.
            // Release dead-applier arrow slots silently so impaled arrow VFX do not linger into Hexa form.
            Sts2VersionSeam.ReleaseDeadApplierImpaledArrows(Creature);
        }
        else
        {
            await Sts2VersionSeam.DislodgeAndCleanupImpaledArrowsAsync(Creature, removeStragglerPowers: false);
        }

        // Refund paired TemporaryStrengthPower before removal so Strength isn't left skewed,
        // and zero DoomPower stacks before removal so queued end-of-turn checks stay inert.
        foreach (TemporaryStrengthPower temporary in Creature.Powers
                     .OfType<TemporaryStrengthPower>()
                     .ToList())
        {
            temporary.SetAmount(0, silent: true);
            if (Creature.Powers.Contains(temporary))
            {
                await PowerCmd.Remove(temporary);
            }
        }

        foreach (PowerModel power in Creature.Powers.ToList())
        {
            if (keepPower != null && ReferenceEquals(power, keepPower))
                continue;
            if (skipImpaledPower && Sts2VersionSeam.IsImpaledPower(power))
                continue;
            if (!Creature.Powers.Contains(power))
                continue;
            if (power is DoomPower)
                power.SetAmount(0, silent: true);

            await PowerCmd.Remove(power);
        }
    }

    private List<Creature> GetLivingPlayerCreatures(IReadOnlyList<Creature> targets)
    {
        var seenNetIds = new HashSet<ulong>();
        var living = new List<Creature>();

        foreach (Creature target in targets)
        {
            if (target.IsAlive && target.Player is { } player && seenNetIds.Add(player.NetId))
            {
                living.Add(player.Creature);
            }
        }

        if (CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.IsAlive && seenNetIds.Add(player.NetId))
                {
                    living.Add(player.Creature);
                }
            }
        }

        return living;
    }

    private async Task AddDazedToLivingPlayersDrawPileAsync(IReadOnlyList<Creature> targets, int count)
    {
        List<Creature> livingPlayers = GetLivingPlayerCreatures(targets);
        if (livingPlayers.Count == 0)
            return;

        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            livingPlayers, PileType.Draw, count, null, CardPilePosition.Random);
    }

    private Task WaitForPose(string animation, float moment, float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    private async Task BeginMotion(string trigger, string animation, float contact)
    {
        await CreatureCmd.TriggerAnim(Creature, trigger, 0f);
        await WaitForPose(animation, contact, contact);
    }

    private async Task FinishMotion(string animation, float fallbackEnd)
    {
        var sprite = (Sts2VersionSeam.GetCreatureNode(Creature) ?? Creature.GetCreatureNode())?.Visuals?.SpineBody;
        float end = fallbackEnd;
        if (sprite != null && GodotObject.IsInstanceValid(sprite.BoundObject))
        {
            using (TrackEntryScope(sprite.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
            {
                if (track == null || track.GetAnimationName() != animation)
                    return;
                end = track.GetAnimationEnd();
            }
        }

        await WaitForPose(animation, end, 0f);
    }
}
