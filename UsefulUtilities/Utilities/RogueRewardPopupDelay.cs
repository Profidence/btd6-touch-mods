using System;
using BTD_Mod_Helper.Api.Helpers;
using HarmonyLib;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;

namespace UsefulUtilities.Utilities;

/// <summary>
/// Keeps the wait before a Rogue Legends reward can be closed from getting longer at higher game speeds
/// </summary>
[HarmonyPatch(typeof(RogueRewardPopup), nameof(RogueRewardPopup.Awake))]
internal static class RogueRewardPopup_Awake
{
    [HarmonyPrefix]
    internal static void Prefix(RogueRewardPopup __instance)
    {
        if (InGame.instance != null && TimeManager.FastForwardActive)
        {
            __instance.closeDelay /= (float)
                Math.Max(TimeHelper.OverrideFastForwardTimeScale / Constants.fastForwardTimeScaleMultiplier, 1);
        }
    }
}
