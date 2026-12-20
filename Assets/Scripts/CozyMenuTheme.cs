using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Duraklatma, ayarlar ve envanter ekranlarının ortak görünümü (diyalog kutusuyla aynı renkler + mürekkep çizgili kâğıt butonlar)
public static class CozyMenuTheme
{
    public static readonly Color PanelColor = new Color(0.085f, 0.076f, 0.068f, 0.96f);
    public static readonly Color PanelBorderColor = new Color(0.95f, 0.88f, 0.74f, 0.55f);
    public static readonly Color InsetColor = new Color(0.155f, 0.130f, 0.105f, 1f);
    public static readonly Color InsetBorderColor = new Color(0.95f, 0.88f, 0.74f, 0.20f);
    public static readonly Color TitleColor = new Color(0.99f, 0.87f, 0.57f, 1f);
    public static readonly Color TextColor = new Color(0.96f, 0.94f, 0.90f, 1f);
    public static readonly Color MutedTextColor = new Color(0.84f, 0.80f, 0.72f, 0.9f);
    public static readonly Color AccentColor = new Color(0.97f, 0.76f, 0.36f, 1f);
    public static readonly Color InkColor = new Color(0.09f, 0.075f, 0.06f, 1f);
    public static readonly Color DisabledLabelColor = new Color(0.09f, 0.075f, 0.06f, 0.8f);
    public static readonly Color SuccessColor = new Color(0.65f, 0.95f, 0.65f, 1f);
    public static readonly Color EmptyColor = new Color(1f, 0.55f, 0.55f, 1f);

    private static Font font;
    private static bool isMenuFontBold;
    private static Sprite roundedSprite;
    private static Sprite circleSprite;
    private static Sprite buttonSprite;
    private static Sprite keyCapSprite;

