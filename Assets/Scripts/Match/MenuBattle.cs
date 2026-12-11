using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fond animé du menu principal : un vrai combat du jeu, en boucle.
/// Un village avec tous les bâtiments est attaqué par 3 vagues de troupes ; après la 3e vague,
/// le village est reconstruit et tout recommence. N'existe que sur le menu : tout est retiré
/// au lancement d'une partie. Les équipes utilisées (8 et 9) ne sont pas celles des joueurs.
/// Les bâtiments du menu sont enregistrés sur la grille pendant le menu, pour que le calcul de trajet
/// les voie (les troupes contournent les remparts par leurs ouvertures, comme en partie), puis retirés
/// avant le lancement d'une partie.
/// À placer sur le même objet que <see cref="MatchController"/> (menu SAE de configuration).
/// </summary>
public class MenuBattle : MonoBehaviour
{
    public const int VillageTeam = 8;
    public const int AttackerTeam = 9;
    public const int WaveCount = 3;

    [SerializeField] private MatchController match;

    [Header("Bâtiments")]
    [SerializeField] private BuildingObject house;
    [SerializeField] private BuildingObject farm;
    [SerializeField] private BuildingObject bank;
    [Tooltip("Bâtiment de troupe posé dans le village du menu (et montré dans les règles).")]
    [SerializeField] private BuildingObject training;
    [SerializeField] private BuildingObject cannon;
    [SerializeField] private BuildingObject wall;
    [SerializeField] private BuildingObject bomb;

    [Header("Unités")]
    [SerializeField] private UnitObject archer;
    [SerializeField] private UnitObject paladin;
    [SerializeField] private UnitObject clown;
    [SerializeField] private UnitObject doctor;
    [SerializeField] private UnitObject ninja;
    [SerializeField] private UnitObject priest;

    [Header("Rythme")]
    [Tooltip("Durée maximale des deux premières vagues avant l'arrivée de la suivante.")]
    [SerializeField, Min(1f)] private float waveDuration = 14f;
    [Tooltip("Durée maximale de la dernière vague.")]
    [SerializeField, Min(1f)] private float lastWaveDuration = 24f;
    [Tooltip("Temps passé à regarder les ruines avant la reconstruction.")]
    [SerializeField, Min(0f)] private float aftermathDuration = 4f;
    [Tooltip("Multiplie les PV du village du menu, pour qu'il tienne jusqu'à la 3e vague.")]
    [SerializeField, Min(0.1f)] private float villageToughness = 1.6f;

    [Header("Caméra")]
    [SerializeField, Min(1f)] private float viewSize = 10.5f;
    [Tooltip("Centre du village sur le terrain (en cases).")]
    [SerializeField] private Vector2 villageCenter = new Vector2(24f, 20f);
    [Tooltip("Position horizontale du village à l'écran (0 = gauche, 1 = droite) : le menu occupe la gauche.")]
    [SerializeField, Range(0f, 1f)] private float villageScreenX = 0.67f;

    private readonly List<BuildingObject> buildings = new List<BuildingObject>();
    private Transform root;
    private Camera view;
    private Vector3 savedCameraPosition;
    private float savedCameraSize;
    private bool savedCombatState;
    private int firstFrame;

    public bool IsRunning => root != null;

    // Prefabs utilisés aussi par les illustrations des règles.
    public BuildingObject House => house;
    public BuildingObject Farm => farm;
    public BuildingObject Bank => bank;
    public BuildingObject Training => training;
    public BuildingObject Cannon => cannon;
    public BuildingObject Wall => wall;

    /// <summary>Prefabs des unités, dans l'ordre de déblocage.</summary>
    public IEnumerable<UnitObject> Units
    {
        get
        {
            foreach (UnitObject unit in new[] { archer, paladin, clown, doctor, ninja, priest })
                if (unit != null) yield return unit;
        }
    }

    private void Awake()
    {
        if (match == null) match = GetComponent<MatchController>();
        if (match != null) match.MatchStarting += Stop;
        firstFrame = Time.frameCount;
    }

    private void OnDestroy()
    {
        if (match != null) match.MatchStarting -= Stop;
    }

    private void Update()
    {
        // Deux frames d'attente : MatchController mémorise la caméra et décide s'il affiche le menu.
        if (match == null || IsRunning || Time.frameCount < firstFrame + 3) return;
        if (match.CurrentState == MatchController.State.Menu) Begin();
    }

