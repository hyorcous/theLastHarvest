using UnityEngine;

public class FlourArgumentNPC : MonoBehaviour
{
    [Header("Görünme Günü Ayarý")]
    public int appearOnDay = 3;
    [Tooltip("4. gün karnaval için bu karakterleri farklý yere koyacaksan iþaretle")]
    public bool hideOnDay4 = false;

    [Header("Etkileþim Ayarlarý")]
    public string npcGroupName = "Tartýþan Kasabalýlar";
    public float interactDistance = 3.5f;
    public int requiredWheatCount = 3;

    [Header("Görev Öncesi (Tartýþma)")]
    [TextArea(2, 4)]
    public string[] arguingLines = new string[]
    {
        "<b>Fýrýncý:</b>\n\n— O çuvaldaki son un! Çarþýda tek parça ekmek kalmadý, bana býrakmak zorundasýn.",
        "<b>Kasabalý:</b>\n\n— Benim evde üç boðaz bekliyor! Parasýný verdim, o unu býrakmam.",
        "<b>Fýrýncý:</b>\n\n— Bencil olma, fýrýný yakamazsam yarýn herkes aç kalacak!"
    };

    [Header("Buðday Teslimatý (Çözüm)")]
    [TextArea(2, 4)]
    public string[] resolveLines = new string[]
    {
        "<b>Fýrýncý:</b>\n\n— Elindeki... taze buðday mý? Bu kuraklýkta bunu nereden buldun?",
        "<b>Ölüm:</b>\n\n— Çiftlikten. Ýkinize de yetecek kadar var.",
        "<b>Kasabalý:</b>\n\n— <i>(Çuvalý býrakýp derin bir nefes alýr)</i> ...Kusura bakma dostum. Kýtlýk hepimizin aklýný baþýndan aldý.",
        "<b>Fýrýncý:</b>\n\n— Önemli deðil. Gel, bu buðdayý birlikte öðütelim. Akþama tüm sokaða yetecek ekmek çýkar.",
        "<b>Kasabalý:</b>\n\n— Sana ne kadar teþekkür etsek az, yabancý."
    };

    [Header("Çözüm Sonrasý (Barýþmýþ Hal)")]
    [TextArea(2, 4)]
    public string[] afterResolvedLines = new string[]
    {
        "<b>Fýrýncý:</b>\n\n— Hamuru yoðurmaya baþladýk bile. Uzun zamandýr ilk kez fýrýndan sýcak ekmek kokusu gelecek."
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
        if (GameManager.Instance == null) return true; // TownScene tek baþýna açýldýðýnda test için görünür kalsýn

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
                 GameManager.Instance.harvestedCrops >= requiredWheatCount)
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
            GameManager.Instance.harvestedCrops -= requiredWheatCount;
            if (GameManager.Instance.harvestedCrops < 0) GameManager.Instance.harvestedCrops = 0;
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
            GUI.Box(new Rect(x, y, width, height), $"{activeLines[currentLine]}\n\n<size=13><color=#AAAAAA><i>[Sol Týk veya Boþluk ile devam et...]</i></color></size>", dialogStyle);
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