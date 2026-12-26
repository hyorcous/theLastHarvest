using System;
using UnityEngine;

public class TossRing : MonoBehaviour
{
    public enum RingState
    {
        Idle,
        Flying,
        SlidingOnPeg,
        Bouncing,
        Settled
    }

    [Header("Physics Tuning")]
    public Transform visualRoot;
    public float gravity = 9.2f;
    public float spinSpeed = 380f;
    public float bounciness = 0.36f;
    public float slideDuration = 0.22f;

    [Header("Table Bounds (Booth Local Space)")]
    public float tableCenterZ = 0.90f;
    public float tableTopCenterY = 0.99f;
    public float tableSlopePerZ = 0.070f;
    public float minRimX = -1.04f;
    public float maxRimX = 1.04f;
    public float minRimZ = -0.02f;
    public float maxRimZ = 1.80f;

    public RingState State { get; private set; } = RingState.Idle;

    private Vector3 velocity;
    private Transform boothSpace;
    private RingTargetPeg[] pegs;
    private Action<TossRing, RingTargetPeg> onScored;
    private Action<TossRing> onWoodBounce;
    private Action<TossRing> onSettled;

    private bool hasBouncedOnce;
    private int bounceCount;
    private float spinAngle;

    private Vector3 slideStartPos;
    private Vector3 slideEndPos;
    private Quaternion slideStartRot;
    private float slideElapsed;
    private float flightElapsed;

    void Awake()
    {
        if (visualRoot == null)
        {
            Transform found = transform.Find("Visual");
            visualRoot = found != null ? found : transform;
        }
    }

