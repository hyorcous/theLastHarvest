using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Mısırlar teslim edilince (hasStartedCarnival) karnaval alanında kutlama başlar:
// müzik, konfeti, ampul dizileri, sıcak ışıklar ve kasabalıların alanda toplanması.
// Sahne dosyalarına dokunmaz; kayıttan dönünce de doğru hâliyle kurulur.
public class CarnivalCelebration : MonoBehaviour
{
    // Kutlama paneli açılmadan önce oyuncunun kutlamayı izlediği süre (CarnivalManager kullanır)
    public const float ShowDuration = 5f;

    public static bool IsActive { get; private set; }

    private static readonly Vector3 Center = new Vector3(60f, 0f, 4.5f);
    private static readonly Vector3 PostBase = new Vector3(64.6f, 0f, 0.9f);

    // Ampul dizilerinin uçları: stant ve çadır tepeleri + bir direk
    private static readonly Vector3 KioskLeft = new Vector3(57.7f, 2.5f, 8.2f);
    private static readonly Vector3 KioskRight = new Vector3(60.3f, 2.5f, 8.2f);
    private static readonly Vector3 Tent = new Vector3(65.1f, 2.9f, 7.7f);
    private static readonly Vector3 Booth = new Vector3(56.6f, 2.5f, -0.3f);
    private static readonly Vector3 PostTop = new Vector3(64.6f, 3.1f, 0.9f);

    private static readonly Color[] ConfettiColors =
    {
        new Color(0.93f, 0.30f, 0.26f),
        new Color(0.98f, 0.76f, 0.27f),
        new Color(0.27f, 0.66f, 0.60f),
        new Color(0.52f, 0.33f, 0.62f),
        new Color(0.99f, 0.93f, 0.80f),
    };

    private Material confettiMaterial;
    private Material bulbMaterial;
    private Material woodMaterial;

    private Transform visuals;
    private readonly List<ParticleSystem> cannons = new List<ParticleSystem>();
    private readonly List<Light> lights = new List<Light>();
    private readonly List<Guest> guests = new List<Guest>();
    private CarnivalMusic music;
    private int lastPhrase = -1;
    private bool firstCheck = true;

