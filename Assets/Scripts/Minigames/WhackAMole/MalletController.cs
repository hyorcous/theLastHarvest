using System.Collections;
using UnityEngine;

public class MalletController : MonoBehaviour
{
    [Header("References")]
    public Camera aimCamera;
    public Transform playfieldPlaneTransform;

    [Header("Hover & Swing Tuning")]
    public float followSpeed = 22f;
    public float hoverHeight = 0.34f;
    public Vector3 malletOffset = new Vector3(0.22f, 0f, -0.26f);
    public float swingDownAngle = 72f;
    public float swingDownDuration = 0.065f;
    public float swingReturnDuration = 0.14f;

    [Header("Camera Micro Shake")]
    public float shakeIntensity = 0.015f;
    public float shakeDuration = 0.08f;

    private Vector3 idleLocalPos;
    private Quaternion idleLocalRot;
    private Vector3 baseCamLocalPos;
    private bool hasCapturedPose;
    private bool isSwinging;
    private float shakeTimer;
    private Coroutine swingCoroutine;

    void Awake()
    {
        CaptureRestPose();
    }

    public void CaptureRestPose()
    {
        idleLocalPos = transform.localPosition;
        idleLocalRot = transform.localRotation;
        if (aimCamera != null)
        {
            baseCamLocalPos = aimCamera.transform.localPosition;
        }
        hasCapturedPose = true;
    }

    public void UpdateTracking(Vector2 screenMousePos)
    {
        if (aimCamera == null || isSwinging) return;

        Ray ray = aimCamera.ScreenPointToRay(screenMousePos);
        Vector3 planeNormal = playfieldPlaneTransform != null ? playfieldPlaneTransform.up : Vector3.up;
        Vector3 planePoint = playfieldPlaneTransform != null ? playfieldPlaneTransform.position : transform.position;
        Plane boardPlane = new Plane(planeNormal, planePoint);

        if (boardPlane.Raycast(ray, out float enter))
        {
            Vector3 hitWorld = ray.GetPoint(enter);
            Vector3 targetWorld = hitWorld + Vector3.up * hoverHeight + malletOffset;

            if (playfieldPlaneTransform != null)
            {
                Vector3 lp = playfieldPlaneTransform.InverseTransformPoint(targetWorld);
                lp.x = Mathf.Clamp(lp.x, -0.85f, 1.05f);
                lp.z = Mathf.Clamp(lp.z, -0.85f, 0.72f);
                targetWorld = playfieldPlaneTransform.TransformPoint(lp);
            }

            transform.position = Vector3.Lerp(transform.position, targetWorld, Mathf.Clamp01(followSpeed * Time.deltaTime));
        }

        if (shakeTimer > 0f && aimCamera != null)
        {
            shakeTimer -= Time.deltaTime;
            float fade = Mathf.Clamp01(shakeTimer / Mathf.Max(0.01f, shakeDuration));
            Vector2 rnd = Random.insideUnitCircle * (shakeIntensity * fade);
            aimCamera.transform.localPosition = baseCamLocalPos + new Vector3(rnd.x, rnd.y, 0f);
            if (shakeTimer <= 0f)
            {
                aimCamera.transform.localPosition = baseCamLocalPos;
            }
        }
    }

    public void TriggerSwing(Vector3 targetWorldPos, bool isPositiveHit, bool isPenalty)
    {
        if (swingCoroutine != null) StopCoroutine(swingCoroutine);
        swingCoroutine = StartCoroutine(SwingRoutine(targetWorldPos, isPositiveHit || isPenalty));
    }

    IEnumerator SwingRoutine(Vector3 targetWorldPos, bool shake)
    {
        isSwinging = true;
        Vector3 snapPos = targetWorldPos + Vector3.up * hoverHeight + malletOffset;
        transform.position = snapPos;

        Quaternion startRot = idleLocalRot;
        Quaternion downRot = idleLocalRot * Quaternion.Euler(swingDownAngle, 0f, 0f);

        float elapsed = 0f;
        while (elapsed < swingDownDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, swingDownDuration));
            transform.localRotation = Quaternion.Slerp(startRot, downRot, t * t);
            yield return null;
        }

        if (shake) shakeTimer = shakeDuration;

        elapsed = 0f;
        while (elapsed < swingReturnDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, swingReturnDuration));
            transform.localRotation = Quaternion.Slerp(downRot, startRot, Mathf.Sin(t * Mathf.PI * 0.5f));
            yield return null;
        }

        transform.localRotation = startRot;
        isSwinging = false;
        swingCoroutine = null;
    }

    public void ResetMallet()
    {
        if (swingCoroutine != null)
        {
            StopCoroutine(swingCoroutine);
            swingCoroutine = null;
        }
        isSwinging = false;
        shakeTimer = 0f;
        if (hasCapturedPose)
        {
            transform.localPosition = idleLocalPos;
            transform.localRotation = idleLocalRot;
            if (aimCamera != null) aimCamera.transform.localPosition = baseCamLocalPos;
        }
    }
}
