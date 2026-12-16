// =============================================================================
//  Matchmaking Hamlet Havoc — ASP.NET Core (.NET 10)
//  Derrière nginx (VM1) : wss://…/ws/jeu → http://matchmaking:8081/ws/jeu
//  Calculs de jeu : simulateur Unity (http://simulateur:8082, réseau interne).
// =============================================================================
using SaeMatchmaking;

// Mode sonde : utilisé par le healthcheck Docker (l'image n'a ni curl ni wget)
if (args.Contains("--healthcheck"))
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await http.GetAsync("http://127.0.0.1:8081/ws/sante")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
var p = Parametres.Charger(builder.Configuration);

builder.Services.AddSingleton(p);
builder.Services.AddSingleton<ISimulateur>(_ => new SimulateurHttp(new HttpClient
{
    BaseAddress = p.SimulateurUrl,
    Timeout = TimeSpan.FromSeconds(30),   // une manche (deux attaques) se simule en quelques secondes
}));
builder.Services.AddHttpClient<IResultats, ResultatsHttp>(h =>
{
    h.BaseAddress = p.ApiUrl;
    h.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddSingleton<Salon>();

var app = builder.Build();
app.Logger.LogInformation("Démarrage du matchmaking : {Parametres}", p);

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });

app.MapGet("/ws/sante", (Salon salon) => Results.Ok(new { statut = "ok", parties = salon.PartiesEnCours }));

app.Map("/ws/jeu", async (HttpContext ctx, Salon salon) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
    await salon.Accueillir(socket, ctx.RequestAborted);
});

app.Run();
return 0;

/// <summary>Point d'entrée visible des tests (WebApplicationFactory).</summary>
public partial class Program;
