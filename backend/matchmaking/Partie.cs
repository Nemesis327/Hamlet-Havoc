using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;

namespace SaeMatchmaking;

/// <summary>
/// Une partie en ligne entre deux joueurs, en BO5 (<see cref="Parametres.MancheGagnantes"/> manches gagnées).
/// Une manche : construction (simultanée), armée (simultanée), attaque (simultanée, chacun sur le village de l'autre).
/// Le serveur tient les chronos et ne fait confiance à aucun calcul du client : le simulateur valide les villages
/// et les armées, puis rejoue les deux attaques à partir des poses reçues (instants mesurés par le serveur).
/// Tous les événements passent par une file traitée dans l'ordre : aucun verrou dans la logique.
/// </summary>
public sealed class Partie
{
    public sealed record Arrivee(Session Session);
    public sealed record Depart(Session Session);
    public sealed record Message(Session Session, string Type, JsonElement Corps);
    private sealed record Echeance(int Etape);
    private sealed record AbsenceExpiree(int Numero, int Absence);

    private enum Phase { Construction, Armee, Attaque, Finie }

    /// <summary>Nombre maximal de troupes dans une armée (garde-fou contre un message énorme).</summary>
    private const int ArmeeMax = 200;

    private sealed class Joueur(Session session, int numero)
    {
        public readonly int Numero = numero;
        public readonly long Id = session.JoueurId;
        public readonly string Pseudo = session.Pseudo;
        public Session? Session = session;
        /// <summary>Augmente à chaque départ ou retour : invalide les délais de reconnexion précédents.</summary>
        public int Absence;

        public int Argent;
        public JsonElement Village = Json.VillageVide;
        public JsonElement? VillageRecu;
        public int Nourriture;
        public string[]? ArmeeRecue;
        public string[] Armee = [];
        public readonly List<Pose> Poses = [];
        public bool Pret;
        public int Victoires;

        // Ration de nourriture (règles de PlayerEconomy)
        public int RationManche = 1;
        public bool PerduDerniere;
        public int DerniereNourriture;
        public int CapaciteFermes;
        public Reduit[] Reduits = [];

        public Task Envoyer(object message) => Session?.Envoyer(message) ?? Task.CompletedTask;
    }

    private readonly Joueur[] joueurs;
    private readonly Parametres p;
    private readonly ISimulateur simulateur;
    private readonly IResultats resultats;
    private readonly bool classee;
    private readonly Stopwatch duree = new();
    private readonly Action<Partie> terminer;
    private readonly ILogger log;
    private readonly Channel<object> evenements = Channel.CreateUnbounded<object>(new() { SingleReader = true });
    private readonly Stopwatch chrono = new();

    private Phase phase;
    private int manche;
    private bool rejouee;
    private int etape;
    private TimeSpan dureePhase;
    private int graine;

    public Partie(Session s1, Session s2, int argentDepart, bool classee, Parametres p, ISimulateur simulateur,
        IResultats resultats, Action<Partie> terminer, ILogger<Partie> log)
    {
        joueurs = [new Joueur(s1, 1), new Joueur(s2, 2)];
        foreach (var j in joueurs) j.Argent = argentDepart;
        this.p = p;
        this.simulateur = simulateur;
        this.resultats = resultats;
        this.classee = classee;
        this.terminer = terminer;
        this.log = log;
    }

    public IEnumerable<long> JoueurIds => joueurs.Select(j => j.Id);

    public void Demarrer() => _ = Task.Run(Boucle);

    public void Poster(object evenement) => evenements.Writer.TryWrite(evenement);

    private Joueur Autre(Joueur j) => joueurs[2 - j.Numero];
    private Joueur? Par(Session s) => joueurs.FirstOrDefault(j => j.Id == s.JoueurId);
    private Task Tous(Func<Joueur, object> message) => Task.WhenAll(joueurs.Select(j => j.Envoyer(message(j))));