    public void SetMaterial(Material mat)
    {
        if (mat == null) return;
        Transform root = visualRoot != null ? visualRoot : transform;
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] != null) rends[i].sharedMaterial = mat;
        }
    }

    public void Launch(
        Vector3 startPos,
        Vector3 initialVelocity,
        Transform boothTransform,
        RingTargetPeg[] targetPegs,
        Action<TossRing, RingTargetPeg> scoredCallback,
        Action<TossRing> bounceCallback,
        Action<TossRing> settledCallback)
    {
        transform.position = startPos;
        velocity = initialVelocity;
        boothSpace = boothTransform;
        pegs = targetPegs;
        onScored = scoredCallback;
        onWoodBounce = bounceCallback;
        onSettled = settledCallback;

        hasBouncedOnce = false;
        bounceCount = 0;
        spinAngle = 0f;
        flightElapsed = 0f;
        State = RingState.Flying;
    }

    void Update()
    {
        if (State == RingState.Idle || State == RingState.Settled) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (State == RingState.SlidingOnPeg)
        {
            slideElapsed += dt;
            float t = Mathf.Clamp01(slideElapsed / Mathf.Max(0.05f, slideDuration));
            float eased = 1f - (1f - t) * (1f - t);

            transform.position = Vector3.Lerp(slideStartPos, slideEndPos, eased);
            if (visualRoot != null)
            {
                visualRoot.rotation = Quaternion.Slerp(slideStartRot, Quaternion.Euler(0f, spinAngle, 0f), eased);
            }

            if (t >= 1f)
            {
                State = RingState.Settled;
                onSettled?.Invoke(this);
            }
            return;
        }

        // Flying or Bouncing
        flightElapsed += dt;
        Vector3 prevPos = transform.position;
        velocity.y -= gravity * dt;
        Vector3 nextPos = prevPos + velocity * dt;

        // Smart anti-jam neck catch when descending during flight
        if (State == RingState.Flying && velocity.y <= 0.45f && pegs != null)
        {
            RingTargetPeg caughtPeg = TryFindCaughtPeg(prevPos, nextPos);
            if (caughtPeg != null)
            {
                BeginPegCatch(caughtPeg);
                return;
            }
        }

        // Table surface and rim containment in boothSpace local coordinates
        if (boothSpace != null)
        {
            Vector3 lp = boothSpace.InverseTransformPoint(nextPos);
            Vector3 lv = boothSpace.InverseTransformDirection(velocity);

            // Side and back/front rim containment
            if (lp.x < minRimX && lv.x < 0f)
            {
                lp.x = minRimX;
                lv.x = -lv.x * 0.45f;
                lv.z *= 0.72f;
            }
            else if (lp.x > maxRimX && lv.x > 0f)
            {
                lp.x = maxRimX;
                lv.x = -lv.x * 0.45f;
                lv.z *= 0.72f;
            }

            if (lp.z > maxRimZ && lv.z > 0f)
            {
                lp.z = maxRimZ;
                lv.z = -lv.z * 0.42f;
                lv.x *= 0.75f;
            }
            else if (lp.z < minRimZ && lv.z < 0f && State == RingState.Bouncing)
            {
                lp.z = minRimZ;
                lv.z = -lv.z * 0.35f;
            }

            float tableSurfaceY = tableTopCenterY + (lp.z - tableCenterZ) * tableSlopePerZ;
            const float ringHalfHeight = 0.016f;

            if (lp.y <= tableSurfaceY + ringHalfHeight && lv.y < 0f)
            {
                lp.y = tableSurfaceY + ringHalfHeight;

                if (!hasBouncedOnce)
                {
                    hasBouncedOnce = true;
                    onWoodBounce?.Invoke(this);
                }

                bounceCount++;
                State = RingState.Bouncing;

                lv.y = -lv.y * bounciness;
                lv.x *= 0.56f;
                lv.z *= 0.52f;

                float horizSpeed = new Vector2(lv.x, lv.z).magnitude;
                if (bounceCount >= 2 || (Mathf.Abs(lv.y) < 0.32f && horizSpeed < 0.25f))
                {
                    lp.y = tableSurfaceY + ringHalfHeight;
                    transform.position = boothSpace.TransformPoint(lp);
                    if (visualRoot != null)
                    {
                        visualRoot.rotation = boothSpace.rotation * Quaternion.Euler(-4f, spinAngle, 0f);
                    }
                    State = RingState.Settled;
                    onSettled?.Invoke(this);
                    return;
                }
            }

            nextPos = boothSpace.TransformPoint(lp);
            velocity = boothSpace.TransformDirection(lv);
        }

        transform.position = nextPos;

        // Spin visually in flight / settle pitch on bounce
        float spinMul = State == RingState.Flying ? 1f : 0.35f;
        spinAngle += spinSpeed * spinMul * dt;
        if (visualRoot != null)
        {
            float tilt = State == RingState.Flying ? Mathf.Clamp(-velocity.y * 4.5f, -18f, 18f) : -4f;
            visualRoot.localRotation = Quaternion.Euler(tilt, spinAngle, 0f);
        }

        // Safety timeout so a ring can never leave a round hanging forever
        if (flightElapsed > 4.5f)
        {
            State = RingState.Settled;
            onSettled?.Invoke(this);
        }
    }

    RingTargetPeg TryFindCaughtPeg(Vector3 prevPos, Vector3 nextPos)
    {
        RingTargetPeg bestPeg = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < pegs.Length; i++)
        {
            RingTargetPeg peg = pegs[i];
            if (peg == null) continue;

            Vector3 neck = peg.NeckWorldPosition;
            // Check swept vertical band around the bottle neck
            float minY = Mathf.Min(prevPos.y, nextPos.y) - 0.05f;
            float maxY = Mathf.Max(prevPos.y, nextPos.y) + 0.05f;
            if (neck.y < minY - 0.09f || neck.y > maxY + 0.09f) continue;

            // Interpolate XZ position at neck height (clamped 0..1)
            float t = 0.5f;
            float dy = nextPos.y - prevPos.y;
            if (Mathf.Abs(dy) > 0.0001f)
            {
                t = Mathf.Clamp01((neck.y - prevPos.y) / dy);
            }
            Vector3 sample = Vector3.Lerp(prevPos, nextPos, t);
            float xzDist = Vector2.Distance(new Vector2(sample.x, sample.z), new Vector2(neck.x, neck.z));

            if (xzDist <= peg.catchRadius && xzDist < bestDist)
            {
                bestDist = xzDist;
                bestPeg = peg;
            }
        }

        return bestPeg;
    }

    void BeginPegCatch(RingTargetPeg peg)
    {
        State = RingState.SlidingOnPeg;
        slideElapsed = 0f;
        slideStartPos = peg.NeckWorldPosition + Vector3.up * 0.02f;
        slideEndPos = peg.ClaimCatchAndGetRestWorldPosition();
        slideStartRot = visualRoot != null ? visualRoot.rotation : Quaternion.identity;
        transform.position = slideStartPos;
        onScored?.Invoke(this, peg);
    }
}
