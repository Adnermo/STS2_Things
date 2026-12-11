using System.Reflection;
using System.Runtime.Loader;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;

public partial class SilkMothProbeNode : Node
{
    private static readonly ThrowingPlayerChoiceContext Choice=new();
    private static int _checks;
    private string _root=null!;
    public override void _Ready(){AssemblyLoadContext.Default.Resolving+=ResolveRuntimeDependency;_ = RunProbe();}
    private async Task RunProbe()
    {
        try
        {
            _root=Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"),"../.."));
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
            if(File.Exists(pack)) Assert(ProjectSettings.LoadResourcePack(pack),"Shipping PCK mounts.");
            SaveManager.Instance.InitSettingsDataForTest();SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language="eng";LocManager.Initialize();InitializeModelDb();LocManager.Initialize();
            await VerifyPoolsAndMoves();
            await VerifyDelayedLink();
            await VerifyCleanup();
            await VerifyEligibilityAndMultiplayer();
            await VerifyGreatMoth();
            if(OS.GetCmdlineUserArgs().Contains("--visual"))await RenderProbe();
            DeactivateSyntheticCombat();GD.Print($"Silk Moth probe: PASS ({_checks} assertions)");GetTree().Quit(0);
        }
        catch(Exception exception){GD.PushError(exception.ToString());GetTree().Quit(1);}
    }

    private static async Task<Fixture> Scenario(int players=1,int ascension=0,bool trio=false)
    {
        DeactivateSyntheticCombat();
        var party=Enumerable.Range(1,players).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
        var run=ProbeRuntimeApi.CreateForNewRun(party,ActModel.GetDefaultList().Select(a=>a.ToMutable()).ToList(),[],GameMode.Standard,ascension,"silk-moth-probe");
        run.CurrentActIndex=1;
        typeof(RunManager).GetProperty("State",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(RunManager.Instance,run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance,ProbeRuntimeApi.Ascension(ascension));
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance,new NetSingleplayerGameService());
        EncounterModel encounter=(trio?ModelDb.Encounter<ThingsSilkMothTrio>() as EncounterModel:ModelDb.Encounter<ThingsSilkSnailEncounter>()).ToMutable();
        run.AppendToMapPointHistory(MapPointType.Monster,RoomType.Monster,encounter.Id);
        var room=new CombatRoom(encounter,run);run.PushRoom(room);
        foreach(var player in party){player.ResetCombatState();room.CombatState.AddPlayer(player);player.PopulateCombatState(run.Rng.Shuffle,room.CombatState);}
        encounter.GenerateMonstersWithSlots(run);
        foreach(var(monster,slot) in encounter.MonstersWithSlots)
        {
            var entity=room.CombatState.CreateCreature(monster,CombatSide.Enemy,slot);room.CombatState.AddCreature(entity);
            monster.SetUpForCombat();monster.RollMove(party.Select(p=>p.Creature));
        }
        room.CombatState.CurrentSide=CombatSide.Player;ActivateSyntheticCombat(room.CombatState);
        await Hook.BeforeCombatStart(run,room.CombatState);
        foreach(var player in party)
        {
            await PlayerCmd.SetEnergy(3,player);
            await Hook.BeforeHandDraw(room.CombatState,player,Choice);
        }
        return new(run,room,party,encounter);
    }

    private static async Task<T> Hand<T>(Fixture s,Player? owner=null) where T:CardModel
    {
        var card=s.Room.CombatState.CreateCard<T>(owner??s.Player);
        await CardPileCmd.Add(card,PileType.Hand,CardPilePosition.Bottom,null,false);return card;
    }
    private static async Task BasicHand(Fixture s,Player? owner=null)
    {
        await Hand<StrikeIronclad>(s,owner);await Hand<DefendIronclad>(s,owner);
        await Hand<Bash>(s,owner);await Hand<Anger>(s,owner);
    }
    private static async Task<ThingsSilkThreadPower> Apply(Fixture s,Player? player=null)
    {
        return (await PowerCmd.Apply<ThingsSilkThreadPower>(Choice,(player??s.Player).Creature,1,s.Moth.Creature,null))!;
    }
    private static Task Begin(Fixture s,Player? player=null)=>Hook.AfterPlayerTurnStart(s.Room.CombatState,Choice,player??s.Player);
    private static async Task<(Fixture,ThingsSilkThreadPower)> BoundScenario()
    {
        var s=await Scenario();await BasicHand(s);var power=await Apply(s);await Begin(s);
        Assert(power.HasLivePair,"Native start-of-turn hook forms pair.");return(s,power);
    }

