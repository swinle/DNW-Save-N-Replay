using System;
using System.Linq;
using DnWSaveReplay.Saves;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DnWSaveReplay.UI
{
    /// <summary>
    /// Turns the three entries of the original save screen into a window onto any number of
    /// slots. The entries never move; only the slot number each one stands for changes.
    /// </summary>
    internal sealed class SaveSlotPager : MonoBehaviour
    {
        private const float RowHeight = -285f;
        private const float ArrowOffset = 180f;
        private const float ArrowScale = 0.6f;
        private const float EditRowHeight = -400f;

        // Survives leaving the screen, deleting a save and scene reloads.
        private static int _rememberedPage = -1;

        private readonly Button[] _slots = new Button[SaveSlots.PerPage];
        private readonly Button[] _deletes = new Button[SaveSlots.PerPage];
        private readonly TMP_Text[] _titles = new TMP_Text[SaveSlots.PerPage];
        private readonly TMP_Text[] _progress = new TMP_Text[SaveSlots.PerPage];
        private Button _quit;
        private Button _previous;
        private Button _next;
        private TMP_Text _pageLabel;
        private UiButton _edit;

        public static SaveSlotPager For(MenuSlotsLoad menu)
        {
            var pager = menu.GetComponent<SaveSlotPager>();
            if (!pager)
            {
                pager = menu.gameObject.AddComponent<SaveSlotPager>();
                pager.Build(menu);
            }
            return pager;
        }

        private static int Page
        {
            get
            {
                if (_rememberedPage < 0)
                    _rememberedPage = Math.Max(0, SaveManager.GetCurrentSaveSlot() - 1) / SaveSlots.PerPage;
                return _rememberedPage = Mathf.Clamp(_rememberedPage, 0, SaveSlots.PageCount - 1);
            }
            set => _rememberedPage = Mathf.Clamp(value, 0, SaveSlots.PageCount - 1);
        }

        /// <summary>Slot number shown at a screen position (0-2) on the current page.</summary>
        private static int SlotAt(int position) => Page * SaveSlots.PerPage + position + 1;

        public void Show()
        {
            Notice.HidePrompt();
            Refresh();
        }

        /// <summary>Returns null for intents that are not about a slot.</summary>
        public MenuResponse HandleSlotIntent(string intent)
        {
            bool delete = intent.StartsWith("DeleteSlot", StringComparison.Ordinal);
            if (!delete && !intent.StartsWith("LoadSlot", StringComparison.Ordinal))
                return null;
            if (!int.TryParse(intent.Substring(delete ? 10 : 8), out int number) || number < 1 || number > SaveSlots.PerPage)
                return null;

            int slot = SlotAt(number - 1);
            if (slot > MainMod.MaxSlots)
                return new MenuResponseHandled();

            if (!delete && SaveSlots.Inspect(slot).State == SlotState.Unreadable)
            {
                Notice.ShowUnreadable(slot);
                return new MenuResponseHandled();
            }

            // Same transitions as the original MenuSlotsLoad.OnEvent, with the real slot number.
            SaveManager.SetSaveSlot(slot);
            MainMod.Log.Info($"{(delete ? "Asked to delete" : "Loading")} slot {slot}.");
            if (delete)
            {
                Notice.ShowPrompt($"Slot {slot}");
                return new MenuResponseTransition("Menu_DeleteSave", "Delete Save?", new MenuTransitionDataLevelLoad("PlayGame"));
            }
            return new MenuResponseTransition("Menu_Main", "Time to play!", new MenuTransitionDataLevelLoad("PlayGame"));
        }

        private void Build(MenuSlotsLoad menu)
        {
            for (int i = 0; i < SaveSlots.PerPage; i++)
            {
                string prefix = "slot" + (i + 1);
                _slots[i] = Field<Button>(menu, prefix + "Button");
                _deletes[i] = Field<Button>(menu, prefix + "DeleteButton");
                _progress[i] = Field<TMP_Text>(menu, prefix + "Progress");
                _titles[i] = _slots[i].transform.Find("Images/Title").GetComponent<TMP_Text>();
                _titles[i].enableAutoSizing = true;
                _titles[i].fontSizeMin = 24f;
                _titles[i].fontSizeMax = _titles[i].fontSize;
                _titles[i].textWrappingMode = TextWrappingModes.NoWrap;
            }
            _quit = Field<Button>(menu, "backButton");

            // Quit sits in a wrapper object; its parent is the menu's full-screen container.
            Transform quitWrapper = _quit.transform.parent;
            Transform container = quitWrapper.parent;

            TMP_Text hint = container.Find("MenuButtonPrompts/Container/Navigate/Label").GetComponent<TMP_Text>();
            Notice.UseStyleOf(hint);

            _previous = CreateArrow(quitWrapper, "DnWPrevPage", "<", -1, "MenuButtons0013", "MenuButtons0014");
            _next = CreateArrow(quitWrapper, "DnWNextPage", ">", 1, null, null);

            _pageLabel = Instantiate(hint.gameObject, container, false).GetComponent<TMP_Text>();
            _pageLabel.name = "DnWPageLabel";
            _pageLabel.alignment = TextAlignmentOptions.Center;
            _pageLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _pageLabel.enableAutoSizing = true;
            _pageLabel.fontSizeMin = 20f;
            _pageLabel.fontSizeMax = 36f;
            Place((RectTransform)_pageLabel.transform, 0f, new Vector2(220f, 70f));

            _edit = UiButton.Create(quitWrapper, container, "DnWEditProgress", "Edit Progress", 0f, EditRowHeight, 0.7f,
                () => ProgressEditor.Open(quitWrapper, hint, SlotAt(0),                 OnEditorClosed), 2.3f);
        }

        private void OnEditorClosed()
        {
            // The screen may already be gone, e.g. during a scene change.
            if (!_edit.Button || !_edit.Button.gameObject.activeInHierarchy)
                return;
            Refresh();
            EventSystem.current?.SetSelectedGameObject(_edit.Button.gameObject);
        }

        private static T Field<T>(MenuSlotsLoad menu, string name) where T : class =>
            AccessTools.Field(typeof(MenuSlotsLoad), name)?.GetValue(menu) as T
            ?? throw new MissingFieldException("MenuSlotsLoad." + name);

        private static void Place(RectTransform rect, float x, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, RowHeight);
            rect.sizeDelta = size;
        }

        // The arrows are copies of the game's Quit button, so they inherit its animator,
        // click sound, hover selection and pointing hand.
        private Button CreateArrow(Transform template, string name, string symbol, int direction,
            string sprite, string hoverSprite)
        {
            var wrapper = (RectTransform)Instantiate(template.gameObject, template.parent, false).transform;
            wrapper.name = name;
            Place(wrapper, direction * ArrowOffset, wrapper.sizeDelta);
            wrapper.localScale = new Vector3(ArrowScale, ArrowScale, 1f);
            wrapper.gameObject.AddComponent<CanvasGroup>();

            var button = wrapper.GetComponentInChildren<Button>(true);
            // The name is the menu intent; it must not stay "Quit".
            button.name = name;
            button.onClick.AddListener(() => TurnPage(direction));

            SetSprite(button.transform, "Images/DefaultImage", sprite);
            SetSprite(button.transform, "Images/HoverImage", hoverSprite);

            var title = button.transform.Find("Images/Title").GetComponent<TMP_Text>();
            title.text = symbol;
            title.enableAutoSizing = false;
            title.fontSize = 72f;
            title.alignment = TextAlignmentOptions.Center;
            title.rectTransform.anchoredPosition = Vector2.zero;

            // Point the hand outwards on the left arrow so it does not cover the page number.
            Transform pointer = button.transform.Find("PointTarget");
            if (direction < 0 && pointer)
            {
                var rect = (RectTransform)pointer;
                rect.anchoredPosition = new Vector2(-rect.anchoredPosition.x, rect.anchoredPosition.y);
                rect.localScale = new Vector3(-1f, 1f, 1f);
            }
            return button;
        }

        private static void SetSprite(Transform button, string path, string spriteName)
        {
            if (spriteName == null)
                return;
            Sprite sprite = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == spriteName);
            if (sprite)
                button.Find(path).GetComponent<Image>().sprite = sprite;
        }

        private void TurnPage(int direction)
        {
            Page += direction;
            Refresh();

            // Keep controller focus on the arrow, unless this page turn disabled it.
            Button pressed = direction < 0 ? _previous : _next;
            Button other = direction < 0 ? _next : _previous;
            Button focus = pressed.interactable ? pressed : other.interactable ? other : _slots[0];
            EventSystem.current?.SetSelectedGameObject(focus.gameObject);
        }

        private void Refresh()
        {
            int lowest = 0;
            for (int i = 0; i < SaveSlots.PerPage; i++)
            {
                int slot = SlotAt(i);
                bool exists = slot <= MainMod.MaxSlots;
                _slots[i].gameObject.SetActive(exists);
                if (!exists)
                {
                    _deletes[i].gameObject.SetActive(false);
                    continue;
                }

                lowest = i;
                SlotInfo info = SaveSlots.Inspect(slot);
                if (info.State == SlotState.Unreadable)
                    MainMod.Log.Warning($"Slot {slot} is unreadable: {info.Error}");

                _titles[i].text = "Slot " + slot;
                _progress[i].text = info.State == SlotState.Unreadable ? "Error"
                    : info.HasData ? $"{info.Level} / 14"
                    : "New";
                _deletes[i].gameObject.SetActive(info.HasData);
            }

            SetEnabled(_previous, Page > 0);
            SetEnabled(_next, Page < SaveSlots.PageCount - 1);
            _pageLabel.text = $"PAGE {Page + 1} / {SaveSlots.PageCount}";
            WireNavigation(lowest);
        }

        private static void SetEnabled(Button arrow, bool enabled)
        {
            var group = arrow.transform.parent.GetComponent<CanvasGroup>();
            group.alpha = enabled ? 1f : 0.4f;
            group.blocksRaycasts = enabled;
            arrow.interactable = enabled;
        }

        // The game wires controller/keyboard navigation explicitly, so the arrow row has to be
        // inserted between the lowest slot and the Quit button by hand, with "Edit Progress".
        private void WireNavigation(int lowest)
        {
            Button forward = _next.interactable ? _next : _previous.interactable ? _previous : null;
            Button below = forward ? forward : _edit.Button;

            for (int i = 0; i < SaveSlots.PerPage; i++)
            {
                Selectable slotDown = i < lowest ? _slots[i + 1] : below;
                SetVertical(_slots[i], null, slotDown);
                Selectable deleteDown = i >= lowest ? below
                    : _deletes[i + 1].gameObject.activeSelf ? _deletes[i + 1] : _slots[i + 1];
                SetVertical(_deletes[i], null, deleteDown);
            }

            SetVertical(_quit, _edit.Button, null);
            Navigation quit = _quit.navigation;
            quit.selectOnRight = _edit.Button;
            _quit.navigation = quit;

            _edit.Button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = forward ? forward : _slots[lowest],
                selectOnDown = _quit,
                selectOnLeft = _quit
            };
            SetArrow(_previous, _slots[lowest], null, _next.interactable ? _next : null);
            SetArrow(_next, _slots[lowest], _previous.interactable ? _previous : null, null);
        }

        // A null argument keeps the game's existing link.
        private static void SetVertical(Selectable target, Selectable up, Selectable down)
        {
            Navigation navigation = target.navigation;
            if (up)
                navigation.selectOnUp = up;
            if (down)
                navigation.selectOnDown = down;
            target.navigation = navigation;
        }

        private void SetArrow(Selectable arrow, Selectable up, Selectable left, Selectable right)
        {
            arrow.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = _edit.Button,
                selectOnLeft = left,
                selectOnRight = right
            };
        }
    }
}