    private void LateUpdate()
    {
        if (IsRunning) FrameCamera();
    }

    /// <summary>Installe le décor et lance la boucle des vagues.</summary>
    public void Begin()
    {
        if (IsRunning || house == null) return;
        root = new GameObject("Menu Battle").transform;
        savedCombatState = CombatState.IsActive;
        view = Camera.main;
        if (view != null)
        {
            savedCameraPosition = view.transform.position;
            savedCameraSize = view.orthographicSize;
        }
        StartCoroutine(Loop());
    }

    /// <summary>Retire tout le combat du menu et rend la caméra.</summary>
    public void Stop()
    {
        firstFrame = Time.frameCount;
        if (!IsRunning) return;
        StopAllCoroutines();
        Clear();
        Destroy(root.gameObject);
        root = null;
        CombatState.IsActive = savedCombatState;
        if (view != null)
        {
            view.transform.position = savedCameraPosition;
            view.orthographicSize = savedCameraSize;
        }
    }

    /// <summary>Cadre le village à droite du menu, sans sortir du terrain quand c'est possible.</summary>
    private void FrameCamera()
    {
        if (view == null || !view.orthographic) return;
        GridManager grid = GridManager.Instance;
        float terrainWidth = grid != null ? grid.width : 40f;
        float size = Mathf.Min(viewSize, terrainWidth / (2f * view.aspect));
        float width = 2f * size * view.aspect;
        float x = villageCenter.x - (villageScreenX - 0.5f) * width;
        view.orthographicSize = size;
        view.transform.position = new Vector3(Mathf.Max(x, width * 0.5f + 0.25f), villageCenter.y, savedCameraPosition.z);
    }

    private IEnumerator Loop()
    {
        while (true)
        {
            CombatState.IsActive = false;
            Clear();
            // Une frame sans combat : les tirs encore en vol disparaissent.
            yield return null;
            yield return BuildVillage();
            yield return new WaitForSeconds(1f);
            CombatState.IsActive = true;

            for (int wave = 1; wave <= WaveCount; wave++)
            {
                yield return SpawnWave(wave);

                float limit = wave < WaveCount ? waveDuration : lastWaveDuration;
                for (float time = 0f; time < limit && HasFighters() && HasStandingBuildings(); time += Time.deltaTime)
                    yield return null;
            }

            yield return new WaitForSeconds(aftermathDuration);
        }
    }

    // ------------------------------------------------------------------
    // Village
    // ------------------------------------------------------------------

    private IEnumerator BuildVillage()
    {
        List<(BuildingObject prefab, int x, int y)> plan = new List<(BuildingObject, int, int)>
        {
            (house, 22, 18),
            (training, 22, 24),
            (bank, 28, 19),
            (bank, 17, 17),
            (farm, 18, 23),
            (farm, 28, 24),
            (farm, 23, 14),
            (cannon, 20, 21),
            (cannon, 27, 22),
            (cannon, 27, 16),
            (cannon, 20, 15),
            (cannon, 27, 25),
        };

        // Rempart autour du village, ouvert au milieu de chaque côté.
        for (int x = 16; x <= 32; x++)
        {
            if (x >= 23 && x <= 25) continue;
            plan.Add((wall, x, 12));
            plan.Add((wall, x, 28));
        }
        for (int y = 13; y <= 27; y++)
        {
            if (y >= 19 && y <= 21) continue;
            plan.Add((wall, 15, y));
            plan.Add((wall, 32, y));
        }

        // Bombes devant les ouvertures.
        plan.Add((bomb, 24, 11));
        plan.Add((bomb, 33, 20));
        plan.Add((bomb, 24, 28));
        plan.Add((bomb, 14, 20));

        float pause = 0f;
        foreach ((BuildingObject prefab, int x, int y) in plan)
        {
            if (prefab == null) continue;
            BuildingObject building = Instantiate(prefab, CellToWorld(x, y), Quaternion.identity, root);
            building.name = prefab.name;
            building.SetTeamId(VillageTeam);
            building.SetHpMax(Mathf.RoundToInt(building.GetHpMax() * villageToughness));
            building.Restore();
            buildings.Add(building);
            GridManager grid = GridManager.Instance;
            if (grid != null) grid.RegisterBuilding(building, new Vector3Int(x, y, 0));
            StartCoroutine(Rise(building.transform));

            // Les bâtiments sortent de terre les uns après les autres, les remparts par paquets.
            pause += prefab == wall ? 0.012f : 0.09f;
            if (pause >= 0.04f)
            {
                yield return new WaitForSeconds(pause);
                pause = 0f;
            }
        }
    }

