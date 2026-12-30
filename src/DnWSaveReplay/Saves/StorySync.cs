using System;
using System.Collections.Generic;
using System.Linq;

namespace DnWSaveReplay.Saves
{
    internal sealed class ChoiceOption
    {
        public string Text;
        public string Effect;
        public Dictionary<string, bool?> Changes = new Dictionary<string, bool?>(StringComparer.Ordinal);
    }

    internal sealed class Decision
    {
        public string Id;
        public string Title;
        public string Explanation;
        public List<ChoiceOption> Options = new List<ChoiceOption>();
    }

    internal sealed class SyncPlan
    {
        /// <summary>A null value removes the flag (unset).</summary>
        public readonly Dictionary<string, bool?> Changes = new Dictionary<string, bool?>(StringComparer.Ordinal);

        /// <summary>The first decision still waiting for an answer.</summary>
        public Decision Next;

        public readonly List<string> Answers = new List<string>();
        public readonly List<string> KeptChoices = new List<string>();
        public readonly List<string> Undetermined = new List<string>();
    }

    /// <summary>
    /// What the story flags should look like at a level, taken from the game's LevelConfiguration
    /// data, its code and its dialogue script. Levels are progress values: a save with progress N
    /// has completed levels 0 to N-1. Anything not listed here is left as it is.
    /// </summary>
    internal static class StorySync
    {
        public const string Suggested = "suggested_ryan_to_conrad";
        public const string RyanConrad = "ryan_conrad_romanced";
        public const string Ryan = "ryan_romanced";
        public const string Conrad = "conrad_romanced";
        public const string Alexander = "alexander_romanced";

        public const int SuggestLevel = 7;
        public const int RomanceLevel = 9;
        public const int AlexanderLevel = 14;

        private enum Kind
        {
            // Set by the game every time the level starts.
            LevelStart,
            // Set while the level is played or when it ends.
            Completed,
            // Cleared when replaying the level, never set here.
            ClearOnly
        }

        private struct Rule
        {
            public string Id;
            public int Level;
            public Kind Kind;
        }

        private static Rule R(string id, int level, Kind kind = Kind.Completed) => new Rule { Id = id, Level = level, Kind = kind };

        private static readonly Rule[] Rules =
        {
            R("level_1", 0, Kind.LevelStart),
            R("level_1_complete", 0),
            R("has_talked_to_ryan", 0),
            R("level_5", 4, Kind.LevelStart),
            R("MedkitCompleted", 4),
            R("level_5_complete", 4),
            R("level_6_started", 5, Kind.LevelStart),
            R("DeliveredMountFrame", 7, Kind.LevelStart),
            R("HasMountFrame", 7),
            R("BuiltMount", 7),
            R("PlacedMount", 7),
            R("PlacedMountForUse", 7, Kind.ClearOnly),
            R("conrad_jerked_off_3", 7),
            R("conrad_used_mount_3", 7),
            R("has_asked_question", 8, Kind.ClearOnly),
            R("PicnicPlaced", 9),
            R("PicnicCompleted", 9),
            R("DapUpCutscene", 10, Kind.LevelStart),
            R("DapUpCutsceneDone", 10)
        };

        private struct Scene
        {
            public string Route;
            public string Trigger;
            public string Watched;
            public int Level;
        }

        private static readonly Scene[] Scenes =
        {
            new Scene { Route = RyanConrad, Level = 10, Trigger = "ryan_conrad_sex_scene", Watched = "finished_watching_conrad_ryan_sex_scene" },
            new Scene { Route = Ryan, Level = 12, Trigger = "ryan_sex_scene", Watched = "finished_watching_ryan_sex_scene" },
            new Scene { Route = Conrad, Level = 13, Trigger = "conrad_sex_scene", Watched = "finished_watching_conrad_sex_scene" },
            new Scene { Route = Alexander, Level = 14, Trigger = "alexander_sex_scene", Watched = "finished_watching_alexander_sex_scene" }
        };

        private static readonly string[] Romances = { RyanConrad, Ryan, Conrad };

        private static readonly string[] OptionalProps = { "DiscardedShoe", "HasPhoenixFeather" };

        public static bool IsProgression(string id) =>
            Rules.Any(r => r.Id == id) || Scenes.Any(s => s.Trigger == id || s.Watched == id);

