using System;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.RightMenu;
using MobileUI;
using UnityEngine;

namespace UsefulUtilities.Utilities.InGameCharts;

/// <summary>
/// A finger sized button that opens Mod Helper's start menu, instead of the small one in the corner
/// </summary>
internal static class ChartsButton
{
    public const float MenuScale = 1.7f;
    private const float DockScale = 2.2f;

    private static readonly StripItem Strip = new();
    private static ModHelperButton? button;

    public static void Update() => TouchUI.Update(() =>
    {
        if (Time.frameCount % 15 != 0 || ShopMenu.instance == null) return;

        var dock = ModHelperDock.Instance;
        if (dock == null || dock.startMenu == null || dock.startButton == null) return;

        if (Strip.Panel == null || button == null) CreateButton();
        Strip.Place(ShopMenu.instance.goFFToggle.playBtn);

        // The dock is made again for every match, and puts itself back when the screen changes
        dock.startMenu.parentComponent = button;
        if (dock.startButton.gameObject.activeSelf) dock.startButton.SetActive(false);
        if (!Mathf.Approximately(dock.transform.localScale.x, DockScale))
        {
            dock.transform.localScale = DockScale * Vector3.one;
        }
    });

    /// <summary>
    /// Above the speed button, which is level with the play button
    /// </summary>
    private static void CreateButton()
    {
        button = Strip.Create("Charts").AddButton(new Info("Button", 0, 285, 270, 270), VanillaSprites.BrightBlueBtn,
            new Action(() => TouchUI.Press(ToggleMenu)));
        button.AddImage(new Info("Icon", 0, 30, 190, 160), ModContent.GetTextureGUID<UsefulUtilitiesMod>("Charts"));
        button.AddText(new Info("Text", 0, -80, 220, 75), "Charts", 58).EnableAutoSizing(58);
        TouchUI.StopUpdates(Strip.Panel!);
    }

    private static void ToggleMenu()
    {
        var menu = ModHelperDock.Instance.startMenu;
        if (menu.IsShowing)
        {
            menu.Hide();
            return;
        }

        var rect = menu.RectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = TouchUI.MenuPosition;
        rect.localScale = MenuScale * Vector3.one;

        menu.Show();
        menu.transform.SetAsLastSibling();
    }
}
