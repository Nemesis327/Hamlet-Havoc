using Microsoft.IdentityModel.JsonWebTokens;
using SaeApi.Donnees;
using SaeApi.Securite;

namespace SaeApi.Endpoints;

/// <summary>Partie classée terminée, envoyée par le matchmaking. Vainqueur = id d'un des deux joueurs.</summary>
public sealed record DemandePartieClassee(long Joueur1, long Joueur2, long Vainqueur, int DureeSecondes);

/// <summary>
/// Routes réservées aux autres services de VM1 (réseau Docker sae-app). Hors de /api/ : nginx ne les transmet pas.
/// Le matchmaking s'authentifie avec un jeton signé du secret JWT commun, d'audience <see cref="Audience"/>
/// (un jeton de joueur n'est pas accepté ici, ni ce jeton sur les routes des joueurs).
/// </summary>
public static class InterneEndpoints
{
    public const string Audience = "sae-but3-interne";

    public static void MapInterne(this IEndpointRouteBuilder app)
    {
        app.MapPost("/interne/parties-classees", async (HttpRequest req, DemandePartieClassee d, DepotJoueurs depot,
            ServiceJetons jetons) =>
        {
            if (!await Autorise(req, jetons)) return Results.Unauthorized();
            if (d.Joueur1 <= 0 || d.Joueur2 <= 0 || d.Joueur1 == d.Joueur2 || (d.Vainqueur != d.Joueur1 && d.Vainqueur != d.Joueur2))
                return AuthEndpoints.Erreur(400, "partie_invalide", "Joueurs ou vainqueur invalides.");
            var evolution = await depot.EnregistrerPartieClassee(d.Joueur1, d.Joueur2, d.Vainqueur, d.DureeSecondes);
            return evolution is null
                ? AuthEndpoints.Erreur(404, "joueur_introuvable", "Joueur introuvable.")
                : Results.Ok(evolution);
        });
    }

    private static async Task<bool> Autorise(HttpRequest req, ServiceJetons jetons)
    {
        var entete = req.Headers.Authorization.ToString();
        if (!entete.StartsWith("Bearer ", StringComparison.Ordinal)) return false;
        var validation = jetons.Validation();
        validation.ValidAudience = Audience;
        var resultat = await new JsonWebTokenHandler().ValidateTokenAsync(entete["Bearer ".Length..], validation);
        return resultat.IsValid && resultat.Claims.TryGetValue("sub", out var sub) && sub as string == "matchmaking";
    }
}
