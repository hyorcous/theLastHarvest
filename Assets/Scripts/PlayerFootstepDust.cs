using UnityEngine;

public class PlayerFootstepDust : MonoBehaviour
{
    public ParticleSystem dustSystem;
    public float minMoveSpeed = 0.35f;
    public float stepInterval = 0.28f;
    [Range(1, 5)] public int burstCount = 2;

    private CharacterController charCtrl;
    private Vector3 lastPos;
    private float stepTimer = 0f;
    private bool hasLastPos = false;

    void Awake()
    {
        charCtrl = GetComponent<CharacterController>();
        if (dustSystem == null)
        {
            Transform child = transform.Find("FootstepDust");
            if (child != null) dustSystem = child.GetComponent<ParticleSystem>();
        }
    }

    void OnEnable()
    {
        lastPos = transform.position;
        hasLastPos = true;
        stepTimer = 0f;
    }

    bool IsBlocked()
    {
        if (Time.timeScale <= 0.0001f) return true;
        if (PauseMenuManager.isPaused) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (PlayerToolController.isInventoryOpen) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        return false;
    }

    bool IsGrounded()
    {
        if (charCtrl != null && charCtrl.enabled)
            return charCtrl.isGrounded;

        return Physics.Raycast(transform.position + Vector3.up * 0.20f, Vector3.down, 0.45f, ~0, QueryTriggerInteraction.Ignore);
    }

    void LateUpdate()
    {
        if (dustSystem == null) return;

        Vector3 cur = transform.position;
        if (!hasLastPos)
        {
            lastPos = cur;
            hasLastPos = true;
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.0001f || IsBlocked())
        {
            lastPos = cur;
            stepTimer = 0f;
            return;
        }

        Vector3 horiz = new Vector3(cur.x - lastPos.x, 0f, cur.z - lastPos.z);
        float speed = horiz.magnitude / dt;
        lastPos = cur;

        if (speed > minMoveSpeed && speed < 15f && IsGrounded())
        {
            stepTimer -= dt;
            if (stepTimer <= 0f)
            {
                dustSystem.Emit(burstCount);
                stepTimer = stepInterval;
            }
        }
        else
        {
            stepTimer = 0.06f;
        }
    }
}
