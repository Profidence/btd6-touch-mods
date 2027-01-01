using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using BTD_Mod_Helper;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Unity.Bridge;
using Il2CppNewtonsoft.Json;
using Object = Il2CppSystem.Object;

namespace TimeMachine;

/// <summary>
/// Turns the saves into text a little each frame. Doing it all at once stops the game for a moment after every round.
/// </summary>
internal static class RoundSave
{
    private const double MaxMilliseconds = 3;

    /// <summary>
    /// A list in a save that can have a lot in it
    /// </summary>
    private sealed record Part(
        string Name,
        Func<MapSaveDataModel, int> Count,
        Func<MapSaveDataModel, int, Object> Get,
        Action<MapSaveDataModel> Empty);

    private static readonly Part[] Parts =
    [
        PartOf("placedTowers", save => save.placedTowers, (save, list) => save.placedTowers = list),
        PartOf("towerHistory", save => save.towerHistory, (save, list) => save.towerHistory = list),
        PartOf("powerPlaceHistory", save => save.powerPlaceHistory, (save, list) => save.powerPlaceHistory = list),
        PartOf("placedProjectiles", save => save.placedProjectiles, (save, list) => save.placedProjectiles = list)
    ];

    private static readonly Queue<IEnumerator<bool>> Saves = new();

    private static Part PartOf<T>(string name,
        Func<MapSaveDataModel, Il2CppSystem.Collections.Generic.List<T>?> get,
        Action<MapSaveDataModel, Il2CppSystem.Collections.Generic.List<T>> set) where T : Object => new(name,
        save => get(save)?.Count ?? 0,
        (save, i) => get(save)![i],
        save => set(save, new Il2CppSystem.Collections.Generic.List<T>()));

    /// <param name="save">The save, which isn't changed</param>
    /// <param name="session">Gets added to the save</param>
    /// <param name="write">Gets the pieces of text that make up the save</param>
    public static void Add(MapSaveDataModel save, AnalyticsGameSessionInfo? session, Action<List<string>> write) =>
        Saves.Enqueue(Steps(save, session, write).GetEnumerator());

    /// <summary>
    /// Call every frame. Does more at once if rounds end faster than they can be saved.
    /// </summary>
    public static void Update()
    {
        if (Saves.Count == 0) return;

        var most = MaxMilliseconds * Saves.Count;
        var time = Stopwatch.StartNew();
        while (Saves.Count > 0 && time.Elapsed.TotalMilliseconds < most) Step();
    }

    public static void FinishAll()
    {
        while (Saves.Count > 0) Step();
    }

    private static void Step()
    {
        try
        {
            if (Saves.Peek().MoveNext()) return;
        }
        catch (Exception e)
        {
            ModHelper.Warning<TimeMachineMod>(e);
        }
        Saves.Dequeue();
    }

    private static IEnumerable<bool> Steps(MapSaveDataModel save, AnalyticsGameSessionInfo? session,
        Action<List<string>> write)
    {
        // The game could be using or writing the save itself, so only a copy of it can be changed
        var copy = save.MemberwiseClone().Cast<MapSaveDataModel>();
        if (session != null)
        {
            var metaData = new Il2CppSystem.Collections.Generic.Dictionary<string, string>();
            if (save.metaData != null)
            {
                foreach (var entry in save.metaData) metaData[entry.Key] = entry.Value;
            }
            metaData[TimeMachineMod.AnalyticsSessionKey] = ToText(session);
            copy.metaData = metaData;
            yield return true;
        }

        var parts = Parts.Where(part => part.Count(save) > 0).ToArray();
        var whole = copy.MemberwiseClone().Cast<MapSaveDataModel>();
        foreach (var part in parts) part.Empty(copy);

        var text = ToText(copy);
        var places = SaveText.FindPlaces(text, parts.Select(part => part.Name).ToArray());
        if (places == null)
        {
            // The save doesn't look like it should, so do it the slow way instead of risking a broken one
            yield return true;
            write([ToText(whole)]);
            yield break;
        }
        yield return true;

        var pieces = new List<string>();
        var done = 0;
        foreach (var (index, place) in places)
        {
            pieces.Add(text[done..place]);
            done = place;

            var part = parts[index];
            var count = part.Count(save);
            for (var i = 0; i < count; i++)
            {
                if (i > 0) pieces.Add(",");
                pieces.Add(ToText(part.Get(save, i)));
                yield return true;
            }
        }
        pieces.Add(text[done..]);
        write(pieces);
    }

    private static string ToText(Object value) => JsonConvert.SerializeObject(value, TimeMachineMod.Settings);
}

internal static class SaveText
{
    /// <summary>
    /// Where the contents of the emptied lists go, in order, or null if any of them isn't there exactly once
    /// </summary>
    public static List<(int Index, int Place)>? FindPlaces(string text, string[] names)
    {
        var places = new List<(int Index, int Place)>();
        for (var i = 0; i < names.Length; i++)
        {
            var empty = $"\"{names[i]}\":[]";
            var found = text.IndexOf(empty, StringComparison.Ordinal);
            if (found < 0 || text.IndexOf(empty, found + 1, StringComparison.Ordinal) >= 0) return null;
            places.Add((i, found + empty.Length - 1));
        }
        places.Sort((a, b) => a.Place.CompareTo(b.Place));
        return places;
    }
}
