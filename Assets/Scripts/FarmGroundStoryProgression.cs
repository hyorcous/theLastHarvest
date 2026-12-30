using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class FarmGroundStoryProgression : MonoBehaviour
{
    [Header("Hedef Zemin Renderer (Boşsa Bu Obje)")]
    public Renderer targetRenderer;

    [Header("Gün Bazlı Taban Yeşerme (0 = Kuru Kahverengi, 1 = Tam Yemyeşil)")]
    [Range(0f, 1f)] public float day1Lush = 0.00f;
    [Range(0f, 1f)] public float day2Lush = 0.04f;
    [Range(0f, 1f)] public float day3Lush = 0.68f;
    [Range(0f, 1f)] public float day4Lush = 1.00f;
    [Tooltip("2. gün çiçek açma sinematiği tamamlandığında zeminin ulaşacağı ilk yeşerme seviyesi.")]
    [Range(0f, 1f)] public float postFlowerCinematicLush = 0.30f;

    [Header("Hikâye / Görev Bayrak Katkıları (Opsiyonel)")]
    public bool useStoryFlagBonuses = true;
    [Range(0f, 0.2f)] public float weedQuestBonus = 0.05f;
    [Range(0f, 0.2f)] public float pumpkinsDeliveredBonus = 0.08f;
    [Range(0f, 0.2f)] public float flourArgumentResolvedBonus = 0.08f;
    [Range(0f, 0.2f)] public float carnivalStartedBonus = 0.08f;

    [Header("Canlı Geçiş Süresi (Oyun İçi)")]
    [Min(0.05f)] public float transitionDuration = 2.0f;

    [Header("Durum (Salt Okunur)")]
    [SerializeField] private float currentLushProgress = 0f;
    [SerializeField] private float targetLushProgress = 0f;

    public float CurrentLushProgress => currentLushProgress;
    public float TargetLushProgress => targetLushProgress;
    public bool HasCinematicOverride => hasCinematicOverride;

    private bool hasCinematicOverride = false;
    private float cinematicProgressOverride = 0f;
    private MaterialPropertyBlock propBlock;
    private static readonly int LushProgressId = Shader.PropertyToID("_LushProgress");

    public void SetCinematicProgressOverride(float progress)
    {
        hasCinematicOverride = true;
        cinematicProgressOverride = Mathf.Clamp01(progress);
        currentLushProgress = cinematicProgressOverride;
        targetLushProgress = cinematicProgressOverride;
        ApplyPropertyBlock(currentLushProgress);
    }

    public void ClearCinematicProgressOverride(bool snapToCurrentState = false)
    {
        hasCinematicOverride = false;
        if (snapToCurrentState)
        {
            ApplyImmediateFromCurrentState();
        }
    }

    void Awake()
    {
        EnsureRenderer();
        ApplyImmediateFromCurrentState();
    }

    void OnEnable()
    {
        EnsureRenderer();
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayAtmosphereApplied;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayAtmosphereApplied;
        ApplyImmediateFromCurrentState();
    }

    void Start()
    {
        // SaveSystem yüklemesi sonrası ilk frame'de anlık ve hatasız senkron
        ApplyImmediateFromCurrentState();
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayAtmosphereApplied;
    }

    void OnValidate()
    {
        day1Lush = Mathf.Clamp01(day1Lush);
        day2Lush = Mathf.Clamp01(day2Lush);
        day3Lush = Mathf.Clamp01(day3Lush);
        day4Lush = Mathf.Clamp01(day4Lush);
        transitionDuration = Mathf.Max(0.05f, transitionDuration);

        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            EnsureRenderer();
            ApplyImmediateFromCurrentState();
        }
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        if (hasCinematicOverride) return;

        // Oyun içi görev bayrakları (çiçek sinematiği, ot temizliği, un tartışması, karnaval)
        // gün içinde değiştiğinde anında yumuşak geçişi başlat
        int day = GetActiveDay();
        float desired = CalculateLushProgress(day, includeStoryFlags: true);
        if (!Mathf.Approximately(desired, targetLushProgress))
        {
            targetLushProgress = desired;
        }

        if (!Mathf.Approximately(currentLushProgress, targetLushProgress))
        {
            float step = Time.deltaTime / Mathf.Max(0.05f, transitionDuration);
            currentLushProgress = Mathf.MoveTowards(currentLushProgress, targetLushProgress, step);
            ApplyPropertyBlock(currentLushProgress);
        }
    }

    void HandleDayAtmosphereApplied(int day)
    {
        if (!Application.isPlaying)
        {
            ApplyImmediateForDay(day, includeStoryFlags: false);
#if UNITY_EDITOR
            UnityEditor.SceneView.RepaintAll();
#endif
            return;
        }

        if (hasCinematicOverride)
        {
            if (FlowerBloomCinematic.isCinematicActive) return;
            hasCinematicOverride = false;
        }

        float desired = CalculateLushProgress(day, includeStoryFlags: true);
        // Sahne / kayıt ilk yüklendiğinde anında uygula; canlı gün geçişinde yumuşak geçiş yap
        if (Time.timeSinceLevelLoad < 0.25f)
        {
            targetLushProgress = desired;
            currentLushProgress = desired;
            ApplyPropertyBlock(currentLushProgress);
        }
        else
        {
            targetLushProgress = desired;
        }
    }

    public void ApplyImmediateFromCurrentState()
    {
        int day = GetActiveDay();
        bool includeFlags = Application.isPlaying;
        ApplyImmediateForDay(day, includeFlags);
    }

    public void ApplyImmediateForDay(int day, bool includeStoryFlags)
    {
        float value = CalculateLushProgress(day, includeStoryFlags);
        targetLushProgress = value;
        currentLushProgress = value;
        ApplyPropertyBlock(currentLushProgress);
    }

    public float CalculateLushProgress(int day, bool includeStoryFlags)
    {
        int clampedDay = Mathf.Clamp(day, 1, 4);

        if (clampedDay == 1)
        {
            return Mathf.Clamp01(day1Lush);
        }

        if (clampedDay == 2)
        {
            if (includeStoryFlags && GameManager.Instance != null && GameManager.Instance.hasSeenFlowerBloomCinematic)
            {
                return Mathf.Clamp01(postFlowerCinematicLush);
            }
            return Mathf.Clamp01(day2Lush);
        }

        if (clampedDay == 3)
        {
            float val = day3Lush;
            if (includeStoryFlags && useStoryFlagBonuses && GameManager.Instance != null && GameManager.Instance.hasResolvedFlourArgument)
            {
                val += flourArgumentResolvedBonus;
            }
            return Mathf.Clamp01(val);
        }

        float day4Val = day4Lush;
        if (includeStoryFlags && useStoryFlagBonuses && GameManager.Instance != null && GameManager.Instance.hasStartedCarnival)
        {
            day4Val += carnivalStartedBonus;
        }
        return Mathf.Clamp01(day4Val);
    }

    int GetActiveDay()
    {
        if (Application.isPlaying)
        {
            if (GameManager.Instance != null)
                return Mathf.Clamp(GameManager.Instance.currentDay, 1, 4);

            if (WorldProgressionManager.Instance != null)
                return Mathf.Clamp(WorldProgressionManager.Instance.CurrentAppliedDay, 1, 4);

            return 1;
        }

        WorldProgressionManager wpm = WorldProgressionManager.Instance != null
            ? WorldProgressionManager.Instance
            : FindAnyObjectByType<WorldProgressionManager>();

        if (wpm != null)
            return Mathf.Clamp(wpm.editorPreviewDay, 1, 4);

        return 1;
    }

    void EnsureRenderer()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();
    }

    void ApplyPropertyBlock(float lushValue)
    {
        EnsureRenderer();
        if (targetRenderer == null) return;

        if (propBlock == null)
            propBlock = new MaterialPropertyBlock();

        targetRenderer.GetPropertyBlock(propBlock);
        propBlock.SetFloat(LushProgressId, Mathf.Clamp01(lushValue));
        targetRenderer.SetPropertyBlock(propBlock);
    }

    [ContextMenu("Preview Day 1 (0.00 - Kuru)")]
    public void PreviewDay1()
    {
        ApplyImmediateForDay(1, includeStoryFlags: false);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day 2 (0.04 - Sinematik Öncesi)")]
    public void PreviewDay2()
    {
        ApplyImmediateForDay(2, includeStoryFlags: false);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day 2 Post-Cinematic (0.30 - İlk Yeşermeler)")]
    public void PreviewDay2PostCinematic()
    {
        targetLushProgress = Mathf.Clamp01(postFlowerCinematicLush);
        currentLushProgress = targetLushProgress;
        ApplyPropertyBlock(currentLushProgress);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day 3 (0.68 - Yayılan Yeşil)")]
    public void PreviewDay3()
    {
        ApplyImmediateForDay(3, includeStoryFlags: false);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day 4 (1.00 - Tam Yemyeşil)")]
    public void PreviewDay4()
    {
        ApplyImmediateForDay(4, includeStoryFlags: false);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Refresh From Current State")]
    public void RefreshFromCurrentState()
    {
        ApplyImmediateFromCurrentState();
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }
}
