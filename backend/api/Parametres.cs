namespace SaeApi;

/// <summary>
/// Paramètres de l'API, lus dans les variables d'environnement (format ASP.NET : Section__Cle).
/// Les mots de passe ne sont jamais dans l'environnement : on lit le CHEMIN d'un secret Docker
/// (Db__PasswordFile, Redis__PasswordFile, Jwt__SecretFile). Les variantes sans "File" restent
/// possibles pour le développement local.
/// </summary>
public sealed record Parametres(
    string DbHost, int DbPort, string DbName, string DbUser, string DbPassword,
    string RedisEndpoint, string RedisPassword,
    byte[] JwtSecret, string JwtIssuer, string JwtAudience,
    TimeSpan DureeAcces, TimeSpan DureeRefresh,
    IReadOnlySet<long> Admins)
{
    public static Parametres Charger(IConfiguration c)
    {
        var jwt = Secret(c, "Jwt:Secret");
        if (jwt.Length < 32)
            throw new InvalidOperationException("Le secret JWT doit faire au moins 32 caractères.");

        return new Parametres(
            DbHost: c["Db:Host"] ?? "localhost",
            DbPort: int.Parse(c["Db:Port"] ?? "5432"),
            DbName: c["Db:Database"] ?? "sae_jeu",
            DbUser: c["Db:Username"] ?? "serveur_jeu",
            DbPassword: Secret(c, "Db:Password"),
            RedisEndpoint: c["Redis:Endpoint"] ?? "localhost:6379",
            RedisPassword: Secret(c, "Redis:Password", obligatoire: false),   // Redis local de dev : sans mot de passe
            JwtSecret: System.Text.Encoding.UTF8.GetBytes(jwt),
            JwtIssuer: c["Jwt:Issuer"] ?? "sae-but3-api",
            JwtAudience: c["Jwt:Audience"] ?? "sae-but3",
            DureeAcces: TimeSpan.FromMinutes(int.Parse(c["Jwt:AccessMinutes"] ?? "15")),
            DureeRefresh: TimeSpan.FromDays(int.Parse(c["Jwt:RefreshDays"] ?? "7")),
            // Ids de joueurs séparés par des virgules ; vide = administration fermée à tous
            Admins: (c["Admin:Joueurs"] ?? "").Split(',')
                .Select(x => long.TryParse(x, out var id) ? id : 0).Where(id => id > 0).ToHashSet());
    }

    /// <summary>Lit "Cle" ou, à défaut, le fichier désigné par "CleFile".</summary>
    private static string Secret(IConfiguration c, string cle, bool obligatoire = true)
    {
        var fichier = c[cle + "File"];
        if (!string.IsNullOrWhiteSpace(fichier))
            return File.ReadAllText(fichier).Trim();
        return c[cle] ?? (obligatoire
            ? throw new InvalidOperationException($"Paramètre manquant : {cle} ou {cle}File")
            : "");
    }

    // Les secrets ne doivent jamais apparaître dans les journaux
    public override string ToString() =>
        $"Db={DbUser}@{DbHost}:{DbPort}/{DbName} Redis={RedisEndpoint} Jwt={JwtIssuer}/{JwtAudience} Admins=[{string.Join(',', Admins)}]";
}
