using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// IslandScene'in çevre düzenini sahne dosyasına dokunmadan, sahne yüklenince kurar:
//  1) Kuru otların etkileşim noktasını görünen ota taşır, ek kuru otlar koyar
//  2) Eski büyük BrokenFence'i gizler, seçili Border çitlerini kırık + tamir edilebilir yapar
//  3) Yeşerme zeminini (kuru -> yeşil + patika) köprü, kasaba ve fener zeminine uygular
//  4) Köprünün iki yanına mevcut kıyı kayalarından taş dizer
// Eklenenler yalnızca oyun çalışırken görünür.
public static class IslandEnvironmentSetup
{
    private const string TargetScene = "IslandScene";
    private const string TownMaterialPath = "Environment/M_TownGround_StoryBlend";
    private const string TownGroundMaterialName = "M_IslandGroundBlend";

    public const int TotalWeeds = 8;
    public const int MaterialsPerFence = 2;

    // Sahnedeki 3 ota ek olanlar. Çit bölümlerinden ve birbirlerinden uzak dursunlar ki [E] yazıları karışmasın.
    private static readonly Vector3[] ExtraWeeds =
    {
        new Vector3(7.2f, -0.02f, -6.3f),
        new Vector3(-4.6f, -0.02f, -6.4f),
        new Vector3(-9.0f, -0.02f, -5.4f),
        new Vector3(-9.6f, -0.02f, 0.8f),
        new Vector3(17.6f, -0.02f, 6.6f),
    };

    private struct FenceSpot
    {
        public string id;
        public Vector2[] borders; // Border çitlerinin XZ merkezleri
        public Vector3 along;     // Çitin uzandığı eksen
    }

    private static readonly FenceSpot[] Fences =
    {
        new FenceSpot { id = "IslandScene_Fence_South_East", along = Vector3.right,   borders = new[] { new Vector2(17.78f, -7.42f), new Vector2(18.48f, -7.42f) } },
        new FenceSpot { id = "IslandScene_Fence_South_West", along = Vector3.right,   borders = new[] { new Vector2(-1.12f, -7.42f), new Vector2(-0.42f, -7.42f) } },
        new FenceSpot { id = "IslandScene_Fence_East",       along = Vector3.forward, borders = new[] { new Vector2(21.67f, 9.25f),  new Vector2(21.67f, 9.95f) } },
    };

    public static int TotalFences => Fences.Length;

    public static int CountRepairedFences(GameManager gm)
    {
        int n = 0;
        if (gm == null) return 0;
        foreach (FenceSpot f in Fences)
            if (gm.IsObjectRepaired(f.id)) n++;
        return n;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

    static void Apply(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetScene) return;
        if (GameObject.Find("IslandEnvironment (Runtime)") != null) return;

        Transform root = new GameObject("IslandEnvironment (Runtime)").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);

