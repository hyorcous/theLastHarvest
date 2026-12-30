using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Sıradaki görev hedefinin üstünde duran, hedef ekran dışındaysa kenardan yön gösteren işaret
public class ObjectiveMarker : MonoBehaviour
{
    const float NearDistance = 3.5f;      // Bu mesafede zaten [E] ipucu görünür
    const float FieldNearDistance = 7f;
    const float SearchInterval = 0.5f;

    private RectTransform root;
    private RectTransform marker;
    private CanvasGroup group;
    private RectTransform arrow;
    private Text distanceText;

    private Transform player;
    private Transform target;
    private Vector3 targetPoint;
    private bool hasTarget;
    private float nearDistance;
    private float searchTimer;

    public static ObjectiveMarker Create(RectTransform parent)
    {
        GameObject obj = new GameObject("ObjectiveMarker", typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        ObjectiveMarker result = obj.AddComponent<ObjectiveMarker>();
        result.Build(parent);
        return result;
    }

    void Build(RectTransform parent)
    {
        root = parent;
        marker = (RectTransform)transform;
        marker.sizeDelta = new Vector2(64f, 64f);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        Image arrowImage = CozyMenuTheme.CreateImage(marker, "Arrow", CreateArrowSprite(), Color.white);
        arrow = arrowImage.rectTransform;
        arrow.sizeDelta = new Vector2(58f, 58f);

        distanceText = CozyMenuTheme.CreateText(marker, "", 22, TextAnchor.MiddleCenter, CozyMenuTheme.TextColor);
        distanceText.rectTransform.sizeDelta = new Vector2(120f, 28f);
        Outline outline = distanceText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.75f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    void OnEnable()
    {
        searchTimer = 0f;
        hasTarget = false;
        if (group != null) group.alpha = 0f;
    }

    // Kamera hareketinden sonra çalışsın diye LateUpdate
    void LateUpdate()
    {
        searchTimer -= Time.unscaledDeltaTime;
        if (searchTimer <= 0f)
        {
            searchTimer = SearchInterval;
            FindTarget();
        }

        Camera cam = Camera.main;
        bool visible = hasTarget && player != null && cam != null
            && (CozyHUDManager.Instance == null || CozyHUDManager.Instance.showObjectiveLine);

        if (visible)
        {
            Vector3 point = target != null ? target.position : targetPoint;
            Vector3 offset = point - player.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            visible = distance > nearDistance;
            if (visible)
            {
                distanceText.text = $"{Mathf.RoundToInt(distance)} m";
                PlaceOnScreen(cam, point + Vector3.up * 2.4f);
            }
        }

        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 4f);
    }

    void PlaceOnScreen(Camera cam, Vector3 worldPoint)
    {
        Vector2 size = root.rect.size;
        if (size.x < 1f || size.y < 1f) return;

        Vector3 view = cam.WorldToViewportPoint(worldPoint);
        // Üstte görev satırı, altta alet kutuları için boşluk
        Rect area = Rect.MinMaxRect(90f, 210f, size.x - 90f, size.y - 130f);
        Vector2 point = new Vector2(view.x * size.x, view.y * size.y);
        bool behind = view.z <= 0f;

        float bob = Mathf.Sin(Time.unscaledTime * 3.5f) * 5f;
        if (!behind && area.Contains(point))
        {
            arrow.localRotation = Quaternion.identity;
            arrow.anchoredPosition = new Vector2(0f, bob);
            distanceText.rectTransform.anchoredPosition = new Vector2(0f, 46f);
        }
        else
        {
            Vector2 direction = point - area.center;
            if (behind) direction = -direction;
            if (direction.sqrMagnitude < 1f) direction = Vector2.down;

            float scaleX = Mathf.Abs(direction.x) > 0.01f ? area.width * 0.5f / Mathf.Abs(direction.x) : float.MaxValue;
            float scaleY = Mathf.Abs(direction.y) > 0.01f ? area.height * 0.5f / Mathf.Abs(direction.y) : float.MaxValue;
            point = area.center + direction * Mathf.Min(scaleX, scaleY);

            // Ok çizimi aşağı bakar
            direction.Normalize();
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
            arrow.anchoredPosition = direction * bob;
            distanceText.rectTransform.anchoredPosition = -direction * (46f + 20f * Mathf.Abs(direction.x));
        }

        marker.anchorMin = marker.anchorMax = new Vector2(point.x / size.x, point.y / size.y);
        marker.anchoredPosition = Vector2.zero;
    }

    void FindTarget()
    {
        target = null;
        hasTarget = false;
        nearDistance = NearDistance;
        if (GameManager.Instance == null) return;

        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            player = playerObj != null ? playerObj.transform : null;
        }

        ObjectiveTarget objective = GameManager.Instance.GetCurrentObjectiveTarget();
        switch (objective)
        {
            case ObjectiveTarget.None:
                if (NightTownGuideController.IsGuideActive && NightTownGuideController.ActiveGuideTarget != null)
                {
                    target = NightTownGuideController.ActiveGuideTarget;
                    nearDistance = 8f;
                    hasTarget = true;
                }
                return;
            case ObjectiveTarget.Field:
                if (FindField()) return;
                break;
            case ObjectiveTarget.Keeper:
                target = Find<NPCDialogue>();
                break;
            case ObjectiveTarget.Mother:
                target = Find<DeliveryNPC>();
                if (target == null) target = Find<MotherHouseNPC>();
                if (target == null) target = FindDoor("HouseInteriorScene");
                break;
            case ObjectiveTarget.FlourArgument:
                target = Find<FlourArgumentNPC>();
                break;
            case ObjectiveTarget.Carnival:
                target = Find<CarnivalManager>();
                break;
            case ObjectiveTarget.Bed:
                target = Find<SleepBed>();
                if (target == null) target = FindDoor("PlayerRoomScene");
                break;
        }

        // Hedef bu sahnede değilse çıkışı göster
        if (target == null) target = FindDoor("IslandScene");
        if (target == null) target = Find<ScenePortal>();
        hasTarget = target != null;
    }

