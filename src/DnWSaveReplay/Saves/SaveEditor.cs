using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DnWSaveReplay.Saves
{
    /// <summary>A slot's file as it was when it was read. Edits are refused if the file has changed since.</summary>
    internal sealed class SaveDocument
    {
        public int Slot;
        public SlotState State;
        public string Path;
        public bool CurrentFormat;
        public byte[] Bytes;
        public int Level;
        public string Error;

        public readonly Dictionary<string, bool> Flags = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Entries that are not true/false values; shown but never edited.</summary>
        public readonly HashSet<string> TextFlags = new HashSet<string>(StringComparer.Ordinal);
    }

    internal sealed class Snapshot
    {
        public string Path;
        public DateTime Time;
        public string Reason;
        public bool CurrentFormat;
        public int Level;
        public byte[] Bytes;
        public Dictionary<string, bool> Flags;
    }

    internal struct EditResult
    {
        public bool Success;
        public string Message;

        public static EditResult Ok(string message) => new EditResult { Success = true, Message = message };

        public static EditResult Fail(string message) => new EditResult { Message = message };
    }

    /// <summary>
    /// The only code that writes save files on the player's request. Every change is backed up
    /// first, read back afterwards, and undone if the result is not what was intended.
    /// </summary>
    internal static class SaveEditor
    {
        private static readonly Regex LevelNumber = new Regex("(\"levelIndex\"\\s*:\\s*)(\\d+)");
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly byte[] Bom = { 0xEF, 0xBB, 0xBF };

        public static SaveDocument Open(int slot)
        {
            var document = new SaveDocument { Slot = slot, Path = SaveSlots.CurrentFormatFile(slot), CurrentFormat = true };
            try
            {
                if (!File.Exists(document.Path))
                {
                    string legacy = SaveSlots.LegacyFile(slot);
                    if (!File.Exists(legacy))
                    {
                        document.State = SlotState.Empty;
                        return document;
                    }
                    document.Path = legacy;
                    document.CurrentFormat = false;
                }

                document.Bytes = File.ReadAllBytes(document.Path);
                if (!SaveValidator.TryRead(document.Path, document.CurrentFormat, out document.Level, out document.Error))
                {
                    document.State = SlotState.Unreadable;
                    return document;
                }

                ReadFlags(document.Bytes, document.Flags, document.TextFlags);
                document.State = SlotState.Saved;
            }
            catch (Exception ex)
            {
                document.State = SlotState.Unreadable;
                document.Error = ex.Message;
            }
            return document;
        }

        public static EditResult SetLevel(SaveDocument document, int level)
        {
            return Guarded(() =>
            {
                if (level < 0)
                    return EditResult.Fail("Progress can't be below 0.");
                string problem = CheckEditable(document);
                if (problem != null)
                    return EditResult.Fail(problem);
                if (level == document.Level)
                    return EditResult.Fail("Progress is already " + level + ".");

                // Replace the digits only, so every other byte of the save stays as it was.
                string text = Decode(document.Bytes, out bool bom);
                string changed = LevelNumber.Replace(text, m => m.Groups[1].Value + level.ToString(CultureInfo.InvariantCulture), 1);
                byte[] data = Encode(changed, bom);

                JArray expected = Parse(document.Bytes);
                expected.First(e => e["levelIndex"] != null)["levelIndex"] = level;
                if (!JToken.DeepEquals(expected, Parse(data)))
                    return EditResult.Fail("The save has an unexpected layout. Nothing was changed.");

                return Commit(document.Slot, "edit", document.Path, document.CurrentFormat, data, level,
                    $"Slot {document.Slot} progress changed from {document.Level} to {level}.");
            });
        }

        /// <summary>Changes the level and the story flags in one write, with one backup.</summary>
        public static EditResult SetProgress(SaveDocument document, int level, IDictionary<string, bool?> changes)
        {
            if (changes.Count == 0)
                return SetLevel(document, level);

            return Guarded(() =>
            {
                if (level < 0)
                    return EditResult.Fail("Progress can't be below 0.");
                string problem = CheckEditable(document);
                if (problem != null)
                    return EditResult.Fail(problem);
                if (changes.Keys.Any(document.TextFlags.Contains))
                    return EditResult.Fail("Text flags can't be edited. Nothing was changed.");

                JArray entries = Parse(document.Bytes);
                entries.First(e => e["levelIndex"] != null)["levelIndex"] = level;
                Apply(entries, changes);

                Decode(document.Bytes, out bool bom);
                return Commit(document.Slot, "edit", document.Path, document.CurrentFormat,
                    Encode(entries.ToString(Formatting.None), bom), level,
                    $"Slot {document.Slot}: progress {document.Level} to {level}, {changes.Count} story flag(s) updated.");
            });
        }

        /// <summary>A null value removes the flag (unset).</summary>
        public static EditResult SetFlags(SaveDocument document, IDictionary<string, bool?> changes)
        {
            return Guarded(() =>
            {
                string problem = CheckEditable(document);
                if (problem != null)
                    return EditResult.Fail(problem);
                if (changes.Count == 0)
                    return EditResult.Fail("No flag changes to apply.");
                if (changes.Keys.Any(document.TextFlags.Contains))
                    return EditResult.Fail("Text flags can't be edited. Nothing was changed.");

                JArray entries = Parse(document.Bytes);
                Apply(entries, changes);

                Decode(document.Bytes, out bool bom);
                return Commit(document.Slot, "edit", document.Path, document.CurrentFormat,
                    Encode(entries.ToString(Formatting.None), bom), document.Level,
                    $"Slot {document.Slot}: {changes.Count} story flag(s) changed.");
            });
        }

        /// <summary>Readable backups of the slot, newest first.</summary>
        public static List<Snapshot> Snapshots(int slot)
        {
            var list = new List<Snapshot>();
            string folder = BackupManager.FolderFor(slot);
            if (!Directory.Exists(folder))
                return list;

            foreach (string path in Directory.GetFiles(folder, "*.dgn"))
            {
                // <timestamp>_<reason>-v1|v0.dgn
                string[] parts = Path.GetFileNameWithoutExtension(path).Split('_', '-');
                if (parts.Length != 5 || !DateTime.TryParseExact(string.Join("-", parts, 0, 3), "yyyyMMdd-HHmmss-fff",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time))
                    continue;
                bool current = parts[4] == "v1";
                if (!SaveValidator.TryRead(path, current, out int level, out _))
                    continue;
                var snapshot = new Snapshot
                {
                    Path = path, Time = time, Reason = parts[3], CurrentFormat = current, Level = level,
                    Bytes = File.ReadAllBytes(path), Flags = new Dictionary<string, bool>(StringComparer.Ordinal)
                };
                ReadFlags(snapshot.Bytes, snapshot.Flags, null);
                list.Add(snapshot);
            }
            return list.OrderByDescending(s => s.Time).ToList();
        }

        private static void ReadFlags(byte[] data, IDictionary<string, bool> flags, ISet<string> textFlags)
        {
            foreach (JToken entry in Parse(data))
            {
                if (entry["type"] == null)
                    continue;
                string id = (string)entry["id"];
                if ((string)entry["type"] == "BOOL" && entry["boolValue"]?.Type == JTokenType.Boolean)
                    flags[id] = (bool)entry["boolValue"];
                else
                    textFlags?.Add(id);
            }
        }

        private static void Apply(JArray entries, IDictionary<string, bool?> changes)
        {
            foreach (KeyValuePair<string, bool?> change in changes)
            {
                List<JToken> matches = entries.Where(e => e["type"] != null && (string)e["id"] == change.Key).ToList();
                if (change.Value == null)
                    matches.ForEach(e => e.Remove());
                else if (matches.Count > 0)
                    matches.ForEach(e => e["boolValue"] = change.Value.Value);
                else
                    entries.Add(new JObject
                    {
                        ["id"] = change.Key,
                        ["type"] = "BOOL",
                        ["boolValue"] = change.Value.Value,
                        ["stringValue"] = ""
                    });
            }
        }

        /// <summary>Replaces the whole save with a backup. Also recovers deleted or damaged slots.</summary>
        public static EditResult Restore(SaveDocument document, Snapshot snapshot)
        {
            return Guarded(() =>
            {
                string problem = CheckUnchanged(document);
                if (problem != null)
                    return EditResult.Fail(problem);
                if (!SaveValidator.TryRead(snapshot.Path, snapshot.CurrentFormat, out int level, out _))
                    return EditResult.Fail("That backup can't be read. Nothing was changed.");

                // Read before backing up: pruning old backups could remove the chosen one.
                byte[] data = File.ReadAllBytes(snapshot.Path);
                if (!snapshot.CurrentFormat)
                {
                    // The game prefers the current format, so an old-format backup is converted.
                    JArray entries = Parse(data);
                    if (!entries.Any(e => e["version"] != null))
                        entries.Insert(0, new JObject { ["version"] = 1 });
                    data = Encode(entries.ToString(Formatting.None), false);
                }

                return Commit(document.Slot, "restore", SaveSlots.CurrentFormatFile(document.Slot), true, data, level,
                    $"Slot {document.Slot} restored to the backup from {snapshot.Time:yyyy-MM-dd HH:mm:ss}.");
            });
        }

        private static EditResult Guarded(Func<EditResult> action)
        {
            try
            {
                return action();
            }
            catch (Exception ex)
            {
                return EditResult.Fail("Failed: " + ex.Message);
            }
        }

        private static string CheckEditable(SaveDocument document)
        {
            if (document.State == SlotState.Empty)
                return $"Slot {document.Slot} has no save.";
            if (document.State == SlotState.Unreadable)
                return $"Slot {document.Slot}'s save can't be read, so it can't be edited.";
            return CheckUnchanged(document);
        }

        private static string CheckUnchanged(SaveDocument document)
        {
            SaveDocument now = Open(document.Slot);
            bool same = now.Path == document.Path && (now.Bytes == null
                ? document.Bytes == null
                : document.Bytes != null && now.Bytes.SequenceEqual(document.Bytes));
            return same ? null : $"Slot {document.Slot} changed since it was read. Nothing was changed; please try again.";
        }

        private static EditResult Commit(int slot, string reason, string path, bool currentFormat, byte[] data,
            int level, string success)
        {
            if (!BackupManager.TryBackup(slot, reason))
                return EditResult.Fail($"Slot {slot} could not be backed up, so it was not changed.");

            byte[] previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string temporary = path + ".dnwtmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                File.WriteAllBytes(temporary, data);
                if (!Verify(temporary, currentFormat, data, level))
                    return EditResult.Fail("The new save failed verification. Nothing was changed.");

                Replace(temporary, path);
                if (Verify(path, currentFormat, data, level))
                    return EditResult.Ok(success);

                if (previous == null)
                    File.Delete(path);
                else
                    File.WriteAllBytes(path, previous);
                return EditResult.Fail("The written save failed verification. The previous save was put back.");
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        private static void Replace(string source, string target)
        {
            // Antivirus and indexers can hold a save open for a moment; the target is intact if this fails.
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (File.Exists(target))
                        File.Replace(source, target, null);
                    else
                        File.Move(source, target);
                    return;
                }
                catch (IOException) when (attempt < 8)
                {
                    Thread.Sleep(25 * attempt);
                }
            }
        }

        private static bool Verify(string path, bool currentFormat, byte[] data, int level) =>
            File.ReadAllBytes(path).SequenceEqual(data)
            && SaveValidator.TryRead(path, currentFormat, out int written, out _)
            && written == level;

        private static string Decode(byte[] data, out bool bom)
        {
            bom = data.Length >= Bom.Length && data.Take(Bom.Length).SequenceEqual(Bom);
            int skip = bom ? Bom.Length : 0;
            return Utf8.GetString(data, skip, data.Length - skip);
        }

        private static byte[] Encode(string text, bool bom) =>
            bom ? Bom.Concat(Utf8.GetBytes(text)).ToArray() : Utf8.GetBytes(text);

        private static JArray Parse(byte[] data)
        {
            using (var reader = new JsonTextReader(new StringReader(Decode(data, out _))) { DateParseHandling = DateParseHandling.None })
                return JArray.Load(reader);
        }
    }
}
