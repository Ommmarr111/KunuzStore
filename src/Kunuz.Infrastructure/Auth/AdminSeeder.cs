using Kunuz.Domain.Entities;
using Kunuz.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kunuz.Infrastructure.Auth;

/// <summary>
/// Creates the configured admin on startup if that username does not exist yet.
/// It never changes an existing admin, so restarting cannot reset a password.
/// </summary>
public sealed class AdminSeeder(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<AdminSeeder> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        var username = configuration["ADMIN_USERNAME"]?.Trim();
        var password = configuration["ADMIN_PASSWORD"];
        if (string.IsNullOrEmpty(username))
        {
            logger.LogInformation("ADMIN_USERNAME is not set; skipping admin seeding");
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KunuzDbContext>();
        if (await db.AdminUsers.AnyAsync(u => u.Username == username, ct)) return;

        if (string.IsNullOrWhiteSpace(password) || password.Length < AdminPassword.MinLength
            || !AdminPassword.FitsBcrypt(password))
            throw new InvalidOperationException(
                $"ADMIN_PASSWORD must be at least {AdminPassword.MinLength} characters and at most "
                + $"{AdminPassword.MaxBytes} bytes to create the admin '{username}'.");

        db.AdminUsers.Add(AdminUser.Create(username, AdminPassword.Hash(password)));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Created admin user {Username}", username);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
