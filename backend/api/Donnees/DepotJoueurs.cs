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

    public enum Conflit { Aucun, Pseudo, Email }

    /// <summary>Pseudo comparé sans tenir compte de la casse : « Noa » et « noa » ne peuvent pas coexister.</summary>
    public async Task<Conflit> Existe(string pseudo, string email)
    {
        await using var cmd = db.CreateCommand(
            "SELECT exists(SELECT 1 FROM joueur WHERE lower(pseudo) = lower($1)), " +
            "       exists(SELECT 1 FROM joueur WHERE email = $2)");
        cmd.Parameters.Add(Param(cmd, pseudo));
        cmd.Parameters.Add(Param(cmd, email));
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
