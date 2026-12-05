using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SaeMatchmaking;
using Xunit;
using Client = Matchmaking.Tests.PartieTests.Client;

namespace Matchmaking.Tests;

/// <summary>Test lancé seulement si <c>SIMULATEUR_URL</c> donne un jeu lancé avec <c>-simulateur</c>.</summary>
public sealed class SimulateurReelFact : FactAttribute
{
    public SimulateurReelFact()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SIMULATEUR_URL")))
            Skip = "SIMULATEUR_URL absent : lancer le jeu avec -batchmode -nographics -simulateur, puis SIMULATEUR_URL=http://hôte:port/";
    }
}

/// <summary>
/// Le vrai service avec le vrai simulateur Unity (pas de faux) : vrais prefabs, vrai JSON de JsonUtility,
/// vrais combats. Vérifie que les deux côtés du contrat se comprennent sur une partie entière.
/// </summary>
public sealed class SimulateurReelTests : IDisposable
{
    private readonly string url = Environment.GetEnvironmentVariable("SIMULATEUR_URL") ?? "http://simulateur.invalid/";
    private readonly WebApplicationFactory<Program> usine;

    public SimulateurReelTests()
    {
        usine = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("Jwt:Secret", PartieTests.Secret);
            b.UseSetting("Simulateur:Url", url);
            b.UseSetting("Durees:Construction", "3");
            b.UseSetting("Durees:Armee", "3");
            b.UseSetting("Durees:Attaque", "90");  // durée de jeu simulée ; les clients finissent leur attaque tout de suite
            b.UseSetting("Durees:Poses", "2");
            b.UseSetting("Durees:Marge", "0.5");
        });
    }

    public void Dispose() => usine.Dispose();

    private async Task<Client> Connecter(long id, string pseudo, string version)
    {
        var socket = await usine.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/ws/jeu"), CancellationToken.None);
        var client = new Client(socket);
        await client.Envoyer(new { type = "auth", jeton = PartieTests.Jeton(id, pseudo), version });
        await client.Attendre("auth_ok");
        await client.Envoyer(new { type = "chercher" });
        return client;
    }

    private static object Village(params (string nom, int x, int y)[] batiments) => new
    {
        type = "village",
        village = new { buildings = batiments.Select(b => new { prefabName = b.nom, cell = new { b.x, b.y }, hasCell = true }) }
    };

    /// <summary>Une manche : A a un village défendu et une armée, B n'a que sa Maison et pas d'armée (ou aucun des deux n'attaque).</summary>
    private static async Task<JsonElement> Manche(Client a, Client b, bool aAttaque)
    {
        await a.Attendre("phase");
        await a.Envoyer(Village(("Canon", 4, 4), ("Banque", 12, 4)));
        await b.Attendre("phase");
        await b.Envoyer(Village());

        var armeeA = aAttaque ? new[] { "Paladin Variant", "Archer Variant" } : Array.Empty<string>();
        Assert.Equal("armee", (await a.Attendre("phase")).GetProperty("phase").GetString());
        await a.Envoyer(new { type = "armee", unites = armeeA });
        Assert.Equal("armee", (await b.Attendre("phase")).GetProperty("phase").GetString());
        await b.Envoyer(new { type = "armee", unites = Array.Empty<string>() });

        var attaqueA = await a.Attendre("phase");
        Assert.Equal(armeeA.Length, attaqueA.GetProperty("armee").GetArrayLength());
        Assert.True(attaqueA.GetProperty("villageAdverse").GetProperty("buildings").GetArrayLength() >= 1, "La Maison de B.");
        if (aAttaque) await a.Envoyer(new { type = "pose", unite = "Paladin Variant", x = 1.5f, y = 1.5f });
        await a.Envoyer(new { type = "fin_attaque" });
        await b.Attendre("phase");
        await b.Envoyer(new { type = "fin_attaque" });

        var fin = await a.Attendre("manche_finie");
        await b.Attendre("manche_finie");
        return fin;
    }

    [SimulateurReelFact]
    public async Task UnePartieEntiereAvecLeVraiSimulateur()
    {
        var info = await new HttpClient().GetFromJsonAsync<InfoSimulateur>(new Uri(new Uri(url), "version"), Json.Options);
        var a = await Connecter(1, "alice", info!.Version);
        await a.Attendre("en_file");
        var b = await Connecter(2, "bob", info.Version);
        await a.Attendre("partie_trouvee");
        await b.Attendre("partie_trouvee");

        // Personne n'attaque : égalité parfaite, la manche est rejouée.
        var nulle = await Manche(a, b, aAttaque: false);
        Assert.Equal(0, nulle.GetProperty("vainqueur").GetInt32());
        Assert.Equal(-1f, nulle.GetProperty("attaques")[0].GetProperty("instant").GetSingle());

        for (int victoires = 1; victoires <= 3; victoires++)
        {
            var fin = await Manche(a, b, aAttaque: true);
            var attaqueA = fin.GetProperty("attaques")[0];
            Assert.Equal(1, fin.GetProperty("vainqueur").GetInt32());
            Assert.True(attaqueA.GetProperty("maison").GetBoolean(), "Les troupes de A détruisent la Maison de B.");
            Assert.Equal(3, attaqueA.GetProperty("badges").GetInt32());
            Assert.Equal(victoires, fin.GetProperty("victoires")[0].GetInt32());
        }

        var partie = await a.Attendre("partie_finie");
        Assert.Equal(1, partie.GetProperty("vainqueur").GetInt32());
        Assert.Equal("victoire", partie.GetProperty("raison").GetString());
    }
}
