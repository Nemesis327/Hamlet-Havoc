using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Équilibrage des unités et des défenses : toutes les valeurs sont dans les tableaux ci-dessous.
/// Modifiez-les puis relancez le menu pour les appliquer aux prefabs.
/// (Les PV de la Maison, de la Ferme et de la Banque sont dans <see cref="BuildingSetupTool"/>.)
/// </summary>
public static class BalanceTool
{
    private const string UnitFolder = "Assets/Prefabs/Unit";
    private const string CanonPath = "Assets/Prefabs/Building/Canon.prefab";
    private const string RempartPath = "Assets/Prefabs/Rempart.prefab";
    private const string BombePath = "Assets/Prefabs/Bombe.prefab";

    private struct UnitStats
    {
        public Type Type;
        public int Hp, Armor, AtkOnUnits, AtkOnBuildings, Price;
        public float Speed, Range;
    }

    private static UnitStats Stats<T>(int hp, int armor, int atkOnUnits, int atkOnBuildings, float speed, float range, int price)
        where T : UnitObject
    {
        return new UnitStats
        {
            Type = typeof(T), Hp = hp, Armor = armor, AtkOnUnits = atkOnUnits, AtkOnBuildings = atkOnBuildings,
            Speed = speed, Range = range, Price = price
        };
    }

    //                                  PV  armure  vs unités  vs bâtiments  vitesse  portée  nourriture
    private static readonly UnitStats[] Units =
    {
        Stats<Archer>(        110, 0, 24, 20, 2.5f, 5f,   50),
        Stats<Paladin>(       420, 6, 35, 35, 2.2f, 1f,   80),
        Stats<Ninja>(         170, 0, 60, 24, 5f,   3f,   100),
        Stats<Clown>(         200, 2, 30, 40, 2.2f, 2.5f, 100),
        Stats<MedecinDePeste>(180, 0, 0,  0,  2.5f, 1.5f, 120),
        Stats<Pretre>(        200, 0, 0,  0,  2.3f, 2.5f, 200),
    };

    private const int PriestHeal = 30;
    private const int PriestMiracleHeal = 100;
    private const int CannonHp = 350;
    private const int CannonDamage = 28;
    private const int WallHp = 500;
    private const int BombDamage = 100;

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
        });
        Edit(RempartPath, root => root.GetComponent<BuildingObject>().SetHpMax(WallHp));
        Edit(BombePath, root => root.GetComponent<TrapBuilding>().SetExplosionDamage(BombDamage));

        AssetDatabase.SaveAssets();
        Debug.Log("Équilibrage appliqué : " + updated + " unité(s) sur " + Units.Length + ", Canon, Rempart et Bombe.");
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
        if (unit is Pretre priest) priest.SetHealAmounts(PriestHeal, PriestMiracleHeal);
    }

    private static void Edit(string path, Action<GameObject> edit)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogError("Prefab introuvable : " + path);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
