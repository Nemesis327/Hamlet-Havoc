using System.Net.Mail;
using System.Security.Claims;
using System.Text.RegularExpressions;
using SaeApi.Donnees;
using SaeApi.Securite;

namespace SaeApi.Endpoints;

public sealed record DemandeInscription(string? Pseudo, string? Email, string? MotDePasse);
public sealed record DemandeConnexion(string? Identifiant, string? MotDePasse);
public sealed record DemandeRefresh(string? RefreshToken);
public sealed record JoueurPublic(long Id, string Pseudo, int Mmr, string Palier)
{
    public JoueurPublic(long id, string pseudo, int mmr) : this(id, pseudo, mmr, Elo.Palier(mmr)) { }
}
public sealed record ReponseJetons(string AccessToken, string TokenType, int ExpiresIn, string RefreshToken, JoueurPublic Joueur);

public static partial class AuthEndpoints
{
    [GeneratedRegex("^[A-Za-z0-9_-]{3,32}$")]
    private static partial Regex PseudoValide();

    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth");

        // ---------------------------------------------------------- inscription
        g.MapPost("/inscription", async (DemandeInscription d, DepotJoueurs depot, HacheurMotDePasse hacheur) =>
        {
            var pseudo = d.Pseudo?.Trim() ?? "";
            var email = d.Email?.Trim().ToLowerInvariant() ?? "";
            var mdp = d.MotDePasse ?? "";

            if (VerifierIdentite(pseudo, email) is { } invalide) return invalide;
            if (mdp.Length is < 10 or > 128)
                return Erreur(400, "mot_de_passe_invalide", "Mot de passe : entre 10 et 128 caractères.");
            if (mdp.Contains(pseudo, StringComparison.OrdinalIgnoreCase))
                return Erreur(400, "mot_de_passe_invalide", "Le mot de passe ne doit pas contenir le pseudo.");

            if (await VerifierLibre(depot, pseudo, email) is { } pris) return pris;

            var joueur = await depot.Creer(pseudo, email, await hacheur.Hacher(mdp));
            return joueur is null
                ? Erreur(409, "compte_existant", "Ce pseudo ou cet email est déjà utilisé.")
                : Results.Created($"/api/joueurs/{joueur.Id}", new JoueurPublic(joueur.Id, joueur.Pseudo, joueur.Mmr));
        });

        // ------------------------------------------------------------ connexion
        g.MapPost("/connexion", async (DemandeConnexion d, DepotJoueurs depot, HacheurMotDePasse hacheur,
                                        VerrouConnexion verrou, ServiceJetons jetons, MagasinRefresh refresh,
                                        Parametres p, ILogger<DemandeConnexion> log) =>
        {
            var identifiant = d.Identifiant?.Trim() ?? "";
            var mdp = d.MotDePasse ?? "";
            if (identifiant.Length is 0 or > 255 || mdp.Length is 0 or > 128)
                return Erreur(400, "requete_invalide", "Identifiant et mot de passe requis.");

            var joueur = await depot.ParIdentifiant(identifiant);
            if (await verrou.Tenter(identifiant, joueur?.Id) is { } reste)
                return Erreur(429, "compte_bloque",
                    $"Trop d'échecs de connexion. Réessayez dans {Math.Ceiling(reste.TotalMinutes)} min.");

            if (!await hacheur.Verifier(mdp, joueur?.HashMdp) || joueur is null)
            {
                log.LogWarning("Échec de connexion pour un identifiant ({Longueur} car.)", identifiant.Length);
                // Même message que le pseudo existe ou non : on ne révèle pas quels comptes existent
                return Erreur(401, "identifiants_invalides", "Identifiant ou mot de passe incorrect.");
            }

            await verrou.Reussite(identifiant, joueur.Id);
            await depot.MarquerConnexion(joueur.Id);
            log.LogInformation("Connexion du joueur {JoueurId}", joueur.Id);
            return Results.Ok(await Emettre(joueur, jetons, refresh, p.Admins.Contains(joueur.Id)));
        });

        // -------------------------------------------------------------- refresh
        g.MapPost("/refresh", async (DemandeRefresh d, DepotJoueurs depot, ServiceJetons jetons,
                                      MagasinRefresh refresh, ILogger<DemandeRefresh> log) =>
        {
            var r = await refresh.Consommer(d.RefreshToken ?? "");
            if (r.Statut == MagasinRefresh.Statut.Rejeu)
                log.LogWarning("Refresh token réutilisé : famille révoquée (vol probable)");
            if (r.Statut != MagasinRefresh.Statut.Ok)
                return Erreur(401, "refresh_invalide", "Session expirée, reconnectez-vous.");

            var joueur = await depot.ParId(r.JoueurId);
            if (joueur is null) return Erreur(401, "refresh_invalide", "Session expirée, reconnectez-vous.");

            var (acces, duree) = jetons.CreerAcces(joueur.Id, joueur.Pseudo);
            return Results.Ok(new ReponseJetons(acces, "Bearer", duree, r.NouveauJeton,
                new JoueurPublic(joueur.Id, joueur.Pseudo, joueur.Mmr)));
        });

        // ---------------------------------------------------------- déconnexion
        g.MapPost("/deconnexion", async (DemandeRefresh d, MagasinRefresh refresh) =>
        {
            await refresh.Revoquer(d.RefreshToken ?? "");
            return Results.NoContent();   // toujours 204 : rien à apprendre pour un attaquant
        });

        g.MapPost("/deconnexion-partout", async (ClaimsPrincipal user, MagasinRefresh refresh) =>
        {
            await refresh.RevoquerTout(JoueurId(user));
            return Results.NoContent();
        }).RequireAuthorization();
    }

    private static async Task<ReponseJetons> Emettre(Joueur j, ServiceJetons jetons, MagasinRefresh refresh, bool admin)
    {
        var (acces, duree) = jetons.CreerAcces(j.Id, j.Pseudo, admin);
        return new ReponseJetons(acces, "Bearer", duree, await refresh.Emettre(j.Id), new JoueurPublic(j.Id, j.Pseudo, j.Mmr));
    }

    internal static IResult? VerifierIdentite(string pseudo, string email)
    {
        if (!PseudoValide().IsMatch(pseudo))
            return Erreur(400, "pseudo_invalide", "Pseudo : 3 à 32 caractères parmi lettres, chiffres, _ et -.");
        if (email.Length > 255 || !MailAddress.TryCreate(email, out var adr) || adr.Address != email)
            return Erreur(400, "email_invalide", "Adresse email invalide.");
        return null;
    }

    /// <summary>409 si le pseudo ou l'email appartient à un autre compte que <paramref name="saufId"/>.</summary>
    internal static async Task<IResult?> VerifierLibre(DepotJoueurs depot, string pseudo, string email, long saufId = 0) =>
        await depot.Existe(pseudo, email, saufId) switch
        {
            DepotJoueurs.Conflit.Pseudo => Erreur(409, "pseudo_pris", "Ce pseudo est déjà utilisé."),
            DepotJoueurs.Conflit.Email => Erreur(409, "email_pris", "Cet email est déjà utilisé."),
            _ => null,
        };

    public static long JoueurId(ClaimsPrincipal user) => long.Parse(user.FindFirstValue("sub")!);

    public static IResult Erreur(int statut, string code, string message) =>
        Results.Json(new { erreur = code, message }, statusCode: statut);
}
