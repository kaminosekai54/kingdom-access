// Replaces files of the game folder in one go: everything is prepared in a folder beside them, then moved.
// If something fails, every move is undone and the previous version comes back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

class Swap
{
    readonly string game, root, old;
    public readonly string Staged; // the new files wait there, under their path in the game folder
    readonly List<string[]> moves = new List<string[]>();

    public Swap(string game)
    {
        this.game = game;
        root = Path.Combine(game, "KingdomAccess-temp");
        old = Path.Combine(root, "old");
        Staged = Path.Combine(root, "new");
        Delete(root);
        Directory.CreateDirectory(Staged);
        Directory.CreateDirectory(old);
    }

    static bool Exists(string p) { return File.Exists(p) || Directory.Exists(p); }

    void Move(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        // A program that is closing, or an antivirus, can hold a file for a moment.
        for (int i = 0; ; i++)
        {
            try { Directory.Move(from, to); break; }
            catch (UnauthorizedAccessException) { if (i == 30) throw; }
            catch (IOException) { if (i == 30) throw; }
            Thread.Sleep(100);
        }
        moves.Add(new[] { from, to });
    }

    /// <summary>Takes a file or a folder out of the game folder.</summary>
    public void Remove(string rel)
    {
        string p = Path.Combine(game, rel);
        if (Exists(p)) Move(p, Path.Combine(old, rel));
    }

    /// <summary>Puts a prepared file or folder in place of the current one.</summary>
    public void Put(string rel)
    {
        Remove(rel);
        Move(Path.Combine(Staged, rel), Path.Combine(game, rel));
    }

    /// <summary>Where the replaced files are until Finish.</summary>
    public string Old(string rel) { return Path.Combine(old, rel); }

    public void Undo()
    {
        moves.Reverse();
        foreach (var m in moves.ToArray()) Move(m[1], m[0]);
        moves.Clear();
        Finish();
    }

    public void Finish()
    {
        try { Delete(root); }
        catch (IOException) { } // what is left is deleted by the next installation
        catch (UnauthorizedAccessException) { }
    }

    static void Delete(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
}