    // Resources/UI/MenuFont (Nunito Bold); bulunamazsa HUD ile aynı sistem fontu
    public static Font Font
    {
        get
        {
            if (font == null)
            {
                font = Resources.Load<Font>("UI/MenuFont");
                isMenuFontBold = font != null;
            }
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 24);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    public static Sprite RoundedSprite
    {
        get
        {
            if (roundedSprite == null) roundedSprite = CreateRoundedSprite(64, 18f, 20f);
            return roundedSprite;
        }
    }

    public static Sprite CircleSprite
    {
        get
        {
            if (circleSprite == null) circleSprite = CreateRoundedSprite(64, 32f, 0f);
            return circleSprite;
        }
    }

    static Sprite ButtonSprite
    {
        get
        {
            if (buttonSprite == null) buttonSprite = Resources.Load<Sprite>("UI/InkButton");
            return buttonSprite;
        }
    }

    // Alet kutusu çiziminin kenarları sabit kalıp ortası uzayan hâli (uzun tuş adları için)
    static Sprite KeyCapSprite
    {
        get
        {
            if (keyCapSprite == null)
            {
                Sprite slot = Resources.Load<Sprite>("UI/InkSlot");
                keyCapSprite = Sprite.Create(slot.texture, slot.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * 64f);
            }
            return keyCapSprite;
        }
    }

    // Nunito zaten kalın: yapay kalınlaştırma yazıyı bulanıklaştırdığı için kapatılır
    public static FontStyle Style(FontStyle style)
    {
        if (Font == null || !isMenuFontBold) return style;
        if (style == FontStyle.Bold) return FontStyle.Normal;
        return style == FontStyle.BoldAndItalic ? FontStyle.Italic : style;
    }

    static Sprite CreateRoundedSprite(int size, float radius, float border)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        float inner = half - radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - inner, 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - inner, 0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - dist));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            Vector4.one * border
        );
    }

    // Ekranı karartan ve arkadaki tıklamaları engelleyen tam ekran kök
    public static CanvasGroup CreateScreen(Transform parent, string name, int sortingOrder)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        Canvas canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        obj.AddComponent<GraphicRaycaster>();
        CanvasGroup group = obj.AddComponent<CanvasGroup>();

        Image dim = CreateImage(obj.transform, "Dim", null, new Color(0.03f, 0.02f, 0.01f, 0.62f));
        dim.raycastTarget = true;
        Stretch(dim.rectTransform);

        obj.SetActive(false);
        return group;
    }

    public static RectTransform CreatePanel(Transform parent, string title, float width, float height)
    {
        Image border = CreateImage(parent, "Panel", RoundedSprite, PanelBorderColor);
        RectTransform rect = border.rectTransform;
        rect.sizeDelta = new Vector2(width, height);

        Shadow shadow = border.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        shadow.effectDistance = new Vector2(0f, -6f);

        Image fill = CreateImage(rect, "Fill", RoundedSprite, PanelColor);
        Stretch(fill.rectTransform, 2f);

        Text titleText = CreateText(rect, title, 38, TextAnchor.MiddleCenter, TitleColor);
        Place(titleText.rectTransform, 0f, 26f, width - 60f, 50f);

        Image divider = CreateImage(rect, "Divider", null, InsetBorderColor);
        Place(divider.rectTransform, 0f, 86f, width - 120f, 2f);
        return rect;
    }

    public static Image CreateInset(Transform parent, string name, out Image border)
    {
        border = CreateImage(parent, name, RoundedSprite, InsetBorderColor);
        Image fill = CreateImage(border.transform, "Fill", RoundedSprite, InsetColor);
        Stretch(fill.rectTransform, 2f);
        return fill;
    }

    public static Image CreateImage(Transform parent, string name, Sprite sprite, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }

    public static Text CreateText(Transform parent, string content, int size, TextAnchor alignment, Color color, FontStyle style = FontStyle.Bold)
    {
        GameObject obj = new GameObject("Text", typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Text text = obj.AddComponent<Text>();
        text.font = Font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = Style(style);
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    // Ekranın altında, intro'daki gibi mürekkep çizgili kâğıt yazı şeridi
    public static Image CreateSubtitleStrip(Transform parent, Color paperTint, out Text text)
    {
        Image strip = CreateImage(parent, "SubtitleStrip", Resources.Load<Sprite>("UI/InkPanel"), paperTint);
        RectTransform rect = strip.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 36f);
        rect.sizeDelta = new Vector2(1480f, 160f);

        text = CreateText(rect, "", 34, TextAnchor.MiddleCenter, InkColor);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        Stretch(text.rectTransform);
        SetSubtitleInset(text, 76f);
        return strip;
    }

    // Alt satırda tek kelime kalmasın diye, satır sayısı artmadan yazı alanını daraltır
    public static void SetSubtitle(Text text, string content)
    {
        text.text = content;
        SetSubtitleInset(text, 76f);
        float height = text.preferredHeight;

        for (float inset = 96f; inset <= 480f; inset += 20f)
        {
            SetSubtitleInset(text, inset);
            if (text.preferredHeight > height + 1f)
            {
                SetSubtitleInset(text, inset - 20f);
                break;
            }
        }
    }

    static void SetSubtitleInset(Text text, float inset)
    {
        text.rectTransform.offsetMin = new Vector2(inset, 24f);
        text.rectTransform.offsetMax = new Vector2(-inset, -18f);
    }

    public static Button CreateButton(Transform parent, string label, float height, UnityAction onClick)
    {
        Image image = CreateImage(parent, "Button_" + label, ButtonSprite, Color.white);
        image.raycastTarget = true;
        image.pixelsPerUnitMultiplier = ButtonSprite.rect.height / height;

        // Sprite krem renkli: renkler çarpıldığı için siyah çizgi aynı kalır, yalnızca kâğıt değişir
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.selectedColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.90f, 0.60f, 1f);
        colors.pressedColor = new Color(0.86f, 0.80f, 0.68f, 1f);
        colors.disabledColor = new Color(0.62f, 0.60f, 0.58f, 1f);
        button.colors = colors;
        SetupClick(button, onClick);

        Text text = CreateText(image.transform, label, 28, TextAnchor.MiddleCenter, InkColor);
        text.fontStyle = FontStyle.Bold; // Açık zeminde koyu yazı ince göründüğü için ek kalınlık
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(0f, height * 0.04f);

        image.gameObject.AddComponent<CozyMenuHover>().label = text;
        return button;
    }

    // Seçili kalan buton Boşluk/Enter ile yeniden tetiklenmesin diye klavye gezinmesi kapalı
    public static void SetupClick(Button button, UnityAction onClick)
    {
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(onClick);
    }

    // Klavye tuşu görünümlü kâğıt kutu; sol kenarı x'te durur, genişliğini döndürür
    public static float CreateKeyCap(Transform parent, string label, float x, float top)
    {
        const float height = 54f;
        Image cap = CreateImage(parent, "Key_" + label, KeyCapSprite, Color.white);
        cap.pixelsPerUnitMultiplier = KeyCapSprite.rect.height / height;

        Text text = CreateText(cap.transform, label, 22, TextAnchor.MiddleCenter, InkColor);
        text.fontStyle = FontStyle.Bold;
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(0f, height * 0.04f);

        float width = Mathf.Max(height, text.preferredWidth + 36f);
        Place(cap.rectTransform, x + width * 0.5f, top, width, height);
        return width;
    }

    public static Slider CreateSlider(Transform parent, string name, float min, float max, UnityAction<float> onChanged)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        // Görünmez alan: ince çubuğun çevresine tıklamayı da yakalar
        Image hitArea = obj.AddComponent<Image>();
        hitArea.color = Color.clear;

        Image track = CreateImage(obj.transform, "Track", RoundedSprite, InsetColor);
        StretchBar(track.rectTransform, 0f, 14f);
        track.pixelsPerUnitMultiplier = 2.6f;

        RectTransform fillArea = CreateArea(obj.transform, "FillArea", 0f);
        Image fill = CreateImage(fillArea, "Fill", RoundedSprite, AccentColor);
        fill.pixelsPerUnitMultiplier = 2.6f;
        fill.rectTransform.sizeDelta = Vector2.zero;

        RectTransform handleArea = CreateArea(obj.transform, "HandleArea", 16f);
        Image handle = CreateImage(handleArea, "Handle", CircleSprite, TextColor);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(32f, 18f);

        Slider slider = obj.AddComponent<Slider>();
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.targetGraphic = handle;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.minValue = min;
        slider.maxValue = max;
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    static RectTransform CreateArea(Transform parent, string name, float inset)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        StretchBar(rect, inset, 14f);
        return rect;
    }

    static void StretchBar(RectTransform rect, float inset, float height)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(-inset * 2f, height);
        rect.anchoredPosition = Vector2.zero;
    }

    public static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = Vector2.one * -inset;
    }

    // Üst kenardan 'top' kadar aşağıda, yatayda merkezden 'x' kadar kaymış konum
    public static void Place(RectTransform rect, float x, float top, float width, float height)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, -top - height * 0.5f);
        rect.sizeDelta = new Vector2(width, height);
    }

    // Ekranı açıp kapatır; açılırken kısa bir belirme uygular (oyun duraklatılmışken de çalışır)
    public static void UpdateScreen(CanvasGroup screen, bool visible)
    {
        if (screen == null) return;
        if (screen.gameObject.activeSelf != visible)
        {
            screen.alpha = 0f;
            screen.interactable = visible;
            screen.blocksRaycasts = visible;
            screen.gameObject.SetActive(visible);
        }
        if (visible)
        {
            screen.interactable = true;
            screen.blocksRaycasts = true;
            screen.alpha = Mathf.MoveTowards(screen.alpha, 1f, Time.unscaledDeltaTime * 8f);
        }
    }
}