    private static async Task VerifyPoolsAndMoves()
    {
        var act=ModelDb.Act<ThingsDepths>();
        Assert(!act.AllWeakEncounters.Any(e=>e.AllPossibleMonsters.Any(m=>m is ThingsSilkMoth)),"Zero Silk Moth encounters in Depths weak pool.");
        Assert(act.AllRegularEncounters.Any(e=>e is ThingsSilkMothTrio),"Moth trio in strong pool.");
        Assert(act.AllRegularEncounters.Any(e=>e is ThingsSilkSnailEncounter),"Silk snail encounter in strong pool.");
        foreach(int players in new[]{1,2,4})
        {
            var s=await Scenario(players:players);
            Assert(s.Encounter.MonstersWithSlots.Count==3,"One moth, one rock snail and one slime snail.");
            Assert(!s.Encounter.IsWeak,"Native regular pool category.");
            Assert(s.Moth.MinInitialHp==33 && s.Moth.MaxInitialHp==37,"Base HP range (33..37).");
            Assert(s.Encounter.MonstersWithSlots.All(e=>s.Encounter.Slots.Contains(e.Item2!)),"All slots exist.");
            Assert(s.Moth.NextMove.Id=="FLUTTER_MOVE" && s.Moth.NextMove.Intents.Single() is MultiAttackIntent,"SilkSnail moth opens staggered on Flutter (phase 2).");
            int hp=s.Player.Creature.CurrentHp;await s.Moth.PerformMove();Assert(s.Player.Creature.CurrentHp==hp-10,"Two flutter hits (5x2=10 A0).");
            s.Moth.RollMove(s.Players.Select(p=>p.Creature));
            Assert(s.Moth.NextMove.Id=="WEAVE_MOVE" && s.Moth.NextMove.Intents.Single() is CardDebuffIntent,"Weave follows flutter.");
            await s.Moth.PerformMove();
            Assert(s.Players.All(p=>p.Creature.GetPower<ThingsSilkThreadPower>() is { IsPending:true,Type:PowerType.Buff }),"Weave grants pending player Buff to every player.");
            s.Moth.RollMove(s.Players.Select(p=>p.Creature));
            Assert(s.Moth.NextMove.Id=="SWOOP_MOVE" && s.Moth.NextMove.Intents.Single() is SingleAttackIntent,"Swoop follows weave.");
            hp=s.Player.Creature.CurrentHp;await s.Moth.PerformMove();
            Assert(s.Player.Creature.CurrentHp==hp-10,"Swoop native damage (10 A0).");
            s.Moth.RollMove(s.Players.Select(p=>p.Creature));Assert(s.Moth.NextMove.Id=="FLUTTER_MOVE","Repeating cycle.");
        }
        var tough=await Scenario(ascension:20);Assert(tough.Moth.MinInitialHp==37 && tough.Moth.MaxInitialHp==41,"Ascension HP (37..41).");
        GD.Print("PASS strong moth pools, multiplayer targets, native intents, damage and cycle.");
    }

