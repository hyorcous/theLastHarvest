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
    private string infoMessage = "";
    private float infoTimer = 0f;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;
    }

    void Update()
    {
        if (PauseMenuManager.isPaused) return;

        if (infoTimer > 0f)
        {
            infoTimer -= Time.deltaTime;
            if (infoTimer <= 0f) infoMessage = "";
        }

        if (isSleeping || playerTransform == null || NPCDialogue.isDialogueActive) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            TrySleep();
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

        isSleeping = true;
        NPCDialogue.isDialogueActive = true;

        int currentDay = GameManager.Instance != null
            ? GameManager.Instance.currentDay
            : (DayNightCycle.Instance != null ? DayNightCycle.Instance.currentDay : 1);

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
        int newDay = GameManager.Instance != null
            ? GameManager.Instance.currentDay
            : (DayNightCycle.Instance != null ? DayNightCycle.Instance.currentDay : 2);

        isSleeping = false;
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
            infoMessage = msg;
            infoTimer = 2.5f;
        }
    }

    void OnGUI()
    {
        if (!string.IsNullOrEmpty(infoMessage))
        {
            GUIStyle msgStyle = new GUIStyle(GUI.skin.box);
            msgStyle.fontSize = 16;
            msgStyle.wordWrap = true;
            msgStyle.alignment = TextAnchor.MiddleCenter;
            msgStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.92f);
            GUI.Box(new Rect((Screen.width - 440) / 2f, Screen.height - 150, 440, 45), infoMessage, msgStyle);
        }
        else if (isPlayerNear && !isSleeping && !NPCDialogue.isDialogueActive && !PauseMenuManager.isPaused)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 240) / 2f, Screen.height - 130, 240, 35), $"<b>{promptText}</b>", promptStyle);
        }
    }
}