    private async Task Boucle()
    {
        try
        {
            manche = 1;
            duree.Start();
            await Tous(j => new { type = "partie_trouvee", numero = j.Numero, classee, adversaire = new { pseudo = Autre(j).Pseudo } });
            await DebutManche();
            await foreach (var e in evenements.Reader.ReadAllAsync())
            {
                await Traiter(e);
                if (phase == Phase.Finie) break;
            }
        }
        catch (Exception e)
        {
            log.LogError(e, "Partie interrompue par une erreur");
            await Finir(0, "erreur_serveur");
        }
        finally
        {
            evenements.Writer.TryComplete();
            terminer(this);
        }
    }

    // ------------------------------------------------------------------ événements

    private async Task Traiter(object e)
    {
        switch (e)
        {
            case Echeance x when x.Etape == etape:
                await FinPhase();
                break;

            case Arrivee x when Par(x.Session) is { } j:
                j.Session = x.Session;
                j.Absence++;
                await Autre(j).Envoyer(new { type = "adversaire_reconnecte" });
                await j.Envoyer(new { type = "partie_trouvee", numero = j.Numero, classee, adversaire = new { pseudo = Autre(j).Pseudo } });
                await j.Envoyer(MessagePhase(j));
                break;

            case Depart x when Par(x.Session) is { } j && j.Session == x.Session:
                j.Session = null;
                var absence = ++j.Absence;
                await Autre(j).Envoyer(new { type = "adversaire_deconnecte", secondes = p.Reconnexion.TotalSeconds });
                Plus(p.Reconnexion, new AbsenceExpiree(j.Numero, absence));
                break;

            case AbsenceExpiree x when joueurs[x.Numero - 1] is { Session: null } j && j.Absence == x.Absence:
                await Finir(Autre(j).Numero, "deconnexion");
                break;

            case Message x when Par(x.Session) is { } j && j.Session == x.Session:
                await Recevoir(j, x.Type, x.Corps);
                break;
        }
    }

    private async Task Recevoir(Joueur j, string type, JsonElement corps)
    {
        switch (type)
        {
            case "abandon":
                await Finir(Autre(j).Numero, "abandon");
                return;

            case "village" when phase == Phase.Construction && !j.Pret:
                if (!corps.TryGetProperty("village", out var village) || village.ValueKind != JsonValueKind.Object)
                {
                    await j.Session!.Erreur("requete_invalide", "Village manquant.");
                    return;
                }
                j.VillageRecu = village.Clone();
                await Pret(j);
                return;

            case "armee" when phase == Phase.Armee && !j.Pret:
                if (!corps.TryGetProperty("unites", out var unites) || unites.ValueKind != JsonValueKind.Array
                    || unites.GetArrayLength() > ArmeeMax
                    || unites.EnumerateArray().Any(u => u.ValueKind != JsonValueKind.String))
                {
                    await j.Session!.Erreur("requete_invalide", "Armée invalide.");
                    return;
                }
                j.ArmeeRecue = unites.EnumerateArray().Select(u => u.GetString()!).ToArray();
                await Pret(j);
                return;

            case "pose" when phase == Phase.Attaque && !j.Pret: // après fin_attaque, plus de pose
                await Poser(j, corps);
                return;

            case "fin_attaque" when phase == Phase.Attaque && !j.Pret:
                await Pret(j);
                return;

            case "village" or "armee" or "pose" or "fin_attaque":
                await j.Session!.Erreur("hors_phase", "Action impossible dans cette phase.");
                return;

            default:
                await j.Session!.Erreur("message_inconnu", $"Message « {type} » inconnu.");
                return;
        }
    }

    /// <summary>Le joueur a terminé la phase ; quand les deux ont terminé, on n'attend pas le chrono.</summary>
    private async Task Pret(Joueur j)
    {
        j.Pret = true;
        if (joueurs.All(x => x.Pret)) await FinPhase();
        else await Autre(j).Envoyer(new { type = "adversaire_pret" });
    }

