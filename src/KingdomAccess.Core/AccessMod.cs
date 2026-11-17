using System;
using HarmonyLib;
using KingdomAccess.Features;
using KingdomAccess.Game;
using KingdomAccess.Localization;
using KingdomAccess.Speech;
using UnityEngine;
using SpeechOut = KingdomAccess.Speech.Speech;

namespace KingdomAccess;

/// <summary>
/// Entry point of the core. The loader adapter calls <see cref="Initialize"/> once, then
/// <see cref="Tick"/> every frame. Everything else is driven from here.
/// </summary>
public static class AccessMod
{
    public const string Version = "0.13.0";

    private static ModContext _ctx;
    private static bool _initialized;
    private static Player _currentPlayer;
    private static bool _welcomeDone;

    /// <summary>True once initialized and enabled in the configuration.</summary>
    public static bool Active => _initialized && _ctx.Settings.Enabled;

    public static void Initialize(ModContext ctx, Harmony harmony)
    {
        _ctx = ctx;
        var log = ctx.Log;
        log.Info($"KingdomAccess {Version}: starting.");

        Loc.Initialize(ctx.ModDirectory, ctx.Settings.LanguageOverride, log);
        SpeechOut.Configure(ctx.Settings.HistorySize);
        ScreenReader.Initialize(ctx.ModDirectory, ctx.Settings.SapiFallback, log);
        Sounds.Initialize(ctx.ModDirectory, ctx.Settings.SoundsEnabled);
        GameAudio.Enabled = ctx.Settings.SoundsEnabled;
        GameAudio.Log = log;
        Earcons.Initialize(ctx.ModDirectory);
        Earcons.Log = log;
        ModAudio.Log = log;
        ModAudio.Enabled = ctx.Settings.IndependentAudio;
        ApplyVolumes(ctx.Settings);
        Gamepad.Log = log;
        GameState.SetLog(log);
        BiomeSelectPatches.Log = log;
        TutorialNarrator.Log = log;
        OptionsButton.Log = log;
        MapNarrator.Log = log;
        ObjectNames.Log = log;
        CaveNarrator.Log = log;
        CrownWatcher.Initialize(log);
        GameInputBlocker.Initialize(log);
        StartupNarrator.Initialize(log);
        SoundRadar.Initialize(ctx.Settings);
        UnitCache.Initialize(log);
        DlcObjects.Initialize(log);
        ApplyAttributePatches(harmony, log);

        _initialized = true;
        log.Info("KingdomAccess: ready.");
    }

    public static void Shutdown() => ScreenReader.Shutdown();

    /// <summary>The configuration file, for the in-game configuration menu (null if unavailable).</summary>
    public static ISettingsStore SettingsStore => _ctx?.SettingsStore;

    /// <summary>Reads the configuration file again and applies it (after a change in the menu).</summary>
    public static void ReloadSettings()
    {
        if (_ctx?.SettingsStore == null) return;
        var s = _ctx.SettingsStore.Reload();
        _ctx.Settings = s;
        ScreenReader.SetSapiFallback(s.SapiFallback);
        Sounds.Enabled = s.SoundsEnabled;
        Loc.SetOverride(s.LanguageOverride);
        SpeechOut.Configure(s.HistorySize);
        GameAudio.Enabled = s.SoundsEnabled;
        ModAudio.Enabled = s.IndependentAudio;
        ApplyVolumes(s);
        SoundRadar.Initialize(s);
    }

    // ---------- API for companion mods ----------

    /// <summary>
    /// Set by another mod while it owns the keyboard (its own menu is open): the accessibility
    /// mod then ignores its shortcuts and the player does not move.
    /// </summary>
    public static bool ExternalKeyCapture { get; set; }

    internal static bool GamepadEnabled => _ctx?.Settings?.GamepadEnabled ?? false;

    /// <summary>Object chosen in the last list read (scanner, radar, census), or null.</summary>
    public static Component SelectedTarget => ListNav.SelectedTarget;

    /// <summary>Name of the object chosen in the last list read.</summary>
    public static string SelectedName => ListNav.SelectedName;

    /// <summary>Spoken description of the game time (same as the Time shortcut).</summary>
    public static string DescribeTime() => DayClock.Describe();

    /// <summary>"24 left": distance and side, in the mod language.</summary>
    public static string DistanceSide(float dx) => Directions.DistanceSide(dx);

