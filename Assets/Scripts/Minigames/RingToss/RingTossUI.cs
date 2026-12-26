using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class RingTossUI : MonoBehaviour
{
    [Header("HUD Elements")]
    public GameObject hudRoot;
    public Text scoreText;
    public Text ringsText;
    public Image[] ringIcons;
    public GameObject powerBarRoot;
    public Image powerFillImage;
    public RectTransform floatingTextContainer;

    [Header("Result Panel")]
    public GameObject resultPanel;
    public Text resultPrizeTitleText;
    public Text resultScoreText;
    public Text resultStatsText;
    public Button replayButton;
    public Button exitButton;

    [Header("Colors")]
    public Color activeRingIconColor = new Color(0.98f, 0.72f, 0.22f, 1f);
    public Color spentRingIconColor = new Color(0.28f, 0.28f, 0.30f, 0.42f);

    private Canvas rootCanvas;
    private Action onReplayCallback;
    private Action onExitCallback;
    private Font cachedFont;

    void Awake()
    {
        rootCanvas = GetComponentInParent<Canvas>();
        DisableHUDRaycasts();
        ResolveFont();
    }

    void DisableHUDRaycasts()
    {
        if (hudRoot == null) return;
        Graphic[] gs = hudRoot.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < gs.Length; i++)
        {
            if (gs[i] != null) gs[i].raycastTarget = false;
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
        if (powerBarRoot != null) powerBarRoot.SetActive(true);
        DisableHUDRaycasts();
        UpdatePowerBar(0f, false);
        ClearFloatingTexts();
    }

    public void UpdateHUD(int score, int ringsRemaining, int maxRings)
    {
        if (scoreText != null)
        {
            scoreText.text = $"Puan: {score}";
        }

        if (ringsText != null)
        {
            ringsText.text = $"Halka: {ringsRemaining}/{maxRings}";
        }

        if (ringIcons != null)
        {
            for (int i = 0; i < ringIcons.Length; i++)
            {
                if (ringIcons[i] != null)
                {
                    ringIcons[i].color = i < ringsRemaining ? activeRingIconColor : spentRingIconColor;
                }
            }
        }
    }

    public void UpdatePowerBar(float power01, bool charging)
    {
        if (powerFillImage == null) return;
        float clamped = charging ? Mathf.Clamp01(power01) : 0f;
        powerFillImage.fillAmount = clamped;

        RectTransform rt = powerFillImage.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(clamped, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        if (!charging)
        {
            powerFillImage.color = new Color(0.28f, 0.80f, 0.42f, 0.55f);
        }
        else if (clamped < 0.5f)
        {
            powerFillImage.color = Color.Lerp(new Color(0.26f, 0.85f, 0.42f, 1f), new Color(0.98f, 0.84f, 0.22f, 1f), clamped * 2f);
        }
        else
        {
            powerFillImage.color = Color.Lerp(new Color(0.98f, 0.84f, 0.22f, 1f), new Color(0.95f, 0.26f, 0.22f, 1f), (clamped - 0.5f) * 2f);
        }
    }

    public void SpawnFloatingScore(string message, Vector3 worldPos, Camera cam, Color color)
    {
        if (floatingTextContainer == null || cam == null) return;

        Vector2 screenPos = cam.WorldToScreenPoint(worldPos);
        Camera uiCam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? rootCanvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(floatingTextContainer, screenPos, uiCam, out Vector2 localPoint))
        {
            localPoint = Vector2.zero;
        }

        GameObject go = new GameObject("FloatingScore");
        go.transform.SetParent(floatingTextContainer, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(200f, 52f);
        rt.anchoredPosition = localPoint + new Vector2(0f, 28f);

        Text label = go.AddComponent<Text>();
        label.font = ResolveFont();
        label.text = message;
        label.fontSize = 36;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;

        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(2f, -2f);

        StartCoroutine(AnimateFloatingScore(rt, label, color));
    }

    IEnumerator AnimateFloatingScore(RectTransform rt, Text label, Color baseColor)
    {
        const float duration = 0.78f;
        Vector2 startPos = rt.anchoredPosition;
        Vector2 endPos = startPos + new Vector2(0f, 75f);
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

    public void ShowResultPanel(string prizeTitle, Color prizeColor, int finalScore, int ringsLanded, int maxRings)
    {
        if (powerBarRoot != null) powerBarRoot.SetActive(false);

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
            resultStatsText.text = $"Geçen Halka: {ringsLanded} / {maxRings}";
        }
    }
}
