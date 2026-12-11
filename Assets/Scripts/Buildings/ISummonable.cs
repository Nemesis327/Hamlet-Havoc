/// <summary>
/// Combattant qu'un bâtiment peut invoquer (le Paladin de l'<see cref="ArenaBuilding"/>).
/// Défini ici car l'assembly Buildings ne connaît pas les unités : <c>UnitObject</c> l'implémente.
/// </summary>
public interface ISummonable
{
    /// <summary>Vrai pour un combattant invoqué par un bâtiment (et non posé par un joueur).</summary>
    bool IsSummoned { get; }

    /// <summary>Appelé juste après l'invocation, une fois l'équipe fixée : le combattant devient un gardien.</summary>
    void OnSummoned(BuildingObject summoner);
}
