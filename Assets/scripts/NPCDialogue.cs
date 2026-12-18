using UnityEngine;
using UnityEngine.SceneManagement;

public class NPCDialogue : MonoBehaviour
{
    public static bool isDialogueActive = false;
    public static bool hasIntroPlayed = false;

    [Header("Konuşmacı 2D Portreleri")]
    public Texture2D keeperPortrait; // Eski Fener Bekçisi (Solda)
    public Texture2D deathPortrait;  // Ölüm (Sağda)

    [Range(0.25f, 0.85f)]
    public float portraitHeightRatio = 0.55f; // Ekran yüksekliğine göre boyut

    [Range(-200f, 150f)]
    public float keeperOffsetX = -30f; // Küçülttükçe Bekçi daha sola gider
    [Range(-200f, 150f)]
    public float deathOffsetX = 10f;   // Küçülttükçe Ölüm daha sağa gider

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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        isDialogueActive = false;
        hasIntroPlayed = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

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

    void Awake()
    {
        isDialogueActive = false;
    }

    void Start()
    {
        EnsurePlayerReference();

        if (triggerOnGameStart)
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.currentDay == 1 && !GameManager.Instance.hasTalkedToKeeperDay1)
                {
                    hasIntroPlayed = true;
                    StartDialogue(dialogueLines, 0);
                }
            }
            else if (!hasIntroPlayed)
            {
                hasIntroPlayed = true;
                StartDialogue(dialogueLines, 0);
            }
        }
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

        if (isDialogueActive && activeLines != null)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                NextLine();
            }
            return;
        }

        if (isDialogueActive || PlayerToolController.isInventoryOpen) return;
        if (SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping) return;

        EnsurePlayerReference();

        if (playerTransform != null)
        {
            isPlayerNear = Vector3.Distance(transform.position, playerTransform.position) < 3f;

            if (isPlayerNear && Input.GetKeyDown(KeyCode.E))
            {
                HandleInteract();
            }
        }
        else
        {
            isPlayerNear = false;
        }
    }

    void HandleInteract()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            StartDialogue(dialogueLines, 0);
            return;
        }

        int pumpkinCount = gm.GetCropCount(CropType.Pumpkin);
        int wheatCount = gm.GetCropCount(CropType.Wheat);
        int cornCount = gm.GetCropCount(CropType.Corn);

        Debug.Log($"[NPCDialogue/Bekçi] Etkileşim | Gün={gm.currentDay}, Balkabağı={pumpkinCount}/3, Buğday={wheatCount}/3, Mısır={cornCount}/3, hasTalkedDay1={gm.hasTalkedToKeeperDay1}, hasQuestDay2={gm.hasReceivedDeliveryQuestDay2}, hasDeliveredPumpkins={gm.hasDeliveredPumpkins}, hasQuestDay3={gm.hasReceivedWheatQuestDay3}, hasResolvedFlour={gm.hasResolvedFlourArgument}");

        // Teslimat doğrudan Anne'ye yapıldıysa görev bayraklarını senkron tut (eski teslimat görevini tekrar verme)
        if (gm.hasDeliveredPumpkins && !gm.hasReceivedDeliveryQuestDay2)
        {
            gm.hasTalkedToKeeperDay1 = true;
            gm.hasReceivedDeliveryQuestDay2 = true;
        }

        // 2. Gün: Yeterli balkabağı varsa (1. gün açılışı atlanmış olsa bile) görevi kilitlemeden ver
        if (gm.currentDay >= 2 &&
            !gm.hasDeliveredPumpkins &&
            !gm.hasReceivedDeliveryQuestDay2 &&
            pumpkinCount >= 3)
        {
            gm.hasTalkedToKeeperDay1 = true;
            StartDialogue(day2QuestLines, 2);
        }
        // 1. Gün açılışı henüz yapılmadıysa (1. günde)
        else if (gm.currentDay == 1 && !gm.hasTalkedToKeeperDay1)
        {
            StartDialogue(dialogueLines, 0);
        }
        // 4. Gün: Karnaval yönlendirmesi ve final sonrası
        else if (gm.currentDay >= 4)
        {
            if (!gm.hasStartedCarnival)
                StartDialogue(day4BeforeCarnivalLines, 0);
            else
                StartDialogue(day4AfterCarnivalLines, 0);
        }
        // 2. Gün: Balkabağı eksikse kaç tane daha gerektiğini net söyle
        else if (gm.currentDay == 2 &&
                 !gm.hasDeliveredPumpkins &&
                 !gm.hasReceivedDeliveryQuestDay2 &&
                 pumpkinCount > 0 && pumpkinCount < 3)
        {
            int missing = 3 - pumpkinCount;
            StartDialogue(new string[] {
                $"<b>Eski Fener Bekçisi:</b>\n\n— Şu ana kadar {pumpkinCount} balkabağı toplamışsın. Kasabadaki aile için {missing} balkabağı daha hasat etmelisin ({pumpkinCount}/3)."
            }, 0);
        }
        // 2. Gün: Görev alındı ama henüz teslim edilmediyse
        else if (gm.hasReceivedDeliveryQuestDay2 &&
                 !gm.hasDeliveredPumpkins)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Balkabaklarını kasaba meydanının hemen ilerisindeki eve götürmeyi unutma."
            }, 0);
        }
        // 3. Gün: Buğday görevini ver
        else if (gm.currentDay >= 3 &&
                 gm.hasDeliveredPumpkins &&
                 wheatCount >= 3 &&
                 !gm.hasReceivedWheatQuestDay3)
        {
            StartDialogue(day3QuestLines, 3);
        }
        // 3. Gün: Buğday görevi alındı ama henüz teslim edilmediyse
        else if (gm.hasReceivedWheatQuestDay3 &&
                 !gm.hasResolvedFlourArgument)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Buğdayları kasaba meydanında tartışan fırıncı ile kasabalıya götür."
            }, 0);
        }
        // 3. Gün: Tartışma çözüldüyse
        else if (gm.hasResolvedFlourArgument)
        {
            StartDialogue(new string[] {
                "<b>Eski Fener Bekçisi:</b>\n\n— Eline sağlık, kasabada uzun zamandır ilk kez kavga yerine ekmek kokusu var. Dinlenebilirsin."
            }, 0);
        }
        // 2. Gün: Teslimat yapıldıysa
        else if (gm.hasDeliveredPumpkins && gm.currentDay == 2)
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

    public void StartDialogue()
    {
        StartDialogue(dialogueLines, 0);
    }

    public void StartDialogue(string[] lines, int questFlag)
    {
        if (lines == null || lines.Length == 0)
            return;

        activeLines = lines;
        activeQuestFlag = questFlag;
        isDialogueActive = true;
        currentLine = 0;
    }

    void NextLine()
    {
        if (activeLines == null || activeLines.Length == 0)
        {
            isDialogueActive = false;
            activeLines = null;
            activeQuestFlag = 0;
            return;
        }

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
        if (isDialogueActive && activeLines != null && currentLine >= 0 && currentLine < activeLines.Length)
        {
            string line = activeLines[currentLine];
            Texture2D activePortrait = null;
            bool drawOnRight = false;

            if (!string.IsNullOrEmpty(line))
            {
                if (line.Contains("Eski Fener Bekçisi"))
                {
                    activePortrait = keeperPortrait;
                    drawOnRight = false;
                }
                else if (line.Contains("Ölüm"))
                {
                    activePortrait = deathPortrait;
                    drawOnRight = true;
                }
            }

            // 1. ÖNCE PORTRE (Diyalog kutusunun arkasında kalır)
            if (activePortrait != null && activePortrait.height > 0)
            {
                float portraitHeight = Screen.height * portraitHeightRatio;
                float aspect = (float)activePortrait.width / activePortrait.height;
                float portraitWidth = portraitHeight * aspect;

                float portraitX = drawOnRight ? (Screen.width - portraitWidth - deathOffsetX) : keeperOffsetX;
                float portraitY = Screen.height - portraitHeight;

                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(portraitX, portraitY, portraitWidth, portraitHeight), activePortrait, ScaleMode.ScaleToFit, true);
            }

            // 2. SONRA DİYALOG KUTUSU (Portrenin önüne gelir)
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
            float y = Screen.height - height - 30f;

            GUI.backgroundColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
            GUI.Box(new Rect(x, y, width, height), $"{line}\n\n<size=13><color=#AAAAAA><i>[Sol Tık veya Boşluk ile devam et...]</i></color></size>", dialogStyle);

            GUI.backgroundColor = Color.white;
        }
        else if (isPlayerNear &&
                 !isDialogueActive &&
                 !PauseMenuManager.isPaused &&
                 !PlayerToolController.isInventoryOpen &&
                 !(SleepDreamManager.Instance != null && SleepDreamManager.Instance.IsSleeping))
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 15;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.white;

            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(new Rect((Screen.width - 240) / 2f, Screen.height - 130, 240, 35), "<b>[E] Eski Fener Bekçisi</b>", promptStyle);
            GUI.backgroundColor = Color.white;
        }
    }
}
