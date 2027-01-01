using System;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.TowerSelectionMenu;
using MelonLoader;
using UnityEngine;

namespace MobileUI;

internal static class TouchUI
{
    private const float TowerMenuWidth = 1080;
    private const float Margin = 20;
    private const int MaxFailures = 10;

    private static int failures;
    private static float retryAt;

    /// <summary>
    /// Runs a mod's update during a match. After an error it waits a bit longer each time before trying again, because
    /// parts of the game can still be loading. If it keeps failing it's stopped until the next match, instead of
    /// filling the log every frame.
    /// </summary>
    public static void Update(Action update)
    {
        if (InGame.instance == null || InGame.Bridge == null)
        {
            failures = 0;
            retryAt = 0;
            return;
        }
        if (failures >= MaxFailures || Time.unscaledTime < retryAt) return;

        try
        {
            update();
        }
        catch (Exception e)
        {
            failures++;
            retryAt = Time.unscaledTime + failures;
            MelonLogger.Warning($"Update failed ({failures}/{MaxFailures}): {e}");
        }
    }

    /// <summary>
    /// Runs a button's action. An error is logged instead of being thrown into the game's input code.
    /// </summary>
    public static void Press(Action action)
    {
        try
        {
            MenuManager.instance.buttonClick3Sound.Play("ClickSounds");
            action();
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"A button failed: {e}");
        }
    }

    /// <summary>
    /// Sets a text as it is. Otherwise the game replaces words that it has its own translation for, such as "Details",
    /// which becomes "Details:".
    /// </summary>
    public static ModHelperText SetExactText(this ModHelperText text, string value)
    {
        text.Text.AutoLocalize = false;
        text.Text.localizeKey = "";
        text.Text.SetText(value);
        return text;
    }

    /// <summary>
    /// Mod Helper calls every one of its components every frame, for things that only some of them need. This turns that
    /// off for an object and everything in it. They still work and look the same.
    /// </summary>
    public static void StopUpdates(Component part)
    {
        foreach (var component in part.GetComponentsInChildren<ModHelperComponent>(true)) component.enabled = false;
    }

    /// <summary>
    /// Whether the finger (or the mouse) is on something
    /// </summary>
    public static bool IsTouched(ModHelperComponent component)
    {
        var canvas = component.GetComponentInParent<Canvas>().rootCanvas;
        return RectTransformUtility.RectangleContainsScreenPoint(component.RectTransform, Input.mousePosition,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
    }

    /// <summary>
    /// The same as <see cref="MenuPosition"/>, but for a menu that's anchored to the top right corner
    /// </summary>
    public static Vector2 TopMenuPosition => new(MenuPosition.x, -Margin);

    /// <summary>
    /// Where to put a menu that's anchored to the map's bottom right corner. If a tower's own menu is open there, that
    /// would cover it, so it goes beside it.
    /// </summary>
    public static Vector2 MenuPosition
    {
        get
        {
            var tower = TowerSelectionMenu.instance;
            var covered = tower && tower.selectedTower != null && !tower.openedOnLeft;
            return new Vector2(covered ? -TowerMenuWidth - Margin : -Margin, Margin);
        }
    }
}

/// <summary>
/// Something in the empty strip right of the shop, level with one of the shop's own buttons
/// </summary>
internal sealed class StripItem
{
    private const float MinimumStrip = 300;

    public ModHelperPanel? Panel { get; private set; }

    public ModHelperPanel Create(string name)
    {
        var game = InGame.instance;
        var map = game.mapRect;
        Transform? parent = game.GetComponentFromChildrenByName<RectTransform>("BlackBarR");
        if (parent == null) parent = game.GetComponentFromChildrenByName<RectTransform>("BlackBarL")?.parent;
        if (parent == null) parent = map;

        Panel = ModHelperPanel.Create(new Info(name, 10));
        Panel.SetParent(parent);
        Panel.transform.SetAsLastSibling();

        // The strips could be mirrored or scaled copies of each other
        var from = parent.lossyScale;
        var to = map.lossyScale;
        Panel.transform.localScale = new Vector3(to.x / from.x, to.y / from.y, 1);
        Panel.transform.rotation = map.rotation;
        return Panel;
    }

    public void Place(Component level)
    {
        if (Panel == null) return;

        var map = InGame.instance.mapRect;
        var area = map.rect;
        var screen = map.GetComponentInParent<Canvas>().rootCanvas.transform.Cast<RectTransform>();
        var bounds = screen.rect;
        var screenLeft = map.InverseTransformPoint(screen.TransformPoint(new Vector3(bounds.xMin, 0, 0))).x;
        var screenRight = map.InverseTransformPoint(screen.TransformPoint(new Vector3(bounds.xMax, 0, 0))).x;

        // The strips on both sides are equally wide. Screens without them get the map's right edge instead.
        var strip = area.xMin - screenLeft;
        var x = strip >= MinimumStrip ? screenRight - strip / 2 : area.xMax - 200;

        var button = level.transform.Cast<RectTransform>();
        var y = map.InverseTransformPoint(button.TransformPoint(button.rect.center)).y;

        // It's nearly always there already, and moving it can make the game redraw all of its menus
        var current = map.InverseTransformPoint(Panel.transform.position);
        if (Mathf.Abs(current.x - x) < 0.5f && Mathf.Abs(current.y - y) < 0.5f) return;

        Panel.transform.position = map.TransformPoint(new Vector3(x, y, 0));
    }
}
