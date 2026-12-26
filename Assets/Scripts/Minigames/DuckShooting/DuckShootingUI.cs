using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class DuckShootingUI : MonoBehaviour
{
    [Header("HUD Elements")]
    public GameObject hudRoot;
    public Text scoreText;
    public Text timerText;
    public Text ammoText;
    public Image[] ammoIcons;
    public RectTransform crosshairRoot;
    [Tooltip("Sıra: [0]=Üst, [1]=Alt, [2]=Sol, [3]=Sağ")]
    public RectTransform[] crosshairArms;
    public Image[] crosshairSegments;
    public RectTransform floatingTextContainer;

    [Header("Result Panel")]
    public GameObject resultPanel;
    public Text resultPrizeTitleText;
    public Text resultScoreText;
    public Text resultStatsText;
    public Button replayButton;
    public Button exitButton;

    [Header("Visual Feedback")]
    public float crosshairRecoverSpeed = 12f;
    public float maxBloomOffset = 14f;
    public Color defaultCrosshairColor = new Color(1f, 1f, 1f, 0.95f);
    public Color hitCrosshairColor = new Color(1f, 0.86f, 0.22f, 1f);
    public Color penaltyCrosshairColor = new Color(1f, 0.25f, 0.25f, 1f);
    public Color missCrosshairColor = new Color(0.80f, 0.84f, 0.90f, 0.9f);
    public Color activeAmmoColor = new Color(0.98f, 0.78f, 0.26f, 1f);
    public Color spentAmmoColor = new Color(0.28f, 0.28f, 0.30f, 0.45f);

    private RectTransform canvasRect;
    private Canvas rootCanvas;
    private Color currentCrosshairColor;
    private float currentBloom;
    private Vector2[] armBasePositions;
    private Action onReplayCallback;
    private Action onExitCallback;
    private Font cachedFont;

    private static readonly Vector2[] CardinalDirs = new Vector2[]
    {
        Vector2.up,
        Vector2.down,
        Vector2.left,
        Vector2.right
    };

    void Awake()
    {
        rootCanvas = GetComponentInParent<Canvas>();
        canvasRect = rootCanvas != null
            ? rootCanvas.GetComponent<RectTransform>()
            : GetComponent<RectTransform>();

        if (crosshairArms != null && crosshairArms.Length > 0)
        {
            armBasePositions = new Vector2[crosshairArms.Length];
            for (int i = 0; i < crosshairArms.Length; i++)
            {
                if (crosshairArms[i] != null)
                {
                    armBasePositions[i] = crosshairArms[i].anchoredPosition;
                }
            }
        }

        DisableCrosshairRaycasts();
        currentCrosshairColor = defaultCrosshairColor;
        ApplyCrosshairColor(defaultCrosshairColor);
        ResolveFont();
    }

    void DisableCrosshairRaycasts()
    {
        if (crosshairSegments == null) return;
        for (int i = 0; i < crosshairSegments.Length; i++)
        {
            if (crosshairSegments[i] != null)
            {
                crosshairSegments[i].raycastTarget = false;
            }
        }
    }

    Font ResolveFont()
    {
        if (cachedFont == null)
        {
            cachedFont = CozyMenuTheme.Font;
            if (cachedFont == null)
            {
                cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }
        return cachedFont;
    }

    void Update()
    {
        if (crosshairRoot != null && crosshairRoot.gameObject.activeInHierarchy)
        {
            float t = Mathf.Clamp01(crosshairRecoverSpeed * Time.unscaledDeltaTime);
            currentBloom = Mathf.Lerp(currentBloom, 0f, t);
            currentCrosshairColor = Color.Lerp(currentCrosshairColor, defaultCrosshairColor, t);
            ApplyCrosshairBloom(currentBloom);
            ApplyCrosshairColor(currentCrosshairColor);
        }
    }

    public void BindCallbacks(Action onReplay, Action onExit)
    {
        onReplayCallback = onReplay;
        onExitCallback = onExit;

        if (replayButton != null)
        {
            replayButton.onClick.RemoveListener(HandleReplayClicked);
            replayButton.onClick.AddListener(HandleReplayClicked);
        }

        if (exitButton != null)
        {
            exitButton.onClick.RemoveListener(HandleExitClicked);
            exitButton.onClick.AddListener(HandleExitClicked);
        }
    }

    void HandleReplayClicked() => onReplayCallback?.Invoke();
    void HandleExitClicked() => onExitCallback?.Invoke();

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    public void ShowGameplayHUD()
    {
        gameObject.SetActive(true);
        if (hudRoot != null) hudRoot.SetActive(true);
        if (resultPanel != null) resultPanel.SetActive(false);
        if (crosshairRoot != null)
        {
            crosshairRoot.gameObject.SetActive(true);
        }

        DisableCrosshairRaycasts();
        currentBloom = 0f;
        currentCrosshairColor = defaultCrosshairColor;
        ApplyCrosshairBloom(0f);
        ApplyCrosshairColor(defaultCrosshairColor);
        ClearFloatingTexts();
    }

    public void UpdateHUD(int score, float timeRemaining, int currentAmmo, int maxAmmo)
    {
        if (scoreText != null)
        {
            scoreText.text = $"Puan: {score}";
        }

        if (timerText != null)
        {
            timerText.text = $"Süre: {Mathf.Max(0f, timeRemaining):0.0}s";
        }

        if (ammoText != null)
        {
            ammoText.text = $"Fişek: {currentAmmo}/{maxAmmo}";
        }

        if (ammoIcons != null)
        {
            for (int i = 0; i < ammoIcons.Length; i++)
            {
                if (ammoIcons[i] != null)
                {
                    ammoIcons[i].color = i < currentAmmo ? activeAmmoColor : spentAmmoColor;
                }
            }
        }
    }

    public void UpdateCrosshairPosition(Vector2 screenPosition)
    {
        if (crosshairRoot == null || canvasRect == null) return;

        Camera uiCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, uiCam, out Vector2 localPoint))
        {
            crosshairRoot.anchoredPosition = localPoint;
        }
    }

    public void PulseCrosshair(bool isPositiveHit, bool isPenalty = false)
    {
        currentBloom = maxBloomOffset;
        if (isPenalty) currentCrosshairColor = penaltyCrosshairColor;
        else if (isPositiveHit) currentCrosshairColor = hitCrosshairColor;
        else currentCrosshairColor = missCrosshairColor;

        ApplyCrosshairBloom(currentBloom);
        ApplyCrosshairColor(currentCrosshairColor);
    }

    void ApplyCrosshairBloom(float bloom)
    {
        if (crosshairArms == null || armBasePositions == null) return;

        int count = Mathf.Min(crosshairArms.Length, Mathf.Min(armBasePositions.Length, CardinalDirs.Length));
        for (int i = 0; i < count; i++)
        {
            if (crosshairArms[i] != null)
            {
                crosshairArms[i].anchoredPosition = armBasePositions[i] + CardinalDirs[i] * bloom;
            }
        }
    }

    void ApplyCrosshairColor(Color color)
    {
        if (crosshairSegments == null) return;
        for (int i = 0; i < crosshairSegments.Length; i++)
        {
            if (crosshairSegments[i] != null)
            {
                crosshairSegments[i].color = color;
            }
        }
    }

    public void SpawnFloatingScore(string message, Vector2 screenPosition, Color color)
    {
        if (floatingTextContainer == null) return;

        Camera uiCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(floatingTextContainer, screenPosition, uiCam, out Vector2 localPoint))
        {
            localPoint = Vector2.zero;
        }

        GameObject textObj = new GameObject("FloatingScore");
        textObj.transform.SetParent(floatingTextContainer, false);

        RectTransform rt = textObj.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(200f, 52f);
        rt.anchoredPosition = localPoint + new Vector2(0f, 24f);

        Text label = textObj.AddComponent<Text>();
        label.font = ResolveFont();
        label.text = message;
        label.fontSize = 34;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;

        Shadow shadow = textObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);

        StartCoroutine(AnimateFloatingScore(rt, label, color));
    }

    IEnumerator AnimateFloatingScore(RectTransform rt, Text label, Color baseColor)
    {
        const float duration = 0.72f;
        Vector2 startPos = rt.anchoredPosition;
        Vector2 endPos = startPos + new Vector2(0f, 70f);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (rt == null || label == null) yield break;

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - (1f - t) * (1f - t);

            rt.anchoredPosition = Vector2.Lerp(startPos, endPos, eased);
            Color c = baseColor;
            c.a = Mathf.Lerp(1f, 0f, t);
            label.color = c;
            yield return null;
        }

        if (rt != null) Destroy(rt.gameObject);
    }

    void ClearFloatingTexts()
    {
        if (floatingTextContainer == null) return;
        for (int i = floatingTextContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(floatingTextContainer.GetChild(i).gameObject);
        }
    }

    public void ShowResultPanel(string prizeTitle, Color prizeColor, int finalScore, float accuracyPercent, int ducksHit, int ammoRemaining, int maxAmmo)
    {
        if (crosshairRoot != null)
        {
            crosshairRoot.gameObject.SetActive(false);
        }

        if (resultPanel != null)
        {
            resultPanel.transform.SetAsLastSibling();
            resultPanel.SetActive(true);

            CanvasGroup cg = resultPanel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
        }

        if (replayButton != null) replayButton.interactable = true;
        if (exitButton != null) exitButton.interactable = true;

        if (resultPrizeTitleText != null)
        {
            resultPrizeTitleText.text = prizeTitle;
            resultPrizeTitleText.color = prizeColor;
        }

        if (resultScoreText != null)
        {
            resultScoreText.text = $"Toplam Puan: {finalScore}";
        }

        if (resultStatsText != null)
        {
            resultStatsText.text = $"İsabet: %{accuracyPercent:0}   •   Vurulan Ördek: {ducksHit}   •   Kalan Fişek: {ammoRemaining}/{maxAmmo}";
        }
    }
}
