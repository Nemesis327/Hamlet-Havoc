using System;
using System.IO;
using UnityEngine;

/// <summary>Armée enregistrée : noms des troupes, dans l'ordre d'achat.</summary>
[Serializable]
public class ArmyPreset
{
    public string[] unites = new string[0];
}

/// <summary>
/// Préréglages de village et d'armée, enregistrés en JSON sur la machine du joueur
/// (<c>presets/village_N.json</c> et <c>presets/armee_N.json</c> dans <see cref="Application.persistentDataPath"/>).
/// Ils ne sont que des propositions : le serveur vérifie tout comme si le joueur avait tout posé à la main.
/// </summary>
public static class OnlinePresets
{
    public const int Slots = 3;

    /// <summary>Dossier des préréglages (les tests le remplacent).</summary>
    public static string Folder
    {
        get => folder ?? (folder = Path.Combine(Application.persistentDataPath, "presets"));
        set => folder = value;
    }

    private static string folder;

    private static string VillagePath(int slot) => Path.Combine(Folder, "village_" + slot + ".json");
    private static string ArmyPath(int slot) => Path.Combine(Folder, "armee_" + slot + ".json");

    public static bool HasVillage(int slot) => File.Exists(VillagePath(slot));
    public static bool HasArmy(int slot) => File.Exists(ArmyPath(slot));

    public static void SaveVillage(int slot, VillageData village) => Write(VillagePath(slot), VillageSerializer.ToJson(village));

    public static void SaveArmy(int slot, string[] units) =>
        Write(ArmyPath(slot), JsonUtility.ToJson(new ArmyPreset { unites = units ?? new string[0] }, true));

    /// <summary>Village du préréglage (null s'il n'existe pas ou s'il est illisible).</summary>
    public static VillageData LoadVillage(int slot)
    {
        string json = Read(VillagePath(slot));
        if (json == null) return null;
        try { return VillageSerializer.FromJson(json); }
        catch (ArgumentException) { return null; }
    }

    /// <summary>Troupes du préréglage (null s'il n'existe pas ou s'il est illisible).</summary>
    public static string[] LoadArmy(int slot)
    {
        string json = Read(ArmyPath(slot));
        if (json == null) return null;
        try { return JsonUtility.FromJson<ArmyPreset>(json)?.unites; }
        catch (ArgumentException) { return null; }
    }

    private static void Write(string path, string json)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(path, json);
    }

    private static string Read(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; }
        catch (IOException) { return null; }
    }
}
