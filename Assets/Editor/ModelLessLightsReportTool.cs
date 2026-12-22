using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ModelLessLightsReportTool
{
    [MenuItem("Tools/Lighting/Modelsiz Isiklari Listele")]
    public static void ListModelLessLights()
    {
        Light[] allLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<Light> modelLess = new List<Light>();
        List<Light> attached = new List<Light>();

        for (int i = 0; i < allLights.Length; i++)
        {
            Light l = allLights[i];
            if (l == null || l.type == LightType.Directional)
                continue;

            NightLightNode owningNode = l.GetComponentInParent<NightLightNode>(true);
            if (owningNode != null && owningNode.targetLight != null && owningNode.targetLight != l)
                owningNode = null;

            if (IslandNightLightingController.HasAttachedPhysicalModel(l, owningNode))
                attached.Add(l);
            else
                modelLess.Add(l);
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("========== [Modelsiz Işık Raporu (Directional Hariç)] ==========");
        sb.AppendLine($"• Taranan Directional dışı ışık sayısı: {attached.Count + modelLess.Count}");
        sb.AppendLine($"• Fiziksel modele bağlı lamba ışığı: {attached.Count}");
        sb.AppendLine($"• Modelsiz / boşta duran ışık sayısı: {modelLess.Count}");

        if (modelLess.Count == 0)
        {
            sb.AppendLine("• Harika! Sahnedeki tüm Point/Spot ışıklar bir fiziksel modele bağlı.");
        }
        else
        {
            sb.AppendLine("\n[Modelsiz Işıklar — Otomatik silinmedi, çalışma anında kapalı tutulur:]");
            for (int i = 0; i < modelLess.Count; i++)
            {
                Light l = modelLess[i];
                Vector3 pos = l.transform.position;
                sb.AppendLine(
                    $"  {i + 1}. {GetHierarchyPath(l.transform)} | Tür={l.type} | Aktif={l.gameObject.activeInHierarchy} | Enabled={l.enabled} | Intensity={l.intensity:0.##} | Pos=({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0})");
            }
        }

        sb.AppendLine("================================================================");
        Debug.Log(sb.ToString());
    }

    static string GetHierarchyPath(Transform t)
    {
        if (t == null) return "<null>";
        string path = t.name;
        Transform cur = t.parent;
        while (cur != null)
        {
            path = cur.name + "/" + path;
            cur = cur.parent;
        }
        return $"[{t.gameObject.scene.name}] {path}";
    }
}
