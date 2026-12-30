using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Playtest: "sahnede her şeyin içinden geçiliyor". Sahnelerde collider'ı unutulmuş
// çevre objelerine (ahır, kulübe, çitler, kayalar, banklar, fener, kuru ağaç, yatak,
// sokak lambaları, kuyu) sahne yüklenince otomatik collider ekler. Sahne dosyalarına dokunmaz.
public static class AutoSceneColliders
{
    // Ad içinde geçen parça -> collider türü
    // Column: objenin kendi sınırlarını saran dik kapsül; mevcut (yetersiz) collider'lara bakmadan eklenir
    // ForceBox: mevcut collider'ı yetersiz olan alçak objelere (yemlik) ek kutu
    private enum Shape { Mesh, Box, Trunk, Column, ForceBox }

    private static readonly (string token, Shape shape)[] Rules =
    {
        ("Barn", Shape.Mesh),
        ("Cabin", Shape.Mesh),
        ("Border", Shape.Box),
        ("Rock_Medium", Shape.Mesh),
        ("BridgeRock", Shape.Mesh),
        ("SlitFill", Shape.Mesh),
        ("bank", Shape.Box),
        ("deniz_feneri", Shape.Mesh),
        ("Tree_Dry", Shape.Trunk),
        ("Yatak", Shape.Box),
        ("lamba", Shape.Box),
        ("Well", Shape.Column),
        ("AnimalFeeder", Shape.ForceBox),
        ("Haystack", Shape.Box),
        ("Table", Shape.Box),
        ("Chair", Shape.Box),
        ("Nightstand", Shape.Box),
    };

    // Hayvanlar animasyonlu (skinned) olduğu için kutuları elle: dünya ölçüsünde boyut (en, boy, uzunluk)
    private static readonly (string name, Vector3 size)[] Animals =
    {
        ("Cow_Animated", new Vector3(1.10f, 1.40f, 2.06f)),
        ("Lamb_Animated", new Vector3(0.66f, 0.80f, 0.98f)),
    };

    private const float MinHeight = 0.2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

