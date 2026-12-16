using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SaeMatchmaking;

/// <summary>MMR d'un joueur avant et après une partie classée (calculé par l'API, seule à écrire en base).</summary>
public sealed record EvolutionMmr(long Id, int Ancien, int Nouveau, string AncienPalier, string Palier);

/// <summary>Enregistre le résultat d'une partie classée. Null si l'API refuse ou ne répond pas.</summary>
public interface IResultats
{
    Task<EvolutionMmr[]?> PartieClassee(long joueur1, long joueur2, long vainqueur, int dureeSecondes, CancellationToken ct);
}

/// <summary>
/// Appel de la route interne de l'API (http://api:8080/interne/..., réseau sae-app, jamais exposée par nginx),
/// avec un jeton de service signé du secret JWT commun (audience distincte de celle des joueurs).
/// </summary>
public sealed class ResultatsHttp(HttpClient http, Parametres p, ILogger<ResultatsHttp> log) : IResultats
{
    public const string Audience = "sae-but3-interne";
    private readonly JsonWebTokenHandler jetons = new();

    public async Task<EvolutionMmr[]?> PartieClassee(long joueur1, long joueur2, long vainqueur, int dureeSecondes, CancellationToken ct)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, "interne/parties-classees")
        {
            Content = JsonContent.Create(new { joueur1, joueur2, vainqueur, dureeSecondes }, options: Json.Options),
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Jeton());
        try
        {
            using var reponse = await http.SendAsync(requete, ct);
            if (reponse.IsSuccessStatusCode)
                return await reponse.Content.ReadFromJsonAsync<EvolutionMmr[]>(Json.Options, ct);
            log.LogError("Partie classée refusée par l'API : {Statut}", (int)reponse.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // Pas de nouvel essai : l'API a pu l'enregistrer avant de couper, le MMR compterait deux fois
            log.LogError(e, "Partie classée non enregistrée : API injoignable ({J1} contre {J2}, vainqueur {V})",
                joueur1, joueur2, vainqueur);
        }
        return null;
    }

    private string Jeton()
    {
        var maintenant = DateTime.UtcNow;
        return jetons.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = p.JwtIssuer,
            Audience = Audience,
            IssuedAt = maintenant,
            NotBefore = maintenant,
            Expires = maintenant.AddMinutes(1),
            Claims = new Dictionary<string, object> { ["sub"] = "matchmaking" },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(p.JwtSecret), SecurityAlgorithms.HmacSha256),
        });
    }
}
