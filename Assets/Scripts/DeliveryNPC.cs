using UnityEngine;

public class DeliveryNPC : MonoBehaviour
{
    [Header("NPC ve Görev Ayarları")]
    public string npcName = "Anne";
    public int requiredCrops = 3;
    public float interactDistance = 3.5f;

    [Header("Teslimat Diyaloğu")]
    [TextArea(2, 4)]
    public string[] deliveryDialogue = new string[]
    {
        "<b>Anne:</b>\n\n— Buyurun, kimsiniz?",
        "<b>Ölüm:</b>\n\n— Çiftlikten geliyorum. Bunları gönderdiler.\n<i>(Balkabaklarını masaya bırakır. Annenin gözleri dolar.)</i>",
        "<b>Anne:</b>\n\n— Bunlar... Uzun zamandır böyle taze bir şey görmemiştik. Kızım olanlardan dolayı yataktan kalkamıyor. Küçükken ona hep balkabağı turtası yapardım. Kokusunu çok severdi."
    };

    [Header("Diğer Durumlar")]
    [TextArea(2, 4)] public string needCropsText = "<b>Anne:</b>\n\n— Merhaba... Kızım çok hasta, şu an kimseyle konuşacak halim yok.";
    [TextArea(2, 4)] public string alreadyDoneText = "<b>Anne:</b>\n\n— Balkabakları için tekrar çok teşekkür ederim... Kokusu bile kızımın yüzünü güldürecek.";

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private string[] activeLines;
    private int currentLine = 0;

    void Start()
    {
        EnsurePlayerReference();
    }

    void EnsurePlayerReference()
    {
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
            if (player != null) playerTransform = player.transform;
        }
    }

    void Update()
    {
        if (PauseMenuManager.isPaused) return;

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

        if (NPCDialogue.isDialogueActive || PlayerToolController.isInventoryOpen) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

        EnsurePlayerReference();
        if (playerTransform == null) return;

        isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) <= interactDistance;

        if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
        {
            TryDeliver();
        }
    }

    void TryDeliver()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.LogWarning("[DeliveryNPC/Anne] GameManager.Instance == null, teslimat yapılamıyor.");
            StartLines(new string[] { needCropsText });
            return;
        }

        int pumpkinCount = gm.GetCropCount(CropType.Pumpkin);
        Debug.Log($"[DeliveryNPC/Anne] Etkileşim | Gün={gm.currentDay}, Balkabağı={pumpkinCount}/{requiredCrops}, hasTalkedDay1={gm.hasTalkedToKeeperDay1}, hasQuestDay2={gm.hasReceivedDeliveryQuestDay2}, hasDeliveredPumpkins={gm.hasDeliveredPumpkins}");

        if (gm.hasDeliveredPumpkins)
        {
            StartLines(new string[] { alreadyDoneText });
            return;
        }

        // Yeterli Balkabağı varsa 1. gün/Bekçi konuşması atlanmış olsa bile teslimatı kilitlemeden tamamla
        if (pumpkinCount >= requiredCrops && gm.UseCrop(CropType.Pumpkin, requiredCrops))
        {
            gm.hasTalkedToKeeperDay1 = true;
            gm.hasReceivedDeliveryQuestDay2 = true;
            gm.hasDeliveredPumpkins = true;

            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.ShowNotification($"-{requiredCrops} Balkabağı Anneye teslim edildi!");
            }

            StartLines(deliveryDialogue);
        }
        else if (pumpkinCount > 0)
        {
            int missing = requiredCrops - pumpkinCount;
            if (PlayerToolController.Instance != null)
            {
                PlayerToolController.Instance.ShowNotification($"Teslim için {missing} Balkabağı daha gerekiyor ({pumpkinCount}/{requiredCrops})");
            }
            StartLines(new string[] {
                $"{needCropsText}\n\n<color=#FFD740><i>(Elinde {pumpkinCount}/{requiredCrops} Balkabağı var — teslim için {missing} adet daha gerekli.)</i></color>"
            });
        }
        else
        {
            StartLines(new string[] {
                $"{needCropsText}\n\n<color=#FFD740><i>(Teslim için {requiredCrops} Balkabağı gerekiyor — 0/{requiredCrops})</i></color>"
            });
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
            GUI.Box(new Rect(x, y, width, height), $"{activeLines[currentLine]}\n\n<size=13><color=#AAAAAA><i>[Sol Tık veya Boşluk ile devam et...]</i></color></size>", dialogStyle);
        }
        else if (isPlayerNear && !NPCDialogue.isDialogueActive && !PauseMenuManager.isPaused && !PlayerToolController.isInventoryOpen)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 260) / 2f, Screen.height - 130, 260, 35), $"<b>[E] {npcName} ile Konuş</b>", promptStyle);
        }
    }
}