    private async Task Poser(Joueur j, JsonElement corps)
    {
        var t = (float)chrono.Elapsed.TotalSeconds;
        // Une seconde de tolérance pour le trajet du message ; l'instant retenu ne dépasse jamais la fin des poses.
        if (t > p.Poses.TotalSeconds + 1)
        {
            await j.Session!.Erreur("pose_tardive", "Le temps pour poser les troupes est écoulé.");
            return;
        }
        if (!corps.TryGetProperty("unite", out var u) || u.ValueKind != JsonValueKind.String
            || !corps.TryGetProperty("x", out var x) || !x.TryGetSingle(out var px) || !float.IsFinite(px)
            || !corps.TryGetProperty("y", out var y) || !y.TryGetSingle(out var py) || !float.IsFinite(py))
        {
            await j.Session!.Erreur("requete_invalide", "Pose invalide.");
            return;
        }
        var unite = u.GetString()!;
        if (j.Armee.Count(a => a == unite) <= j.Poses.Count(q => q.Unite == unite))
        {
            await j.Session!.Erreur("pose_refusee", "Plus de troupe de ce type à poser.");
            return;
        }
        j.Poses.Add(new Pose(unite, px, py, Math.Min(t, (float)p.Poses.TotalSeconds)));
    }

    // ------------------------------------------------------------------ phases

    private void Plus(TimeSpan delai, object evenement) =>
        _ = Task.Delay(delai).ContinueWith(_ => Poster(evenement), TaskScheduler.Default);

    private void Commencer(Phase nouvelle, TimeSpan duree)
    {
        phase = nouvelle;
        dureePhase = duree;
        etape++;
        foreach (var j in joueurs) j.Pret = false;
        chrono.Restart();
        // Le serveur attend une marge de plus que le client, pour recevoir ce qu'il envoie à la dernière seconde.
        Plus(duree + p.Marge, new Echeance(etape));
    }

    private async Task DebutManche()
    {
        foreach (var j in joueurs) j.VillageRecu = null;
        Commencer(Phase.Construction, p.Construction);
        await Tous(MessagePhase);
    }

    private async Task FinPhase()
    {
        switch (phase)
        {
            case Phase.Construction:
                foreach (var j in joueurs) await ValiderVillage(j);
                foreach (var j in joueurs) j.ArmeeRecue = null;
                Commencer(Phase.Armee, p.Armee);
                await Tous(MessagePhase);
                break;

            case Phase.Armee:
                foreach (var j in joueurs) await ValiderArmee(j);
                graine = Random.Shared.Next();
                foreach (var j in joueurs) j.Poses.Clear();
                Commencer(Phase.Attaque, p.Attaque);
                await Tous(MessagePhase);
                break;

            case Phase.Attaque:
                await ResoudreManche();
                break;
        }
    }

    private async Task ValiderVillage(Joueur j)
    {
        var ration = new EtatRation(j.RationManche, j.PerduDerniere, rejouee, j.DerniereNourriture, j.CapaciteFermes, j.Reduits);
        var r = await simulateur.Village(new DemandeVillage(j.Argent, j.Village, j.VillageRecu ?? j.Village, ration), CancellationToken.None);
        if (!r.Ok)
        {
            await j.Envoyer(new { type = "refus", phase = "construction", raison = r.Raison });
            r = await simulateur.Village(new DemandeVillage(j.Argent, j.Village, j.Village, ration), CancellationToken.None);
            if (!r.Ok) throw new InvalidOperationException($"Le village précédent du joueur {j.Id} est refusé : {r.Raison}");
        }
        if (r.Cout > j.Argent) throw new InvalidOperationException($"Coût {r.Cout} supérieur à l'argent {j.Argent}");

        j.Argent -= r.Cout;
        j.Village = r.Village.Clone();
        j.Nourriture = r.Nourriture;
        j.DerniereNourriture = r.Nourriture;
        j.CapaciteFermes = r.CapaciteFermes;
        j.Reduits = r.Reduits;
    }