    private static IEnumerator Rise(Transform target)
    {
        const float duration = 0.3f;
        Vector3 scale = target.localScale;
        for (float time = 0f; time < duration && target != null; time += Time.deltaTime)
        {
            float t = time / duration;
            float height = Mathf.Sin(t * Mathf.PI * 0.62f) / Mathf.Sin(Mathf.PI * 0.62f);
            target.localScale = new Vector3(scale.x, scale.y * height, scale.z);
            yield return null;
        }
        if (target != null) target.localScale = scale;
    }

    private static Vector3 CellToWorld(int x, int y)
    {
        GridManager grid = GridManager.Instance;
        return grid != null && grid.Grid != null ? grid.Grid.CellToWorld(new Vector3Int(x, y, 0)) : new Vector3(x, y, 0f);
    }

    // ------------------------------------------------------------------
    // Vagues
    // ------------------------------------------------------------------

    private IEnumerator SpawnWave(int wave)
    {
        // Points d'arrivée : sud, est, nord et ouest du village.
        Vector2 south = new Vector2(24f, 10.7f);
        Vector2 east = new Vector2(35f, 20f);
        // Les troupes apparaissent à ±0,6 case autour du point : jamais sur la rangée de remparts (y = 28).
        Vector2 north = new Vector2(24f, 30f);
        Vector2 west = new Vector2(12.5f, 20f);

        switch (wave)
        {
            case 1:
                yield return SpawnGroup(south, true, paladin, paladin, archer, paladin, archer, archer);
                break;
            case 2:
                yield return SpawnGroup(east, false, paladin, clown, archer, doctor, archer);
                yield return SpawnGroup(north, true, paladin, archer, clown, doctor, archer);
                break;
            default:
                yield return SpawnGroup(west, false, paladin, ninja, archer, priest, ninja);
                yield return SpawnGroup(south, true, clown, paladin, archer, doctor, ninja, archer);
                yield return SpawnGroup(east, false, paladin, ninja, clown, priest, archer);
                yield return SpawnGroup(north, true, ninja, paladin, doctor, archer);
                break;
        }
    }

    /// <summary>Un groupe arrive en ligne (horizontale ou verticale) autour d'un point.</summary>
    private IEnumerator SpawnGroup(Vector2 center, bool horizontal, params UnitObject[] group)
    {
        Vector2 axis = horizontal ? Vector2.right : Vector2.up;
        Vector2 depth = horizontal ? Vector2.up : Vector2.right;
        for (int i = 0; i < group.Length; i++)
        {
            if (group[i] == null) continue;
            Vector2 position = center + axis * ((i - (group.Length - 1) * 0.5f) * 1.5f)
                               + depth * Random.Range(-0.6f, 0.6f);
            UnitObject unit = Instantiate(group[i], position, Quaternion.identity, root);
            unit.name = group[i].name;
            unit.SetTeamId(AttackerTeam);
            ImpactEffect.Play(position, 0.7f, new Color(1f, 0.9f, 0.7f, 0.6f));
            yield return new WaitForSeconds(0.15f);
        }
    }

    /// <summary>Reste-t-il un attaquant capable d'abîmer le village ? (les soigneurs seuls ne comptent pas)</summary>
    private bool HasFighters()
    {
        for (int i = 0; i < Combattant.All.Count; i++)
        {
            if (Combattant.All[i] is UnitObject unit && unit.TeamId == AttackerTeam && !unit.IsDead()
                && unit.GetAtkOnBuilding() > 0)
                return true;
        }
        return false;
    }

    private bool HasStandingBuildings()
    {
        foreach (BuildingObject building in buildings)
            if (building != null && building.CountsForScore && !building.IsRuined) return true;
        return false;
    }

    private void Clear()
    {
        // Libère la grille tout de suite : la Maison de la partie est posée juste après (Destroy est différé).
        GridManager grid = GridManager.Instance;
        if (grid != null)
            foreach (BuildingObject building in buildings)
                if (building != null) grid.UnregisterBuilding(building);
        buildings.Clear();
        if (root == null) return;
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            GameObject child = root.GetChild(i).gameObject;
            child.SetActive(false); // sort tout de suite du registre des combattants
            Destroy(child);
        }
    }
}
