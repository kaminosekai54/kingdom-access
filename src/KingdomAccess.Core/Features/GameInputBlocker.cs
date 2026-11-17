using System;

namespace KingdomAccess.Features;

/// <summary>
/// While a gamepad layer button (LB or RB by default) is held, the game's own input maps are
/// disabled through Rewired, so that the D-pad and face buttons only trigger mod shortcuts
/// (no coin dropped, no movement, no ability by mistake). Everything is restored on release.
/// </summary>
internal static class GameInputBlocker
{
    private static bool _blocked;

    /// <summary>Set while a mod menu is open: the game gets no input at all.</summary>
    public static bool ForceBlock;
    private static IModLog _log;

    public static void Initialize(IModLog log) => _log = log;

    public static void Tick(AccessSettings s)
    {
        bool want = ForceBlock || (s.Enabled && s.GamepadEnabled && s.GamepadBlockGame && Gamepad.Connected && LayerHeld(s));
        if (want == _blocked) return;
        if (SetGameInput(!want)) _blocked = want;
    }

    private static bool LayerHeld(AccessSettings s)
    {
        foreach (var b in s.GamepadLayerButtons)
            if (Gamepad.IsDown(b)) return true;
        return false;
    }

    /// <summary>Enables or disables every input map of the game's players 1 and 2.</summary>
    private static bool SetGameInput(bool enabled)
    {
        try
        {
            if (!Rewired.ReInput.isReady) return false;
            for (int id = 0; id < 2; id++)
            {
                var player = Rewired.ReInput.players.GetPlayer(id);
                player?.controllers.maps.SetAllMapsEnabled(enabled);
            }
            return true;
        }
        catch (Exception ex)
        {
            _log?.Warn($"[Gamepad] Could not {(enabled ? "restore" : "block")} the game input: {ex.Message}");
            return true; // do not retry every frame
        }
    }

    // ---------- Right stick ----------

    private static bool _stickTaken, _stickLogged, _stickFailed;
    private static float _nextStick;

    /// <summary>
    /// The game reads the right stick as a copy of the left one (and its click as a debug button).
    /// While the mod has shortcuts on it, those entries of the game's maps are switched off, and
    /// back on otherwise. Checked regularly: the game loads its maps again when a pad is plugged in.
    /// </summary>
    public static void TickStick(bool take, float now)
    {
        if (_stickFailed || now < _nextStick || (!take && !_stickTaken)) return;
        _nextStick = now + 1f;
        try
        {
            if (!Rewired.ReInput.isReady) return;
            int changed = 0;
            for (int id = 0; id < 2; id++)
            {
                var maps = Rewired.ReInput.players.GetPlayer(id)?.controllers.maps;
                if (maps == null) continue;
                foreach (string action in StickActions)
                {
                    var list = new Il2CppSystem.Collections.Generic.List<Rewired.ActionElementMap>();
                    maps.GetElementMapsWithAction(Rewired.ControllerType.Joystick, action, false, list);
                    for (int i = 0; i < list.Count; i++)
                    {
                        var m = list[i];
                        string element = m.elementIdentifierName ?? "";
                        if (element != "R3" && element.IndexOf("Right Stick", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (m.enabled != take) continue;
                        m.enabled = !take;
                        changed++;
                    }
                }
            }
            _stickTaken = take;
            if (changed > 0 && !_stickLogged)
            {
                _stickLogged = true;
                _log?.Info($"[Gamepad] right stick taken from the game ({changed} entries).");
            }
        }
        catch (Exception ex)
        {
            _stickFailed = true;
            _log?.Warn($"[Gamepad] The game keeps its right stick: {ex.Message}");
        }
    }

    private static readonly string[] StickActions = { "Horizontal", "Vertical", "Debug" };

    /// <summary>Restores the game input (e.g. when the island changes).</summary>
    public static void Release()
    {
        if (_blocked) { SetGameInput(true); _blocked = false; }
    }
}
