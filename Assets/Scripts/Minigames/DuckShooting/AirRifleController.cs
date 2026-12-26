using System.Collections;
using UnityEngine;

public class AirRifleController : MonoBehaviour
{
    [Header("References")]
    public Camera aimCamera;
    public Transform muzzlePoint;

    [Header("Aim & Natural Breathing Sway")]
    public float aimSmoothSpeed = 14f;
    public float swayAmount = 0.004f;
    public float swaySpeed = 1.6f;

    [Header("Fire Rhythm & Recoil")]
    public float fireCooldown = 0.45f;
    public float recoilKickBack = 0.055f;
    public float recoilTiltUp = 5.5f;
    public float recoilRecoverSpeed = 11f;

    [Header("Camera Micro Shake")]
    public float cameraShakeIntensity = 0.008f;
    public float cameraShakeDuration = 0.07f;

    [Header("Visual Tracer")]
    public float tracerDuration = 0.06f;

    [Header("Optional Audio")]
    public AudioSource audioSource;
    public AudioClip shootClip;
    public AudioClip cockClip;
    public AudioClip hitMetalClip;
    public AudioClip hitWoodClip;
    public AudioClip penaltyClip;
    public AudioClip emptyClickClip;
    [Range(0f, 1f)] public float soundVolume = 0.85f;

    public bool CanFire => Time.time >= nextFireTime;

    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private Vector3 baseCameraLocalPosition;
    private Quaternion baseCameraLocalRotation;
    private bool hasCapturedPose;

    private Vector3 recoilPosOffset;
    private float recoilPitchOffset;
    private float nextFireTime;
    private float shakeTimer;

