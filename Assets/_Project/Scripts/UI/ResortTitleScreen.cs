using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class ResortTitleScreen : MonoBehaviour
{
    private const string MotionPreference = "Resort.TitleMotion";

    internal static bool MenuMotionEnabled
    {
        get => PlayerPrefs.GetInt(MotionPreference, 1) != 0;
        set
        {
            PlayerPrefs.SetInt(MotionPreference, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    internal static string MotionLabel => MenuMotionEnabled ? "Menu motion: On" : "Menu motion: Off";
    private Action enterIsland;
    private CanvasGroup visibility;
    private RectTransform controlsArea;
    private RectTransform sign;
    private ResortReviewBook reviews;
    private ResortTitleLight windowLight;
    private GameObject settings;
    private TMP_Text motionLabel;
    private Camera islandCamera;
    private Vector3 gameplayPosition;
    private float gameplayZoom;
    private bool cameraPrepared;
    private bool entering;
    private bool animate;
    private float openedAt;

    internal void Initialize(Action enter)
    {
        enterIsland = enter;
        animate = MenuMotionEnabled;
        var root = new GameObject("Resort Title", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        visibility = root.GetComponent<CanvasGroup>();

        RectTransform canvasRect = (RectTransform)root.transform;
        Image backdrop = WaveNeedRowUI.AddImage("Title Input Shield", canvasRect, Color.clear);
        ResortMenuStyle.Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;

        RectTransform lightArea = ResortMenuStyle.Group("Window Atmosphere", canvasRect, Vector2.zero, Vector2.zero, Vector2.zero);
        PlaceArea(lightArea, new Vector2(0.09f, 0.225f), new Vector2(0.91f, 0.975f));
        windowLight = lightArea.gameObject.AddComponent<ResortTitleLight>();
        windowLight.raycastTarget = false;
        windowLight.SetMotion(animate);

        Texture frame = Resources.Load<Texture2D>("ResortFrontEnd/OfficeFrame");
        if (frame != null)
        {
            RawImage image = Art("Office Window", canvasRect, frame);
            ResortMenuStyle.Stretch(image.rectTransform);
        }
        else
        {
            Image footer = WaveNeedRowUI.AddImage("Desk", canvasRect, new Color32(106, 63, 34, 255));
            PlaceArea(footer.rectTransform, Vector2.zero, new Vector2(1f, 0.20f));
        }

        sign = ResortMenuStyle.Group("Hanging Sign", canvasRect, new Vector2(0.5f, 1f), Vector2.zero,
            new Vector2(920f, 238f));
        sign.pivot = new Vector2(0.5f, 1f);
        PlaceArea(sign, new Vector2(0.25f, 0.815f), new Vector2(0.75f, 1.035f));
        Texture wood = Resources.Load<Texture2D>("ResortFrontEnd/TitleSign");
        if (wood != null)
        {
            RawImage image = Art("Title Sign Wood", sign, wood);
            ResortMenuStyle.Stretch(image.rectTransform);
        }
        else
            ResortMenuStyle.Plate(sign, new Color32(130, 73, 33, 255));
        TMP_Text title = ResortMenuStyle.Label("Game Title", sign, "RESORT EMPIRE", 74f, ResortMenuStyle.Cream);
        PlaceArea(title.rectTransform, new Vector2(0.17f, 0.09f), new Vector2(0.83f, 0.69f));
        title.outlineColor = new Color32(75, 35, 18, 245);
        title.outlineWidth = 0.12f;

        Texture book = Resources.Load<Texture2D>("ResortFrontEnd/ReviewBook");
        if (book != null)
        {
            RawImage image = Art("Guest Reviews", canvasRect, book);
            PlaceArea(image.rectTransform, new Vector2(0.043f, 0.019f), new Vector2(0.308f, 0.220f));
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            Texture pageArt = Resources.Load<Texture2D>("ResortFrontEnd/GuestbookJournal");
            if (pageArt != null)
            {
                RawImage leftPage = Art("Guestbook Left Page", image.transform, pageArt);
                RawImage rightPage = Art("Guestbook Right Page", image.transform, pageArt);
                var leaf = new GameObject("Guestbook Turning Page", typeof(RectTransform), typeof(ResortReviewBook));
                leaf.transform.SetParent(image.transform, false);
                reviews = leaf.GetComponent<ResortReviewBook>();
                ResortMenuStyle.Stretch(reviews.rectTransform);
                reviews.Initialize(pageArt, leftPage, rightPage, animate);

                image.raycastTarget = true;
                Button turnPage = image.gameObject.AddComponent<Button>();
                turnPage.transition = Selectable.Transition.None;
                turnPage.navigation = new Navigation { mode = Navigation.Mode.None };
                turnPage.onClick.AddListener(reviews.RequestTurn);
            }
            else
            {
                Debug.LogWarning("Guestbook page artwork could not be loaded from Resources/ResortFrontEnd/GuestbookJournal.", this);
            }
        }

        controlsArea = ResortMenuStyle.Group("Title Controls", canvasRect, Vector2.one * 0.5f,
            Vector2.zero, Vector2.zero);
        ResortMenuStyle.Stretch(controlsArea);
        ResortMenuStyle.ApplySafeArea(controlsArea);
        RectTransform start = ResortMenuStyle.Group("Enter Island", controlsArea, new Vector2(0.5f, 0f),
            new Vector2(0f, 48f), new Vector2(385f, 104f));
        ResortMenuStyle.Button(start, "START", 54f, ResortMenuStyle.Coral, Color.white, BeginEntry);
        RectTransform options = ResortMenuStyle.Group("Title Settings", controlsArea, Vector2.one,
            new Vector2(-30f, -23f), new Vector2(138f, 63f));
        ResortMenuStyle.Button(options, "Settings", 26f, ResortMenuStyle.Cream, ResortMenuStyle.Ink, ShowSettings);
        BuildSettings(controlsArea);
        openedAt = Time.unscaledTime;
    }

    private void Start()
    {
        islandCamera = Camera.main;
        if (islandCamera == null || !islandCamera.orthographic) return;
        gameplayZoom = islandCamera.orthographicSize;
        gameplayPosition = islandCamera.transform.position;
        cameraPrepared = true;
        SetCameraFraming(1f);
    }

    private void Update()
    {
        if (!animate || entering) return;
        const float interval = 21f;
        float elapsed = Time.unscaledTime - openedAt;
        float cycle = Mathf.Repeat(elapsed, interval);
        float gust = Mathf.Clamp01((cycle - 8f) / 3.8f);
        float envelope = Mathf.Sin(gust * Mathf.PI);
        float sway = Mathf.Sin(elapsed * 1.2f) * 0.65f;
        sign.localRotation = Quaternion.Euler(0f, 0f, sway + envelope * Mathf.Sin(gust * 17f) * 5f);

        windowLight.SetTime(elapsed);
        SetCameraFraming(1f, Mathf.Sin(elapsed * 0.22f) * 0.10f);
    }

    private void LateUpdate()
    {
        ResortMenuStyle.ApplySafeArea(controlsArea);
        if (settings.activeSelf) ResortMenuStyle.FitDialog((RectTransform)settings.transform);
    }

    private void BuildSettings(RectTransform canvasRect)
    {
        RectTransform screen = ResortMenuStyle.Group("Title Settings Dialog", canvasRect, Vector2.one * 0.5f,
            Vector2.zero, new Vector2(420f, 266f));
        settings = screen.gameObject;
        ResortMenuStyle.Plate(screen, ResortMenuStyle.Cream, true);
        TMP_Text heading = ResortMenuStyle.Label("Heading", screen, "Settings", 36f, ResortMenuStyle.Ink);
        PlaceArea(heading.rectTransform, new Vector2(0f, 0.71f), Vector2.one);
        RectTransform motion = ResortMenuStyle.Group("Menu Motion", screen, Vector2.one * 0.5f,
            new Vector2(0f, 4f), new Vector2(322f, 62f));
        Button toggle = ResortMenuStyle.Button(motion, "", 27f, ResortMenuStyle.Mint, ResortMenuStyle.Ink, ToggleMotion);
        motionLabel = toggle.GetComponentInChildren<TMP_Text>();
        RectTransform back = ResortMenuStyle.Group("Back", screen, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(184f, 57f));
        ResortMenuStyle.Button(back, "Back", 27f, ResortMenuStyle.Cream, ResortMenuStyle.Ink, () => settings.SetActive(false));
        settings.SetActive(false);
    }

    private void ShowSettings()
    {
        if (entering) return;
        settings.SetActive(!settings.activeSelf);
        RefreshMotionLabel();
    }

    private void ToggleMotion()
    {
        animate = !animate;
        MenuMotionEnabled = animate;
        sign.localRotation = Quaternion.identity;
        if (reviews != null) reviews.SetMotion(animate);
        windowLight.SetMotion(animate);
        if (!animate) SetCameraFraming(1f);
        RefreshMotionLabel();
    }

    private void RefreshMotionLabel() => motionLabel.text = MotionLabel;

    private void BeginEntry()
    {
        if (entering || settings.activeSelf) return;
        entering = true;
        visibility.interactable = false;
        StartCoroutine(Enter());
    }

    private IEnumerator Enter()
    {
        if (animate)
        {
            const float duration = 0.55f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                SetCameraFraming(1f - progress);
                visibility.alpha = 1f - progress;
                yield return null;
            }
        }
        SetCameraFraming(0f);
        visibility.gameObject.SetActive(false);
        enterIsland();
        Destroy(this);
    }

    private void SetCameraFraming(float titleAmount, float drift = 0f)
    {
        if (!cameraPrepared || islandCamera == null) return;
        float portraitFit = Mathf.Max(1f, 1.60f / islandCamera.aspect);
        islandCamera.orthographicSize = Mathf.Lerp(gameplayZoom, gameplayZoom * 1.11f * portraitFit, titleAmount);
        Vector3 framing = islandCamera.transform.up * (gameplayZoom * 0.04f) + islandCamera.transform.right * drift;
        islandCamera.transform.position = gameplayPosition + framing * titleAmount;
    }

    private void OnDestroy()
    {
        if (visibility != null) Destroy(visibility.gameObject);
    }

    private static RawImage Art(string name, Transform parent, Texture texture)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        image.texture = texture;
        return image;
    }

    private static void PlaceArea(RectTransform rect, Vector2 lower, Vector2 upper)
    {
        rect.anchorMin = lower;
        rect.anchorMax = upper;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
