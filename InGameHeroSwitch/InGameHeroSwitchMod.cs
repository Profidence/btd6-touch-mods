using System;
using System.Collections.Generic;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Api.ModOptions;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.RightMenu;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppNinjaKiwi.Common.ResourceUtils;
using InGameHeroSwitch;
using MelonLoader;
using MobileUI;
using UnityEngine;

[assembly: MelonInfo(typeof(InGameHeroSwitchMod), ModHelperData.Name, ModHelperData.Version, ModHelperData.Author)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace InGameHeroSwitch;

public class InGameHeroSwitchMod : BloonsTD6Mod
{
    public static readonly ModSettingBool SwitchIfPlaced = new(false)
    {
        description = "Whether you can still change to a different hero if one is already placed down.",
        button = true
    };

    private const int MaxRows = 4;
    private const int MinColumns = 6;
    private const float Cell = 285;
    private const float TitleHeight = 130;
    private const float Border = 40;

    private static readonly Color Faded = new(1, 1, 1, 0.5f);

    private static readonly StripItem Strip = new();
    private static readonly List<(string Hero, ModHelperButton Button)> HeroButtons = [];
    private static ModHelperButton? menuButton;
    private static ModHelperImage? icon;
    private static ModHelperText? label;
    private static ModHelperPanel? menu;

    private static bool? shown;

    public override void OnUpdate() => TouchUI.Update(() =>
    {
        // A tap anywhere else closes the menu
        if (IsMenuOpen && Input.GetMouseButtonDown(0) && !TouchUI.IsTouched(menu!) && !TouchUI.IsTouched(menuButton!))
        {
            menu!.SetActive(false);
        }

        if (Time.frameCount % 10 == 0 && ShopMenu.instance != null) UpdateButton();
    });

    private static bool IsMenuOpen => menu != null && menuButton != null && menu.gameObject.activeSelf;

    private static void UpdateButton()
    {
        if (!InGameHeroSwitchUtility.Allowed)
        {
            if (Strip.Panel != null) Strip.Panel.SetActive(false);
            if (menu != null) menu.SetActive(false);
            return;
        }

        if (Strip.Panel == null)
        {
            // Lower than the upgrades button, because it's taller and would go off the top of the screen
            menuButton = Strip.Create("ChangeHero").AddButton(new Info("Button", 0, -46, 270, 270),
                VanillaSprites.BrightBlueBtn, new Action(OnButton));
            icon = menuButton.AddImage(new Info("Icon", 0, 26, 200), VanillaSprites.AllHeroesIcon);
            label = menuButton.AddText(new Info("Text", 0, -66, 236, 110), "", 48).SetExactText("Change\nHero");
            label.Text.lineSpacing = 0;
            TouchUI.StopUpdates(Strip.Panel!);
            shown = null;
        }

        Strip.Panel!.SetActive(true);
        Strip.Place(ShopMenu.instance.upgradesButton);

        var canSwitch = InGameHeroSwitchUtility.CanSwitch;
        if (canSwitch == shown) return;
        shown = canSwitch;

        menuButton!.Image.SetSprite(canSwitch
            ? VanillaSprites.BrightBlueBtn
            : ModContent.GetTextureGUID<InGameHeroSwitchMod>("Disabled"));
        icon!.Image.color = canSwitch ? Color.white : Faded;
        label!.Text.color = canSwitch ? Color.white : new Color(0.85f, 0.85f, 0.85f);
        if (!canSwitch && menu != null) menu.SetActive(false);
    }

    /// <summary>
    /// Every tap gets an answer: the menu, or why it can't be opened
    /// </summary>
    private static void OnButton() => TouchUI.Press(() =>
    {
        try
        {
            if (InGameHeroSwitchUtility.CanSwitch)
            {
                ToggleMenu();
                return;
            }

            ShowPopup(string.IsNullOrEmpty(InGameHeroSwitchUtility.CurrentHero)
                ? "There's no hero in this game."
                : "You can only change your hero before you place it.");
        }
        catch (Exception e)
        {
            ShowError(e);
            throw;
        }
    });

    private static void ShowError(Exception e)
    {
        var text = e.ToString();
        if (text.Length > 400) text = text[..400] + "...";
        ShowPopup("Change Hero didn't work.\n" + text);
    }

    private static void ShowPopup(string text) =>
        PopupScreen.instance.SafelyQueue(screen => screen.ShowOkPopup(text));

    private static void ToggleMenu()
    {
        if (IsMenuOpen)
        {
            menu!.SetActive(false);
            return;
        }

        if (menu == null) menu = CreateMenu();

        var current = InGameHeroSwitchUtility.CurrentHero;
        foreach (var (hero, button) in HeroButtons)
        {
            button.Image.SetSprite(hero == current ? VanillaSprites.GreenBtn : VanillaSprites.BrightBlueBtn);
        }

        menu!.RectTransform.anchoredPosition = TouchUI.TopMenuPosition;
        menu.transform.SetAsLastSibling();
        menu.SetActive(true);
    }

    /// <summary>
    /// A grid with the heroes that you have unlocked and that the current game allows
    /// </summary>
    private static ModHelperPanel CreateMenu()
    {
        HeroButtons.Clear();

        var heroes = InGameHeroSwitchUtility.GetHeroes();
        var columns = Math.Max(MinColumns, (heroes.Count + MaxRows - 1) / MaxRows);
        var rows = Math.Max(1, (heroes.Count + columns - 1) / columns);
        var width = columns * Cell + Border * 2;
        var height = rows * Cell + TitleHeight + Border * 2;

        var topRight = new Vector2(1, 1);
        var panel = ModHelperPanel.Create(new Info("ChangeHeroMenu", 0, 0, width, height, topRight, topRight),
            VanillaSprites.MainBGPanelBlue);
        panel.AddText(new Info("Title", 0, height / 2 - Border - TitleHeight / 2, width - Border * 2, 110),
            "", 80).SetExactText("Change Hero");

        var left = -width / 2 + Border + Cell / 2;
        var top = height / 2 - Border - TitleHeight - Cell / 2;
        for (var i = 0; i < heroes.Count; i++)
        {
            var hero = heroes[i];
            var button = panel.AddButton(new Info(hero, left + i % columns * Cell, top - i / columns * Cell, 265),
                VanillaSprites.BrightBlueBtn, new Action(() => TouchUI.Press(() => Choose(hero))));
            if (GetPortrait(hero) is { } portrait)
            {
                button.AddImage(new Info("Portrait", 0, 28, 170), (string) null!).Image.SetSprite(portrait);
            }
            button.AddText(new Info("Name", 0, -88, 235, 60), hero.Localize(), 44).EnableAutoSizing(44);
            HeroButtons.Add((hero, button));
        }

        panel.SetParent(InGame.instance.mapRect);
        panel.SetActive(false);
        return panel;
    }

    private static void Choose(string hero)
    {
        menu!.SetActive(false);
        try
        {
            InGameHeroSwitchUtility.SwitchTo(hero);
        }
        catch (Exception e)
        {
            ShowError(e);
            throw;
        }
        UpdateButton();
    }

    /// <summary>
    /// The hero's portrait with the skin that's selected for it
    /// </summary>
    private static SpriteReference? GetPortrait(string hero)
    {
        try
        {
            var skin = Game.Player.GetSelectedSkin(hero);
            if (skin != null && skin.icon != null && !string.IsNullOrEmpty(skin.icon.AssetGUID)) return skin.icon;
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"Couldn't get the skin of {hero}: {e.Message}");
        }

        return InGame.Bridge.Model.GetTowerWithName(hero)?.icon;
    }
}
