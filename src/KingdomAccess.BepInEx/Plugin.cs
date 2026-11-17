using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace KingdomAccess.BepInExAdapter;

/// <summary>
/// BepInEx 6 IL2CPP entry point. Reads BepInEx\config\kingdom.access.cfg (created with the
/// defaults on first launch, every setting and shortcut documented), then starts the core.
/// </summary>
[BepInPlugin(Guid, "Kingdom Access", AccessMod.Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "kingdom.access";

    public override void Load()
    {
        var log = new BepInExLog(Log);
        var ctx = new ModContext
        {
            Log = log,
            Settings = BindSettings(Config, log),
            ModDirectory = Path.GetDirectoryName(typeof(Plugin).Assembly.Location),
            SettingsStore = new ConfigStore(Config, log)
        };

        AccessMod.Initialize(ctx, new Harmony(Guid));
        AddComponent<UpdateDriver>();
    }

    public override bool Unload()
    {
        AccessMod.Shutdown();
        return true;
    }

    /// <summary>The configuration file for the in-game configuration menu.</summary>
    private sealed class ConfigStore : ISettingsStore
    {
        private readonly ConfigFile _cfg;
        private readonly IModLog _log;
        private List<ModSetting> _settings;

        public ConfigStore(ConfigFile cfg, IModLog log) { _cfg = cfg; _log = log; }

        public IReadOnlyList<ModSetting> Settings
        {
            get
            {
                if (_settings != null) return _settings;
                _settings = new List<ModSetting>();
                foreach (var kv in _cfg)
                {
                    if (kv.Key.Section == InternalSection) continue;
                    var entry = kv.Value;
                    _settings.Add(new ModSetting
                    {
                        Section = kv.Key.Section,
                        Key = kv.Key.Key,
                        Description = entry.Description?.Description,
                        ValueType = entry.SettingType,
                        Get = () => entry.BoxedValue,
                        Set = v => entry.BoxedValue = v
                    });
                }
                // Section order (the names start with their number), then file order.
                _settings = _settings.Select((s, i) => (s, i)).OrderBy(x => x.s.Section, StringComparer.Ordinal).ThenBy(x => x.i).Select(x => x.s).ToList();
                return _settings;
            }
        }

        public AccessSettings Reload() => BindSettings(_cfg, _log);
    }

    private const string InternalSection = "8. Internal";
    private const int ConfigVersion = 1;

    private static AccessSettings BindSettings(ConfigFile cfg, IModLog log)
    {
        var s = new AccessSettings();
        var d = new AccessSettings();

        // Old default values are replaced once per configuration file: afterwards the same value
        // is the user's own choice (configuration menu) and must be kept.
        var version = cfg.Bind(InternalSection, "ConfigVersion", 0, "Used by the mod to update old files. Do not change.");
        bool migrate = version.Value < ConfigVersion;

        const string general = "1. General";
        s.Enabled = cfg.Bind(general, "Enabled", d.Enabled, "Turn the accessibility mod on or off.").Value;
        s.AutoUpdate = cfg.Bind(general, "AutoUpdate", d.AutoUpdate,
            "Look for a new version on GitHub at each start, and install it once the game is closed. Only when the mod was installed with KingdomAccess-Setup.exe.").Value;
        s.LanguageOverride = cfg.Bind(general, "Language", d.LanguageOverride,
            "Force the mod language (a file name from the Lang folder: fr, en...). Empty = follow the game language.").Value;
        s.SapiFallback = cfg.Bind(general, "SapiFallback", d.SapiFallback,
            "Use the Windows voice (SAPI) when no screen reader is running.").Value;
        s.HistorySize = cfg.Bind(general, "HistorySize", d.HistorySize, "Number of messages kept in the speech history.").Value;

        const string ann = "2. Announcements";
        s.AnnounceHover = cfg.Bind(ann, "AnnounceHover", d.AnnounceHover,
            "Announce the object selected by the game (the point where you can pay).").Value;
        s.AnnouncePassing = cfg.Bind(ann, "AnnouncePassing", d.AnnouncePassing,
            "While galloping (the game selects nothing then), announce the useful objects you ride past.").Value;
        s.HoverRange = cfg.Bind(ann, "HoverRange", d.HoverRange,
            "Range of the 'details of the object in front of you' shortcut.").Value;
        s.AnnounceCastleZone = cfg.Bind(ann, "AnnounceCastleZone", d.AnnounceCastleZone,
            "Announce entering and leaving the kingdom (between the outermost walls).").Value;
        s.AnnounceCampZone = cfg.Bind(ann, "AnnounceCampZone", d.AnnounceCampZone,
            "Announce entering and leaving vagrant camps.").Value;
        s.AnnounceScreenText = cfg.Bind(ann, "AnnounceScreenText", d.AnnounceScreenText,
            "Read texts that appear on screen (notifications, information bubbles). The tutorial ghost's hints are always read.").Value;
        s.AnnounceAbilities = cfg.Bind(ann, "AnnounceAbilities", d.AnnounceAbilities,
            "Announce when an ability is ready again (item of power, ruler, mount).").Value;

        const string scan = "3. Radar and scanner";
        s.RadarRange = cfg.Bind(scan, "RadarRange", d.RadarRange, "Radar range.").Value;
        s.ScannerRange = cfg.Bind(scan, "ScannerRange", d.ScannerRange, "Scanner range. 0 = whole island.").Value;
        s.ScanExploredOnly = cfg.Bind(scan, "ScanExploredOnly", d.ScanExploredOnly,
            "Radar and scanner only list what you have already explored (troops, enemies and the castle are always listed).").Value;
        s.ExploreMargin = cfg.Bind(scan, "ExploreMargin", d.ExploreMargin, "Margin added on both sides of the explored area.").Value;
        s.HideDestroyedPortals = cfg.Bind(scan, "HideDestroyedPortals", d.HideDestroyedPortals,
            "Hide destroyed portals (otherwise they are listed as destroyed).").Value;

        const string alerts = "4. Alerts and sounds";
        s.EnemyAlert = cfg.Bind(alerts, "EnemyAlert", d.EnemyAlert, "Sound and speech alert when enemies approach.").Value;
        s.EnemyAlertRange = cfg.Bind(alerts, "EnemyAlertRange", d.EnemyAlertRange,
            "Distance of the first enemy alert; the next ones are at half and a quarter of it.").Value;
        s.CrownAlert = cfg.Bind(alerts, "CrownAlert", d.CrownAlert, "Alert when your crown is on the ground or carried away.").Value;
        s.AnnounceDayPhases = cfg.Bind(alerts, "AnnounceDayPhases", d.AnnounceDayPhases,
            "Sound and speech at dawn, day, evening and night.").Value;
        s.CaveBeacon = cfg.Bind(alerts, "CaveBeacon", d.CaveBeacon,
            "Greed cave: a beacon leads you nest after nest to the bomb, then to the exit once the fuse is lit.").Value;
        s.PaySound = cfg.Bind(alerts, "PaySound", d.PaySound,
            "Short chime when the object in front of you can be paid right now.").Value;
        s.TutorialBeacon = cfg.Bind(alerts, "TutorialBeacon", d.TutorialBeacon,
            "During the tutorial, a beep leads to the ghost guide (faster and louder when closer, on its side); the hint is spoken when close and when you are on it.").Value;
        s.IndependentAudio = cfg.Bind(alerts, "IndependentAudio", d.IndependentAudio,
            "Play the mod's sounds through its own audio output: the game volume does not lower them.").Value;
        s.ModSoundVolume = cfg.Bind(alerts, "ModSoundVolume", d.ModSoundVolume,
            "Volume of all the mod's sounds, from 0 to 1. The volumes below apply on top of it, for each kind of sound.").Value;
        s.VolumeBeacons = cfg.Bind(alerts, "VolumeBeacons", d.VolumeBeacons,
            "Volume of the beacon beeps (tutorial, selected item, Greed cave), from 0 to 1.").Value;
        s.VolumeObjects = cfg.Bind(alerts, "VolumeObjects", d.VolumeObjects,
            "Volume of the object sounds (object in front of you, objects passed at a gallop), from 0 to 1.").Value;
        s.VolumeRadar = cfg.Bind(alerts, "VolumeRadar", d.VolumeRadar, "Volume of the sound radar, from 0 to 1.").Value;
        s.VolumePay = cfg.Bind(alerts, "VolumePay", d.VolumePay, "Volume of the 'you can pay' chime, from 0 to 1.").Value;
        s.VolumeAlerts = cfg.Bind(alerts, "VolumeAlerts", d.VolumeAlerts,
            "Volume of the alerts (enemies, lost crown, time of day), from 0 to 1. Needs IndependentAudio; without it, only 0 (silent) has an effect.").Value;
        s.HoverSounds = cfg.Bind(alerts, "HoverSounds", d.HoverSounds,
            "Play the sound of the object selected by the game (castle, wall, tower, farm, mount cry...).").Value;
        var radarRange = cfg.Bind(alerts, "SoundRadarRange", d.SoundRadarRange,
            "Starting range of the sound radar; switch it in game between 30, 50 and 100 (SoundRadarRange shortcut).");
        if (migrate && Math.Abs(radarRange.Value - 50f) < 0.01f) radarRange.Value = d.SoundRadarRange; // former default
        s.SoundRadarRange = radarRange.Value;
        s.SoundRadarDelay = cfg.Bind(alerts, "SoundRadarDelay", d.SoundRadarDelay,
            "Seconds between two sounds of the sound radar (0.1 to 3).").Value;
        s.SoundsEnabled = cfg.Bind(alerts, "SoundsEnabled", d.SoundsEnabled,
            "Mod sounds (Sounds folder; replace a WAV file with your own, keeping its name).").Value;

        const string menus = "5. Menus";
        s.MenuNarration = cfg.Bind(menus, "MenuNarration", d.MenuNarration, "Read the game menus.").Value;
        s.LogUI = cfg.Bind(menus, "LogUI", d.LogUI, "Write every selected menu element to the log (development aid).").Value;

        const string tuto = "9. Tutorial";
        s.TutorialHelp = (cfg.Bind(tuto, "TutorialHelp", d.TutorialHelp,
            "Help during the starting tutorial: full (every help below), short (instructions and beacon only), off (nothing is spoken unless you ask with the TutorialHint shortcut).").Value ?? "").Trim().ToLowerInvariant();
        s.TutorialLesson = cfg.Bind(tuto, "TutorialLesson", d.TutorialLesson,
            "Short lesson before the first step: walk, run, follow the beep, pay. Switched off by itself once given or skipped; switch it on to hear it again in a new game.").Value;
        s.TutorialStuckHelp = cfg.Bind(tuto, "TutorialStuckHelp", d.TutorialStuckHelp,
            "Explain what to press when you have not moved forward for a while.").Value;
        s.TutorialStuckDelay = cfg.Bind(tuto, "TutorialStuckDelay", d.TutorialStuckDelay,
            "Seconds without progress before that help.").Value;
        s.TutorialProgress = cfg.Bind(tuto, "TutorialProgress", d.TutorialProgress,
            "Progress marks: getting closer, wrong way, step completed.").Value;
        s.QuietTutorial = cfg.Bind(tuto, "QuietTutorial", d.QuietTutorial,
            "During the starting tutorial, hold back the announcements that do not help with the current step (objects passed, zones, abilities). Danger alerts stay.").Value;
        s.TutorialKeyTips = cfg.Bind(tuto, "TutorialKeyTips", d.TutorialKeyTips,
            "Tutorial instructions end with the mod shortcuts useful at that moment.").Value;

        const string keys = "6. Keys";
        foreach (var def in AccessKeys.Definitions)
        {
            var entry = cfg.Bind(keys, def.Name, def.Default,
                def.Description + " Examples: O, Ctrl+Home, F9, PageDown. Empty = disabled.");
            // Shortcuts that used Shift (Left Shift triggers mount abilities) moved to new
            // defaults: update config files that still hold the old default.
            if (migrate && def.OldDefault != null && entry.Value == def.OldDefault) entry.Value = def.Default;
            s.Keys.Set(def.Name, entry.Value, log);
        }

        const string pad = "7. Gamepad";
        s.GamepadEnabled = cfg.Bind(pad, "GamepadEnabled", d.GamepadEnabled,
            "Use the gamepad (Xbox pads, or any pad Steam Input presents as one) for the mod shortcuts.").Value;
        s.GamepadBlockGame = cfg.Bind(pad, "BlockGameWhileLayerHeld", d.GamepadBlockGame,
            "While a layer button is held, the game ignores the pad, so mod shortcuts never drop a coin or move the monarch.").Value;
        string layers = cfg.Bind(pad, "LayerButtons", "LB,RB",
            "Buttons that open a layer of mod shortcuts while held (comma separated).").Value;
        var layerList = new System.Collections.Generic.List<PadButton>();
        foreach (string part in layers.Split(','))
            if (Enum.TryParse(part.Trim(), true, out PadButton b) && b != PadButton.None) layerList.Add(b);
        s.GamepadLayerButtons = layerList.ToArray();
        foreach (var def in AccessKeys.Definitions)
        {
            string text = cfg.Bind(pad, "Pad" + def.Name, def.Pad,
                def.Description + " Buttons: A, B, X, Y, LB, RB, LT, RT, Back, Start, LS, RS, DpadUp, DpadDown, DpadLeft, DpadRight, RStickUp, RStickDown, RStickLeft, RStickRight. " +
                "Hold the first buttons, press the last one (e.g. LB+DpadRight). Empty = disabled.").Value;
            s.Keys.SetPad(def.Name, text, log);
        }
        foreach (var stick in AccessKeys.StickDefaults)
            s.Keys.SetStick(stick.Button, cfg.Bind(pad, stick.Setting, stick.Action,
                "Right stick without LB or RB: name of a shortcut of section 6 (e.g. Wallet, Time, Census). Empty = none. When all five are empty, the game gets its right stick back.").Value);
        if (migrate) version.Value = ConfigVersion;
        return s;
    }
}

/// <summary>Calls the core every frame.</summary>
public class UpdateDriver : MonoBehaviour
{
    public UpdateDriver(IntPtr ptr) : base(ptr) { }

    private void Update() => AccessMod.Tick();
}

internal sealed class BepInExLog : IModLog
{
    private readonly ManualLogSource _log;
    public BepInExLog(ManualLogSource log) => _log = log;
    public void Info(string message) => _log.LogInfo(message);
    public void Warn(string message) => _log.LogWarning(message);
    public void Error(string message) => _log.LogError(message);
}
