using System;
using HarmonyLib;
using UnityEngine;

namespace DnWSaveReplay.Saves
{
    /// <summary>
    /// The order of the game's levels. LevelFlow is only loaded during gameplay, so the menu uses
    /// a table read from the game files, replaced by the live data once a slot has been played.
    /// </summary>
    internal static class LevelCatalog
    {
        private struct Level
        {
            public string Name;
            public string Dragon;

            public Level(string name, string dragon)
            {
                Name = name;
                Dragon = dragon;
            }
        }

        private const string TableVersion = "12/1/2026_1cbd844d";

        private static readonly Level[] Table =
        {
            new Level("Ryan_1_1 (Tutorial)", "Ryan"),
            new Level("Conrad_1_2", "Conrad"),
            new Level("Alexander_1_3", "Alexander"),
            new Level("Ryan_2_4", "Ryan"),
            new Level("Conrad_2_5", "Conrad"),
            new Level("Alexander_2_6", "Alexander"),
            new Level("Ryan_3_7", "Ryan"),
            new Level("Conrad_3_8", "Conrad"),
            new Level("Alexander_3_9", "Alexander"),
            new Level("Ryan_4_10", "Ryan"),
            new Level("Conrad_4_11", "Conrad"),
            new Level("Alexander_4_12", "Alexander"),
            new Level("Ryan_5_13", "Ryan"),
            new Level("conrad_5", "Conrad"),
            new Level("Alexander_5", "Alexander")
        };

        private static Level[] _live;

        private static Level[] Levels => _live ?? (Application.version == TableVersion ? Table : null);

        /// <summary>Whether the level data, and StorySync's rules, were checked against this game version.</summary>
        public static bool IsVerifiedVersion => Application.version == TableVersion;

        /// <summary>The progress value that means every level is done.</summary>
        public static int Count => (_live ?? Table).Length;

        public static void Capture(LevelFlow flow)
        {
            var levels = (LevelConfiguration[])AccessTools.Field(typeof(LevelFlow), "levels").GetValue(flow);
            var dragonName = AccessTools.Field(typeof(WalkNWashDragonDescriptor), "name");
            var live = new Level[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                WalkNWashDragonDescriptor dragon = flow.GetDragonDescriptor(i);
                live[i] = new Level(levels[i].name, dragon ? (string)dragonName.GetValue(dragon) : null);
            }
            _live = live;
        }

        /// <summary>What loading a save with this progress value leads to.</summary>
        public static string Describe(int progress)
        {
            Level[] levels = Levels;
            if (levels == null)
                return "Level names are unknown for this game version.";
            if (progress >= levels.Length)
                return "Finished - loading goes to the ending";

            Level level = levels[progress];
            string text = $"Next wash: {progress + 1} of {levels.Length}";
            if (!string.IsNullOrEmpty(level.Dragon))
            {
                int visit = 0;
                for (int i = 0; i <= progress; i++)
                {
                    if (string.Equals(levels[i].Dragon, level.Dragon, StringComparison.Ordinal))
                        visit++;
                }
                text += $"  -  {level.Dragon}, visit {visit}";
            }
            return text + $"\n<size=70%>Game name: {level.Name}</size>";
        }
    }
}
