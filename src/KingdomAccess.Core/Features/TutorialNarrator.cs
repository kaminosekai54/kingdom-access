using System.Collections.Generic;
using System.Text.RegularExpressions;
using KingdomAccess.Game;
using KingdomAccess.Localization;
using KingdomAccess.Speech;
using UnityEngine;
using SpeechOut = KingdomAccess.Speech.Speech;

namespace KingdomAccess.Features;

/// <summary>
/// Tutorial: a ghost shows an action (key pictogram) and a place on screen,
/// often without text. Each new hint is announced (text translated by the game if any,
/// otherwise the expected action) with where the ghost is. The TutorialHint shortcut repeats it.
/// </summary>
internal static class TutorialNarrator
{
    private static float _nextScan;
    private static Ghost _ghost;
    private static string _lastHintName;
    private static string _lastText;

    internal static IModLog Log;

    public static void Reset()
    {
        _ghost = null; _lastHintName = null; _lastText = null; _beaconHint = null;
        _step = null; _stepTarget = null; _introUntil = 0f; _speakUntil = 0f; _lastIntro = null;
        TutorialCoach.Reset();
    }

    // ---------- Quiet tutorial and useful keys ----------

    /// <summary>
    /// Steps of the starting tutorial, with the mod shortcut worth learning at that moment
    /// (walking to the target is suggested as well when it is far).
    /// </summary>
    private static readonly Dictionary<string, string> IntroSteps = new()
    {
        ["GoToCampfire"] = "TutorialHint",
        ["PromoteBeggar"] = "Wallet",
        ["BuyBow"] = "TargetDetails",
        ["BuyBowGreece"] = "TargetDetails",
        ["Tutorial_1026_WaitForHunting"] = "Wallet",
        ["Tutorial_1026_WaitForHuntingGreece"] = "Wallet",
        ["BuyHammer"] = "Radar",
        ["Tutorial_1046_WaitForWorker"] = "Census",
        ["BuildWall"] = "Compass",
        ["Tutorial_1065_BuildWallWaiting"] = "Time",
        ["Run"] = "RunToBase",
        ["CutTree"] = "NextCategory",
        ["Tutorial_1080_CutTreeWaiting"] = "RunToBase",
        ["PromoteBeggar2"] = "Census",
        ["BuyBow2"] = "Wallet",
        ["BuyBowGreece2"] = "Wallet",
        ["TutorialEnd"] = "Help",
    };

    /// <summary>A step left aside for this long no longer keeps the other announcements back.</summary>
    private const float QuietPerStep = 180f;
    private static float _introUntil, _speakUntil;

    /// <summary>
    /// True during the starting tutorial (setting QuietTutorial): announcements that do not help
    /// with the current step are held back. Danger alerts are never concerned.
    /// </summary>
    public static bool Quiet => Time.unscaledTime < _introUntil;

    /// <summary>True while a new instruction is probably still being spoken: do not cut it.</summary>
    public static bool Speaking => Time.unscaledTime < _speakUntil;

    /// <summary>True if this object is the one the current step is about.</summary>
    public static bool IsStepTarget(Component c)
    {
        var ghost = CurrentGhost;
        return ghost != null && c != null && _stepTarget != null && c.gameObject.Pointer == _stepTarget.gameObject.Pointer;
    }

    // Current step: its target is kept until the step changes or the object disappears, so that
    // the guidance does not jump from one wall or tree to another while the player moves.
    private static string _step;
    private static float _stepSince;
    private static Component _stepTarget;

    private static (Component target, string text) Current(Player player, Ghost ghost, GhostHintData data)
    {
        if (data.name != _step) { _step = data.name; _stepSince = Time.unscaledTime; _stepTarget = null; }
        var kept = _stepTarget != null && _stepTarget.gameObject.activeInHierarchy ? _stepTarget.TryCast<Payable>() : null;
        if (kept != null) return (kept, StepPayText(player, data, kept));
        var g = Guidance(player, ghost, data);
        _stepTarget = g.target;
        return g;
    }

