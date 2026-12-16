using System.Security.Claims;
using SaeApi.Donnees;

namespace SaeApi.Endpoints;

public sealed record Profil(long Id, string Pseudo, string Email, int Mmr, string Palier, DateTime DateCreation);

public static class JoueurEndpoints
{
    public static void MapJoueurs(this IEndpointRouteBuilder app)
    {
        // Profil du joueur connecté (jeton d'accès obligatoire)
        app.MapGet("/api/joueurs/moi", async (ClaimsPrincipal user, DepotJoueurs depot) =>
        {
            var j = await depot.ParId(AuthEndpoints.JoueurId(user));
            return j is null
                ? AuthEndpoints.Erreur(404, "joueur_introuvable", "Compte supprimé.")
                : Results.Ok(new Profil(j.Id, j.Pseudo, j.Email, j.Mmr, Elo.Palier(j.Mmr), j.DateCreation));
        }).RequireAuthorization();

        // Classement public (vue v_classement de Tarik)
        app.MapGet("/api/classement", async (DepotJoueurs depot, int? limite) =>
            Results.Ok(await depot.Classement(Math.Clamp(limite ?? 50, 1, 100))));

        // Stats des unités et bâtiments (vue v_catalogue_json) : le client vérifie sa version du catalogue
        app.MapGet("/api/catalogue", async (DepotJoueurs depot) =>
            Results.Text(await depot.Catalogue(), "application/json"));
    }
}
