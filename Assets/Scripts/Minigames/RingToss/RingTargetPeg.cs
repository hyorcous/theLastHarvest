using UnityEngine;

public class RingTargetPeg : MonoBehaviour
{
    [Header("Target Scoring")]
    public int pointValue = 10;
    public float catchRadius = 0.14f;

    [Header("References")]
    public Transform neckPoint;
    public Transform visualRoot;

    [Header("Ring Stacking")]
    public float baseRestHeight = 0.045f;
    public float ringStackThickness = 0.025f;

    [Header("Hit Feedback")]
    public float wobbleIntensity = 9f;
    public float wobbleDuration = 0.45f;
    public float flashDuration = 0.22f;

    public int stackedRingCount { get; private set; }

    public Vector3 NeckWorldPosition => neckPoint != null ? neckPoint.position : transform.position + Vector3.up * 0.29f;

    private float wobbleTimer;
    private float flashTimer;
    private Quaternion baseVisualRot = Quaternion.identity;
    private Renderer[] visualRenderers;
    private Color[] baseColors;
    private MaterialPropertyBlock mpb;
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        if (neckPoint == null)
        {
            Transform foundNeck = transform.Find("NeckCatchPoint");
            if (foundNeck != null) neckPoint = foundNeck;
        }

        if (visualRoot == null)
        {
            Transform foundVisual = transform.Find("Visual");
            visualRoot = foundVisual != null ? foundVisual : transform;
        }

        if (visualRoot != null)
        {
            baseVisualRot = visualRoot.localRotation;
        }

        CacheRenderers();
    }

    void CacheRenderers()
    {
        mpb = new MaterialPropertyBlock();
        Transform search = visualRoot != null ? visualRoot : transform;
        visualRenderers = search.GetComponentsInChildren<Renderer>(true);
        baseColors = new Color[visualRenderers.Length];
        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorPropertyId))
            {
                baseColors[i] = r.sharedMaterial.GetColor(BaseColorPropertyId);
            }
            else
            {
                baseColors[i] = Color.white;
            }
        }
    }

    void Update()
    {
        if (wobbleTimer > 0f && visualRoot != null && visualRoot != transform)
        {
            wobbleTimer -= Time.deltaTime;
            if (wobbleTimer <= 0f)
            {
                wobbleTimer = 0f;
                visualRoot.localRotation = baseVisualRot;
            }
            else
            {
                float norm = wobbleTimer / Mathf.Max(0.01f, wobbleDuration);
                float angle = Mathf.Sin((1f - norm) * Mathf.PI * 6f) * wobbleIntensity * norm;
                visualRoot.localRotation = baseVisualRot * Quaternion.Euler(angle, 0f, angle * 0.45f);
            }
        }

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f)
            {
                flashTimer = 0f;
                ClearFlash();
            }
            else
            {
                float t = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
                ApplyFlash(new Color(1f, 0.96f, 0.72f, 1f), t * 0.85f);
            }
        }
    }

    public Vector3 ClaimCatchAndGetRestWorldPosition()
    {
        stackedRingCount++;
        wobbleTimer = wobbleDuration;
        flashTimer = flashDuration;
        ApplyFlash(Color.white, 0.9f);

        float stackY = baseRestHeight + (stackedRingCount - 1) * ringStackThickness;
        return transform.position + Vector3.up * stackY;
    }

    public void ResetPeg()
    {
        stackedRingCount = 0;
        wobbleTimer = 0f;
        flashTimer = 0f;
        if (visualRoot != null && visualRoot != transform)
        {
            visualRoot.localRotation = baseVisualRot;
        }
        ClearFlash();
    }

    void ApplyFlash(Color flashColor, float intensity)
    {
        if (visualRenderers == null || mpb == null) return;
        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorPropertyId, Color.Lerp(baseColors[i], flashColor, intensity));
            r.SetPropertyBlock(mpb);
        }
    }

    void ClearFlash()
    {
        if (visualRenderers == null) return;
        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r != null) r.SetPropertyBlock(null);
        }
    }
}
