using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DnWSaveReplay.Saves
{
    internal enum SlotState
    {
        Empty,
        Saved,
        Unreadable
    }

    internal struct SlotInfo
    {
        public SlotState State;
        public int Level;
        public string Error;

        public bool HasData => State == SlotState.Unreadable || (State == SlotState.Saved && Level > 0);
    }

    /// <summary>
    /// Knows where each slot lives and whether its file is usable. Paths come from the game's
    /// own private methods, so the mod can never disagree with the game about which folder a
    /// slot number refers to.
    /// </summary>
    internal static class SaveSlots
    {
        public const string FileName = "savegame.dgn";
        public const int PerPage = 3;

        private static readonly MethodInfo CurrentFormatPath =
            AccessTools.Method(typeof(SaveFileV1), "GetSteamAndSlotPath", new[] { typeof(int) });

        private static readonly MethodInfo LegacyFormatPath =
            AccessTools.Method(typeof(SaveFileV0), "GetSteamAndSlotPath", new[] { typeof(int) });

        public static int PageCount => (MainMod.MaxSlots + PerPage - 1) / PerPage;

        public static void VerifyGameMethods()
        {
            if (CurrentFormatPath == null || LegacyFormatPath == null)
                throw new MissingMethodException("The game's save path methods changed; this mod version is not compatible.");
        }

        /// <summary>Folder relative to the save root, e.g. "steamId\slot4".</summary>
        public static string RelativeFolder(int slot) => (string)CurrentFormatPath.Invoke(null, new object[] { slot });

        public static string CurrentFormatFile(int slot) =>
            Path.Combine(Application.persistentDataPath, RelativeFolder(slot), FileName);

        /// <summary>Pre-version-1 location, which the game still reads as a fallback.</summary>
        public static string LegacyFile(int slot) =>
            Path.Combine(Application.persistentDataPath, (string)LegacyFormatPath.Invoke(null, new object[] { slot }), FileName);

        public static SlotInfo Inspect(int slot)
        {
            // Same precedence as the game, except that a damaged current-format file is reported
            // instead of silently falling back to the legacy file or to "empty".
            string path = CurrentFormatFile(slot);
            bool current = File.Exists(path);
            if (!current)
            {
                path = LegacyFile(slot);
                if (!File.Exists(path))
                    return new SlotInfo { State = SlotState.Empty };
            }

            return SaveValidator.TryRead(path, current, out int level, out string error)
                ? new SlotInfo { State = SlotState.Saved, Level = level }
                : new SlotInfo { State = SlotState.Unreadable, Error = error };
        }
    }
}
