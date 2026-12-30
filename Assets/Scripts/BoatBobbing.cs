using UnityEngine;

public class BoatBobbing : MonoBehaviour
{
    [Header("Sakin Deniz Sallanma Ayarları")]
    [Tooltip("Dikey yükselme genliği (metre)")]
    public float verticalAmplitude = 0.035f;
    public float verticalSpeed = 1.15f;

    [Tooltip("Yalpa (yanlara eğilme) açısı (derece)")]
    public float rollAmplitude = 1.8f;
    public float rollSpeed = 0.92f;

    [Tooltip("Baş-kıç eğilme açısı (derece)")]
    public float pitchAmplitude = 1.2f;
    public float pitchSpeed = 0.76f;

    public float phaseOffset = 0.35f;

    [Header("Sarkan Bağlama Halatı")]
    public LineRenderer mooringRope;
    public Transform bowRingAnchor;
    public Transform mooringPostAnchor;
    [Range(6, 24)] public int ropeSegments = 14;
    [Min(0f)] public float ropeSag = 0.24f;
    [Tooltip("Halatın suya batmaması için minimum dünya Y yüksekliği")]
    public float minRopeWorldY = -1.94f;

    private Vector3 basePosition;
    private Quaternion baseRotation;
    private bool baseCaptured = false;

    void Awake()
    {
        CaptureBaseTransform();
    }

    void Start()
    {
        CaptureBaseTransform();
        UpdateMooringRopeNow();
    }

    public void CaptureBaseTransform()
    {
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
        baseCaptured = true;
    }

    void Update()
    {
        if (Time.timeScale <= 0.0001f) return;
        if (!baseCaptured) CaptureBaseTransform();

        float t = Time.time + phaseOffset;

        float bobY = (Mathf.Sin(t * verticalSpeed) * 0.72f +
                      Mathf.Sin(t * (verticalSpeed * 1.93f) + 0.8f) * 0.28f) * verticalAmplitude;

        float roll = (Mathf.Sin(t * rollSpeed + 0.4f) * 0.75f +
                      Mathf.Cos(t * (rollSpeed * 1.71f) + 1.2f) * 0.25f) * rollAmplitude;

        float pitch = (Mathf.Sin(t * pitchSpeed + 1.6f) * 0.70f +
                       Mathf.Sin(t * (pitchSpeed * 1.63f) + 0.3f) * 0.30f) * pitchAmplitude;

        transform.localPosition = basePosition + Vector3.up * bobY;
        transform.localRotation = baseRotation * Quaternion.Euler(pitch, 0f, roll);
    }

    void LateUpdate()
    {
        UpdateMooringRopeNow();
    }

    public void UpdateMooringRopeNow()
    {
        if (mooringRope == null || bowRingAnchor == null || mooringPostAnchor == null)
            return;

        int count = Mathf.Max(6, ropeSegments);
        if (mooringRope.positionCount != count)
            mooringRope.positionCount = count;

        Vector3 start = mooringPostAnchor.position;
        Vector3 end = bowRingAnchor.position;

        // Kayık hareket ettikçe sarkma hafifçe nefes alır
        float stretch = Vector3.Distance(start, end);
        float dynamicSag = Mathf.Clamp(ropeSag + Mathf.Max(0f, 3.0f - stretch) * 0.08f, 0.06f, 0.65f);

        for (int i = 0; i < count; i++)
        {
            float u = (float)i / (count - 1);
            Vector3 p = Vector3.Lerp(start, end, u);
            float sagOffset = 4f * u * (1f - u) * dynamicSag;
            p.y = Mathf.Max(minRopeWorldY, p.y - sagOffset);
            mooringRope.SetPosition(i, p);
        }
    }
}
