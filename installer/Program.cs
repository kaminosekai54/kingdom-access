// KingdomAccess-Setup.exe: installs, updates and removes Kingdom Access and the BepInEx version it needs.
//  - opened by hand: shows what it can do, in standard Windows windows that screen readers read by themselves;
//  - --auto: started by the mod in the background, prepares an update and installs it once the game is closed;
//  - --uninstall: called by the "Installed apps" page of Windows;
//  - --quiet: installs without any question. See README.md for every option.
// Compiled by build.py with the C# compiler of Windows (C# 5). Needs nothing that Windows 10 does not have.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

static class Program
{
    public const string Title = "Kingdom Access";
    public const string ExeName = "KingdomAccess-Setup.exe";
    static readonly bool French = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";

    public static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
    public static string Version { get { return Application.ProductVersion; } }
    public static string T(string fr, string en) { return French ? fr : en; }

    /// <summary>Environment variable of the tests, or null. The tests use a fake Steam folder and ignore the real game.</summary>
    public static string Test(string name)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("KA_STEAM"))) return null;
        string v = Environment.GetEnvironmentVariable("KA_" + name);
        return string.IsNullOrEmpty(v) ? null : v;
    }
    public static bool Testing { get { return Test("STEAM") != null; } }

    /// <summary>Value that follows an option, or null.</summary>
    public static string Value(string[] args, string option)
    {
        int i = Array.IndexOf(args, option);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    public static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    public static string Sha256(string file)
    {
        using (var f = File.OpenRead(file))
        using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(f));
    }

    public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }

    public static Process Run(string exe, string arguments)
    {
        return Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }

    /// <summary>The installed copy sits in the folder it changes: a temporary copy does the work.</summary>
    static bool HandOver(string[] args)
    {
        string game = Game.OfInstalledCopy(Me);
        if (game == null) return false;
        Update.CleanTemp();
        string dir = Update.NewTemp(), copy = Path.Combine(dir, ExeName);
        File.Copy(Me, copy, true);
        var rest = args.Where((a, i) => a != "--dir" && (i == 0 || args[i - 1] != "--dir"));
        Run(copy, string.Join(" ", rest) + " --dir \"" + game + "\"");
        return true;
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool quiet = args.Contains("--quiet");
        try
        {
            if (args.Contains("--auto")) return Update.Auto();
            if (HandOver(args)) return 0;
            if (args.Contains("--uninstall")) return Setup.Uninstall(args);
            return quiet ? Setup.Quiet(args) : Setup.Menu(args);
        }
        catch (Exception e)
        {
            if (!quiet && !args.Contains("--auto")) Dialogs.Say(T("Une erreur est survenue : ", "An error occurred: ") + e.Message, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
