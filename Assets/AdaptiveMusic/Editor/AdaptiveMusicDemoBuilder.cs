using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AdaptiveMusic.EditorTools
{
    /// <summary>
    /// Menü: Tools > Adaptif Müzik > Demo Sahnesini Kur
    ///
    /// Tek tıkla deneme sahnesini kurar:
    ///   A - Kasaba  --(crossfade)-->  B - Liman  --(ritme bağlı)-->  C - Orman Girişi  --(katmanlı)-->  D - Derin Orman
    /// Bölgeler arasında kapılı duvarlar, izometrik kamera, oyuncu, müzik yöneticisi ve debug ekranı eklenir.
    /// </summary>
    public static class AdaptiveMusicDemoBuilder
    {
        const string Root = "Assets/AdaptiveMusic";
        const string AudioDir = Root + "/Audio";
        const string CueDir = Root + "/Cues";
        const string MatDir = Root + "/Materials";
        const string SceneDir = Root + "/Scenes";
        const string ScenePath = SceneDir + "/AdaptiveMusicDemo.unity";

        const float ZoneSize = 18f;
        const float DoorWidth = 4f;

        [MenuItem("Tools/Adaptif Müzik/Demo Sahnesini Kur", priority = 0)]
        public static void BuildDemoScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Adaptif Müzik", "Önce Play modundan çık.", "Tamam");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Adaptif Müzik",
                    "Demo sahnesi zaten var. Yeniden kurulsun mu?\n(Bu sahnede elle yaptığın değişiklikler silinir.)",
                    "Yeniden kur", "Vazgeç"))
                return;

            EnsureFolder(CueDir);
            EnsureFolder(MatDir);
            EnsureFolder(SceneDir);

            // ---------------------------------------------------------- müzik parçaları (cue)
            var cueA = CreateCue("Cue_A_Kasaba", "Kasaba", 90, new[] { "A_Kasaba_90bpm.wav" }, null);
            var cueB = CreateCue("Cue_B_Liman", "Liman", 120, new[] { "B_Liman_120bpm.wav" }, null);
            var cueOrman = CreateCue("Cue_Orman", "Orman (4 katman)", 100,
                new[] { "Orman_1_Bas_100bpm.wav", "Orman_2_Davul_100bpm.wav", "Orman_3_Pad_100bpm.wav", "Orman_4_Melodi_100bpm.wav" },
                new[] { "Bas", "Davul", "Pad", "Melodi" });
            if (cueA == null || cueB == null || cueOrman == null) return;
            AssetDatabase.SaveAssets();

            // ---------------------------------------------------------- malzemeler
            var mFloorA = CreateMaterial("Zemin_A_Kasaba", new Color(0.82f, 0.72f, 0.52f));
            var mFloorB = CreateMaterial("Zemin_B_Liman", new Color(0.86f, 0.8f, 0.62f));
            var mFloorC = CreateMaterial("Zemin_C_OrmanGirisi", new Color(0.45f, 0.65f, 0.35f));
            var mFloorD = CreateMaterial("Zemin_D_DerinOrman", new Color(0.18f, 0.36f, 0.2f));
            var mWall = CreateMaterial("Duvar", new Color(0.55f, 0.5f, 0.48f));
            var mHouse = CreateMaterial("Ev", new Color(0.93f, 0.9f, 0.84f));
            var mRoof = CreateMaterial("Cati", new Color(0.7f, 0.25f, 0.2f));
            var mWater = CreateMaterial("Su", new Color(0.2f, 0.45f, 0.75f));
            var mWood = CreateMaterial("Tahta", new Color(0.45f, 0.3f, 0.18f));
            var mLeaf = CreateMaterial("Yaprak", new Color(0.2f, 0.5f, 0.22f));
            var mLeafDark = CreateMaterial("YaprakKoyu", new Color(0.08f, 0.28f, 0.14f));
            var mPlayer = CreateMaterial("Oyuncu", new Color(1f, 0.55f, 0.1f));
            AssetDatabase.SaveAssets();

            // ---------------------------------------------------------- sahne
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();

            var world = new GameObject("Dunya").transform;

            var zA = CreateZone(world, 0, "A - Kasaba", cueA, null, mFloorA, new Color(1f, 0.8f, 0.4f, 0.15f));
            var zB = CreateZone(world, 1, "B - Liman", cueB, null, mFloorB, new Color(0.3f, 0.6f, 1f, 0.15f));
            var zC = CreateZone(world, 2, "C - Orman Girişi", cueOrman, new[] { true, false, true, false }, mFloorC, new Color(0.4f, 1f, 0.4f, 0.15f));
            var zD = CreateZone(world, 3, "D - Derin Orman", cueOrman, new[] { true, true, true, true }, mFloorD, new Color(0.1f, 0.6f, 0.2f, 0.15f));

            BuildWalls(world, 4, mWall);
            DecorateTown(zA.transform, mHouse, mRoof, mWood);
            DecorateHarbor(zB.transform, mWater, mWood);
            DecorateForest(zC.transform, 7, 11, mWood, mLeaf);
            DecorateForest(zD.transform, 22, 23, mWood, mLeafDark);

            // ---------------------------------------------------------- oyuncu
            var player = new GameObject("Oyuncu") { tag = "Player" };
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2f;
            cc.radius = 0.4f;
            var body = Primitive(PrimitiveType.Capsule, "Govde", player.transform, new Vector3(0f, 1f, 0f), new Vector3(0.8f, 1f, 0.8f), mPlayer, false);
            Primitive(PrimitiveType.Cube, "Burun", body.transform, new Vector3(0f, 0.45f, 0.5f), new Vector3(0.35f, 0.2f, 0.35f), mWood, false);
            var controller = player.AddComponent<IsometricPlayerController>();

            // ---------------------------------------------------------- kamera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.17f);
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<IsometricCameraFollow>();
            follow.target = player.transform;
            follow.SnapToTarget();
            controller.cameraTransform = camGo.transform;

            // ---------------------------------------------------------- müzik yöneticisi
            var mgrGo = new GameObject("AdaptiveMusicManager");
            var mgr = mgrGo.AddComponent<AdaptiveMusicManager>();
            mgr.transitions = new List<MusicTransitionRule>
            {
                new MusicTransitionRule { from = zA, to = zB, type = MusicTransitionType.Crossfade, duration = 2.5f },
                new MusicTransitionRule { from = zB, to = zC, type = MusicTransitionType.BeatSynced, duration = 0.25f, syncPoint = BeatSyncPoint.NextBar },
                new MusicTransitionRule { from = zC, to = zD, type = MusicTransitionType.Layered, duration = 2f },
            };
            var overlay = mgrGo.AddComponent<MusicDebugOverlay>();
            overlay.manager = mgr;

            // ---------------------------------------------------------- kaydet
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);

            Selection.activeGameObject = mgrGo;
            Debug.Log("[AdaptifMüzik] Demo sahnesi kuruldu: " + ScenePath + "  -> Play'e bas, WASD ile A'dan D'ye yürü.");
            EditorUtility.DisplayDialog("Adaptif Müzik",
                "Demo sahnesi hazır!\n\nPlay'e bas ve WASD ile yürü:\n" +
                "A -> B : Crossfade\nB -> C : Ritme bağlı (ölçü başında)\nC -> D : Katmanlı (aynı parça, yeni katmanlar)\n\nF1: debug paneli",
                "Tamam");
        }

        [MenuItem("Tools/Adaptif Müzik/Demo Sahnesini Aç", priority = 1)]
        public static void OpenDemoScene()
        {
            if (!File.Exists(ScenePath))
            {
                if (EditorUtility.DisplayDialog("Adaptif Müzik", "Demo sahnesi henüz yok. Şimdi kurulsun mu?", "Kur", "Vazgeç"))
                    BuildDemoScene();
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        // ================================================================== yardımcılar
        static MusicZone CreateZone(Transform parent, int index, string zoneName, MusicCue cue, bool[] layers, Material floor, Color gizmo)
        {
            var go = new GameObject("Bolge_" + (char)('A' + index));
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(index * ZoneSize, 0f, 0f);

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2f, 0f);
            trigger.size = new Vector3(ZoneSize, 4f, ZoneSize);

            var zone = go.AddComponent<MusicZone>();
            zone.zoneName = zoneName;
            zone.cue = cue;
            zone.activeLayers = layers;
            zone.gizmoColor = gizmo;

            Primitive(PrimitiveType.Cube, "Zemin", go.transform, new Vector3(0f, -0.1f, 0f), new Vector3(ZoneSize, 0.2f, ZoneSize), floor, true);
            return zone;
        }

        static void BuildWalls(Transform parent, int zoneCount, Material m)
        {
            var root = new GameObject("Duvarlar").transform;
            root.SetParent(parent, false);

            float half = ZoneSize * 0.5f;
            float minX = -half, maxX = (zoneCount - 1) * ZoneSize + half;
            float length = maxX - minX, midX = (minX + maxX) * 0.5f;
            const float outerH = 1f, innerH = 1.6f, t = 0.4f;

            // dış sınırlar
            Primitive(PrimitiveType.Cube, "Dis_Kuzey", root, new Vector3(midX, outerH / 2, half), new Vector3(length + t, outerH, t), m, true);
            Primitive(PrimitiveType.Cube, "Dis_Guney", root, new Vector3(midX, outerH / 2, -half), new Vector3(length + t, outerH, t), m, true);
            Primitive(PrimitiveType.Cube, "Dis_Bati", root, new Vector3(minX, outerH / 2, 0f), new Vector3(t, outerH, ZoneSize), m, true);
            Primitive(PrimitiveType.Cube, "Dis_Dogu", root, new Vector3(maxX, outerH / 2, 0f), new Vector3(t, outerH, ZoneSize), m, true);

            // bölgeler arası kapılı duvarlar
            float seg = (ZoneSize - DoorWidth) * 0.5f;
            float segCenter = DoorWidth * 0.5f + seg * 0.5f;
            for (int i = 0; i < zoneCount - 1; i++)
            {
                float x = i * ZoneSize + half;
                string n = $"Kapi_{(char)('A' + i)}{(char)('A' + i + 1)}";
                Primitive(PrimitiveType.Cube, n + "_1", root, new Vector3(x, innerH / 2, segCenter), new Vector3(t, innerH, seg), m, true);
                Primitive(PrimitiveType.Cube, n + "_2", root, new Vector3(x, innerH / 2, -segCenter), new Vector3(t, innerH, seg), m, true);
            }
        }

        static void DecorateTown(Transform zone, Material wall, Material roof, Material wood)
        {
            var root = Group("Dekor", zone);
            Vector3[] spots = { new Vector3(-5f, 0, 5.5f), new Vector3(4.5f, 0, 5.5f), new Vector3(-5f, 0, -5.5f), new Vector3(4.5f, 0, -5.5f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var house = Group("Ev_" + (i + 1), root);
                house.localPosition = spots[i];
                Primitive(PrimitiveType.Cube, "Govde", house, new Vector3(0, 1.2f, 0), new Vector3(3.2f, 2.4f, 3f), wall, true);
                var r = Primitive(PrimitiveType.Cube, "Cati", house, new Vector3(0, 2.6f, 0), new Vector3(2.4f, 2.4f, 3.2f), roof, false);
                r.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                Primitive(PrimitiveType.Cube, "Kapi", house, new Vector3(0, 0.7f, spots[i].z > 0 ? -1.52f : 1.52f), new Vector3(0.8f, 1.4f, 0.05f), wood, false);
            }
            Primitive(PrimitiveType.Cylinder, "Kuyu", root, new Vector3(-6.5f, 0.45f, 0f), new Vector3(1.4f, 0.45f, 1.4f), wall, true);
        }

        static void DecorateHarbor(Transform zone, Material water, Material wood)
        {
            var root = Group("Dekor", zone);
            Primitive(PrimitiveType.Cube, "Deniz", root, new Vector3(0, 0.02f, 6.3f), new Vector3(ZoneSize - 0.6f, 0.06f, 4.8f), water, false);
            // suya girilmesin diye görünmez engel
            var block = Primitive(PrimitiveType.Cube, "DenizEngel", root, new Vector3(0, 0.5f, 6.3f), new Vector3(ZoneSize - 0.6f, 1f, 4.8f), null, true);
            Object.DestroyImmediate(block.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(block.GetComponent<MeshFilter>());

            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -4f : 4f;
                Primitive(PrimitiveType.Cube, "Iskele_" + (i + 1), root, new Vector3(x, 0.15f, 6f), new Vector3(1.6f, 0.12f, 5f), wood, false);
            }
            Vector3[] barrels = { new Vector3(-6.5f, 0, -3f), new Vector3(-5.6f, 0, -3.6f), new Vector3(6f, 0, -5f), new Vector3(6.8f, 0, -4.2f), new Vector3(1.5f, 0, -6.5f) };
            foreach (var b in barrels)
                Primitive(PrimitiveType.Cylinder, "Fici", root, b + new Vector3(0, 0.5f, 0), new Vector3(0.8f, 0.5f, 0.8f), wood, true);
        }

        static void DecorateForest(Transform zone, int count, int seed, Material trunk, Material leaf)
        {
            var root = Group("Dekor", zone);
            var rng = new System.Random(seed);
            float lim = ZoneSize * 0.5f - 1.2f;
            int placed = 0, guard = 0;
            var used = new List<Vector2>();
            while (placed < count && guard++ < 500)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * lim;
                float z = (float)(rng.NextDouble() * 2 - 1) * lim;
                if (Mathf.Abs(z) < 2.6f) continue;                          // kapıdan kapıya yol açık kalsın
                var p = new Vector2(x, z);
                if (used.Any(u => (u - p).sqrMagnitude < 4f)) continue;    // ağaçlar üst üste binmesin
                used.Add(p);

                float h = 2f + (float)rng.NextDouble() * 2f;
                var tree = Group("Agac_" + (++placed), root);
                tree.localPosition = new Vector3(x, 0, z);
                Primitive(PrimitiveType.Cylinder, "Govde", tree, new Vector3(0, h * 0.5f, 0), new Vector3(0.4f, h * 0.5f, 0.4f), trunk, true);
                float s = 1.8f + (float)rng.NextDouble() * 1.2f;
                Primitive(PrimitiveType.Sphere, "Yaprak", tree, new Vector3(0, h + s * 0.3f, 0), new Vector3(s, s * 1.2f, s), leaf, false);
            }
        }

        static void SetupLighting()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.color = new Color(1f, 0.96f, 0.88f);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);
        }

        static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static MusicCue CreateCue(string assetName, string display, float bpm, string[] files, string[] layerNames)
        {
            var clips = new AudioClip[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                string path = AudioDir + "/" + files[i];
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer != null && AdaptiveMusicAudioPostprocessor.Apply(importer))
                    importer.SaveAndReimport();

                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clips[i] == null)
                {
                    EditorUtility.DisplayDialog("Adaptif Müzik", "Ses dosyası bulunamadı:\n" + path +
                        "\n\nAssets/AdaptiveMusic/Audio klasörünü kontrol et.", "Tamam");
                    return null;
                }
            }

            string cuePath = CueDir + "/" + assetName + ".asset";
            var cue = AssetDatabase.LoadAssetAtPath<MusicCue>(cuePath);
            if (cue == null)
            {
                cue = ScriptableObject.CreateInstance<MusicCue>();
                AssetDatabase.CreateAsset(cue, cuePath);
            }
            cue.displayName = display;
            cue.bpm = bpm;
            cue.beatsPerBar = 4;
            cue.layers = clips;
            cue.layerNames = layerNames;
            EditorUtility.SetDirty(cue);
            return cue;
        }

        static Material CreateMaterial(string name, Color color)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void AddSceneToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
