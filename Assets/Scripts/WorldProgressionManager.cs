using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class WorldProgressionManager : MonoBehaviour
{
    [Serializable]
    public class DayAtmosphereProfile
    {
        public string label = "Gün";

        [Header("Sis (Fog) Ayarları")]
        public bool enableFog = true;
        public Color fogColor = new Color(0.75f, 0.78f, 0.80f, 1f);
        public float fogDensity = 0.008f;

        [Header("Ortam ve Güneş Işığı")]
        public Color ambientSkyColor = new Color(0.65f, 0.68f, 0.72f, 1f);
        public Color sunTintColor = Color.white;
        [Range(0.2f, 2f)] public float sunIntensityMultiplier = 1f;

        [Header("Opsiyonel URP Post-Processing (Global Volume)")]
        [Range(-100f, 100f)] public float saturationOffset = 0f;
        [Range(-100f, 100f)] public float temperatureOffset = 0f;
    }

    private struct VolumeBaseValues
    {
        public bool hasBaseSaturation;
        public float baseSaturation;
        public bool hasBaseTemperature;
        public float baseTemperature;
    }

    public static WorldProgressionManager Instance { get; private set; }
    public static event Action<int> OnDayAtmosphereApplied;

    [Header("Dış Mekân Sahneleri (Atmosfer Yalnızca Buralarda Uygulanır)")]
    public string[] outdoorScenes = new string[]
    {
        "IslandScene",
        "FarmScene",
        "TownScene"
    };

    [Header("Günlere Göre Atmosfer Profilleri (1. - 4. Gün)")]
    public DayAtmosphereProfile[] dayProfiles;

    [Header("Editor Önizleme (Play Mode Dışında)")]
    [Range(1, 4)] public int editorPreviewDay = 1;

    private readonly Dictionary<Volume, VolumeBaseValues> cachedVolumeBases = new Dictionary<Volume, VolumeBaseValues>();
    private int currentAppliedDay = 1;
    private bool forcePostCinematicAtmosphereBoost = false;
    public int CurrentAppliedDay => currentAppliedDay;

#if UNITY_EDITOR
    private int lastValidatedPreviewDay = -1;
    private bool pendingEditorPreview = false;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        OnDayAtmosphereApplied = null;
    }

    public static WorldProgressionManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        WorldProgressionManager existing = FindAnyObjectByType<WorldProgressionManager>();
        if (existing != null)
        {
            Instance = existing;
            if (existing.transform.parent != null) existing.transform.SetParent(null);
            DontDestroyOnLoad(existing.gameObject);
            return Instance;
        }

        GameObject host = new GameObject("WorldProgressionManager");
        Instance = host.AddComponent<WorldProgressionManager>();
        DontDestroyOnLoad(host);
        return Instance;
    }

    void OnValidate()
    {
        EnsureDefaultProfiles();
        editorPreviewDay = Mathf.Clamp(editorPreviewDay, 1, 4);

#if UNITY_EDITOR
        if (!Application.isPlaying && !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode
            && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            if (lastValidatedPreviewDay == -1)
            {
                lastValidatedPreviewDay = editorPreviewDay;
            }
            else if (editorPreviewDay != lastValidatedPreviewDay)
            {
                lastValidatedPreviewDay = editorPreviewDay;
                ScheduleEditorPreview();
            }
        }
#endif
    }

#if UNITY_EDITOR
    void ScheduleEditorPreview()
    {
        if (pendingEditorPreview) return;
        pendingEditorPreview = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            pendingEditorPreview = false;
            if (this == null) return;
            if (Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded) return;

            PreviewDayInEditor(editorPreviewDay);
        };
    }
