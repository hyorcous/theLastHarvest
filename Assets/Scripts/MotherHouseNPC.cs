using UnityEngine;

public class MotherHouseNPC : MonoBehaviour
{
    [Header("Etkileşim Ayarları")]
    public string npcName = "Anne";
    public float interactDistance = 3f;
    public int requiredPumpkins = 3;

    [Header("Yataktaki Kız Objesi")]
    [Tooltip("4. günde kız iyileşip karnavala katıldığında otomatik gizlenir")]
    public GameObject sickGirlInBed;

    [Header("1. Balkabağı Yokken / Görev Öncesi")]
    [TextArea(2, 4)]
    public string[] worriedLines = new string[]
    {
        "<b>Anne:</b>\n\n— Lütfen sessiz ol... Kızım günlerdir ateşler içinde yatıyor.",
        "<b>Anne:</b>\n\n— Kıtlıktan beri boğazından sıcak bir lokma geçmedi. Elimizde hiçbir şey kalmadı..."
    };

    [Header("2. Balkabağı Teslimatı (2. Gün)")]
    [TextArea(2, 4)]
    public string[] deliveryLines = new string[]
    {
        "<b>Anne:</b>\n\n— Bu... bunlar taze balkabağı mı? Eski fener bekçisi mi gönderdi?",
        "<b>Ölüm:</b>\n\n— Evet. Kızın için.",
        "<b>Anne:</b>\n\n— <i>(Gözleri dolarak balkabaklarını alır)</i> Sana nasıl teşekkür edeceğimi bilmiyorum... Hemen sıcak bir çorba yapacağım.",
        "<b>Küçük Kız:</b>\n\n— <i>(Yataktan kısık bir sesle)</i> Anne... çok güzel kokuyor..."
    };

    [Header("3. Teslimat Sonrası (2. ve 3. Gün)")]
    [TextArea(2, 4)]
    public string[] afterDeliveryLines = new string[]
    {
        "<b>Anne:</b>\n\n— Çorbayı içtikten sonra ateşi düştü. Şimdi huzurla uyuyor. Bunu sana borçluyuz."
    };

    [Header("4. Gün (Karnaval Günü)")]
    [TextArea(2, 4)]
    public string[] day4CarnivalLines = new string[]
    {
        "<b>Anne:</b>\n\n— Baksana, yatak boş! Kızım tamamen iyileşti, sabah erkenden meydandaki karnaval hazırlıklarına koştu."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isTalking = false;
    private string[] activeLines;
    private int currentLine = 0;
    private bool isDeliveringNow = false;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;

        // 4. günde kız iyileştiği için yataktaki hasta halini gizle
        if (sickGirlInBed != null && GameManager.Instance != null && GameManager.Instance.currentDay >= 4)
        {
            sickGirlInBed.SetActive(false);
        }
    }

    void Update()
    {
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

    void StartInteraction()
    {
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;

        if (day >= 4)
        {
            activeLines = day4CarnivalLines;
            isDeliveringNow = false;
        }
        else if (GameManager.Instance != null && GameManager.Instance.hasDeliveredPumpkins)
        {
            activeLines = afterDeliveryLines;
            isDeliveringNow = false;
        }
        else if (GameManager.Instance != null &&
                 day >= 2 &&
                 GameManager.Instance.GetCropCount(CropType.Pumpkin) >= requiredPumpkins &&
                 (GameManager.Instance.hasReceivedDeliveryQuestDay2 || day > 2))
        {
            activeLines = deliveryLines;
            isDeliveringNow = true;
        }
        else
        {
            activeLines = worriedLines;
            isDeliveringNow = false;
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

        if (isDeliveringNow && GameManager.Instance != null)
        {
            GameManager.Instance.UseCrop(CropType.Pumpkin, requiredPumpkins);
            GameManager.Instance.hasDeliveredPumpkins = true;
            isDeliveringNow = false;
        }
    }

    void OnGUI()
    {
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
            GUI.Box(new Rect((Screen.width - 220) / 2f, Screen.height - 130, 220, 35), $"<b>[E] {npcName}</b>", promptStyle);
        }
    }
}