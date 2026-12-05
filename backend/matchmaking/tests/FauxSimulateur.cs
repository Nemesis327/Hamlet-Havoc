using System.Collections.Concurrent;
using System.Text.Json;
using SaeMatchmaking;

namespace Matchmaking.Tests;

/// <summary>
/// Simulateur de test (jamais utilisé en production) :
/// - un village marqué "invalide" est refusé, sinon il coûte 100 par bâtiment et donne 400 de nourriture ;
/// - une armée coûte 50 par troupe ;
/// - une attaque vaut autant de badges que de troupes posées (au plus 3) ; le plus de badges gagne la manche.
/// </summary>
public sealed class FauxSimulateur : ISimulateur
{
    public string Version { get; set; } = "test";
    public ConcurrentQueue<DemandeVillage> Villages { get; } = new();
    public ConcurrentQueue<DemandeManche> Manches { get; } = new();
    public ConcurrentQueue<DemandeArmee> Armees { get; } = new();

    public Task<InfoSimulateur> Info(CancellationToken ct) => Task.FromResult(new InfoSimulateur(Version, 1000));

    public Task<ResultatVillage> Village(DemandeVillage d, CancellationToken ct)
    {
        Villages.Enqueue(d);
        if (d.Nouveau.TryGetProperty("invalide", out _))
            return Task.FromResult(new ResultatVillage(false, "Village invalide.", 0, default, 0, 0, []));
        var cout = d.Nouveau.TryGetProperty("buildings", out var b) && b.ValueKind == JsonValueKind.Array ? b.GetArrayLength() * 100 : 0;
        return Task.FromResult(cout > d.Argent
            ? new ResultatVillage(false, "Pas assez d'argent.", 0, default, 0, 0, [])
            : new ResultatVillage(true, null, cout, d.Nouveau, 400, 0, d.Ration.Reduits));
    }

    public Task<ResultatArmee> Armee(DemandeArmee d, CancellationToken ct)
    {
        Armees.Enqueue(d);
        return Task.FromResult(d.Unites.Length * 50 <= d.Nourriture
            ? new ResultatArmee(true, null, d.Unites.Length * 50)
            : new ResultatArmee(false, "Pas assez de nourriture.", 0));
    }

    public Task<ResultatManche> Manche(DemandeManche d, CancellationToken ct)
    {
        Manches.Enqueue(d);
        var badges = d.Joueurs.Select(j => Math.Min(3, j.Poses.Length)).ToArray();
        var vainqueur = badges[0] == badges[1] ? 0 : badges[0] > badges[1] ? 1 : 2;
        var attaques = badges.Select(b => new ResultatAttaque(b, b * 33, b, 3, b > 0, 10f)).ToArray();
        var economie = d.Joueurs.Select(j => new EconomieJoueur(vainqueur == 0 ? 0 : 400, j.Reduits)).ToArray();
        return Task.FromResult(new ResultatManche(vainqueur, attaques, economie));
    }
}
