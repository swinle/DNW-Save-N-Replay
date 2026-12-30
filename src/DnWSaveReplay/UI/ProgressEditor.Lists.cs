using System;
using System.Collections.Generic;
using System.Linq;
using DnWSaveReplay.Saves;
using TMPro;
using UnityEngine;

namespace DnWSaveReplay.UI
{
    /// <summary>The story flag and backup lists.</summary>
    internal sealed partial class ProgressEditor
    {
        private const int Rows = 7;
        private const float FirstRow = 250f;
        private const float RowStep = 66f;

        private GameObject _flagsView;
        private TMP_InputField _search;
        private UiButton _group;
        private UiButton _applyFlags;
        private UiButton _discardFlags;
        private UiButton _flagsBack;
        private readonly TMP_Text[] _flagLabels = new TMP_Text[Rows];
        private readonly UiButton[] _flagStates = new UiButton[Rows];
        private Pager _flagPager;
        private List<FlagInfo> _flags = new List<FlagInfo>();
        private int _groupIndex = -1;
        private readonly Dictionary<string, bool?> _flagChanges = new Dictionary<string, bool?>(StringComparer.Ordinal);

        private GameObject _snapshotView;
        private UiButton _snapshotsBack;
        private TMP_Text _snapshotHeader;
        private readonly TMP_Text[] _snapshotLabels = new TMP_Text[Rows];
        private readonly UiButton[] _snapshotButtons = new UiButton[Rows];
        private Pager _snapshotPager;
        private List<Snapshot> _snapshots = new List<Snapshot>();

        private UiButton _viewBack => _view == _flagsView ? _flagsBack : _snapshotsBack;

        private sealed class Pager
        {
            public int Page;
            public UiButton Previous;
            public UiButton Next;
            public TMP_Text Label;

            public void Show(int items)
            {
                int pages = Math.Max(1, (items + Rows - 1) / Rows);
                Page = Mathf.Clamp(Page, 0, pages - 1);
                Previous.Enabled = Page > 0;
                Next.Enabled = Page < pages - 1;
                Label.text = $"PAGE {Page + 1} / {pages}";
            }
        }

        private Pager BuildPager(Transform parent, Action refresh)
        {
            var pager = new Pager();
            pager.Previous = Button(parent, "DnWListPrevious", "<", -200f, -235f, 0.5f, () => Turn(pager, -1, refresh));
            pager.Label = UiKit.Label(_style, parent, 0f, -235f, 220f, 50f, 30f);
            pager.Next = Button(parent, "DnWListNext", ">", 200f, -235f, 0.5f, () => Turn(pager, 1, refresh));
            return pager;
        }

        private void Turn(Pager pager, int direction, Action refresh)
        {
            pager.Page += direction;
            refresh();
            UiButton pressed = direction < 0 ? pager.Previous : pager.Next;
            if (!pressed.Enabled)
                Focus(direction < 0 ? pager.Next : pager.Previous);
        }

        private void BuildFlags()
        {
            _flagsView = UiKit.Stretched("Flags", transform).gameObject;
            Transform view = _flagsView.transform;

            UiKit.Label(_style, view, 0f, 400f, 1600f, 60f, 28f).text =
                "Advanced. Unset removes the flag, so the game uses its default. Wrong combinations can repeat or skip story.";
            _search = UiKit.SearchField(_style, view, -260f, 325f, 700f, "Search flags...", _ =>
            {
                _flagPager.Page = 0;
                RefreshFlags();
            });
            _group = Button(view, "DnWGroup", "", 420f, 325f, 0.75f, () =>
            {
                _groupIndex = _groupIndex + 1 < FlagCatalog.Groups.Length ? _groupIndex + 1 : -1;
                _flagPager.Page = 0;
                RefreshFlags();
            }, 2.4f);

            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                float y = FirstRow - i * RowStep;
                _flagLabels[i] = UiKit.Label(_style, view, -200f, y, 1100f, 62f, 30f, TextAlignmentOptions.Left);
                _flagStates[i] = Button(view, "DnWFlag" + i, "", 520f, y, 0.55f, () => CycleFlag(row), 1.5f);
            }

