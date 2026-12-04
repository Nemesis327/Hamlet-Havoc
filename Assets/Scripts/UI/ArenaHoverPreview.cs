using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// En construction, survoler une de ses arènes posées affiche au-dessus d'elle les troupes
/// débloquées par ses arènes. Ajouté par <see cref="SelectionBar"/> : rien à câbler dans la scène.
/// </summary>
public class ArenaHoverPreview : MonoBehaviour
{
    private SelectionBar bar;
    private PlacementSystem placementSystem;
    private RectTransform panel;
    private UnitPreviewStrip strip;

    public static ArenaHoverPreview Create(SelectionBar bar, PlacementSystem placementSystem)
    {
        ArenaHoverPreview preview = bar.gameObject.AddComponent<ArenaHoverPreview>();
        preview.bar = bar;
        preview.placementSystem = placementSystem;
        preview.Build();
        return preview;
    }

    private void Build()
    {
        Image background = UIFactory.CreateImage("Arena Preview", transform, new Color(0.05f, 0.06f, 0.08f, 0.95f));
        background.raycastTarget = false;
        background.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.15f);
        panel = background.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0f);
        strip = UnitPreviewStrip.Create(panel);
        UIFactory.Stretch((RectTransform)strip.transform, 12f, 12f, 10f, 8f);
        panel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (panel == null) return;
        ArenaBuilding arena = HoveredArena();
        List<UnitObject> units = arena != null ? bar.UnitsUnlockedByArenas(1, bar.OwnedArenas) : null;
        bool visible = units != null && units.Count > 0;
        if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
        if (!visible) return;

        strip.Show("NOUVEAU :", units);
        panel.sizeDelta = new Vector2(Mathf.Max(160f, UnitPreviewStrip.WidthFor(units.Count) + 24f),
            UnitPreviewStrip.Height + 18f);
        Place(arena);
    }

    /// <summary>Arène du joueur actif sous la souris, hors action en cours.</summary>
    private ArenaBuilding HoveredArena()
    {
        if (placementSystem == null || !placementSystem.CanBuildNow || placementSystem.BuildingInHand != null) return null;
        if (PlacementCoordinator.InputLocked || PlacementCoordinator.CurrentMode != PlacementCoordinator.Mode.None) return null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null || PlacementCoordinator.IsPointerOverUI()) return null;

        Vector2 position = view.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        foreach (Collider2D hit in Physics2D.OverlapPointAll(position))
        {
            ArenaBuilding arena = hit.GetComponentInParent<ArenaBuilding>();
            if (arena != null && arena.TeamId == placementSystem.PlayerTeam) return arena;
        }
        return null;
    }

    /// <summary>Panneau centré au-dessus de l'arène.</summary>
    private void Place(ArenaBuilding arena)
    {
        Collider2D box = arena.GetComponent<Collider2D>();
        Vector3 top = box != null
            ? new Vector3(box.bounds.center.x, box.bounds.max.y, 0f)
            : arena.transform.position;
        Canvas canvas = GetComponentInParent<Canvas>();
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransform root = (RectTransform)transform;
        Vector2 screen = Camera.main.WorldToScreenPoint(top);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out Vector2 local))
            panel.localPosition = new Vector3(local.x, local.y + 8f, 0f);
    }
}
