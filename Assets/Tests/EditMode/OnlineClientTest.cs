using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>Messages du serveur tels qu'il les écrit, préréglages sur disque, empreinte de l'autorité épinglée.</summary>
public class OnlineClientTest
{
    private string folder;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), "sae-presets-" + System.Guid.NewGuid().ToString("N"));
        OnlinePresets.Folder = folder;
    }

    [TearDown]
    public void TearDown()
    {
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

    [Test]
    public void OnlyARefusedRefreshEndsTheSession()
    {
        // Fausse API locale : connexion acceptée, puis rafraîchissement en panne (503) et enfin refusé (401).
        int port = 49152 + new System.Random().Next(10000);
        System.Net.HttpListener api = new System.Net.HttpListener();
        api.Prefixes.Add("http://127.0.0.1:" + port + "/");
        api.Start();
        int[] refreshAnswers = { 503, 401 };
        int refreshes = 0;
        System.Threading.Tasks.Task.Run(async () =>
        {
            while (api.IsListening)
            {
                System.Net.HttpListenerContext c;
                try { c = await api.GetContextAsync(); } catch { return; }
                bool login = c.Request.Url.AbsolutePath.EndsWith("connexion");
                c.Response.StatusCode = login ? 200 : refreshAnswers[refreshes++];
                byte[] body = System.Text.Encoding.UTF8.GetBytes(login
                    ? "{\"accessToken\":\"a\",\"tokenType\":\"Bearer\",\"expiresIn\":900,\"refreshToken\":\"r\",\"joueur\":{\"id\":1,\"pseudo\":\"Alice\",\"mmr\":1000}}"
                    : "{\"erreur\":\"x\",\"message\":\"Non.\"}");
                c.Response.OutputStream.Write(body, 0, body.Length);
                c.Response.Close();
            }
        });

        OnlineClient client = new OnlineClient("http://127.0.0.1:" + port);
        try
        {
            // Task.Run : pas de contexte de synchronisation de Unity, qu'une attente bloquante figerait.
            Assert.IsNull(System.Threading.Tasks.Task.Run(() => client.Login("Alice", "motdepasse123")).GetAwaiter().GetResult());
            Assert.IsTrue(OnlineClient.IsLoggedIn);

            Assert.IsNotNull(System.Threading.Tasks.Task.Run(() => client.Refresh()).GetAwaiter().GetResult());
            Assert.IsTrue(OnlineClient.IsLoggedIn, "Serveur indisponible (503) : la session est gardée.");

            Assert.IsNotNull(System.Threading.Tasks.Task.Run(() => client.Refresh()).GetAwaiter().GetResult());
            Assert.IsFalse(OnlineClient.IsLoggedIn, "Rafraîchissement refusé (401) : la session est finie.");
        }
        finally
        {
            client.Dispose();
            api.Close();
            OnlineClient.Logout();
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
}
