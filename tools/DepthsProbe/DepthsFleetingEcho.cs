using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;

public partial class DepthsProbeNode
{
    private async Task VerifyFleetingEcho(bool render = true)
    {
        await VerifyFleetingEchoIndirectDamage();
        await VerifyFleetingEchoDoom();
        await VerifyFleetingEchoJuggernaut();
        foreach (int count in new[] { 1, 4 })
        foreach (int asc in new[] { 0, 20 })
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), count, asc);
            var echo = b.Monster<ThingsFleetingEcho>();
            var target = echo.Creature;
            Assert(b.Enemies.Length == 1 && b.Encounter.IsWeak, "One Echo in the weak pool.");
            Assert(target.GetPower<ThingsFleetingFadePower>()?.Amount == 5, "Timer is five for the whole party.");
            var source = b.Players[0].Creature;
            foreach (var p in b.Players) { p.Creature.SetMaxHpInternal(10000); p.Creature.SetCurrentHpInternal(10000); }
            for (int i = 0; i < 3; i++)
                await CreatureCmd.Damage(Choice, target, 4, ValueProp.Move, source);
            Assert(source.Block == 12, "Three four-damage hits produce twelve Block.");
            Assert(b.Players.Skip(1).All(p => p.Creature.Block == 0), "Other players receive no duplicated Block.");
            await CreatureCmd.GainBlock(target, 5, ValueProp.Unpowered, null);
            await CreatureCmd.Damage(Choice, target, 8, ValueProp.Move, source);
            Assert(source.Block == 15, "Only three HP lost beyond the five Block are converted.");
            await PowerCmd.Apply<DexterityPower>(Choice, source, 10, source, null);
            await CreatureCmd.Damage(Choice, target, 5, ValueProp.Move, source);
            Assert(source.Block == 20, "Conversion does not add ten Dexterity a second time.");
            await PowerCmd.Remove<DexterityPower>(source);
            if (count > 1)
            {
                var other = b.Players[1].Creature;
                await CreatureCmd.Damage(Choice, target, 7, ValueProp.Move, other);
                Assert(other.Block == 7 && source.Block == 20, "Each player gets their own damage converted.");
            }
            // Native PetOwner is the route used by Osty and other summons.
            var pet = b.State.CreateCreature(ModelDb.Monster<MegaCrit.Sts2.Core.Models.Monsters.Osty>().ToMutable(), CombatSide.Player, null);
            pet.PetOwner = b.Players[0];b.State.AddCreature(pet);
            await CreatureCmd.Damage(Choice, target, 6, ValueProp.Move, pet);
            Assert(source.Block == 26 && pet.Block == 0, "Pet attacks protect their owning player.");
            target.SetCurrentHpInternal(3);
            // Native GainBlock intentionally stops once the final enemy dies.
            // Keep another enemy alive to verify lethal/overkill conversion
            // during an ongoing battle, without bypassing that native rule.
            var sentinel=b.State.CreateCreature(ModelDb.Monster<ThingsCrystalSnail>().ToMutable(),CombatSide.Enemy,"sentinel");
            b.State.AddCreature(sentinel);
            await CreatureCmd.Damage(Choice, target, 100, ValueProp.Move, source);
            Assert(source.Block == 29 && target.IsDead, $"Lethal hit converts three effective HP, excluding overkill. actual Block={source.Block}, HP={target.CurrentHp}, dead={target.IsDead}");
            DeactivateSyntheticCombat();

            b = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), count, asc, "echo-timer-"+count+"-"+asc);
            echo = b.Monster<ThingsFleetingEcho>();target = echo.Creature;
            foreach (var p in b.Players) { p.Creature.SetMaxHpInternal(10000); p.Creature.SetCurrentHpInternal(10000); }
            int[] expected = asc == 0 ? [16,19,22,25,28] : [21,24,27,30,34];
            for (int phase = 0; phase < 5; phase++)
            {
                int hp = b.Players[0].Creature.CurrentHp;
                b.State.CurrentSide = CombatSide.Enemy;
                await echo.PerformMove();
                Assert(hp - b.Players[0].Creature.CurrentHp == expected[phase], $"Expected Echo attack damage: players={count}, asc={asc}, phase={phase}, expected={expected[phase]}, actual={hp-b.Players[0].Creature.CurrentHp}, block={b.Players[0].Creature.Block}");
                if (phase < 4)
                {
                    Assert(target.IsAlive && target.GetPower<ThingsFleetingFadePower>()?.Amount == 4-phase, "Exactly one timer decrement per enemy action.");
                    echo.RollMove(b.Players.Select(p => p.Creature));
                }
            }
            Assert(target.IsDead && !b.State.Enemies.Contains(target), "Final attack resolves before native death removes the Echo.");
            DeactivateSyntheticCombat();
        }
        var loss = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(),1,0,"echo-loss");
        var losingEcho=loss.Monster<ThingsFleetingEcho>();
        loss.Players[0].Creature.SetCurrentHpInternal(1);
        loss.State.CurrentSide=CombatSide.Enemy;
        await losingEcho.PerformMove();
        Assert(loss.Players[0].Creature.IsDead && losingEcho.Creature.IsAlive,
            "Player defeat does not also kill the surviving Echo.");
        Assert(losingEcho.Creature.GetPower<ThingsFleetingFadePower>()?.Amount==5,
            "Already ending combat does not continue the timer or create a second outcome.");
        DeactivateSyntheticCombat();
        GD.Print("PASS Fleeting Echo: 1/4 players, A0/A20, five attacks, owner-only Block, pets, lethal and overkill.");
        if (render) await RenderFleetingEcho();
    }

    private async Task VerifyFleetingEchoIndirectDamage()
    {
        var battle = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), 4, seed: "echo-indirect");
        var echo = battle.Monster<ThingsFleetingEcho>().Creature;
        var lightningOwner = battle.Players[0].Creature;
        var poisonOwner = battle.Players[1].Creature;
        var secondPoisonOwner = battle.Players[2].Creature;
        var bystander = battle.Players[3].Creature;
        var lightning = (LightningOrb)ModelDb.Orb<LightningOrb>().ToMutable();
        lightning.Owner = battle.Players[0];

        int hp = echo.CurrentHp;
        await lightning.Passive(Choice, echo);
        Assert(hp - echo.CurrentHp == 3, "Native Lightning passive inflicted 3 damage.");
        int passiveBlock = lightningOwner.Block;
        hp = echo.CurrentHp;
        await lightning.Evoke(Choice);
        Assert(hp - echo.CurrentHp == 8, "Native Lightning evoke inflicted 8 damage.");
        int evokeBlock = lightningOwner.Block - passiveBlock;

        await PowerCmd.Apply<PoisonPower>(Choice, echo, 5, poisonOwner, null);
        Assert(poisonOwner.Block == 0, "Applying Poison alone does not award Block.");
        await CreatureCmd.GainBlock(echo, 4, ValueProp.Unpowered, null);
        battle.State.CurrentSide = CombatSide.Enemy;
        hp = echo.CurrentHp;
        await Hook.AfterSideTurnStart(battle.State, CombatSide.Enemy, [echo]);
        Assert(hp - echo.CurrentHp == 5 && echo.Block == 4 && echo.GetPowerAmount<PoisonPower>() == 4,
            "Native Poison bypasses Block, deals 5 HP damage, and decays once.");
        Assert(passiveBlock == 3 && evokeBlock == 8 && poisonOwner.Block == 5,
            $"Indirect damage Block mismatch: Lightning passive={passiveBlock}/3, evoke={evokeBlock}/8, Poison={poisonOwner.Block}/5.");
        Assert(lightningOwner.Block == 11 && secondPoisonOwner.Block == 0 && bystander.Block == 0,
            "Only the sources gain Block; Poison does not credit the Lightning owner or the party.");

        // The Block is ready for the enemy attack on the same turn.
        hp = poisonOwner.CurrentHp;
        await CreatureCmd.Damage(Choice, poisonOwner, 5, ValueProp.Move, echo);
        Assert(poisonOwner.CurrentHp == hp && poisonOwner.Block == 0, "Poison Block absorbs an enemy attack.");

        await PowerCmd.Apply<PoisonPower>(Choice, echo, 3, secondPoisonOwner, null);
        await CreatureCmd.Damage(Choice, echo, 2, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(poisonOwner.Block == 0 && secondPoisonOwner.Block == 0 && lightningOwner.Block == 11,
            "An identical but unattributed damage command does not count as Poison.");
        await Hook.AfterSideTurnStart(battle.State, CombatSide.Enemy, [echo]);
        Assert(poisonOwner.Block == 4 && secondPoisonOwner.Block == 3 && bystander.Block == 0,
            "A shared Poison tick credits each applier for their own stacks only.");

        await PowerCmd.Apply<AccelerantPower>(Choice, poisonOwner, 1, poisonOwner, null);
        hp = echo.CurrentHp;
        await echo.GetPower<PoisonPower>()!.Trigger(); // Same native entry used by Outbreak.
        Assert(hp - echo.CurrentHp == 11 && echo.GetPowerAmount<PoisonPower>() == 4,
            "Accelerant still deals the original 6 + 5 damage and consumes two stacks.");
        Assert(poisonOwner.Block == 9 && secondPoisonOwner.Block == 9 && bystander.Block == 0,
            "After oldest-stack decay the two ticks credit 3+2 and 3+3 respectively.");

        await PowerCmd.Remove<PoisonPower>(echo);
        await PowerCmd.Remove<AccelerantPower>(poisonOwner);
        await PowerCmd.Apply<PoisonPower>(Choice, echo, 2, null, null);
        await Hook.AfterSideTurnStart(battle.State, CombatSide.Enemy, [echo]);
        Assert(poisonOwner.Block == 9 && secondPoisonOwner.Block == 9 && bystander.Block == 0,
            "Fresh unattributed Poison does not inherit the old stack owners.");

        await PowerCmd.Apply<ThornsPower>(Choice, bystander, 4, bystander, null);
        // The prior Lightning/Poison test left 4 Block on the Echo. Remove it so
        // the Thorns test checks the actual unblocked retaliation.
        await CreatureCmd.Damage(Choice, echo, 4, ValueProp.Unpowered, lightningOwner);
        hp = bystander.CurrentHp;
        await CreatureCmd.Damage(Choice, bystander, 6, ValueProp.Move, echo);
#if STS2_V114_0 && !STS2_V115_0
        // v0.114.0 precomputes GetDamageResults before BeforeDamageReceived without recomputing,
        // so Thorns' Borrowed Shadow Block (+4) is still granted natively and persists after the triggering 6-damage hit.
        // v0.115.0 recomputes GetDamageResults after BeforeDamageReceived, restoring v0.111.1's block-absorbs-hit ordering.
        Assert(bystander.CurrentHp == hp - 6 && bystander.Block == 4 && lightningOwner.Block == 11,
            "Player Thorns gain Block via Borrowed Shadow under v0.114.0 GetDamageResults ordering.");
#else
        Assert(bystander.CurrentHp == hp - 2 && bystander.Block == 0 && lightningOwner.Block == 11,
            "Player Thorns gain Block before the triggering hit; blocked damage gives no Block.");
#endif

        await PowerCmd.Remove<PoisonPower>(echo);
        await PowerCmd.Apply<PoisonPower>(Choice, echo, 100, secondPoisonOwner, null);
        echo.SetCurrentHpInternal(2);
        var sentinel = battle.State.CreateCreature(ModelDb.Monster<ThingsCrystalSnail>().ToMutable(), CombatSide.Enemy, "sentinel");
        battle.State.AddCreature(sentinel);
        await Hook.AfterSideTurnStart(battle.State, CombatSide.Enemy, [echo]);
        Assert(echo.IsDead && secondPoisonOwner.Block == 11,
            "Lethal Poison in an ongoing battle gives Block for only the remaining 2 HP.");
        DeactivateSyntheticCombat();

        battle = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), seed: "echo-poison-final");
        echo = battle.Monster<ThingsFleetingEcho>().Creature;
        poisonOwner = battle.Players[0].Creature;
        await PowerCmd.Apply<PoisonPower>(Choice, echo, 20, poisonOwner, null);
        echo.SetCurrentHpInternal(2);
        await Hook.AfterSideTurnStart(battle.State, CombatSide.Enemy, [echo]);
        Assert(echo.IsDead && poisonOwner.Block == 0, "Native Block gain still stops when the last enemy dies.");
        DeactivateSyntheticCombat();
        GD.Print("PASS Fleeting Echo indirect damage: Lightning passive/evoke, native Poison ticks, separate appliers, Thorns, overkill.");
    }

    private async Task VerifyFleetingEchoDoom()
    {
        var battle = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), 4, seed: "echo-doom");
        var echo = battle.Monster<ThingsFleetingEcho>().Creature;
        var p1 = battle.Players[0].Creature;
        var p2 = battle.Players[1].Creature;
        var bystander1 = battle.Players[2].Creature;
        var bystander2 = battle.Players[3].Creature;

        await PowerCmd.Apply<DoomPower>(Choice, echo, 13, p1, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 13 && p1.Block == 13 && p2.Block == 0 && bystander1.Block == 0 && bystander2.Block == 0,
            $"First Doom application must grant equal Block only to applier. p1={p1.Block}, p2={p2.Block}, doom={echo.GetPowerAmount<DoomPower>()}");

        await PowerCmd.Apply<DoomPower>(Choice, echo, 7, p2, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 20 && p1.Block == 13 && p2.Block == 7 && bystander1.Block == 0 && bystander2.Block == 0,
            $"Stacking Doom must grant equal Block only to second applier. p1={p1.Block}, p2={p2.Block}, doom={echo.GetPowerAmount<DoomPower>()}");

        await PowerCmd.Apply<DexterityPower>(Choice, p1, 10, p1, null);
        await PowerCmd.Apply<DoomPower>(Choice, echo, 5, p1, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 25 && p1.Block == 18,
            $"Doom Block conversion must ignore Dexterity. p1={p1.Block}");
        await PowerCmd.Remove<DexterityPower>(p1);

        await PowerCmd.Apply<ArtifactPower>(Choice, echo, 1, echo, null);
        int artifactBefore = echo.GetPowerAmount<ArtifactPower>();
        Assert(artifactBefore > 0, "Artifact must be applied to Fleeting Echo before testing Doom negation.");
        await PowerCmd.Apply<DoomPower>(Choice, echo, 12, p2, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 25 && echo.GetPowerAmount<ArtifactPower>() == artifactBefore - 1 && p2.Block == 7,
            $"Doom negated by Artifact must grant no Block. p2={p2.Block}, doom={echo.GetPowerAmount<DoomPower>()}, artifact={echo.GetPowerAmount<ArtifactPower>()}");
        await PowerCmd.Remove<ArtifactPower>(echo);

        var pet = battle.State.CreateCreature(ModelDb.Monster<MegaCrit.Sts2.Core.Models.Monsters.Osty>().ToMutable(), CombatSide.Player, null);
        pet.PetOwner = battle.Players[0];
        battle.State.AddCreature(pet);
        await PowerCmd.Apply<DoomPower>(Choice, echo, 6, pet, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 31 && p1.Block == 24 && pet.Block == 0,
            $"Doom applied by a pet must grant Block to its owning player. p1={p1.Block}, pet={pet.Block}");

        await PowerCmd.Apply<DoomPower>(Choice, echo, 4, null, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 35 && p1.Block == 24 && p2.Block == 7 && bystander1.Block == 0 && bystander2.Block == 0,
            "Unattributed Doom must grant no Block.");

        var doom = echo.GetPower<DoomPower>()!;
        await PowerCmd.ModifyAmount(Choice, doom, -3, p1, null);
        Assert(echo.GetPowerAmount<DoomPower>() == 32 && p1.Block == 24,
            "Reducing Doom stacks must grant no Block.");

        var sentinel = battle.State.CreateCreature(ModelDb.Monster<ThingsCrystalSnail>().ToMutable(), CombatSide.Enemy, "sentinel");
        battle.State.AddCreature(sentinel);
        await PowerCmd.Apply<DoomPower>(Choice, sentinel, 9, bystander1, null);
        Assert(sentinel.GetPowerAmount<DoomPower>() == 9 && bystander1.Block == 0,
            "Doom applied to another enemy must not trigger Fleeting Echo's Borrowed Shadow.");

        DeactivateSyntheticCombat();
        GD.Print("PASS Fleeting Echo Doom: initial/stacking Doom, per-player Block, unpowered (no Dexterity), Artifact negation, pet owner, unattributed/negative/other-enemy isolation.");
    }

    private async Task VerifyFleetingEchoJuggernaut()
    {
        FastModeType savedFastMode = SaveManager.Instance.PrefsSave.FastMode;
        try
        {
            foreach (FastModeType fastMode in new[] { FastModeType.Fast, FastModeType.Normal })
            {
                SaveManager.Instance.PrefsSave.FastMode = fastMode;

                // 1) 4-player co-op (high HP) + JuggernautPower: direct Attack, Defend, and subsequent Attack must all terminate at depth 1.
                var b = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), 4, 0, $"echo-jugg-{fastMode}");
                var echo = b.Monster<ThingsFleetingEcho>().Creature;
                var p0 = b.Players[0].Creature;
                int startHp = echo.CurrentHp;
                Assert(startHp >= 3000, $"4P co-op Fleeting Echo should have scaled multiplayer HP, got {startHp}.");

                await PowerCmd.Apply<JuggernautPower>(Choice, p0, 6m, p0, null);

                // Attack (6) -> Borrowed Shadow gives 6 Block -> Juggernaut hits once (6) -> stops!
                await CreatureCmd.Damage(Choice, echo, 6, ValueProp.Move, p0);
                Assert(echo.IsAlive && startHp - echo.CurrentHp == 12 && p0.Block == 6,
                    $"[{fastMode}] Attack + Juggernaut(6) must not recurse: lostHp={startHp - echo.CurrentHp}/12, block={p0.Block}/6, alive={echo.IsAlive}.");

                // Defend (5) -> Juggernaut hits (6) -> Borrowed Shadow gives 6 Block -> Juggernaut hits once more (6) -> stops!
                int hpBeforeDefend = echo.CurrentHp;
                await CreatureCmd.GainBlock(p0, 5, ValueProp.Move, null);
                Assert(echo.IsAlive && hpBeforeDefend - echo.CurrentHp == 12 && p0.Block == 17,
                    $"[{fastMode}] Defend(5) + Juggernaut(6) must resolve finitely: lostHp={hpBeforeDefend - echo.CurrentHp}/12, block={p0.Block}/17, alive={echo.IsAlive}.");

                // Subsequent independent Attack (4) proves GivingBlockDepth reset cleanly after recursion guard fired.
                int hpBeforeFollowup = echo.CurrentHp;
                await CreatureCmd.Damage(Choice, echo, 4, ValueProp.Move, p0);
                Assert(echo.IsAlive && hpBeforeFollowup - echo.CurrentHp == 10 && p0.Block == 21,
                    $"[{fastMode}] Follow-up Attack(4) after Juggernaut chain must still convert normally: lostHp={hpBeforeFollowup - echo.CurrentHp}/10, block={p0.Block}/21.");
                DeactivateSyntheticCombat();

                // 2) 4P co-op BeaconOfHopePower + 4x JuggernautPower: cross-player Block sharing must remain bounded.
                var coop = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), 4, 0, $"echo-jugg-beacon-{fastMode}");
                var coopEcho = coop.Monster<ThingsFleetingEcho>().Creature;
                int coopStartHp = coopEcho.CurrentHp;
                foreach (var player in coop.Players)
                    await PowerCmd.Apply<JuggernautPower>(Choice, player.Creature, 6m, player.Creature, null);
                await PowerCmd.Apply<BeaconOfHopePower>(Choice, coop.Players[0].Creature, 1m, coop.Players[0].Creature, null);

                await CreatureCmd.GainBlock(coop.Players[0].Creature, 4, ValueProp.Move, null);
                int coopLostHp = coopStartHp - coopEcho.CurrentHp;
                Assert(coopEcho.IsAlive && coopLostHp > 0 && coopLostHp <= 96,
                    $"[{fastMode}] 4P BeaconOfHope + 4x Juggernaut must remain strictly bounded: lostHp={coopLostHp}, alive={coopEcho.IsAlive}.");
                DeactivateSyntheticCombat();

                // 3) DoomPower + JuggernautPower and PoisonPower tick + JuggernautPower must not recurse either.
                var status = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>(), 1, 0, $"echo-jugg-status-{fastMode}");
                var statusEcho = status.Monster<ThingsFleetingEcho>().Creature;
                var sp0 = status.Players[0].Creature;
                await PowerCmd.Apply<JuggernautPower>(Choice, sp0, 6m, sp0, null);

                int hpBeforeDoom = statusEcho.CurrentHp;
                await PowerCmd.Apply<DoomPower>(Choice, statusEcho, 10m, sp0, null);
                Assert(statusEcho.IsAlive && statusEcho.GetPowerAmount<DoomPower>() == 10 &&
                       hpBeforeDoom - statusEcho.CurrentHp == 6 && sp0.Block == 10,
                    $"[{fastMode}] Doom(10) + Juggernaut(6) must not recurse: lostHp={hpBeforeDoom - statusEcho.CurrentHp}/6, block={sp0.Block}/10.");

                await PowerCmd.Apply<PoisonPower>(Choice, statusEcho, 5m, sp0, null);
                status.State.CurrentSide = CombatSide.Enemy;
                int hpBeforePoison = statusEcho.CurrentHp;
                int blockBeforePoison = sp0.Block;
                await Hook.AfterSideTurnStart(status.State, CombatSide.Enemy, [statusEcho]);
                Assert(statusEcho.IsAlive && hpBeforePoison - statusEcho.CurrentHp == 11 && sp0.Block == blockBeforePoison + 5,
                    $"[{fastMode}] Poison(5) + Juggernaut(6) must not recurse: lostHp={hpBeforePoison - statusEcho.CurrentHp}/11, gainedBlock={sp0.Block - blockBeforePoison}/5.");
                DeactivateSyntheticCombat();
            }
        }
        finally
        {
            SaveManager.Instance.PrefsSave.FastMode = savedFastMode;
            DeactivateSyntheticCombat();
        }
        GD.Print("PASS Fleeting Echo Juggernaut: Fast/Normal mode, Attack/Defend/Follow-up, 4P BeaconOfHope + 4x Juggernaut, Doom, and Poison stay finite without recursion.");
    }

    private async Task RenderFleetingEcho()
    {
        Type? atlasType=typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlas=atlasType==null?null:(ResourceFormatLoader)Activator.CreateInstance(atlasType)!;
        if(atlas!=null)ResourceLoader.AddResourceFormatLoader(atlas,true);
        var b = await StrongBattle(ModelDb.Encounter<ThingsFleetingEchoWeak>());
        var entity = b.Monster<ThingsFleetingEcho>().Creature;
        var view = new SubViewport { Size = new Vector2I(900,650), Disable3D = true,
            TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(view);
        var creature = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(creature,entity);
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(creature,entity.Monster!.CreateVisuals());
        creature.Position = new Vector2(450,540);view.AddChild(creature);
        await creature.UpdateIntent([b.Players[0].Creature]);creature.IntentContainer.Modulate=Colors.White;
        await ToSignal(GetTree().CreateTimer(.5),SceneTreeTimer.SignalName.Timeout);
        foreach (var (clip,time) in new[] { ("idle_loop",1f),("attack",.52f),("sweep",.58f),
                     ("grasp",.62f),("pulse",.64f),("scatter",.70f),("hurt",.12f),("die",1.15f) })
        {
            var state = creature.Visuals.SpineBody!.GetAnimationState();
            state.SetAnimation(clip,false,0);
            var entry=state.GetCurrent(0);
            using var scope=(object?)entry as IDisposable;
            if(entry==null)throw new Exception("Missing clip: "+clip);
            entry.SetMixDuration(0);entry.SetTrackTime(time);
            creature.Visuals.SpineBody.BoundObject.Call("update_skeleton",0f);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var im=view.GetTexture().GetImage();
            Assert(im.SavePng(Path.Combine(_output,"echo-"+clip+".png"))==Error.Ok,"Native pose captured: "+clip);
        }
        if(System.Environment.GetEnvironmentVariable("THINGS_ECHO_CAPTURE_ANIMATION")=="1")
        {
            creature.IntentContainer.Visible=false;
            var state=creature.Visuals.SpineBody!.GetAnimationState();
            state.SetTimeScale(0);
            foreach(var (clip,duration) in new[]{("idle_loop",3f),("grasp",1.5f),("scatter",1.65f),("die",1.9f)})
            {
                string folder=Path.Combine(_output,"motion",clip);Directory.CreateDirectory(folder);
                state.SetAnimation(clip,false,0);
                int count=(int)Math.Ceiling(duration*20);
                for(int i=0;i<=count;i++)
                {
                    var entry=state.GetCurrent(0);using var scope=(object?)entry as IDisposable;
                    if(entry==null)throw new Exception("Missing animation capture entry");
                    entry.SetMixDuration(0);entry.SetTrackTime(Math.Min(duration,i/20f));
                    creature.Visuals.SpineBody.BoundObject.Call("update_skeleton",0f);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var frame=view.GetTexture().GetImage();
                    Assert(frame.SavePng(Path.Combine(folder,$"{i:D3}.png"))==Error.Ok,"Native animation frame "+clip+" "+i);
                }
            }
        }
        view.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if(atlas!=null)ResourceLoader.RemoveResourceFormatLoader(atlas);
        DeactivateSyntheticCombat();
    }
}
