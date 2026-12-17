using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [System.Serializable]
    public class SoilTileState
    {
        public bool isPlowed;
        public bool isPlanted;
        public bool isWatered;
        public int growthStage; // 0: Tohum, 1: Olgun
    }

    public static GameManager Instance;

    [Header("Genel İlerleme")]
    public int currentDay = 1;
    [Range(0f, 1f)] public float timeOfDay = 0.25f; // Sabah 06:00
    public float dayDurationInSeconds = 120f;
    public int harvestedCrops = 0;

    [Header("Hikaye Aşamaları")]
    public bool hasTalkedToKeeperDay1 = false;        // 1. Gün giriş diyaloğu bitti mi?
    public bool hasReceivedDeliveryQuestDay2 = false; // 2. Gün Bekçi kasaba görevini verdi mi?
    public bool hasDeliveredPumpkins = false;         // 2. Gün balkabakları Anneye verildi mi?
    public bool hasReceivedWheatQuestDay3 = false;    // 3. Gün Bekçi buğday görevini verdi mi?
    public bool hasResolvedFlourArgument = false;     // 3. Gün un tartışması çözüldü mü?
    public bool hasStartedCarnival = false;           // 4. Gün mısırlar karnavala verildi mi?

    [Header("Kayıt Ayarları")]
    public bool autoSaveOnNewDay = true;

    // Sahne geçişlerinde tarla karelerinin durumunu koruyan kalıcı veri tablosu
    private readonly Dictionary<string, SoilTileState> soilTileStates = new Dictionary<string, SoilTileState>();
    public IReadOnlyDictionary<string, SoilTileState> SoilTileStates => soilTileStates;

    public static GameManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameManager existing = FindAnyObjectByType<GameManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("GameManager");
        Instance = host.AddComponent<GameManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        if (!ShouldAdvanceTime()) return;

        if (dayDurationInSeconds > 0f)
        {
            timeOfDay += Time.deltaTime / dayDurationInSeconds;
        }

        if (timeOfDay >= 1f)
        {
            timeOfDay = 1f;
            TriggerMidnightSleep();
        }
    }

    bool ShouldAdvanceTime()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "MainMenu" || activeScene == "IntroScene")
            return false;

        if (PauseMenuManager.isPaused)
            return false;

        if (NPCDialogue.isDialogueActive)
            return false;

        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
            return false;

        return true;
    }

    void TriggerMidnightSleep()
    {
        if (SleepDreamManager.Instance != null)
        {
            if (!SleepDreamManager.Instance.IsSleeping)
            {
                SleepDreamManager.Instance.StartSleepSequence(currentDay, NextDay);
            }
        }
        else
        {
            NextDay();
        }
    }

    public void NextDay()
    {
        currentDay++;
        timeOfDay = 0.25f;

        // Dış mekân sahnesi kapalı olsa bile kayıtlı tüm tarla karelerini yeni güne geçir
        AdvanceSavedSoilTilesForNewDay();

        if (DayNightCycle.Instance != null)
        {
            DayNightCycle.Instance.SyncFromGameManager();
        }

        if (SoilTile.allTiles != null)
        {
            foreach (SoilTile tile in SoilTile.allTiles)
            {
                if (tile != null) tile.OnNewDay();
            }
        }

        Debug.Log($"Gün {currentDay} başladı! Sulanmış ekinler büyüdü.");

        if (autoSaveOnNewDay)
        {
            SaveSystem.SaveGame();
        }
    }

    public void ResetGame()
    {
        currentDay = 1;
        timeOfDay = 0.25f;
        harvestedCrops = 0;

        hasTalkedToKeeperDay1 = false;
        hasReceivedDeliveryQuestDay2 = false;
        hasDeliveredPumpkins = false;
        hasReceivedWheatQuestDay3 = false;
        hasResolvedFlourArgument = false;
        hasStartedCarnival = false;

        soilTileStates.Clear();

        SceneDoor.lastUsedDoorID = "";
        NPCDialogue.isDialogueActive = false;
        PauseMenuManager.isPaused = false;
        Time.timeScale = 1f;
    }

    public void ClearSoilTileStates()
    {
        soilTileStates.Clear();
    }

    public void SaveSoilTileState(string tileKey, bool isPlowed, bool isPlanted, bool isWatered, int growthStage)
    {
        if (string.IsNullOrEmpty(tileKey)) return;

        if (!soilTileStates.TryGetValue(tileKey, out SoilTileState state))
        {
            state = new SoilTileState();
            soilTileStates[tileKey] = state;
        }

        state.isPlowed = isPlowed;
        state.isPlanted = isPlanted;
        state.isWatered = isWatered;
        state.growthStage = growthStage;
    }

    public bool TryGetSoilTileState(string tileKey, out SoilTileState state)
    {
        if (string.IsNullOrEmpty(tileKey))
        {
            state = null;
            return false;
        }

        return soilTileStates.TryGetValue(tileKey, out state);
    }

    void AdvanceSavedSoilTilesForNewDay()
    {
        foreach (SoilTileState state in soilTileStates.Values)
        {
            if (state.isPlanted && state.isWatered && state.growthStage < 1)
            {
                state.growthStage = 1; // 1 günde tam olgunlaşır
            }

            state.isWatered = false;
        }
    }

    public string GetTimeString()
    {
        float normalized = Mathf.Repeat(Mathf.Max(0f, timeOfDay), 1f);
        float hoursFloat = normalized * 24f;
        int totalHours = Mathf.FloorToInt(hoursFloat);
        int minutes = Mathf.FloorToInt((hoursFloat - totalHours) * 60f);
        return string.Format("{0:00}:{1:00}", totalHours, minutes);
    }

    public void AddCrop(int amount = 1)
    {
        harvestedCrops += amount;
    }

    public bool UseCrops(int amount)
    {
        if (harvestedCrops >= amount)
        {
            harvestedCrops -= amount;
            return true;
        }
        return false;
    }

    public string GetCurrentObjective()
    {
        // 1. GÜN
        if (currentDay == 1)
        {
            if (!hasTalkedToKeeperDay1)
                return "Eski Fener Bekçisi ile konuş.";

            return "Tarlayı çapala (1), tohum ek (2) ve sula (3).\nİşin bitince çiftlikte dolaşıp [U] ile uyu.";
        }

        // 2. GÜN (Hasat -> Bekçi -> Kasaba / Anne)
        if (currentDay == 2)
        {
            if (!hasReceivedDeliveryQuestDay2)
            {
                if (harvestedCrops < 3)
                    return $"Olgunlaşan balkabaklarını hasat et (4).\nHedef: {harvestedCrops} / 3";
                else
                    return "Balkabaklarını topladın. Çiftlik sahibinin yanına git [E].";
            }

            if (!hasDeliveredPumpkins)
                return "Kasabaya git ve balkabaklarını tarif edilen eve (Anneye) teslim et.";

            return "Ekinleri teslim ettin. Çiftliğe dönüp [U] ile uyu.";
        }

        // 3. GÜN (Hasat -> Bekçi -> Kasaba / Un Tartışması)
        if (currentDay == 3)
        {
            if (!hasReceivedWheatQuestDay3)
            {
                if (harvestedCrops < 3)
                    return $"Buğdayları yetiştirip hasat et (4).\nHedef: {harvestedCrops} / 3";
                else
                    return "Buğdayları topladın. Çiftlik sahibinin yanına git [E].";
            }

            if (!hasResolvedFlourArgument)
                return "Kasabaya git ve un için tartışan kasabalılara buğdayları götür.";

            return "Tartışmayı çözdün. Çiftliğe dönüp [U] ile uyu.";
        }

        // 4. GÜN
        if (currentDay == 4)
        {
            if (!hasStartedCarnival)
                return "Mısırları topla ve kasaba meydanındaki karnaval için götür.";
            return "Tüm görevler tamamlandı!";
        }

        return "Çiftlikle ilgilen ve kasabayı keşfet.";
    }
}