// Updates from the official GitHub page of the mod. The new Setup file is downloaded, compared with the fingerprint given by GitHub,
// then run without questions: it installs itself, and the BepInEx version it was tested with.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Update
{
    const string REPOSITORY = "kaminosekai54/kingdom-access";
    const int TIMEOUT = 15000, MAX_SIZE = 200 << 20;
    public const string STATUS = "update-status.txt"; // read by the mod: "pending 1.2.3", "installed 1.2.3 1.2.2" or "failed reason"
    public static readonly string OneAtATime = @"Local\KingdomAccessUpdate" + (Program.Testing ? Program.Test("KEY") : "");

    class Release { public string Number, Address, Fingerprint; }

    static string T(string fr, string en) { return Program.T(fr, en); }

    // ---------------------------------------------------------------- temporary folders

    static string TempRoot { get { return Path.Combine(Path.GetTempPath(), "KingdomAccessSetup" + (Program.Testing ? Program.Test("KEY") : "")); } }

    public static string NewTemp() { return Directory.CreateDirectory(Path.Combine(TempRoot, Guid.NewGuid().ToString("N"))).FullName; }

    public static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { } // a program still running: deleted next time
    }

    /// <summary>Deletes what the previous runs could not. Recent folders can be in use.</summary>
    public static void CleanTemp()
    {
        if (!Directory.Exists(TempRoot)) return;
        foreach (string d in Directory.GetDirectories(TempRoot)) if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddDays(-1)) TryDelete(d);
    }

    // ---------------------------------------------------------------- versions

    static Version Parse(string v)
    {
        var m = Regex.Match(v ?? "", @"^v?(\d+\.\d+\.\d+)$");
        return m.Success ? new Version(m.Groups[1].Value) : null;
    }

    /// <summary>True if version a comes after version b. An unknown installed version is always older.</summary>
    public static bool Newer(string a, string b)
    {
        Version x = Parse(a), y = Parse(b);
        return x != null && (y == null || x > y);
    }

    static HttpWebRequest Ask(string address)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2: old versions of .NET do not choose it by themselves
        var r = (HttpWebRequest)WebRequest.Create(address);
        r.UserAgent = "KingdomAccess";
        r.Timeout = r.ReadWriteTimeout = TIMEOUT;
        return r;
    }

    /// <summary>Last published version, or null if nothing is published. Throws if GitHub cannot be reached.</summary>
    static Release Last()
    {
        string text;
        try
        {
            var r = Ask((Program.Test("GITHUB") ?? "https://api.github.com") + "/repos/" + REPOSITORY + "/releases/latest");
            r.Accept = "application/vnd.github+json";
            using (var answer = r.GetResponse())
            using (var reader = new StreamReader(answer.GetResponseStream())) text = reader.ReadToEnd();
        }
        catch (WebException e)
        {
            var h = e.Response as HttpWebResponse;
            if (h != null && h.StatusCode == HttpStatusCode.NotFound) return null;
            throw;
        }
        var infos = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(text);
        var p = new Release { Number = Convert.ToString(infos["tag_name"]).TrimStart('v') };
        if (Parse(p.Number) == null) return null;
        foreach (Dictionary<string, object> f in (object[])infos["assets"])
        {
            if ((string)f["name"] != Program.ExeName) continue;
            p.Address = (string)f["browser_download_url"];
            object print;
            if (f.TryGetValue("digest", out print)) p.Fingerprint = print as string;
        }
        return p;
    }

    /// <summary>Downloads a file, and refuses it unless it is exactly the expected one.</summary>
    public static void Download(string address, string sha256, string file, Dialogs.Progress progress)
    {
        using (var answer = Ask(address).GetResponse())
        using (var source = answer.GetResponseStream())
        using (var target = File.Create(file))
        using (var sha = SHA256.Create())
        {
            var buffer = new byte[65536];
            long total = 0;
            int n;
            while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (progress.Stop) return;
                if ((total += n) > MAX_SIZE) throw new Exception(T("le fichier est trop gros", "the file is too big"));
                if (answer.ContentLength > 0) progress.Percent = (int)(100 * total / answer.ContentLength);
                sha.TransformBlock(buffer, 0, n, null, 0);
                target.Write(buffer, 0, n);
            }
            sha.TransformFinalBlock(buffer, 0, 0);
            if (Program.Hex(sha.Hash) != sha256) throw new Exception(T("le fichier reçu est abîmé", "the received file is damaged"));
        }
    }

    static void DownloadSetup(Release p, string file, Dialogs.Progress progress)
    {
        if (p.Address == null || !p.Address.StartsWith((Program.Test("GITHUB") ?? "https://github.com") + "/" + REPOSITORY + "/releases/download/", StringComparison.Ordinal))
            throw new Exception(T("l’installateur manque sur la page officielle", "the installer is missing from the official page"));
        if (p.Fingerprint == null || !Regex.IsMatch(p.Fingerprint, "^sha256:[0-9a-f]{64}$")) throw new Exception(T("GitHub ne donne pas de quoi contrôler le fichier", "GitHub gives no way to check the file"));
        Download(p.Address, p.Fingerprint.Substring(7), file, progress);
    }

    // ---------------------------------------------------------------- asked by the player

    /// <summary>Checks GitHub, then installs the last version if it is newer. Returns true if the mod was updated. Every outcome is said to the player.</summary>
    public static bool Check(string game, string installed)
    {
        string same = "\n\n" + T("Le mod installé n’a pas changé.", "The installed mod has not changed.");
        Release p = null;
        try
        {
            if (!Dialogs.Wait(T("Recherche d’une nouvelle version", "Looking for a new version"), T("L’installateur interroge la page officielle du mod sur GitHub.", "The installer is asking the official page of the mod on GitHub."), false, x => p = Last())) return false;
        }
        catch (Exception e)
        {
            Dialogs.Say(T("Impossible de vérifier : GitHub ne répond pas. Vérifiez votre connexion à internet.", "Could not check: GitHub does not answer. Check your internet connection.") + "\n" + e.Message + same);
            return false;
        }
        if (p == null)
        {
            Dialogs.Say(T("Impossible de vérifier : aucune version du mod n’est publiée sur GitHub.", "Could not check: no version of the mod is published on GitHub.") + same);
            return false;
        }
        if (!Newer(p.Number, installed))
        {
            Dialogs.Say(Newer(installed, p.Number)
                ? T("Rien à installer : votre version ", "Nothing to install: your version ") + installed + T(" est plus récente que celle de GitHub, ", " is newer than the one on GitHub, ") + p.Number + "."
                : T("Le mod est à jour, version ", "The mod is up to date, version ") + installed + ".");
            return false;
        }
        string temp = NewTemp();
        try
        {
            string setup = Path.Combine(temp, Program.ExeName);
            if (p.Number == Program.Version) { if (!Setup.Install(game, false, false)) return false; } // this file is already the last version
            else
            {
                if (!Dialogs.Wait(T("Téléchargement de la version ", "Downloading version ") + p.Number, T("L’installation suivra toute seule.", "The installation will follow by itself."), true, x => DownloadSetup(p, setup, x)))
                {
                    Dialogs.Say(T("Mise à jour annulée.", "Update cancelled.") + same);
                    return false;
                }
                while (Game.Running)
                    if (Dialogs.Say(T("Kingdom Two Crowns est ouvert. Fermez le jeu, puis choisissez Réessayer.", "Kingdom Two Crowns is open. Close the game, then choose Retry."), MessageBoxButtons.RetryCancel) != DialogResult.Retry) return false;
                // The new version may bring another BepInEx: this can take a minute.
                Dialogs.Wait(T("Installation de la version ", "Installing version ") + p.Number, T("Une fenêtre s’ouvrira à la fin.", "A window will open at the end."), false, x =>
                {
                    using (var i = Program.Run(setup, "--quiet --dir \"" + game + "\"")) i.WaitForExit();
                });
            }
            if (Setup.InstalledVersion(game) != p.Number) throw new Exception(T("l’installation n’est pas allée au bout", "the installation did not finish"));
            Dialogs.Say(T("Mise à jour terminée. Le mod est en version ", "Update finished. The mod is now version ") + p.Number + T(". Vos réglages et vos raccourcis sont gardés.", ". Your settings and shortcuts are kept.") + "\n\n" + Setup.FirstStart(game));
            return true;
        }
        catch (Exception e)
        {
            Dialogs.Say(T("La mise à jour n’a pas marché : ", "The update did not work: ") + e.Message + "." + (Setup.InstalledVersion(game) == installed ? same : ""), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        finally { TryDelete(temp); }
    }

    // ---------------------------------------------------------------- in the background

    /// <summary>Leaves one line for the mod, beside it. An empty text removes it.</summary>
    public static void Tell(string game, string text)
    {
        string file = Path.Combine(game, Setup.MOD, STATUS);
        try { if (text == "") File.Delete(file); else File.WriteAllText(file, text); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>
    /// --auto, started by the installed mod with the game. Never shows a window. If a newer version is published, downloads it;
    /// the new Setup file then waits for the game to be closed. Without internet, nothing happens until the next start.
    /// </summary>
    public static int Auto()
    {
        string game = Game.OfInstalledCopy(Program.Me);
        if (game == null) return 1;
        // Not one of our versions, such as a build of the developer: never replaced without asking.
        string installed = Setup.InstalledVersion(game);
        if (string.IsNullOrEmpty(installed)) return 1;
        using (var one = new Mutex(false, OneAtATime))
        {
            try { if (!one.WaitOne(0)) return 0; } // an update is already waiting for the game to be closed
            catch (AbandonedMutexException) { }
            try
            {
                CleanTemp();
                var p = Last();
                if (p == null || !Newer(p.Number, installed)) return 0;
                string setup = Path.Combine(NewTemp(), Program.ExeName);
                DownloadSetup(p, setup, new Dialogs.Progress());
                Tell(game, "pending " + p.Number);
                Program.Run(setup, "--quiet --wait --dir \"" + game + "\"");
                return 0;
            }
            finally { one.ReleaseMutex(); }
        }
    }
}
