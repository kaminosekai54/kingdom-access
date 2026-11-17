// BepInEx, the program that loads the mod. loader.txt names the one version tested with the current game, with its fingerprints:
// a loader that does not fit the game silently prevents every mod from starting.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

enum LoaderState { Missing, Good, Newer, Wrong }

static class Loader
{
    public static readonly string Version, Url, Hash;
    static readonly int[] Broken;
    static readonly List<string[]> Files = new List<string[]>(); // fingerprint, path
    const string CORE = @"BepInEx\core";

    static Loader()
    {
        using (var r = new StreamReader(Program.Resource("loader.txt")))
            for (string l = r.ReadLine(); l != null; l = r.ReadLine())
            {
                var key = Regex.Match(l, @"^(\w+)=(.*)$");
                var file = Regex.Match(l, @"^([0-9a-f]{64})  (.+)$");
                if (file.Success) Files.Add(new[] { file.Groups[1].Value, file.Groups[2].Value.Replace('/', '\\') });
                else if (key.Groups[1].Value == "version") Version = key.Groups[2].Value;
                else if (key.Groups[1].Value == "url") Url = key.Groups[2].Value;
                else if (key.Groups[1].Value == "sha256") Hash = key.Groups[2].Value;
                else if (key.Groups[1].Value == "broken") Broken = key.Groups[2].Value.Split(',').Select(int.Parse).ToArray();
            }
    }

    static string T(string fr, string en) { return Program.T(fr, en); }

