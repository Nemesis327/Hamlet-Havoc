using System;
using System.Net;
using System.Net.Security;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using UnityEngine;

/// <summary>
/// Confiance TLS envers le serveur du jeu (VM1), dont le certificat est signé par l'autorité interne du projet,
/// installée sur aucun poste. On épingle la clé publique du serveur : SHA-256 de la clé brute, en base 64,
/// tel que l'affiche <c>deploy/tools/make-certs.sh</c>, qui garde la même clé à chaque renouvellement.
/// Aucun certificat ni clé dans le dépôt. Les autres serveurs gardent la vérification normale.
///
/// Pourquoi pas l'autorité : avec un rappel de validation, Mono construit une chaîne X509 en code managé,
/// qui ne sait pas lire les clés ECDSA du projet (« Cannot decode public key from unknown OID »).
/// On lui demande donc de ne pas construire de chaîne (<see cref="Install"/>) et on compare la clé du serveur.
/// </summary>
public static class OnlineTls
{
    /// <summary>« PIN Unity (clé publique brute) » de make-certs.sh pour 10.1.136.46.</summary>
    public const string PinnedPublicKey = "lxEw6xz4Xc36cxDQcBKmqOhimrh4jSgaY7tT8DkVP8c=";

    private static bool installed;

    /// <summary>Branche la vérification sur <see cref="ServicePointManager"/>, qui sert aux requêtes HTTP.</summary>
    public static void Install()
    {
        if (installed) return;
        installed = true;
        ConfigureMono();
        ServicePointManager.ServerCertificateValidationCallback += Validate;
    }

    /// <summary>
    /// Réglages internes de Mono (MonoTlsSettings.DefaultSettings, par réflexion), utilisés par toutes ses connexions TLS :
    /// - CallbackNeedsCertificateChain = false : le rappel reçoit le certificat sans chaîne managée (qui bute sur ECDSA) ;
    /// - RemoteCertificateValidationCallback : le WebSocket de Mono ne consulte ni <see cref="ServicePointManager"/>
    ///   ni son option de rappel, mais ce rappel-là, oui.
    /// </summary>
    private static void ConfigureMono()
    {
        Type settings = Type.GetType("Mono.Security.Interface.MonoTlsSettings, Mono.Security");
        object defaults = settings?.GetProperty("DefaultSettings", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        PropertyInfo needsChain = settings?.GetProperty("CallbackNeedsCertificateChain", BindingFlags.Public | BindingFlags.Instance);
        PropertyInfo callback = settings?.GetProperty("RemoteCertificateValidationCallback", BindingFlags.Public | BindingFlags.Instance);
        if (defaults == null || needsChain == null || callback == null)
        {
            Debug.LogWarning("OnlineTls : réglages TLS de Mono introuvables, la connexion au serveur risque d'échouer.");
            return;
        }
        needsChain.SetValue(defaults, false);
        callback.SetValue(defaults, MonoCallback(callback.PropertyType));
    }

    /// <summary>
    /// Délégué Mono (hôte, certificat, chaîne, erreurs) → <see cref="ValidateMono"/>. Ses types d'erreurs sont internes
    /// à Mono : on le construit avec une expression, l'énumération des erreurs étant convertie en entier.
    /// </summary>
    private static Delegate MonoCallback(Type delegateType)
    {
        ParameterExpression[] parameters = delegateType.GetMethod("Invoke").GetParameters()
            .Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
        Expression certificate = parameters.First(p => typeof(X509Certificate).IsAssignableFrom(p.Type));
        Expression errors = Expression.Convert(parameters.First(p => p.Type.IsEnum), typeof(int));
        MethodInfo target = typeof(OnlineTls).GetMethod(nameof(ValidateMono), BindingFlags.NonPublic | BindingFlags.Static);
        return Expression.Lambda(delegateType, Expression.Call(target, certificate, errors), parameters).Compile();
    }

    private static bool ValidateMono(X509Certificate certificate, int errors) =>
        Validate(null, certificate, null, (SslPolicyErrors)errors);

    public static bool Validate(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None) return true;
        // Autorité inconnue (et nom, que la clé épinglée suffit à garantir) : accepté seulement pour la clé du serveur.
        return certificate != null && IsPinned(certificate.GetPublicKey());
    }

    public static bool IsPinned(byte[] publicKey) =>
        publicKey != null && string.Equals(Sha256Base64(publicKey), PinnedPublicKey, StringComparison.Ordinal);

    public static string Sha256Base64(byte[] data)
    {
        using (SHA256 sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(data));
    }
}
