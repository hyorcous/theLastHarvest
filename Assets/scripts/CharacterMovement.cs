using UnityEngine;

public class CharacterMovement : MonoBehaviour
{
    public float speed = 5f;
    private Animator animator;
    private bool hasLowerIsWalkingParam = false;
    private bool hasUpperIsWalkingParam = false;
    private bool hasSpeedParam = false;
    private int lowerIsWalkingHash;
    private int upperIsWalkingHash;
    private int speedHash;
    private Transform camTransform;
    private CharacterController characterController;
    private float lastBlockWarnTime = -10f;

    void Awake()
    {
        if (GetComponent<FootstepDetector>() == null)
        {
            gameObject.AddComponent<FootstepDetector>();
        }
    }

    void Start()
    {
        ResolveActiveAnimator();
        characterController = GetComponent<CharacterController>();
        RefreshCameraReference();
    }

    void ResolveActiveAnimator()
    {
        hasLowerIsWalkingParam = false;
        hasUpperIsWalkingParam = false;
        hasSpeedParam = false;

        animator = GetComponent<Animator>();
        if (animator == null || !animator.enabled || animator.runtimeAnimatorController == null)
        {
            Animator[] childAnims = GetComponentsInChildren<Animator>(false);
            animator = null;
            for (int i = 0; i < childAnims.Length; i++)
            {
                if (childAnims[i] != null && childAnims[i].enabled && childAnims[i].runtimeAnimatorController != null)
                {
                    animator = childAnims[i];
                    break;
                }
            }
        }

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        if (parameters == null) return;

        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (p.type == AnimatorControllerParameterType.Bool)
            {
                if (p.name == "isWalking")
                {
                    hasLowerIsWalkingParam = true;
                    lowerIsWalkingHash = Animator.StringToHash("isWalking");
                }
                else if (p.name == "IsWalking")
                {
                    hasUpperIsWalkingParam = true;
                    upperIsWalkingHash = Animator.StringToHash("IsWalking");
                }
            }
            else if (p.type == AnimatorControllerParameterType.Float && p.name == "Speed")
            {
                hasSpeedParam = true;
                speedHash = Animator.StringToHash("Speed");
            }
        }
    }

    void SetWalkingAnimatorState(bool walking, float moveSpeed = 0f)
    {
        if (animator == null || !animator.enabled || animator.runtimeAnimatorController == null)
            return;

        if (hasLowerIsWalkingParam)
            animator.SetBool(lowerIsWalkingHash, walking);

        if (hasUpperIsWalkingParam)
            animator.SetBool(upperIsWalkingHash, walking);

        if (hasSpeedParam)
            animator.SetFloat(speedHash, walking ? moveSpeed : 0f);
    }

    void RefreshCameraReference()
    {
        if (Camera.main != null)
        {
            camTransform = Camera.main.transform;
        }
        else if (camTransform == null || !camTransform.gameObject.activeInHierarchy)
        {
            Camera fallbackCam = FindAnyObjectByType<Camera>();
            if (fallbackCam != null) camTransform = fallbackCam.transform;
        }
    }

    void LogMovementBlockWarning(string reason)
    {
        if (Time.unscaledTime - lastBlockWarnTime >= 1f)
        {
            lastBlockWarnTime = Time.unscaledTime;
            Debug.LogWarning($"[CharacterMovement] Hareket engellendi ({gameObject.scene.name}): {reason}");
        }
    }

    void Update()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");
        bool hasMoveInput = Mathf.Abs(x) > 0.01f || Mathf.Abs(z) > 0.01f;

        bool isSleeping = SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping;
        bool isCinematic = FlowerBloomCinematic.isCinematicActive;
        bool isFading = SceneFader.IsFading;
        bool isEnding = EndingManager.isEndingActive;
        bool isCareAction = AnimalCareManager.IsCareActionActive;

        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen || NoticeBoardUI.IsOpen || isSleeping || isCinematic || isFading || isEnding || isCareAction)
        {
            SetWalkingAnimatorState(false, 0f);

            if (hasMoveInput)
            {
                string reasons = "";
                if (NPCDialogue.isDialogueActive) reasons += "NPCDialogue.isDialogueActive=true ";
                if (PauseMenuManager.isPaused) reasons += "PauseMenuManager.isPaused=true ";
                if (PlayerToolController.isInventoryOpen) reasons += "PlayerToolController.isInventoryOpen=true ";
                if (isSleeping) reasons += "SleepDreamManager.IsSleeping=true ";
                if (isCinematic) reasons += "FlowerBloomCinematic.isCinematicActive=true ";
                if (isFading) reasons += "SceneFader.IsFading=true ";
                if (isEnding) reasons += "EndingManager.isEndingActive=true ";
                if (isCareAction) reasons += "AnimalCareManager.IsCareActionActive=true ";
                LogMovementBlockWarning(reasons.Trim());
            }
            return;
        }

        if (Time.timeScale <= 0f)
        {
            SetWalkingAnimatorState(false, 0f);
            if (hasMoveInput)
                LogMovementBlockWarning($"Time.timeScale={Time.timeScale}");
            return;
        }

        // Hasat çekerken karakter yerinde durur; çapalama, ekme, sulama ve biçmede yavaşça yürüyebilir
        PlayerToolController tools = PlayerToolController.Instance;
        if (tools != null && tools.IsMovementLocked && !tools.CanWalkDuringAction)
        {
            SetWalkingAnimatorState(false, 0f);
            return;
        }

        if (characterController != null && !characterController.enabled)
        {
            SetWalkingAnimatorState(false, 0f);
            if (hasMoveInput)
                LogMovementBlockWarning("CharacterController devre dışı (enabled=false)");
            return;
        }

        if (camTransform == null || !camTransform.gameObject.activeInHierarchy)
        {
            RefreshCameraReference();
            if (camTransform == null && hasMoveInput)
            {
                LogMovementBlockWarning("camTransform == null (Camera.main bulunamadı, dünya eksenine düşülüyor)");
            }
        }

        // Kameranın baktığı yöne göre hareket vektörü hesapla
        Vector3 forward = camTransform != null ? camTransform.forward : Vector3.forward;
        Vector3 right = camTransform != null ? camTransform.right : Vector3.right;

        forward.y = 0f;
        right.y = 0f;

        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        else forward.Normalize();

        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
        else right.Normalize();

        Vector3 movement = (forward * z + right * x).normalized;

        float currentSpeed = speed;
        if (movement.magnitude > 0.1f)
        {
            if (tools != null && tools.CanWalkDuringAction)
            {
                currentSpeed *= tools.ActionMoveMultiplier;
                tools.WalkDuringAction();
            }

            Quaternion targetRotation = Quaternion.LookRotation(movement);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 0.15f);

            SetWalkingAnimatorState(true, currentSpeed);
        }
        else
        {
            SetWalkingAnimatorState(false, 0f);
        }

        MoveWithCollision(movement * currentSpeed * Time.deltaTime);
    }

    // ---- Çarpışmalı hareket ----
    // Karakter Rigidbody/CharacterController kullanmadığı için Translate duvarların içinden geçiriyordu.
    // Burada oyuncunun kapsülü hareket yönünde taranır; engelde durur ve yüzey boyunca kayar.
    // Zemin, yokuşlar ve stepHeight altındaki basamaklar engel sayılmaz; ayak hizasının üstünde
    // kalan yuvarlak/eğik yüzeyler (ör. kuyu, yemlik kenarı) engeldir.
    [Header("Çarpışma")]
    public float stepHeight = 0.15f;
    public float collisionSkin = 0.03f;

    private CapsuleCollider bodyCapsule;
    private bool bodyCapsuleSearched;

    void MoveWithCollision(Vector3 delta)
    {
        delta.y = 0f;
        if (delta.sqrMagnitude < 1e-10f) return;

        if (!bodyCapsuleSearched)
        {
            bodyCapsuleSearched = true;
            bodyCapsule = GetComponent<CapsuleCollider>();
            if (bodyCapsule == null) bodyCapsule = GetComponentInChildren<CapsuleCollider>();
        }

        // Dünya ölçeğinde kapsül ölçüleri
        float radius = 0.3f, height = 1.7f;
        Vector3 center = transform.position + Vector3.up * 0.85f;
        if (bodyCapsule != null && bodyCapsule.enabled)
        {
            Vector3 ls = bodyCapsule.transform.lossyScale;
            radius = bodyCapsule.radius * Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z));
            height = Mathf.Max(bodyCapsule.height * Mathf.Abs(ls.y), radius * 2f);
            center = bodyCapsule.transform.TransformPoint(bodyCapsule.center);
        }

        float footY = center.y - height * 0.5f;
        walkableMaxY = footY + stepHeight + 0.05f;
        float topY = center.y + height * 0.5f;
        float castRadius = radius * 0.9f;
        float bottomSphereY = Mathf.Min(footY + stepHeight + castRadius, topY - castRadius);
        float topSphereY = Mathf.Max(topY - castRadius, bottomSphereY);

        Vector3 pos = transform.position;
        for (int iteration = 0; iteration < 3 && delta.sqrMagnitude > 1e-10f; iteration++)
        {
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;
            Vector3 offset = pos - transform.position;
            Vector3 p1 = new Vector3(center.x, bottomSphereY, center.z) + offset;
            Vector3 p2 = new Vector3(center.x, topSphereY, center.z) + offset;

            if (!TryFindBlockingHit(p1, p2, castRadius, dir, dist + collisionSkin, out RaycastHit hit))
            {
                pos += delta;
                break;
            }

            float allowed = Mathf.Max(0f, hit.distance - collisionSkin);
            pos += dir * allowed;

            // Kalan hareketi engel yüzeyi boyunca kaydır
            Vector3 remaining = delta - dir * allowed;
            Vector3 normal = hit.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-6f) break;
            normal.Normalize();
            delta = remaining - Vector3.Dot(remaining, normal) * normal;
        }

        ResolveHorizontalOverlaps(ref pos, center - transform.position, bottomSphereY, topSphereY, radius);
        transform.position = pos;
    }

    readonly RaycastHit[] castHits = new RaycastHit[16];
    readonly Collider[] overlapCols = new Collider[16];
    private float walkableMaxY;

    void ResolveHorizontalOverlaps(ref Vector3 pos, Vector3 centerOffset, float bottomSphereY, float topSphereY, float radius)
    {
        if (bodyCapsule == null || !bodyCapsule.enabled) return;

        Vector3 p1 = new Vector3(pos.x + centerOffset.x, bottomSphereY, pos.z + centerOffset.z);
        Vector3 p2 = new Vector3(pos.x + centerOffset.x, topSphereY, pos.z + centerOffset.z);
        int count = Physics.OverlapCapsuleNonAlloc(p1, p2, radius, overlapCols, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count <= 0) return;

        Vector3 totalPush = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            Collider col = overlapCols[i];
            if (col == null || col == bodyCapsule || col.transform.IsChildOf(transform)) continue;

            string n = col.name;
            if (n == "Ground" || n == "Cube" || n == "bridge" || n == "Cube (6)" || n == "Cylinder (3)")
                continue;

            if (Physics.ComputePenetration(
                bodyCapsule, pos + (bodyCapsule.transform.position - transform.position), bodyCapsule.transform.rotation,
                col, col.transform.position, col.transform.rotation,
                out Vector3 dir, out float dist))
            {
                if (dir.y > 0.5f || dist <= 0.001f) continue;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) continue;
                totalPush += dir.normalized * dist;
            }
        }

        if (totalPush.sqrMagnitude > 1e-6f)
        {
            totalPush = Vector3.ClampMagnitude(totalPush, 0.25f);
            pos += totalPush;
        }
    }

    bool TryFindBlockingHit(Vector3 p1, Vector3 p2, float radius, Vector3 dir, float distance, out RaycastHit best)
    {
        best = default;
        int count = Physics.CapsuleCastNonAlloc(p1, p2, radius, dir, castHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = castHits[i];
            if (h.collider == null) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;   // kendi collider'ları
            if (h.distance <= 0f) continue;                              // zaten iç içe: çıkabilsin
            if (h.normal.y > 0.5f && h.point.y <= walkableMaxY) continue; // zemin / yürünebilir eğim
            if (h.distance < bestDist) { bestDist = h.distance; best = h; }
        }
        return bestDist < float.MaxValue;
    }
}
