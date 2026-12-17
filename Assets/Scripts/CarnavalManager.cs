using UnityEngine;
using UnityEngine.SceneManagement;

public class CarnivalManager : MonoBehaviour
{
    [Header("Gün ve Etkileşim Ayarları")]
    public int appearOnDay = 4;
    public string promptName = "Karnaval Hazırlıkları";
    public float interactDistance = 4f;
    public int requiredCornCount = 3;
    public string mainMenuSceneName = "MainMenu";

    [Header("Karnaval Başlayınca Açılacak Efektler (İsteğe Bağlı)")]
    [Tooltip("Mısırlar teslim edilince açılacak ışıklar, flamalar veya partiküller")]
    public GameObject celebrationEffects;

    [Header("Mısır Eksikken (Hazırlık Diyaloğu)")]
    [TextArea(2, 4)]
    public string[] needCornLines = new string[]
    {
        "<b>İyileşen Küçük Kız:</b>\n\n— Bak, artık tamamen iyileştim! Meydanda hasat karnavalı kuruyoruz!",
        "<b>Fırıncı:</b>\n\n— Masalar neredeyse hazır ama fırında közlemek için taze mısırlara ihtiyacımız var. Çiftlikten 3 mısır getirebilir misin?"
    };

    [Header("Mısır Teslimatı (Final Diyaloğu)")]
    [TextArea(2, 4)]
    public string[] finaleLines = new string[]
    {
        "<b>Fırıncı:</b>\n\n— İşte geldiler! Altın gibi taze mısırlar!",
        "<b>Anne:</b>\n\n— Kızım koşuyor, fırından ekmek kokusu geliyor... Kasaba yıllar sonra ilk kez yeniden yaşıyor.",
        "<b>İyileşen Küçük Kız:</b>\n\n— <i>(Elinde küçük bir çiçekle sana yaklaşır)</i> Her şey senin sayende! Bizimle karnavalda kalacak mısın?",
        "<b>Ölüm:</b>\n\n— <i>(İlk kez hafifçe gülümser)</i> Bir süreliğine... evet."
    };

    [Header("Karnaval Başladıktan Sonra")]
    [TextArea(2, 4)]
    public string[] afterCarnivalLines = new string[]
    {
        "<b>Kasabalılar:</b>\n\n— Hasat karnavalına hoş geldin! Bu masa senin için kuruldu."
    };

    private Transform playerTransform;
    private bool isPlayerNear = false;
    private bool isTalking = false;
    private bool isStartingCarnivalNow = false;
    private bool showEndingScreen = false;
    private string[] activeLines;
    private int currentLine = 0;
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
        if (showEndingScreen)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                showEndingScreen = false;
                NPCDialogue.isDialogueActive = false;
            }
            else if (Input.GetKeyDown(KeyCode.M))
            {
                NPCDialogue.isDialogueActive = false;
                SceneManager.LoadScene(mainMenuSceneName);
            }
            return;
        }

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
        if (GameManager.Instance == null) return true;
        return GameManager.Instance.currentDay >= appearOnDay;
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

        UpdateCelebrationEffects();
    }

    void UpdateCelebrationEffects()
    {
        if (celebrationEffects != null)
        {
            bool started = GameManager.Instance != null && GameManager.Instance.hasStartedCarnival;
            celebrationEffects.SetActive(isCurrentlyVisible && started);
        }
    }

    void StartInteraction()
    {
        if (GameManager.Instance != null && GameManager.Instance.hasStartedCarnival)
        {
            activeLines = afterCarnivalLines;
            isStartingCarnivalNow = false;
        }
        else if (GameManager.Instance != null && GameManager.Instance.GetCropCount(CropType.Corn) >= requiredCornCount)
        {
            activeLines = finaleLines;
            isStartingCarnivalNow = true;
        }
        else
        {
            activeLines = needCornLines;
            isStartingCarnivalNow = false;
        }

        currentLine = 0;
        isTalking = true;
        NPCDialogue.isDialogueActive = true;
    }

    void EndDialogue()
    {
        isTalking = false;
        activeLines = null;

        if (isStartingCarnivalNow && GameManager.Instance != null)
        {
            GameManager.Instance.UseCrop(CropType.Corn, requiredCornCount);
            GameManager.Instance.hasStartedCarnival = true;
            isStartingCarnivalNow = false;
            UpdateCelebrationEffects();
            showEndingScreen = true;
            NPCDialogue.isDialogueActive = true;
        }
        else
        {
            NPCDialogue.isDialogueActive = false;
        }
    }

    void OnGUI()
    {
        if (showEndingScreen)
        {
            GUI.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 0.92f);
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 36;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.normal.textColor = new Color(1f, 0.88f, 0.45f);

            GUIStyle bodyStyle = new GUIStyle(GUI.skin.label);
            bodyStyle.fontSize = 20;
            bodyStyle.wordWrap = true;
            bodyStyle.richText = true;
            bodyStyle.alignment = TextAnchor.MiddleCenter;
            bodyStyle.normal.textColor = Color.white;

            GUI.Label(new Rect(0, Screen.height * 0.28f, Screen.width, 60), "THE LAST HARVEST", titleStyle);
            GUI.Label(new Rect(Screen.width * 0.15f, Screen.height * 0.40f, Screen.width * 0.70f, 120),
                "Kıtlık bitti. Kasaba yeniden nefes alıyor.\nÖlüm, ilk kez bir şeyleri almak yerine yaşatmanın tadını çıkardı.\n\n<size=15><color=#CCCCCC>[Boşluk / Enter]: Kasabada Gezmeye Devam Et   |   [M]: Ana Menüye Dön</color></size>",
                bodyStyle);
            return;
        }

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
            GUI.Box(new Rect((Screen.width - 260) / 2f, Screen.height - 130, 260, 35), $"<b>[E] {promptName}</b>", promptStyle);
        }
    }
}