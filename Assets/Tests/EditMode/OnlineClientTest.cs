using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>Messages du serveur tels qu'il les écrit, préréglages et session sur disque, clé du serveur épinglée.</summary>
public class OnlineClientTest
{
    private string folder;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), "sae-presets-" + System.Guid.NewGuid().ToString("N"));
        OnlinePresets.Folder = folder;
        OnlineClient.SessionFile = Path.Combine(folder, "session.json"); // jamais la vraie session du joueur
    }

    [TearDown]
    public void TearDown()
    {
        OnlineClient.Logout();
        OnlineClient.SessionFile = null;
        OnlinePresets.Folder = null;
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    [Test]
    public void AnAttackPhaseFromTheServerIsRead()
    {
        // Format de Partie.MessagePhase (System.Text.Json, camelCase), village tel que le simulateur le renvoie.
        const string json = "{\"type\":\"phase\",\"phase\":\"attaque\",\"manche\":3,\"rejouee\":true,\"secondes\":89.5,"
            + "\"victoires\":[2,1],\"secondesPoses\":29.5,\"graine\":123456,\"armee\":[\"Archer Variant\",\"Paladin Variant\"],"
            + "\"poses\":[{\"unite\":\"Archer Variant\",\"x\":1.5,\"y\":-2,\"t\":3.25}],"
            + "\"villageAdverse\":{\"buildings\":[{\"prefabName\":\"Canon\",\"cell\":{\"x\":4,\"y\":-6},\"hasCell\":true,\"position\":{\"x\":4.0,\"y\":-6.0}}]}}";

        ServerMessage m = JsonUtility.FromJson<ServerMessage>(json);

        Assert.AreEqual("phase", m.type);
        Assert.AreEqual("attaque", m.phase);
        Assert.AreEqual(3, m.manche);
        Assert.IsTrue(m.rejouee);
        Assert.AreEqual(29.5f, m.secondesPoses);
        Assert.AreEqual(123456, m.graine);
        Assert.AreEqual(2, m.Wins(1));
        Assert.AreEqual(1, m.Wins(2));
        CollectionAssert.AreEqual(new[] { "Archer Variant", "Paladin Variant" }, m.armee);
        Assert.AreEqual(3.25f, m.poses[0].t);
        Assert.AreEqual("Canon", m.villageAdverse.buildings[0].prefabName);
        Assert.AreEqual(new Vector2Int(4, -6), m.villageAdverse.buildings[0].cell);
    }

    [Test]
    public void OtherServerMessagesAreRead()
    {
        ServerMessage found = JsonUtility.FromJson<ServerMessage>("{\"type\":\"partie_trouvee\",\"numero\":2,\"adversaire\":{\"pseudo\":\"Bob\"}}");
        Assert.AreEqual(2, found.numero);
        Assert.AreEqual("Bob", found.adversaire.pseudo);

        ServerMessage auth = JsonUtility.FromJson<ServerMessage>("{\"type\":\"auth_ok\",\"joueur\":{\"id\":42,\"pseudo\":\"Alice\"}}");
        Assert.AreEqual(42L, auth.joueur.id);

        ServerMessage round = JsonUtility.FromJson<ServerMessage>("{\"type\":\"manche_finie\",\"manche\":1,\"rejouee\":false,\"vainqueur\":0,"
            + "\"attaques\":[{\"badges\":2,\"pourcent\":75,\"detruits\":3,\"total\":4,\"maison\":true,\"instant\":12.5}],\"victoires\":[0,0]}");
        Assert.AreEqual(0, round.vainqueur);
        Assert.AreEqual(75, round.attaques[0].pourcent);
        Assert.AreEqual(0, round.Wins(3), "Numéro inconnu : aucune victoire.");
    }

    [Test]
    public void MessagesToTheServerHaveTheExpectedShape()
    {
        Assert.AreEqual("{\"type\":\"abandon\"}", JsonUtility.ToJson(new MessageSimple("abandon")));
        Assert.AreEqual("{\"type\":\"pose\",\"unite\":\"Archer Variant\",\"x\":1.5,\"y\":-2.0}",
            JsonUtility.ToJson(new MessagePose { unite = "Archer Variant", x = 1.5f, y = -2f }));
        StringAssert.StartsWith("{\"type\":\"auth\",\"jeton\":\"abc\"", JsonUtility.ToJson(new MessageAuth { jeton = "abc", version = "1.1.0" }));
    }

    [Test]
    public void PresetsAreSavedAndLoadedBySlot()
    {
        Assert.IsFalse(OnlinePresets.HasVillage(1));
        Assert.IsNull(OnlinePresets.LoadVillage(1));
        Assert.IsNull(OnlinePresets.LoadArmy(2));

        VillageData village = new VillageData
        {
            buildings = new[] { new VillageBuildingData { prefabName = "Canon", cell = new Vector2Int(3, 4), hasCell = true } }
        };
        OnlinePresets.SaveVillage(1, village);
        OnlinePresets.SaveArmy(2, new[] { "Archer Variant", "Ninja Variant" });

        Assert.IsTrue(OnlinePresets.HasVillage(1));
        Assert.IsFalse(OnlinePresets.HasVillage(2));
        Assert.AreEqual(new Vector2Int(3, 4), OnlinePresets.LoadVillage(1).buildings[0].cell);
        CollectionAssert.AreEqual(new[] { "Archer Variant", "Ninja Variant" }, OnlinePresets.LoadArmy(2));

        File.WriteAllText(Path.Combine(folder, "armee_3.json"), "pas du json");
        Assert.IsNull(OnlinePresets.LoadArmy(3), "Un fichier abîmé est ignoré.");
    }

    /// <summary>
    /// Fausse API locale : connexion acceptée, rafraîchissements répondus dans l'ordre de <paramref name="refreshAnswers"/>
    /// (200 : nouveaux jetons). Les chemins reçus s'ajoutent à <paramref name="paths"/>.
    /// </summary>
    private static System.Net.HttpListener FakeApi(out string url, int[] refreshAnswers, System.Collections.Concurrent.ConcurrentQueue<string> paths)
    {
        int port = 49152 + new System.Random().Next(10000);
        url = "http://127.0.0.1:" + port;
        System.Net.HttpListener api = new System.Net.HttpListener();
        api.Prefixes.Add(url + "/");
        api.Start();
        int refreshes = 0;
        System.Threading.Tasks.Task.Run(async () =>
        {
            while (api.IsListening)
            {
                System.Net.HttpListenerContext c;
                try { c = await api.GetContextAsync(); } catch { return; }
                string path = c.Request.Url.AbsolutePath;
                paths.Enqueue(path);
                int status = path.EndsWith("connexion") ? 200 : path.EndsWith("refresh") ? refreshAnswers[refreshes++] : 204;
                c.Response.StatusCode = status;
                byte[] body = System.Text.Encoding.UTF8.GetBytes(status == 200
                    ? "{\"accessToken\":\"a\",\"tokenType\":\"Bearer\",\"expiresIn\":900,\"refreshToken\":\"r" + refreshes + "\",\"joueur\":{\"id\":1,\"pseudo\":\"Alice\",\"mmr\":1000}}"
                    : "{\"erreur\":\"x\",\"message\":\"Non.\"}");
                c.Response.OutputStream.Write(body, 0, body.Length);
                c.Response.Close();
            }
        });
        return api;
    }

    // Task.Run : pas de contexte de synchronisation de Unity, qu'une attente bloquante figerait.
    private static T Wait<T>(System.Func<System.Threading.Tasks.Task<T>> work) => System.Threading.Tasks.Task.Run(work).GetAwaiter().GetResult();

    /// <summary>Nouveau lancement du jeu : la session en mémoire est perdue, seul le fichier reste.</summary>
    private static void ForgetMemory()
    {
        foreach (string field in new[] { "accessToken", "refreshToken", "account" })
            typeof(OnlineClient).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
    }

    [Test]
    public void OnlyARefusedRefreshEndsTheSession()
    {
        System.Net.HttpListener api = FakeApi(out string url, new[] { 503, 401 }, new System.Collections.Concurrent.ConcurrentQueue<string>());
        OnlineClient client = new OnlineClient(url);
        try
        {
            Assert.IsNull(Wait(() => client.Login("Alice", "motdepasse123")));
            Assert.IsTrue(OnlineClient.IsLoggedIn);

            Assert.IsNotNull(Wait(() => client.Refresh()));
            Assert.IsTrue(OnlineClient.IsLoggedIn, "Serveur indisponible (503) : la session est gardée.");

            Assert.IsNotNull(Wait(() => client.Refresh()));
            Assert.IsFalse(OnlineClient.IsLoggedIn, "Rafraîchissement refusé (401) : la session est finie.");
            Assert.IsFalse(File.Exists(OnlineClient.SessionFile), "Session refusée : effacée du disque.");
        }
        finally
        {
            client.Dispose();
            api.Close();
        }
    }

    [Test]
    public void TheSessionIsKeptBetweenLaunchesUntilSignOut()
    {
        System.Collections.Concurrent.ConcurrentQueue<string> paths = new System.Collections.Concurrent.ConcurrentQueue<string>();
        System.Net.HttpListener api = FakeApi(out string url, new[] { 200 }, paths);
        try
        {
            OnlineClient first = new OnlineClient(url);
            Assert.IsNull(Wait(() => first.Login("Alice", "motdepasse123")));
            first.Dispose();
            StringAssert.Contains("\"r0\"", File.ReadAllText(OnlineClient.SessionFile));

            ForgetMemory();
            OnlineClient second = new OnlineClient(url);
            Assert.IsTrue(OnlineClient.IsLoggedIn, "Relancé : toujours connecté.");
            Assert.AreEqual("Alice", OnlineClient.Account.pseudo);

            Assert.IsNull(Wait(() => second.Refresh()));
            StringAssert.Contains("\"r1\"", File.ReadAllText(OnlineClient.SessionFile), "Le jeton remplacé est enregistré.");

            Wait(async () => { await second.SignOut(); return 0; });
            second.Dispose();
            Assert.IsFalse(OnlineClient.IsLoggedIn);
            Assert.IsFalse(File.Exists(OnlineClient.SessionFile));
            CollectionAssert.Contains(paths, "/api/auth/deconnexion", "La session est révoquée sur le serveur.");

            ForgetMemory();
            new OnlineClient(url).Dispose();
            Assert.IsFalse(OnlineClient.IsLoggedIn, "Après « Se déconnecter », le prochain lancement n'est plus connecté.");
        }
        finally
        {
            api.Close();
        }
    }

    [Test]
    public void OnlyThePinnedServerKeyIsAccepted()
    {
        Assert.AreEqual("ungWv48Bz+pBQUDeXa4iI7ADYaOWF3qctBD/YfIAFa0=", OnlineTls.Sha256Base64(System.Text.Encoding.ASCII.GetBytes("abc")));
        Assert.IsFalse(OnlineTls.IsPinned(new byte[65]));
        Assert.IsFalse(OnlineTls.IsPinned(null));
        Assert.IsFalse(OnlineTls.Validate(null, null, null, System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.IsTrue(OnlineTls.Validate(null, null, null, System.Net.Security.SslPolicyErrors.None), "Autres serveurs : vérification normale.");
    }

    [Test]
    public void ARankedGameEndIsRead()
    {
        // Format de Partie.Finir (System.Text.Json, camelCase) en partie classée
        const string json = "{\"type\":\"partie_finie\",\"vainqueur\":1,\"raison\":\"victoire\",\"victoires\":[3,1],"
            + "\"classement\":{\"id\":7,\"ancien\":1090,\"nouveau\":1106,\"ancienPalier\":\"Argent\",\"palier\":\"Or\"}}";

        ServerMessage m = JsonUtility.FromJson<ServerMessage>(json);

        Assert.AreEqual(1106, m.classement.nouveau);
        string change = OnlineRank.Change(m.classement);
        StringAssert.Contains("+16 MMR", change);
        StringAssert.Contains("Nouveau palier", change);
        StringAssert.Contains(">Or</color>", change);
    }

    [Test]
    public void AFriendlyGameEndShowsNoRankChange()
    {
        ServerMessage m = JsonUtility.FromJson<ServerMessage>(
            "{\"type\":\"partie_finie\",\"vainqueur\":2,\"raison\":\"abandon\",\"victoires\":[0,0],\"classement\":null}");
        Assert.IsNull(OnlineRank.Change(m.classement));
    }

    [Test]
    public void ALossKeepsTheSignAndNamesTheLowerTier()
    {
        var e = new EvolutionMmr { ancien = 960, nouveau = 944, ancienPalier = "Argent", palier = "Bronze" };
        string change = OnlineRank.Change(e);
        StringAssert.Contains("-16 MMR", change);
        StringAssert.Contains("Palier perdu", change);
    }

    [Test]
    public void TheSearchMessageCarriesTheMode()
    {
        Assert.AreEqual("{\"type\":\"chercher\",\"mode\":\"classee\"}", JsonUtility.ToJson(new MessageChercher(true)));
        Assert.AreEqual("amicale", new MessageChercher(false).mode);
    }
}
