using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Sahnenin NavMesh'i evler, ahır, kuyu ve çitler yerleşmeden önce pişirilmiş: kasabalılar, çiftçi ve kedi
// bunların içinden yol buluyordu. Katı objelerin yeri NavMesh'ten çalışma anında oyulur; sahne dosyasına dokunmaz.
public static class NavObstacles
{
    private const float MaxGroundHeight = 0.35f; // bundan alçak olanlar zemin sayılır
    private const float MaxBase = 0.8f;          // bundan yukarıda başlayanların altından geçilir
    private const float MaxFootprint = 25f;

    public static int Apply(Scene scene)
    {
        int added = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                if (TryCarve(c)) added++;
        return added;
    }

    public static bool TryCarve(Collider c)
    {
        if (c == null || !c.enabled || c.isTrigger || c.GetComponent<NavMeshObstacle>() != null) return false;

        // Yürüyen karakterler ve oyuncu engel sayılmaz
        if (c.GetComponentInParent<NavMeshAgent>(true) != null || c.GetComponentInParent<CharacterMovement>(true) != null ||
            c.GetComponentInParent<Rigidbody>(true) != null || c.GetComponentInParent<SoilTile>(true) != null) return false;

        if (!TryGetLocalBox(c, out Vector3 center, out Vector3 size)) return false;

        // Kapalı objelerde (sonraki günlerin ağaçları) Collider.bounds boştur; sınırlar yerel kutudan hesaplanır
        Bounds b = GeometryUtility.CalculateBounds(BoxCorners(center, size), c.transform.localToWorldMatrix);
        if (b.max.y < MaxGroundHeight || b.min.y > MaxBase) return false;
        if (b.size.x > MaxFootprint || b.size.z > MaxFootprint) return false;

        NavMeshObstacle obstacle = c.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = center;
        obstacle.size = size;
        obstacle.carveOnlyStationary = true;
        obstacle.carving = true;
        return true;
    }

    static Vector3[] BoxCorners(Vector3 center, Vector3 size)
    {
        Vector3[] corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = center + 0.5f * new Vector3((i & 1) == 0 ? -size.x : size.x, (i & 2) == 0 ? -size.y : size.y, (i & 4) == 0 ? -size.z : size.z);
        return corners;
    }

    static bool TryGetLocalBox(Collider c, out Vector3 center, out Vector3 size)
    {
        center = size = Vector3.zero;
        switch (c)
        {
            case BoxCollider box:
                center = box.center;
                size = box.size;
                return true;
            case MeshCollider mesh when mesh.sharedMesh != null:
                center = mesh.sharedMesh.bounds.center;
                size = mesh.sharedMesh.bounds.size;
                return true;
            case CapsuleCollider capsule:
                center = capsule.center;
                size = Vector3.one * capsule.radius * 2f;
                size[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2f);
                return true;
            case SphereCollider sphere:
                center = sphere.center;
                size = Vector3.one * sphere.radius * 2f;
                return true;
        }
        return false;
    }
}
