using System.Security.Cryptography;
using System.Text;
using StackExchange.Redis;

namespace SaeApi.Securite;

/// <summary>
/// Après 5 échecs de connexion sur un même identifiant, le compte est bloqué 15 minutes.
/// Complète la limite par IP de nginx (5 requêtes/min) contre une attaque répartie sur plusieurs IP.
/// </summary>
public sealed class VerrouConnexion(IConnectionMultiplexer redis)
{
    public const int MaxEchecs = 5;
    public static readonly TimeSpan Duree = TimeSpan.FromMinutes(15);

    private static RedisKey Cle(string identifiant) =>
        "sae:loginfail:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identifiant.Trim().ToLowerInvariant())));

    public async Task<TimeSpan?> Bloque(string identifiant)
    {
        var db = redis.GetDatabase();
        var n = await db.StringGetAsync(Cle(identifiant));
        if (n.IsNull || (long)n < MaxEchecs) return null;
        return await db.KeyTimeToLiveAsync(Cle(identifiant)) ?? Duree;
    }

    public async Task Echec(string identifiant)
    {
        var db = redis.GetDatabase();
        var n = await db.StringIncrementAsync(Cle(identifiant));
        if (n == 1) await db.KeyExpireAsync(Cle(identifiant), Duree);
    }

    public Task Reussite(string identifiant) => redis.GetDatabase().KeyDeleteAsync(Cle(identifiant));
}
