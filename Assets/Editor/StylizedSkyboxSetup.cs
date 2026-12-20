using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StylizedSkyboxSetup
{
    private const string ShaderName = "Custom/StylizedDayNightSkybox";
    private const string MaterialFolder = "Assets/Art/Materials";
    private const string MaterialPath = "Assets/Art/Materials/M_StylizedDayNightSky.mat";
    private const string IslandScenePath = "Assets/Scenes/IslandScene.unity";

    [MenuItem("Tools/The Last Harvest/Setup Stylized Day-Night Skybox in IslandScene")]
    public static void SetupStylizedSkyboxInIslandScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Play Mode Aktif",
                "Lütfen Skybox kurulumunu çalıştırmadan önce Play Mode'dan çıkın.",
                "Tamam"
            );
            return;
        }

        Shader skyShader = Shader.Find(ShaderName);
        if (skyShader == null)
        {
            Debug.LogError($"[StylizedSkyboxSetup] '{ShaderName}' shader'ı bulunamadı! Assets/Art/Shaders/StylizedDayNightSkybox.shader derleme durumunu kontrol edin.");
            return;
        }

        // 1. M_StylizedDayNightSky.mat oluştur veya güncelle
        EnsureFolder(MaterialFolder);
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (skyMat == null)
        {
            skyMat = new Material(skyShader);
            AssetDatabase.CreateAsset(skyMat, MaterialPath);
        }
        else
        {
            skyMat.shader = skyShader;
            EditorUtility.SetDirty(skyMat);
        }

        // 2. IslandScene açık değilse aç
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() || activeScene.path != IslandScenePath)
        {
            if (!File.Exists(IslandScenePath))
            {
                Debug.LogError($"[StylizedSkyboxSetup] '{IslandScenePath}' sahnesi bulunamadı.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            activeScene = EditorSceneManager.OpenScene(IslandScenePath, OpenSceneMode.Single);
        }

        // 3. Sahnedeki DayNightCycle ve Directional Light objelerini bul
        DayNightCycle dayNight = Object.FindAnyObjectByType<DayNightCycle>();
        Light dirLight = dayNight != null ? dayNight.directionalLight : null;
        if (dirLight == null)
        {
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    dirLight = lights[i];
                    break;
                }
            }
        }

        // 4. Lighting (RenderSettings) Skybox & Sun ataması
        RenderSettings.skybox = skyMat;
        if (dirLight != null)
        {
            RenderSettings.sun = dirLight;
        }

        // 5. SkyboxController bileşenini ekle veya mevcut olanı güncelle
        SkyboxController controller = Object.FindAnyObjectByType<SkyboxController>();
        if (controller == null)
        {
            GameObject hostObj = null;
            if (dayNight != null)
            {
                hostObj = dayNight.gameObject;
            }
            else
            {
                GameObject lightingRoot = GameObject.Find("--- Lighting & Camera ---");
                if (lightingRoot != null)
                {
                    GameObject child = new GameObject("SkyboxController");
                    child.transform.SetParent(lightingRoot.transform, false);
                    hostObj = child;
                }
                else
                {
                    hostObj = new GameObject("SkyboxController");
                    EditorSceneManager.MoveGameObjectToScene(hostObj, activeScene);
                }
            }

            controller = hostObj.AddComponent<SkyboxController>();
        }

        controller.skyboxMaterial = skyMat;
        controller.directionalLight = dirLight;
        controller.dayNightCycle = dayNight;
        controller.ApplyNow(forceGIUpdate: true);

        DynamicGI.UpdateEnvironment();

        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(skyMat);
        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(activeScene);

        Selection.activeGameObject = controller.gameObject;
        SceneView.RepaintAll();

        Debug.Log(
            $"[StylizedSkyboxSetup] Kurulum tamamlandı!\n" +
            $"• Shader: {ShaderName}\n" +
            $"• Materyal: {MaterialPath} -> RenderSettings.skybox atandı\n" +
            $"• SkyboxController: '{controller.gameObject.name}' objesine eklendi ve IslandScene kaydedildi."
        );
    }

    static void EnsureFolder(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;

        string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetFolderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
