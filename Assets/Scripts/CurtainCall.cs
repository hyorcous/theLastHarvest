using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Karnavaldan hemen sonraki selamlama: oyundaki karakterler kâğıt kukla gibi 2D bir sahneye çıkar,
// tek tek ve sonra hep birlikte eğilir, perde kapanır.
// Yeni çizim yoktur; oyundaki modeller ekran dışında düz renkle çizilip arayüzde gösterilir.
public class CurtainCall : MonoBehaviour
{
    private enum Kind { Human, Animal }

    private class Actor
    {
        public string prefab;
        public Kind kind;
        public float x;             // sahnede duracağı yer (1920 genişlikte, ortadan)
        public float scale;         // modelin dünya ölçeği
        public float yaw;           // seyirciye duruş açısı (180 = tam karşı)
        public float walkYawOffset; // modelin önü tam ileri bakmıyorsa yürürken düzeltme
        public string idle, walk;
        public float lift;          // koyu renkli modelleri biraz açar

        public Transform root;
        public Animator animator;
        public Camera camera;
        public RenderTexture texture;
        public RectTransform image;
        public RectTransform shadow;
        public readonly List<Bone> bones = new List<Bone>();
        public float currentX;
        public float bow;           // 0 dik, 1 tam eğilmiş
        public bool walking;
        public string state = "";
        public float phase;
    }

    private class Bone
    {
        public Transform transform;
        public float angle;
        public Quaternion rest;     // eğilme eklenmeden önceki duruş
    }

    private const float PixelsPerUnit = 240f;
    private const float ViewSize = 3.2f;         // her kuklanın görüntüsünün kapsadığı alan (birim)
    private const float FootMargin = 0.4f;       // ayakların altında kalan pay
    private const float FloorY = 235f;           // ayakların ekrandaki yüksekliği
    private const float FrameTime = 1f / 12f;    // kesme kâğıt animasyonu gibi saniyede 12 poz
    private const float WalkSpeed = 430f;

    private static readonly Color SkyColor = new Color(0.20f, 0.33f, 0.36f);
    private static readonly Color FloorColor = new Color(0.45f, 0.29f, 0.18f);
    private static readonly Color CurtainColor = new Color(0.62f, 0.15f, 0.14f);

    private static readonly Color[] PartyColors =
    {
        new Color(0.93f, 0.30f, 0.26f), new Color(0.98f, 0.76f, 0.27f), new Color(0.27f, 0.66f, 0.60f),
        new Color(0.52f, 0.33f, 0.62f), new Color(0.99f, 0.93f, 0.80f),
    };

    private readonly List<Actor> actors = new List<Actor>
    {
        new Actor { prefab = "Curtain_Cow", kind = Kind.Animal, x = -660f, scale = 1.75f, yaw = 125f, idle = "Idle", walk = "Walking" },
        new Actor { prefab = "Curtain_Farmer", kind = Kind.Human, x = -375f, scale = 1.80f, yaw = 160f, idle = "Idle", walk = "Walk" },
        new Actor { prefab = "Carnival_Mother", kind = Kind.Human, x = -165f, scale = 1.68f, yaw = 165f, idle = "Idle", walk = "Walk" },
        new Actor { prefab = "Curtain_Reaper", kind = Kind.Human, x = 45f, scale = 2.06f, yaw = 180f, idle = "Idle", walk = "Walking", lift = 0.05f },
        new Actor { prefab = "Carnival_Girl", kind = Kind.Human, x = 265f, scale = 1.46f, yaw = 195f, idle = "HappyIdle", walk = "Walk" },
        new Actor { prefab = "Curtain_Cat", kind = Kind.Animal, x = 445f, scale = 0.80f, yaw = 215f, walkYawOffset = -50f, idle = "Idle", walk = "Walk", lift = 0.05f },
        new Actor { prefab = "Curtain_Lamb", kind = Kind.Animal, x = 655f, scale = 1.00f, yaw = 230f, idle = "Idle", walk = "Walking" },
    };

