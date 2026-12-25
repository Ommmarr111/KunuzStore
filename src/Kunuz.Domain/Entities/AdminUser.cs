using Kunuz.Domain.Common;

namespace Kunuz.Domain.Entities;

public class AdminUser
{
    public const int UsernameMaxLength = 50;
    public const int PasswordHashMaxLength = 100;

    public Guid Id { get; private set; }
    public string Username { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;

    private AdminUser() { }   // EF Core

    public static AdminUser Create(string username, string passwordHash) => new()
    {
        Username = Guard.Required(username, UsernameMaxLength, "username"),
        PasswordHash = Guard.Required(passwordHash, PasswordHashMaxLength, "passwordHash"),
    };
}
