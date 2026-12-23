using UnityEngine;

public class FarmGrid : MonoBehaviour
{
    public GameObject soilPrefab;

    [Min(1)] public int width = 4;
    [Min(1)] public int height = 4;

    [Min(0.1f)] public float spacing = 0.95f;
    public float tileHeightOffset = 0.1f;
    public bool centerOnTransform = true;
    public bool alignToGround = true;
    public LayerMask groundLayers = ~0;

    void Start()
    {
        CreateGrid();
    }

    void CreateGrid()
    {
        if (soilPrefab == null)
        {
            Debug.LogWarning("[FarmGrid] soilPrefab atanmamış, tarla oluşturulamadı.");
            return;
        }

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < height; z++)
            {
                Vector3 position = GetTileWorldPosition(x, z);
                GameObject tile = Instantiate(soilPrefab, position, Quaternion.identity, transform);
                tile.name = $"SoilTile_{x}_{z}";
            }
        }
    }

    Vector3 GetTileWorldPosition(int x, int z)
    {
        float offsetX = centerOnTransform ? (x - (width - 1) * 0.5f) * spacing : x * spacing;
        float offsetZ = centerOnTransform ? (z - (height - 1) * 0.5f) * spacing : z * spacing;

        Vector3 basePos = transform.position;
        float wx = basePos.x + offsetX;
        float wz = basePos.z + offsetZ;
        float groundY = alignToGround ? SampleGroundY(wx, wz, basePos.y) : basePos.y;

        return new Vector3(wx, groundY + tileHeightOffset, wz);
    }

    float SampleGroundY(float x, float z, float fallbackY)
    {
        Vector3 rayOrigin = new Vector3(x, fallbackY + 5f, z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 20f, groundLayers, QueryTriggerInteraction.Ignore);

        bool found = false;
        float highestY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.GetComponentInParent<SoilTile>() != null) continue;
            if (col.transform.IsChildOf(transform)) continue;

            if (hits[i].point.y > highestY)
            {
                highestY = hits[i].point.y;
                found = true;
            }
        }

        if (found)
            return highestY;

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;

        return fallbackY;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 0.35f, 0.18f, 0.45f);
        DrawGridGizmos(filled: true);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.75f, 0.52f, 0.26f, 0.75f);
        DrawGridGizmos(filled: false);
    }

    void DrawGridGizmos(bool filled)
    {
        if (width <= 0 || height <= 0 || spacing <= 0f) return;

        Vector3 tileSize = new Vector3(Mathf.Min(0.9f, spacing * 0.94f), 0.12f, Mathf.Min(0.9f, spacing * 0.94f));
        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < height; z++)
            {
                float offsetX = centerOnTransform ? (x - (width - 1) * 0.5f) * spacing : x * spacing;
                float offsetZ = centerOnTransform ? (z - (height - 1) * 0.5f) * spacing : z * spacing;
                Vector3 center = new Vector3(
                    transform.position.x + offsetX,
                    transform.position.y + tileHeightOffset * 0.6f,
                    transform.position.z + offsetZ
                );

                if (filled)
                    Gizmos.DrawCube(center, tileSize);
                else
                    Gizmos.DrawWireCube(center, tileSize);
            }
        }
    }
}
