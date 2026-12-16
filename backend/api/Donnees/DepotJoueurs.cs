using System.Data.Common;

namespace SaeApi.Donnees;

public sealed record Joueur(long Id, string Pseudo, string Email, string HashMdp, int Mmr, DateTime DateCreation);
public sealed record LigneClassement(long Rang, long JoueurId, string Pseudo, int Mmr, long PartiesJouees, long Victoires);

/// <summary>
/// Accès à la base de Tarik avec le rôle limité serveur_jeu (SELECT/INSERT/UPDATE sur joueur,
/// SELECT sur les vues). Toutes les requêtes sont paramétrées : pas d'injection SQL possible.
/// </summary>
public sealed class DepotJoueurs(DbDataSource db)
{
    private const string Colonnes = "id, pseudo, email, hash_mdp, mmr, date_creation";

    /// <summary>
    /// Audit (05_audit.sql) : déclare qui agit, pour la seule requête en cours (« serveur_jeu (admin 12) »).
    /// À mettre dans le FROM d'un UPDATE ou d'un INSERT ... SELECT, avec l'auteur en dernier paramètre.
    /// </summary>
    private static string Auteur(int numeroParametre) =>
        $"(SELECT set_config('sae.auteur', ${numeroParametre}, true)) AS audit";

    public static string ParAdmin(long adminId) => $"admin {adminId}";
    public static string ParJoueur(long joueurId) => $"joueur {joueurId}";

    public enum Conflit { Aucun, Pseudo, Email }

    /// <summary>Pseudo comparé sans tenir compte de la casse : « Noa » et « noa » ne peuvent pas coexister.</summary>
    public async Task<Conflit> Existe(string pseudo, string email, long saufId = 0)
    {
        await using var cmd = db.CreateCommand(
            "SELECT exists(SELECT 1 FROM joueur WHERE lower(pseudo) = lower($1) AND id <> $3), " +
            "       exists(SELECT 1 FROM joueur WHERE email = $2 AND id <> $3)");
        cmd.Parameters.Add(Param(cmd, pseudo));
        cmd.Parameters.Add(Param(cmd, email));
        cmd.Parameters.Add(Param(cmd, saufId));
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return r.GetBoolean(0) ? Conflit.Pseudo : r.GetBoolean(1) ? Conflit.Email : Conflit.Aucun;
    }

    /// <summary>Crée le compte ; null si le pseudo ou l'email a été pris entre-temps.</summary>
    public async Task<Joueur?> Creer(string pseudo, string email, string hashMdp)
    {
        await using var cmd = db.CreateCommand(
            $"INSERT INTO joueur (pseudo, email, hash_mdp) SELECT $1, $2, $3 FROM {Auteur(4)} RETURNING {Colonnes}");
        cmd.Parameters.Add(Param(cmd, pseudo));
        cmd.Parameters.Add(Param(cmd, email));
        cmd.Parameters.Add(Param(cmd, hashMdp));
        cmd.Parameters.Add(Param(cmd, "inscription"));
        try
        {
            await using var r = await cmd.ExecuteReaderAsync();
            return await r.ReadAsync() ? Lire(r) : null;
        }
        catch (DbException e) when (e.SqlState == "23505")   // violation d'unicité
        {
            return null;
        }
    }

    /// <summary>Identifiant = pseudo (sans casse) ou email.</summary>
    public async Task<Joueur?> ParIdentifiant(string identifiant)
    {
        await using var cmd = db.CreateCommand(
            $"SELECT {Colonnes} FROM joueur WHERE lower(pseudo) = lower($1) OR email = lower($1) LIMIT 1");
        cmd.Parameters.Add(Param(cmd, identifiant));
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Lire(r) : null;
    }

