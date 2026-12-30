using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[ExecuteAlways]
[DefaultExecutionOrder(60)]
public class SkyboxController : MonoBehaviour
{
    public static SkyboxController Instance { get; private set; }

    [Header("Referanslar")]
    public Material skyboxMaterial;
    public Light directionalLight;
    public DayNightCycle dayNightCycle;

    [Header("Edit Mode Önizleme (Play Mode'da DayNightCycle Yönetir)")]
    [Range(0f, 24f)]
    public float previewTimeOfDay = 10.5f;
    [Range(1, 4)]
    public int previewStage = 1;
    [Tooltip("Edit Mode'da sahnede WorldProgressionManager varsa onun editorPreviewDay değerini otomatik takip eder.")]
    public bool syncPreviewStageFromWorldProgression = true;

    [Header("Güneş & Ay Hareketi")]
    public float sunAzimuthY = 170f;
    public bool enableMoonlight = true;
    public Color sunriseLightColor = new Color(1.00f, 0.64f, 0.40f, 1f);
    public Color noonLightColor = new Color(1.00f, 0.96f, 0.89f, 1f);
    public Color moonLightColor = new Color(0.46f, 0.60f, 0.88f, 1f);
    [Range(0f, 2.5f)] public float maxSunIntensity = 1.25f;
    [Range(0f, 1.0f)] public float moonLightIntensity = 0.24f;

    [Header("Güneş, Ay & Yıldız Görünümü")]
    [Range(0.005f, 0.2f)] public float sunSize = 0.045f;
    [Range(0f, 2f)] public float sunGlow = 0.42f;
    [ColorUsage(true, true)] public Color sunDiscDayColor = new Color(1.65f, 1.48f, 1.08f, 1f);
    [ColorUsage(true, true)] public Color sunDiscSunsetColor = new Color(1.85f, 0.82f, 0.36f, 1f);

    [Range(0.005f, 0.18f)] public float moonSize = 0.036f;
    [Range(0f, 1.5f)] public float moonGlow = 0.28f;
    [Range(0f, 1.2f)] public float moonCrescentOffset = 0.38f;
    [ColorUsage(true, true)] public Color moonDiscColor = new Color(0.88f, 0.94f, 1.30f, 1f);

    [Range(0f, 2f)] public float maxStarIntensity = 0.95f;
    [Range(30f, 260f)] public float starDensity = 135f;
    [Range(0f, 6f)] public float starTwinkleSpeed = 1.8f;

    [Header("Bulut Ayarları")]
    [Range(0f, 0.2f)] public float cloudSpeed = 0.018f;
    [Range(0.5f, 8f)] public float cloudScale = 2.4f;
    [Range(0f, 1f)] public float baseCloudCoverage = 0.46f;
    [Range(0.02f, 0.5f)] public float cloudSoftness = 0.16f;
    [Range(0f, 2f)] public float cloudSunRimIntensity = 0.58f;
    public Color cloudDayColor = new Color(0.98f, 0.97f, 0.94f, 1f);
    public Color cloudSunsetColor = new Color(1.00f, 0.67f, 0.45f, 1f);
    public Color cloudNightColor = new Color(0.13f, 0.17f, 0.27f, 1f);

    [Header("Gökyüzü Renk Paletleri")]
    public Color dayZenithColor = new Color(0.16f, 0.46f, 0.84f, 1f);
    public Color dayHorizonColor = new Color(0.66f, 0.84f, 0.96f, 1f);
    public Color dayGroundColor = new Color(0.32f, 0.34f, 0.36f, 1f);

    public Color sunsetZenithColor = new Color(0.24f, 0.27f, 0.52f, 1f);
    public Color sunsetHorizonColor = new Color(0.98f, 0.60f, 0.38f, 1f);
    public Color sunsetGlowColor = new Color(1.00f, 0.54f, 0.24f, 1f);
    [Range(0f, 2f)] public float sunsetGlowIntensity = 0.88f;

    public Color nightZenithColor = new Color(0.025f, 0.045f, 0.11f, 1f);
    public Color nightHorizonColor = new Color(0.07f, 0.11f, 0.22f, 1f);
    public Color nightGroundColor = new Color(0.03f, 0.04f, 0.07f, 1f);

