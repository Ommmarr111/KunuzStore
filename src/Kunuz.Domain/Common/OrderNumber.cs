using System.Globalization;

namespace Kunuz.Domain.Common;

/// <summary>Converts between the integer order key and its public form, e.g. 1001 and "KZ-1001".</summary>
public static class OrderNumber
{
    private const string Prefix = "KZ-";

    public static string Format(int id) => Prefix + id.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Case-insensitive. Returns false for anything malformed, so callers can answer 404
    /// exactly as they do for a well-formed number that does not exist.
    /// </summary>
    public static bool TryParse(string? value, out int id)
    {
        id = 0;
        return value is not null
            && value.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            && value.Length > Prefix.Length
            && value[Prefix.Length] != '0'
            && int.TryParse(value.AsSpan(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }
}
