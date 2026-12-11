using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Calcul de trajet hybride :
///  - FLOW FIELD pour toutes les unités qui vont vers "le bâtiment ennemi le plus proche"
///    (un seul calcul par équipe, partagé par toutes les unités) ;
///  - A* pour les autres cas : cible = une unité (qui bouge) ou un bâtiment précis
///    qui n'est pas le plus proche.
/// Les champs sont recalculés seulement quand la carte change (bâtiment posé ou détruit).
///
/// Remparts : ils bloquent la marche et ne sont jamais une destination. Dans les champs, ils restent
/// franchissables avec un coût énorme (WallPenalty) : une cible atteignable sans rempart gagne toujours
/// (l'unité contourne) ; sinon le chemin le moins cher traverse le moins de remparts possible, et le
/// premier rempart sur ce chemin est celui à percer (FindBuildingRoute).
/// Portée : pour une unité à distance, les cases libres d'où elle touche le bâtiment sont aussi des
/// arrivées ; elle tire donc par-dessus les remparts si elle peut s'approcher à portée.
/// Un bâtiment en ruine ne bloque plus le passage.
///
/// À mettre sur le même GameObject que GridManager.
/// </summary>
[DefaultExecutionOrder(-50)]
public class HybridPathfinder : MonoBehaviour, IPathfinder
{
    [SerializeField] private GridManager gridManager;

    [Tooltip("Si coché, une unité ne vise que les bâtiments d'une autre équipe (Combattant.TeamId). " +
             "Décocher si les équipes ne sont pas encore réglées : tous les bâtiments deviennent des cibles.")]
    [SerializeField] private bool filterBuildingsByTeam = true;

    [Tooltip("Un chemin A* est recalculé au plus souvent toutes les X secondes par unité (sauf si la carte change).")]
    [SerializeField, Min(0f)] private float aStarRefreshDelay = 0.25f;

    [SerializeField] private bool drawGizmos;

    /// <summary>Coût de traversée d'une case de rempart : bien plus que n'importe quel détour sur la carte.</summary>
    public const int WallPenalty = 100000;

    /// <summary>En dessous de cette portée, l'unité va jusqu'au bâtiment (mêlée).</summary>
    public const float MinRangedRange = 1.5f;

    /// <summary>Marge retirée à la portée pour choisir les cases de tir (le centre visuel de l'unité n'est pas celui de sa case).</summary>
    public const float RangeMargin = 0.5f;

    private class FieldEntry
    {
        public FlowField Field;
        public readonly List<BuildingObject> Buildings = new List<BuildingObject>();
        public bool[] Footprint;
        public int Version = -1;
    }

    private class UnitPath
    {
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
        public Transform Target;
        public Vector2Int GoalMin;
        public Vector2Int GoalMax;
        public int Version = -1;
        public float ComputedAt;
        public float LastUsed;
        public bool Found;
    }

    private readonly Dictionary<(int team, bool defensesOnly, int range), FieldEntry> fields =
        new Dictionary<(int team, bool defensesOnly, int range), FieldEntry>();
    private readonly Dictionary<UnitObject, UnitPath> unitPaths = new Dictionary<UnitObject, UnitPath>();
    private readonly List<Vector2Int> sourceCells = new List<Vector2Int>();
    private readonly List<int> sourceIds = new List<int>();
    private readonly List<UnitObject> toRemove = new List<UnitObject>();
    // Cases occupées mais praticables : piège (une bombe ne doit pas bloquer ni trahir sa position)
    // ou bâtiment en ruine.
    private readonly HashSet<Vector2Int> passableCells = new HashSet<Vector2Int>();
    // Cases des remparts debout : bloquées, mais franchissables en les détruisant.
    private readonly Dictionary<Vector2Int, WallBuilding> wallCells = new Dictionary<Vector2Int, WallBuilding>();
    private int cellsVersion = -1;
    private bool lastCombatState;

    private AStar aStar;
    private int gridVersion;
    private GridManager subscribedGrid;
    private float nextCleanup;

    // ------------------------------------------------------------------
    // Cycle de vie
    // ------------------------------------------------------------------

    private void OnEnable()
    {
        PathfinderLocator.Current = this;
        Combattant.AnyDied += HandleCombattantDied;
    }

    private void Start()
    {
        EnsureGrid();
    }

