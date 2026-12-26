using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class WhackAMoleUI : MonoBehaviour
{
    [Header("HUD Elements")]
    public GameObject hudRoot;
    public Text scoreText;
    public Text comboText;
    public Text timerText;
    public RectTransform floatingTextContainer;

    [Header("Result Panel")]
    public GameObject resultPanel;
    public Text resultPrizeTitleText;
    public Text resultScoreText;
    public Text resultStatsText;
    public Button replayButton;
    public Button exitButton;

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
            if (cachedFont == null) cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
        DisableHUDRaycasts();
        ClearFloatingTexts();
    }

    public void UpdateHUD(int score, float timeRemaining, int streak, int multiplier)
    {
        if (scoreText != null) scoreText.text = $"Puan: {score}";
        if (timerText != null) timerText.text = $"Süre: {Mathf.Max(0f, timeRemaining):0.0}s";
        if (comboText != null)
        {
            bool show = streak >= 3;
            comboText.gameObject.SetActive(show);
            if (show) comboText.text = $"KOMBO x{multiplier}! ({streak} Seri)";
        }
    }

    public void SpawnFloatingScore(string message, Vector2 screenPos, Color color)
    {
        if (floatingTextContainer == null) return;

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
        rt.anchoredPosition = localPoint + new Vector2(0f, 24f);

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

        StartCoroutine(AnimateFloating(rt, label, color));
    }

    IEnumerator AnimateFloating(RectTransform rt, Text label, Color baseColor)
    {
        const float dur = 0.70f;
        Vector2 start = rt.anchoredPosition;
        Vector2 end = start + new Vector2(0f, 70f);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            if (rt == null || label == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = 1f - (1f - t) * (1f - t);
            rt.anchoredPosition = Vector2.Lerp(start, end, eased);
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

    public void ShowResultPanel(string prizeTitle, Color prizeColor, int finalScore, int hits, float accuracyPercent, int bestStreak)
    {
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
            resultStatsText.text = $"Vurulan: {hits}   •   İsabet: %{accuracyPercent:0}   •   En İyi Seri: {bestStreak}";
        }
    }
}
