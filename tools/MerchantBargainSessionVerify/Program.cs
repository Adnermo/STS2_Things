using STS2_Things.Features.MerchantBargain;

// Executes MerchantBargainSession. The actions are the manager's call
// grammar in MerchantBargainManager, plus RegisterAttempt while a fight is
// in progress (the session's own first branch). This is not a second model
// of the method bodies. Read
// .cursor/skills/verify-merchant-bargain-session/SKILL.md before changing it.

internal static class Checker
{
    private const int MaxTriggerAttempt = 12;
    private const string SessionFile = "STS2_Things/Features/MerchantBargain/MerchantBargainSession.cs";
    private const string RulesFile = "STS2_Things/Features/MerchantBargain/MerchantBargainRules.cs";

    private static readonly object Relic = new();
    private static readonly object Card = new();
    private static readonly object[] Entries = [Relic, Card];

    private static readonly Dictionary<string, bool> Coverage = new()
    {
        ["StartFight"] = false,
        ["SuppressDuringFight"] = false,
        ["NoSecondFightAfterConsumed"] = false,
        ["PurchaseWhenWinnerIsNotEligible"] = false,
        ["OtherEntryPassesWhileOfferOpen"] = false,
        ["LossConsumes"] = false,
        ["ErrorReset"] = false,
        ["PurchaseThrowClearsOffer"] = false,
        ["FailedPurchaseKeepsOffer"] = false,
        ["FightPurchaseConsumes"] = false,
        ["RetryPurchaseConsumes"] = false,
        ["StoredPriceZero"] = false,
        ["StoredPricePositive"] = false,
    };

    private static readonly List<Node> Nodes = [];
    private static readonly Dictionary<Snap, int> Seen = [];

    public static int Main()
    {
        try
        {
            return Run();
        }
        catch (Exception exception)
        {
            Console.WriteLine("HARNESS ERROR");
            Console.WriteLine(exception);
            return 2;
        }
    }

    private static int Run()
    {
        int trigger = MerchantBargainRules.TriggerAttempt;
        if (trigger < 1 || trigger > MaxTriggerAttempt)
        {
            return Harness(
                $"MerchantBargainRules.TriggerAttempt is {trigger}. " +
                $"This check exhausts the session only when it is between 1 and {MaxTriggerAttempt}.");
        }

        string? bound = ConfirmCompiledSourcesMatchDisk(trigger);
        if (bound != null)
            return Harness(bound);

        string? negative = NegativePriceIsRejected();
        if (negative != null)
            return PropertyFail(negative, []);

        Nodes.Add(new Node(-1, Act.None, "new MerchantBargainSession<object>()"));
        Seen[Snap.Initial] = 0;
        var queue = new Queue<int>();
        queue.Enqueue(0);
        int transitions = 0;

        while (queue.Count > 0)
        {
            int index = queue.Dequeue();
            (MerchantBargainSession<object> session, Snap snap) = Load(index);
            foreach (Act act in Actions(snap))
            {
                transitions++;
                var fork = Fork(session);
                Snap forked = snap.Read(fork, Entries);
                if (forked != snap)
                    return Harness("Forking the session dropped a field. Replay and the reflection copy disagree: " + forked);
                Outcome outcome = Apply(fork, snap, act, trigger);
                if (outcome.Kind == OutcomeKind.Harness)
                    return Harness(outcome.Detail);
                if (outcome.Kind == OutcomeKind.Property)
                {
                    var steps = Trace(index).Select(node => node.Step).ToList();
                    steps.Add(outcome.Step);
                    return PropertyFail(outcome.Detail, steps);
                }

                if (Seen.ContainsKey(outcome.Snap))
                    continue;
                Seen[outcome.Snap] = Nodes.Count;
                Nodes.Add(new Node(index, act, outcome.Step));
                queue.Enqueue(Nodes.Count - 1);
            }
        }

        List<string> missed = Coverage.Where(pair => !pair.Value).Select(pair => pair.Key).ToList();
        if (missed.Count > 0)
        {
            return Harness(
                "HARNESS COVERAGE GAP. The search did not fail the property, and it never reached: " +
                string.Join(", ", missed) +
                ". This is not a pass. The grammar no longer exercises the property, or a cap is hiding states.");
        }

        Console.WriteLine("PASS");
        Console.WriteLine($"states {Seen.Count}, transitions {transitions}, TriggerAttempt {trigger}");
        Console.WriteLine("entries: two distinct references (relic, card). prices searched: 0 and 81.");
        return 0;
    }

