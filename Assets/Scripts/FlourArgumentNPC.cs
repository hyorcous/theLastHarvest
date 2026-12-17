using UnityEngine;

public class FlourArgumentNPC : MonoBehaviour
{
    [Header("Görünme Günü Ayarı")]
    public int appearOnDay = 3;
    [Tooltip("4. gün karnaval için bu karakterleri farklı yere koyacaksan işaretle")]
    public bool hideOnDay4 = false;

    [Header("Etkileşim Ayarları")]
    public string npcGroupName = "Tartışan Kasabalılar";
    public float interactDistance = 3.5f;
    public int requiredWheatCount = 3;

    [Header("Görev Öncesi (Tartışma)")]
    [TextArea(2, 4)]
    public string[] arguingLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— O çuvaldaki son un! Çarşıda tek parça ekmek kalmadı, bana bırakmak zorundasın.",
        "<b>Kasabalı:</b>\n\n— Benim evde üç boğaz bekliyor! Parasını verdim, o unu bırakmam.",
        "<b>Fırıncı:</b>\n\n— Bencil olma, fırını yakamazsam yarın herkes aç kalacak!"
    };

    [Header("Buğday Teslimatı (Çözüm)")]
    [TextArea(2, 4)]
    public string[] resolveLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— Elindeki... taze buğday mı? Bu kuraklıkta bunu nereden buldun?",
        "<b>Ölüm:</b>\n\n— Çiftlikten. İkinize de yetecek kadar var.",
        "<b>Kasabalı:</b>\n\n— <i>(Çuvalı bırakıp derin bir nefes alır)</i> ...Kusura bakma dostum. Kıtlık hepimizin aklını başından aldı.",
        "<b>Fırıncı:</b>\n\n— Önemli değil. Gel, bu buğdayı birlikte öğütelim. Akşama tüm sokağa yetecek ekmek çıkar.",
        "<b>Kasabalı:</b>\n\n— Sana ne kadar teşekkür etsek az, yabancı."
    };

    [Header("Çözüm Sonrası (Barışmış Hal)")]
    [TextArea(2, 4)]
    public string[] afterResolvedLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— Hamuru yoğurmaya başladık bile. Uzun zamandır ilk kez fırından sıcak ekmek kokusu gelecek."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isTalking = false;
    private string[] activeLines;
    private int currentLine = 0;
    private bool isResolvingNow = false;
    private bool isCurrentlyVisible = true;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;

        UpdateVisibility(true);
    }

    void Update()
    {
        if (!isTalking)
        {
            UpdateVisibility(false);
        }

        if (!isCurrentlyVisible)
        {
            isPlayerNear = false;
            return;
        }

        if (isTalking && activeLines != null)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                currentLine++;
                if (currentLine >= activeLines.Length)
                {
                    EndDialogue();
                }
            }
            return;
        }

        if (playerTransform == null || NPCDialogue.isDialogueActive) return;

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            StartInteraction();
        }
    }

    bool ShouldBeVisible()
    {
        if (GameManager.Instance == null) return true; // TownScene tek başına açıldığında test için görünür kalsın

        int day = GameManager.Instance.currentDay;
        if (day < appearOnDay) return false;
        if (hideOnDay4 && day >= 4) return false;
        return true;
    }

    void UpdateVisibility(bool force)
    {
        bool targetVisible = ShouldBeVisible();
        if (!force && isCurrentlyVisible == targetVisible) return;

        isCurrentlyVisible = targetVisible;

        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(targetVisible);
        }

        Renderer rootRenderer = GetComponent<Renderer>();
        if (rootRenderer != null) rootRenderer.enabled = targetVisible;

        Collider rootCollider = GetComponent<Collider>();
        if (rootCollider != null) rootCollider.enabled = targetVisible;
    }

    void StartInteraction()
    {
        if (GameManager.Instance != null && GameManager.Instance.hasResolvedFlourArgument)
        {
            activeLines = afterResolvedLines;
            isResolvingNow = false;
        }
        else if (GameManager.Instance != null &&
                 GameManager.Instance.hasReceivedWheatQuestDay3 &&
                 GameManager.Instance.GetCropCount(CropType.Wheat) >= requiredWheatCount)
        {
            activeLines = resolveLines;
            isResolvingNow = true;
        }
        else
        {
            activeLines = arguingLines;
            isResolvingNow = false;
        }

        currentLine = 0;
        isTalking = true;
        NPCDialogue.isDialogueActive = true;
    }

    void EndDialogue()
    {
        isTalking = false;
        activeLines = null;
        NPCDialogue.isDialogueActive = false;

        if (isResolvingNow && GameManager.Instance != null)
        {
            GameManager.Instance.UseCrop(CropType.Wheat, requiredWheatCount);
            GameManager.Instance.hasResolvedFlourArgument = true;
            isResolvingNow = false;
        }
    }

    void OnGUI()
    {
        if (!isCurrentlyVisible) return;

        if (isTalking && activeLines != null && currentLine < activeLines.Length)
        {
            GUIStyle dialogStyle = new GUIStyle(GUI.skin.box);
            dialogStyle.fontSize = 18;
            dialogStyle.wordWrap = true;
            dialogStyle.richText = true;
            dialogStyle.alignment = TextAnchor.UpperLeft;
            dialogStyle.normal.textColor = Color.white;
            dialogStyle.padding = new RectOffset(25, 25, 20, 20);

            float width = Screen.width * 0.75f;
            float height = 160f;
            float x = (Screen.width - width) / 2f;
            float y = Screen.height - height - 40f;

            GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
            GUI.Box(new Rect(x, y, width, height), $"{activeLines[currentLine]}\n\n<size=13><color=#AAAAAA><i>[Sol Tık veya Boşluk ile devam et...]</i></color></size>", dialogStyle);
        }
        else if (isPlayerNear && !NPCDialogue.isDialogueActive)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 260) / 2f, Screen.height - 130, 260, 35), $"<b>[E] {npcGroupName}</b>", promptStyle);
        }
    }
}