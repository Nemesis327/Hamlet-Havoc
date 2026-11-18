/// <summary>
/// Rempart : bloc d'une case, solide et peu cher, sans attaque.
/// Il ne rapporte pas de score quand il est détruit et se pose en glissant la souris.
/// Il est destiné à bloquer le passage des unités (une fois le pathfinding en place).
/// </summary>
public class WallBuilding : BuildingObject
{
    public override string CategoryLabel => "Rempart";
    public override bool SupportsDragPlacement => true;

    public override void Behaviour()
    {
        // Aucun comportement : le rempart encaisse.
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription() + "\nMaintenir le clic pour en poser plusieurs";
    }
}