    /// <summary>Target and name of the step in progress (target null when there is nothing to reach).</summary>
    public static (Component target, string step) StepTarget(Player player)
    {
        var ghost = CurrentGhost;
        var data = ghost != null ? HintData(ghost) : null;
        return data == null || player == null ? (null, null) : (Current(player, ghost, data).target, data.name);
    }

    public static bool IsIntroStep(string step) => step != null && IntroSteps.ContainsKey(step);
    public static bool IsFirstStep(string step) => step == "GoToCampfire";
    /// <summary>True once the instruction of this step has been spoken.</summary>
    public static bool InstructionGiven(string step) => step != null && step == _lastHintName;

    /// <summary>
    /// Where the walk shortcuts go during a tutorial step, unless the player chose an item in a
    /// list since the step began. Null without a step or when there is nothing to reach.
    /// </summary>
    public static (Component target, string name) WalkTarget(Player player)
    {
        var ghost = CurrentGhost;
        var data = ghost != null ? HintData(ghost) : null;
        if (data == null || player == null) return (null, null);
        var g = Current(player, ghost, data);
        if (g.target == null) return (null, null);
        // Later hints of the game never replace an item already chosen.
        if (IsIntroStep(data.name) ? ListNav.LastUsed > _stepSince : ListNav.SelectedTarget != null) return (null, null);
        var pay = g.target.TryCast<Payable>();
        string name = pay != null ? ObjectNames.Identify(pay).Name
                    : g.target.TryCast<Ghost>() != null ? Loc.T("tutorial.ghost") : g.text;
        return (g.target, name);
    }

    // ---------- Clear guidance and audio beacon ----------

    private const float NearDistance = 8f, OnDistance = 1.5f, RearmDistance = 12f;
    private static float _nextBeep, _nextGuide;
    private static string _beaconHint;
    private static bool _nearSaid, _onSaid, _beepLogged;
    private static Component _guideTarget;
    private static string _guideText;

    /// <summary>
    /// What to do now, said plainly, and the object it concerns: coins to pick up, a vagrant to
    /// throw a coin at, the object to pay (with its action), otherwise the ghost to follow.
    /// </summary>
    public static (Component target, string text) Guidance(Player player, Ghost ghost, GhostHintData data)
    {
        float px = GameState.PlayerX(player);
        string name = (data.name ?? "").ToLowerInvariant();
        string glyph = "";
        try { glyph = data.glyphAction.ToString(); } catch { }

        // 0) Steps without a place to reach: waiting for the subjects, end of the tutorial, or an
        // action done anywhere. No target, so no beacon towards an unrelated object.
        if (Has(name, "wait")) return (null, Loc.T("tutorial.do.wait"));
        if (name == "tutorialend") return (null, null);
        if (glyph is "Run" or "TriggerRulerAbility" or "SkipIntro" or "Cancel") return (null, ActionText(data));

        // 1) The object the game's camera looks at for this step (its tag).
        try
        {
            string tag = data.cameraTargetTag;
            if (!string.IsNullOrEmpty(tag) && tag != "Untagged")
            {
                GameObject best = null;
                float bestD = float.MaxValue;
                foreach (var go in GameObject.FindGameObjectsWithTag(tag))
                {
                    if (go == null || !go.activeInHierarchy) continue;
                    float d = Mathf.Abs(go.transform.position.x - px);
                    if (d < bestD) { bestD = d; best = go; }
                }
                if (best != null)
                {
                    var pay = best.GetComponent<Payable>() ?? best.GetComponentInChildren<Payable>();
                    if (pay != null) return (pay, StepPayText(player, data, pay));
                    return (best.transform, Loc.T("tutorial.do.goto", ObjectNames.Identify(best.transform).Name));
                }
            }
        }
        catch { }

        // 2) The object to pay, designated by the game itself (wall foundation, tree, shop...):
        // the one nearest to the ghost, which stands next to it.
        var tagged = TaggedPayable(data, ghost.transform.position.x);
        if (tagged != null) return (tagged, StepPayText(player, data, tagged));

        // 3) What the step's name designates.
        if (Has(name, "coin", "pickup", "take", "gift"))
        {
            var coin = NearestCoin(px, ghost.transform.position.x);
            if (coin != null) return (coin, Loc.T("tutorial.do.pickup"));
        }
        if (glyph == "Throw" || Has(name, "recruit", "vagrant", "beggar", "hire"))
        {
            var beggar = Nearest<Beggar>(px, 80f);
            if (beggar != null) return (beggar, Loc.T("tutorial.do.throw"));
        }
        ObjKind? kind = null;
        string shop = null;
        if (Has(name, "hermit")) { }
        else if (Has(name, "campfire", "camp", "fire", "castle", "keep")) kind = ObjKind.Castle;
        else if (Has(name, "bow", "archer")) shop = "Bow";
        else if (Has(name, "hammer", "builder", "worker")) shop = "Hammer";
        else if (Has(name, "scythe", "farmer")) shop = "Scythe";
        else if (Has(name, "wall")) kind = ObjKind.Wall;
        else if (Has(name, "tower")) kind = ObjKind.Tower;
        else if (Has(name, "farm")) kind = ObjKind.Farmhouse;
        if (kind != null || shop != null)
        {
            var target = NearestPayable(player, px, kind, shop);
            if (target != null) return (target, StepPayText(player, data, target));
        }

        // 4) Nothing precise: follow the ghost.
        return (ghost, Loc.T("tutorial.do.follow"));
    }

