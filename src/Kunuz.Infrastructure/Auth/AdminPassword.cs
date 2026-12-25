using System.Text;

namespace Kunuz.Infrastructure.Auth;

internal static class AdminPassword
{
    public const int MinLength = 12;
    public const int MaxBytes = 72;   // bcrypt ignores everything after this
    private const int WorkFactor = 12;

    // Checked when the username is unknown, so both failures take the same time.
    private static readonly Lazy<string> DummyHash = new(() => Hash(Guid.NewGuid().ToString()));

    public static bool FitsBcrypt(string password) => Encoding.UTF8.GetByteCount(password) <= MaxBytes;

    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public static bool Verify(string password, string? hash)
    {
        var fits = FitsBcrypt(password);
        var matches = BCrypt.Net.BCrypt.Verify(fits ? password : "", hash ?? DummyHash.Value);
        return fits && matches && hash is not null;
    }
}
