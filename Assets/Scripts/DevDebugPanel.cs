#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.SceneManagement;

public class DevDebugPanel : MonoBehaviour
{
    private static DevDebugPanel instance;
    public static bool IsOpen => instance != null && instance.isOpen;

    private bool isOpen = false;
    private Vector2 scrollPos = Vector2.zero;
    private string lastStatusMessage = "";
    private float statusTimer = 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (instance != null) return;

        DevDebugPanel existing = FindAnyObjectByType<DevDebugPanel>();
        if (existing != null)
        {
            instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return;
        }

        GameObject host = new GameObject("DevDebugPanel (EditorOnly)");
        instance = host.AddComponent<DevDebugPanel>();
        DontDestroyOnLoad(host);
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            isOpen = !isOpen;
            if (isOpen)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        if (isOpen)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        if (statusTimer > 0f)
        {
            statusTimer -= Time.unscaledDeltaTime;
            if (statusTimer <= 0f)
            {
                statusTimer = 0f;
                lastStatusMessage = "";
            }
        }
    }

    void SetStatus(string msg)
    {
        lastStatusMessage = msg;
        statusTimer = 2.6f;
        Debug.Log($"[DevDebugPanel] {msg}");
    }

    void ApplyDayChange(int targetDay)
    {
        GameManager gm = GameManager.EnsureInstance();
        gm.currentDay = Mathf.Clamp(targetDay, 1, 4);

        if (DayNightCycle.Instance != null)
            DayNightCycle.Instance.SyncFromGameManager();

        WorldProgressionManager.EnsureInstance().ApplyDayAtmosphere(gm.currentDay);
        NightTownGuideController.ResetProgress();
        NightTownGuideController.RefreshActiveInstance(snapImmediate: true);
        CarnivalConstructionManager.RefreshActiveInstance(snapLights: true);
        SetStatus($"Gün {gm.currentDay} uygulandı (Atmosfer + HUD yenilendi).");
    }

    void ApplyTimeShortcut(int hour, int minute, string label)
    {
        GameManager gm = GameManager.EnsureInstance();
        gm.SetTimeOfDay(hour, minute);
        SetStatus($"Saat {gm.GetTimeString()} ({label}) olarak ayarlandı.");
    }

    void TriggerQuickSleep()
    {
        GameManager gm = GameManager.EnsureInstance();

        if (gm.hasStartedCarnival)
        {
            isOpen = false;
            EndingManager.TriggerEnding();
            SetStatus("Karnaval tamamlandığı için Final & Jenerik başlatıldı.");
            return;
        }

        SleepDreamManager sdm = SleepDreamManager.Instance != null
            ? SleepDreamManager.Instance
            : FindAnyObjectByType<SleepDreamManager>();

        if (sdm == null)
        {
            GameObject host = new GameObject("SleepDreamManager (DebugTemp)");
            sdm = host.AddComponent<SleepDreamManager>();
        }

        if (sdm.IsSleeping)
        {
            SetStatus("Zaten bir uyku sekansı oynuyor.");
            return;
        }

        isOpen = false;
        sdm.StartSleepSequence(gm.currentDay, gm.NextDay);
        SetStatus($"Gün {gm.currentDay} uyku/rüya sekansı başlatıldı.");
    }

    void TriggerFlowerCinematicTest()
    {
        FlowerBloomCinematic cinematic = FindAnyObjectByType<FlowerBloomCinematic>();
        if (cinematic == null)
        {
            SetStatus("Bu sahnede FlowerBloomCinematic bileşeni bulunamadı.");
            return;
        }

        isOpen = false;
        cinematic.TestFlowerBloomCinematic();
        SetStatus("Çiçek açma sinematiği test modunda başlatıldı.");
    }

    void OnGUI()
    {
        if (!isOpen) return;

        GUI.depth = -200;

        Color prevColor = GUI.color;
        Color prevBg = GUI.backgroundColor;

        float width = 370f;
        float height = Mathf.Min(Screen.height - 28f, 650f);
        Rect panelRect = new Rect(14f, 14f, width, height);

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.padding = new RectOffset(10, 10, 8, 8);

        GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
        headerStyle.fontSize = 14;
        headerStyle.fontStyle = FontStyle.Bold;
        headerStyle.normal.textColor = new Color(1f, 0.88f, 0.52f, 1f);

        GUIStyle sectionStyle = new GUIStyle(GUI.skin.label);
        sectionStyle.fontSize = 12;
        sectionStyle.fontStyle = FontStyle.Bold;
        sectionStyle.normal.textColor = new Color(0.80f, 0.90f, 1f, 1f);

        GUIStyle infoStyle = new GUIStyle(GUI.skin.label);
        infoStyle.fontSize = 12;
        infoStyle.wordWrap = true;
        infoStyle.richText = true;
        infoStyle.normal.textColor = new Color(0.93f, 0.93f, 0.93f, 1f);

        GUIStyle btnStyle = new GUIStyle(GUI.skin.button);
        btnStyle.fontSize = 12;
        btnStyle.fontStyle = FontStyle.Bold;

        GUIStyle toggleStyle = new GUIStyle(GUI.skin.toggle);
        toggleStyle.fontSize = 12;
        toggleStyle.normal.textColor = Color.white;

        GUI.backgroundColor = new Color(0.06f, 0.065f, 0.085f, 0.93f);
        GUI.Box(panelRect, "", boxStyle);

        GUILayout.BeginArea(new Rect(panelRect.x + 10f, panelRect.y + 8f, panelRect.width - 20f, panelRect.height - 16f));

        // Başlık satırı
        GUILayout.BeginHorizontal();
        GUILayout.Label("DEV TEST PANELI [F1]", headerStyle);
        GUILayout.FlexibleSpace();
        GUI.backgroundColor = new Color(0.45f, 0.18f, 0.18f, 0.95f);
        if (GUILayout.Button("X", btnStyle, GUILayout.Width(26f), GUILayout.Height(22f)))
        {
            isOpen = false;
        }
        GUILayout.EndHorizontal();

        GUI.backgroundColor = new Color(0.22f, 0.25f, 0.34f, 0.95f);

        scrollPos = GUILayout.BeginScrollView(scrollPos);

        GameManager gm = GameManager.Instance;
        string sceneName = SceneManager.GetActiveScene().name;

        // 1. Durum Özeti
        GUILayout.Space(4f);
        GUILayout.Label("— Durum Özeti —", sectionStyle);
        if (gm != null)
        {
            int pumpkins = gm.GetCropCount(CropType.Pumpkin);
            int wheat = gm.GetCropCount(CropType.Wheat);
            int corn = gm.GetCropCount(CropType.Corn);

            string summary =
                $"Sahne: <b>{sceneName}</b>  |  Gün: <b>{gm.currentDay}</b> ({gm.GetTimeString()})\n" +
                $"Ekinler: Balkabağı <b>{pumpkins}</b> | Buğday <b>{wheat}</b> | Mısır <b>{corn}</b>\n" +
                $"Tamir Malzemesi: <b>{gm.repairMaterials}</b>\n" +
                $"Teslim: {BoolTag(gm.hasDeliveredPumpkins)}  |  Kız Rüyası: {BoolTag(gm.hasSeenGirlSmileDream)}\n" +
                $"Çiçek Sin.: {BoolTag(gm.hasSeenFlowerBloomCinematic)}  |  Karnaval: {BoolTag(gm.hasStartedCarnival)}";
            GUILayout.Label(summary, infoStyle);
        }
        else
        {
            GUILayout.Label($"Sahne: <b>{sceneName}</b>\n<i>GameManager.Instance henüz yok.</i>", infoStyle);
            if (GUILayout.Button("GameManager Oluştur", btnStyle, GUILayout.Height(24f)))
            {
                GameManager.EnsureInstance();
                SetStatus("GameManager oluşturuldu.");
            }
        }

        // 2. Gün Kontrolü
        GUILayout.Space(8f);
        GUILayout.Label("— Gün Kontrolü —", sectionStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Gün 1", btnStyle, GUILayout.Height(26f))) ApplyDayChange(1);
        if (GUILayout.Button("Gün 2", btnStyle, GUILayout.Height(26f))) ApplyDayChange(2);
        if (GUILayout.Button("Gün 3", btnStyle, GUILayout.Height(26f))) ApplyDayChange(3);
        if (GUILayout.Button("Gün 4", btnStyle, GUILayout.Height(26f))) ApplyDayChange(4);
        if (GUILayout.Button("+1 Gün", btnStyle, GUILayout.Height(26f)))
        {
            GameManager.EnsureInstance().NextDay();
            SetStatus($"NextDay() çağrıldı -> Gün {GameManager.Instance.currentDay}");
        }
        GUILayout.EndHorizontal();

        // 2b. Zaman / Saat Kısayolları
        GUILayout.Space(6f);
        GUILayout.Label("— Zaman / Saat —", sectionStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Sabah (06:30)", btnStyle, GUILayout.Height(25f))) ApplyTimeShortcut(6, 30, "Sabah");
        if (GUILayout.Button("Günbatımı (18:15)", btnStyle, GUILayout.Height(25f))) ApplyTimeShortcut(18, 15, "Günbatımı");
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Akşam (20:30)", btnStyle, GUILayout.Height(25f))) ApplyTimeShortcut(20, 30, "Akşam");
        if (GUILayout.Button("Geç Gece (23:45)", btnStyle, GUILayout.Height(25f))) ApplyTimeShortcut(23, 45, "Geç Gece");
        GUILayout.EndHorizontal();

        // 3. Envanter
        GUILayout.Space(8f);
        GUILayout.Label("— Envanter —", sectionStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+3 Balkabağı", btnStyle, GUILayout.Height(26f)))
        {
            GameManager.EnsureInstance().AddCrop(CropType.Pumpkin, 3);
            SetStatus("+3 Balkabağı eklendi.");
        }
        if (GUILayout.Button("+3 Buğday", btnStyle, GUILayout.Height(26f)))
        {
            GameManager.EnsureInstance().AddCrop(CropType.Wheat, 3);
            SetStatus("+3 Buğday eklendi.");
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+3 Mısır", btnStyle, GUILayout.Height(26f)))
        {
            GameManager.EnsureInstance().AddCrop(CropType.Corn, 3);
            SetStatus("+3 Mısır eklendi.");
        }
        if (GUILayout.Button("+5 Tamir Malzemesi", btnStyle, GUILayout.Height(26f)))
        {
            GameManager.EnsureInstance().AddRepairMaterial(5);
            SetStatus("+5 Tamir Malzemesi eklendi.");
        }
        GUILayout.EndHorizontal();

        // 4. Hikâye & Rüya Bayrakları (Toggle)
        if (gm != null)
        {
            GUILayout.Space(8f);
            GUILayout.Label("— Bayraklar (Anlık Toggle) —", sectionStyle);

            gm.hasDeliveredPumpkins = GUILayout.Toggle(gm.hasDeliveredPumpkins, " hasDeliveredPumpkins (2. Gün Anne)", toggleStyle);
            gm.hasSeenGirlSmileDream = GUILayout.Toggle(gm.hasSeenGirlSmileDream, " hasSeenGirlSmileDream (Kız Rüyası)", toggleStyle);
            gm.hasSeenFlowerBloomCinematic = GUILayout.Toggle(gm.hasSeenFlowerBloomCinematic, " hasSeenFlowerBloomCinematic (Çiçek)", toggleStyle);
            gm.hasReceivedWheatQuestDay3 = GUILayout.Toggle(gm.hasReceivedWheatQuestDay3, " hasReceivedWheatQuestDay3 (3. Gün Görev)", toggleStyle);
            gm.hasResolvedFlourArgument = GUILayout.Toggle(gm.hasResolvedFlourArgument, " hasResolvedFlourArgument (Un Tartışması)", toggleStyle);
            gm.hasStartedCarnival = GUILayout.Toggle(gm.hasStartedCarnival, " hasStartedCarnival (4. Gün Karnaval)", toggleStyle);
        }

        // 4b. 4. Gün Karnaval Ödülleri & Hediye Testi
        if (gm != null)
        {
            GUILayout.Space(8f);
            GUILayout.Label("— Karnaval Ödülleri (Gün 4) —", sectionStyle);
            int earnedCount = CarnivalRewardManager.GetEarnedCount();
            int giftedCount = CarnivalRewardManager.GetGiftedCount();
            GUILayout.Label($"Kazanılan: <b>{earnedCount}/{CarnivalRewardManager.TotalRewardCount}</b>  |  Kıza Verilen: <b>{giftedCount}/{CarnivalRewardManager.TotalRewardCount}</b>", infoStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+Çiçek Tacı", btnStyle, GUILayout.Height(24f)))
            {
                bool added = CarnivalRewardManager.TryAwardMinigameReward(CarnivalRewardManager.DuckShootingId);
                SetStatus(added ? "Ördek Vurma ödülü (Çiçek Tacı) verildi." : "Çiçek Tacı zaten kazanılmış.");
            }
            if (GUILayout.Button("+Balkabağı F.", btnStyle, GUILayout.Height(24f)))
            {
                bool added = CarnivalRewardManager.TryAwardMinigameReward(CarnivalRewardManager.RingTossId);
                SetStatus(added ? "Halka Atma ödülü (Balkabağı Feneri) verildi." : "Balkabağı Feneri zaten kazanılmış.");
            }
            if (GUILayout.Button("+Kurdele", btnStyle, GUILayout.Height(24f)))
            {
                bool added = CarnivalRewardManager.TryAwardMinigameReward(CarnivalRewardManager.WhackAMoleId);
                SetStatus(added ? "Köstebek Vurma ödülü (Kurdele) verildi." : "Kurdele zaten kazanılmış.");
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Kızın Yanına Işınlan", btnStyle, GUILayout.Height(25f)))
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
                if (player != null)
                {
                    CharacterController cc = player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    player.transform.position = new Vector3(59.9f, 0.1f, 3.4f);
                    if (cc != null) cc.enabled = true;
                    SetStatus("Oyuncu 4. gün Küçük Kız / Anne önüne ışınlandı.");
                }
                else
                {
                    SetStatus("Player objesi bulunamadı.");
                }
            }
            if (GUILayout.Button("Ödülleri Sıfırla", btnStyle, GUILayout.Height(25f)))
            {
                gm.earnedCarnivalRewards.Clear();
                gm.giftedCarnivalRewards.Clear();
                SetStatus("Karnaval ödül ve hediye kayıtları sıfırlandı.");
            }
            GUILayout.EndHorizontal();
        }

        // 5. Hızlı Sekans Testi
        GUILayout.Space(8f);
        GUILayout.Label("— Hızlı Sekans Testi —", sectionStyle);

        GUI.backgroundColor = new Color(0.20f, 0.34f, 0.28f, 0.95f);
        if (GUILayout.Button("Uyku / Rüya Başlat", btnStyle, GUILayout.Height(28f)))
        {
            TriggerQuickSleep();
        }

        if (GUILayout.Button("Çiçek Sinematiği Test", btnStyle, GUILayout.Height(28f)))
        {
            TriggerFlowerCinematicTest();
        }

        GUI.backgroundColor = new Color(0.36f, 0.28f, 0.16f, 0.95f);
        if (GUILayout.Button("Final & Jenerik Test", btnStyle, GUILayout.Height(28f)))
        {
            isOpen = false;
            EndingManager.TriggerEnding();
            SetStatus("Final & Jenerik başlatıldı.");
        }

        GUI.backgroundColor = new Color(0.42f, 0.18f, 0.18f, 0.95f);
        if (GUILayout.Button("Oyunu Sıfırla (ResetGame)", btnStyle, GUILayout.Height(28f)))
        {
            GameManager.EnsureInstance().ResetGame();
            if (DayNightCycle.Instance != null)
                DayNightCycle.Instance.SyncFromGameManager();
            SetStatus("GameManager.ResetGame() ile oyun 1. güne sıfırlandı.");
        }

        if (!string.IsNullOrEmpty(lastStatusMessage))
        {
            GUILayout.Space(6f);
            GUIStyle statusStyle = new GUIStyle(infoStyle);
            statusStyle.normal.textColor = new Color(0.65f, 0.96f, 0.68f, 1f);
            GUILayout.Label(lastStatusMessage, statusStyle);
        }

        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.color = prevColor;
        GUI.backgroundColor = prevBg;
    }

    static string BoolTag(bool val)
    {
        return val ? "<color=#7CFF8B><b>ON</b></color>" : "<color=#FF8A8A>OFF</color>";
    }
}
#endif
