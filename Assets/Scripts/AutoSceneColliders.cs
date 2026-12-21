using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Playtest: "sahnede her şeyin içinden geçiliyor". Sahnelerde collider'ı unutulmuş büyük
// çevre objelerine (ahır, kulübe, çitler, kayalar, banklar, fener, kuru ağaç, yatak)
// sahne yüklenince otomatik collider ekler. Sahne dosyalarına dokunmaz.
public static class AutoSceneColliders
{
    // Ad içinde geçen parça -> collider türü
    private enum Shape { Mesh, Box, Trunk }

    private static readonly (string token, Shape shape)[] Rules =
    {
        ("Barn", Shape.Mesh),
        ("Cabin", Shape.Mesh),
        ("Border", Shape.Box),
        ("Rock_Medium", Shape.Mesh),
        ("bank", Shape.Box),
        ("deniz_feneri", Shape.Mesh),
        ("Tree_Dry", Shape.Trunk),
        ("Yatak", Shape.Box),
    };

    private const float MinHeight = 0.4f;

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

        foreach (MeshRenderer r in renderers)
        {
            if (r == null) continue;
            if (!TryMatch(r.transform, out Shape shape, out Transform owner)) continue;
            if (HasSolidCollider(owner)) continue;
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
                    r.gameObject.AddComponent<BoxCollider>();
                    break;
                case Shape.Trunk:
                    AddTrunk(r, mf.sharedMesh.bounds);
                    break;
            }
            added++;
        }

        if (added > 0)
            Debug.Log($"[AutoSceneColliders] {scene.name}: {added} objeye collider eklendi.");
        return added;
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

    // Obje (kendisi ya da altındakiler) zaten katı bir collider taşıyorsa dokunma
    static bool HasSolidCollider(Transform owner)
    {
        foreach (Collider c in owner.GetComponentsInChildren<Collider>(true))
        {
            if (c != null && !c.isTrigger) return true;
        }
        return false;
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
