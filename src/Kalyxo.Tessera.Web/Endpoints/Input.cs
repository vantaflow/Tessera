using System.Globalization;

namespace Kalyxo.Tessera.Web.Endpoints;

/// <summary>
/// Lecture des champs. Une valeur illisible ou hors bornes arrête la demande avec une réponse 400 qui nomme le champ.
/// </summary>
internal static class Input
{
    private const int MaxNumberLength = 32;

    public static string Text(string? value, string field, int maxLength)
    {
        if (value == null || value.Length > maxLength)
            throw new InvalidInputException(field, $"At most {maxLength} characters are expected.");

        return value;
    }

    /// <summary>Nombre décimal écrit en texte : signe moins, chiffres et point. Ni exposant, ni séparateur, ni espace.</summary>
    public static decimal Number(string value, string field)
    {
        var digits = value.StartsWith('-') ? value.AsSpan(1) : value;
        var point = digits.IndexOf('.');
        var isNumber = value.Length <= MaxNumberLength && digits.Length > 0
            && digits.Trim("0123456789.").IsEmpty
            && digits.LastIndexOf('.') == point && point != 0 && point != digits.Length - 1;

        if (!isNumber || !decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            || number.Scale < (point < 0 ? 0 : digits.Length - point - 1))
            throw new InvalidInputException(field, "A decimal number written as a string is expected, such as \"1000.50\".");

        return number;
    }

    public static string Write(decimal number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>Écrit un montant avec ce nombre exact de décimales. Le montant est déjà arrondi : rien n'est perdu ici.</summary>
    public static string Write(decimal number, int decimals)
    {
        // « -0.00 » n'est pas un montant
        return (number == 0 ? 0m : number).ToString("F" + decimals, CultureInfo.InvariantCulture);
    }

    public static int Between(int value, int min, int max, string field)
    {
        return value >= min && value <= max ? value : throw new InvalidInputException(field, $"A number from {min} to {max} is expected.");
    }

    public static string CountryCode(string value, string field)
    {
        return value.Length == 2 && value.All(char.IsAsciiLetterUpper)
            ? value
            : throw new InvalidInputException(field, "Two capital letters are expected.");
    }
}

/// <summary>Champ invalide : devient une réponse 400. Le message ne reprend jamais la valeur reçue.</summary>
internal sealed class InvalidInputException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
