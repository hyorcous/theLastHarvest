using UnityEngine;

namespace AdaptiveMusic
{
    /// <summary>Hedefi yukarıdan, izometrik açıyla yumuşakça takip eden kamera.</summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 targetOffset = new Vector3(0f, 1f, 0f);

        [Header("Açı")]
        [Tooltip("Klasik izometrik için ~30-35 derece")]
        [Range(10f, 89f)] public float pitch = 35f;
        [Tooltip("Klasik izometrik için 45 derece")]
        public float yaw = 45f;
        public float distance = 30f;

        [Header("Projeksiyon")]
        public bool orthographic = true;
        [Min(1f)] public float orthographicSize = 10f;
        [Range(10f, 90f)] public float perspectiveFov = 30f;

        [Header("Takip")]
        [Min(0f)] public float smoothTime = 0.2f;

        Camera cam;
        Vector3 velocity;

        void Awake()
        {
            cam = GetComponent<Camera>();
            ApplyProjection();
        }

        void Start() => SnapToTarget();

        void OnValidate()
        {
            if (cam == null) cam = GetComponent<Camera>();
            ApplyProjection();
        }

        void ApplyProjection()
        {
            if (cam == null) return;
            cam.orthographic = orthographic;
            cam.orthographicSize = orthographicSize;
            cam.fieldOfView = perspectiveFov;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = Mathf.Max(100f, distance * 3f);
        }

        Vector3 DesiredPosition(out Quaternion rot)
        {
            rot = Quaternion.Euler(pitch, yaw, 0f);
            return target.position + targetOffset - rot * Vector3.forward * distance;
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            transform.position = DesiredPosition(out var rot);
            transform.rotation = rot;
            velocity = Vector3.zero;
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = DesiredPosition(out var rot);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
            transform.rotation = rot;
        }
    }
}
