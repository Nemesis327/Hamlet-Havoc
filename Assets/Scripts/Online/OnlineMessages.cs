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

    // en_file : "classee" ou "amicale"
    public string mode;

    // partie_trouvee
    public int numero;
    public bool classee;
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

    // partie_finie d'une partie classée (palier vide sinon : JsonUtility crée toujours l'objet)
    public EvolutionMmr classement;

    /// <summary>Victoires du joueur <paramref name="player"/> (numéro du serveur).</summary>
    public int Wins(int player) => victoires != null && player >= 1 && player <= victoires.Length ? victoires[player - 1] : 0;
}

[Serializable]
public class JoueurPublic
{
    public long id;
    public string pseudo;
    public int mmr;
    public string palier;
}

/// <summary>MMR et palier avant et après une partie classée.</summary>
[Serializable]
public class EvolutionMmr
{
    public long id;
    public int ancien;
    public int nouveau;
    public string ancienPalier;
    public string palier;
}

// ------------------------------------------------------------------ jeu → serveur

[Serializable]
public class MessageSimple
{
    public string type;
    public MessageSimple(string type) { this.type = type; }
}

/// <summary>Entrée dans la file : "classee" (change le MMR) ou "amicale".</summary>
[Serializable]
public class MessageChercher
{
    public string type = "chercher";
    public string mode;
    public MessageChercher(bool ranked) { mode = ranked ? "classee" : "amicale"; }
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


/// <summary>
/// Affichage du niveau en partie classée. Le palier (Bronze, Argent, Or, Platine, Diamant) est calculé par l'API
/// à partir du MMR : le jeu ne fait que lui donner sa couleur.
/// </summary>
public static class OnlineRank
{
    public static UnityEngine.Color ColorOf(string palier)
    {
        switch (palier)
        {
            case "Bronze": return new UnityEngine.Color32(0xC0, 0x7A, 0x45, 0xFF);
            case "Argent": return new UnityEngine.Color32(0xC9, 0xD1, 0xD9, 0xFF);
            case "Or": return new UnityEngine.Color32(0xF6, 0xBE, 0x4A, 0xFF);
            case "Platine": return new UnityEngine.Color32(0x6F, 0xD6, 0xC8, 0xFF);
            case "Diamant": return new UnityEngine.Color32(0x8F, 0xB8, 0xFF, 0xFF);
            default: return UnityEngine.Color.white;
        }
    }

    /// <summary>« Argent (1000 MMR) », le palier dans sa couleur (texte TextMeshPro).</summary>
    public static string Label(string palier, int mmr) =>
        string.IsNullOrEmpty(palier) ? mmr + " MMR" : Colored(palier) + " (" + mmr + " MMR)";

    /// <summary>Résultat d'une partie classée, ou null si le serveur n'en a pas envoyé.</summary>
    public static string Change(EvolutionMmr e)
    {
        if (e == null || string.IsNullOrEmpty(e.palier)) return null;
        int delta = e.nouveau - e.ancien;
        string text = "Classement : " + (delta >= 0 ? "+" : "") + delta + " MMR, " + e.nouveau + " au total";
        if (e.palier != e.ancienPalier)
            text += "\n" + (delta >= 0 ? "Nouveau palier : " : "Palier perdu, vous voici en ") + Colored(e.palier);
        return text;
    }

    private static string Colored(string palier) =>
        "<color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(ColorOf(palier)) + ">" + palier + "</color>";
}
