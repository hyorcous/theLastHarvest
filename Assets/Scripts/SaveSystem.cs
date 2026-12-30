using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SaveSystem
{
    [Serializable]
    public class SoilTileSaveData
    {
        public string tileKey;
        public bool isPlowed;
        public bool isPlanted;
        public bool isWatered;
        public int growthStage;
        public CropType plantedCrop = CropType.None;
    }

    [Serializable]
    public class AnimalCareSaveEntry
    {
        public string animalId;
        public int trustLevel;
        public int lastFoodDay;
        public int lastWaterDay;
    }

    [Serializable]
    public class SaveData
    {
        public int currentDay = 1;
        public float timeOfDay = 0.25f;
        public int harvestedCrops = 0;

        // Çoklu ekin envanteri
        public bool hasInventoryData = false;
        public int pumpkinSeeds = 6;
        public int wheatSeeds = 7;
        public int cornSeeds = 8;
        public int pumpkinHarvested = 0;
        public int wheatHarvested = 0;
        public int cornHarvested = 0;
        public CropType selectedSeed = CropType.Pumpkin;

        // Hikâye bayrakları
        public bool hasTalkedToKeeperDay1 = false;
        public bool hasReceivedDeliveryQuestDay2 = false;
        public bool hasDeliveredPumpkins = false;
        public bool hasReceivedWheatQuestDay3 = false;
        public bool hasResolvedFlourArgument = false;
        public bool hasStartedCarnival = false;

        // Rüya ve sinematik bayrakları
        public bool hasSeenNight1Dream = false;
        public bool hasSeenGirlSmileDream = false;
        public bool hasSeenFlowerBloomCinematic = false;

        // Sahne ve oyuncu konumu
        public string sceneName = "IslandScene";
        public bool hasPlayerPosition = false;
        public float playerPosX = 0f;
        public float playerPosY = 0f;
        public float playerPosZ = 0f;
        public float playerRotY = 0f;

        // Tarla kareleri
        public List<SoilTileSaveData> soilTiles = new List<SoilTileSaveData>();

        // Çiftlik temizliği & tamir ilerlemesi
        public int repairMaterials = 0;
        public List<string> clearedWeedIDs = new List<string>();
        public List<string> repairedObjectIDs = new List<string>();

        // Yan görevler
        public int lastCatPetDay = 0;
        public bool weedQuestDone = false;
        public bool fenceQuestDone = false;
        public List<string> pettedAnimals = new List<string>();
        public List<string> metVillagers = new List<string>();
        public bool animalQuestDone = false;
        public bool villagerQuestDone = false;
        public List<string> sideSteps = new List<string>();
        public List<string> sideQuestsDone = new List<string>();
        public List<string> completedCarnivalSpots = new List<string>();
        public List<string> earnedCarnivalRewards = new List<string>();
        public List<string> giftedCarnivalRewards = new List<string>();
        public List<AnimalCareSaveEntry> animalCareRecords = new List<AnimalCareSaveEntry>();

        // Su kabı seviyesi
        public bool hasWaterData = false;
        public int currentWater = 6;

        // Kayıt özeti
        public string saveSummary = "";
        public string savedAtRealTime = "";
    }

    private static SaveData pendingLoadedData = null;

    public static string SaveFilePath => Path.Combine(Application.persistentDataPath, "savegame.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        pendingLoadedData = null;
        SceneManager.sceneLoaded -= OnLoadedSceneReady;
    }

    public static bool HasSaveFile()
    {
        return File.Exists(SaveFilePath);
    }

    public static void DeleteSave()
    {
        try
        {
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
                Debug.Log("[SaveSystem] Kayıt dosyası silindi.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SaveSystem] Kayıt silinirken hata oluştu: {ex.Message}");
        }
    }

    public static bool TryGetSaveSummary(out string summary)
    {
        summary = "";
        if (!HasSaveFile()) return false;

        try
        {
            string json = File.ReadAllText(SaveFilePath, Encoding.UTF8);
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            if (data == null) return false;

            if (!string.IsNullOrEmpty(data.saveSummary))
            {
                summary = data.saveSummary;
            }
            else
            {
                summary = $"Gün {data.currentDay} - {FormatTimeOfDay(data.timeOfDay)}";
            }
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveSystem] Kayıt özeti okunamadı: {ex.Message}");
            return false;
        }
    }

    public static bool SaveGame()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(activeScene) || activeScene == "MainMenu" || activeScene == "IntroScene")
        {
            Debug.LogWarning("[SaveSystem] MainMenu veya IntroScene sahnesinde kayıt alınamaz.");
            return false;
        }

        try
        {
            SaveData data = new SaveData();
            data.sceneName = activeScene;

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                data.currentDay = gm.currentDay;
                data.timeOfDay = gm.timeOfDay;
                data.harvestedCrops = gm.harvestedCrops;
                data.hasTalkedToKeeperDay1 = gm.hasTalkedToKeeperDay1;
                data.hasReceivedDeliveryQuestDay2 = gm.hasReceivedDeliveryQuestDay2;
                data.hasDeliveredPumpkins = gm.hasDeliveredPumpkins;
                data.hasReceivedWheatQuestDay3 = gm.hasReceivedWheatQuestDay3;
                data.hasResolvedFlourArgument = gm.hasResolvedFlourArgument;
                data.hasStartedCarnival = gm.hasStartedCarnival;
                data.hasSeenNight1Dream = gm.hasSeenNight1Dream;
                data.hasSeenGirlSmileDream = gm.hasSeenGirlSmileDream;
                data.hasSeenFlowerBloomCinematic = gm.hasSeenFlowerBloomCinematic;

                data.hasInventoryData = true;
                data.pumpkinSeeds = gm.GetSeedCount(CropType.Pumpkin);
                data.wheatSeeds = gm.GetSeedCount(CropType.Wheat);
                data.cornSeeds = gm.GetSeedCount(CropType.Corn);
                data.pumpkinHarvested = gm.GetCropCount(CropType.Pumpkin);
                data.wheatHarvested = gm.GetCropCount(CropType.Wheat);
                data.cornHarvested = gm.GetCropCount(CropType.Corn);
                data.selectedSeed = gm.selectedSeed;

                data.repairMaterials = Mathf.Max(0, gm.repairMaterials);
                data.clearedWeedIDs = gm.clearedWeedIDs != null
                    ? new List<string>(gm.clearedWeedIDs)
                    : new List<string>();
                data.repairedObjectIDs = gm.repairedObjectIDs != null
                    ? new List<string>(gm.repairedObjectIDs)
                    : new List<string>();

                data.lastCatPetDay = gm.lastCatPetDay;
                data.weedQuestDone = gm.weedQuestDone;
                data.fenceQuestDone = gm.fenceQuestDone;
                data.pettedAnimals = new List<string>(gm.pettedAnimals);
                data.metVillagers = new List<string>(gm.metVillagers);
                data.animalQuestDone = gm.animalQuestDone;
                data.villagerQuestDone = gm.villagerQuestDone;
                data.sideSteps = new List<string>(gm.sideSteps);
                data.sideQuestsDone = new List<string>(gm.sideQuestsDone);
                data.completedCarnivalSpots = gm.completedCarnivalSpots != null
                    ? new List<string>(gm.completedCarnivalSpots)
                    : new List<string>();
                data.earnedCarnivalRewards = gm.earnedCarnivalRewards != null
                    ? new List<string>(gm.earnedCarnivalRewards)
                    : new List<string>();
                data.giftedCarnivalRewards = gm.giftedCarnivalRewards != null
                    ? new List<string>(gm.giftedCarnivalRewards)
                    : new List<string>();
                data.animalCareRecords = gm.animalCareRecords != null
                    ? new List<AnimalCareSaveEntry>(gm.animalCareRecords)
                    : new List<AnimalCareSaveEntry>();

                data.hasWaterData = true;
                data.currentWater = Mathf.Clamp(gm.currentWater, 0, Mathf.Max(1, gm.maxWater));
            }
            else
            {
                if (DayNightCycle.Instance != null)
                {
                    data.currentDay = DayNightCycle.Instance.currentDay;
                    data.timeOfDay = DayNightCycle.Instance.timeOfDay;
                }
                if (PlayerToolController.Instance != null)
                {
                    data.harvestedCrops = PlayerToolController.Instance.harvestedCrops;
                }
            }

            // Oyuncu pozisyonu ve Y rotasyonu
            GameObject player = FindPlayerObject();
            if (player != null)
            {
                Vector3 pos = player.transform.position;
                data.hasPlayerPosition = true;
                data.playerPosX = pos.x;
                data.playerPosY = pos.y;
                data.playerPosZ = pos.z;
                data.playerRotY = player.transform.eulerAngles.y;
            }

            // Tarla karelerini serileştir (önce GameManager'daki kalıcı tablo, yoksa aktif sahnedeki kareler)
            HashSet<string> addedKeys = new HashSet<string>();
            if (gm != null && gm.SoilTileStates != null && gm.SoilTileStates.Count > 0)
            {
                foreach (KeyValuePair<string, GameManager.SoilTileState> kvp in gm.SoilTileStates)
                {
                    if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;

                    data.soilTiles.Add(new SoilTileSaveData
                    {
                        tileKey = kvp.Key,
                        isPlowed = kvp.Value.isPlowed,
                        isPlanted = kvp.Value.isPlanted,
                        isWatered = kvp.Value.isWatered,
                        growthStage = kvp.Value.growthStage,
                        plantedCrop = kvp.Value.plantedCrop
                    });
                    addedKeys.Add(kvp.Key);
                }
            }

            if (SoilTile.allTiles != null)
            {
                foreach (SoilTile tile in SoilTile.allTiles)
                {
                    if (tile == null) continue;
                    string key = tile.GetTileKey();
                    if (addedKeys.Contains(key)) continue;

                    tile.ExportState(out bool plowed, out bool planted, out bool watered, out int stage, out CropType crop);
                    if (plowed || planted || watered || stage > 0)
                    {
                        data.soilTiles.Add(new SoilTileSaveData
                        {
                            tileKey = key,
                            isPlowed = plowed,
                            isPlanted = planted,
                            isWatered = watered,
                            growthStage = stage,
                            plantedCrop = crop
                        });
                        addedKeys.Add(key);
                    }
                }
            }

            string timeStr = gm != null ? gm.GetTimeString() : FormatTimeOfDay(data.timeOfDay);
            data.saveSummary = $"Gün {data.currentDay} - {timeStr}";
            data.savedAtRealTime = DateTime.Now.ToString("dd.MM.yyyy HH:mm");

            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(SaveFilePath, json, new UTF8Encoding(false));

            Debug.Log($"[SaveSystem] Oyun kaydedildi ({data.saveSummary}, Sahne: {data.sceneName}) -> {SaveFilePath}");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SaveSystem] Oyun kaydedilirken hata oluştu: {ex.Message}");
            return false;
        }
    }

    public static bool LoadGame()
    {
        if (!HasSaveFile())
        {
            Debug.LogWarning("[SaveSystem] Kayıt dosyası bulunamadı.");
            return false;
        }

        try
        {
            string json = File.ReadAllText(SaveFilePath, Encoding.UTF8);
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || string.IsNullOrEmpty(data.sceneName))
            {
                Debug.LogError("[SaveSystem] Kayıt dosyası geçersiz veya bozuk.");
                return false;
            }

            // GameManager'ı garantiye al ve tüm verileri geri yükle
            GameManager gm = GameManager.EnsureInstance();
            gm.currentDay = data.currentDay;
            gm.timeOfDay = data.timeOfDay;
            gm.harvestedCrops = data.harvestedCrops;
            gm.hasTalkedToKeeperDay1 = data.hasTalkedToKeeperDay1;
            gm.hasReceivedDeliveryQuestDay2 = data.hasReceivedDeliveryQuestDay2;
            gm.hasDeliveredPumpkins = data.hasDeliveredPumpkins;
            gm.hasReceivedWheatQuestDay3 = data.hasReceivedWheatQuestDay3;
            gm.hasResolvedFlourArgument = data.hasResolvedFlourArgument;
            gm.hasStartedCarnival = data.hasStartedCarnival;
            gm.hasSeenNight1Dream = data.hasSeenNight1Dream;
            gm.hasSeenGirlSmileDream = data.hasSeenGirlSmileDream;
            gm.hasSeenFlowerBloomCinematic = data.hasSeenFlowerBloomCinematic;

            if (data.hasInventoryData)
            {
                gm.InitializeInventory(false);
                gm.SetSeedCount(CropType.Pumpkin, data.pumpkinSeeds);
                gm.SetSeedCount(CropType.Wheat, data.wheatSeeds);
                gm.SetSeedCount(CropType.Corn, data.cornSeeds);
                gm.SetCropCount(CropType.Pumpkin, data.pumpkinHarvested);
                gm.SetCropCount(CropType.Wheat, data.wheatHarvested);
                gm.SetCropCount(CropType.Corn, data.cornHarvested);
                gm.SetSelectedSeed(data.selectedSeed != CropType.None ? data.selectedSeed : CropType.Pumpkin);
            }
            else
            {
                gm.InitializeInventory(true);
                if (data.harvestedCrops > 0)
                    gm.SetCropCount(CropType.Pumpkin, data.harvestedCrops);
            }

            gm.repairMaterials = Mathf.Max(0, data.repairMaterials);
            gm.clearedWeedIDs = data.clearedWeedIDs != null
                ? new List<string>(data.clearedWeedIDs)
                : new List<string>();
            gm.repairedObjectIDs = data.repairedObjectIDs != null
                ? new List<string>(data.repairedObjectIDs)
                : new List<string>();

            gm.lastCatPetDay = data.lastCatPetDay;
            gm.weedQuestDone = data.weedQuestDone;
            gm.fenceQuestDone = data.fenceQuestDone;
            gm.pettedAnimals = data.pettedAnimals != null ? new List<string>(data.pettedAnimals) : new List<string>();
            gm.metVillagers = data.metVillagers != null ? new List<string>(data.metVillagers) : new List<string>();
            gm.animalQuestDone = data.animalQuestDone;
            gm.villagerQuestDone = data.villagerQuestDone;
            gm.sideSteps = data.sideSteps != null ? new List<string>(data.sideSteps) : new List<string>();
            gm.sideQuestsDone = data.sideQuestsDone != null ? new List<string>(data.sideQuestsDone) : new List<string>();
            gm.completedCarnivalSpots = data.completedCarnivalSpots != null ? new List<string>(data.completedCarnivalSpots) : new List<string>();
            gm.earnedCarnivalRewards = data.earnedCarnivalRewards != null ? new List<string>(data.earnedCarnivalRewards) : new List<string>();
            gm.giftedCarnivalRewards = data.giftedCarnivalRewards != null ? new List<string>(data.giftedCarnivalRewards) : new List<string>();
            gm.animalCareRecords = data.animalCareRecords != null
                ? new List<AnimalCareSaveEntry>(data.animalCareRecords)
                : new List<AnimalCareSaveEntry>();

            if (data.hasWaterData)
                gm.SetWater(data.currentWater);
            else
                gm.RefillWater();

            gm.ClearSoilTileStates();
            if (data.soilTiles != null)
            {
                foreach (SoilTileSaveData tileData in data.soilTiles)
                {
                    if (tileData == null || string.IsNullOrEmpty(tileData.tileKey)) continue;
                    gm.SaveSoilTileState(
                        tileData.tileKey,
                        tileData.isPlowed,
                        tileData.isPlanted,
                        tileData.isWatered,
                        tileData.growthStage,
                        tileData.plantedCrop
                    );
                }
            }

            // Sahne geçişi öncesi çakışma ve kilitleri temizle
            SceneDoor.lastUsedDoorID = "";
            Time.timeScale = 1f;
            PauseMenuManager.isPaused = false;
            NPCDialogue.isDialogueActive = false;
            EndingManager.isEndingActive = false;
            FlowerBloomCinematic.isCinematicActive = false;

            string targetScene = ResolveLoadableSceneName(data.sceneName);
            if (string.IsNullOrEmpty(targetScene) || !Application.CanStreamedLevelBeLoaded(targetScene))
            {
                Debug.LogError($"[SaveSystem] Hedef sahne '{targetScene}' Build Settings listesinde bulunamadı!");
                return false;
            }

            pendingLoadedData = data;
            SceneManager.sceneLoaded -= OnLoadedSceneReady;
            SceneManager.sceneLoaded += OnLoadedSceneReady;

            if (!SceneFader.IsFading)
            {
                SceneFader.FadeAndLoadScene(targetScene);
            }
            else
            {
                SceneManager.LoadScene(targetScene);
            }
            Debug.Log($"[SaveSystem] Kayıt yükleniyor ({data.saveSummary}, Sahne: {targetScene})");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SaveSystem] Kayıt yüklenirken hata oluştu: {ex.Message}");
            return false;
        }
    }

    static void OnLoadedSceneReady(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnLoadedSceneReady;

        SaveData data = pendingLoadedData;
        pendingLoadedData = null;

        if (data == null) return;

        if (data.hasPlayerPosition)
        {
            GameObject player = FindPlayerObject();
            if (player != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;

                ResetPlayerVelocity(player);

                player.transform.position = new Vector3(data.playerPosX, data.playerPosY, data.playerPosZ);
                Vector3 euler = player.transform.eulerAngles;
                euler.y = data.playerRotY;
                player.transform.eulerAngles = euler;
                Physics.SyncTransforms();

                ResetPlayerVelocity(player);

                if (cc != null) cc.enabled = true;

                if (PlayerToolController.Instance != null)
                {
                    PlayerToolController.Instance.SnapCameraToTarget();
                }
            }
        }

        if (DayNightCycle.Instance != null)
        {
            DayNightCycle.Instance.SyncFromGameManager();
        }

        int loadedDay = GameManager.Instance != null ? GameManager.Instance.currentDay : data.currentDay;
        WorldProgressionManager.EnsureInstance().ApplyDayAtmosphere(loadedDay);
        CarnivalConstructionManager.RefreshActiveInstance(snapLights: true);
    }

    static string ResolveLoadableSceneName(string requestedScene)
    {
        // Eski FarmScene / TownScene kayıtlarını öncelikli olarak güncel IslandScene sahnesine haritala
        if ((requestedScene == "FarmScene" || requestedScene == "TownScene") &&
            Application.CanStreamedLevelBeLoaded("IslandScene"))
        {
            return "IslandScene";
        }

        if (!string.IsNullOrEmpty(requestedScene) && Application.CanStreamedLevelBeLoaded(requestedScene))
            return requestedScene;

        if (Application.CanStreamedLevelBeLoaded("IslandScene"))
            return "IslandScene";

        return requestedScene;
    }

    static GameObject FindPlayerObject()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        return player;
    }

    static void ResetPlayerVelocity(GameObject player)
    {
        if (player == null) return;

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        Rigidbody2D rb2d = player.GetComponent<Rigidbody2D>();
        if (rb2d != null && rb2d.bodyType != RigidbodyType2D.Static)
        {
            rb2d.linearVelocity = Vector2.zero;
            rb2d.angularVelocity = 0f;
        }
    }

    static string FormatTimeOfDay(float timeOfDay)
    {
        float normalized = Mathf.Repeat(Mathf.Max(0f, timeOfDay), 1f);
        float hoursFloat = normalized * 24f;
        int totalHours = Mathf.FloorToInt(hoursFloat);
        int minutes = Mathf.FloorToInt((hoursFloat - totalHours) * 60f);
        return string.Format("{0:00}:{1:00}", totalHours, minutes);
    }
}
