// Finds Kingdom Two Crowns wherever it is installed. Only reads the disks and the lists kept by the shops.
// A game is always designated by its folder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class Game
{
    public const string Exe = "KingdomTwoCrowns.exe";
    const string STEAM_ID = "701160", NAME = "Kingdom Two Crowns";
    const string UNINSTALL = @"\Microsoft\Windows\CurrentVersion\Uninstall";

    static string T(string fr, string en) { return Program.T(fr, en); }

    /// <summary>True if this folder holds the game. GameAssembly.dll: the mod only works with this kind of build.</summary>
    public static bool Is(string dir)
    {
        try { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, Exe)) && File.Exists(Path.Combine(dir, "GameAssembly.dll")); }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Game folder of an installed copy of this program (game\BepInEx\plugins\KingdomAccess), or null.</summary>
    public static string OfInstalledCopy(string exe)
    {
        string mod = Path.GetDirectoryName(exe), end = "\\" + Setup.MOD;
        if (!mod.EndsWith(end, StringComparison.OrdinalIgnoreCase)) return null;
        string game = mod.Substring(0, mod.Length - end.Length);
        return Is(game) ? game : null;
    }

    public static bool Running
    {
        get
        {
            string name = Program.Testing ? Program.Test("PROCESS") : Path.GetFileNameWithoutExtension(Exe);
            return name != null && Process.GetProcessesByName(name).Length > 0;
        }
    }

    /// <summary>Name of the place, for a list of choices.</summary>
    public static string Where(string dir) { return (dir.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) >= 0 ? "Steam, " : "") + dir; }

    /// <summary>Every copy of the game known to the shops: Steam, Epic Games, GOG, then any program declared to Windows.</summary>
    public static List<string> InShops()
    {
        var l = new List<string>();
        foreach (string d in Steam().Concat(Epic()).Concat(Program.Testing ? new string[0] : Declared()))
        {
            string full = Clean(d);
            if (full != null && Is(full) && !l.Contains(full, StringComparer.OrdinalIgnoreCase)) l.Add(full);
        }
        return l;
    }

    static string Clean(string dir)
    {
        try { return string.IsNullOrEmpty(dir) ? null : Path.GetFullPath(dir).TrimEnd('\\'); }
        catch (Exception e) { if (e is ArgumentException || e is NotSupportedException || e is PathTooLongException) return null; throw; }
    }

    static string Read(string file)
    {
        try { return File.Exists(file) ? File.ReadAllText(file) : ""; }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }

    static IEnumerable<string> Steam()
    {
        var roots = Program.Testing ? new object[] { Program.Test("STEAM") } : new[] {
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null),
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null),
            @"C:\Program Files (x86)\Steam" };
        foreach (string steam in roots.OfType<string>())
        {
            var libraries = new List<string> { steam };
            foreach (Match m in Regex.Matches(Read(Path.Combine(steam, "steamapps", "libraryfolders.vdf")), "\"path\"\\s+\"([^\"]+)\"")) libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            foreach (string library in libraries)
            {
                // Steam notes the real name of the folder in this file.
                var m = Regex.Match(Read(Path.Combine(library, "steamapps", "appmanifest_" + STEAM_ID + ".acf")), "\"installdir\"\\s+\"([^\"]+)\"");
                if (m.Success) yield return Path.Combine(library, "steamapps", "common", m.Groups[1].Value);
                yield return Path.Combine(library, "steamapps", "common", NAME);
            }
        }
    }

    /// <summary>Folders of all the games installed by the Epic Games launcher.</summary>
    static IEnumerable<string> Epic()
    {
        string root = Program.Testing ? Program.Test("EPIC") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic");
        if (root == null) yield break;
        var files = new List<string> { Path.Combine(root, "UnrealEngineLauncher", "LauncherInstalled.dat") };
        try { files.AddRange(Directory.GetFiles(Path.Combine(root, "EpicGamesLauncher", "Data", "Manifests"), "*.item")); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        foreach (string f in files)
            foreach (Match m in Regex.Matches(Read(f), "\"InstallLocation\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.)*\")"))
            {
                string d = null;
                try { d = new JavaScriptSerializer().Deserialize<string>(m.Groups[1].Value); }
                catch (ArgumentException) { }
                yield return d;
            }
    }

    /// <summary>Folders declared in the registry: games of GOG, and installed programs with the name of the game.</summary>
    static IEnumerable<string> Declared()
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            foreach (string software in new[] { "SOFTWARE", @"SOFTWARE\WOW6432Node" })
                foreach (string key in new[] { @"\GOG.com\Games", UNINSTALL })
                    using (var k = root.OpenSubKey(software + key))
                    {
                        if (k == null) continue;
                        foreach (string name in k.GetSubKeyNames())
                        {
                            string d;
                            try
                            {
                                using (var s = k.OpenSubKey(name))
                                {
                                    if (s == null) continue;
                                    if (key == UNINSTALL && !Convert.ToString(s.GetValue("DisplayName")).StartsWith(NAME, StringComparison.OrdinalIgnoreCase)) continue;
                                    d = Convert.ToString(s.GetValue(key == UNINSTALL ? "InstallLocation" : "path"));
                                }
                            }
                            catch (System.Security.SecurityException) { continue; }
                            yield return d.Trim('"');
                        }
                    }
    }

    /// <summary>Looks in every folder of every disk of the computer. Network disks and the folder of Windows are left out.</summary>
    static List<string> OnDisks(Dialogs.Progress progress)
    {
        var found = new List<string>();
        string test = Program.Test("DISKS"), windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var queue = new Queue<string>(test != null ? new[] { test } : DriveInfo.GetDrives()
            .Where(d => (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady).Select(d => d.RootDirectory.FullName));
        while (queue.Count > 0 && !progress.Stop)
        {
            string dir = queue.Dequeue();
            if (Is(dir)) { found.Add(dir); continue; }
            try
            {
                foreach (var d in new DirectoryInfo(dir).EnumerateDirectories())
                {
                    // A link can lead back to a folder already seen.
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0 || d.Name.StartsWith("$") || d.Name == "System Volume Information") continue;
                    if (!d.FullName.Equals(windows, StringComparison.OrdinalIgnoreCase)) queue.Enqueue(d.FullName);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return found;
    }

    /// <summary>Several copies: the player chooses. Returns null if they give up.</summary>
    public static string Pick(List<string> l)
    {
        if (l.Count < 2) return l.FirstOrDefault();
        int n = Dialogs.Choose(T("Dans quel jeu installer le mod ?", "Which game should get the mod?"), NAME + T(" est installé à plusieurs endroits.", " is installed in several places."), l.Take(8).Select(Where).ToArray());
        return n < 0 ? null : l[n];
    }

    /// <summary>The game was not found by itself: search the whole computer, or let the player show it. Returns null if they give up.</summary>
    public static string Ask(string explanation)
    {
        while (true)
        {
            int n = Dialogs.Choose(T("Où est Kingdom Two Crowns ?", "Where is Kingdom Two Crowns?"), explanation,
                T("Chercher sur tout l’ordinateur\nCela peut prendre quelques minutes.", "Search the whole computer\nThis can take a few minutes."),
                T("Choisir le jeu moi-même\nMontrer le fichier ", "Choose the game myself\nShow the file ") + Exe + ".");
            if (n < 0) return null;
            string dir = null;
            if (n == 0)
            {
                List<string> l = null;
                bool done = Dialogs.Wait(T("Recherche du jeu", "Searching for the game"), T("Tous les disques de l’ordinateur sont parcourus. Une fenêtre s’ouvrira à la fin.", "Every disk of the computer is searched. A window will open at the end."), false, p => l = OnDisks(p));
                dir = Pick(l ?? new List<string>());
                explanation = done && l.Count == 0 ? T("La recherche est finie. Le jeu n’est pas sur cet ordinateur, ou son dossier est protégé.", "The search is over. The game is not on this computer, or its folder is protected.") : T("Aucun jeu choisi.", "No game chosen.");
            }
            else
            {
                string file = Dialogs.PickGame();
                if (file == null) { explanation = T("Aucun jeu choisi.", "No game chosen."); continue; }
                dir = Path.GetDirectoryName(file);
                if (!Is(dir)) { explanation = T("Ce dossier ne contient pas le jeu : ", "This folder does not hold the game: ") + dir; dir = null; }
            }
            if (dir != null) return dir;
        }
    }
}
