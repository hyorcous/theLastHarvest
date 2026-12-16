using UnityEngine;

public class DayNightCycle : MonoBehaviour
{
    public static DayNightCycle Instance;

    public Light directionalLight;
    public float dayDurationInSeconds = 120f;
    [Range(0f, 1f)] public float timeOfDay = 0.25f;
    public int currentDay = 1;
    [Range(0f, 1f)] public float minSleepTime = 0.75f; // 0.75 = 18:00
    public bool allowSleepWithKey = false; // Kapalıyken sadece odadaki yataktan uyunur

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (directionalLight == null)
            directionalLight = FindAnyObjectByType<Light>();

        if (GameManager.Instance != null)
        {
            currentDay = GameManager.Instance.currentDay;
            timeOfDay = GameManager.Instance.timeOfDay;
        }
        UpdateLighting();
    }

    void Update()
    {
        if (NPCDialogue.isDialogueActive) return;

        timeOfDay += Time.deltaTime / dayDurationInSeconds;

        if (GameManager.Instance != null)
            GameManager.Instance.timeOfDay = timeOfDay;

        if (timeOfDay >= 1f)
        {
            TriggerSleep();
        }

        if (Input.GetKeyDown(KeyCode.U))
        {
            if (!allowSleepWithKey)
            {
                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.ShowNotification("Uyumak için çiftlik evindeki odana git!");
                }
            }
            else if (timeOfDay >= minSleepTime)
            {
                TriggerSleep();
            }
            else
            {
                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.ShowNotification("Uyumak için henüz çok erken! (18:00'den sonra uyuyabilirsin)");
                }
            }
        }

        UpdateLighting();
    }

    void TriggerSleep()
    {
        if (SleepDreamManager.Instance != null)
        {
            SleepDreamManager.Instance.StartSleepSequence(currentDay, AdvanceToNextDay);
        }
        else
        {
            AdvanceToNextDay();
        }
    }

    public void AdvanceToNextDay()
    {
        timeOfDay = 0.25f;
        currentDay++;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.NextDay();
        }

        if (SoilTile.allTiles != null)
        {
            foreach (SoilTile tile in SoilTile.allTiles)
            {
                if (tile != null) tile.OnNewDay();
            }
        }

        Debug.Log($"Gün {currentDay} başladı! Sulanmış ekinler büyüdü.");
    }

    void UpdateLighting()
    {
        if (directionalLight != null)
        {
            float sunAngle = (timeOfDay * 360f) - 90f;
            directionalLight.transform.rotation = Quaternion.Euler(sunAngle, 170f, 0f);

            float intensity = Mathf.Clamp01(Mathf.Sin(timeOfDay * Mathf.PI));
            directionalLight.intensity = Mathf.Lerp(0.15f, 1.2f, intensity);
        }
    }

    public string GetTimeString()
    {
        int totalHours = Mathf.FloorToInt(timeOfDay * 24f);
        int minutes = Mathf.FloorToInt(((timeOfDay * 24f) - totalHours) * 60f);
        return string.Format("{0:00}:{1:00}", totalHours, minutes);
    }
}