    private Material tracerMaterial;
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
        CaptureRestingPose();
    }

    public void CaptureRestingPose()
    {
        baseLocalPosition = transform.localPosition;
        baseLocalRotation = transform.localRotation;

        if (aimCamera != null)
        {
            baseCameraLocalPosition = aimCamera.transform.localPosition;
            baseCameraLocalRotation = aimCamera.transform.localRotation;
        }

        recoilPosOffset = Vector3.zero;
        recoilPitchOffset = 0f;
        shakeTimer = 0f;
        hasCapturedPose = true;
    }

    public void BeginSession()
    {
        gameObject.SetActive(true);
        if (!hasCapturedPose)
        {
            CaptureRestingPose();
        }
        nextFireTime = 0f;
        recoilPosOffset = Vector3.zero;
        recoilPitchOffset = 0f;
        shakeTimer = 0f;
    }

    public void UpdateAim(Vector2 mouseScreenPos)
    {
        if (aimCamera == null) return;
        if (!hasCapturedPose) CaptureRestingPose();

        // Determine world point under cursor
        Ray ray = aimCamera.ScreenPointToRay(mouseScreenPos);
        Vector3 targetPoint = ray.GetPoint(10f);
        if (Physics.Raycast(ray, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore))
        {
            float dist = Mathf.Max(1.0f, hit.distance);
            targetPoint = ray.GetPoint(dist);
        }

        // Smoothly point rifle barrel (+Z) toward target point
        Vector3 toTarget = targetPoint - transform.position;
        if (toTarget.sqrMagnitude > 0.001f)
        {
            Quaternion desiredWorldRot = Quaternion.LookRotation(toTarget.normalized, aimCamera.transform.up);
            Quaternion desiredLocalRot = transform.parent != null
                ? Quaternion.Inverse(transform.parent.rotation) * desiredWorldRot
                : desiredWorldRot;

            desiredLocalRot = desiredLocalRot * Quaternion.Euler(recoilPitchOffset, 0f, 0f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, desiredLocalRot, Mathf.Clamp01(aimSmoothSpeed * Time.deltaTime));
        }

        // Subtle breathing sway + recoil kick recovery
        float swayX = Mathf.Cos(Time.time * swaySpeed) * swayAmount;
        float swayY = Mathf.Sin(Time.time * swaySpeed * 2f) * swayAmount * 0.6f;

        recoilPosOffset = Vector3.Lerp(recoilPosOffset, Vector3.zero, Mathf.Clamp01(recoilRecoverSpeed * Time.deltaTime));
        recoilPitchOffset = Mathf.Lerp(recoilPitchOffset, 0f, Mathf.Clamp01(recoilRecoverSpeed * Time.deltaTime));

        transform.localPosition = baseLocalPosition + new Vector3(swayX, swayY, 0f) + recoilPosOffset;

        // Brief camera micro-shake
        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            float fade = Mathf.Clamp01(shakeTimer / Mathf.Max(0.01f, cameraShakeDuration));
            Vector2 rnd = Random.insideUnitCircle * (cameraShakeIntensity * fade);
            aimCamera.transform.localPosition = baseCameraLocalPosition + new Vector3(rnd.x, rnd.y, 0f);
            if (shakeTimer <= 0f)
            {
                aimCamera.transform.localPosition = baseCameraLocalPosition;
            }
        }
    }

    public void TriggerFire(Vector3 impactPoint, bool hitTarget, bool hitPenalty)
    {
        nextFireTime = Time.time + fireCooldown;

        // Recoil kick back and pitch upward (-X tilts +Z barrel upward)
        recoilPosOffset += new Vector3(0f, 0.008f, -recoilKickBack);
        recoilPitchOffset -= recoilTiltUp;
        shakeTimer = cameraShakeDuration;

        // Optional audio feedback
        PlayOptionalClip(shootClip);
        if (cockClip != null)
        {
            StartCoroutine(PlayDelayedClip(cockClip, 0.18f));
        }

        if (hitTarget)
        {
            if (hitPenalty) PlayOptionalClip(penaltyClip);
            else PlayOptionalClip(hitMetalClip);
        }
        else
        {
            PlayOptionalClip(hitWoodClip);
        }

        // Pellet tracer & muzzle flash/puff
        if (muzzlePoint != null)
        {
            StartCoroutine(SpawnTracerRoutine(muzzlePoint.position, impactPoint));
            StartCoroutine(SpawnMuzzlePuffRoutine(muzzlePoint.position));
        }
    }

    public void TriggerEmptyClick()
    {
        PlayOptionalClip(emptyClickClip);
        recoilPosOffset += new Vector3(0f, 0f, -0.008f);
    }

    public void RestoreCameraPose()
    {
        if (aimCamera != null && hasCapturedPose)
        {
            aimCamera.transform.localPosition = baseCameraLocalPosition;
            aimCamera.transform.localRotation = baseCameraLocalRotation;
        }
        shakeTimer = 0f;
    }

    void PlayOptionalClip(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, soundVolume);
        }
    }

    IEnumerator PlayDelayedClip(AudioClip clip, float delay)
    {
        yield return new WaitForSeconds(delay);
        PlayOptionalClip(clip);
    }

    IEnumerator SpawnTracerRoutine(Vector3 startPos, Vector3 endPos)
    {
        GameObject tracerObj = new GameObject("PelletTracer");
        LineRenderer lr = tracerObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, startPos);
        lr.SetPosition(1, endPos);
        lr.startWidth = 0.008f;
        lr.endWidth = 0.003f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        Material mat = GetTracerMaterial();
        if (mat != null)
        {
            lr.sharedMaterial = mat;
        }
        lr.startColor = new Color(1f, 0.94f, 0.65f, 0.95f);
        lr.endColor = new Color(1f, 0.72f, 0.25f, 0.55f);

        yield return new WaitForSeconds(Mathf.Max(0.02f, tracerDuration));
        if (tracerObj != null) Destroy(tracerObj);
    }

    IEnumerator SpawnMuzzlePuffRoutine(Vector3 pos)
    {
        GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        puff.name = "MuzzlePuff";
        puff.transform.position = pos;
        puff.transform.localScale = Vector3.one * 0.045f;
        Collider c = puff.GetComponent<Collider>();
        if (c != null) Destroy(c);

        Renderer r = puff.GetComponent<Renderer>();
        if (r != null)
        {
            Material mat = GetTracerMaterial();
            if (mat != null) r.sharedMaterial = mat;
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            mpb.SetColor(BaseColorPropertyId, new Color(1f, 0.90f, 0.65f, 0.9f));
            r.SetPropertyBlock(mpb);
        }

        const float dur = 0.08f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            if (puff == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            puff.transform.localScale = Vector3.one * Mathf.Lerp(0.045f, 0.095f, t);
            yield return null;
        }

        if (puff != null) Destroy(puff);
    }

    Material GetTracerMaterial()
    {
        if (tracerMaterial != null) return tracerMaterial;
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh != null)
        {
            tracerMaterial = new Material(sh);
            tracerMaterial.hideFlags = HideFlags.HideAndDontSave;
            if (tracerMaterial.HasProperty(BaseColorPropertyId))
            {
                tracerMaterial.SetColor(BaseColorPropertyId, new Color(1f, 0.92f, 0.62f, 1f));
            }
        }
        return tracerMaterial;
    }

    void OnDestroy()
    {
        if (tracerMaterial != null)
        {
            Destroy(tracerMaterial);
            tracerMaterial = null;
        }
    }
}
