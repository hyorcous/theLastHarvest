using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Tüm arayüz için ortak geri bildirim:
//  - Buton/kaydırıcı üstüne gelince hafif "hover", tıklayınca "click" sesi
//  - Menü (envanter, günlük, duraklatma) açılınca/kapanınca ses
//  - Arayüze tıklanan noktada kara kedi patisi basıp kaybolur
// Sesler Resources/Audio/UI altından yüklenir; seviye ana ses ayarına (AudioListener) uyar.
public class UIFeedback : MonoBehaviour
{
    public enum Sound { Hover, Click, Open, Close, Dialogue }

    [Range(0f, 1f)] public float hoverVolume = 0.25f;
    [Range(0f, 1f)] public float clickVolume = 0.55f;
    [Range(0f, 1f)] public float menuVolume = 0.45f;
    [Range(0f, 1f)] public float dialogueVolume = 0.3f;
    public float pawSize = 54f;

    private static UIFeedback instance;

    private AudioSource source;
    private AudioClip hoverClip, clickClip, closeClip, dialogueClip;
    private float lastClickTime = -10f;
    private float lastHoverTime = -10f;
    private Selectable hovered;

    private bool lastMenuOpen;

    private Canvas pawCanvas;
    private Sprite pawSprite;
    private readonly List<Paw> paws = new List<Paw>();
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
    private PointerEventData pointerData;
    private EventSystem pointerDataSystem;

    private class Paw
    {
        public RectTransform rect;
        public Image image;
        public float age = 99f;
        public float baseRotation;
    }

