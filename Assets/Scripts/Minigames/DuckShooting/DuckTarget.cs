using System.Collections;
using UnityEngine;

public enum DuckTargetType
{
    SlowYellow,
    FastRed,
    BonusGold,
    PenaltyBlack
}

[RequireComponent(typeof(BoxCollider))]
public class DuckTarget : MonoBehaviour
{
    [Header("Target Settings")]
    public DuckTargetType targetType = DuckTargetType.SlowYellow;
    public float moveSpeed = 0.42f;
    public float minLocalX = -0.66f;
    public float maxLocalX = 0.66f;
    [Tooltip("Yan çerçeve arkasında kalan gizli bölge genişliği (m).")]
    public float hiddenMargin = 0.14f;
    [Tooltip("1 = sağa doğru (+X), -1 = sola doğru (-X)")]
    public int moveDirection = 1;

    [Header("Conveyor Vibration / Wave")]
    public float bobAmplitude = 0.008f;
    public float bobSpeed = 4.5f;
    public float bobPhaseOffset = 0f;

    [Header("Hinged Knockdown & Respawn")]
    [Tooltip("Taban menteşe ekseni alt objesi. Boşsa 'HingePivot' veya 'Visual' aranır.")]
    public Transform hingePivot;
    [Tooltip("Geriye doğru uyumluluk için görsel alt obje referansı.")]
    public Transform visualPivot;
    [Tooltip("-1 = yerel -Z yönüne (oyuncudan uzağa) geriye yatar, +1 = +Z yönüne yatar.")]
    public float knockBackDirection = -1f;
    [Tooltip("Açıkken devrik hedef yalnızca perde arkasından tur döndüğünde tekrar dikilir.")]
    public bool respawnOnWrapOnly = true;
    public float respawnDelay = 2.5f;
    public float hitFlashDuration = 0.14f;

    public bool IsKnockedDown { get; private set; }
    public bool IsHiddenInCurtain
    {
        get
        {
            float x = transform.localPosition.x;
            return x < (minLocalX + hiddenMargin) || x > (maxLocalX - hiddenMargin);
        }
    }
    public bool CanBeHit => !IsKnockedDown && !IsHiddenInCurtain;
    public bool IsPenalty => targetType == DuckTargetType.PenaltyBlack;

    public int ScoreValue
    {
        get
        {
            switch (targetType)
            {
                case DuckTargetType.SlowYellow:
                    return 10;
                case DuckTargetType.FastRed:
                    return 25;
                case DuckTargetType.BonusGold:
                    return 40;
                case DuckTargetType.PenaltyBlack:
                    return -15;
                default:
                    return 0;
            }
        }
    }

    private Vector3 initialLocalPosition;
    private float baseLocalY;
    private float respawnTimer;
    private float knockAnimElapsed = -1f;
    private float hitFlashTimer;
    private Renderer[] visualRenderers;
    private Color[] baseColors;
    private MaterialPropertyBlock propertyBlock;
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static Material sharedSparkMaterial;

    void Awake()
    {
        initialLocalPosition = transform.localPosition;
        baseLocalY = initialLocalPosition.y;
        moveDirection = moveDirection >= 0 ? 1 : -1;

        if (Mathf.Approximately(bobPhaseOffset, 0f))
        {
            bobPhaseOffset = initialLocalPosition.x * 5.2f;
        }

        if (hingePivot == null)
        {
            Transform foundHinge = transform.Find("HingePivot");
            if (foundHinge != null) hingePivot = foundHinge;
        }

        if (visualPivot == null)
        {
            if (hingePivot != null)
            {
                Transform foundVisual = hingePivot.Find("Visual");
                visualPivot = foundVisual != null ? foundVisual : hingePivot;
            }
            else
            {
                Transform foundVisual = transform.Find("Visual");
                visualPivot = foundVisual != null ? foundVisual : transform;
            }
        }

        if (hingePivot == null)
        {
            hingePivot = visualPivot;
        }

        CacheRenderers();
    }