    // NavMeshAgent'ı olmayan kasabalıları (fırıncı ve komşusu) alana yürütür
    private class Guest
    {
        public Transform body;
        public Animator animator;
        public Vector3 spot;
        public Vector3[] corners;
        public int next;
        public float speed;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Setup(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Setup(scene);

    static void Setup(Scene scene)
    {
        if (scene.name != "IslandScene" || FindAnyObjectByType<CarnivalCelebration>() != null) return;
        GameObject host = new GameObject("CarnivalCelebration (Runtime)");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<CarnivalCelebration>();
    }

    void OnDestroy() => IsActive = false;

    void Update()
    {
        GameManager gm = GameManager.Instance;
        bool active = gm != null && gm.hasStartedCarnival && gm.currentDay >= 4;

        if (active != IsActive)
        {
            IsActive = active;
            // İlk karede zaten başlamışsa kayıttan dönülmüştür: herkes yerinde olsun
            if (active) Begin(instant: firstCheck);
            else
            {
                if (visuals != null) visuals.gameObject.SetActive(false);
                if (music != null) music.End();
            }
        }
        firstCheck = false;
        if (!active) return;

        UpdateLights(gm.timeOfDay);
        UpdateGuests();

        // Konfeti müziğin 4 ölçülük bölümlerinin başında patlar (müzik yoksa aynı aralıkla)
        float beatTime = music.LoopTime >= 0f ? music.LoopTime : Time.time;
        int phrase = Mathf.FloorToInt(beatTime / CarnivalMusic.PhraseSeconds);
        if (phrase != lastPhrase)
        {
            if (lastPhrase >= 0) foreach (ParticleSystem cannon in cannons) cannon.Emit(35);
            lastPhrase = phrase;
        }
    }

    void Begin(bool instant)
    {
        if (visuals == null) Build();
        visuals.gameObject.SetActive(true);

        if (!instant)
        {
            foreach (ParticleSystem cannon in cannons) cannon.Emit(110);
        }

        if (music == null) music = gameObject.AddComponent<CarnivalMusic>();
        lastPhrase = -1; // ilk bölüm zaten açılış patlamasıyla başlıyor
        music.Begin(Center);

        GatherVillagers(instant);
    }

    // ---------------------------------------------------------------- Kasabalılar

    void GatherVillagers(bool instant)
    {
        Vector3[] homes = { new Vector3(58.0f, 0f, 0.8f), new Vector3(63.2f, 0f, 2.4f) };
        List<TownVillagerAI> free = new List<TownVillagerAI>();
        foreach (TownVillagerAI villager in FindObjectsByType<TownVillagerAI>(FindObjectsInactive.Exclude))
        {
            // Modeli olmayan köylüler alana çağrılmaz (görünmez engel olurlar)
            if (villager.GetComponentInChildren<Renderer>(true) != null) free.Add(villager);
        }

        foreach (Vector3 home in homes)
        {
            TownVillagerAI closest = null;
            foreach (TownVillagerAI villager in free)
            {
                if (closest == null || Vector3.Distance(villager.transform.position, home) < Vector3.Distance(closest.transform.position, home))
                    closest = villager;
            }
            if (closest == null) break;
            free.Remove(closest);
            closest.GatherAt(home, 1.6f, instant);
        }

        guests.Clear();
        FlourArgumentNPC group = FindAnyObjectByType<FlourArgumentNPC>();
        if (group == null) return;
        Vector3[] spots = { new Vector3(62.4f, 0f, 7.3f), new Vector3(62.8f, 0f, 6.0f) };
        int index = 0;
        foreach (Animator animator in group.GetComponentsInChildren<Animator>(true))
        {
            if (index >= spots.Length) break;
            AddGuest(animator, spots[index++], instant);
        }
    }

    void AddGuest(Animator animator, Vector3 spot, bool instant)
    {
        Transform body = animator.transform;
        spot.y = body.position.y;
        Guest guest = new Guest
        {
            body = body,
            animator = animator,
            spot = spot,
            // Yürüyüş animasyonunun ayak kaydırmadan taşıdığı hız (bkz. TownVillagerAI)
            speed = 0.78f * Mathf.Abs(body.lossyScale.y) * 1.2f
        };
        guests.Add(guest);

        if (instant)
        {
            body.position = spot;
            return;
        }

        NavMeshPath path = new NavMeshPath();
        if (NavMesh.SamplePosition(body.position, out NavMeshHit from, 2f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(spot, out NavMeshHit to, 2f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) &&
            path.status == NavMeshPathStatus.PathComplete)
        {
            guest.corners = path.corners;
        }
        else
        {
            guest.corners = new[] { spot };
        }
    }

    void UpdateGuests()
    {
        foreach (Guest guest in guests)
        {
            if (guest.body == null) continue;

            bool walking = guest.corners != null && guest.next < guest.corners.Length;
            Vector3 lookAt = Center;
            if (walking)
            {
                Vector3 target = guest.corners[guest.next];
                target.y = guest.body.position.y;
                lookAt = target;
                guest.body.position = Vector3.MoveTowards(guest.body.position, target, guest.speed * Time.deltaTime);
                if ((guest.body.position - target).sqrMagnitude < 0.0025f) guest.next++;
            }

            Vector3 dir = lookAt - guest.body.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                guest.body.rotation = Quaternion.Slerp(guest.body.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-6f * Time.deltaTime));

            if (guest.body.gameObject.activeInHierarchy)
            {
                guest.animator.SetBool("IsWalking", walking);
                guest.animator.SetFloat("Speed", walking ? guest.speed : 0f);
                guest.animator.speed = walking ? 1.2f : 1f;
            }
        }
    }

    // ---------------------------------------------------------------- Işık ve konfeti

    void UpdateLights(float timeOfDay)
    {
        // Gündüz hafif, akşam (17:00 sonrası) ve gece belirgin
        float hour = timeOfDay * 24f;
        float night = Mathf.Max(Mathf.InverseLerp(16.5f, 19.5f, hour), Mathf.InverseLerp(7f, 5f, hour));
        for (int i = 0; i < lights.Count; i++)
        {
            float flicker = 1f + Mathf.Sin(Time.time * 1.7f + i * 2.1f) * 0.05f;
            lights[i].intensity = Mathf.Lerp(0.8f, 5f, night) * flicker;
        }
    }

    void Build()
    {
        confettiMaterial = Resources.Load<Material>("Environment/M_CarnivalConfetti");
        bulbMaterial = Resources.Load<Material>("Environment/M_CarnivalBulb");
        woodMaterial = Resources.Load<Material>("Environment/M_CarnivalWood");

        visuals = new GameObject("Visuals").transform;
        visuals.SetParent(transform, false);

        BuildPost();
        BuildString(KioskLeft, KioskRight, 0.25f);
        BuildString(KioskRight, Tent, 0.3f);
        BuildString(Tent, PostTop, 0.4f);
        BuildString(PostTop, Booth, 0.45f);
        BuildString(Booth, KioskLeft, 0.4f);

        BuildLight(new Vector3(59f, 2.6f, 6.8f));
        BuildLight(new Vector3(63.6f, 2.6f, 5f));
        BuildLight(new Vector3(59.5f, 2.6f, 1.2f));

        cannons.Add(BuildCannon(new Vector3(57.2f, 0.4f, 6.2f), new Vector3(0.35f, 1f, -0.1f)));
        cannons.Add(BuildCannon(new Vector3(64.2f, 0.4f, 3.4f), new Vector3(-0.35f, 1f, 0.1f)));
        BuildRain();
    }

    void BuildPost()
    {
        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "LightPost";
        post.transform.SetParent(visuals, false);
        post.transform.localPosition = PostBase + Vector3.up * (PostTop.y * 0.5f);
        post.transform.localScale = new Vector3(0.12f, PostTop.y * 0.5f, 0.12f);
        if (woodMaterial != null) post.GetComponent<Renderer>().sharedMaterial = woodMaterial;
    }

    void BuildString(Vector3 from, Vector3 to, float sag)
    {
        GameObject go = new GameObject("StringLights");
        go.transform.SetParent(visuals, false);

        const int segments = 20;
        LineRenderer wire = go.AddComponent<LineRenderer>();
        wire.sharedMaterial = confettiMaterial;
        wire.widthMultiplier = 0.025f;
        wire.startColor = wire.endColor = new Color(0.15f, 0.11f, 0.09f);
        wire.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        wire.positionCount = segments + 1;
        for (int i = 0; i <= segments; i++) wire.SetPosition(i, PointOnString(from, to, sag, i / (float)segments));

        int bulbs = Mathf.Max(3, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.65f));
        for (int i = 1; i < bulbs; i++)
        {
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bulb.GetComponent<Collider>());
            bulb.name = "Bulb";
            bulb.transform.SetParent(go.transform, false);
            bulb.transform.localPosition = PointOnString(from, to, sag, i / (float)bulbs) + Vector3.down * 0.07f;
            bulb.transform.localScale = new Vector3(0.11f, 0.14f, 0.11f);
            Renderer r = bulb.GetComponent<Renderer>();
            if (bulbMaterial != null) r.sharedMaterial = bulbMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static Vector3 PointOnString(Vector3 from, Vector3 to, float sag, float t)
    {
        return Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
    }

    void BuildLight(Vector3 position)
    {
        GameObject go = new GameObject("CarnivalLight");
        go.transform.SetParent(visuals, false);
        go.transform.localPosition = position;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.74f, 0.42f);
        l.range = 8f;
        l.shadows = LightShadows.None;
        lights.Add(l);
    }

