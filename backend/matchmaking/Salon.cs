using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SaeMatchmaking;

/// <summary>
/// Accueil des joueurs : authentification, file d'attente, création des parties, reconnexion.
/// Une seule session par compte : une nouvelle connexion remplace l'ancienne (c'est ainsi qu'on revient).
/// Deux files : partie classée (change le MMR) ou amicale ; elles ne se mélangent jamais.
/// shortcut: appariement dans l'ordre d'arrivée, sans tenir compte du MMR ; écarts de niveau si les joueurs deviennent nombreux.
/// shortcut: file et parties en mémoire, une seule instance du service ; passer à Redis pour en lancer plusieurs.
/// </summary>
public sealed class Salon(Parametres p, ISimulateur simulateur, IResultats resultats, ILoggerFactory journaux)
{
    private readonly ILogger log = journaux.CreateLogger<Salon>();
    private readonly JsonWebTokenHandler jetons = new();
    private readonly TokenValidationParameters validation = new()
    {
        ValidIssuer = p.JwtIssuer,
        ValidAudience = p.JwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(p.JwtSecret),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
    };

    private readonly Lock verrou = new();
    private readonly Dictionary<long, Session> sessions = [];
    private readonly List<Session> fileAmicale = [];
    private readonly List<Session> fileClassee = [];
    private readonly Dictionary<long, Partie> parties = [];

    /// <summary>Nombre de parties en cours (supervision et tests).</summary>
    public int PartiesEnCours { get { lock (verrou) return parties.Values.Distinct().Count(); } }

