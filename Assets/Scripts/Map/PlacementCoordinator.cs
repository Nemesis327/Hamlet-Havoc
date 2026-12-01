using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Sélection courante partagée entre le placement des bâtiments et celui des unités :
/// un seul élément sélectionné à la fois.
/// </summary>
public static class PlacementCoordinator
{
    public enum Mode { None, Building, Unit }

    public static Mode CurrentMode { get; private set; } = Mode.None;
    public static BuildingObject SelectedBuilding { get; private set; }
    public static UnitObject SelectedUnit { get; private set; }

    /// <summary>
    /// Vrai quand le jeu ne doit pas réagir aux clics sur le terrain ni aux raccourcis
    /// (menu, écran de transition, pause, fin de partie).
    /// </summary>
    public static bool InputLocked { get; set; }

    /// <summary>Déclenché à chaque changement de sélection.</summary>
    public static event Action SelectionChanged;

    public static void SelectBuilding(BuildingObject prefab)
    {
        SelectedBuilding = prefab;
        SelectedUnit = null;
        CurrentMode = prefab != null ? Mode.Building : Mode.None;
        SelectionChanged?.Invoke();
    }

    public static void SelectUnit(UnitObject prefab)
    {
        SelectedUnit = prefab;
        SelectedBuilding = null;
        CurrentMode = prefab != null ? Mode.Unit : Mode.None;
        SelectionChanged?.Invoke();
    }

    public static void Clear()
    {
        if (CurrentMode == Mode.None) return;
        SelectedBuilding = null;
        SelectedUnit = null;
        CurrentMode = Mode.None;
        SelectionChanged?.Invoke();
    }

    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    /// <summary>Vrai si la souris est au-dessus d'un élément d'interface (pour ne pas placer à travers un bouton).</summary>
    public static bool IsPointerOverUI()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || Mouse.current == null) return false;
        PointerEventData pointer = new PointerEventData(eventSystem) { position = Mouse.current.position.ReadValue() };
        eventSystem.RaycastAll(pointer, uiHits);
        return uiHits.Count > 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        CurrentMode = Mode.None;
        SelectedBuilding = null;
        SelectedUnit = null;
        SelectionChanged = null;
        InputLocked = false;
    }
}
