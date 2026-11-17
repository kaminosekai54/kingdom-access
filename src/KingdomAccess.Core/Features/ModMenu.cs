using System;
using System.Collections.Generic;
using System.Globalization;
using KingdomAccess.Localization;
using KingdomAccess.Speech;
using UnityEngine;
using SpeechOut = KingdomAccess.Speech.Speech;

namespace KingdomAccess.Features;

/// <summary>
/// In-game configuration menu (F8): every setting of the configuration file, by section.
/// Up / Down browse, Page Up / Page Down (LB / RB) change section, Left / Right change the value,
/// Enter records a new shortcut (Escape cancels, Delete disables it), Escape or F8 close.
/// Each change is saved to the file by BepInEx and applied at once. The game gets no input
/// while the menu is open.
/// </summary>
internal static class ModMenu
{
    private const string KeysSection = "6. Keys";
    private static readonly float[] RadarSteps = { 30f, 50f, 100f };
    private static List<ModSetting> _items;
    private static int _index;
    private static bool _open;
    private static int _capture;          // 0 none, 1 keyboard shortcut, 2 gamepad shortcut
    private static float _captureFrom;

    public static bool IsOpen => _open;

    public static void Toggle()
    {
        if (_open) { Close(); return; }
        var store = AccessMod.SettingsStore;
        if (store == null) return;
        _items = new List<ModSetting>(store.Settings);
        if (_items.Count == 0) return;
        _index = 0;
        _capture = 0;
        _open = true;
        AccessMod.ExternalKeyCapture = true;
        GameInputBlocker.ForceBlock = true;
        _waitRelease = true;
        HoldGameMenu(true);
        SpeechOut.Say(Loc.T("modmenu.open") + " " + SectionName(_items[0].Section) + ". " + Read(_items[0]), true);
    }

    public static void Close()
    {
        if (!_open) return;
        _open = false;
        _capture = 0;
        AccessMod.ExternalKeyCapture = false;
        _waitRelease = true; // the game gets its input back once the closing key is released
        SpeechOut.Say(Loc.T("modmenu.closed"), true);
    }

    /// <summary>Button of the game's Options screen.</summary>
    public static void OpenFromGame()
    {
        if (!_open) Toggle();
    }

    // The key that opened or closed the menu must not act a second time: neither here (Enter on
    // the game's button would change the first setting) nor in the game (Escape would also close
    // its Options screen).
    private static bool _waitRelease;
    private static UnityEngine.EventSystems.EventSystem _heldEvents;

