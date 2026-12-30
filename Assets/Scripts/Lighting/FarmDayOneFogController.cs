using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// IslandScene 1. gün (Day 1 / Stage 1) yoğun çiftlik çevresi sis kontrolcüsü.
/// Çiftlik içini net bırakırken kasaba binalarını/siluetlerini gizler;
/// 2. güne (veya seçilen aşamaya) geçildiğinde yumuşakça kalkıp kontrolü WorldProgressionManager'a bırakır.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(40)]
public class FarmDayOneFogController : MonoBehaviour
{
    public enum FogClearMode
    {
        DayTwoMorning,
        StageTwoProgression,
        DayTwoOrStageTwo
    }

    public static FarmDayOneFogController Instance { get; private set; }

    [Header("Sisin Kalkma Koşulu")]
    [Tooltip("DayTwoMorning: Gün >= 2 olunca kalkar (1. gün görevleri tamamen çiftlik içinde olduğu için varsayılan).\nStageTwoProgression: WorldProgression aşaması >= 2 olunca kalkar.")]
    public FogClearMode clearMode = FogClearMode.DayTwoMorning;

    [Tooltip("Sisin kalkma geçiş süresi (saniye). Uyku/sahne yüklemesinde anlık doğru durumla başlar.")]
    [Range(0.5f, 15f)] public float fadeOutDuration = 6.0f;

    [Header("Sis Mesafe & Mod Ayarları (1. Gün)")]
    [Tooltip("Linear mod 29m mesafede %100 opaklığa ulaşarak kasaba binalarını/feneri siluet kalmadan gizler.")]
    public FogMode dayOneFogMode = FogMode.Linear;

    [Tooltip("Kameradan itibaren sisin başlama mesafesi (m). Çiftlik içi tarla/ekinler bu mesafede net kalır.")]
    [Range(2f, 40f)] public float farmFogStart = 11f;

    [Tooltip("Sisin %100 opak olduğu mesafe (m). En yakın kasaba binalarının (28-42m) önünde biter.")]
    [Range(12f, 80f)] public float farmFogEnd = 29f;

    [Tooltip("Yalnızca Exponential / ExponentialSquared seçilirse kullanılır.")]
    [Range(0.005f, 0.12f)] public float fallbackExpDensity = 0.055f;

    [Header("Gündüz / Gün Batımı / Gece Sis Renkleri")]
    public Color dayFogColor = new Color(0.83f, 0.82f, 0.79f, 1f);
    public Color sunsetFogColor = new Color(0.86f, 0.76f, 0.68f, 1f);
    public Color nightFogColor = new Color(0.11f, 0.13f, 0.23f, 1f);

    [Header("Çiftlik Çevresi Sis Halkası (FarmPerimeterFogRing)")]
    public Transform perimeterFogRing;
    public ParticleSystem[] fogParticleSystems;
    [Range(0f, 1f)] public float ringBaseAlpha = 0.50f;
    [Range(0.2f, 2f)] public float ringDayBrightness = 1.0f;
    [Range(0.15f, 1f)] public float ringNightBrightness = 0.48f;

    [Header("Opsiyonel Kasaba Sınır Engeli (Varsayılan Kapalı)")]
    [Tooltip("1. gün oyuncunun kasaba tarafına yürüyüşünü engellememek için varsayılan olarak kapalıdır.")]
    public bool enableTownSoftBarrier = false;
    public GameObject townFogBarrier;
    [Tooltip("1. gün sis varken kasabaya geçişi görünmez duvarla kapatır, sis kalkınca açar (yalnızca oyun çalışırken).")]
    public bool blockTownWhileFoggy = true;
    public string foggyPathMessage = "Sis çok yoğun, yolu göremiyorum. Yarın dağılır belki.";

    private Transform barrierPlayer;
    private float nextFogMessageTime = 0f;

    [Header("Edit Mode Önizleme & Durum (Salt Okunur)")]
    public bool previewInEditor = true;
    [Range(0f, 1f)] [SerializeField] private float currentFogBlend = 1f;

    public float CurrentFogBlend => currentFogBlend;
    public bool IsFogActive => currentFogBlend > 0.001f;

    private float[] baseEmissionRates;
    private Color[] baseStartColors;
    private ParticleSystemRenderer[] fogRenderers;
    private MaterialPropertyBlock mpb;
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private bool cachedParticleDefaults = false;
    private bool hasHandedBackToWorldProgression = false;
    private bool initializedRuntime = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void OnEnable()
    {
        Instance = this;
        CacheParticleSystemsIfNeeded();

        WorldProgressionManager.OnDayAtmosphereApplied -= HandleWorldProgressionChanged;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleWorldProgressionChanged;

        if (!Application.isPlaying)
        {
            ApplyImmediateState(IsDayOneFogRequired());
        }
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleWorldProgressionChanged;
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        CacheParticleSystemsIfNeeded();

        // Save yüklemesinde veya Day 2+ sahne açılışında ilk karede sis patlamaması için anlık başla
        bool shouldBeActive = IsDayOneFogRequired();
        ApplyImmediateState(shouldBeActive);
        initializedRuntime = true;
    }