        public static bool IsChoice(string id) => id == Suggested || id == Alexander || Romances.Contains(id);

        /// <summary>
        /// Builds the changes for moving a save from one level to another. Answers are option
        /// indexes by decision id; planning stops at the first decision without one.
        /// </summary>
        public static SyncPlan Plan(IDictionary<string, bool> saved, int from, int to, IDictionary<string, int> answers)
        {
            var plan = new SyncPlan();
            var flags = new Dictionary<string, bool>(saved, StringComparer.Ordinal);
            bool On(string id) => flags.TryGetValue(id, out bool value) && value;
            void Set(string id, bool? value)
            {
                if (value == null)
                    flags.Remove(id);
                else
                    flags[id] = value.Value;
            }

            // Returns false when the player still has to answer.
            bool Resolve(Decision decision)
            {
                if (!answers.TryGetValue(decision.Id, out int choice) || choice < 0 || choice >= decision.Options.Count)
                {
                    plan.Next = decision;
                    return false;
                }
                ChoiceOption option = decision.Options[choice];
                foreach (KeyValuePair<string, bool?> change in option.Changes)
                    Set(change.Key, change.Value);
                plan.Answers.Add($"{decision.Title}: {option.Text}");
                return true;
            }

            bool romanceMissing = Romances.Count(On) != 1;

            // The level 7 answer only matters while the picnic choice is still to be made.
            if (to > SuggestLevel && !flags.ContainsKey(Suggested))
            {
                if (to <= RomanceLevel || romanceMissing)
                {
                    if (!Resolve(SuggestDecision()))
                        return plan;
                }
                else
                    plan.Undetermined.Add("Whether Ryan was suggested to Conrad (not recorded, no later effect)");
            }

            if (to > RomanceLevel)
            {
                if (romanceMissing)
                {
                    if (!Resolve(RomanceDecision(On(Suggested), Romances.Where(On).ToArray())))
                        return plan;
                }
            }
            else if (Romances.Any(On))
            {
                if (!Resolve(ReplayDecision("replay_romance", "Picnic romance choice (wash " + (RomanceLevel + 1) + ")",
                        string.Join(" and ", Romances.Where(On).Select(RouteName)), Romances.Where(On))))
                    return plan;
            }

            if (to > AlexanderLevel)
            {
                // Declining records nothing, so only ask if this move passes the level.
                if (from <= AlexanderLevel && On(RyanConrad) && !flags.ContainsKey(Alexander))
                {
                    if (!Resolve(AlexanderDecision()))
                        return plan;
                }
            }
            else if (On(Alexander))
            {
                if (!Resolve(ReplayDecision("replay_alexander", "Alexander choice (wash " + (AlexanderLevel + 1) + ")",
                        RouteName(Alexander), new[] { Alexander })))
                    return plan;
            }

            foreach (Rule rule in Rules)
            {
                if (rule.Level < to)
                {
                    if (rule.Kind != Kind.ClearOnly && !On(rule.Id))
                        Set(rule.Id, true);
                }
                else if ((rule.Level > to || rule.Kind != Kind.LevelStart) && On(rule.Id))
                    Set(rule.Id, null);
            }

            foreach (Scene scene in Scenes)
            {
                if (scene.Level >= to)
                {
                    // A leftover "watched" flag would stop the scene from playing again.
                    foreach (string id in new[] { scene.Trigger, scene.Watched }.Where(On))
                        Set(id, null);
                }
                else if (On(scene.Route) && !On(scene.Trigger))
                {
                    Set(scene.Trigger, true);
                    Set(scene.Watched, true);
                }
            }

            if (to > RomanceLevel && !Romances.Any(On))
                plan.Undetermined.Add("Romance route and its scene (no choice recorded)");
            if (OptionalProps.Any(flags.ContainsKey) || to > SuggestLevel)
                plan.Undetermined.Add("Optional props: DiscardedShoe, HasPhoenixFeather (left as they are)");

            foreach (string id in saved.Keys.Union(flags.Keys))
            {
                bool before = saved.TryGetValue(id, out bool was);
                bool after = flags.TryGetValue(id, out bool now);
                if (before != after || was != now)
                    plan.Changes[id] = after ? now : (bool?)null;
            }
            plan.KeptChoices.AddRange(new[] { Suggested, RyanConrad, Ryan, Conrad, Alexander }
                .Where(id => saved.ContainsKey(id) && !plan.Changes.ContainsKey(id))
                .Where(id => id == Suggested || saved[id])
                .Select(id => id == Suggested
                    ? (saved[id] ? "Suggested Ryan to Conrad" : "Did not suggest Ryan to Conrad")
                    : RouteName(id)));
            return plan;
        }

