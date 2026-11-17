// Installs and removes the mod in the game folder, and the main window.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup
{
    public const string MOD = @"BepInEx\plugins\KingdomAccess";
    const string LIST = "installed-files.txt"; // what this program installed: version, then fingerprint and path of each file
    const string CORE_DLL = "KingdomAccess.Core.dll", CONFIG = @"BepInEx\config\kingdom.access.cfg", BACKUPS = @"BepInEx\KingdomAccess-backups";

    // The tests have their own key and shortcut: they must not touch a mod that is really installed.
    static readonly string KEY = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KingdomAccess" + (Program.Testing ? "-test" + Program.Test("KEY") : "");
    static string Shortcut { get { return Path.Combine(Program.Testing ? Program.Test("STEAM") : Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Kingdom Access Setup.lnk"); } }

    static string T(string fr, string en) { return Program.T(fr, en); }

    // ---------------------------------------------------------------- state

    class Installed
    {
        public string Version; // null: not installed; "": installed, version unknown
        public Dictionary<string, string> Files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // path, fingerprint
    }

    static Installed Look(string game)
    {
        var r = new Installed();
        string mod = Path.Combine(game, MOD), list = Path.Combine(mod, LIST), core = Path.Combine(mod, CORE_DLL);
        if (File.Exists(list))
        {
            var lines = File.ReadAllLines(list);
            r.Version = lines.FirstOrDefault() ?? "";
            foreach (string l in lines.Skip(1)) if (l.Length > 66) r.Files[l.Substring(66)] = l.Substring(0, 64);
        }
        if (!File.Exists(core)) r.Version = null;
        // Copied by hand, or built by a developer over an installed version: the list does not describe it any more.
        else if (r.Version == null || !r.Files.ContainsKey(CORE_DLL) || Program.Sha256(core) != r.Files[CORE_DLL]) r.Version = "";
        return r;
    }

    /// <summary>Version of the mod in this game, "" if it is unknown, null if there is none.</summary>
    public static string InstalledVersion(string game) { return Look(game).Version; }

    /// <summary>The game chosen before, if it is still there.</summary>
    static string Remembered()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(KEY))
        {
            string d = k == null ? null : k.GetValue("InstallLocation") as string;
            return Game.Is(d) ? d : null;
        }
    }

    static string FromArguments(string[] args)
    {
        string d = Program.Value(args, "--dir");
        if (d == null) return null;
        d = Path.GetFullPath(d).TrimEnd('\\');
        if (!Game.Is(d)) throw new Exception(T("ce dossier ne contient pas le jeu : ", "this folder does not hold the game: ") + d);
        return d;
    }

    static bool CanWrite(string game)
    {
        try
        {
            foreach (string d in new[] { game, Path.Combine(game, "BepInEx"), Path.Combine(game, @"BepInEx\plugins"), Path.Combine(game, MOD) }.Where(Directory.Exists))
                using (File.Create(Path.Combine(d, "KingdomAccess-write-test"), 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>Some game folders are protected by Windows: this program then starts again with administrator rights, for this action only.</summary>
    static bool Elevate(string game, string action)
    {
        if (Dialogs.Say(T("Windows protège le dossier du jeu. Après OK, Windows vous demandera d’autoriser l’installateur : choisissez Oui.", "Windows protects the game folder. After OK, Windows will ask you to allow the installer: choose Yes."), MessageBoxButtons.OKCancel) != DialogResult.OK) return false;
        try { Process.Start(new ProcessStartInfo(Program.Me, "--do " + action + " --dir \"" + game + "\"") { UseShellExecute = true, Verb = "runas" }); return true; }
        catch (Win32Exception) { return false; } // refused
    }

    /// <summary>Asks the player to close the game. Returns false if they give up. In the background, waits as long as needed.</summary>
    static bool GameClosed(bool quiet, bool wait)
    {
        while (Game.Running)
        {
            if (wait) { Thread.Sleep(1000); continue; }
            if (quiet || Dialogs.Say(T("Kingdom Two Crowns est ouvert. Fermez le jeu, puis choisissez Réessayer.", "Kingdom Two Crowns is open. Close the game, then choose Retry."), MessageBoxButtons.RetryCancel) != DialogResult.Retry) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- windows

    /// <summary>--quiet: no question. With --wait: prepares everything, then waits for the game to be closed.</summary>
    public static int Quiet(string[] args)
    {
        string game = FromArguments(args) ?? Remembered() ?? Game.InShops().FirstOrDefault();
        if (game == null) return 1;
        if (!args.Contains("--wait")) return Install(game, true, false) ? 0 : 1;

        using (var one = new Mutex(false, Update.OneAtATime))
        {
            try { if (!one.WaitOne(15000)) return 1; }
            catch (AbandonedMutexException) { }
            string before = InstalledVersion(game);
            try
            {
                if (!Install(game, true, true)) return 1;
                Update.Tell(game, "installed " + Program.Version + " " + before);
                return 0;
            }
            catch (Exception e)
            {
                Update.Tell(game, "failed " + e.Message.Split('\n')[0]);
                return 1;
            }
            finally { one.ReleaseMutex(); }
        }
    }

    public static int Menu(string[] args)
    {
        string game = FromArguments(args), action = Program.Value(args, "--do");
        if (game != null && action != null) return Do(action, game) ? 0 : 1;

        if (game == null) game = Remembered();
        var found = game != null ? new List<string> { game } : Game.InShops();
        if (found.Count > 1)
        {
            // The mod is already in one of them: that one.
            var with = found.Where(g => InstalledVersion(g) != null).ToList();
            if (with.Count == 1) found = with;
        }
        while (true)
        {
            game = found.Count == 1 ? found[0] : null;
            string version = game == null ? null : InstalledVersion(game);
            string text = game != null ? T("Jeu trouvé : ", "Game found: ") + Game.Where(game) + "\n" + Loader.Describe(game)
                : found.Count > 1 ? T("Le jeu est installé à plusieurs endroits : vous choisirez à l’étape suivante.", "The game is installed in several places: you will choose at the next step.")
                : T("Le jeu n’est pas encore trouvé : vous pourrez le chercher à l’étape suivante.", "The game is not found yet: you will be able to search for it at the next step.");
            var actions = new List<string>();
            var choices = new List<string>();
            Action<string, string> offer = (name, title) => { actions.Add(name); choices.Add(title); };
            if (version == null) offer("install", T("Installer le mod\nVersion ", "Install the mod\nVersion ") + Program.Version + T(", avec tout ce qu’il lui faut.", ", with everything it needs."));
            else
            {
                offer("update", T("Vérifier et mettre à jour\nCherche la dernière version sur GitHub, puis l’installe si elle est plus récente. Vos réglages et vos raccourcis sont gardés.", "Check and update\nLooks for the last version on GitHub, then installs it if it is newer. Your settings and shortcuts are kept."));
                // Without internet: the version held by this file. Never an older one.
                if (version == Program.Version) offer("install", T("Réparer\nRemet la version ", "Repair\nInstalls version ") + version + T(" et vérifie BepInEx.", " again and checks BepInEx."));
                else if (Update.Newer(Program.Version, version)) offer("install", T("Installer la version " + Program.Version + " de ce fichier", "Install version " + Program.Version + " from this file"));
                offer("uninstall", T("Désinstaller le mod\nLe jeu et vos sauvegardes ne changent pas.", "Uninstall the mod\nThe game and your saves do not change."));
            }
            if (found.Count > 0) offer("search", T("Choisir un autre dossier du jeu\nChercher sur tout l’ordinateur, ou montrer le jeu.", "Choose another game folder\nSearch the whole computer, or show the game."));

            int n = Dialogs.Choose(version == null ? T("Le mod n’est pas installé.", "The mod is not installed.")
                : version == "" ? T("Le mod est installé, version inconnue.", "The mod is installed, unknown version.")
                : T("Le mod est installé, version ", "The mod is installed, version ") + version + ".", text, choices.ToArray());
            if (n < 0) return 1;
            if (actions[n] == "search" || game == null)
            {
                string chosen = actions[n] != "search" && found.Count > 1 ? Game.Pick(found)
                    : Game.Ask(T("L’installateur peut chercher le jeu, ou vous pouvez le montrer.", "The installer can search for the game, or you can show it."));
                if (chosen == null) continue;
                found = new List<string> { chosen };
                // The choice of a game was a step of the installation: go on, unless the mod is already there.
                if (actions[n] == "search" || InstalledVersion(chosen) != null) continue;
                game = chosen;
            }
            if (Do(actions[n], game)) return 0;
            if (actions[n] != "update") return 1;
        }
    }

    /// <summary>Runs one action, and says how it ended. Returns true if it was done.</summary>
    static bool Do(string action, string game)
    {
        if (!CanWrite(game)) return Elevate(game, action);
        if (action == "uninstall") return Uninstall(game, false, false);
        if (action == "update") return Update.Check(game, InstalledVersion(game));
        if (!Install(game, false, false)) return false;
        Dialogs.Say(T("C’est prêt. Kingdom Access ", "All set. Kingdom Access ") + Program.Version + T(" est installé.", " is installed.") + "\n\n" + FirstStart(game));
        return true;
    }

    /// <summary>What to expect at the next start of the game.</summary>
    public static string FirstStart(string game)
    {
        return Directory.Exists(Path.Combine(game, @"BepInEx\interop"))
            ? T("Vous pouvez lancer le jeu.", "You can start the game.")
            : T("Lancez le jeu comme d’habitude, avec votre lecteur d’écran ouvert et internet connecté. Le premier démarrage est plus long : BepInEx prépare ses fichiers, sans rien dire, pendant quelques minutes. Attendez d’entendre « Kingdom Access » avant d’appuyer sur une touche.",
                "Start the game as usual, with your screen reader running and an internet connection. The first start is longer: BepInEx prepares its files, silently, for a few minutes. Wait until you hear \"Kingdom Access\" before pressing a key.");
    }

    // ---------------------------------------------------------------- install

    public static void Extract(ZipArchive zip, string dir)
    {
        string root = Path.GetFullPath(dir) + "\\";
        using (zip)
            foreach (var f in zip.Entries)
            {
                if (f.FullName.EndsWith("/")) continue;
                string target = Path.GetFullPath(Path.Combine(root, f.FullName.Replace('/', '\\')));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(f.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                f.ExtractToFile(target, true);
            }
    }

    static bool IsSound(string rel) { return rel.StartsWith(@"Sounds\", StringComparison.OrdinalIgnoreCase); }

    /// <summary>Installs the version held by this file, and BepInEx if needed. Returns false if the player gives up.</summary>
    public static bool Install(string game, bool quiet, bool wait)
    {
        if (!wait && !GameClosed(quiet, false)) return false;
        if (!CanWrite(game)) throw new UnauthorizedAccessException(T("Windows protège le dossier du jeu", "Windows protects the game folder"));
        string temp = Update.NewTemp(), backup = null;
        var swap = new Swap(game);
        try
        {
            var state = Loader.State(game);
            List<string> loader = null;
            if ((state == LoaderState.Missing || state == LoaderState.Wrong) && (loader = Loader.Prepare(swap, temp, quiet)) == null) { swap.Undo(); return false; }
            string staged = Path.Combine(swap.Staged, MOD);
            Extract(new ZipArchive(Program.Resource("mod.zip")), staged);
            var files = Directory.GetFiles(staged, "*", SearchOption.AllDirectories).Select(f => f.Substring(staged.Length + 1)).ToList();
            var hashes = files.ToDictionary(f => f, f => Program.Sha256(Path.Combine(staged, f)));
            File.Copy(Program.Me, Path.Combine(staged, Program.ExeName));
            File.WriteAllLines(Path.Combine(staged, LIST), new[] { Program.Version }.Concat(files.Select(f => hashes[f] + "  " + f)));
            if (!GameClosed(quiet, wait)) { swap.Undo(); return false; }

            Action<string, string> keep = (from, rel) =>
            {
                if (backup == null) backup = Path.Combine(game, BACKUPS, DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
                string to = Path.Combine(backup, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (Directory.Exists(from)) CopyFolder(from, to); else if (File.Exists(from)) File.Copy(from, to, true);
            };
            if (loader != null) Loader.Replace(swap, loader, game, keep);

            var old = Look(game);
            foreach (string f in files)
            {
                string rel = Path.Combine(MOD, f), current = Path.Combine(game, rel);
                if (File.Exists(current))
                {
                    string hash = Program.Sha256(current), known;
                    if (hash == hashes[f]) continue;
                    bool listed = old.Files.TryGetValue(f, out known);
                    // A sound replaced by the player stays. Left alone after an uninstallation, it is theirs too.
                    if (IsSound(f) && (listed ? hash != known : old.Version == null)) continue;
                    // Without a list, nobody knows if the player changed the sound: a copy is kept.
                    if (IsSound(f) && !listed || f.StartsWith(@"Lang\") && listed && hash != known) keep(current, rel);
                }
                swap.Put(rel);
            }
            swap.Put(Path.Combine(MOD, Program.ExeName));
            swap.Put(Path.Combine(MOD, LIST));
            // Files of the old version that the new one does not have.
            foreach (var f in old.Files.Where(f => !hashes.Keys.Contains(f.Key, StringComparer.OrdinalIgnoreCase)))
            {
                string current = Path.Combine(game, MOD, f.Key);
                if (File.Exists(current) && Program.Sha256(current) == f.Value) swap.Remove(Path.Combine(MOD, f.Key));
            }
        }
        catch
        {
            swap.Undo();
            throw;
        }
        finally { Update.TryDelete(temp); }
        swap.Finish();
        Declare(game);
        return true;
    }

    static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) CopyFolder(d, Path.Combine(to, Path.GetFileName(d)));
    }

    /// <summary>Entry in the "Installed apps" page of Windows, and shortcut in the Start menu.</summary>
    static void Declare(string game)
    {
        string exe = Path.Combine(game, MOD, Program.ExeName);
        using (var k = Registry.CurrentUser.CreateSubKey(KEY))
        {
            k.SetValue("DisplayName", Program.Title);
            k.SetValue("DisplayVersion", Program.Version);
            k.SetValue("Publisher", "Kaminosekai");
            k.SetValue("InstallLocation", game);
            k.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
            k.SetValue("QuietUninstallString", "\"" + exe + "\" --uninstall --quiet");
            k.SetValue("NoModify", 1);
            k.SetValue("NoRepair", 1);
        }
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(Shortcut);
        link.TargetPath = exe;
        link.WorkingDirectory = Path.GetDirectoryName(exe);
        link.Save();
    }

    // ---------------------------------------------------------------- uninstall

    public static int Uninstall(string[] args)
    {
        bool quiet = args.Contains("--quiet");
        string game = FromArguments(args) ?? Remembered();
        if (game == null || InstalledVersion(game) == null) throw new Exception(T("le mod n’est pas installé", "the mod is not installed"));
        if (!CanWrite(game)) return !quiet && Elevate(game, "uninstall") ? 0 : 1;
        return Uninstall(game, quiet, args.Contains("--purge")) ? 0 : 1;
    }

    /// <summary>Without questions, the settings stay unless purge is given, and BepInEx is removed only if nothing else uses it.</summary>
    static bool Uninstall(string game, bool quiet, bool purge)
    {
        if (!quiet && Dialogs.Say(T("Désinstaller Kingdom Access ? Le jeu et vos sauvegardes ne changent pas.", "Uninstall Kingdom Access? The game and your saves do not change."), MessageBoxButtons.OKCancel) != DialogResult.OK) return false;
        if (!GameClosed(quiet, false)) return false;
        string mod = Path.Combine(game, MOD);
        var old = Look(game);
        if (!quiet)
        {
            var answer = Dialogs.Say(T("Effacer aussi vos réglages, vos raccourcis et les sons que vous avez remplacés ? Avec Non, vous les retrouverez en réinstallant le mod.", "Also delete your settings, your shortcuts and the sounds you replaced? With No, you will get them back when you install the mod again."), MessageBoxButtons.YesNoCancel, MessageBoxIcon.None, MessageBoxDefaultButton.Button2); // Enter alone deletes nothing
            if (answer == DialogResult.Cancel) return false;
            purge = answer == DialogResult.Yes;
        }
        bool shared = Loader.Shared(game), loader = !shared && Loader.Installed(game) != null;
        if (loader && !quiet)
        {
            var answer = Dialogs.Say(T("Aucun autre mod n’utilise BepInEx. Le retirer aussi ? Le jeu redevient alors comme avant l’installation.", "No other mod uses BepInEx. Remove it too? The game is then as it was before the installation."), MessageBoxButtons.YesNoCancel);
            if (answer == DialogResult.Cancel) return false;
            loader = answer == DialogResult.Yes;
        }

        // Without a list (mod copied by hand), the files held by this program say what belongs to the mod.
        var files = old.Files;
        if (files.Count == 0)
            using (var zip = new ZipArchive(Program.Resource("mod.zip")))
                foreach (var f in zip.Entries)
                    using (var s = f.Open())
                    using (var sha = System.Security.Cryptography.SHA256.Create()) files[f.FullName.Replace('/', '\\')] = Program.Hex(sha.ComputeHash(s));
        if (purge) { if (Directory.Exists(mod)) Directory.Delete(mod, true); File.Delete(Path.Combine(game, CONFIG)); }
        else
        {
            foreach (var f in files)
            {
                string p = Path.Combine(mod, f.Key);
                if (File.Exists(p) && !(IsSound(f.Key) && Program.Sha256(p) != f.Value)) File.Delete(p);
            }
            foreach (string f in new[] { LIST, Update.STATUS, Program.ExeName }) File.Delete(Path.Combine(mod, f));
            if (Directory.Exists(mod))
                foreach (string d in Directory.GetDirectories(mod, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) DeleteIfEmpty(d);
            DeleteIfEmpty(mod);
        }
        if (loader) Loader.Remove(game, purge);
        File.Delete(Shortcut);
        Registry.CurrentUser.DeleteSubKeyTree(KEY, false);
        if (!quiet)
        {
            string text = T("Le mod est désinstallé.", "The mod is uninstalled.");
            if (shared) text += "\n\n" + T("BepInEx reste en place : d’autres mods l’utilisent.", "BepInEx stays in place: other mods use it.");
            string backups = Path.Combine(game, BACKUPS);
            if (Directory.Exists(backups)) text += "\n\n" + T("Les fichiers mis de côté pendant les installations restent dans ", "The files set aside during the installations stay in ") + backups + ".";
            Dialogs.Say(text);
        }
        return true;
    }

    public static void DeleteIfEmpty(string dir) { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
}
