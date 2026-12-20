using UnityEngine;

public class SleepBed : MonoBehaviour
{
    [Header("Etkileşim Ayarları")]
    public string promptText = "[E] Uyu (Yeni Gün)";
    public float interactDistance = 2.8f;

    [Header("Uyku Saati Kontrolü")]
    [Tooltip("Kapalı yaparsan günün her saatinde uyuyabilirsin")]
    public bool requireMinSleepTime = true;
    [Range(0f, 1f)] public float minSleepTime = 0.75f; // 0.75 = 18:00

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isSleeping = false;
    private bool isShowingPrompt = false;

    void Start()
    {
        EnsurePlayerReference();
    }

    void OnDisable()
    {
        HidePrompt();
    }

    void OnDestroy()
    {
        HidePrompt();
    }

    void EnsurePlayerReference()
    {
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) playerTransform = player.transform;
        }
    }

    bool IsInteractionBlocked()
    {
        if (isSleeping) return true;
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (SceneFader.IsFading) return true;
        if (EndingManager.isEndingActive) return true;
        return false;
    }

    void Update()
    {
        if (IsInteractionBlocked())
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        EnsurePlayerReference();
        if (playerTransform == null)
        {
            isPlayerNear = false;
            HidePrompt();
            return;
        }

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear)
        {
            if (CozyHUDManager.Instance != null)
            {
                CozyHUDManager.Instance.ShowInteractionPrompt(this, promptText);
                isShowingPrompt = true;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                TrySleep();
            }
        }
        else
        {
            HidePrompt();
        }
    }

    void HidePrompt()
    {
        if (isShowingPrompt)
        {
            if (CozyHUDManager.Instance != null)
                CozyHUDManager.Instance.HideInteractionPrompt(this);
            isShowingPrompt = false;
        }
    }

    void TrySleep()
    {
        if (isSleeping || (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping))
            return;

        float currentTime = GetCurrentTimeOfDay();

        if (requireMinSleepTime && currentTime < minSleepTime)
        {
            ShowMessage("Uyumak için henüz çok erken! (18:00'den sonra uyuyabilirsin)");
            return;
        }

        HidePrompt();
        isSleeping = true;
        NPCDialogue.isDialogueActive = true;

        int currentDay = GameManager.Instance != null
            ? GameManager.Instance.currentDay
            : (DayNightCycle.Instance != null ? DayNightCycle.Instance.currentDay : 1);

        if (GameManager.Instance != null && GameManager.Instance.hasStartedCarnival)
        {
            HidePrompt();
            isSleeping = true;
            EndingManager.TriggerEnding();
            return;
        }

        if (SleepDreamManager.Instance != null)
        {
            SleepDreamManager.Instance.StartSleepSequence(currentDay, AdvanceDayAtMidnight, OnWakeUp);
        }
        else
        {
            AdvanceDayAtMidnight();
            NPCDialogue.isDialogueActive = false;
            OnWakeUp();
        }
    }

    void AdvanceDayAtMidnight()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.NextDay();
        }
        else if (DayNightCycle.Instance != null)
        {
            DayNightCycle.Instance.AdvanceToNextDay();
        }
    }

    void OnWakeUp()
    {
        isSleeping = false;

        // Yeni gün, uyku ekranındaki gün kartında zaten gösterildi
        if (SleepDreamManager.Instance != null && GameManager.Instance != null) return;

        int newDay = GameManager.Instance != null
            ? GameManager.Instance.currentDay
            : (DayNightCycle.Instance != null ? DayNightCycle.Instance.currentDay : 2);
        ShowMessage($"Gün {newDay} başladı! Günaydın.");
    }

    float GetCurrentTimeOfDay()
    {
        if (GameManager.Instance != null) return GameManager.Instance.timeOfDay;
        if (DayNightCycle.Instance != null) return DayNightCycle.Instance.timeOfDay;
        return 0.75f;
    }

    void ShowMessage(string msg)
    {
        if (PlayerToolController.Instance != null)
        {
            PlayerToolController.Instance.ShowNotification(msg);
        }
        else
        {
            CozyHUDManager.Notify(msg);
        }
    }
}
