using System;
using System.Collections.Generic;
using System.Linq;
using DnWSaveReplay.Saves;
using TMPro;
using UnityEngine;

namespace DnWSaveReplay.UI
{
    /// <summary>Apply Changes: options, then any story decisions, then a review.</summary>
    internal sealed partial class ProgressEditor
    {
        private const int Choices = 3;

        private GameObject _syncView;
        private TMP_Text _syncHeader;
        private TMP_Text _syncBody;
        private readonly UiButton[] _choiceButtons = new UiButton[Choices];
        private readonly TMP_Text[] _choiceNotes = new TMP_Text[Choices];
        private UiButton _syncToggle;
        private UiButton _stateSource;
        private UiButton _syncNext;
        private UiButton _syncBack;
        private UiButton _syncCancel;

        private bool _synchronize = true;
        private int _target;
        private bool _reviewing;
        private SyncPlan _plan;
        private List<Snapshot> _history = new List<Snapshot>();
        private List<Snapshot> _exact = new List<Snapshot>();
        private int _exactIndex = -1;
        private readonly Dictionary<string, int> _answers = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _answerOrder = new List<string>();

        private bool Synchronizing => _synchronize && LevelCatalog.IsVerifiedVersion;

        private Snapshot Source => Synchronizing && _exactIndex >= 0 ? _exact[_exactIndex] : null;

        private void BuildSync()
        {
            _syncView = UiKit.Stretched("Synchronize", transform).gameObject;
            Transform view = _syncView.transform;

            _syncHeader = UiKit.Label(_style, view, 0f, 320f, 1600f, 200f, 36f);
            _syncBody = UiKit.Label(_style, view, 0f, -30f, 1650f, 500f, 30f);
            for (int i = 0; i < Choices; i++)
            {
                int choice = i;
                float y = 150f - i * 140f;
                _choiceButtons[i] = Button(view, "DnWChoice" + i, "", 0f, y, 0.65f, () => Answer(choice), 6f);
                _choiceNotes[i] = UiKit.Label(_style, view, 0f, y - 62f, 1600f, 40f, 26f);
            }

            _stateSource = Button(view, "DnWStateSource", "", 0f, -80f, 0.65f, () =>
            {
                _exactIndex = _exactIndex + 1 < _exact.Count ? _exactIndex + 1 : -1;
                ShowSyncOptions();
            }, 6f);
            _syncToggle = Button(view, "DnWSyncToggle", "", 0f, -190f, 0.65f, () =>
            {
                _synchronize = !_synchronize;
                ShowSyncOptions();
            }, 6f);

            _syncNext = Button(view, "DnWSyncNext", "", -360f, -350f, 0.75f, Advance, 1.9f);
            _syncBack = Button(view, "DnWSyncBack", "Back", 0f, -350f, 0.75f, StepBack, 1.2f);
            _syncCancel = Button(view, "DnWSyncCancel", "Cancel", 360f, -350f, 0.75f, Cancel, 1.5f);
            _syncView.SetActive(false);
        }

        private void StartApply()
        {
            _target = _pending;
            _exactIndex = -1;
            _answers.Clear();
            _answerOrder.Clear();
            try
            {
                _history = SaveEditor.Snapshots(_document.Slot);
            }
            catch (Exception ex)
            {
                _history = new List<Snapshot>();
                MainMod.Log.Exception(ex, "Listing backups");
            }
            // Only backups of exactly the chosen progress, one for each different story state.
            _exact = _history.Where(s => s.Level == _target)
                .GroupBy(s => string.Join(";", s.Flags.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + f.Value)))
                .Select(g => g.First())
                .ToList();

            ShowView(_syncView, _syncNext);
            ShowSyncOptions();
        }

