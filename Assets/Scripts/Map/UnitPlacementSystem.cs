using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Placement des troupes pendant la phase d'attaque : clic gauche avec une unité sélectionnée
/// pour poser une troupe de l'armée achetée en préparation (<see cref="UnitInventory"/>),
/// n'importe où sur le terrain sauf près des bâtiments (<see cref="noDeployRadius"/> cases autour).
/// Les cases interdites sont éclaircies, en construction comme en attaque.
/// Quand il n'y a plus de troupe à placer et plus aucune troupe en vie, l'attaque se termine.
/// Les troupes survivantes sont retirées à la fin de la manche.
/// </summary>
public class UnitPlacementSystem : MonoBehaviour
{
    public enum DeployResult { Valid, NoSelection, OutsideTerrain, TooCloseToBuilding, NoTroopLeft, WrongPhase }

    [Tooltip("Équipe des unités déployées. Par défaut 2 : elles attaquent les bâtiments de l'équipe 1.")]
    [SerializeField, Min(0)] private int unitTeam = 2;
    [Tooltip("Nombre de cases autour de chaque bâtiment où l'on ne peut pas poser de troupe.")]
    [SerializeField, Min(0)] private int noDeployRadius = 3;
    [Tooltip("Éclairage des cases où l'on ne peut pas poser de troupe.")]
    [SerializeField] private Color noDeployColor = new Color(1f, 1f, 1f, 0.28f);

    private Inputs inputs;
    private GridManager gridManager;
    private UnitInventory army;
    private GameRules gameRules;
    private GameTimers gameTimers;
    private SpriteRenderer zoneRenderer;
    private Texture2D zoneTexture;
    private int drawnVersion = -1;

    /// <summary>Déclenché après le placement d'une troupe.</summary>
    public event Action<UnitObject> UnitDeployed;

    public UnitObject SelectedUnit => PlacementCoordinator.SelectedUnit;
    public int UnitTeam => unitTeam;
    public int NoDeployRadius => noDeployRadius;
    public UnitInventory Army => army;

    /// <summary>Vrai pendant la phase d'attaque (ou sans règles de partie dans la scène).</summary>
    public bool CanDeployNow => gameRules == null || (gameRules.isPlaying() && gameRules.getPhase() == GameRules.AttackPhase);

    private void Start()
    {
        gridManager = GridManager.Instance != null ? GridManager.Instance : FindAnyObjectByType<GridManager>();

        GameObject inputManager = GameObject.FindGameObjectWithTag("InputManager");
        if (inputManager != null) inputs = inputManager.GetComponent<Inputs>();

        GameObject resourceObject = GameObject.FindGameObjectWithTag("ResourcesManager");
        army = resourceObject != null ? resourceObject.GetComponent<UnitInventory>() : FindAnyObjectByType<UnitInventory>();

        GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
        gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();
        if (gameRules != null)
        {
            gameTimers = gameRules.GetComponent<GameTimers>();
            gameRules.PhaseChanged += HandlePhaseChanged;
        }

        if (gridManager == null || inputs == null || army == null)
        {
            Debug.LogError("UnitPlacementSystem : GridManager, Inputs ou UnitInventory introuvable.", this);
            enabled = false;
            return;
        }

        inputs.getClick().performed += HandleClick;
    }

    private void OnDestroy()
    {
        if (gameRules != null) gameRules.PhaseChanged -= HandlePhaseChanged;
        if (inputs != null && inputs.getClick() != null)
            inputs.getClick().performed -= HandleClick;
        if (zoneRenderer != null) Destroy(zoneRenderer.gameObject);
        if (zoneTexture != null) Destroy(zoneTexture);
    }

    private void HandlePhaseChanged(int phase)
    {
        if (PlacementCoordinator.CurrentMode == PlacementCoordinator.Mode.Unit) PlacementCoordinator.Clear();
        if (phase == GameRules.ConstructionPhase) RemoveTroops(unitTeam);
    }

    /// <summary>Retire du terrain les troupes de l'équipe (survivantes ou mortes).</summary>
    public static void RemoveTroops(int team)
    {
        for (int i = Combattant.All.Count - 1; i >= 0; i--)
        {
            if (!(Combattant.All[i] is UnitObject unit) || unit.TeamId != team) continue;
            unit.gameObject.SetActive(false); // sort tout de suite du registre des combattants
            Destroy(unit.gameObject);
        }
    }

    private void Update()
    {
        RefreshDeployZone();

        // Plus rien à placer et plus personne pour attaquer : la manche se termine.
        if (gameRules != null && gameTimers != null && gameRules.isPlaying()
            && gameRules.getPhase() == GameRules.AttackPhase
            && IsAttackOver(army.getNumberOfUnitsInInventory(), unitTeam))
        {
            gameTimers.EndAttack();
        }
    }

