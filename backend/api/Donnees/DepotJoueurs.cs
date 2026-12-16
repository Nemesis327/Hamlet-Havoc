using System.Data.Common;

namespace SaeApi.Donnees;

public sealed record Joueur(long Id, string Pseudo, string Email, string HashMdp, int Mmr, DateTime DateCreation);
public sealed record LigneClassement(long Rang, long JoueurId, string Pseudo, int Mmr, string Palier, long PartiesJouees, long Victoires);
/// <summary>MMR d'un joueur avant et après une partie classée.</summary>
public sealed record Evolution(long Id, int Ancien, int Nouveau, string AncienPalier, string Palier);

/// <summary>
/// Accès à la base de Tarik avec le rôle limité serveur_jeu (SELECT/INSERT/UPDATE sur joueur,
/// SELECT sur les vues). Toutes les requêtes sont paramétrées : pas d'injection SQL possible.
/// </summary>
public sealed class DepotJoueurs(DbDataSource db)
{
    private const string Colonnes = "id, pseudo, email, hash_mdp, mmr, date_creation";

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
            $"INSERT INTO joueur (pseudo, email, hash_mdp) VALUES ($1, $2, $3) RETURNING {Colonnes}");
        cmd.Parameters.Add(Param(cmd, pseudo));
        cmd.Parameters.Add(Param(cmd, email));
        cmd.Parameters.Add(Param(cmd, hashMdp));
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
    public async Task MettreAJourHash(long id, string hashMdp)
    {
        await using var cmd = db.CreateCommand("UPDATE joueur SET hash_mdp = $2 WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        cmd.Parameters.Add(Param(cmd, hashMdp));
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
    public async Task<bool> Modifier(long id, string pseudo, string email, int mmr)
    {
        await using var cmd = db.CreateCommand("UPDATE joueur SET pseudo = $2, email = $3, mmr = $4 WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        cmd.Parameters.Add(Param(cmd, pseudo));
        cmd.Parameters.Add(Param(cmd, email));
        cmd.Parameters.Add(Param(cmd, mmr));
        try { await cmd.ExecuteNonQueryAsync(); return true; }
        catch (DbException e) when (e.SqlState == "23505") { return false; }
    }

    /// <summary>
    /// Suppression par anonymisation : serveur_jeu n'a pas le droit DELETE et les parties jouées référencent le joueur.
    /// </summary>
    public async Task Anonymiser(long id)
    {
        var nom = $"supprime-{id}-{Guid.NewGuid().ToString("N")[..6]}";
        await using var cmd = db.CreateCommand(
            "UPDATE joueur SET pseudo = $2, email = $3, hash_mdp = $4, mmr = 0 WHERE id = $1");
        cmd.Parameters.Add(Param(cmd, id));
        cmd.Parameters.Add(Param(cmd, nom));
        cmd.Parameters.Add(Param(cmd, nom + "@supprime.invalid"));
        cmd.Parameters.Add(Param(cmd, HashSupprime));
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
            lignes.Add(new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt32(3), Elo.Palier(r.GetInt32(3)), r.GetInt64(4), r.GetInt64(5)));
        return lignes;
    }

    /// <summary>
    /// Partie classée terminée : MMR des deux joueurs mis à jour (Elo) et partie ajoutée à l'historique, d'un seul bloc.
    /// Les MMR sont relus sous verrou : un appel en double compterait deux fois, l'appelant ne doit pas réessayer.
    /// Null si un des joueurs n'existe pas.
    /// </summary>
    public async Task<Evolution[]?> EnregistrerPartieClassee(long joueur1, long joueur2, long vainqueur, int dureeSecondes)
    {
        await using var cnx = await db.OpenConnectionAsync();
        await using var tx = await cnx.BeginTransactionAsync();

        var mmr = new Dictionary<long, int>();
        await using (var cmd = Commande(cnx, tx, "SELECT id, mmr FROM joueur WHERE id IN ($1, $2) ORDER BY id FOR UPDATE", joueur1, joueur2))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) mmr[r.GetInt64(0)] = r.GetInt32(1);
        if (mmr.Count != 2) return null;

        var perdant = vainqueur == joueur1 ? joueur2 : joueur1;
        var ecart = Elo.Ecart(mmr[vainqueur], mmr[perdant]);
        var nouveau = new Dictionary<long, int>
        {
            [vainqueur] = mmr[vainqueur] + ecart,
            [perdant] = Math.Max(0, mmr[perdant] - ecart),   // CHECK (mmr >= 0)
        };
        foreach (var (id, valeur) in nouveau)
            await using (var cmd = Commande(cnx, tx, "UPDATE joueur SET mmr = $2 WHERE id = $1 AND hash_mdp <> '!'", id, valeur))
                await cmd.ExecuteNonQueryAsync();

        // BO5 sur la grille 40×40 ; la graine des manches n'est pas gardée (0)
        await using (var cmd = Commande(cnx, tx,
            "INSERT INTO partie (joueur1_id, joueur2_id, format, statut, vainqueur_id, largeur_grille, hauteur_grille, seed, date_debut, date_fin) " +
            "VALUES ($1, $2, 5, 'terminee', $3, 40, 40, 0, now() - make_interval(secs => $4), now())",
            joueur1, joueur2, vainqueur, (double)Math.Max(0, dureeSecondes)))
            await cmd.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return [.. new[] { joueur1, joueur2 }.Select(id =>
            new Evolution(id, mmr[id], nouveau[id], Elo.Palier(mmr[id]), Elo.Palier(nouveau[id])))];
    }

    private static DbCommand Commande(DbConnection cnx, DbTransaction tx, string sql, params object[] valeurs)
    {
        var cmd = cnx.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var v in valeurs) cmd.Parameters.Add(Param(cmd, v));
        return cmd;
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
