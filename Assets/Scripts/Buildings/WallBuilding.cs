/// <summary>
/// Rempart : bloc d'une case, solide et peu cher, sans attaque.
/// Il ne rapporte pas de score quand il est détruit et se pose en glissant la souris.
/// Sans pathfinding, il ne bloque pas les unités : il encaisse seulement les coups de celles qui le visent.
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

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription() + "\nMaintenir le clic pour en poser plusieurs";
    }
}
