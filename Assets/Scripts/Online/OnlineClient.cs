using System;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Connexion au serveur du jeu : comptes (API HTTPS) et partie (WebSocket /ws/jeu du matchmaking).
/// Les méthodes s'appellent depuis le fil principal de Unity ; leurs suites et les événements y reviennent
/// (contexte de synchronisation de Unity). La session (jeton de rafraîchissement et compte) est gardée dans
/// <see cref="SessionFile"/> : le joueur reste connecté d'un lancement à l'autre, jusqu'à « Se déconnecter »
/// ou 7 jours sans jouer (durée du jeton côté serveur). Le jeton d'accès (15 min) reste en mémoire.
/// Pendant une partie, une coupure est rattrapée : nouvelle tentative toutes les 2 s pendant 30 s
/// (le délai que le serveur laisse avant de donner la partie à l'adversaire).
/// </summary>
public class OnlineClient : IDisposable
{
    /// <summary>Serveur par défaut (VM1) ; « -serveur URL » sur la ligne de commande le remplace.</summary>
    public const string DefaultServer = "https://10.1.136.46";
    public const float ReconnectSeconds = 30f;
    private const int MaxMessageBytes = 256 * 1024;

    // Session gardée d'une scène à l'autre (retour au menu) et sur le disque (SessionFile).
    private static string accessToken;
    private static string refreshToken;
    private static JoueurPublic account;

    private readonly string server;
    private readonly HttpClient http;
    private ClientWebSocket socket;
    private CancellationTokenSource stop = new CancellationTokenSource();
    private readonly SemaphoreSlim sending = new SemaphoreSlim(1, 1);
    private bool disposed;

    /// <summary>Message reçu du serveur (après l'authentification).</summary>
    public event Action<ServerMessage> MessageReceived;
    /// <summary>État de la connexion, à afficher (« Reconnexion… », « Connexion perdue »…).</summary>
    public event Action<string> StatusChanged;
    /// <summary>Connexion perdue pour de bon (pas de partie en cours, ou reconnexion impossible).</summary>
    public event Action<string> Disconnected;

    /// <summary>Vrai pendant une partie : une coupure déclenche alors la reconnexion.</summary>
    public bool InMatch { get; set; }
    public bool IsConnected => socket != null && socket.State == WebSocketState.Open;
    public static bool IsLoggedIn => refreshToken != null && account != null;
    public static JoueurPublic Account => account;

    /// <summary>Nouveau MMR après une partie classée (le profil n'est relu qu'à la connexion suivante).</summary>
    public static void UpdateRank(int mmr, string palier)
    {
        if (account == null) return;
        account.mmr = mmr;
        account.palier = palier;
    }
    /// <summary>Fichier de la session, dans le dossier de données du joueur par défaut ; les tests le remplacent.</summary>
    public static string SessionFile { get; set; }

    public OnlineClient(string serverUrl = null)
    {
        server = (serverUrl ?? ServerFromCommandLine() ?? DefaultServer).TrimEnd('/');
        OnlineTls.Install();
        http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        if (SessionFile == null) SessionFile = Path.Combine(Application.persistentDataPath, "session.json");
        if (refreshToken == null) LoadSession();
    }

