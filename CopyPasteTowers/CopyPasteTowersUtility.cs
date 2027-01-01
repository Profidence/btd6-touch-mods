using System;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using HarmonyLib;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Powers;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Upgrades;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Towers.Behaviors;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using Math = Il2CppAssets.Scripts.Simulation.SMath.Math;
using static CopyPasteTowers.CopyPasteTowersMod;

namespace CopyPasteTowers;

public static class CopyPasteTowersUtility
{
    private static readonly bool AnyTower = ModHelper.HasMod("Unlimited5thTiers");

    private static TowerModel? clipboard;
    private static TowerModel? rootClipboard;
    private static double cost;
    private static bool nextPlaceIsPaste;
    private static bool justPastedTower;
    private static bool isPasting;
    private static TargetType? targetType;
    private static ParagonTower.InvestmentInfo? lastDegree;
    private static bool overrideNonPower;

    public static bool HasClipboard => clipboard != null;
    public static double Cost => cost;

    /// <summary>
    /// Whether a copy is being placed right now, as opposed to a tower from the shop
    /// </summary>
    public static bool IsPasting => isPasting &= InGame.instance.InputManager.IsInPlacementMode;

    public static bool CanAfford => InGame.instance.GetCash() >= cost;

    public static bool Allowed =>
        InGame.instance && InGame.Bridge != null && !InGame.instance.ReviewMapMode &&
        !InGame.Bridge.IsSpectatorMode && InGame.instance.GameType != GameType.Rogue;

    public static bool CanCopy(TowerModel? tower) =>
        tower is { isSubTower: false } &&
        (AnyTower || !tower.IsHero() && !tower.isParagon) &&
        tower.name.StartsWith(tower.baseId, StringComparison.Ordinal);

    public static void Update()
    {
        if (justPastedTower && CopyPasteTowersMod.KeepPasting && Allowed)
        {
            Paste();
        }

        justPastedTower = false;
    }

    public static void Copy(Tower tower)
    {
        cost = CalculateCost(tower.towerModel) + ModifyClipboardCost(tower);

        clipboard = tower.towerModel;
        rootClipboard = tower.rootModel.Cast<TowerModel>();
        foreach (var mod in ModHelper.Mods)
        {
            mod.Call("OnTowerCopied", tower);
        }

        if (clipboard.isPowerProTower) TowerModel_isPowerTower.Apply();

        targetType = tower.TargetType;
        lastDegree = tower.towerModel.isParagon ? tower.entity.GetBehavior<ParagonTower>()?.investmentInfo : null;
    }

    public static void Paste()
    {
        var inputManager = InGame.instance.InputManager;
        if (clipboard == null || rootClipboard == null || inputManager.IsInPlacementMode) return;

        if (InGame.instance.GetCash() < cost) return;

        var model = InGame.instance.GetGameModel().GetTowerWithName(rootClipboard.name);
        if (model == null) return;

        inputManager.EnterPlacementMode(model,
            new Action<Vector2>(pos =>
            {
                try
                {
                    nextPlaceIsPaste = true;
                    overrideNonPower = clipboard.isPowerProTower;
                    inputManager.CreatePlacementTower(pos);
                }
                catch (Exception e)
                {
                    // Otherwise the next tower from the shop would be charged as if it were this copy
                    nextPlaceIsPaste = false;
                    overrideNonPower = false;
                    MelonLogger.Error(e);
                }
            }), new ObjectId { data = (uint) InGame.instance.bridge.GetInputId() });
        isPasting = true;
    }

    private static int ModifyClipboardCost(Tower tower) =>
        ModHelper.Mods.Aggregate(0, (i, mod) => i + Convert.ToInt32(mod.Call("ModifyClipboardCost", tower) ?? 0));

    private static int BaseUpgradeCost(string name) =>
        Math.RoundToNearestInt(InGame.instance.GetGameModel().GetUpgrade(name).cost, 5);

    private static double CalculateCost(TowerModel tower) =>
        tower.appliedUpgrades.Aggregate(tower.cost, (i, upgrade) => i + BaseUpgradeCost(upgrade));

    private static int CalculateCost(Tower tower)
    {
        var sim = tower.Sim;
        var tm = sim.towerManager;
        var ti = sim.GetTowerInventory(tower.PlayerOwnerId);

        var totalMult = 0f;
        var totalChange = 0f;
        ti.GetTowerDiscount(tower.towerModel, ref totalMult, ref totalChange, false);

        var areaDiscount = tm.GetAreaDiscount(tower.Position.ToVector2());
        var towerZoneDiscount = tm.GetZoneDiscount(tower.towerModel, tower.Position, -1, 0, tower.owner);
        var towerDiscountMult = tm.GetDiscountMultiplier(towerZoneDiscount);

        var total = Math.RoundToNearestInt(
            (1 - (areaDiscount + towerDiscountMult + totalMult)) * (tower.towerModel.cost - totalChange), 5);

        total += CalculateUpgradeCosts(tower);

        total += ModifyClipboardCost(tower);

        return total;
    }