    private static bool AnyKeyHeld() =>
        Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space)
        || Input.GetKey(KeyCode.Escape) || Gamepad.IsDown(PadButton.A) || Gamepad.IsDown(PadButton.B);

    /// <summary>While the menu is open, the arrows and Enter do not reach the game's menu behind it.</summary>
    private static void HoldGameMenu(bool hold)
    {
        try
        {
            if (hold)
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es == null || !es.sendNavigationEvents) return;
                es.sendNavigationEvents = false;
                _heldEvents = es;
            }
            else
            {
                if (_heldEvents != null) _heldEvents.sendNavigationEvents = true;
                _heldEvents = null;
            }
        }
        catch { }
    }

    /// <summary>Reads the menu keys (and the gamepad). Called every frame.</summary>
    public static void Tick(float now)
    {
        if (_waitRelease)
        {
            if (AnyKeyHeld()) return;
            _waitRelease = false;
            if (!_open) { GameInputBlocker.ForceBlock = false; HoldGameMenu(false); }
            return;
        }
        if (!_open) return;
        if (_capture != 0) { TickCapture(now); return; }

        bool down = Input.GetKeyDown(KeyCode.DownArrow) || Pad(PadButton.DpadDown, PadButton.LStickDown);
        bool up = Input.GetKeyDown(KeyCode.UpArrow) || Pad(PadButton.DpadUp, PadButton.LStickUp);
        bool right = Input.GetKeyDown(KeyCode.RightArrow) || Pad(PadButton.DpadRight, PadButton.LStickRight);
        bool left = Input.GetKeyDown(KeyCode.LeftArrow) || Pad(PadButton.DpadLeft, PadButton.LStickLeft);
        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Gamepad.WasPressed(PadButton.A);
        bool back = Input.GetKeyDown(KeyCode.Escape) || Gamepad.WasPressed(PadButton.B);

        if (back) { Close(); return; }
        if (down) Move(1);
        else if (up) Move(-1);
        else if (Input.GetKeyDown(KeyCode.PageDown) || Gamepad.WasPressed(PadButton.RB)) MoveSection(1);
        else if (Input.GetKeyDown(KeyCode.PageUp) || Gamepad.WasPressed(PadButton.LB)) MoveSection(-1);
        else if (right) Change(+1);
        else if (left) Change(-1);
        else if (enter) Activate(now);
    }

    private static bool Pad(PadButton a, PadButton b) => Gamepad.WasPressed(a) || Gamepad.WasPressed(b);

    private static void Move(int step)
    {
        string before = _items[_index].Section;
        _index = (_index + step + _items.Count) % _items.Count;
        var it = _items[_index];
        SpeechOut.Say((it.Section != before ? SectionName(it.Section) + ". " : "") + Read(it), true);
    }

    private static void MoveSection(int step)
    {
        string current = _items[_index].Section;
        int i = _index;
        for (int n = 0; n < _items.Count; n++)
        {
            i = (i + step + _items.Count) % _items.Count;
            if (_items[i].Section != current) break;
        }
        // Going back: land on the first item of that section.
        string target = _items[i].Section;
        while (step < 0 && i > 0 && _items[i - 1].Section == target) i--;
        _index = i;
        SpeechOut.Say(SectionName(target) + ". " + Read(_items[_index]), true);
    }

    // ---------- Values ----------

    private static bool IsKey(ModSetting s) => s.Section == KeysSection;
    private static bool IsPad(ModSetting s) => s.Key.StartsWith("Pad") && s.ValueType == typeof(string);

    private static bool IsStick(ModSetting s) => s.Key.StartsWith("RightStick");
    private static bool IsVolume(ModSetting s) => s.Key.StartsWith("Volume") || s.Key == "ModSoundVolume";

    /// <summary>Nothing, then every shortcut that has a spoken name (development ones left out).</summary>
    private static string[] StickChoices()
    {
        var list = new List<string> { "" };
        foreach (var d in AccessKeys.Definitions) if (!d.Name.StartsWith("Dump")) list.Add(d.Name);
        return list.ToArray();
    }

    private static void Change(int dir)
    {
        var s = _items[_index];
        object v = s.Get();
        object nv = null;
        if (s.ValueType == typeof(bool)) nv = !(bool)v;
        else if (s.ValueType == typeof(int)) { int i = (int)v; nv = Math.Max(0, i + dir * (Math.Abs(i) <= 20 ? 1 : 5)); }
        else if (s.ValueType == typeof(float)) nv = StepFloat(s.Key, (float)v, dir);
        else if (s.Key == "Language") nv = CycleLanguage((string)v, dir);
        else if (s.Key == "TutorialHelp") nv = Cycle((string)v, dir, "full", "short", "off");
        else if (IsStick(s)) nv = Cycle((string)v, dir, StickChoices());
        else if (s.Key == "LayerButtons") nv = Cycle((string)v, dir, "LB,RB", "LB", "RB", "LT,RT");
        if (nv == null) { SpeechOut.Say(Loc.T(IsKey(s) || IsPad(s) ? "modmenu.press_enter" : "modmenu.no_change"), true); return; }
        Set(s, nv);
    }

    private static float StepFloat(string key, float v, int dir)
    {
        switch (key)
        {
            case "ModSoundVolume" or "VolumeBeacons" or "VolumeObjects" or "VolumeRadar" or "VolumePay" or "VolumeAlerts": return Mathf.Clamp(Mathf.Round((v + dir * 0.1f) * 10f) / 10f, 0f, 1f);
            case "TutorialStuckDelay": return Mathf.Clamp(Mathf.Round(v / 5f + dir) * 5f, 5f, 120f);
            case "SoundRadarDelay": return Mathf.Clamp(Mathf.Round((v + dir * 0.05f) * 100f) / 100f, 0.1f, 3f);
            case "SoundRadarRange":
            {
                int i = Array.FindIndex(RadarSteps, x => x >= v - 0.5f);
                if (i < 0) i = RadarSteps.Length - 1;
                return RadarSteps[(i + dir + RadarSteps.Length) % RadarSteps.Length];
            }
        }
        float step = Mathf.Abs(v) <= 2f ? 0.1f : Mathf.Abs(v) <= 20f ? 1f : 5f;
        return Mathf.Max(0f, Mathf.Round((v + dir * step) / step) * step);
    }

    private static string CycleLanguage(string v, int dir)
    {
        var choices = new List<string> { "" };
        choices.AddRange(Loc.Available);
        return Cycle(v, dir, choices.ToArray());
    }

    private static string Cycle(string v, int dir, params string[] choices)
    {
        int i = Array.IndexOf(choices, v ?? "");
        if (i < 0) i = 0;
        return choices[(i + dir + choices.Length) % choices.Length];
    }

    private static void Activate(float now)
    {
        var s = _items[_index];
        if (IsKey(s) || IsPad(s))
        {
            _capture = IsPad(s) ? 2 : 1;
            _captureFrom = now + 0.25f; // ignore the Enter / A that started the capture
            SpeechOut.Say(Loc.T(_capture == 2 ? "modmenu.press_pad" : "modmenu.press_key"), true);
            return;
        }
        Change(+1);
    }

    private static void Set(ModSetting s, object value)
    {
        try
        {
            s.Set(value);
            AccessMod.ReloadSettings();
            SpeechOut.Say(Value(s), true);
            if (IsVolume(s)) Sample(s.Key);
        }
        catch (Exception ex) { SpeechOut.Say(ex.Message, true); }
    }

    /// <summary>Plays a sound of the kind whose volume was just changed, after its value is spoken.</summary>
    private static void Sample(string key)
    {
        SoundRadar.Stop(); // drops the sample still waiting from the previous step
        SoundRadar.Later(0.7f, () =>
        {
            switch (key)
            {
                case "VolumeObjects": Earcons.Play("castle", 0.9f * GameAudio.Objects, 0f); break;
                case "VolumeRadar": Earcons.Play("wall", GameAudio.Radar, 0f); break;
                case "VolumePay": GameAudio.Chime(); break;
                case "VolumeAlerts": Sounds.Play("phase_day"); break;
                default: GameAudio.Beep(0.55f, 0f); break;
            }
        });
    }

    // ---------- Shortcut capture ----------

    private static void TickCapture(float now)
    {
        if (now < _captureFrom) return;
        var s = _items[_index];
        if (Input.GetKeyDown(KeyCode.Escape)) { _capture = 0; SpeechOut.Say(Loc.T("modmenu.cancelled"), true); return; }
        if (Input.GetKeyDown(KeyCode.Delete)) { _capture = 0; Set(s, ""); return; }

        if (_capture == 1)
        {
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
            {
                if (k == KeyCode.None || k >= KeyCode.Mouse0 || IsModifier(k) || !Input.GetKeyDown(k)) continue;
                var parts = new List<string>();
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) parts.Add("Ctrl");
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) parts.Add("Alt");
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) parts.Add("Shift");
                parts.Add(k.ToString());
                _capture = 0;
                Set(s, string.Join("+", parts));
                return;
            }
        }
        else
        {
            foreach (PadButton b in Enum.GetValues(typeof(PadButton)))
            {
                if (b == PadButton.None || b == PadButton.LB || b == PadButton.RB || b >= PadButton.LStickUp || !Gamepad.WasPressed(b)) continue;
                var parts = new List<string>();
                if (Gamepad.IsDown(PadButton.LB)) parts.Add("LB");
                if (Gamepad.IsDown(PadButton.RB)) parts.Add("RB");
                parts.Add(b.ToString());
                _capture = 0;
                Set(s, string.Join("+", parts));
                return;
            }
        }
    }

    private static bool IsModifier(KeyCode k) => k is KeyCode.LeftControl or KeyCode.RightControl or KeyCode.LeftAlt
        or KeyCode.RightAlt or KeyCode.LeftShift or KeyCode.RightShift or KeyCode.LeftCommand or KeyCode.RightCommand or KeyCode.AltGr;

    // ---------- Reading ----------

    private static string SectionName(string section)
    {
        string key = section.Length > 0 && char.IsDigit(section[0]) ? section.Substring(0, 1) : section;
        return Loc.TryT("modmenu.section." + key) ?? section;
    }

    private static string Name(ModSetting s)
    {
        if (IsKey(s)) return (Loc.TryT("keyhelp." + s.Key.ToLowerInvariant()) ?? s.Key) + ", " + Loc.T("modmenu.keyboard");
        if (IsPad(s))
        {
            string action = s.Key.Substring(3);
            return (Loc.TryT("keyhelp." + action.ToLowerInvariant()) ?? action) + ", " + Loc.T("modmenu.gamepad");
        }
        return Loc.TryT("setting." + s.Key.ToLowerInvariant()) ?? s.Key;
    }

    private static string Value(ModSetting s)
    {
        object v = s.Get();
        if (v is bool b) return Loc.T(b ? "modmenu.on" : "modmenu.off");
        if (v is float volume && IsVolume(s)) return Loc.T("ui.percent", Mathf.RoundToInt(volume * 100f));
        if (v is float f) return f.ToString("0.##", CultureInfo.CurrentCulture);
        if (v is string str)
        {
            if (string.IsNullOrEmpty(str)) return Loc.T(s.Key == "Language" ? "modmenu.auto" : "modmenu.none");
            if (s.Key == "TutorialHelp") return Loc.TryT("modmenu.help." + str.ToLowerInvariant()) ?? str;
            if (IsStick(s)) return Loc.TryT("keyhelp." + str.ToLowerInvariant()) ?? str;
            if (IsKey(s)) return HelpList.Spoken(KeyBinding.Parse(str, KeyBinding.None));
            if (IsPad(s)) return HelpList.Spoken(PadBinding.Parse(str, PadBinding.None));
        }
        return Convert.ToString(v, CultureInfo.CurrentCulture);
    }

    private static string Read(ModSetting s)
    {
        int pos = 0, count = 0;
        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Section == s.Section) { count++; if (i <= _index) pos++; }
        return $"{Name(s)}: {Value(s)}, {Loc.T("scan.position", pos, count)}";
    }
}
