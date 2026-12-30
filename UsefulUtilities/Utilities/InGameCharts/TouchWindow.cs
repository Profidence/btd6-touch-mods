using System.Reflection;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using HarmonyLib;
using Il2CppAssets.Scripts.Unity;
using Il2CppTMPro;
using UnityEngine;

namespace UsefulUtilities.Utilities.InGameCharts;

/// <summary>
/// Makes a chart window usable with a finger
/// </summary>
internal static class TouchWindow
{
    public const int TopBarHeight = 100;

    private const string HandleName = "Resize";
    private const float DropdownScale = 1.5f;

    private static readonly MethodInfo HandleTopBarOverlap =
        AccessTools.Method(typeof(ModHelperWindow), "HandleTopBarOverlap");

    private static ModHelperWindow? resizing;
    private static Vector2 startTouch;
    private static Vector2 startSize;

    public static void Setup(ModHelperWindow window)
    {
        window.rightClickMenu.transform.localScale = ChartsButton.MenuScale * Vector3.one;

        // The normal way to resize is dragging an edge, which is only 5 pixels wide on a phone
        var handle = window.topRightGroup.AddButton(new Info(HandleName, window.topBarHeight),
            VanillaSprites.SmallSquareWhiteGradient, null);
        handle.Button.UseBackgroundTint();
        handle.AddImage(new Info("Image", InfoPreset.FillParent), VanillaSprites.NextArrowSmall)
            .transform.localRotation = Quaternion.Euler(0, 0, 45);
    }

    /// <summary>
    /// Call every frame for an open window. Dragging the handle moves the window's top right corner.
    /// </summary>
    public static void Update(ModHelperWindow window)
    {
        if (Input.GetMouseButtonDown(0) && window.IsFocused && !window.locked &&
            window.topRightGroup.GetDescendent<ModHelperButton>(HandleName) is { } handle &&
            handle.RectTransform.ContainsScreenPoint(Input.mousePosition))
        {
            resizing = window;
            startTouch = Touch(window);
            startSize = window.RectTransform.sizeDelta;
        }

        if (resizing != window) return;

        if (Input.GetMouseButton(0))
        {
            window.RectTransform.sizeDelta = Vector2.Max(startSize + Touch(window) - startTouch,
                new Vector2(window.minWidth, window.minHeight));
        }
        else
        {
            resizing = null;
        }
        HandleTopBarOverlap.Invoke(window, null);
    }

    private static Vector2 Touch(ModHelperWindow window) =>
        window.transform.parent.Cast<RectTransform>().MousePositionLocal(true);

    /// <summary>
    /// Bigger rows, and a label that shrinks to fit instead of a box that grows with it
    /// </summary>
    public static void SetupDropdown(ModHelperPopdown dropdown)
    {
        dropdown.menu.transform.localScale = DropdownScale * Vector3.one;

        var label = dropdown.dropdown.captionText;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMax = 50;
        label.fontSizeMin = 20;
        label.margin = label.margin with { z = 1.2f * TopBarHeight }; // the arrow
    }

    /// <summary>
    /// Gives windows saved at the PC version's default size enough room for the bigger controls
    /// </summary>
    public static void GrowFrom(ModHelperWindow window, float oldDefaultWidth, float newDefaultWidth)
    {
        var size = window.RectTransform.sizeDelta;
        if (Mathf.Approximately(size.x, oldDefaultWidth))
        {
            window.RectTransform.sizeDelta = size with { x = newDefaultWidth };
        }
    }

    /// <summary>
    /// A locked window ignores touches, and is normally unlocked with a right click. Opening it again unlocks it instead.
    /// </summary>
    public static void Unlock(ModHelperWindow window)
    {
        if (window.locked) window.ToggleLocked();
    }
}

/// <summary>
/// Replace the message about right clicking
/// </summary>
[HarmonyPatch(typeof(ModHelperWindow), nameof(ModHelperWindow.ToggleLocked))]
internal static class ModHelperWindow_ToggleLocked
{
    [HarmonyPrefix]
    internal static void Prefix(ModHelperWindow __instance, ref bool ___nonRightClickOpened)
    {
        if (__instance.locked || !___nonRightClickOpened || __instance.ModWindow is not (Meters or Bloons)) return;

        ___nonRightClickOpened = false;
        Game.instance.ShowMessage("To unlock it, tap its button on the left twice");
    }
}
