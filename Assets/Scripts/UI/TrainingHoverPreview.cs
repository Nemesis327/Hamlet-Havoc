using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// En construction, survoler un de ses bâtiments de troupe posés affiche au-dessus de lui la troupe
/// qu'il débloque. Ajouté par <see cref="SelectionBar"/> : rien à câbler dans la scène.
/// </summary>
public class TrainingHoverPreview : MonoBehaviour
{
    private SelectionBar bar;
    private PlacementSystem placementSystem;
    private RectTransform panel;
    private UnitPreviewStrip strip;

    public static TrainingHoverPreview Create(SelectionBar bar, PlacementSystem placementSystem)
    {
        TrainingHoverPreview preview = bar.gameObject.AddComponent<TrainingHoverPreview>();
        preview.bar = bar;
        preview.placementSystem = placementSystem;
        preview.Build();
        return preview;
    }

    private void Build()
    {
        Image background = UIFactory.CreateImage("Training Preview", transform, new Color(0.05f, 0.06f, 0.08f, 0.95f));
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
        TrainingBuilding training = HoveredTraining();
        List<UnitObject> units = training != null ? bar.UnitsTrainedBy(training) : null;
        bool visible = units != null && units.Count > 0;
        if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
        if (!visible) return;

        strip.Show("DÉBLOQUE :", units);
        panel.sizeDelta = new Vector2(Mathf.Max(160f, UnitPreviewStrip.WidthFor(units.Count) + 24f),
            UnitPreviewStrip.Height + 18f);
        Place(training);
    }

    /// <summary>Bâtiment de troupe du joueur actif sous la souris, hors action en cours.</summary>
    private TrainingBuilding HoveredTraining()
    {
        if (placementSystem == null || !placementSystem.CanBuildNow || placementSystem.BuildingInHand != null) return null;
        if (PlacementCoordinator.InputLocked || PlacementCoordinator.CurrentMode != PlacementCoordinator.Mode.None) return null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null || PlacementCoordinator.IsPointerOverUI()) return null;

        Vector2 position = view.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        foreach (Collider2D hit in Physics2D.OverlapPointAll(position))
        {
            TrainingBuilding training = hit.GetComponentInParent<TrainingBuilding>();
            if (training != null && training.TeamId == placementSystem.PlayerTeam) return training;
        }
        return null;
    }

    /// <summary>Panneau centré au-dessus du bâtiment.</summary>
    private void Place(TrainingBuilding training)
    {
        Collider2D box = training.GetComponent<Collider2D>();
        Vector3 top = box != null
            ? new Vector3(box.bounds.center.x, box.bounds.max.y, 0f)
            : training.transform.position;
        Canvas canvas = GetComponentInParent<Canvas>();
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransform root = (RectTransform)transform;
        Vector2 screen = Camera.main.WorldToScreenPoint(top);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out Vector2 local))
            panel.localPosition = new Vector3(local.x, local.y + 8f, 0f);
    }
}
