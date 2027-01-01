using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Data;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Api.UI;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppInterop.Runtime.Attributes;
using Il2CppSystem.IO;
using MelonLoader;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UsefulUtilities.Utilities.InGameCharts.GroupTypes;
using UsefulUtilities.Utilities.InGameCharts.StatTypes;
namespace UsefulUtilities.Utilities.InGameCharts;

// public record struct MeterSettings(int StatType, int GroupType, bool HideMonkeyNames, bool ShowSubTowers);
public class Meters : ModWindow, IModSettings
{
    [JsonObject(MemberSerialization.OptIn)]
    [RegisterTypeInIl2Cpp(false)]
    public class MetersData(IntPtr pointer) : MonoBehaviour(pointer)
    {
        public BarChart chart = null!;
        public ModHelperPopdown statDropdown = null!;
        public ModHelperPopdown groupDropdown = null!;

        [JsonProperty]
        public int statType;
        [JsonProperty]
        public int groupType;
        [JsonProperty]
        public bool hideMonkeyNames;
        [JsonProperty]
        public bool showSubTowers;

        [HideFromIl2Cpp]
        public StatType StatType => statType;

        [HideFromIl2Cpp]
        public GroupType GroupType => groupType;
    }

    public override string Icon => VanillaSprites.ThriveStonksIcon;
    public override float IconScale => 1.2f;

    public override bool ShowTitleOnWindow => false;

    // The stat dropdown has its own icon
    public override bool ShowIconOnWindow => false;

    public override int DefaultWidth => 1700;

    public override int TopBarHeight => TouchWindow.TopBarHeight;

    public override bool AllowResizing => false; // TouchWindow does it

    public static readonly Dictionary<ObjectId, long> DamageRoundData = new();
    public static readonly Dictionary<ObjectId, float> CashRoundData = new();
    public static readonly Queue<(int, Dictionary<ObjectId, long>)> DamageTimeData = new();

    private static DateTimeOffset lastChartUpdate = DateTimeOffset.Now;

    public override bool DontAddToStartMenu => !InGameCharts.TowerMeters;

    private static bool unfinished;

    public override void OnUpdate()
    {
        var due = !TimeManager.gamePaused && !TimeManager.inBetweenRounds &&
                  lastChartUpdate.AddMilliseconds(1000f / InGameCharts.ChartUpdatesPerSecond) < DateTimeOffset.Now;
        if (!due && !unfinished) return;

        var windows = ActiveWindows;
        if (due)
        {
            lastChartUpdate = DateTimeOffset.Now;

            // Only the damage per second needs to know how much damage every tower had done before
            if (windows.Any(window => window.GetComponent<MetersData>().StatType is DamagePerSecond))
            {
                GetRealTimeData();
            }
            else
            {
                DamageTimeData.Clear();
            }
        }

        unfinished = false;
        foreach (var window in windows)
        {
            UpdateChartData(window);
        }
    }

    public override void StartMenuEntryClicked() => ChartWindows.Open(this);

    public override void ModifyWindow(ModHelperWindow window)
    {
        var metersData = window.AddComponent<MetersData>();

        metersData.chart = window.content.Add(BarChart.Create(new Info("BarChart", InfoPreset.FillParent)
        {
            SizeDelta = new Vector2(-20, -20)
        }));

        var stats = GetContent<StatType>();
        var statDropdown = ModHelperPopdown.Create(new Info("Stat", 600, window.topBarHeight),
            new Vector2(450, 75), stats.Select(type => type.DisplayName).ToIl2CppList(),
            new Action<int>(i =>
            {
                metersData.statType = i;
                UpdateChartData(window);
            }), Vector2.up, images: stats.Select(type => type.Icon).ToIl2CppList(),
            menuOffset: new Vector2(0, ModHelperWindow.Margin / 2f));
        window.topLeftGroup.Add(statDropdown);
        window.ApplyWindowColor(statDropdown.menu, ModWindowColor.PanelType.Main);
        metersData.statDropdown = statDropdown;


        var groups = GetContent<GroupType>();
        var groupDropdown = ModHelperPopdown.Create(new Info("Group", 540, window.topBarHeight),
            new Vector2(400, 75), groups.Select(type => type.DisplayName).ToIl2CppList(),
            new Action<int>(i =>
            {
                metersData.groupType = i;
                UpdateChartData(window);
            }), Vector2.up, menuOffset: new Vector2(0, ModHelperWindow.Margin / 2f));
        window.topLeftGroup.Add(groupDropdown);
        window.ApplyWindowColor(groupDropdown.menu, ModWindowColor.PanelType.Main);
        metersData.groupDropdown = groupDropdown;

        TouchWindow.SetupDropdown(statDropdown);
        TouchWindow.SetupDropdown(groupDropdown);
        TouchWindow.Setup(window);
    }

