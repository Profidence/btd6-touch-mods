using System;
using System.Diagnostics;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Bridge;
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

    public static readonly ModSettingBool StaySmooth = new(true)
    {
        description = "Slows fast forward down by itself while your device can't keep up with it, instead of lagging. " +
                      "Turn it off to always use the full speed.",
        button = true
    };

    // How much of a frame can be spent on playing the match itself. At 60 FPS a whole frame is about 17.
    private const double MaxMilliseconds = 14;
    // The game's normal fast forward
    private const double SlowestSpeed = 3;

    private static double chosenSpeed = TimeHelper.OverrideFastForwardTimeScale;
    private static double averageMilliseconds;
    private static long simulatedTicks;
    private static string? titleShown;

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
        KeepSmooth();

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

    /// <summary>
    /// At 25x the game has to play 25 frames for every one that it shows. If that takes too long, the next ones have even
    /// more to catch up on. So this lowers the speed until it fits, and raises it again when there's time left.
    /// </summary>
    private static void KeepSmooth()
    {
        var milliseconds = simulatedTicks * 1000.0 / Stopwatch.Frequency;
        simulatedTicks = 0;

        if (!StaySmooth || chosenSpeed <= SlowestSpeed)
        {
            TimeHelper.OverrideFastForwardTimeScale = chosenSpeed;
            return;
        }

        if (!TimeManager.FastForwardActive || TimeManager.inBetweenRounds || TimeManager.gamePaused ||
            milliseconds <= 0) return;

        averageMilliseconds += (milliseconds - averageMilliseconds) * 0.25;
        if (averageMilliseconds is > MaxMilliseconds * 0.8 and <= MaxMilliseconds) return;

        // Goes down quickly and up more slowly
        var change = Math.Clamp(MaxMilliseconds / averageMilliseconds, 0.85, 1.04);
        TimeHelper.OverrideFastForwardTimeScale =
            Math.Clamp(TimeHelper.OverrideFastForwardTimeScale * change, SlowestSpeed, chosenSpeed);
    }

    private static void CreateMenu()
    {
        if (Strip.Panel != null) Strip.Panel.DeleteObject();
        if (menu != null) menu.DeleteObject();

        menuButton = Strip.Create("FasterForward").AddButton(new Info("Button", 270), VanillaSprites.BrightBlueBtn,
            new Action(() => TouchUI.Press(ToggleMenu)));
        menuButton.AddImage(new Info("Icon", 210), ModContent.GetTextureGUID<FasterForwardMod>("Icon"));
        TouchUI.StopUpdates(Strip.Panel!);

        var bottomRight = new Vector2(1, 0);
        menu = ModHelperPanel.Create(new Info("FasterForwardMenu", 0, 0, 1600, 460, bottomRight, bottomRight),
            VanillaSprites.MainBGPanelBlue);
        title = menu.AddText(new Info("Title", 0, 130, 1500, 110), "", 80);
        titleShown = null;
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
        var current = chosenSpeed;
        var actual = TimeHelper.OverrideFastForwardTimeScale;
        var text = $"Fast Forward: {current:0.##}x" + (actual < current * 0.9 ? $" (now {actual:0}x)" : "");
        if (text != titleShown) title?.SetText(titleShown = text);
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
            new Action<int>(s => SetSpeed(Mathf.Clamp(s, 1, 100))), (int) chosenSpeed);
    }

    public static void SetSpeed(double speed) => TimeHelper.OverrideFastForwardTimeScale = chosenSpeed = speed;

    /// <summary>
    /// Measures how long the game takes to play the match in a frame
    /// </summary>
    [HarmonyPatch(typeof(UnityToSimulation), nameof(UnityToSimulation.Simulate))]
    internal static class UnityToSimulation_Simulate
    {
        private static long started;

        [HarmonyPrefix]
        internal static void Prefix() => started = Stopwatch.GetTimestamp();

        [HarmonyPostfix]
        internal static void Postfix() => simulatedTicks += Stopwatch.GetTimestamp() - started;
    }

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
