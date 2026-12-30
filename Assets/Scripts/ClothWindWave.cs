using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class ClothWindWave : MonoBehaviour
{
    [Header("Dalgalanma Ayarları")]
    public float waveSpeed = 1.9f;
    public float waveAmplitudeZ = 0.15f;
    public float swayAmplitudeX = 0.055f;
    public float gustSpeed = 0.5f;
    public float phaseOffset = 0f;
    [Tooltip("Üst kenar kilidinin sertliği: (1 - uv.y)^pinPower")]
    [Range(1.0f, 3.0f)] public float pinPower = 1.5f;

    private MeshFilter meshFilter;
    private Mesh runtimeMesh;
    private Vector3[] baseVertices;
    private Vector2[] baseUVs;
    private Vector3[] displacedVertices;
    private bool initialized;

    void Awake()
    {
        InitializeRuntimeMesh();
    }

    void OnEnable()
    {
        InitializeRuntimeMesh();
    }

    void OnDestroy()
    {
        if (runtimeMesh != null)
        {
            if (Application.isPlaying)
                Destroy(runtimeMesh);
            else
                DestroyImmediate(runtimeMesh);
            runtimeMesh = null;
        }
    }

    public void InitializeRuntimeMesh()
    {
        if (initialized && runtimeMesh != null) return;

        if (meshFilter == null)
            meshFilter = GetComponent<MeshFilter>();
        if (meshFilter == null || meshFilter.sharedMesh == null)
            return;

        runtimeMesh = Instantiate(meshFilter.sharedMesh);
        runtimeMesh.name = meshFilter.sharedMesh.name + "_RuntimeWave";
        runtimeMesh.MarkDynamic();

        baseVertices = runtimeMesh.vertices;
        baseUVs = runtimeMesh.uv;
        displacedVertices = new Vector3[baseVertices.Length];

        // Dalgalanan köşelerin frustum dışına düşüp kesilmemesi için sınırları genişlet
        Bounds b = runtimeMesh.bounds;
        b.Expand(new Vector3(0.6f, 0.4f, 0.8f));
        runtimeMesh.bounds = b;

        meshFilter.mesh = runtimeMesh;
        initialized = true;
    }

    void Update()
    {
        ApplyWaveAtTime(Time.time);
    }

    public void ApplyWaveAtTime(float t)
    {
        if (!initialized)
            InitializeRuntimeMesh();
        if (!initialized || runtimeMesh == null || baseVertices == null || baseUVs == null || baseUVs.Length != baseVertices.Length)
            return;

        float gustWave = Mathf.Sin(t * gustSpeed + phaseOffset * 0.43f) * Mathf.Cos(t * gustSpeed * 0.57f + 1.1f);
        float gust = 0.65f + 0.35f * (0.5f + 0.5f * gustWave);
        float speedT = t * waveSpeed + phaseOffset;

        for (int i = 0; i < baseVertices.Length; i++)
        {
            Vector3 v = baseVertices[i];
            float vCoord = Mathf.Clamp01(1f - baseUVs[i].y); // Üst kenar (uv.y=1) => 0, alt etek (uv.y=0) => 1
            float weight = Mathf.Pow(vCoord, pinPower);

            if (weight <= 0.0001f)
            {
                displacedVertices[i] = v;
                continue;
            }

            float uCentered = baseUVs[i].x - 0.5f;

            // Çok frekanslı yumuşak dalgalanma + etek ucu kıvrılması
            float primary = Mathf.Sin(speedT - vCoord * 3.8f + uCentered * 1.9f);
            float secondary = Mathf.Sin(speedT * 1.87f - vCoord * 6.1f - uCentered * 3.2f + 0.7f);
            float flutter = Mathf.Sin(speedT * 2.91f + uCentered * 4.5f - vCoord * 4.4f);

            float zBillow = (primary * 0.58f + secondary * 0.28f + flutter * 0.14f) * waveAmplitudeZ * gust * weight;
            float xSway = (Mathf.Sin(speedT * 0.78f - vCoord * 2.3f + 0.4f) * 0.7f +
                           Mathf.Cos(speedT * 1.43f + vCoord * 1.8f) * 0.3f) * swayAmplitudeX * gust * weight;
            // Kumaş öne/arkaya şiştiğinde boyu uzamış görünmesin diye hafif yukarı yay telafisi
            float yLift = Mathf.Abs(zBillow) * 0.14f * weight;

            displacedVertices[i] = new Vector3(v.x + xSway, v.y + yLift, v.z + zBillow);
        }

        runtimeMesh.vertices = displacedVertices;
        runtimeMesh.RecalculateNormals();
    }
}
