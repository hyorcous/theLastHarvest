using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class InteriorCurfewController : MonoBehaviour
{
    public static bool IsEscorting { get; private set; }

    [Header("Ziyaret Saati Ayarları")]
    [Tooltip("22:30 = 22.5")]
    public float curfewHour = 22.5f;
    [Tooltip("06:00 = 6.0")]
    public float morningOpenHour = 6.0f;

    [Header("Dış Mekân Dönüş Ayarları")]
    public string exteriorSceneName = "IslandScene";
    public string returnDoorID = "MotherHouseDoor";
    [TextArea(1, 3)]
    public string curfewMessage = "Gece oldu, küçük kızın dinlenmesi gerekiyor...";

    [Header("Geçiş Süreleri")]
    public float noticeBeforeFadeSeconds = 0.7f;
    public float fadeOutSeconds = 1.0f;
    public float fadeInSeconds = 0.45f;

    private bool curfewTriggered = false;
    private Coroutine escortCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsEscorting = false;
    }

    public static bool IsCurfewHour(float hourOfDay, float startHour, float endHour)
    {
        float h = Mathf.Repeat(hourOfDay, 24f);
        float start = Mathf.Repeat(startHour, 24f);
        float end = Mathf.Repeat(endHour, 24f);

        if (Mathf.Approximately(start, end)) return false;

        if (start > end)
            return h >= start || h < end;

        return h >= start && h < end;
    }

    void OnDisable()
    {
        if (escortCoroutine != null)
        {
            StopCoroutine(escortCoroutine);
            escortCoroutine = null;
        }
        if (curfewTriggered)
            IsEscorting = false;
    }

    void OnDestroy()
    {
        if (curfewTriggered)
            IsEscorting = false;
    }

    void Update()
    {
        if (curfewTriggered) return;
        if (GameManager.Instance == null) return;

        // Zaten uyku, sinematik, final, duraklatma veya sahne geçişindeysek bekle
        if (PauseMenuManager.isPaused) return;
        if (EndingManager.isEndingActive) return;
        if (FlowerBloomCinematic.isCinematicActive) return;
        if (SceneFader.IsFading) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

        // Diyalog açıkken oyuncuyu dışarı atma; diyalog biter bitmez devreye gir
        if (CozyDialogueUI.IsOpen || NPCDialogue.isDialogueActive) return;

        float currentHour = Mathf.Repeat(GameManager.Instance.timeOfDay, 1f) * 24f;
        if (IsCurfewHour(currentHour, curfewHour, morningOpenHour))
        {
            curfewTriggered = true;
            escortCoroutine = StartCoroutine(EscortOutRoutine());
        }
    }

    IEnumerator EscortOutRoutine()
    {
        IsEscorting = true;

        if (CozyHUDManager.Instance != null)
            CozyHUDManager.Instance.ForceHideInteractionPrompt();

        if (PlayerToolController.Instance != null)
            PlayerToolController.Instance.ShowNotification(curfewMessage);
        else
            CozyHUDManager.Notify(curfewMessage);

        float wait = Mathf.Max(0f, noticeBeforeFadeSeconds);
        float elapsed = 0f;
        while (elapsed < wait)
        {
            if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
            {
                IsEscorting = false;
                escortCoroutine = null;
                yield break;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // Eğer beklerken başka bir geçiş başladıysa iptal et
        if (SceneFader.IsFading || (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping))
        {
            IsEscorting = false;
            escortCoroutine = null;
            yield break;
        }

        NoticeBoardUI.ForceCloseSilent();
        NPCDialogue.isDialogueActive = false;
        PauseMenuManager.isPaused = false;
        PlayerToolController.isInventoryOpen = false;
        Time.timeScale = 1f;
        PlayerToolController.RefreshCursorLockState();

        SceneDoor.lastUsedDoorID = returnDoorID;
        SceneFader.FadeAndLoadScene(exteriorSceneName, fadeOutSeconds, fadeInSeconds);

        // SceneFader sahne yüklemesini devraldı; güvenli temizlik
        while (SceneFader.IsFading)
        {
            yield return null;
        }

        IsEscorting = false;
        escortCoroutine = null;
    }
}
