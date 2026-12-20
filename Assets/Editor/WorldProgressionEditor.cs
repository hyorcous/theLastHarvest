using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(WorldProgressionManager))]
public class WorldProgressionManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        WorldProgressionManager manager = (WorldProgressionManager)target;
        int previousPreviewDay = manager.editorPreviewDay;

        DrawDefaultInspector();

        if (!Application.isPlaying && manager.editorPreviewDay != previousPreviewDay)
        {
            manager.PreviewDayInEditor(manager.editorPreviewDay);
        }

        if (!Application.isPlaying)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Hızlı Aşama / Gün Önizleme (Play Mode Dışı)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int stage = 1; stage <= 4; stage++)
                {
                    bool isSelected = manager.editorPreviewDay == stage;
                    Color prevColor = GUI.backgroundColor;
                    if (isSelected) GUI.backgroundColor = new Color(0.55f, 0.88f, 0.55f);

                    if (GUILayout.Button($"Gün / Stage {stage}"))
                    {
                        Undo.RecordObject(manager, $"Preview Day {stage}");
                        manager.PreviewDayInEditor(stage);
                        EditorUtility.SetDirty(manager);
                    }

                    GUI.backgroundColor = prevColor;
                }
            }
        }
    }
}

[CustomEditor(typeof(WorldProgressionProps))]
public class WorldProgressionPropsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        WorldProgressionProps props = (WorldProgressionProps)target;
        int previousPreviewStage = props.editorPreviewStage;

        DrawDefaultInspector();

        if (!Application.isPlaying && props.editorPreviewStage != previousPreviewStage)
        {
            props.PreviewStageInEditor(props.editorPreviewStage);
        }

        if (!Application.isPlaying)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Hızlı Aşama Önizleme (Scene View)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int stage = 1; stage <= 4; stage++)
                {
                    bool isSelected = props.editorPreviewStage == stage;
                    Color prevColor = GUI.backgroundColor;
                    if (isSelected) GUI.backgroundColor = new Color(0.55f, 0.88f, 0.55f);

                    if (GUILayout.Button($"Stage {stage}"))
                    {
                        Undo.RecordObject(props, $"Preview Stage {stage}");
                        props.PreviewStageInEditor(stage);
                        EditorUtility.SetDirty(props);
                    }

                    GUI.backgroundColor = prevColor;
                }
            }
        }
    }
}
