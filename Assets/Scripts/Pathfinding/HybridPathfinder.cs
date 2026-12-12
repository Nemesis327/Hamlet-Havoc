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

    [Tooltip("Coût d'un rempart pour le chemin de brèche (10 = une case). " +
             "Plus il est grand, plus les unités font un détour pour casser le moins de remparts possible.")]
    [SerializeField, Min(1)] private int wallPenalty = 100;

    [SerializeField] private bool drawGizmos;

    private class FieldEntry
    {
        public FlowField Field;
        public readonly List<BuildingObject> Buildings = new List<BuildingObject>();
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

    private readonly Dictionary<int, FieldEntry> fields = new Dictionary<int, FieldEntry>();
    private readonly Dictionary<UnitObject, UnitPath> unitPaths = new Dictionary<UnitObject, UnitPath>();
    private readonly List<Vector2Int> sourceCells = new List<Vector2Int>();
    private readonly List<int> sourceIds = new List<int>();
    private readonly List<UnitObject> toRemove = new List<UnitObject>();
    // Cases occupées par un piège : praticables (une bombe ne doit pas bloquer ni trahir sa position).
    private readonly HashSet<Vector2Int> trapCells = new HashSet<Vector2Int>();
    // Cases occupées par un rempart : bloquées, sauf pour le chemin de brèche (avec un surcoût).
    private readonly Dictionary<Vector2Int, WallBuilding> wallCells = new Dictionary<Vector2Int, WallBuilding>();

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
        return !gridManager.HasBuildingOnCell(cx, cy) || trapCells.Contains(new Vector2Int(x, y));
    }

    /// <summary>Chemin de brèche : les remparts sont traversables, avec un surcoût.</summary>
    private bool IsWalkableOrWallIndex(int x, int y)
    {
        return IsWalkableIndex(x, y) || wallCells.ContainsKey(new Vector2Int(x, y));
    }

    private int WallCost(int x, int y)
    {
        return wallCells.ContainsKey(new Vector2Int(x, y)) ? wallPenalty : 0;
    }

    /// <summary>
    /// Recense les cases des pièges (les unités marchent dessus et les déclenchent)
    /// et celles des remparts (utilisées par le chemin de brèche).
    /// </summary>
    private void RefreshTrapCells()
    {
        trapCells.Clear();
        wallCells.Clear();
        IReadOnlyList<Combattant> all = Combattant.All;
        for (int i = 0; i < all.Count; i++)
        {
            BuildingObject building = all[i] as BuildingObject;
            bool isTrap = building is TrapBuilding;
            WallBuilding wall = building as WallBuilding;
            if (!isTrap && (wall == null || !wall.IsAlive)) continue;
            if (!gridManager.TryGetBuildingCell(building, out Vector3Int cell)) continue;

            Vector2Int size = building.GetSize();
            for (int x = 0; x < Mathf.Max(1, size.x); x++)
            for (int y = 0; y < Mathf.Max(1, size.y); y++)
            {
                Vector2Int index = ToIndex(new Vector3Int(cell.x + x, cell.y + y, 0));
                if (isTrap) trapCells.Add(index);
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

    private int FieldKey(UnitObject unit, bool defensesOnly, bool breach)
    {
        int team = filterBuildingsByTeam ? unit.TeamId : -1;
        return ((team + 1) * 2 + (defensesOnly ? 1 : 0)) * 2 + (breach ? 1 : 0);
    }

    /// <summary>
    /// Champ partagé vers les bâtiments ennemis.
    /// breach = false : les remparts bloquent (chemin normal).
    /// breach = true : les remparts sont traversables avec un surcoût (pour choisir lequel casser).
    /// </summary>
    private FieldEntry GetField(UnitObject unit, bool defensesOnly, bool breach = false)
    {
        int key = FieldKey(unit, defensesOnly, breach);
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
            RebuildField(entry, unit, defensesOnly, breach);
            entry.Version = gridVersion;
        }
        return entry;
    }

    private bool IsValidTarget(BuildingObject building, UnitObject unit, bool defensesOnly)
    {
        if (building == null || !building.IsAlive || !building.IsTargetable) return false;
        // Un piège n'est jamais une destination (invisible pendant l'attaque).
        if (building is TrapBuilding) return false;
        // Un rempart n'est pas une destination : on le contourne, et on ne le casse
        // que s'il n'y a aucun chemin libre (voir FindWallToBreak).
        if (building is WallBuilding) return false;
        if (defensesOnly && !building.IsDefensive) return false;
        if (filterBuildingsByTeam && !unit.IsEnemyOf(building)) return false;
        return true;
    }

    private void RebuildField(FieldEntry entry, UnitObject unit, bool defensesOnly, bool breach)
    {
        RefreshTrapCells();
        entry.Buildings.Clear();
        sourceCells.Clear();
        sourceIds.Clear();

        IReadOnlyList<Combattant> all = Combattant.All;
        for (int i = 0; i < all.Count; i++)
        {
            BuildingObject building = all[i] as BuildingObject;
            if (!IsValidTarget(building, unit, defensesOnly)) continue;
            if (!gridManager.TryGetBuildingCell(building, out Vector3Int cell)) continue;

            int id = entry.Buildings.Count;
            entry.Buildings.Add(building);
            Vector2Int size = building.GetSize();
            for (int x = 0; x < Mathf.Max(1, size.x); x++)
            for (int y = 0; y < Mathf.Max(1, size.y); y++)
            {
                sourceCells.Add(ToIndex(new Vector3Int(cell.x + x, cell.y + y, 0)));
                sourceIds.Add(id);
            }
        }

        if (breach)
            entry.Field.Compute(IsWalkableOrWallIndex, sourceCells, sourceIds, WallCost);
        else
            entry.Field.Compute(IsWalkableIndex, sourceCells, sourceIds);
    }

    public BuildingObject FindClosestBuildingByPath(UnitObject unit, bool defensesOnly)
    {
        if (unit == null || !TryGetUnitIndex(unit, out Vector2Int index)) return null;
        FieldEntry entry = GetField(unit, defensesOnly);
        int id = entry.Field.GetOrigin(index.x, index.y);
        if (id < 0 || id >= entry.Buildings.Count) return null;
        BuildingObject building = entry.Buildings[id];
        return building != null ? building : null;
    }

    public BuildingObject FindWallToBreak(UnitObject unit)
    {
        if (unit == null || !TryGetUnitIndex(unit, out Vector2Int cell)) return null;

        // Un chemin libre existe : rien à casser.
        if (GetField(unit, false).Field.GetOrigin(cell.x, cell.y) != FlowField.NO_ORIGIN) return null;

        // On suit le chemin de brèche (qui traverse le moins de remparts) : le premier rempart rencontré est la cible.
        FlowField field = GetField(unit, false, true).Field;
        int maxSteps = gridManager.width * gridManager.height;
        for (int step = 0; step < maxSteps; step++)
        {
            if (!field.TryGetNextCell(cell.x, cell.y, out Vector2Int next, out bool reached)) return null;
            if (wallCells.TryGetValue(next, out WallBuilding wall) && wall != null) return wall;
            if (reached) return null;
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
        if (!entry.Field.TryGetNextCell(start.x, start.y, out Vector2Int next, out bool reachedTarget)) return false;

        waypoint = reachedTarget ? target.position : CellCenter(next, unit);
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

            RefreshTrapCells();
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
