using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Ajoute à la barre de sélection de la scène ouverte les unités du dossier des prefabs
/// qui n'y sont pas encore. La scène reste à enregistrer (Ctrl+S).
/// </summary>
public static class SelectionBarTools
{
    private const string UnitFolder = "Assets/Prefabs/Unit";

    [MenuItem("SAE/Ajouter toutes les unités à la barre")]
    public static void AddAllUnits()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Quittez le mode Play avant de modifier la barre de sélection.");
            return;
        }

        SelectionBar bar = Object.FindAnyObjectByType<SelectionBar>(FindObjectsInactive.Include);
        if (bar == null)
        {
            Debug.LogError("Aucune SelectionBar dans la scène ouverte.");
            return;
        }

        SerializedObject serializedBar = new SerializedObject(bar);
        SerializedProperty list = serializedBar.FindProperty("unitPrefabs");

        HashSet<Object> present = new HashSet<Object>();
        for (int i = 0; i < list.arraySize; i++)
            present.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);

        // TestUnit sert aux tests : il n'est pas proposé au joueur.
        List<UnitObject> missing = AssetDatabase.FindAssets("t:Prefab", new[] { UnitFolder })
            .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
            .Select(prefab => prefab.GetComponent<UnitObject>())
            .Where(unit => unit != null && !(unit is TestUnit) && !present.Contains(unit))
            .OrderBy(unit => unit.GetPrice())
            .ThenBy(unit => unit.name)
            .ToList();

        foreach (UnitObject unit in missing)
        {
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = unit;
        }

        if (missing.Count == 0)
        {
            Debug.Log("La barre contient déjà toutes les unités.", bar);
            return;
        }

        serializedBar.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(bar.gameObject.scene);
        Debug.Log("Unités ajoutées à la barre : " + string.Join(", ", missing.Select(unit => unit.name))
            + ". Enregistrez la scène (Ctrl+S).", bar);
    }
}
