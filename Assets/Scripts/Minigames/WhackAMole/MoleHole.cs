using System.Collections;
using UnityEngine;

public enum MoleType
{
    None,
    Normal,
    Gold,
    Penalty
}

[RequireComponent(typeof(BoxCollider))]
public class MoleHole : MonoBehaviour
{
    [Header("References")]
    public Transform moleMover;
    public Transform visualRoot;
    public GameObject normalVisual;
    public GameObject goldVisual;
    public GameObject penaltyVisual;

    [Header("Motion Settings")]
    public float hiddenLocalY = -0.26f;
    public float shownLocalY = 0.06f;
    public float popUpSpeed = 14f;
    public float popDownSpeed = 12f;
    public float whackSquashDuration = 0.18f;

    public MoleType CurrentType { get; private set; } = MoleType.None;
    public bool IsUp { get; private set; }
    public bool IsBusy => CurrentType != MoleType.None || isRetracting;
    public bool CanBeWhacked => IsUp && !isWhacked && CurrentType != MoleType.None;

    public int ScoreValue
    {
        get
        {
            switch (CurrentType)
            {
                case MoleType.Normal: return 10;
                case MoleType.Gold: return 30;
                case MoleType.Penalty: return -15;
                default: return 0;
            }
        }
    }

    private bool isWhacked;
    private bool isRetracting;
    private float stayTimer;
    private float squashTimer;
    private float flashTimer;
    private Vector3 baseVisualScale = Vector3.one;

    private Renderer[] allRenderers;
    private Color[] baseColors;
    private MaterialPropertyBlock mpb;
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static Material sharedSparkMat;

    void Awake()
    {
        if (moleMover == null)
        {
            Transform found = transform.Find("MoleMover");
            if (found != null) moleMover = found;
        }

        if (visualRoot == null && moleMover != null)
        {
            Transform found = moleMover.Find("Visual");
            visualRoot = found != null ? found : moleMover;
        }

        if (visualRoot != null)
        {
            baseVisualScale = visualRoot.localScale;
        }

        CacheRenderers();
        ResetHole();
    }

