using UnityEngine;

public class InspectableObject : MonoBehaviour
{
    [Header("Obje ve Etkileþim Ayarlarý")]
    public string objectName = "Üç Bacaklý Kara Kedi";
    public string actionVerb = "Sev"; // Ekranda "[E] Üç Bacaklý Kara Kedi - Sev" þeklinde görünür
    public float interactDistance = 3f;

    [Header("Görünürlük Koþulu (Ýsteðe Baðlý)")]
    public int minDay = 1; // Obje kaçýncý günden itibaren aktif olsun?
    public bool requirePumpkinsDelivered = false; // Örn: Çiçek için tikle, teslimattan sonra görünsün
    public bool hideVisualUntilReady = false; // Koþul saðlanana kadar objeyi gizle

    [Header("Ýnceleme / Düþünce Metinleri")]
    [TextArea(2, 4)]
    public string[] inspectLines = new string[]
    {
        "<i>(Üç bacaklý kara kedi bacaklarýna sürtünüp mýrlamaya baþlar.)</i>",
        "<b>Ölüm:</b>\n\n— Hâlâ buradasýn, küçük þey."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isInspecting = false;
    private int currentLine = 0;
    private Renderer[] objectRenderers;
    private Collider[] objectColliders;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;

        objectRenderers = GetComponentsInChildren<Renderer>();
        objectColliders = GetComponentsInChildren<Collider>();

        UpdateVisibility();
    }

    void Update()
    {
        if (hideVisualUntilReady)
            UpdateVisibility();

        if (!IsConditionMet()) return;

        if (isInspecting)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                currentLine++;
                if (currentLine >= inspectLines.Length)
                {
                    isInspecting = false;
                    NPCDialogue.isDialogueActive = false;
                }
            }
            return;
        }

        if (playerTransform == null || NPCDialogue.isDialogueActive) return;

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            isInspecting = true;
            currentLine = 0;
            NPCDialogue.isDialogueActive = true;
        }
    }

    bool IsConditionMet()
    {
        if (GameManager.Instance == null) return true;

        if (GameManager.Instance.currentDay < minDay)
            return false;

        if (requirePumpkinsDelivered && !GameManager.Instance.hasDeliveredPumpkins)
            return false;

        return true;
    }

    void UpdateVisibility()
    {
        bool visible = !hideVisualUntilReady || IsConditionMet();

        foreach (var r in objectRenderers) r.enabled = visible;
        foreach (var c in objectColliders) c.enabled = visible;
    }

    void OnGUI()
    {
        if (isInspecting && inspectLines != null && currentLine < inspectLines.Length)
        {
            GUIStyle dialogStyle = new GUIStyle(GUI.skin.box);
            dialogStyle.fontSize = 18;
            dialogStyle.wordWrap = true;
            dialogStyle.richText = true;
            dialogStyle.alignment = TextAnchor.UpperLeft;
            dialogStyle.normal.textColor = Color.white;
            dialogStyle.padding = new RectOffset(25, 25, 20, 20);

            float width = Screen.width * 0.75f;
            float height = 150f;
            float x = (Screen.width - width) / 2f;
            float y = Screen.height - height - 40f;

            GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
            GUI.Box(new Rect(x, y, width, height), $"{inspectLines[currentLine]}\n\n<size=13><color=#AAAAAA><i>[Sol Týk veya Boþluk ile devam et...]</i></color></size>", dialogStyle);
        }
        else if (isPlayerNear && !NPCDialogue.isDialogueActive && IsConditionMet())
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 280) / 2f, Screen.height - 130, 280, 35), $"<b>[E] {objectName} ({actionVerb})</b>", promptStyle);
        }
    }
}