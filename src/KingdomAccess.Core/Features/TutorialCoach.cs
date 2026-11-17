using KingdomAccess.Game;
using KingdomAccess.Localization;
using UnityEngine;
using SpeechOut = KingdomAccess.Speech.Speech;

namespace KingdomAccess.Features;

/// <summary>
/// Help around the starting tutorial, for players who discover the game and the mod together
/// (full tutorial help only, each part has its setting):
/// a short lesson before the first step (walk, run, follow the beep, pay), which can be skipped;
/// progress marks on the way ("getting closer", "wrong way"); and an explanation of what to
/// press when nothing has moved forward for a while.
/// </summary>
internal static class TutorialCoach
{
    private enum Lesson { None, Walk, Run, Beacon, Pay }

    private const float LessonRepeat = 25f;
    private const float FarStart = 16f, WrongWayMargin = 8f, WrongWayEvery = 12f;
    private const int MaxReminders = 3;

    private static Lesson _lesson;
    private static float _lessonX, _lessonBest, _nextLessonSpeech, _lessonEnd, _lessonHeard;
    private static bool _lessonPad;

    private static string _step;
    private static float _start, _best, _idle, _nextWrongWay;
    private static bool _halfSaid;
    private static int _reminders;

    /// <summary>The lesson is running: the first instruction waits for its end.</summary>
    public static bool LessonActive => _lesson != Lesson.None;

    /// <summary>The beep stays silent until the lesson has explained it.</summary>
    public static bool HoldBeacon => _lesson is Lesson.Walk or Lesson.Run;

    public static void Reset() { _lesson = Lesson.None; _step = null; }

    // ---------- Lesson ----------

    /// <summary>Starts the lesson if it is wanted and the first target is far enough to practise.</summary>
    public static bool TryStartLesson(Player player, AccessSettings s, float now)
    {
        if (!s.TutorialFull || !s.TutorialLesson || _lesson != Lesson.None) return false;
        var (target, _) = TutorialNarrator.StepTarget(player);
        if (target == null) return false;
        float dx = target.transform.position.x - GameState.PlayerX(player);
        if (Mathf.Abs(dx) < 25f) return false;
        TutorialNarrator.Log?.Info("[Tutorial] lesson started");
        Enter(Lesson.Walk, player, dx, now);
        return true;
    }

    /// <summary>The tutorial shortcut skips the lesson. True if a lesson was running.</summary>
    public static bool SkipLesson()
    {
        if (_lesson == Lesson.None) return false;
        SpeechOut.Say(Loc.T("tutorial.lesson.skipped"), true);
        EndLesson("skipped");
        return true;
    }

    /// <summary>Given once: the setting is switched off, and can be switched on again in the menu.</summary>
    private static void EndLesson(string how)
    {
        _lesson = Lesson.None;
        TutorialNarrator.Log?.Info($"[Tutorial] lesson {how}");
        var store = AccessMod.SettingsStore;
        if (store == null) return;
        foreach (var setting in store.Settings)
            if (setting.Key == "TutorialLesson") { setting.Set(false); AccessMod.ReloadSettings(); return; }
    }

    private static void Enter(Lesson lesson, Player player, float dx, float now)
    {
        _lesson = lesson;
        _lessonX = GameState.PlayerX(player);
        _lessonBest = Mathf.Abs(dx);
        _nextLessonSpeech = now + LessonRepeat;
        SpeakLesson(dx, now);
        if (lesson == Lesson.Pay) _lessonEnd = now + 9f;
    }

    private static void SpeakLesson(float dx, float now)
    {
        _lessonPad = Gamepad.InUse;
        string text = _lesson switch
        {
            Lesson.Walk => Loc.T("tutorial.lesson.walk", AccessMod.KeyName("TutorialHint"), Loc.T("tutorial.how.walk", Way(dx))),
            Lesson.Run => Loc.T("tutorial.lesson.run", Way(dx)),
            Lesson.Beacon => Loc.T("tutorial.lesson.beacon"),
            Lesson.Pay => Loc.T("tutorial.lesson.pay"),
            _ => null
        };
        SpeechOut.Say(text, true);
        // Already walking or running when a stage starts must not cut its explanation short.
        _lessonHeard = now + Mathf.Clamp((text?.Length ?? 0) / 14f, 3f, 10f);
    }

