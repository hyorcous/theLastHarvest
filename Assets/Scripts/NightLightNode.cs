using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class NightLightNode : MonoBehaviour
{
    private struct ExtraEmissiveEntry
    {
        public Renderer renderer;
        public Color originalEmissionColor;
    }

    [Header("Hedef Işık ve Parlayan Camlar")]
    public Light targetLight;
    public Renderer[] emissiveRenderers;

    [Header("Hikâye Açılma Günü (1 = İlk Günden İtibaren)")]
    [Range(1, 4)] public int minDay = 1;

    [Header("Işık & Emission Ayarları")]
    [Min(0f)] public float maxIntensity = 3.0f;
    public Color lightColor = new Color(1.00f, 0.73f, 0.40f, 1f); // #FFBA66
    [ColorUsage(false, true)] public Color maxEmissionColor = new Color(2.4f, 1.45f, 0.55f, 1f);
    [Tooltip("Işığın açılıp kapanırken hedef parlaklığa yumuşak geçiş hızı.")]
    [Min(0.1f)] [SerializeField] private float intensityLerpSpeed = 3.0f;

    [Header("Organik Fener Titreşimi")]
    [Range(0f, 0.2f)] public float flickerAmount = 0.045f;
    [Range(0.2f, 8f)] public float flickerSpeed = 2.4f;
    [Tooltip("Negatifse dünya pozisyonundan otomatik benzersiz faz üretilir.")]
    public float phaseOffset = -1f;

    [Header("Özel Kesin Kapalı Saat Aralığı (Opsiyonel)")]
    public bool enforceCustomDayOffWindow = false;
    [Range(0f, 12f)] public float customDayOffStartHour = 5.5f;
    [Range(12f, 24f)] public float customDayOffEndHour = 17.5f;

    private MaterialPropertyBlock propBlock;
    private float resolvedPhase;
    private bool phaseInitialized = false;
    private float currentIntensity = 0f;
    private bool hasInitializedIntensity = false;
    private readonly List<ExtraEmissiveEntry> fixtureEmissiveRenderers = new List<ExtraEmissiveEntry>();
    private bool hasCachedFixtureEmissives = false;

    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    void OnEnable()
    {
        EnsureReferences();
        IslandNightLightingController.RegisterNode(this);

        if (IslandNightLightingController.Instance != null &&
            IslandNightLightingController.Instance.gameObject.scene == gameObject.scene)
        {
            IslandNightLightingController.Instance.ApplyNodeNow(this, snapImmediate: true);
        }
    }

    void OnDisable()
    {
        IslandNightLightingController.UnregisterNode(this);
    }

    public void EnsureReferences()
    {
        if (targetLight == null)
        {
            Light candidate = GetComponentInChildren<Light>(true);
            if (candidate != null && candidate.type != LightType.Directional)
                targetLight = candidate;
        }

        if (!phaseInitialized)
        {
            if (phaseOffset >= 0f)
            {
                resolvedPhase = phaseOffset;
            }
            else
            {
                Vector3 p = transform.position;
                resolvedPhase = Mathf.Abs(p.x * 1.37f + p.z * 2.19f + p.y * 0.73f) % (Mathf.PI * 2f);
            }
            phaseInitialized = true;
        }

        if (!hasCachedFixtureEmissives)
        {
            CacheFixtureEmissiveRenderers();
            hasCachedFixtureEmissives = true;
        }
    }

    public bool HasValidPhysicalModel()
    {
        EnsureReferences();
        if (targetLight == null || targetLight.type == LightType.Directional)
            return false;

        return IslandNightLightingController.HasAttachedPhysicalModel(targetLight, this);
    }

    public void ForceOff(bool hideGlowProxies)
    {
        EnsureReferences();
        currentIntensity = 0f;
        hasInitializedIntensity = true;

        if (targetLight != null && targetLight.type != LightType.Directional)
        {
            targetLight.intensity = 0f;
            if (targetLight.enabled) targetLight.enabled = false;
        }

        ApplyEmissiveColor(Color.black, 0f, hideGlowProxies);
    }

    public void ApplyNightFactor(
        float nightFactor,
        int activeDay,
        bool useStoryDayProgression,
        float timeSeconds,
        float deltaTime = -1f,
        bool snapImmediate = false)
    {
        EnsureReferences();

        if (targetLight != null && targetLight.type == LightType.Directional)
            return;

        if (!HasValidPhysicalModel())
        {
            ForceOff(hideGlowProxies: true);
            return;
        }

        bool unlocked = !useStoryDayProgression || activeDay >= minDay;
        float effective = unlocked ? Mathf.Clamp01(nightFactor) : 0f;

        if (enforceCustomDayOffWindow && effective > 0f)
        {
            float checkHour = -1f;
            if (!Application.isPlaying && IslandNightLightingController.Instance != null && IslandNightLightingController.Instance.editorPreviewHour >= 0f)
                checkHour = IslandNightLightingController.Instance.editorPreviewHour;
            else if (GameManager.Instance != null)
                checkHour = Mathf.Repeat(GameManager.Instance.timeOfDay, 1f) * 24f;

            if (checkHour >= 0f && checkHour >= customDayOffStartHour && checkHour < customDayOffEndHour)
                effective = 0f;
        }

        float flick = 1f;
        if (effective > 0.01f && flickerAmount > 0.0001f && Application.isPlaying)
        {
            float w1 = Mathf.Sin(timeSeconds * flickerSpeed + resolvedPhase);
            float w2 = Mathf.Sin(timeSeconds * (flickerSpeed * 2.13f) + resolvedPhase * 1.7f);
            flick = 1f + (w1 * 0.65f + w2 * 0.35f) * flickerAmount;
        }

        float targetIntensity = effective <= 0.001f ? 0f : (maxIntensity * effective * flick);

        if (snapImmediate || !Application.isPlaying || !hasInitializedIntensity)
        {
            currentIntensity = targetIntensity;
            hasInitializedIntensity = true;
        }
        else
        {
            float dt = deltaTime >= 0f ? Mathf.Min(deltaTime, 0.05f) : Mathf.Min(Time.deltaTime, 0.05f);
            float lerpT = Mathf.Clamp01(Mathf.Max(0.1f, intensityLerpSpeed) * dt);
            currentIntensity = Mathf.Lerp(currentIntensity, targetIntensity, lerpT);
            if (effective <= 0.001f && currentIntensity < 0.01f)
                currentIntensity = 0f;
        }

        bool isOff = effective <= 0.001f && currentIntensity <= 0.001f;

        if (targetLight != null)
        {
            if (isOff)
            {
                targetLight.intensity = 0f;
                if (targetLight.enabled) targetLight.enabled = false;
            }
            else
            {
                if (!targetLight.enabled) targetLight.enabled = true;
                targetLight.color = lightColor;
                targetLight.intensity = currentIntensity;
            }
        }

        float normalizedVisualFactor = isOff
            ? 0f
            : (maxIntensity > 0.001f ? Mathf.Clamp01(currentIntensity / maxIntensity) : effective);

        Color emColor = isOff ? Color.black : (maxEmissionColor * normalizedVisualFactor);
        ApplyEmissiveColor(emColor, normalizedVisualFactor, hideGlowProxies: false);
    }

    void ApplyEmissiveColor(Color emColor, float normalizedFactor, bool hideGlowProxies)
    {
        if (propBlock == null) propBlock = new MaterialPropertyBlock();

        if (emissiveRenderers != null && emissiveRenderers.Length > 0)
        {
            for (int i = 0; i < emissiveRenderers.Length; i++)
            {
                Renderer r = emissiveRenderers[i];
                if (r == null) continue;

                if (IslandNightLightingController.IsProceduralGlowProxy(r))
                {
                    bool shouldEnable = !hideGlowProxies;
                    if (r.enabled != shouldEnable)
                        r.enabled = shouldEnable;
                }

                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(EmissionColorPropId, emColor);
                r.SetPropertyBlock(propBlock);
            }
        }

        for (int i = 0; i < fixtureEmissiveRenderers.Count; i++)
        {
            ExtraEmissiveEntry entry = fixtureEmissiveRenderers[i];
            if (entry.renderer == null) continue;

            Color fixtureColor = normalizedFactor <= 0.001f
                ? Color.black
                : (entry.originalEmissionColor * normalizedFactor);

            entry.renderer.GetPropertyBlock(propBlock);
            propBlock.SetColor(EmissionColorPropId, fixtureColor);
            entry.renderer.SetPropertyBlock(propBlock);
        }
    }

    void CacheFixtureEmissiveRenderers()
    {
        fixtureEmissiveRenderers.Clear();

        HashSet<Renderer> explicitSet = new HashSet<Renderer>();
        if (emissiveRenderers != null)
        {
            for (int i = 0; i < emissiveRenderers.Length; i++)
            {
                if (emissiveRenderers[i] != null)
                    explicitSet.Add(emissiveRenderers[i]);
            }
        }

        // Lamp.mat gibi kendi materyalinde _EmissionColor taşıyan fiziksel lamba gövdesini de gündüz söndür
        if (IslandNightLightingController.IsLampNamedTransform(transform))
        {
            TryAddFixtureEmissive(GetComponent<Renderer>(), explicitSet);
        }

        Transform parent = transform.parent;
        if (parent != null && IslandNightLightingController.IsLampNamedTransform(parent))
        {
            Renderer parentRenderer = parent.GetComponent<Renderer>();
            TryAddFixtureEmissive(parentRenderer, explicitSet);
        }
    }

    void TryAddFixtureEmissive(Renderer r, HashSet<Renderer> explicitSet)
    {
        if (r == null || explicitSet.Contains(r)) return;
        Material mat = r.sharedMaterial;
        if (mat == null || !mat.HasProperty(EmissionColorPropId)) return;

        Color baseEmission = mat.GetColor(EmissionColorPropId);
        if (baseEmission.maxColorComponent <= 0.001f) return;

        fixtureEmissiveRenderers.Add(new ExtraEmissiveEntry
        {
            renderer = r,
            originalEmissionColor = baseEmission
        });
    }
}
