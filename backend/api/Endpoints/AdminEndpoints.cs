using System.Security.Claims;
using System.Security.Cryptography;
using SaeApi.Donnees;
using SaeApi.Securite;

namespace SaeApi.Endpoints;

public sealed record DemandeModification(string? Pseudo, string? Email, int? Mmr);
public sealed record PageJoueurs(long Total, int Page, int Taille, IEnumerable<Profil> Joueurs);

/// <summary>Gestion des comptes par les administrateurs (page /admin/ servie par nginx).</summary>
public static class AdminEndpoints
{
    public const string Politique = "admin";
    private const int Taille = 25;
    // Sans caractères ambigus (0/O, 1/l/I) : le mot de passe est recopié à la main
    private const string Alphabet = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/joueurs").RequireAuthorization(Politique);

        g.MapGet("", async (DepotJoueurs depot, string? recherche, int? page) =>
        {
            var n = Math.Max(1, page ?? 1);
            var (total, joueurs) = await depot.Lister(recherche?.Trim() ?? "", n, Taille);
            return Results.Ok(new PageJoueurs(total, n, Taille, joueurs.Select(Public)));
        });

        // Toutes les actions sur un compte : il doit exister et ne pas être celui d'un autre administrateur
        var compte = g.MapGroup("/{id:long}").AddEndpointFilter(async (ctx, suite) =>
        {
            var http = ctx.HttpContext;
            var id = long.Parse((string)http.Request.RouteValues["id"]!);
            var admin = AuthEndpoints.JoueurId(http.User);
            if (id != admin && http.RequestServices.GetRequiredService<Parametres>().Admins.Contains(id))
                return AuthEndpoints.Erreur(403, "compte_admin", "Ce compte est celui d'un autre administrateur.");

            var joueur = await http.RequestServices.GetRequiredService<DepotJoueurs>().ParId(id);
            if (joueur is null || DepotJoueurs.EstSupprime(joueur))
                return AuthEndpoints.Erreur(404, "joueur_introuvable", "Ce compte n'existe pas.");

            http.RequestServices.GetRequiredService<ILogger<Parametres>>().LogInformation(
                "Administration : {Methode} {Route} (joueur {JoueurId}) demandé par l'administrateur {AdminId}",
                http.Request.Method, (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText, id, admin);
            return await suite(ctx);
        });

        compte.MapPut("", async (long id, DemandeModification d, ClaimsPrincipal user, DepotJoueurs depot) =>
        {
            var pseudo = d.Pseudo?.Trim() ?? "";
            var email = d.Email?.Trim().ToLowerInvariant() ?? "";
            if (AuthEndpoints.VerifierIdentite(pseudo, email) is { } invalide) return invalide;
            if (d.Mmr is not >= 0) return AuthEndpoints.Erreur(400, "mmr_invalide", "MMR : nombre entier positif ou nul.");
            if (await AuthEndpoints.VerifierLibre(depot, pseudo, email, id) is { } pris) return pris;

            return await depot.Modifier(id, pseudo, email, d.Mmr.Value,
                                    DepotJoueurs.ParAdmin(AuthEndpoints.JoueurId(user)))
                ? Results.Ok(Public((await depot.ParId(id))!))
                : AuthEndpoints.Erreur(409, "compte_existant", "Ce pseudo ou cet email est déjà utilisé.");
        });

        compte.MapPost("/mot-de-passe", async (long id, ClaimsPrincipal user, DepotJoueurs depot, HacheurMotDePasse hacheur,
                                               MagasinRefresh refresh, VerrouConnexion verrou) =>
        {
            var mdp = RandomNumberGenerator.GetString(Alphabet, 16);
            await depot.MettreAJourHash(id, await hacheur.Hacher(mdp), DepotJoueurs.ParAdmin(AuthEndpoints.JoueurId(user)));
            await refresh.RevoquerTout(id);
            await verrou.Reussite("", id);
            return Results.Ok(new { motDePasse = mdp });
        });

        compte.MapPost("/deconnexion", async (long id, MagasinRefresh refresh) =>
        {
            await refresh.RevoquerTout(id);
            return Results.NoContent();
        });

        compte.MapPost("/deblocage", async (long id, VerrouConnexion verrou) =>
        {
            await verrou.Reussite("", id);
            return Results.NoContent();
        });

        compte.MapDelete("", async (long id, ClaimsPrincipal user, DepotJoueurs depot, MagasinRefresh refresh) =>
        {
            if (id == AuthEndpoints.JoueurId(user))
                return AuthEndpoints.Erreur(403, "compte_admin", "Vous ne pouvez pas supprimer votre propre compte.");
            await depot.Anonymiser(id, DepotJoueurs.ParAdmin(AuthEndpoints.JoueurId(user)));
            await refresh.RevoquerTout(id);
            return Results.NoContent();
        });
    }

    private static Profil Public(Joueur j) => new(j.Id, j.Pseudo, j.Email, j.Mmr, j.DateCreation);
}
