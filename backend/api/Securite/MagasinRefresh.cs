using System.Security.Cryptography;
using System.Text;
using StackExchange.Redis;

namespace SaeApi.Securite;

/// <summary>
/// Refresh tokens opaques stockés dans Redis (sur VM2), donc révocables à tout moment.
///
/// Jeton remis au client : "&lt;id&gt;.&lt;secret&gt;" (aléatoires, base64url). Redis ne garde que
/// l'empreinte SHA-256 du secret : une fuite de Redis ne permet pas de se connecter.
///
/// Rotation : chaque utilisation remplace le jeton par un nouveau de la même « famille ».
/// Si un jeton déjà utilisé est présenté de nouveau, il a été volé : toute la famille est révoquée
/// et l'appareil légitime devra se reconnecter.
///
/// Clés : sae:rt:&lt;id&gt; (hash uid/fam/h) · sae:rtused:&lt;id&gt; (marqueur de rejeu)
///        sae:rtfam:&lt;famille&gt; (ids de la famille) · sae:rtuser:&lt;joueur&gt; (familles du joueur)
/// </summary>
public sealed class MagasinRefresh(IConnectionMultiplexer redis, Parametres p)
{
    private const string PrefixeJeton = "sae:rt:";
    private static readonly string LuaConsommer = Lire("consommer.lua");
    private static readonly string LuaRevoquer = Lire("revoquer_famille.lua");

    private IDatabase Db => redis.GetDatabase();

    public enum Statut { Ok, Inconnu, Invalide, Rejeu }
    public sealed record Resultat(Statut Statut, long JoueurId = 0, string NouveauJeton = "");

    /// <summary>Crée le premier jeton d'une famille (nouvelle connexion).</summary>
    public async Task<string> Emettre(long joueurId)
    {
        var famille = Aleatoire(16);
        var id = Aleatoire(16);
        var secret = Aleatoire(32);
        var ttl = p.DureeRefresh;

        var tx = Db.CreateTransaction();
        _ = tx.HashSetAsync(PrefixeJeton + id,
        [
            new HashEntry("uid", joueurId),
            new HashEntry("fam", famille),
            new HashEntry("h", Empreinte(secret)),
        ]);
        _ = tx.KeyExpireAsync(PrefixeJeton + id, ttl);
        _ = tx.SetAddAsync("sae:rtfam:" + famille, id);
        _ = tx.KeyExpireAsync("sae:rtfam:" + famille, ttl);
        _ = tx.SetAddAsync("sae:rtuser:" + joueurId, famille);
        _ = tx.KeyExpireAsync("sae:rtuser:" + joueurId, ttl);
        if (!await tx.ExecuteAsync())
            throw new InvalidOperationException("Écriture du refresh token impossible.");

        return id + "." + secret;
    }

    /// <summary>Vérifie et consomme un jeton (il ne peut servir qu'une fois), et émet le suivant.</summary>
    public async Task<Resultat> Consommer(string jeton)
    {
        if (!Decouper(jeton, out var id, out var secret)) return new(Statut.Inconnu);

        var nouvelId = Aleatoire(16);
        var nouveauSecret = Aleatoire(32);
        var r = (RedisResult[])(await Db.ScriptEvaluateAsync(LuaConsommer,
            [PrefixeJeton + id, "sae:rtused:" + id, PrefixeJeton + nouvelId],
            [Empreinte(secret), (long)p.DureeRefresh.TotalSeconds, nouvelId, Empreinte(nouveauSecret), PrefixeJeton]))!;

        switch ((string?)r[0])
        {
            case "ok":
                return new(Statut.Ok, (long)r[1], nouvelId + "." + nouveauSecret);
            case "rejeu":
                return new(Statut.Rejeu);
            case "invalide":
                return new(Statut.Invalide);
            default:
                return new(Statut.Inconnu);
        }
    }

    /// <summary>Déconnexion de l'appareil qui présente ce jeton.</summary>
    public async Task<bool> Revoquer(string jeton)
    {
        if (!Decouper(jeton, out var id, out var secret)) return false;
        var v = await Db.HashGetAsync(PrefixeJeton + id, ["fam", "h"]);
        if (v[0].IsNull || (string?)v[1] != Empreinte(secret)) return false;
        await RevoquerFamille((string)v[0]!);
        return true;
    }

    /// <summary>Déconnexion de tous les appareils du joueur.</summary>
    public async Task<int> RevoquerTout(long joueurId)
    {
        var familles = await Db.SetMembersAsync("sae:rtuser:" + joueurId);
        foreach (var f in familles) await RevoquerFamille((string)f!);
        await Db.KeyDeleteAsync("sae:rtuser:" + joueurId);
        return familles.Length;
    }

    private Task RevoquerFamille(string famille) =>
        Db.ScriptEvaluateAsync(LuaRevoquer, ["sae:rtfam:" + famille], [PrefixeJeton]);

    private static bool Decouper(string? jeton, out string id, out string secret)
    {
        id = secret = "";
        if (string.IsNullOrEmpty(jeton) || jeton.Length > 200) return false;
        var i = jeton.IndexOf('.');
        if (i <= 0 || i == jeton.Length - 1) return false;
        id = jeton[..i];
        secret = jeton[(i + 1)..];
        return id.All(EstBase64Url) && secret.All(EstBase64Url);
    }

    private static bool EstBase64Url(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';

    private static string Aleatoire(int octets) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(octets)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Empreinte(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    internal static string Lire(string fichier)
    {
        var a = typeof(MagasinRefresh).Assembly;
        using var s = a.GetManifestResourceStream("SaeApi.Securite.lua." + fichier)
            ?? throw new InvalidOperationException("Script Lua introuvable : " + fichier);
        return new StreamReader(s).ReadToEnd();
    }
}
