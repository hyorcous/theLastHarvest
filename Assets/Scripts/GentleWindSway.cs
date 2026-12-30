using UnityEngine;

public class GentleWindSway : MonoBehaviour
{
    public Vector3 swayAxis = new Vector3(1f, 0f, 0f);
    public float maxAngle = 9f;
    public float swaySpeed = 1.6f;
    public float phaseOffset = 0f;

    private Vector3 baseEuler;

    void Awake()
    {
        baseEuler = transform.localEulerAngles;
    }

    void Update()
    {
        float t = Time.time * swaySpeed + phaseOffset;
        float angle = (Mathf.Sin(t) * 0.72f + Mathf.Sin(t * 2.13f + 0.8f) * 0.28f) * maxAngle;
        transform.localEulerAngles = baseEuler + swayAxis.normalized * angle;
    }
}
