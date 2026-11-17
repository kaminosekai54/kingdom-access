// Every window of the installer. They are the standard message box and task dialog of Windows:
// screen readers read their text and buttons by themselves, and everything works with the keyboard.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Dialogs
{
    const int FIRST = 100; // number of the first button: the small numbers belong to Windows
    const int LINKS = 0x10, CANCELLABLE = 0x8, PROGRESS = 0x200, MARQUEE = 0x400, TIMER = 0x800;
    const int CLOSE_BUTTON = 0x20, CANCEL_BUTTON = 0x8;
    const int CREATED = 0, TICK = 4; // notifications
    const int CLICK = 0x400 + 102, SET_POSITION = 0x400 + 106, SET_MARQUEE = 0x400 + 107; // messages

    delegate int Callback(IntPtr window, int notification, IntPtr w, IntPtr l, IntPtr data);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct BUTTON { public int id; public IntPtr text; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
    struct CONFIG
    {
        public int cbSize; public IntPtr hwndParent, hInstance; public int dwFlags, dwCommonButtons;
        public string pszWindowTitle; public IntPtr hMainIcon; public string pszMainInstruction, pszContent;
        public int cButtons; public IntPtr pButtons; public int nDefaultButton;
        public int cRadioButtons; public IntPtr pRadioButtons; public int nDefaultRadioButton;
        public string pszVerificationText, pszExpandedInformation, pszExpandedControlText, pszCollapsedControlText;
        public IntPtr hFooterIcon; public string pszFooter; public Callback pfCallback; public IntPtr lpCallbackData; public int cxWidth;
    }

    [DllImport("comctl32", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void TaskDialogIndirect(ref CONFIG config, out int button, out int radio, out bool check);
    [DllImport("user32")]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

    /// <summary>Tests answer from a file: one line for each question, the number of the choice, a path, or nothing to cancel.</summary>
    static bool Answer(string question, out string answer)
    {
        answer = "";
        string messages = Program.Test("MESSAGES"), file = Program.Test("ANSWERS");
        if (messages == null) return false;
        File.AppendAllText(messages, question + "\n");
        if (file == null || !File.Exists(file)) return true;
        var l = File.ReadAllLines(file);
        answer = l.FirstOrDefault() ?? "";
        File.WriteAllLines(file, l.Skip(1).ToArray());
        return true;
    }

    public static DialogResult Say(string text, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton first = MessageBoxDefaultButton.Button1)
    {
        string messages = Program.Test("MESSAGES"), answer;
        if (messages == null) return MessageBox.Show(text, Program.Title, buttons, icon, first);
        if (buttons == MessageBoxButtons.OK) { File.AppendAllText(messages, text + "\n"); return DialogResult.OK; }
        Answer(text, out answer);
        DialogResult r;
        return answer != "" && Enum.TryParse(answer, out r) ? r : DialogResult.Cancel;
    }

    /// <summary>Shows a question and its choices. Each choice is a title, then an optional explanation after a line break. Returns its rank, or -1.</summary>
    public static int Choose(string question, string text, params string[] choices)
    {
        string r;
        if (Answer(question + "\n" + text + "\n" + string.Join("\n", choices), out r)) return r == "" ? -1 : int.Parse(r);
        int button = Show(question, text, choices, LINKS | CANCELLABLE, CLOSE_BUTTON, null);
        return button >= FIRST ? button - FIRST : -1;
    }

    /// <summary>What a long task uses to talk to its window.</summary>
    public class Progress
    {
        public volatile bool Stop;
        public volatile int Percent; // the bar moves; NVDA beeps along with it
    }

    /// <summary>Runs a long task behind a window with a Cancel button. Returns false if the player stopped it.</summary>
    public static bool Wait(string title, string text, bool measured, Action<Progress> task)
    {
        var progress = new Progress();
        string messages = Program.Test("MESSAGES");
        if (messages != null) { File.AppendAllText(messages, title + "\n"); task(progress); return true; }
        bool done = false, complete = false;
        Exception error = null;
        var work = new Thread(() =>
        {
            try { task(progress); }
            catch (Exception e) { error = e; }
            Thread.MemoryBarrier();
            done = true;
        }) { IsBackground = true };
        work.Start();
        Show(title, text, new string[0], CANCELLABLE | TIMER | (measured ? PROGRESS : MARQUEE), CANCEL_BUTTON, (window, n, w, l, d) =>
        {
            if (n == CREATED && !measured) SendMessage(window, SET_MARQUEE, new IntPtr(1), IntPtr.Zero);
            if (n == TICK && measured) SendMessage(window, SET_POSITION, new IntPtr(progress.Percent), IntPtr.Zero);
            if (n == TICK && Volatile.Read(ref done) && !complete) { complete = true; SendMessage(window, CLICK, new IntPtr(2), IntPtr.Zero); }
            return 0;
        });
        progress.Stop = true;
        work.Join();
        if (complete && error != null) throw error;
        return complete;
    }

    static int Show(string title, string text, string[] choices, int options, int common, Callback callback)
    {
        int size = Marshal.SizeOf(typeof(BUTTON));
        IntPtr buttons = Marshal.AllocHGlobal(size * Math.Max(1, choices.Length));
        var texts = choices.Select(Marshal.StringToHGlobalUni).ToList();
        try
        {
            for (int i = 0; i < choices.Length; i++) Marshal.StructureToPtr(new BUTTON { id = FIRST + i, text = texts[i] }, new IntPtr(buttons.ToInt64() + i * size), false);
            var c = new CONFIG
            {
                dwFlags = options, dwCommonButtons = common, pszWindowTitle = Program.Title, pszMainInstruction = title, pszContent = text,
                cButtons = choices.Length, pButtons = choices.Length > 0 ? buttons : IntPtr.Zero, nDefaultButton = choices.Length > 0 ? FIRST : 0, pfCallback = callback,
            };
            c.cbSize = Marshal.SizeOf(typeof(CONFIG));
            int button, radio;
            bool check;
            TaskDialogIndirect(ref c, out button, out radio, out check);
            GC.KeepAlive(callback);
            return button;
        }
        finally
        {
            foreach (var t in texts) Marshal.FreeHGlobal(t);
            Marshal.FreeHGlobal(buttons);
        }
    }

    /// <summary>Standard window to open a file, limited to programs.</summary>
    public static string PickGame()
    {
        string r;
        if (Answer(Game.Exe + " ?", out r)) return r == "" ? null : r;
        using (var f = new OpenFileDialog { Title = Program.T("Choisir ", "Choose ") + Game.Exe, Filter = "Kingdom Two Crowns|" + Game.Exe, CheckFileExists = true })
            return f.ShowDialog() == DialogResult.OK ? f.FileName : null;
    }
}
