namespace SaeMatchmaking;

/// <summary>
/// Paramètres du matchmaking, lus dans les variables d'environnement (format ASP.NET : Section__Cle).
/// Le secret JWT est lu dans un fichier (secret Docker partagé avec l'API) : Jwt__SecretFile.
/// Les durées sont en secondes ; les tests les raccourcissent.
/// </summary>
public sealed record Parametres(
    byte[] JwtSecret, string JwtIssuer, string JwtAudience,
    Uri SimulateurUrl, Uri ApiUrl,
    TimeSpan Construction, TimeSpan Armee, TimeSpan Attaque, TimeSpan Poses,
    TimeSpan Marge, TimeSpan Reconnexion, TimeSpan DelaiAuth,
    int MancheGagnantes)
{
    public static Parametres Charger(IConfiguration c)
    {
        var jwt = Secret(c, "Jwt:Secret");
        if (jwt.Length < 32)
            throw new InvalidOperationException("Le secret JWT doit faire au moins 32 caractères.");

        return new Parametres(
            JwtSecret: System.Text.Encoding.UTF8.GetBytes(jwt),
            JwtIssuer: c["Jwt:Issuer"] ?? "sae-but3-api",
            JwtAudience: c["Jwt:Audience"] ?? "sae-but3",
            SimulateurUrl: new Uri(c["Simulateur:Url"] ?? "http://simulateur:8082/"),
            ApiUrl: new Uri(c["Api:Url"] ?? "http://api:8080/"),             // parties classées
            Construction: Secondes(c, "Durees:Construction", 60),
            Armee: Secondes(c, "Durees:Armee", 30),
            Attaque: Secondes(c, "Durees:Attaque", 90),
            Poses: Secondes(c, "Durees:Poses", 30),
            Marge: Secondes(c, "Durees:Marge", 2),
            Reconnexion: Secondes(c, "Durees:Reconnexion", 30),
            DelaiAuth: Secondes(c, "Durees:Auth", 5),
            MancheGagnantes: int.Parse(c["Partie:MancheGagnantes"] ?? "3"));   // BO5
    }

    private static TimeSpan Secondes(IConfiguration c, string cle, double defaut) =>
        TimeSpan.FromSeconds(double.Parse(c[cle] ?? defaut.ToString(System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Lit "Cle" ou, à défaut, le fichier désigné par "CleFile".</summary>
    private static string Secret(IConfiguration c, string cle)
    {
        var fichier = c[cle + "File"];
        if (!string.IsNullOrWhiteSpace(fichier))
            return File.ReadAllText(fichier).Trim();
        return c[cle] ?? throw new InvalidOperationException($"Paramètre manquant : {cle} ou {cle}File");
    }

    // Le secret ne doit jamais apparaître dans les journaux
    public override string ToString() =>
        $"Jwt={JwtIssuer}/{JwtAudience} Simulateur={SimulateurUrl} Api={ApiUrl} Durées={Construction.TotalSeconds}/{Armee.TotalSeconds}/{Attaque.TotalSeconds}s";
}
