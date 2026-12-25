using System.Globalization;
using Kalyxo.Tessera.Web.Accounts;
using Microsoft.Data.Sqlite;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Gestion des clés en ligne de commande : tessera keys create &lt;nom&gt;, list, revoke &lt;numéro&gt;.
/// </summary>
public static class KeyCommands
{
    private const string Usage = "Usage : tessera keys create <nom> | list | revoke <numéro>\n        tessera " + AccountCommands.Usage;
    private const int MaxNameLength = 80;

    /// <param name="args">Arguments, « keys » compris.</param>
    /// <param name="options">Réglages du service.</param>
    /// <param name="isPrivileged">Vrai sous root.</param>
    /// <param name="output">Sortie des résultats.</param>
    /// <param name="error">Sortie des erreurs.</param>
    /// <param name="input">Clavier.</param>
    /// <returns>Code de sortie du programme.</returns>
    public static int Run(string[] args, TesseraOptions options, bool isPrivileged, TextWriter output, TextWriter error, TextReader? input = null)
    {
        // Des fichiers créés par root à côté de la base empêcheraient le service d'y écrire.
        // Un autre utilisateur ordinaire, lui, ne peut pas ouvrir la base (droits 0600).
        if (isPrivileged)
            return Fail(error, "À lancer sous l'utilisateur du service : sudo -u tessera …");

        if (args is not ["keys" or "accounts", ..])
            return Fail(error, Usage);

        try
        {
            var database = new Database(options.DataDirectory);
            database.Initialize();
            if (args[0] == "keys")
                return Execute(args, new ApiKeys(database), output, error);

            var problem = AccountCommands.Execute(args, new AccountStore(database, TimeProvider.System), options, input ?? TextReader.Null, output);
            return problem == null ? 0 : Fail(error, problem);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or SqliteException)
        {
            return Fail(error, $"La base de {options.DataDirectory} ne s'ouvre pas. À lancer sous l'utilisateur du service : sudo -u tessera …");
        }
    }

    private static int Execute(string[] args, ApiKeys keys, TextWriter output, TextWriter error)
    {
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
                    output.WriteLine($"{key.Id}\t{key.Prefix}…\t{key.Name}\t{(key.AccountId is { } account ? "compte " + account : "interne")}\tcréée le {key.CreatedAt}\t{state}");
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
