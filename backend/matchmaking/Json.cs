using System.Text.Json;

namespace SaeMatchmaking;

public static class Json
{
    /// <summary>camelCase dans les deux sens, comme l'API (et JsonUtility côté Unity).</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Village vide (aucun bâtiment) : celui d'un joueur qui n'a encore rien envoyé.</summary>
    public static readonly JsonElement VillageVide = JsonDocument.Parse("{\"buildings\":[]}").RootElement.Clone();
}
