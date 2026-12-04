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

    private static readonly string LuaTenter = MagasinRefresh.Lire("tenter.lua");

    // Par compte s'il existe : sinon pseudo et email donneraient chacun 5 essais
    private static RedisKey Cle(string identifiant, long? joueurId) =>
        "sae:loginfail:" + (joueurId?.ToString() ??
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identifiant.Trim().ToLowerInvariant()))));

    /// <summary>Compte la tentative ; renvoie le temps restant si le compte est bloqué.</summary>
    public async Task<TimeSpan?> Tenter(string identifiant, long? joueurId)
    {
        var r = (RedisResult[])(await redis.GetDatabase().ScriptEvaluateAsync(LuaTenter,
            [Cle(identifiant, joueurId)], [(long)Duree.TotalSeconds, MaxEchecs]))!;
        return (long)r[0] > MaxEchecs ? TimeSpan.FromSeconds((long)r[1]) : null;
    }

    public Task Reussite(string identifiant, long? joueurId) => redis.GetDatabase().KeyDeleteAsync(Cle(identifiant, joueurId));
}
