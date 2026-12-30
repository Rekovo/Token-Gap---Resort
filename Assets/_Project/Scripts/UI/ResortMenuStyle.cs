using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal static class ResortMenuStyle
{
    internal static readonly Color Ink = new Color32(22, 65, 65, 255);
    internal static readonly Color Cream = new Color32(255, 247, 224, 255);
    internal static readonly Color Teal = new Color32(18, 106, 102, 255);
    internal static readonly Color Coral = new Color32(232, 90, 43, 255);
    internal static readonly Color Action = new Color32(184, 61, 29, 255);
    internal static readonly Color Mint = new Color32(225, 247, 216, 255);
    internal static readonly Color Paper = new Color32(255, 253, 244, 255);
    internal static readonly Color Gold = new Color32(255, 231, 173, 255);
    internal static readonly Color Sky = new Color32(218, 241, 247, 255);
    internal static readonly Color Lilac = new Color32(235, 225, 251, 255);
    internal static readonly Color Success = new Color32(23, 104, 79, 255);
    internal static readonly Color Warning = new Color32(147, 63, 32, 255);
    internal static readonly Color Shade = new Color32(13, 38, 39, 130);
    private static readonly Color Border = new Color32(105, 56, 23, 255);
    private static Sprite rounded;
    private static Sprite buttonCorners;

    internal static RectTransform Group(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
        return rect;
    }

    internal static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = Vector2.one * -inset;
    }

    internal static Image Plate(RectTransform rect, Color color, bool raycast = false, bool button = false)
    {
        Image edge = rect.gameObject.AddComponent<Image>();
        SetRounded(edge, Border, button);
        edge.raycastTarget = raycast;
        var shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color32(49, 29, 19, 100);
        shadow.effectDistance = new Vector2(0f, -4f);
        Image face = WaveNeedRowUI.AddImage("Face", rect, color);
        SetRounded(face, color, button);
        Stretch(face.rectTransform, 3f);
        return face;
    }

    internal static TMP_Text Label(string name, RectTransform parent, string text, float size, Color color, float inset = 9f)
    {
        TMP_Text label = WaveNeedRowUI.CreateText(name, parent, Vector2.zero, Vector2.zero, size, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, inset);
        label.text = text;
        label.color = color;
        label.fontStyle = FontStyles.Bold;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * 0.72f;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate;
        return label;
    }

    internal static Button Button(RectTransform rect, string text, float size, Color face, Color ink, UnityAction action = null)
    {
        Image image = Plate(rect, face, true, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(255, 239, 209, 255);
        colors.pressedColor = new Color32(222, 200, 176, 255);
        colors.disabledColor = new Color32(163, 162, 151, 255);
        button.colors = colors;
        if (action != null) button.onClick.AddListener(action);
        TMP_Text label = Label("Label", rect, text, size, ink);
        label.rectTransform.offsetMin = new Vector2(16f, 7f);
        label.rectTransform.offsetMax = new Vector2(-16f, -7f);
        return button;
    }

    internal static void Panel(Image image)
    {
        SetRounded(image, Cream);
        if (!image.TryGetComponent(out Outline outline)) outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = Border;
        outline.effectDistance = new Vector2(2f, -2f);
    }

    internal static Image Card(string name, RectTransform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Group(name, parent, Vector2.one * 0.5f, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        SetRounded(image, color);
        image.raycastTarget = false;
        return image;
    }

    private static Rect ScreenSafeArea()
    {
        Rect area = Screen.safeArea;
        if (Screen.width <= 0 || Screen.height <= 0 || area.width <= 0f || area.height <= 0f)
            return new Rect(0f, 0f, 1f, 1f);
        return new Rect(area.x / Screen.width, area.y / Screen.height,
            area.width / Screen.width, area.height / Screen.height);
    }

    internal static void ApplySafeArea(RectTransform rect)
    {
        Rect area = ScreenSafeArea();
        if (rect.anchorMin == area.min && rect.anchorMax == area.max) return;
        rect.anchorMin = area.min;
        rect.anchorMax = area.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static Rect SafeBounds(RectTransform canvas)
    {
        Rect area = ScreenSafeArea();
        Rect bounds = canvas.rect;
        return Rect.MinMaxRect(bounds.xMin + area.xMin * bounds.width,
            bounds.yMin + area.yMin * bounds.height, bounds.xMin + area.xMax * bounds.width,
            bounds.yMin + area.yMax * bounds.height);
    }

    internal static void FitDialog(RectTransform dialog)
    {
        if (dialog.parent is not RectTransform parent) return;
        float width = dialog.rect.width;
        float height = dialog.rect.height;
        if (width <= 0f || height <= 0f) return;
        float scale = Mathf.Min(1f, (parent.rect.width - 48f) / width, (parent.rect.height - 48f) / height);
        dialog.localScale = Vector3.one * Mathf.Max(0.1f, scale);
    }

    internal static void SetRounded(Image image, Color color, bool button = false)
    {
        if (button && buttonCorners == null) buttonCorners = CreateRounded(11);
        if (!button && rounded == null) rounded = CreateRounded(20);
        image.sprite = button ? buttonCorners : rounded;
        image.type = Image.Type.Sliced;
        image.color = color;
    }

    private static Sprite CreateRounded(int radius)
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
            float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
            float alpha = Mathf.Clamp01(radius + 0.25f - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * alpha));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * 0.5f, 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
