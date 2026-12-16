using System.Collections.Concurrent;
using SaeMatchmaking;

namespace Matchmaking.Tests;

/// <summary>API de test (jamais utilisée en production) : garde les parties classées reçues, +20 / -20 MMR.</summary>
public sealed class FauxResultats : IResultats
{
    public sealed record Appel(long Joueur1, long Joueur2, long Vainqueur);
    public ConcurrentQueue<Appel> Appels { get; } = new();
    public bool EnPanne { get; set; }

    public Task<EvolutionMmr[]?> PartieClassee(long joueur1, long joueur2, long vainqueur, int dureeSecondes, CancellationToken ct)
    {
        Appels.Enqueue(new Appel(joueur1, joueur2, vainqueur));
        if (EnPanne) return Task.FromResult<EvolutionMmr[]?>(null);
        return Task.FromResult<EvolutionMmr[]?>([.. new[] { joueur1, joueur2 }.Select(id =>
            id == vainqueur ? new EvolutionMmr(id, 1000, 1020, "Argent", "Argent") : new EvolutionMmr(id, 1000, 980, "Argent", "Argent"))]);
    }
}
