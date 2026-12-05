using System.Net.Http.Json;
using System.Text.Json;

namespace SaeMatchmaking;

// Contrat avec le simulateur Unity (build Linux lancée avec -simulateur, réseau interne uniquement).
// Les villages sont transmis tels quels (JSON de VillageSerializer) : seul le simulateur les comprend.

public sealed record InfoSimulateur(string Version, int ArgentDepart);

/// <summary>Ce qu'il faut pour calculer la nourriture d'une manche (règles de PlayerEconomy).</summary>
public sealed record EtatRation(int Manche, bool Perdant, bool Rejouee, int DerniereNourriture, int CapaciteFermes,
    Reduit[] Reduits);

/// <summary>
/// Producteurs d'un type (nom du prefab) détruits et pas encore repayés : leur prochain versement est réduit.
/// Une liste et pas un dictionnaire : JsonUtility (Unity) ne lit pas les dictionnaires.
/// </summary>
public sealed record Reduit(string Type, int Nombre);

public sealed record DemandeVillage(int Argent, JsonElement Ancien, JsonElement Nouveau, EtatRation Ration);
/// <summary>
/// Village accepté (ou refusé avec sa raison). <see cref="Village"/> est la version retenue par le simulateur :
/// c'est elle qu'on garde (la Maison y est ajoutée si elle manque).
/// </summary>
public sealed record ResultatVillage(bool Ok, string? Raison, int Cout, JsonElement Village, int Nourriture,
    int CapaciteFermes, Reduit[] Reduits);

public sealed record DemandeArmee(int Nourriture, string[] Unites, JsonElement Village); // village validé : ses arènes débloquent des troupes
public sealed record ResultatArmee(bool Ok, string? Raison, int Cout);

/// <summary>Une troupe posée : position dans le monde, secondes après le début de l'attaque (heure du serveur).</summary>
public sealed record Pose(string Unite, float X, float Y, float T);

/// <summary>Un joueur dans une manche : son village (attaqué par l'autre), son armée et ses poses.</summary>
public sealed record JoueurManche(JsonElement Village, string[] Armee, Pose[] Poses, Reduit[] Reduits);
/// <summary>Index 0 = joueur 1. Les durées (secondes) sont celles du service, pour que les deux côtés soient d'accord.</summary>
public sealed record DemandeManche(int Graine, float DureeAttaque, float DureePoses, JoueurManche[] Joueurs);

public sealed record ResultatAttaque(int Badges, int Pourcent, int Detruits, int Total, bool Maison, float Instant);
/// <summary>Argent versé au début de la manche suivante (0 si la manche est rejouée) et producteurs à payer à 50 %.</summary>
public sealed record EconomieJoueur(int ArgentGagne, Reduit[] Reduits);
/// <summary>Vainqueur 1, 2 ou 0 (égalité) ; index 0 = joueur 1.</summary>
public sealed record ResultatManche(int Vainqueur, ResultatAttaque[] Attaques, EconomieJoueur[] Economie);

public interface ISimulateur
{
    Task<InfoSimulateur> Info(CancellationToken ct);
    Task<ResultatVillage> Village(DemandeVillage d, CancellationToken ct);
    Task<ResultatArmee> Armee(DemandeArmee d, CancellationToken ct);
    Task<ResultatManche> Manche(DemandeManche d, CancellationToken ct);
}

public sealed class SimulateurHttp(HttpClient http) : ISimulateur
{
    public async Task<InfoSimulateur> Info(CancellationToken ct) =>
        (await http.GetFromJsonAsync<InfoSimulateur>("version", Json.Options, ct))!;

    public Task<ResultatVillage> Village(DemandeVillage d, CancellationToken ct) => Poster<ResultatVillage>("village", d, ct);
    public Task<ResultatArmee> Armee(DemandeArmee d, CancellationToken ct) => Poster<ResultatArmee>("armee", d, ct);
    public Task<ResultatManche> Manche(DemandeManche d, CancellationToken ct) => Poster<ResultatManche>("manche", d, ct);

    private async Task<T> Poster<T>(string route, object corps, CancellationToken ct)
    {
        using var reponse = await http.PostAsJsonAsync(route, corps, Json.Options, ct);
        reponse.EnsureSuccessStatusCode();
        return (await reponse.Content.ReadFromJsonAsync<T>(Json.Options, ct))!;
    }
}
