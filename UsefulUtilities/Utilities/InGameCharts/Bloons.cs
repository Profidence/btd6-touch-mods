using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Data;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Api.UI;
using HarmonyLib;
using Il2Cpp;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Rounds;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppTMPro;
using MelonLoader;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace UsefulUtilities.Utilities.InGameCharts;

public class Bloons : ModWindow, IModSettings
{
    [JsonObject(MemberSerialization.OptIn)]
    [RegisterTypeInIl2Cpp(false)]
    public class BloonsData(IntPtr pointer) : MonoBehaviour(pointer)
    {
        public IconsBarChart chart = null!;
        public BarChart compactChart = null!;
        public ModHelperCheckbox liveCheckbox = null!;
        public ModHelperInputField roundField = null!;

        [JsonProperty]
        public bool live;
        [JsonProperty]
        public int round;
        [JsonProperty]
        public bool hideBloonNames;
        [JsonProperty]
        public bool compact;

        public int lastRound = -1;
        public bool changed;
    }

    public override string Icon => VanillaSprites.Red;
    public override float IconScale => 2;

    public override int DefaultWidth => 1400;
    public override int DefaultHeight => 450;

    public override bool ShowTitleOnWindow => false;

    public override int TopBarHeight => TouchWindow.TopBarHeight;

    public override bool AllowResizing => false; // TouchWindow does it

    public static Spawner Spawner => InGame.Bridge.Simulation.Map.spawner;

    // Icons that are closer together than this would only cover each other
    private const float MinGap = 30;

    /// <summary>
    /// All Bloons of one kind in a round. The times are sorted.
    /// </summary>
    private sealed record BloonGroup(string Bloon, float[] Times, float[] IconTimes);

    public static DateTimeOffset lastChartUpdate = DateTimeOffset.Now;

    private static readonly Dictionary<(string, bool), BarInfo> Infos = new();
    private static (int Round, BloonGroup[] Groups) preview = (-1, []);
    private static (int Rounds, BloonGroup[] Groups) live = (0, []);
    private static bool unfinished;

    public override bool DontAddToStartMenu => !InGameCharts.BloonRounds;

    public override void OnUpdate()
    {
        if (!unfinished &&
            lastChartUpdate.AddMilliseconds(1000f / InGameCharts.ChartUpdatesPerSecond) >= DateTimeOffset.Now) return;
        lastChartUpdate = DateTimeOffset.Now;

        unfinished = false;
        foreach (var window in ActiveWindows)
        {
            UpdateData(window);
            unfinished |= window.GetComponent<BloonsData>().changed;
        }
    }

    public static void ClearData()
    {
        Infos.Clear();
        preview = (-1, []);
        live = (0, []);
    }

    /// <summary>
    /// Reading the game's list is slow with hundreds of Bloons, so it's only done once for a round
    /// </summary>
    private static BloonGroup[] GetGroups(IEnumerable<BloonEmissionModel> emissions) => emissions
        .Select(emission => (Bloon: emission.bloon, Time: emission.time))
        .GroupBy(emission => emission.Bloon, emission => emission.Time)
        .Select(group =>
        {
            var times = group.ToArray();
            Array.Sort(times);

            var iconTimes = new List<float>();
            foreach (var time in times)
            {
                if (iconTimes.Count == 0 || time - iconTimes[^1] >= MinGap) iconTimes.Add(time);
            }

            return new BloonGroup(group.Key, times, iconTimes.ToArray());
        })
        .ToArray();

    private static BloonGroup[] GetPreview(int round)
    {
        if (round < 0) return [];

        if (round != preview.Round)
        {
            var manager = Spawner.roundManager;
            var max = manager.GetMaxRound();
            preview = (round, max != -1 && round >= max ? [] : GetGroups(manager.GetRoundEmissions(round)));
        }
        return preview.Groups;
    }

    /// <summary>
    /// The game takes Bloons off its list once they appear. Which ones are left can be told from their times too, so the
    /// list only has to be read again if more were added or removed than that.
    /// </summary>
    private static BloonGroup[] GetLive(float now)
    {
        var rounds = 0;
        var left = 0;
        foreach (var (round, data) in Spawner.roundData)
        {
            rounds = HashCode.Combine(rounds, round);
            left += data.emissions.Count;
        }

        if (rounds != live.Rounds || Math.Abs(left - live.Groups.Sum(group => CountLeft(group, now))) > 3)
        {
            live = (rounds, GetGroups(Spawner.roundData.Values().SelectMany(data => data.emissions.ToArray())));
        }
        return live.Groups;
    }

    private static int CountLeft(BloonGroup group, float now) => group.Times.Length - IconsBar.FirstAt(group.Times, now);