    private static async Task VerifyDelayedLink()
    {
        var s=await Scenario();await BasicHand(s);var power=await Apply(s);
        Assert(power.IsPending && power.FirstCard==null && power.SecondCard==null,"Applying the buff does not bind the old hand.");
        await CardPileCmd.Draw(Choice,1,s.Player,fromHandDraw:true);
        Assert(power.IsPending && !s.Player.PlayerCombatState!.Hand.Cards.Any(c=>c.Affliction is ThingsSilkLead or ThingsSilkBound),"Drawing cards alone never binds mid-draw.");
        await Begin(s);Assert(power.HasLivePair && !power.IsPending,"Binds after full start-of-turn draw.");
        var first=power.FirstCard!;var second=power.SecondCard!;
        Assert(!ReferenceEquals(first,second) && first.CanPlay(),"Two distinct cards, first starts playable.");
        int firstCost=first.EnergyCost.GetAmountToSpend(),secondCost=second.EnergyCost.GetAmountToSpend();
        Assert(!second.CanPlay(out var reason,out var preventer) && reason.HasFlag(UnplayableReason.BlockedByHook) && preventer==power,"Native playability names the power as preventer.");
        await CardCmd.AutoPlay(Choice,first,first.TargetType==TargetType.AnyEnemy?s.Moth.Creature:null,skipCardPileVisuals:true);
        Assert(s.Player.Creature.GetPower<ThingsSilkThreadPower>()==null && second.CanPlay(),"Playing first unlocks second via native hooks.");
        Assert(first.Affliction==null && second.Affliction==null,"Both affliction marks clear.");
        Assert(first.EnergyCost.GetAmountToSpend()==firstCost && second.EnergyCost.GetAmountToSpend()==secondCost,"No discount or cost mutation.");
        foreach(var card in s.Player.PlayerCombatState!.AllCards)Assert(card.Affliction is not ThingsSilkLead and not ThingsSilkBound,"No cloned orphan marks.");
        var(auto,automatic)=await BoundScenario();var locked=automatic.SecondCard!;
        int plays=CombatManager.Instance.History.CardPlaysStarted.Count();
        await CardCmd.AutoPlay(Choice,locked,locked.TargetType==TargetType.AnyEnemy?auto.Moth.Creature:null,skipCardPileVisuals:true);
        Assert(CombatManager.Instance.History.CardPlaysStarted.Count()==plays,"Failed native autoplay cannot execute the locked card.");
        Assert(locked.Pile?.Type==PileType.Discard && auto.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"Native failed autoplay discards the card and therefore breaks the link.");
        GD.Print("PASS delayed activation, visible native lock, autoplay guard, unlock and unchanged costs.");
    }

    private static async Task VerifyCleanup()
    {
        foreach(bool first in new[]{true,false})
        foreach(bool exhaust in new[]{true,false})
        {
            var(s,power)=await BoundScenario();var card=(first?power.FirstCard:power.SecondCard)!;
            if(exhaust)await CardCmd.Exhaust(Choice,card,skipVisuals:true);
            else await CardPileCmd.Add(card,PileType.Discard,CardPilePosition.Bottom,null,false);
            Assert(s.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"Moving either linked card breaks link.");
            Assert(s.Player.PlayerCombatState!.AllCards.All(c=>c.Affliction is not ThingsSilkLead and not ThingsSilkBound),"Moving either card removes both native marks.");
        }
        var(ended,ending)=await BoundScenario();
        await Hook.BeforeSideTurnEnd(ended.Room.CombatState,CombatSide.Player,ended.Players.Select(p=>p.Creature));
        Assert(ended.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"Turn-end clears unplayed pair, including retained cards.");
        var(dead,death)=await BoundScenario();
        await CreatureCmd.Damage(Choice,dead.Moth.Creature,999,ValueProp.Unpowered,dead.Player.Creature);
        Assert(dead.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"Killing last moth clears active link.");
        var pending=await Scenario();await Apply(pending);
        await CreatureCmd.Damage(Choice,pending.Moth.Creature,999,ValueProp.Unpowered,pending.Player.Creature);
        Assert(pending.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"Killing last moth clears pending buff.");
        var(cleansed,clean)=await BoundScenario();CardCmd.ClearAffliction(clean.FirstCard!);
        Assert(clean.SecondCard!.CanPlay(),"External removal of first affliction releases lock immediately.");
        await PowerCmd.Remove(clean);
        Assert(cleansed.Player.PlayerCombatState!.Hand.Cards.All(c=>c.Affliction==null),"Native buff removal clears remaining mark.");
        GD.Print("PASS discard, exhaust, retained-turn-end, active/pending death and external cleanse.");
    }