        SetupWeeds(root);
        SetupFences(root);
        SetupGround();
        SetupBridgeRocks(root);
        SetupAnimals(scene);
        SetupTownShore(root);
        SideQuestWorld.Setup(root, SetupProps(root));
    }

    // ---------------------------------------------------------------- Boş alanlar: Resources/Environment/IslandProps
    // Yerleşim prefab'ın içinde; prefab'ı Unity'de açıp objeleri taşımak yeterli.

    static Transform SetupProps(Transform root)
    {
        GameObject prefab = Resources.Load<GameObject>("Environment/IslandProps");
        if (prefab == null) return null;
        GameObject props = Object.Instantiate(prefab, root);
        props.name = prefab.name;
        foreach (Collider c in props.GetComponentsInChildren<Collider>(true)) NavObstacles.TryCarve(c);
        return props.transform;
    }

    // ---------------------------------------------------------------- Kasaba kıyısı: kayaların üstünden denize yürünmesin

    static void SetupTownShore(Transform root)
    {
        Transform shore = new GameObject("TownShoreRails").transform;
        shore.SetParent(root, false);

        const float west = 42.2f, east = 90.9f, south = -23.8f, north = 18.4f;
        const float bridgeSouth = -2.0f, bridgeNorth = 7.3f;   // köprünün kasabaya bağlandığı aralık
        const float pierWest = 66.4f, pierEast = 70.4f;        // deniz fenerine giden yol
        Vector2 light = new Vector2(68.4f, -34.6f);            // fener adacığının merkezi
        const float lightRadius = 3.4f;

        Rail(shore, new Vector2(west, north), new Vector2(east, north));
        Rail(shore, new Vector2(east, north), new Vector2(east, south));
        Rail(shore, new Vector2(west, south), new Vector2(west, bridgeSouth));
        Rail(shore, new Vector2(west, bridgeNorth), new Vector2(west, north));
        Rail(shore, new Vector2(west, south), new Vector2(pierWest, south));
        Rail(shore, new Vector2(pierEast, south), new Vector2(east, south));

        // Fener yolu ve adacığın çevresi (yolun girdiği kuzey ağzı açık kalır)
        float half = (pierEast - pierWest) * 0.5f;
        float mouth = Mathf.Asin(half / lightRadius);
        float mouthZ = light.y + Mathf.Cos(mouth) * lightRadius;
        Rail(shore, new Vector2(pierWest, south), new Vector2(pierWest, mouthZ));
        Rail(shore, new Vector2(pierEast, south), new Vector2(pierEast, mouthZ));

        const int segments = 14;
        Vector2 previous = Vector2.zero;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(mouth, Mathf.PI * 2f - mouth, i / (float)segments);
            Vector2 p = light + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * lightRadius;
            if (i > 0) Rail(shore, previous, p);
            previous = p;
        }

        // Adacığın zemini yassı bir silindir ama kapsül collider'ı görünmez bir kubbe yapıp fenere yaklaşmayı kapatıyordu
        foreach (CapsuleCollider dome in Object.FindObjectsByType<CapsuleCollider>(FindObjectsInactive.Exclude))
        {
            Vector3 c = dome.bounds.center;
            if ((new Vector2(c.x, c.z) - light).sqrMagnitude > 1f || !dome.TryGetComponent(out MeshFilter mf)) continue;
            Renderer visual = dome.GetComponent<Renderer>();
            if (visual == null || dome.bounds.max.y < visual.bounds.max.y + 0.5f) continue;
            dome.enabled = false;
            dome.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
    }

    static void Rail(Transform parent, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        BoxCollider rail = new GameObject("ShoreRail").AddComponent<BoxCollider>();
        rail.transform.SetParent(parent, false);
        rail.transform.SetPositionAndRotation(
            new Vector3((a.x + b.x) * 0.5f, 1f, (a.y + b.y) * 0.5f),
            Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)));
        rail.size = new Vector3(0.2f, 2f, d.magnitude + 0.2f);
    }

    // ---------------------------------------------------------------- Çiftlik hayvanları ("Hayvanlarla Tanış" yan görevi)

    static void SetupAnimals(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Animator animator in go.GetComponentsInChildren<Animator>())
            {
                bool cow = animator.name.StartsWith("Cow_Animated");
                if (!cow && !animator.name.StartsWith("Lamb_Animated")) continue;
                if (animator.GetComponent<InspectableObject>() != null) continue;

                string id = animator.name;
                InspectableObject pet = animator.gameObject.AddComponent<InspectableObject>();
                pet.objectName = cow ? "İnek" : "Kuzu";
                pet.actionVerb = "Sev";
                pet.interactDistance = 2.4f;
                pet.inspectLines = new[]
                {
                    cow ? "<i>(İnek başını uzatır, ılık burnunu eline dokundurur.)</i>"
                        : "<i>(Kuzu önce ürker, sonra yumuşak başını avucuna yaslar.)</i>"
                };
                SideQuestWorld.SetupAnimal(pet, cow, id);
            }
    }

    // ---------------------------------------------------------------- Kuru otlar

    static void SetupWeeds(Transform root)
    {
        ClearableWeed[] weeds = Object.FindObjectsByType<ClearableWeed>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        ClearableWeed template = null;

        foreach (ClearableWeed w in weeds)
        {
            // Kimlik konumdan üretiliyor; taşımadan önce sabitle ki eski kayıtlar geçerli kalsın
            w.weedID = w.GetResolvedID();
            AlignRootToVisual(w.transform);
            // Otların içinden yürünebilsin; trigger olarak kalan collider tıklayarak biçmek için gerekli
            foreach (Collider c in w.GetComponentsInChildren<Collider>(true)) c.isTrigger = true;
            if (template == null) template = w;
        }
        if (template == null) return;

        for (int i = 0; i < ExtraWeeds.Length; i++)
        {
            ClearableWeed copy = Object.Instantiate(template, root);
            copy.name = $"DryWeed_Extra_{i + 1}";
            copy.weedID = $"IslandScene_weed_extra_{i + 1}";
            copy.transform.SetPositionAndRotation(ExtraWeeds[i], Quaternion.Euler(0f, 67f * (i + 1), 0f));
        }
    }

    // Kök obje (etkileşim noktası) görünen otun altına gelsin, ot yerinde kalsın
    static void AlignRootToVisual(Transform weed)
    {
        Renderer visual = null;
        foreach (Renderer r in weed.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.transform != weed) { visual = r; break; }
        if (visual == null) return;

        Vector3 delta = visual.bounds.center - weed.position;
        delta.y = 0f;
        weed.position += delta;
        foreach (Transform child in weed) child.position -= delta;
    }

    // ---------------------------------------------------------------- Kırık çitler

    static void SetupFences(Transform root)
    {
        foreach (RepairableObject old in Object.FindObjectsByType<RepairableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (old.name == "BrokenFence") old.gameObject.SetActive(false);

        var borders = new List<MeshRenderer>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (r.name.StartsWith("Border")) borders.Add(r);

        foreach (FenceSpot spot in Fences)
        {
            var pieces = new List<MeshRenderer>();
            foreach (Vector2 p in spot.borders)
            {
                MeshRenderer found = FindNearest(borders, p, 0.45f);
                if (found != null && !pieces.Contains(found)) pieces.Add(found);
            }
            if (pieces.Count == 0)
            {
                Debug.LogWarning($"[IslandEnvironmentSetup] {spot.id}: yakınında Border çiti bulunamadı.");
                continue;
            }
            BuildFence(root, spot, pieces);
        }
    }

    static MeshRenderer FindNearest(List<MeshRenderer> list, Vector2 xz, float maxDistance)
    {
        MeshRenderer best = null;
        float bestDist = maxDistance;
        foreach (MeshRenderer r in list)
        {
            Vector3 c = r.bounds.center;
            float d = Vector2.Distance(new Vector2(c.x, c.z), xz);
            if (d < bestDist) { bestDist = d; best = r; }
        }
        return best;
    }

    static void BuildFence(Transform root, FenceSpot spot, List<MeshRenderer> pieces)
    {
        Bounds b = pieces[0].bounds;
        foreach (MeshRenderer p in pieces) b.Encapsulate(p.bounds);
        Vector3 basePoint = new Vector3(b.center.x, 0f, b.center.z);

        Transform holder = new GameObject("TamirCit_" + spot.id).transform;
        holder.SetParent(root, false);
        holder.position = basePoint;
        Transform broken = new GameObject("Kirik").transform;
        broken.SetParent(holder, false);
        Transform repaired = new GameObject("Saglam").transform;
        repaired.SetParent(holder, false);

        RepairableObject repair = holder.gameObject.AddComponent<RepairableObject>();
        Vector3 up = Vector3.up;
        for (int i = 0; i < pieces.Count; i++)
        {
            Bounds pb = pieces[i].bounds;
            Vector3 foot = new Vector3(pb.center.x, 0.04f, pb.center.z);

            GameObject copy = Object.Instantiate(pieces[i].gameObject, pieces[i].transform.position, pieces[i].transform.rotation, broken);
            copy.name = "KirikParca";
            foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
            // Biri yana yatmış, diğeri yere devrilmiş
            bool fallen = i % 2 == 1;
            copy.transform.RotateAround(foot, spot.along, fallen ? 82f : -38f);
            copy.transform.RotateAround(foot, up, fallen ? 17f : -8f);
            repair.AddPiece(copy.transform, pieces[i].transform.position, pieces[i].transform.rotation);

            pieces[i].transform.SetParent(repaired, true);
        }

        // Kırıkken de geçişi kapatsın (oyuncu çiftliğin dışına çıkmasın)
        BoxCollider blocker = holder.gameObject.AddComponent<BoxCollider>();
        blocker.center = b.center - basePoint;
        blocker.size = new Vector3(Mathf.Max(b.size.x, 0.25f), b.size.y, Mathf.Max(b.size.z, 0.25f));

        repaired.gameObject.SetActive(false);

        repair.repairID = spot.id;
        repair.displayName = "Kırık Çit";
        repair.brokenVisual = broken.gameObject;
        repair.repairedVisual = repaired.gameObject;
        repair.requiredMaterials = MaterialsPerFence;
        repair.interactRange = 2f;
        repair.hammerHits = 3;
        repair.minRepairDay = 2;
        repair.lockedBeforeDayMessage = "Önce tarlayı toparlayayım, çitlere yarın bakabilirim.";
    }

    // ---------------------------------------------------------------- Yeşerme (köprü, kasaba, fener)

    static void SetupGround()
    {
        Material mat = Resources.Load<Material>(TownMaterialPath);
        if (mat == null)
        {
            Debug.LogWarning($"[IslandEnvironmentSetup] Resources/{TownMaterialPath} bulunamadı.");
            return;
        }

        FarmGroundStoryProgression farm = Object.FindAnyObjectByType<FarmGroundStoryProgression>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.sharedMaterial == null || r.sharedMaterial.name != TownGroundMaterialName) continue;
            r.sharedMaterial = mat;

            FarmGroundStoryProgression p = r.gameObject.AddComponent<FarmGroundStoryProgression>();
            if (farm != null)
            {
                // Çiftlikte ayarlanan gün değerleri burada da geçerli olsun
                p.day1Lush = farm.day1Lush;
                p.day2Lush = farm.day2Lush;
                p.day3Lush = farm.day3Lush;
                p.day4Lush = farm.day4Lush;
                p.postFlowerCinematicLush = farm.postFlowerCinematicLush;
                p.useStoryFlagBonuses = farm.useStoryFlagBonuses;
                p.weedQuestBonus = farm.weedQuestBonus;
                p.pumpkinsDeliveredBonus = farm.pumpkinsDeliveredBonus;
                p.flourArgumentResolvedBonus = farm.flourArgumentResolvedBonus;
                p.carnivalStartedBonus = farm.carnivalStartedBonus;
                p.transitionDuration = farm.transitionDuration;
            }
            p.ApplyImmediateFromCurrentState();
        }
    }

    // ---------------------------------------------------------------- Köprü taşları

    static void SetupBridgeRocks(Transform root)
    {
        Renderer bridge = null;
        foreach (FarmGroundStoryProgression g in Object.FindObjectsByType<FarmGroundStoryProgression>(FindObjectsSortMode.None))
        {
            Renderer r = g.GetComponent<Renderer>();
            // Köprü: çiftlik ile kasaba arasındaki ince, uzun zemin
            if (r != null && r.bounds.size.y < 0.3f && r.bounds.size.x > r.bounds.size.z) { bridge = r; break; }
        }
        if (bridge == null) return;

        // Çiftlik kıyısındaki kayalar statik batch'e girmiyor, kopyalanabilir
        var templates = new List<Transform>();
        GameObject source = GameObject.Find("FarmPerimeterRocks");
        if (source != null)
        {
            foreach (string kind in new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" })
                foreach (Transform t in source.transform)
                    if (t.name.StartsWith(kind)) { templates.Add(t); break; }
        }
        if (templates.Count == 0) return;

        Transform holder = new GameObject("BridgeRocks").transform;
        holder.SetParent(root, false);

        Bounds b = bridge.bounds;
        const float cornerMargin = 3.0f; // uçlarda kıyı kayaları zaten var
        const float spacing = 1.75f;
        int count = Mathf.Max(2, Mathf.RoundToInt((b.size.x - cornerMargin * 2f) / spacing) + 1);
        float step = (b.size.x - cornerMargin * 2f) / (count - 1);
        var rng = new System.Random(20261222); // her açılışta aynı dizilim

        for (int side = -1; side <= 1; side += 2)
        {
            float edge = side < 0 ? b.min.z : b.max.z;

            // Taşların arasından denize yürünmesin: kenar boyunca görünmez korkuluk
            BoxCollider rail = new GameObject("BridgeRail").AddComponent<BoxCollider>();
            rail.transform.SetParent(holder, false);
            rail.transform.position = new Vector3(b.center.x, 1f, edge + side * 0.1f);
            rail.size = new Vector3(b.size.x - 1.2f, 2f, 0.2f);
        }

        // Sahnede kalıcı BridgeRocks varsa yalnızca korkulukları kur, taşları çiftleme
        if (GameObject.Find("BridgeRocks") != null) return;

        for (int side = -1; side <= 1; side += 2)
        {
            float edge = side < 0 ? b.min.z : b.max.z;

            for (int i = 0; i < count; i++)
            {
                Transform src = templates[(i + (side > 0 ? 1 : 0)) % templates.Count];
                Transform rock = Object.Instantiate(src, holder);
                rock.name = $"{src.name.Substring(0, 13)}_Bridge_{(side < 0 ? "S" : "N")}_{i + 1:00}";
                rock.rotation = Quaternion.Euler(Range(rng, -3f, 3f), Range(rng, 0f, 360f), Range(rng, -3f, 3f));
                rock.localScale = src.lossyScale * Range(rng, 0.86f, 1.06f);

                // Pivot yerine görünen merkeze göre yerleştir
                Vector3 target = new Vector3(
                    b.min.x + cornerMargin + step * i + Range(rng, -0.25f, 0.25f),
                    Range(rng, -1.0f, -0.75f),
                    edge + side * Range(rng, 1.0f, 1.35f));
                rock.position += target - rock.GetComponentInChildren<Renderer>().bounds.center;
            }
        }
    }

    static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
}
