using UnityEngine;

public class FarmAnimalCareBehavior : MonoBehaviour
{
    public enum CareState
    {
        HomeIdle,
        WalkingToTrough,
        EatingOrDrinking,
        PostFeedCycle,
        ReturningHome
    }

    [Header("Hayvan Ayarları")]
    public string animalId = "cow";
    public float walkSpeed = 1.35f;
    public float turnSpeed = 4.5f;
    public float headHeightOffset = 1.55f;
    public float initialEatDuration = 9f;
    [Tooltip("Ayak tabanını zemine tam oturtmak için küçük dikey düzeltme (negatif = hafifçe zemine basar).")]
    public float footGroundOffset = -0.02f;

    public CareState CurrentState => currentState;

    private Animator animator;
    private FarmAnimalAudio farmAudio;
    private InspectableObject inspectable;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private float groundBaselineY;

    private Transform targetStandPoint;
    private Transform targetLookTarget;
    private bool targetIsWater;

    private CareState currentState = CareState.HomeIdle;
    private float stateTimer;
    private bool cycleGrazing;
    private string currentAnimState = "";
    private bool pausedByDialogue;

    void Awake()
    {
        groundBaselineY = SampleGroundY(transform.position, initializing: true);
        Vector3 grounded = transform.position;
        grounded.y = groundBaselineY + footGroundOffset;
        transform.position = grounded;

        homePosition = grounded;
        homeRotation = transform.rotation;
        animator = GetComponentInChildren<Animator>();
        farmAudio = GetComponent<FarmAnimalAudio>();
        inspectable = GetComponent<InspectableObject>();
    }

    void EnsureInspectable()
    {
        if (inspectable == null)
            inspectable = GetComponent<InspectableObject>();
    }

    bool IsPausedByWorldOrDialogue()
    {
        EnsureInspectable();
        if (inspectable != null && inspectable.IsInspecting) return true;
        if (NPCDialogue.isDialogueActive || CozyDialogueUI.IsOpen) return true;
        if (PauseMenuManager.isPaused) return true;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return true;
        if (FlowerBloomCinematic.isCinematicActive) return true;
        if (EndingManager.isEndingActive) return true;
        if (SceneFader.IsFading) return true;
        return false;
    }

    public void GoToTrough(Transform standPoint, Transform lookTarget, bool isWater)
    {
        if (standPoint == null) return;
        targetStandPoint = standPoint;
        targetLookTarget = lookTarget;
        targetIsWater = isWater;
        currentState = CareState.WalkingToTrough;
        stateTimer = 0f;
        PlayAnim("Walking", 0.2f);
    }

    public void ReturnHome()
    {
        targetStandPoint = null;
        targetLookTarget = null;
        Vector3 diff = homePosition - transform.position;
        diff.y = 0f;
        if (diff.magnitude < 0.2f)
        {
            transform.position = homePosition;
            transform.rotation = homeRotation;
            currentState = CareState.HomeIdle;
            PlayAnim("Idle", 0.25f);
            return;
        }

        currentState = CareState.ReturningHome;
        PlayAnim("Walking", 0.2f);
    }

    void Update()
    {
        if (IsPausedByWorldOrDialogue())
        {
            if (!pausedByDialogue)
            {
                pausedByDialogue = true;
                if (currentState == CareState.WalkingToTrough || currentState == CareState.ReturningHome)
                {
                    PlayAnim("Idle", 0.2f);
                }
            }
            return;
        }

        if (pausedByDialogue)
        {
            pausedByDialogue = false;
            if (currentState == CareState.WalkingToTrough || currentState == CareState.ReturningHome)
            {
                PlayAnim("Walking", 0.2f);
            }
        }

        switch (currentState)
        {
            case CareState.WalkingToTrough:
                UpdateWalkingToTrough();
                break;

            case CareState.EatingOrDrinking:
                UpdateEatingOrDrinking();
                break;

            case CareState.PostFeedCycle:
                UpdatePostFeedCycle();
                break;

            case CareState.ReturningHome:
                UpdateReturningHome();
                break;

            case CareState.HomeIdle:
            default:
                break;
        }
    }