    public override void ModifyOptionsMenu(ModHelperWindow window, ModHelperPopupMenu menu)
    {
        menu.AddSeparator();

        var metersData = window.GetComponent<MetersData>();

        menu.AddOption(new Info("Hide Monkey Names"), icon: VanillaSprites.NamedMonkeyIcon,
            action: new Action(() => metersData.hideMonkeyNames = !metersData.hideMonkeyNames),
            isSelected: new Func<bool>(() => metersData.hideMonkeyNames));

        menu.AddOption(new Info("Show Sub-Towers"), icon: VanillaSprites.FasterEngineeringUpgradeIcon,
            action: new Action(() => metersData.showSubTowers = !metersData.showSubTowers),
            isSelected: new Func<bool>(() => metersData.showSubTowers));
    }

    public override void OnUpdate(ModHelperWindow window) => TouchWindow.Update(window);

    public override void OnUnMinimized(ModHelperWindow window) => TouchWindow.Unlock(window);

    public static void ClearData()
    {
        CashRoundData.Clear();
        DamageRoundData.Clear();
        DamageTimeData.Clear();
    }

    public static void GetRealTimeData()
    {
        var towers = InGame.Bridge.Simulation.towerManager.GetTowers().ToArray();
        var time = InGame.Bridge.Simulation.roundTime.elapsed;
        var damage = towers.ToDictionary(tower => tower.Id, tower => tower.damageDealt);

        DamageTimeData.Enqueue((time, damage));

        if (DamageTimeData.Count > InGameCharts.ChartUpdatesPerSecond * InGameCharts.DPSAverageSeconds)
        {
            DamageTimeData.Dequeue();
        }
    }

    public static void GetRoundData()
    {
        if (InGame.Bridge == null) return;

        var towers = InGame.Bridge.Simulation.towerManager.GetTowers().ToArray();

        foreach (var tower in towers)
        {
            DamageRoundData[tower.Id] = tower.damageDealt;
            CashRoundData[tower.Id] = tower.cashEarned;
        }
    }

    public static void UpdateChartData(ModHelperWindow window)
    {
        var towers = InGame.Bridge.GetAllTowers().ToArray();

        var metersData = window.GetComponent<MetersData>();

        var statType = metersData.StatType;
        var groupType = metersData.GroupType;

        var data = towers
            .Where(tower => metersData.showSubTowers || !tower.tower.ParentId.IsValid)
            .GroupBy(t =>
            {
                try
                {
                    return groupType.GroupId(t);
                }
                catch (Exception e)
                {
                    ModHelper.Warning<UsefulUtilitiesMod>(e);
                    return null;
                }
            })
            .Where(group => group.Key != null)
            .Select(group =>
            {
                try
                {
                    return groupType.BarInfo(group.First(), metersData.hideMonkeyNames) with
                    {
                        Id = group.Key!,
                        Value = statType.Calculate(group)
                    };
                }
                catch (Exception e)
                {
                    ModHelper.Warning<UsefulUtilitiesMod>(e);
                    return default;
                }
            })
            .Where(info => info.Value > 0)
            .ToArray();

        try
        {
            metersData.chart.UpdateBarsFromInfo(data);
            unfinished |= metersData.chart.unfinished;
        }
        catch (Exception e)
        {
            ModHelper.Warning<UsefulUtilitiesMod>(e);
        }
    }

    public override bool SaveWindow(ModHelperWindow window, ref JObject saveData)
    {
        if (ChartWindows.IsClosed(window)) return false;

        saveData = JObject.FromObject(window.GetComponent<MetersData>());

        return true;
    }

    public override void LoadWindow(ModHelperWindow window, JObject saveData)
    {
        var data = window.GetComponent<MetersData>();
        JsonConvert.PopulateObject(saveData.ToString(), data);

        TouchWindow.GrowFrom(window, 1500, DefaultWidth);

        data.statDropdown.dropdown.SetValue(data.statType);
        data.groupDropdown.dropdown.SetValue(data.groupType);
    }
}