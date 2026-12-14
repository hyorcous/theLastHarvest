using System;
using System.Collections;
using UnityEngine;

public class SleepDreamManager : MonoBehaviour
{
    public static SleepDreamManager Instance;

    [Header("Geçiþ ve Alt Yazý Ayarlarý")]
    public float fadeSpeed = 1.5f;
    public float secondsPerLine = 3.5f; // Her alt yazýnýn ekranda kalma süresi

    [Header("1. Gece Rüyasý (Kabus)")]
    [TextArea(2, 4)]
    public string[] night1Dream = new string[]
    {
        "<i>[Rüzgâr uðultusu ve derin bir sessizlik...]</i>",
        "<i>Varoluþundan beri ilk kez gözlerini kapatýyorsun.</i>",
        "<i>[Uzaklardan demir çarpýþmalarý, çýðlýklar ve atlarýn nal sesleri yükselir]</i>",
        "<i>Kýtlýktan kavrulan insanlarýn fýsýltýlarý karanlýðý dolduruyor...</i>",
        "<i>[Ani bir sessizlik ve derin, kesik bir nefes sesi]</i>",
        "<b>Ölüm:</b> ...Bu da neydi?"
    };

    [Header("2. Gece Rüyasý (Küçük Kýz)")]
    [TextArea(2, 4)]
    public string[] night2Dream = new string[]
    {
        "<i>[Karanlýkta hafif, sýcak bir meltem sesi]</i>",
        "<i>Bu kez çýðlýklar yok...</i>",
        "<i>[Uzakta, güneþli bir parkta yankýlanan küçük bir kýzýn gülüþü]</i>",
        "<i>Taze piþmiþ balkabaðý turtasý kokusu rüzgârla yayýlýyor.</i>",
        "<b>Ölüm:</b> Ýlk kez karanlýk bu kadar sessizdi."
    };

    [Header("Diðer Geceler (Varsayýlan)")]
    [TextArea(2, 4)]
    public string[] defaultDream = new string[]
    {
        "<i>[Gece rüzgârý ve cýrcýr böcekleri...]</i>",
        "<i>Derin ve sessiz bir uykuya daldýn.</i>"
    };

    [Header("Ýsteðe Baðlý Ses Efektleri")]
    public AudioSource audioSource;
    public AudioClip night1Sound;
    public AudioClip night2Sound;

    private bool isSleeping = false;
    private float fadeAlpha = 0f;
    private string[] currentLines;
    private int currentLineIndex = 0;
    private bool showingText = false;

    void Awake()
    {
        Instance = this;
    }

    public void StartSleepSequence(int completedDay, Action onMidnightReached)
    {
        if (isSleeping) return;
        StartCoroutine(SleepRoutine(completedDay, onMidnightReached));
    }

    IEnumerator SleepRoutine(int completedDay, Action onMidnightReached)
    {
        isSleeping = true;
        NPCDialogue.isDialogueActive = true; // Hareketi ve zamaný durdur

        // 1. Ekraný karart
        while (fadeAlpha < 1f)
        {
            fadeAlpha += Time.deltaTime * fadeSpeed;
            yield return null;
        }
        fadeAlpha = 1f;

        // 2. Arka planda yeni güne geç
        onMidnightReached?.Invoke();

        // 3. O geceye ait rüya metnini ve sesi seç
        if (completedDay == 1)
        {
            currentLines = night1Dream;
            PlayDreamSound(night1Sound);
        }
        else if (completedDay == 2)
        {
            currentLines = night2Dream;
            PlayDreamSound(night2Sound);
        }
        else
        {
            currentLines = defaultDream;
        }

        // 4. Alt yazýlarý otomatik akýt (Test ederken Space ile hýzlý geçilebilir)
        showingText = true;
        for (currentLineIndex = 0; currentLineIndex < currentLines.Length; currentLineIndex++)
        {
            float timer = 0f;
            while (timer < secondsPerLine)
            {
                timer += Time.deltaTime;
                if (Input.GetKeyDown(KeyCode.Space)) break;
                yield return null;
            }
        }
        showingText = false;

        if (audioSource != null && audioSource.isPlaying) audioSource.Stop();

        // 5. Ekraný tekrar aç (Sabah oldu)
        while (fadeAlpha > 0f)
        {
            fadeAlpha -= Time.deltaTime * fadeSpeed;
            yield return null;
        }
        fadeAlpha = 0f;

        NPCDialogue.isDialogueActive = false;
        isSleeping = false;
    }

    void PlayDreamSound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.clip = clip;
            audioSource.Play();
        }
    }

    void OnGUI()
    {
        if (fadeAlpha <= 0f) return;

        // Siyah ekran katmaný
        GUI.depth = -100;
        GUI.color = new Color(0f, 0f, 0f, fadeAlpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        // Ekranýn alt kýsmýnda sinematik alt yazý
        if (showingText && currentLines != null && currentLineIndex < currentLines.Length)
        {
            GUIStyle subStyle = new GUIStyle(GUI.skin.label);
            subStyle.fontSize = 22;
            subStyle.wordWrap = true;
            subStyle.richText = true;
            subStyle.alignment = TextAnchor.MiddleCenter;
            subStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 1f);

            float width = Screen.width * 0.75f;
            float height = 100f;
            float x = (Screen.width - width) / 2f;
            float y = Screen.height - height - 50f;

            GUI.Label(new Rect(x, y, width, height), currentLines[currentLineIndex], subStyle);
        }
    }
}