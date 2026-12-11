using System.Reflection;
using System.Runtime.Loader;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Monsters;

public partial class SanguineLeechProbeNode : Node
{
    private static readonly ThrowingPlayerChoiceContext Choice = new();
    private static int _checks;
    private string _root = null!;
    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        _ = RunProbe();
    }
    private async Task RunProbe()
    {
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();
            ProjectSettings.LoadResourcePack("D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck");
#if STS2_V111_1
            const string defaultTarget = "v111.1";
#else
            const string defaultTarget = "v113.1";
#endif
            string pack = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")
                ?? new[]
                {
                    Path.Combine(_root, $"build/{defaultTarget}/STS2_Things.pck"),
                    Path.Combine(_root, "build/v113.1/STS2_Things.pck"),
                    Path.Combine(_root, "build/v111.1/STS2_Things.pck"),
                    Path.Combine(_root, "build/unified/STS2_Things.pck"),
                }.FirstOrDefault(File.Exists)
                ?? Path.Combine(_root, $"build/{defaultTarget}/STS2_Things.pck");
            if (File.Exists(pack)) ProjectSettings.LoadResourcePack(pack);
            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "eng";
            LocManager.Initialize();
            InitializeModelDb();
            VerifyPools();
            await VerifyOpeningHand();
            await VerifyParasite();
            await VerifyMoves();
            await VerifyHandOverflow();
            await VerifyOwnerBoundReinfestation();
            await VerifyBranchPredicatePurity();
            await VerifyPhasePreservingNoTripleBite();
            if (OS.GetCmdlineUserArgs().Contains("--visual")) await RenderProbe();
            DeactivateSyntheticCombat();
            GD.Print($"Sanguine Leech probe: PASS ({_checks} assertions)");
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }

    private static Fixture Scenario(bool weak = false, int players = 1, int ascension = 0)
    {
        DeactivateSyntheticCombat();
        var party = Enumerable.Range(1,players).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
        var run = ProbeRuntimeApi.CreateForNewRun(party, ActModel.GetDefaultList().Select(a=>a.ToMutable()).ToList(),[],GameMode.Standard,ascension,"leech-native-probe");
        run.CurrentActIndex = 1;
        typeof(RunManager).GetProperty("State",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(RunManager.Instance,run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance,ProbeRuntimeApi.Ascension(ascension));
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance,new NetSingleplayerGameService());
        EncounterModel encounter = (weak ? ModelDb.Encounter<ThingsSanguineLeechWeak>() as EncounterModel : ModelDb.Encounter<ThingsSanguineLeechEncounter>()).ToMutable();
        run.AppendToMapPointHistory(MapPointType.Monster,RoomType.Monster,encounter.Id);
        var room = new CombatRoom(encounter,run);run.PushRoom(room);
        foreach (var p in party) {p.ResetCombatState();room.CombatState.AddPlayer(p);p.PopulateCombatState(run.Rng.Shuffle,room.CombatState);}
        encounter.GenerateMonstersWithSlots(run);
        foreach (var (monster,slot) in encounter.MonstersWithSlots)
        {
            var entity=room.CombatState.CreateCreature(monster,CombatSide.Enemy,slot);
            room.CombatState.AddCreature(entity);monster.SetUpForCombat();
        }
        room.CombatState.CurrentSide=CombatSide.Player;
        ActivateSyntheticCombat(room.CombatState);
        return new(run,room,party,encounter);
    }

    private static void VerifyPools()
    {
        var depths=ModelDb.Act<ThingsDepths>();
        Assert(depths.AllWeakEncounters.Any(e=>e is ThingsSanguineLeechWeak),"Leech pair in Depths weak pool.");
        Assert(depths.AllRegularEncounters.Any(e=>e is ThingsSanguineLeechEncounter),"Leech trio in Depths regular pool.");
        Assert(depths.AllWeakEncounters.Any(e=>e is ThingsLanternFishWeak) && depths.AllRegularEncounters.Any(e=>e is ThingsLanternFishEncounter),"Existing fish encounters retained.");
        foreach(bool weak in new[]{true,false})
        {
            var s=Scenario(weak);int expected=weak?2:3;
            Assert(s.Leeches.Length==expected && s.Encounter.IsWeak==weak,"Correct encounter size/classification.");
            Assert(s.Encounter.Slots.Count==expected && s.Leeches.All(l=>l.Creature.SlotName!=null),"Every leech has a slot.");
            string[] cycle=["SIP_MOVE","INFEST_MOVE","SIP_AGAIN_MOVE","CURL_MOVE"];
            foreach (var l in s.Leeches)
            {
                Assert(l.MinInitialHp==34 && l.MaxInitialHp==38,"A0 HP range (34..38).");
                for(int turn=0;turn<8;turn++)
                {
                    var move=l.MoveStateMachine!.RollMove([s.Player.Creature],l.Creature,s.Run.Rng.MonsterAi);
                    Assert(move.Id==cycle[(l.OpeningPhase+turn)%4],"Deterministic staggered cycle.");
                    l.MoveStateMachine.OnMovePerformed(move);
                }
            }
        }
        var high=Scenario(ascension:20);
        Assert(high.Leeches.All(l=>l.MinInitialHp==38 && l.MaxInitialHp==42),"Tough-enemy HP range (38..42).");
        GD.Print("PASS pools, counts, HP and staggered move state machines.");
    }

    private static async Task VerifyOpeningHand()
    {
        foreach (bool weak in new[]{true,false})
        foreach (int players in new[]{1,2,3,4})
        {
            var s=Scenario(weak,players:players);
            int deck=s.Player.Deck.Cards.Count;
            await Hook.BeforeCombatStart(s.Run,s.Room.CombatState);
            foreach(var p in s.Players)
            {
                Assert(p.PlayerCombatState!.Hand.Cards.Count==0,"Pre-combat hooks do not silently populate the hand before native UI setup.");
                await SetupPlayerTurn(p);
                var openingParasites=p.PlayerCombatState.Hand.Cards.OfType<ThingsLeechParasite>().ToArray();
                Assert(openingParasites.Length==s.Leeches.Length,"Native turn setup gives each player one opening parasite per leech.");
                Assert(openingParasites.Select(c=>c.OwnerLeech).SequenceEqual(s.Leeches.Select(l=>l.Creature)),"Opening parasites bind 1-to-1 to their respective owner leeches.");
                Assert(p.PlayerCombatState.Hand.Cards.Count==5+s.Leeches.Length,"Five normal opening cards are drawn in addition to the parasites.");
                Assert(p.PlayerCombatState.Energy==3,"Opening generation preserves native energy reset.");
                Assert(!p.PlayerCombatState.DrawPile.Cards.OfType<ThingsLeechParasite>().Any(),"Opening parasites never enter the draw pile.");
                Assert(p.Deck.Cards.Count==deck && !p.Deck.Cards.OfType<ThingsLeechParasite>().Any(),"Permanent deck unchanged.");
                await Hook.BeforeHandDraw(s.Room.CombatState,p,Choice);
                Assert(p.PlayerCombatState.Hand.Cards.OfType<ThingsLeechParasite>().Count()==s.Leeches.Length,"Repeating the first-turn hook does not duplicate parasites.");
            }
        }
        // A fresh mutable encounter reuses the same player IDs but owns its own
        // opening-delivery state, including after previous fixtures generated cards.
        var full=Scenario();
        await Hook.BeforeCombatStart(full.Run,full.Room.CombatState);
        for(int i=0;i<CardPile.MaxCardsInHand;i++)
            await CardPileCmd.AddGeneratedCardToCombat(full.Room.CombatState.CreateCard<StrikeIronclad>(full.Player),PileType.Hand,full.Player);
        await Hook.BeforeHandDraw(full.Room.CombatState,full.Player,Choice);
        Assert(full.Player.PlayerCombatState!.Hand.Cards.Count==CardPile.MaxCardsInHand,"Opening generation observes the native hand limit.");
        Assert(full.Player.PlayerCombatState.DiscardPile.Cards.OfType<ThingsLeechParasite>().Count()==full.Leeches.Length,"Opening overflow goes to discard through the native generation command.");
        Assert(full.Player.PlayerCombatState.DiscardPile.Cards.OfType<ThingsLeechParasite>().Select(c=>c.OwnerLeech).SequenceEqual(full.Leeches.Select(l=>l.Creature)),"Overflowed opening parasites retain owner-leech binding.");
        await Hook.BeforeHandDraw(full.Room.CombatState,full.Player,Choice);
        Assert(full.Player.PlayerCombatState.DiscardPile.Cards.OfType<ThingsLeechParasite>().Count()==full.Leeches.Length,"Overflow is delivered only once per leech and player.");
        GD.Print("PASS native opening turn setup, 1-4 player ownership, full normal draw, energy, fresh encounters, duplicate hooks and full-hand overflow.");
    }

    private static async Task SetupPlayerTurn(Player player)
    {
        var method=typeof(CombatManager).GetMethod("SetupPlayerTurn",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var ctx=new HookPlayerChoiceContext(player,player.NetId,GameActionType.Combat);
        object?[] args=method.GetParameters().Length==3
            ? [typeof(CombatManager).GetField("_turnState",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(CombatManager.Instance),player,ctx]
            : [player,ctx];
        await (Task)method.Invoke(CombatManager.Instance,args)!;
    }

    private static ThingsLeechParasite Parasite(Fixture s,Player? player=null,PileType pile=PileType.Hand)
    {
        player??=s.Player;
        var card=s.Room.CombatState.CreateCard<ThingsLeechParasite>(player);
        pile.GetPile(player).AddInternal(card,silent:true);
        return card;
    }
    private static async Task EndHand(Fixture s,Player? player=null)
    {
        player??=s.Player;
        var method=typeof(CombatManager).GetMethod("DoTurnEnd",BindingFlags.Instance|BindingFlags.NonPublic)!;
        object?[] args=method.GetParameters().Length==3
            ? [typeof(CombatManager).GetField("_turnState",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(CombatManager.Instance),player,Choice]
            : [player,Choice];
        await (Task)method.Invoke(CombatManager.Instance,args)!;
    }
    private static async Task VerifyParasite()
    {
        var canonicalClone=(ThingsLeechParasite)ModelDb.Card<ThingsLeechParasite>().ToMutable();
        Assert(canonicalClone.OwnerLeech==null && !canonicalClone.SuppressReinfestOnExhaust,"Canonical ToMutable starts unbound with suppression cleared.");
        foreach(int players in new[]{1,2,4})
        {
            var s=Scenario(players:players);var card=Parasite(s);
            card.BindOwnerLeech(s.Leeches[0].Creature);
            card.SuppressReinfestOnExhaust=true;
            var combatClone=(ThingsLeechParasite)card.CreateClone();
            Assert(combatClone.OwnerLeech==s.Leeches[0].Creature && !combatClone.SuppressReinfestOnExhaust,"Combat cloning preserves OwnerLeech and resets SuppressReinfestOnExhaust.");
            card.SuppressReinfestOnExhaust=false;
            Assert(card.Type==CardType.Status && card.EnergyCost.Canonical==1 && card.MaxUpgradeLevel==0,"Status cost/upgrade rules.");
            Assert(!card.Keywords.Contains(CardKeyword.Innate) && card.Keywords.Contains(CardKeyword.Exhaust),"Parasite has Exhaust and no Innate keyword.");
            await EndHand(s);
            Assert(s.Leeches.All(l=>l.Creature.GetPower<RegenPower>()?.Amount==2 && l.Creature.GetPower<StrengthPower>()==null),
                $"Exactly two native Regen and zero global Strength with {players} players: "+string.Join(",",s.Leeches.Select(l=>$"{l.Creature.GetPower<RegenPower>()?.Amount}/{l.Creature.GetPower<StrengthPower>()?.Amount}")));
            Assert(s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()?.Amount==2,
                $"Holding player receives 2 Blood Taint with {players} players.");
            if (players > 1)
                Assert(s.Players.Skip(1).All(p=>p.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()==null),
                    $"Other teammates who did not hold Parasitism take 0 Blood Taint with {players} players.");
            Assert(s.Player.PlayerCombatState!.DiscardPile.Cards.Contains(card),"Native end-turn moves status through Play into Discard, without exhausting.");
            Parasite(s);Parasite(s);await EndHand(s);
            Assert(s.Leeches.All(l=>l.Creature.GetPower<RegenPower>()?.Amount==6 && l.Creature.GetPower<StrengthPower>()==null) &&
                   s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()?.Amount==6,
                "Two simultaneous retained statuses stack Regen and holder-only Blood Taint independently.");
            Parasite(s,pile:PileType.Draw);await EndHand(s);
            Assert(s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()?.Amount==6,"Off-hand statuses never feed.");
            // Verify Blood Taint amplifies Sanguine Leech Sip damage ONLY on the tainted player (exact 1P equivalence)!
            if (players > 1)
            {
                int p0HpBefore = s.Players[0].Creature.CurrentHp;
                int p1HpBefore = s.Players[1].Creature.CurrentHp;
                await ((MoveState)s.Leeches[0].MoveStateMachine!.States["SIP_MOVE"]).PerformMove(s.Players.Select(p=>p.Creature));
                Assert(p0HpBefore - s.Players[0].Creature.CurrentHp == 10 + 6 &&
                       p1HpBefore - s.Players[1].Creature.CurrentHp == 10,
                    $"Blood Taint (+6) must amplify Sip ONLY on tainted holder (p0 loss={p0HpBefore-s.Players[0].Creature.CurrentHp}, p1 loss={p1HpBefore-s.Players[1].Creature.CurrentHp}).");
            }
        }
        {
            var s=Scenario();var card=Parasite(s);var pc=s.Player.PlayerCombatState!;
            pc.Energy=3;
            await card.SpendResources();
            Assert(pc.Energy==2,"Removing a parasite costs one energy.");
            await CardCmd.AutoPlay(Choice,card,null,skipCardPileVisuals:true);
            Assert(pc.ExhaustPile.Cards.Contains(card) && !pc.Hand.Cards.Contains(card),"Native play exhausts the status.");
            await EndHand(s);
            Assert(s.Leeches.All(l=>l.Creature.GetPower<RegenPower>()==null && l.Creature.GetPower<StrengthPower>()==null) &&
                   s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()==null,"Played parasite does not feed.");
            var discard=Parasite(s);await CardCmd.Discard(Choice,discard);
            await EndHand(s);
            Assert(s.Leeches.All(l=>l.Creature.GetPower<RegenPower>()==null && l.Creature.GetPower<StrengthPower>()==null) &&
                   s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()==null,"Discarding before turn end prevents feeding.");
        }
        {
            var s=Scenario();var card=Parasite(s);var state=s.Room.CombatState;
            var other=state.CreateCreature(ModelDb.Monster<LeafSlimeS>().ToMutable(),CombatSide.Enemy,null);
            state.AddCreature(other);other.Monster!.SetUpForCombat();
            await CreatureCmd.Kill(s.Leeches[0].Creature);
            await EndHand(s);
            Assert(s.Leeches[0].Creature.GetPower<RegenPower>()==null,"Dead leech not resurrected/fed.");
            Assert(other.GetPower<RegenPower>()==null && other.GetPower<StrengthPower>()==null,"Unrelated enemies do not receive buffs.");
            Assert(s.Leeches.Skip(1).All(l=>l.Creature.GetPower<RegenPower>()?.Amount==2) &&
                   s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()?.Amount==2,
                "Other living leeches gain Regen and holder gains Blood Taint.");
            var living=s.Leeches[1].Creature;
            living.SetCurrentHpInternal(living.MaxHp-10);
            state.CurrentSide=CombatSide.Enemy;
            foreach(var names in new[]{new[]{"BeforeSideTurnEnd","BeforeTurnEnd"},new[]{"AfterSideTurnEnd","AfterTurnEnd"}})
            {
                var hook=names.Select(name=>typeof(Hook).GetMethod(name,BindingFlags.Public|BindingFlags.Static)).First(m=>m!=null)!;
                object?[] hookArgs=hook.GetParameters().Length==4?[state,CombatSide.Enemy,new[]{living},null]:[state,CombatSide.Enemy,new[]{living}];
                await (Task)hook.Invoke(null,hookArgs)!;
            }
            Assert(living.CurrentHp==living.MaxHp-8 && living.GetPower<RegenPower>()?.Amount==1,"Native Regen heals and decrements at enemy turn end.");
            // Killing a non-final leech keeps Blood Taint; killing the last living leech clears it even while other enemies remain.
            await CreatureCmd.Kill(living);
            Assert(s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()?.Amount==2,
                "Blood Taint persists while at least one Sanguine Leech remains alive.");
            foreach (var remaining in s.Leeches.Skip(2))
                await CreatureCmd.Kill(remaining.Creature);
            Assert(s.Player.Creature.GetPower<STS2_Things.Powers.ThingsLeechTaintPower>()==null,
                "Defeating the last Sanguine Leech clears Blood Taint from players.");
        }
        GD.Print("PASS fixed buff amounts, living-leech filter, play/discard counterplay and native Regeneration.");
    }

    private static async Task VerifyMoves()
    {
        foreach(int ascension in new[]{0,20})
        {
            var s=Scenario(ascension:ascension);var l=s.Leeches[0];var enemy=l.Creature;
            enemy.SetCurrentHpInternal(enemy.MaxHp-15);int playerHp=s.Player.Creature.CurrentHp;
            await ((MoveState)l.MoveStateMachine!.States["SIP_MOVE"]).PerformMove([s.Player.Creature]);
            int damage=ascension==0?10:12;
            Assert(s.Player.Creature.CurrentHp==playerHp-damage,"Native siphon damage and ascension (10 A0 / 12 A9+).");
            Assert(enemy.CurrentHp==enemy.MaxHp-15+damage,"Siphon heals actual life damage.");
            await CreatureCmd.GainBlock(s.Player.Creature,50,ValueProp.Unpowered,null);
            int hp=enemy.CurrentHp;playerHp=s.Player.Creature.CurrentHp;
            await ((MoveState)l.MoveStateMachine.States["SIP_MOVE"]).PerformMove([s.Player.Creature]);
            Assert(enemy.CurrentHp==hp && s.Player.Creature.CurrentHp==playerHp,"Full block prevents both damage and lifesteal.");
            await ((MoveState)l.MoveStateMachine.States["CURL_MOVE"]).PerformMove([s.Player.Creature]);
            Assert(enemy.Block==(ascension==0?6:8),"Curl grants 6 (A0) / 8 (A8+) block.");
            int parasites=s.Player.PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>().Count();
            await ((MoveState)l.MoveStateMachine.States["INFEST_MOVE"]).PerformMove([s.Player.Creature]);
            var handParasites=s.Player.PlayerCombatState.Hand.Cards.OfType<ThingsLeechParasite>().ToArray();
            Assert(handParasites.Length==parasites+1,"Infest generates one temporary status directly in hand.");
            Assert(handParasites[^1].OwnerLeech==enemy,"Infest binds the generated parasite to the casting leech.");
        }
        GD.Print("PASS native moves, ascension, healing and full-block prevention.");
    }

    private static async Task VerifyHandOverflow()
    {
        var s=Scenario(players:2);
        var full=s.Players[0];var open=s.Players[1];
        for(int i=0;i<CardPile.MaxCardsInHand;i++)
            await CardPileCmd.AddGeneratedCardToCombat(s.Room.CombatState.CreateCard<StrikeIronclad>(full),PileType.Hand,null);
        await PowerCmd.Apply<STS2_Things.Powers.ThingsSpongeRinsePower>(Choice,open.Creature,1,s.Leeches[0].Creature,null);
        var move=(MoveState)s.Leeches[0].MoveStateMachine!.States["INFEST_MOVE"];
        await move.PerformMove(s.Players.Select(p=>p.Creature));
        Assert(full.PlayerCombatState!.Hand.Cards.Count==CardPile.MaxCardsInHand,"Infest respects the native full-hand limit.");
        Assert(full.PlayerCombatState.DiscardPile.Cards.OfType<ThingsLeechParasite>().Count()==1,"Full-hand parasite goes to discard using the native overflow rule.");
        Assert(open.PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>().Count()==1,"Another player's free hand still receives the parasite.");
        Assert(s.Players.All(p=>!p.PlayerCombatState!.DrawPile.Cards.OfType<ThingsLeechParasite>().Any()),"Neither normal delivery nor overflow sends parasites to the draw pile.");
        Assert(open.Creature.GetPower<STS2_Things.Powers.ThingsSpongeRinsePower>()?.Amount==1,"Direct hand generation is not a draw and does not consume Rinsed.");
        GD.Print("PASS native hand generation, multiplayer ownership, overflow and draw-only Rinsed semantics.");
    }

    private static async Task VerifyOwnerBoundReinfestation()
    {
        var s=Scenario(weak:false);
        await Hook.BeforeCombatStart(s.Run,s.Room.CombatState);
        foreach(var l in s.Leeches) l.RollMove([s.Player.Creature]);
        await Hook.BeforeHandDraw(s.Room.CombatState,s.Player,Choice);
        var opening=s.Player.PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>().ToArray();
        Assert(opening.Length==3 && opening.Select(c=>c.OwnerLeech).SequenceEqual(s.Leeches.Select(l=>l.Creature)),
            "3-leech encounter binds each opening parasite to its distinct leech.");

        // Exhaust ONLY Leech #0's parasite; discard Leech #1/#2's parasites.
        await CardCmd.Exhaust(Choice,opening[0],skipVisuals:true);
        await CardCmd.Discard(Choice,opening[1]);
        await CardCmd.Discard(Choice,opening[2]);

        s.Room.CombatState.CurrentSide=CombatSide.Enemy;
        foreach(var l in s.Leeches) await l.PerformMove();
        var afterSideTurnEnd=typeof(Hook).GetMethod("AfterSideTurnEnd",BindingFlags.Public|BindingFlags.Static)
            ?? typeof(Hook).GetMethod("AfterTurnEnd",BindingFlags.Public|BindingFlags.Static)!;
        await (Task)afterSideTurnEnd.Invoke(null,[s.Room.CombatState,CombatSide.Enemy,s.Leeches.Select(l=>l.Creature).ToArray()])!;
        foreach(var l in s.Leeches) l.RollMove([s.Player.Creature]);
        Assert(s.Leeches[0].NextMove.Id==ThingsSanguineLeech.ReinfestMoveId &&
               s.Leeches[1].NextMove.Id=="SIP_AGAIN_MOVE" &&
               s.Leeches[2].NextMove.Id=="SIP_MOVE",
            "Exhausting Leech #0's parasite queues REINFEST_MOVE ONLY on Leech #0 while Leech #1/#2 keep their normal staggered cycle.");

        // Kill Leech #0, then exhaust a parasite bound to dead Leech #0 AND an unbound parasite.
        s.Room.CombatState.CurrentSide=CombatSide.Player;
        var deadBound=Parasite(s);
        deadBound.BindOwnerLeech(s.Leeches[0].Creature);
        var unbound=Parasite(s);
        Assert(unbound.OwnerLeech==null,"Synthetic test parasite starts unbound.");
        await CreatureCmd.Kill(s.Leeches[0].Creature);
        await CardCmd.Exhaust(Choice,deadBound,skipVisuals:true);
        await CardCmd.Exhaust(Choice,unbound,skipVisuals:true);

        s.Room.CombatState.CurrentSide=CombatSide.Enemy;
        var survivors=s.Leeches.Skip(1).ToArray();
        foreach(var l in survivors) await l.PerformMove();
        await (Task)afterSideTurnEnd.Invoke(null,[s.Room.CombatState,CombatSide.Enemy,survivors.Select(l=>l.Creature).ToArray()])!;
        foreach(var l in survivors) l.RollMove([s.Player.Creature]);
        Assert(s.Leeches[1].NextMove.Id=="CURL_MOVE" && s.Leeches[2].NextMove.Id=="INFEST_MOVE",
            "Exhausting a dead leech's parasite or an unbound parasite triggers NO reinfestation on surviving leeches.");

        // 4P majority reinfestation: 1/4 player exhausting must NOT spam new parasites onto the other 3 teammates; 2/4 DOES queue REINFEST_MOVE.
        var mp = Scenario(weak: true, players: 4);
        await Hook.BeforeCombatStart(mp.Run, mp.Room.CombatState);
        foreach (var l in mp.Leeches) l.RollMove(mp.Players.Select(p => p.Creature));
        foreach (var p in mp.Players) await Hook.BeforeHandDraw(mp.Room.CombatState, p, Choice);
        var mp0Bound = mp.Players[0].PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>().First(c => c.OwnerLeech == mp.Leeches[0].Creature);
        var mp1Bound = mp.Players[1].PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>().First(c => c.OwnerLeech == mp.Leeches[0].Creature);
        var reinfestFlag = typeof(ThingsSanguineLeech).GetField("_reinfestPending", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await CardCmd.Exhaust(Choice, mp0Bound, skipVisuals: true);
        Assert(!(bool)reinfestFlag.GetValue(mp.Leeches[0])!, "1/4 exhausted parasite in 4P must NOT immediately queue REINFEST_MOVE.");
        await CardCmd.Exhaust(Choice, mp1Bound, skipVisuals: true);
        Assert((bool)reinfestFlag.GetValue(mp.Leeches[0])!, "2/4 (half of living party) exhausted parasites in 4P queues REINFEST_MOVE.");

        GD.Print("PASS 3-leech owner-bound reinfestation isolation, 4P majority reinfest threshold, dead-owner no-op, and unbound no-op.");
    }

    private static async Task VerifyBranchPredicatePurity()
    {
        var afterSideTurnEnd = typeof(Hook).GetMethod("AfterSideTurnEnd", BindingFlags.Public | BindingFlags.Static)
            ?? typeof(Hook).GetMethod("AfterTurnEnd", BindingFlags.Public | BindingFlags.Static)!;
        var pendingField = typeof(ThingsSanguineLeech).GetField("_reinfestPending", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var followUpField = typeof(ThingsSanguineLeech).GetField("_reinfestFollowUpPending", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var resumeField = typeof(ThingsSanguineLeech).GetField("_resumeState", BindingFlags.Instance | BindingFlags.NonPublic)!;

        async Task<string[]> RunTwoPlayerSession(bool simulateHostPreviewMods)
        {
            var s = Scenario(weak: true, players: 2);
            foreach (var p in s.Players)
            {
                p.Creature.SetMaxHpInternal(200);
                p.Creature.SetCurrentHpInternal(200);
            }
            await Hook.BeforeCombatStart(s.Run, s.Room.CombatState);
            var targets = s.Players.Select(p => p.Creature).ToArray();
            foreach (var l in s.Leeches) l.RollMove(targets);
            foreach (var p in s.Players) await Hook.BeforeHandDraw(s.Room.CombatState, p, Choice);

            var leech0 = s.Leeches[0]; // phase 0: SIP_MOVE -> INFEST_MOVE -> SIP_AGAIN_MOVE -> CURL_MOVE
            var leech1 = s.Leeches[1]; // phase 3: CURL_MOVE -> SIP_MOVE -> INFEST_MOVE -> SIP_AGAIN_MOVE
            var allBranches1 = leech1.MoveStateMachine!.States.Values.OfType<ConditionalBranchState>().ToArray();
            Assert(allBranches1.Length == 5, "Leech state machine exposes all 4 AFTER_* branches plus REINFEST_GATE.");

            void HammerPreviewAndAssertInvariant(ThingsSanguineLeech leech, string expectedGateTarget, string phaseLabel)
            {
                if (!simulateHostPreviewMods) return;
                bool pendingBefore = (bool)pendingField.GetValue(leech)!;
                bool followUpBefore = (bool)followUpField.GetValue(leech)!;
                object? resumeBefore = resumeField.GetValue(leech);
                var branches = leech.MoveStateMachine!.States.Values.OfType<ConditionalBranchState>().ToArray();
                for (int i = 0; i < 10; i++)
                {
                    foreach (var branch in branches)
                    {
                        string next = branch.GetNextState(leech.Creature, s.Run.Rng.MonsterAi);
                        if (branch.Id == "REINFEST_GATE")
                            Assert(next == expectedGateTarget, $"Preview REINFEST_GATE during {phaseLabel} must predict {expectedGateTarget}, got {next}.");
                        Assert((bool)pendingField.GetValue(leech)! == pendingBefore, $"Preview {branch.Id}.GetNextState during {phaseLabel} must not mutate _reinfestPending.");
                        Assert((bool)followUpField.GetValue(leech)! == followUpBefore, $"Preview {branch.Id}.GetNextState during {phaseLabel} must not mutate _reinfestFollowUpPending.");
                        Assert(ReferenceEquals(resumeField.GetValue(leech), resumeBefore), $"Preview {branch.Id}.GetNextState during {phaseLabel} must not mutate _resumeState.");
                    }
                }
            }

            async Task AdvanceEnemyTurn()
            {
                s.Room.CombatState.CurrentSide = CombatSide.Enemy;
                foreach (var l in s.Leeches) await l.PerformMove();
                await (Task)afterSideTurnEnd.Invoke(null, [s.Room.CombatState, CombatSide.Enemy, s.Leeches.Select(l => l.Creature).ToArray()])!;
                s.Room.CombatState.CurrentSide = CombatSide.Player;
                foreach (var l in s.Leeches) l.RollMove(targets);
            }

            async Task ExhaustBoundOnAllPlayers(ThingsSanguineLeech owner)
            {
                foreach (var p in s.Players)
                {
                    var card = p.PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>()
                        .FirstOrDefault(c => c.OwnerLeech == owner.Creature);
                    if (card == null)
                    {
                        card = Parasite(s, p);
                        card.BindOwnerLeech(owner.Creature);
                    }
                    await CardCmd.Exhaust(Choice, card, skipVisuals: true);
                }
            }

            List<string> trace = [$"{leech0.NextMove.Id}|{leech1.NextMove.Id}"];

            // Turn 1: Both players exhaust Leech #1's parasite while Leech #1 intends CURL_MOVE (next normal = SIP_MOVE).
            // Simulates report 02272dd9 where single-sided preview mods evaluate ConditionalBranchState.GetNextState on Host only.
            await ExhaustBoundOnAllPlayers(leech1);
            Assert((bool)pendingField.GetValue(leech1)!, "2/2 players exhausting Leech #1 parasite arms _reinfestPending.");
            HammerPreviewAndAssertInvariant(leech1, ThingsSanguineLeech.ReinfestMoveId, "Turn1-Armed");
            HammerPreviewAndAssertInvariant(leech0, "INFEST_MOVE", "Turn1-Unarmed");
            await AdvanceEnemyTurn();
            trace.Add($"{leech0.NextMove.Id}|{leech1.NextMove.Id}");
            Assert(leech1.NextMove.Id == ThingsSanguineLeech.ReinfestMoveId && leech0.NextMove.Id == "INFEST_MOVE",
                $"Turn 2 must roll REINFEST_MOVE on Leech #1 (not SIP_MOVE) even after repeated preview calls, got {leech0.NextMove.Id}|{leech1.NextMove.Id}.");

            // Turn 2: Leech #1 advertises REINFEST_MOVE (replacing SIP_MOVE), no new exhaust -> preview predicts INFEST_MOVE and stays pure.
            HammerPreviewAndAssertInvariant(leech1, "INFEST_MOVE", "Turn2-ActiveReinfest");
            await AdvanceEnemyTurn();
            trace.Add($"{leech0.NextMove.Id}|{leech1.NextMove.Id}");
            Assert(leech1.NextMove.Id == "INFEST_MOVE" && leech0.NextMove.Id == "SIP_AGAIN_MOVE",
                $"Turn 3 must resume INFEST_MOVE (phase-preserving) on Leech #1 after REINFEST_MOVE replaces SIP_MOVE, got {leech0.NextMove.Id}|{leech1.NextMove.Id}.");

            // Turn 3: Exhaust Leech #1's parasite again on INFEST_MOVE (next normal = SIP_AGAIN_MOVE), hammer preview.
            await ExhaustBoundOnAllPlayers(leech1);
            HammerPreviewAndAssertInvariant(leech1, ThingsSanguineLeech.ReinfestMoveId, "Turn3-Armed");
            await AdvanceEnemyTurn();
            trace.Add($"{leech0.NextMove.Id}|{leech1.NextMove.Id}");
            Assert(leech1.NextMove.Id == ThingsSanguineLeech.ReinfestMoveId,
                $"Turn 4 must roll REINFEST_MOVE on Leech #1, got {leech1.NextMove.Id}.");

            // Turn 4: Exhaust Leech #1's parasite AGAIN while REINFEST_MOVE is already advertised -> chained reinfest.
            await ExhaustBoundOnAllPlayers(leech1);
            HammerPreviewAndAssertInvariant(leech1, ThingsSanguineLeech.ReinfestMoveId, "Turn4-ChainedReinfest");
            await AdvanceEnemyTurn();
            trace.Add($"{leech0.NextMove.Id}|{leech1.NextMove.Id}");
            Assert(leech1.NextMove.Id == ThingsSanguineLeech.ReinfestMoveId,
                $"Turn 5 must roll chained REINFEST_MOVE on Leech #1, got {leech1.NextMove.Id}.");

            // Turn 5: No new exhaust -> REINFEST_MOVE replaced SIP_AGAIN_MOVE (T4) and CURL_MOVE (T5), so preview predicts SIP_MOVE and Turn 6 resumes SIP_MOVE.
            HammerPreviewAndAssertInvariant(leech1, "SIP_MOVE", "Turn5-FinalReinfest");
            await AdvanceEnemyTurn();
            trace.Add($"{leech0.NextMove.Id}|{leech1.NextMove.Id}");
            Assert(leech1.NextMove.Id == "SIP_MOVE",
                $"Turn 6 must resume SIP_MOVE (phase-preserving) after chained REINFEST_MOVE, got {leech1.NextMove.Id}.");

            return trace.ToArray();
        }

        string[] hostWithPreview = await RunTwoPlayerSession(simulateHostPreviewMods: true);
        string[] clientWithoutPreview = await RunTwoPlayerSession(simulateHostPreviewMods: false);
        Assert(hostWithPreview.SequenceEqual(clientWithoutPreview),
            $"Single-sided preview calls caused multiplayer move divergence: host=[{string.Join(",", hostWithPreview)}] vs client=[{string.Join(",", clientWithoutPreview)}].");
        GD.Print("PASS branch predicate purity and 2P host-preview vs client lockstep determinism.");
    }

    private static async Task VerifyPhasePreservingNoTripleBite()
    {
        var afterSideTurnEnd = typeof(Hook).GetMethod("AfterSideTurnEnd", BindingFlags.Public | BindingFlags.Static)
            ?? typeof(Hook).GetMethod("AfterTurnEnd", BindingFlags.Public | BindingFlags.Static)!;
        // Exhaust every possible subset (0..7) of the 3 opening parasites on Turn 1 and verify across 6 full turns
        // that phase-preserving REINFEST_MOVE NEVER allows 3 leeches to attack on the same turn (max 2 bites).
        for (int clearMask = 0; clearMask < 8; clearMask++)
        {
            var s = Scenario(weak: false, players: 1, ascension: 20);
            s.Player.Creature.SetMaxHpInternal(10000);
            s.Player.Creature.SetCurrentHpInternal(10000);
            await Hook.BeforeCombatStart(s.Run, s.Room.CombatState);
            var targets = new[] { s.Player.Creature };
            foreach (var l in s.Leeches) l.RollMove(targets);
            await Hook.BeforeHandDraw(s.Room.CombatState, s.Player, Choice);
            var opening = s.Player.PlayerCombatState!.Hand.Cards.OfType<ThingsLeechParasite>().ToArray();
            for (int i = 0; i < 3; i++)
            {
                if (((clearMask >> i) & 1) != 0)
                    await CardCmd.Exhaust(Choice, opening[i], skipVisuals: true);
                else
                    await CardCmd.Discard(Choice, opening[i]);
            }
            for (int turn = 1; turn <= 6; turn++)
            {
                int attackers = s.Leeches.Count(l => l.NextMove.Id is "SIP_MOVE" or "SIP_AGAIN_MOVE");
                Assert(attackers <= 2,
                    $"clearMask={clearMask} turn={turn}: phase-preserving REINFEST must never allow 3 simultaneous bites (got {attackers}: {string.Join(",", s.Leeches.Select(l => l.NextMove.Id))}).");
                if (clearMask == 0b010 && turn == 2)
                {
                    // Clearing Leech #1's parasite on Turn 1 turns Turn 2 into 1 bite + 2 stuff (INFEST + REINFEST + SIP).
                    Assert(attackers == 1 && s.Leeches.Count(l => l.NextMove.Id is "INFEST_MOVE" or ThingsSanguineLeech.ReinfestMoveId) == 2,
                        $"Clearing Leech #1 on Turn 1 must make Turn 2 '1 bite + 2 stuff', got {string.Join(",", s.Leeches.Select(l => l.NextMove.Id))}.");
                }
                s.Room.CombatState.CurrentSide = CombatSide.Enemy;
                foreach (var l in s.Leeches) await l.PerformMove();
                await (Task)afterSideTurnEnd.Invoke(null, [s.Room.CombatState, CombatSide.Enemy, s.Leeches.Select(l => l.Creature).ToArray()])!;
                s.Room.CombatState.CurrentSide = CombatSide.Player;
                foreach (var c in s.Player.PlayerCombatState!.Hand.Cards.ToArray())
                    await CardCmd.Discard(Choice, c);
                foreach (var l in s.Leeches) l.RollMove(targets);
            }
        }
        GD.Print("PASS 3-leech all-8-mask phase-preserving verification (0% triple-bite across 6 turns + Turn 2 1-bite/2-stuff).");
    }

    private static void Assert(bool condition,string message) { if(!condition)throw new Exception(message);_checks++; }
    private sealed record Fixture(RunState Run, CombatRoom Room, List<Player> Players, EncounterModel Encounter)
    {
        public Player Player=>Players[0];
        public ThingsSanguineLeech[] Leeches=>Encounter.MonstersWithSlots.Select(m=>(ThingsSanguineLeech)m.Item1).ToArray();
    }
}
