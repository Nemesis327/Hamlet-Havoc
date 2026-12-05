using System;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// Vrai serveur (VM1, joignable par le VPN de l'IUT) : le jeu lui fait confiance grâce à sa clé épinglée,
/// en HTTPS comme en WebSocket, avec la pile TLS de Unity. Lancé seulement à la demande :
/// -testFilter OnlineTlsLiveTest.
/// </summary>
public class OnlineTlsLiveTest
{
    [Test, Explicit("Réseau : nécessite le VPN de l'IUT")]
    public void TheGameServerIsTrustedThroughThePinnedKey()
    {
        OnlineTls.Install();
        // Task.Run : pas de contexte de synchronisation de Unity, qu'une attente bloquante figerait.
        (int status, string answer) = Task.Run(async () =>
        {
            using (HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
            using (ClientWebSocket socket = new ClientWebSocket())
            using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
            {
                HttpResponseMessage health = await http.GetAsync(OnlineClient.DefaultServer + "/api/health/live");

                await socket.ConnectAsync(new Uri(OnlineClient.DefaultServer.Replace("https://", "wss://") + "/ws/jeu"), timeout.Token);
                byte[] auth = Encoding.UTF8.GetBytes("{\"type\":\"auth\",\"jeton\":\"faux\",\"version\":\"0\"}");
                await socket.SendAsync(new ArraySegment<byte>(auth), WebSocketMessageType.Text, true, timeout.Token);
                byte[] buffer = new byte[4096];
                WebSocketReceiveResult result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                return ((int)health.StatusCode, Encoding.UTF8.GetString(buffer, 0, result.Count));
            }
        }).GetAwaiter().GetResult();

        Assert.AreEqual(200, status);
        StringAssert.Contains("jeton_invalide", answer);
    }
}