    private static async Task VerifyEligibilityAndMultiplayer()
    {
        var scarce=await Scenario();await Hand<StrikeIronclad>(scarce);var single=await Apply(scarce);await Begin(scarce);
        Assert(scarce.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"Insufficient cards cancels cleanly.");
        var none=await Scenario();await Hand<Bash>(none);await Hand<Bash>(none);await PlayerCmd.SetEnergy(0,none.Player);await Apply(none);await Begin(none);
        Assert(none.Player.Creature.GetPower<ThingsSilkThreadPower>()==null,"No playable starting card cannot trap the hand.");
        var filtered=await Scenario();var wound=await Hand<Wound>(filtered);var parasite=await Hand<ThingsLeechParasite>(filtered);
        var curse=await Hand<Doubt>(filtered);var x=await Hand<Whirlwind>(filtered);var old=await Hand<StrikeIronclad>(filtered);
        await CardCmd.Afflict<Bound>(old,1);await Hand<StrikeIronclad>(filtered);await Hand<DefendIronclad>(filtered);
        var p=await Apply(filtered);await Begin(filtered);
        Assert(p.HasLivePair,"Two eligible cards still bind with other hand types present.");
        Assert(new CardModel[]{wound,parasite,curse,x,old}.All(c=>!ReferenceEquals(c,p.FirstCard)&&!ReferenceEquals(c,p.SecondCard)),"Statuses, curses, X and existing afflictions excluded.");
        Assert(old.Affliction is Bound,"Existing native affliction preserved.");
        var ids=new List<string>();
        for(int run=0;run<2;run++){var f=await Scenario();await BasicHand(f);var q=await Apply(f);await Begin(f);ids.Add(q.FirstCard!.Id+"/"+q.SecondCard!.Id);}
        Assert(ids[0]==ids[1],"Same seed yields same card order.");
        var multi=await Scenario(players:2);
        foreach(var player in multi.Players){await BasicHand(multi,player);await Apply(multi,player);}
        await Begin(multi,multi.Players[0]);
        Assert(multi.Players[0].Creature.GetPower<ThingsSilkThreadPower>()!.HasLivePair && multi.Players[1].Creature.GetPower<ThingsSilkThreadPower>()!.IsPending,"Per-player start timing.");
        await Begin(multi,multi.Players[1]);
        var a=multi.Players[0].Creature.GetPower<ThingsSilkThreadPower>()!;var b=multi.Players[1].Creature.GetPower<ThingsSilkThreadPower>()!;
        var aFirst=a.FirstCard!;await CardCmd.AutoPlay(Choice,aFirst,aFirst.TargetType==TargetType.AnyEnemy?multi.Moth.Creature:null,skipCardPileVisuals:true);
        Assert(multi.Players[0].Creature.GetPower<ThingsSilkThreadPower>()==null && b.HasLivePair,"One player's unlock cannot clear another player's pair.");
        Assert(b.FirstCard!.Owner==multi.Players[1] && b.SecondCard!.Owner==multi.Players[1],"Pair always belongs to owning player.");
        GD.Print("PASS eligible-card filter, scarce hands, original afflictions, deterministic RNG and multiplayer isolation.");
    }

    private static void Assert(bool condition,string text){if(!condition)throw new Exception(text);_checks++;}
    private sealed record Fixture(RunState Run,CombatRoom Room,List<Player> Players,EncounterModel Encounter)
    { public Player Player=>Players[0];public ThingsSilkMoth Moth=>Encounter is ThingsSilkMothTrio ? Encounter.MonstersWithSlots.Select(e=>e.Item1).OfType<ThingsGreatSilkMoth>().Single() : Encounter.MonstersWithSlots.Select(e=>e.Item1).OfType<ThingsSilkMoth>().Single(); }
}