    [Header("Aşama (Stage 1 - 4) Atmosfer Modülasyonu")]
    [Tooltip("Stage 1..4 için bulut yoğunluğu eklemesi (Stage 1: daha kapalı, Stage 4: daha berrak)")]
    public float[] stageCloudCoverageOffset = new float[] { 0.18f, 0.06f, -0.04f, -0.09f };
    [Tooltip("Stage 1..4 için gökyüzü solukluğu (Stage 1: solgun, Stage 3-4: canlı)")]
    public float[] stageSkyDesaturation = new float[] { 0.36f, 0.15f, 0.0f, 0.0f };
    [Tooltip("Stage 1..4 için ufuk sıcaklık dokunuşu")]
    public Color[] stageSkyTint = new Color[]
    {
        new Color(0.86f, 0.90f, 0.95f, 1f),
        new Color(0.95f, 0.96f, 0.96f, 1f),
        new Color(1.00f, 0.98f, 0.94f, 1f),
        new Color(1.04f, 0.97f, 0.88f, 1f)
    };

    [Header("Ortam Yansıması (GI) Güncelleme")]
    public bool updateDynamicGI = true;
    [Range(0.005f, 0.1f)] public float giUpdateTimeThreshold = 0.025f;

    [Header("Ufuk Sisi Kaynaştırma (Fog-Skybox Senkronu)")]
    public bool syncFogColorWithTimeOfDay = true;
    [Range(0.02f, 0.35f)] public float horizonFogHeight = 0.18f;
    [Range(0f, 1f)] public float horizonFogStrength = 1.0f;
    [Range(0f, 1f)] public float belowHorizonFog = 1.0f;

    // Shader Property ID'leri
    private static readonly int PropZenithColor = Shader.PropertyToID("_ZenithColor");
    private static readonly int PropHorizonColor = Shader.PropertyToID("_HorizonColor");
    private static readonly int PropGroundColor = Shader.PropertyToID("_GroundColor");
    private static readonly int PropSunsetGlowColor = Shader.PropertyToID("_SunsetGlowColor");
    private static readonly int PropSunsetGlowIntensity = Shader.PropertyToID("_SunsetGlowIntensity");
    private static readonly int PropSkyDesaturation = Shader.PropertyToID("_SkyDesaturation");

    private static readonly int PropSunDirection = Shader.PropertyToID("_SunDirection");
    private static readonly int PropSunColor = Shader.PropertyToID("_SunColor");
    private static readonly int PropSunSize = Shader.PropertyToID("_SunSize");
    private static readonly int PropSunGlow = Shader.PropertyToID("_SunGlow");

    private static readonly int PropMoonColor = Shader.PropertyToID("_MoonColor");
    private static readonly int PropMoonSize = Shader.PropertyToID("_MoonSize");
    private static readonly int PropMoonGlow = Shader.PropertyToID("_MoonGlow");
    private static readonly int PropMoonCrescentOffset = Shader.PropertyToID("_MoonCrescentOffset");
    private static readonly int PropStarIntensity = Shader.PropertyToID("_StarIntensity");
    private static readonly int PropStarDensity = Shader.PropertyToID("_StarDensity");
    private static readonly int PropStarTwinkleSpeed = Shader.PropertyToID("_StarTwinkleSpeed");

    private static readonly int PropCloudSpeed = Shader.PropertyToID("_CloudSpeed");
    private static readonly int PropCloudScale = Shader.PropertyToID("_CloudScale");
    private static readonly int PropCloudCoverage = Shader.PropertyToID("_CloudCoverage");
    private static readonly int PropCloudSoftness = Shader.PropertyToID("_CloudSoftness");
    private static readonly int PropCloudDayColor = Shader.PropertyToID("_CloudDayColor");
    private static readonly int PropCloudSunsetColor = Shader.PropertyToID("_CloudSunsetColor");
    private static readonly int PropCloudNightColor = Shader.PropertyToID("_CloudNightColor");
    private static readonly int PropCloudSunRimIntensity = Shader.PropertyToID("_CloudSunRimIntensity");

