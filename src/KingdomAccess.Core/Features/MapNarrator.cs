using System.Collections.Generic;
using System.Text.RegularExpressions;
using KingdomAccess.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using SpeechOut = KingdomAccess.Speech.Speech;

namespace KingdomAccess.Features;

/// <summary>
/// "Map and timeline" screen: this screen handles its selection itself (outside the
/// standard UI). Follows the highlighted island and reign and announces them with their content.
///
/// Call of Olympus and Pharaoh Lands have their own map (MapTimelineMenuGreece) with two views.
/// World view: each island is a button placed on a map, and the arrows go from one to the next.
/// Island view (Enter on an island): Enter sails there, Left or Escape goes back to the world view.
/// Both are handled here; the generic menu narrator leaves the island buttons to this class.
/// </summary>
internal static class MapNarrator
{
    private static MapTimelineMenu _menu;
    private static MapTimelineMenuGreece _greece;
    private static float _nextLookup;
    private static int _lastLand = -1, _lastReign = -1;
    private static bool _wasOpen;
    private static GameObject _lastLoggedSelection;
    internal static IModLog Log { set => _log = value; }
    private static IModLog _log;

    /// <summary>Development aid: writes each element selected on the Olympus map to the log.</summary>
    private static void LogSelection()
    {
        try
        {
            var go = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (go == null || go == _lastLoggedSelection) return;
            _lastLoggedSelection = go;
            string path = go.name;
            for (var t = go.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            _log?.Info($"[Map] Olympus map selection: {path} (view {_greece._openWorldMapState}, focused land {_greece.focusedLand})");
        }
        catch { }
    }

    public static void Tick(float now)
    {
        // An island button selected before the map was found: look for the map at once.
        bool missing = _menu == null || !_menu.isActiveAndEnabled;
        if (missing && (now >= _nextLookup || IsGreekLandButton(Selected())))
        {
            _nextLookup = now + 1f;
            FindMenu();
        }
        if (_greece == null) GreekMapOpen = false;
        if (_menu == null) return;

        try
        {
            if (_greece != null) TickGreece();
            else TickClassic();
        }
        catch { _menu = null; _greece = null; }
    }

    /// <summary>
    /// Finds the active map. The Olympus map type is only touched once an instance of it exists
    /// (touching a type that is not loaded in the current world can crash the game).
    /// </summary>
    private static void FindMenu()
    {
        _menu = null; _greece = null;
        try
        {
            foreach (var m in Object.FindObjectsByType<MapTimelineMenu>(FindObjectsSortMode.None))
            {
                if (m == null || !m.isActiveAndEnabled) continue;
                _menu = m;
                if (m.GetIl2CppType().Name == "MapTimelineMenuGreece") _greece = m.TryCast<MapTimelineMenuGreece>();
                break;
            }
        }
        catch { }
    }

    // ---------- Classic map ----------

    private static void TickClassic()
    {
        var st = _menu.CurrentState;
        bool open = _menu.isActiveAndEnabled
                    && (st == MapTimelineMenu.State.ShowingMapOnly || st == MapTimelineMenu.State.ShowingWithTimeline);
        if (!open)
        {
            _wasOpen = false;
            _lastLand = _lastReign = -1;
            return;
        }

        int land = _menu.focusedLand, reign = _menu.focusedReign;
        if (!_wasOpen)
        {
            _wasOpen = true;
            SpeechOut.Say(Loc.T("map.open"), false);
        }
        if (land != _lastLand)
        {
            _lastLand = land;
            SpeechOut.Say(DescribeLand(land), true);
        }
        if (reign != _lastReign)
        {
            bool first = _lastReign < 0;
            _lastReign = reign;
            if (!first) SpeechOut.Say(DescribeReign(reign), true);
        }
    }

    // ---------- Olympus and Pharaoh Lands map ----------

    private const float Settle = 0.12f;
    private static string _greekView, _spokenView, _pendingKey, _spokenKey;
    private static float _pendingSince;
    private static System.IntPtr _checkedButton;
    private static bool _checkedIsLand;

    /// <summary>True while this map is open (on-screen text reading pauses meanwhile).</summary>
    public static bool GreekMapOpen { get; private set; }

    /// <summary>True while the classic map or the Olympus map is open.</summary>
    public static bool AnyMapOpen => GreekMapOpen || _wasOpen;

    private static GameObject Selected()
    {
        try { var es = EventSystem.current; return es != null ? es.currentSelectedGameObject : null; }
        catch { return null; }
    }

    /// <summary>
    /// The game only updates focusedLand when an island is opened with Enter: in the world view the
    /// current island is the selected button. Going back with Left can also move the selection, so
    /// a view and its island are announced together once they stay the same for a moment.
    /// </summary>
    private static void TickGreece()
    {
        float now = Time.unscaledTime;
        if (!_greece.isActiveAndEnabled)
        {
            GreekMapOpen = false;
            _wasOpen = false;
            _greekView = _spokenView = _pendingKey = _spokenKey = null;
            return;
        }
        GreekMapOpen = true;
        LogSelection();

        _greekView = _greece._openWorldMapState.ToString();
        bool world = _greekView == "ShowingWorld";
        int index = world ? IndexOfButton(Selected()) : _greece.focusedLand;
        // Another control has the focus (read by the menu narrator): forget the island, so that it
        // is read again when the selection comes back to it.
        if (index < 0) { _pendingKey = _spokenKey = null; return; }

        string key = $"{_greekView} {index}";
        if (key != _pendingKey) { _pendingKey = key; _pendingSince = now; return; }
        if (key == _spokenKey || now - _pendingSince < Settle) return;
        _spokenKey = key;

        bool newView = _greekView != _spokenView;
        _spokenView = _greekView;
        string text;
        if (!world) text = Loc.T("map.greece.island", DescribeGreekLand(index, _menu.lands), Loc.T(CanSail() ? "map.sail" : "map.no_sail"));
        else
        {
            text = DescribeGreekLand(index, _greece._mainMap._lands);
            string around = Neighbours(index);
            if (around != null) text += ". " + around;
            if (newView) text = WorldIntro() + " " + text;
        }
        _log?.Info($"[Map] {key} -> {text}");
        SpeechOut.Say(text, true);
    }

    /// <summary>True for the island buttons of this map (announced by this class).</summary>
    public static bool IsGreekLandButton(GameObject go)
    {
        if (go == null) return false;
        if (go.Pointer == _checkedButton) return _checkedIsLand;
        _checkedButton = go.Pointer;
        _checkedIsLand = LandObject(go) != null;
        return _checkedIsLand;
    }

    /// <summary>
    /// Object carrying the island component (UIMainMapLand): the parent of the button. Recognised
    /// by type name, because the type may not be loaded in the other worlds.
    /// </summary>
    private static GameObject LandObject(GameObject go)
    {
        try
        {
            var t = go.transform;
            for (int i = 0; i < 2 && t != null; i++, t = t.parent)
                foreach (var c in t.GetComponents<Component>())
                    if (c != null && c.GetIl2CppType().Name == "UIMainMapLand") return t.gameObject;
        }
        catch { }
        return null;
    }

    /// <summary>Island index of a button of the world view, or -1. The game uses the same order.</summary>
    private static int IndexOfButton(GameObject go)
    {
        if (!IsGreekLandButton(go)) return -1;
        var land = LandObject(go);
        var lands = _greece._mainMap._mainMapLands;
        for (int i = 0; land != null && i < lands.Length; i++)
            if (lands[i] != null && lands[i].gameObject.Pointer == land.Pointer) return i;
        return -1;
    }

    private static UIMainMapLand GreekLand(int index)
    {
        var lands = _greece._mainMap._mainMapLands;
        return index >= 0 && index < lands.Length ? lands[index] : null;
    }

    /// <summary>"World map, Call of Olympus. 3 islands open out of 10..."</summary>
    private static string WorldIntro()
    {
        int open = 0, total = 0;
        foreach (var land in _greece._mainMap._mainMapLands)
        {
            if (land == null) continue;
            total++;
            if (land.IsUnlocked) open++;
        }
        int biome = 5;
        try { biome = BiomeHolder.Inst.BiomeIndex; } catch { }
        return Loc.T("map.greece.world", Loc.TryT("biome." + biome) ?? "", open, total, AccessMod.KeyName("ReadScreen"));
    }

    /// <summary>
    /// False when the map is only being consulted, or when the ship is already at this island:
    /// the game then turns its confirm button off (disabled for Olympus, hidden for Pharaoh Lands).
    /// </summary>
    private static bool CanSail()
    {
        try { var b = _greece.confirmButton; return b != null && b.gameObject.activeInHierarchy && b.IsInteractable(); }
        catch { return false; }
    }

    /// <summary>Where each arrow leads from an island: "left: Temple of Artemis, up: Mount Olympus".</summary>
    private static string Neighbours(int index)
    {
        try
        {
            var button = GreekLand(index)?._button;
            if (button == null) return null;
            var parts = new List<string>();
            void Add(string key, UnityEngine.UI.Selectable to)
            {
                int i = to != null && to.gameObject.activeInHierarchy ? IndexOfButton(to.gameObject) : -1;
                if (i >= 0 && i != index) parts.Add(Loc.T(key, GreekName(i)));
            }
            Add("map.nav.left", button.FindSelectableOnLeft());
            Add("map.nav.right", button.FindSelectableOnRight());
            Add("map.nav.up", button.FindSelectableOnUp());
            Add("map.nav.down", button.FindSelectableOnDown());
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }
        catch { return null; }
    }

    /// <summary>Every island of the map in a browsable list, with its state.</summary>
    public static bool ShowGreekList()
    {
        if (!GreekMapOpen || _greece == null) return false;
        try
        {
            var entries = new List<NavEntry>();
            for (int i = 0; i < _greece._mainMap._mainMapLands.Length; i++)
                entries.Add(new NavEntry { Text = DescribeGreekLand(i, _greece._mainMap._lands), Name = GreekName(i) });
            ListNav.ShowStatic(entries, Loc.T("map.list", entries.Count, AccessMod.KeyName("PreviousItem"), AccessMod.KeyName("NextItem")));
            return true;
        }
        catch { return false; }
    }

    private static string GreekName(int index) => GreekIslandName(GreekLand(index)?.gameObject.name);

    /// <summary>Name, lock and content of an island.</summary>
    private static string DescribeGreekLand(int index, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UILand> lands) =>
        DescribeGreekLand(index, lands != null && index < lands.Length ? lands[index] : null);

    private static string DescribeGreekLand(int index, Il2CppSystem.Collections.Generic.List<UILand> lands) =>
        DescribeGreekLand(index, lands != null && index < lands.Count ? lands[index] : null);

    private static string DescribeGreekLand(int index, UILand content)
    {
        var parts = new List<string> { GreekName(index) };
        try
        {
            var land = GreekLand(index);
            if (land != null && !land.IsUnlocked)
            {
                parts.Add(Loc.T("map.locked"));
                foreach (var quest in new[] { land._lockedByQuest.ToString(), land._lockedByAdditionalQuest.ToString() })
                    if (quest != "None") parts.Add(Loc.T("map.locked_by", Loc.TryT("quest." + quest.ToLowerInvariant()) ?? quest));
            }
        }
        catch { }
        string extra = DescribeLandContent(content);
        if (!string.IsNullOrEmpty(extra)) parts.Add(extra);
        return string.Join(", ", parts);
    }

    /// <summary>"Main_Map_God_Athena_Greece" -> translated island name (greekland.godathena).</summary>
    private static string GreekIslandName(string objectName)
    {
        string key = Regex.Replace(objectName ?? "", "^Main_Map_(Island_[A-Z]_|Land_)?|_(Greece|Egypt)$", "", RegexOptions.IgnoreCase);
        key = Regex.Replace(key, "[^A-Za-z0-9]", "").ToLowerInvariant();
        return Loc.TryT("greekland." + key) ?? Loc.T("map.island");
    }

    // ---------- Shared descriptions ----------

    private static string DescribeLand(int index)
    {
        var parts = new List<string>();
        int count = 0;
        try { count = _menu.lands.Count; } catch { }
        parts.Add(Loc.T("map.island.of", index + 1, count));
        string content = DescribeLandContent(index >= 0 && index < count ? _menu.lands[index] : null);
        parts.Add(string.IsNullOrEmpty(content) ? Loc.T("map.no_icons") : content);
        return string.Join(", ", parts);
    }

    /// <summary>Ship and map icons of a land (statues, mounts, hermits, gems, portals...).</summary>
    private static string DescribeLandContent(UILand land)
    {
        var parts = new List<string>();
        try
        {
            if (land == null) return "";
            if (land._ship != null && land._ship.activeInHierarchy) parts.Add(Loc.T("map.ship_here"));
            foreach (var icon in land.GetComponentsInChildren<UIMapIcon>(false))
            {
                if (icon == null || icon.icon == null || !icon.icon.enabled) continue;
                string name = Loc.TryT("mapicon." + icon.iconType.ToString().ToLowerInvariant()) ?? icon.iconType.ToString();
                string txt = icon.text != null && icon.text.gameObject.activeInHierarchy ? icon.text.text?.Trim() : null;
                parts.Add(string.IsNullOrEmpty(txt) ? name : $"{name} {txt}");
            }
        }
        catch { }
        return string.Join(", ", parts);
    }

    private static string DescribeReign(int index)
    {
        var parts = new List<string>();
        int count = 0;
        try { count = _menu.reigns.Count; } catch { }
        parts.Add(Loc.T("map.reign.of", index + 1, count));
        try
        {
            if (index >= 0 && index < count)
            {
                var r = _menu.reigns[index];
                if (r.dayCountText != null) parts.Add(Loc.T("map.reign.days", r.dayCountText.text?.Trim()));
                if (r.curRuler != null && r.curRuler.activeInHierarchy) parts.Add(Loc.T("map.reign.current"));
            }
        }
        catch { }
        return string.Join(", ", parts);
    }
}
