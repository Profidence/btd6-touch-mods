using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Api.Helpers;
using BTD_Mod_Helper.Api.ModOptions;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.RightMenu;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppAssets.Scripts.Utils;
using Il2CppAssets.Scripts.Unity.Bridge;
using Il2CppNewtonsoft.Json;
using MelonLoader;
using MelonLoader.Utils;
using TimeMachine;
using UnityEngine;
using static Il2CppAssets.Scripts.Models.ServerEvents.ChallengeType;
using Directory = System.IO.Directory;
using DirectoryInfo = System.IO.DirectoryInfo;
using File = System.IO.File;
using Path = System.IO.Path;
using SearchOption = System.IO.SearchOption;
using StreamReader = System.IO.StreamReader;
using TaskScheduler = BTD_Mod_Helper.Api.TaskScheduler;

[assembly: MelonInfo(typeof(TimeMachineMod), ModHelperData.Name, ModHelperData.Version, ModHelperData.Author)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace TimeMachine;

public class TimeMachineMod : BloonsTD6Mod
{
    public static readonly ModSettingButton DeleteData = new(() =>
        PopupScreen.instance.ShowPopup(PopupScreen.Placement.menuCenter, "Delete Data",
            "Are you sure you want to delete all Time Machine Backups?", new Action(ClearData), "Delete", null,
            "Cancel", Popup.TransitionAnim.Scale))

    {
        displayName = "Calculating...",
        buttonText = "Delete Data",
        buttonSprite = VanillaSprites.RedBtnLong,
        modifyOption = CalcSize
    };

    private static ModHelperOption? deleteOption;
    private static Task pendingSave = Task.CompletedTask;

    public const string SavesFolderName = "TimeMachineSaves";

    /// <summary>
    /// The PC version uses the game's own player data folder, which has no path on Android
    /// </summary>
    public static string SavesFolder =>
        Path.Combine(MelonEnvironment.UserDataDirectory, SavesFolderName, Game.Player?.Data?.ownerID ?? "");

    internal const string AnalyticsSessionKey = "TimeMachine_AnalyticsSession";

    internal static readonly JsonSerializerSettings Settings = new()
    {
        TypeNameHandling = TypeNameHandling.Objects,
    };

    public static void CalcSize(ModHelperOption? option = null)
    {
        if (option != null) deleteOption = option;

        if (deleteOption == null) return;

        var folder = new DirectoryInfo(SavesFolder);
        var size = Task.Run(() => folder.Exists
            ? folder.EnumerateFiles("*", SearchOption.AllDirectories).Sum(info => info.Length)
            : 0);

        // Waits on the game's own thread, because using the game from the other one can crash it
        TaskScheduler.ScheduleTask(() =>
        {
            if (deleteOption != null && size.IsCompletedSuccessfully)
            {
                deleteOption.TopRow.GetComponentInChildren<ModHelperText>()
                    .SetText($"Storing {size.Result / 1000000.0:N1} mb of data");
            }
        }, () => size.IsCompleted);
    }

    public static void ClearData()
    {
        try
        {
            pendingSave.Wait();
            if (Directory.Exists(SavesFolder)) Directory.Delete(SavesFolder, true);
        }
        catch (Exception e)
        {
            ModHelper.Warning<TimeMachineMod>(e);
        }

        CalcSize();
    }

    /// <summary>
    /// Remove old files for saves that are no longer anywhere in the profile
    /// </summary>
    public override void OnMainMenu()
    {
        var folder = new DirectoryInfo(SavesFolder);

        if (!folder.Exists || Game.Player.OnlineData == null && !string.IsNullOrEmpty(Game.Player.Data.ownerID))
            return;

        // Only games have a number for a name. When logged out, the folders of accounts are in here too.
        var gameFolders = folder.GetDirectories().Where(directory => long.TryParse(directory.Name, out _)).ToArray();
        if (gameFolders.Length == 0) return;

        var allSavedMaps = Game.Player.Data.AllSavedMaps.GetValues().ToArray().OfIl2CppType<MapSaveDataModel>();

        var onlineSaves = Game.Player.OnlineData?.contentBrowserData?.Values()
            .SelectMany(data => data.saveData?.ToList() ?? [])
            .OfIl2CppType<MapSaveDataModel>();

        var usedGameIds = allSavedMaps.Concat(onlineSaves ?? [])
            .Select(mapSave => JsonConvert.SerializeObject(mapSave.gameId))
            .ToHashSet();

        foreach (var directoryInfo in gameFolders.Where(directory => !usedGameIds.Contains(directory.Name)))
        {
            ModHelper.Msg<TimeMachineMod>(
                $"Deleting Time Machine saves for game {directoryInfo.Name} since it was removed from profile");
            try
            {
                directoryInfo.Delete(true);
            }
            catch (Exception e)
            {
                ModHelper.Warning<TimeMachineMod>(e);
            }
        }
    }

    /// <summary>
    /// Allow boss position saving in Frontier boss matches
    /// </summary>
    internal static MapSaveDataModel? GetSaveModel(int highestCompletedRound)
    {
        var overrideFrontierBossSaving = false;
        var sim = InGame.Bridge.Simulation;
        if (sim.model.subGameType == SubGameType.Frontier &&
            sim.frontierBossManager is { IsBossGame: true })
        {
            if (sim.frontierBossManager.frontierGameManagerModel.boss == BossType.Diamondback)
            {
                // currently broken for saving and loading
                return null;
            }

            overrideFrontierBossSaving = true;
            sim.model.subGameType = SubGameType.BossBloon;
        }

        try
        {
            return InGame.instance.CreateCurrentMapSave(highestCompletedRound, InGame.instance.MapDataSaveId);
        }
        finally
        {
            // Even if saving failed, or the match would go on as another game mode
            if (overrideFrontierBossSaving)
            {
                sim.model.subGameType = SubGameType.Frontier;
            }
        }
    }

    /// <summary>
    /// Save the state for the InGame at the given round
    /// </summary>
    /// <param name="completedRound"></param>
    /// <param name="highestCompletedRound"></param>
    public static void SaveRound(int completedRound, int highestCompletedRound)
    {
        var path = FilePathFor(CurrentTimeMachineID, completedRound + 1);

        var saveModel = GetSaveModel(highestCompletedRound);

        if (saveModel == null) return;

        if (InGame.Bridge.Simulation.analyticsTrackerSimManager?.AnalyticsTracker?.sessionInfo is { } session)
        {
            saveModel.metaData[AnalyticsSessionKey] = JsonConvert.SerializeObject(session, Settings);
        }

        var text = JsonConvert.SerializeObject(saveModel, Settings);

        // The rest doesn't need the game, so the game doesn't have to wait for it at the end of every round
        pendingSave = pendingSave.ContinueWith(_ => WriteSave(path, text));
    }

    /// <summary>
    /// Writes to a temporary file first, so that a save is never left half written if the game gets closed
    /// </summary>
    private static void WriteSave(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            var temporary = path + "~";
            using (var file = File.Create(temporary))
            using (var zlibStream = new ZLibStream(file, CompressionMode.Compress))
            {
                zlibStream.Write(Encoding.UTF8.GetBytes(text));
            }
            File.Move(temporary, path, true);
        }
        catch (Exception e)
        {
            ModHelper.Warning<TimeMachineMod>(e);
        }
    }

    /// <summary>
    /// Load up the save state for the InGame at the given round
    /// </summary>
    /// <param name="round"></param>
    public static void LoadRound(int round)
    {
        if (InGame.instance == null) return;

        MapSaveDataModel? saveModel = null;
        try
        {
            saveModel = ReadSave(FilePathFor(CurrentTimeMachineID, round));
        }
        catch (Exception e)
        {
            ModHelper.Warning<TimeMachineMod>(e);
        }

        if (saveModel == null)
        {
            PopupScreen.instance.SafelyQueue(screen =>
                screen.ShowOkPopup($"The save for round {round} is missing or damaged, so it can't be loaded."));
            return;
        }

        LoadSave(saveModel);
    }

    private static MapSaveDataModel? ReadSave(string file)
    {
        pendingSave.Wait();

        string text;
        if (File.Exists(file))
        {
            using var reader = new StreamReader(new ZLibStream(File.OpenRead(file), CompressionMode.Decompress));
            text = reader.ReadToEnd();
        }
        else if (File.Exists(file + ".json"))
        {
            text = File.ReadAllText(file + ".json");
        }
        else
        {
            return null;
        }

        return JsonConvert.DeserializeObject<MapSaveDataModel>(text, Settings);
    }

    /// <summary>
    /// Load up SaveModel
    /// </summary>
    /// <param name="saveModel"></param>
    public static void LoadSave(MapSaveDataModel saveModel)
    {
        if (InGameData.CurrentGame?.dcModel?.chalType is UserPlay or CustomMapPlay &&
            saveModel.gameVersion != Game.Version.ToString())
        {
            PopupScreen.instance.SafelyQueue(screen =>
                screen.ShowOkPopup("Can't load save from an older BTD6 version for a Custom Map"));
            return;
        }

        AnalyticsGameSessionInfo? session = null;
        if (saveModel.metaData?.TryGetValue(AnalyticsSessionKey, out var sessionJson) == true)
        {
            saveModel.metaData.Remove(AnalyticsSessionKey);
            session = JsonConvert.DeserializeObject<AnalyticsGameSessionInfo>(sessionJson, Settings);
        }

        InGame.Bridge.ExecuteContinueFromCheckpoint(InGame.Bridge.GetInputId(), new KonFuze(), ref saveModel,
            true, false);

        if (session != null && InGame.Bridge.Simulation.analyticsTrackerSimManager?.AnalyticsTracker is { } tracker)
        {
            tracker.Load(session);
            if (!string.IsNullOrEmpty(saveModel.savedMapsId)) tracker.Save(saveModel.savedMapsId);
        }

        var artifactManager = InGame.Bridge.Simulation.artifactManager;
        switch (InGame.instance.GameType)
        {
            case GameType.Rogue:
            {
                ShopMenu.instance.RebuildRogueTowers();
                foreach (var artifact in InGameData.CurrentGame!.rogueData.equippedArtifacts)
                {
                    if (!artifactManager.IsArtifactActive(artifact.artifactName))
                    {
                        artifactManager.Activate(artifact.artifactName);
                    }
                }
                break;
            }
            case GameType.Frontier:
            {
                ShopMenu.instance.RebuildFrontierTowers();
                foreach (var artifact in InGameData.CurrentGame!.frontierIngameData.equippedArtifacts)
                {
                    artifactManager.Activate(artifact.artifactName, artifact.frontierIds);
                }
                break;
            }
        }

        Game.Player.Data.SetSavedMap(saveModel.savedMapsId, saveModel);
    }

    public static string CurrentTimeMachineID => InGame.instance.GameId.ToString();

    public static string FilePathFor(string gameId, int round) =>
        Path.Combine(SavesFolder, gameId, round.ToString());

    public static List<int> GetRounds()
    {
        pendingSave.Wait();

        var folder = new DirectoryInfo(Path.Combine(SavesFolder, CurrentTimeMachineID));

        if (!folder.Exists) return [];

        return folder.GetFiles()
            .Select(fileInfo =>
                int.TryParse(Path.GetFileNameWithoutExtension(fileInfo.Name), out var round) ? round : 0)
            .Where(i => i != 0).OrderBy(i => i).ToList();
    }

    /// <summary>
    /// Creates the list of saved rounds, in the free space right of a screen's main panel
    /// </summary>
    /// <param name="mainPanel"></param>
    /// <param name="yOffset"></param>
    public static void CreateTimelineUI(GameObject mainPanel, int yOffset = 0)
    {
        const float size = 200;
        const float gap = 20;
        const float height = 1840;
        const float mainPanelEdge = 1250;

        var rounds = GetRounds();
        if (!rounds.Any()) return;

        var old = mainPanel.transform.Find("TimeMachine");
        if (old != null) UnityEngine.Object.Destroy(old.gameObject);

        // These screens are 2160 units high, however wide the phone is, and the main panel is in the middle
        var free = 1080f * Screen.width / Screen.height - mainPanelEdge;
        var columns = Math.Clamp((int) ((free - 100) / (size + gap)), 1, 4);
        var rowWidth = columns * (size + gap) - gap;
        var width = rowWidth + 80;

        var panel = mainPanel.AddModHelperPanel(
            new Info("TimeMachine", mainPanelEdge + free / 2, yOffset - 130, width, height),
            VanillaSprites.MainBgPanelHematite);
        panel.AddImage(new Info("Icon", 110 - width / 2, height / 2 - 95, 150), VanillaSprites.StopWatch);
        panel.AddText(new Info("Title", 80, height / 2 - 95, width - 230, 120), "Time Machine", 80).EnableAutoSizing(80);

        var scroll = panel.AddScrollPanel(new Info("Rounds", 0, -75, width - 40, height - 190),
            RectTransform.Axis.Vertical, VanillaSprites.BrownInsertPanel, gap, 20);

        var currentRound = InGame.instance.bridge.GetCurrentRound();
        ModHelperPanel? row = null;
        for (var i = 0; i < rounds.Count; i++)
        {
            if (i % columns == 0)
            {
                row = scroll.ScrollContent.AddPanel(new Info($"Row{i / columns}", rowWidth, size), null,
                    RectTransform.Axis.Horizontal, gap);
            }
            AddRoundButton(row!, rounds[i], currentRound, size);
        }

        // Start at the current round
        var rows = (rounds.Count - 1) / columns;
        var currentRow = Math.Max(0, rounds.FindLastIndex(r => r <= currentRound)) / columns;
        scroll.ScrollRect.verticalNormalizedPosition = rows == 0 ? 1 : 1 - currentRow / (float) rows;
    }

    private static void AddRoundButton(ModHelperPanel row, int round, int currentRound, float size)
    {
        var message =
            $"Travel back {(round > currentRound ? "(to the future!)" : "to")} when you finished round {round}?\n" +
            $"Round {round + 1} will be about to start.";

        var image = round == currentRound ? VanillaSprites.YellowBtn : VanillaSprites.BrightBlueBtn;

        var btn = row.AddButton(
            new Info($"Btn{round}", size), image,
            new Action(() =>
            {
                MenuManager.instance.buttonClick3Sound.Play("ClickSounds");
                PopupScreen.instance.SafelyQueue(screen =>
                    screen.ShowPopup(PopupScreen.Placement.menuCenter, "Time Machine", message,
                        new Action(() => LoadRound(round)), "Yes", null, "No",
                        Popup.TransitionAnim.Scale, PopupScreen.BackGround.Grey));
            })
        );

        btn.AddText(new Info("Text", InfoPreset.FillParent), round.ToString(), 100);
    }
}