    private void OnDisable()
    {
        if (ReferenceEquals(PathfinderLocator.Current, this)) PathfinderLocator.Current = null;
        Combattant.AnyDied -= HandleCombattantDied;
        if (subscribedGrid != null) subscribedGrid.GridChanged -= MarkDirty;
        subscribedGrid = null;
    }

    private void Update()
    {
        // Début / fin d'attaque : les ruines peuvent avoir été restaurées.
        if (CombatState.IsActive != lastCombatState)
        {
            lastCombatState = CombatState.IsActive;
            MarkDirty();
        }

        // Oublie les chemins des unités qui n'existent plus.
        if (Time.time < nextCleanup) return;
        nextCleanup = Time.time + 5f;
        toRemove.Clear();
        foreach (KeyValuePair<UnitObject, UnitPath> pair in unitPaths)
            if (Time.time - pair.Value.LastUsed > 5f) toRemove.Add(pair.Key);
        foreach (UnitObject unit in toRemove) unitPaths.Remove(unit);
    }

    /// <summary>À appeler quand la carte change. Appelé automatiquement par GridManager.GridChanged.</summary>
    public void MarkDirty()
    {
        gridVersion++;
    }

    private void HandleCombattantDied(Combattant combattant)
    {
        if (combattant is BuildingObject) MarkDirty();
    }

    private GridManager EnsureGrid()
    {
        if (gridManager == null) gridManager = GridManager.Instance;
        if (gridManager == null) return null;

        if (subscribedGrid != gridManager)
        {
            if (subscribedGrid != null) subscribedGrid.GridChanged -= MarkDirty;
            gridManager.GridChanged += MarkDirty;
            subscribedGrid = gridManager;
            MarkDirty();
        }
        return gridManager;
    }

    // ------------------------------------------------------------------
    // Conversions case Unity <-> indice
    // ------------------------------------------------------------------

    private Vector2Int ToIndex(Vector3Int cell) => new Vector2Int(cell.x - gridManager.Origin.x, cell.y - gridManager.Origin.y);

    private Vector3Int ToCell(Vector2Int index) => new Vector3Int(index.x + gridManager.Origin.x, index.y + gridManager.Origin.y, 0);

    private bool IsWalkableIndex(int x, int y)
    {
        int cx = x + gridManager.Origin.x;
        int cy = y + gridManager.Origin.y;
        if (!gridManager.IsCellOnTerrain(cx, cy)) return false;
        return !gridManager.HasBuildingOnCell(cx, cy) || passableCells.Contains(new Vector2Int(x, y));
    }

    /// <summary>Coût de traversée d'une case bloquée : WallPenalty pour un rempart debout, sinon infranchissable (0).</summary>
    private int WallPenaltyIndex(int x, int y)
    {
        return wallCells.ContainsKey(new Vector2Int(x, y)) ? WallPenalty : 0;
    }

