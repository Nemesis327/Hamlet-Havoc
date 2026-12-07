using System;

// Messages échangés entre le jeu et le service de matchmaking (WebSocket /ws/jeu, backend/matchmaking/Partie.cs),
// et réponses de l'API des comptes (backend/api/Endpoints/AuthEndpoints.cs). JSON en camelCase, lu par JsonUtility.

/// <summary>
/// Tout message du serveur : JsonUtility ne lit qu'une classe à la fois, celle-ci réunit les champs de tous les types
/// (ceux qui manquent gardent leur valeur par défaut). Les numéros de joueur sont ceux du serveur (1 ou 2).
/// </summary>
[Serializable]
public class ServerMessage
{
    public string type;

    // erreur
    public string code;
    public string message;

    // auth_ok
    public JoueurPublic joueur;

    // partie_trouvee
    public int numero;
    public JoueurPublic adversaire;

    // phase (construction, armee, attaque) et refus
    public string phase;
    public int manche;
    public bool rejouee;
    public float secondes;
    public int[] victoires = new int[0];
    public int argent;
    public int nourriture;
    public VillageData village;
    public float secondesPoses;
    public int graine;
    public string[] armee = new string[0];
    public Pose[] poses = new Pose[0];
    public VillageData villageAdverse;
    public string raison;

    // manche_finie, partie_finie
    public int vainqueur;
    public ResultatAttaque[] attaques = new ResultatAttaque[0];

    /// <summary>Victoires du joueur <paramref name="player"/> (numéro du serveur).</summary>
    public int Wins(int player) => victoires != null && player >= 1 && player <= victoires.Length ? victoires[player - 1] : 0;
}

[Serializable]
public class JoueurPublic
{
    public long id;
    public string pseudo;
    public int mmr;
}

// ------------------------------------------------------------------ jeu → serveur

[Serializable]
public class MessageSimple
{
    public string type;
    public MessageSimple(string type) { this.type = type; }
}

[Serializable]
public class MessageAuth
{
    public string type = "auth";
    public string jeton;
    public string version;
}

[Serializable]
public class MessageVillage
{
    public string type = "village";
    public VillageData village;
}

[Serializable]
public class MessageArmee
{
    public string type = "armee";
    public string[] unites;
}

[Serializable]
public class MessagePose
{
    public string type = "pose";
    public string unite;
    public float x;
    public float y;
}

// ------------------------------------------------------------------ API des comptes

[Serializable]
public class DemandeConnexion
{
    public string identifiant;
    public string motDePasse;
}

[Serializable]
public class DemandeInscription
{
    public string pseudo;
    public string email;
    public string motDePasse;
}

[Serializable]
public class DemandeRefresh
{
    public string refreshToken;
}

[Serializable]
public class ReponseJetons
{
    public string accessToken;
    public string refreshToken;
    public int expiresIn;
    public JoueurPublic joueur;
}

/// <summary>Session gardée sur le disque entre deux lancements du jeu (<see cref="OnlineClient.SessionFile"/>).</summary>
[Serializable]
public class SessionSauvee
{
    public string refreshToken;
    public JoueurPublic joueur;
}

[Serializable]
public class ReponseErreur
{
    public string erreur;
    public string message;
}
