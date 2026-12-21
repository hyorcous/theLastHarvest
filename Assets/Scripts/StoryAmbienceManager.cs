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

    [Header("Ortak / Rüzgâr Katmanları (Stage 1–4)")]
    public AudioClip windDeadClip;          // amb_wind_dead (Stage 1–2 baskın)
    public AudioClip breezeWarmClip;        // amb_breeze_warm (Stage 3–4 baskın)
    [Range(0f, 1f)] public float windLayerVolume = 0.65f;

    [Header("Gündüz Yaşamı Katmanları")]
    public AudioClip birdsSparseClip;       // amb_birds_sparse (Stage 2)
    public AudioClip birdsLushClip;         // amb_birds_lush (Stage 3–4)
    public AudioClip insectsMeadowClip;     // amb_insects_meadow (opsiyonel, Stage 3–4)
    [Range(0f, 1f)] public float birdsLayerVolume = 0.58f;
    [Range(0f, 1f)] public float insectsLayerVolume = 0.40f;

    [Header("Gece Katmanları")]
    public AudioClip nightDeadClip;         // amb_night_dead (Stage 1)
    public AudioClip cricketsSparseClip;    // amb_crickets_sparse (Stage 2)
    public AudioClip cricketsLushClip;      // amb_crickets_lush (Stage 3–4)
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

    [Header("Tek Klip Yedek Ruh Hali (Eksik Katmanlarda Filtre & Pitch)")]
    public float[] stageFallbackLowPassHz = new float[] { 1650f, 4200f, 11000f, 22000f };
    public float[] stageFallbackPitch = new float[] { 0.92f, 0.95f, 0.98f, 1.00f };

    private class AmbienceChannel
    {
        public string name;
        public AudioSource source;
        public AudioLowPassFilter lowPass;
        public float currentVolume;
        public float currentCutoff = 22000f;
        public float currentPitch = 1f;
    }

    private AmbienceChannel chWindDead;
    private AmbienceChannel chBreezeWarm;
    private AmbienceChannel chBirdsSparse;
    private AmbienceChannel chBirdsLush;
    private AmbienceChannel chInsectsMeadow;
    private AmbienceChannel chNightDead;
    private AmbienceChannel chCricketsSparse;
    private AmbienceChannel chCricketsLush;
    private AmbienceChannel[] allChannels;

    private float userAmbiencePrefMultiplier = 1f;
    private int activeStage = 1;
    private bool isCurrentSceneIndoor = false;
    private bool isCurrentSceneMuted = false;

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
        if (birdsSparseClip == null && other.birdsSparseClip != null) birdsSparseClip = other.birdsSparseClip;
        if (birdsLushClip == null && other.birdsLushClip != null) birdsLushClip = other.birdsLushClip;
        if (insectsMeadowClip == null && other.insectsMeadowClip != null) insectsMeadowClip = other.insectsMeadowClip;
        if (nightDeadClip == null && other.nightDeadClip != null) nightDeadClip = other.nightDeadClip;
        if (cricketsSparseClip == null && other.cricketsSparseClip != null) cricketsSparseClip = other.cricketsSparseClip;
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

        if (stageFallbackLowPassHz == null || stageFallbackLowPassHz.Length < 4)
            stageFallbackLowPassHz = new float[] { 1650f, 4200f, 11000f, 22000f };

        if (stageFallbackPitch == null || stageFallbackPitch.Length < 4)
            stageFallbackPitch = new float[] { 0.92f, 0.95f, 0.98f, 1.00f };
    }

    void LoadOptionalResourcesFallbacks()
    {
        if (windDeadClip == null) windDeadClip = TryLoadAmbienceResource("amb_wind_dead");
        if (breezeWarmClip == null) breezeWarmClip = TryLoadAmbienceResource("amb_breeze_warm");
        if (birdsSparseClip == null) birdsSparseClip = TryLoadAmbienceResource("amb_birds_sparse");
        if (birdsLushClip == null) birdsLushClip = TryLoadAmbienceResource("amb_birds_lush");
        if (insectsMeadowClip == null) insectsMeadowClip = TryLoadAmbienceResource("amb_insects_meadow");
        if (nightDeadClip == null) nightDeadClip = TryLoadAmbienceResource("amb_night_dead");
        if (cricketsSparseClip == null) cricketsSparseClip = TryLoadAmbienceResource("amb_crickets_sparse");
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
        chBirdsSparse = CreateChannel("Amb_BirdsSparse", birdsSparseClip);
        chBirdsLush = CreateChannel("Amb_BirdsLush", birdsLushClip);
        chInsectsMeadow = CreateChannel("Amb_InsectsMeadow", insectsMeadowClip);
        chNightDead = CreateChannel("Amb_NightDead", nightDeadClip);
        chCricketsSparse = CreateChannel("Amb_CricketsSparse", cricketsSparseClip);
        chCricketsLush = CreateChannel("Amb_CricketsLush", cricketsLushClip);

        allChannels = new AmbienceChannel[]
        {
            chWindDead,
            chBreezeWarm,
            chBirdsSparse,
            chBirdsLush,
            chInsectsMeadow,
            chNightDead,
            chCricketsSparse,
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
            currentCutoff = 22000f,
            currentPitch = 1f
        };
    }

    void AssignClipsToChannels()
    {
        if (allChannels == null) return;
        AssignClip(chWindDead, windDeadClip);
        AssignClip(chBreezeWarm, breezeWarmClip);
        AssignClip(chBirdsSparse, birdsSparseClip);
        AssignClip(chBirdsLush, birdsLushClip);
        AssignClip(chInsectsMeadow, insectsMeadowClip);
        AssignClip(chNightDead, nightDeadClip);
        AssignClip(chCricketsSparse, cricketsSparseClip);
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
        // PauseMenuManager'ın Master ses ayarı AudioListener.volume üzerinden global uygulanır;
        // burada yalnızca PlayerPrefs'teki Master değerinin 0 olup olmadığını senkron tutarız.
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
        // AudioListener.volume zaten PauseMenuManager tarafından güncellenir;
        // PlayerPrefs ambiyans çarpanını da tazele.
        userAmbiencePrefMultiplier = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAmbienceVolume, 1f));
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EvaluateSceneContext(scene.name);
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

        // Global çarpanlar (Sahne + İç Mekân + Diyalog/Sinematik + Pause)
        float globalGain = masterAmbienceVolume * userAmbiencePrefMultiplier;

        if (isCurrentSceneMuted || EndingManager.isEndingActive)
        {
            globalGain = 0f;
        }
        else
        {
            if (isCurrentSceneIndoor)
            {
                globalGain *= indoorVolumeMultiplier;
            }

            bool isDialogueOrCinematic =
                NPCDialogue.isDialogueActive ||
                CozyDialogueUI.IsOpen ||
                FlowerBloomCinematic.isCinematicActive;

            if (isDialogueOrCinematic)
            {
                globalGain *= dialogueDuckMultiplier;
            }

            if (PauseMenuManager.isPaused)
            {
                globalGain *= pauseDuckMultiplier;
            }

            // Uyurken ortam sesleri tamamen susar (rüya sesi kendi kaynağından çalar)
            if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
            {
                globalGain = 0f;
            }
        }

        // Gün / Gece yumuşak eğri ağırlığı
        float timeOfDay = GetCurrentNormalizedTime();
        float dayWeight = Mathf.Clamp01(dayWeightCurve.Evaluate(timeOfDay));
        float nightWeight = 1f - dayWeight;

        int stageIdx = Mathf.Clamp(activeStage - 1, 0, 3);
        float fallbackCutoff = stageFallbackLowPassHz[stageIdx];
        float fallbackPitch = stageFallbackPitch[stageIdx];

        // --- 1. Rüzgâr Katmanları (Tek klip yedeği destekli) ---
        float tWindDead = 0f;
        float tBreezeWarm = 0f;
        bool singleWindFallback = false;

        bool hasWindDead = windDeadClip != null;
        bool hasBreezeWarm = breezeWarmClip != null;

        if (hasWindDead && hasBreezeWarm)
        {
            // Stage 1: %100 dead | Stage 2: %75 dead / %25 warm | Stage 3: %25 dead / %75 warm | Stage 4: %0 dead / %100 warm
            float warmRatio = stageIdx == 0 ? 0f : (stageIdx == 1 ? 0.25f : (stageIdx == 2 ? 0.75f : 1f));
            tWindDead = (1f - warmRatio) * windLayerVolume;
            tBreezeWarm = warmRatio * windLayerVolume;
        }
        else if (hasWindDead)
        {
            tWindDead = windLayerVolume;
            singleWindFallback = true;
        }
        else if (hasBreezeWarm)
        {
            tBreezeWarm = windLayerVolume;
            singleWindFallback = true;
        }

        // --- 2. Gündüz Yaşamı Katmanları ---
        float tBirdsSparse = 0f;
        float tBirdsLush = 0f;
        float tInsects = 0f;
        bool singleBirdFallback = false;

        bool hasBirdsSparse = birdsSparseClip != null;
        bool hasBirdsLush = birdsLushClip != null;

        if (activeStage == 2)
        {
            if (hasBirdsSparse) tBirdsSparse = birdsLayerVolume * dayWeight;
            else if (hasBirdsLush) { tBirdsLush = birdsLayerVolume * 0.55f * dayWeight; singleBirdFallback = true; }
        }
        else if (activeStage >= 3)
        {
            float lushBoost = activeStage == 4 ? 1.0f : 0.85f;
            if (hasBirdsLush) tBirdsLush = birdsLayerVolume * lushBoost * dayWeight;
            else if (hasBirdsSparse) { tBirdsSparse = birdsLayerVolume * lushBoost * dayWeight; singleBirdFallback = true; }

            if (insectsMeadowClip != null)
            {
                float insectBoost = activeStage == 4 ? 1.0f : 0.70f;
                tInsects = insectsLayerVolume * insectBoost * dayWeight;
            }
        }

        // --- 3. Gece Katmanları ---
        float tNightDead = 0f;
        float tCricketsSparse = 0f;
        float tCricketsLush = 0f;
        bool singleNightFallback = false;

        bool hasNightDead = nightDeadClip != null;
        bool hasCricketsSparse = cricketsSparseClip != null;
        bool hasCricketsLush = cricketsLushClip != null;

        if (activeStage == 1)
        {
            if (hasNightDead) tNightDead = nightLayerVolume * nightWeight;
            else if (hasCricketsSparse) { tCricketsSparse = nightLayerVolume * 0.35f * nightWeight; singleNightFallback = true; }
        }
        else if (activeStage == 2)
        {
            if (hasCricketsSparse) tCricketsSparse = nightLayerVolume * nightWeight;
            else if (hasNightDead) { tNightDead = nightLayerVolume * 0.70f * nightWeight; singleNightFallback = true; }
            else if (hasCricketsLush) { tCricketsLush = nightLayerVolume * 0.50f * nightWeight; singleNightFallback = true; }
        }
        else // Stage 3–4
        {
            float nightBoost = activeStage == 4 ? 1.0f : 0.85f;
            if (hasCricketsLush) tCricketsLush = nightLayerVolume * nightBoost * nightWeight;
            else if (hasCricketsSparse) { tCricketsSparse = nightLayerVolume * nightBoost * nightWeight; singleNightFallback = true; }
            else if (hasNightDead) { tNightDead = nightLayerVolume * 0.55f * nightWeight; singleNightFallback = true; }
        }

        // --- 4. Her Katmana Yumuşak Volume, Low-Pass ve Pitch Uygula ---
        float baseCutoff = isCurrentSceneIndoor ? indoorLowPassCutoff : 22000f;

        UpdateChannel(chWindDead, tWindDead * globalGain,
            singleWindFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleWindFallback ? fallbackPitch : 1f, fadeRate, dt);

        UpdateChannel(chBreezeWarm, tBreezeWarm * globalGain,
            singleWindFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleWindFallback ? fallbackPitch : 1f, fadeRate, dt);

        UpdateChannel(chBirdsSparse, tBirdsSparse * globalGain,
            singleBirdFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleBirdFallback ? fallbackPitch : 1f, fadeRate, dt);

        UpdateChannel(chBirdsLush, tBirdsLush * globalGain,
            singleBirdFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleBirdFallback ? fallbackPitch : 1f, fadeRate, dt);

        UpdateChannel(chInsectsMeadow, tInsects * globalGain, baseCutoff, 1f, fadeRate, dt);

        UpdateChannel(chNightDead, tNightDead * globalGain,
            singleNightFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleNightFallback ? fallbackPitch : 1f, fadeRate, dt);

        UpdateChannel(chCricketsSparse, tCricketsSparse * globalGain,
            singleNightFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleNightFallback ? fallbackPitch : 1f, fadeRate, dt);

        UpdateChannel(chCricketsLush, tCricketsLush * globalGain,
            singleNightFallback ? Mathf.Min(baseCutoff, fallbackCutoff) : baseCutoff,
            singleNightFallback ? fallbackPitch : 1f, fadeRate, dt);
    }

    void UpdateChannel(AmbienceChannel ch, float targetVol, float targetCutoff, float targetPitch, float fadeRate, float dt)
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

        if (ch.currentVolume > 0.0005f)
        {
            if (!ch.source.isPlaying)
            {
                ch.source.Play();
            }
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

        ch.currentPitch = Mathf.MoveTowards(ch.currentPitch, Mathf.Clamp(targetPitch, 0.5f, 1.5f), 0.35f * dt);
        ch.source.pitch = ch.currentPitch;
    }
}
