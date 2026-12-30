using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DnWSaveReplay.Saves
{
    /// <summary>
    /// The game's JSON parser accepts truncated or damaged text, so files are checked with a
    /// strict parser before the game is allowed to load or overwrite them.
    /// </summary>
    internal static class SaveValidator
    {
        public static bool TryRead(string path, bool currentFormat, out int level, out string error)
        {
            level = 0;
            try
            {
                JArray entries = JArray.Parse(File.ReadAllText(path));
                if (entries.Count == 0 || entries.Any(e => e.Type != JTokenType.Object))
                    return Fail("not a list of save entries", out error);

                if (currentFormat && FirstInteger(entries, "version") != 1)
                    return Fail("unsupported or missing save version", out error);

                int? levelIndex = FirstInteger(entries, "levelIndex");
                if (levelIndex == null || levelIndex < 0)
                    return Fail("missing level number", out error);

                if (entries.Any(e => e["type"] != null && e["id"]?.Type != JTokenType.String))
                    return Fail("damaged story flag", out error);

                level = levelIndex.Value;
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                return Fail(ex.Message, out error);
            }
        }

        private static int? FirstInteger(JArray entries, string key)
        {
            JToken value = entries.Select(e => e[key]).FirstOrDefault(v => v != null);
            return value?.Type == JTokenType.Integer ? value.Value<int>() : (int?)null;
        }

        private static bool Fail(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
