using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace TimeMachine;

/// <summary>
/// The list of saved rounds. Making it takes a while on a phone, so it's made once, a button at a time while a match is
/// being played. After that it's kept, and only moved onto the pause screen whenever that's open.
/// </summary>
internal static class Timeline
{
    private const double MaxMilliseconds = 4;
    private const float Size = 200;
    private const float Gap = 20;
    private const float Padding = 20;
    private const float PanelHeight = 1840;
    private const float ViewHeight = PanelHeight - 190;
    private const float MainPanelEdge = 1250;

    private sealed class RoundButton
    {
        public ModHelperButton Button = null!;
        public ModHelperText Text = null!;
        public int Round = -1;
        public bool IsCurrent;
    }

    private static GameObject? home;
    private static ModHelperPanel? panel;
    private static ModHelperScrollPanel scroll = null!;
    private static ModHelperPanel buttons = null!;
    private static RoundButton?[] slots = [];
    private static int made; // all of them up to this one are
    private static float widthMadeFor;

    private static List<int> rounds = [];
    private static int currentRound;
    private static RoundGrid grid;
    private static int firstShown;
    private static bool unfinished;
    private static bool failed;

    // These screens are 2160 units high, however wide the phone is, and the main panel is in the middle
    private static float FreeWidth => 1080f * Screen.width / Screen.height - MainPanelEdge;

    private static bool IsReady => panel != null && made == slots.Length;

    public static void Open(GameObject mainPanel, int yOffset)
    {
        var saved = TimeMachineMod.GetRounds();
        if (saved.Count == 0)
        {
            if (panel != null) panel.SetActive(false);
            return;
        }

        if (panel == null || !Mathf.Approximately(widthMadeFor, FreeWidth)) Create(mainPanel.transform);

        rounds = saved;
        currentRound = InGame.instance.bridge.GetCurrentRound();
        grid = grid with { Count = rounds.Count };

        // Moving it is a lot faster while it's off
        panel!.SetActive(false);
        panel.SetParent(mainPanel.transform);
        panel.SetInfo(panel.initialInfo with { X = MainPanelEdge + widthMadeFor / 2, Y = yOffset - 130 });
        panel.transform.SetAsLastSibling();
        buttons.SetInfo(new Info("Buttons", grid.Width, grid.Height));

        // Start at the current round
        var position = grid.PositionOf(Math.Max(0, rounds.FindLastIndex(round => round <= currentRound)));
        Show(grid.FirstRow(position));
        panel.SetActive(true);
        scroll.ScrollRect.verticalNormalizedPosition = position;
    }

    /// <summary>
    /// Call before the screen that it's on gets removed, or it would be removed too
    /// </summary>
    public static void PutAway()
    {
        if (panel == null) return;

        panel.SetActive(false);
        if (GetHome() is { } place) panel.SetParent(place.transform);
    }

    /// <summary>
    /// Call every frame
    /// </summary>
    public static void Update()
    {
        if (InGame.instance == null) return;

        try
        {
            if (panel != null && panel.gameObject.activeInHierarchy && panel.transform.parent != home?.transform)
            {
                var first = grid.FirstRow(scroll.ScrollRect.verticalNormalizedPosition);
                if (unfinished || first != firstShown) Show(first);
            }
            else if (!IsReady && InGame.Bridge != null && Time.frameCount % 2 == 0)
            {
                Prepare();
            }
        }
        catch (Exception e)
        {
            // Opening the screen again makes a new one
            ModHelper.Warning<TimeMachineMod>(e);
            if (panel != null) panel.gameObject.Destroy();
            panel = null;
            failed = true;
        }
    }

    /// <summary>
    /// Makes the panel, or one of its buttons
    /// </summary>
    private static void Prepare()
    {
        // The game could also just have closed a screen that it was on
        if (failed || GetHome() is not { } place) return;

        if (panel == null)
        {
            Create(place.transform);
            return;
        }

        // It can't be seen here, but has to be on for all of a button to be made right away
        if (panel.transform.parent != place.transform) return;
        if (!panel.gameObject.activeSelf) panel.SetActive(true);

        slots[made] = CreateButton();
        CountMade();
        if (IsReady) panel.SetActive(false);
    }

