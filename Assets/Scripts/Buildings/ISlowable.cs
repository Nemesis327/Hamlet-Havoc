/// <summary>
/// Combattant qui peut être ralenti (troupes touchées par le Brasero de givre).
/// Défini ici car l'assembly Buildings ne connaît pas les unités : <c>UnitObject</c> l'implémente.
/// </summary>
public interface ISlowable
{
    /// <summary>
    /// Ralentit pendant <paramref name="duration"/> secondes : vitesse multipliée par <paramref name="moveFactor"/>,
    /// délai entre deux attaques multiplié par <paramref name="attackDelayFactor"/>. Un nouvel appel prolonge le
    /// ralentissement sans le cumuler.
    /// </summary>
    void ApplySlow(float moveFactor, float attackDelayFactor, float duration);

    /// <summary>Vrai tant que le ralentissement est actif.</summary>
    bool IsSlowed { get; }
}