    public static int Apply(Scene scene)
    {
        if (!scene.IsValid()) return 0;
        int added = 0;
        var renderers = new List<MeshRenderer>();
        foreach (GameObject root in scene.GetRootGameObjects())
            renderers.AddRange(root.GetComponentsInChildren<MeshRenderer>(true));

        HideStackedCopies(renderers);

        foreach (MeshRenderer r in renderers)
        {
            if (r == null || !r.gameObject.activeSelf) continue;
            if (!TryMatch(r.transform, out Shape shape, out Transform owner)) continue;
            if (shape == Shape.Column)
            {
                // Kuyu: sadece objenin kendi ana mesh'ine, bir kez
                if (owner != r.transform) continue;
                if (owner.TryGetComponent(out CapsuleCollider existing) && existing.direction == 1 && existing.height > 2f) continue;
            }
            else if (shape == Shape.ForceBox)
            {
                if (r.GetComponent<BoxCollider>() != null) continue;
            }
            else if (HasSolidCollider(r.transform, owner)) continue;
            if (r.GetComponentInParent<Animator>() != null) continue;
            if (r.bounds.size.y < MinHeight) continue;

            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            switch (shape)
            {
                case Shape.Mesh:
                    if (mf.sharedMesh.isReadable)
                    {
                        MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                    else
                    {
                        BoxCollider box = r.gameObject.AddComponent<BoxCollider>(); // mesh sınırlarına otomatik oturur
                        KeepDoorsOutside(box, scene);
                    }
                    break;
                case Shape.Box:
                case Shape.ForceBox:
                    r.gameObject.AddComponent<BoxCollider>();
                    break;
                case Shape.Trunk:
                    AddTrunk(r, mf.sharedMesh.bounds);
                    break;
                case Shape.Column:
                    AddColumn(r, mf.sharedMesh.bounds);
                    break;
            }
            added++;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Animator animator in root.GetComponentsInChildren<Animator>(true))
                if (TryAddAnimalBox(animator.transform)) added++;

        if (scene.name == "IslandScene") NavObstacles.Apply(scene);

        if (added > 0)
            Debug.Log($"[AutoSceneColliders] {scene.name}: {added} objeye collider eklendi.");
        return added;
    }

    // Kasaba evinde iki komodin tam üst üste duruyor (yüzeyleri titreşiyor): fazlasını gizle
    static void HideStackedCopies(List<MeshRenderer> renderers)
    {
        var seen = new List<MeshRenderer>();
        foreach (MeshRenderer r in renderers)
        {
            if (r == null || !r.name.StartsWith("Nightstand") || !r.gameObject.activeSelf) continue;
            bool copy = false;
            foreach (MeshRenderer other in seen)
                if ((other.transform.position - r.transform.position).sqrMagnitude < 0.0004f) { copy = true; break; }
            if (copy) r.gameObject.SetActive(false);
            else seen.Add(r);
        }
    }

    static bool TryAddAnimalBox(Transform animal)
    {
        foreach (var entry in Animals)
        {
            if (!animal.name.StartsWith(entry.name)) continue;
            if (HasSolidCollider(animal, animal)) return false;

            Vector3 scale = animal.lossyScale;
            Vector3 size = new Vector3(entry.size.x / Mathf.Abs(scale.x), entry.size.y / Mathf.Abs(scale.y), entry.size.z / Mathf.Abs(scale.z));
            BoxCollider box = animal.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.center = new Vector3(0f, size.y * 0.5f, 0f); // pivot ayakların ortasında
            return true;
        }
        return false;
    }

    // Kutu collider kapı/geçiş noktasını yutuyorsa, kapıya en yakın yüzü kapının arkasına çek
    static void KeepDoorsOutside(BoxCollider box, Scene scene)
    {
        var doors = new List<Vector3>();
        foreach (SceneDoor d in Object.FindObjectsByType<SceneDoor>(FindObjectsSortMode.None))
            if (d.gameObject.scene == scene) doors.Add(d.transform.position);
        foreach (ScenePortal p in Object.FindObjectsByType<ScenePortal>(FindObjectsSortMode.None))
            if (p.gameObject.scene == scene) doors.Add(p.transform.position);

        const float margin = 0.5f;
        foreach (Vector3 doorWorld in doors)
        {
            Transform t = box.transform;
            Vector3 local = t.InverseTransformPoint(doorWorld);
            Vector3 min = box.center - box.size * 0.5f;
            Vector3 max = box.center + box.size * 0.5f;
            Vector3 scale = t.lossyScale;
            Vector3 m = new Vector3(margin / Mathf.Max(0.0001f, Mathf.Abs(scale.x)), margin / Mathf.Max(0.0001f, Mathf.Abs(scale.y)), margin / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
            bool inside = local.x > min.x - m.x && local.x < max.x + m.x && local.z > min.z - m.z && local.z < max.z + m.z && local.y > min.y && local.y < max.y;
            if (!inside) continue;

            // Yatay eksenlerde en yakın yüzü bul (dünya ölçüsünde)
            float dxMin = (local.x - min.x) * Mathf.Abs(scale.x), dxMax = (max.x - local.x) * Mathf.Abs(scale.x);
            float dzMin = (local.z - min.z) * Mathf.Abs(scale.z), dzMax = (max.z - local.z) * Mathf.Abs(scale.z);
            float best = Mathf.Min(Mathf.Min(dxMin, dxMax), Mathf.Min(dzMin, dzMax));
            if (best == dxMin) min.x = local.x + m.x;
            else if (best == dxMax) max.x = local.x - m.x;
            else if (best == dzMin) min.z = local.z + m.z;
            else max.z = local.z - m.z;
            if (max.x <= min.x || max.z <= min.z) continue;
            box.center = (min + max) * 0.5f;
            box.size = max - min;
        }
    }

    static bool TryMatch(Transform t, out Shape shape, out Transform owner)
    {
        for (Transform cur = t; cur != null; cur = cur.parent)
        {
            foreach (var rule in Rules)
            {
                if (cur.name.IndexOf(rule.token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    shape = rule.shape;
                    owner = cur;
                    return true;
                }
            }
        }
        shape = Shape.Box;
        owner = null;
        return false;
    }

    // Bu mesh (kendisi, altındakiler ya da owner'a kadar üstündekiler) zaten katı bir collider taşıyorsa dokunma.
    // Owner'ın başka bir çocuğundaki collider bu mesh'i korumaz (ör. iki parçalı kayalar).
    static bool HasSolidCollider(Transform meshTransform, Transform owner)
    {
        foreach (Collider c in meshTransform.GetComponentsInChildren<Collider>(true))
        {
            if (c != null && !c.isTrigger) return true;
        }
        for (Transform cur = meshTransform.parent; cur != null; cur = cur.parent)
        {
            foreach (Collider c in cur.GetComponents<Collider>())
            {
                if (c != null && !c.isTrigger) return true;
            }
            if (cur == owner) break;
        }
        return false;
    }

    // Mesh sınırlarını saran dik kapsül (kuyu gibi yuvarlak objeler)
    static void AddColumn(MeshRenderer r, Bounds meshBounds)
    {
        CapsuleCollider cap = r.gameObject.AddComponent<CapsuleCollider>();
        cap.direction = 1;
        cap.center = meshBounds.center;
        cap.radius = Mathf.Min(meshBounds.extents.x, meshBounds.extents.z);
        cap.height = Mathf.Max(meshBounds.size.y, cap.radius * 2f);
    }

    // Ağaçlarda tüm taç yerine sadece gövde engel olsun
    static void AddTrunk(MeshRenderer r, Bounds meshBounds)
    {
        CapsuleCollider cap = r.gameObject.AddComponent<CapsuleCollider>();
        Vector3 lossy = r.transform.lossyScale;
        float scaleXZ = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z)));
        float scaleY = Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
        cap.direction = 1;
        cap.radius = 0.35f / scaleXZ;
        cap.height = meshBounds.size.y;
        cap.center = new Vector3(meshBounds.center.x, meshBounds.center.y, meshBounds.center.z);
        // Gövde, taç ortasında değil tabanda: kapsülü tabana yakın tut
        float trunkHeight = Mathf.Min(meshBounds.size.y, 2.2f / scaleY);
        cap.height = trunkHeight;
        cap.center = new Vector3(meshBounds.center.x, meshBounds.min.y + trunkHeight * 0.5f, meshBounds.center.z);
    }
}