    public async Task<Joueur?> ParId(long id)
    {
        await using var cmd = db.CreateCommand($"SELECT {Colonnes} FROM joueur WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Lire(r) : null;
    }

    /// <summary>Met à jour l'empreinte (paramètres Argon2 renforcés plus tard).</summary>
    public async Task MettreAJourHash(long id, string hashMdp, string auteur)
    {
        await using var cmd = db.CreateCommand($"UPDATE joueur SET hash_mdp = $2 FROM {Auteur(3)} WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        cmd.Parameters.Add(Param(cmd, hashMdp));
        cmd.Parameters.Add(Param(cmd, auteur));
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>RGPD : date de dernière connexion, utilisée pour purger les comptes inactifs.</summary>
    public async Task MarquerConnexion(long id)
    {
        await using var cmd = db.CreateCommand("UPDATE joueur SET derniere_connexion = now() WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>RGPD (droit d'accès et portabilité) : toutes les données du joueur, en un seul JSON.</summary>
    public async Task<string> ExporterDonnees(long id)
    {
        await using var cmd = db.CreateCommand("""
            SELECT json_build_object(
                'profil', json_build_object(
                    'id', j.id, 'pseudo', j.pseudo, 'email', j.email, 'mmr', j.mmr,
                    'date_creation', j.date_creation, 'derniere_connexion', j.derniere_connexion),
                'parties',      COALESCE((SELECT json_agg(p ORDER BY p.id) FROM partie p
                                          WHERE j.id IN (p.joueur1_id, p.joueur2_id)), '[]'),
                'villages',     COALESCE((SELECT json_agg(b) FROM batiment_place b    WHERE b.joueur_id = j.id), '[]'),
                'armees',       COALESCE((SELECT json_agg(c) FROM composition_armee c WHERE c.joueur_id = j.id), '[]'),
                'deploiements', COALESCE((SELECT json_agg(d) FROM deploiement d       WHERE d.joueur_id = j.id), '[]'),
                'resultats',    COALESCE((SELECT json_agg(r) FROM resultat_manche r   WHERE r.joueur_id = j.id), '[]')
            )::text
            FROM joueur j WHERE j.id = $1
            """);
        cmd.Parameters.Add(Param(cmd, id));
        return (string?)await cmd.ExecuteScalarAsync() ?? "{}";
    }

    // ------------------------------------------------------- administration

    /// <summary>Empreinte d'un compte supprimé : aucun mot de passe ne peut lui correspondre.</summary>
    private const string HashSupprime = "!";

    /// <summary>Une page de comptes, du plus récent au plus ancien, et le nombre total de résultats.</summary>
    public async Task<(long Total, List<Joueur> Joueurs)> Lister(string recherche, int page, int taille)
    {
        const string filtre = "FROM joueur WHERE hash_mdp <> $1 " +
            "AND (strpos(lower(pseudo), lower($2)) > 0 OR strpos(email, lower($2)) > 0)";
        await using var total = db.CreateCommand("SELECT count(*) " + filtre);
        total.Parameters.Add(Param(total, HashSupprime));
        total.Parameters.Add(Param(total, recherche));
        var nombre = (long)(await total.ExecuteScalarAsync())!;

        await using var cmd = db.CreateCommand($"SELECT {Colonnes} {filtre} ORDER BY id DESC LIMIT $3 OFFSET $4");
        cmd.Parameters.Add(Param(cmd, HashSupprime));
        cmd.Parameters.Add(Param(cmd, recherche));
        cmd.Parameters.Add(Param(cmd, taille));
        cmd.Parameters.Add(Param(cmd, (page - 1L) * taille));
        await using var r = await cmd.ExecuteReaderAsync();
        var joueurs = new List<Joueur>();
        while (await r.ReadAsync()) joueurs.Add(Lire(r));
        return (nombre, joueurs);
    }

    /// <summary>False si le pseudo ou l'email a été pris entre-temps.</summary>
    public async Task<bool> Modifier(long id, string pseudo, string email, int mmr, string auteur)
    {
        await using var cmd = db.CreateCommand(
            $"UPDATE joueur SET pseudo = $2, email = $3, mmr = $4 FROM {Auteur(5)} WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        cmd.Parameters.Add(Param(cmd, pseudo));
        cmd.Parameters.Add(Param(cmd, email));
        cmd.Parameters.Add(Param(cmd, mmr));
        cmd.Parameters.Add(Param(cmd, auteur));
        try { await cmd.ExecuteNonQueryAsync(); return true; }
        catch (DbException e) when (e.SqlState == "23505") { return false; }
    }

    /// <summary>
    /// Suppression par anonymisation : serveur_jeu n'a pas le droit DELETE et les parties jouées référencent le joueur.
    /// </summary>
    public async Task Anonymiser(long id, string auteur)
    {
        var nom = $"supprime-{id}-{Guid.NewGuid().ToString("N")[..6]}";
        await using var cmd = db.CreateCommand(
            $"UPDATE joueur SET pseudo = $2, email = $3, hash_mdp = $4, mmr = 0 FROM {Auteur(5)} WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        cmd.Parameters.Add(Param(cmd, nom));
        cmd.Parameters.Add(Param(cmd, nom + "@supprime.invalid"));
        cmd.Parameters.Add(Param(cmd, HashSupprime));
        cmd.Parameters.Add(Param(cmd, auteur));
        await cmd.ExecuteNonQueryAsync();
    }

    public static bool EstSupprime(Joueur j) => j.HashMdp == HashSupprime;

    public async Task<List<LigneClassement>> Classement(int limite)
    {
        await using var cmd = db.CreateCommand(
            "SELECT rang, joueur_id, pseudo, mmr, parties_jouees, victoires " +
            "FROM v_classement ORDER BY rang, pseudo LIMIT $1");
        cmd.Parameters.Add(Param(cmd, limite));
        await using var r = await cmd.ExecuteReaderAsync();
        var lignes = new List<LigneClassement>();
        while (await r.ReadAsync())
            lignes.Add(new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt32(3), r.GetInt64(4), r.GetInt64(5)));
        return lignes;
    }

    /// <summary>Catalogue des unités et bâtiments, déjà mis en JSON par la vue de Tarik.</summary>
    public async Task<string> Catalogue()
    {
        await using var cmd = db.CreateCommand("SELECT catalogue FROM v_catalogue_json");
        return (string?)await cmd.ExecuteScalarAsync() ?? "{}";
    }

    public async Task<bool> EnLigne()
    {
        try
        {
            await using var cmd = db.CreateCommand("SELECT 1");
            return await cmd.ExecuteScalarAsync() is not null;
        }
        catch (DbException) { return false; }
    }

    private static Joueur Lire(DbDataReader r) =>
        new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetDateTime(5));

    private static DbParameter Param(DbCommand cmd, object valeur)
    {
        var p = cmd.CreateParameter();
        p.Value = valeur;
        return p;
    }
}
