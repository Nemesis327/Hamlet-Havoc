using Microsoft.Extensions.Logging.Abstractions;
using SaeMatchmaking;
using Xunit;

namespace Matchmaking.Tests;

/// <summary>Test lancé seulement si <c>API_URL</c>, <c>API_JWT_SECRET</c> et <c>API_JOUEURS</c> sont donnés.</summary>
public sealed class ApiReelleFact : FactAttribute
{
    public ApiReelleFact()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("API_URL")))
            Skip = "API_URL absent : API d'une pile jetable (jamais VM1), avec API_JWT_SECRET et API_JOUEURS=id1,id2";
    }
}

/// <summary>
/// Le vrai client des résultats contre la vraie API : le jeton de service signé ici est accepté par la route interne
/// et la réponse se lit. Change le MMR des deux joueurs donnés : jamais contre la production.
/// </summary>
public sealed class ApiReelleTests
{
    [ApiReelleFact]
    public async Task UnePartieClasseeEstEnregistreeParLApi()
    {
        var ids = Environment.GetEnvironmentVariable("API_JOUEURS")!.Split(',').Select(long.Parse).ToArray();
        var secret = System.Text.Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("API_JWT_SECRET")!);
        var url = new Uri(Environment.GetEnvironmentVariable("API_URL")!);
        var p = new Parametres(secret, "sae-but3-api", "sae-but3", new Uri("http://simulateur.invalid/"), url,
            default, default, default, default, default, default, default, 3);
        var resultats = new ResultatsHttp(new HttpClient { BaseAddress = url }, p, NullLogger<ResultatsHttp>.Instance);

        var evolution = await resultats.PartieClassee(ids[0], ids[1], ids[1], 300, CancellationToken.None);

        Assert.NotNull(evolution);
        var vainqueur = Assert.Single(evolution!, e => e.Id == ids[1]);
        var perdant = Assert.Single(evolution!, e => e.Id == ids[0]);
        Assert.True(vainqueur.Nouveau > vainqueur.Ancien);
        Assert.Equal(vainqueur.Nouveau - vainqueur.Ancien, perdant.Ancien - perdant.Nouveau);
        Assert.False(string.IsNullOrEmpty(vainqueur.Palier));
    }
}