    private static bool Has(string s, params string[] words)
    {
        foreach (var w in words) if (s.Contains(w)) return true;
        return false;
    }

    /// <summary>Nearest payable carrying the tag the step gives for the object to pay, or null.</summary>
    private static Payable TaggedPayable(GhostHintData data, float ghostX)
    {
        Payable best = null;
        try
        {
            string tag = data.payableTag;
            if (string.IsNullOrEmpty(tag) || tag == "Untagged") return null;
            float bestD = float.MaxValue;
            foreach (var go in GameObject.FindGameObjectsWithTag(tag))
            {
                if (go == null || !go.activeInHierarchy) continue;
                var pay = go.GetComponent<Payable>() ?? go.GetComponentInParent<Payable>();
                if (pay == null || !pay.gameObject.activeInHierarchy) continue;
                if (ObjectNames.Identify(pay).Kind == ObjKind.Tree && !CategoryScanner.IsCuttable(pay)) continue;
                float d = Mathf.Abs(go.transform.position.x - ghostX);
                if (d < bestD) { bestD = d; best = pay; }
            }
        }
        catch { }
        return best;
    }

    /// <summary>The first castle is only a campfire to light: "upgrade: Castle" would mislead.</summary>
    private static string StepPayText(Player player, GhostHintData data, Payable pay) =>
        data.name == "GoToCampfire" ? Loc.T("tutorial.do.campfire") : PayText(player, pay);

    /// <summary>"build: Camp" from the object's own action and name.</summary>
    private static string PayText(Player player, Payable pay)
    {
        var a = HoverAnnouncer.Analyze(player, pay);
        string action = a.ActionKey != null ? Loc.T(a.ActionKey) : Loc.T("act.pay");
        return Loc.T("tutorial.do.pay", action, a.Name);
    }

