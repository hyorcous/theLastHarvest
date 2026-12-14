using UnityEngine;

public class DeliveryNPC : MonoBehaviour
{
    [Header("NPC ve Görev Ayarlarý")]
    public string npcName = "Anne";
    public int requiredCrops = 3;
    public float interactDistance = 3.5f;

    [Header("Teslimat Diyaloðu")]
    [TextArea(2, 4)]
    public string[] deliveryDialogue = new string[]
    {
        "<b>Anne:</b>\n\n— Buyurun, kimsiniz?",
        "<b>Ölüm:</b>\n\n— Çiftlikten geliyorum. Bunlarý gönderdiler.\n<i>(Balkabaklarýný masaya býrakýr. Annenin gözleri dolar.)</i>",
        "<b>Anne:</b>\n\n— Bunlar... Uzun zamandýr böyle taze bir þey görmemiþtik. Kýzým olanlardan dolayý yataktan kalkamýyor. Küçükken ona hep balkabaðý turtasý yapardým. Kokusunu çok severdi."
    };

    [Header("Diðer Durumlar")]
    [TextArea(2, 4)] public string needCropsText = "<b>Anne:</b>\n\n— Merhaba... Kýzým çok hasta, þu an kimseyle konuþacak halim yok.";
    [TextArea(2, 4)] public string alreadyDoneText = "<b>Anne:</b>\n\n— Balkabaklarý için tekrar çok teþekkür ederim... Kokusu bile kýzýmýn yüzünü güldürecek.";

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private string[] activeLines;
    private int currentLine = 0;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;
    }

    void Update()
    {
        if (activeLines != null)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                currentLine++;
                if (currentLine >= activeLines.Length)
                {
                    activeLines = null;
                    NPCDialogue.isDialogueActive = false;
                }
            }
            return;
        }

        if (playerTransform == null || NPCDialogue.isDialogueActive) return;

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            TryDeliver();
        }
    }

    void TryDeliver()
    {
        if (GameManager.Instance == null) return;

        if (GameManager.Instance.hasDeliveredPumpkins)
        {
            StartLines(new string[] { alreadyDoneText });
            return;
        }

        if (GameManager.Instance.hasReceivedDeliveryQuestDay2 && GameManager.Instance.UseCrops(requiredCrops))
        {
            GameManager.Instance.hasDeliveredPumpkins = true;
            StartLines(deliveryDialogue);
        }
        else
        {
            StartLines(new string[] { needCropsText });
        }
    }

    void StartLines(string[] lines)
    {
        activeLines = lines;
        currentLine = 0;
        NPCDialogue.isDialogueActive = true;
    }

    void OnGUI()
    {
        if (activeLines != null)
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
            GUI.Box(new Rect((Screen.width - 260) / 2f, Screen.height - 130, 260, 35), $"<b>[E] {npcName} ile Konuþ</b>", promptStyle);
        }
    }
}