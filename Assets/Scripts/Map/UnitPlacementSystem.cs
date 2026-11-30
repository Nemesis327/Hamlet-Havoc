using System;
using UnityEngine;

/// <summary>
/// Placement des troupes pendant l'attaque : clic gauche avec une unité sélectionnée
/// pour poser une troupe de l'armée de l'attaquant (<see cref="UnitInventory"/>),
/// n'importe où sur le terrain sauf près des bâtiments (<see cref="noDeployRadius"/> cases autour,
/// bombes ignorées pour ne pas révéler leur position).
/// Les cases interdites sont éclaircies, en construction comme en attaque.
/// Quand il n'y a plus de troupe à placer et plus aucune troupe en vie, l'attaque se termine.
/// Toutes les troupes sont retirées à chaque changement de tour.
/// L'attaquant (armée, équipe) est choisi par <see cref="SetActivePlayer"/>.
/// </summary>
public class UnitPlacementSystem : MonoBehaviour
{
    public enum DeployResult { Valid, NoSelection, OutsideTerrain, TooCloseToBuilding, NoTroopLeft, WrongPhase }

    [Tooltip("Équipe des unités déployées (remplacée par le joueur actif en 1v1).")]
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
    private bool initialized;

    /// <summary>Déclenché après le placement d'une troupe.</summary>
    public event Action<UnitObject> UnitDeployed;

    public UnitObject SelectedUnit => PlacementCoordinator.SelectedUnit;
    public int UnitTeam => unitTeam;
    public int NoDeployRadius => noDeployRadius;
    /// <summary>Armée de l'attaquant actif.</summary>
    public UnitInventory Army => army;

    /// <summary>Vrai pendant une attaque commencée (ou sans règles de partie dans la scène).</summary>
    public bool CanDeployNow => gameRules == null
        || (gameRules.isPlaying() && !gameRules.IsAwaitingPlayer && gameRules.getPhase() == GameRules.AttackPhase);

    /// <summary>Explication affichée quand une pose est refusée.</summary>
    public static string Explain(DeployResult result)
    {
        switch (result)
        {
            case DeployResult.NoSelection: return "Choisissez une troupe dans la barre du bas (touches 1 à 9).";
            case DeployResult.OutsideTerrain: return "Impossible de poser une troupe hors du terrain.";
            case DeployResult.TooCloseToBuilding: return "Trop près d'un bâtiment : posez vos troupes hors des zones claires.";
            case DeployResult.NoTroopLeft: return "Il ne vous reste plus de troupe de ce type.";
            case DeployResult.WrongPhase: return "Les troupes se posent pendant votre attaque.";
            default: return string.Empty;
        }
    }

    private void Start() => Initialize();

    /// <summary>Trouve les références de la scène (appelé au besoin avant la première utilisation).</summary>
    public bool Initialize()
    {
        if (initialized) return true;
        gridManager = GridManager.Instance != null ? GridManager.Instance : FindAnyObjectByType<GridManager>();

        GameObject inputManager = GameObject.FindGameObjectWithTag("InputManager");
        if (inputManager != null) inputs = inputManager.GetComponent<Inputs>();

        if (army == null)
        {
            GameObject resourceObject = GameObject.FindGameObjectWithTag("ResourcesManager");
            army = resourceObject != null ? resourceObject.GetComponent<UnitInventory>() : FindAnyObjectByType<UnitInventory>();
        }

        GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
        gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();
        if (gameRules != null) gameTimers = gameRules.GetComponent<GameTimers>();

        if (gridManager == null || inputs == null || army == null)
        {
            Debug.LogError("UnitPlacementSystem : GridManager, Inputs ou UnitInventory introuvable.", this);
            enabled = false;
            return false;
        }

        initialized = true;
        if (gameRules != null) gameRules.PhaseChanged += HandlePhaseChanged;
        inputs.getClick().performed += HandleClick;
        return true;
    }

    /// <summary>L'attaquant actif : son armée et l'équipe de ses troupes.</summary>
    public void SetActivePlayer(UnitInventory activeArmy, int team)
    {
        if (activeArmy != null) army = activeArmy;
        unitTeam = Mathf.Max(0, team);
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
        RemoveAllTroops();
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

    /// <summary>Retire du terrain toutes les troupes, de toutes les équipes.</summary>
    public static void RemoveAllTroops()
    {
        for (int i = Combattant.All.Count - 1; i >= 0; i--)
        {
            if (!(Combattant.All[i] is UnitObject unit)) continue;
            unit.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(unit.gameObject);
            else DestroyImmediate(unit.gameObject);
        }
    }

    private void Update()
    {
        if (!initialized) return;
        RefreshDeployZone();

        // Plus rien à placer et plus personne pour attaquer : l'attaque se termine.
        if (gameRules != null && gameTimers != null && CanDeployNow && gameRules.getPhase() == GameRules.AttackPhase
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

    private void HandleClick(UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.InputLocked || PlacementCoordinator.IsPointerOverUI()) return;

        if (PlacementCoordinator.CurrentMode != PlacementCoordinator.Mode.Unit)
        {
            // Clic sur le terrain pendant l'attaque sans troupe choisie : on explique quoi faire.
            if (PlacementCoordinator.CurrentMode == PlacementCoordinator.Mode.None && CanDeployNow
                && gameRules != null && army != null && army.getNumberOfUnitsInInventory() > 0)
                Feedback.Refuse(Explain(DeployResult.NoSelection));
            return;
        }

        UnitObject prefab = PlacementCoordinator.SelectedUnit;
        Vector2 position = inputs.getMousePos();
        DeployResult result = CheckDeploy(prefab, position);
        if (result != DeployResult.Valid)
        {
            Feedback.Refuse(Explain(result));
            return;
        }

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
