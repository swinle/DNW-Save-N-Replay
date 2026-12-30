using System;
using DnWSaveReplay.Saves;
using HarmonyLib;

namespace DnWSaveReplay.Patches
{
    [HarmonyPatch(typeof(WalkNWashSceneState), "Awake")]
    internal static class LevelCapturePatch
    {
        private static void Postfix(LevelFlow ___levelFlow)
        {
            try
            {
                if (___levelFlow)
                    LevelCatalog.Capture(___levelFlow);
            }
            catch (Exception ex)
            {
                MainMod.Log.Warning("Could not read the level order: " + ex.Message);
            }
        }
    }
}
