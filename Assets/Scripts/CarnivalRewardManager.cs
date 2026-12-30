using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 4. gün Hasat Karnavalı mini-oyun ödülleri, Küçük Kız'a hediye etme verisi,
// yumuşak altın parıltı VFX'i ve verilen hediyelerin görsel hatıra prop'larını yönetir.
// Sahne dosyasına dokunmadan IslandScene açılışında kurulur; kayıttan dönünce de senkronize kalır.
public class CarnivalRewardManager : MonoBehaviour
{
    public const string DuckShootingId = "duck_shooting";
    public const string RingTossId = "ring_toss";
    public const string WhackAMoleId = "whack_a_mole";

    public const int AppearDay = 4;

    public class RewardDefinition
    {
        public string id;
        public string displayName;
        public string minigameLabel;
        public string[] giftDialogueLines;
    }

    public static readonly RewardDefinition[] AllRewards =
    {
        new RewardDefinition
        {
            id = DuckShootingId,
            displayName = "Çiçek Tacı",
            minigameLabel = "Ördek Vurma",
            giftDialogueLines = new[]
            {
                "<b>Ölüm:</b>\n\n— <i>(Eğilip ördek poligonundan kazandığı çiçek tacını uzatır)</i> Bu tacı senin için kazandım. Artık solmuş yapraklar değil, taze çiçekler yakışır sana.",
                "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Tacı başına koyup sevinçle güler)</i> Gerçekten benim mi?! Annem haklıymış… Sen korkulacak biri değilmişsin, hayatı koruyan bir dostmuşsun!",
                "<b>Anne:</b>\n\n— O çiçekler kızımın yüzüne yeniden renk getirdi. Teşekkür ederiz."
            }
        },
        new RewardDefinition
        {
            id = RingTossId,
            displayName = "Balkabağı Feneri",
            minigameLabel = "Halka Atma",
            giftDialogueLines = new[]
            {
                "<b>Ölüm:</b>\n\n— <i>(Halka standından kazandığı sıcak ışıklı balkabağı fenerini uzatır)</i> Geceleri yolunu aydınlatsın diye… Artık karanlıktan korkmana gerek yok.",
                "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Fenerin turuncu ışığına hayranlıkla bakar)</i> İçinde güneş saklı gibi! Hasta olduğum gecelerde hep böyle sıcak bir ışık hayal ederdim.",
                "<b>Ölüm:</b>\n\n— <i>(Usulca başını sallar)</i> Bazı ışıklar hiç sönmesin diye buradayım."
            }
        },
        new RewardDefinition
        {
            id = WhackAMoleId,
            displayName = "Renkli Karnaval Kurdelesi",
            minigameLabel = "Köstebek Vurma",
            giftDialogueLines = new[]
            {
                "<b>Ölüm:</b>\n\n— <i>(Köstebek tezgâhından kazandığı renkli karnaval kurdelesini avucuna bırakır)</i> Rüzgârla yarışırken bu kurdele de seninle uçsun.",
                "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Kurdeleyi havada sallayarak döner)</i> Bak! Koştukça bütün meydan renkleniyor! Artık hiç yorulmadan oynayabiliyorum!",
                "<b>Anne:</b>\n\n— Onu yeniden böyle gülerken görmek, bu adadaki en güzel mucize."
            }
        }
    };

    public static readonly string[] AllGiftsCompletedBonusLines =
    {
        "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Üç hediyeyi de yan yana dizip gözleri parlayarak sana döner)</i> Çiçek tacım, fenerim, kurdelem… Hepsini ömrüm boyunca saklayacağım! İyi ki bizimle kaldın!",
        "<b>Anne:</b>\n\n— Herkes ölümün yalnızca aldığını sanır. Oysa sen bize yarını geri verdin.",
        "<b>Ölüm:</b>\n\n— <i>(Hafifçe gülümser)</i> Yaşama tutunmayı sizden öğrendim. Bu karnavalı hiç unutmayacağım."
    };

    public static int TotalRewardCount => AllRewards.Length;

    private static CarnivalRewardManager instance;
    private static readonly Queue<string> PendingNotifications = new Queue<string>();
    private static Texture2D cachedSparkleTex;
    private static Material cachedSparkleMat;
    private static GameObject cachedSparklePrefab;
    private static bool searchedSparklePrefab;

    // Anne'nin durduğu yerin (59.9, -0.02, 5.5) hemen yanında küçük bir hatıra sehpası
    private static readonly Vector3 KeepsakeStandPos = new Vector3(60.75f, -0.02f, 5.65f);

