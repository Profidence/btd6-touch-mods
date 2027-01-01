using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.UI;
using HarmonyLib;

namespace UsefulUtilities.Utilities.InGameCharts;

/// <summary>
/// Making a window takes over half a second on a phone, mostly for its settings menu, and Mod Helper makes a new one every
/// time. So these are made while the match loads, and closing one only hides it until it's needed again.
/// </summary>
internal static class ChartWindows
{
    private static readonly FieldInfo SavedWindows = AccessTools.Field(typeof(ModWindow), "SavedWindows");
    private static readonly FieldInfo SaveAfterGame = AccessTools.Field(typeof(ModWindow), "saveSettingsAfterGame");
    private static readonly FieldInfo WindowId = AccessTools.Field(typeof(ModHelperWindow), "id");

    private static readonly List<ModHelperWindow> Closed = [];

    public static bool IsChart(ModHelperWindow window) => window.ModWindow is Meters or Bloons;

    public static bool IsClosed(ModHelperWindow window) => Closed.Any(closed => closed.Pointer == window.Pointer);

    public static void Prepare()
    {
        Closed.RemoveAll(window => window == null);
        foreach (var chart in new ModWindow[] { ModContent.GetInstance<Meters>(), ModContent.GetInstance<Bloons>() })
        {
            // One that was still open at the end of the last match is there already
            if (chart.DontAddToStartMenu || chart.OpenedWindows.Any(window => window != null)) continue;

            try
            {
                Close(chart.Open());
            }
            catch (Exception e)
            {
                // It gets made when it's opened then, as usual
                ModHelper.Warning<UsefulUtilitiesMod>($"{chart.Name} couldn't be prepared: {e}");
                foreach (var window in UnityEngine.Object.FindObjectsOfType<ModHelperWindow>())
                {
                    if (window.ModWindow == chart) window.gameObject.Destroy();
                }
            }
        }
    }

    public static void Open(ModWindow chart)
    {
        Closed.RemoveAll(window => window == null);
        var window = Closed.Find(window => window.ModWindow == chart);
        if (window == null)
        {
            chart.Open();
            return;
        }

        Closed.Remove(window);
        window.dockButton.SetActive(true);
        if (window.IsMinimized) window.ToggleMinimized();
    }

    public static void Close(ModHelperWindow window)
    {
        if (IsClosed(window)) return;

        Closed.Add(window);
        window.dockButton.SetActive(false);
        if (!window.IsMinimized) window.ToggleMinimized();

        // So that it isn't opened by itself in the next match
        if (SavedWindows.GetValue(null) is IDictionary saved && WindowId.GetValue(window)?.ToString() is { } id &&
            saved.Contains(id))
        {
            saved.Remove(id);
            SaveAfterGame.SetValue(null, true);
        }
    }
}

[HarmonyPatch(typeof(ModHelperWindow), nameof(ModHelperWindow.Close))]
internal static class ModHelperWindow_Close
{
    [HarmonyPrefix]
    internal static bool Prefix(ModHelperWindow __instance)
    {
        if (!ChartWindows.IsChart(__instance)) return true;

        ChartWindows.Close(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(ModHelperDock), "Setup")]
internal static class ModHelperDock_Setup
{
    [HarmonyPostfix]
    internal static void Postfix() => ChartWindows.Prepare();
}
