using System;

// Messages échangés entre le service de matchmaking (.NET, backend/matchmaking/Simulateur.cs) et le simulateur.
// Les noms de champs suivent le JSON du service (camelCase) : JsonUtility les lit et les écrit tels quels.
// Pas de dictionnaire (JsonUtility ne les gère pas) : des listes à la place.

/// <summary>Producteurs d'un type (nom du prefab) détruits et pas encore repayés : prochain versement réduit.</summary>
[Serializable]
public class Reduit
{
    public string type;
    public int nombre;
}

[Serializable]
public class InfoSimulateur
{
    public string version;
    public int argentDepart;
}

/// <summary>Ce qu'il faut pour calculer la nourriture d'une manche (règles de <see cref="PlayerEconomy"/>).</summary>
[Serializable]
public class EtatRation
{
    public int manche = 1;
    public bool perdant;
    public bool rejouee;
    public int derniereNourriture;
    public int capaciteFermes;
    public Reduit[] reduits = new Reduit[0];
}

[Serializable]
public class DemandeVillage
{
    public int argent;
    public VillageData ancien = new VillageData();
    public VillageData nouveau = new VillageData();
    public EtatRation ration = new EtatRation();
}

[Serializable]
public class ResultatVillage
{
    public bool ok;
    public string raison;
    public int cout;
    public VillageData village = new VillageData();
    public int nourriture;
    public int capaciteFermes;
    public Reduit[] reduits = new Reduit[0];
}

[Serializable]
public class DemandeArmee
{
    public int nourriture;
    public string[] unites = new string[0];
    /// <summary>Village validé du joueur : ses arènes débloquent des troupes.</summary>
    public VillageData village;
}

[Serializable]
public class ResultatArmee
{
    public bool ok;
    public string raison;
    public int cout;
}

/// <summary>Troupe posée : position dans le monde, secondes après le début de l'attaque (mesurées par le serveur).</summary>
[Serializable]
public class Pose
{
    public string unite;
    public float x;
    public float y;
    public float t;
}

/// <summary>Un joueur dans une manche : son village (attaqué par l'autre), son armée, ses poses.</summary>
[Serializable]
public class JoueurManche
{
    public VillageData village = new VillageData();
    public string[] armee = new string[0];
    public Pose[] poses = new Pose[0];
    public Reduit[] reduits = new Reduit[0];
}

/// <summary>Index 0 = joueur 1 (qui attaque le village du joueur 2).</summary>
[Serializable]
public class DemandeManche
{
    public int graine;
    public float dureeAttaque = 90f;
    public float dureePoses = 30f;
    public JoueurManche[] joueurs = new JoueurManche[0];
}

[Serializable]
public class ResultatAttaque
{
    public int badges;
    public int pourcent;
    public int detruits;
    public int total;
    public bool maison;
    public float instant;
}

/// <summary>Argent versé au début de la manche suivante (0 si elle est rejouée) et producteurs à payer à 50 %.</summary>
[Serializable]
public class EconomieJoueur
{
    public int argentGagne;
    public Reduit[] reduits = new Reduit[0];
}

/// <summary>Vainqueur 1, 2 ou 0 (égalité, manche rejouée) ; index 0 = joueur 1.</summary>
[Serializable]
public class ResultatManche
{
    public int vainqueur;
    public ResultatAttaque[] attaques = new ResultatAttaque[0];
    public EconomieJoueur[] economie = new EconomieJoueur[0];
}
