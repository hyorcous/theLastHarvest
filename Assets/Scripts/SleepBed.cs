using UnityEngine;

public class SleepBed : MonoBehaviour
{
    [Header("Etkileşim Ayarları")]
    public string promptText = "[E] Uyu (Yeni Gün)";
    public float interactDistance = 2.8f;

    [Header("Erken Uyku Uyarısı")]
    [Tooltip("Günün işi bitmemişse ilk [E] uyarır; bu süre (sn) içinde ikinci [E] yine de uyutur.")]
    public float confirmWindow = 6f;

    private float confirmUntil = -1f;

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

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance
            && InteractionFocus.Offer(this, transform.position, playerTransform);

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

        // Her saatte uyunabilir; günün işi yarımsa oyuncuyu bir kez uyar
        if (GameManager.Instance != null && !GameManager.Instance.IsTodaysWorkDone() && Time.time > confirmUntil)
        {
            confirmUntil = Time.time + confirmWindow;
            ShowMessage("Bugünün işleri bitmedi. Yine de uyumak için tekrar [E]");
            return;
        }
        confirmUntil = -1f;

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
