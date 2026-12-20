using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WorldProgressionProps : MonoBehaviour
{
    public enum ProgressionMode
    {
        ActiveDayRange,
        PerDayVariants,
        MaterialOrTintSwap,
        StageFolders
    }

    [Serializable]
    public class DayPropRule
    {
        public string ruleName = "Gün Kuralı";
        public GameObject[] objects;
        [Range(1, 4)] public int minDay = 1;
        [Range(1, 4)] public int maxDay = 4;
    }

    [Header("Çalışma Modu")]
    public ProgressionMode mode = ProgressionMode.ActiveDayRange;

    [Header("1. ActiveDayRange (Belirli Gün Aralığında Aktif)")]
    [Range(1, 4)] public int minDay = 1;
    [Range(1, 4)] public int maxDay = 4;
    [Tooltip("Boş bırakılırsa bu bileşenin bağlı olduğu GameObject açılıp kapatılır; doluysa listedeki hedefler yönetilir.")]
    public GameObject[] targetObjects;
    [Tooltip("İsteğe bağlı ek çoklu kural listesi (ActiveDayRange modunda desteklenir).")]
    public DayPropRule[] rules;

    [Header("2. PerDayVariants (0=Gün 1, 1=Gün 2, 2=Gün 3, 3=Gün 4)")]
    [Tooltip("Boş bırakılan gün yuvaları için en son dolu önceki günün varyantı aktif tutulur.")]
    public GameObject[] dayVariants = new GameObject[4];

    [Header("3. MaterialOrTintSwap (Materyal / URP _BaseColor Değişimi)")]
    [Tooltip("Boş bırakılırsa bu obje ve alt objelerindeki tüm Renderer bileşenleri otomatik kullanılır.")]
    public Renderer[] targetRenderers;
    [Tooltip("Opsiyonel gün bazlı materyaller (0=Gün 1 ... 3=Gün 4). Boş yuva varsa önceki dolu gün kullanılır.")]
    public Material[] dayMaterials = new Material[4];
    public bool applyTintColor = false;
    [Tooltip("URP _BaseColor (MaterialPropertyBlock ile, materyal asset'ini kirletmeden) renk tonları.")]
    public Color[] dayTintColors = new Color[4]
    {
        new Color(0.76f, 0.72f, 0.62f, 1f), // Gün 1: Soluk/kurak
        new Color(0.88f, 0.88f, 0.82f, 1f), // Gün 2: Nötr/yumuşak
        new Color(0.96f, 1.00f, 0.90f, 1f), // Gün 3: Canlı/yeşil
        new Color(1.00f, 0.96f, 0.84f, 1f)  // Gün 4: Altın/cozy
    };

    [Header("4. StageFolders (Aşama 1–4 Klasörleri)")]
    [Tooltip("Yalnızca 1. aşamada (Gün 1) aktif — kuru ağaçlar, solgun detaylar; dünya canlanınca (Gün 2+) kapanır.")]
    public GameObject[] stage1OnlyObjects;
    [Tooltip("Opsiyonel: 1. ve 2. aşamalarda aktif (Gün 1–2); 3. aşamada (yeşil ağaçlar açılınca) kapanır.")]
    public GameObject[] stage1And2Objects;
    [Tooltip("2. aşama ve sonrasında aktif (Gün 2–4) — ilk çiçekler, küçük çimen öbekleri.")]
    public GameObject[] stage2SproutingObjects;
    [Tooltip("3. aşama ve sonrasında aktif (Gün 3–4) — yeşil ağaçlar, yoğun yeşillik.")]
    public GameObject[] stage3BloomingObjects;
    [Tooltip("4. aşamada aktif (Gün 4) — son aşama süslemeleri, fenerler, canlı kasaba detayları.")]
    public GameObject[] stage4FestiveObjects;

    [Header("Editor Önizleme (Play Mode Dışında)")]
    [Tooltip("Play Mode dışındayken 1–4 aşamalarını Scene ekranında anlık önizlemek için değiştirin.")]
    [Range(1, 4)] public int editorPreviewStage = 1;

    [Header("Geçiş Efekti")]
    [Tooltip("Yeni günde ilk kez açılan çiçek/süs objeleri için hafif ölçek açılış animasyonu oynatır.")]
    public bool smoothScaleIn = false;
    [Min(0.05f)] public float scaleInDuration = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock propBlock;
    private readonly Dictionary<Transform, Vector3> originalScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> activeScaleCoroutines = new Dictionary<Transform, Coroutine>();
    private bool hasAppliedInitialPlayModeState = false;

#if UNITY_EDITOR
    private int lastValidatedPreviewStage = -1;
    private bool pendingEditorPreview = false;
#endif

    void OnValidate()
    {
        if (maxDay < minDay) maxDay = minDay;
        editorPreviewStage = Mathf.Clamp(editorPreviewStage, 1, 4);

        if (dayVariants == null || dayVariants.Length != 4)
            ResizeArray(ref dayVariants, 4);

        if (dayMaterials == null || dayMaterials.Length != 4)
            ResizeArray(ref dayMaterials, 4);

        if (dayTintColors == null || dayTintColors.Length != 4)
        {
            Color[] defaults =
            {
                new Color(0.76f, 0.72f, 0.62f, 1f),
                new Color(0.88f, 0.88f, 0.82f, 1f),
                new Color(0.96f, 1.00f, 0.90f, 1f),
                new Color(1.00f, 0.96f, 0.84f, 1f)
            };
            Color[] resized = new Color[4];
            for (int i = 0; i < 4; i++)
            {
                resized[i] = (dayTintColors != null && i < dayTintColors.Length) ? dayTintColors[i] : defaults[i];
            }
            dayTintColors = resized;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode
            && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            if (lastValidatedPreviewStage == -1)
            {
                lastValidatedPreviewStage = editorPreviewStage;
            }
            else if (editorPreviewStage != lastValidatedPreviewStage)
            {
                lastValidatedPreviewStage = editorPreviewStage;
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

            PreviewStageInEditor(editorPreviewStage);
        };
    }
#endif

    [ContextMenu("Preview Stage 1")]
    public void PreviewStage1() => PreviewStageInEditor(1);

    [ContextMenu("Preview Stage 2")]
    public void PreviewStage2() => PreviewStageInEditor(2);

    [ContextMenu("Preview Stage 3")]
    public void PreviewStage3() => PreviewStageInEditor(3);

    [ContextMenu("Preview Stage 4")]
    public void PreviewStage4() => PreviewStageInEditor(4);

    public void PreviewStageInEditor(int stage)
    {
        int clamped = Mathf.Clamp(stage, 1, 4);
        editorPreviewStage = clamped;
#if UNITY_EDITOR
        lastValidatedPreviewStage = clamped;
#endif
        ApplyForDay(clamped, !Application.isPlaying);
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.SceneView.RepaintAll();
            UnityEditor.EditorApplication.RepaintHierarchyWindow();
        }
#endif
    }

    static void ResizeArray<T>(ref T[] array, int targetLength)
    {
        T[] resized = new T[targetLength];
        if (array != null)
        {
            int copyCount = Mathf.Min(array.Length, targetLength);
            for (int i = 0; i < copyCount; i++)
                resized[i] = array[i];
        }
        array = resized;
    }

    void OnEnable()
    {
        if (Application.isPlaying && !hasAppliedInitialPlayModeState)
        {
            int currentDay = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
            ApplyForDay(currentDay, false);
        }
    }

    public void ApplyForDay(int currentDay, bool isEditorPreview = false)
    {
        int clampedDay = Mathf.Clamp(currentDay, 1, 4);
        if (isEditorPreview && !Application.isPlaying)
        {
            editorPreviewStage = clampedDay;
#if UNITY_EDITOR
            lastValidatedPreviewStage = clampedDay;
#endif
        }

        bool allowScaleAnim = Application.isPlaying && !isEditorPreview && smoothScaleIn && hasAppliedInitialPlayModeState;

        switch (mode)
        {
            case ProgressionMode.ActiveDayRange:
                ApplyActiveDayRange(clampedDay, allowScaleAnim);
                break;

            case ProgressionMode.PerDayVariants:
                ApplyPerDayVariants(clampedDay, allowScaleAnim);
                break;

            case ProgressionMode.MaterialOrTintSwap:
                ApplyMaterialOrTintSwap(clampedDay);
                break;

            case ProgressionMode.StageFolders:
                ApplyStageFolders(clampedDay, allowScaleAnim);
                break;
        }

        if (Application.isPlaying && !isEditorPreview)
        {
            hasAppliedInitialPlayModeState = true;
        }
    }

    void ApplyStageFolders(int stage, bool allowScaleAnim)
    {
        ApplyGroupActive(stage1OnlyObjects, stage == 1, allowScaleAnim);
        ApplyGroupActive(stage1And2Objects, stage <= 2, allowScaleAnim);
        ApplyGroupActive(stage2SproutingObjects, stage >= 2, allowScaleAnim);
        ApplyGroupActive(stage3BloomingObjects, stage >= 3, allowScaleAnim);
        ApplyGroupActive(stage4FestiveObjects, stage >= 4, allowScaleAnim);
    }

    void ApplyGroupActive(GameObject[] objects, bool shouldBeActive, bool allowScaleAnim)
    {
        if (objects == null || objects.Length == 0) return;

        for (int i = 0; i < objects.Length; i++)
        {
            SetTargetActiveWithOptionalScale(objects[i], shouldBeActive, allowScaleAnim);
        }
    }

    void ApplyActiveDayRange(int day, bool allowScaleAnim)
    {
        bool shouldBeActive = day >= minDay && day <= maxDay;

        if (targetObjects != null && targetObjects.Length > 0)
        {
            for (int i = 0; i < targetObjects.Length; i++)
            {
                SetTargetActiveWithOptionalScale(targetObjects[i], shouldBeActive, allowScaleAnim);
            }
        }
        else if (rules == null || rules.Length == 0)
        {
            SetTargetActiveWithOptionalScale(gameObject, shouldBeActive, allowScaleAnim);
        }

        if (rules != null && rules.Length > 0)
        {
            for (int i = 0; i < rules.Length; i++)
            {
                DayPropRule rule = rules[i];
                if (rule == null || rule.objects == null) continue;

                bool ruleActive = day >= rule.minDay && day <= rule.maxDay;
                for (int j = 0; j < rule.objects.Length; j++)
                {
                    SetTargetActiveWithOptionalScale(rule.objects[j], ruleActive, allowScaleAnim);
                }
            }
        }
    }

    void ApplyPerDayVariants(int day, bool allowScaleAnim)
    {
        if (dayVariants == null || dayVariants.Length == 0) return;

        int dayIndex = Mathf.Clamp(day - 1, 0, dayVariants.Length - 1);

        // İlgili günün yuvası boşsa en son dolu önceki günün varyantını bul
        GameObject activeVariant = null;
        for (int i = dayIndex; i >= 0; i--)
        {
            if (dayVariants[i] != null)
            {
                activeVariant = dayVariants[i];
                break;
            }
        }

        HashSet<GameObject> processed = new HashSet<GameObject>();
        for (int i = 0; i < dayVariants.Length; i++)
        {
            GameObject variant = dayVariants[i];
            if (variant == null || !processed.Add(variant)) continue;

            bool shouldBeActive = variant == activeVariant;
            SetTargetActiveWithOptionalScale(variant, shouldBeActive, allowScaleAnim);
        }
    }

    void ApplyMaterialOrTintSwap(int day)
    {
        Renderer[] renderers = (targetRenderers != null && targetRenderers.Length > 0)
            ? targetRenderers
            : GetComponentsInChildren<Renderer>(true);

        if (renderers == null || renderers.Length == 0) return;

        int dayIndex = Mathf.Clamp(day - 1, 0, 3);

        // Gün bazlı materyal (boşsa önceki en son dolu günün materyali)
        Material chosenMat = null;
        if (dayMaterials != null && dayMaterials.Length > 0)
        {
            int matIdx = Mathf.Min(dayIndex, dayMaterials.Length - 1);
            for (int i = matIdx; i >= 0; i--)
            {
                if (dayMaterials[i] != null)
                {
                    chosenMat = dayMaterials[i];
                    break;
                }
            }
        }

        bool useTint = applyTintColor && dayTintColors != null && dayTintColors.Length > 0;
        Color tintColor = Color.white;
        if (useTint)
        {
            tintColor = dayTintColors[Mathf.Min(dayIndex, dayTintColors.Length - 1)];
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            if (chosenMat != null && r.sharedMaterial != chosenMat)
            {
                r.sharedMaterial = chosenMat;
            }

            if (useTint)
            {
                r.GetPropertyBlock(propBlock);
                Material sharedMat = r.sharedMaterial;
                if (sharedMat == null || sharedMat.HasProperty(BaseColorId))
                {
                    propBlock.SetColor(BaseColorId, tintColor);
                }
                if (sharedMat != null && sharedMat.HasProperty(LegacyColorId))
                {
                    propBlock.SetColor(LegacyColorId, tintColor);
                }
                r.SetPropertyBlock(propBlock);
            }
        }
    }

    void SetTargetActiveWithOptionalScale(GameObject target, bool shouldBeActive, bool allowScaleAnim)
    {
        if (target == null) return;

        Transform t = target.transform;
        if (!originalScales.ContainsKey(t))
        {
            originalScales[t] = t.localScale;
        }

        bool wasActive = target.activeSelf;
        if (wasActive != shouldBeActive)
        {
            target.SetActive(shouldBeActive);
        }

        if (shouldBeActive && !wasActive && allowScaleAnim && target.activeInHierarchy)
        {
            MonoBehaviour runner = gameObject.activeInHierarchy
                ? (MonoBehaviour)this
                : WorldProgressionManager.Instance;

            if (runner != null && runner.gameObject.activeInHierarchy)
            {
                if (activeScaleCoroutines.TryGetValue(t, out Coroutine running) && running != null)
                {
                    runner.StopCoroutine(running);
                }
                activeScaleCoroutines[t] = runner.StartCoroutine(ScaleInRoutine(t, originalScales[t]));
            }
        }
        else if (shouldBeActive && !allowScaleAnim && originalScales.TryGetValue(t, out Vector3 savedScale))
        {
            t.localScale = savedScale;
        }
    }

    IEnumerator ScaleInRoutine(Transform target, Vector3 finalScale)
    {
        if (target == null) yield break;

        Vector3 startScale = finalScale * 0.05f;
        Vector3 overshootScale = finalScale * 1.08f;

        float dur = Mathf.Max(0.05f, scaleInDuration);
        float upTime = dur * 0.68f;
        float settleTime = dur * 0.32f;

        float elapsed = 0f;
        while (elapsed < upTime)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / upTime);
            float ease = 1f - (1f - p) * (1f - p);
            target.localScale = Vector3.Lerp(startScale, overshootScale, ease);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < settleTime)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / settleTime);
            target.localScale = Vector3.Lerp(overshootScale, finalScale, p);
            yield return null;
        }

        if (target != null) target.localScale = finalScale;
        activeScaleCoroutines.Remove(target);
    }
}
