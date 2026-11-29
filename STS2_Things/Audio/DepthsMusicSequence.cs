using System;

namespace STS2_Things.Audio;

/// <summary>Presentation-only sequencing. Room/phase decisions remain with the native controller.</summary>
internal sealed class DepthsMusicSequence(IDepthsMusicOutput output)
{
    internal enum State { Stopped, Intro, Explore, Event, Combat, CombatEnd, Rest, Delegated, Elite, ElitePhase2, EliteEnding }
    internal enum Cue { Chapter, Intro, Entry, Phase1, Bridge, Phase2 }
    internal State Current { get; private set; } = State.Stopped;
    private readonly Envelope[] _chapter = [new(), new(), new()];
    private readonly Envelope[] _cue = [new(), new(), new(), new(), new(), new()];
    private double _now;
    private double _phaseAt = double.PositiveInfinity;
    private double _resumeAt = double.PositiveInfinity;
    private bool _chapterStarted;
    private bool _phaseStarted;
    private bool _secondPhase;
    private bool _eliteRoom;
    private bool _eliteChapterResumed;
    internal const double EntryBody = 99310.0 / 48000;
    internal const double BridgeBody = 198621.0 / 48000;
    internal const double IntroBody = 1097143.0 / 48000;

    internal void Stop()
    {
        _phaseAt = _resumeAt = double.PositiveInfinity;
        foreach (Cue c in Enum.GetValues<Cue>()) output.Stop(c);
        foreach (Envelope e in _chapter) e.Set(0, _now, 0);
        foreach (Envelope e in _cue) e.Set(0, _now, 0);
        _chapterStarted = _phaseStarted = _secondPhase = _eliteRoom = _eliteChapterResumed = false;
        Current = State.Stopped;
    }

    internal void Change(State state, bool newRoom = false, bool intro = false)
    {
        if (newRoom)
        {
            _secondPhase = false;
            if (_eliteRoom)
            {
                CancelElite();
                if (!_eliteChapterResumed)
                {
                    _chapterStarted = false;
                    output.Stop(Cue.Chapter);
                }
            }
            _eliteRoom = false;
        }
        if (state == State.Elite && _secondPhase && !newRoom) return;
        if (state == State.CombatEnd && _eliteRoom)
        {
            if (Current == State.EliteEnding) return;
            _phaseAt = double.PositiveInfinity;
            _resumeAt = _now + 3.6;
            FadeElite(3);
            Current = State.EliteEnding;
            return;
        }
        if (state == Current && !newRoom) return;
        if (Current == State.Intro && state == State.Explore && !newRoom) return;
        _phaseAt = _resumeAt = double.PositiveInfinity;
        if (state is not (State.Elite or State.ElitePhase2))
        {
            CancelElite();
            _cue[(int)Cue.Intro].Set(0, _now, .8);
        }
        State previous = Current;
        Current = state;
        if (intro && state == State.Explore)
        {
            Current = State.Intro;
            Start(Cue.Intro);
            _phaseAt = _now + IntroBody;
            return;
        }
        switch (state)
        {
            case State.Elite:
                _eliteRoom = true;
                _eliteChapterResumed = false;
                _secondPhase = false;
                Chapter(-1, .8);
                Start(Cue.Entry);
                _phaseAt = _now + EntryBody;
                _phaseStarted = false;
                break;
            case State.ElitePhase2:
                if (_secondPhase) return;
                _eliteRoom = _secondPhase = true;
                _eliteChapterResumed = false;
                Chapter(-1, .8);
                _cue[(int)Cue.Entry].Set(0, _now, .6);
                _cue[(int)Cue.Phase1].Set(0, _now, .6);
                Start(Cue.Bridge);
                _phaseAt = _now + BridgeBody;
                _phaseStarted = false;
                break;
            case State.Rest: EnsureChapter(); Chapter(-1, 2); break;
            case State.Delegated: EnsureChapter(); Chapter(-1, .8); break;
            case State.Explore: EnsureChapter(); Chapter(0, previous == State.Rest ? 1.5 : 2); break;
            case State.Event: EnsureChapter(); Chapter(2, 2); break;
            case State.Combat: EnsureChapter(); Chapter(1, 1.2); break;
            case State.CombatEnd: EnsureChapter(); Chapter(0, 4); break;
            case State.Stopped: Stop(); break;
        }
    }

    internal void Advance(double seconds)
    {
        _now += Math.Max(0, seconds);
        if (_now >= _phaseAt)
        {
            double late = _now - _phaseAt;
            _phaseAt = double.PositiveInfinity;
            if (Current == State.Intro)
            {
                EnsureChapter(late);
                Chapter(0, .8);
                Current = State.Explore;
            }
            else if (Current is State.Elite or State.ElitePhase2)
            {
                Start(Current == State.Elite ? Cue.Phase1 : Cue.Phase2, late);
                _phaseStarted = true;
            }
        }
        if (_now >= _resumeAt)
        {
            double late = _now - _resumeAt;
            _resumeAt = double.PositiveInfinity;
            CancelElite();
            output.Stop(Cue.Chapter);
            _chapterStarted = false;
            EnsureChapter(late);
            _eliteChapterResumed = true;
            Chapter(0, .8);
            // Retain EliteEnding until the room changes: repeated Progress=7 must not restart it.
        }
        for (int i = 0; i < 3; i++) output.ChapterGain(i, _chapter[i].At(_now));
        for (int i = 1; i < _cue.Length; i++)
        {
            double gain = _cue[i].At(_now);
            output.Gain((Cue)i, gain);
            if (gain == 0 && _cue[i].Target == 0) output.Stop((Cue)i);
        }
        // Chapter remains running at zero gain, including campfire/merchant/custom music.
        if (_phaseStarted && (Current is State.Elite or State.ElitePhase2) && _chapterStarted)
        {
            output.Stop(Cue.Chapter);
            _chapterStarted = false;
        }
    }

    private void EnsureChapter(double offset = 0)
    {
        if (_chapterStarted) return;
        output.Start(Cue.Chapter, offset);
        _chapterStarted = true;
    }
    private void Start(Cue cue, double offset = 0)
    {
        _cue[(int)cue].Set(1, _now, 0);
        output.Start(cue, offset);
    }
    private void Chapter(int index, double seconds)
    {
        for (int i = 0; i < 3; i++) _chapter[i].Set(i == index ? 1 : 0, _now, seconds);
    }
    private void FadeElite(double seconds)
    {
        foreach (Cue c in new[] { Cue.Entry, Cue.Phase1, Cue.Bridge, Cue.Phase2 })
            _cue[(int)c].Set(0, _now, seconds);
    }
    private void CancelElite()
    {
        FadeElite(.5);
        _phaseStarted = false;
    }

    private sealed class Envelope
    {
        private double _from, _start, _duration;
        internal double Target { get; private set; }
        internal double At(double now)
        {
            if (_duration <= 0 || now >= _start + _duration) return Target;
            double t = Math.Clamp((now - _start) / _duration, 0, 1);
            return _from + (Target - _from) * (.5 - .5 * Math.Cos(Math.PI * t));
        }
        internal void Set(double target, double now, double seconds)
        {
            _from = At(now); Target = target; _start = now; _duration = seconds;
        }
    }
}

internal interface IDepthsMusicOutput
{
    void Start(DepthsMusicSequence.Cue cue, double offset);
    void Stop(DepthsMusicSequence.Cue cue);
    void Gain(DepthsMusicSequence.Cue cue, double gain);
    void ChapterGain(int index, double gain);
}