    void OnValidate()
    {
        farmFogStart = Mathf.Clamp(farmFogStart, 2f, 40f);
        farmFogEnd = Mathf.Max(farmFogStart + 4f, farmFogEnd);
        fadeOutDuration = Mathf.Max(0.5f, fadeOutDuration);

        if (!Application.isPlaying && isActiveAndEnabled && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            CacheParticleSystemsIfNeeded();
            ApplyImmediateState(previewInEditor && IsDayOneFogRequired());
        }
    }

    void LateUpdate()
    {
        if (!IsInOutdoorIslandScene())
            return;

        if (!Application.isPlaying)
        {
            if (!previewInEditor) return;
            bool editorWant = IsDayOneFogRequired();
            float editorTarget = editorWant ? 1f : 0f;
            if (!Mathf.Approximately(currentFogBlend, editorTarget))
            {
                ApplyImmediateState(editorWant);
            }
            else if (currentFogBlend > 0.001f)
            {
                ApplyFogAndRingVisuals(currentFogBlend);
            }
            return;
        }

        if (!initializedRuntime)
        {
            ApplyImmediateState(IsDayOneFogRequired());
            initializedRuntime = true;
            return;
        }

        float targetBlend = IsDayOneFogRequired() ? 1f : 0f;

        if (Mathf.Abs(currentFogBlend - targetBlend) > 0.0005f)
        {
            // Uyku kararması / sahne geçişi sürüyorsa anında temizle ki uyanınca sis kalmasın
            bool instantTransition = (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping)
                                     || SceneFader.IsFading;

            if (instantTransition)
            {
                currentFogBlend = targetBlend;
            }
            else
            {
                float step = Time.deltaTime / Mathf.Max(0.5f, fadeOutDuration);
                currentFogBlend = Mathf.MoveTowards(currentFogBlend, targetBlend, step);
            }

            if (currentFogBlend > 0.001f)
            {
                hasHandedBackToWorldProgression = false;
                ApplyFogAndRingVisuals(currentFogBlend);
            }
            else
            {
                currentFogBlend = 0f;
                HandBackToWorldProgression();
            }
        }
        else if (currentFogBlend > 0.001f)
        {
            // Gündüz/gece saatine göre sis rengini ve halka parlaklığını her kare yumuşakça senkronla
            ApplyFogAndRingVisuals(currentFogBlend);
        }
    }

    void HandleWorldProgressionChanged(int newDay)
    {
        if (!IsInOutdoorIslandScene()) return;

        bool shouldBeActive = IsDayOneFogRequired();
        if (!Application.isPlaying)
        {
            if (previewInEditor)
                ApplyImmediateState(shouldBeActive);
            return;
        }

        // Uyku geçişinde anında temizle; F1/anlık gün değişiminde yumuşak fadeOutDuration ile kalksın
        if (!shouldBeActive && ((SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) || SceneFader.IsFading))
        {
            ApplyImmediateState(false);
        }
        else if (shouldBeActive && currentFogBlend <= 0.001f)
        {
            ApplyImmediateState(true);
        }
    }

    public bool IsDayOneFogRequired()
    {
        if (!IsInOutdoorIslandScene()) return false;

        int day = GetCurrentDay();
        int stage = GetCurrentStage();

        switch (clearMode)
        {
            case FogClearMode.StageTwoProgression:
                return stage < 2;

            case FogClearMode.DayTwoOrStageTwo:
                return day < 2 && stage < 2;

            case FogClearMode.DayTwoMorning:
            default:
                return day < 2;
        }
    }

    int GetCurrentDay()
    {
        if (Application.isPlaying)
        {
            if (GameManager.Instance != null)
                return Mathf.Max(1, GameManager.Instance.currentDay);
            if (WorldProgressionManager.Instance != null)
                return Mathf.Max(1, WorldProgressionManager.Instance.CurrentAppliedDay);
            return 1;
        }

        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : FindAnyObjectByType<WorldProgressionManager>();
        if (wpm != null)
            return Mathf.Clamp(wpm.editorPreviewDay, 1, 4);

        return 1;
    }

