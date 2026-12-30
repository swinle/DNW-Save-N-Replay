using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DnWSaveReplay.UI
{
    /// <summary>A copy of the game's Quit button with its own label and action.</summary>
    internal sealed class UiButton
    {
        public Button Button;
        public TMP_Text Title;
        public RectTransform Root;

        private CanvasGroup _group;

        public bool Enabled
        {
            get => Button.interactable;
            set
            {
                _group.alpha = value ? 1f : 0.4f;
                _group.blocksRaycasts = value;
                Button.interactable = value;
            }
        }

        public static UiButton Create(Transform template, Transform parent, string name, string text,
            float x, float y, float scale, Action clicked, float stretch = 1f)
        {
            var root = (RectTransform)UnityEngine.Object.Instantiate(template.gameObject, parent, false).transform;
            root.name = name;
            UiKit.Center(root, x, y, root.sizeDelta);
            root.localScale = new Vector3(scale, scale, 1f);

            var button = root.GetComponentInChildren<Button>(true);
            // The menu turns button names into intents; it must not stay "Quit".
            button.name = name;
            button.onClick.AddListener(() => clicked());
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };

            // The painted plank is much narrower than the button, so long labels need a wider one.
            UiKit.Widen((RectTransform)button.transform, stretch);
            foreach (string path in new[] { "Images/DefaultImage", "Images/HoverImage" })
            {
                Transform image = button.transform.Find(path);
                image.GetComponent<Image>().preserveAspect = false;
                UiKit.Widen((RectTransform)image, stretch);
            }
            if (button.transform.Find("PointTarget") is RectTransform pointer)
                pointer.anchoredPosition = new Vector2(pointer.anchoredPosition.x * stretch, pointer.anchoredPosition.y);

            var title = button.transform.Find("Images/Title").GetComponent<TMP_Text>();
            title.text = text;
            title.enableAutoSizing = true;
            title.fontSizeMin = 18f;
            title.fontSizeMax = 52f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.alignment = TextAlignmentOptions.Center;
            title.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            title.rectTransform.sizeDelta = new Vector2(120f * stretch, 64f);

            return new UiButton
            {
                Button = button,
                Title = title,
                Root = root,
                _group = root.gameObject.AddComponent<CanvasGroup>()
            };
        }
    }

    internal static class UiKit
    {
        public static void Widen(RectTransform rect, float factor) =>
            rect.sizeDelta = new Vector2(rect.sizeDelta.x * factor, rect.sizeDelta.y);

        public static void Center(RectTransform rect, float x, float y, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = size;
        }

        public static RectTransform Stretched(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static TextMeshProUGUI Label(TMP_Text style, Transform parent, float x, float y,
            float width, float height, float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.gameObject.layer = parent.gameObject.layer;
            label.transform.SetParent(parent, false);
            label.font = style.font;
            label.fontSharedMaterial = style.fontSharedMaterial;
            label.color = Color.white;
            label.alignment = alignment;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = fontSize;
            label.raycastTarget = false;
            Center(label.rectTransform, x, y, new Vector2(width, height));
            return label;
        }

        public static TMP_InputField SearchField(TMP_Text style, Transform parent, float x, float y,
            float width, string placeholderText, Action<string> changed)
        {
            var root = (RectTransform)new GameObject("Search", typeof(RectTransform), typeof(Image)).transform;
            root.gameObject.layer = parent.gameObject.layer;
            root.SetParent(parent, false);
            Center(root, x, y, new Vector2(width, 60f));
            var background = root.GetComponent<Image>();
            background.color = new Color(1f, 1f, 1f, 0.15f);

            // The field reads its references in OnEnable, so it is assembled while inactive.
            root.gameObject.SetActive(false);
            var field = root.gameObject.AddComponent<TMP_InputField>();

            RectTransform viewport = Stretched("Viewport", root);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.offsetMin = new Vector2(16f, 4f);
            viewport.offsetMax = new Vector2(-16f, -4f);

            var placeholder = Label(style, viewport, 0f, 0f, 0f, 0f, 30f, TextAlignmentOptions.Left);
            var text = Label(style, viewport, 0f, 0f, 0f, 0f, 30f, TextAlignmentOptions.Left);
            foreach (TextMeshProUGUI label in new[] { placeholder, text })
            {
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.sizeDelta = Vector2.zero;
                label.enableAutoSizing = false;
                label.fontSize = 30f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
            }
            placeholder.text = placeholderText;
            placeholder.color = new Color(1f, 1f, 1f, 0.5f);

            field.targetGraphic = background;
            field.textViewport = viewport;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.richText = false;
            field.restoreOriginalTextOnEscape = false;
            field.onValueChanged.AddListener(value => changed(value));
            root.gameObject.SetActive(true);
            return field;
        }
    }
}
