using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FlowerBloomCinematic : MonoBehaviour
{
    public static bool isCinematicActive = false;

    [Header("Kamera & Odak Ayarları")]
    [Tooltip("Sinematikte kameranın gideceği nokta. Boş bırakılırsa flowerRoot üzerinden otomatik yakın çekim noktası hesaplanır.")]
    public Transform cameraFocusPoint;
    [Tooltip("Kameranın bakacağı hedef. Boş bırakılırsa flowerRoot (yoksa bu objenin transform'u) kullanılır.")]
    public Transform lookAtTarget;
    [Tooltip("Çiçek grubunun kök objesi (opsiyonel). Boşsa bu objenin transform'u kullanılır.")]
    public Transform flowerRoot;

    [Header("Açılacak Çiçekler & Efektler")]
    [Tooltip("Açılacak çiçek ve filizler. Boş bırakılırsa flowerRoot altındaki uygun çocuk objeler otomatik toplanır.")]
    public Transform[] bloomTargets;
    [Tooltip("Opsiyonel: Çiçek açma anında oynatılacak partikül efekti.")]
    public ParticleSystem bloomParticles;

    [Header("Zamanlama (Saniye)")]
    public float startDelay = 0.35f;
    public float moveDuration = 1.6f;
    public float bloomDuration = 1.8f;
    public float holdDuration = 1.8f;
    public float returnDuration = 1.4f;

    [Header("Alt Yazı")]
    [TextArea(1, 3)]
    public string subtitleText = "Kurumuş toprağın kenarında ilk çiçek açtı...";

    private readonly List<Transform> resolvedTargets = new List<Transform>();
    private readonly List<Vector3> originalScales = new List<Vector3>();
    private bool targetsInitialized = false;
    private bool isRunningThisCinematic = false;
    private Coroutine activeCoroutine;

    // Geçici sinematik uGUI katmanı (raycastTarget = false, blocksRaycasts = false)
    private GameObject overlayCanvasObj;
    private CanvasGroup overlayCanvasGroup;
    private RectTransform topBarRect;
    private RectTransform bottomBarRect;
    private CanvasGroup subtitleGroup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        isCinematicActive = false;
    }

    void Start()
    {
        CacheBloomTargets();

        bool alreadySeen = GameManager.Instance != null && GameManager.Instance.hasSeenFlowerBloomCinematic;
        if (alreadySeen)
        {
            SetTargetsFullyBloomed();
            return;
        }

        // Sinematik henüz oynanmadıysa çiçekleri başlangıçta gizle
        SetTargetsHidden();

        if (GameManager.Instance != null &&
            GameManager.Instance.hasDeliveredPumpkins &&
            !GameManager.Instance.hasSeenFlowerBloomCinematic)
        {
            activeCoroutine = StartCoroutine(DelayedStartCinematicRoutine(true));
        }
    }

    void OnDisable()
    {
        CleanupIfInterrupted();
    }

    void OnDestroy()
    {
        CleanupIfInterrupted();
    }

    void CleanupIfInterrupted()
    {
        if (activeCoroutine != null)
        {
            StopCoroutine(activeCoroutine);
            activeCoroutine = null;
        }

        DestroyOverlayUI();

        if (isRunningThisCinematic)
        {
            isRunningThisCinematic = false;
            isCinematicActive = false;
        }
    }

    [ContextMenu("Test Flower Bloom Cinematic")]
    public void TestFlowerBloomCinematic()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[FlowerBloomCinematic] Test için önce Play Mode'a geçin.");
            return;
        }

        if (isCinematicActive)
        {
            Debug.LogWarning("[FlowerBloomCinematic] Zaten aktif bir çiçek açma sinematiği oynuyor.");
            return;
        }

        CacheBloomTargets();
        SetTargetsHidden();
        activeCoroutine = StartCoroutine(PlayCinematicRoutine(markAsSeen: false));
    }

    public void TriggerCinematicNow(bool markAsSeen = true)
    {
        if (isCinematicActive) return;

        CacheBloomTargets();
        SetTargetsHidden();
        activeCoroutine = StartCoroutine(PlayCinematicRoutine(markAsSeen));
    }

    void CacheBloomTargets()
    {
        if (targetsInitialized) return;

        resolvedTargets.Clear();
        originalScales.Clear();

        if (bloomTargets != null && bloomTargets.Length > 0)
        {
            for (int i = 0; i < bloomTargets.Length; i++)
            {
                if (bloomTargets[i] != null && !resolvedTargets.Contains(bloomTargets[i]))
                {
                    Vector3 sc = bloomTargets[i].localScale;
                    if (sc.sqrMagnitude < 0.0001f) sc = Vector3.one * 0.32f;
                    resolvedTargets.Add(bloomTargets[i]);
                    originalScales.Add(sc);
                }
            }
        }
        else
        {
            Transform root = flowerRoot != null ? flowerRoot : transform;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                if (child == cameraFocusPoint) continue;
                bool hasRenderer = child.GetComponentInChildren<Renderer>(true) != null;
                if (child == lookAtTarget && !hasRenderer) continue;
                if (bloomParticles != null && child == bloomParticles.transform) continue;
                if (!hasRenderer) continue;

                Vector3 sc = child.localScale;
                if (sc.sqrMagnitude < 0.0001f) sc = Vector3.one * 0.32f;
                resolvedTargets.Add(child);
                originalScales.Add(sc);
            }
        }

        targetsInitialized = true;
    }

    void SetTargetsHidden()
    {
        for (int i = 0; i < resolvedTargets.Count; i++)
        {
            if (resolvedTargets[i] == null) continue;
            resolvedTargets[i].localScale = Vector3.zero;
            resolvedTargets[i].gameObject.SetActive(false);
        }
    }

    void SetTargetsFullyBloomed()
    {
        for (int i = 0; i < resolvedTargets.Count; i++)
        {
            if (resolvedTargets[i] == null) continue;
            resolvedTargets[i].localScale = originalScales[i];
            resolvedTargets[i].gameObject.SetActive(true);
            EnableTargetVisuals(resolvedTargets[i]);
        }
    }

    static void EnableTargetVisuals(Transform target)
    {
        if (target == null) return;
        Renderer[] rends = target.GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < rends.Length; r++)
        {
            if (rends[r] != null) rends[r].enabled = true;
        }
        Animator[] anims = target.GetComponentsInChildren<Animator>(true);
        for (int a = 0; a < anims.Length; a++)
        {
            if (anims[a] != null) anims[a].updateMode = AnimatorUpdateMode.UnscaledTime;
        }
    }

    static float SafeUnscaledDeltaTime()
    {
        if (PauseMenuManager.isPaused) return 0f;
        return Mathf.Min(Time.unscaledDeltaTime, 0.1f);
    }

    IEnumerator DelayedStartCinematicRoutine(bool markAsSeen)
    {
        float wait = Mathf.Max(0.1f, startDelay);
        float waited = 0f;
        while (waited < wait)
        {
            waited += SafeUnscaledDeltaTime();
            yield return null;
        }

        // Eğer uyku/diyalog/pause açıksa bitmesini bekle
        while (PauseMenuManager.isPaused ||
               NPCDialogue.isDialogueActive ||
               (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping))
        {
            yield return null;
        }

        if (markAsSeen && GameManager.Instance != null && GameManager.Instance.hasSeenFlowerBloomCinematic)
        {
            SetTargetsFullyBloomed();
            yield break;
        }

        yield return PlayCinematicRoutine(markAsSeen);
    }

    IEnumerator PlayCinematicRoutine(bool markAsSeen)
    {
        if (isCinematicActive) yield break;

        isCinematicActive = true;
        isRunningThisCinematic = true;
        PlayerToolController.isInventoryOpen = false;

        CharacterMovement playerMovement = null;
        bool prevMovementEnabled = false;
        PlayerToolController toolController = null;
        bool prevToolControllerEnabled = false;
        bool bloomStarted = false;

        try
        {
            // Oyuncu hareketini ve kamera/alet kontrolünü geçici olarak duraklat
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj == null) playerObj = GameObject.Find("Mobile_FreeSample_male_1");
            if (playerObj != null)
            {
                playerMovement = playerObj.GetComponent<CharacterMovement>();
                if (playerMovement != null)
                {
                    prevMovementEnabled = playerMovement.enabled;
                    playerMovement.enabled = false;
                }

                Animator anim = playerObj.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.SetBool("isWalking", false);
                }
            }

            toolController = PlayerToolController.Instance != null
                ? PlayerToolController.Instance
                : FindAnyObjectByType<PlayerToolController>();
            if (toolController != null)
            {
                prevToolControllerEnabled = toolController.enabled;
                toolController.enabled = false;
            }

            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ForceHideInteractionPrompt();
            }

            Camera mainCam = Camera.main;
            if (mainCam == null) mainCam = FindAnyObjectByType<Camera>();
            if (mainCam == null)
            {
                Debug.LogWarning("[FlowerBloomCinematic] Ana kamera bulunamadı, çiçekler doğrudan açılıyor.");
                SetTargetsFullyBloomed();
                if (markAsSeen && GameManager.Instance != null)
                    GameManager.Instance.hasSeenFlowerBloomCinematic = true;
                yield break;
            }

            Vector3 originalCamPos = mainCam.transform.position;
            Quaternion originalCamRot = mainCam.transform.rotation;

            Transform root = flowerRoot != null ? flowerRoot : transform;
            Vector3 targetLookPos = lookAtTarget != null ? lookAtTarget.position : (root.position + Vector3.up * 0.25f);
            Vector3 targetCamPos;

            if (cameraFocusPoint != null)
            {
                targetCamPos = cameraFocusPoint.position;
            }
            else
            {
                Vector3 dirFromFlower = originalCamPos - targetLookPos;
                dirFromFlower.y = 0f;
                if (dirFromFlower.sqrMagnitude < 0.01f)
                    dirFromFlower = root.forward.sqrMagnitude > 0.01f ? root.forward : Vector3.back;
                else
                    dirFromFlower.Normalize();

                targetCamPos = targetLookPos + dirFromFlower * 2.5f + Vector3.up * 1.15f;
            }

            Vector3 lookDir = targetLookPos - targetCamPos;
            Quaternion targetCamRot = lookDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : originalCamRot;

            CreateOverlayUI();

            // 1. Kamerayı yumuşak SmoothStep ile çiçek odağına kaydır + sinematik şeritleri aç
            float safeMoveDur = Mathf.Max(0.2f, moveDuration);
            float elapsed = 0f;
            while (elapsed < safeMoveDur)
            {
                elapsed += SafeUnscaledDeltaTime();
                float rawT = Mathf.Clamp01(elapsed / safeMoveDur);
                float smoothT = SmoothStep01(rawT);

                mainCam.transform.position = Vector3.Lerp(originalCamPos, targetCamPos, smoothT);
                mainCam.transform.rotation = Quaternion.Slerp(originalCamRot, targetCamRot, smoothT);
                UpdateOverlayAnimation(smoothT, Mathf.Clamp01((rawT - 0.35f) / 0.65f));
                yield return null;
            }

            mainCam.transform.position = targetCamPos;
            mainCam.transform.rotation = targetCamRot;
            UpdateOverlayAnimation(1f, 1f);

            // 2. Çiçek açma anı: ses + partikül + gecikmeli (stagger) yumuşak büyüme + hafif esneme
            bloomStarted = true;
            if (FarmAudioManager.Instance != null)
            {
                FarmAudioManager.Instance.PlayFlowerBloom();
            }

            if (bloomParticles != null)
            {
                if (!bloomParticles.gameObject.activeSelf)
                    bloomParticles.gameObject.SetActive(true);
                bloomParticles.Play(true);
            }

            for (int i = 0; i < resolvedTargets.Count; i++)
            {
                if (resolvedTargets[i] == null) continue;
                resolvedTargets[i].localScale = Vector3.zero;
                resolvedTargets[i].gameObject.SetActive(true);
                EnableTargetVisuals(resolvedTargets[i]);
            }

            float safeBloomDur = Mathf.Max(0.25f, bloomDuration);
            int targetCount = resolvedTargets.Count;
            float maxStaggerWindow = targetCount > 1 ? safeBloomDur * 0.42f : 0f;
            float perTargetDuration = Mathf.Max(0.2f, safeBloomDur - maxStaggerWindow);

            elapsed = 0f;
            while (elapsed < safeBloomDur)
            {
                elapsed += SafeUnscaledDeltaTime();

                for (int i = 0; i < targetCount; i++)
                {
                    Transform t = resolvedTargets[i];
                    if (t == null) continue;

                    float delay = targetCount > 1
                        ? (maxStaggerWindow * i) / (targetCount - 1)
                        : 0f;

                    float localT = Mathf.Clamp01((elapsed - delay) / perTargetDuration);
                    float scaleFactor = localT <= 0f ? 0f : EaseOutBackSubtle(localT);
                    t.localScale = originalScales[i] * Mathf.Max(0f, scaleFactor);
                }

                yield return null;
            }

            SetTargetsFullyBloomed();

            // 3. Bekleme aşaması (Space veya Esc ile hızlandırılabilir)
            float safeHoldDur = Mathf.Max(0f, holdDuration);
            elapsed = 0f;
            while (elapsed < safeHoldDur)
            {
                if (!PauseMenuManager.isPaused && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)))
                    break;

                elapsed += SafeUnscaledDeltaTime();
                yield return null;
            }

            // 4. Kamerayı eski konum ve açısına yumuşakça geri döndür + şeritleri kapat
            Vector3 returnStartPos = mainCam.transform.position;
            Quaternion returnStartRot = mainCam.transform.rotation;
            float safeReturnDur = Mathf.Max(0.2f, returnDuration);

            elapsed = 0f;
            while (elapsed < safeReturnDur)
            {
                elapsed += SafeUnscaledDeltaTime();
                float rawT = Mathf.Clamp01(elapsed / safeReturnDur);
                float smoothT = SmoothStep01(rawT);

                mainCam.transform.position = Vector3.Lerp(returnStartPos, originalCamPos, smoothT);
                mainCam.transform.rotation = Quaternion.Slerp(returnStartRot, originalCamRot, smoothT);
                UpdateOverlayAnimation(1f - smoothT, 1f - Mathf.Clamp01(rawT * 2f));
                yield return null;
            }

            mainCam.transform.position = originalCamPos;
            mainCam.transform.rotation = originalCamRot;
            UpdateOverlayAnimation(0f, 0f);

            if (markAsSeen && GameManager.Instance != null)
            {
                GameManager.Instance.hasSeenFlowerBloomCinematic = true;
            }
        }
        finally
        {
            if (bloomStarted || (GameManager.Instance != null && GameManager.Instance.hasSeenFlowerBloomCinematic))
            {
                SetTargetsFullyBloomed();
            }

            DestroyOverlayUI();

            if (playerMovement != null)
            {
                playerMovement.enabled = prevMovementEnabled;
            }

            if (toolController != null)
            {
                toolController.enabled = prevToolControllerEnabled;
            }

            isRunningThisCinematic = false;
            isCinematicActive = false;
            activeCoroutine = null;
        }
    }

    void CreateOverlayUI()
    {
        DestroyOverlayUI();

        overlayCanvasObj = new GameObject("FlowerBloomCinematicOverlay");

        Canvas canvas = overlayCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;

        CanvasScaler scaler = overlayCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        overlayCanvasGroup = overlayCanvasObj.AddComponent<CanvasGroup>();
        overlayCanvasGroup.alpha = 1f;
        overlayCanvasGroup.interactable = false;
        overlayCanvasGroup.blocksRaycasts = false;

        // Üst siyah sinematik şerit (letterbox)
        GameObject topBarObj = new GameObject("TopLetterboxBar");
        topBarObj.transform.SetParent(overlayCanvasObj.transform, false);
        Image topImg = topBarObj.AddComponent<Image>();
        topImg.color = new Color(0.03f, 0.03f, 0.04f, 0.96f);
        topImg.raycastTarget = false;

        topBarRect = topBarObj.GetComponent<RectTransform>();
        topBarRect.anchorMin = new Vector2(0f, 1f);
        topBarRect.anchorMax = new Vector2(1f, 1f);
        topBarRect.pivot = new Vector2(0.5f, 1f);
        topBarRect.sizeDelta = new Vector2(0f, 115f);
        topBarRect.anchoredPosition = new Vector2(0f, 115f);

        // Alt siyah sinematik şerit (letterbox)
        GameObject bottomBarObj = new GameObject("BottomLetterboxBar");
        bottomBarObj.transform.SetParent(overlayCanvasObj.transform, false);
        Image bottomImg = bottomBarObj.AddComponent<Image>();
        bottomImg.color = new Color(0.03f, 0.03f, 0.04f, 0.96f);
        bottomImg.raycastTarget = false;

        bottomBarRect = bottomBarObj.GetComponent<RectTransform>();
        bottomBarRect.anchorMin = new Vector2(0f, 0f);
        bottomBarRect.anchorMax = new Vector2(1f, 0f);
        bottomBarRect.pivot = new Vector2(0.5f, 0f);
        bottomBarRect.sizeDelta = new Vector2(0f, 130f);
        bottomBarRect.anchoredPosition = new Vector2(0f, -130f);

        // İsteğe bağlı alt yazı
        if (!string.IsNullOrWhiteSpace(subtitleText))
        {
            GameObject subObj = new GameObject("CinematicSubtitle");
            subObj.transform.SetParent(bottomBarObj.transform, false);

            subtitleGroup = subObj.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            subtitleGroup.interactable = false;
            subtitleGroup.blocksRaycasts = false;

            Text subText = subObj.AddComponent<Text>();
            subText.text = subtitleText;
            subText.font = CozyMenuTheme.Font;
            subText.fontSize = 30;
            subText.fontStyle = CozyMenuTheme.Style(FontStyle.Italic);
            subText.alignment = TextAnchor.MiddleCenter;
            subText.color = new Color(0.96f, 0.94f, 0.88f, 1f);
            subText.raycastTarget = false;

            Shadow shadow = subObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);

            RectTransform subRect = subObj.GetComponent<RectTransform>();
            subRect.anchorMin = Vector2.zero;
            subRect.anchorMax = Vector2.one;
            subRect.offsetMin = new Vector2(120f, 14f);
            subRect.offsetMax = new Vector2(-120f, -14f);
        }
    }

    void UpdateOverlayAnimation(float barProgress01, float subtitleAlpha01)
    {
        float p = Mathf.Clamp01(barProgress01);

        if (topBarRect != null)
        {
            float h = topBarRect.sizeDelta.y;
            topBarRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(h, 0f, p));
        }

        if (bottomBarRect != null)
        {
            float h = bottomBarRect.sizeDelta.y;
            bottomBarRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-h, 0f, p));
        }

        if (subtitleGroup != null)
        {
            subtitleGroup.alpha = Mathf.Clamp01(subtitleAlpha01);
        }
    }

    void DestroyOverlayUI()
    {
        if (overlayCanvasObj != null)
        {
            Destroy(overlayCanvasObj);
            overlayCanvasObj = null;
        }
        overlayCanvasGroup = null;
        topBarRect = null;
        bottomBarRect = null;
        subtitleGroup = null;
    }

    static float SmoothStep01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    static float EaseOutBackSubtle(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.45f; // Hafif, zarif çiçek açma esnemesi (~%10-12 overshoot)
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}
