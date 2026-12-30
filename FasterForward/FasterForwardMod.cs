using System;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.RightMenu;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using MelonLoader;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Api.Helpers;
using BTD_Mod_Helper.Api.ModOptions;
using BTD_Mod_Helper.Extensions;
using FasterForward;
using HarmonyLib;
using MobileUI;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Unity.UI_New.Upgrade;
using UnityEngine;

[assembly: MelonInfo(typeof(FasterForwardMod), ModHelperData.Name, ModHelperData.Version, ModHelperData.Author)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace FasterForward;

public class FasterForwardMod : BloonsTD6Mod
{
    public static readonly ModSettingInt Speed1 = new(3)
    {
        displayName = "First Speed",
        min = 1,
        max = 100
    };

    public static readonly ModSettingInt Speed2 = new(5)
    {
        displayName = "Second Speed",
        min = 1,
        max = 100
    };

    public static readonly ModSettingInt Speed3 = new(10)
    {
        displayName = "Third Speed",
        min = 1,
        max = 100
    };

    public static readonly ModSettingInt Speed4 = new(25)
    {
        displayName = "Fourth Speed",
        min = 1,
        max = 100
    };

    private static readonly ModSettingInt[] Speeds = [Speed1, Speed2, Speed3, Speed4];
    private static readonly ModHelperButton[] SpeedButtons = new ModHelperButton[4];
    private static readonly ModHelperText[] SpeedTexts = new ModHelperText[4];
    private static readonly (int Speed, bool Selected)[] SpeedsShown = new (int, bool)[4];
    private static readonly StripItem Strip = new();
    private static ModHelperButton? menuButton;
    private static ModHelperPanel? menu;
    private static ModHelperText? title;

    public override void OnUpdate() => TouchUI.Update(() =>
    {
        // A tap anywhere else closes the menu
        if (menu != null && menu.gameObject.activeSelf && Input.GetMouseButtonDown(0) &&
            !IsTouched(menu) && !IsTouched(menuButton!))
        {
            menu.SetActive(false);
        }

        if (Time.frameCount % 15 != 0 || ShopMenu.instance == null) return;

        if (Strip.Panel == null || menu == null) CreateMenu();
        Strip.Place(ShopMenu.instance.goFFToggle.playBtn);
        if (menu!.gameObject.activeSelf) RefreshMenu();
    });

    private static bool IsTouched(ModHelperComponent component)
    {
        var canvas = component.GetComponentInParent<Canvas>().rootCanvas;
        return RectTransformUtility.RectangleContainsScreenPoint(component.RectTransform, Input.mousePosition,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
    }

    private static void CreateMenu()
    {
        if (Strip.Panel != null) Strip.Panel.DeleteObject();
        if (menu != null) menu.DeleteObject();

        menuButton = Strip.Create("FasterForward").AddButton(new Info("Button", 270), VanillaSprites.BrightBlueBtn,
            new Action(() => TouchUI.Press(ToggleMenu)));
        menuButton.AddImage(new Info("Icon", 210), ModContent.GetTextureGUID<FasterForwardMod>("Icon"));

        var bottomRight = new Vector2(1, 0);
        menu = ModHelperPanel.Create(new Info("FasterForwardMenu", 0, 0, 1600, 460, bottomRight, bottomRight),
            VanillaSprites.MainBGPanelBlue);
        title = menu.AddText(new Info("Title", 0, 130, 1500, 110), "", 80);
        for (var i = 0; i < Speeds.Length; i++)
        {
            var speed = Speeds[i];
            (SpeedButtons[i], SpeedTexts[i]) = AddButton("Speed" + (i + 1), -600 + i * 270, 250, () => SetSpeed(speed));
            SpeedsShown[i] = default;
        }
        AddButton("Custom", 535, 370, SetCustomSpeed).Text.SetText("Custom");
        menu.SetParent(InGame.instance.mapRect);
        menu.SetActive(false);
    }

    private static (ModHelperButton Button, ModHelperText Text) AddButton(string name, float x, float width,
        Action action)
    {
        var button = menu!.AddButton(new Info(name, x, -60, width, 200), VanillaSprites.BlueBtnLong, new Action(() =>
            TouchUI.Press(() =>
            {
                action();
                RefreshMenu();
            })));
        var text = button.AddText(new Info("Text", InfoPreset.FillParent), "", 75);
        text.EnableAutoSizing(75);
        return (button, text);
    }

    private static void ToggleMenu()
    {
        if (menu == null) return;

        menu.RectTransform.anchoredPosition = TouchUI.MenuPosition;
        menu.transform.SetAsLastSibling();
        menu.SetActive(!menu.gameObject.activeSelf);
        RefreshMenu();
    }

    private static void RefreshMenu()
    {
        var current = TimeHelper.OverrideFastForwardTimeScale;
        title?.SetText($"Fast Forward: {current:0.##}x");
        for (var i = 0; i < Speeds.Length; i++)
        {
            // The speeds can be changed in the mod's settings during a match
            var speed = (int) Speeds[i];
            var selected = Mathf.Approximately((float) current, speed);
            if (SpeedsShown[i] == (speed, selected)) continue;
            SpeedsShown[i] = (speed, selected);

            SpeedTexts[i].SetText($"{speed}x");
            SpeedButtons[i].Image.SetSprite(selected ? VanillaSprites.GreenBtnLong : VanillaSprites.BlueBtnLong);
        }
    }

    public static void SetCustomSpeed()
    {
        PopupScreen.instance.ShowSetValuePopup("Custom Fast Forward Speed",
            "Sets the Fast Forward speed to the specified value",
            new Action<int>(s => SetSpeed(Mathf.Clamp(s, 1, 100))), (int) TimeHelper.OverrideFastForwardTimeScale);
    }

    public static void SetSpeed(double speed) => TimeHelper.OverrideFastForwardTimeScale = speed;

    /// <summary>
    /// Make upgrade popup time not take longer at higher game speeds
    /// </summary>
    [HarmonyPatch(typeof(UpgradeDetails), nameof(UpgradeDetails.Update))]
    internal static class UpgradeDetails_Update
    {
        [HarmonyPrefix]
        internal static void Prefix(UpgradeDetails __instance)
        {
            if (__instance.beginShowPopup)
            {
                // 3x to make the default speed like it is while fast forwarded
                __instance.popupTimer += 3 * Time.unscaledDeltaTime - Time.fixedUnscaledDeltaTime;
            }
        }
    }}