    /// <summary>
    /// An invisible place in the match's own screen
    /// </summary>
    private static GameObject? GetHome()
    {
        if (home != null) return home;
        if (InGame.instance == null || InGame.instance.mapRect == null) return null;

        var place = ModHelperPanel.Create(new Info("TimeMachineHome", 10));
        place.SetParent(InGame.instance.mapRect);
        // With its own canvas, changes in here don't make the game draw its whole screen again
        place.AddComponent<Canvas>();
        var group = place.AddComponent<CanvasGroup>();
        group.alpha = 0;
        group.blocksRaycasts = false;
        group.interactable = false;
        return home = place.gameObject;
    }

    private static void Create(Transform parent)
    {
        if (panel != null) panel.gameObject.Destroy();

        widthMadeFor = FreeWidth;
        var columns = Math.Clamp((int) ((widthMadeFor - 100) / (Size + Gap)), 1, 4);
        grid = new RoundGrid(0, columns, Size, Gap, Padding, ViewHeight);
        var width = grid.Width + 80;

        var created = ModHelperPanel.Create(new Info("TimeMachine", MainPanelEdge + widthMadeFor / 2, -130, width, PanelHeight),
            VanillaSprites.MainBgPanelHematite);
        created.SetParent(parent);
        created.AddImage(new Info("Icon", 110 - width / 2, PanelHeight / 2 - 95, 150), VanillaSprites.StopWatch);
        created.AddText(new Info("Title", 80, PanelHeight / 2 - 95, width - 230, 120), "Time Machine", 80)
            .EnableAutoSizing(80);
        scroll = created.AddScrollPanel(new Info("Rounds", 0, -75, width - 40, ViewHeight),
            RectTransform.Axis.Vertical, VanillaSprites.BrownInsertPanel, Gap, (int) Padding);
        buttons = scroll.ScrollContent.AddPanel(new Info("Buttons", grid.Width, 0));

        slots = new RoundButton?[grid.Buttons];
        made = 0;
        firstShown = 0;
        panel = created;
    }

    private static RoundButton CreateButton()
    {
        var slot = new RoundButton();
        slot.Button = buttons.AddButton(new Info("Round", Size), VanillaSprites.BrightBlueBtn,
            new Action(() => TimeMachineMod.AskToLoad(slot.Round, currentRound)));
        slot.Text = slot.Button.AddText(new Info("Text", InfoPreset.FillParent), "", 100);
        // Otherwise Mod Helper calls them every frame, for nothing
        slot.Button.enabled = false;
        slot.Text.enabled = false;
        return slot;
    }

    /// <summary>
    /// Puts the buttons where the rows in view are. If some still have to be made, that's spread over the next frames.
    /// </summary>
    private static void Show(int firstRow)
    {
        firstShown = firstRow;
        unfinished = false;

        var time = Stopwatch.StartNew();
        var start = firstRow * grid.Columns;
        for (var index = start; index < start + slots.Length; index++)
        {
            // The same button for a round as long as it stays in view
            var slot = slots[index % slots.Length];
            if (index >= rounds.Count)
            {
                slot?.Button.SetActive(false);
                continue;
            }

            if (slot == null)
            {
                if (time.Elapsed.TotalMilliseconds > MaxMilliseconds)
                {
                    unfinished = true;
                    continue;
                }
                slots[index % slots.Length] = slot = CreateButton();
                CountMade();
            }

            ShowRound(slot, index);
        }
    }

    private static void ShowRound(RoundButton slot, int index)
    {
        var round = rounds[index];
        var (x, y) = grid.Place(index);
        slot.Button.RectTransform.anchoredPosition = new Vector2(x, y);

        if (slot.Round != round)
        {
            slot.Round = round;
            slot.Text.SetText(round.ToString(CultureInfo.InvariantCulture));
        }

        var isCurrent = round == currentRound;
        if (slot.IsCurrent != isCurrent)
        {
            slot.IsCurrent = isCurrent;
            slot.Button.Image.SetSprite(isCurrent ? VanillaSprites.YellowBtn : VanillaSprites.BrightBlueBtn);
        }

        slot.Button.SetActive(true);
    }

    private static void CountMade()
    {
        made = 0;
        while (made < slots.Length && slots[made] != null) made++;
    }
}
