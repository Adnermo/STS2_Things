using STS2_Things.Audio;
using Cue = STS2_Things.Audio.DepthsMusicSequence.Cue;
using State = STS2_Things.Audio.DepthsMusicSequence.State;

int assertions = 0;
void Check(bool condition, string text)
{
    assertions++;
    if (!condition) throw new Exception(text);
}
var output = new Output();
var sequence = new DepthsMusicSequence(output);
sequence.Change(State.Explore);
sequence.Advance(2);
Check(output.Starts.Count(x => x == Cue.Chapter) == 1, "chapter starts once");
foreach (var state in new[] { State.Event, State.Explore, State.Event, State.Combat, State.CombatEnd })
{
    sequence.Change(state, newRoom: true);
    for (int frame = 0; frame < 300; frame++)
    {
        sequence.Advance(1.0 / 60);
        Check(Math.Abs(output.Weights.Sum() - 1) < 1e-10, "complementary chapter gains");
        if (frame == 20) sequence.Change(state); // repeated native update is idempotent
    }
}
Check(output.Starts.Count(x => x == Cue.Chapter) == 1, "room changes never restart chapter");
sequence.Change(State.Rest, true); sequence.Advance(3);
Check(output.Weights.Sum() == 0 && output.Playing.Contains(Cue.Chapter), "campfire keeps silent chapter clock");
sequence.Change(State.Event, true); sequence.Advance(2);
Check(output.Starts.Count(x => x == Cue.Chapter) == 1, "return from campfire keeps position");
sequence.Change(State.Elite, true); sequence.Advance(.2);
sequence.Change(State.Elite); sequence.Advance(1.9);
Check(output.Starts.Count(x => x == Cue.Entry) == 1 && output.Playing.Contains(Cue.Phase1), "entry body overlap, no repeated entry");
sequence.Change(State.ElitePhase2); sequence.Advance(.3);
sequence.Change(State.Elite); sequence.Change(State.ElitePhase2);
sequence.Advance(4);
Check(output.Starts.Count(x => x == Cue.Bridge) == 1 && output.Playing.Contains(Cue.Phase2), "phase two remains latched");
sequence.Change(State.CombatEnd); sequence.Advance(2);
sequence.Change(State.CombatEnd); sequence.Advance(1.1);
Check(!output.Playing.Contains(Cue.Phase2), "three second elite fade ends");
int before = output.Starts.Count(x => x == Cue.Chapter);
sequence.Advance(.6);
Check(output.Starts.Count(x => x == Cue.Chapter) == before + 1, "elite restarts chapter after 3.6s");
sequence.Change(State.CombatEnd); sequence.Advance(10);
Check(output.Starts.Count(x => x == Cue.Chapter) == before + 1, "repeat victory cannot restart exploration");
sequence.Change(State.Event, true); sequence.Advance(2);
Check(output.Starts.Count(x => x == Cue.Chapter) == before + 1, "next room retains chapter already resumed after elite");
sequence.Change(State.Elite, true); sequence.Advance(.1);
sequence.Change(State.CombatEnd); sequence.Advance(1);
sequence.Change(State.Combat, true); sequence.Advance(6);
Check(sequence.Current == State.Combat && output.Weights[1] == 1, "next room cancels delayed exploration");
int phases = output.Starts.Count(x => x == Cue.Phase1);
Check(phases == 1, "victory during entry cancels phase1");
sequence.Change(State.Elite, true); sequence.Advance(3);
sequence.Change(State.ElitePhase2); sequence.Advance(.2);
sequence.Change(State.CombatEnd); sequence.Advance(6);
Check(output.Starts.Count(x => x == Cue.Phase2) == 1, "victory during bridge cancels phase2");
sequence.Stop();
sequence.Change(State.Explore, true, intro: true); sequence.Advance(1);
sequence.Change(State.Combat, true); sequence.Advance(30);
Check(sequence.Current == State.Combat && !output.Playing.Contains(Cue.Intro), "combat interrupts intro permanently");
sequence.Change(State.Elite, true); sequence.Advance(.1); sequence.Stop(); sequence.Advance(30);
Check(output.Playing.Count == 0, "stop cancels pending cues");
sequence.Change(State.Explore); sequence.Advance(2);
sequence.Change(State.Combat); sequence.Advance(.37);
sequence.Change(State.Event); sequence.Advance(.19);
Check(Math.Abs(output.Weights.Sum() - 1) < 1e-10, "interrupted crossfade stays complementary");
Console.WriteLine($"PASS: {assertions} assertions (routing sequence, cancellation, envelopes)");

sealed class Output : IDepthsMusicOutput
{
    public readonly List<Cue> Starts = [];
    public readonly HashSet<Cue> Playing = [];
    public readonly double[] Weights = new double[3];
    public void Start(Cue cue, double offset) { Starts.Add(cue); Playing.Add(cue); }
    public void Stop(Cue cue) => Playing.Remove(cue);
    public void Gain(Cue cue, double gain) { }
    public void ChapterGain(int index, double gain) => Weights[index] = gain;
}
