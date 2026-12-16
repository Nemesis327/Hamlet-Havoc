using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Prépare la scène ouverte pour la partie 1v1 locale, sans éditer les fichiers à la main :
/// - ajoute <see cref="MatchController"/> à l'objet GameRules ;
/// - ajoute les écrans de match (<see cref="MatchScreens"/> : menu, transition, pause, fin) en dernier dans le Canvas ;
/// - retire le panneau de débogage (boutons de triche) ;
/// - retire les bâtiments posés à la main dans la scène (chaque joueur part d'un village vide avec sa Maison) ;
/// - vérifie que la Maison est bien le bâtiment principal posé automatiquement ;
/// - habille le menu principal : logo et combat animé en fond (<see cref="MenuBattle"/>).
/// Relançable sans risque. La scène reste à enregistrer (Ctrl+S).
/// </summary>
public static class MatchSetupTool
{
    private const string MaisonPath = "Assets/Prefabs/Building/Maison.prefab";
    private static readonly string[] DebugObjectNames = { "Debug Panel" };
    private const string LogoPath = "Assets/Sprites/UI/HamletHavocLogo.png";

    /// <summary>Champs de <see cref="MenuBattle"/> et prefabs utilisés par le combat du menu.</summary>
    private static readonly (string field, string path)[] MenuBattlePrefabs =
    {
        ("house", MaisonPath),
        ("farm", "Assets/Prefabs/Building/Ferme.prefab"),
        ("bank", "Assets/Prefabs/Building/Banque.prefab"),
        ("training", "Assets/Prefabs/Building/Chapiteau.prefab"),
        ("cannon", "Assets/Prefabs/Building/Canon.prefab"),
        ("wall", "Assets/Prefabs/Building/Rempart.prefab"),
        ("bomb", "Assets/Prefabs/Building/Bombe.prefab"),
        ("archer", "Assets/Prefabs/Unit/Archer Variant.prefab"),
        ("paladin", "Assets/Prefabs/Unit/Paladin Variant.prefab"),
        ("clown", "Assets/Prefabs/Unit/Clown Variant.prefab"),
        ("doctor", "Assets/Prefabs/Unit/MédecinDePeste Variant.prefab"),
        ("ninja", "Assets/Prefabs/Unit/Ninja Variant.prefab"),
        ("priest", "Assets/Prefabs/Unit/Prêtre Variant.prefab"),
    };

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string BuildPath = "Builds/Windows/Hamlet Havoc.exe";

    /// <summary>
    /// Ligne de commande (Unity fermé) : ouvre la scène, applique <see cref="Run"/> et enregistre.
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod MatchSetupTool.RunAndSaveScene
    /// </summary>
    public static void RunAndSaveScene()
    {
        EditorSceneManager.OpenScene(ScenePath);
        Run();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("Scène enregistrée : " + ScenePath);
    }

    /// <summary>Construit le jeu pour Windows dans Builds/Windows (dossier ignoré par git).</summary>
    [MenuItem("SAE/Construire le jeu (Windows)")]
    public static void BuildWindows()
    {
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = BuildPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("Construction : " + report.summary.result + " (" + report.summary.totalErrors + " erreur(s)) → " + BuildPath);
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    [MenuItem("SAE/Configurer la partie 1v1 (menu, transitions, sans débogage)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Quittez le mode Play avant de configurer la scène.");
            return;
        }

        List<string> done = new List<string>();

        GameRules rules = Object.FindAnyObjectByType<GameRules>(FindObjectsInactive.Include);
        if (rules == null)
        {
            Debug.LogError("Aucun GameRules dans la scène ouverte : ouvrez Assets/Scenes/SampleScene.unity.");
            return;
        }
        if (rules.GetComponent<GameTimers>() == null)
        {
            Undo.AddComponent<GameTimers>(rules.gameObject);
            done.Add("GameTimers ajouté");
        }
        if (rules.GetComponent<MatchController>() == null)
        {
            Undo.AddComponent<MatchController>(rules.gameObject);
            done.Add("MatchController ajouté à " + rules.name);
        }

        MatchScreens screens = Object.FindAnyObjectByType<MatchScreens>(FindObjectsInactive.Include);
        if (screens == null)
        {
            SelectionBar bar = Object.FindAnyObjectByType<SelectionBar>(FindObjectsInactive.Include);
            Canvas canvas = bar != null ? bar.GetComponentInParent<Canvas>() : Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("Aucun Canvas dans la scène pour les écrans de match.");
                return;
            }
            GameObject go = new GameObject("Match Screens", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Match Screens");
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(canvas.transform, false);
            screens = go.AddComponent<MatchScreens>();
            done.Add("écrans de match ajoutés");
        }
        // Par-dessus la barre, l'écran de recrutement et le bandeau.
        screens.transform.SetAsLastSibling();
        SetUpMainMenu(rules.gameObject, screens, done);

        foreach (string name in DebugObjectNames)
        {
            foreach (Transform candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (candidate == null || candidate.name != name || candidate.gameObject.scene.IsValid() == false) continue;
                Undo.DestroyObjectImmediate(candidate.gameObject);
                done.Add("« " + name + " » retiré");
            }
        }

        int removed = 0;
        foreach (BuildingObject building in Object.FindObjectsByType<BuildingObject>(FindObjectsInactive.Include))
        {
            if (building == null || !building.gameObject.scene.IsValid()) continue;
            Undo.DestroyObjectImmediate(building.gameObject);
            removed++;
        }
        if (removed > 0) done.Add(removed + " bâtiment(s) posé(s) à la main retiré(s)");

        PlacementSystem placement = Object.FindAnyObjectByType<PlacementSystem>(FindObjectsInactive.Include);
        BuildingObject maison = AssetDatabase.LoadAssetAtPath<BuildingObject>(MaisonPath);
        if (placement != null && maison != null)
        {
            SerializedObject serialized = new SerializedObject(placement);
            SerializedProperty central = serialized.FindProperty("centralBuildingPrefab");
            if (central.objectReferenceValue == null)
            {
                central.objectReferenceValue = maison;
                serialized.ApplyModifiedProperties();
                done.Add("Maison posée automatiquement");
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Partie 1v1 configurée : " + (done.Count > 0 ? string.Join(", ", done) : "rien à changer")
                  + ". Enregistrez la scène (Ctrl+S).");
    }

    /// <summary>Donne le logo aux écrans et les prefabs au combat animé du menu.</summary>
    private static void SetUpMainMenu(GameObject managers, MatchScreens screens, List<string> done)
    {
        Sprite logo = ImportLogo();
        if (logo == null) Debug.LogWarning("Logo introuvable : " + LogoPath);
        else if (SetIfDifferent(screens, "logo", logo)) done.Add("logo du menu");

        MenuBattle battle = managers.GetComponent<MenuBattle>();
        if (battle == null)
        {
            battle = Undo.AddComponent<MenuBattle>(managers);
            done.Add("combat animé du menu ajouté");
        }
        foreach ((string field, string path) in MenuBattlePrefabs)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Combattant combatant = prefab != null ? prefab.GetComponent<Combattant>() : null;
            if (combatant == null) Debug.LogWarning("Combat du menu : prefab introuvable " + path);
            else if (SetIfDifferent(battle, field, combatant)) done.Add("combat du menu : " + prefab.name);
        }
    }

    private static Sprite ImportLogo()
    {
        TextureImporter importer = AssetImporter.GetAtPath(LogoPath) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
            || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
    }

    private static bool SetIfDifferent(Object target, string field, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property.objectReferenceValue == value) return false;
        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
        return true;
    }
}
