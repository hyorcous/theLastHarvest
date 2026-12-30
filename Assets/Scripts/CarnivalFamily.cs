using UnityEngine;
using UnityEngine.SceneManagement;

// 4. gün: iyileşen kız ve annesi karnaval alanında.
//  - Kız annesinin çevresinde yürür, arada durup ona bakar
//  - Anne bekler, arada konuşur; karnaval diyaloğu açılınca ikisi de oyuncuya döner
//  - Karnaval etkileşim noktası (ve görev işareti) annenin yanına taşınır
//  - Aynı gün evdeki anne ve hasta kız gizlenir
// Sahne dosyalarına dokunmaz; modeller Resources/Characters altından yüklenir.
public class CarnivalFamily : MonoBehaviour
{
    private const int AppearDay = 4;
    private const float GroundY = -0.02f;
    private const float MotherScale = 1.68f;
    private const float GirlScale = 1.68f; // annesiyle aynı ölçek: çocuk boyunda kalıyor

    private static readonly Vector3 MotherSpot = new Vector3(59.9f, GroundY, 5.5f);

    // Kızın annesinin çevresindeki turu (stantlara ve balonlara çarpmayan noktalar)
    private static readonly Vector3[] GirlPath =
    {
        new Vector3(58.3f, GroundY, 6.3f),
        new Vector3(58.4f, GroundY, 4.1f),
        new Vector3(60.0f, GroundY, 3.7f),
        new Vector3(61.5f, GroundY, 4.3f),
        new Vector3(61.4f, GroundY, 6.3f),
        new Vector3(59.9f, GroundY, 6.9f),
    };

    private const float GirlSpeed = 1.45f;
    private const float GirlWalkAnimSpeed = 1.3f;
    private const float TalkDistance = 6f;

    private const float HopPeriod = 0.62f;
    private const float HopDuration = 0.42f;
    private const float HopHeight = 0.22f;

    private Transform visuals;
    private Transform mother;
    private Transform girl;
    private Animator motherAnimator;
    private Animator girlAnimator;
    private Transform player;

    private static CarnivalFamily activeInstance;