    public override void StartMenuEntryClicked() => ChartWindows.Open(this);

    public override void ModifyWindow(ModHelperWindow window)
    {
        var bloonsData = window.AddComponent<BloonsData>();

        bloonsData.chart = window.content.Add(IconsBarChart.Create(new Info("Chart", InfoPreset.FillParent)
        {
            SizeDelta = new Vector2(-20, -20)
        }));

        bloonsData.compactChart = window.content.Add(BarChart.Create(new Info("CompactChart", InfoPreset.FillParent)
        {
            SizeDelta = new Vector2(-20, -20)
        }));
        bloonsData.compactChart.SetActive(false);

        var liveCheckbox = window.topLeftGroup.AddCheckbox(new Info("Live", 125 + window.topBarHeight, window.topBarHeight), true,
            VanillaSprites.SmallSquareWhiteGradient, new Action<bool>(b =>
            {
                bloonsData.live = b;
                bloonsData.changed = true;
                window.GetDescendent<NK_TextMeshProInputField>("Round")?.SetText($"{Spawner.CurrentRound + 1}");
                UpdateData(window);
            }), ModHelperSprites.Tick);
        liveCheckbox.Check.SetInfo(liveCheckbox.initialInfo with
        {
            Size = window.topBarHeight,
            Anchor = new Vector2(0, 0.5f),
            Pivot = new Vector2(0, 0.5f),
            X = 10
        });
        liveCheckbox.AddUnCheckedIcon(VanillaSprites.CloseIcon);
        liveCheckbox.Toggle.UseBackgroundTint();

        liveCheckbox.AddText(new Info("Label", 100, window.topBarHeight)
        {
            Anchor = new Vector2(1, 0.5f),
            Pivot = new Vector2(1, 0.5f),
            X = -15
        }, "Live", ModHelperComponent.DefaultFontSize, TextAlignmentOptions.MidlineRight);
        bloonsData.liveCheckbox = liveCheckbox;

        var setRoundSection = window.topLeftGroup.AddPanel(
            new Info("SetRoundSection", 250 + window.topBarHeight * 2, window.topBarHeight));

        var roundField = setRoundSection.AddInputField(new Info("Round", -window.topBarHeight, 0, 250, window.topBarHeight), "1",
            VanillaSprites.SmallSquareWhiteGradient, new Action<string>(s =>
            {
                if (!int.TryParse(s, out var round)) return;

                if (round < 0)
                {
                    window.GetDescendent<NK_TextMeshProInputField>("Round").SetText("1");
                    return;
                }

                bloonsData.round = round;
                bloonsData.changed = true;
                UpdateData(window);
            }), ModHelperComponent.DefaultFontSize, TMP_InputField.CharacterValidation.Integer);
        roundField.Text.Text.font = Fonts.Btd6FontTitle;
        roundField.InputField.UseBackgroundTint();
        roundField.InputField.onValidateInput +=
            new Func<string, int, char, char>((s, i, c) => s.Length >= 3 || !"1234567890".Contains(c) ? '\0' : c);
        roundField.Viewport.SetInfo(roundField.Viewport.initialInfo with
        {
            AnchorX = 1,
            PivotX = 1,
            Width = 100
        });
        roundField.InputField.selectionColor = new Color(1, 1, 1, .75f);
        TaskScheduler.ScheduleTask(() => roundField.InputField.caretRectTrans.localScale = 1.25f * Vector3.one,
            () => roundField.Exists()?.InputField?.caretRectTrans is not null,
            () => roundField == null);
        bloonsData.roundField = roundField;

        var label = roundField.AddText(new Info("Label", InfoPreset.FillParent), "Round",
            ModHelperComponent.DefaultFontSize, TextAlignmentOptions.MidlineLeft);
        label.RectTransform.offsetMin = label.RectTransform.offsetMin with
        {
            x = 15
        };
        roundField.GetComponent<Mask>().enabled = false;

        var roundPrev = setRoundSection.AddButton(new Info("RoundPrev", 125 - window.topBarHeight / 2f, 0, window.topBarHeight),
            VanillaSprites.SmallSquareWhiteGradient, new Action(() =>
            {
                bloonsData.round--;
                if (bloonsData.round < 1) bloonsData.round = 1;
                bloonsData.changed = true;
                roundField.SetText(bloonsData.round.ToString());
            }));
        roundPrev.Button.UseBackgroundTint();
        roundPrev.AddImage(new Info("Icon", InfoPreset.FillParent), VanillaSprites.PrevArrowSmall);

        var roundNext = setRoundSection.AddButton(new Info("RoundNext", 125 + window.topBarHeight / 2f, 0, window.topBarHeight),
            VanillaSprites.SmallSquareWhiteGradient, new Action(() =>
            {
                bloonsData.round++;
                bloonsData.changed = true;
                roundField.SetText(bloonsData.round.ToString());
            }));
        roundNext.Button.UseBackgroundTint();
        roundNext.AddImage(new Info("Icon", InfoPreset.FillParent), VanillaSprites.NextArrowSmall);

        setRoundSection.SetActive(false);

        TouchWindow.Setup(window);
    }

