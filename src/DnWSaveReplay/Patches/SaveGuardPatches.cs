using System;
using DnWSaveReplay.Saves;
using DnWSaveReplay.UI;
using HarmonyLib;
using UnityEngine;

namespace DnWSaveReplay.Patches
{
    /// <summary>
    /// Every write and delete in the game goes through these two SaveFileV1 methods.
    /// Returning false from a prefix skips the game's method.
    /// </summary>
    [HarmonyPatch(typeof(SaveFileV1))]
    internal static class SaveFilePatches
    {
        [HarmonyPrefix]
        [HarmonyPatch(nameof(SaveFileV1.Save), typeof(SaveFileV1.FileData), typeof(int))]
        private static bool BeforeSave()
        {
            int slot = SaveManager.GetCurrentSaveSlot();
            try
            {
                SlotInfo info = SaveSlots.Inspect(slot);
                if (info.State == SlotState.Unreadable)
                    return Block($"NOT SAVED: Slot {slot}'s file is damaged and was left unchanged.", info.Error);

                if (!BackupManager.TryBackup(slot, "write"))
                    return Block($"NOT SAVED: Slot {slot} could not be backed up.", "backup failed");

                return true;
            }
            catch (Exception ex)
            {
                return Block($"NOT SAVED: Slot {slot} could not be checked.", ex.ToString());
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(SaveFileV1.DeleteSave))]
        private static bool BeforeDelete()
        {
            int slot = SaveManager.GetCurrentSaveSlot();
            try
            {
                if (!BackupManager.TryBackup(slot, "delete"))
                    return Block($"Slot {slot} was NOT deleted because it could not be backed up.", "backup failed");

                MainMod.Log.Info($"Deleting slot {slot} (backup in {BackupManager.FolderFor(slot)}).");
                return true;
            }
            catch (Exception ex)
            {
                return Block($"Slot {slot} was NOT deleted.", ex.ToString());
            }
        }

        private static bool Block(string message, string detail)
        {
            MainMod.Log.Error($"{message} ({detail})");
            Notice.Show(message, 10f);
            return false;
        }
    }

    /// <summary>The game only checks slots 1-3 to decide whether this is a first launch.</summary>
    [HarmonyPatch(typeof(MenuAdultWarning), "hasAnyProgress")]
    internal static class AdultWarningPatch
    {
        private static void Postfix(ref bool __result)
        {
            for (int slot = 1; !__result && slot <= MainMod.MaxSlots; slot++)
                __result = SaveSlots.Inspect(slot).HasData;
        }
    }

    [HarmonyPatch(typeof(MenuMain))]
    internal static class MainMenuPatches
    {
        // A damaged save reads as "no progress", which would be shown as New Game.
        [HarmonyPostfix]
        [HarmonyPatch("OnShow")]
        private static void AfterShow(GameObject ___continueObject, GameObject ___newGameObject)
        {
            if (SaveSlots.Inspect(SaveManager.GetCurrentSaveSlot()).State != SlotState.Unreadable)
                return;
            ___continueObject.SetActive(true);
            ___newGameObject.SetActive(false);
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(MenuMain.OnEvent))]
        private static bool BeforeEvent(MenuEvent e, ref MenuResponse __result)
        {
            if (!(e is MenuEventUserIntent intent) || intent.name != "Continue")
                return true;

            int slot = SaveManager.GetCurrentSaveSlot();
            if (SaveSlots.Inspect(slot).State != SlotState.Unreadable)
                return true;

            Notice.ShowUnreadable(slot);
            __result = new MenuResponseHandled();
            return false;
        }
    }
}
