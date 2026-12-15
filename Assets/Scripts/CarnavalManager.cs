using UnityEngine;
using UnityEngine.SceneManagement;

public class CarnivalManager : MonoBehaviour
{
    [Header("Gün ve Etkileþim Ayarlarý")]
    public int appearOnDay = 4;
    public string promptName = "Karnaval Hazýrlýklarý";
    public float interactDistance = 4f;
    public int requiredCornCount = 3;
    public string mainMenuSceneName = "MainMenu";

    [Header("Karnaval Baþlayýnca Açýlacak Efektler (Ýsteðe Baðlý)")]
    [Tooltip("Mýsýrlar teslim edilince açýlacak ýþýklar, flamalar veya partiküller")]
    public GameObject celebrationEffects;

    [Header("Mýsýr Eksikken (Hazýrlýk Diyaloðu)")]
    [TextArea(2, 4)]
    public string[] needCornLines = new string[]
    {
        "<b>Ýyileþen Küçük Kýz:</b>\n\n— Bak, artýk tamamen iyileþtim! Meydanda hasat karnavalý kuruyoruz!",
        "<b>Fýrýncý:</b>\n\n— Masalar neredeyse hazýr ama fýrýnda közlemek için taze mýsýrlara ihtiyacýmýz var. Çiftlikten 3 mýsýr getirebilir misin?"
    };

    [Header("Mýsýr Teslimatý (Final Diyaloðu)")]
    [TextArea(2, 4)]
    public string[] finaleLines = new string[]
    {
        "<b>Fýrýncý:</b>\n\n— Ýþte geldiler! Altýn gibi taze mýsýrlar!",
        "<b>Anne:</b>\n\n— Kýzým koþuyor, fýrýndan ekmek kokusu geliyor... Kasaba yýllar sonra ilk kez yeniden yaþýyor.",
        "<b>Ýyileþen Küçük Kýz:</b>\n\n— <i>(Elinde küçük bir çiçekle sana yaklaþýr)</i> Her þey senin sayende! Bizimle karnavalda kalacak mýsýn?",
        "<b>Ölüm:</b>\n\n— <i>(Ýlk kez hafifçe gülümser)</i> Bir süreliðine... evet."
    };

    [Header("Karnaval Baþladýktan Sonra")]
    [TextArea(2, 4)]
    public string[] afterCarnivalLines = new string[]
    {
        "<b>Kasabalýlar:</b>\n\n— Hasat karnavalýna hoþ geldin! Bu masa senin için kuruldu."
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
        else if (GameManager.Instance != null && GameManager.Instance.harvestedCrops >= requiredCornCount)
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
            GameManager.Instance.UseCrops(requiredCornCount);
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
                "Kýtlýk bitti. Kasaba yeniden nefes alýyor.\nÖlüm, ilk kez bir þeyleri almak yerine yaþatmanýn tadýný çýkardý.\n\n<size=15><color=#CCCCCC>[Boþluk / Enter]: Kasabada Gezmeye Devam Et   |   [M]: Ana Menüye Dön</color></size>",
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
            GUI.Box(new Rect(x, y, width, height), $"{activeLines[currentLine]}\n\n<size=13><color=#AAAAAA><i>[Sol Týk veya Boþluk ile devam et...]</i></color></size>", dialogStyle);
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