    /// <summary>
    /// Recense les cases particulières (une fois par version de la carte) : pièges et ruines praticables
    /// (les unités marchent sur les pièges et les déclenchent), remparts debout franchissables en les détruisant.
    /// </summary>
    private void RefreshCells()
    {
        if (cellsVersion == gridVersion) return;
        cellsVersion = gridVersion;
        passableCells.Clear();
        wallCells.Clear();

        IReadOnlyList<Combattant> all = Combattant.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (!(all[i] is BuildingObject building)) continue;
            bool passable = building is TrapBuilding || !building.IsAlive;
            WallBuilding wall = building as WallBuilding;
            if (!passable && wall == null) continue;
            if (!gridManager.TryGetBuildingCell(building, out Vector3Int cell)) continue;

            Vector2Int size = building.GetSize();
            for (int x = 0; x < Mathf.Max(1, size.x); x++)
            for (int y = 0; y < Mathf.Max(1, size.y); y++)
            {
                Vector2Int index = ToIndex(new Vector3Int(cell.x + x, cell.y + y, 0));
                if (passable) passableCells.Add(index);
                else wallCells[index] = wall;
            }
        }
    }

    private bool TryGetUnitIndex(UnitObject unit, out Vector2Int index)
    {
        index = default;
        if (EnsureGrid() == null || gridManager.Grid == null) return false;
        index = ToIndex(gridManager.Grid.WorldToCell(unit.transform.position));
        return index.x >= 0 && index.x < gridManager.width && index.y >= 0 && index.y < gridManager.height;
    }

    // ------------------------------------------------------------------
    // Flow field (bâtiment le plus proche)
    // ------------------------------------------------------------------

    /// <summary>Portée en demi-cases (0 pour la mêlée : l'unité va jusqu'au bâtiment).</summary>
    public static int RangeKey(float range)
    {
        return range < MinRangedRange ? 0 : Mathf.RoundToInt(range * 2f);
    }

    private FieldEntry GetField(UnitObject unit, bool defensesOnly)
    {
        int team = filterBuildingsByTeam ? unit.TeamId : -1;
        var key = (team, defensesOnly, RangeKey(unit.GetRange()));
        if (!fields.TryGetValue(key, out FieldEntry entry))
        {
            entry = new FieldEntry();
            fields.Add(key, entry);
        }

        if (entry.Field == null || entry.Field.Width != gridManager.width || entry.Field.Height != gridManager.height)
        {
            entry.Field = new FlowField(gridManager.width, gridManager.height);
            entry.Version = -1;
        }

        if (entry.Version != gridVersion)
        {
            RebuildField(entry, unit, defensesOnly, key.Item3);
            entry.Version = gridVersion;
        }
        return entry;
    }

    private bool IsValidTarget(BuildingObject building, UnitObject unit, bool defensesOnly)
    {
        if (building == null || !building.IsAlive || !building.IsTargetable) return false;
        // Un piège n'est jamais une destination (invisible pendant l'attaque),
        // un rempart non plus : on ne le détruit que pour passer.
        if (building is TrapBuilding || building is WallBuilding) return false;
        if (defensesOnly && !building.IsDefensive) return false;
        if (filterBuildingsByTeam && !unit.IsEnemyOf(building)) return false;
        return true;
    }

    private void RebuildField(FieldEntry entry, UnitObject unit, bool defensesOnly, int rangeKey)
    {
        RefreshCells();
        entry.Buildings.Clear();
        sourceCells.Clear();
        sourceIds.Clear();
        int count = gridManager.width * gridManager.height;
        if (entry.Footprint == null || entry.Footprint.Length != count) entry.Footprint = new bool[count];
        else System.Array.Clear(entry.Footprint, 0, count);
        float reach = rangeKey > 0 ? rangeKey * 0.5f - RangeMargin : 0f;

        IReadOnlyList<Combattant> all = Combattant.All;
        for (int i = 0; i < all.Count; i++)
        {
            BuildingObject building = all[i] as BuildingObject;
            if (!IsValidTarget(building, unit, defensesOnly)) continue;
            if (!gridManager.TryGetBuildingCell(building, out Vector3Int cell)) continue;

            int id = entry.Buildings.Count;
            entry.Buildings.Add(building);
            Vector2Int size = building.GetSize();
            Vector2Int min = ToIndex(cell);
            Vector2Int max = min + new Vector2Int(Mathf.Max(1, size.x) - 1, Mathf.Max(1, size.y) - 1);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            {
                sourceCells.Add(new Vector2Int(x, y));
                sourceIds.Add(id);
                if (x >= 0 && x < gridManager.width && y >= 0 && y < gridManager.height)
                    entry.Footprint[y * gridManager.width + x] = true;
            }

            if (reach > 0f) AddCellsInRange(min, max, reach, id);
        }

        entry.Field.Compute(IsWalkableIndex, sourceCells, sourceIds, WallPenaltyIndex);
    }

    /// <summary>
    /// Ajoute comme arrivées les cases libres d'où une unité de portée <paramref name="reach"/> touche
    /// l'emprise [min ; max] : distance entre le centre de la case et le bord de l'emprise, sans tenir
    /// compte des remparts entre les deux (les tirs passent par-dessus).
    /// </summary>
    private void AddCellsInRange(Vector2Int min, Vector2Int max, float reach, int id)
    {
        float cellSize = gridManager.Grid != null ? Mathf.Max(0.01f, gridManager.Grid.cellSize.x) : 1f;
        float reachCells = reach / cellSize;
        int border = Mathf.CeilToInt(reachCells) + 1;
        for (int x = Mathf.Max(0, min.x - border); x <= Mathf.Min(gridManager.width - 1, max.x + border); x++)
        for (int y = Mathf.Max(0, min.y - border); y <= Mathf.Min(gridManager.height - 1, max.y + border); y++)
        {
            if (x >= min.x && x <= max.x && y >= min.y && y <= max.y) continue;
            if (!IsWalkableIndex(x, y)) continue;
            if (DistanceToRect(x, y, min, max) > reachCells) continue;
            sourceCells.Add(new Vector2Int(x, y));
            sourceIds.Add(id);
        }
    }

    /// <summary>Distance (en cases) entre le centre de la case (x, y) et le bord du rectangle [min ; max + 1].</summary>
    public static float DistanceToRect(int x, int y, Vector2Int min, Vector2Int max)
    {
        float cx = x + 0.5f, cy = y + 0.5f;
        float dx = Mathf.Max(min.x - cx, 0f, cx - (max.x + 1));
        float dy = Mathf.Max(min.y - cy, 0f, cy - (max.y + 1));
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    public BuildingObject FindClosestBuildingByPath(UnitObject unit, bool defensesOnly)
    {
        BuildingObject building = FindBuildingRoute(unit, defensesOnly, out WallBuilding wall);
        return wall == null ? building : null;
    }

    public BuildingObject FindBuildingRoute(UnitObject unit, bool defensesOnly, out WallBuilding wallToBreach)
    {
        wallToBreach = null;
        if (unit == null || !TryGetUnitIndex(unit, out Vector2Int index)) return null;
        FieldEntry entry = GetField(unit, defensesOnly);
        int id = entry.Field.GetOrigin(index.x, index.y);
        if (id < 0 || id >= entry.Buildings.Count) return null;
        BuildingObject building = entry.Buildings[id];
        if (building == null) return null;

        // Coût sans rempart : la case de départ peut elle-même être un rempart (sortie de tuyau…).
        int distance = entry.Field.GetDistance(index.x, index.y) - entry.Field.GetPenalty(index.x, index.y);
        if (distance >= WallPenalty) wallToBreach = FirstWallOnPath(entry.Field, index, unit);
        return building;
    }

    /// <summary>Premier rempart ennemi rencontré en suivant le champ depuis <paramref name="start"/> (case de départ exclue).</summary>
    private WallBuilding FirstWallOnPath(FlowField field, Vector2Int start, UnitObject unit)
    {
        Vector2Int cell = start;
        int maxSteps = field.Width * field.Height;
        for (int step = 0; step < maxSteps; step++)
        {
            if (!field.TryGetNextCell(cell.x, cell.y, out Vector2Int next, out bool reached) || reached || next == cell)
                return null;
            if (wallCells.TryGetValue(next, out WallBuilding wall) && wall != null)
                return unit.IsEnemyOf(wall) && wall.IsAlive ? wall : null;
            cell = next;
        }
        return null;
    }

    // ------------------------------------------------------------------
    // Prochain point de passage
    // ------------------------------------------------------------------

    public bool TryGetNextWaypoint(UnitObject unit, Transform target, out Vector3 waypoint)
    {
        waypoint = default;
        if (unit == null || target == null) return false;
        if (!TryGetUnitIndex(unit, out Vector2Int start)) return false;

        BuildingObject building = target.GetComponentInParent<BuildingObject>();
        Vector2Int goalMin, goalMax;

        if (building != null && gridManager.TryGetBuildingCell(building, out Vector3Int buildingCell))
        {
            // 1) Le bâtiment visé est le plus proche : on suit le flow field (aucun calcul en plus).
            if (TryFollowField(unit, building, false, start, target, out waypoint)) return true;
            if (building.IsDefensive && TryFollowField(unit, building, true, start, target, out waypoint)) return true;

            // 2) Sinon : A* vers l'emprise de ce bâtiment.
            Vector2Int size = building.GetSize();
            goalMin = ToIndex(buildingCell);
            goalMax = goalMin + new Vector2Int(Mathf.Max(1, size.x) - 1, Mathf.Max(1, size.y) - 1);
        }
        else
        {
            // Cible = une unité (ou autre chose) : A* vers sa case.
            if (gridManager.Grid == null) return false;
            goalMin = ToIndex(gridManager.Grid.WorldToCell(target.position));
            goalMax = goalMin;
        }

        return TryFollowAStar(unit, target, start, goalMin, goalMax, out waypoint);
    }

    private bool TryFollowField(UnitObject unit, BuildingObject building, bool defensesOnly,
                                Vector2Int start, Transform target, out Vector3 waypoint)
    {
        waypoint = default;
        FieldEntry entry = GetField(unit, defensesOnly);
        int id = entry.Field.GetOrigin(start.x, start.y);
        if (id < 0 || id >= entry.Buildings.Count || entry.Buildings[id] != building) return false;
        // Chemin qui traverse un rempart : l'unité doit d'abord le percer, le champ ne la guide pas.
        if (entry.Field.GetDistance(start.x, start.y) - entry.Field.GetPenalty(start.x, start.y) >= WallPenalty) return false;
        if (!entry.Field.TryGetNextCell(start.x, start.y, out Vector2Int next, out bool reachedTarget)) return false;

        // Arrivée sur l'emprise : approche finale vers le bâtiment. Arrivée sur une case de tir : on s'y arrête.
        bool onFootprint = entry.Footprint != null && entry.Footprint[next.y * entry.Field.Width + next.x];
        waypoint = reachedTarget && (onFootprint || next == start) ? target.position : CellCenter(next, unit);
        return true;
    }

    private bool TryFollowAStar(UnitObject unit, Transform target, Vector2Int start,
                                Vector2Int goalMin, Vector2Int goalMax, out Vector3 waypoint)
    {
        waypoint = default;
        if (!unitPaths.TryGetValue(unit, out UnitPath path))
        {
            path = new UnitPath();
            unitPaths.Add(unit, path);
        }
        path.LastUsed = Time.time;

        int position = path.Cells.IndexOf(start);
        bool goalChanged = path.Target != target || path.GoalMin != goalMin || path.GoalMax != goalMax;
        bool mapChanged = path.Version != gridVersion;
        bool lost = path.Found && position < 0 && !IsNextToFirstCell(path, start);
        bool canRefresh = Time.time - path.ComputedAt >= aStarRefreshDelay;

        if (path.Version < 0 || mapChanged || ((goalChanged || lost) && canRefresh))
        {
            if (aStar == null || aStar.Width != gridManager.width || aStar.Height != gridManager.height)
                aStar = new AStar(gridManager.width, gridManager.height);

            RefreshCells();
            path.Found = aStar.FindPath(IsWalkableIndex, start, goalMin, goalMax, path.Cells);
            path.Target = target;
            path.GoalMin = goalMin;
            path.GoalMax = goalMax;
            path.Version = gridVersion;
            path.ComputedAt = Time.time;
            position = -1;
        }

        if (!path.Found) return false;

        // Prochaine case = celle qui suit la position actuelle dans le chemin.
        int nextIndex = position + 1;
        if (nextIndex >= path.Cells.Count)
        {
            waypoint = target.position;
            return true;
        }

        Vector2Int next = path.Cells[nextIndex];
        bool isLast = nextIndex == path.Cells.Count - 1;
        waypoint = isLast ? target.position : CellCenter(next, unit);
        return true;
    }

    private static bool IsNextToFirstCell(UnitPath path, Vector2Int cell)
    {
        if (path.Cells.Count == 0) return false;
        Vector2Int first = path.Cells[0];
        return Mathf.Abs(first.x - cell.x) <= 1 && Mathf.Abs(first.y - cell.y) <= 1;
    }

    private Vector3 CellCenter(Vector2Int index, UnitObject unit)
    {
        Vector3 center = gridManager.Grid.GetCellCenterWorld(ToCell(index));
        center.z = unit.transform.position.z;
        return center;
    }

    // ------------------------------------------------------------------
    // Debug : flèches du flow field dans la vue Scene
    // ------------------------------------------------------------------

    private void OnDrawGizmos()
    {
        if (!drawGizmos || gridManager == null || gridManager.Grid == null) return;
        foreach (FieldEntry entry in fields.Values)
        {
            if (entry.Field == null) continue;
            for (int x = 0; x < entry.Field.Width; x++)
            for (int y = 0; y < entry.Field.Height; y++)
            {
                if (!entry.Field.TryGetNextCell(x, y, out Vector2Int next, out bool reached) || reached) continue;
                Vector3 from = gridManager.Grid.GetCellCenterWorld(ToCell(new Vector2Int(x, y)));
                Vector3 to = gridManager.Grid.GetCellCenterWorld(ToCell(next));
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(from, Vector3.Lerp(from, to, 0.6f));
            }
            break; // un seul champ dessiné pour rester lisible
        }
    }
}
