using UnityEngine;

[ExecuteAlways]
public class NightLightNode : MonoBehaviour
{
    [Header("Hedef Işık ve Parlayan Camlar")]
    public Light targetLight;
    public Renderer[] emissiveRenderers;

    [Header("Hikâye Açılma Günü (1 = İlk Günden İtibaren)")]
    [Range(1, 4)] public int minDay = 1;

    [Header("Işık & Emission Ayarları")]
    [Min(0f)] public float maxIntensity = 3.0f;
    public Color lightColor = new Color(1.00f, 0.73f, 0.40f, 1f); // #FFBA66
    [ColorUsage(false, true)] public Color maxEmissionColor = new Color(2.4f, 1.45f, 0.55f, 1f);

    [Header("Organik Fener Titreşimi")]
    [Range(0f, 0.2f)] public float flickerAmount = 0.045f;
    [Range(0.2f, 8f)] public float flickerSpeed = 2.4f;
    [Tooltip("Negatifse dünya pozisyonundan otomatik benzersiz faz üretilir.")]
    public float phaseOffset = -1f;

    private MaterialPropertyBlock propBlock;
    private float resolvedPhase;
    private bool phaseInitialized = false;

    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    void OnEnable()
    {
        EnsureReferences();
        IslandNightLightingController.RegisterNode(this);
    }

    void OnDisable()
    {
        IslandNightLightingController.UnregisterNode(this);
    }

    public void EnsureReferences()
    {
        if (targetLight == null)
            targetLight = GetComponentInChildren<Light>(true);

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
    }

    public void ApplyNightFactor(float nightFactor, int activeDay, bool useStoryDayProgression, float timeSeconds)
    {
        EnsureReferences();

        bool unlocked = !useStoryDayProgression || activeDay >= minDay;
        float effective = unlocked ? Mathf.Clamp01(nightFactor) : 0f;

        float flick = 1f;
        if (effective > 0.01f && flickerAmount > 0.0001f && Application.isPlaying)
        {
            float w1 = Mathf.Sin(timeSeconds * flickerSpeed + resolvedPhase);
            float w2 = Mathf.Sin(timeSeconds * (flickerSpeed * 2.13f) + resolvedPhase * 1.7f);
            flick = 1f + (w1 * 0.65f + w2 * 0.35f) * flickerAmount;
        }

        float finalFactor = effective * flick;

        if (targetLight != null)
        {
            if (effective <= 0.001f)
            {
                targetLight.intensity = 0f;
                if (targetLight.enabled) targetLight.enabled = false;
            }
            else
            {
                if (!targetLight.enabled) targetLight.enabled = true;
                targetLight.color = lightColor;
                targetLight.intensity = maxIntensity * finalFactor;
            }
        }

        if (emissiveRenderers != null && emissiveRenderers.Length > 0)
        {
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            Color emColor = effective <= 0.001f ? Color.black : (maxEmissionColor * finalFactor);

            for (int i = 0; i < emissiveRenderers.Length; i++)
            {
                Renderer r = emissiveRenderers[i];
                if (r == null) continue;

                r.GetPropertyBlock(propBlock);
                propBlock.SetColor(EmissionColorPropId, emColor);
                r.SetPropertyBlock(propBlock);
            }
        }
    }
}