            _flagPager = BuildPager(view, RefreshFlags);
            _applyFlags = Button(view, "DnWApplyFlags", "Apply Flags", -360f, -350f, 0.75f, ConfirmFlags, 2.1f);
            _discardFlags = Button(view, "DnWDiscardFlags", "Discard", 0f, -350f, 0.75f, () =>
            {
                _flagChanges.Clear();
                RefreshFlags();
                Focus(_flagsBack);
            }, 1.7f);
            _flagsBack = Button(view, "DnWFlagsBack", "Back", 360f, -350f, 0.75f, Cancel, 1.2f);
            _flagsView.SetActive(false);
        }

        private void ShowFlags()
        {
            _flagPager.Page = 0;
            ShowView(_flagsView, _group);
            RefreshFlags();
        }

        private IEnumerable<FlagInfo> KnownAndSavedFlags()
        {
            var known = new HashSet<string>(FlagCatalog.All.Select(f => f.Id), StringComparer.Ordinal);
            IEnumerable<FlagInfo> unknown = _document.Flags.Keys.Concat(_document.TextFlags)
                .Where(id => !known.Contains(id) && !FlagCatalog.IsHidden(id))
                .Distinct()
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .Select(id => new FlagInfo(id, FlagCatalog.Other, "Found in this save"));
            return FlagCatalog.All.Concat(unknown);
        }