        private void Layout(bool options, int choices, bool body, string next)
        {
            _syncToggle.Root.gameObject.SetActive(options);
            _stateSource.Root.gameObject.SetActive(options && Synchronizing && _exact.Count > 0);
            for (int i = 0; i < Choices; i++)
            {
                _choiceButtons[i].Root.gameObject.SetActive(i < choices);
                _choiceNotes[i].gameObject.SetActive(i < choices);
            }
            _syncBody.gameObject.SetActive(body);
            _syncBody.rectTransform.anchoredPosition = new Vector2(0f, options ? 90f : -40f);
            _syncBody.rectTransform.sizeDelta = new Vector2(1650f, options ? 230f : 500f);
            _syncNext.Root.gameObject.SetActive(next != null);
            _syncNext.Title.text = next ?? "";
        }

        private void ShowSyncOptions()
        {
            _reviewing = false;
            _plan = null;
            _answers.Clear();
            _answerOrder.Clear();
            Layout(true, 0, true, "Continue");

            int from = _document.Level;
            string warning = _target > from
                ? "Going forward could reveal content you have not seen yet."
                : "You will replay the washes from there.";
            if (_target == 0)
                warning += " The game shows progress 0 as \"New\".";
            _syncHeader.text = $"Change slot {_document.Slot} progress from {from} to {_target}?\n" +
                               $"<size=80%>{warning}{PendingScene()}</size>";

            _syncToggle.Title.text = (Synchronizing ? "[X]" : "[  ]") + " Automatically synchronize progression flags";
            _syncToggle.Enabled = LevelCatalog.IsVerifiedVersion;

            Snapshot source = Source;
            _stateSource.Title.text = source == null
                ? "Story state: calculated"
                : $"Story state: backup of {source.Time:yyyy-MM-dd HH:mm}";

            if (!LevelCatalog.IsVerifiedVersion)
                _syncBody.text = "Synchronizing is off: the flag rules have not been checked against this game version.\n" +
                                 "Only the level number will change.";
            else if (!Synchronizing)
                _syncBody.text = "Only the level number will change. All story flags stay as they are.";
            else if (source != null)
                _syncBody.text = "All story flags are taken from that backup of the same progress.\n" +
                                 $"It records: {StorySync.Choices(source.Flags)}.";
            else
                _syncBody.text = "Progression flags are set to match the new progress. Choices are kept,\n" +
                                 "and you are asked about missing ones." +
                                 (_exact.Count > 0 ? "\nA backup of this exact progress is available under Story state." : "");
        }

        private void Advance()
        {
            if (_reviewing)
                CommitProgress();
            else if (Synchronizing && Source == null)
                ContinuePlan();
            else
                ShowReview();
        }

        private void ContinuePlan()
        {
            _plan = StorySync.Plan(_document.Flags, _document.Level, _target, _answers);
            if (_plan.Next == null)
                ShowReview();
            else
                ShowDecision(_plan.Next);
        }

        private void ShowDecision(Decision decision)
        {
            _reviewing = false;
            Layout(false, decision.Options.Count, false, null);
            _syncHeader.text = $"{decision.Title}\n<size=75%>{decision.Explanation}</size>";
            for (int i = 0; i < decision.Options.Count; i++)
            {
                ChoiceOption option = decision.Options[i];
                _choiceButtons[i].Title.text = option.Text;
                _choiceNotes[i].text = option.Effect + InBackup(option);
            }
            // Nothing is preselected, so a repeated confirm press can't make a choice.
            Focus(_syncBack);
        }

        private string InBackup(ChoiceOption option)
        {
            List<KeyValuePair<string, bool?>> set = option.Changes.Where(c => c.Value != null).ToList();
            if (set.Count == 0)
                return "";
            Snapshot match = _history.FirstOrDefault(s =>
                set.All(c => s.Flags.TryGetValue(c.Key, out bool value) && value == c.Value));
            return match == null ? "" : $"  -  as in your backup of {match.Time:yyyy-MM-dd HH:mm} (progress {match.Level})";
        }

