using System.Net.WebSockets;
using System.Text.Json;

namespace SaeMatchmaking;

/// <summary>Connexion WebSocket d'un joueur authentifié. Les envois sont sérialisés (un seul à la fois).</summary>
public sealed class Session(WebSocket socket, long joueurId, string pseudo)
{
    /// <summary>Taille maximale d'un message reçu (un village de 200 bâtiments tient largement).</summary>
    public const int TailleMax = 64 * 1024;

    private readonly SemaphoreSlim envoi = new(1, 1);

    public long JoueurId { get; } = joueurId;
    public string Pseudo { get; } = pseudo;
    public WebSocket Socket { get; } = socket;

    public async Task Envoyer(object message)
    {
        var octets = JsonSerializer.SerializeToUtf8Bytes(message, Json.Options);
        await envoi.WaitAsync();
        try
        {
            if (Socket.State == WebSocketState.Open)
                await Socket.SendAsync(octets, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or OperationCanceledException)
        {
            // Connexion perdue : la boucle de réception s'en rendra compte et préviendra la partie.
        }
        finally { envoi.Release(); }
    }

    public Task Erreur(string code, string message) => Envoyer(new { type = "erreur", code, message });

    /// <summary>Ferme la connexion proprement (sans attendre l'accusé du client).</summary>
    public async Task Fermer(WebSocketCloseStatus statut, string raison)
    {
        try
        {
            if (Socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await Socket.CloseOutputAsync(statut, raison, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException) { }
    }

    /// <summary>Lit un message texte entier, ou null si la connexion se ferme ou si le message est trop gros.</summary>
    public static async Task<JsonDocument?> Recevoir(WebSocket socket, CancellationToken ct)
    {
        var tampon = new byte[TailleMax];
        int total = 0;
        while (true)
        {
            if (total == tampon.Length) return null; // trop gros
            var r = await socket.ReceiveAsync(new ArraySegment<byte>(tampon, total, tampon.Length - total), ct);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            total += r.Count;
            if (!r.EndOfMessage) continue;
            if (r.MessageType != WebSocketMessageType.Text) { total = 0; continue; }
            try { return JsonDocument.Parse(new ReadOnlyMemory<byte>(tampon, 0, total)); }
            catch (JsonException) { total = 0; } // message illisible : ignoré
        }
    }
}