    private static void TickLesson(Player player, AccessSettings s, float dx, float now)
    {
        float d = Mathf.Abs(dx);
        // The player took the other device: same explanation, with its own keys or buttons.
        if (_lesson != Lesson.Pay && _lessonPad != Gamepad.InUse) { SpeakLesson(dx, now); return; }
        if (now < _lessonHeard) return;
        // Near the target there is no room left to practise, but running is always explained.
        if (d < 8f && _lesson is Lesson.Run or Lesson.Beacon) { Enter(Lesson.Pay, player, dx, now); return; }
        switch (_lesson)
        {
            case Lesson.Walk when Mathf.Abs(GameState.PlayerX(player) - _lessonX) >= 3f:
                Enter(Lesson.Run, player, dx, now);
                return;
            case Lesson.Run when PassingAnnouncer.IsRunning(player):
                Enter(s.TutorialBeacon && !ItemBeacon.AllOff ? Lesson.Beacon : Lesson.Pay, player, dx, now);
                return;
            case Lesson.Beacon when d <= _lessonBest - 12f:
                Enter(Lesson.Pay, player, dx, now);
                return;
            case Lesson.Pay:
                if (now >= _lessonEnd) EndLesson("done");
                return;
        }
        if (now >= _nextLessonSpeech) { _nextLessonSpeech = now + LessonRepeat; SpeakLesson(dx, now); }
    }

    // ---------- Progress and help when stuck ----------

    /// <summary>Called every frame while the game runs (not paused, no mod menu open).</summary>
    public static void Tick(Player player, AccessSettings s, float now, float dt)
    {
        if (!s.TutorialFull) { _lesson = Lesson.None; _step = null; return; }
        var (target, step) = TutorialNarrator.StepTarget(player);
        if (target == null || step == null) { _lesson = Lesson.None; _step = null; return; }
        float dx = target.transform.position.x - GameState.PlayerX(player);
        float d = Mathf.Abs(dx);

        if (LessonActive)
        {
            if (!TutorialNarrator.IsFirstStep(step)) _lesson = Lesson.None;
            else { TickLesson(player, s, dx, now); return; }
        }
        if (!TutorialNarrator.IsIntroStep(step)) { _step = null; return; }

        if (step != _step)
        {
            _step = step;
            _start = _best = d;
            _idle = 0f;
            _halfSaid = false;
            _reminders = 0;
            _nextWrongWay = 0f;
            return;
        }
        if (!TutorialNarrator.InstructionGiven(step)) return;

        if (d <= _best - 1f) { _best = d; _idle = 0f; }
        else _idle += dt;

        if (s.TutorialProgress && !AutoWalk.Active) TickProgress(player, dx, d, now);

        if (s.TutorialStuckHelp && _reminders < MaxReminders && !AutoWalk.Active
            && _idle >= Mathf.Max(5f, s.TutorialStuckDelay) * (1 << _reminders))
        {
            _reminders++;
            _idle = 0f;
            _best = d; // walking back towards the target counts as progress again
            TutorialNarrator.Log?.Info($"[Tutorial] stuck on {step}, distance {d:0.0}, reminder {_reminders}");
            SpeechOut.Say(Loc.T("tutorial.stuck") + ". " + TutorialNarrator.WhatToDo(player), false);
        }
    }

    private static void TickProgress(Player player, float dx, float d, float now)
    {
        if (!_halfSaid && _start >= FarStart && d <= _start * 0.5f && d > 8f)
        {
            _halfSaid = true;
            SpeechOut.Say(Loc.T("tutorial.closer", Directions.DistanceSide(dx)), false);
        }
        else if (d >= _best + WrongWayMargin && now >= _nextWrongWay && MovingAway(player, dx))
        {
            _nextWrongWay = now + WrongWayEvery;
            SpeechOut.Say(Loc.T("tutorial.wrongway", Directions.DistanceSide(dx)), false);
        }
        _lastX = GameState.PlayerX(player);
    }

    private static float _lastX;

    private static bool MovingAway(Player player, float dx)
    {
        float moved = GameState.PlayerX(player) - _lastX;
        return Mathf.Abs(moved) > 0.001f && Mathf.Sign(moved) != Mathf.Sign(dx);
    }

    // ---------- What to press ----------

    /// <summary>The arrow to press, or the side to push the stick to (texts ending in ".pad").</summary>
    private static string Way(float dx) =>
        Gamepad.InUse ? Directions.Side(dx) : Loc.T(dx < 0 ? "key.leftarrow" : "key.rightarrow");

    /// <summary>How to go to a target on that side, with how to run when it is far.</summary>
    public static string HowToMove(float dx, bool run) => Loc.T(run ? "tutorial.how.move" : "tutorial.how.walk", Way(dx));
}
