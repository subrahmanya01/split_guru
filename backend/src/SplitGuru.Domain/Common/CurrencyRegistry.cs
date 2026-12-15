using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Domain.Common;

/// <summary>
/// Currency metadata and formatting helpers. Monetary amounts are stored as integer minor units
/// (e.g. paise for INR, cents for USD) to avoid binary floating-point rounding errors.
/// </summary>
public static class CurrencyRegistry
{
    private static readonly Dictionary<string, (string Symbol, int DecimalDigits, string Name)> Supported =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["INR"] = ("₹", 2, "Indian Rupee"),
            ["USD"] = ("$", 2, "US Dollar"),
            ["EUR"] = ("€", 2, "Euro"),
            ["GBP"] = ("£", 2, "British Pound"),
            ["AUD"] = ("A$", 2, "Australian Dollar"),
            ["CAD"] = ("C$", 2, "Canadian Dollar"),
            ["SGD"] = ("S$", 2, "Singapore Dollar"),
            ["AED"] = ("AED", 2, "UAE Dirham"),
            ["JPY"] = ("¥", 0, "Japanese Yen")
        };

    public static string Normalize(string? currency)
    {
        var code = string.IsNullOrWhiteSpace(currency) ? "INR" : currency.Trim().ToUpperInvariant();
        if (!Supported.ContainsKey(code))
        {
            throw new ValidationDomainException($"Unsupported currency code '{code}'. Supported currencies: {string.Join(", ", Supported.Keys)}.", "invalid_currency");
        }
        return code;
    }

    public static int GetDecimalDigits(string currency)
    {
        var normalized = Normalize(currency);
        return Supported[normalized].DecimalDigits;
    }

    public static string GetSymbol(string currency)
    {
        var normalized = Normalize(currency);
        return Supported[normalized].Symbol;
    }

    public static IReadOnlyCollection<string> SupportedCodes => Supported.Keys;
}