    private Transform keepsakeRoot;
    private readonly Dictionary<string, GameObject> keepsakeProps = new Dictionary<string, GameObject>();
    private int lastSyncedGiftedMask = -1;
    private bool lastSyncedDayVisible = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        PendingNotifications.Clear();
        cachedSparkleTex = null;
        cachedSparkleMat = null;
        cachedSparklePrefab = null;
        searchedSparklePrefab = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureForScene(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureForScene(scene);

    static void EnsureForScene(Scene scene)
    {
        if (!scene.IsValid() || scene.name != "IslandScene") return;
        if (instance != null) return;

        CarnivalRewardManager existing = FindAnyObjectByType<CarnivalRewardManager>();
        if (existing != null)
        {
            instance = existing;
            return;
        }

        GameObject host = new GameObject("CarnivalRewardManager (Runtime)");
        SceneManager.MoveGameObjectToScene(host, scene);
        instance = host.AddComponent<CarnivalRewardManager>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        BuildKeepsakeDisplay();
        RefreshKeepsakes(force: true);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        FlushPendingNotifications();
        RefreshKeepsakes(force: false);
    }

    // ---------------------------------------------------------------- Sorgular

    public static RewardDefinition GetDefinition(string rewardId)
    {
        if (string.IsNullOrEmpty(rewardId)) return null;
        for (int i = 0; i < AllRewards.Length; i++)
        {
            if (AllRewards[i].id == rewardId) return AllRewards[i];
        }
        return null;
    }

    public static bool IsRewardEarned(string rewardId)
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.earnedCarnivalRewards != null && gm.earnedCarnivalRewards.Contains(rewardId);
    }

