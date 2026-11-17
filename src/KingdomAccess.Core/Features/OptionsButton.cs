using System;
using KingdomAccess.Localization;
using UnityEngine;
using UIButton = UnityEngine.UI.Button;
using UINavigation = UnityEngine.UI.Navigation;
using UISelectable = UnityEngine.UI.Selectable;
using UIText = UnityEngine.UI.Text;

namespace KingdomAccess.Features;

/// <summary>
/// "Kingdom Access" button in the game's own Options screen: it opens the configuration menu, for
/// players who do not know its shortcut. It is a copy of the "Controls" button, placed in the
/// empty cell on its left, and reached with the arrows just before it. If a game update changes
/// the screen, nothing is added and the shortcut keeps working.
/// </summary>
internal static class OptionsButton
{
    private const string ButtonName = "KingdomAccessButton";
    private const string ControlsPath = "Options Panel/Options/Controls/ControlsButton";

    private static float _next;
    private static Menu _menu;
    private static UIButton _button, _controls;
    private static bool _failed;

    internal static IModLog Log;

    public static void Tick(float now)
    {
        if (_failed || now < _next) return;
        _next = now + 0.3f;
        if (_menu == null) _menu = UnityEngine.Object.FindFirstObjectByType<Menu>();
        if (_menu == null) return;
        var panel = _menu.optionsPanel;
        if (panel == null || !panel.gameObject.activeInHierarchy) return;

        if (_button == null && !Create(panel.transform)) { _failed = true; return; }
        // The game may set its own navigation again (options shown or hidden): checked while open.
        if (_controls.navigation.selectOnUp != _button) Link(panel.transform);
    }

    private static bool Create(Transform panel)
    {
        try
        {
            var source = panel.Find(ControlsPath);
            _controls = source != null ? source.GetComponent<UIButton>() : null;
            if (_controls == null) { Log?.Warn("[Options] Controls button not found: no Kingdom Access button."); return false; }

            var row = source.parent;
            var copy = UnityEngine.Object.Instantiate(source.gameObject, row, false);
            copy.name = ButtonName;
            // The copy keeps the game's click action until its event is replaced.
            _button = copy.GetComponent<UIButton>();
            _button.onClick = new UIButton.ButtonClickedEvent();
            _button.onClick.AddListener((Action)ModMenu.OpenFromGame);

            var text = copy.GetComponentInChildren<UIText>(true);
            if (text != null)
            {
                var localized = text.GetComponent<LocalizedText>();
                if (localized != null) UnityEngine.Object.DestroyImmediate(localized);
                text.text = "Kingdom Access";
            }

            // The empty cell on the left only fills the space: the button takes its place.
            var blank = row.Find("Alignment");
            if (blank != null) blank.gameObject.SetActive(false);
            copy.transform.SetSiblingIndex(0);
            Log?.Info("[Options] Kingdom Access button added to the game's Options screen.");
            return true;
        }
        catch (Exception ex)
        {
            Log?.Warn($"[Options] Kingdom Access button not added: {ex.Message}");
            if (_button != null) UnityEngine.Object.Destroy(_button.gameObject);
            _button = null;
            return false;
        }
    }

    /// <summary>Puts the button between the row above and "Controls" for the arrow keys.</summary>
    private static void Link(Transform panel)
    {
        var above = _controls.FindSelectableOnUp();
        var right = _controls.FindSelectableOnRight();
        var below = _controls.FindSelectableOnDown();
        foreach (var other in panel.GetComponentsInChildren<UISelectable>(true))
        {
            if (other == _button || other == _controls || other.FindSelectableOnDown() != _controls) continue;
            Set(other, other.FindSelectableOnUp(), _button, other.FindSelectableOnLeft(), other.FindSelectableOnRight());
        }
        Set(_controls, _button, below, _button, right);
        Set(_button, above, _controls, null, _controls);
    }

    private static void Set(UISelectable s, UISelectable up, UISelectable down, UISelectable left, UISelectable right)
    {
        var nav = new UINavigation
        {
            mode = UINavigation.Mode.Explicit,
            selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right
        };
        s.navigation = nav;
    }
}
