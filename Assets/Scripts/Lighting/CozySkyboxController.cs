using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[ExecuteAlways]
[DefaultExecutionOrder(60)]
public class CozySkyboxController : MonoBehaviour
{
    public static CozySkyboxController Instance { get; private set; }

    private const string CozyShaderName = "Custom/StylizedCozySkybox";

    [Header("Referanslar")]
    public Material skyboxMaterial;
    public Light directionalLight;
    public DayNightCycle dayNightCycle;

    [Header("Edit Mode Önizleme (Play Mode'da DayNightCycle Yönetir)")]
    [Range(0f, 24f)]
    public float previewTimeOfDay = 10.5f;
    [Range(1, 4)]
    public int previewStage = 1;
    [Tooltip("Edit Mode'da WorldProgressionManager.editorPreviewDay değerini otomatik takip eder.")]
    public bool syncPreviewStageFromWorldProgression = true;

    [Header("Güneş & Ay Hareketi")]
    public float sunAzimuthY = 170f;
    public bool enableMoonlight = true;
    public Color sunriseLightColor = new Color(1.00f, 0.74f, 0.56f, 1f);
    public Color noonLightColor = new Color(1.00f, 0.97f, 0.91f, 1f);
    public Color moonLightColor = new Color(0.54f, 0.62f, 0.90f, 1f);
    [Range(0f, 2.5f)] public float maxSunIntensity = 1.22f;
    [Range(0f, 1.0f)] public float moonLightIntensity = 0.25f;

    [Header("Dreamy Pastel Gökyüzü Paletleri")]
    // Gündüz: yumuşak gök mavisi -> sıcak nane/pastel turkuaz -> uçuk şeftali/fildişi
    public Color dayZenithColor = new Color(0.35f, 0.64f, 0.90f, 1f);
    public Color dayMidSkyColor = new Color(0.64f, 0.89f, 0.87f, 1f);
    public Color dayHorizonColor = new Color(0.99f, 0.91f, 0.83f, 1f);
    public Color dayGroundColor = new Color(0.56f, 0.55f, 0.52f, 1f);

    // Gün Doğumu / Batımı: sıcak somon, bal rengi, uçuk mercan ve lavanta geçişi
    public Color sunsetZenithColor = new Color(0.42f, 0.38f, 0.64f, 1f);
    public Color sunsetMidSkyColor = new Color(0.96f, 0.68f, 0.62f, 1f);
    public Color sunsetHorizonColor = new Color(1.00f, 0.82f, 0.56f, 1f);
    public Color sunsetGlowColor = new Color(1.00f, 0.62f, 0.45f, 1f);
    [Range(0f, 2f)] public float sunsetGlowIntensity = 0.90f;

    // Gece: derin gece mavisi, morumsu indigo ve yumuşak lacivert
    public Color nightZenithColor = new Color(0.05f, 0.06f, 0.16f, 1f);
    public Color nightMidSkyColor = new Color(0.11f, 0.11f, 0.26f, 1f);
    public Color nightHorizonColor = new Color(0.15f, 0.18f, 0.34f, 1f);
    public Color nightGroundColor = new Color(0.05f, 0.06f, 0.11f, 1f);

    [Header("Güneş, Hilal Ay & Yıldızlar")]
    [Range(0.01f, 0.25f)] public float sunSize = 0.058f;
    [Range(0f, 2.5f)] public float sunGlow = 0.62f;
    [ColorUsage(true, true)] public Color sunColorDay = new Color(1.55f, 1.34f, 0.86f, 1f);
    [ColorUsage(true, true)] public Color sunColorSunset = new Color(1.75f, 0.94f, 0.52f, 1f);

    [Range(0.01f, 0.20f)] public float moonSize = 0.044f;
    [Range(0f, 2.0f)] public float moonGlow = 0.38f;
    [Range(0f, 1.15f)] public float crescentCurvature = 0.52f;
    [ColorUsage(true, true)] public Color moonColor = new Color(1.08f, 1.04f, 0.96f, 1f);

    [Range(0f, 6f)] public float starSpeed = 1.6f;
    [Range(30f, 260f)] public float starDensity = 130f;
    [Range(0f, 2.5f)] public float starGlow = 1.05f;

    [Header("Pamuksu Ghibli Bulutları")]
    [Range(0f, 0.12f)] public float cloudSpeed = 0.012f;
    [Range(0.5f, 6f)] public float cloudScale = 1.95f;
    [Range(0f, 1f)] public float baseCloudCoverage = 0.50f;
    [Range(0.04f, 0.55f)] public float cloudSoftness = 0.24f;
    [Range(0f, 2f)] public float cloudRimIntensity = 0.68f;
    public Color cloudColorDay = new Color(0.99f, 0.97f, 0.92f, 1f);
    public Color cloudColorSunset = new Color(1.00f, 0.72f, 0.62f, 1f);
    public Color cloudColorNight = new Color(0.20f, 0.19f, 0.34f, 1f);

