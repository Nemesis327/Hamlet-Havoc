using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SaeApi.Securite;

/// <summary>
/// Jeton d'accès : JWT signé HS256, valable 15 min. Le matchmaking le vérifiera avec le même secret.
/// Claims : sub = id du joueur, pseudo, jti (identifiant unique du jeton).
/// </summary>
public sealed class ServiceJetons(Parametres p)
{
    public SymmetricSecurityKey Cle { get; } = new(p.JwtSecret);
    private readonly JsonWebTokenHandler _handler = new();

    public (string Jeton, int ExpireDans) CreerAcces(long joueurId, string pseudo)
    {
        var maintenant = DateTime.UtcNow;
        var jeton = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = p.JwtIssuer,
            Audience = p.JwtAudience,
            IssuedAt = maintenant,
            NotBefore = maintenant,
            Expires = maintenant + p.DureeAcces,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = joueurId.ToString(),
                ["pseudo"] = pseudo,
                ["jti"] = Guid.NewGuid().ToString("N"),
            },
            SigningCredentials = new SigningCredentials(Cle, SecurityAlgorithms.HmacSha256),
        });
        return (jeton, (int)p.DureeAcces.TotalSeconds);
    }

    public TokenValidationParameters Validation() => new()
    {
        ValidIssuer = p.JwtIssuer,
        ValidAudience = p.JwtAudience,
        IssuerSigningKey = Cle,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "pseudo",
    };
}
