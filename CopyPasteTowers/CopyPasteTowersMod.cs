using System;
using System.Globalization;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Api.ModOptions;
using BTD_Mod_Helper.Extensions;
using CopyPasteTowers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.RightMenu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.TowerSelectionMenu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.TowerSelectionMenu.TowerSelectionMenuThemes;
using MelonLoader;
using MobileUI;
using UnityEngine;
using TaskScheduler = BTD_Mod_Helper.Api.TaskScheduler;

[assembly: MelonInfo(typeof(CopyPasteTowersMod), ModHelperData.Name, ModHelperData.Version, ModHelperData.Author)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace CopyPasteTowers;

public class CopyPasteTowersMod : BloonsTD6Mod
{
    /// <summary>
    /// On a PC, pasting always starts the next copy right away. With touch every tap on the map would buy another tower.
    /// </summary>
    public static readonly ModSettingBool KeepPasting = new(false)
    {
        description = "After placing a copy, start placing the next one right away"
    };

    private static string PasteIcon => ModContent.GetTextureGUID<CopyPasteTowersMod>("Paste");

    private static readonly StripItem Strip = new();
    private static ModHelperButton? copyButton;
    private static ModHelperButton? pasteButton;
    private static ModHelperImage? pasteIcon;
    private static ModHelperText? pasteText;
    private static ModHelperText? costText;

    private static IntPtr copyShownFor;
    private static (bool Pasting, bool CanAfford, double Cost) pasteShown;

    public static MelonLogger.Instance MelonLogger => ModContent.GetInstance<CopyPasteTowersMod>().LoggerInstance;

    public override void OnUpdate() => TouchUI.Update(() =>
    {
        CopyPasteTowersUtility.Update();
        UpdateCopyButton();
        if (Time.frameCount % 10 == 0 && ShopMenu.instance != null) UpdatePasteButton();
    });

    /// <summary>
    /// The copy button is part of the selected tower's menu, under the info button
    /// </summary>
    private static void UpdateCopyButton()
    {
        var menu = TowerSelectionMenu.instance;
        if (!menu || menu.selectedTower is not { } tower) return;

        // Right away for another tower, otherwise just now and then to notice an upgrade
        if (tower.Pointer == copyShownFor && Time.frameCount % 10 != 0) return;

        var themes = menu.themeManager;
        var theme = themes == null ? null : themes.currentTheme;
        if (theme == null) return;

        copyShownFor = tower.Pointer;

        if (!CopyPasteTowersUtility.Allowed || !CopyPasteTowersUtility.CanCopy(tower.Def))
        {
            if (copyButton != null) copyButton.SetActive(false);
            return;
        }

        if (copyButton == null)
        {
            copyButton = ModHelperButton.Create(new Info("CopyTower", 150), VanillaSprites.BlueBtnCircleSmall,
                new Action(() => TouchUI.Press(CopySelected)));
            copyButton.AddImage(new Info("Icon", 105), ModContent.GetTextureGUID<CopyPasteTowersMod>("Copy"));
        }

        // Some towers have a different theme, which is a separate object
        if (copyButton.transform.parent != theme.transform)
        {
            copyButton.SetParent(theme.transform);
            copyButton.transform.SetAsLastSibling();
        }

        copyButton.transform.localPosition = UnderInfoButton(theme);
        copyButton.SetActive(true);
    }

    private static Vector3 UnderInfoButton(BaseTSMTheme theme)
    {
        if (theme.infoButton == null) return new Vector3(-375, 120, 0);

        var info = theme.infoButton.transform.Cast<RectTransform>();
        return theme.transform.InverseTransformPoint(info.TransformPoint(info.rect.center)) + new Vector3(0, -150, 0);
    }

    private static void CopySelected()
    {
        if (TowerSelectionMenu.instance.selectedTower is not { } tower) return;

        CopyPasteTowersUtility.Copy(tower.tower);
        UpdatePasteButton();
    }

    /// <summary>
    /// The paste button is level with the shop's upgrades button, and only there when a tower has been copied
    /// </summary>
    private static void UpdatePasteButton()
    {
        if (!CopyPasteTowersUtility.HasClipboard || !CopyPasteTowersUtility.Allowed)
        {
            if (Strip.Panel != null) Strip.Panel.SetActive(false);
            return;
        }

        if (Strip.Panel == null)
        {
            // Lower than the upgrades button, because it's taller and would go off the top of the screen
            var panel = Strip.Create("PasteTower");
            pasteButton = panel.AddButton(new Info("Paste", 0, -46, 270, 270), VanillaSprites.GreenBtn,
                new Action(() => TouchUI.Press(PasteOrCancel)));
            pasteIcon = pasteButton.AddImage(new Info("Icon", 0, 36, 170), PasteIcon);
            pasteText = pasteButton.AddText(new Info("Text", 0, -80, 220, 75), "", 58);
            pasteText.EnableAutoSizing(58);
            costText = panel.AddText(new Info("Cost", 0, -225, 370, 90), "", 75);
            costText.EnableAutoSizing(75);
            pasteShown = default;
        }

        Strip.Panel!.SetActive(true);
        Strip.Place(ShopMenu.instance.upgradesButton);

        var state = (CopyPasteTowersUtility.IsPasting, CopyPasteTowersUtility.CanAfford, CopyPasteTowersUtility.Cost);
        if (state == pasteShown) return;
        pasteShown = state;

        var (pasting, canAfford, cost) = state;
        pasteButton!.Image.SetSprite(pasting ? VanillaSprites.RedBtn : VanillaSprites.GreenBtn);
        pasteIcon!.Image.SetSprite(pasting ? VanillaSprites.CloseIcon : PasteIcon);
        pasteText!.SetText(pasting ? "Cancel" : "Paste");
        costText!.SetText("$" + cost.ToString("N0", CultureInfo.InvariantCulture));
        costText.Text.color = canAfford ? Color.white : Color.red;
    }

    private static void PasteOrCancel()
    {
        if (CopyPasteTowersUtility.IsPasting)
        {
            InGame.instance.InputManager.CancelAllPlacementActions();
            return;
        }

        // Wait for the finger that tapped this button to be fully up, or the game could take it as placing the tower
        TaskScheduler.ScheduleTask(() =>
        {
            if (CopyPasteTowersUtility.Allowed) CopyPasteTowersUtility.Paste();
        }, ScheduleType.WaitForFrames, 5);
    }
}
