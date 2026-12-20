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

        if (NPCDialogue.isDialogueActive || PauseMenuManager.isPaused || PlayerToolController.isInventoryOpen || isSleeping || isCinematic || isFading || isEnding)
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

        // Tarım aksiyonu veya hasat çekme animasyonu sürerken karakter hareket kilidi
        if (PlayerToolController.Instance != null && PlayerToolController.Instance.IsMovementLocked)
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

        if (movement.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(movement);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 0.15f);

            SetWalkingAnimatorState(true, speed);
        }
        else
        {
            SetWalkingAnimatorState(false, 0f);
        }

        transform.Translate(movement * speed * Time.deltaTime, Space.World);
    }
}
