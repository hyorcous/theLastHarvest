using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class FarmGroundStoryProgression : MonoBehaviour
{
    [Header("Hedef Zemin Renderer (Boşsa Bu Obje)")]
    public Renderer targetRenderer;

    [Header("Gün Bazlı Taban Yeşerme (0 = Kuru Kahverengi, 1 = Tam Yemyeşil)")]
    [Range(0f, 1f)] public float day1Lush = 0.00f;
    [Range(0f, 1f)] public float day2Lush = 0.35f;
    [Range(0f, 1f)] public float day3Lush = 0.70f;
    [Range(0f, 1f)] public float day4Lush = 1.00f;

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

    private MaterialPropertyBlock propBlock;
    private static readonly int LushProgressId = Shader.PropertyToID("_LushProgress");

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

        // Oyun içi görev bayrakları (balkabağı teslimi, ot temizliği, un tartışması, karnaval)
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
        float baseVal;
        switch (clampedDay)
        {
            case 1: baseVal = day1Lush; break;
            case 2: baseVal = day2Lush; break;
            case 3: baseVal = day3Lush; break;
            default: baseVal = day4Lush; break;
        }

        float bonus = 0f;
        if (includeStoryFlags && useStoryFlagBonuses && GameManager.Instance != null)
        {
            GameManager gm = GameManager.Instance;
            if (gm.weedQuestDone) bonus += weedQuestBonus;
            if (gm.hasDeliveredPumpkins) bonus += pumpkinsDeliveredBonus;
            if (gm.hasResolvedFlourArgument) bonus += flourArgumentResolvedBonus;
            if (gm.hasStartedCarnival) bonus += carnivalStartedBonus;
        }

        return Mathf.Clamp01(baseVal + bonus);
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

    [ContextMenu("Preview Day 2 (0.35 - İlk Öbekler)")]
    public void PreviewDay2()
    {
        ApplyImmediateForDay(2, includeStoryFlags: false);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day 3 (0.70 - Yayılan Yeşil)")]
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
