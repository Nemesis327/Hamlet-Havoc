namespace SaeApi.Donnees;

/// <summary>
/// Règles des parties classées : paliers et calcul Elo. Seule source des seuils : le jeu et le site
/// affichent le nom du palier renvoyé par l'API, sans le recalculer.
/// </summary>
public static class Elo
{
    /// <summary>Gain maximal d'une partie (adversaires de même niveau : ±K/2).</summary>
    public const int K = 32;

    // Un compte neuf (MMR 1000) commence en Argent : une défaite le fait passer en Bronze
    private static readonly (int Min, string Nom)[] Seuils =
        [(1400, "Diamant"), (1250, "Platine"), (1100, "Or"), (950, "Argent"), (0, "Bronze")];

    public static string Palier(int mmr) => Seuils.First(s => mmr >= s.Min).Nom;

    /// <summary>Points gagnés par le vainqueur et perdus par le perdant (au moins 1).</summary>
    public static int Ecart(int mmrVainqueur, int mmrPerdant)
    {
        var attendu = 1 / (1 + Math.Pow(10, (mmrPerdant - mmrVainqueur) / 400.0));
        return Math.Max(1, (int)Math.Round(K * (1 - attendu)));
    }
}