    void CacheRenderers()
    {
        propertyBlock = new MaterialPropertyBlock();
        Transform searchRoot = visualPivot != null ? visualPivot : (hingePivot != null ? hingePivot : transform);
        visualRenderers = searchRoot.GetComponentsInChildren<Renderer>(true);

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
        // Continuous conveyor movement (alive even before minigame starts)
        Vector3 localPos = transform.localPosition;
        float dir = moveDirection >= 0 ? 1f : -1f;
        localPos.x += dir * moveSpeed * Time.deltaTime;

        bool wrapped = false;
        if (maxLocalX > minLocalX)
        {
            if (dir > 0f && localPos.x > maxLocalX)
            {
                localPos.x = minLocalX + (localPos.x - maxLocalX);
                wrapped = true;
            }
            else if (dir < 0f && localPos.x < minLocalX)
            {
                localPos.x = maxLocalX - (minLocalX - localPos.x);
                wrapped = true;
            }
        }

        // Subtle mechanical rail vibration / bob
        localPos.y = baseLocalY + Mathf.Sin(Time.time * bobSpeed + bobPhaseOffset) * bobAmplitude;
        transform.localPosition = localPos;

        // Stand back upright behind side curtain on wrap (or after delay if wrap-only disabled)
        if (wrapped && IsKnockedDown)
        {
            StandUpImmediate();
        }
        else if (!respawnOnWrapOnly && IsKnockedDown)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                IsKnockedDown = false;
                knockAnimElapsed = -1f;
                respawnTimer = 0f;
            }
        }

        // Hinged spring-bounce knockdown animation on HingePivot
        if (hingePivot != null && hingePivot != transform)
        {
            if (IsKnockedDown)
            {
                if (knockAnimElapsed >= 0f)
                {
                    knockAnimElapsed += Time.deltaTime;
                    float angle = EvaluateSpringAngle(knockAnimElapsed);
                    hingePivot.localRotation = Quaternion.Euler(knockBackDirection * angle, 0f, 0f);
                }
            }
            else
            {
                hingePivot.localRotation = Quaternion.Lerp(hingePivot.localRotation, Quaternion.identity, Mathf.Clamp01(10f * Time.deltaTime));
            }
        }

        // Hit flash update via MaterialPropertyBlock
        if (hitFlashTimer > 0f)
        {
            hitFlashTimer -= Time.deltaTime;
            if (hitFlashTimer <= 0f)
            {
                hitFlashTimer = 0f;
                ClearHitFlash();
            }
            else
            {
                float t = Mathf.Clamp01(hitFlashTimer / Mathf.Max(0.01f, hitFlashDuration));
                Color flashColor = IsPenalty ? new Color(1f, 0.22f, 0.22f, 1f) : new Color(1f, 0.98f, 0.78f, 1f);
                ApplyHitFlash(flashColor, t);
            }
        }
    }

    float EvaluateSpringAngle(float elapsed)
    {
        if (elapsed < 0.10f)
        {
            float t = elapsed / 0.10f;
            return Mathf.Lerp(0f, 95f, t * t);
        }
        if (elapsed < 0.20f)
        {
            float t = (elapsed - 0.10f) / 0.10f;
            return Mathf.Lerp(95f, 82f, Mathf.Sin(t * Mathf.PI * 0.5f));
        }
        if (elapsed < 0.30f)
        {
            float t = (elapsed - 0.20f) / 0.10f;
            return Mathf.Lerp(82f, 90f, Mathf.Sin(t * Mathf.PI * 0.5f));
        }
        return 90f;
    }

    public int OnHit()
    {
        return OnHit(transform.position + Vector3.up * 0.12f);
    }

    public int OnHit(Vector3 hitWorldPoint)
    {
        if (!CanBeHit)
        {
            return 0;
        }

        IsKnockedDown = true;
        knockAnimElapsed = 0f;
        respawnTimer = respawnDelay;
        hitFlashTimer = hitFlashDuration;

        Color flashColor = IsPenalty ? new Color(1f, 0.22f, 0.22f, 1f) : Color.white;
        ApplyHitFlash(flashColor, 0.95f);

        Color sparkColor = IsPenalty
            ? new Color(1f, 0.25f, 0.20f, 1f)
            : (targetType == DuckTargetType.BonusGold ? new Color(1f, 0.88f, 0.25f, 1f) : new Color(1f, 0.96f, 0.65f, 1f));
        StartCoroutine(SpawnSparkBurst(hitWorldPoint, sparkColor));

        return ScoreValue;
    }

    void StandUpImmediate()
    {
        IsKnockedDown = false;
        knockAnimElapsed = -1f;
        respawnTimer = 0f;
        if (hingePivot != null && hingePivot != transform)
        {
            hingePivot.localRotation = Quaternion.identity;
        }
    }

    public void ResetTarget()
    {
        IsKnockedDown = false;
        knockAnimElapsed = -1f;
        respawnTimer = 0f;
        hitFlashTimer = 0f;
        transform.localPosition = initialLocalPosition;

        if (hingePivot != null && hingePivot != transform)
        {
            hingePivot.localRotation = Quaternion.identity;
        }

        ClearHitFlash();
    }

    void ApplyHitFlash(Color flashColor, float intensity)
    {
        if (visualRenderers == null || propertyBlock == null) return;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorPropertyId, Color.Lerp(baseColors[i], flashColor, intensity));
            r.SetPropertyBlock(propertyBlock);
        }
    }

    void ClearHitFlash()
    {
        if (visualRenderers == null || propertyBlock == null) return;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer r = visualRenderers[i];
            if (r == null) continue;
            r.SetPropertyBlock(null);
        }
    }

    IEnumerator SpawnSparkBurst(Vector3 origin, Color color)
    {
        Material sparkMat = GetSharedSparkMaterial();
        const int count = 5;
        GameObject[] sparks = new GameObject[count];
        Vector3[] velocities = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "DuckHitSpark";
            s.transform.position = origin;
            s.transform.localScale = Vector3.one * 0.028f;
            Collider c = s.GetComponent<Collider>();
            if (c != null) Destroy(c);

            Renderer r = s.GetComponent<Renderer>();
            if (r != null)
            {
                if (sparkMat != null) r.sharedMaterial = sparkMat;
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                mpb.SetColor(BaseColorPropertyId, color);
                r.SetPropertyBlock(mpb);
            }

            Vector3 randDir = Random.onUnitSphere;
            randDir.y = Mathf.Abs(randDir.y) * 0.8f + 0.2f;
            velocities[i] = randDir.normalized * Random.Range(0.9f, 1.8f);
            sparks[i] = s;
        }

        const float duration = 0.22f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            for (int i = 0; i < count; i++)
            {
                if (sparks[i] == null) continue;
                sparks[i].transform.position += velocities[i] * Time.deltaTime;
                velocities[i] += Vector3.down * (4.5f * Time.deltaTime);
                sparks[i].transform.localScale = Vector3.one * Mathf.Lerp(0.028f, 0f, t);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (sparks[i] != null) Destroy(sparks[i]);
        }
    }

    static Material GetSharedSparkMaterial()
    {
        if (sharedSparkMaterial != null) return sharedSparkMaterial;
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh != null)
        {
            sharedSparkMaterial = new Material(sh);
            sharedSparkMaterial.hideFlags = HideFlags.HideAndDontSave;
        }
        return sharedSparkMaterial;
    }
}
