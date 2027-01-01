using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using HarmonyLib;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Bridge;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.RightMenu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.StoreMenu;
using MelonLoader;

namespace InGameHeroSwitch;

public static class InGameHeroSwitchUtility
{
    /// <summary>
    /// Whether changing heroes is possible at all in the current game
    /// </summary>
    internal static bool Allowed => InGame.instance != null && InGame.Bridge != null &&
                                    !InGame.instance.ReviewMapMode && !InGame.Bridge.IsSpectatorMode &&
                                    InGame.instance.GameType != GameType.Rogue;

    /// <summary>
    /// Whether the hero can be changed right now. That stops once it has been placed.
    /// </summary>
    internal static bool CanSwitch
    {
        get
        {
            // The match shows up on screen before everything in it is loaded
            if (!Allowed || InGame.Bridge.Simulation == null || InGame.Bridge.Model == null) return false;

            var current = CurrentHero;
            if (string.IsNullOrEmpty(current)) return false;
            if (InGameHeroSwitchMod.SwitchIfPlaced) return true;

            var hero = GetHero(current);
            var inventory = InGame.instance.GetTowerInventory();
            return hero != null && inventory != null && inventory.GetTowerInventoryRemaining(hero) != 0;
        }
    }

    private static (IntPtr Game, string? Name, TowerModel? Model) lastHero;

    /// <summary>
    /// Keeps the last one, because this gets checked several times a second and there are thousands of towers to look in
    /// </summary>
    private static TowerModel? GetHero(string name)
    {
        var game = InGame.Bridge.Model;
        if (lastHero.Game != game.Pointer || lastHero.Name != name)
        {
            lastHero = (game.Pointer, name, game.GetTowerWithName(name));
        }
        return lastHero.Model;
    }

    private static PlayerInfo? Player
    {
        get
        {
            var players = InGame.Bridge.players;
            var id = InGame.Bridge.GetInputId();
            return players != null && players.ContainsKey(id) ? players[id] : null;
        }
    }

    internal static string? CurrentHero => Player?.hero;

    /// <summary>
    /// The heroes that can be changed to, in the order of the heroes screen
    /// </summary>
    internal static List<string> GetHeroes()
    {
        var unlockedHeroes = Game.instance.GetPlayerProfile().unlockedHeroes;
        return InGame.instance.GetGameModel().heroSet
            .Select(details => details.Cast<HeroDetailsModel>())
            .OrderBy(details => details.towerIndex)
            .Select(details => details.towerId)
            .Where(hero => unlockedHeroes.Contains(hero) && IsHeroAllowed(hero))
            .ToList();
    }

    internal static void SwitchTo(string hero)
    {
        if (hero == CurrentHero || !CanSwitch) return;

        // The old hero could be in the player's hand
        var input = InGame.instance.InputManager;
        if (input.IsInPlacementMode) input.CancelAllPlacementActions();

        ResetInventory(hero);
        Player!.hero = hero;
        input.SetSelected(null);
    }

    private static bool IsHeroAllowed(string hero)
    {
        var towers = InGameData.CurrentGame?.dcModel?.towers;
        if (towers == null ||
            towers.Any(t => t.isHero && t.tower == DailyChallengeModel.CHOSENPRIMARYHERO && t.max != 0))
            return true;

        return towers.Any(t => t.isHero && t.tower == hero && t.max != 0);
    }

    private static void ResetInventory(string newHero)
    {
        var towerMaxes = InGame.instance.GetTowerInventory().towerMaxes;
        foreach (var hero in GetHeroes())
        {
            towerMaxes[hero] = 0;
        }
        towerMaxes[CurrentHero!] = 0;
        towerMaxes[newHero] = 1;

        RefreshShop(true);
    }

    private static void RefreshShop(bool playSound)
    {
        var shop = ShopMenu.instance;
        if (shop == null) return;

        var disallowSelectingDifferentTowers = shop.disallowSelectingDifferentTowers;
        shop.disallowSelectingDifferentTowers = !playSound;
        shop.RebuildTowerSet();
        shop.disallowSelectingDifferentTowers = disallowSelectingDifferentTowers;
        var buttons = shop.ActiveTowerButtons;
        for (var i = 0; i < buttons.Count; i++)
        {
            buttons[i].TryCast<TowerPurchaseButton>()?.Update();
        }
    }

    [HarmonyPatch(typeof(UnityToSimulation), nameof(UnityToSimulation.MatchReady))]
    internal static class UnityToSimulation_MatchReady
    {
        [HarmonyPostfix]
        internal static void Postfix()
        {
            try
            {
                RefreshShop(false);
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"Couldn't refresh the shop: {e}");
            }
        }
    }
}
