using System.Globalization;

namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>
/// Une seule écriture par adresse, pour le site comme pour la ligne de commande : sinon « Awa@Exemple.com » et
/// « awa@exemple.com » seraient deux comptes.
/// </summary>
public static class EmailAddress
{
    public const int MaxLength = 254;

    /// <returns>L'adresse en minuscules, domaine en punycode, ou null si elle ne peut pas recevoir de message.</returns>
    public static string? Normalize(string? text)
    {
        var address = (text ?? "").Trim();
        var at = address.LastIndexOf('@');
        if (address.Length > MaxLength || at is < 1 or > 64 || address.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            return null;

        var name = address.Substring(0, at);
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-/=?^_`{|}~.".Contains(c)) || name.StartsWith('.') || name.EndsWith('.') || name.Contains(".."))
            return null;

        string domain;
        try
        {
            domain = new IdnMapping { UseStd3AsciiRules = true }.GetAscii(address.Substring(at + 1));
        }
        catch (ArgumentException)
        {
            return null;
        }

        var last = domain.Substring(domain.LastIndexOf('.') + 1);
        var isDomain = domain.Contains('.') && last.Length >= 2 && !last.All(char.IsAsciiDigit);
        var result = (name + "@" + domain).ToLowerInvariant();
        return isDomain && result.Length <= MaxLength ? result : null;
    }
}
