using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using KingdomAccess.Localization;
using SpeechOut = KingdomAccess.Speech.Speech;

namespace KingdomAccess;

/// <summary>
/// Automatic update. The installer leaves a copy of itself beside the mod: started with --auto, it
/// looks for a newer release, without any window, and installs it once the game is closed. It says
/// where it is in update-status.txt, read out here. A mod copied by hand has no installer: nothing happens.
/// </summary>
internal static class AutoUpdate
{
    private const string SetupFile = "KingdomAccess-Setup.exe", StatusFile = "update-status.txt";
    private const float CheckEvery = 5f;

    private static string _status;
    private static bool _started, _finished;
    private static float _nextCheck;

    /// <summary>Call once the welcome message was given.</summary>
    public static void Tick(string modDirectory, bool enabled, IModLog log, float now)
    {
        if (_finished || now < _nextCheck) return;
        _nextCheck = now + CheckEvery;
        if (!_started)
        {
            _started = true;
            string setup = Path.Combine(modDirectory, SetupFile);
            _status = Path.Combine(modDirectory, StatusFile);
            // What happened since the last time. A "pending" left there is out of date.
            if (File.Exists(_status)) { Announce(log); File.Delete(_status); }
            if (!enabled || !File.Exists(setup)) { _finished = true; return; }
            // Off the game's thread: an antivirus can hold the start of a program for a while.
            Task.Run(() =>
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo(setup, "--auto") { UseShellExecute = true, WorkingDirectory = modDirectory });
                    log.Info("[Update] looking for a new version.");
                }
                catch (Exception ex) { log.Warn($"[Update] installer not started: {ex.Message}"); }
            });
            return;
        }
        if (!File.Exists(_status)) return;
        _finished = true;
        Announce(log, true);
    }

    private static void Announce(IModLog log, bool current = false)
    {
        string line = File.ReadAllText(_status).Trim();
        log.Info($"[Update] {line}");
        string[] words = line.Split(' ');
        string version = words.Length > 1 ? words[1] : "";
        switch (words[0])
        {
            case "pending" when current: SpeechOut.Say(Loc.T("update.pending", version), false); break;
            case "installed": SpeechOut.Say(Loc.T("update.installed", version), false); break;
            // The reason is for the log: the installer only writes it in French or English.
            case "failed": SpeechOut.Say(Loc.T("update.failed"), false); break;
        }
    }
}
