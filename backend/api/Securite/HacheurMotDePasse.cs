using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace SaeApi.Securite;

/// <summary>
/// Argon2id, paramètres recommandés par l'OWASP : 19 Mio de mémoire, 2 passes, 1 fil.
/// Stockage au format PHC dans joueur.hash_mdp :
///   $argon2id$v=19$m=19456,t=2,p=1$&lt;sel base64&gt;$&lt;empreinte base64&gt;
/// Le nombre de calculs simultanés est limité : chaque calcul réserve 19 Mio de mémoire.
/// </summary>
public sealed class HacheurMotDePasse
{
    private const int Memoire = 19456, Passes = 2, Fils = 1, TailleSel = 16, TailleEmpreinte = 32;
    private static readonly SemaphoreSlim Limite = new(4);

    // Empreinte factice : un pseudo inconnu coûte autant de temps qu'un mauvais mot de passe
    private readonly Lazy<string> _factice;

    public HacheurMotDePasse() =>
        _factice = new Lazy<string>(() => Hacher(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))).GetAwaiter().GetResult());

    public async Task<string> Hacher(string motDePasse)
    {
        var sel = RandomNumberGenerator.GetBytes(TailleSel);
        var empreinte = await Calculer(motDePasse, sel, Memoire, Passes, Fils);
        return $"$argon2id$v=19$m={Memoire},t={Passes},p={Fils}${B64(sel)}${B64(empreinte)}";
    }

    public async Task<bool> Verifier(string motDePasse, string? stocke)
    {
        if (stocke is null)
        {
            await Verifier(motDePasse, _factice.Value);
            return false;
        }

        var parties = stocke.Split('$');   // "", argon2id, v=19, m=..,t=..,p=.., sel, empreinte
        if (parties.Length != 6 || parties[1] != "argon2id") return false;

        var p = parties[3].Split(',').Select(x => int.Parse(x[2..])).ToArray();
        var sel = DeB64(parties[4]);
        var attendue = DeB64(parties[5]);
        var calculee = await Calculer(motDePasse, sel, p[0], p[1], p[2], attendue.Length);
        return CryptographicOperations.FixedTimeEquals(calculee, attendue);
    }

    private static async Task<byte[]> Calculer(string mdp, byte[] sel, int m, int t, int f, int taille = TailleEmpreinte)
    {
        await Limite.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                using var argon = new Argon2id(Encoding.UTF8.GetBytes(mdp))
                {
                    Salt = sel, MemorySize = m, Iterations = t, DegreeOfParallelism = f
                };
                return argon.GetBytes(taille);
            });
        }
        finally { Limite.Release(); }
    }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=');
    private static byte[] DeB64(string s) => Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
}
