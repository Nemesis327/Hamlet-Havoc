using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Équilibrage des unités et des défenses (Canon, Mortier, Baliste, Arène, Rempart, Bombe, Brasero) : toutes les valeurs sont ci-dessous.
/// Modifiez-les puis relancez le menu pour les appliquer aux prefabs.
/// (La Maison, la Ferme, la Banque et les bâtiments de troupe sont dans <see cref="BuildingSetupTool"/>, l'économie dans <see cref="EconomySettings"/>.)
/// </summary>
public static class BalanceTool
{
    private const string UnitFolder = "Assets/Prefabs/Unit";
    private const string CanonPath = "Assets/Prefabs/Building/Canon.prefab";
    private const string RempartPath = "Assets/Prefabs/Building/Rempart.prefab";
    private const string BombePath = "Assets/Prefabs/Building/Bombe.prefab";
    private const string MortierPath = BuildingSetupTool.MortierPath;
    private const string ArenePath = BuildingSetupTool.ArenePath;
    private const string BalistePath = BuildingSetupTool.BalistePath;
    private const string BraseroPath = BuildingSetupTool.BraseroPath;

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
        Stats<Ogre>(          300, 2, 0,  45, 1.6f, 1f,   150, BuildingSetupTool.Atelier),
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

    // Mortier mystique : lent, dégâts de zone, angle mort (ne vise pas à moins de MortarMinRange cases).
    private const int MortarPrice = 300;
    private const int MortarHp = 500;
    private const int MortarArmor = 2;
    private const int MortarDamage = 45;
    private const float MortarRange = 7f;
    private const float MortarMinRange = 2.5f;
    private const float MortarCooldown = 4f;
    private const float MortarSplash = 1.5f;
    private const float MortarShellSpeed = 6f;
    private const int MortarMaxCount = 2;

    // Arène : invoque un Paladin (équipe du défenseur) toutes les ArenaInterval secondes quand une troupe
    // ennemie est à moins de ArenaWakeRadius cases, avec au plus ArenaMaxAlive Paladins en vie.
    private const int ArenaPrice = 400;
    private const int ArenaHp = 900;
    private const int ArenaArmor = 3;
    private const float ArenaInterval = 30f;
    private const float ArenaWakeRadius = 6f;
    private const int ArenaMaxAlive = 2;
    private const int ArenaMaxCount = 1;

    // Baliste magique : très longue portée, tir lent, le carreau transperce toutes les troupes alignées.
    private const int BallistaPrice = 350;
    private const int BallistaHp = 550;
    private const int BallistaArmor = 2;
    private const int BallistaDamage = 55;
    private const float BallistaRange = 9f;
    private const float BallistaCooldown = 3f;
    private const float BallistaBoltSpeed = 14f;
    private const float BallistaBoltRadius = 0.45f;
    private const int BallistaMaxCount = 2;

    // Brasero de givre (piège) : petits dégâts puis zone qui ralentit (déplacement x0,5, attaques 50 % plus lentes).
    private const int BrazierPrice = 150;
    private const int BrazierDamage = 15;
    private const float BrazierDelay = 0.4f;
    private const float BrazierRadius = 2.5f;
    private const float BrazierDuration = 6f;
    private const float BrazierMoveFactor = 0.5f;
    private const float BrazierAttackDelayFactor = 1.5f;
    private const int BrazierMaxCount = 2;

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
        Edit(MortierPath, root =>
        {
            MortarBuilding mortar = root.GetComponent<MortarBuilding>();
            mortar.SetPrice(MortarPrice);
            mortar.SetHpMax(MortarHp);
            mortar.SetArmor(MortarArmor);
            mortar.SetAttackDamage(MortarDamage);
            mortar.SetAttackRange(MortarRange);
            mortar.SetMinRange(MortarMinRange);
            mortar.SetAttackCooldown(MortarCooldown);
            mortar.SetSplashRadius(MortarSplash);
            mortar.SetProjectile(null, MortarShellSpeed); // orbe générée et teintée par le mortier
            mortar.SetMaxCount(MortarMaxCount);
        });
        Edit(ArenePath, root =>
        {
            ArenaBuilding arena = root.GetComponent<ArenaBuilding>();
            arena.SetPrice(ArenaPrice);
            arena.SetHpMax(ArenaHp);
            arena.SetArmor(ArenaArmor);
            arena.SetSummonInterval(ArenaInterval);
            arena.SetWakeRadius(ArenaWakeRadius);
            arena.SetMaxAlive(ArenaMaxAlive);
            arena.SetMaxCount(ArenaMaxCount);
        });
        Edit(BalistePath, root =>
        {
            BallistaBuilding ballista = root.GetComponent<BallistaBuilding>();
            ballista.SetPrice(BallistaPrice);
            ballista.SetHpMax(BallistaHp);
            ballista.SetArmor(BallistaArmor);
            ballista.SetAttackDamage(BallistaDamage);
            ballista.SetAttackRange(BallistaRange);
            ballista.SetAttackCooldown(BallistaCooldown);
            ballista.SetProjectile(null, BallistaBoltSpeed);
            ballista.SetBoltRadius(BallistaBoltRadius);
            ballista.SetMaxCount(BallistaMaxCount);
        });
        Edit(BraseroPath, root =>
        {
            FrostBrazierBuilding brazier = root.GetComponent<FrostBrazierBuilding>();
            brazier.SetPrice(BrazierPrice);
            brazier.SetExplosionDamage(BrazierDamage);
            brazier.SetExplosionDelay(BrazierDelay);
            brazier.SetFrostRadius(BrazierRadius);
            brazier.SetBurnDuration(BrazierDuration);
            brazier.SetSlow(BrazierMoveFactor, BrazierAttackDelayFactor);
            brazier.SetMaxCount(BrazierMaxCount);
        });

        AssetDatabase.SaveAssets();
        Debug.Log("Équilibrage appliqué : " + updated + " unité(s) sur " + Units.Length + ", Canon, Mortier, Baliste, Arène, Rempart, Bombe et Brasero.");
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