        private void RefreshFlags()
        {
            string group = _groupIndex < 0 ? null : FlagCatalog.Groups[_groupIndex];
            string query = _search.text.Trim();
            _flags = KnownAndSavedFlags()
                .Where(f => group == null || f.Group == group)
                .Where(f => query.Length == 0 || new[] { f.Id, f.Group, f.Description }
                    .Any(s => s.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();

            _group.Title.text = group ?? "All groups";
            _flagPager.Show(_flags.Count);

            for (int i = 0; i < Rows; i++)
            {
                int index = _flagPager.Page * Rows + i;
                bool used = index < _flags.Count;
                _flagLabels[i].gameObject.SetActive(used);
                _flagStates[i].Root.gameObject.SetActive(used);
                if (!used)
                    continue;

                FlagInfo flag = _flags[index];
                bool changed = _flagChanges.ContainsKey(flag.Id);
                bool text = _document.TextFlags.Contains(flag.Id);
                _flagLabels[i].text = $"{flag.Id}{(changed ? "  *" : "")}\n<size=75%>{flag.Group}: {flag.Description}</size>";
                _flagLabels[i].color = changed ? new Color(1f, 0.85f, 0.35f) : Color.white;
                _flagStates[i].Title.text = text ? "Text" : StateName(State(flag.Id));
                _flagStates[i].Enabled = !text;
            }

            _applyFlags.Enabled = _flagChanges.Count > 0;
            _discardFlags.Enabled = _flagChanges.Count > 0;
        }

        private bool? Saved(string id) => _document.Flags.TryGetValue(id, out bool value) ? value : (bool?)null;

        private bool? State(string id) => _flagChanges.TryGetValue(id, out bool? value) ? value : Saved(id);

        private static string StateName(bool? state) => state == null ? "Unset" : state.Value ? "True" : "False";

        private void CycleFlag(int row)
        {
            string id = _flags[_flagPager.Page * Rows + row].Id;
            bool? current = State(id);
            bool? next = current == null ? true : current.Value ? false : (bool?)null;
            if (next == Saved(id))
                _flagChanges.Remove(id);
            else
                _flagChanges[id] = next;
            _status.text = "";
            RefreshFlags();
        }

        private void ConfirmFlags()
        {
            var lines = _flagChanges.Take(8).Select(c => $"{c.Key}: {StateName(Saved(c.Key))} -> {StateName(c.Value)}").ToList();
            if (_flagChanges.Count > lines.Count)
                lines.Add($"...and {_flagChanges.Count - lines.Count} more");

            Ask($"Change these story flags in slot {_document.Slot}?\n\n{string.Join("\n", lines)}\n\nA backup is made first.", () =>
            {
                EditResult result = SaveEditor.SetFlags(_document, _flagChanges);
                if (result.Success)
                    _flagChanges.Clear();
                Load(_document.Slot);
                RefreshFlags();
                Focus(_flagsBack);
                Report(result);
            });
        }

        private void BuildSnapshots()
        {
            _snapshotView = UiKit.Stretched("Backups", transform).gameObject;
            Transform view = _snapshotView.transform;

            _snapshotHeader = UiKit.Label(_style, view, 0f, 350f, 1600f, 110f, 32f);
            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                float y = FirstRow - i * RowStep;
                _snapshotLabels[i] = UiKit.Label(_style, view, -200f, y, 1100f, 62f, 32f, TextAlignmentOptions.Left);
                _snapshotButtons[i] = Button(view, "DnWSnapshot" + i, "Restore", 520f, y, 0.55f, () => ConfirmRestore(row), 1.7f);
            }

            _snapshotPager = BuildPager(view, RefreshSnapshots);
            _snapshotsBack = Button(view, "DnWSnapshotsBack", "Back", 0f, -350f, 0.75f, Cancel, 1.2f);
            _snapshotView.SetActive(false);
        }

        private void ShowSnapshots()
        {
            _snapshotPager.Page = 0;
            ShowView(_snapshotView, _snapshotsBack);
            LoadSnapshots();
        }

        private void LoadSnapshots()
        {
            try
            {
                _snapshots = SaveEditor.Snapshots(_document.Slot);
            }
            catch (Exception ex)
            {
                _snapshots = new List<Snapshot>();
                Report(EditResult.Fail("Could not list backups: " + ex.Message));
            }
            RefreshSnapshots();
        }

        private void RefreshSnapshots()
        {
            _snapshotHeader.text = _snapshots.Count == 0
                ? $"Slot {_document.Slot} has no backups yet. They are made before every save, deletion and edit."
                : $"Backups of slot {_document.Slot}, newest first. The newest of each progress is kept.\n" +
                  "Restoring replaces the whole save, progress and story flags included.";
            _snapshotPager.Show(_snapshots.Count);

            for (int i = 0; i < Rows; i++)
            {
                int index = _snapshotPager.Page * Rows + i;
                bool used = index < _snapshots.Count;
                _snapshotLabels[i].gameObject.SetActive(used);
                _snapshotButtons[i].Root.gameObject.SetActive(used);
                if (!used)
                    continue;

                Snapshot snapshot = _snapshots[index];
                bool current = _document.Bytes != null && snapshot.Bytes.SequenceEqual(_document.Bytes);
                _snapshotLabels[i].text =
                    $"{snapshot.Time:yyyy-MM-dd HH:mm}   progress {snapshot.Level}  -  {Summary(snapshot.Level)}\n" +
                    $"<size=75%>{Reason(snapshot.Reason)}, {StorySync.Choices(snapshot.Flags)}" +
                    $"{(snapshot.CurrentFormat ? "" : ", old save format")}</size>";
                _snapshotButtons[i].Title.text = current ? "Current" : "Restore";
                _snapshotButtons[i].Enabled = !current;
            }
        }

        private static string Reason(string reason)
        {
            switch (reason)
            {
                case "write": return "before a game save";
                case "delete": return "before deletion";
                case "edit": return "before an edit";
                case "restore": return "before a restore";
                default: return reason;
            }
        }

        private void ConfirmRestore(int row)
        {
            Snapshot snapshot = _snapshots[_snapshotPager.Page * Rows + row];
            Ask($"Replace slot {_document.Slot} with the backup from {snapshot.Time:yyyy-MM-dd HH:mm:ss} " +
                $"(progress {snapshot.Level})?\n\nProgress and story flags made after that point are replaced.\n" +
                "The current save is backed up first.", () =>
            {
                EditResult result = SaveEditor.Restore(_document, snapshot);
                _flagChanges.Clear();
                Load(_document.Slot);
                LoadSnapshots();
                Focus(_snapshotsBack);
                Report(result);
            });
        }
    }
}