    private static readonly int PropDayFactor = Shader.PropertyToID("_DayFactor");
    private static readonly int PropSunsetFactor = Shader.PropertyToID("_SunsetFactor");

    private static readonly int PropHorizonFogColor = Shader.PropertyToID("_HorizonFogColor");
    private static readonly int PropHorizonFogHeight = Shader.PropertyToID("_HorizonFogHeight");
    private static readonly int PropHorizonFogStrength = Shader.PropertyToID("_HorizonFogStrength");
    private static readonly int PropBelowHorizonFog = Shader.PropertyToID("_BelowHorizonFog");

    private Material runtimeSkyboxInstance;
    private float lastGITimeOfDay = -10f;
    private int lastGIStage = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void OnEnable()
    {
        Instance = this;
        ResolveReferences();
        EnsureActiveSkyboxMaterial();

        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayAtmosphereApplied;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayAtmosphereApplied;

        ApplyNow(forceGIUpdate: true);
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayAtmosphereApplied;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void OnDestroy()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayAtmosphereApplied;
        if (runtimeSkyboxInstance != null)
        {
            if (RenderSettings.skybox == runtimeSkyboxInstance && skyboxMaterial != null)
            {
                RenderSettings.skybox = skyboxMaterial;
            }
            if (Application.isPlaying)
                Destroy(runtimeSkyboxInstance);
            else
                DestroyImmediate(runtimeSkyboxInstance);
            runtimeSkyboxInstance = null;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    void OnValidate()
    {
        EnsureStageArrays();
        previewTimeOfDay = Mathf.Clamp(previewTimeOfDay, 0f, 24f);
        previewStage = Mathf.Clamp(previewStage, 1, 4);

        if (isActiveAndEnabled && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            ApplyNow(forceGIUpdate: false);
        }
    }

    void Start()
    {
        ResolveReferences();
        EnsureActiveSkyboxMaterial();
        ApplyNow(forceGIUpdate: true);
    }

    void Update()
    {
        if (!IsManagingCurrentScene()) return;

        float normalizedTime = GetCurrentNormalizedTime();
        int stage = GetCurrentStage();
        ApplySkyboxAndLighting(normalizedTime, stage, forceGIUpdate: false);
    }

    void LateUpdate()
    {
        if (!IsManagingCurrentScene()) return;

        SyncHorizonFogToMaterial(EnsureActiveSkyboxMaterial());
    }

    public static void SyncActiveSkyboxHorizonFog()
    {
        SkyboxController ctrl = Instance;
        if (ctrl == null && !Application.isPlaying)
        {
            ctrl = FindAnyObjectByType<SkyboxController>();
        }

        if (ctrl != null && ctrl.IsManagingCurrentScene())
        {
            ctrl.SyncHorizonFogToMaterial(ctrl.EnsureActiveSkyboxMaterial());
            return;
        }

        Material activeSky = RenderSettings.skybox;
        if (activeSky != null && activeSky.HasProperty(PropHorizonFogColor))
        {
            activeSky.SetColor(PropHorizonFogColor, RenderSettings.fogColor);
            if (activeSky.HasProperty(PropHorizonFogStrength))
                activeSky.SetFloat(PropHorizonFogStrength, RenderSettings.fog ? 1.0f : 0.0f);
            if (activeSky.HasProperty(PropBelowHorizonFog))
                activeSky.SetFloat(PropBelowHorizonFog, RenderSettings.fog ? 1.0f : 0.0f);
        }
    }

    bool IsDayOneFogControlling()
    {
        FarmDayOneFogController fogCtrl = FarmDayOneFogController.Instance;
        if (fogCtrl == null && !Application.isPlaying)
        {
            fogCtrl = FindAnyObjectByType<FarmDayOneFogController>();
        }

        if (fogCtrl == null || !fogCtrl.isActiveAndEnabled) return false;
        if (Application.isPlaying) return fogCtrl.IsFogActive;
        return fogCtrl.previewInEditor && fogCtrl.IsDayOneFogRequired();
    }

    void SyncHorizonFogToMaterial(Material activeMat)
    {
        if (activeMat == null || !activeMat.HasProperty(PropHorizonFogColor)) return;

        bool fogEnabled = RenderSettings.fog;
        Color fogCol = RenderSettings.fogColor;
        fogCol.a = 1f;

        activeMat.SetColor(PropHorizonFogColor, fogCol);
        activeMat.SetFloat(PropHorizonFogHeight, Mathf.Clamp(horizonFogHeight, 0.02f, 0.35f));
        activeMat.SetFloat(PropHorizonFogStrength, fogEnabled ? Mathf.Clamp01(horizonFogStrength) : 0f);
        activeMat.SetFloat(PropBelowHorizonFog, fogEnabled ? Mathf.Clamp01(belowHorizonFog) : 0f);
    }

    public bool IsManagingCurrentScene()
    {
        if (!isActiveAndEnabled) return false;

        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "MainMenu" || activeScene == "IntroScene" ||
            activeScene == "HouseInteriorScene" || activeScene == "PlayerRoomScene")
        {
            return false;
        }

        return true;
    }

    public void ApplyFromDayNightCycle(float normalizedTimeOfDay, Light cycleLight)
    {
        if (!IsManagingCurrentScene()) return;

        if (cycleLight != null && directionalLight == null)
        {
            directionalLight = cycleLight;
        }

        ApplySkyboxAndLighting(normalizedTimeOfDay, GetCurrentStage(), forceGIUpdate: false);
    }

    public void ApplyNow(bool forceGIUpdate = false)
    {
        if (!IsManagingCurrentScene()) return;

        ResolveReferences();
        EnsureActiveSkyboxMaterial();
        ApplySkyboxAndLighting(GetCurrentNormalizedTime(), GetCurrentStage(), forceGIUpdate);
    }

    void HandleDayAtmosphereApplied(int stage)
    {
        if (!IsManagingCurrentScene()) return;

        if (!Application.isPlaying && syncPreviewStageFromWorldProgression)
        {
            previewStage = Mathf.Clamp(stage, 1, 4);
        }

        ApplySkyboxAndLighting(GetCurrentNormalizedTime(), Mathf.Clamp(stage, 1, 4), forceGIUpdate: true);
    }

    void ResolveReferences()
    {
        if (dayNightCycle == null)
        {
            dayNightCycle = GetComponent<DayNightCycle>();
            if (dayNightCycle == null)
                dayNightCycle = FindAnyObjectByType<DayNightCycle>();
        }

        if (directionalLight == null && dayNightCycle != null && dayNightCycle.directionalLight != null)
        {
            directionalLight = dayNightCycle.directionalLight;
        }

        if (directionalLight == null)
        {
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    directionalLight = lights[i];
                    break;
                }
            }
        }