    private static string? ConfirmCompiledSourcesMatchDisk(int trigger)
    {
        string? root = FindRepoRoot();
        if (root == null)
            return "Could not find the repo root from the working directory.";
        string rules = File.ReadAllText(System.IO.Path.Combine(root, RulesFile));
        string session = File.ReadAllText(System.IO.Path.Combine(root, SessionFile));
        if (!rules.Contains($"TriggerAttempt = {trigger};"))
            return "The compiled TriggerAttempt does not match the literal in MerchantBargainRules.cs.";
        if (!session.Contains("sealed class MerchantBargainSession"))
            return "MerchantBargainSession.cs does not contain the session class this project compiles.";
        return null;
    }

    private static string? FindRepoRoot()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (File.Exists(System.IO.Path.Combine(dir.FullName, "STS2_Things.csproj")))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }

        return null;
    }

    private static string? NegativePriceIsRejected()
    {
        var session = new MerchantBargainSession<object>();
        try
        {
            session.MarkFightWon(Relic, -1);
            return "MarkFightWon(relic, -1) returned without throwing, so a negative negotiated price can be stored.";
        }
        catch (ArgumentOutOfRangeException)
        {
            // MerchantBargainSession.MarkFightWon rejects a negative price before writing the offer.
        }

        if (session.WinningEntry is not null || session.WinningPrice is not null ||
            session.Consumed || session.FightInProgress ||
            session.GetEligibleAttemptCount(Relic) != 0)
        {
            return "MarkFightWon(relic, -1) threw, but the session no longer matches a fresh session.";
        }

        return null;
    }

    private static IEnumerable<Act> Actions(Snap snap)
    {
        for (int entry = 0; entry < Entries.Length; entry++)
        {
            foreach (bool stocked in new[] { false, true })
            {
                foreach (bool eligible in new[] { false, true })
                    yield return new Act(ActKind.Click, entry, stocked, eligible, 0);
            }
        }

        // ResolveFightAndPurchaseAsync, before MarkFightWon. Each early return
        // calls ResetFightAfterError and the finally block calls EndFight with
        // no await between them. A loss calls MarkFightLost then EndFight the
        // same way. A win calls MarkFightWon and then awaits the purchase.
        if (snap.Fight && snap.Winner < 0)
        {
            yield return new Act(ActKind.ResolveError, snap.FightEntry, false, false, 0);
            yield return new Act(ActKind.ResolveLoss, snap.FightEntry, false, false, 0);
            yield return new Act(ActKind.MarkWon, snap.FightEntry, false, false, 0);
            yield return new Act(ActKind.MarkWon, snap.FightEntry, false, false, 81);
        }

        // PurchaseAtNegotiatedPriceAsync is still inside the fight try, so
        // EndFight has not run. Success calls MarkPurchaseSucceeded. Failure
        // leaves the offer. A throw hits the catch, which resets, then EndFight.
        if (snap.Fight && snap.Winner >= 0)
        {
            yield return new Act(ActKind.FightPurchaseOk, snap.FightEntry, false, false, snap.Price);
            yield return new Act(ActKind.FightPurchaseFail, snap.FightEntry, false, false, snap.Price);
            yield return new Act(ActKind.PurchaseThrow, snap.FightEntry, false, false, snap.Price);
        }

        // After EndFight the offer can still be open. The retry purchase is
        // not inside the fight, so success calls only MarkPurchaseSucceeded.
        if (!snap.Fight && snap.Winner >= 0 && snap.PurchaseArmed)
            yield return new Act(ActKind.RetryPurchaseOk, snap.Winner, false, false, snap.Price);
    }

    private static Outcome Apply(MerchantBargainSession<object> session, Snap before, Act act, int trigger)
    {
        if (act.Kind == ActKind.Click)
            return ApplyClick(session, before, act, trigger);

        if (before.FightEntry < 0 ||
            (act.Entry != before.FightEntry && act.Kind != ActKind.RetryPurchaseOk))
            return Outcome.HarnessError($"{act.Kind} ran without the entry that started the fight.");

        return act.Kind switch
        {
            ActKind.ResolveError => ApplyErrorReset(session, before, trigger, threwAfterWin: false),
            ActKind.ResolveLoss => ApplyLoss(session, before),
            ActKind.MarkWon => ApplyMarkWon(session, before, act.Price),
            ActKind.FightPurchaseOk => ApplyPurchaseSuccess(session, before, endFight: true),
            ActKind.FightPurchaseFail => ApplyPurchaseFail(session, before),
            ActKind.PurchaseThrow => ApplyErrorReset(session, before, trigger, threwAfterWin: true),
            ActKind.RetryPurchaseOk => ApplyPurchaseSuccess(session, before, endFight: false),
            _ => Outcome.HarnessError($"No apply for {act.Kind}."),
        };
    }

    private static Outcome ApplyClick(MerchantBargainSession<object> session, Snap before, Act act, int trigger)
    {
        object entry = Entries[act.Entry];
        MerchantBargainAttemptDisposition result =
            session.RegisterAttempt(entry, act.Stocked, act.Eligible);
        Snap after = before.Read(session, Entries);

        if (before.Fight)
        {
            if (result != MerchantBargainAttemptDisposition.Suppress)
            {
                return Outcome.Property(
                    $"A click during the fight returned {result}. It must return Suppress and change nothing.",
                    ClickStep(act, result, after));
            }

            string? changed = SameSession(before, after);
            if (changed != null)
            {
                return Outcome.Property(
                    "A click during the fight returned Suppress but changed the session: " + changed,
                    ClickStep(act, result, after));
            }

            Coverage["SuppressDuringFight"] = true;
            return Outcome.Ok(after, ClickStep(act, result, after));
        }

        if (result == MerchantBargainAttemptDisposition.Suppress)
        {
            return Outcome.Property(
                "RegisterAttempt returned Suppress while FightInProgress was false.",
                ClickStep(act, result, after));
        }

        if (before.Consumed)
        {
            if (result != MerchantBargainAttemptDisposition.PassThrough)
            {
                return Outcome.Property(
                    $"A click after the bargain was consumed returned {result}. " +
                    "It must pass through, without a new fight or a negotiated price.",
                    ClickStep(act, result, after));
            }

            string? changed = SameSession(before, after);
            if (changed != null)
            {
                return Outcome.Property(
                    "A click after the bargain was consumed changed the session: " + changed,
                    ClickStep(act, result, after));
            }

            Coverage["NoSecondFightAfterConsumed"] = true;
            return Outcome.Ok(after, ClickStep(act, result, after));
        }

        if (before.Winner >= 0)
        {
            bool winnerStocked = act.Stocked && before.Winner == act.Entry;
            if (winnerStocked && result != MerchantBargainAttemptDisposition.PurchaseAtNegotiatedPrice)
            {
                return Outcome.Property(
                    $"The stocked winning entry returned {result} instead of PurchaseAtNegotiatedPrice.",
                    ClickStep(act, result, after));
            }

            if (!winnerStocked && result != MerchantBargainAttemptDisposition.PassThrough)
            {
                return Outcome.Property(
                    $"An entry that does not hold the open offer returned {result}. " +
                    "The negotiated price must stay on the stocked winning entry.",
                    ClickStep(act, result, after));
            }

            string? changed = SameSession(before, after);
            if (changed != null)
            {
                return Outcome.Property(
                    "A click while the offer is open changed the session: " + changed,
                    ClickStep(act, result, after));
            }

            if (winnerStocked && !act.Eligible)
                Coverage["PurchaseWhenWinnerIsNotEligible"] = true;
            if (!winnerStocked)
                Coverage["OtherEntryPassesWhileOfferOpen"] = true;
            after = after with { PurchaseArmed = winnerStocked };
            return Outcome.Ok(after, ClickStep(act, result, after));
        }

        bool counting = act.Stocked && act.Eligible;
        if (counting && Count(before, act.Entry) == trigger - 1)
        {
            if (result != MerchantBargainAttemptDisposition.StartFight)
            {
                return Outcome.Property(
                    $"The stocked eligible click that reaches attempt {trigger} returned {result} instead of StartFight.",
                    ClickStep(act, result, after));
            }

            if (!after.Fight || after.Consumed || after.Winner >= 0 ||
                Count(after, act.Entry) != trigger ||
                Count(after, 1 - act.Entry) != Count(before, 1 - act.Entry))
            {
                return Outcome.Property(
                    "StartFight did not leave only this entry at the trigger count, with the fight flag set and no offer.",
                    ClickStep(act, result, after));
            }

            Coverage["StartFight"] = true;
            after = after with { FightEntry = act.Entry, PurchaseArmed = false };
            return Outcome.Ok(after, ClickStep(act, result, after));
        }

        if (result == MerchantBargainAttemptDisposition.StartFight)
        {
            return Outcome.Property(
                "StartFight happened on a click that was not the stocked eligible click that brings this entry up to the trigger count.",
                ClickStep(act, result, after));
        }

        if (result == MerchantBargainAttemptDisposition.PurchaseAtNegotiatedPrice)
        {
            return Outcome.Property(
                "PurchaseAtNegotiatedPrice happened with no winning entry.",
                ClickStep(act, result, after));
        }

        if (result != MerchantBargainAttemptDisposition.PassThrough)
        {
            return Outcome.Property(
                $"RegisterAttempt returned {result}, which this grammar does not produce from an idle session.",
                ClickStep(act, result, after));
        }

        int expected = counting ? Count(before, act.Entry) + 1 : Count(before, act.Entry);
        if (Count(after, act.Entry) != expected ||
            Count(after, 1 - act.Entry) != Count(before, 1 - act.Entry) ||
            after.Fight || after.Consumed || after.Winner >= 0)
        {
            return Outcome.Property(
                counting
                    ? "A stocked eligible click before the trigger did not record exactly one attempt."
                    : "An unstocked or ineligible click changed the attempt count, the fight, or the offer.",
                ClickStep(act, result, after));
        }

        return Outcome.Ok(after, ClickStep(act, result, after));
    }

    private static Outcome ApplyLoss(MerchantBargainSession<object> session, Snap before)
    {
        session.MarkFightLost();
        session.EndFight();
        Snap after = before.Read(session, Entries);
        if (!after.Consumed || after.Fight || after.Winner >= 0 || after.Price is not null ||
            after.C0 != before.C0 || after.C1 != before.C1)
        {
            return Outcome.Property(
                "MarkFightLost(); EndFight() did not consume the session, clear both the winning entry and the negotiated price, and leave the attempt counts in place.",
                Step("MarkFightLost(); EndFight()", after));
        }

        Coverage["LossConsumes"] = true;
        after = after with { PurchaseArmed = false };
        return Outcome.Ok(after, Step("MarkFightLost(); EndFight()", after));
    }

    private static Outcome ApplyMarkWon(MerchantBargainSession<object> session, Snap before, int? price)
    {
        if (price is not int negotiated)
            return Outcome.HarnessError("MarkFightWon was scheduled without a negotiated price.");
        object entry = Entries[before.FightEntry];
        session.MarkFightWon(entry, negotiated);
        Snap after = before.Read(session, Entries);
        if (!after.Fight || after.Consumed || after.Winner != before.FightEntry || after.Price != negotiated ||
            after.C0 != before.C0 || after.C1 != before.C1)
        {
            return Outcome.Property(
                $"MarkFightWon did not keep the fight open and store {EntryName(before.FightEntry)} at price {price}.",
                Step($"MarkFightWon({EntryName(before.FightEntry)}, negotiatedPrice: {price})", after));
        }

        if (price == 0)
            Coverage["StoredPriceZero"] = true;
        if (price == 81)
            Coverage["StoredPricePositive"] = true;
        return Outcome.Ok(after, Step($"MarkFightWon({EntryName(before.FightEntry)}, negotiatedPrice: {price})", after));
    }

    private static Outcome ApplyPurchaseSuccess(MerchantBargainSession<object> session, Snap before, bool endFight)
    {
        session.MarkPurchaseSucceeded();
        if (endFight)
            session.EndFight();
        Snap after = before.Read(session, Entries);
        string call = endFight
            ? "MarkPurchaseSucceeded(); EndFight()"
            : "MarkPurchaseSucceeded()";
        if (!after.Consumed || after.Fight || after.Winner >= 0 || after.Price is not null ||
            after.C0 != before.C0 || after.C1 != before.C1)
        {
            return Outcome.Property(
                call + " did not consume the session and clear both the winning entry and the negotiated price.",
                Step(call, after));
        }

        Coverage[endFight ? "FightPurchaseConsumes" : "RetryPurchaseConsumes"] = true;
        after = after with { PurchaseArmed = false };
        return Outcome.Ok(after, Step(call, after));
    }

    private static Outcome ApplyPurchaseFail(MerchantBargainSession<object> session, Snap before)
    {
        session.EndFight();
        Snap after = before.Read(session, Entries);
        if (after.Fight || after.Consumed || after.Winner != before.Winner || after.Price != before.Price ||
            after.C0 != before.C0 || after.C1 != before.C1)
        {
            return Outcome.Property(
                "A failed negotiated purchase must end the fight and leave that same offer in place.",
                Step("EndFight() after the negotiated purchase returned false", after));
        }

        Coverage["FailedPurchaseKeepsOffer"] = true;
        after = after with { PurchaseArmed = false };
        return Outcome.Ok(after, Step("EndFight() after the negotiated purchase returned false", after));
    }

    private static Outcome ApplyErrorReset(
        MerchantBargainSession<object> session,
        Snap before,
        int trigger,
        bool threwAfterWin)
    {
        int entry = before.FightEntry;
        int otherBefore = Count(before, 1 - entry);
        bool consumedBefore = before.Consumed;
        session.ResetFightAfterError(Entries[entry]);
        session.EndFight();
        Snap after = before.Read(session, Entries);
        string call = $"ResetFightAfterError({EntryName(entry)}); EndFight()";
        if (after.Fight || after.Winner >= 0 || after.Price is not null || after.Consumed != consumedBefore ||
            Count(after, entry) != trigger - 1 || Count(after, 1 - entry) != otherBefore)
        {
            return Outcome.Property(
                call + " did not clear both the winning entry and the negotiated price, and leave that entry one eligible click below the trigger.",
                Step(call, after));
        }

        Coverage[threwAfterWin ? "PurchaseThrowClearsOffer" : "ErrorReset"] = true;
        after = after with { PurchaseArmed = false, FightEntry = entry };
        return Outcome.Ok(after, Step(call, after));
    }

    private static string? SameSession(Snap before, Snap after)
    {
        if (before.Consumed != after.Consumed)
            return "Consumed";
        if (before.Fight != after.Fight)
            return "FightInProgress";
        if (before.Winner != after.Winner || before.Price != after.Price)
            return "the offer";
        if (before.C0 != after.C0 || before.C1 != after.C1)
            return "attempt counts";
        return null;
    }

    private static (MerchantBargainSession<object> Session, Snap Snap) Load(int index)
    {
        var acts = new List<Act>();
        for (int i = index; i >= 0 && Nodes[i].Parent >= 0; i = Nodes[i].Parent)
            acts.Add(Nodes[i].Act);
        acts.Reverse();
        var session = new MerchantBargainSession<object>();
        Snap snap = Snap.Initial;
        foreach (Act act in acts)
        {
            Outcome outcome = Apply(session, snap, act, MerchantBargainRules.TriggerAttempt);
            if (outcome.Kind != OutcomeKind.Ok)
                throw new InvalidOperationException("Replay of an accepted step failed: " + outcome.Detail);
            snap = outcome.Snap;
        }

        return (session, snap);
    }

    private static MerchantBargainSession<object> Fork(MerchantBargainSession<object> source)
    {
        // Fork is only so each action starts from the same object. The action
        // itself still runs the real methods. Replay checks that the fork matches.
        var copy = new MerchantBargainSession<object>();
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        foreach (var field in source.GetType().GetFields(flags))
        {
            object? value = field.GetValue(source);
            if (field.Name == "_eligibleAttemptCounts")
            {
                var counts = (Dictionary<object, int>)value!;
                field.SetValue(copy, new Dictionary<object, int>(counts, ReferenceEqualityComparer.Instance));
                continue;
            }

            if (value is not null && !field.FieldType.IsValueType && field.FieldType != typeof(string))
            {
                bool entryReference = field.Name.Contains("WinningEntry", StringComparison.Ordinal);
                if (!entryReference)
                    throw new InvalidOperationException($"Harness cannot fork field {field.Name}.");
            }

            field.SetValue(copy, value);
        }

        return copy;
    }

    private static int PropertyFail(string detail, IReadOnlyList<string> steps)
    {
        Console.WriteLine("FAIL");
        Console.WriteLine(detail);
        Console.WriteLine("Replay these calls on MerchantBargainSession<object>. " +
                          "If one cannot happen in MerchantBargainManager or in RegisterAttempt, the harness is wrong.");
        for (int i = 0; i < steps.Count; i++)
            Console.WriteLine($"{i + 1}. {steps[i]}");
        return 1;
    }

    private static int Harness(string detail)
    {
        Console.WriteLine("HARNESS ERROR");
        Console.WriteLine(detail);
        return 2;
    }

    private static string ClickStep(Act act, MerchantBargainAttemptDisposition result, Snap after) =>
        Step(
            $"RegisterAttempt({EntryName(act.Entry)}, isStocked: {Bool(act.Stocked)}, isEligible: {Bool(act.Eligible)}) returned {result}",
            after);

    private static string Bool(bool value) => value ? "true" : "false";

    private static string Step(string call, Snap after) => $"{call}. {after}";

    private static int Count(Snap snap, int entry) => entry == 0 ? snap.C0 : snap.C1;

    private static string EntryName(int entry) => entry == 0 ? "relic" : entry == 1 ? "card" : "none";

    private static IEnumerable<Node> Trace(int index)
    {
        var nodes = new List<Node>();
        for (int i = index; i >= 0; i = Nodes[i].Parent)
            nodes.Add(Nodes[i]);
        nodes.Reverse();
        return nodes;
    }

    private enum ActKind
    {
        None,
        Click,
        ResolveError,
        ResolveLoss,
        MarkWon,
        FightPurchaseOk,
        FightPurchaseFail,
        PurchaseThrow,
        RetryPurchaseOk,
    }

    private enum OutcomeKind
    {
        Ok,
        Property,
        Harness,
    }

    private readonly record struct Act(ActKind Kind, int Entry, bool Stocked, bool Eligible, int? Price)
    {
        public static Act None => new(ActKind.None, -1, false, false, 0);
    }

    private readonly record struct Node(int Parent, Act Act, string Step);

    private readonly record struct Outcome(OutcomeKind Kind, Snap Snap, string Detail, string Step)
    {
        public static Outcome Ok(Snap snap, string step) => new(OutcomeKind.Ok, snap, "", step);

        public static Outcome Property(string detail, string step) =>
            new(OutcomeKind.Property, Snap.Initial, detail, step);

        public static Outcome HarnessError(string detail) =>
            new(OutcomeKind.Harness, Snap.Initial, detail, "");
    }

    private readonly record struct Snap(
        bool Consumed,
        bool Fight,
        int Winner,
        int? Price,
        int C0,
        int C1,
        int FightEntry,
        bool PurchaseArmed)
    {
        public static Snap Initial => new(false, false, -1, null, 0, 0, -1, false);

        public Snap Read(MerchantBargainSession<object> session, object[] entries)
        {
            // WinningPrice is kept even when WinningEntry is null. Clearing only
            // the entry must stay visible; do not turn a leftover price into "no offer".
            int winner = session.WinningEntry is null
                ? -1
                : ReferenceEquals(session.WinningEntry, entries[0]) ? 0 :
                    ReferenceEquals(session.WinningEntry, entries[1]) ? 1 : 99;

            return new Snap(
                session.Consumed,
                session.FightInProgress,
                winner,
                session.WinningPrice,
                session.GetEligibleAttemptCount(entries[0]),
                session.GetEligibleAttemptCount(entries[1]),
                FightEntry,
                PurchaseArmed);
        }

        public override string ToString()
        {
            string who = Winner < 0 ? "none" : Winner == 0 ? "relic" : Winner == 1 ? "card" : "unknown";
            string price = Price is null ? "none" : Price.Value.ToString();
            string fighter = FightEntry < 0 ? "none" : FightEntry == 0 ? "relic" : "card";
            return $"Now FightInProgress={Fight}, Consumed={Consumed}, winningEntry={who}, winningPrice={price}, " +
                   $"attempts relic={C0} card={C1}, fightEntry={fighter}.";
        }
    }
}