    /// <summary>Vrai s'il ne reste aucune troupe à placer ni aucune troupe vivante de l'équipe.</summary>
    public static bool IsAttackOver(int troopsLeftToPlace, int team)
    {
        if (troopsLeftToPlace > 0) return false;
        for (int i = 0; i < Combattant.All.Count; i++)
        {
            if (Combattant.All[i] is UnitObject unit && unit.TeamId == team && !unit.IsDead() && unit.IsAlive)
                return false;
        }
        return true;
    }

    /// <summary>Sélectionne l'unité à placer (null pour désélectionner).</summary>
    public void SelectUnit(UnitObject unit) => PlacementCoordinator.SelectUnit(unit);

    /// <summary>Dit si une troupe peut être posée sur cette case (indépendamment de la phase et de l'armée).</summary>
    public DeployResult CheckDeployCell(Vector3Int cell)
    {
        if (!gridManager.IsCellOnTerrain(cell.x, cell.y)) return DeployResult.OutsideTerrain;
        if (gridManager.IsNearBuilding(cell.x, cell.y, noDeployRadius)) return DeployResult.TooCloseToBuilding;
        return DeployResult.Valid;
    }

    /// <summary>Dit si la troupe peut être placée à ce point du monde et pourquoi.</summary>
    public DeployResult CheckDeploy(UnitObject unit, Vector2 worldPosition)
    {
        if (unit == null || gridManager == null || gridManager.Grid == null) return DeployResult.NoSelection;
        if (!CanDeployNow) return DeployResult.WrongPhase;
        if (army == null || army.CountOf(unit) <= 0) return DeployResult.NoTroopLeft;
        return CheckDeployCell(gridManager.Grid.WorldToCell(worldPosition));
    }

    private void HandleClick(InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.CurrentMode != PlacementCoordinator.Mode.Unit) return;
        if (PlacementCoordinator.IsPointerOverUI()) return;

        UnitObject prefab = PlacementCoordinator.SelectedUnit;
        Vector2 position = inputs.getMousePos();
        if (CheckDeploy(prefab, position) != DeployResult.Valid) return;

        army.RemoveUnitFromInventory(prefab);
        UnitObject unit = Instantiate(prefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
        unit.name = prefab.name;
        unit.SetTeamId(unitTeam);
        UnitDeployed?.Invoke(unit);

        if (army.CountOf(prefab) == 0) PlacementCoordinator.Clear();
    }

    // ------------------------------------------------------------------
    // Éclairage des cases interdites
    // ------------------------------------------------------------------

    /// <summary>Visible en construction et en attaque ; redessiné quand les bâtiments changent.</summary>
    private void RefreshDeployZone()
    {
        if (gridManager.Grid == null) return;
        bool visible = gameRules == null || (gameRules.isPlaying() && gameRules.getPhase() != GameRules.PreparationPhase);
        if (zoneRenderer != null) zoneRenderer.enabled = visible;
        if (!visible || drawnVersion == gridManager.OccupancyVersion) return;

        if (zoneRenderer == null) CreateZoneRenderer();
        drawnVersion = gridManager.OccupancyVersion;

        Color[] pixels = new Color[gridManager.width * gridManager.height];
        for (int y = 0; y < gridManager.height; y++)
        for (int x = 0; x < gridManager.width; x++)
        {
            Vector3Int cell = new Vector3Int(gridManager.Origin.x + x, gridManager.Origin.y + y, 0);
            bool forbidden = CheckDeployCell(cell) == DeployResult.TooCloseToBuilding;
            pixels[y * gridManager.width + x] = forbidden ? noDeployColor : Color.clear;
        }
        zoneTexture.SetPixels(pixels);
        zoneTexture.Apply();
    }

    /// <summary>Un seul sprite couvre le terrain : un pixel par case.</summary>
    private void CreateZoneRenderer()
    {
        zoneTexture = new Texture2D(gridManager.width, gridManager.height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "NoDeployZone"
        };
        zoneRenderer = new GameObject("No Deploy Zone").AddComponent<SpriteRenderer>();
        zoneRenderer.sprite = Sprite.Create(zoneTexture, new Rect(0, 0, zoneTexture.width, zoneTexture.height),
            Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
        zoneRenderer.sortingOrder = 2;
        zoneRenderer.transform.position = gridManager.Grid.CellToWorld(new Vector3Int(gridManager.Origin.x, gridManager.Origin.y, 0));
        zoneRenderer.transform.localScale = new Vector3(gridManager.Grid.cellSize.x, gridManager.Grid.cellSize.y, 1f);
    }
}