        /// <summary>Short description of the choices recorded in a save.</summary>
        public static string Choices(IDictionary<string, bool> flags)
        {
            var names = new[] { RyanConrad, Ryan, Conrad, Alexander }
                .Where(id => flags.TryGetValue(id, out bool on) && on)
                .Select(RouteName)
                .ToList();
            return names.Count == 0 ? "no romance recorded" : string.Join(", ", names);
        }

        private static string RouteName(string id)
        {
            switch (id)
            {
                case RyanConrad: return "Ryan + Conrad hookup";
                case Ryan: return "Ryan romance";
                case Conrad: return "Conrad romance";
                case Alexander: return "Alexander romance";
                default: return id;
            }
        }

        private static ChoiceOption Option(string text, string effect, params (string Id, bool? Value)[] changes)
        {
            var option = new ChoiceOption { Text = text, Effect = effect };
            foreach ((string id, bool? value) in changes)
                option.Changes[id] = value;
            return option;
        }

        private static Decision SuggestDecision() => new Decision
        {
            Id = Suggested,
            Title = "Conrad, visit 3 (wash " + (SuggestLevel + 1) + ")",
            Explanation = "Decides which options Ryan's picnic offers.",
            Options =
            {
                Option("\"I know a dragon, Ryan. I could get you two in contact?\"",
                    "Unlocks the Conrad/Ryan hookup or Ryan romance", (Suggested, true)),
                Option("\"I wouldn't mind hanging out...\"", "Unlocks Conrad romance", (Suggested, false)),
                Option("Leave unset", "The game treats it like the second answer")
            }
        };

        private static Decision RomanceDecision(bool suggested, string[] current)
        {
            ChoiceOption Route(string text, string effect, string route)
            {
                ChoiceOption option = Option(text, effect, (route, true));
                foreach (string other in current.Where(r => r != route))
                    option.Changes[other] = null;
                return option;
            }

            var decision = new Decision
            {
                Id = "romance",
                Title = "Ryan's picnic (wash " + (RomanceLevel + 1) + ")",
                Explanation = current.Length > 1
                    ? "This save has more than one of these routes recorded. Pick one, or keep them."
                    : "No romance route is recorded."
            };
            if (suggested)
                decision.Options.Add(Route("\"I know this one red dragon. I think you'd like him!\"",
                    "Hooks up Ryan with Conrad", RyanConrad));
            decision.Options.Add(Route("\"I wouldn't mind... If I was that someone.\"", "Locks in Ryan romance", Ryan));
            if (!suggested)
                decision.Options.Add(Route("\"I don't have anyone off the top of my head.\"", "Locks in Conrad romance", Conrad));
            decision.Options.Add(current.Length > 1
                ? Option("Keep as recorded", "Nothing is changed")
                : Option("Leave unset", "A later visit asks with a plain fallback menu, if one remains"));
            return decision;
        }

        private static Decision AlexanderDecision() => new Decision
        {
            Id = Alexander,
            Title = "Alexander, visit 5 (wash " + (AlexanderLevel + 1) + ")",
            Explanation = "Offered on the Ryan + Conrad route.",
            Options =
            {
                Option("\"I wouldn't mind!\"", "Leads to Alexander romance", (Alexander, true)),
                Option("\"I'm going to be busy tonight. Sorry.\"", "No romance; the game records nothing")
            }
        };

        private static Decision ReplayDecision(string id, string title, string recorded, IEnumerable<string> flags)
        {
            ChoiceOption clear = Option("Clear it and choose again in game", "Recommended");
            foreach (string flag in flags)
                clear.Changes[flag] = null;
            return new Decision
            {
                Id = id,
                Title = title,
                Explanation = $"You will replay this choice. Recorded now: {recorded}.\n" +
                              "If kept, choosing something else in game can leave both recorded.",
                Options = { clear, Option("Keep " + recorded, "Nothing is changed") }
            };
        }
    }
}
