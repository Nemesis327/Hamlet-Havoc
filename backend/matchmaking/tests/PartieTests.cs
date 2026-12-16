using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SaeMatchmaking;
using Xunit;

namespace Matchmaking.Tests;

/// <summary>Parties jouées de bout en bout par deux clients WebSocket scriptés, avec des chronos raccourcis.</summary>
public sealed class PartieTests : IDisposable
{
    internal const string Secret = "secret-de-test-assez-long-pour-hs256-0123456789";
    private readonly FauxSimulateur simulateur = new();
    private readonly FauxResultats resultats = new();
    private readonly WebApplicationFactory<Program> usine;

    public PartieTests()
    {
        usine = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("Jwt:Secret", Secret);
            b.UseSetting("Simulateur:Url", "http://simulateur.invalid/");
            b.UseSetting("Durees:Construction", "1");
            b.UseSetting("Durees:Armee", "1");
            b.UseSetting("Durees:Attaque", "1");
            b.UseSetting("Durees:Poses", "0.8");
            b.UseSetting("Durees:Marge", "0.2");
            b.UseSetting("Durees:Reconnexion", "1");
            b.UseSetting("Durees:Auth", "2");
            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<ISimulateur>(simulateur);
                s.AddSingleton<IResultats>(resultats);
            });
        });
    }

    public void Dispose() => usine.Dispose();

    // ------------------------------------------------------------------ outils

    internal static string Jeton(long id, string pseudo, string secret = Secret) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "sae-but3-api",
            Audience = "sae-but3",
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = id.ToString(), ["pseudo"] = pseudo },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                SecurityAlgorithms.HmacSha256),
        });

    internal sealed class Client(WebSocket socket)
    {
        public async Task Envoyer(object message) =>
            await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, true, CancellationToken.None);

        /// <summary>Message suivant (null si la connexion se ferme).</summary>
        public async Task<JsonElement?> Suivant(TimeSpan? delai = null)
        {
            using var cts = new CancellationTokenSource(delai ?? TimeSpan.FromSeconds(10));
            var doc = await Session.Recevoir(socket, cts.Token);
            return doc?.RootElement.Clone();
        }

        /// <summary>Saute les messages jusqu'à celui du type demandé.</summary>
        public async Task<JsonElement> Attendre(string type)
        {
            while (true)
            {
                var m = await Suivant() ?? throw new Xunit.Sdk.XunitException($"Connexion fermée en attendant « {type} »");
                if (m.GetProperty("type").GetString() == type) return m;
            }
        }

        /// <summary>Le joueur quitte (fermeture envoyée sans attendre de réponse, comme un client coupé).</summary>
        public Task Fermer() => socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
    }

    private async Task<Client> Connecter(long id, string pseudo, string? jeton = null, string version = "test")
    {
        var socket = await usine.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/ws/jeu"), CancellationToken.None);
        var client = new Client(socket);
        await client.Envoyer(new { type = "auth", jeton = jeton ?? Jeton(id, pseudo), version });
        return client;
    }

    private async Task<(Client, Client)> DeuxJoueursEnPartie(string? mode = null)
    {
        object chercher = mode is null ? new { type = "chercher" } : new { type = "chercher", mode };
        var a = await Connecter(1, "alice");
        await a.Attendre("auth_ok");
        await a.Envoyer(chercher);
        await a.Attendre("en_file");
        var b = await Connecter(2, "bob");
        await b.Attendre("auth_ok");
        await b.Envoyer(chercher);
        Assert.Equal("bob", (await a.Attendre("partie_trouvee")).GetProperty("adversaire").GetProperty("pseudo").GetString());
        Assert.Equal(2, (await b.Attendre("partie_trouvee")).GetProperty("numero").GetInt32());
        return (a, b);
    }

    private static readonly object VillageVide = new { type = "village", village = new { buildings = Array.Empty<object>() } };

    /// <summary>Joue une manche : chaque client pose <paramref name="poses"/> troupes puis termine son attaque.</summary>
    private static async Task<JsonElement> JouerManche(Client a, Client b, int posesA, int posesB)
    {
        foreach (var c in new[] { a, b })
        {
            Assert.Equal("construction", (await c.Attendre("phase")).GetProperty("phase").GetString());
            await c.Envoyer(VillageVide);
        }
        foreach (var c in new[] { a, b })
        {
            Assert.Equal("armee", (await c.Attendre("phase")).GetProperty("phase").GetString());
            await c.Envoyer(new { type = "armee", unites = new[] { "Archer", "Archer", "Paladin" } });
        }
        foreach (var (c, n) in new[] { (a, posesA), (b, posesB) })
        {
            var attaque = await c.Attendre("phase");
            Assert.Equal("attaque", attaque.GetProperty("phase").GetString());
            Assert.Equal(3, attaque.GetProperty("armee").GetArrayLength());
            Assert.True(attaque.TryGetProperty("villageAdverse", out _));
            for (int i = 0; i < n; i++) await c.Envoyer(new { type = "pose", unite = i == 2 ? "Paladin" : "Archer", x = 1.5f, y = i });
            await c.Envoyer(new { type = "fin_attaque" });
        }
        var fin = await a.Attendre("manche_finie");
        await b.Attendre("manche_finie");
        return fin;
    }

    // ------------------------------------------------------------------ tests

    [Fact]
    public async Task UnJetonInvalideEstRefuse()
    {
        var c = await Connecter(1, "alice", jeton: Jeton(1, "alice", secret: "un-autre-secret-tout-aussi-long-0123456789"));
        var erreur = await c.Attendre("erreur");
        Assert.Equal("jeton_invalide", erreur.GetProperty("code").GetString());
        Assert.Null(await c.Suivant());
    }

    [Fact]
    public async Task UneAutreVersionDuJeuEstRefusee()
    {
        var c = await Connecter(1, "alice", version: "0.9.0");
        Assert.Equal("version", (await c.Attendre("erreur")).GetProperty("code").GetString());
    }

    [Fact]
    public async Task SansAuthentificationLaConnexionEstFermee()
    {
        var socket = await usine.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/ws/jeu"), CancellationToken.None);
        var c = new Client(socket);
        await c.Envoyer(new { type = "chercher" });
        Assert.Equal("auth_requise", (await c.Attendre("erreur")).GetProperty("code").GetString());
    }

    [Fact]
    public async Task UnBo5SeJoueJusquaTroisManchesGagnees()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        for (int manche = 1; manche <= 3; manche++)
        {
            var fin = await JouerManche(a, b, posesA: 2, posesB: 1);
            Assert.Equal(1, fin.GetProperty("vainqueur").GetInt32());
            Assert.Equal(manche, fin.GetProperty("victoires")[0].GetInt32());
        }
        var finale = await a.Attendre("partie_finie");
        Assert.Equal(1, finale.GetProperty("vainqueur").GetInt32());
        Assert.Equal("victoire", finale.GetProperty("raison").GetString());
        Assert.Equal(1, (await b.Attendre("partie_finie")).GetProperty("vainqueur").GetInt32());

        // Le simulateur reçoit les poses avec l'instant mesuré par le serveur (jamais celui du client).
        var premiere = simulateur.Manches.First();
        Assert.Equal(2, premiere.Joueurs[0].Poses.Length);
        Assert.All(premiere.Joueurs[0].Poses, q => Assert.InRange(q.T, 0f, 0.8f));
    }

    [Fact]
    public async Task UneMancheNulleEstRejouee()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        var fin = await JouerManche(a, b, posesA: 1, posesB: 1);
        Assert.Equal(0, fin.GetProperty("vainqueur").GetInt32());
        var suivante = await a.Attendre("phase");
        Assert.True(suivante.GetProperty("rejouee").GetBoolean());
        Assert.Equal(2, suivante.GetProperty("manche").GetInt32());
        Assert.Equal(1000, suivante.GetProperty("argent").GetInt32()); // ni dotation ni bonus
    }

    [Fact]
    public async Task ApresFinAttaqueLesPosesSontRefusees()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        foreach (var c in new[] { a, b }) { await c.Attendre("phase"); await c.Envoyer(VillageVide); }
        foreach (var c in new[] { a, b }) { await c.Attendre("phase"); await c.Envoyer(new { type = "armee", unites = new[] { "Archer" } }); }
        Assert.Equal("attaque", (await a.Attendre("phase")).GetProperty("phase").GetString());
        // L'armée est vérifiée avec le village validé (ses arènes).
        Assert.All(simulateur.Armees, d => Assert.True(d.Village.TryGetProperty("buildings", out _)));
        await a.Envoyer(new { type = "fin_attaque" });
        await a.Envoyer(new { type = "pose", unite = "Archer", x = 1.5f, y = 0f });
        // Limite de temps : sans le refus, aucune erreur n'arrive et la partie continue sans fin.
        var erreur = await a.Attendre("erreur").WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("hors_phase", erreur.GetProperty("code").GetString());
    }

    [Fact]
    public async Task OnNePosePasPlusDeTroupesQueLArmee()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        await JouerManche(a, b, posesA: 4, posesB: 0); // armée : 2 Archers et 1 Paladin ; le 3e Archer est refusé
        Assert.Equal(3, simulateur.Manches.First().Joueurs[0].Poses.Length);

        await a.Envoyer(new { type = "pose", unite = "Archer", x = 0, y = 0 });
        Assert.Equal("hors_phase", (await a.Attendre("erreur")).GetProperty("code").GetString());
    }

    [Fact]
    public async Task UnVillageRefuseGardeLePrecedent()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        await a.Attendre("phase");
        await b.Attendre("phase");
        await a.Envoyer(new { type = "village", village = new { invalide = true } });
        await b.Envoyer(VillageVide);
        Assert.Equal("construction", (await a.Attendre("refus")).GetProperty("phase").GetString());
        var armee = await a.Attendre("phase");
        Assert.Equal("armee", armee.GetProperty("phase").GetString());
        Assert.Equal(1000, armee.GetProperty("argent").GetInt32());

        var demandes = simulateur.Villages.ToArray();
        var reprise = demandes.Last(d => d.Argent == 1000 && !d.Nouveau.TryGetProperty("invalide", out _) && d.Ancien.GetRawText() == d.Nouveau.GetRawText());
        Assert.NotNull(reprise);
    }

    [Fact]
    public async Task SansRetourAPresLeDelaiLeJoueurPerd()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        await b.Fermer();
        await a.Attendre("adversaire_deconnecte");
        var fin = await a.Attendre("partie_finie");
        Assert.Equal(1, fin.GetProperty("vainqueur").GetInt32());
        Assert.Equal("deconnexion", fin.GetProperty("raison").GetString());
    }

    [Fact]
    public async Task UnJoueurQuiRevientReprendLaPartie()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        await b.Fermer();
        await a.Attendre("adversaire_deconnecte");

        var retour = await Connecter(2, "bob");
        await retour.Attendre("auth_ok");
        Assert.Equal(2, (await retour.Attendre("partie_trouvee")).GetProperty("numero").GetInt32());
        Assert.Equal("phase", (await retour.Attendre("phase")).GetProperty("type").GetString());
        await a.Attendre("adversaire_reconnecte");

        // Le délai de reconnexion (1 s) est passé : la partie continue.
        await Task.Delay(1500);
        var m = await a.Suivant(TimeSpan.FromSeconds(3));
        Assert.NotEqual("partie_finie", m?.GetProperty("type").GetString());
    }

    [Fact]
    public async Task LAbandonDonneLaVictoireALAutre()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        await a.Envoyer(new { type = "abandon" });
        var fin = await b.Attendre("partie_finie");
        Assert.Equal(2, fin.GetProperty("vainqueur").GetInt32());
        Assert.Equal("abandon", fin.GetProperty("raison").GetString());
    }

    [Fact]
    public async Task SansActionLesPhasesAvancentAuChrono()
    {
        var (a, b) = await DeuxJoueursEnPartie();
        Assert.Equal("construction", (await a.Attendre("phase")).GetProperty("phase").GetString());
        Assert.Equal("armee", (await a.Attendre("phase")).GetProperty("phase").GetString());
        Assert.Equal("attaque", (await a.Attendre("phase")).GetProperty("phase").GetString());
        Assert.Equal(0, (await a.Attendre("manche_finie")).GetProperty("vainqueur").GetInt32());
        Assert.Empty(simulateur.Manches.First().Joueurs[0].Armee);
    }

    // ------------------------------------------------------------------ parties classées

    [Fact]
    public async Task LesFilesClasseeEtAmicaleNeSeMelangentPas()
    {
        var a = await Connecter(1, "alice");
        await a.Attendre("auth_ok");
        await a.Envoyer(new { type = "chercher", mode = "classee" });
        Assert.Equal("classee", (await a.Attendre("en_file")).GetProperty("mode").GetString());

        var b = await Connecter(2, "bob");
        await b.Attendre("auth_ok");
        await b.Envoyer(new { type = "chercher", mode = "amicale" });
        Assert.Equal("amicale", (await b.Attendre("en_file")).GetProperty("mode").GetString());

        var c = await Connecter(3, "carol");
        await c.Attendre("auth_ok");
        await c.Envoyer(new { type = "chercher", mode = "classee" });
        var trouvee = await a.Attendre("partie_trouvee");
        Assert.Equal("carol", trouvee.GetProperty("adversaire").GetProperty("pseudo").GetString());
        Assert.True(trouvee.GetProperty("classee").GetBoolean());
    }

    [Fact]
    public async Task UnePartieClasseeEnregistreLeResultatUneFois()
    {
        var (a, b) = await DeuxJoueursEnPartie("classee");
        for (int manche = 1; manche <= 3; manche++) await JouerManche(a, b, posesA: 2, posesB: 1);
        var finA = await a.Attendre("partie_finie");
        var finB = await b.Attendre("partie_finie");

        var appel = Assert.Single(resultats.Appels);
        Assert.Equal(new FauxResultats.Appel(1, 2, 1), appel);
        Assert.Equal(1020, finA.GetProperty("classement").GetProperty("nouveau").GetInt32());
        Assert.Equal(980, finB.GetProperty("classement").GetProperty("nouveau").GetInt32());
    }

    [Fact]
    public async Task LAbandonEnClasseeCompteCommeUneDefaite()
    {
        var (a, b) = await DeuxJoueursEnPartie("classee");
        await a.Envoyer(new { type = "abandon" });
        var fin = await b.Attendre("partie_finie");
        Assert.Equal(2, fin.GetProperty("vainqueur").GetInt32());
        Assert.Equal(new FauxResultats.Appel(1, 2, 2), Assert.Single(resultats.Appels));
    }

    [Fact]
    public async Task UnePartieAmicaleNeChangePasLeMmr()
    {
        var (a, b) = await DeuxJoueursEnPartie();   // sans mode : amicale (jeu antérieur à 1.4.0)
        await a.Envoyer(new { type = "abandon" });
        var fin = await b.Attendre("partie_finie");
        Assert.Equal(JsonValueKind.Null, fin.GetProperty("classement").ValueKind);
        Assert.Empty(resultats.Appels);
    }

    [Fact]
    public async Task SiLApiNeRepondPasLaPartieSeTermineQuandMeme()
    {
        resultats.EnPanne = true;
        var (a, b) = await DeuxJoueursEnPartie("classee");
        await a.Envoyer(new { type = "abandon" });
        var fin = await b.Attendre("partie_finie");
        Assert.Equal(2, fin.GetProperty("vainqueur").GetInt32());
        Assert.Equal(JsonValueKind.Null, fin.GetProperty("classement").ValueKind);
    }
}