    private const float PawLife = 0.55f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (instance != null) return;
        GameObject host = new GameObject("UIFeedback");
        instance = host.AddComponent<UIFeedback>();
        DontDestroyOnLoad(host);
    }

    public static void Play(Sound sound)
    {
        if (instance != null) instance.PlayInternal(sound);
    }

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;

        hoverClip = Resources.Load<AudioClip>("Audio/UI/hover_10");
        clickClip = Resources.Load<AudioClip>("Audio/UI/click_01");
        closeClip = Resources.Load<AudioClip>("Audio/UI/close_01");
        dialogueClip = Resources.Load<AudioClip>("Audio/UI/dialogue_01");

        pawSprite = Resources.Load<Sprite>("UI/CatPaw");
        BuildPawCanvas();
        lastMenuOpen = IsMenuOpen();
    }

    void PlayInternal(Sound sound)
    {
        AudioClip clip = null;
        float volume = 1f;
        switch (sound)
        {
            case Sound.Hover: clip = hoverClip; volume = hoverVolume; break;
            case Sound.Click: clip = clickClip; volume = clickVolume; lastClickTime = Time.unscaledTime; break;
            case Sound.Open: clip = clickClip; volume = menuVolume; break;
            case Sound.Close: clip = closeClip; volume = menuVolume; break;
            case Sound.Dialogue: clip = dialogueClip; volume = dialogueVolume; break;
        }
        if (clip == null || source == null) return;
        source.pitch = Random.Range(0.96f, 1.04f);
        source.PlayOneShot(clip, volume);
    }

    static bool IsMenuOpen() => PlayerToolController.isInventoryOpen || PauseMenuManager.isPaused;

    void Update()
    {
        HandlePointer();
        HandleMenuTransitions();
        UpdatePaws();
    }

    void HandlePointer()
    {
        EventSystem es = EventSystem.current;
        if (es == null)
        {
            hovered = null;
            return;
        }

        Vector2 mouse = Input.mousePosition;
        Selectable underPointer = null;
        bool overUI = false;

        if (Cursor.visible || Cursor.lockState != CursorLockMode.Locked)
        {
            if (pointerData == null || pointerDataSystem != es)
            {
                pointerData = new PointerEventData(es);
                pointerDataSystem = es;
            }
            pointerData.position = mouse;
            raycastResults.Clear();
            es.RaycastAll(pointerData, raycastResults);
            for (int i = 0; i < raycastResults.Count; i++)
            {
                GameObject go = raycastResults[i].gameObject;
                if (go == null || (pawCanvas != null && go.transform.IsChildOf(pawCanvas.transform))) continue;
                overUI = true;
                underPointer = go.GetComponentInParent<Selectable>();
                break;
            }
        }

        bool usable = underPointer != null && underPointer.IsInteractable() && underPointer.isActiveAndEnabled;

        // Hover sesi: yeni bir kullanılabilir öğeye geçince
        if (usable && underPointer != hovered && Time.unscaledTime - lastHoverTime > 0.06f)
        {
            lastHoverTime = Time.unscaledTime;
            PlayInternal(Sound.Hover);
        }
        hovered = usable ? underPointer : null;

        if (Input.GetMouseButtonDown(0) && overUI)
        {
            if (usable) PlayInternal(Sound.Click);
            SpawnPaw(mouse);
        }
    }

    void HandleMenuTransitions()
    {
        bool open = IsMenuOpen();
        if (open == lastMenuOpen) return;
        lastMenuOpen = open;

        // Kapat butonuna tıklanmışsa tıklama sesi zaten çaldı
        if (Time.unscaledTime - lastClickTime < 0.15f) return;
        PlayInternal(open ? Sound.Open : Sound.Close);
    }

    // ---------------------------------------------------------------- Pati

    void BuildPawCanvas()
    {
        GameObject canvasObj = new GameObject("CatPawCanvas");
        canvasObj.transform.SetParent(transform, false);
        pawCanvas = canvasObj.AddComponent<Canvas>();
        pawCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        pawCanvas.sortingOrder = 32000;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    void SpawnPaw(Vector2 screenPos)
    {
        if (pawSprite == null || pawCanvas == null) return;

        Paw paw = null;
        foreach (Paw p in paws)
        {
            if (p.age >= PawLife) { paw = p; break; }
        }
        if (paw == null)
        {
            if (paws.Count >= 6) paw = paws[0];
            else
            {
                GameObject go = new GameObject("Paw");
                go.transform.SetParent(pawCanvas.transform, false);
                paw = new Paw { rect = go.AddComponent<RectTransform>(), image = go.AddComponent<Image>() };
                paw.image.sprite = pawSprite;
                paw.image.raycastTarget = false;
                paw.image.preserveAspect = true;
                paws.Add(paw);
            }
        }

        RectTransform canvasRect = (RectTransform)pawCanvas.transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 local);
        paw.rect.anchoredPosition = local;
        paw.rect.sizeDelta = new Vector2(pawSize, pawSize);
        paw.baseRotation = Random.Range(-22f, 22f);
        paw.age = 0f;
        paw.rect.SetAsLastSibling();
        paw.image.enabled = true;
    }

    void UpdatePaws()
    {
        float dt = Time.unscaledDeltaTime;
        foreach (Paw p in paws)
        {
            if (p.age >= PawLife)
            {
                if (p.image.enabled) p.image.enabled = false;
                continue;
            }
            p.age += dt;
            float t = Mathf.Clamp01(p.age / PawLife);

            // Hızlıca iner (büyükten küçüğe "pat"), hafif sekip yerinde kalır, sonra solar
            float scale;
            if (t < 0.18f) scale = Mathf.Lerp(1.45f, 0.88f, t / 0.18f);
            else if (t < 0.32f) scale = Mathf.Lerp(0.88f, 1.0f, (t - 0.18f) / 0.14f);
            else scale = 1f;
            float alpha = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;

            p.rect.localScale = Vector3.one * scale;
            p.rect.localRotation = Quaternion.Euler(0f, 0f, p.baseRotation);
            p.image.color = new Color(1f, 1f, 1f, alpha * (t < 0.06f ? t / 0.06f : 1f));
        }
    }
}