    public static string ServerFromCommandLine()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-serveur") return args[i + 1];
        return null;
    }

    /// <summary>Oublie la session, en mémoire et sur le disque.</summary>
    public static void Logout()
    {
        accessToken = refreshToken = null;
        account = null;
        try { if (SessionFile != null) File.Delete(SessionFile); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Session non effacée : " + e.Message); }
    }

    /// <summary>« Se déconnecter » : oublie la session et la révoque sur le serveur (sans attendre sa réponse).</summary>
    public async Task SignOut()
    {
        string revoked = refreshToken;
        Logout();
        if (revoked != null) await Post("/api/auth/deconnexion", new DemandeRefresh { refreshToken = revoked });
    }

    private static void LoadSession()
    {
        try
        {
            if (!File.Exists(SessionFile)) return;
            SessionSauvee saved = JsonUtility.FromJson<SessionSauvee>(File.ReadAllText(SessionFile));
            if (saved == null || string.IsNullOrEmpty(saved.refreshToken) || saved.joueur == null) return;
            refreshToken = saved.refreshToken;
            account = saved.joueur;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            Debug.LogWarning("Session illisible, nouvelle connexion nécessaire : " + e.Message);
        }
    }

    /// <summary>À chaque nouveau jeton : le serveur remplace le jeton de rafraîchissement à chaque utilisation.</summary>
    private static void SaveSession()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SessionFile));
            File.WriteAllText(SessionFile, JsonUtility.ToJson(new SessionSauvee { refreshToken = refreshToken, joueur = account }));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning("Session non enregistrée : " + e.Message);
        }
    }

    // ------------------------------------------------------------------ comptes

    /// <summary>Connexion au compte. Renvoie null si elle réussit, sinon le message à afficher.</summary>
    public Task<string> Login(string identifier, string password) =>
        RequestTokens("/api/auth/connexion", new DemandeConnexion { identifiant = identifier, motDePasse = password });

    /// <summary>Création du compte puis connexion. Renvoie null si tout réussit, sinon le message à afficher.</summary>
    public async Task<string> Register(string pseudo, string email, string password)
    {
        (int status, string body, string error) = await Post("/api/auth/inscription",
            new DemandeInscription { pseudo = pseudo, email = email, motDePasse = password });
        if (error != null) return error;
        if (status != 201) return ErrorMessage(body, status);
        return await Login(pseudo, password);
    }

    /// <summary>Nouveau jeton d'accès (il ne dure que 15 min) avec le jeton de rafraîchissement.</summary>
    public Task<string> Refresh() => refreshToken == null
        ? Task.FromResult("Session expirée, reconnectez-vous.")
        : RequestTokens("/api/auth/refresh", new DemandeRefresh { refreshToken = refreshToken });

    private async Task<string> RequestTokens(string path, object request)
    {
        (int status, string body, string error) = await Post(path, request);
        if (error != null) return error;
        if (status != 200)
        {
            // Seul un refus (401) met fin à la session ; un serveur indisponible (503, 429…) laisse réessayer.
            if (status == 401 && path.EndsWith("refresh")) Logout();
            return ErrorMessage(body, status);
        }
        ReponseJetons tokens = JsonUtility.FromJson<ReponseJetons>(body);
        if (tokens == null || string.IsNullOrEmpty(tokens.accessToken)) return "Réponse du serveur illisible.";
        accessToken = tokens.accessToken;
        refreshToken = tokens.refreshToken;
        account = tokens.joueur;
        SaveSession();
        return null;
    }

    private async Task<(int, string, string)> Post(string path, object request)
    {
        try
        {
            StringContent content = new StringContent(JsonUtility.ToJson(request), Encoding.UTF8, "application/json");
            using (HttpResponseMessage response = await http.PostAsync(server + path, content))
                return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(), null);
        }
        catch (Exception e) // réseau, TLS refusé, délai dépassé
        {
            Debug.LogWarning("Serveur injoignable : " + e);
            return (0, null, "Serveur injoignable. Vérifiez la connexion (VPN de l'IUT).");
        }
    }

    private static string ErrorMessage(string body, int status)
    {
        ReponseErreur error = null;
        try { error = JsonUtility.FromJson<ReponseErreur>(body); } catch (ArgumentException) { }
        return error != null && !string.IsNullOrEmpty(error.message) ? error.message : "Erreur du serveur (" + status + ").";
    }

    // ------------------------------------------------------------------ partie

    /// <summary>
    /// Ouvre le WebSocket et s'authentifie (jeton d'accès, version du jeu). Un jeton expiré est rafraîchi une fois.
    /// Renvoie null si la connexion est prête, sinon le message à afficher.
    /// </summary>
    public async Task<string> Connect()
    {
        string error = await Authenticate();
        if (error == null) _ = ReceiveLoop(socket, stop.Token);
        return error == "jeton_invalide" ? "Session expirée, reconnectez-vous." : error;
    }

    /// <summary>
    /// Connexion avec le jeton d'accès actuel, rafraîchi seulement s'il est refusé : chaque rafraîchissement remplace
    /// le jeton de rafraîchissement, et une réponse perdue le rendrait inutilisable (le serveur y verrait un vol).
    /// </summary>
    private async Task<string> Authenticate()
    {
        string error = await ConnectOnce();
        if (error != "jeton_invalide") return error;
        error = await Refresh();
        return error ?? await ConnectOnce();
    }

    /// <summary>Null si authentifié ; « jeton_invalide » si le jeton est refusé ; sinon le message à afficher.</summary>
    private async Task<string> ConnectOnce()
    {
        if (accessToken == null) return "jeton_invalide";
        CloseSocket();
        ClientWebSocket candidate = new ClientWebSocket();
        try
        {
            string url = server.Replace("https://", "wss://").Replace("http://", "ws://") + "/ws/jeu";
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                await candidate.ConnectAsync(new Uri(url), timeout.Token);
                await SendOn(candidate, new MessageAuth { jeton = accessToken, version = Application.version });
                string first = await ReceiveText(candidate, timeout.Token);
                ServerMessage answer = first != null ? JsonUtility.FromJson<ServerMessage>(first) : null;
                if (answer == null) { candidate.Dispose(); return "Le serveur a fermé la connexion."; }
                if (answer.type == "erreur")
                {
                    candidate.Dispose();
                    return answer.code == "jeton_invalide" ? "jeton_invalide" : answer.message;
                }
                if (answer.type != "auth_ok") { candidate.Dispose(); return "Réponse inattendue du serveur."; }
                if (answer.joueur != null) account = answer.joueur;
            }
        }
        catch (Exception e) // réseau, TLS refusé, délai dépassé
        {
            Debug.LogWarning("Connexion au serveur impossible : " + e);
            candidate.Dispose();
            return "Serveur injoignable. Vérifiez la connexion (VPN de l'IUT).";
        }
        socket = candidate;
        return null;
    }

    public void Send(object message)
    {
        if (socket != null) _ = SendSafe(socket, message);
    }

    private async Task SendSafe(ClientWebSocket target, object message)
    {
        try { await SendOn(target, message); }
        catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException || e is InvalidOperationException)
        {
            // La boucle de réception voit la coupure et lance la reconnexion.
        }
    }

    private async Task SendOn(ClientWebSocket target, object message)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
        await sending.WaitAsync();
        try
        {
            if (target.State == WebSocketState.Open)
                await target.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        finally { sending.Release(); }
    }

    private static async Task<string> ReceiveText(ClientWebSocket from, CancellationToken token)
    {
        byte[] buffer = new byte[MaxMessageBytes];
        int total = 0;
        while (true)
        {
            if (total == buffer.Length) return null; // trop gros
            WebSocketReceiveResult result = await from.ReceiveAsync(new ArraySegment<byte>(buffer, total, buffer.Length - total), token);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            total += result.Count;
            if (result.EndOfMessage) return Encoding.UTF8.GetString(buffer, 0, total);
        }
    }

    private async Task ReceiveLoop(ClientWebSocket from, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                string text = await ReceiveText(from, token);
                if (text == null) break;
                ServerMessage message;
                try { message = JsonUtility.FromJson<ServerMessage>(text); }
                catch (ArgumentException) { continue; }
                if (message != null && !disposed) MessageReceived?.Invoke(message);
            }
        }
        catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is ObjectDisposedException
                                  || e is System.IO.IOException) { }

        if (disposed || token.IsCancellationRequested || from != socket) return;
        if (InMatch) await Reconnect();
        else Disconnected?.Invoke("Connexion au serveur perdue.");
    }

    private async Task Reconnect()
    {
        float giveUp = Time.realtimeSinceStartup + ReconnectSeconds;
        while (!disposed && Time.realtimeSinceStartup < giveUp)
        {
            StatusChanged?.Invoke("Connexion perdue, reconnexion…");
            string error = await Authenticate();
            if (disposed) return;
            if (error == null)
            {
                StatusChanged?.Invoke(null);
                _ = ReceiveLoop(socket, stop.Token);
                return;
            }
            if (!IsLoggedIn) break; // jeton de rafraîchissement refusé : inutile d'insister
            await Task.Delay(2000);
        }
        if (!disposed) Disconnected?.Invoke("Connexion au serveur perdue : la partie est perdue.");
    }

    private void CloseSocket()
    {
        ClientWebSocket old = socket;
        socket = null;
        if (old != null) _ = CloseGracefully(old);
    }

    /// <summary>Ferme après les envois en cours (un « abandon » envoyé juste avant part bien).</summary>
    private async Task CloseGracefully(ClientWebSocket old)
    {
        await sending.WaitAsync();
        try
        {
            if (old.State == WebSocketState.Open)
                await old.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException || e is ObjectDisposedException || e is InvalidOperationException) { }
        finally
        {
            sending.Release();
            old.Dispose();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        ClientWebSocket old = socket;
        socket = null;
        _ = Shutdown(old);
    }

    private async Task Shutdown(ClientWebSocket old)
    {
        // Annuler une réception interrompt le WebSocket : on ferme d'abord, on annule ensuite.
        if (old != null) await CloseGracefully(old);
        stop.Cancel();
        http.Dispose();
    }
}
