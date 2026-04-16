#if UNITY_EDITOR
using Automation.Datasets;
using UnityEditor;
using UnityEngine;


[CustomEditor(typeof(ConstructTypeDataset))]
public class ConstructTypeDatasetInspector : Editor
{
    private const string FolderPrefKey = "Automation_ConstructTypeDataset_Folder";

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Auto Populate", EditorStyles.boldLabel);

        // Persist the folder between selections
        string folder = EditorPrefs.GetString(FolderPrefKey, "Assets/Automation/Assets/ConstructTypes");

        EditorGUILayout.BeginHorizontal();
        folder = EditorGUILayout.TextField("Folder", folder);

        if (GUILayout.Button("Pick", GUILayout.Width(60)))
        {
            string absolute = EditorUtility.OpenFolderPanel("Select ConstructTypes Folder", Application.dataPath, "");
            if (!string.IsNullOrWhiteSpace(absolute))
            {
                string assetsPath = Application.dataPath.Replace("\\", "/");
                absolute = absolute.Replace("\\", "/");

                if (absolute.StartsWith(assetsPath))
                {
                    folder = "Assets" + absolute.Substring(assetsPath.Length);
                }
                else
                {
                    EditorUtility.DisplayDialog(
                        "Invalid folder",
                        "Please select a folder inside this project's Assets/ directory.",
                        "OK");
                }
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorPrefs.SetString(FolderPrefKey, folder);

        using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(folder)))
        {
            if (GUILayout.Button("Populate from Folder"))
            {
                var dataset = (ConstructTypeDataset)target;

                // Record for undo + mark dirty (the populator also marks dirty, but this makes Undo behave nicely)
                Undo.RecordObject(dataset, "Populate ConstructTypeDataset");
                ConstructTypeDatasetPopulator.Populate(dataset, folder);

                // Ensure inspector refreshes
                EditorUtility.SetDirty(dataset);
            }
        }

        EditorGUILayout.HelpBox(
            "This will find all assets of type ConstructType under the selected folder and assign them to 'constructs'.",
            MessageType.Info);
    }
}
#endif