        private void Answer(int choice)
        {
            if (_plan?.Next == null)
                return;
            _answers[_plan.Next.Id] = choice;
            _answerOrder.Add(_plan.Next.Id);
            ContinuePlan();
        }

        private void StepBack()
        {
            if (_answerOrder.Count == 0)
            {
                ShowSyncOptions();
                Focus(_syncNext);
                return;
            }
            string last = _answerOrder[_answerOrder.Count - 1];
            _answerOrder.RemoveAt(_answerOrder.Count - 1);
            _answers.Remove(last);
            ContinuePlan();
        }

        private Dictionary<string, bool?> PlannedChanges()
        {
            Snapshot source = Source;
            if (source == null)
                return Synchronizing
                    ? _plan.Changes
                    : new Dictionary<string, bool?>(StringComparer.Ordinal);

            var changes = new Dictionary<string, bool?>(StringComparer.Ordinal);
            foreach (string id in _document.Flags.Keys.Union(source.Flags.Keys))
            {
                if (_document.TextFlags.Contains(id))
                    continue;
                bool? now = Saved(id);
                bool? then = source.Flags.TryGetValue(id, out bool value) ? value : (bool?)null;
                if (now != then)
                    changes[id] = then;
            }
            return changes;
        }

        private void ShowReview()
        {
            _reviewing = true;
            Layout(false, 0, true, "Apply");
            _syncHeader.text = $"Review: slot {_document.Slot}, progress {_document.Level} to {_target}\n" +
                               "<size=70%>Nothing has been written yet. A backup is made first.</size>";

            Dictionary<string, bool?> changes = PlannedChanges();
            List<string> visible = changes.Keys.Where(id => !FlagCatalog.IsHidden(id)).ToList();
            var lines = new List<string>();

            if (!Synchronizing)
                lines.Add("Only the level number changes. All story flags are kept.");
            else
            {
                if (Source != null)
                    lines.Add($"Story flags come from the backup of {Source.Time:yyyy-MM-dd HH:mm:ss}.");
                Add(lines, "Turned on", visible.Where(id => changes[id] == true));
                Add(lines, "Turned off or removed", visible.Where(id => changes[id] != true));
                if (visible.Count == 0)
                    lines.Add("No story flags need to change.");

                if (Source == null)
                {
                    if (_plan.Answers.Count > 0)
                        lines.Add("Your decisions:\n" + string.Join("\n", _plan.Answers));
                    Add(lines, "Choices kept", _plan.KeptChoices);
                    Add(lines, "Can't be determined", _plan.Undetermined);
                }

                List<string> untouched = _document.Flags.Keys.Concat(_document.TextFlags)
                    .Where(id => !FlagCatalog.IsHidden(id) && !changes.ContainsKey(id)).Distinct().ToList();
                List<string> unmanaged = untouched
                    .Where(id => !StorySync.IsProgression(id) && !StorySync.IsChoice(id)).ToList();
                lines.Add($"Preserved: {untouched.Count} flags, {unmanaged.Count} of them not managed by synchronizing.");
            }

            if (_flagChanges.Count > 0)
                lines.Add("Your unapplied edits under Story Flags are not included.");
            _syncBody.text = string.Join("\n", lines);
            Focus(_syncBack);
        }

        private static void Add(List<string> lines, string title, IEnumerable<string> items)
        {
            List<string> list = items.ToList();
            if (list.Count > 0)
                lines.Add($"{title} ({list.Count}): {string.Join(", ", list)}");
        }

        private void CommitProgress()
        {
            EditResult result = SaveEditor.SetProgress(_document, _target, PlannedChanges());
            Load(_document.Slot);
            if (!result.Success)
            {
                _pending = _target;
                RefreshMain();
            }
            // Manual edits that now match the save are no longer changes.
            foreach (string id in _flagChanges.Keys.Where(id => _flagChanges[id] == Saved(id)).ToList())
                _flagChanges.Remove(id);
            ShowView(_main, _plus);
            Report(result);
        }
    }
}