    [Header("Aşama (Stage 1 - 4) Bulut & Gökyüzü Modülasyonu")]
    [Tooltip("Stage 1: daha kapalı/sisli, Stage 3-4: en berrak ve pamuksu")]
    public float[] stageCloudCoverageOffset = new float[] { 0.18f, 0.06f, -0.05f, -0.09f };
    public float[] stageCloudSoftnessOffset = new float[] { 0.06f, 0.02f, 0.0f, 0.02f };
    public float[] stageSkyDesaturation = new float[] { 0.32f, 0.12f, 0.0f, 0.0f };
    public Color[] stageCloudTint = new Color[]
    {
        new Color(0.84f, 0.88f, 0.94f, 1f), // Stage 1: pastel gri-mavi
        new Color(0.94f, 0.95f, 0.96f, 1f), // Stage 2: açılan yumuşak krem
        new Color(1.00f, 0.99f, 0.96f, 1f), // Stage 3: parlak pamuksu krem
        new Color(1.04f, 0.98f, 0.89f, 1f)  // Stage 4: sıcak altın saatli cozy
    };

    [Header("Ortam Işığı (Ambient Skybox) & GI")]
    public bool forceSkyboxAmbientMode = true;
    public bool updateDynamicGI = true;
    [Range(0.005f, 0.1f)] public float giUpdateTimeThreshold = 0.025f;

    [Header("Ufuk Sisi Kaynaştırma (Fog-Skybox Senkronu)")]
    [Tooltip("1. gün sisi aktif değilken (Gün 2-4) RenderSettings.fogColor değerini günün saatine göre ufuk rengiyle uyumlu tutar.")]
    public bool syncFogColorWithTimeOfDay = true;
    [Range(0.02f, 0.35f)] public float horizonFogHeight = 0.18f;
    [Range(0f, 1f)] public float horizonFogStrength = 1.0f;
    [Range(0f, 1f)] public float belowHorizonFog = 1.0f;

    // Shader Property ID'leri
    private static readonly int PropZenithColor = Shader.PropertyToID("_ZenithColor");
    private static readonly int PropMidSkyColor = Shader.PropertyToID("_MidSkyColor");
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
    private static readonly int PropCrescentCurvature = Shader.PropertyToID("_CrescentCurvature");
    private static readonly int PropStarSpeed = Shader.PropertyToID("_StarSpeed");
    private static readonly int PropStarDensity = Shader.PropertyToID("_StarDensity");
    private static readonly int PropStarGlow = Shader.PropertyToID("_StarGlow");
    private static readonly int PropStarVisibility = Shader.PropertyToID("_StarVisibility");

    private static readonly int PropCloudSpeed = Shader.PropertyToID("_CloudSpeed");
    private static readonly int PropCloudScale = Shader.PropertyToID("_CloudScale");
    private static readonly int PropCloudCoverage = Shader.PropertyToID("_CloudCoverage");
    private static readonly int PropCloudSoftness = Shader.PropertyToID("_CloudSoftness");
    private static readonly int PropCloudColorDay = Shader.PropertyToID("_CloudColorDay");
    private static readonly int PropCloudColorSunset = Shader.PropertyToID("_CloudColorSunset");
    private static readonly int PropCloudColorNight = Shader.PropertyToID("_CloudColorNight");
    private static readonly int PropCloudRimIntensity = Shader.PropertyToID("_CloudRimIntensity");
    private static readonly int PropCloudStageTint = Shader.PropertyToID("_CloudStageTint");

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
        EnsureStageArrays();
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

