namespace Application.Common;

public static class IdentityKeys
{
    // Letters and digits only, uppercase: "INV-7" = "inv 7", "Acme SARL" = "ACME S.A.R.L."
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return normalized.Length == 0 ? null : normalized;
    }

    // Same rule as the duplicate flag (§8): normalized tax ID equal OR normalized name equal.
    public static bool IsSameVendor(string? name, string? taxId, string? otherName, string? otherTaxId)
    {
        var taxKey = Normalize(taxId);
        var nameKey = Normalize(name);
        return (taxKey is not null && taxKey == Normalize(otherTaxId))
               || (nameKey is not null && nameKey == Normalize(otherName));
    }
}