    static int Build(string version) { var m = Regex.Match(version ?? "", @"be\.(\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) : 0; }

    /// <summary>Version found in the game folder, "" if unknown, null if there is no BepInEx.</summary>
    public static string Installed(string game)
    {
        string core = Path.Combine(game, CORE, "BepInEx.Core.dll");
        if (!File.Exists(core)) return Directory.Exists(Path.Combine(game, CORE)) ? "" : null;
        return (FileVersionInfo.GetVersionInfo(core).ProductVersion ?? "").Split('+')[0];
    }

    public static LoaderState State(string game)
    {
        string v = Installed(game);
        if (v == null) return LoaderState.Missing;
        if (Files.All(f => File.Exists(Path.Combine(game, f[1])) && Program.Sha256(Path.Combine(game, f[1])) == f[0])) return LoaderState.Good;
        return Build(v) > Build(Version) && !Broken.Contains(Build(v)) && File.Exists(Path.Combine(game, "winhttp.dll")) ? LoaderState.Newer : LoaderState.Wrong;
    }

    /// <summary>One sentence for the player.</summary>
    public static string Describe(string game)
    {
        string v = Installed(game);
        switch (State(game))
        {
            case LoaderState.Missing: return T("BepInEx, qui charge le mod, sera installé : version ", "BepInEx, which loads the mod, will be installed: version ") + Version + ".";
            case LoaderState.Good: return T("BepInEx, qui charge le mod, est à la bonne version.", "BepInEx, which loads the mod, is at the right version.");
            case LoaderState.Newer: return T("BepInEx est en version ", "BepInEx is at version ") + v + T(", plus récente que celle testée avec le mod. Elle sera gardée.", ", newer than the one tested with the mod. It will be kept.");
            default: return T("BepInEx ", "BepInEx ") + v + T(" ne convient pas : il sera remplacé par la version ", " does not fit: it will be replaced by version ") + Version + T(". L’ancien sera gardé à part, vos autres mods et vos réglages restent en place.", ". The old one will be set aside, your other mods and settings stay in place.");
        }
    }

    /// <summary>Gets the archive: beside this program if the player put it there, otherwise from the internet. Returns its path.</summary>
    static string Fetch(string temp, bool quiet)
    {
        string name = Uri.UnescapeDataString(Url.Substring(Url.LastIndexOf('/') + 1)), beside = Path.Combine(Path.GetDirectoryName(Program.Me), name);
        if (File.Exists(beside) && Program.Sha256(beside) == Hash) return beside;
        string file = Path.Combine(temp, "loader.zip"), url = Program.Test("GITHUB") != null ? Program.Test("GITHUB") + "/loader.zip" : Url;
        try
        {
            if (quiet) Update.Download(url, Hash, file, new Dialogs.Progress());
            else if (!Dialogs.Wait(T("Téléchargement de BepInEx", "Downloading BepInEx"), T("Environ 41 mégaoctets. L’installation suivra toute seule.", "About 41 megabytes. The installation will follow by itself."), true, p => Update.Download(url, Hash, file, p))) return null;
        }
        catch (Exception e)
        {
            throw new Exception(T("BepInEx n’a pas pu être téléchargé : ", "BepInEx could not be downloaded: ") + e.Message + "\n\n" +
                T("Rien n’a été changé. Vérifiez votre connexion à internet, puis recommencez. Sans internet, mettez ce fichier à côté de l’installateur : ", "Nothing was changed. Check your internet connection, then try again. Without internet, put this file beside the installer: ") + name);
        }
        return file;
    }

    /// <summary>Prepares the new files. Returns their top-level paths, or null if the player stopped the download.</summary>
    public static List<string> Prepare(Swap swap, string temp, bool quiet)
    {
        string zip = Fetch(temp, quiet);
        if (zip == null) return null;
        Setup.Extract(ZipFile.OpenRead(zip), swap.Staged);
        var tops = Directory.GetFileSystemEntries(swap.Staged).Select(Path.GetFileName).Where(n => n != "BepInEx").ToList();
        tops.Add(CORE);
        return tops;
    }

    /// <summary>Puts the prepared loader in place. The old one stays in the backup folder, except for what BepInEx generates again.</summary>
    public static void Replace(Swap swap, List<string> tops, string game, Action<string, string> keep)
    {
        bool before = Installed(game) != null;
        foreach (string p in tops) swap.Put(p);
        // Made for the old version of BepInEx: it writes them again at the next start.
        swap.Remove(@"BepInEx\interop");
        swap.Remove(@"BepInEx\unity-libs");
        swap.Remove(@"BepInEx\cache");
        if (before) foreach (string p in tops) keep(swap.Old(p), p);
    }

    /// <summary>True if BepInEx also serves something else than this mod.</summary>
    public static bool Shared(string game)
    {
        string plugins = Path.Combine(game, @"BepInEx\plugins"), patchers = Path.Combine(game, @"BepInEx\patchers"), mod = Path.Combine(game, Setup.MOD);
        return Directory.Exists(plugins) && Directory.GetFileSystemEntries(plugins).Any(p => !p.Equals(mod, StringComparison.OrdinalIgnoreCase))
            || Directory.Exists(patchers) && Directory.EnumerateFileSystemEntries(patchers).Any();
    }

    /// <summary>Removes BepInEx. Its settings are only removed when asked; anything unknown stays.</summary>
    public static void Remove(string game, bool settings)
    {
        foreach (string p in new[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version" }) File.Delete(Path.Combine(game, p));
        // Other programs can have a file with this name.
        string log = Path.Combine(game, "changelog.txt");
        if (Files.Any(f => f[1] == "changelog.txt" && File.Exists(log) && Program.Sha256(log) == f[0])) File.Delete(log);
        foreach (string d in new[] { "dotnet", CORE, @"BepInEx\interop", @"BepInEx\unity-libs", @"BepInEx\cache" })
            if (Directory.Exists(Path.Combine(game, d))) Directory.Delete(Path.Combine(game, d), true);
        foreach (string f in new[] { "LogOutput.log", "ErrorLog.log" }) File.Delete(Path.Combine(game, "BepInEx", f));
        if (settings) File.Delete(Path.Combine(game, @"BepInEx\config\BepInEx.cfg"));
        foreach (string d in new[] { "plugins", "patchers", "config", "" }) Setup.DeleteIfEmpty(Path.Combine(game, "BepInEx", d));
    }
}
