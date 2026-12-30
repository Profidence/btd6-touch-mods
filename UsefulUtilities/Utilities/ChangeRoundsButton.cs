using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.UI.Modded;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace UsefulUtilities.Utilities;

/// <summary>
/// Mod Helper's Change Rounds button is an empty circle until a round set is chosen, so this puts an icon on it.
/// Its animations also don't play on Android, where the button and its menu covered each other for a moment instead, so
/// this only ever shows one of them.
/// </summary>
public class ChangeRoundsButton : UsefulUtility
{
    private ModHelperImage? icon;
    private CanvasGroup? button;
    private CanvasGroup? options;
    private GameObject? cancel;
    private string? menu;
    private bool belongs;
    private bool showing;

    public override void OnUpdate()
    {
        if (InGame.instance != null || CommonForegroundScreen.instance == null) return;

        if (icon == null) CreateIcon();
        if (icon == null) return;

        // Once a round set is chosen, the button shows that one's own picture
        var empty = string.IsNullOrEmpty(RoundSetChanger.RoundSetOverride);
        if (icon.gameObject.activeSelf != empty) icon.SetActive(empty);
        ShowOne();
    }

    /// <summary>
    /// Taps are handled between the two updates, so this hides the other part before the frame is drawn
    /// </summary>
    public override void OnLateUpdate()
    {
        if (icon != null && InGame.instance == null) ShowOne();
    }

    private void CreateIcon()
    {
        var foreground = CommonForegroundScreen.instance.transform;
        var found = foreground.Find("RoundSetChangerPanel/RoundSetChanger");
        if (found == null) return;

        button = GetGroup(found.parent);
        options = GetGroup(foreground.Find("OptionsScroll"));
        cancel = CommonBackgroundScreen.instance.transform.Find("InvisibleCancel")?.gameObject;
        icon = found.GetComponent<ModHelperButton>()
            .AddImage(new Info("Icon", 0, 5, 230), GetTextureGUID<UsefulUtilitiesMod>("ChangeRounds"));
    }

    private static CanvasGroup? GetGroup(Transform? part)
    {
        if (part == null) return null;

        var group = part.GetComponent<CanvasGroup>();
        return group != null ? group : part.gameObject.AddComponent<CanvasGroup>();
    }

    private void ShowOne()
    {
        if (button == null || options == null || cancel == null || MenuManager.instance == null) return;

        var current = MenuManager.instance.GetCurrentMenuName();
        if (current != menu)
        {
            menu = current;
            belongs = menu == SceneNames.DifficultySelectUI || menu == SceneNames.ModeSelectUI ||
                      menu == SceneNames.ChallengeEditorPlay;
            showing = false;
        }

        // This is only active while the menu is open
        var open = cancel.activeSelf;
        SetVisible(button, !open);
        SetVisible(options, open);

        // Mod Helper hides the other one a moment later. After quick taps that can be the one that's needed again, so
        // it's brought back. If neither has been shown on this screen, the button is turned off in Mod Helper's settings.
        if (button.gameObject.activeSelf || options.gameObject.activeSelf) showing = belongs;
        var needed = (open ? options : button).gameObject;
        if (showing && !needed.activeSelf) needed.SetActive(true);
    }

    private static void SetVisible(CanvasGroup part, bool visible)
    {
        part.alpha = visible ? 1 : 0;
        part.blocksRaycasts = visible;
    }
}
