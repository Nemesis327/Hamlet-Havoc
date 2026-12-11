using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Met les bâtiments à jour sans éditer les fichiers à la main :
/// - nouveaux sprites (Assets/Sprites/Buildings) sur les prefabs ;
/// - l'Extracteur d'élixir devient la Ferme (nourriture), création de la Banque (argent) ;
/// - bâtiments de troupe : Chapiteau (Clown), Laboratoire (Médecin de peste), Atelier (Plombier), Dojo (Ninja),
///   Chapelle (Prêtre) ; chacun débloque sa troupe ;
/// - défenses ajoutées : Mortier mystique (dégâts de zone, angle mort), Arène (invoque un Paladin) et
///   Baliste magique (carreau qui transperce), créées à partir du Canon ; Brasero de givre (piège qui ralentit),
///   créé à partir de la Bombe (chiffres dans BalanceTool) ;
/// - animations de tous les bâtiments (BuildingAnimationTool) ;
/// - la Maison devient le bâtiment principal (posé automatiquement, 1 par joueur) ;
/// - scène ouverte : BO5, durées des phases, affichage de la phase, barre de sélection,
///   bâtiment principal, économie par manche.
/// Relançable sans risque. La scène reste à enregistrer (Ctrl+S).
/// </summary>
public static class BuildingSetupTool
{
    private const string BuildingFolder = "Assets/Prefabs/Building/";
    private const string MaisonPath = BuildingFolder + "Maison.prefab";
    private const string FermePath = BuildingFolder + "Ferme.prefab";
    private const string OldElixirPath = BuildingFolder + "Elexir.prefab";
    private const string BanquePath = BuildingFolder + "Banque.prefab";
    private const string CanonPath = BuildingFolder + "Canon.prefab";
    public const string MortierPath = BuildingFolder + "Mortier.prefab";
    public const string ArenePath = BuildingFolder + "Arene.prefab";
    public const string BalistePath = BuildingFolder + "Baliste.prefab";
    public const string BraseroPath = BuildingFolder + "Brasero.prefab";
    public const string PaladinPath = "Assets/Prefabs/Unit/Paladin Variant.prefab";
    private const string RempartPath = "Assets/Prefabs/Building/Rempart.prefab";
    private const string BombePath = "Assets/Prefabs/Building/Bombe.prefab";

    // Noms des bâtiments de troupe : nom affiché, nom du sprite et du prefab, et clé de déblocage des unités.
    public const string Chapiteau = "Chapiteau";
    public const string Laboratoire = "Laboratoire";
    public const string Atelier = "Atelier";
    public const string Dojo = "Dojo";
    public const string Chapelle = "Chapelle";

    private struct Training
    {
        public string Name, Unit, Description;
        public Vector2Int Size;
        public int Price, Hp;
    }

    /// <summary>Bâtiments de troupe : 1 par joueur, chacun débloque sa troupe (voir BalanceTool pour le lien côté unité).</summary>
    private static readonly Training[] Trainings =
    {
        new Training { Name = Chapiteau, Unit = "Clown", Size = new Vector2Int(3, 3), Price = 250, Hp = 600,
            Description = "Débloque le Clown au recrutement." },
        new Training { Name = Laboratoire, Unit = "Médecin de peste", Size = new Vector2Int(2, 2), Price = 250, Hp = 500,
            Description = "Débloque le Médecin de peste au recrutement." },
        new Training { Name = Atelier, Unit = "Plombier", Size = new Vector2Int(2, 2), Price = 250, Hp = 500,
            Description = "Débloque le Plombier au recrutement." },
        new Training { Name = Dojo, Unit = "Ninja", Size = new Vector2Int(3, 3), Price = 350, Hp = 650,
            Description = "Débloque le Ninja au recrutement." },
        new Training { Name = Chapelle, Unit = "Prêtre", Size = new Vector2Int(2, 2), Price = 350, Hp = 550,
            Description = "Débloque le Prêtre au recrutement." },
    };

    private static string TrainingPath(string name) => BuildingFolder + name + ".prefab";