    /// <summary>Nearest available payable of a kind (or a shop of a type) from the player.</summary>
    private static Payable NearestPayable(Player player, float px, ObjKind? kind, string shopType)
    {
        Payable best = null;
        float bestD = float.MaxValue;
        var payables = GameState.Payables;
        for (int i = 0; payables != null && i < payables.Length; i++)
        {
            var pay = payables[i];
            if (pay == null || !pay.gameObject.activeInHierarchy || GameState.IsPlayerOrSteed(player, pay.gameObject)) continue;
            if (shopType != null)
            {
                var tag = pay.GetComponent<ShopTag>();
                if (tag == null || !tag.type.ToString().StartsWith(shopType)) continue;
            }
            else if (ObjectNames.Identify(pay).Kind != kind) continue;
            float d = Mathf.Abs(pay.transform.position.x - px);
            if (d < bestD) { bestD = d; best = pay; }
        }
        return best;
    }

    private static T Nearest<T>(float x, float max) where T : Component
    {
        T best = null;
        float bestD = max;
        try
        {
            foreach (var c in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                float d = Mathf.Abs(c.transform.position.x - x);
                if (d < bestD) { bestD = d; best = c; }
            }
        }
        catch { }
        return best;
    }

    private static Component NearestCoin(float px, float gx)
    {
        Component best = null;
        float bestD = 20f;
        try
        {
            foreach (var c in Object.FindObjectsByType<DroppableCurrency>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || c._moving || !c._hasHitGround) continue;
                float x = c.transform.position.x;
                float d = Mathf.Min(Mathf.Abs(x - px), Mathf.Abs(x - gx));
                if (d < bestD) { bestD = d; best = c; }
            }
        }
        catch { }
        return best;
    }

    /// <summary>"Pick up the coins, 5 to the right".</summary>
    private static string WithDistance(Player player, Component target, string text)
    {
        float dx = target.transform.position.x - GameState.PlayerX(player);
        return Mathf.Abs(dx) < OnDistance ? $"{text}, {Loc.T("dir.here")}" : $"{text}, {Directions.DistanceSide(dx)}";
    }

    /// <summary>
    /// While a tutorial step is active, a beep leads to what the step concerns: faster and louder
    /// when closer, on its side. Close to it the clear instruction is spoken; on it, "you are
    /// there". No step in progress (or muted): no beep. Called every frame.
    /// </summary>
    public static void BeaconTick(Player player, AccessSettings s, float now)
    {
        var ghost = CurrentGhost;
        var data = ghost != null ? HintData(ghost) : null;
        if (player == null || data == null || s.TutorialOff) { _beaconHint = null; _guideTarget = null; return; }

        if (data.name != _beaconHint)
        {
            _beaconHint = data.name;
            _nearSaid = _onSaid = _beepLogged = false;
            _guideTarget = null;
            _onSince = -1f;
            _nextGuide = 0f;
            try
            {
                var g0 = Current(player, ghost, data);
                Log?.Info($"[Tutorial] step {data.name}: glyph {data.glyphAction}, camera tag '{data.cameraTargetTag}', payable tag '{data.payableTag}', ghost x={ghost.transform.position.x:0.0}, player x={GameState.PlayerX(player):0.0}, target {(g0.target != null ? g0.target.name : "none")} x={(g0.target != null ? g0.target.transform.position.x : 0f):0.0} -> {g0.text}");
            }
            catch { }
        }
        if (now >= _nextGuide || _guideTarget == null)
        {
            _nextGuide = now + 0.5f;
            var g = Current(player, ghost, data);
            if (_guideTarget != null && g.target != _guideTarget) { _nearSaid = _onSaid = false; }
            _guideTarget = g.target;
            _guideText = g.text;
        }
        if (_guideTarget == null) return;

        float dx = _guideTarget.transform.position.x - GameState.PlayerX(player);
        float d = Mathf.Abs(dx);
        if (d > RearmDistance) { _nearSaid = false; _onSaid = false; }
        // The instruction is spoken first (Tick); it already gives the place when close.
        bool told = _lastHintName == data.name;
        if (!told) _nearSaid = d <= RearmDistance;
        if (told && d <= NearDistance && d > OnDistance && !_nearSaid)
        {
            _nearSaid = true;
            SpeechOut.Say(WithDistance(player, _guideTarget, _guideText), !Speaking);
        }
        if (d <= OnDistance)
        {
            if (_onSince < 0f) _onSince = now;
            if (told && !_onSaid) Arrived(data, now);
            return;
        }
        _onSince = -1f;
        if (ItemBeacon.AllOff || now < _nextBeep || TutorialCoach.HoldBeacon) return;
        float closeness = Mathf.Clamp01(1f - d / 40f);
        _nextBeep = now + Mathf.Lerp(1.2f, 0.15f, closeness);
        GameAudio.Beep(Mathf.Lerp(0.25f, 0.55f, closeness), Mathf.Sign(dx) * Mathf.Clamp01(d / 10f));
        if (!_beepLogged) { _beepLogged = true; Log?.Info($"[Tutorial] beacon on '{_guideText}', distance {d:0.0}"); }
    }

    private static float _onSince = -1f;

    /// <summary>
    /// On the target: once the game has selected the object, its own announcement gives name,
    /// price and action, so only what to press is added after it. Otherwise the instruction.
    /// </summary>
    private static void Arrived(GhostHintData data, float now)
    {
        var hovered = HoverAnnouncer.CurrentTarget;
        bool selected = hovered != null && hovered.gameObject.Pointer == _guideTarget.gameObject.Pointer;
        if (!selected && _guideTarget.TryCast<Payable>() != null && now - _onSince < 0.7f) return;
        _onSaid = _nearSaid = true;
        string text = selected ? Loc.T("tutorial.arrived") : Loc.T("tutorial.arrived_action", _guideText);
        string how = HowTo(data);
        SpeechOut.Say(how != null ? $"{text}, {how}" : text, false);
    }

    /// <summary>What to press for this step (pay or throw), or null.</summary>
    private static string HowTo(GhostHintData data)
    {
        try
        {
            return data.glyphAction.ToString() switch
            {
                "Pay" => Loc.T("glyph.pay"),
                "Throw" => Loc.T("tutorial.how.throw"),
                _ => null
            };
        }
        catch { return null; }
    }

    /// <summary>The expected action of a hint (key pictogram), or null.</summary>
    private static string ActionText(GhostHintData data)
    {
        string action = null;
        try { action = Loc.TryT("glyph." + data.glyphAction.ToString().ToLowerInvariant()); } catch { }
        return action ?? Loc.TryT("tutorialhint." + Key(data.name));
    }

    /// <summary>The tutorial ghost, for the scanner and auto-walk.</summary>
    public static Ghost CurrentGhost => _ghost != null && _ghost.gameObject.activeInHierarchy ? _ghost : null;

    public static void Tick(Player player, AccessSettings s, float now)
    {
        if (now < _nextScan) return;
        _nextScan = now + 0.5f;

        Ghost ghost = null;
        try
        {
            foreach (var g in Object.FindObjectsByType<Ghost>(FindObjectsSortMode.None))
                if (g != null && g.gameObject.activeInHierarchy && !g.IsPlayerTwoGhost) { ghost = g; break; }
        }
        catch { }
        _ghost = ghost;
        if (ghost == null) { _lastHintName = null; return; }

        var data = HintData(ghost);
        string name = data != null ? data.name : null;
        if (name == null) return;
        if (name != _step) Current(player, ghost, data);
        if (s.QuietTutorial && !s.TutorialOff && IntroSteps.ContainsKey(name) && now - _stepSince < QuietPerStep) _introUntil = now + 5f;
        if (name == _lastHintName) return;
        if (s.TutorialOff) { _lastHintName = name; return; }
        // The lesson comes before the very first instruction, which is spoken at its end.
        if (TutorialCoach.LessonActive || (IsFirstStep(name) && TutorialCoach.TryStartLesson(player, s, now))) return;
        _lastHintName = name;
        _lastText = Describe(player, ghost, data, s, false);
        // The next step of the starting tutorial means that the previous one is done.
        if (IsIntroStep(name))
        {
            if (s.TutorialFull && s.TutorialProgress && _lastIntro != null && data.priority > _lastIntroPriority)
                _lastText = Loc.T("tutorial.step.success") + ". " + _lastText;
            _lastIntro = name;
            _lastIntroPriority = data.priority;
        }
        if (s.QuietTutorial) _speakUntil = now + Mathf.Clamp(_lastText.Length / 15f, 2f, 9f);
        try { Log?.Info($"[Tutorial] hint {name}, action {data.glyphAction} -> {_lastText}"); } catch { }
        SpeechOut.Say(_lastText, false);
    }

    private static string _lastIntro;
    private static int _lastIntroPriority;

    private const float DetailsWithin = 6f, RunDistance = 15f;
    private static float _repeatedAt = -100f;

    /// <summary>
    /// "What should I do?" shortcut: only the goal, where it is and what to press. Pressed again
    /// right after, everything about the step (game texts, price, useful keys).
    /// Works whatever the level of tutorial help; skips the lesson if it runs.
    /// </summary>
    public static void Repeat(Player player, AccessSettings s)
    {
        if (TutorialCoach.SkipLesson()) return;
        float now = Time.unscaledTime;
        bool details = now - _repeatedAt < DetailsWithin;
        _repeatedAt = details ? -100f : now;
        var ghost = CurrentGhost;
        var data = ghost != null ? HintData(ghost) : null;
        SpeechOut.Say(data == null ? Loc.T("tutorial.none")
            : details ? Describe(player, ghost, data, s, true) : WhatToDo(player), true);
    }

    /// <summary>The essential of the current step, in one or two short sentences, or null.</summary>
    public static string WhatToDo(Player player)
    {
        var ghost = CurrentGhost;
        var data = ghost != null ? HintData(ghost) : null;
        if (data == null || player == null) return null;
        var parts = new List<string>();
        var g = Current(player, ghost, data);
        if (g.target == null)
        {
            // Nothing to reach: what is being waited for is in the last text of the game.
            if (g.text != null) parts.Add(g.text);
            var texts = new List<string>();
            AddLoc(texts, data.PlayerPresentHintlocIdHint);
            AddLoc(texts, data.PlayerBeckonHintlocIdHint);
            AddLoc(texts, data.PlayerNotPresentHintlocIdHint);
            if (texts.Count > 0) parts.Add(texts[^1]);
            return parts.Count > 0 ? Sentences(parts) : null;
        }
        float dx = g.target.transform.position.x - GameState.PlayerX(player);
        float d = Mathf.Abs(dx);
        parts.Add(WithDistance(player, g.target, g.text));
        if (d >= OnDistance) parts.Add(TutorialCoach.HowToMove(dx, d >= RunDistance));
        else if (HowTo(data) is { } how) parts.Add(how);
        var pay = g.target.TryCast<Payable>();
        string missing = pay != null ? HoverAnnouncer.MissingFor(player, pay) : null;
        if (missing != null) parts.Add(missing);
        return Sentences(parts);
    }

    /// <summary>Hint currently shown by a ghost, or null.</summary>
    public static GhostHintData CurrentHint(Ghost g) => HintData(g);

    /// <summary>What a step asks: the game's texts of the hint, then the expected action.</summary>
    public static string StepText(GhostHintData data)
    {
        var texts = new List<string>();
        string action = ActionText(data);
        if (action != null) texts.Add(action);
        AddLoc(texts, data.PlayerPresentHintlocIdHint);
        AddLoc(texts, data.PlayerBeckonHintlocIdHint);
        AddLoc(texts, data.PlayerNotPresentHintlocIdHint);
        if (texts.Count == 0) texts.Add(Regex.Replace(data.name ?? "", "([a-z])([A-Z])", "$1 $2"));
        return Sentences(texts);
    }

    private static GhostHintData HintData(Ghost g)
    {
        try
        {
            var data = g.CurrentHintData;
            if (data != null) return data;
            var trig = g._currentTrigger;
            return trig != null ? trig.hintData : null;
        }
        catch { return null; }
    }

    private static string Describe(Player player, Ghost ghost, GhostHintData data, AccessSettings s, bool explain)
    {
        var parts = new List<string> { Loc.T("tutorial.prefix") };

        // Game texts attached to the hint (translated into the game language).
        var texts = new List<string>();
        AddLoc(texts, data.PlayerPresentHintlocIdHint);
        AddLoc(texts, data.PlayerBeckonHintlocIdHint);
        AddLoc(texts, data.PlayerNotPresentHintlocIdHint);
        try
        {
            var beckon = ghost._beckonText;
            if (texts.Count == 0 && beckon != null && beckon.gameObject.activeInHierarchy) AddText(texts, beckon.Text);
        }
        catch { }
        // The clear instruction (what to do, where) comes first, then the game's flavour text.
        float distance = 0f;
        if (player != null)
        {
            var g = Current(player, ghost, data);
            if (g.target != null)
            {
                parts.Add(WithDistance(player, g.target, g.text));
                float dx = g.target.transform.position.x - GameState.PlayerX(player);
                distance = Mathf.Abs(dx);
                if (explain)
                {
                    if (distance >= OnDistance) parts.Add(TutorialCoach.HowToMove(dx, true));
                    else if (HowTo(data) is { } how) parts.Add(how);
                    var pay = g.target.TryCast<Payable>();
                    string price = pay != null ? HoverAnnouncer.DescribeCore(player, pay) : null;
                    if (!string.IsNullOrEmpty(price)) parts.Add(price);
                }
            }
            else if (g.text != null) parts.Add(g.text);
        }
        else
        {
            string action = ActionText(data);
            if (action != null) parts.Add(action);
        }
        parts.AddRange(texts);

        // One or two mod shortcuts useful right now, learned step after step.
        if (s.TutorialKeyTips && s.TutorialFull)
        {
            if (distance > NearDistance && HasKey(s, "WalkToItem")) parts.Add(Loc.T("tutorial.key.walk", AccessMod.KeyName("WalkToItem")));
            if (IntroSteps.TryGetValue(data.name ?? "", out var key) && HasKey(s, key))
                parts.Add(Loc.T("tutorial.key.tip", AccessMod.KeyName(key), Loc.T("keyhelp." + key.ToLowerInvariant())));
        }
        return Sentences(parts);
    }

    private static bool HasKey(AccessSettings s, string name) =>
        s.Keys[name].Key != KeyCode.None || (Gamepad.ShortcutsInUse && (s.Keys.Pad(name).Button != PadButton.None || s.Keys.Stick(name) != PadButton.None));

    /// <summary>Joins sentences with a single full stop, whatever the game's texts end with.</summary>
    private static string Sentences(List<string> parts)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var p in parts)
        {
            if (sb.Length > 0) sb.Append(".!?。！？…".IndexOf(sb[^1]) >= 0 ? " " : ". ");
            sb.Append(p.Trim());
        }
        return sb.ToString();
    }

    private static void AddLoc(List<string> list, FilteredLocID id)
    {
        try
        {
            string key = id.locId;
            // "Come here", "Stand here": the guidance already says where to go.
            if (string.IsNullOrEmpty(key) || key is "hintCome" or "hintStandHere") return;
            string val = global::Language.Get(key);
            if (val != key) AddText(list, val);
        }
        catch { }
    }

    private static readonly Regex Tags = new("<.*?>", RegexOptions.Compiled);

    private static void AddText(List<string> list, string t)
    {
        if (string.IsNullOrWhiteSpace(t)) return;
        t = Tags.Replace(t, "").Replace('\n', ' ').Trim();
        if (t.Length < 2 || t.StartsWith("#") || list.Contains(t)) return;
        list.Add(t);
    }

    private static string Key(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z0-9]", "");
}