    private readonly List<Material> materials = new List<Material>();
    private readonly List<RectTransform> confetti = new List<RectTransform>();
    private readonly List<Vector3> confettiMotion = new List<Vector3>();
    private Texture2D curtainTexture;
    private Texture2D softTexture;
    private Texture2D flagTexture;
    private Transform world;
    private RectTransform stage;
    private RectTransform curtainLeft;
    private RectTransform curtainRight;
    private CanvasGroup group;
    private Text endText;
    private float frameTimer;
    private bool confettiOn;
    private bool finishing;

    public bool IsDone { get; private set; }

    public static CurtainCall Begin(Transform parent)
    {
        GameObject go = new GameObject("CurtainCall", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        CozyMenuTheme.Stretch((RectTransform)go.transform);
        CurtainCall call = go.AddComponent<CurtainCall>();
        call.Build();
        call.StartCoroutine(call.Run());
        return call;
    }

    // Oyuncu geçmek isterse perdeyi hemen kapatır
    public void Skip()
    {
        if (finishing || IsDone) return;
        StopAllCoroutines();
        StartCoroutine(Finish());
    }

    public IEnumerator FadeOut(float seconds) => Fade(1f, 0f, seconds);

    void OnDestroy()
    {
        if (world != null) Destroy(world.gameObject);
        foreach (Actor a in actors) if (a.texture != null) { a.texture.Release(); Destroy(a.texture); }
        foreach (Material m in materials) Destroy(m);
        if (curtainTexture != null) Destroy(curtainTexture);
        if (softTexture != null) Destroy(softTexture);
        if (flagTexture != null) Destroy(flagTexture);
    }

    // ---------------------------------------------------------------- Akış

    IEnumerator Run()
    {
        yield return Fade(0f, 1f, 0.6f);
        foreach (Actor a in actors) StartCoroutine(Enter(a));
        yield return MoveCurtains(0f, 1f, 1.4f);

        while (actors.Exists(a => a.walking || a.currentX != a.x)) yield return null;
        yield return Wait(0.5f);

        // Soldan sağa dalga gibi tek tek
        for (int i = 0; i < actors.Count; i++)
        {
            StartCoroutine(Bow(actors[i], 0.35f));
            yield return Wait(0.45f);
        }
        yield return Wait(1.1f);

        // Hep birlikte, konfetiyle
        confettiOn = true;
        foreach (Actor a in actors) StartCoroutine(Bow(a, 1.1f));
        yield return Wait(3.4f);

        yield return Finish();
    }

    IEnumerator Finish()
    {
        finishing = true;
        yield return MoveCurtains(CurtainOpenness(), 0f, 1.3f);
        for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
        {
            SetAlpha(endText, t / 0.7f);
            yield return null;
        }
        SetAlpha(endText, 1f);
        yield return Wait(1.8f);
        IsDone = true;
    }

    IEnumerator Enter(Actor a)
    {
        a.walking = true;
        a.currentX = a.x < 0f ? -1250f : 1250f;
        // Ortadakiler önce çıkar, kenardakiler arkalarından gelir
        yield return Wait(0.5f + Mathf.Abs(a.x) / 700f * 0.9f);
        while (a.currentX != a.x)
        {
            a.currentX = Mathf.MoveTowards(a.currentX, a.x, WalkSpeed * Time.unscaledDeltaTime);
            yield return null;
        }
        a.walking = false;
    }

    static IEnumerator Bow(Actor a, float hold)
    {
        const float down = 0.55f, up = 0.6f;
        for (float t = 0f; t < down; t += Time.unscaledDeltaTime) { a.bow = Mathf.SmoothStep(0f, 1f, t / down); yield return null; }
        a.bow = 1f;
        yield return Wait(hold);
        for (float t = 0f; t < up; t += Time.unscaledDeltaTime) { a.bow = Mathf.SmoothStep(1f, 0f, t / up); yield return null; }
        a.bow = 0f;
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { group.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
        group.alpha = to;
    }

    IEnumerator MoveCurtains(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { SetCurtains(Mathf.SmoothStep(from, to, t / seconds)); yield return null; }
        SetCurtains(to);
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    // ---------------------------------------------------------------- Her kare

    void LateUpdate()
    {
        frameTimer += Time.unscaledDeltaTime;
        if (frameTimer >= FrameTime)
        {
            float step = Mathf.Min(frameTimer, 0.25f);
            frameTimer = 0f;
            foreach (Actor a in actors) Pose(a, step);
        }
        if (confettiOn) UpdateConfetti();
    }

    void Pose(Actor a, float dt)
    {
        if (a.root == null) return;

        // Yürürken gittiği yöne, durunca seyirciye döner
        float direction = (a.x < 0f ? 90f : 270f) + a.walkYawOffset;
        float yaw = Mathf.MoveTowardsAngle(a.root.eulerAngles.y, a.walking ? direction : a.yaw, dt * 420f);
        a.root.rotation = Quaternion.Euler(0f, yaw, 0f);

        string wanted = a.walking ? a.walk : a.idle;
        if (a.state != wanted)
        {
            // Controller'ların geçişleri bu parametrelere bakıyor; durumla tutarlı olmazsa yürüyüş kesilir
            foreach (AnimatorControllerParameter p in a.animator.parameters)
            {
                if (p.name == "IsWalking") a.animator.SetBool(p.name, a.walking);
                else if (p.name == "Speed") a.animator.SetFloat(p.name, a.walking ? 1f : 0f);
            }
            a.animator.CrossFadeInFixedTime(wanted, a.state == "" ? 0f : 0.2f, 0);
            a.state = wanted;
        }
        // Animasyonun dokunmadığı kemiklerde eğilme birikmesin
        foreach (Bone b in a.bones) b.transform.localRotation = b.rest;
        a.animator.Update(dt);
        foreach (Bone b in a.bones) b.rest = b.transform.localRotation;

        // Animasyonun üstüne eğilme; eksen modelin sağı, yani hep kendi önüne doğru eğilir
        Vector3 axis = a.root.right;
        foreach (Bone b in a.bones) b.transform.rotation = Quaternion.AngleAxis(b.angle * a.bow, axis) * b.transform.rotation;

        // Kâğıt kukla sallantısı
        a.phase += dt;
        float hop = a.walking ? Mathf.Abs(Mathf.Sin(a.phase * 7f)) * 9f : 0f;
        float tilt = a.walking ? Mathf.Sin(a.phase * 7f) * 2.2f : 0f;
        if (a.kind == Kind.Animal) tilt += a.bow * (a.x < 0f ? -5f : 5f); // hayvanlar öne de yatar
        float feet = FloorY - FootMargin * PixelsPerUnit;
        a.image.anchoredPosition = new Vector2(a.currentX, feet + hop);
        a.image.localRotation = Quaternion.Euler(0f, 0f, tilt);
        a.shadow.anchoredPosition = new Vector2(a.currentX, FloorY);

        a.camera.Render();
    }

    void UpdateConfetti()
    {
        for (int i = 0; i < confetti.Count; i++)
        {
            Vector3 m = confettiMotion[i];
            RectTransform r = confetti[i];
            Vector2 p = r.anchoredPosition;
            p.y -= m.x * Time.unscaledDeltaTime;
            p.x += Mathf.Sin(Time.unscaledTime * 2f + m.y) * 40f * Time.unscaledDeltaTime;
            if (p.y < -40f && !finishing) p.y = 1120f;
            r.anchoredPosition = p;
            r.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * m.z);
            r.localScale = new Vector3(Mathf.Cos(Time.unscaledTime * 4f + m.y), 1f, 1f);
        }
    }

    // ---------------------------------------------------------------- Kurulum

    void Build()
    {
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false; // altındaki "Ana Menüye Dön" düğmesi çalışmaya devam etsin

        softTexture = CreateSoftDisc();
        curtainTexture = CreateCurtain();

        stage = NewRect("Stage", transform);
        CozyMenuTheme.Stretch(stage);

        RectTransform sky = NewImage("Sky", stage, null, SkyColor).rectTransform;
        CozyMenuTheme.Stretch(sky);

        RawImage glow = NewRaw("Spotlight", stage, softTexture, new Color(1f, 0.86f, 0.58f, 0.55f));
        Anchor(glow.rectTransform, 0f, 480f, 2100f, 1250f);

        RectTransform floor = NewImage("Floor", stage, null, FloorColor).rectTransform;
        floor.anchorMin = Vector2.zero;
        floor.anchorMax = new Vector2(1f, 0f);
        floor.pivot = new Vector2(0.5f, 0f);
        floor.sizeDelta = new Vector2(0f, 290f);
        RectTransform edge = NewImage("FloorEdge", stage, null, CozyMenuTheme.AccentColor).rectTransform;
        edge.anchorMin = Vector2.zero;
        edge.anchorMax = new Vector2(1f, 0f);
        edge.pivot = new Vector2(0.5f, 0f);
        edge.anchoredPosition = new Vector2(0f, 290f);
        edge.sizeDelta = new Vector2(0f, 6f);

        world = new GameObject("CurtainCallWorld").transform;
        DontDestroyOnLoad(world.gameObject);
        world.position = new Vector3(0f, -400f, 0f);

        Shader sticker = Resources.Load<Shader>("CurtainCall/CurtainSticker");
        Shader puppet = Resources.Load<Shader>("CurtainCall/CurtainPuppet");
        Material stickerMaterial = Track(new Material(sticker));

        foreach (Actor a in actors)
        {
            RawImage shadow = NewRaw(a.prefab + "_Shadow", stage, softTexture, new Color(0f, 0f, 0f, 0.55f));
            a.shadow = shadow.rectTransform;
        }
        for (int i = actors.Count - 1; i >= 0; i--) SpawnActor(actors[i], i, puppet, stickerMaterial);

        BuildBunting();
        BuildConfetti();

        curtainLeft = NewCurtain("CurtainLeft", 0f);
        curtainRight = NewCurtain("CurtainRight", 1f);
        SetCurtains(0f);

        endText = CozyMenuTheme.CreateText(transform, "SON", 110, TextAnchor.MiddleCenter, CozyMenuTheme.TitleColor);
        Anchor(endText.rectTransform, 0f, 540f, 900f, 200f);
        SetAlpha(endText, 0f);
    }

    void SpawnActor(Actor a, int index, Shader puppet, Material stickerMaterial)
    {
        a.currentX = a.x < 0f ? -1250f : 1250f;
        a.walking = true;
        a.shadow.sizeDelta = new Vector2(a.kind == Kind.Animal ? a.scale * 200f : 210f, 46f);

        GameObject prefab = Resources.Load<GameObject>("Characters/" + a.prefab);
        if (prefab == null)
        {
            Debug.LogWarning($"[CurtainCall] Resources/Characters/{a.prefab} bulunamadı.");
            a.shadow.gameObject.SetActive(false);
            a.currentX = a.x;
            return;
        }

        // Kapalı bir üst objenin altında oluştur: hayvan sesi gibi scriptler hiç çalışmasın
        Transform slot = new GameObject(a.prefab).transform;
        slot.SetParent(world, false);
        slot.localPosition = new Vector3(index * 20f, 0f, 0f);
        slot.gameObject.SetActive(false);
        GameObject go = Instantiate(prefab, slot);
        foreach (MonoBehaviour m in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(m);
        foreach (AudioSource s in go.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(s);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(0f, (a.x < 0f ? 90f : 270f) + a.walkYawOffset, 0f);
        go.transform.localScale = Vector3.one * a.scale;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] shared = r.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
            {
                Material flat = Track(new Material(puppet));
                if (shared[i] != null)
                {
                    if (shared[i].HasProperty("_BaseMap")) flat.SetTexture("_BaseMap", shared[i].GetTexture("_BaseMap"));
                    flat.SetColor("_BaseColor", FlatColor(shared[i]));
                }
                flat.SetFloat("_Lift", a.lift);
                shared[i] = flat;
            }
            r.sharedMaterials = shared;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }

        slot.gameObject.SetActive(true);
        a.root = go.transform;
        a.animator = go.GetComponentInChildren<Animator>();
        a.animator.applyRootMotion = false;
        a.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        a.animator.enabled = false; // pozları saniyede 12 kez kendimiz ilerletiyoruz
        CollectBones(a);

        int pixels = Mathf.RoundToInt(ViewSize * PixelsPerUnit);
        a.texture = new RenderTexture(pixels, pixels, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = a.prefab };

        GameObject camObject = new GameObject("Camera");
        camObject.transform.SetParent(slot, false);
        camObject.transform.localPosition = new Vector3(0f, ViewSize * 0.5f - FootMargin, -8f);
        a.camera = camObject.AddComponent<Camera>();
        a.camera.enabled = false;
        a.camera.orthographic = true;
        a.camera.orthographicSize = ViewSize * 0.5f;
        a.camera.nearClipPlane = 0.1f;
        a.camera.farClipPlane = 16f;
        a.camera.clearFlags = CameraClearFlags.SolidColor;
        a.camera.backgroundColor = Color.clear;
        a.camera.allowHDR = false;
        a.camera.targetTexture = a.texture;
        UniversalAdditionalCameraData data = camObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;

        RawImage image = NewRaw(a.prefab, stage, a.texture, Color.white);
        image.material = stickerMaterial;
        a.image = image.rectTransform;
        a.image.anchorMin = a.image.anchorMax = new Vector2(0.5f, 0f);
        a.image.pivot = new Vector2(0.5f, 0f);
        a.image.sizeDelta = new Vector2(pixels, pixels);
        a.image.anchoredPosition = new Vector2(a.currentX, 0f);
    }

    // Bazı karakterlerin rengi oyunda kendi ışımasıyla açılıyor; düz boyamada ikisi toplanır
    static Color FlatColor(Material source)
    {
        Color c = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
        if (source.IsKeywordEnabled("_EMISSION") && source.HasProperty("_EmissionMap") && source.GetTexture("_EmissionMap") != null)
            c += source.GetColor("_EmissionColor");
        c /= Mathf.Max(1f, c.maxColorComponent);
        c.a = 1f;
        return c;
    }

    static void CollectBones(Actor a)
    {
        if (a.animator.isHuman)
        {
            AddBone(a, a.animator.GetBoneTransform(HumanBodyBones.Spine), 38f);
            AddBone(a, a.animator.GetBoneTransform(HumanBodyBones.Chest), 22f);
            AddBone(a, a.animator.GetBoneTransform(HumanBodyBones.Head), 14f);
            return;
        }

        switch (a.prefab)
        {
            case "Curtain_Cat":
                AddBone(a, Find(a.root, "Chest"), 16f);
                AddBone(a, Find(a.root, "Head"), 26f);
                break;
            case "Curtain_Lamb":
                // Ön bacaklar gövdenin bu kemiğine bağlı; yere basmaya devam etsinler diye ters çevrilir
                AddBone(a, Find(a.root, "bone_6"), 14f);
                AddBone(a, Find(a.root, "bone_13"), -14f);
                AddBone(a, Find(a.root, "bone_17"), -14f);
                AddBone(a, Find(a.root, "bone_7"), 32f);
                break;
            default:
                AddBone(a, Find(a.root, "tripo::Head_1"), 48f);
                break;
        }
    }

    static void AddBone(Actor a, Transform bone, float angle)
    {
        if (bone != null) a.bones.Add(new Bone { transform = bone, angle = angle, rest = bone.localRotation });
    }

    static Transform Find(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    // Sahnenin üstünde iki sıra karnaval flaması
    void BuildBunting()
    {
        flagTexture = CreateFlag();
        float[] tops = { 1050f, 960f };
        for (int row = 0; row < tops.Length; row++)
        {
            const int count = 22;
            Vector2 previous = Vector2.zero;
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                float sag = Mathf.Abs(Mathf.Sin(t * Mathf.PI * (2f + row))) * 70f;
                Vector2 p = new Vector2(Mathf.Lerp(-980f, 980f, t), tops[row] - sag);
                if (i > 0)
                {
                    Vector2 mid = (p + previous) * 0.5f;
                    RectTransform cord = NewImage("Cord", stage, null, CozyMenuTheme.InkColor).rectTransform;
                    Anchor(cord, mid.x, mid.y, Vector2.Distance(p, previous) + 2f, 4f);
                    float angle = Mathf.Atan2(p.y - previous.y, p.x - previous.x) * Mathf.Rad2Deg;
                    cord.localRotation = Quaternion.Euler(0f, 0f, angle);

                    RawImage flag = NewRaw("Flag", stage, flagTexture, PartyColors[(i + row * 2) % PartyColors.Length]);
                    Anchor(flag.rectTransform, mid.x, mid.y - 29f, 54f, 58f);
                    flag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle * 0.6f);
                }
                previous = p;
            }
        }
    }

    static Texture2D CreateFlag()
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float half = (y + 0.5f) / n * 0.48f;
                float edge = (half - Mathf.Abs((x + 0.5f) / n - 0.5f)) * n;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edge)));
            }
        t.Apply();
        return t;
    }

    void BuildConfetti()
    {
        for (int i = 0; i < 70; i++)
        {
            RectTransform r = NewImage("Confetti", stage, null, PartyColors[i % PartyColors.Length]).rectTransform;
            Anchor(r, Random.Range(-930f, 930f), 1100f + Random.Range(0f, 1000f), 16f, 11f);
            confetti.Add(r);
            confettiMotion.Add(new Vector3(Random.Range(260f, 420f), Random.Range(0f, 6f), Random.Range(-160f, 160f)));
        }
    }

    RectTransform NewCurtain(string name, float side)
    {
        RawImage image = NewRaw(name, transform, curtainTexture, Color.white);
        image.uvRect = new Rect(0f, 0f, 7f, 1f);
        RectTransform r = image.rectTransform;
        r.anchorMin = new Vector2(side, 0f);
        r.anchorMax = new Vector2(side, 1f);
        r.pivot = new Vector2(side, 0.5f);
        return r;
    }

    float curtainOpenness;
    float CurtainOpenness() => curtainOpenness;

    void SetCurtains(float open)
    {
        curtainOpenness = open;
        // Kapalıyken ortada buluşur, açıkken kenarda toplanmış kalır
        float half = ((RectTransform)transform).rect.width * 0.5f;
        if (half < 1f) half = 960f;
        float width = Mathf.Lerp(half + 2f, 105f, open);
        curtainLeft.sizeDelta = curtainRight.sizeDelta = new Vector2(width, 0f);
    }

    Texture2D CreateCurtain()
    {
        const int w = 64, h = 256;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float fold = 0.5f + 0.5f * Mathf.Cos(x / (float)w * Mathf.PI * 2f);
                float shade = fold > 0.62f ? 1.08f : fold > 0.25f ? 0.86f : 0.64f; // düz tonlar, kesme kâğıt gibi
                Color c = y < 10 ? CozyMenuTheme.AccentColor * Mathf.Min(1f, shade) : CurtainColor * shade;
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    static Texture2D CreateSoftDisc()
    {
        const int n = 128;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, d)));
            }
        t.Apply();
        return t;
    }

    Material Track(Material m)
    {
        materials.Add(m);
        return m;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static RawImage NewRaw(string name, Transform parent, Texture texture, Color color)
    {
        RawImage image = NewRect(name, parent).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.color = color;
        image.raycastTarget = false;
        RectTransform r = image.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
        return image;
    }

    // Ekranın alt ortasına göre yerleştirir
    static void Anchor(RectTransform r, float x, float y, float width, float height)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(width, height);
    }

    static void SetAlpha(Graphic g, float alpha)
    {
        Color c = g.color;
        c.a = alpha;
        g.color = c;
    }
}