    private async Task ValiderArmee(Joueur j)
    {
        var unites = j.ArmeeRecue ?? [];
        var r = await simulateur.Armee(new DemandeArmee(j.Nourriture, unites, j.Village), CancellationToken.None);
        if (r.Ok) { j.Armee = unites; return; }
        j.Armee = [];
        await j.Envoyer(new { type = "refus", phase = "armee", raison = r.Raison });
    }

    private async Task ResoudreManche()
    {
        var r = await simulateur.Manche(new DemandeManche(graine, (float)p.Attaque.TotalSeconds, (float)p.Poses.TotalSeconds,
            joueurs.Select(j => new JoueurManche(j.Village, j.Armee, j.Poses.ToArray(), j.Reduits)).ToArray()),
            CancellationToken.None);

        if (r.Vainqueur is 1 or 2) joueurs[r.Vainqueur - 1].Victoires++;
        for (int i = 0; i < 2; i++)
        {
            joueurs[i].Argent += Math.Max(0, r.Economie[i].ArgentGagne);
            joueurs[i].Reduits = r.Economie[i].Reduits;
            joueurs[i].PerduDerniere = r.Vainqueur != 0 && r.Vainqueur != joueurs[i].Numero;
        }

        await Tous(j => new
        {
            type = "manche_finie", manche, rejouee, vainqueur = r.Vainqueur, attaques = r.Attaques,
            victoires = joueurs.Select(x => x.Victoires),
        });
        log.LogInformation("Manche {Manche} : vainqueur {Vainqueur}", manche, r.Vainqueur);

        var gagnant = joueurs.FirstOrDefault(j => j.Victoires >= p.MancheGagnantes);
        if (gagnant is not null)
        {
            await Finir(gagnant.Numero, "victoire");
            return;
        }

        // Manche nulle : rejouée, même ration de nourriture (PlayerEconomy).
        rejouee = r.Vainqueur == 0;
        if (!rejouee) foreach (var j in joueurs) j.RationManche++;
        manche++;
        await DebutManche();
    }

    private async Task Finir(int vainqueur, string raison)
    {
        if (phase == Phase.Finie) return;
        phase = Phase.Finie;
        etape++;
        // Partie classée avec un vainqueur (abandon et déconnexion compris) : MMR mis à jour par l'API.
        // Sans vainqueur (erreur ou arrêt du serveur), rien ne change.
        EvolutionMmr[]? mmr = null;
        if (classee && vainqueur is 1 or 2)
            mmr = await resultats.PartieClassee(joueurs[0].Id, joueurs[1].Id, joueurs[vainqueur - 1].Id,
                (int)duree.Elapsed.TotalSeconds, CancellationToken.None);
        await Tous(j => new
        {
            type = "partie_finie", vainqueur, raison, victoires = joueurs.Select(x => x.Victoires),
            classement = mmr?.FirstOrDefault(e => e.Id == j.Id),
        });
        log.LogInformation("Partie finie : vainqueur {Vainqueur} ({Raison})", vainqueur, raison);
    }

    /// <summary>État de la phase en cours pour ce joueur (début de phase, ou retour après une déconnexion).</summary>
    private object MessagePhase(Joueur j)
    {
        var secondes = Math.Max(0, (dureePhase - chrono.Elapsed).TotalSeconds);
        var victoires = joueurs.Select(x => x.Victoires);
        return phase switch
        {
            Phase.Construction => new
            {
                type = "phase", phase = "construction", manche, rejouee, secondes, victoires,
                argent = j.Argent, village = j.Village,
            },
            Phase.Armee => new
            {
                type = "phase", phase = "armee", manche, rejouee, secondes, victoires,
                argent = j.Argent, nourriture = j.Nourriture, village = j.Village,
            },
            Phase.Attaque => new
            {
                type = "phase", phase = "attaque", manche, rejouee, secondes, victoires,
                secondesPoses = Math.Max(0, (p.Poses - chrono.Elapsed).TotalSeconds),
                graine, armee = j.Armee, poses = j.Poses, villageAdverse = Autre(j).Village,
            },
            _ => new { type = "partie_finie", vainqueur = 0, raison = "terminee", victoires },
        };
    }
}