#endif

    void Awake()
    {
        EnsureDefaultProfiles();

        if (Instance != null && Instance != this)
        {
            if (GetComponent<GameManager>() != null)
                Destroy(this);
            else
                Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent != null) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void Start()
    {
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        ApplyDayAtmosphere(day);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
            Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        cachedVolumeBases.Clear();
        forcePostCinematicAtmosphereBoost = false;
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : currentAppliedDay;
        ApplyDayAtmosphere(day);
    }

    void EnsureDefaultProfiles()
    {
        if (dayProfiles != null && dayProfiles.Length >= 4) return;

        dayProfiles = new DayAtmosphereProfile[]
        {
            // Gün 1: Hafif soluk, serin ve sisli ("kurak/yorgun ada" hissi)
            new DayAtmosphereProfile
            {
                label = "Gün 1 - Soluk ve Sisli",
                enableFog = true,
                fogColor = new Color(0.68f, 0.72f, 0.76f, 1f),
                fogDensity = 0.014f,
                ambientSkyColor = new Color(0.54f, 0.58f, 0.64f, 1f),
                sunTintColor = new Color(0.88f, 0.91f, 0.96f, 1f),
                sunIntensityMultiplier = 0.85f,
                saturationOffset = -22f,
                temperatureOffset = -12f
            },
            // Gün 2: Sis biraz açılmış, nötr-yumuşak ton
            new DayAtmosphereProfile
            {
                label = "Gün 2 - Açılan Sis",
                enableFog = true,
                fogColor = new Color(0.76f, 0.78f, 0.78f, 1f),
                fogDensity = 0.007f,
                ambientSkyColor = new Color(0.66f, 0.68f, 0.70f, 1f),
                sunTintColor = new Color(0.97f, 0.96f, 0.93f, 1f),
                sunIntensityMultiplier = 0.95f,
                saturationOffset = -6f,
                temperatureOffset = 0f
            },
            // Gün 3: Daha sıcak, canlı ve belirgin biçimde berrak
            new DayAtmosphereProfile
            {
                label = "Gün 3 - Sıcak ve Berrak",
                enableFog = true,
                fogColor = new Color(0.86f, 0.84f, 0.78f, 1f),
                fogDensity = 0.0028f,
                ambientSkyColor = new Color(0.78f, 0.76f, 0.70f, 1f),
                sunTintColor = new Color(1.00f, 0.95f, 0.84f, 1f),
                sunIntensityMultiplier = 1.08f,
                saturationOffset = 10f,
                temperatureOffset = 10f
            },
            // Gün 4: Altın tonlu, sıcak, parlak cozy/karnaval havası
            new DayAtmosphereProfile
            {
                label = "Gün 4 - Altın Karnaval",
                enableFog = true,
                fogColor = new Color(0.96f, 0.88f, 0.72f, 1f),
                fogDensity = 0.0015f,
                ambientSkyColor = new Color(0.88f, 0.82f, 0.68f, 1f),
                sunTintColor = new Color(1.00f, 0.91f, 0.72f, 1f),
                sunIntensityMultiplier = 1.18f,
                saturationOffset = 20f,
                temperatureOffset = 22f
            }
        };
    }

    public bool IsOutdoorScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName) || outdoorScenes == null) return false;

        for (int i = 0; i < outdoorScenes.Length; i++)
        {
            if (string.Equals(outdoorScenes[i], sceneName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public DayAtmosphereProfile GetProfileForDay(int day)
    {
        EnsureDefaultProfiles();
        int index = Mathf.Clamp(day - 1, 0, dayProfiles.Length - 1);
        return dayProfiles[index];
    }

    public DayAtmosphereProfile BuildEffectiveProfile(int day)
    {
        DayAtmosphereProfile baseProfile = GetProfileForDay(day);
        if (baseProfile == null || !Application.isPlaying) return baseProfile;

        bool postBloomBoost = (day <= 2) &&
            (forcePostCinematicAtmosphereBoost || (GameManager.Instance != null && GameManager.Instance.hasSeenFlowerBloomCinematic));

        if (!postBloomBoost) return baseProfile;

        DayAtmosphereProfile day3 = GetProfileForDay(3);
        if (day3 == null) return baseProfile;

        const float blend = 0.32f;
        return new DayAtmosphereProfile
        {
            label = baseProfile.label + " (Çiçek Sonrası)",
            enableFog = baseProfile.enableFog,
            fogColor = Color.Lerp(baseProfile.fogColor, day3.fogColor, blend),
            fogDensity = Mathf.Lerp(baseProfile.fogDensity, day3.fogDensity, blend),
            ambientSkyColor = Color.Lerp(baseProfile.ambientSkyColor, day3.ambientSkyColor, blend),
            sunTintColor = Color.Lerp(baseProfile.sunTintColor, day3.sunTintColor, blend),
            sunIntensityMultiplier = Mathf.Lerp(baseProfile.sunIntensityMultiplier, day3.sunIntensityMultiplier, blend),
            saturationOffset = Mathf.Lerp(baseProfile.saturationOffset, day3.saturationOffset, blend),
            temperatureOffset = Mathf.Lerp(baseProfile.temperatureOffset, day3.temperatureOffset, blend)
        };
    }

    public void ApplyPostCinematicBloomAtmosphere(bool persistBoostForTest = false)
    {
        if (persistBoostForTest) forcePostCinematicAtmosphereBoost = true;
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : currentAppliedDay;
        ApplyDayAtmosphere(day);
    }

    public bool TryGetActiveOutdoorProfile(out DayAtmosphereProfile profile)
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (!IsOutdoorScene(activeScene))
        {
            profile = null;
            return false;
        }

        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : currentAppliedDay;
        profile = BuildEffectiveProfile(day);
        return profile != null;
    }

    public void ApplyDayAtmosphere(int day)
    {
        int clamped = Mathf.Clamp(day, 1, 4);
        if (clamped > 2) forcePostCinematicAtmosphereBoost = false;
        currentAppliedDay = clamped;
        string activeScene = SceneManager.GetActiveScene().name;

        if (IsOutdoorScene(activeScene))
        {
            DayAtmosphereProfile profile = BuildEffectiveProfile(currentAppliedDay);
            if (profile != null)
            {
                ApplyRenderSettings(profile);
                if (Application.isPlaying)
                {
                    ApplyURPGlobalVolume(profile);
                }

                // DayNightCycle varsa ışık güncellemesini onun üzerinden senkronize et (çakışmayı önler)
                if (Application.isPlaying && DayNightCycle.Instance != null)
                {
                    DayNightCycle.Instance.SyncFromGameManager();
                }
                else
                {
                    ApplyFallbackDirectionalLight(profile);
                }
            }
        }

        RefreshAllProgressionProps(currentAppliedDay, !Application.isPlaying);
        OnDayAtmosphereApplied?.Invoke(currentAppliedDay);
    }

    public void RefreshAllProgressionProps(int day, bool isEditorPreview = false)
    {
        WorldProgressionProps[] allProps = FindObjectsByType<WorldProgressionProps>(FindObjectsInactive.Include);
        if (allProps == null) return;

        for (int i = 0; i < allProps.Length; i++)
        {
            if (allProps[i] != null)
            {
                allProps[i].ApplyForDay(day, isEditorPreview);
            }
        }
    }

    [ContextMenu("Preview Day 1")]
    public void PreviewDay1() => PreviewDayInEditor(1);

    [ContextMenu("Preview Day 2")]
    public void PreviewDay2() => PreviewDayInEditor(2);

    [ContextMenu("Preview Day 3")]
    public void PreviewDay3() => PreviewDayInEditor(3);

    [ContextMenu("Preview Day 4")]
    public void PreviewDay4() => PreviewDayInEditor(4);

    [ContextMenu("Apply Editor Preview Day")]
    public void ApplyCurrentEditorPreview() => PreviewDayInEditor(editorPreviewDay);

    public void PreviewDayInEditor(int day)
    {
        EnsureDefaultProfiles();
        editorPreviewDay = Mathf.Clamp(day, 1, 4);
#if UNITY_EDITOR
        lastValidatedPreviewDay = editorPreviewDay;
#endif
        ApplyDayAtmosphere(editorPreviewDay);

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.SceneView.RepaintAll();
            UnityEditor.EditorApplication.RepaintHierarchyWindow();
            Debug.Log($"[WorldProgressionManager] Editor önizleme uygulandı: Gün {editorPreviewDay}");
        }
#endif
    }

    void ApplyRenderSettings(DayAtmosphereProfile profile)
    {
        RenderSettings.fog = profile.enableFog;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = profile.fogColor;
        RenderSettings.fogDensity = Mathf.Max(0f, profile.fogDensity);
        RenderSettings.ambientLight = profile.ambientSkyColor;
        RenderSettings.ambientSkyColor = profile.ambientSkyColor;

        CozySkyboxController.SyncActiveSkyboxHorizonFog();
        SkyboxController.SyncActiveSkyboxHorizonFog();
    }

    void ApplyFallbackDirectionalLight(DayAtmosphereProfile profile)
    {
        Light[] lights = FindObjectsByType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                lights[i].color = profile.sunTintColor;
                lights[i].intensity = Mathf.Max(0.15f, profile.sunIntensityMultiplier);
                break;
            }
        }
    }

    void ApplyURPGlobalVolume(DayAtmosphereProfile profile)
    {
        Volume[] volumes = FindObjectsByType<Volume>();
        if (volumes == null || volumes.Length == 0) return;

        for (int i = 0; i < volumes.Length; i++)
        {
            Volume vol = volumes[i];
            if (vol == null || !vol.isGlobal || !vol.isActiveAndEnabled) continue;

            // vol.profile çalışma anı kopyası döndürür, diskteki .asset profilini bozmaz
            VolumeProfile runtimeProfile = vol.profile;
            if (runtimeProfile == null) continue;

            if (!cachedVolumeBases.TryGetValue(vol, out VolumeBaseValues baseVals))
            {
                baseVals = new VolumeBaseValues();
                if (runtimeProfile.TryGet(out ColorAdjustments existingCA))
                {
                    baseVals.hasBaseSaturation = true;
                    baseVals.baseSaturation = existingCA.saturation.overrideState ? existingCA.saturation.value : 0f;
                }
                if (runtimeProfile.TryGet(out WhiteBalance existingWB))
                {
                    baseVals.hasBaseTemperature = true;
                    baseVals.baseTemperature = existingWB.temperature.overrideState ? existingWB.temperature.value : 0f;
                }
                cachedVolumeBases[vol] = baseVals;
            }

            if (!runtimeProfile.TryGet(out ColorAdjustments colorAdjustments))
            {
                colorAdjustments = runtimeProfile.Add<ColorAdjustments>(true);
            }
            if (colorAdjustments != null)
            {
                colorAdjustments.active = true;
                float baseSat = baseVals.hasBaseSaturation ? baseVals.baseSaturation : 0f;
                colorAdjustments.saturation.Override(Mathf.Clamp(baseSat + profile.saturationOffset, -100f, 100f));
            }

            if (!runtimeProfile.TryGet(out WhiteBalance whiteBalance))
            {
                whiteBalance = runtimeProfile.Add<WhiteBalance>(true);
            }
            if (whiteBalance != null)
            {
                whiteBalance.active = true;
                float baseTemp = baseVals.hasBaseTemperature ? baseVals.baseTemperature : 0f;
                whiteBalance.temperature.Override(Mathf.Clamp(baseTemp + profile.temperatureOffset, -100f, 100f));
            }
        }
    }
}
