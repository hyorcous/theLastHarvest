using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuFixTool
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string IntroScenePath = "Assets/Scenes/IntroScene.unity";

    private static readonly string[] RequiredBuildScenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/Scenes/IntroScene.unity",
        "Assets/Scenes/IslandScene.unity",
        "Assets/Scenes/HouseInteriorScene.unity",
        "Assets/Scenes/PlayerRoomScene.unity"
    };

    [MenuItem("Tools/The Last Harvest/Verify & Fix MainMenu and Build Settings")]
    public static void VerifyAndFixMainMenuAndBuildSettings()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[MainMenuFixTool] Play Mode aktifken çalıştırılamaz.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [MainMenu & Build Settings Teşhis / Düzeltme Raporu] ==========");

        // 1. EditorBuildSettings.scenes güncelle (MainMenu = 0, ardından IslandScene, HouseInteriorScene, PlayerRoomScene, IntroScene)
        FixBuildSettings(sb);

        // 2. MainMenu sahnesini aç ve incele/düzelt
        if (!File.Exists(MainMenuScenePath))
        {
            Debug.LogError($"[MainMenuFixTool] Sahne bulunamadı: {MainMenuScenePath}");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, MainMenuScenePath, StringComparison.OrdinalIgnoreCase))
        {
            scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        }

        // 3. EventSystem ve Input Modülü kontrolü
        VerifyAndFixEventSystem(sb);

        // 4. Canvas, GraphicRaycaster, Raycast engelleri ve Button OnClick bağlantıları
        VerifyAndFixCanvasAndButtons(sb);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        // 5. IntroScene sahnesini aç, nextSceneName -> IslandScene ve bileşenleri doğrula, kaydet
        VerifyAndFixIntroScene(sb);

        // 6. MainMenu sahnesine geri dön ve proje ayarlarını kaydet
        EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine("• MainMenu, IntroScene ve EditorBuildSettings kaydedildi.");
        sb.AppendLine("==========================================================================");
        Debug.Log(sb.ToString());
    }

    static void VerifyAndFixIntroScene(StringBuilder sb)
    {
        if (!File.Exists(IntroScenePath))
        {
            sb.AppendLine($"• UYARI: Intro sahnesi bulunamadı: {IntroScenePath}");
            return;
        }

        Scene introScene = EditorSceneManager.OpenScene(IntroScenePath, OpenSceneMode.Single);
        IntroCutscene intro = UnityEngine.Object.FindFirstObjectByType<IntroCutscene>(FindObjectsInactive.Include);
        if (intro == null)
        {
            sb.AppendLine("• HATA: IntroScene içinde IntroCutscene bileşeni bulunamadı!");
            return;
        }

        string oldNext = intro.nextSceneName;
        if (string.IsNullOrEmpty(oldNext) || oldNext == "FarmScene" || oldNext == "TownScene")
        {
            intro.nextSceneName = "IslandScene";
            EditorUtility.SetDirty(intro);
            sb.AppendLine($"• IntroCutscene.nextSceneName güncellendi: '{oldNext}' -> 'IslandScene'");
        }
        else
        {
            sb.AppendLine($"• IntroCutscene.nextSceneName doğrulandı: '{oldNext}'");
        }

        sb.AppendLine($"• IntroCutscene referansları: panelImage={(intro.panelImage != null)}, subtitleText={(intro.subtitleText != null)}, storyPanels={(intro.storyPanels != null ? intro.storyPanels.Length : 0)}, subtitles={(intro.subtitles != null ? intro.subtitles.Length : 0)}");

        VerifyAndFixEventSystem(sb);

        Canvas introCanvas = intro.GetComponentInParent<Canvas>();
        if (introCanvas == null) introCanvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        if (introCanvas != null)
        {
            GraphicRaycaster raycaster = introCanvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null)
            {
                introCanvas.gameObject.AddComponent<GraphicRaycaster>();
                sb.AppendLine("• IntroScene Canvas üzerine GraphicRaycaster eklendi.");
            }
            else if (!raycaster.enabled)
            {
                raycaster.enabled = true;
                sb.AppendLine("• IntroScene Canvas GraphicRaycaster etkinleştirildi.");
            }
            else
            {
                sb.AppendLine($"• IntroScene Canvas doğrulandı: '{introCanvas.name}', GraphicRaycaster aktif.");
            }
        }

        EditorSceneManager.MarkSceneDirty(introScene);
        EditorSceneManager.SaveScene(introScene);
    }

    static void FixBuildSettings(StringBuilder sb)
    {
        EditorBuildSettingsScene[] oldScenes = EditorBuildSettings.scenes;
        int removedMissing = 0;
        for (int i = 0; i < oldScenes.Length; i++)
        {
            if (string.IsNullOrEmpty(oldScenes[i].path) || !File.Exists(oldScenes[i].path))
            {
                removedMissing++;
                sb.AppendLine($"• Silinmiş/geçersiz Build sahnesi temizlendi: '{oldScenes[i].path}'");
            }
        }

        List<EditorBuildSettingsScene> updated = new List<EditorBuildSettingsScene>();
        for (int i = 0; i < RequiredBuildScenes.Length; i++)
        {
            string path = RequiredBuildScenes[i];
            if (File.Exists(path))
            {
                updated.Add(new EditorBuildSettingsScene(path, true));
            }
            else
            {
                sb.AppendLine($"• UYARI: İstenen sahne diskte bulunamadı: {path}");
            }
        }

        EditorBuildSettings.scenes = updated.ToArray();

        sb.AppendLine($"• Build Settings güncellendi (toplam {updated.Count} aktif sahne, {removedMissing} geçersiz kayıt silindi):");
        for (int i = 0; i < updated.Count; i++)
        {
            sb.AppendLine($"    [{i}] {updated[i].path} (enabled={updated[i].enabled})");
        }
    }

    static void VerifyAndFixEventSystem(StringBuilder sb)
    {
        EventSystem[] systems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EventSystem primary = null;

        if (systems == null || systems.Length == 0)
        {
            GameObject esObj = new GameObject("EventSystem");
            primary = esObj.AddComponent<EventSystem>();
            sb.AppendLine("• Eksik EventSystem oluşturuldu.");
        }
        else
        {
            primary = systems[0];
            if (!primary.gameObject.activeSelf) primary.gameObject.SetActive(true);
            primary.enabled = true;

            for (int i = 1; i < systems.Length; i++)
            {
                if (systems[i] != null)
                {
                    systems[i].gameObject.SetActive(false);
                    sb.AppendLine($"• Fazla EventSystem devre dışı bırakıldı: {systems[i].name}");
                }
            }
        }

        // Projenin aktif Input ayarına göre uygun modül kontrolü
        // activeInputHandler == 2 (Both) veya 0 (Old) -> StandaloneInputModule uyumlu;
        // activeInputHandler == 1 (New Input System only) -> InputSystemUIInputModule gerekir.
        BaseInputModule existing = primary.GetComponent<BaseInputModule>();
        Type newInputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");

        bool isNewInputOnly = false;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        isNewInputOnly = true;
#endif

        if (isNewInputOnly && newInputModuleType != null)
        {
            if (existing == null || existing.GetType() != newInputModuleType)
            {
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
                primary.gameObject.AddComponent(newInputModuleType);
                sb.AppendLine("• EventSystem modülü InputSystemUIInputModule olarak güncellendi.");
            }
            else if (!existing.enabled)
            {
                existing.enabled = true;
                sb.AppendLine("• InputSystemUIInputModule etkinleştirildi.");
            }
        }
        else
        {
            if (existing == null)
            {
                primary.gameObject.AddComponent<StandaloneInputModule>();
                sb.AppendLine("• EventSystem üzerine StandaloneInputModule eklendi.");
            }
            else
            {
                if (!existing.enabled)
                {
                    existing.enabled = true;
                    sb.AppendLine($"• {existing.GetType().Name} etkinleştirildi.");
                }
                else
                {
                    sb.AppendLine($"• EventSystem doğrulandı: aktif, modül={existing.GetType().Name} (Input=Both uyumlu).");
                }
            }
        }

        EditorUtility.SetDirty(primary.gameObject);
    }

    static void VerifyAndFixCanvasAndButtons(StringBuilder sb)
    {
        MainMenuUI menuUI = UnityEngine.Object.FindFirstObjectByType<MainMenuUI>(FindObjectsInactive.Include);
        if (menuUI == null)
        {
            sb.AppendLine("• HATA: Sahnede MainMenuUI bileşeni bulunamadı!");
            return;
        }

        Canvas canvas = menuUI.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();

        if (canvas != null)
        {
            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null)
            {
                raycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();
                sb.AppendLine("• Canvas üzerine eksik GraphicRaycaster eklendi.");
            }
            else if (!raycaster.enabled)
            {
                raycaster.enabled = true;
                sb.AppendLine("• Canvas üzerindeki GraphicRaycaster etkinleştirildi.");
            }
            else
            {
                sb.AppendLine($"• Canvas doğrulandı: '{canvas.name}', GraphicRaycaster aktif.");
            }

            // Dekoratif Graphic (Button olmayan Image/RawImage/Text) raycastTarget = false doğrula
            int fixedDecorators = 0;
            Graphic[] graphics = canvas.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null) continue;
                bool isSelectableTarget = g.GetComponent<Selectable>() != null;
                if (!isSelectableTarget && g.raycastTarget)
                {
                    g.raycastTarget = false;
                    EditorUtility.SetDirty(g);
                    fixedDecorators++;
                    sb.AppendLine($"• Dekoratif raycast engeli kapatıldı: {g.name}");
                }
            }
            if (fixedDecorators == 0)
            {
                sb.AppendLine("• Dekoratif/overlay raycast engeli bulunmadı (tümü raycastTarget=false).");
            }
        }

        // Buton bağlantılarını doğrula (NewGameButton, LoadButton, SettingsButton, QuitButton)
        VerifyButton(menuUI, "NewGameButton", "OnNewGameClicked", menuUI.OnNewGameClicked, sb);
        Button loadBtn = VerifyButton(menuUI, "LoadButton", "OnLoadClicked", menuUI.OnLoadClicked, sb);
        VerifyButton(menuUI, "SettingsButton", "OnSettingsClicked", menuUI.OnSettingsClicked, sb);
        VerifyButton(menuUI, "QuitButton", "OnQuitClicked", menuUI.OnQuitClicked, sb);

        if (menuUI.loadButton == null && loadBtn != null)
        {
            menuUI.loadButton = loadBtn;
            EditorUtility.SetDirty(menuUI);
            sb.AppendLine("• MainMenuUI.loadButton referansı yeniden bağlandı.");
        }

        if (menuUI.saveInfoText == null)
        {
            GameObject infoObj = GameObject.Find("SaveInfo");
            if (infoObj != null)
            {
                menuUI.saveInfoText = infoObj.GetComponent<Text>();
                EditorUtility.SetDirty(menuUI);
                sb.AppendLine("• MainMenuUI.saveInfoText referansı yeniden bağlandı.");
            }
        }
    }

    static Button VerifyButton(MainMenuUI menuUI, string objName, string methodName, UnityAction action, StringBuilder sb)
    {
        GameObject go = GameObject.Find(objName);
        if (go == null)
        {
            sb.AppendLine($"• UYARI: '{objName}' objesi sahnede bulunamadı.");
            return null;
        }

        Button btn = go.GetComponent<Button>();
        if (btn == null)
        {
            sb.AppendLine($"• UYARI: '{objName}' üzerinde Button bileşeni yok.");
            return null;
        }

        if (!btn.interactable)
        {
            btn.interactable = true;
            EditorUtility.SetDirty(btn);
            sb.AppendLine($"• '{objName}' interactable=true yapıldı.");
        }

        Image img = go.GetComponent<Image>();
        if (img != null && !img.raycastTarget)
        {
            img.raycastTarget = true;
            EditorUtility.SetDirty(img);
            sb.AppendLine($"• '{objName}' Image.raycastTarget=true yapıldı.");
        }

        bool hasValidCall = false;
        int count = btn.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (btn.onClick.GetPersistentTarget(i) == menuUI &&
                btn.onClick.GetPersistentMethodName(i) == methodName)
            {
                hasValidCall = true;
                break;
            }
        }

        if (!hasValidCall)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                UnityEventTools.RemovePersistentListener(btn.onClick, i);
            }
            UnityEventTools.AddPersistentListener(btn.onClick, action);
            EditorUtility.SetDirty(btn);
            sb.AppendLine($"• '{objName}' OnClick -> MainMenuUI.{methodName} yeniden bağlandı.");
        }
        else
        {
            sb.AppendLine($"• '{objName}' doğrulandı (interactable=True, OnClick=MainMenuUI.{methodName}).");
        }

        return btn;
    }
}
