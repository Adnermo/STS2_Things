using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Monsters;

/// <summary>Two equal HP pools, complementary roles, and native move transitions.</summary>
public abstract class MycorrhizalTwin : ThingsSpineMonster
{
    public abstract bool IsVanguard { get; }
    public bool IsFurious => TryGetCreature()?.GetPower<ThingsMycorrhizalFuryPower>() != null;
    public bool IsRobust => IsFurious || TryGetCreature()?.GetPower<ThingsMycorrhizalBondPower>()?.IsRobust == true;
    public int StrengthGift => IsRobust ? 2 : 1;
    public int ArmorGift => IsRobust ? 3 : 2;
    public int FrailGift => 1;
    public int SwapNourishHeal => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 4, 3);
    public int DeathStrengthGain => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 4, 3);
    public int DeathBlockGain => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 12, 10);
    public int ScaleProtection(int value) => (int)Math.Round(value * (IsRobust ? 1.25m : .75m), MidpointRounding.AwayFromZero);
    public MycorrhizalTwin? Partner => Creature.CombatState?.Enemies.Select(c => c.Monster)
        .OfType<MycorrhizalTwin>().FirstOrDefault(m => m != this && m.IsVanguard != IsVanguard && m.Creature.IsAlive);
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 74, 66);
    public override int MaxInitialHp => MinInitialHp;
    public override float HpBarSizeReduction => 75f;
    protected int Damage(int normal, int hard) => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, hard, normal);
    protected int Guard => ScaleProtection(AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 12, 10));
    protected override string AttackSfx => "event:/sfx/enemy/enemy_attacks/fogmog/fogmog_attack";
    public override string DeathSfx => ModelDb.Monster<Fogmog>().DeathSfx;
    public override DamageSfxType TakeDamageSfxType => DamageSfxType.Plant;
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat([
        ModelDb.Power<ThingsMycorrhizalBondPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsMycorrhizalFuryPower>().ResolvedBigIconPath, Visuals.NMycorrhizalLink.TexturePath]);

    public override async Task BeforeCombatStart()
    {
        await PowerCmd.Apply<ThingsMycorrhizalBondPower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);
    }

    protected override void AddExtraAnimationStates(CreatureAnimator animator, AnimState idle)
    {
        foreach (var (trigger, name) in new[] { ("Double", "double_attack"), ("Guard", "guard"), ("Exchange", "exchange"), ("Enrage", "enrage") })
            animator.AddAnyState(trigger, new AnimState(name) { NextState = idle });
    }

    protected static ConditionalBranchState After(string name, MoveState next, MoveState fury, Func<bool> furious)
    {
        var branch = new ConditionalBranchState(name);
        branch.AddState(fury, furious);
        branch.AddState(next, () => true);
        return branch;
    }

    protected async Task Strike(int amount, int count = 1)
    {
        string animation=count==1?"attack":"double_attack";
        int hit=0;
        await DamageCmd.Attack(amount).WithHitCount(count).FromMonster(this)
            .WithNoAttackerAnim().AfterAttackerAnim(async () =>
            {
                // Native damage waits differ between fast and standard mode.
                // Advance the existing clip to each contact without restarting it.
                if(hit++==0)await BeginPose(count==1?"Attack":"Double",animation,.48f);
                else await FinishPose(animation,.73f,.25f);
            })
            .WithAttackerFx(null, AttackSfx).WithHitFx("vfx/vfx_attack_blunt").Execute(null);
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        await FinishPose(animation,count==1?1.28f:1.52f,0);
    }

    private async Task BeginPose(string trigger,string animation,float contact)
    {
        await CreatureCmd.TriggerAnim(Creature,trigger,0);
        await FinishPose(animation,contact,contact);
    }

    public Task FinishPose(string animation,float moment,float fallback)
        => WaitForSpineMomentAsync(animation, moment, fallback);

    protected IEnumerable<Creature> LivingTwins => CombatState.Enemies
        .Where(c => c.IsAlive && (c == Creature || c.Monster == Partner)).ToArray();

    protected async Task Strengthen(bool solo = false)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        SfxCmd.Play("event:/sfx/enemy/enemy_attacks/fogmog/fogmog_summon");
        foreach (var ally in solo ? new[] { Creature } : LivingTwins)
            if (ally.IsAlive)
                await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), ally, StrengthGift, Creature, null);
    }

    protected async Task Armor(bool solo = false)
    {
        if (!Creature.IsAlive || CombatManager.Instance.IsOverOrEnding) return;
        int plating = solo ? 2 : ArmorGift;
        int rawPlayers = MultiplayerCompat.GetRawPlayerCount(CombatState);
        int effectivePlayers = MultiplayerCompat.GetEffectivePlayerCount(CombatState);
        bool isMultiplayer = CombatState != null && (effectivePlayers > 1 || rawPlayers > 1);
        foreach (var ally in solo ? new[] { Creature } : LivingTwins)
        {
            if (!ally.IsAlive) continue;
            int desired = plating;
            if (isMultiplayer && CombatState != null)
            {
                // Native PlatingPower scales first application by (2P - 1) (7x in 4P, 15x in 8P) and skips
                // multiplayer scaling on stacked ModifyAmount applications. Calibrate every multiplayer
                // application to match the native Act Block factor (P * M, e.g. 4.8x in 4P), honoring
                // MultiplayerCompat effective player count for extended parties (5+ players).
                decimal scaled = ModelDb.Power<RegenPower>()
                    .GetScaledAmountForMultiplayer(CombatState, Creature, plating, ally, null);
                if (effectivePlayers != rawPlayers)
                {
                    scaled = effectivePlayers <= 1
                        ? plating
                        : scaled * effectivePlayers / rawPlayers;
                }
                desired = Math.Max(plating, (int)Math.Floor(scaled));
            }
            int before = ally.GetPowerAmount<PlatingPower>();
            bool hasExisting = ally.GetPower<PlatingPower>() != null;
            int applyArg = hasExisting ? desired : plating;
            PlatingPower? applied = await PowerCmd.Apply<PlatingPower>(
                new ThrowingPlayerChoiceContext(), ally, applyArg, Creature, null);
            if (isMultiplayer && applied != null && applied.Amount != before + desired)
            {
                applied.SetAmount(before + desired, silent: true);
            }
            if (solo && ally.IsAlive) await CreatureCmd.GainBlock(ally, Guard, ValueProp.Move, null);
        }
    }

    protected async Task Shelter(IReadOnlyList<Creature> targets)
    {
        await BeginPose("Guard","guard",.56f);
        foreach (var ally in LivingTwins) await CreatureCmd.GainBlock(ally, Guard, ValueProp.Move, null);
        Creature[] livingPlayers = targets.Where(t => t.IsAlive).ToArray();
        if (livingPlayers.Length > 0)
            await PowerCmd.Apply<FrailPower>(new ThrowingPlayerChoiceContext(), livingPlayers, FrailGift, Creature, null);
        await FinishPose("guard",1.5f,0);
    }
}
