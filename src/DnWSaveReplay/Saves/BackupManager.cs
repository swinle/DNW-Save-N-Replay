using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DnWSaveReplay.Saves
{
    /// <summary>
    /// Keeps timestamped copies of save files outside the slot folders, so the game's own
    /// writing and deleting never touches them.
    /// </summary>
    internal static class BackupManager
    {
        public const string RootName = "DnWSaveReplayBackups";

        public static string Root => Path.Combine(Application.persistentDataPath, RootName);

        public static string FolderFor(int slot) => Path.Combine(Root, SaveSlots.RelativeFolder(slot));

        /// <summary>
        /// Copies every existing file of the slot. Returns false if any copy could not be made
        /// and verified; the caller must then leave the original alone.
        /// </summary>
        public static bool TryBackup(int slot, string reason)
        {
            try
            {
                Copy(SaveSlots.CurrentFormatFile(slot), FolderFor(slot), reason + "-v1");
                Copy(SaveSlots.LegacyFile(slot), FolderFor(slot), reason + "-v0");
                return true;
            }
            catch (Exception ex)
            {
                MainMod.Log.Exception(ex, "Backing up slot " + slot);
                return false;
            }
        }

        private static void Copy(string source, string folder, string kind)
        {
            if (!File.Exists(source))
                return;

            byte[] data = File.ReadAllBytes(source);
            Directory.CreateDirectory(folder);
            string format = kind.Substring(kind.LastIndexOf('-'));
            string target = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "_" + kind + ".dgn");

            // The same content is never stored twice: the existing copy becomes the newest one.
            // A deletion backup keeps its name so that it stays recognisable and protected.
            string same = Directory.GetFiles(folder, "*" + format + ".dgn")
                .FirstOrDefault(f => data.SequenceEqual(File.ReadAllBytes(f)));
            if (same != null)
            {
                if (!same.Contains("_delete-"))
                    File.Move(same, target);
                return;
            }

            string temporary = target + ".tmp";
            File.WriteAllBytes(temporary, data);
            if (!data.SequenceEqual(File.ReadAllBytes(temporary)))
                throw new IOException("Backup verification failed: " + temporary);
            File.Move(temporary, target);

            try
            {
                Prune(folder, format);
            }
            catch (Exception ex)
            {
                // The new backup exists, so failing to tidy up must not block the save.
                MainMod.Log.Exception(ex, "Removing old backups in " + folder);
            }
        }

        /// <summary>
        /// Keeps the newest BackupsPerSlot backups, plus the newest one of every progress value
        /// and of every reason, so that older levels and deleted saves stay recoverable.
        /// </summary>
        private static void Prune(string folder, string format)
        {
            // Timestamped names sort oldest to newest.
            string[] newestFirst = Directory.GetFiles(folder, "*" + format + ".dgn")
                .OrderByDescending(f => f, StringComparer.Ordinal).ToArray();
            var levels = new HashSet<int>();
            var reasons = new HashSet<string>();
            for (int i = 0; i < newestFirst.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(newestFirst[i]);
                bool keep = i < MainMod.BackupsPerSlot;
                keep |= reasons.Add(name.Substring(name.IndexOf('_') + 1));
                if (SaveValidator.TryRead(newestFirst[i], format == "-v1", out int level, out _))
                    keep |= levels.Add(level);
                if (!keep)
                    File.Delete(newestFirst[i]);
            }
        }
    }
}