    bool FindField()
    {
        if (SoilTile.allTiles == null) return false;

        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (SoilTile tile in SoilTile.allTiles)
        {
            if (tile == null) continue;
            sum += tile.transform.position;
            count++;
        }
        if (count == 0) return false;

        targetPoint = sum / count;
        nearDistance = FieldNearDistance;
        hasTarget = true;
        return true;
    }

    static Transform Find<T>() where T : MonoBehaviour
    {
        T found = FindAnyObjectByType<T>();
        return found != null ? found.transform : null;
    }

    static Transform FindDoor(string targetScene)
    {
        if (SceneManager.GetActiveScene().name == targetScene) return null;
        foreach (SceneDoor door in FindObjectsByType<SceneDoor>(FindObjectsInactive.Exclude))
        {
            if (door.targetSceneName == targetScene) return door.transform;
        }
        return null;
    }

    // Mürekkep çizgili, altın renkli, aşağı bakan yuvarlak köşeli üçgen
    static Sprite CreateArrowSprite()
    {
        const int size = 128;
        const float radius = 12f;
        const float outline = 8f;
        Vector2 a = new Vector2(30f, 92f);
        Vector2 b = new Vector2(98f, 92f);
        Vector2 c = new Vector2(64f, 30f);

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float edge = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
                bool inside = Cross(a, b, p) <= 0f && Cross(b, c, p) <= 0f && Cross(c, a, p) <= 0f;
                float dist = (inside ? -edge : edge) - radius;

                Color color = Color.Lerp(CozyMenuTheme.AccentColor, CozyMenuTheme.InkColor, Mathf.Clamp01(dist + 0.5f));
                color.a = Mathf.Clamp01(outline + 0.5f - dist);
                pixels[y * size + x] = color;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static float Cross(Vector2 a, Vector2 b, Vector2 p)
    {
        return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return Vector2.Distance(p, a + (b - a) * t);
    }
}
