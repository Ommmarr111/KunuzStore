using Kunuz.Domain.Entities;
using Kunuz.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kunuz.Infrastructure.Auth;

public sealed record AccessToken(string Token, DateTime ExpiresAt);

public sealed class AdminAuthService(KunuzDbContext db, IOptions<JwtOptions> options, TimeProvider clock)
{
    /// <summary>Null for an unknown username and for a wrong password alike; callers must not tell them apart.</summary>
    public async Task<AccessToken?> LoginAsync(string username, string password, CancellationToken ct)
    {
        username = username.Trim();
        var user = await db.AdminUsers.AsNoTracking().SingleOrDefaultAsync(u => u.Username == username, ct);
        return AdminPassword.Verify(password, user?.PasswordHash) ? IssueToken(user!) : null;
    }

    public AccessToken IssueToken(AdminUser user)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expiresAt = now + options.Value.Lifetime;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtOptions.Issuer,
            Audience = JwtOptions.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.Name] = user.Username,
            },
            SigningCredentials = new SigningCredentials(options.Value.SigningKey, SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expiresAt);
    }
}
