using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public class IslandNightLightingController : MonoBehaviour
{
    private class ManagedStandaloneLamp
    {
        public Light light;
        public float originalIntensity;
        public float currentIntensity;
        public bool initialized;
        public readonly List<EmissiveTarget> emissiveTargets = new List<EmissiveTarget>();
    }

    private struct EmissiveTarget
    {
        public Renderer renderer;
        public Color originalEmissionColor;
    }

    [Serializable]
    public class HouseWindowGroup
    {
        public string houseName;
        public Renderer[] windowRenderers;
        public Light spillLight;
        [Range(0f, 24f)] public float turnOnHour = 17.5f;
        [Range(0f, 24f)] public float turnOffHour = 23.0f;
        [Min(0f)] public float maxSpillIntensity = 0.85f;
        [HideInInspector] public float currentFactor;
        [HideInInspector] public bool initialized;
    }

    public static IslandNightLightingController Instance { get; private set; }

    private static readonly List<NightLightNode> registeredNodes = new List<NightLightNode>();
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

    [Header("Gün / Gece Açılma-Kapanma Saatleri (0..24)")]
    [Range(0f, 24f)] public float duskStartHour = 17.0f;  // 17:00 yanmaya başlar
    [Range(0f, 24f)] public float duskFullHour = 18.5f;   // 18:30 tam parlaklık
    [Range(0f, 24f)] public float dawnStartHour = 5.5f;   // 05:30 sönmeye başlar
    [Range(0f, 24f)] public float dawnOffHour = 6.5f;     // 06:30 tamamen kapalı

    [Header("Kesin Gündüz Kapalı Aralığı & Yumuşak Geçiş")]
    [Tooltip("Açıkken gündüz aralığında (06:30-17:00) tüm yapay lambalar kesin olarak kapalı kalır.")]
    [SerializeField] private bool enforceStrictDaytimeCutoff = true;
    [Range(0f, 12f)] [SerializeField] private float strictDayStartHour = 6.5f;
    [Range(12f, 24f)] [SerializeField] private float strictDayEndHour = 17.0f;
    [Tooltip("Akşam/gece geçişinde lambaların hedef şiddete yumuşak çıkış hızı (Mathf.Lerp).")]
    [Min(0.1f)] [SerializeField] private float transitionLerpSpeed = 2.5f;

    [Header("Hikâye İlerleme Uyumu")]
    public bool useStoryDayProgression = true;

    [Header("Editor Gece Önizleme (0 = Gündüz, 1 = Tam Gece)")]
    [Tooltip("Editör'de gece ışıklarını anlık test etmek için 0..1 arası kaydırın.")]
    [Range(0f, 1f)] public float editorPreviewNight = 0f;
    [Tooltip("Editör saat önizlemesi (-1 = kapalı/editorPreviewNight kullanır; 0..24 = verilen saatte hem fener hem camları önizler).")]
    [Range(-1f, 24f)] public float editorPreviewHour = -1f;

    [Header("Ev Camları Zamanlaması (HouseWindowGroup)")]
    [Range(0f, 24f)] public float defaultWindowOnHour = 17.5f;
    [Range(0f, 24f)] public float defaultWindowOffHour = 23.0f;
    [Range(0f, 12f)] public float windowDayStartHour = 6.0f;
    [Min(0.05f)] public float windowFadeDuration = 0.4f;
    public Color windowLitBaseColor = new Color(0.95f, 0.72f, 0.36f, 1f);
    public Color windowNightOffBaseColor = new Color(0.08f, 0.13f, 0.22f, 1f);
    [ColorUsage(false, true)] public Color windowLitEmissionColor = new Color(2.10f, 1.54f, 0.81f, 1f);
    public Color windowSpillLightColor = new Color(1.00f, 0.737f, 0.388f, 1f);
    public List<HouseWindowGroup> houseWindowGroups = new List<HouseWindowGroup>();

    [Header("Baca Dumanları (Gece Geç Saatte Hafif Seyrekleşme)")]
    public List<ParticleSystem> chimneySmokeSystems = new List<ParticleSystem>();
    [Min(0.1f)] public float smokeDayEveningRate = 3.0f;
    [Min(0.1f)] public float smokeLateNightRate = 1.6f;

    [Header("Akşam Fener Güveleri & Ateşböcekleri VFX")]
    public List<ParticleSystem> lanternMothSystems = new List<ParticleSystem>();
    public List<ParticleSystem> fireflySystems = new List<ParticleSystem>();
    [Range(0f, 12f)] public float nightVfxOffHour = 5.5f;   // 05:30 kapalı
    [Range(12f, 24f)] public float nightVfxOnHour = 17.5f; // 17:30 açık

    [Header("Durum (Salt Okunur)")]
    [SerializeField] private float currentNightFactor = 0f;
    [SerializeField] private int currentActiveDay = 1;
    [SerializeField] private int managedNodeCount = 0;
    [SerializeField] private int managedStandaloneLampCount = 0;
    [SerializeField] private int disabledModelLessLightCount = 0;

    private readonly List<ManagedStandaloneLamp> standaloneLamps = new List<ManagedStandaloneLamp>();
    private readonly List<Light> modelLessLights = new List<Light>();
    private readonly Dictionary<Light, float> cachedOriginalIntensities = new Dictionary<Light, float>();
    private MaterialPropertyBlock sharedPropBlock;
    private bool hasInitializedFactor = false;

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

    public static bool IsProceduralGlowProxy(Renderer r)
    {
        if (r == null) return false;

        string n = r.gameObject.name;
        if (n.IndexOf("LanternGlow", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("BulbGlow", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        Material mat = r.sharedMaterial;
        if (mat != null && mat.name.IndexOf("M_NightLanternGlow", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Sphere")
                return true;
        }

        return false;
    }

    public static bool IsLampNamedTransform(Transform t)
    {
        if (t == null) return false;
        string n = t.name;
        return n.IndexOf("lamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("lamba", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("lantern", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("fener", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("bulb", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("torch", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("candle", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsRealModelRenderer(Renderer r, bool requireActiveInHierarchy)
    {
        if (r == null || !r.enabled)
            return false;

        if (requireActiveInHierarchy)
        {
            if (!r.gameObject.activeInHierarchy)
                return false;
        }
        else if (!r.gameObject.activeSelf)
        {
            return false;
        }

        if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
            return false;

        if (IsProceduralGlowProxy(r))
            return false;

        return true;
    }

    static bool HasRealModelOnOrDirectChildren(Transform root, bool requireActiveInHierarchy, Transform excludeChild = null)
    {
        if (root == null) return false;

        Renderer rootRenderer = root.GetComponent<Renderer>();
        if (IsRealModelRenderer(rootRenderer, requireActiveInHierarchy))
            return true;

        // Devasa sahne klasörlerinde (ör. "--- Lighting") ilgisiz kardeşleri yanlışlıkla model sayma
        if (root.childCount > 16)
            return false;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == null || child == excludeChild) continue;

            Renderer childRenderer = child.GetComponent<Renderer>();
            if (IsRealModelRenderer(childRenderer, requireActiveInHierarchy))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Bir Point/Spot ışığın aynı objede, alt objelerinde, üst objesinde veya kardeş objelerinde
    /// gerçek bir fiziksel model (MeshRenderer / SkinnedMeshRenderer) bulunup bulunmadığını kontrol eder.
    /// Havada tek başına duran veya yalnızca prosedürel glow küresi taşıyan ışıklar false döner.
    /// </summary>
    public static bool HasAttachedPhysicalModel(Light light, NightLightNode owningNode = null)
    {
        if (light == null || light.type == LightType.Directional)
            return false;

        Transform lightTransform = light.transform;
        bool requireActiveInHierarchy = light.gameObject.activeInHierarchy;

        // 1. Aynı obje üzerinde gerçek bir model var mı?
        if (IsRealModelRenderer(lightTransform.GetComponent<Renderer>(), requireActiveInHierarchy))
            return true;

        // 2. Işığın kendi alt objelerinde gerçek bir model var mı?
        Renderer[] ownChildren = lightTransform.GetComponentsInChildren<Renderer>(!requireActiveInHierarchy);
        for (int i = 0; i < ownChildren.Length; i++)
        {
            if (IsRealModelRenderer(ownChildren[i], requireActiveInHierarchy))
                return true;
        }

        // 3. Üst obje veya kardeş objelerde gerçek bir model var mı?
        Transform parent = lightTransform.parent;
        if (parent != null)
        {
            if (HasRealModelOnOrDirectChildren(parent, requireActiveInHierarchy, lightTransform))
                return true;

            // 4. Lamp.prefab gibi "Lamp -> NightLightRig (NightLightNode) -> StreetPointLight" 2 seviyeli hiyerarşi
            bool parentIsLightRig = owningNode != null
                ? (parent == owningNode.transform)
                : (parent.GetComponent<NightLightNode>() != null);

            if (parentIsLightRig && parent.parent != null)
            {
                if (HasRealModelOnOrDirectChildren(parent.parent, requireActiveInHierarchy, parent))
                    return true;
            }
        }

        return false;
    }

    void OnEnable()
    {
        Instance = this;
        hasInitializedFactor = false;
        RefreshNodeList();

        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        WorldProgressionManager.OnDayAtmosphereApplied += HandleDayApplied;

        ApplyAllNow(snapImmediate: true);
    }

    void OnDisable()
    {
        WorldProgressionManager.OnDayAtmosphereApplied -= HandleDayApplied;
        if (Instance == this) Instance = null;
    }

    void OnValidate()
    {
        editorPreviewNight = Mathf.Clamp01(editorPreviewNight);
        if (editorPreviewHour >= 0f) editorPreviewHour = Mathf.Clamp(editorPreviewHour, 0f, 24f);
        duskFullHour = Mathf.Max(duskStartHour + 0.1f, duskFullHour);
        dawnOffHour = Mathf.Max(dawnStartHour + 0.1f, dawnOffHour);
        strictDayStartHour = Mathf.Clamp(strictDayStartHour, 0f, 12f);
        strictDayEndHour = Mathf.Clamp(strictDayEndHour, 12f, 24f);
        transitionLerpSpeed = Mathf.Max(0.1f, transitionLerpSpeed);
        windowFadeDuration = Mathf.Max(0.05f, windowFadeDuration);

        if (!Application.isPlaying && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
        {
            RefreshNodeList();
            ApplyAllNow(snapImmediate: true);
#if UNITY_EDITOR
            UnityEditor.SceneView.RepaintAll();
#endif
        }
    }

    void HandleDayApplied(int day)
    {
        currentActiveDay = Mathf.Clamp(day, 1, 4);
        RefreshNodeList();
        ApplyAllNow(snapImmediate: true);
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEditor.SceneView.RepaintAll();
#endif
    }

    void Update()
    {
        if (!Application.isPlaying)
            return;

        ApplyAllNow(snapImmediate: false);
    }

    public void RefreshNodeList()
    {
        registeredNodes.Clear();
        standaloneLamps.Clear();
        modelLessLights.Clear();

        HashSet<Light> nodeOwnedLights = new HashSet<Light>();
        int validNodes = 0;
        int modelLessCount = 0;

        NightLightNode[] foundNodes = FindObjectsByType<NightLightNode>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < foundNodes.Length; i++)
        {
            NightLightNode node = foundNodes[i];
            if (node == null || node.gameObject.scene != gameObject.scene) continue;

            node.EnsureReferences();
            registeredNodes.Add(node);

            if (node.targetLight != null && node.targetLight.type != LightType.Directional)
            {
                nodeOwnedLights.Add(node.targetLight);
            }

            if (node.HasValidPhysicalModel())
                validNodes++;
            else
                modelLessCount++;
        }

        // Ev camı dışarı sızma ışıklarını standalone/model-less listelerinden hariç tut
        if (houseWindowGroups != null)
        {
            for (int i = 0; i < houseWindowGroups.Count; i++)
            {
                HouseWindowGroup grp = houseWindowGroups[i];
                if (grp != null && grp.spillLight != null)
                    nodeOwnedLights.Add(grp.spillLight);
            }
        }

        // NightLightNode bileşeni olmayan tüm Point / Spot ışıkları da tarayıp model kontrolünden geçir
        Light[] sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneLights.Length; i++)
        {
            Light l = sceneLights[i];
            if (l == null || l.gameObject.scene != gameObject.scene) continue;
            if (l.type == LightType.Directional) continue;
            if (l.type != LightType.Point && l.type != LightType.Spot) continue;
            if (nodeOwnedLights.Contains(l)) continue;
            // Karnaval alanının ışıklarını CarnivalCelebration kendisi yönetir
            if (l.GetComponentInParent<CarnivalCelebration>(true) != null) continue;

            if (!HasAttachedPhysicalModel(l, null))
            {
                modelLessLights.Add(l);
                modelLessCount++;
                continue;
            }

            if (!cachedOriginalIntensities.TryGetValue(l, out float origIntensity))
            {
                origIntensity = l.intensity;
                cachedOriginalIntensities[l] = origIntensity;
            }

            ManagedStandaloneLamp entry = new ManagedStandaloneLamp
            {
                light = l,
                originalIntensity = origIntensity,
                currentIntensity = 0f,
                initialized = false
            };
            CollectStandaloneEmissives(l, entry.emissiveTargets);
            standaloneLamps.Add(entry);
        }

        managedNodeCount = validNodes;
        managedStandaloneLampCount = standaloneLamps.Count;
        disabledModelLessLightCount = modelLessCount;
    }

    public void ApplyNodeNow(NightLightNode node, bool snapImmediate = false)
    {
        if (node == null || node.gameObject.scene != gameObject.scene) return;
        float t = Application.isPlaying ? Time.time : 0f;
        float dt = Application.isPlaying ? Mathf.Min(Time.deltaTime, 0.05f) : 0f;
        node.ApplyNightFactor(currentNightFactor, currentActiveDay, useStoryDayProgression, t, dt, snapImmediate);
    }

    public void ApplyAllNow(bool snapImmediate = false)
    {
        currentActiveDay = ResolveActiveDay();
        float activeHour = Application.isPlaying
            ? ResolveCurrentHour()
            : (editorPreviewHour >= 0f ? Mathf.Repeat(editorPreviewHour, 24f) : (editorPreviewNight >= 0.5f ? 20.5f : 12.0f));
        float targetFactor = Application.isPlaying
            ? EvaluateNightFactorForHour(activeHour)
            : (editorPreviewHour >= 0f ? EvaluateNightFactorForHour(activeHour) : Mathf.Clamp01(editorPreviewNight));

        float dt = Application.isPlaying ? Mathf.Min(Time.deltaTime, 0.05f) : 0f;

        if (snapImmediate || !Application.isPlaying || !hasInitializedFactor)
        {
            currentNightFactor = targetFactor;
            hasInitializedFactor = true;
        }
        else
        {
            float lerpT = Mathf.Clamp01(Mathf.Max(0.1f, transitionLerpSpeed) * dt);
            currentNightFactor = Mathf.Lerp(currentNightFactor, targetFactor, lerpT);
            if (targetFactor <= 0.0001f && currentNightFactor < 0.002f)
                currentNightFactor = 0f;
        }

        float t = Application.isPlaying ? Time.time : 0f;
        int validNodeCount = 0;
        int modelLessCount = 0;

        for (int i = registeredNodes.Count - 1; i >= 0; i--)
        {
            NightLightNode node = registeredNodes[i];
            if (node == null)
            {
                registeredNodes.RemoveAt(i);
                continue;
            }
            if (node.gameObject.scene != gameObject.scene) continue;

            if (node.HasValidPhysicalModel())
            {
                node.ApplyNightFactor(currentNightFactor, currentActiveDay, useStoryDayProgression, t, dt, snapImmediate);
                validNodeCount++;
            }
            else
            {
                node.ForceOff(hideGlowProxies: true);
                modelLessCount++;
            }
        }

        // Fiziksel modele bağlı (NightLightNode kullanmayan) lambalar ve modelsiz ışıklar yalnızca çalışma anında yönetilir
        // (Edit Mode'da standalone ışıkların sahnede kayıtlı orijinal intensity değerini sıfırlamamak için)
        if (Application.isPlaying)
        {
            for (int i = standaloneLamps.Count - 1; i >= 0; i--)
            {
                ManagedStandaloneLamp entry = standaloneLamps[i];
                if (entry == null || entry.light == null)
                {
                    standaloneLamps.RemoveAt(i);
                    continue;
                }
                if (entry.light.gameObject.scene != gameObject.scene) continue;

                ApplyStandaloneLamp(entry, currentNightFactor, dt, snapImmediate);
            }

            // Modelsiz/havada duran tüm Point & Spot ışıkları çalışma anında kesin olarak kapalı tut
            for (int i = modelLessLights.Count - 1; i >= 0; i--)
            {
                Light orphan = modelLessLights[i];
                if (orphan == null)
                {
                    modelLessLights.RemoveAt(i);
                    continue;
                }
                if (orphan.gameObject.scene != gameObject.scene) continue;

                orphan.intensity = 0f;
                if (orphan.enabled) orphan.enabled = false;
                modelLessCount++;
            }
        }
        else
        {
            modelLessCount += modelLessLights.Count;
        }

        managedNodeCount = validNodeCount;
        managedStandaloneLampCount = standaloneLamps.Count;
        disabledModelLessLightCount = modelLessCount;

        ApplyHouseWindows(activeHour, dt, snapImmediate);
        ApplyChimneySmokeRate(activeHour);
        ApplyNightVFX(activeHour, currentActiveDay);
    }

    void ApplyNightVFX(float hour, int activeDay)
    {
        float h = Mathf.Repeat(hour, 24f);
        bool isNightWindow = (h >= nightVfxOnHour || h < nightVfxOffHour);

        if (lanternMothSystems != null)
        {
            for (int i = 0; i < lanternMothSystems.Count; i++)
            {
                ParticleSystem ps = lanternMothSystems[i];
                if (ps == null) continue;
                var em = ps.emission;
                em.enabled = isNightWindow;
                if (isNightWindow)
                {
                    if (!ps.isPlaying) ps.Play();
                }
                else
                {
                    if (ps.particleCount > 0) ps.Clear();
                    if (ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        // Ateşböcekleri: Gün 1'de KESİNLİKLE kapalı; yalnızca Gün 2 (sinematik sonrası) ve Gün 3–4 akşamlarında açık
        bool fireflyDayAllowed = activeDay >= 3 ||
            (activeDay == 2 && (GameManager.Instance == null || GameManager.Instance.hasSeenFlowerBloomCinematic));
        bool firefliesOn = isNightWindow && fireflyDayAllowed;

        if (fireflySystems != null)
        {
            for (int i = 0; i < fireflySystems.Count; i++)
            {
                ParticleSystem ps = fireflySystems[i];
                if (ps == null) continue;
                var em = ps.emission;
                em.enabled = firefliesOn;
                if (firefliesOn)
                {
                    if (!ps.isPlaying) ps.Play();
                }
                else
                {
                    if (ps.particleCount > 0) ps.Clear();
                    if (ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }
    }

    void ApplyChimneySmokeRate(float hour)
    {
        if (chimneySmokeSystems == null || chimneySmokeSystems.Count == 0) return;
        float h = Mathf.Repeat(hour, 24f);
        bool lateNight = (h >= 23.5f || h < 6.0f);
        float targetRate = lateNight ? smokeLateNightRate : smokeDayEveningRate;
        for (int i = 0; i < chimneySmokeSystems.Count; i++)
        {
            ParticleSystem ps = chimneySmokeSystems[i];
            if (ps == null) continue;
            var em = ps.emission;
            em.rateOverTime = targetRate;
        }
    }

    void ApplyHouseWindows(float hour, float dt, bool snapImmediate)
    {
        if (houseWindowGroups == null || houseWindowGroups.Count == 0)
            return;

        if (sharedPropBlock == null) sharedPropBlock = new MaterialPropertyBlock();

        float h = Mathf.Repeat(hour, 24f);
        float maxStep = windowFadeDuration > 0.001f ? (dt / windowFadeDuration) : 1f;

        for (int i = 0; i < houseWindowGroups.Count; i++)
        {
            HouseWindowGroup grp = houseWindowGroups[i];
            if (grp == null) continue;

            float onH = Mathf.Repeat(grp.turnOnHour, 24f);
            float offH = Mathf.Repeat(grp.turnOffHour, 24f);

            bool isLit;
            if (onH <= offH)
                isLit = (h >= onH && h < offH);
            else
                isLit = (h >= onH || h < offH);

            bool isDaytime = (h >= windowDayStartHour && h < onH);
            float target = isLit ? 1f : 0f;

            if (snapImmediate || !Application.isPlaying || !grp.initialized)
            {
                grp.currentFactor = target;
                grp.initialized = true;
            }
            else
            {
                grp.currentFactor = Mathf.MoveTowards(grp.currentFactor, target, maxStep);
            }

            float f = Mathf.Clamp01(grp.currentFactor);

            // Overlay renderer kontrolü: gündüz kapalıken doğal gündüz cam dokusu görünür; gece kapalıyken koyu gece camı görünür
            bool hideOverlayForDay = isDaytime && f <= 0.001f;
            if (grp.windowRenderers != null)
            {
                Color baseCol = Color.Lerp(windowNightOffBaseColor, windowLitBaseColor, f);
                Color emCol = windowLitEmissionColor * f;
                for (int rIdx = 0; rIdx < grp.windowRenderers.Length; rIdx++)
                {
                    Renderer r = grp.windowRenderers[rIdx];
                    if (r == null) continue;
                    bool shouldEnable = !hideOverlayForDay;
                    if (r.enabled != shouldEnable)
                        r.enabled = shouldEnable;
                    if (shouldEnable)
                    {
                        r.GetPropertyBlock(sharedPropBlock);
                        sharedPropBlock.SetColor(BaseColorPropId, baseCol);
                        sharedPropBlock.SetColor(EmissionColorPropId, emCol);
                        r.SetPropertyBlock(sharedPropBlock);
                    }
                }
            }

            if (grp.spillLight != null)
            {
                if (f <= 0.001f)
                {
                    grp.spillLight.intensity = 0f;
                    if (grp.spillLight.enabled) grp.spillLight.enabled = false;
                }
                else
                {
                    if (!grp.spillLight.enabled) grp.spillLight.enabled = true;
                    grp.spillLight.color = windowSpillLightColor;
                    grp.spillLight.intensity = grp.maxSpillIntensity * f;
                }
            }
        }
    }

    void ApplyStandaloneLamp(ManagedStandaloneLamp entry, float factor, float dt, bool snapImmediate)
    {
        float targetIntensity = factor <= 0.001f ? 0f : (entry.originalIntensity * factor);

        if (snapImmediate || !Application.isPlaying || !entry.initialized)
        {
            entry.currentIntensity = targetIntensity;
            entry.initialized = true;
        }
        else
        {
            float lerpT = Mathf.Clamp01(Mathf.Max(0.1f, transitionLerpSpeed) * dt);
            entry.currentIntensity = Mathf.Lerp(entry.currentIntensity, targetIntensity, lerpT);
            if (factor <= 0.001f && entry.currentIntensity < 0.01f)
                entry.currentIntensity = 0f;
        }

        bool isOff = factor <= 0.001f && entry.currentIntensity <= 0.001f;
        if (isOff)
        {
            entry.light.intensity = 0f;
            if (entry.light.enabled) entry.light.enabled = false;
        }
        else
        {
            if (!entry.light.enabled) entry.light.enabled = true;
            entry.light.intensity = entry.currentIntensity;
        }

        if (entry.emissiveTargets.Count > 0)
        {
            if (sharedPropBlock == null) sharedPropBlock = new MaterialPropertyBlock();
            float emFactor = isOff
                ? 0f
                : (entry.originalIntensity > 0.001f ? Mathf.Clamp01(entry.currentIntensity / entry.originalIntensity) : factor);

            for (int i = 0; i < entry.emissiveTargets.Count; i++)
            {
                EmissiveTarget target = entry.emissiveTargets[i];
                if (target.renderer == null) continue;

                Color emCol = isOff ? Color.black : (target.originalEmissionColor * emFactor);
                target.renderer.GetPropertyBlock(sharedPropBlock);
                sharedPropBlock.SetColor(EmissionColorPropId, emCol);
                target.renderer.SetPropertyBlock(sharedPropBlock);
            }
        }
    }

    static void CollectStandaloneEmissives(Light light, List<EmissiveTarget> results)
    {
        results.Clear();
        if (light == null) return;

        HashSet<Renderer> visited = new HashSet<Renderer>();
        TryAddEmissiveRenderer(light.GetComponent<Renderer>(), visited, results);

        Transform parent = light.transform.parent;
        if (parent != null && IsLampNamedTransform(parent))
        {
            TryAddEmissiveRenderer(parent.GetComponent<Renderer>(), visited, results);
            if (parent.childCount <= 16)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    Transform sibling = parent.GetChild(i);
                    if (sibling == null || sibling == light.transform) continue;
                    TryAddEmissiveRenderer(sibling.GetComponent<Renderer>(), visited, results);
                }
            }
        }
    }

    static void TryAddEmissiveRenderer(Renderer r, HashSet<Renderer> visited, List<EmissiveTarget> results)
    {
        if (r == null || !visited.Add(r)) return;
        Material mat = r.sharedMaterial;
        if (mat == null || !mat.HasProperty(EmissionColorPropId)) return;

        Color baseEmission = mat.GetColor(EmissionColorPropId);
        if (baseEmission.maxColorComponent <= 0.001f) return;

        results.Add(new EmissiveTarget
        {
            renderer = r,
            originalEmissionColor = baseEmission
        });
    }

    public float EvaluateNightFactorForHour(float hour)
    {
        float h = Mathf.Repeat(hour, 24f);

        float effectiveDawnOff = enforceStrictDaytimeCutoff
            ? Mathf.Min(dawnOffHour, strictDayStartHour)
            : dawnOffHour;
        float effectiveDawnStart = Mathf.Min(dawnStartHour, Mathf.Max(0f, effectiveDawnOff - 0.75f));

        float effectiveDuskStart = enforceStrictDaytimeCutoff
            ? Mathf.Max(duskStartHour, strictDayEndHour)
            : duskStartHour;
        float effectiveDuskFull = Mathf.Max(duskFullHour, effectiveDuskStart + 0.5f);

        // Kesin gündüz: gündoğumu (06:00) -> günbatımı (18:00) arası tüm yapay lambalar kapalı
        if (h >= effectiveDawnOff && h <= effectiveDuskStart)
            return 0f;

        // Tam gece: 20:00 -> 05:15
        if (h >= effectiveDuskFull || h <= effectiveDawnStart)
            return 1f;

        // Akşam alacakaranlık geçişi: 18:00 -> 20:00 (0 -> 1)
        if (h > effectiveDuskStart && h < effectiveDuskFull)
            return Mathf.SmoothStep(0f, 1f, (h - effectiveDuskStart) / Mathf.Max(0.01f, effectiveDuskFull - effectiveDuskStart));

        // Sabah şafak sönüşü: 05:15 -> 06:00 (1 -> 0)
        if (h > effectiveDawnStart && h < effectiveDawnOff)
            return 1f - Mathf.SmoothStep(0f, 1f, (h - effectiveDawnStart) / Mathf.Max(0.01f, effectiveDawnOff - effectiveDawnStart));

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
        ApplyAllNow(snapImmediate: true);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Dusk (0.5)")]
    public void PreviewDusk()
    {
        editorPreviewNight = 0.5f;
        ApplyAllNow(snapImmediate: true);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Preview Day (0.0)")]
    public void PreviewDay()
    {
        editorPreviewNight = 0f;
        ApplyAllNow(snapImmediate: true);
#if UNITY_EDITOR
        UnityEditor.SceneView.RepaintAll();
#endif
    }

    [ContextMenu("Refresh Node List")]
    public void EditorRefreshNodes()
    {
        RefreshNodeList();
        ApplyAllNow(snapImmediate: true);
    }
}