    private static readonly string[] SpriteNames =
        { "Maison", "Banque", "Ferme", "Canon", "Mortier", "Arene", "Baliste", "Rempart", "Bombe", "Brasero",
          Chapiteau, Laboratoire, Atelier, Dojo, Chapelle };

    [MenuItem("SAE/Mettre à jour la scène (bâtiments, économie, phases)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Quittez le mode Play avant de mettre à jour les bâtiments.");
            return;
        }

        if (ConfigurePrefabs()) UpdateOpenScene();
    }

    /// <summary>Met à jour les prefabs (sprites, Maison, Ferme, Banque, bâtiments de troupe, puis équilibrage), sans toucher à la scène.</summary>
    public static bool ConfigurePrefabs()
    {
        ImportSprites();
        if (!PrepareFermeAndBanque()) return false;
        foreach (Training training in Trainings)
            if (!PrepareCopy<TrainingBuilding>(BanquePath, TrainingPath(training.Name))) return false;
        if (!PrepareCopy<MortarBuilding>(CanonPath, MortierPath)) return false;
        if (!PrepareCopy<ArenaBuilding>(CanonPath, ArenePath)) return false;
        if (!PrepareCopy<BallistaBuilding>(CanonPath, BalistePath)) return false;
        if (!PrepareCopy<FrostBrazierBuilding>(BombePath, BraseroPath)) return false;

        EditPrefab(MaisonPath, root => Configure(root, "Maison",
            "Bâtiment principal du village, posé automatiquement au centre. Le détruire donne un badge à l'attaquant.",
            "Maison", new Vector2Int(4, 4), price: 0, hp: 3000, score: 5, maxCount: 1, central: true, money: 0, food: 0));

        EditPrefab(FermePath, root => Configure(root, "Ferme",
            "Produit de la nourriture pour recruter des unités pendant la phase de préparation.",
            "Ferme", new Vector2Int(2, 2), price: 120, hp: 350, score: 1, maxCount: 3, central: false, money: 0, food: 70));

        EditPrefab(BanquePath, root => Configure(root, "Banque",
            "Produit de l'argent au début de chaque manche suivante.",
            "Banque", new Vector2Int(3, 3), price: 150, hp: 600, score: 2, maxCount: 3, central: false, money: 120, food: 0));

        foreach (Training training in Trainings)
        {
            Training t = training;
            EditPrefab(TrainingPath(t.Name), root =>
            {
                Configure(root, t.Name, t.Description, t.Name, t.Size, price: t.Price, hp: t.Hp, score: 2, maxCount: 1,
                    central: false, money: 0, food: 0);
                root.GetComponent<TrainingBuilding>().SetTrainedUnit(t.Unit);
            });
        }

        EditPrefab(MortierPath, root => ConfigureDefense(root, "Mortier mystique",
            "Défense lente qui tire en cloche des orbes arcaniques : dégâts de zone, mais angle mort au pied du mortier.",
            "Mortier", new Vector2Int(2, 2)));
        EditPrefab(ArenePath, root =>
        {
            ConfigureDefense(root, "Arène",
                "Colisée qui invoque un Paladin gardien quand une troupe ennemie approche.",
                "Arene", new Vector2Int(3, 3));
            root.GetComponent<ArenaBuilding>().SetSummonPrefab(AssetDatabase.LoadAssetAtPath<UnitObject>(PaladinPath));
        });
        EditPrefab(BalistePath, root => ConfigureDefense(root, "Baliste magique",
            "Très longue portée : son carreau lumineux transperce toutes les troupes alignées.",
            "Baliste", new Vector2Int(2, 2)));
        EditPrefab(BraseroPath, root => ConfigureDefense(root, "Brasero de givre",
            "Piège invisible : il s'embrase de flammes de glace et ralentit les troupes dans sa zone.",
            "Brasero", new Vector2Int(1, 1)));

        EditPrefab(CanonPath, root => ApplySprite(root, "Canon"));
        EditPrefab(RempartPath, root => ApplySprite(root, "Rempart"));
        EditPrefab(BombePath, root => ApplySprite(root, "Bombe"));

        AssetDatabase.SaveAssets();
        BalanceTool.Apply();
        BuildingAnimationTool.ConfigureAll();
        return true;
    }

    // ------------------------------------------------------------------
    // Sprites
    // ------------------------------------------------------------------

    private static void ImportSprites()
    {
        foreach (string name in SpriteNames)
        {
            string path = BuildingSpriteImporter.Folder + name + ".png";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("Sprite introuvable : " + path);
                continue;
            }
            BuildingSpriteImporter.Apply(importer);
            importer.SaveAndReimport();
        }
    }

    private static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(BuildingSpriteImporter.Folder + name + ".png");
    }

    // ------------------------------------------------------------------
    // Prefabs
    // ------------------------------------------------------------------

    private static bool PrepareFermeAndBanque()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FermePath) == null)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OldElixirPath) == null)
            {
                Debug.LogError("Ni " + FermePath + " ni " + OldElixirPath + " n'existent.");
                return false;
            }
            // Le renommage garde le GUID : les références existantes suivent.
            string error = AssetDatabase.RenameAsset(OldElixirPath, "Ferme");
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError("Renommage de l'Extracteur d'élixir impossible : " + error);
                return false;
            }
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(BanquePath) == null && !AssetDatabase.CopyAsset(FermePath, BanquePath))
        {
            Debug.LogError("Création de " + BanquePath + " impossible.");
            return false;
        }
        return true;
    }

    /// <summary>
    /// Crée le prefab <paramref name="path"/> en copiant <paramref name="source"/>, puis remplace son script de bâtiment
    /// par <typeparamref name="T"/> (bâtiments de troupe depuis la Banque, Mortier et Arène depuis le Canon).
    /// </summary>
    private static bool PrepareCopy<T>(string source, string path) where T : BuildingObject
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return true;
        if (!AssetDatabase.CopyAsset(source, path))
        {
            Debug.LogError("Création de " + path + " impossible.");
            return false;
        }

        EditPrefab(path, root =>
        {
            // Changer le script du composant garde ses réglages communs aux bâtiments.
            GameObject probe = new GameObject("Probe") { hideFlags = HideFlags.HideAndDontSave };
            MonoScript script = MonoScript.FromMonoBehaviour(probe.AddComponent<T>());
            Object.DestroyImmediate(probe);

            SerializedObject serialized = new SerializedObject(root.GetComponent<BuildingObject>());
            serialized.FindProperty("m_Script").objectReferenceValue = script;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        });
        return true;
    }

    private static void EditPrefab(string path, Action<GameObject> edit)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogError("Prefab introuvable : " + path);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = System.IO.Path.GetFileNameWithoutExtension(path);
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void Configure(GameObject root, string displayName, string description, string sprite,
        Vector2Int size, int price, int hp, int score, int maxCount, bool central, int money, int food)
    {
        BuildingObject building = root.GetComponent<BuildingObject>();
        if (building == null)
        {
            Debug.LogError(root.name + " n'a pas de BuildingObject.");
            return;
        }

        building.SetName(displayName);
        building.SetDescription(description);
        building.SetSize(size);
        building.SetPrice(price);
        building.SetHpMax(hp);
        building.SetScoreValue(score);
        building.SetMaxCount(maxCount);
        building.SetCentral(central);

        if (building is BaseBuilding producer)
        {
            producer.SetMoneyPerRound(money);
            producer.SetFoodPerRound(food);
        }

        ApplySprite(root, sprite);
    }

    /// <summary>Identité d'une défense ajoutée (les chiffres de combat, le prix et la limite sont dans BalanceTool).</summary>
    private static void ConfigureDefense(GameObject root, string displayName, string description, string sprite, Vector2Int size)
    {
        BuildingObject building = root.GetComponent<BuildingObject>();
        if (building == null)
        {
            Debug.LogError(root.name + " n'a pas de BuildingObject.");
            return;
        }
        building.SetName(displayName);
        building.SetDescription(description);
        building.SetSize(size);
        building.SetCentral(false);
        ApplySprite(root, sprite);
    }

    /// <summary>Met le sprite sur le prefab et cale le collider sur l'emprise du bâtiment.</summary>
    private static void ApplySprite(GameObject root, string spriteName)
    {
        Sprite sprite = LoadSprite(spriteName);
        if (sprite == null)
        {
            Debug.LogError("Sprite " + spriteName + " non importé.");
            return;
        }

        root.transform.localPosition = Vector3.zero;
        root.transform.localScale = Vector3.one;

        SpriteRenderer spriteRenderer = root.GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = root.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.drawMode = SpriteDrawMode.Simple;
        spriteRenderer.color = Color.white;
        spriteRenderer.flipX = false;
        spriteRenderer.flipY = false;

        BuildingObject building = root.GetComponent<BuildingObject>();
        if (building == null) return;
        building.SetSprite(sprite);

        BoxCollider2D box = root.GetComponent<BoxCollider2D>();
        if (box != null)
        {
            Vector2 footprint = new Vector2(Mathf.Max(1, building.GetSize().x), Mathf.Max(1, building.GetSize().y));
            box.size = footprint;
            box.offset = footprint / 2f;
        }
    }

    // ------------------------------------------------------------------
    // Scène
    // ------------------------------------------------------------------

    private static void UpdateOpenScene()
    {
        List<string> done = new List<string>();

        GameRules rules = Object.FindAnyObjectByType<GameRules>(FindObjectsInactive.Include);
        if (rules != null)
        {
            SerializedObject serialized = new SerializedObject(rules);
            serialized.FindProperty("maxRounds").intValue = 5;
            serialized.ApplyModifiedProperties();
            done.Add("BO5");

            // Durées jouables, seulement si elles sont encore aux valeurs de test (quelques secondes).
            GameTimers timers = rules.GetComponent<GameTimers>();
            if (timers != null && timers.GetPhaseDuration(GameRules.ConstructionPhase) <= 10f)
            {
                Undo.RecordObject(timers, "Durées des phases");
                timers.SetPhaseDurations(60f, 45f, 90f);
                EditorUtility.SetDirty(timers);
                done.Add("phases 60 / 45 / 90 s");
            }
        }

        // Écran de recrutement puis bandeau de phase, en derniers dans le Canvas :
        // l'écran gris couvre le terrain et la barre, le bandeau (bouton « Prêt ») reste au-dessus.
        RecruitmentScreen recruitment = EnsureUiComponent<RecruitmentScreen>("Recruitment Screen", done, "écran de recrutement ajouté");
        PhaseHud hud = EnsureUiComponent<PhaseHud>("Phase HUD", done, "affichage de la phase ajouté");
        if (recruitment != null && hud != null && recruitment.transform.parent == hud.transform.parent)
        {
            recruitment.transform.SetAsLastSibling();
            hud.transform.SetAsLastSibling();
        }

        BuildingObject maison = AssetDatabase.LoadAssetAtPath<BuildingObject>(MaisonPath);
        PlacementSystem placement = Object.FindAnyObjectByType<PlacementSystem>(FindObjectsInactive.Include);
        if (placement != null)
        {
            SerializedObject serialized = new SerializedObject(placement);
            serialized.FindProperty("centralBuildingPrefab").objectReferenceValue = maison;
            serialized.ApplyModifiedProperties();
            done.Add("Maison posée automatiquement");
        }

        SelectionBar bar = Object.FindAnyObjectByType<SelectionBar>(FindObjectsInactive.Include);
        if (bar != null)
        {
            var order = new List<string> { CanonPath, MortierPath, BalistePath, ArenePath, BombePath, BraseroPath, RempartPath, FermePath, BanquePath };
            foreach (Training training in Trainings) order.Add(TrainingPath(training.Name));
            SerializedObject serialized = new SerializedObject(bar);
            SerializedProperty list = serialized.FindProperty("buildingPrefabs");
            list.arraySize = order.Count;
            for (int i = 0; i < order.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<BuildingObject>(order[i]);
            serialized.ApplyModifiedProperties();
            done.Add("barre : Canon, Mortier, Baliste, Arène, Bombe, Brasero, Rempart, Ferme, Banque et les 5 bâtiments de troupe");
        }

        Money money = Object.FindAnyObjectByType<Money>(FindObjectsInactive.Include);
        if (money != null && money.GetComponent<PlayerEconomy>() == null)
        {
            Undo.AddComponent<PlayerEconomy>(money.gameObject);
            done.Add("PlayerEconomy ajouté à " + money.name);
        }

        int retargeted = RetargetDebugButtons();
        if (retargeted > 0) done.Add(retargeted + " bouton(s) de debug élixir → nourriture");

        int renamed = RenameDebugLabels();
        if (renamed > 0) done.Add(renamed + " libellé(s) de debug renommé(s)");

        int resprited = 0;
        foreach (BuildingObject building in Object.FindObjectsByType<BuildingObject>())
        {
            string spriteName = building.name == "Elexir" ? "Ferme" : building.name;
            if (Array.IndexOf(SpriteNames, spriteName) < 0) continue;
            SpriteRenderer spriteRenderer = building.GetComponent<SpriteRenderer>();
            Sprite sprite = LoadSprite(spriteName);
            if (spriteRenderer == null || sprite == null) continue;
            Undo.RecordObject(spriteRenderer, "Sprite bâtiment");
            spriteRenderer.sprite = sprite;
            resprited++;
        }
        if (resprited > 0) done.Add(resprited + " bâtiment(s) de la scène mis à jour");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Bâtiments mis à jour (prefabs enregistrés). Scène : " + string.Join(", ", done)
            + ". Enregistrez la scène (Ctrl+S).");
    }

    /// <summary>Trouve le composant d'interface dans la scène, ou le crée sous le Canvas de la barre de sélection.</summary>
    private static T EnsureUiComponent<T>(string objectName, List<string> done, string message) where T : Component
    {
        T existing = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        if (existing != null) return existing;

        SelectionBar bar = Object.FindAnyObjectByType<SelectionBar>(FindObjectsInactive.Include);
        Canvas canvas = bar != null ? bar.GetComponentInParent<Canvas>() : Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("Aucun Canvas dans la scène pour « " + objectName + " ».");
            return null;
        }

        GameObject go = new GameObject(objectName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, objectName);
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(canvas.transform, false);
        done.Add(message);
        return go.AddComponent<T>();
    }

    /// <summary>« Or » et « Élixir » deviennent « Argent » et « Nourriture » sur les boutons de debug.</summary>
    private static int RenameDebugLabels()
    {
        Dictionary<string, string> labels = new Dictionary<string, string>
        {
            { "+ Or", "+ Argent" }, { "- Or", "- Argent" },
            { "+ Élixir", "+ Nourriture" }, { "- Élixir", "- Nourriture" }
        };

        int count = 0;
        foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>())
        {
            if (!labels.TryGetValue(text.text, out string label)) continue;
            Undo.RecordObject(text, "Libellé de debug");
            text.text = label;
            EditorUtility.SetDirty(text);
            count++;
        }
        return count;
    }

    /// <summary>Les boutons de debug qui appelaient GainUnitMoney / LoseUnitMoney appellent GainFood / LoseFood.</summary>
    private static int RetargetDebugButtons()
    {
        int count = 0;
        foreach (Button button in Object.FindObjectsByType<Button>())
        {
            SerializedObject serialized = new SerializedObject(button);
            SerializedProperty calls = serialized.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (calls == null) continue;
            for (int i = 0; i < calls.arraySize; i++)
            {
                SerializedProperty method = calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_MethodName");
                if (method.stringValue == "GainUnitMoney") { method.stringValue = "GainFood"; count++; }
                else if (method.stringValue == "LoseUnitMoney") { method.stringValue = "LoseFood"; count++; }
            }
            serialized.ApplyModifiedProperties();
        }
        return count;
    }
}
