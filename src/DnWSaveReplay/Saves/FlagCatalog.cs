using System.Collections.Generic;
using System.Linq;

namespace DnWSaveReplay.Saves
{
    internal struct FlagInfo
    {
        public string Id;
        public string Group;
        public string Description;

        public FlagInfo(string id, string group, string description)
        {
            Id = id;
            Group = group;
            Description = description;
        }
    }

    /// <summary>
    /// Story flags known to the game. Names, groups and descriptions are adapted from
    /// FlagCatalog.csv in TomXV/dragnwash-localization (MIT License, Copyright (c) Tom_XV).
    /// </summary>
    internal static class FlagCatalog
    {
        public const string Other = "Other";

        public static readonly string[] Groups =
        {
            "Level flow", "Story", "Romance", "Scene triggers", "Scenes watched", "Wash sessions", "Items", "Debug", Other
        };

        public static readonly FlagInfo[] All = Build().ToArray();

        /// <summary>Yarn's bookkeeping for lines that play once.</summary>
        public static bool IsHidden(string id) => id.StartsWith("Yarn.Internal.");

        private static IEnumerable<FlagInfo> Build()
        {
            var list = new List<FlagInfo>
            {
                new FlagInfo("level_1", "Level flow", "Level 1 started"),
                new FlagInfo("level_1_complete", "Level flow", "Level 1 completed"),
                new FlagInfo("level_5", "Level flow", "Level 5 started"),
                new FlagInfo("level_5_complete", "Level flow", "Level 5 completed"),
                new FlagInfo("level_6_started", "Level flow", "Level 6 started")
            };
            list.AddRange(Enumerable.Range(2, 13).Select(i =>
                new FlagInfo($"level_{i}_spawn", "Level flow", $"Level {i} dragon arrival handled")));

            Add(list, "Story",
                "has_talked_to_ryan", "First talk with Ryan (tutorial intro)",
                "has_asked_question", "A question was asked",
                "suggested_ryan_to_conrad", "Suggested Ryan to Conrad",
                "conrad_used_mount_3", "Conrad visit 3: used the mount",
                "conrad_jerked_off_3", "Conrad visit 3: handjob");
            Add(list, "Romance",
                "conrad_romanced", "Romanced Conrad",
                "ryan_romanced", "Romanced Ryan",
                "alexander_romanced", "Romanced Alexander",
                "ryan_conrad_romanced", "Ryan and Conrad got together");
            Add(list, "Scene triggers",
                "conrad_sex_scene", "Conrad scene should play",
                "ryan_sex_scene", "Ryan scene should play",
                "alexander_sex_scene", "Alexander scene should play",
                "ryan_conrad_sex_scene", "Ryan + Conrad scene should play");
            Add(list, "Scenes watched",
                "finished_watching_conrad_sex_scene", "Conrad scene watched",
                "finished_watching_ryan_sex_scene", "Ryan scene watched",
                "finished_watching_alexander_sex_scene", "Alexander scene watched",
                "finished_watching_conrad_ryan_sex_scene", "Ryan + Conrad scene watched");
            Add(list, "Wash sessions",
                "DragonFinishedFromHandJob", "This wash ended with a handjob",
                "DragonOnaholeSexInProgress", "Onahole session in progress",
                "DragonOnaholeSexCompleted", "Onahole session completed",
                "DragonDenyMount", "Dragon refused the mount");
            Add(list, "Items",
                "HasMountFrame", "Holding the mount frame",
                "DeliveredMountFrame", "Mount frame delivered",
                "BuiltMount", "Mount built",
                "PlacedMount", "Mount placed",
                "PlacedMountForUse", "Mount placed for use",
                "MedkitCompleted", "Medkit task completed",
                "PicnicPlaced", "Picnic placed",
                "PicnicCompleted", "Picnic completed");
            Add(list, "Debug", "isEditor", "Editor marker (normally false)");
            return list;
        }

        private static void Add(List<FlagInfo> list, string group, params string[] idsAndDescriptions)
        {
            for (int i = 0; i < idsAndDescriptions.Length; i += 2)
                list.Add(new FlagInfo(idsAndDescriptions[i], group, idsAndDescriptions[i + 1]));
        }
    }
}
