using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Déploiement des unités : clic gauche avec une unité sélectionnée pour la poser,
/// uniquement sur le terrain, hors des bâtiments, et si l'élixir suffit.
/// </summary>
public class UnitPlacementSystem : MonoBehaviour
{
    public enum DeployResult { Valid, NoSelection, OutsideTerrain, OnBuilding, NotEnoughMoney }

    [Tooltip("Équipe des unités déployées. Par défaut 2 : elles attaquent les bâtiments de l'équipe 1.")]
    [SerializeField, Min(0)] private int unitTeam = 2;

    private Inputs inputs;
    private GridManager gridManager;
    private Money money;

    /// <summary>Déclenché après le déploiement d'une unité.</summary>
    public event Action<UnitObject> UnitDeployed;

    public UnitObject SelectedUnit => PlacementCoordinator.SelectedUnit;
    public int UnitTeam => unitTeam;

    private void Start()
    {
        gridManager = GridManager.Instance != null ? GridManager.Instance : FindAnyObjectByType<GridManager>();

        GameObject inputManager = GameObject.FindGameObjectWithTag("InputManager");
        if (inputManager != null) inputs = inputManager.GetComponent<Inputs>();

        GameObject resourceObject = GameObject.FindGameObjectWithTag("ResourcesManager");
        money = resourceObject != null ? resourceObject.GetComponent<Money>() : FindAnyObjectByType<Money>();

        if (gridManager == null || inputs == null || money == null)
        {
            Debug.LogError("UnitPlacementSystem : GridManager, Inputs ou Money introuvable.", this);
            enabled = false;
            return;
        }

        inputs.getClick().performed += HandleClick;
    }

    private void OnDestroy()
    {
        if (inputs != null && inputs.getClick() != null)
            inputs.getClick().performed -= HandleClick;
    }

    /// <summary>Sélectionne l'unité à déployer (null pour désélectionner).</summary>
    public void SelectUnit(UnitObject unit) => PlacementCoordinator.SelectUnit(unit);

    /// <summary>Dit si l'unité peut être déployée à ce point du monde et pourquoi.</summary>
    public DeployResult CheckDeploy(UnitObject unit, Vector2 worldPosition)
    {
        if (unit == null || gridManager == null || gridManager.Grid == null) return DeployResult.NoSelection;
        Vector3Int cell = gridManager.Grid.WorldToCell(worldPosition);
        if (!gridManager.IsCellOnTerrain(cell.x, cell.y)) return DeployResult.OutsideTerrain;
        if (gridManager.HasBuildingOnCell(cell.x, cell.y)) return DeployResult.OnBuilding;
        if (money.getUnitMoney() < unit.GetPrice()) return DeployResult.NotEnoughMoney;
        return DeployResult.Valid;
    }

    private void HandleClick(InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.CurrentMode != PlacementCoordinator.Mode.Unit) return;
        if (PlacementCoordinator.IsPointerOverUI()) return;

        UnitObject prefab = PlacementCoordinator.SelectedUnit;
        Vector2 position = inputs.getMousePos();
        if (CheckDeploy(prefab, position) != DeployResult.Valid) return;

        UnitObject unit = Instantiate(prefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
        unit.name = prefab.name;
        unit.SetTeamId(unitTeam);
        money.LoseUnitMoney(prefab.GetPrice());
        UnitDeployed?.Invoke(unit);
    }
}