    int GetCurrentStage()
    {
        if (Application.isPlaying)
        {
            if (WorldProgressionManager.Instance != null)
                return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);
            if (GameManager.Instance != null)
                return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);
            return 1;
        }

        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : FindAnyObjectByType<WorldProgressionManager>();
        if (wpm != null)
            return Mathf.Clamp(wpm.editorPreviewDay, 1, 4);

        return 1;
    }

    float GetCurrentNormalizedTime()
    {
        if (Application.isPlaying)
        {
            if (GameManager.Instance != null)
                return Mathf.Repeat(GameManager.Instance.timeOfDay, 1f);
            if (DayNightCycle.Instance != null)
                return Mathf.Repeat(DayNightCycle.Instance.timeOfDay, 1f);
        }

        CozySkyboxController sky = CozySkyboxController.Instance != null
            ? CozySkyboxController.Instance
            : FindAnyObjectByType<CozySkyboxController>();
        if (sky != null)
            return Mathf.Repeat(sky.previewTimeOfDay / 24f, 1f);

        return 0.4375f; // 10:30
    }

    bool IsInOutdoorIslandScene()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        return string.Equals(activeScene, "IslandScene", StringComparison.OrdinalIgnoreCase)
            || string.Equals(activeScene, "FarmScene", StringComparison.OrdinalIgnoreCase);
    }

    public void ApplyImmediateState(bool active)
    {
        CacheParticleSystemsIfNeeded();
        currentFogBlend = active ? 1f : 0f;

        if (active)
        {
            hasHandedBackToWorldProgression = false;
            ApplyFogAndRingVisuals(1f);
        }
        else
        {
            HandBackToWorldProgression();
        }
    }

    void ApplyFogAndRingVisuals(float blend)
    {
        blend = Mathf.Clamp01(blend);
        Color targetFogColor = EvaluateTimeOfDayFogColor(out float dayFactor);

        // Day 2+ profiline doğru yumuşak renk harmanlaması (geçiş sırasında kopma olmasın)
        Color clearTargetColor = targetFogColor;
        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : (!Application.isPlaying ? FindAnyObjectByType<WorldProgressionManager>() : null);
        if (wpm != null && wpm.TryGetActiveOutdoorProfile(out WorldProgressionManager.DayAtmosphereProfile profile))
        {
            clearTargetColor = Color.Lerp(nightFogColor, profile.fogColor, 0.25f + 0.75f * dayFactor);
        }

        Color finalColor = Color.Lerp(clearTargetColor, targetFogColor, blend);

        RenderSettings.fog = true;
        RenderSettings.fogMode = dayOneFogMode;
        RenderSettings.fogColor = finalColor;

        if (dayOneFogMode == FogMode.Linear)
        {
            // blend 1 -> (farmFogStart, farmFogEnd), blend 0 -> uzak/temiz ufuk (35..160m)
            RenderSettings.fogStartDistance = Mathf.Lerp(38f, farmFogStart, blend);
            RenderSettings.fogEndDistance = Mathf.Lerp(175f, farmFogEnd, blend);
        }
        else
        {
            float baseDensity = (wpm != null && wpm.TryGetActiveOutdoorProfile(out var p)) ? p.fogDensity : 0.007f;
            RenderSettings.fogDensity = Mathf.Lerp(baseDensity, fallbackExpDensity, blend);
        }

        UpdatePerimeterRingVisuals(blend, finalColor, dayFactor);
        UpdateBarrierState(blend > 0.25f);

        CozySkyboxController.SyncActiveSkyboxHorizonFog();
        SkyboxController.SyncActiveSkyboxHorizonFog();
    }

    void HandBackToWorldProgression()
    {
        UpdatePerimeterRingVisuals(0f, dayFogColor, 1f);
        UpdateBarrierState(false);

        if (hasHandedBackToWorldProgression) return;
        hasHandedBackToWorldProgression = true;

        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : (!Application.isPlaying ? FindAnyObjectByType<WorldProgressionManager>() : null);

        if (wpm != null && wpm.TryGetActiveOutdoorProfile(out WorldProgressionManager.DayAtmosphereProfile profile))
        {
            RenderSettings.fog = profile.enableFog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = profile.fogColor;
            RenderSettings.fogDensity = Mathf.Max(0f, profile.fogDensity);
        }

        CozySkyboxController.SyncActiveSkyboxHorizonFog();
        SkyboxController.SyncActiveSkyboxHorizonFog();
    }

    Color EvaluateTimeOfDayFogColor(out float dayFactor)
    {
        float normalizedTime = GetCurrentNormalizedTime();
        float sunAngle = (normalizedTime * 360f) - 90f;
        float sunElevation = Mathf.Sin(sunAngle * Mathf.Deg2Rad);

        dayFactor = SmoothStep(-0.08f, 0.24f, sunElevation);
        float sunsetFactor = Mathf.Exp(-Mathf.Pow((sunElevation - 0.03f) / 0.17f, 2f));

        Color c = Color.Lerp(nightFogColor, dayFogColor, dayFactor);
        c = Color.Lerp(c, sunsetFogColor, sunsetFactor * 0.65f);
        c.a = 1f;
        return c;
    }

    void UpdatePerimeterRingVisuals(float blend, Color fogTint, float dayFactor)
    {
        if (perimeterFogRing != null)
        {
            bool shouldShowRing = blend > 0.01f;
            if (perimeterFogRing.gameObject.activeSelf != shouldShowRing)
                perimeterFogRing.gameObject.SetActive(shouldShowRing);
        }

        if (fogParticleSystems == null || fogParticleSystems.Length == 0)
            return;

        float brightness = Mathf.Lerp(ringNightBrightness, ringDayBrightness, dayFactor);
        Color particleTint = new Color(
            Mathf.Clamp01(fogTint.r * brightness),
            Mathf.Clamp01(fogTint.g * brightness),
            Mathf.Clamp01(fogTint.b * brightness),
            ringBaseAlpha * blend
        );

        if (mpb == null) mpb = new MaterialPropertyBlock();

        for (int i = 0; i < fogParticleSystems.Length; i++)
        {
            ParticleSystem ps = fogParticleSystems[i];
            if (ps == null) continue;

            var emission = ps.emission;
            float baseRate = (baseEmissionRates != null && i < baseEmissionRates.Length) ? baseEmissionRates[i] : 12f;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(baseRate * blend);

            var main = ps.main;
            Color orig = (baseStartColors != null && i < baseStartColors.Length) ? baseStartColors[i] : Color.white;
            float alphaScale = orig.a > 0.01f ? orig.a : 1f;
            Color c = particleTint;
            c.a = Mathf.Clamp01(ringBaseAlpha * alphaScale * blend);
            main.startColor = c;

            // Mevcut canlı partiküllerin de anında/yumuşakça renk & alfa geçişi yapması için MPB kullan (materyal asset'ini kirletmez)
            if (fogRenderers != null && i < fogRenderers.Length && fogRenderers[i] != null)
            {
                fogRenderers[i].GetPropertyBlock(mpb);
                mpb.SetColor(PropBaseColor, new Color(particleTint.r, particleTint.g, particleTint.b, Mathf.Clamp01(blend)));
                fogRenderers[i].SetPropertyBlock(mpb);
            }

            if (blend > 0.01f)
            {
                if (!ps.isPlaying && ps.gameObject.activeInHierarchy)
                    ps.Play(true);
            }
            else if (ps.isPlaying)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    void UpdateBarrierState(bool fogBlocking)
    {
        if (townFogBarrier == null) return;
        bool active = fogBlocking && (enableTownSoftBarrier || (blockTownWhileFoggy && Application.isPlaying));
        if (active && Application.isPlaying)
        {
            if (barrierPlayer == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) barrierPlayer = p.transform;
            }
            // Eski bir kayıtta oyuncu kasaba tarafındaysa çiftliğe dönebilsin
            if (barrierPlayer != null && barrierPlayer.position.x > townFogBarrier.transform.position.x) active = false;
        }

        if (townFogBarrier.activeSelf != active)
            townFogBarrier.SetActive(active);

        if (active && Application.isPlaying) ShowFoggyPathMessage();
    }

    void ShowFoggyPathMessage()
    {
        if (barrierPlayer == null || Time.time < nextFogMessageTime) return;
        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused) return;
        if (townFogBarrier.transform.position.x - barrierPlayer.position.x > 1.8f) return;
        nextFogMessageTime = Time.time + 6f;
        CozyHUDManager.Notify(foggyPathMessage);
    }

    public void CacheParticleSystemsIfNeeded(bool forceRefresh = false)
    {
        if (cachedParticleDefaults && !forceRefresh && fogParticleSystems != null && fogParticleSystems.Length > 0)
            return;

        if (perimeterFogRing == null)
        {
            Transform found = transform.Find("FarmPerimeterFogRing");
            if (found != null) perimeterFogRing = found;
        }

        if ((fogParticleSystems == null || fogParticleSystems.Length == 0 || forceRefresh) && perimeterFogRing != null)
        {
            fogParticleSystems = perimeterFogRing.GetComponentsInChildren<ParticleSystem>(true);
        }

        if (fogParticleSystems != null && fogParticleSystems.Length > 0)
        {
            baseEmissionRates = new float[fogParticleSystems.Length];
            baseStartColors = new Color[fogParticleSystems.Length];
            fogRenderers = new ParticleSystemRenderer[fogParticleSystems.Length];
            for (int i = 0; i < fogParticleSystems.Length; i++)
            {
                if (fogParticleSystems[i] == null) continue;
                var em = fogParticleSystems[i].emission;
                baseEmissionRates[i] = Mathf.Max(1f, em.rateOverTime.constant);
                baseStartColors[i] = fogParticleSystems[i].main.startColor.color;
                fogRenderers[i] = fogParticleSystems[i].GetComponent<ParticleSystemRenderer>();
            }
            cachedParticleDefaults = true;
        }
    }

    static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
