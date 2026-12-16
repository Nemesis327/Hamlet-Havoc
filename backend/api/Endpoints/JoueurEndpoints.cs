using System.Security.Claims;
using SaeApi.Donnees;
using SaeApi.Securite;

namespace SaeApi.Endpoints;

public sealed record Profil(long Id, string Pseudo, string Email, int Mmr, string Palier, DateTime DateCreation);
public sealed record DemandeSuppression(string? MotDePasse);

public static class JoueurEndpoints
{
    public static void MapJoueurs(this IEndpointRouteBuilder app)
    {
        // Profil du joueur connecté (jeton d'accès obligatoire)
        app.MapGet("/api/joueurs/moi", async (ClaimsPrincipal user, DepotJoueurs depot) =>
        {
            var j = await depot.ParId(AuthEndpoints.JoueurId(user));
            return j is null || DepotJoueurs.EstSupprime(j)
                ? AuthEndpoints.Erreur(404, "joueur_introuvable", "Compte supprimé.")
                : Results.Ok(new Profil(j.Id, j.Pseudo, j.Email, j.Mmr, Elo.Palier(j.Mmr), j.DateCreation));
        }).RequireAuthorization();

        // RGPD, droit d'accès et portabilité : le joueur télécharge toutes ses données
        app.MapGet("/api/joueurs/moi/donnees", async (ClaimsPrincipal user, DepotJoueurs depot) =>
        {
            var j = await depot.ParId(AuthEndpoints.JoueurId(user));
            if (j is null || DepotJoueurs.EstSupprime(j))
                return AuthEndpoints.Erreur(404, "joueur_introuvable", "Compte supprimé.");
            return Results.Text(await depot.ExporterDonnees(j.Id), "application/json");
        }).RequireAuthorization();

        // RGPD, droit à l'effacement : le joueur supprime lui-même son compte (mot de passe redemandé)
        app.MapPost("/api/joueurs/moi/suppression", async (DemandeSuppression d, ClaimsPrincipal user,
                                                           DepotJoueurs depot, HacheurMotDePasse hacheur,
                                                           MagasinRefresh refresh) =>
        {
            var j = await depot.ParId(AuthEndpoints.JoueurId(user));
            if (j is null || DepotJoueurs.EstSupprime(j))
                return AuthEndpoints.Erreur(404, "joueur_introuvable", "Compte supprimé.");
            if (!await hacheur.Verifier(d.MotDePasse ?? "", j.HashMdp))
                return AuthEndpoints.Erreur(401, "identifiants_invalides", "Mot de passe incorrect.");

            await depot.Anonymiser(j.Id);       // même anonymisation que la suppression par un admin
            await refresh.RevoquerTout(j.Id);   // déconnecte toutes ses sessions
            return Results.NoContent();
        }).RequireAuthorization();

        // Classement public (vue v_classement de Tarik)
        app.MapGet("/api/classement", async (DepotJoueurs depot, int? limite) =>
            Results.Ok(await depot.Classement(Math.Clamp(limite ?? 50, 1, 100))));

        // Stats des unités et bâtiments (vue v_catalogue_json) : le client vérifie sa version du catalogue
        app.MapGet("/api/catalogue", async (DepotJoueurs depot) =>
            Results.Text(await depot.Catalogue(), "application/json"));
    }
}
