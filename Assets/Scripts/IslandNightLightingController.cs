using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class IslandNightLightingController : MonoBehaviour
{
    public static IslandNightLightingController Instance { get; private set; }

    private static readonly List<NightLightNode> registeredNodes = new List<NightLightNode>();

    [Header("Gün / Gece Açılma-Kapanma Saatleri (0..24)")]
    [Range(0f, 24f)] public float duskStartHour = 18.0f;  // 18:00 yanmaya başlar
    [Range(0f, 24f)] public float duskFullHour = 20.0f;   // 20:00 tam parlaklık
    [Range(0f, 24f)] public float dawnStartHour = 5.5f;   // 05:30 sönmeye başlar
    [Range(0f, 24f)] public float dawnOffHour = 7.5f;     // 07:30 tamamen kapalı

    [Header("Hikâye İlerleme Uyumu")]
    public bool useStoryDayProgression = true;

    [Header("Editor Gece Önizleme (0 = Gündüz, 1 = Tam Gece)")]
    [Tooltip("Editör'de gece ışıklarını anlık test etmek için 0..1 arası kaydırın.")]
    [Range(0f, 1f)] public float editorPreviewNight = 0f;

    [Header("Durum (Salt Okunur)")]
    [SerializeField] private float currentNightFactor = 0f;
    [SerializeField] private int currentActiveDay = 1;
    [SerializeField] private int managedNodeCount = 0;

    public float CurrentNightFactor => currentNightFactor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        registeredNodes.Clear();
    }

    public static void RegisterNode(NightLightNode node)
    {
        if (node != null && !registeredNodes.Contains(node))
            registeredNodes.Add(node);
    }

    public static void UnregisterNode(NightLightNode node)
    {
        if (node != null)
            registeredNodes.Remove(node);
    }

    void OnEnable()
    {
        Instance = this;
        RefreshNodeList();

        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayApplied;

        ApplyAllNow();
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        if (Instance == this) Instance = null;
    }

    void OnValidate()
    {
        editorPreviewNight = Mathf.Clamp01(editorPreviewNight);
        duskFullHour = Mathf.Max(duskStartHour + 0.1f, duskFullHour);
        dawnOffHour = Mathf.Max(dawnStartHour + 0.1f, dawnOffHour);

        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            RefreshNodeList();
            ApplyAllNow();
#if UNITY_EDITOR
            UnityEditor.SceneView.RepaintAll();
#endif
        }
    }

    void HandleDayApplied(int day)
    {
        currentActiveDay = Mathf.Clamp(day, 1, 4);
        ApplyAllNow();
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEditor.SceneView.RepaintAll();
#endif
    }

    void Update()
    {
        ApplyAllNow();
    }

    public void RefreshNodeList()
    {
        registeredNodes.Clear();
        NightLightNode[] found = FindObjectsByType<NightLightNode>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] != null && found[i].gameObject.scene == gameObject.scene)
                registeredNodes.Add(found[i]);
        }
        managedNodeCount = registeredNodes.Count;
    }

    public void ApplyAllNow()
    {
        currentActiveDay = ResolveActiveDay();
        currentNightFactor = Application.isPlaying
            ? EvaluateNightFactorForHour(ResolveCurrentHour())
            : Mathf.Clamp01(editorPreviewNight);

        if (registeredNodes.Count == 0)
            RefreshNodeList();

        float t = Application.isPlaying ? Time.time : 0f;
        int validCount = 0;

        for (int i = registeredNodes.Count - 1; i >= 0; i--)
        {
            NightLightNode node = registeredNodes[i];
            if (node == null)
            {
                registeredNodes.RemoveAt(i);
                continue;
            }
            if (node.gameObject.scene != gameObject.scene) continue;

            node.ApplyNightFactor(currentNightFactor, currentActiveDay, useStoryDayProgression, t);
            validCount++;
        }

        managedNodeCount = validCount;
    }

    public float EvaluateNightFactorForHour(float hour)
    {
        float h = Mathf.Repeat(hour, 24f);

        // Tam gece: 20:00 -> 05:30
        if (h >= duskFullHour || h <= dawnStartHour)
            return 1f;

        // Akşam alacakaranlık geçişi: 18:00 -> 20:00 (0 -> 1)
        if (h > duskStartHour && h < duskFullHour)
            return Mathf.SmoothStep(0f, 1f, (h - duskStartHour) / Mathf.Max(0.01f, duskFullHour - duskStartHour));

        // Sabah gün doğumu geçişi: 05:30 -> 07:30 (1 -> 0)
        if (h > dawnStartHour && h < dawnOffHour)
            return 1f - Mathf.SmoothStep(0f, 1f, (h - dawnStartHour) / Mathf.Max(0.01f, dawnOffHour - dawnStartHour));

        // Gündüz: 07:30 -> 18:00
        return 0f;
    }

    float ResolveCurrentHour()
    {
        if (GameManager.Instance != null)
            return Mathf.Repeat(GameManager.Instance.timeOfDay, 1f) * 24f;

        if (DayNightCycle.Instance != null)
            return Mathf.Repeat(DayNightCycle.Instance.timeOfDay, 1f) * 24f;

        return 10.5f;
    }

    int ResolveActiveDay()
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

    [ContextMenu("Preview Night (1.0)")]
    public void PreviewNight()
    {
        editorPreviewNight = 1f;
        ApplyAllNow();
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Dusk (0.5)")]
    public void PreviewDusk()
    {
        editorPreviewNight = 0.5f;
        ApplyAllNow();
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day (0.0)")]
    public void PreviewDay()
    {
        editorPreviewNight = 0f;
        ApplyAllNow();
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Refresh Node List")]
    public void EditorRefreshNodes()
    {
        RefreshNodeList();
        ApplyAllNow();
    }
}