    public async Task Accueillir(WebSocket socket, CancellationToken ct)
    {
        var session = await Authentifier(socket, ct);
        if (session is null) return;

        Session? ancienne;
        Partie? partie;
        lock (verrou)
        {
            sessions.TryGetValue(session.JoueurId, out ancienne);
            sessions[session.JoueurId] = session;
            if (ancienne is not null) QuitterFiles(ancienne);
            parties.TryGetValue(session.JoueurId, out partie);
        }
        if (ancienne is not null)
            await ancienne.Fermer(WebSocketCloseStatus.PolicyViolation, "remplacee");

        await session.Envoyer(new { type = "auth_ok", joueur = new { id = session.JoueurId, pseudo = session.Pseudo } });
        partie?.Poster(new Partie.Arrivee(session));

        try
        {
            while (!ct.IsCancellationRequested)
            {
                using var doc = await Session.Recevoir(socket, ct);
                if (doc is null) break;
                var type = doc.RootElement.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String
                    ? t.GetString()! : "";
                switch (type)
                {
                    case "chercher":
                        // Sans mode (jeu antérieur à 1.4.0) : partie amicale
                        await Chercher(session, Texte(doc.RootElement, "mode") == "classee");
                        break;
                    case "annuler":
                        lock (verrou) QuitterFiles(session);
                        await session.Envoyer(new { type = "file_quittee" });
                        break;
                    default:
                        Partie? courante;
                        lock (verrou) parties.TryGetValue(session.JoueurId, out courante);
                        if (courante is not null) courante.Poster(new Partie.Message(session, type, doc.RootElement.Clone()));
                        else await session.Erreur("hors_partie", "Aucune partie en cours.");
                        break;
                }
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
        finally
        {
            Partie? courante = null;
            lock (verrou)
            {
                QuitterFiles(session);
                if (sessions.TryGetValue(session.JoueurId, out var s) && s == session)
                {
                    sessions.Remove(session.JoueurId);
                    parties.TryGetValue(session.JoueurId, out courante);
                }
            }
            courante?.Poster(new Partie.Depart(session));
        }
    }

    /// <summary>Premier message : jeton d'accès de l'API et version du jeu. Null (connexion fermée) si refusé.</summary>
    private async Task<Session?> Authentifier(WebSocket socket, CancellationToken ct)
    {
        var provisoire = new Session(socket, 0, "");
        using var delai = CancellationTokenSource.CreateLinkedTokenSource(ct);
        delai.CancelAfter(p.DelaiAuth);

        JsonDocument? doc;
        try { doc = await Session.Recevoir(socket, delai.Token); }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException) { doc = null; }

        using (doc)
        {
            var racine = doc?.RootElement;
            if (racine is not { ValueKind: JsonValueKind.Object } r || Texte(r, "type") != "auth")
                return await Refuser(provisoire, "auth_requise", "Le premier message doit être l'authentification.");

            var resultat = await jetons.ValidateTokenAsync(Texte(r, "jeton") ?? "", validation);
            if (!resultat.IsValid
                || !resultat.Claims.TryGetValue("sub", out var sub) || !long.TryParse(sub?.ToString(), out var id)
                || !resultat.Claims.TryGetValue("pseudo", out var claimPseudo) || claimPseudo is not string pseudo)
                return await Refuser(provisoire, "jeton_invalide", "Session expirée, reconnectez-vous.");

            InfoSimulateur info;
            try { info = await simulateur.Info(ct); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                log.LogError(e, "Simulateur injoignable");
                return await Refuser(provisoire, "serveur_indisponible", "Le serveur de jeu est indisponible, réessayez plus tard.");
            }
            if (Texte(r, "version") != info.Version)
                return await Refuser(provisoire, "version", $"Version du jeu différente du serveur ({info.Version}) : mettez le jeu à jour.");

            return new Session(socket, id, pseudo);
        }
    }

    private static async Task<Session?> Refuser(Session s, string code, string message)
    {
        await s.Erreur(code, message);
        await s.Fermer(WebSocketCloseStatus.PolicyViolation, code);
        return null;
    }

    private static string? Texte(JsonElement e, string nom) =>
        e.TryGetProperty(nom, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>À appeler sous le verrou.</summary>
    private void QuitterFiles(Session s)
    {
        fileAmicale.Remove(s);
        fileClassee.Remove(s);
    }

    private async Task Chercher(Session session, bool classee)
    {
        // Argent de départ lu avant l'appariement : apparier et inscrire la partie se font ensuite d'un seul bloc
        // sous le verrou, sans attente entre les deux (sinon l'adversaire, sorti de la file mais pas encore en
        // partie, pourrait se remettre en file et être apparié deux fois).
        InfoSimulateur info;
        try { info = await simulateur.Info(CancellationToken.None); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            log.LogError(e, "Simulateur injoignable à la recherche d'une partie");
            await session.Erreur("serveur_indisponible", "Le serveur de jeu est indisponible.");
            return;
        }

        Session? adversaire = null;
        Partie? partie = null;
        bool dejaEnPartie;
        lock (verrou)
        {
            dejaEnPartie = parties.ContainsKey(session.JoueurId);
            var file = classee ? fileClassee : fileAmicale;
            if (!dejaEnPartie && !file.Contains(session))
            {
                QuitterFiles(session);   // déjà dans l'autre file : il change de mode
                adversaire = file.FirstOrDefault();
                if (adversaire is null) file.Add(session);
                else
                {
                    file.Remove(adversaire);
                    partie = new Partie(adversaire, session, info.ArgentDepart, classee, p, simulateur, resultats, Terminer,
                        journaux.CreateLogger<Partie>());
                    parties[adversaire.JoueurId] = partie;
                    parties[session.JoueurId] = partie;
                }
            }
        }

        if (dejaEnPartie) { await session.Erreur("deja_en_partie", "Vous êtes déjà dans une partie."); return; }
        if (partie is null) { await session.Envoyer(new { type = "en_file", mode = classee ? "classee" : "amicale" }); return; }

        log.LogInformation("Partie {Mode} créée : {J1} contre {J2}", classee ? "classée" : "amicale", adversaire!.JoueurId, session.JoueurId);
        partie.Demarrer();
    }

    private void Terminer(Partie partie)
    {
        lock (verrou)
            foreach (var id in partie.JoueurIds)
                if (parties.TryGetValue(id, out var x) && x == partie) parties.Remove(id);
    }
}
