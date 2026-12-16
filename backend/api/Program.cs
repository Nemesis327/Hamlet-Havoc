// =============================================================================
//  API comptes Hamlet Havoc — ASP.NET Core (.NET 10)
//  Derrière nginx (VM1) : /api/... → http://api:8080/api/...
//  Données : PostgreSQL (rôle serveur_jeu) et Redis, tous deux sur VM2.
// =============================================================================
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Npgsql;
using SaeApi;
using SaeApi.Donnees;
using SaeApi.Endpoints;
using SaeApi.Securite;
using StackExchange.Redis;

// Mode sonde : utilisé par le healthcheck Docker (l'image n'a ni curl ni wget)
if (args.Contains("--healthcheck"))
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await http.GetAsync("http://127.0.0.1:8080/api/health/live")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
var p = Parametres.Charger(builder.Configuration);

// ------------------------------------------------------------------ services
builder.Services.AddSingleton(p);

builder.Services.AddSingleton(_ => new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
{
    Host = p.DbHost, Port = p.DbPort, Database = p.DbName,
    Username = p.DbUser, Password = p.DbPassword,
    MaxPoolSize = 20, Timeout = 5, CommandTimeout = 10,
    ApplicationName = "sae-api",
    // TLS obligatoire et certificat de VM2 vérifié (autorité et adresse) dès que Db__CaFile est donné
    SslMode = p.DbCaFile is null ? SslMode.Prefer : SslMode.VerifyFull,
    RootCertificate = p.DbCaFile,
}.ConnectionString).Build());
builder.Services.AddSingleton<System.Data.Common.DbDataSource>(sp => sp.GetRequiredService<NpgsqlDataSource>());

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(p.RedisEndpoint);
    options.Password = p.RedisPassword;
    options.AbortOnConnectFail = false;     // l'API démarre même si VM2 redémarre
    options.ConnectTimeout = 5000;
    options.ClientName = "sae-api";
    if (p.RedisCaFile is not null)
    {
        options.Ssl = true;                                     // nom vérifié : l'adresse de l'endpoint
        options.SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13;
        options.TrustIssuer(p.RedisCaFile);                     // seule autorité acceptée : celle de VM2
    }
    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddSingleton<DepotJoueurs>();
builder.Services.AddSingleton<HacheurMotDePasse>();
builder.Services.AddSingleton<ServiceJetons>();
builder.Services.AddSingleton<MagasinRefresh>();
builder.Services.AddSingleton<VerrouConnexion>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;           // garder "sub" et "pseudo" tels quels
        o.TokenValidationParameters = new ServiceJetons(p).Validation();
    });
// Admin : connecté avec son mot de passe (claim absent des jetons issus d'un refresh) ET toujours dans la liste
builder.Services.AddAuthorization(o => o.AddPolicy(AdminEndpoints.Politique, a => a
    .RequireClaim("admin", "true")
    // Évaluée même sans jeton : "sub" peut manquer
    .RequireAssertion(c => long.TryParse(c.User.FindFirst("sub")?.Value, out var id) && p.Admins.Contains(id))));

// Corps de requête limité (nginx limite déjà à 1 Mo)
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 64 * 1024);

var app = builder.Build();
app.Logger.LogInformation("Démarrage de l'API : {Parametres}", p);

// ----------------------------------------------------------------- pipeline
app.UseExceptionHandler(e => e.Run(async ctx =>
{
    ctx.Response.StatusCode = 500;
    await ctx.Response.WriteAsJsonAsync(new { erreur = "erreur_interne", message = "Erreur interne du serveur." });
}));
app.UseAuthentication();
app.UseAuthorization();

// --------------------------------------------------------------- endpoints
app.MapGet("/api/health/live", () => Results.Ok(new { statut = "ok" }));

app.MapGet("/api/health", async (DepotJoueurs depot, IConnectionMultiplexer redis) =>
{
    var db = await depot.EnLigne();
    bool cache;
    try { await redis.GetDatabase().PingAsync(); cache = true; } catch { cache = false; }
    var etat = new { statut = db && cache ? "ok" : "degrade", postgres = db, redis = cache };
    return db && cache ? Results.Ok(etat) : Results.Json(etat, statusCode: 503);
});

app.MapAuth();
app.MapJoueurs();
app.MapAdmin();
app.MapInterne();

app.Run();
return 0;
