using UnityEngine;

public class DayNightCycle : MonoBehaviour
{
    public static DayNightCycle Instance;

    public Light directionalLight;
    [Tooltip("Sabah 06:00'dan gece 24:00'e kadar 1 aktif oyun gününün gerçek dakika cinsinden süresi (önerilen: 8–15 dk).")]
    [Range(1f, 30f)] public float realMinutesPerGameDay = 12f;
    [Tooltip("Tam 24 saatlik döngü süresi (saniye). Oyunda tek kaynak GameManager'dır; bu değer oradan kopyalanır.")]
    public float dayDurationInSeconds = 800f;
    [Range(0f, 1f)] public float timeOfDay = 0.25f;
    public int currentDay = 1;
    public bool allowSleepWithKey = false; // Kapalıyken sadece odadaki yataktan uyunur

    private Color baseLightColor = Color.white;
    private bool hasBaseLightColor = false;

    void OnValidate()
    {
        realMinutesPerGameDay = Mathf.Clamp(realMinutesPerGameDay, 1f, 60f);
        dayDurationInSeconds = (realMinutesPerGameDay * 60f) / GameManager.ActiveDayNormalizedSpan / GameManager.DefaultDaySpeedMultiplier;
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        if (directionalLight == null)
            directionalLight = FindAnyObjectByType<Light>();

        if (directionalLight != null)
        {
            baseLightColor = directionalLight.color;
            hasBaseLightColor = true;
        }

        SyncFromGameManager();
    }

    void Update()
    {
        // Zaman yalnızca GameManager üzerinden ilerler; DayNightCycle senkronize olup ışığı günceller
        SyncFromGameManager();

        // Oyun duraklatıldığında, diyalog açıkken veya sinematik/uyku/geçiş oynarken saat ve uyku kısayolu duraklatılır
        if (IsTimePaused()) return;

        if (Input.GetKeyDown(KeyCode.U))
        {
            if (!allowSleepWithKey)
            {
                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.ShowNotification("Uyumak için çiftlik evindeki odana git!");
                }
            }
            else
            {
                TriggerSleep();
            }
        }
    }

    public bool IsTimePaused()
    {
        if (Time.timeScale <= 0.0001f) return true;
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        return false;
    }

    public void SyncFromGameManager()
    {
        if (GameManager.Instance != null)
        {
            currentDay = GameManager.Instance.currentDay;
            timeOfDay = GameManager.Instance.timeOfDay;
            realMinutesPerGameDay = GameManager.Instance.realMinutesPerGameDay;
            dayDurationInSeconds = GameManager.Instance.GetFullCycleDurationSeconds();
        }
        UpdateLighting();
    }

    void TriggerSleep()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsTodaysWorkDone())
        {
            string objective = GameManager.Instance.GetCurrentObjective()
                .Replace("\r\n", " ")
                .Replace("\n", " ");
            CozyHUDManager.Notify("Önce bugünün görevini tamamlamalısın: " + objective, 3.6f);
            return;
        }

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
        if (GameManager.Instance != null)
        {
            GameManager.Instance.NextDay();
            return;
        }

        timeOfDay = 0.25f;
        currentDay++;

        if (SoilTile.allTiles != null)
        {
            foreach (SoilTile tile in SoilTile.allTiles)
            {
                if (tile != null) tile.OnNewDay();
            }
        }

        UpdateLighting();
        Debug.Log($"Gün {currentDay} başladı! Sulanmış ekinler büyüdü.");
    }

    void UpdateLighting()
    {
        if (CozySkyboxController.Instance != null && CozySkyboxController.Instance.IsManagingCurrentScene())
        {
            CozySkyboxController.Instance.ApplyFromDayNightCycle(timeOfDay, directionalLight);
            return;
        }

        if (SkyboxController.Instance != null && SkyboxController.Instance.IsManagingCurrentScene())
        {
            SkyboxController.Instance.ApplyFromDayNightCycle(timeOfDay, directionalLight);
            return;
        }

        if (directionalLight != null)
        {
            if (!hasBaseLightColor)
            {
                baseLightColor = directionalLight.color;
                hasBaseLightColor = true;
            }

            float sunAngle = (timeOfDay * 360f) - 90f;
            directionalLight.transform.rotation = Quaternion.Euler(sunAngle, 170f, 0f);

            float intensityCurve = Mathf.Clamp01(Mathf.Sin(timeOfDay * Mathf.PI));
            float baseIntensity = Mathf.Lerp(0.15f, 1.2f, intensityCurve);

            Color finalColor = baseLightColor;
            float intensityMultiplier = 1f;

            if (WorldProgressionManager.Instance != null &&
                WorldProgressionManager.Instance.TryGetActiveOutdoorProfile(out WorldProgressionManager.DayAtmosphereProfile profile))
            {
                finalColor = baseLightColor * profile.sunTintColor;
                intensityMultiplier = Mathf.Max(0.05f, profile.sunIntensityMultiplier);
            }

            directionalLight.color = finalColor;
            directionalLight.intensity = baseIntensity * intensityMultiplier;
        }
    }

    public string GetTimeString()
    {
        if (GameManager.Instance != null)
            return GameManager.Instance.GetTimeString();

        float normalized = Mathf.Repeat(Mathf.Max(0f, timeOfDay), 1f);
        float hoursFloat = normalized * 24f;
        int totalHours = Mathf.FloorToInt(hoursFloat);
        int minutes = Mathf.FloorToInt((hoursFloat - totalHours) * 60f);
        return string.Format("{0:00}:{1:00}", totalHours, minutes);
    }
}