        if (skyboxMaterial == null && RenderSettings.skybox != null &&
            RenderSettings.skybox.shader != null &&
            RenderSettings.skybox.shader.name == "Custom/StylizedDayNightSkybox")
        {
            skyboxMaterial = RenderSettings.skybox;
        }
    }

    Material EnsureActiveSkyboxMaterial()
    {
        if (skyboxMaterial == null)
        {
            if (RenderSettings.skybox != null &&
                RenderSettings.skybox.shader != null &&
                RenderSettings.skybox.shader.name == "Custom/StylizedDayNightSkybox")
            {
                skyboxMaterial = RenderSettings.skybox;
            }
            else
            {
                return null;
            }
        }

        if (Application.isPlaying)
        {
            // Play Mode'da diskteki .mat asset'ini kirletmemek için çalışma anı kopyası kullan
            if (runtimeSkyboxInstance == null)
            {
                runtimeSkyboxInstance = Instantiate(skyboxMaterial);
                runtimeSkyboxInstance.name = skyboxMaterial.name + " (Runtime)";
            }

            if (RenderSettings.skybox != runtimeSkyboxInstance)
            {
                RenderSettings.skybox = runtimeSkyboxInstance;
            }
            return runtimeSkyboxInstance;
        }

        if (RenderSettings.skybox != skyboxMaterial)
        {
            RenderSettings.skybox = skyboxMaterial;
        }
        return skyboxMaterial;
    }

    float GetCurrentNormalizedTime()
    {
        if (Application.isPlaying)
        {
            if (dayNightCycle != null)
                return Mathf.Repeat(dayNightCycle.timeOfDay, 1f);

            if (GameManager.Instance != null)
                return Mathf.Repeat(GameManager.Instance.timeOfDay, 1f);
        }

        return Mathf.Repeat(previewTimeOfDay / 24f, 1f);
    }

    int GetCurrentStage()
    {
        if (Application.isPlaying)
        {
            if (GameManager.Instance != null)
                return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);

            if (WorldProgressionManager.Instance != null)
                return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);

            return 1;
        }

        if (syncPreviewStageFromWorldProgression)
        {
            WorldProgressionManager wpm = WorldProgressionManager.Instance != null
                ? WorldProgressionManager.Instance
                : FindAnyObjectByType<WorldProgressionManager>();

            if (wpm != null)
                return Mathf.Clamp(wpm.editorPreviewDay, 1, 4);
        }

        return Mathf.Clamp(previewStage, 1, 4);
    }

    void ApplySkyboxAndLighting(float normalizedTime, int stage, bool forceGIUpdate)
    {
        EnsureStageArrays();
        int stageIndex = Mathf.Clamp(stage - 1, 0, 3);

        // 1. Güneş ve Ay yönlerini tek tutarlı 360° yay üzerinden hesapla (0.25 = 06:00, 0.50 = 12:00, 0.75 = 18:00)
        float sunAngle = (normalizedTime * 360f) - 90f;
        Quaternion sunRotation = Quaternion.Euler(sunAngle, sunAzimuthY, 0f);
        Vector3 toSunDir = -(sunRotation * Vector3.forward);
        if (toSunDir.sqrMagnitude < 0.0001f) toSunDir = Vector3.up;
        else toSunDir.Normalize();

        float sunElevation = toSunDir.y; // -1 (gece yarısı) .. +1 (öğle)
        float dayFactor = SmoothStep(-0.08f, 0.24f, sunElevation);
        float sunsetFactor = Mathf.Exp(-Mathf.Pow((sunElevation - 0.03f) / 0.16f, 2f));
        float nightFactor = 1f - dayFactor;

        // 2. Aşama (Stage 1 - 4) modülasyon katsayıları
        float cloudOffset = stageCloudCoverageOffset[stageIndex];
        float skyDesaturation = Mathf.Clamp01(stageSkyDesaturation[stageIndex]);
        Color stageTint = stageSkyTint[stageIndex];

        // 3. Directional Light rotasyon, renk ve şiddetini güncelle (WorldProgression profili ile uyumlu)
        UpdateDirectionalLight(sunRotation, toSunDir, sunElevation, dayFactor, sunsetFactor);

        // 4. Skybox materyal parametrelerini güncelle
        Material activeMat = EnsureActiveSkyboxMaterial();
        if (activeMat != null)
        {
            Color zenith = Color.Lerp(nightZenithColor, dayZenithColor, dayFactor);
            zenith = Color.Lerp(zenith, sunsetZenithColor, sunsetFactor * 0.72f);

            Color horizon = Color.Lerp(nightHorizonColor, dayHorizonColor, dayFactor);
            horizon = Color.Lerp(horizon, sunsetHorizonColor, sunsetFactor * 0.85f);

            Color ground = Color.Lerp(nightGroundColor, dayGroundColor, dayFactor);

            // Gündüz aşama renk tonunu nazikçe uygula
            Color tintedStage = Color.Lerp(Color.white, stageTint, dayFactor);
            zenith *= tintedStage;
            horizon *= tintedStage;

            Color activeSunDiscColor = Color.Lerp(sunDiscSunsetColor, sunDiscDayColor, SmoothStep(0.02f, 0.35f, sunElevation));
            float effectiveCloudCoverage = Mathf.Clamp01(baseCloudCoverage + cloudOffset);
            float effectiveStars = maxStarIntensity * SmoothStep(0.15f, 0.85f, nightFactor);

            activeMat.SetVector(PropSunDirection, new Vector4(toSunDir.x, toSunDir.y, toSunDir.z, 0f));
            activeMat.SetColor(PropZenithColor, zenith);
            activeMat.SetColor(PropHorizonColor, horizon);
            activeMat.SetColor(PropGroundColor, ground);
            activeMat.SetColor(PropSunsetGlowColor, sunsetGlowColor);
            activeMat.SetFloat(PropSunsetGlowIntensity, sunsetGlowIntensity);
            activeMat.SetFloat(PropSkyDesaturation, skyDesaturation * (0.45f + 0.55f * dayFactor));

            activeMat.SetColor(PropSunColor, activeSunDiscColor);
            activeMat.SetFloat(PropSunSize, sunSize);
            activeMat.SetFloat(PropSunGlow, sunGlow);

            activeMat.SetColor(PropMoonColor, moonDiscColor);
            activeMat.SetFloat(PropMoonSize, moonSize);
            activeMat.SetFloat(PropMoonGlow, moonGlow);
            activeMat.SetFloat(PropMoonCrescentOffset, moonCrescentOffset);
            activeMat.SetFloat(PropStarIntensity, effectiveStars);
            activeMat.SetFloat(PropStarDensity, starDensity);
            activeMat.SetFloat(PropStarTwinkleSpeed, starTwinkleSpeed);

            activeMat.SetFloat(PropCloudSpeed, cloudSpeed);
            activeMat.SetFloat(PropCloudScale, cloudScale);
            activeMat.SetFloat(PropCloudCoverage, effectiveCloudCoverage);
            activeMat.SetFloat(PropCloudSoftness, cloudSoftness);
            activeMat.SetColor(PropCloudDayColor, cloudDayColor * tintedStage);
            activeMat.SetColor(PropCloudSunsetColor, cloudSunsetColor);
            activeMat.SetColor(PropCloudNightColor, cloudNightColor);
            activeMat.SetFloat(PropCloudSunRimIntensity, cloudSunRimIntensity);

            activeMat.SetFloat(PropDayFactor, dayFactor);
            activeMat.SetFloat(PropSunsetFactor, sunsetFactor);

            if (syncFogColorWithTimeOfDay && RenderSettings.fog && !IsDayOneFogControlling())
            {
                WorldProgressionManager wpm = WorldProgressionManager.Instance != null
                    ? WorldProgressionManager.Instance
                    : (!Application.isPlaying ? FindAnyObjectByType<WorldProgressionManager>() : null);

                WorldProgressionManager.DayAtmosphereProfile profile = null;
                if (wpm != null)
                {
                    wpm.TryGetActiveOutdoorProfile(out profile);
                }

                Color dayBase = (profile != null)
                    ? Color.Lerp(profile.fogColor, dayHorizonColor * tintedStage, 0.45f)
                    : (dayHorizonColor * tintedStage);
                Color sunsetBase = Color.Lerp(sunsetHorizonColor * 0.90f, sunsetGlowColor, 0.25f) * tintedStage;
                Color nightBase = Color.Lerp(nightHorizonColor, nightGroundColor, 0.15f);

                Color dynamicFog = Color.Lerp(nightBase, dayBase, dayFactor);
                dynamicFog = Color.Lerp(dynamicFog, sunsetBase, sunsetFactor * 0.85f);
                dynamicFog.a = 1f;
                RenderSettings.fogColor = dynamicFog;
            }

            SyncHorizonFogToMaterial(activeMat);
        }

        // 5. Ortam ışığını gece/gündüz ve aşamaya göre yumuşakça dengele + DynamicGI güncelle
        UpdateAmbientAndGI(normalizedTime, stage, dayFactor, sunsetFactor, forceGIUpdate);
    }

    void UpdateDirectionalLight(
        Quaternion sunRotation,
        Vector3 toSunDir,
        float sunElevation,
        float dayFactor,
        float sunsetFactor)
    {
        if (directionalLight == null) return;

        Color stageSunTint = Color.white;
        float stageIntensityMult = 1f;

        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : (!Application.isPlaying ? FindAnyObjectByType<WorldProgressionManager>() : null);

        if (wpm != null && wpm.TryGetActiveOutdoorProfile(out WorldProgressionManager.DayAtmosphereProfile profile))
        {
            stageSunTint = profile.sunTintColor;
            stageIntensityMult = Mathf.Max(0.05f, profile.sunIntensityMultiplier);
        }

        if (sunElevation >= 0f || !enableMoonlight)
        {
            directionalLight.transform.rotation = sunRotation;

            Color sunColor = Color.Lerp(sunriseLightColor, noonLightColor, SmoothStep(0.0f, 0.35f, sunElevation));
            sunColor = Color.Lerp(sunColor, sunriseLightColor, sunsetFactor * 0.45f);
            float elevationCurve = SmoothStep(0.0f, 0.42f, sunElevation);
            float sunIntensity = Mathf.Lerp(0.06f, maxSunIntensity, elevationCurve);

            directionalLight.color = sunColor * stageSunTint;
            directionalLight.intensity = sunIntensity * stageIntensityMult;
        }
        else
        {
            // Gece boyunca ay yönünden soğuk mavi, yumuşak ve düşük şiddetli ay ışığı
            Vector3 toMoonDir = -toSunDir;
            if (toMoonDir.sqrMagnitude > 0.0001f)
            {
                directionalLight.transform.rotation = Quaternion.LookRotation(-toMoonDir.normalized, Vector3.up);
            }

            float moonElevation = toMoonDir.y;
            float moonCurve = SmoothStep(0.0f, 0.35f, moonElevation);
            directionalLight.color = moonLightColor;
            directionalLight.intensity = Mathf.Lerp(0.05f, moonLightIntensity, moonCurve);
        }
    }

    void UpdateAmbientAndGI(float normalizedTime, int stage, float dayFactor, float sunsetFactor, bool forceGIUpdate)
    {
        // Gece karanlığını doğal hissettirmek için ortam ışığını WorldProgression renginden gece tonuna yumuşat
        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : (!Application.isPlaying ? FindAnyObjectByType<WorldProgressionManager>() : null);

        if (wpm != null && wpm.TryGetActiveOutdoorProfile(out WorldProgressionManager.DayAtmosphereProfile profile))
        {
            Color nightAmbient = new Color(0.11f, 0.14f, 0.22f, 1f);
            Color sunsetAmbient = new Color(0.55f, 0.38f, 0.32f, 1f);
            Color blendedAmbient = Color.Lerp(nightAmbient, profile.ambientSkyColor, dayFactor);
            blendedAmbient = Color.Lerp(blendedAmbient, sunsetAmbient, sunsetFactor * 0.35f);

            RenderSettings.ambientLight = blendedAmbient;
            RenderSettings.ambientSkyColor = blendedAmbient;
        }

        if (!updateDynamicGI) return;

        float timeDelta = Mathf.Abs(Mathf.DeltaAngle(normalizedTime * 360f, lastGITimeOfDay * 360f)) / 360f;
        if (forceGIUpdate || stage != lastGIStage || timeDelta >= giUpdateTimeThreshold)
        {
            lastGITimeOfDay = normalizedTime;
            lastGIStage = stage;
            DynamicGI.UpdateEnvironment();
        }
    }

    void EnsureStageArrays()
    {
        if (stageCloudCoverageOffset == null || stageCloudCoverageOffset.Length != 4)
            stageCloudCoverageOffset = new float[] { 0.18f, 0.06f, -0.04f, -0.09f };

        if (stageSkyDesaturation == null || stageSkyDesaturation.Length != 4)
            stageSkyDesaturation = new float[] { 0.36f, 0.15f, 0.0f, 0.0f };

        if (stageSkyTint == null || stageSkyTint.Length != 4)
        {
            stageSkyTint = new Color[]
            {
                new Color(0.86f, 0.90f, 0.95f, 1f),
                new Color(0.95f, 0.96f, 0.96f, 1f),
                new Color(1.00f, 0.98f, 0.94f, 1f),
                new Color(1.04f, 0.97f, 0.88f, 1f)
            };
        }
    }

    static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
