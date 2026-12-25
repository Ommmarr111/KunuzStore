using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Kunuz.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string Issuer = "kunuz-api";
    public const string Audience = "kunuz-admin";
    public const int MinSecretBytes = 32;

    public string Secret { get; set; } = "";
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(2);

    public bool IsValid => !string.IsNullOrWhiteSpace(Secret) && Encoding.UTF8.GetByteCount(Secret) >= MinSecretBytes;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Secret));

    public TokenValidationParameters ValidationParameters => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = SigningKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
    };
}
