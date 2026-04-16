#if UNITY_EDITOR
using System.Linq;
using Automation.Classes;
using Automation.Datasets;
using UnityEditor;
using UnityEngine;

public static class ConstructTypeDatasetPopulator
{
    public static void Populate(ConstructTypeDataset database, string folder)
    {
        string[] guids = AssetDatabase.FindAssets("t:ConstructType", new[] { folder });
        var assets = guids
            .Select(g => AssetDatabase.GUIDToAssetPath(g))
            .Select(p => AssetDatabase.LoadAssetAtPath<ConstructType>(p))
            .Where(a => a != null)
            .ToList();

        database.constructs = assets;
        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();
    }
}
#endif