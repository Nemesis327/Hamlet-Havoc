using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Équilibrage des unités et des défenses : toutes les valeurs sont dans les tableaux ci-dessous.
/// Modifiez-les puis relancez le menu pour les appliquer aux prefabs.
/// (La Maison, la Ferme, la Banque et les bâtiments de troupe sont dans <see cref="BuildingSetupTool"/>, l'économie dans <see cref="EconomySettings"/>.)
/// </summary>
public static class BalanceTool
{
    private const string UnitFolder = "Assets/Prefabs/Unit";
    private const string CanonPath = "Assets/Prefabs/Building/Canon.prefab";
    private const string RempartPath = "Assets/Prefabs/Building/Rempart.prefab";
    private const string BombePath = "Assets/Prefabs/Building/Bombe.prefab";

    private struct UnitStats
    {
        public Type Type;
        public int Hp, Armor, AtkOnUnits, AtkOnBuildings, Price;
        public float Speed, Range;
        public string Building;
    }

    private static UnitStats Stats<T>(int hp, int armor, int atkOnUnits, int atkOnBuildings, float speed, float range, int price, string building)
        where T : UnitObject
    {
        return new UnitStats
        {
            Type = typeof(T), Hp = hp, Armor = armor, AtkOnUnits = atkOnUnits, AtkOnBuildings = atkOnBuildings,
            Speed = speed, Range = range, Price = price, Building = building
        };
    }

    //                                  PV  armure  vs unités  vs bâtiments  vitesse  portée  nourriture  bâtiment de troupe requis
    private static readonly UnitStats[] Units =
    {
        Stats<Archer>(        110, 0, 24, 20, 2.5f, 5f,   50,  ""),
        Stats<Paladin>(       380, 4, 35, 35, 2.2f, 1f,   100, ""),
        Stats<Clown>(         230, 2, 30, 40, 2.2f, 2.5f, 100, BuildingSetupTool.Chapiteau),
        Stats<MedecinDePeste>(180, 0, 0,  0,  2.5f, 1.5f, 100, BuildingSetupTool.Laboratoire),
        Stats<Plombier>(      150, 0, 0,  50, 2f,   1f,   150, BuildingSetupTool.Atelier),
        Stats<Ninja>(         180, 0, 60, 40, 5f,   3f,   80,  BuildingSetupTool.Dojo),
        Stats<Pretre>(        200, 0, 0,  0,  2.3f, 2.5f, 150, BuildingSetupTool.Chapelle),
    };

    private const int PriestHeal = 4;
    private const int PriestMiracleHeal = 100;
    // Bonus du Médecin de peste : dégâts, délai entre deux attaques, vitesse, PV, durée.
    private const float BuffAttack = 1.1f;
    private const float BuffAttackDelay = 0.85f;
    private const float BuffMoveSpeed = 1.2f;
    private const float BuffHealth = 1.15f;
    private const float BuffDuration = 15f;

    private const int CannonHp = 400;
    private const int CannonDamage = 28;
    private const int CannonMaxCount = 6;
    private const int WallHp = 500;
    private const int BombDamage = 100;
    private const int BombMaxCount = 4;

    [MenuItem("SAE/Appliquer l'équilibrage (unités et défenses)")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Quittez le mode Play avant d'appliquer l'équilibrage.");
            return;
        }

        int updated = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { UnitFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            UnitObject unit = asset != null ? asset.GetComponent<UnitObject>() : null;
            if (unit == null) continue;

            int index = Array.FindIndex(Units, s => s.Type == unit.GetType());
            if (index < 0) continue;

            Edit(path, root => ApplyUnit(root.GetComponent<UnitObject>(), Units[index]));
            updated++;
        }

        Edit(CanonPath, root =>
        {
            DefenseBuilding cannon = root.GetComponent<DefenseBuilding>();
            cannon.SetHpMax(CannonHp);
            cannon.SetAttackDamage(CannonDamage);
            cannon.SetMaxCount(CannonMaxCount);
        });
        Edit(RempartPath, root => root.GetComponent<BuildingObject>().SetHpMax(WallHp));
        Edit(BombePath, root =>
        {
            TrapBuilding bomb = root.GetComponent<TrapBuilding>();
            bomb.SetExplosionDamage(BombDamage);
            bomb.SetMaxCount(BombMaxCount);
        });

        AssetDatabase.SaveAssets();
        Debug.Log("Équilibrage appliqué : " + updated + " unité(s) sur " + Units.Length + ", Canon, Rempart et Bombe.");
    }

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    /// <summary>Recopie les valeurs par défaut d'<see cref="EconomySettings"/> sur l'économie de la scène ouverte.</summary>
    [MenuItem("SAE/Appliquer l'économie à la scène")]
    public static void ApplyEconomyToScene()
    {
        PlayerEconomy[] economies = UnityEngine.Object.FindObjectsByType<PlayerEconomy>(FindObjectsInactive.Include);
        foreach (PlayerEconomy economy in economies)
        {
            Undo.RecordObject(economy, "Économie");
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new EconomySettings()), economy.Settings);
            EditorUtility.SetDirty(economy);
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        Debug.Log("Économie appliquée à " + economies.Length + " joueur(s). Enregistrez la scène (Ctrl+S).");
    }

    /// <summary>
    /// Ligne de commande (Unity fermé) : applique tout l'équilibrage (prefabs et économie) et enregistre la scène.
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod BalanceTool.ApplyAllAndSaveScene
    /// </summary>
    public static void ApplyAllAndSaveScene()
    {
        BuildingSetupTool.ConfigurePrefabs();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath);
        ApplyEconomyToScene();
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
    }

    private static void ApplyUnit(UnitObject unit, UnitStats stats)
    {
        unit.SetHpMax(stats.Hp);
        unit.SetArmor(stats.Armor);
        unit.SetAtkOnEnemy(stats.AtkOnUnits);
        unit.SetAtkOnBuilding(stats.AtkOnBuildings);
        unit.SetSpeed(stats.Speed);
        unit.SetRange(stats.Range);
        unit.SetPrice(stats.Price);
        unit.SetRequiredBuilding(stats.Building);
        if (unit is Pretre priest) priest.SetHealAmounts(PriestHeal, PriestMiracleHeal);
        if (unit is MedecinDePeste doctor)
            doctor.SetBuff(BuffAttack, BuffAttackDelay, BuffMoveSpeed, BuffHealth, BuffDuration);
    }

    private static void Edit(string path, Action<GameObject> edit)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogError("Prefab introuvable : " + path);
            return;
        }

        GameObject root;
        try
        {
            root = PrefabUtility.LoadPrefabContents(path);
        }
        catch (Exception exception)
        {
            Debug.LogError("Prefab illisible : " + path + " (" + exception.Message + ")");
            return;
        }

        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        catch (Exception exception)
        {
            Debug.LogError("Équilibrage impossible sur " + path + " : " + exception.Message);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