        ApplySkyboxAndLighting(GetCurrentNormalizedTime(), GetCurrentStage(), forceGIUpdate: false);
    }

    void LateUpdate()
    {
        if (!IsManagingCurrentScene()) return;

        SyncHorizonFogToMaterial(EnsureActiveSkyboxMaterial());
    }

    public static void SyncActiveSkyboxHorizonFog()
    {
        CozySkyboxController ctrl = Instance;
        if (ctrl == null && !Application.isPlaying)
        {
            ctrl = FindAnyObjectByType<CozySkyboxController>();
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
            RenderSettings.skybox.shader.name == CozyShaderName)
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
                RenderSettings.skybox.shader.name == CozyShaderName)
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
        int stageIdx = Mathf.Clamp(stage - 1, 0, 3);

        // 1. Güneşin doğudan tepeye ve batıya kavis çizen sürekli 360° yayı
        //    0.25 = 06:00 (gün doğumu), 0.50 = 12:00 (öğle), 0.75 = 18:00 (gün batımı), 0.00 = 00:00 (gece yarısı)
        float sunAngle = (normalizedTime * 360f) - 90f;
        Quaternion sunRotation = Quaternion.Euler(sunAngle, sunAzimuthY, 0f);
        Vector3 toSunDir = -(sunRotation * Vector3.forward);
        if (toSunDir.sqrMagnitude < 0.0001f) toSunDir = Vector3.up;
        else toSunDir.Normalize();

        float sunElevation = toSunDir.y;
        float dayFactor = SmoothStep(-0.08f, 0.24f, sunElevation);
        float sunsetFactor = Mathf.Exp(-Mathf.Pow((sunElevation - 0.03f) / 0.17f, 2f));
        float nightFactor = 1f - dayFactor;

        // 2. Aşama (Stage 1..4) modülasyonu
        float cloudCoverage = Mathf.Clamp01(baseCloudCoverage + stageCloudCoverageOffset[stageIdx]);
        float effectiveSoftness = Mathf.Clamp(cloudSoftness + stageCloudSoftnessOffset[stageIdx], 0.04f, 0.55f);
        float desaturation = Mathf.Clamp01(stageSkyDesaturation[stageIdx]);
        Color stageTint = stageCloudTint[stageIdx];

        // 3. Directional Light güncellemesi
        UpdateDirectionalLight(sunRotation, toSunDir, sunElevation, sunsetFactor);

        // 4. Masalsı Pastel Skybox materyal parametreleri
        Material activeMat = EnsureActiveSkyboxMaterial();
        if (activeMat != null)
        {
            Color zenith = Color.Lerp(nightZenithColor, dayZenithColor, dayFactor);
            zenith = Color.Lerp(zenith, sunsetZenithColor, sunsetFactor * 0.78f);

            Color midSky = Color.Lerp(nightMidSkyColor, dayMidSkyColor, dayFactor);
            midSky = Color.Lerp(midSky, sunsetMidSkyColor, sunsetFactor * 0.86f);

            Color horizon = Color.Lerp(nightHorizonColor, dayHorizonColor, dayFactor);
            horizon = Color.Lerp(horizon, sunsetHorizonColor, sunsetFactor * 0.90f);

            Color ground = Color.Lerp(nightGroundColor, dayGroundColor, dayFactor);

            // Stage 3-4'te hafif sıcak altın saat atmosferi, Stage 1'de hafif pastel sisli ton
            Color skyTintDay = Color.Lerp(Color.white, stageTint, dayFactor * 0.85f);
            zenith *= skyTintDay;
            midSky *= skyTintDay;
            horizon *= skyTintDay;

            Color activeSunColor = Color.Lerp(sunColorSunset, sunColorDay, SmoothStep(0.02f, 0.36f, sunElevation));
            float starVis = SmoothStep(0.18f, 0.86f, nightFactor);

            activeMat.SetVector(PropSunDirection, new Vector4(toSunDir.x, toSunDir.y, toSunDir.z, 0f));
            activeMat.SetColor(PropZenithColor, zenith);
            activeMat.SetColor(PropMidSkyColor, midSky);
            activeMat.SetColor(PropHorizonColor, horizon);
            activeMat.SetColor(PropGroundColor, ground);
            activeMat.SetColor(PropSunsetGlowColor, sunsetGlowColor);
            activeMat.SetFloat(PropSunsetGlowIntensity, sunsetGlowIntensity);
            activeMat.SetFloat(PropSkyDesaturation, desaturation * (0.45f + 0.55f * dayFactor));

            activeMat.SetColor(PropSunColor, activeSunColor);
            activeMat.SetFloat(PropSunSize, sunSize);
            activeMat.SetFloat(PropSunGlow, sunGlow);

            activeMat.SetColor(PropMoonColor, moonColor);
            activeMat.SetFloat(PropMoonSize, moonSize);
            activeMat.SetFloat(PropMoonGlow, moonGlow);
            activeMat.SetFloat(PropCrescentCurvature, crescentCurvature);
            activeMat.SetFloat(PropStarSpeed, starSpeed);
            activeMat.SetFloat(PropStarDensity, starDensity);
            activeMat.SetFloat(PropStarGlow, starGlow);
            activeMat.SetFloat(PropStarVisibility, starVis);

            activeMat.SetFloat(PropCloudSpeed, cloudSpeed);
            activeMat.SetFloat(PropCloudScale, cloudScale);
            activeMat.SetFloat(PropCloudCoverage, cloudCoverage);
            activeMat.SetFloat(PropCloudSoftness, effectiveSoftness);
            activeMat.SetColor(PropCloudColorDay, cloudColorDay);
            activeMat.SetColor(PropCloudColorSunset, cloudColorSunset);
            activeMat.SetColor(PropCloudColorNight, cloudColorNight);
            activeMat.SetFloat(PropCloudRimIntensity, cloudRimIntensity);
            activeMat.SetColor(PropCloudStageTint, Color.Lerp(Color.white, stageTint, 0.35f + 0.65f * dayFactor));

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
                    ? Color.Lerp(profile.fogColor, dayHorizonColor * skyTintDay, 0.45f)
                    : (dayHorizonColor * skyTintDay);
                Color sunsetBase = Color.Lerp(sunsetHorizonColor * 0.90f, sunsetGlowColor, 0.25f) * skyTintDay;
                Color nightBase = Color.Lerp(nightHorizonColor, nightGroundColor, 0.15f);

                Color dynamicFog = Color.Lerp(nightBase, dayBase, dayFactor);
                dynamicFog = Color.Lerp(dynamicFog, sunsetBase, sunsetFactor * 0.85f);
                dynamicFog.a = 1f;
                RenderSettings.fogColor = dynamicFog;
            }

            SyncHorizonFogToMaterial(activeMat);
        }

        // 5. Ambient kaynağı Skybox olarak koru ve DynamicGI'ı yumuşak aralıklarla güncelle
        if (forceSkyboxAmbientMode && RenderSettings.ambientMode != AmbientMode.Skybox)
        {
            RenderSettings.ambientMode = AmbientMode.Skybox;
        }

        if (directionalLight != null && RenderSettings.sun != directionalLight)
        {
            RenderSettings.sun = directionalLight;
        }

        if (updateDynamicGI)
        {
            float timeDelta = Mathf.Abs(Mathf.DeltaAngle(normalizedTime * 360f, lastGITimeOfDay * 360f)) / 360f;
            if (forceGIUpdate || stage != lastGIStage || timeDelta >= giUpdateTimeThreshold)
            {
                lastGITimeOfDay = normalizedTime;
                lastGIStage = stage;
                DynamicGI.UpdateEnvironment();
            }
        }
    }

    void UpdateDirectionalLight(Quaternion sunRotation, Vector3 toSunDir, float sunElevation, float sunsetFactor)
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

            Color sunCol = Color.Lerp(sunriseLightColor, noonLightColor, SmoothStep(0.0f, 0.35f, sunElevation));
            sunCol = Color.Lerp(sunCol, sunriseLightColor, sunsetFactor * 0.45f);
            float elevationCurve = SmoothStep(0.0f, 0.42f, sunElevation);
            float sunIntensity = Mathf.Lerp(0.06f, maxSunIntensity, elevationCurve);

            directionalLight.color = sunCol * stageSunTint;
            directionalLight.intensity = sunIntensity * stageIntensityMult;
        }
        else
        {
            // Güneş ufuk altındayken ay yönünden yumuşak indigo-mavi ay ışığı
            Vector3 toMoonDir = -toSunDir;
            if (toMoonDir.sqrMagnitude > 0.0001f)
            {
                directionalLight.transform.rotation = Quaternion.LookRotation(-toMoonDir.normalized, Vector3.up);
            }

            float moonCurve = SmoothStep(0.0f, 0.35f, toMoonDir.y);
            directionalLight.color = moonLightColor;
            directionalLight.intensity = Mathf.Lerp(0.05f, moonLightIntensity, moonCurve);
        }
    }

    void EnsureStageArrays()
    {
        if (stageCloudCoverageOffset == null || stageCloudCoverageOffset.Length != 4)
            stageCloudCoverageOffset = new float[] { 0.18f, 0.06f, -0.05f, -0.09f };

        if (stageCloudSoftnessOffset == null || stageCloudSoftnessOffset.Length != 4)
            stageCloudSoftnessOffset = new float[] { 0.06f, 0.02f, 0.0f, 0.02f };

        if (stageSkyDesaturation == null || stageSkyDesaturation.Length != 4)
            stageSkyDesaturation = new float[] { 0.32f, 0.12f, 0.0f, 0.0f };

        if (stageCloudTint == null || stageCloudTint.Length != 4)
        {
            stageCloudTint = new Color[]
            {
                new Color(0.84f, 0.88f, 0.94f, 1f),
                new Color(0.94f, 0.95f, 0.96f, 1f),
                new Color(1.00f, 0.99f, 0.96f, 1f),
                new Color(1.04f, 0.98f, 0.89f, 1f)
            };
        }
    }

    static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
