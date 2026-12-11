using UnityEngine;

public class NPCDialogue : MonoBehaviour
{
    public static bool isDialogueActive = false;
    public static bool hasIntroPlayed = false;

    [Header("Konuşmacı 2D Portreleri")]
    public Texture2D keeperPortrait; // Eski Fener Bekçisi çizimi (Solda çıkar)
    public Texture2D deathPortrait;  // Ölüm çizimi (Sağda çıkar)
    [Range(-200f, 150f)]
    public float keeperOffsetX = -30f; // Küçülttükçe Bekçi daha sola gider
    [Range(-200f, 150f)]
    public float deathOffsetX = 10f;   // Ölüm'ün sağ kenara uzaklığı
    [Range(0.25f, 0.85f)]
    public float portraitHeightRatio = 0.55f; // Ekran yüksekliğine göre portre boyutu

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

    private int currentLine = 0;
    public bool triggerOnGameStart = true;
    private Transform playerTransform;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        isDialogueActive = false;
        hasIntroPlayed = false;
    }

    void Awake()
    {
        isDialogueActive = false;
    }

    void Start()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Mobile_FreeSample_male_1");
        if (player != null) playerTransform = player.transform;

        if (triggerOnGameStart && !hasIntroPlayed)
        {
            hasIntroPlayed = true;
            StartDialogue();
        }
    }

    void Update()
    {
        if (isDialogueActive)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                NextLine();
            }
        }
        else if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) < 3f)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                StartDialogue();
            }
        }
    }

    public void StartDialogue()
    {
        isDialogueActive = true;
        currentLine = 0;
    }

    void NextLine()
    {
        currentLine++;
        if (currentLine >= dialogueLines.Length)
        {
            isDialogueActive = false;
        }
    }

    void OnGUI()
    {
        if (!isDialogueActive) return;

        string line = dialogueLines[currentLine];
        Texture2D activePortrait = null;
        bool drawOnRight = false;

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

        // 1. ÖNCE PORTREYİ ÇİZ (Diyalog kutusunun arkasında kalır)
        if (activePortrait != null)
        {
            float portraitHeight = Screen.height * portraitHeightRatio;
            float aspect = (float)activePortrait.width / activePortrait.height;
            float portraitWidth = portraitHeight * aspect;

            float portraitX = drawOnRight ? (Screen.width - portraitWidth - deathOffsetX) : keeperOffsetX;
            float portraitY = Screen.height - portraitHeight;

            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(portraitX, portraitY, portraitWidth, portraitHeight), activePortrait, ScaleMode.ScaleToFit, true);
        }

        // 2. SONRA DİYALOG KUTUSUNU ÇİZ (Portrenin önüne gelir)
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
}