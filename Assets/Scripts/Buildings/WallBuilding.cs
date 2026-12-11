using System.Collections.Generic;
/// <summary>
/// Rempart : bloc d'une case, solide et peu cher, sans attaque.
/// Il ne rapporte pas de score quand il est détruit et se pose en glissant la souris.
/// Il bloque la marche des troupes, qui le contournent ; elles ne le détruisent que si leur cible est
/// encerclée (HybridPathfinder.FindBuildingRoute). Les unités à distance tirent par-dessus.
/// Sa destruction ne compte pas pour gagner la manche.
/// </summary>
public class WallBuilding : BuildingObject
{
    public override string CategoryLabel => "Rempart";
    public override bool SupportsDragPlacement => true;
    public override bool CountsForScore => false;

    public override void Behaviour()
    {
        // Aucun comportement : le rempart encaisse.
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Drag, "Maintenir le clic pour en poser plusieurs"));
        base.FillPassives(passives);
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription() + "\nMaintenir le clic pour en poser plusieurs";
    }
}
