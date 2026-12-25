using System.Globalization;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Ce que le système doit fournir. Sans ces données, le service rendrait des réponses fausses au lieu d'échouer.
/// </summary>
public static class StartupChecks
{
    public static readonly IReadOnlyList<(string Name, Func<bool> Check)> Required =
    [
        ("les données de langue (ICU)", HasLanguageData),
        ("les fuseaux horaires (paquet tzdata)", () => HasTimeZone("Africa/Dakar") && HasTimeZone("Europe/Paris")),
    ];

    /// <exception cref="InvalidOperationException">Une donnée manque ; le message la nomme.</exception>
    public static void Run(IEnumerable<(string Name, Func<bool> Check)> checks)
    {
        var missing = checks.Where(item => !item.Check()).Select(item => item.Name).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException("Tessera ne peut pas démarrer, il manque : " + string.Join(", ", missing) + ".");
    }

    // En mode invariant, « é » et « e » restent différents
    private static bool HasLanguageData()
    {
        return CultureInfo.InvariantCulture.CompareInfo.Compare("é", "e", CompareOptions.IgnoreNonSpace) == 0;
    }

    private static bool HasTimeZone(string id)
    {
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);
    }
}