    private int nextPoint = 1;
    private float girlPause;
    private float hopTime;
    private float giftJoyTimer;
    private float motherTimer = 4f;
    private bool motherTalking;
    private string motherState = "";
    private string girlState = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        activeInstance = null;
    }

    public static Vector3 GetGirlWorldPosition()
    {
        if (activeInstance != null && activeInstance.girl != null)
            return activeInstance.girl.position;
        return MotherSpot;
    }

    public static void TriggerGiftJoy(float duration = 2.8f)
    {
        if (activeInstance == null) return;
        activeInstance.giftJoyTimer = Mathf.Max(activeInstance.giftJoyTimer, duration);
        activeInstance.girlPause = Mathf.Max(activeInstance.girlPause, duration);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Setup(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Setup(scene);

    static bool IsCarnivalDay() => GameManager.Instance != null && GameManager.Instance.currentDay >= AppearDay;

    static void Setup(Scene scene)
    {
        if (scene.name == "HouseInteriorScene")
        {
            if (!IsCarnivalDay())
            {
                DressHouseGirl();
                return;
            }
            foreach (string name in new[] { "SickGirl", "MotherNPC" })
            {
                GameObject go = GameObject.Find(name);
                if (go != null) go.SetActive(false);
            }
            return;
        }

        if (scene.name != "IslandScene" || FindAnyObjectByType<CarnivalFamily>() != null) return;
        GameObject host = new GameObject("CarnivalFamily (Runtime)");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<CarnivalFamily>();
    }

    // Evdeki hasta kız annesine benzemiyordu (farklı ten, saç, kıyafet ve boy): yatakta aynı yerde,
    // aynı animasyonla karnavaldaki kız modeli yatar
    static void DressHouseGirl()
    {
        GameObject sick = GameObject.Find("SickGirl");
        GameObject prefab = Resources.Load<GameObject>("Characters/Carnival_Girl");
        Animator old = sick != null ? sick.GetComponentInChildren<Animator>() : null;
        if (old == null || prefab == null || sick.transform.Find("SickGirlMatching") != null) return;

        GameObject girl = Instantiate(prefab, sick.transform);
        girl.name = "SickGirlMatching";
        girl.transform.SetPositionAndRotation(old.transform.position + Vector3.down * 0.06f, old.transform.rotation);
        girl.transform.localScale = Vector3.one * GirlScale / Mathf.Max(0.01f, sick.transform.lossyScale.x);

        Animator animator = girl.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = old.runtimeAnimatorController;
        }
        old.gameObject.SetActive(false);
    }

    void Awake()
    {
        activeInstance = this;
        visuals = new GameObject("Visuals").transform;
        visuals.SetParent(transform, false);

        mother = Spawn("Characters/Carnival_Mother", MotherSpot, MotherScale, 0.30f, 1.7f, out motherAnimator);
        girl = Spawn("Characters/Carnival_Girl", GirlPath[0], GirlScale, 0.22f, 1.4f, out girlAnimator);
        if (mother != null) mother.rotation = Quaternion.Euler(0f, 180f, 0f);

        CarnivalManager carnival = FindAnyObjectByType<CarnivalManager>();
        if (carnival != null) carnival.transform.position = MotherSpot;

        visuals.gameObject.SetActive(IsCarnivalDay());
    }

    Transform Spawn(string path, Vector3 position, float scale, float radius, float height, out Animator animator)
    {
        animator = null;
        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning($"[CarnivalFamily] Resources/{path} bulunamadı.");
            return null;
        }

        GameObject go = Instantiate(prefab, position, Quaternion.identity, visuals);
        go.name = prefab.name;
        go.transform.localScale = Vector3.one * scale;

        CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
        capsule.radius = radius / scale;
        capsule.height = height / scale;
        capsule.center = new Vector3(0f, height * 0.5f / scale, 0f);

        animator = go.GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        return go.transform;
    }

    void Update()
    {
        bool show = IsCarnivalDay();
        if (visuals.gameObject.activeSelf != show)
        {
            visuals.gameObject.SetActive(show);
            motherState = girlState = ""; // kapanınca Animator sıfırlanır
        }
        if (!show) return;

        bool talkingToPlayer = NPCDialogue.isDialogueActive && PlayerWithin(TalkDistance);
        UpdateMother(talkingToPlayer);
        UpdateGirl(talkingToPlayer);
        UpdateGirlHop();
    }

    void OnDestroy()
    {
        if (activeInstance == this) activeInstance = null;
    }

    // Karnaval başlayınca veya hediye alınca kız durduğu yerde sevinçle zıplar
    void UpdateGirlHop()
    {
        if (girl == null) return;
        if (giftJoyTimer > 0f) giftJoyTimer = Mathf.Max(0f, giftJoyTimer - Time.deltaTime);

        float height = 0f;
        if ((CarnivalCelebration.IsActive || giftJoyTimer > 0f) && girlState == "HappyIdle")
        {
            hopTime += Time.deltaTime;
            float phase = Mathf.Repeat(hopTime, HopPeriod) / HopDuration;
            if (phase < 1f) height = HopHeight * 4f * phase * (1f - phase);
        }
        else hopTime = 0f;

        Vector3 p = girl.position;
        p.y = GroundY + height;
        girl.position = p;
    }

    void UpdateMother(bool talkingToPlayer)
    {
        if (mother == null) return;

        if (talkingToPlayer)
        {
            Play(motherAnimator, ref motherState, CozyDialogueUI.IsNpcSpeaking("Anne") ? "Talk" : "Idle");
            Face(mother, player.position);
            motherTalking = false;
            motherTimer = 4f;
            return;
        }

        motherTimer -= Time.deltaTime;
        if (motherTimer <= 0f)
        {
            motherTalking = !motherTalking;
            motherTimer = motherTalking ? 5f : Random.Range(6f, 10f);
        }
        Play(motherAnimator, ref motherState, motherTalking ? "Talk" : "Idle");
        if (girl != null) Face(mother, girl.position, 2.2f);
    }

    void UpdateGirl(bool talkingToPlayer)
    {
        if (girl == null) return;

        if (talkingToPlayer)
        {
            Play(girlAnimator, ref girlState, "HappyIdle");
            Face(girl, player.position);
            return;
        }

        if (girlPause > 0f)
        {
            girlPause -= Time.deltaTime;
            Play(girlAnimator, ref girlState, "HappyIdle");
            Face(girl, MotherSpot);
            return;
        }

        Vector3 target = GirlPath[nextPoint];
        Vector3 to = target - girl.position;
        to.y = 0f;

        // Oyuncu tam önündeyse bekle, içinden geçme
        if (PlayerInFront(to.normalized))
        {
            Play(girlAnimator, ref girlState, "HappyIdle");
            Face(girl, player.position);
            return;
        }

        if (to.magnitude < 0.08f)
        {
            nextPoint = (nextPoint + 1) % GirlPath.Length;
            if (nextPoint % 3 == 0) girlPause = Random.Range(2.5f, 4.5f);
            return;
        }

        Play(girlAnimator, ref girlState, "Walk");
        Face(girl, target, 7f);
        target.y = girl.position.y;
        girl.position = Vector3.MoveTowards(girl.position, target, GirlSpeed * Time.deltaTime);
    }

    static void Play(Animator animator, ref string current, string state)
    {
        if (animator == null || current == state) return;
        current = state;
        // Controller geçişleri bu parametrelere bakıyor; durumla tutarlı kalsın
        animator.SetBool("IsWalking", state == "Walk");
        if (state == "Talk" || state == "Idle") animator.SetBool("IsTalking", state == "Talk");
        animator.speed = state == "Walk" ? GirlWalkAnimSpeed : 1f;
        animator.CrossFadeInFixedTime(state, 0.25f, 0);
    }

    static void Face(Transform who, Vector3 point, float speed = 5f)
    {
        Vector3 dir = point - who.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-speed * Time.deltaTime));
    }

    bool PlayerWithin(float distance)
    {
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
        }
        if (player == null) return false;
        Vector3 d = player.position - MotherSpot;
        d.y = 0f;
        return d.magnitude <= distance;
    }

    bool PlayerInFront(Vector3 direction)
    {
        if (!PlayerWithin(TalkDistance)) return false;
        Vector3 d = player.position - girl.position;
        d.y = 0f;
        return d.magnitude < 0.9f && Vector3.Dot(d.normalized, direction) > 0.2f;
    }
}