    public override void ModifyOptionsMenu(ModHelperWindow window, ModHelperPopupMenu menu)
    {
        var data = window.GetComponent<BloonsData>();

        menu.AddSeparator();
        menu.AddOption(new Info("Compact"), icon: VanillaSprites.SmallBloonModeIcon2, action: new Action(() =>
        {
            data.compact = !data.compact;
            data.changed = true;
            UpdateData(window);
        }), isSelected: new Func<bool>(() => data.compact));
        menu.AddOption(new Info("Hide Names"), icon: VanillaSprites.NamedMonkeyIcon, action: new Action(() =>
        {
            data.hideBloonNames = !data.hideBloonNames;
            data.changed = true;
            UpdateData(window);
        }), isSelected: new Func<bool>(() => data.hideBloonNames));
    }

    public static void UpdateData(ModHelperWindow window)
    {
        var data = window.GetComponent<BloonsData>();

        data.chart.SetActive(!data.compact);
        data.compactChart.SetActive(data.compact);

        var round = Spawner.CurrentRound;

        if (data.changed)
        {
            window.GetDescendent<ModHelperPanel>("SetRoundSection")?.SetActive(!data.live);
        }

        var stillUnfinished = false;
        try
        {
            BloonGroup[] groups;
            float start;
            if (data.live && Spawner.roundsActive && Spawner.roundData.Count > 0)
            {
                start = InGame.Bridge.ElapsedTime;
                groups = GetLive(start);
            }
            else
            {
                round = data.live ? Spawner.roundsActive ? round + 1 : round : data.round - 1;
                if (round == data.lastRound && !data.changed) return;

                start = -100;
                groups = GetPreview(round);
            }

            var left = groups
                .Select(group => (Group: group, Count: CountLeft(group, start)))
                .Where(item => item.Count > 0)
                .Select(item => (item.Group, Info: GetInfo(item.Group.Bloon, item.Count, data.hideBloonNames)));

            if (data.compact)
            {
                data.compactChart.UpdateBarsFromInfo(left.Select(item => item.Info).ToArray());
                stillUnfinished = data.compactChart.unfinished;
            }
            else
            {
                data.chart.UpdateBarsFromInfo(left
                    .Select(item => new IconsBarInfo(item.Info, item.Group.IconTimes, start, item.Group.Times[^1]))
                    .ToArray());
                stillUnfinished = data.chart.unfinished;
            }
        }
        finally
        {
            data.lastRound = round;
            data.changed = stillUnfinished;
        }
    }

    public static BarInfo GetInfo(string bloonId, int count, bool hideNames)
    {
        if (!Infos.TryGetValue((bloonId, hideNames), out var info))
        {
            var bloon = Game.instance.model.GetBloon(bloonId);
            Infos[(bloonId, hideNames)] = info = new BarInfo
            {
                Id = bloon.name,
                Icon = bloon.icon.AssetGUID,
                Label = hideNames ? "" : BloonName(bloon),
                Color = new Color(0, 0, 0, 0),
                Sort = bloon.danger
            };
        }
        return info with { Value = count };
    }

    public static string BloonName(BloonModel bloon) => new[]
    {
        bloon.isCamo && !bloon.HasTag(BloonTag.Ddt) ? "Camo".Localize() : "",
        bloon.isGrow ? "Regrow".Localize() : "",
        bloon.isFortified ? "Fortified".Localize() : "",
        bloon.baseId.Localize()
    }.Join(delimiter: " ");

    public override void OnUpdate(ModHelperWindow window) => TouchWindow.Update(window);

    public override void OnUnMinimized(ModHelperWindow window)
    {
        TouchWindow.Unlock(window);
        UpdateData(window);
    }

    public override bool SaveWindow(ModHelperWindow window, ref JObject saveData)
    {
        if (ChartWindows.IsClosed(window)) return false;

        saveData = JObject.FromObject(window.GetComponent<BloonsData>());
        return true;
    }

    public override void LoadWindow(ModHelperWindow window, JObject saveData)
    {
        var data = window.GetComponent<BloonsData>();
        JsonConvert.PopulateObject(saveData.ToString(), data);

        TouchWindow.GrowFrom(window, 1000, DefaultWidth);

        data.liveCheckbox.SetChecked(data.live);
        data.roundField.SetText(data.round.ToString());
    }
}