using HarmonyLib;
using Il2CppAssets.Scripts.Unity.Player;

namespace UsefulUtilities.Utilities;

/// <summary>
/// Flagged accounts can't play Boss Rush, so they don't need an alert for it that never goes away
/// </summary>
[HarmonyPatch(typeof(Btd6Player), nameof(Btd6Player.HasNewBossRushEvent))]
internal static class Btd6Player_HasNewBossRushEvent
{
    [HarmonyPrefix]
    internal static bool Prefix(Btd6Player __instance, ref bool __result)
    {
        if (!__instance.IsFlagged) return true;

        __result = false;
        return false;
    }
}