    public static bool IsRewardGifted(string rewardId)
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.giftedCarnivalRewards != null && gm.giftedCarnivalRewards.Contains(rewardId);
    }

    public static int GetEarnedCount()
    {
        int count = 0;
        for (int i = 0; i < AllRewards.Length; i++)
        {
            if (IsRewardEarned(AllRewards[i].id)) count++;
        }
        return count;
    }

    public static int GetGiftedCount()
    {
        int count = 0;
        for (int i = 0; i < AllRewards.Length; i++)
        {
            if (IsRewardGifted(AllRewards[i].id)) count++;
        }
        return count;
    }

    public static RewardDefinition GetNextUngiftedReward()
    {
        for (int i = 0; i < AllRewards.Length; i++)
        {
            string id = AllRewards[i].id;
            if (IsRewardEarned(id) && !IsRewardGifted(id))
            {
                return AllRewards[i];
            }
        }
        return null;
    }

    public static bool HasUngiftedRewards() => GetNextUngiftedReward() != null;

    // ---------------------------------------------------------------- Ödül Kazanma

    public static bool TryAwardMinigameReward(string rewardId)
    {
        RewardDefinition def = GetDefinition(rewardId);
        if (def == null) return false;

        GameManager gm = GameManager.EnsureInstance();
        if (gm.earnedCarnivalRewards == null) gm.earnedCarnivalRewards = new List<string>();
        if (gm.earnedCarnivalRewards.Contains(rewardId)) return false;

        gm.earnedCarnivalRewards.Add(rewardId);
        PlayRewardChime();

        string msg = $"Ödül Kazandın: {def.displayName} — Küçük Kız buna çok sevinecek!";
        if (CanNotifyImmediately())
        {
            CozyHUDManager.Notify(msg, 3.8f);
        }
        else
        {
            PendingNotifications.Enqueue(msg);
        }

        return true;
    }

    // ---------------------------------------------------------------- Hediye Verme

    public static bool MarkRewardGifted(string rewardId, Vector3 sparkleWorldPos)
    {
        RewardDefinition def = GetDefinition(rewardId);
        if (def == null) return false;

        GameManager gm = GameManager.EnsureInstance();
        if (gm.earnedCarnivalRewards == null) gm.earnedCarnivalRewards = new List<string>();
        if (gm.giftedCarnivalRewards == null) gm.giftedCarnivalRewards = new List<string>();

        if (!gm.earnedCarnivalRewards.Contains(rewardId))
            gm.earnedCarnivalRewards.Add(rewardId);

        if (gm.giftedCarnivalRewards.Contains(rewardId)) return false;

        gm.giftedCarnivalRewards.Add(rewardId);
        SpawnGiftSparkle(sparkleWorldPos);
        PlayGiftSparkleSound();

        if (instance != null)
        {
            instance.RefreshKeepsakes(force: true);
        }

        if (GetGiftedCount() >= TotalRewardCount)
        {
            CozyHUDManager.CelebrateQuest("Tüm karnaval ödülleri Küçük Kız'a hediye edildi!", CropType.None);
        }
        else
        {
            CozyHUDManager.Notify($"Küçük Kız'a hediye edildi: {def.displayName} ({GetGiftedCount()}/{TotalRewardCount})", 3.2f);
        }

        return true;
    }

    public static string[] BuildGiftDialogueLines(RewardDefinition reward, out bool isFinalGift)
    {
        isFinalGift = false;
        if (reward == null) return null;

        int giftedAfterThis = GetGiftedCount() + (IsRewardGifted(reward.id) ? 0 : 1);
        isFinalGift = giftedAfterThis >= TotalRewardCount;

        if (!isFinalGift)
        {
            return reward.giftDialogueLines;
        }

        List<string> combined = new List<string>(reward.giftDialogueLines);
        combined.AddRange(AllGiftsCompletedBonusLines);
        return combined.ToArray();
    }

    // ---------------------------------------------------------------- Bildirim & Ses

    static bool CanNotifyImmediately()
    {
        return CozyHUDManager.Instance != null
            && CozyHUDManager.Instance.gameObject.activeInHierarchy
            && !DuckShootingManager.IsAnyActive
            && !RingTossManager.IsAnyActive
            && !WhackAMoleManager.IsAnyActive;
    }

    static void FlushPendingNotifications()
    {
        if (PendingNotifications.Count == 0) return;
        if (!CanNotifyImmediately()) return;

        string next = PendingNotifications.Dequeue();
        CozyHUDManager.Notify(next, 3.8f);
    }

    static void PlayRewardChime()
    {
        FarmAudioManager audio = FarmAudioManager.Instance ?? FarmAudioManager.EnsureInstance();
        if (audio == null) return;
        if (audio.questCompleteClip != null) audio.PlayQuestComplete();
        else if (audio.flowerBloomClip != null) audio.PlayFlowerBloom();
    }

    static void PlayGiftSparkleSound()
    {
        FarmAudioManager audio = FarmAudioManager.Instance ?? FarmAudioManager.EnsureInstance();
        if (audio == null) return;
        if (audio.flowerBloomClip != null) audio.PlayFlowerBloom();
        else if (audio.questCompleteClip != null) audio.PlayQuestComplete();
    }

    // ---------------------------------------------------------------- Altın Parıltı VFX (PF_GiftSparkle)

    public static GameObject SpawnGiftSparkle(Vector3 worldPos)
    {
        if (!searchedSparklePrefab)
        {
            searchedSparklePrefab = true;
            cachedSparklePrefab = Resources.Load<GameObject>("VFX/PF_GiftSparkle");
        }

        Vector3 spawnPos = worldPos + Vector3.up * 0.85f;
        GameObject vfx;

        if (cachedSparklePrefab != null)
        {
            vfx = Instantiate(cachedSparklePrefab, spawnPos, Quaternion.identity);
            vfx.name = "PF_GiftSparkle (Instance)";
            ParticleSystem ps = vfx.GetComponentInChildren<ParticleSystem>(true);
            if (ps != null) ps.Play(true);
            Destroy(vfx, 3.5f);
            return vfx;
        }

        vfx = new GameObject("PF_GiftSparkle (Runtime)");
        vfx.transform.position = spawnPos;
        ConfigureGiftSparkleParticleSystem(vfx);
        Destroy(vfx, 3.5f);
        return vfx;
    }

    public static void ConfigureGiftSparkleParticleSystem(GameObject go)
    {
        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null) ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1.4f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
        main.gravityModifier = -0.14f;
        main.maxParticles = 48;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.00f, 0.90f, 0.45f, 0.95f),
            new Color(1.00f, 0.76f, 0.34f, 0.95f)
        );

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.00f, 18),
            new ParticleSystem.Burst(0.22f, 12),
            new ParticleSystem.Burst(0.48f, 8)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.22f;
        noise.frequency = 0.9f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0.0f, 0.2f),
            new Keyframe(0.2f, 1.15f),
            new Keyframe(0.7f, 0.85f),
            new Keyframe(1.0f, 0.0f)
        ));

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.97f, 0.78f), 0f),
                new GradientColorKey(new Color(1f, 0.84f, 0.38f), 0.55f),
                new GradientColorKey(new Color(1f, 0.68f, 0.30f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.14f),
                new GradientAlphaKey(0.88f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLife.color = grad;

        var psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = GetSparkleMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        ps.Play();
    }

    public static Texture2D GetSoftSparkleTexture()
    {
        if (cachedSparkleTex != null) return cachedSparkleTex;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "GiftSparkle_SoftStar";
        tex.wrapMode = TextureWrapMode.Clamp;

        float center = (size - 1) * 0.5f;
        float invRadius = 1f / center;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) * invRadius;
                float dy = (y - center) * invRadius;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                // Yumuşak ışıltılı çekirdek + ince 4 köşeli yıldız (siyah kenarsız tam beyaz RGB, yumuşak alpha)
                float glow = Mathf.Clamp01(1f - dist);
                glow = glow * glow;

                float starH = Mathf.Clamp01(1f - Mathf.Abs(dy) * 5.2f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                float starV = Mathf.Clamp01(1f - Mathf.Abs(dx) * 5.2f) * Mathf.Clamp01(1f - Mathf.Abs(dy));
                float star = Mathf.Max(starH, starV) * 0.85f;

                float alpha = Mathf.Clamp01(Mathf.Max(glow, star));
                alpha *= Mathf.Clamp01((1f - dist) * 2.5f); // kenarlarda kesin 0 alpha
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        cachedSparkleTex = tex;
        return tex;
    }

    public static Material GetSparkleMaterial()
    {
        if (cachedSparkleMat == null)
        {
            cachedSparkleMat = AnimalCareVFX.CreateParticleMaterial(GetSoftSparkleTexture());
            cachedSparkleMat.name = "Runtime_GiftSparkleMat";
        }
        return cachedSparkleMat;
    }

    // ---------------------------------------------------------------- Görsel Hatıra Prop'ları

    void BuildKeepsakeDisplay()
    {
        if (keepsakeRoot != null) return;

        keepsakeRoot = new GameObject("GirlGiftKeepsakes").transform;
        keepsakeRoot.SetParent(transform, false);
        keepsakeRoot.position = KeepsakeStandPos;
        keepsakeRoot.rotation = Quaternion.Euler(0f, -22f, 0f);

        // Küçük ahşap hatıra taburesi (en az 1 hediye verildiğinde görünür)
        Material woodMat = CreateLitMaterial("KeepsakeWood", new Color(0.46f, 0.30f, 0.17f));
        GameObject top = CreatePropPrimitive(PrimitiveType.Cube, "TableTop", keepsakeRoot, new Vector3(0f, 0.52f, 0f), new Vector3(0.95f, 0.06f, 0.44f), woodMat);
        top.transform.localRotation = Quaternion.identity;

        Vector3[] legOffsets =
        {
            new Vector3(-0.38f, 0.25f, -0.15f),
            new Vector3( 0.38f, 0.25f, -0.15f),
            new Vector3(-0.38f, 0.25f,  0.15f),
            new Vector3( 0.38f, 0.25f,  0.15f)
        };
        for (int i = 0; i < legOffsets.Length; i++)
        {
            CreatePropPrimitive(PrimitiveType.Cube, "Leg_" + i, keepsakeRoot, legOffsets[i], new Vector3(0.06f, 0.50f, 0.06f), woodMat);
        }

        // 1. Çiçek Tacı (Ördek Vurma ödülü)
        keepsakeProps[DuckShootingId] = BuildFlowerCrownProp(keepsakeRoot, new Vector3(-0.28f, 0.56f, 0f));

        // 2. Balkabağı Feneri (Halka Atma ödülü)
        keepsakeProps[RingTossId] = BuildPumpkinLanternProp(keepsakeRoot, new Vector3(0.00f, 0.55f, 0f));

        // 3. Renkli Karnaval Kurdelesi (Köstebek Vurma ödülü)
        keepsakeProps[WhackAMoleId] = BuildRibbonBundleProp(keepsakeRoot, new Vector3(0.28f, 0.56f, 0f));
    }

    GameObject BuildFlowerCrownProp(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("Keepsake_FlowerCrown");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material leafMat = CreateLitMaterial("CrownLeaf", new Color(0.24f, 0.58f, 0.26f));
        Material[] petalMats =
        {
            CreateLitMaterial("PetalPink", new Color(0.96f, 0.52f, 0.64f)),
            CreateLitMaterial("PetalGold", new Color(0.99f, 0.84f, 0.28f)),
            CreateLitMaterial("PetalCream", new Color(0.98f, 0.94f, 0.82f))
        };

        const int petals = 8;
        const float radius = 0.095f;
        for (int i = 0; i < petals; i++)
        {
            float ang = (i / (float)petals) * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Cos(ang) * radius, 0.03f, Mathf.Sin(ang) * radius);
            CreatePropPrimitive(PrimitiveType.Sphere, "Leaf_" + i, root.transform, p + Vector3.down * 0.012f, Vector3.one * 0.042f, leafMat);
            CreatePropPrimitive(PrimitiveType.Sphere, "Flower_" + i, root.transform, p + Vector3.up * 0.014f, Vector3.one * 0.048f, petalMats[i % petalMats.Length]);
        }

        return root;
    }

    GameObject BuildPumpkinLanternProp(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("Keepsake_PumpkinLantern");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material pumpkinMat = CreateLitMaterial("LanternPumpkin", new Color(0.95f, 0.48f, 0.12f), new Color(0.45f, 0.18f, 0.02f));
        Material stemMat = CreateLitMaterial("LanternStem", new Color(0.24f, 0.42f, 0.18f));

        CreatePropPrimitive(PrimitiveType.Sphere, "Body", root.transform, new Vector3(0f, 0.095f, 0f), new Vector3(0.20f, 0.17f, 0.20f), pumpkinMat);
        CreatePropPrimitive(PrimitiveType.Cylinder, "Stem", root.transform, new Vector3(0f, 0.19f, 0f), new Vector3(0.03f, 0.035f, 0.03f), stemMat);

        GameObject lightGo = new GameObject("LanternGlow");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.16f, 0f);
        Light glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.72f, 0.30f);
        glow.intensity = 1.4f;
        glow.range = 2.6f;
        glow.shadows = LightShadows.None;

        return root;
    }

    GameObject BuildRibbonBundleProp(Transform parent, Vector3 localPos)
    {
        GameObject root = new GameObject("Keepsake_CarnivalRibbon");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;

        Material[] mats =
        {
            CreateLitMaterial("RibbonRed", new Color(0.92f, 0.26f, 0.28f)),
            CreateLitMaterial("RibbonGold", new Color(0.98f, 0.78f, 0.22f)),
            CreateLitMaterial("RibbonTeal", new Color(0.22f, 0.72f, 0.68f))
        };

        for (int i = 0; i < 3; i++)
        {
            GameObject strip = CreatePropPrimitive(
                PrimitiveType.Cube,
                "Ribbon_" + i,
                root.transform,
                new Vector3((i - 1) * 0.045f, 0.045f + i * 0.012f, 0f),
                new Vector3(0.032f, 0.012f, 0.22f),
                mats[i]
            );
            strip.transform.localRotation = Quaternion.Euler(0f, (i - 1) * 18f, (i - 1) * 8f);
        }

        CreatePropPrimitive(PrimitiveType.Sphere, "Knot", root.transform, new Vector3(0f, 0.055f, 0f), Vector3.one * 0.055f, mats[1]);
        return root;
    }

    static GameObject CreatePropPrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;

        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        return go;
    }

    static Material CreateLitMaterial(string name, Color baseColor, Color emission = default)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        mat.name = name;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (emission != default && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        return mat;
    }

    void RefreshKeepsakes(bool force)
    {
        if (keepsakeRoot == null) return;

        GameManager gm = GameManager.Instance;
        bool isDay4 = gm != null && gm.currentDay >= AppearDay;

        int mask = 0;
        for (int i = 0; i < AllRewards.Length; i++)
        {
            if (IsRewardGifted(AllRewards[i].id)) mask |= (1 << i);
        }

        if (!force && mask == lastSyncedGiftedMask && isDay4 == lastSyncedDayVisible) return;
        lastSyncedGiftedMask = mask;
        lastSyncedDayVisible = isDay4;

        bool anyGifted = isDay4 && mask != 0;
        keepsakeRoot.gameObject.SetActive(anyGifted);
        if (!anyGifted) return;

        for (int i = 0; i < AllRewards.Length; i++)
        {
            string id = AllRewards[i].id;
            if (keepsakeProps.TryGetValue(id, out GameObject prop) && prop != null)
            {
                prop.SetActive((mask & (1 << i)) != 0);
            }
        }
    }
}