    void UpdateWalkingToTrough()
    {
        if (targetStandPoint == null)
        {
            currentState = CareState.HomeIdle;
            PlayAnim("Idle", 0.2f);
            return;
        }

        if (MoveTowardXZ(targetStandPoint.position))
        {
            currentState = CareState.EatingOrDrinking;
            stateTimer = Mathf.Max(6f, initialEatDuration);
            PlayAnim("Grazing", 0.25f);

            if (farmAudio != null) farmAudio.PlayVocalNow();
            if (AnimalCareManager.Instance != null)
            {
                AnimalCareManager.Instance.SpawnHeartsAt(transform.position + Vector3.up * headHeightOffset);
            }
        }
        else
        {
            PlayAnim("Walking", 0.2f);
        }
    }

    void UpdateEatingOrDrinking()
    {
        if (targetLookTarget != null)
            RotateToward(targetLookTarget.position);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            currentState = CareState.PostFeedCycle;
            cycleGrazing = false;
            stateTimer = Random.Range(3.5f, 5.5f);
            PlayAnim("Idle", 0.3f);
        }
    }

    void UpdatePostFeedCycle()
    {
        if (targetLookTarget != null)
            RotateToward(targetLookTarget.position);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            cycleGrazing = !cycleGrazing;
            if (cycleGrazing)
            {
                stateTimer = Random.Range(5f, 7.5f);
                PlayAnim("Grazing", 0.3f);
            }
            else
            {
                stateTimer = Random.Range(3.5f, 5.5f);
                PlayAnim("Idle", 0.3f);
            }
        }
    }

    void UpdateReturningHome()
    {
        if (MoveTowardXZ(homePosition))
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, homeRotation, Mathf.Clamp01(Time.deltaTime * turnSpeed));
            if (Quaternion.Angle(transform.rotation, homeRotation) < 2f)
            {
                transform.rotation = homeRotation;
                currentState = CareState.HomeIdle;
                PlayAnim("Idle", 0.25f);
            }
        }
    }

    bool MoveTowardXZ(Vector3 targetPos)
    {
        Vector3 to = targetPos - transform.position;
        to.y = 0f;
        float dist = to.magnitude;

        if (dist <= 0.15f)
        {
            Vector3 finalPos = new Vector3(targetPos.x, SampleGroundY(targetPos), targetPos.z);
            transform.position = finalPos;
            return true;
        }

        Vector3 dir = to / dist;
        Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * turnSpeed));

        float step = Mathf.Min(dist, Mathf.Max(0.2f, walkSpeed) * Time.deltaTime);
        Vector3 nextPos = transform.position + dir * step;
        nextPos.y = SampleGroundY(nextPos);
        transform.position = nextPos;
        return false;
    }

    void RotateToward(Vector3 worldPos)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * turnSpeed));
    }

    float SampleGroundY(Vector3 pos, bool initializing = false)
    {
        float refY = initializing ? pos.y : groundBaselineY;
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(pos.x, refY + 3f, pos.z), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);

        bool foundNamedGround = false;
        float bestNamedDist = float.MaxValue;
        float bestNamedY = refY;

        bool foundFallback = false;
        float bestFallbackDist = float.MaxValue;
        float bestFallbackY = refY;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            Transform ht = hit.transform;
            if (ht == transform || ht.IsChildOf(transform)) continue;
            if (hit.normal.y <= 0.85f) continue;

            string n = ht.name;
            if (n.Contains("Trough") || n.Contains("Feeder") || n.Contains("Cow") || n.Contains("Lamb") ||
                n.Contains("Border") || n.Contains("Fence") || n.Contains("Barn") || n.Contains("Hay") ||
                n.Contains("Bale") || n.Contains("Player") || n.Contains("Farmer") || n.Contains("Cat"))
                continue;

            float y = hit.point.y;
            float diff = Mathf.Abs(y - refY);

            if (n.Contains("Ground") || n.Contains("Terrain"))
            {
                if (diff < bestNamedDist)
                {
                    bestNamedDist = diff;
                    bestNamedY = y;
                    foundNamedGround = true;
                }
            }
            else if (diff <= 0.25f && diff < bestFallbackDist)
            {
                bestFallbackDist = diff;
                bestFallbackY = y;
                foundFallback = true;
            }
        }

        if (initializing)
        {
            if (foundNamedGround) return bestNamedY;
            if (foundFallback) return bestFallbackY;
            return refY;
        }

        if (foundNamedGround) return bestNamedY + footGroundOffset;
        if (foundFallback) return bestFallbackY + footGroundOffset;
        return groundBaselineY + footGroundOffset;
    }

    void PlayAnim(string stateName, float fadeDuration)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (currentAnimState == stateName) return;
        currentAnimState = stateName;
        animator.CrossFadeInFixedTime(stateName, fadeDuration, 0);
    }
}
