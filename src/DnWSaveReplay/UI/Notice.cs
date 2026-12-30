using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DnWSaveReplay.UI
{
    /// <summary>One line of text over the screen, usable in menus and during gameplay.</summary>
    internal static class Notice
    {
        private static TextMeshProUGUI _label;
        private static TMP_FontAsset _font;
        private static Material _material;
        private static float _hideAt;
        private static bool _isPrompt;

        /// <summary>Remembers the game's menu font so notices match it.</summary>
        public static void UseStyleOf(TMP_Text template)
        {
            _font = template.font;
            _material = template.fontSharedMaterial;
        }

        public static void Show(string message, float seconds) => Show(message, seconds, false);

        /// <summary>Text that belongs to a dialog and is removed when the dialog closes.</summary>
        public static void ShowPrompt(string message) => Show(message, 600f, true);

        public static void ShowUnreadable(int slot) =>
            Show($"Slot {slot}'s save file can't be read. It has not been changed.", 8f);

        public static void HidePrompt()
        {
            if (_isPrompt)
                Hide();
        }

        public static void Tick()
        {
            if (_label && _label.enabled && Time.unscaledTime >= _hideAt)
                Hide();
        }

        private static void Hide()
        {
            if (_label)
                _label.enabled = false;
            _isPrompt = false;
        }

        private static void Show(string message, float seconds, bool isPrompt)
        {
            if (!_label)
                Create();
            _label.text = message;
            _label.enabled = true;
            _isPrompt = isPrompt;
            _hideAt = Time.unscaledTime + seconds;
        }

        private static void Create()
        {
            var root = new GameObject("DnWSaveReplayNotice", typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            _label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _label.transform.SetParent(root.transform, false);
            if (_font)
            {
                _label.font = _font;
                _label.fontSharedMaterial = _material;
            }
            _label.fontSize = 40f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = Color.white;
            _label.raycastTarget = false;

            RectTransform rect = _label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -120f);
            rect.sizeDelta = new Vector2(1600f, 140f);
        }
    }
}
