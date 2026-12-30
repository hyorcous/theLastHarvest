using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class StoryAmbienceManager : MonoBehaviour
{
    public static StoryAmbienceManager Instance { get; private set; }

    public const string PrefAmbienceVolume = "Settings_AmbienceVolume";

    [Header("Genel Ambiyans Ayarları")]
    [Range(0f, 1f)] public float masterAmbienceVolume = 0.72f;
    [Min(0.2f)] public float crossfadeDuration = 3.5f;
    [Range(0.2f, 1f)] public float filterTransitionSpeed = 2.5f;

    [Header("Sahne Kuralları")]
    public string[] outdoorScenes = new string[]
    {
        "IslandScene",
        "FarmScene",
        "TownScene"
    };

    public string[] indoorScenes = new string[]
    {
        "HouseInteriorScene",
        "PlayerRoomScene"
    };

    public string[] mutedScenes = new string[]
    {
        "MainMenu",
        "IntroScene"
    };

    [Header("İç Mekân & Diyalog Dengelemesi")]
    [Range(0f, 1f)] public float indoorVolumeMultiplier = 0.32f;
    [Range(300f, 4000f)] public float indoorLowPassCutoff = 1050f;
    [Range(0f, 1f)] public float dialogueDuckMultiplier = 0.60f;
    [Range(0f, 1f)] public float pauseDuckMultiplier = 0.45f;

    [Header("Rüzgâr & Esinti Katmanları")]
    public AudioClip windDeadClip;          // Gün 1–3 soğuk rüzgâr (Gün 4'te 0)
    public AudioClip breezeWarmClip;        // Gün 2–4 kuşlu esinti (yalnızca gündüz)
    [Range(0f, 1f)] public float windLayerVolume = 0.65f;

    [Header("Gündüz Kuş Katmanı")]
    public AudioClip birdsLushClip;         // Gün 2–4 canlı kuş cıvıltısı (yalnızca gündüz)
    [Range(0f, 1f)] public float birdsLayerVolume = 0.58f;

    [Header("Gece Ambiyansı Katmanı")]
    public AudioClip cricketsLushClip;      // Gün 2–4 gece ambiyansı (Gün 1'de 0)
    [Range(0f, 1f)] public float nightLayerVolume = 0.56f;

    [Header("Gün / Gece Yumuşak Geçiş Eğrisi (X: timeOfDay 0..1, Y: Gündüz Ağırlığı 0..1)")]
    public AnimationCurve dayWeightCurve = new AnimationCurve(
        new Keyframe(0.00f, 0.00f),
        new Keyframe(0.20f, 0.00f), // 04:48
        new Keyframe(0.26f, 0.50f), // 06:15 şafak
        new Keyframe(0.32f, 1.00f), // 07:40 gündüz
        new Keyframe(0.73f, 1.00f), // 17:30 gündüz sonu
        new Keyframe(0.80f, 0.45f), // 19:12 günbatımı
        new Keyframe(0.86f, 0.00f), // 20:38 gece
        new Keyframe(1.00f, 0.00f)
    );

    [Header("Günlere Göre Katman Seviyeleri (Index 0=Gün 1 .. 3=Gün 4)")]
    [Tooltip("Soğuk/ıssız rüzgâr gündüz seviyesi (Gün 1 yüksek, Gün 4 tamamen 0).")]
    public float[] stageWindDeadDay = new float[] { 0.65f, 0.42f, 0.18f, 0.00f };
    [Tooltip("Soğuk/ıssız rüzgâr gece seviyesi (Gün 1 gece boğuk rüzgâr, Gün 4 tamamen 0).")]
    public float[] stageWindDeadNight = new float[] { 0.42f, 0.20f, 0.05f, 0.00f };
    [Tooltip("Soğuk rüzgârın gece low-pass kesim frekansı (Hz) — 1. gün gece boğuk atmosferi.")]
    [Range(400f, 8000f)] public float windDeadNightLowPassHz = 1450f;

    [Tooltip("Kuşlu sıcak esinti gündüz seviyesi (Gün 1 kesinlikle 0; gece dayWeight ile 0 olur).")]
    public float[] stageBreezeWarmDay = new float[] { 0.00f, 0.35f, 0.65f, 0.80f };
    [Tooltip("Canlı kuş cıvıltısı gündüz seviyesi (Gün 1 kesinlikle 0; gece dayWeight ile 0 olur).")]
    public float[] stageBirdsLushDay = new float[] { 0.00f, 0.08f, 0.55f, 0.95f };
    [Tooltip("Gece ambiyansı seviyesi (Gün 1 kesinlikle 0, Gün 2–4 kademeli artar).")]
    public float[] stageNightLife = new float[] { 0.00f, 0.35f, 0.70f, 1.00f };

    private class AmbienceChannel
    {
        public string name;
        public AudioSource source;
        public AudioLowPassFilter lowPass;
        public float currentVolume;
        public float currentCutoff = 22000f;
    }

    private AmbienceChannel chWindDead;
    private AmbienceChannel chBreezeWarm;
    private AmbienceChannel chBirdsLush;
    private AmbienceChannel chCricketsLush;
    private AmbienceChannel[] allChannels;

    private float userAmbiencePrefMultiplier = 1f;
    private int activeStage = 1;
    private bool isCurrentSceneIndoor = false;
    private bool isCurrentSceneMuted = false;
    private bool forcePostCinematicAmbienceBoost = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    public static StoryAmbienceManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        StoryAmbienceManager existing = FindAnyObjectByType<StoryAmbienceManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("StoryAmbienceManager");
        Instance = host.AddComponent<StoryAmbienceManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Instance.AdoptMissingClipsFrom(this);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        EnsureCurveAndArrays();
        LoadOptionalResourcesFallbacks();
        LoadUserAmbienceSetting();
        BuildAmbienceChannels();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        WorldProgressionManager.OnDayAtmosphereApplied -= HandleStageApplied;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleStageApplied;

        PauseMenuManager.OnMasterVolumeChanged -= HandleMasterVolumeChanged;
        PauseMenuManager.OnMasterVolumeChanged += HandleMasterVolumeChanged;

        EvaluateSceneContext(SceneManager.GetActiveScene().name);
        RefreshActiveStage();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleStageApplied;
        PauseMenuManager.OnMasterVolumeChanged -= HandleMasterVolumeChanged;

        if (Instance == this)
            Instance = null;
    }

    void OnValidate()
    {
        EnsureCurveAndArrays();
        crossfadeDuration = Mathf.Max(0.2f, crossfadeDuration);
    }

    void AdoptMissingClipsFrom(StoryAmbienceManager other)
    {
        if (other == null) return;
        if (windDeadClip == null && other.windDeadClip != null) windDeadClip = other.windDeadClip;
        if (breezeWarmClip == null && other.breezeWarmClip != null) breezeWarmClip = other.breezeWarmClip;
        if (birdsLushClip == null && other.birdsLushClip != null) birdsLushClip = other.birdsLushClip;
        if (cricketsLushClip == null && other.cricketsLushClip != null) cricketsLushClip = other.cricketsLushClip;

        AssignClipsToChannels();
    }

    void EnsureCurveAndArrays()
    {
        if (dayWeightCurve == null || dayWeightCurve.length < 2)
        {
            dayWeightCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.00f),
                new Keyframe(0.20f, 0.00f),
                new Keyframe(0.26f, 0.50f),
                new Keyframe(0.32f, 1.00f),
                new Keyframe(0.73f, 1.00f),
                new Keyframe(0.80f, 0.45f),
                new Keyframe(0.86f, 0.00f),
                new Keyframe(1.00f, 0.00f)
            );
        }

        if (stageWindDeadDay == null || stageWindDeadDay.Length < 4)
            stageWindDeadDay = new float[] { 0.65f, 0.42f, 0.18f, 0.00f };

        if (stageWindDeadNight == null || stageWindDeadNight.Length < 4)
            stageWindDeadNight = new float[] { 0.42f, 0.20f, 0.05f, 0.00f };

        if (stageBreezeWarmDay == null || stageBreezeWarmDay.Length < 4)
            stageBreezeWarmDay = new float[] { 0.00f, 0.35f, 0.65f, 0.80f };

        if (stageBirdsLushDay == null || stageBirdsLushDay.Length < 4)
            stageBirdsLushDay = new float[] { 0.00f, 0.08f, 0.55f, 0.95f };

        if (stageNightLife == null || stageNightLife.Length < 4)
            stageNightLife = new float[] { 0.00f, 0.35f, 0.70f, 1.00f };
    }

    void LoadOptionalResourcesFallbacks()
    {
        if (windDeadClip == null) windDeadClip = TryLoadAmbienceResource("amb_wind_dead");
        if (breezeWarmClip == null) breezeWarmClip = TryLoadAmbienceResource("amb_breeze_warm");
        if (birdsLushClip == null) birdsLushClip = TryLoadAmbienceResource("amb_birds_lush");
        if (cricketsLushClip == null) cricketsLushClip = TryLoadAmbienceResource("amb_crickets_lush");
    }

    static AudioClip TryLoadAmbienceResource(string clipName)
    {
        AudioClip clip = Resources.Load<AudioClip>("Audio/Ambience/" + clipName);
        if (clip == null) clip = Resources.Load<AudioClip>("Audio/" + clipName);
        return clip;
    }

    void BuildAmbienceChannels()
    {
        chWindDead = CreateChannel("Amb_WindDead", windDeadClip);
        chBreezeWarm = CreateChannel("Amb_BreezeWarm", breezeWarmClip);
        chBirdsLush = CreateChannel("Amb_BirdsLush", birdsLushClip);
        chCricketsLush = CreateChannel("Amb_CricketsLush", cricketsLushClip);

        allChannels = new AmbienceChannel[]
        {
            chWindDead,
            chBreezeWarm,
            chBirdsLush,
            chCricketsLush
        };
    }

    AmbienceChannel CreateChannel(string childName, AudioClip clip)
    {
        Transform existing = transform.Find(childName);
        GameObject child = existing != null ? existing.gameObject : new GameObject(childName);
        child.transform.SetParent(transform, false);

        AudioSource src = child.GetComponent<AudioSource>();
        if (src == null) src = child.AddComponent<AudioSource>();
        src.clip = clip;
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 0f;
        src.pitch = 1f;

        AudioLowPassFilter lpf = child.GetComponent<AudioLowPassFilter>();
        if (lpf == null) lpf = child.AddComponent<AudioLowPassFilter>();
        lpf.cutoffFrequency = 22000f;
        lpf.lowpassResonanceQ = 1f;

        return new AmbienceChannel
        {
            name = childName,
            source = src,
            lowPass = lpf,
            currentVolume = 0f,
            currentCutoff = 22000f
        };
    }

    void AssignClipsToChannels()
    {
        if (allChannels == null) return;
        AssignClip(chWindDead, windDeadClip);
        AssignClip(chBreezeWarm, breezeWarmClip);
        AssignClip(chBirdsLush, birdsLushClip);
        AssignClip(chCricketsLush, cricketsLushClip);
    }

    static void AssignClip(AmbienceChannel ch, AudioClip clip)
    {
        if (ch == null || ch.source == null) return;
        if (ch.source.clip != clip)
        {
            ch.source.clip = clip;
            if (clip == null && ch.source.isPlaying)
                ch.source.Stop();
        }
    }

    void LoadUserAmbienceSetting()
    {
        userAmbiencePrefMultiplier = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAmbienceVolume, 1f));
        if (PlayerPrefs.HasKey(PauseMenuManager.PrefMasterVolume) && PauseMenuManager.Instance == null)
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PauseMenuManager.PrefMasterVolume, PauseMenuManager.DefaultMasterVolume));
        }
    }

    public void SetAmbienceVolumeMultiplier(float normalizedVolume)
    {
        userAmbiencePrefMultiplier = Mathf.Clamp01(normalizedVolume);
        PlayerPrefs.SetFloat(PrefAmbienceVolume, userAmbiencePrefMultiplier);
    }

    void HandleMasterVolumeChanged(float newMasterVolume)
    {
        userAmbiencePrefMultiplier = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAmbienceVolume, 1f));
    }

    public void ApplyPostCinematicLushAmbience(bool forceBoost = false)
    {
        if (forceBoost) forcePostCinematicAmbienceBoost = true;
        RefreshActiveStage();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EvaluateSceneContext(scene.name);
        if (GameManager.Instance == null || !GameManager.Instance.hasSeenFlowerBloomCinematic)
        {
            forcePostCinematicAmbienceBoost = false;
        }
        RefreshActiveStage();
    }

    void HandleStageApplied(int stage)
    {
        activeStage = Mathf.Clamp(stage, 1, 4);
    }

    void EvaluateSceneContext(string sceneName)
    {
        isCurrentSceneMuted = ContainsScene(mutedScenes, sceneName) || string.IsNullOrEmpty(sceneName);
        isCurrentSceneIndoor = !isCurrentSceneMuted && ContainsScene(indoorScenes, sceneName);
    }

    static bool ContainsScene(string[] list, string sceneName)
    {
        if (list == null || string.IsNullOrEmpty(sceneName)) return false;
        for (int i = 0; i < list.Length; i++)
        {
            if (string.Equals(list[i], sceneName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    void RefreshActiveStage()
    {
        if (GameManager.Instance != null)
        {
            activeStage = Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
        }
        else if (WorldProgressionManager.Instance != null)
        {
            activeStage = Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);
        }
    }

    float GetCurrentNormalizedTime()
    {
        if (GameManager.Instance != null)
            return Mathf.Repeat(GameManager.Instance.timeOfDay, 1f);
        if (DayNightCycle.Instance != null)
            return Mathf.Repeat(DayNightCycle.Instance.timeOfDay, 1f);
        return 0.35f;
    }

    void Update()
    {
        if (allChannels == null || allChannels.Length == 0) return;

        RefreshActiveStage();

        float dt = Time.unscaledDeltaTime;
        float fadeRate = crossfadeDuration > 0.05f ? (1f / crossfadeDuration) : 10f;

        // Global çarpanlar (Sahne + İç Mekân + Diyalog/Sinematik + Pause + Uyku)
        float globalGain = masterAmbienceVolume * userAmbiencePrefMultiplier;

        if (isCurrentSceneMuted || EndingManager.isEndingActive)
        {
            globalGain = 0f;
        }
        else
        {
            if (isCurrentSceneIndoor)
                globalGain *= indoorVolumeMultiplier;

            bool isDialogueOrCinematic =
                NPCDialogue.isDialogueActive ||
                CozyDialogueUI.IsOpen ||
                FlowerBloomCinematic.isCinematicActive;

            if (isDialogueOrCinematic)
                globalGain *= dialogueDuckMultiplier;

            if (PauseMenuManager.isPaused)
                globalGain *= pauseDuckMultiplier;

            if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
                globalGain = 0f;
        }

        // Gün / Gece yumuşak eğri ağırlığı
        float timeOfDay = GetCurrentNormalizedTime();
        float dayWeight = Mathf.Clamp01(dayWeightCurve.Evaluate(timeOfDay));
        float nightWeight = 1f - dayWeight;

        int stageIdx = Mathf.Clamp(activeStage - 1, 0, 3);
        bool postBloomBoost = (activeStage <= 2) &&
            (forcePostCinematicAmbienceBoost || (GameManager.Instance != null && GameManager.Instance.hasSeenFlowerBloomCinematic));
        float boostBlend = postBloomBoost ? 0.75f : 0f;
        int targetIdx = postBloomBoost ? 2 : stageIdx;

        // 1. Soğuk rüzgâr (Gün 1 yüksek -> Gün 4 tamamen 0; gece boğuk low-pass)
        float tWindDead = 0f;
        if (windDeadClip != null)
        {
            float windDayLevel = Mathf.Lerp(Mathf.Clamp01(stageWindDeadDay[stageIdx]), Mathf.Clamp01(stageWindDeadDay[targetIdx]), boostBlend);
            float windNightLevel = Mathf.Lerp(Mathf.Clamp01(stageWindDeadNight[stageIdx]), Mathf.Clamp01(stageWindDeadNight[targetIdx]), boostBlend);
            tWindDead = Mathf.Lerp(windNightLevel, windDayLevel, dayWeight);
        }

        // 2. Kuşlu esinti (Gün 1'de sinematik öncesi 0; sinematik sonrası veya Gün 2+ gündüz açılır)
        float tBreezeWarm = ((activeStage >= 2 || postBloomBoost) && breezeWarmClip != null)
            ? Mathf.Lerp(Mathf.Clamp01(stageBreezeWarmDay[stageIdx]), Mathf.Clamp01(stageBreezeWarmDay[targetIdx]), boostBlend) * dayWeight
            : 0f;

        // 3. Canlı kuş cıvıltısı (Gün 1'de sinematik öncesi 0; sinematik sonrası veya Gün 2+ gündüz açılır)
        float tBirdsLush = ((activeStage >= 2 || postBloomBoost) && birdsLushClip != null)
            ? Mathf.Lerp(Mathf.Clamp01(stageBirdsLushDay[stageIdx]), Mathf.Clamp01(stageBirdsLushDay[targetIdx]), boostBlend) * dayWeight
            : 0f;

        // 4. Gece ambiyansı (Gün 1'de sinematik öncesi 0; Gün 2–4 gece kademeli artar)
        float tCricketsLush = ((activeStage >= 2 || postBloomBoost) && cricketsLushClip != null)
            ? Mathf.Lerp(Mathf.Clamp01(stageNightLife[stageIdx]), Mathf.Clamp01(stageNightLife[targetIdx]), boostBlend) * nightLayerVolume * nightWeight
            : 0f;

        // Filtreler: yalnızca iç mekân low-pass ve soğuk rüzgârın gece boğukluğu (pitch hep 1f)
        float baseCutoff = isCurrentSceneIndoor ? indoorLowPassCutoff : 22000f;
        float windDeadCutoff = Mathf.Min(baseCutoff, Mathf.Lerp(22000f, windDeadNightLowPassHz, nightWeight));

        UpdateChannel(chWindDead, tWindDead * globalGain, windDeadCutoff, fadeRate, dt);
        UpdateChannel(chBreezeWarm, tBreezeWarm * globalGain, baseCutoff, fadeRate, dt);
        UpdateChannel(chBirdsLush, tBirdsLush * globalGain, baseCutoff, fadeRate, dt);
        UpdateChannel(chCricketsLush, tCricketsLush * globalGain, baseCutoff, fadeRate, dt);
    }

    void UpdateChannel(AmbienceChannel ch, float targetVol, float targetCutoff, float fadeRate, float dt)
    {
        if (ch == null || ch.source == null) return;

        if (ch.source.clip == null)
        {
            if (ch.source.isPlaying) ch.source.Stop();
            ch.currentVolume = 0f;
            return;
        }

        ch.currentVolume = Mathf.MoveTowards(ch.currentVolume, Mathf.Clamp01(targetVol), fadeRate * dt);
        ch.source.volume = ch.currentVolume;
        ch.source.pitch = 1f;

        if (ch.currentVolume > 0.0005f)
        {
            if (!ch.source.isPlaying)
                ch.source.Play();
        }
        else if (ch.source.isPlaying && targetVol <= 0.0001f)
        {
            ch.source.Stop();
        }

        if (ch.lowPass != null)
        {
            float lerpT = 1f - Mathf.Exp(-filterTransitionSpeed * dt);
            ch.currentCutoff = Mathf.Lerp(ch.currentCutoff, Mathf.Clamp(targetCutoff, 200f, 22000f), lerpT);
            ch.lowPass.cutoffFrequency = ch.currentCutoff;
        }
    }
}