    ParticleSystem BuildCannon(Vector3 position, Vector3 direction)
    {
        ParticleSystem ps = CreateConfetti("ConfettiCannon", position, 400);
        ps.transform.localRotation = Quaternion.LookRotation(direction);

        ParticleSystem.MainModule main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 24f;
        shape.radius = 0.15f;
        ps.Play();
        return ps;
    }

    void BuildRain()
    {
        ParticleSystem ps = CreateConfetti("ConfettiRain", new Vector3(Center.x + 0.8f, 6.5f, Center.z), 250);

        ParticleSystem.MainModule main = ps.main;
        main.startSpeed = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 8f);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 14f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(10f, 0.5f, 9f);
        ps.Play();
    }

    ParticleSystem CreateConfetti(string name, Vector3 position, int max)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(visuals, false);
        go.transform.localPosition = position;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.35f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        main.startRotation3D = true;
        ParticleSystem.MinMaxCurve anyAngle = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationX = anyAngle;
        main.startRotationY = anyAngle;
        main.startRotationZ = anyAngle;

        Gradient palette = new Gradient { mode = GradientMode.Fixed };
        GradientColorKey[] keys = new GradientColorKey[ConfettiColors.Length];
        for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(ConfettiColors[i], (i + 1f) / keys.Length);
        palette.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(palette) { mode = ParticleSystemGradientMode.RandomColor };

        // Kâğıt gibi yavaşlayıp süzülsün
        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 1.1f;
        limit.dampen = 0.07f;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.5f;

        ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        ParticleSystem.MinMaxCurve turn = new ParticleSystem.MinMaxCurve(-5f, 5f);
        spin.x = turn;
        spin.y = turn;
        spin.z = turn;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        r.alignment = ParticleSystemRenderSpace.World;
        r.sharedMaterial = confettiMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }
}