    void CacheRenderers()
    {
        mpb = new MaterialPropertyBlock();
        Transform search = visualRoot != null ? visualRoot : transform;
        allRenderers = search.GetComponentsInChildren<Renderer>(true);
        baseColors = new Color[allRenderers.Length];
        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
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

    public void Popup(MoleType type, float stayDuration)
    {
        if (type == MoleType.None) return;

        CurrentType = type;
        IsUp = true;
        isWhacked = false;
        isRetracting = false;
        stayTimer = stayDuration;
        squashTimer = 0f;
        flashTimer = 0f;

        if (normalVisual != null) normalVisual.SetActive(type == MoleType.Normal);
        if (goldVisual != null) goldVisual.SetActive(type == MoleType.Gold);
        if (penaltyVisual != null) penaltyVisual.SetActive(type == MoleType.Penalty);

        if (visualRoot != null)
        {
            visualRoot.localScale = baseVisualScale;
        }

        if (moleMover != null)
        {
            moleMover.gameObject.SetActive(true);
            Vector3 p = moleMover.localPosition;
            p.y = hiddenLocalY;
            moleMover.localPosition = p;
        }

        ClearFlash();
    }

    public bool Whack(out int points)
    {
        points = 0;
        if (!CanBeWhacked) return false;

        points = ScoreValue;
        isWhacked = true;
        IsUp = false;
        isRetracting = true;
        stayTimer = 0f;
        squashTimer = whackSquashDuration;
        flashTimer = 0.16f;

        Color flashCol = CurrentType == MoleType.Penalty
            ? new Color(1f, 0.2f, 0.2f, 1f)
            : (CurrentType == MoleType.Gold ? new Color(1f, 0.96f, 0.4f, 1f) : Color.white);
        ApplyFlash(flashCol, 0.92f);

        Vector3 burstPos = moleMover != null ? moleMover.position + transform.up * 0.16f : transform.position + transform.up * 0.16f;
        StartCoroutine(SpawnSparkBurst(burstPos, flashCol));
        return true;
    }

    public void ResetHole()
    {
        CurrentType = MoleType.None;
        IsUp = false;
        isWhacked = false;
        isRetracting = false;
        stayTimer = 0f;
        squashTimer = 0f;
        flashTimer = 0f;

        if (normalVisual != null) normalVisual.SetActive(false);
        if (goldVisual != null) goldVisual.SetActive(false);
        if (penaltyVisual != null) penaltyVisual.SetActive(false);

        if (visualRoot != null) visualRoot.localScale = baseVisualScale;

        if (moleMover != null)
        {
            Vector3 p = moleMover.localPosition;
            p.y = hiddenLocalY;
            moleMover.localPosition = p;
            moleMover.gameObject.SetActive(false);
        }

        ClearFlash();
    }

    void Update()
    {
        if (moleMover == null) return;

        if (IsUp && !isRetracting)
        {
            Vector3 p = moleMover.localPosition;
            p.y = Mathf.Lerp(p.y, shownLocalY, Mathf.Clamp01(popUpSpeed * Time.deltaTime));
            moleMover.localPosition = p;

            stayTimer -= Time.deltaTime;
            if (stayTimer <= 0f)
            {
                IsUp = false;
                isRetracting = true;
            }
        }
        else if (isRetracting)
        {
            float spd = isWhacked ? popDownSpeed * 1.45f : popDownSpeed;
            Vector3 p = moleMover.localPosition;
            p.y = Mathf.Lerp(p.y, hiddenLocalY, Mathf.Clamp01(spd * Time.deltaTime));
            moleMover.localPosition = p;

            if (Mathf.Abs(p.y - hiddenLocalY) <= 0.008f)
            {
                ResetHole();
            }
        }

        if (squashTimer > 0f && visualRoot != null)
        {
            squashTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(squashTimer / Mathf.Max(0.01f, whackSquashDuration));
            float yScale = Mathf.Lerp(1f, 0.45f, t);
            float xzScale = Mathf.Lerp(1f, 1.25f, t);
            visualRoot.localScale = new Vector3(baseVisualScale.x * xzScale, baseVisualScale.y * yScale, baseVisualScale.z * xzScale);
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
                float t = Mathf.Clamp01(flashTimer / 0.16f);
                Color col = CurrentType == MoleType.Penalty ? new Color(1f, 0.2f, 0.2f, 1f) : Color.white;
                ApplyFlash(col, t);
            }
        }
    }

    void ApplyFlash(Color flashColor, float intensity)
    {
        if (allRenderers == null || mpb == null) return;
        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorPropertyId, Color.Lerp(baseColors[i], flashColor, intensity));
            r.SetPropertyBlock(mpb);
        }
    }

    void ClearFlash()
    {
        if (allRenderers == null) return;
        for (int i = 0; i < allRenderers.Length; i++)
        {
            if (allRenderers[i] != null) allRenderers[i].SetPropertyBlock(null);
        }
    }

    IEnumerator SpawnSparkBurst(Vector3 origin, Color color)
    {
        Material mat = GetSharedSparkMaterial();
        const int count = 5;
        GameObject[] sparks = new GameObject[count];
        Vector3[] vels = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "WhackSpark";
            s.transform.position = origin;
            s.transform.localScale = Vector3.one * 0.036f;
            Collider c = s.GetComponent<Collider>();
            if (c != null) Destroy(c);

            Renderer r = s.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                MaterialPropertyBlock b = new MaterialPropertyBlock();
                b.SetColor(BaseColorPropertyId, color);
                r.SetPropertyBlock(b);
            }

            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.7f + 0.3f;
            vels[i] = dir.normalized * Random.Range(1.0f, 2.0f);
            sparks[i] = s;
        }

        const float dur = 0.20f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            for (int i = 0; i < count; i++)
            {
                if (sparks[i] == null) continue;
                sparks[i].transform.position += vels[i] * Time.deltaTime;
                vels[i] += Vector3.down * (4.8f * Time.deltaTime);
                sparks[i].transform.localScale = Vector3.one * Mathf.Lerp(0.036f, 0f, t);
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
        if (sharedSparkMat != null) return sharedSparkMat;
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh != null)
        {
            sharedSparkMat = new Material(sh);
            sharedSparkMat.hideFlags = HideFlags.HideAndDontSave;
        }
        return sharedSparkMat;
    }
}