    private static int CalculateUpgradeCosts(Tower tower) =>
        tower.towerModel.appliedUpgrades.Sum(u => CalculateCost(tower, tower.Sim.model.GetUpgrade(u)));

    private static int CalculateCost(Tower tower, UpgradeModel upgrade)
    {
        var sim = tower.Sim;
        var tm = sim.towerManager;

        var path = upgrade.path;
        var tier = upgrade.tier + 1;

        if (tm.GetFreeUpgrade(tower.Position, tower, path, tier)) return 0;

        var areaDiscount = tm.GetAreaDiscount(tower.Position.ToVector2());
        var upgradeZoneDiscount = tm.GetZoneDiscount(tower.towerModel, tower.Position, path, tier + 1, tower.owner);
        var upgradeDiscountMult = tm.GetDiscountMultiplier(upgradeZoneDiscount);

        var upgradeMult = sim.GetSimulationBehaviorDiscount(tower, path, tier, areaDiscount + upgradeDiscountMult);

        return Math.RoundToNearestInt(upgrade.cost * (1 - upgradeMult), 5);
    }

    [HarmonyPatch(typeof(Tower), nameof(Tower.OnPlace))]
    private static class Tower_OnPlace
    {
        [HarmonyPrefix]
        private static void Prefix(Tower __instance)
        {
            overrideNonPower = false;

            if (!nextPlaceIsPaste) return;
            nextPlaceIsPaste = false;

            foreach (var mod in ModHelper.Mods)
            {
                mod.Call("OnTowerPasted", __instance, false);
            }

            __instance.worth = CalculateCost(__instance);
            InGame.instance.AddCash(-__instance.worth + __instance.towerModel.cost);

            justPastedTower = true;

            if (targetType != null)
            {
                __instance.SetTargetType(targetType);
            }

            if (__instance.towerModel.isParagon && lastDegree != null)
            {
                var paragonTower = __instance.entity.GetBehavior<ParagonTower>();
                paragonTower.investmentInfo = lastDegree.Value;
                paragonTower.UpdateDegree();
                paragonTower.PlayParagonUpgradeSound();
                paragonTower.Finish();
            }
        }
    }

    private static TowerModel? lastCheckedPower;

    /// <summary>
    /// The game checks this for all kinds of towers, but it only matters here for copies of Power Pro towers. So this
    /// isn't applied until one is copied.
    /// </summary>
    internal static class TowerModel_isPowerTower
    {
        private static bool applied;

        internal static void Apply()
        {
            if (applied) return;
            applied = true;

            ModContent.GetInstance<CopyPasteTowersMod>().HarmonyInstance.Patch(
                AccessTools.PropertyGetter(typeof(TowerModel), nameof(TowerModel.isPowerTower)),
                postfix: new HarmonyMethod(typeof(TowerModel_isPowerTower), nameof(Postfix)));
        }

        internal static void Postfix(TowerModel __instance)
        {
            if (overrideNonPower)
            {
                lastCheckedPower = __instance;
            }
        }
    }

    [HarmonyPatch(typeof(GameModel), nameof(GameModel.GetPowerWithId))]
    internal static class GameModel_GetPowerWithId
    {
        [HarmonyPostfix]
        internal static void Postfix(ref PowerModel __result)
        {
            if (overrideNonPower && lastCheckedPower != null)
            {
                __result = __result.Duplicate();
                __result.tower = lastCheckedPower;
                overrideNonPower = false;
                lastCheckedPower = null;
            }
        }
    }

    /// <summary>
    /// Clear clipboard on Match Start, Restart, Continue, Exit
    /// </summary>
    [HarmonyPatch(typeof(TimeManager), nameof(TimeManager.ResetNow))]
    internal static class TimeManager_ResetNow
    {
        [HarmonyPostfix]
        internal static void Postfix()
        {
            clipboard = null;
            rootClipboard = null;
            targetType = null;
            lastDegree = null;
            lastCheckedPower = null;
            nextPlaceIsPaste = justPastedTower = isPasting = overrideNonPower = false;

            foreach (var mod in ModHelper.Mods)
            {
                mod.Call("OnClipboardCleared");
            }
        }
    }
}