using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Çit tamiri: Ölüm çitin başına geçip diz çöker ve çekiç sallar.
// Animasyon, oyuncunun Animator Controller'ına dokunmadan üstüne bindirilir.
// Klipler ve çekiç modeli Resources/Player/RepairHammer prefab'ında.
public class RepairHammer : MonoBehaviour
{
    public AnimationClip kneelClip;
    public AnimationClip hammerClip;
    public Transform hammer;

    [Tooltip("Çekiçleme klibinde çekicin yere indiği an (0-1)")]
    [Range(0f, 1f)] public float hitPhase = 0.52f;

    private const float KneelSpeed = 1.7f;
    private const float HammerSpeed = 1.3f;
    private const float BlendIn = 0.2f;
    private const float BlendOut = 0.28f;
    private const float StandDistance = 0.8f; // çite bu kadar yaklaşıp çöker

    private static RepairHammer current;

    private Transform player;
    private CharacterController body;
    private Vector3 target;
    private PlayableGraph graph;
    private AnimationPlayableOutput output;
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable kneel;
    private AnimationClipPlayable strike;
    private ParticleSystem chips;
    private Action onHit;
    private float elapsed;
    private float weight;
    private int hits;
    private bool ending;
    private bool hitPending;

    // Tamir sürüyor mu? (yürüme ve alet görselleri buna bakar)
    public static bool IsActive => current != null && !current.ending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => current = null;

    public static void Begin(Transform player, Vector3 target, Action onHit)
    {
        if (IsActive || player == null) return;
        if (current != null) Destroy(current.gameObject);

        RepairHammer prefab = Resources.Load<RepairHammer>("Player/RepairHammer");
        Animator animator = FindAnimator(player);
        if (prefab == null || animator == null || prefab.kneelClip == null || prefab.hammerClip == null) return;

        current = Instantiate(prefab);
        current.Setup(player, animator, target, onHit);
    }

    public static void End()
    {
        if (current != null) current.ending = true;
    }

    static Animator FindAnimator(Transform player)
    {
        foreach (Animator a in player.GetComponentsInChildren<Animator>(false))
            if (a.enabled && a.isHuman && a.runtimeAnimatorController != null) return a;
        return null;
    }

    // Verilen sayıda vuruşun bitmesi için gereken süre
    public static float DurationForHits(int count)
    {
        RepairHammer prefab = Resources.Load<RepairHammer>("Player/RepairHammer");
        if (prefab == null || prefab.kneelClip == null || prefab.hammerClip == null) return 1.5f;
        return prefab.kneelClip.length / KneelSpeed
            + (count - 1 + prefab.hitPhase) * prefab.hammerClip.length / HammerSpeed + 0.12f;
    }

    void Setup(Transform playerTransform, Animator animator, Vector3 targetPoint, Action hitCallback)
    {
        player = playerTransform;
        body = player.GetComponent<CharacterController>();
        target = targetPoint;
        onHit = hitCallback;

        graph = PlayableGraph.Create("RepairHammer");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, 2);
        kneel = AnimationClipPlayable.Create(graph, kneelClip);
        strike = AnimationClipPlayable.Create(graph, hammerClip);
        kneel.SetSpeed(0);
        strike.SetSpeed(0);
        graph.Connect(kneel, 0, mixer, 0);
        graph.Connect(strike, 0, mixer, 1);
        mixer.SetInputWeight(0, 1f);
        output = AnimationPlayableOutput.Create(graph, "Repair", animator);
        output.SetSourcePlayable(mixer);
        output.SetWeight(0f);
        graph.Play();

        AttachToHand(animator);
    }

    // Çekici avuca oturtur: sap parmakların arasından geçer, baş başparmak tarafında kalır
    void AttachToHand(Animator animator)
    {
        Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (hand == null || hammer == null) return;
        Transform index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        Transform little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        if (little == null) little = animator.GetBoneTransform(HumanBodyBones.RightRingProximal);
        if (little == null) little = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);

        Vector3 grip = hand.position, up = hand.up, front = hand.forward;
        if (index != null && little != null)
        {
            Vector3 knuckles = (index.position + little.position) * 0.5f;
            up = (index.position - little.position).normalized;
            front = (knuckles - hand.position).normalized;
            Vector3 palm = Vector3.Cross(up, front).normalized; // sağ elde avuç içine bakar
            grip = Vector3.Lerp(hand.position, knuckles, 0.95f) + palm * 0.035f;
        }
        front = Vector3.ProjectOnPlane(front, up).normalized;

        hammer.SetParent(null, true);
        hammer.localScale = Vector3.one;
        // Modelde sap Y, başın vuran yüzü X ekseninde
        hammer.SetPositionAndRotation(grip, Quaternion.LookRotation(Vector3.Cross(front, up), up));
        hammer.SetParent(hand, true);
    }

    void Update()
    {
        if (player == null || !graph.IsValid()) { Destroy(gameObject); return; }

        float dt = Time.deltaTime;
        weight = Mathf.MoveTowards(weight, ending ? 0f : 1f, dt / (ending ? BlendOut : BlendIn));
        output.SetWeight(Mathf.SmoothStep(0f, 1f, weight));
        if (ending)
        {
            if (hammer != null && weight < 0.5f) hammer.gameObject.SetActive(false);
            if (weight <= 0f) Destroy(gameObject);
            return;
        }

        elapsed += dt;
        float kneelTime = kneelClip.length / KneelSpeed;
        kneel.SetTime(Mathf.Min(elapsed * KneelSpeed, kneelClip.length));

        float swing = Mathf.Max(0f, elapsed - kneelTime) * HammerSpeed;
        strike.SetTime(swing % hammerClip.length);
        float toStrike = Mathf.Clamp01((elapsed - kneelTime) / 0.12f);
        mixer.SetInputWeight(0, 1f - toStrike);
        mixer.SetInputWeight(1, toStrike);

        ApproachAndFace(dt);

        int done = Mathf.FloorToInt(swing / hammerClip.length + 1f - hitPhase);
        if (done > hits)
        {
            hits = done;
            hitPending = true;
        }
    }

    // Vuruş, el o karedeki yerine geldikten sonra işlensin ki kıymıklar çekicin ucundan çıksın
    void LateUpdate()
    {
        if (!hitPending) return;
        hitPending = false;
        Hit();
    }

    void ApproachAndFace(float dt)
    {
        Vector3 to = target - player.position;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance < 0.05f) return;

        player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(to / distance), 1f - Mathf.Exp(-12f * dt));
        float step = Mathf.Min(distance - StandDistance, 1.8f * dt);
        if (step <= 0f || elapsed > 0.8f) return;
        if (body != null && body.enabled) body.Move(to / distance * step);
        else player.position += to / distance * step;
    }

    void Hit()
    {
        FarmAudioManager.EnsureInstance().PlayRepair();
        if (chips == null) chips = CreateChips();
        if (chips != null)
        {
            Vector3 at = hammer != null ? hammer.TransformPoint(new Vector3(0f, 0.36f, 0f)) : target;
            chips.transform.position = at;
            chips.Emit(9);
        }
        onHit?.Invoke();
    }

    ParticleSystem CreateChips()
    {
        Material material = Resources.Load<Material>("Environment/M_WaterDrop"); // düz beyaz; rengi parçacıktan alır
        if (material == null) return null;

        GameObject go = new GameObject("WoodChips");
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.04f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.55f, 0.28f), new Color(0.55f, 0.32f, 0.16f));
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 50f;
        shape.radius = 0.04f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        if (hammer != null) Destroy(hammer.gameObject);
        if (current == this) current = null;
    }
}
