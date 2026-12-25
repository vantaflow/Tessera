using System.Globalization;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Gestion des clés en ligne de commande : tessera keys create &lt;nom&gt;, list, revoke &lt;numéro&gt;.
/// </summary>
public static class KeyCommands
{
    private const string Usage = "Usage : tessera keys create <nom> | list | revoke <numéro>";
    private const int MaxNameLength = 80;

    /// <param name="args">Arguments, « keys » compris.</param>
    /// <param name="options">Réglages du service.</param>
    /// <param name="isPrivileged">Vrai sous root.</param>
    /// <param name="output">Sortie des résultats.</param>
    /// <param name="error">Sortie des erreurs.</param>
    /// <returns>Code de sortie du programme.</returns>
    public static int Run(string[] args, TesseraOptions options, bool isPrivileged, TextWriter output, TextWriter error)
    {
        // Des fichiers créés par root à côté de la base empêcheraient le service d'y écrire.
        // Un autre utilisateur ordinaire, lui, ne peut pas ouvrir la base (droits 0600).
        if (isPrivileged)
            return Fail(error, "À lancer sous l'utilisateur du service : sudo -u tessera …");

        if (args is not ["keys", ..])
            return Fail(error, Usage);

        var database = new Database(options.DataDirectory);
        database.Initialize();
        var keys = new ApiKeys(database);

        switch (args)
        {
            case [_, "create", var name] when name.Trim().Length is > 0 and <= MaxNameLength && !name.Any(char.IsControl):
                output.WriteLine(keys.Create(name.Trim()));
                error.WriteLine("Notez cette clé maintenant : elle ne sera plus jamais affichée.");
                return 0;

            case [_, "list"]:
                foreach (var key in keys.List())
                {
                    var state = key.RevokedAt == null ? "active" : "révoquée le " + key.RevokedAt;
                    output.WriteLine($"{key.Id}\t{key.Prefix}…\t{key.Name}\tcréée le {key.CreatedAt}\t{state}");
                }

                return 0;

            case [_, "revoke", var text] when long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id):
                if (!keys.Revoke(id))
                    return Fail(error, $"Aucune clé active ne porte le numéro {id}.");

                output.WriteLine($"Clé {id} révoquée.");
                return 0;

            default:
                return Fail(error, Usage);
        }
    }

    private static int Fail(TextWriter error, string message)
    {
        error.WriteLine(message);
        return 2;
    }
}
