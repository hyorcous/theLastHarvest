using UnityEngine;
using UnityEngine.SceneManagement;

public class NPCDialogue : MonoBehaviour
{
    public static bool isDialogueActive = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void InitSceneReset()
    {
        isDialogueActive = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        isDialogueActive = false;
    }

    [Header("1. Gün Açılış Diyaloğu")]
    [TextArea(2, 5)]
    public string[] dialogueLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— İş için gelmedin herhalde...\n<i>(Hüzünlü bir gülümsemeyle sana bakar)</i>",
        "<b>Ölüm:</b>\n\n— Aslında... iş için geldim.",
        "<b>Eski Fener Bekçisi:</b>\n\n— ...",
        "<b>Ölüm:</b>\n\n— ...",
        "<b>Eski Fener Bekçisi:</b>\n\n— Her gün ekim yapıp tarlayı sulaman lazım. Kalan çevre düzenlemelerinde de bana yardım etmeni istiyorum.",
        "<b>Ölüm:</b>\n\n— Tamam..",
        "<b>Eski Fener Bekçisi:</b>\n\n— Burası hayvanlar için bir sığınak, genelde hasta ve yaşlı hayvanlardan oluşuyor. Onlarla ben ilgileniyorum. Şu anlık bu söylediklerimi yapsan yeterli.",
        "<b>Eski Fener Bekçisi:</b>\n\n— İleride başka isteklerim de olabilir. Gün sonunda yardımının karşılığında sana sıcak bir kap yemek veririm. Boş bir odam var, oraya da istediğin gibi yerleş.",
        "<b>Ölüm:</b>\n\n— Teşekkür ederim...",
        "<b>Eski Fener Bekçisi:</b>\n\n— Al, bunlar tohumların. İstediğin zaman ekmeye başla. Su kovası da evin yanında duruyor, benim hayvanlarla ilgilenmem lazım. Bir şey olursa ahırda olacağım.\n\n<color=#FFD700><i>[İpucu: 1-Çapa | 2-Tohum | 3-Sulama | 4-Hasat (Sol Tık) | U-Uyu (Ertesi Gün)]</i></color>"
    };

    [Header("2. Gün Hasat Sonrası Diyaloğu")]
    [TextArea(2, 5)]
    public string[] day2QuestLines = new string[]
    {
        "<b>Ölüm:</b>\n\n— Ekinler oldu.",
        "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık. Bunları bizim için değil, kasabadaki bir aile için yetiştirdik. Evleri kasaba meydanının hemen ilerisinde. Bunları onlara götürür müsün?",
        "<b>Ölüm:</b>\n\n— Götürürüm."
    };

    [Header("3. Gün Buğday Görevi Diyaloğu")]
    [TextArea(2, 5)]
    public string[] day3QuestLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— Kasabadan haber geldi. Son kalan un yüzünden fırıncıyla bir kasabalı birbirine girmiş.",
        "<b>Eski Fener Bekçisi:</b>\n\n— Tarladan topladığın buğdayları onlara götürürsen kavga büyümeden biter.",
        "<b>Ölüm:</b>\n\n— Hemen gidiyorum."
    };

    [Header("4. Gün Karnaval Diyalogları")]
    [TextArea(2, 5)]
    public string[] day4BeforeCarnivalLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— Kasaba meydanında hasat karnavalı hazırlanıyormuş. Son 3 mısırı toplayıp onlara götür, bugün senin günün."
    };

    [TextArea(2, 5)]
    public string[] day4AfterCarnivalLines = new string[]
    {
        "<b>Eski Fener Bekçisi:</b>\n\n— Kasaba sonunda yeniden gülümsüyor. Her şey için teşekkürler dostum."
    };

    private string[] activeLines;
    private int currentLine = 0;
    private int activeQuestFlag = 0; // 0: normal, 2: 2. gün görevi, 3: 3. gün görevi

    public bool triggerOnGameStart = true;
    private Transform playerTransform;
    private bool isPlayerNear = false;

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;

        if (triggerOnGameStart)
        {
            if (GameManager.Instance == null || !GameManager.Instance.hasTalkedToKeeperDay1)
            {
                StartDialogue(dialogueLines, 0);
            }
        }
    }

    void Update()
    {
        if (isDialogueActive && activeLines != null)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                NextLine();
            }
            return;
        }

        if (playerTransform != null)
        {
            isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) < 3f;

            if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
            {
                if (GameManager.Instance == null)
                {
                    StartDialogue(dialogueLines, 0);
                    return;
                }

                // 1. Gün açılışı henüz yapılmadıysa
                if (!GameManager.Instance.hasTalkedToKeeperDay1)
                {
                    StartDialogue(dialogueLines, 0);
                }
                // 4. Gün: Karnaval yönlendirmesi ve final sonrası
                else if (GameManager.Instance.currentDay >= 4)
                {
                    if (!GameManager.Instance.hasStartedCarnival)
                        StartDialogue(day4BeforeCarnivalLines, 0);
                    else
                        StartDialogue(day4AfterCarnivalLines, 0);
                }
                // 2. Gün: Balkabağı görevini ver
                else if (GameManager.Instance.currentDay >= 2 &&
                         GameManager.Instance.GetCropCount(CropType.Pumpkin) >= 3 &&
                         !GameManager.Instance.hasReceivedDeliveryQuestDay2)
                {
                    StartDialogue(day2QuestLines, 2);
                }
                // 2. Gün: Görev alındı ama henüz teslim edilmediyse
                else if (GameManager.Instance.hasReceivedDeliveryQuestDay2 &&
                         !GameManager.Instance.hasDeliveredPumpkins)
                {
                    StartDialogue(new string[] {
                        "<b>Eski Fener Bekçisi:</b>\n\n— Balkabaklarını kasaba meydanının hemen ilerisindeki eve götürmeyi unutma."
                    }, 0);
                }
                // 3. Gün: Buğday görevini ver
                else if (GameManager.Instance.currentDay >= 3 &&
                         GameManager.Instance.hasDeliveredPumpkins &&
                         GameManager.Instance.GetCropCount(CropType.Wheat) >= 3 &&
                         !GameManager.Instance.hasReceivedWheatQuestDay3)
                {
                    StartDialogue(day3QuestLines, 3);
                }
                // 3. Gün: Buğday görevi alındı ama henüz teslim edilmediyse
                else if (GameManager.Instance.hasReceivedWheatQuestDay3 &&
                         !GameManager.Instance.hasResolvedFlourArgument)
                {
                    StartDialogue(new string[] {
                        "<b>Eski Fener Bekçisi:</b>\n\n— Buğdayları kasaba meydanında tartışan fırıncı ile kasabalıya götür."
                    }, 0);
                }
                // 3. Gün: Tartışma çözüldüyse
                else if (GameManager.Instance.hasResolvedFlourArgument)
                {
                    StartDialogue(new string[] {
                        "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık, kasabada uzun zamandır ilk kez kavga yerine ekmek kokusu var. Dinlenebilirsin."
                    }, 0);
                }
                // 2. Gün: Teslimat yapıldıysa
                else if (GameManager.Instance.hasDeliveredPumpkins && GameManager.Instance.currentDay == 2)
                {
                    StartDialogue(new string[] {
                        "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık, aile çok sevinmiştir. Bugünlük işimiz bitti, istersen dinlenebilirsin."
                    }, 0);
                }
                // Diğer durumlar
                else
                {
                    StartDialogue(new string[] {
                        "<b>Eski Fener Bekçisi:</b>\n\n— İşler nasıl gidiyor? Tarlayı sulamayı unutma."
                    }, 0);
                }
            }
        }
    }

    public void StartDialogue(string[] lines, int questFlag)
    {
        activeLines = lines;
        activeQuestFlag = questFlag;
        isDialogueActive = true;
        currentLine = 0;
    }

    void NextLine()
    {
        currentLine++;
        if (currentLine >= activeLines.Length)
        {
            isDialogueActive = false;
            activeLines = null;

            if (GameManager.Instance != null)
            {
                if (activeQuestFlag == 2)
                    GameManager.Instance.hasReceivedDeliveryQuestDay2 = true;
                else if (activeQuestFlag == 3)
                    GameManager.Instance.hasReceivedWheatQuestDay3 = true;
                else if (triggerOnGameStart)
                    GameManager.Instance.hasTalkedToKeeperDay1 = true;
            }
            activeQuestFlag = 0;
        }
    }

    void OnGUI()
    {
        if (isDialogueActive && activeLines != null)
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
        else if (isPlayerNear && !isDialogueActive)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 240) / 2f, Screen.height - 130, 240, 35), "<b>[E] Eski Fener Bekçisi</b>", promptStyle);
        }
    }
}