using System;
using System.Collections.Generic;
using System.Linq;
using DnWSaveReplay.Saves;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DnWSaveReplay.UI
{
    /// <summary>
    /// Overlay on the save slot screen for changing a slot's progress, story flags, or restoring
    /// a backup. No game session is running there, so nothing can overwrite an edit.
    /// </summary>
    internal sealed partial class ProgressEditor : MonoBehaviour
    {
        private static readonly Color Good = new Color(0.6f, 1f, 0.6f);
        private static readonly Color Bad = new Color(1f, 0.55f, 0.5f);

        private Transform _buttonTemplate;
        private TMP_Text _style;
        private CanvasGroup _menuGroup;
        private Action _closed;

        private GameObject _main;
        private GameObject _confirm;
        private GameObject _view;
        private TMP_Text _status;

        private TMP_Text _slotLabel;
        private TMP_Text _info;
        private TMP_Text _value;
        private TMP_Text _description;
        private UiButton _minus;
        private UiButton _plus;
        private UiButton _apply;
        private UiButton _restoreButton;
        private UiButton _flagsButton;

        private TMP_Text _confirmText;
        private UiButton _confirmYes;
        private UiButton _confirmNo;
        private Action _confirmed;

        private SaveDocument _document;
        private int _pending;
        private Selectable _focus;

        public static ProgressEditor Active { get; private set; }

        public static void Open(Transform buttonTemplate, TMP_Text style, int slot, Action closed)
        {
            if (Active)
                return;
            // Editing under a running game would be undone by its next save.
            if (FindAnyObjectByType<WalkNWashSceneState>())
            {
                Notice.Show("Return to the title screen before editing saves.", 6f);
                return;
            }

            Transform container = buttonTemplate.parent;
            RectTransform root = UiKit.Stretched("DnWProgressEditor", container.parent);
            var shade = root.gameObject.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, 0.95f);

            var editor = root.gameObject.AddComponent<ProgressEditor>();
            editor._buttonTemplate = buttonTemplate;
            editor._style = style;
            editor._closed = closed;
            editor._menuGroup = container.GetComponent<CanvasGroup>();
            if (!editor._menuGroup)
                editor._menuGroup = container.gameObject.AddComponent<CanvasGroup>();

            try
            {
                editor.Build();
                editor.SetMenuVisible(false);
                Active = editor;
                editor.SelectSlot(slot);
            }
            catch (Exception ex)
            {
                MainMod.Log.Exception(ex, "Opening the progress editor");
                editor.Close();
                Notice.Show("The progress editor could not be opened. See ModLoader.log.", 8f);
            }
        }

        /// <summary>Escape, or B on a controller.</summary>
        public void Cancel()
        {
            if (_search && _search.isFocused)
                _search.DeactivateInputField();
            else if (_confirm.activeSelf)
                CloseConfirm();
            else if (_view != _main)
                ShowView(_main, _apply.Enabled ? _apply : _plus);
            else
                TryClose();
        }

        private void Build()
        {
            UiKit.Label(_style, transform, 0f, 470f, 1200f, 70f, 56f).text = "Save Progress Editor";
            _status = UiKit.Label(_style, transform, 0f, -475f, 1700f, 60f, 34f);

            _main = UiKit.Stretched("Main", transform).gameObject;
            Transform main = _main.transform;

            Button(main, "DnWSlotDown", "<", -260f, 360f, 0.6f, () => StepSlot(-1));
            _slotLabel = UiKit.Label(_style, main, 0f, 360f, 300f, 70f, 52f);
            Button(main, "DnWSlotUp", ">", 260f, 360f, 0.6f, () => StepSlot(1));
            _info = UiKit.Label(_style, main, 0f, 265f, 1500f, 100f, 34f);

            _minus = Button(main, "DnWLevelDown", "-", -260f, 120f, 0.8f, () => StepLevel(-1));
            _value = UiKit.Label(_style, main, 0f, 120f, 260f, 120f, 100f);
            _plus = Button(main, "DnWLevelUp", "+", 260f, 120f, 0.8f, () => StepLevel(1));
            _description = UiKit.Label(_style, main, 0f, 0f, 1500f, 100f, 40f);

            UiKit.Label(_style, main, 0f, -100f, 1600f, 80f, 28f).text =
                "Apply Changes can also set the progression story flags to match. You review everything first.\n" +
                "The change takes effect when you load the slot from the save screen.";

            _apply = Button(main, "DnWApply", "Apply Changes", 0f, -210f, 0.9f, StartApply, 2.2f);
            _restoreButton = Button(main, "DnWRestore", "Restore Backup", -260f, -320f, 0.75f, ShowSnapshots, 2.3f);
            _flagsButton = Button(main, "DnWFlags", "Story Flags", 260f, -320f, 0.75f, ShowFlags, 2.3f);
            Button(main, "DnWBack", "Back", 0f, -405f, 0.65f, TryClose, 1.2f);

            BuildFlags();
            BuildSnapshots();
            BuildSync();
            BuildConfirm();
        }

        private UiButton Button(Transform parent, string name, string text, float x, float y, float scale, Action clicked,
            float stretch = 1f) =>
            UiButton.Create(_buttonTemplate, parent, name, text, x, y, scale, clicked, stretch);

        private void BuildConfirm()
        {
            _confirm = UiKit.Stretched("Confirm", transform).gameObject;
            _confirmText = UiKit.Label(_style, _confirm.transform, 0f, 80f, 1400f, 420f, 40f);
            _confirmYes = Button(_confirm.transform, "DnWConfirmYes", "Confirm", -220f, -230f, 0.85f, () =>
            {
                Action action = _confirmed;
                CloseConfirm();
                action();
            }, 1.7f);
            _confirmNo = Button(_confirm.transform, "DnWConfirmNo", "Cancel", 220f, -230f, 0.85f, CloseConfirm, 1.7f);
            _confirm.SetActive(false);
        }

        private void Ask(string message, Action confirmed)
        {
            _confirmed = confirmed;
            _confirmText.text = message;
            _status.text = "";
            _view.SetActive(false);
            _confirm.SetActive(true);
            Focus(_confirmNo);
        }

        private void CloseConfirm()
        {
            _confirm.SetActive(false);
            _view.SetActive(true);
            Focus(_view == _main ? _plus : _viewBack);
        }

        private void ShowView(GameObject view, UiButton focus)
        {
            _main.SetActive(view == _main);
            _flagsView.SetActive(view == _flagsView);
            _snapshotView.SetActive(view == _snapshotView);
            _syncView.SetActive(view == _syncView);
            _view = view;
            _status.text = "";
            Focus(focus);
        }

        private void Focus(UiButton button)
        {
            _focus = button.Enabled
                ? button.Button
                : _view.GetComponentsInChildren<Button>().First(b => b.interactable);
            EventSystem.current?.SetSelectedGameObject(_focus.gameObject);
        }

        private void Report(EditResult result)
        {
            if (result.Success)
                MainMod.Log.Info(result.Message);
            else
                MainMod.Log.Error(result.Message);
            _status.color = result.Success ? Good : Bad;
            _status.text = result.Message;
        }

        private void SelectSlot(int slot)
        {
            _flagChanges.Clear();
            Load(slot);
            ShowView(_main, _document.State == SlotState.Saved ? _plus : _restoreButton);
        }

        private void Load(int slot)
        {
            _document = SaveEditor.Open(slot);
            _pending = _document.Level;
            if (_document.State == SlotState.Unreadable)
                MainMod.Log.Warning($"Slot {slot} is unreadable: {_document.Error}");
            RefreshMain();
        }

        private void StepSlot(int direction)
        {
            int count = MainMod.MaxSlots;
            int slot = (_document.Slot - 1 + direction + count) % count + 1;
            Button pressed = EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
            Action move = () =>
            {
                SelectSlot(slot);
                if (pressed)
                    EventSystem.current.SetSelectedGameObject(pressed.gameObject);
            };
            if (_flagChanges.Count > 0)
                Ask("Discard the story flag changes you have not applied?", move);
            else
                move();
        }

        private int Highest => Math.Max(LevelCatalog.Count, _document.Level);

        private void StepLevel(int direction)
        {
            _pending = Mathf.Clamp(_pending + direction, 0, Highest);
            _status.text = "";
            RefreshMain();
            if (!_minus.Enabled || !_plus.Enabled)
                Focus(_minus.Enabled ? _minus : _plus);
        }

        private void RefreshMain()
        {
            bool saved = _document.State == SlotState.Saved;
            _slotLabel.text = "Slot " + _document.Slot;
            _info.text = saved
                ? $"Saved progress: {_document.Level}  -  readable\n{Summary(_document.Level)}"
                : _document.State == SlotState.Empty
                    ? "This slot has no save."
                    : "This save file can't be read and will not be edited.\nRestore Backup can replace it.";
            _info.color = _document.State == SlotState.Unreadable ? Bad : Color.white;

            _value.text = saved ? _pending.ToString() : "-";
            _value.color = saved && _pending != _document.Level ? new Color(1f, 0.85f, 0.35f) : Color.white;
            _description.text = saved ? LevelCatalog.Describe(_pending) : "";

            _minus.Enabled = saved && _pending > 0;
            _plus.Enabled = saved && _pending < Highest;
            _apply.Enabled = saved && _pending != _document.Level;
            _flagsButton.Enabled = saved;
        }

        private static string Summary(int level)
        {
            string text = LevelCatalog.Describe(level);
            int detail = text.IndexOf('\n');
            return detail < 0 ? text : text.Substring(0, detail);
        }

        // The game plays a triggered but unwatched scene as soon as the slot is loaded.
        private string PendingScene()
        {
            bool Pending(string trigger, string watched) =>
                _document.Flags.TryGetValue(trigger, out bool on) && on
                && !(_document.Flags.TryGetValue(watched, out bool seen) && seen);

            return Pending("ryan_conrad_sex_scene", "finished_watching_conrad_ryan_sex_scene")
                   || Pending("conrad_sex_scene", "finished_watching_conrad_sex_scene")
                   || Pending("ryan_sex_scene", "finished_watching_ryan_sex_scene")
                   || Pending("alexander_sex_scene", "finished_watching_alexander_sex_scene")
                ? "\nThis save has a scene waiting, which will play first when loaded."
                : "";
        }

        private void TryClose()
        {
            if (_flagChanges.Count > 0 || (_document != null && _document.State == SlotState.Saved && _pending != _document.Level))
                Ask("Leave without applying your changes?", Close);
            else
                Close();
        }

        private void Close()
        {
            SetMenuVisible(true);
            Active = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            _closed?.Invoke();
        }

        private void SetMenuVisible(bool visible)
        {
            _menuGroup.alpha = visible ? 1f : 0f;
            _menuGroup.interactable = visible;
            _menuGroup.blocksRaycasts = visible;
        }

        private void Update()
        {
            // The menu moved on without us.
            if (!_menuGroup.gameObject.activeInHierarchy)
            {
                Close();
                return;
            }

            if (_search)
            {
                // Arrow keys and WASD must not move the selection away while typing.
                Navigation.Mode mode = _search.isFocused ? Navigation.Mode.None : Navigation.Mode.Automatic;
                if (_search.navigation.mode != mode)
                    _search.navigation = new Navigation { mode = mode };
            }

            // Clicking the background clears the selection, which would strand a controller.
            EventSystem events = EventSystem.current;
            if (events && !events.alreadySelecting && !events.currentSelectedGameObject && _focus && _focus.isActiveAndEnabled)
                events.SetSelectedGameObject(_focus.gameObject);
        }

        private void OnDestroy()
        {
            if (Active == this)
                Active = null;
        }
    }
}