    /// <summary>
    /// Spoken name of a shortcut for messages (e.g. "Control C"): the gamepad buttons while the
    /// pad is in use and the shortcut has some, otherwise the keyboard key.
    /// </summary>
    public static string KeyName(string shortcut)
    {
        if (_ctx == null) return "";
        var s = _ctx.Settings;
        var pad = s.Keys.Pad(shortcut);
        if (Gamepad.ShortcutsInUse)
        {
            if (s.Keys.Stick(shortcut) is var stick && stick != PadButton.None) return HelpList.PadName(stick);
            if (pad.Button != PadButton.None) return HelpList.Spoken(pad);
        }
        return HelpList.Spoken(s.Keys[shortcut]);
    }

    // ---------- Setup ----------

    /// <summary>Applies every [HarmonyPatch] class of this assembly, one by one (a failure is logged, not fatal).</summary>
    private static void ApplyAttributePatches(Harmony harmony, IModLog log)
    {
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(AccessMod).Assembly))
        {
            if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try
            {
                harmony.CreateClassProcessor(type).Patch();
                log.Info($"[Patch] {type.Name} applied.");
            }
            catch (Exception ex) { log.Warn($"[Patch] {type.Name} not applied: {ex.Message}"); }
        }
    }

    // ---------- Per-frame update ----------

    public static void Tick()
    {
        if (!_initialized) return;
        var s = _ctx.Settings;
        try
        {
            float now = Time.unscaledTime;
            Loc.Tick(now);

            if (!_welcomeDone && now > 4f)
            {
                _welcomeDone = true;
                SpeechOut.Say(Loc.T("mod.loaded", Version, HelpList.Spoken(s.Keys["Help"])), false);
                GameAudio.SelfTest();
            }

            if (!s.Enabled) { TickDisabled(s, now); return; }
            _disabledDone = false;
            // Each feature runs on its own: one failing (e.g. a class renamed by a game update)
            // must not stop the others. See Safe().
            Safe("Startup", () => StartupNarrator.Tick(now));
            if (_welcomeDone) Safe("AutoUpdate", () => AutoUpdate.Tick(_ctx.ModDirectory, s.AutoUpdate, _ctx.Log, now));

            // Gamepad: read it, and block the game's own pad input while a mod layer is held.
            Safe("Gamepad", () => TickGamepad(s, now, s.Keys.UsesRightStick));
            Safe("SoundRadar", () => SoundRadar.Tick(now));

            // Menus and screens that exist outside of gameplay.
            Safe("GlobalKeys", () => HandleGlobalKeys(s));
            Safe("ModMenu", () => ModMenu.Tick(now));
            Safe("OptionsButton", () => OptionsButton.Tick(now));
            Safe("Menus", () => MenuNarrator.Tick(s, _ctx.Log, now));
            Safe("DlcPopup", () => DlcPopupNarrator.Tick(now));
            Safe("PeacefulPopup", () => DlcPopupNarrator.TickPeaceful(now));
            if (s.MenuNarration)
            {
                Safe("Map", () => MapNarrator.Tick(now));
                Safe("NewGame", () => NewGameNarrator.Tick(now));
                Safe("Stats", () => StatsNarrator.Tick(now));
            }
            Safe("ScreenText", () => ScreenText.Tick(s, now));

            var player = GameState.Player;
            if (player == null) { _currentPlayer = null; AutoWalk.Stop(); return; }

            if (player != _currentPlayer)
            {
                _currentPlayer = player;
                OnNewLevel(now);
            }

            // Gameplay.
            Safe("UnitCache", () => UnitCache.Tick(now));
            Safe("Exploration", () => Exploration.Tick(player));
            if (!ExternalKeyCapture) Safe("GameKeys", () => HandleGameKeys(player, s));
            Safe("AutoWalk", () => AutoWalk.Tick(player, now));
            if (s.AnnounceHover) Safe("Hover", () => HoverAnnouncer.Tick(player, s, now));
            if (s.AnnouncePassing) Safe("Passing", () => PassingAnnouncer.Tick(player, s, now));
            Safe("Zones", () => Zones.Tick(player, s, now, Time.unscaledDeltaTime));
            Safe("DayClock", () => DayClock.Tick(s, _ctx.Log, now));
            Safe("EnemyAlert", () => EnemyAlert.Tick(player, s, now));
            Safe("Abilities", () => Abilities.Tick(player, s, now));
            Safe("Tutorial", () => TutorialNarrator.Tick(player, s, now));
            bool paused = Time.timeScale <= 0f;
            if (s.TutorialBeacon && !paused) Safe("TutorialBeacon", () => TutorialNarrator.BeaconTick(player, s, now));
            if (!paused && !ExternalKeyCapture) Safe("TutorialCoach", () => TutorialCoach.Tick(player, s, now, Time.unscaledDeltaTime));
            Safe("DlcObjects", () => DlcObjects.Tick(now));
            if (s.CrownAlert) Safe("Crown", () => CrownWatcher.Tick(player, now));
            Safe("Cave", () => CaveNarrator.Tick(player, now));
            if (s.CaveBeacon && !paused) Safe("CaveBeacon", () => CaveNarrator.BeaconTick(player, now));
            if (!paused) Safe("ItemBeacon", () => ItemBeacon.Tick(player, now));
        }
        catch (Exception ex)
        {
            _ctx.Log.Error($"[Tick] {ex}");
        }
    }

    private static void TickGamepad(AccessSettings s, float now, bool rightStick)
    {
        if (s.GamepadEnabled) Gamepad.Poll(); else Gamepad.Ignore();
        Loc.PadTexts = Gamepad.InUse;
        GameInputBlocker.Tick(s);
        GameInputBlocker.TickStick(rightStick && s.GamepadEnabled && Gamepad.Connected, now);
    }

    private static void ApplyVolumes(AccessSettings s)
    {
        ModAudio.Volume = Mathf.Clamp01(s.ModSoundVolume);
        GameAudio.Beacons = Mathf.Clamp01(s.VolumeBeacons);
        GameAudio.Objects = Mathf.Clamp01(s.VolumeObjects);
        GameAudio.Radar = Mathf.Clamp01(s.VolumeRadar);
        GameAudio.Pay = Mathf.Clamp01(s.VolumePay);
        GameAudio.Alerts = Mathf.Clamp01(s.VolumeAlerts);
    }

    private static bool _disabledDone;

    /// <summary>
    /// Mod turned off in the configuration: everything stops, except the configuration menu and
    /// its shortcut, so that the mod can be turned on again in game. The input blocker keeps
    /// running too: it gives the game its input back when the menu closes.
    /// </summary>
    private static void TickDisabled(AccessSettings s, float now)
    {
        if (!_disabledDone)
        {
            _disabledDone = true;
            AutoWalk.Stop();
            SoundRadar.Stop();
            ItemBeacon.Stop();
        }
        Safe("Gamepad", () => TickGamepad(s, now, false));
        Safe("ModMenu", () => { if (Hit(s.Keys, "ModMenu")) ModMenu.Toggle(); else ModMenu.Tick(now); });
        Safe("OptionsButton", () => OptionsButton.Tick(now));
    }

    private static readonly System.Collections.Generic.Dictionary<string, int> Failures = new();
    private static readonly System.Collections.Generic.HashSet<string> Disabled = new();

    /// <summary>
    /// Runs one feature. Its first error is logged; after 20 errors in a row (typically a class
    /// renamed or removed by a game update) that feature is switched off for the session and the
    /// rest of the mod keeps working.
    /// </summary>
    private static void Safe(string feature, Action run)
    {
        if (Disabled.Contains(feature)) return;
        try
        {
            run();
            Failures[feature] = 0;
        }
        catch (Exception ex)
        {
            Failures.TryGetValue(feature, out int n);
            Failures[feature] = ++n;
            if (n == 1) _ctx.Log.Error($"[{feature}] {ex}");
            if (n >= 20)
            {
                Disabled.Add(feature);
                _ctx.Log.Warn($"[{feature}] switched off after repeated errors (game update?). The rest of the mod keeps working.");
            }
        }
    }

    /// <summary>A new island (new player object) was loaded: reset every per-island state.</summary>
    private static void OnNewLevel(float now)
    {
        _ctx.Log.Info("New island detected.");
        UnitCache.ColdBoot();
        GameState.ResetAvailability();
        Exploration.Reset();
        Exploration.SeedFromKingdom();
        HoverAnnouncer.Reset();
        ListNav.Reset();
        AutoWalk.Stop();
        Zones.Reset(now);
        DayClock.Reset();
        EnemyAlert.Reset();
        Abilities.Reset();
        TutorialNarrator.Reset();
        DlcObjects.ResetStates();
        CrownWatcher.Reset();
        CaveNarrator.Reset();
        PassingAnnouncer.Reset();
        GameInputBlocker.Release();
        SoundRadar.Stop();
        ItemBeacon.Stop();
    }

    // ---------- Shortcuts ----------

    /// <summary>True if the shortcut was pressed on the keyboard or on the gamepad this frame.</summary>
    private static bool Hit(AccessKeys k, string name) =>
        k[name].Pressed() || (_ctx.Settings.GamepadEnabled && (k.Pad(name).Pressed() || k.StickPressed(name)));

    /// <summary>Shortcuts that work everywhere, including menus and outside of gameplay.</summary>
    private static void HandleGlobalKeys(AccessSettings s)
    {
        var k = s.Keys;
        var p = GameState.Player;

        if (Hit(k, "ModMenu")) { ModMenu.Toggle(); return; }
        if (ModMenu.IsOpen) return; // the menu owns the keys while it is open
        if (Hit(k, "RepeatLast")) SpeechOut.RepeatLast();
        if (Hit(k, "PreviousMessage")) SpeechOut.Previous();
        if (Hit(k, "NextMessage")) SpeechOut.Next();
        if (Hit(k, "Help")) HelpList.Show(s);
        if (Hit(k, "TutorialHint")) TutorialNarrator.Repeat(p, s);
        if (Hit(k, "SoundLegend")) SoundRadar.ShowLegend();
        if (ExternalKeyCapture) return;

        if (Hit(k, "ReadScreen")) MenuNarrator.ReadScreen();
        if (Hit(k, "CaptureScreenText")) ScreenText.Capture();

        // List navigation also works outside of gameplay (island summary, captured texts, help).
        if (Hit(k, "RepeatItem")) ListNav.Repeat(p, s);
        if (Hit(k, "PreviousItem")) ListNav.Move(p, -1, s);
        if (Hit(k, "NextItem")) ListNav.Move(p, 1, s);
    }

    /// <summary>Shortcuts that only make sense in gameplay.</summary>
    private static void HandleGameKeys(Player player, AccessSettings s)
    {
        var k = s.Keys;
        float now = Time.unscaledTime;

        if (Hit(k, "Wallet")) Reports.Wallet(player);
        if (Hit(k, "Time")) Reports.World();
        if (Hit(k, "Mount")) Abilities.MountReport(player);
        if (Hit(k, "Abilities")) Abilities.Report(player);
        if (Hit(k, "Compass")) Reports.Compass(player);
        if (Hit(k, "Census")) Census.Show(player);
        if (Hit(k, "Radar")) Radar.Pulse(player, s);
        if (Hit(k, "TargetDetails")) Reports.TargetDetails(player, s);
        if (Hit(k, "SoundRadar")) SoundRadar.Scan(player);
        if (Hit(k, "TutorialJournal")) TutorialJournal.Toggle(player);
        if (TutorialJournal.IsOpen && Input.GetKeyDown(KeyCode.Escape)) TutorialJournal.Close();
        if (Hit(k, "ItemBeacon")) ItemBeacon.Toggle();
        if (Hit(k, "StopBeacons")) ItemBeacon.ToggleAll();
        if (Hit(k, "SoundRadarRange")) SoundRadar.CycleRange();

        if (Hit(k, "NextCategory")) CategoryScanner.ChangeCategory(player, 1, s);
        if (Hit(k, "PreviousCategory")) CategoryScanner.ChangeCategory(player, -1, s);
        if (Hit(k, "WalkToItem")) AutoWalk.Toggle(player, false, now);
        if (Hit(k, "RunToItem")) AutoWalk.Toggle(player, true, now);
        if (Hit(k, "RunToBase")) AutoWalk.RunToCastle(player, now);
        if (Hit(k, "RunToCrown")) AutoWalk.RunToCrown(player, now);
        if (Hit(k, "RunBehindLeftWall")) AutoWalk.RunBehindOuterWall(player, false, now);
        if (Hit(k, "RunBehindRightWall")) AutoWalk.RunBehindOuterWall(player, true, now);

        if (Hit(k, "DumpTarget")) Reports.DumpTarget(player, s, _ctx.Log);
        if (Hit(k, "DumpIsland")) Reports.DumpIsland(player, _ctx.Log);
    }
}
