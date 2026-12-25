using System.Globalization;

namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>Gestion des comptes sur le serveur : tessera accounts create, list, set-limit, link, delete, end-sessions.</summary>
public static class AccountCommands
{
    public const string Usage = "accounts create (l'adresse est lue au clavier) | list | set-limit <numéro> <appels par mois, 0 pour suspendre> | link <numéro> | delete <numéro> | end-sessions";

    /// <returns>Message d'erreur, ou null.</returns>
    public static string? Execute(string[] args, AccountStore accounts, TesseraOptions options, TextReader input, TextWriter output)
    {
        switch (args)
        {
            // L'adresse n'est pas un argument : sudo écrit chaque commande dans le journal du serveur
            case [_, "create"]:
                output.WriteLine("Adresse e-mail du client :");
                if (EmailAddress.Normalize(input.ReadLine()) is not { } address)
                    return "Cette adresse e-mail n'est pas valable.";

                if (accounts.Create(address) is not { } created)
                    return "Cette adresse a déjà un compte.";

                output.WriteLine($"Compte {created.Id} créé, {created.MonthlyLimit} appels par mois.");
                return null;

            case [_, "list"]:
                foreach (var (account, calls) in accounts.List())
                    output.WriteLine($"{account.Id}\t{account.Email}\t{calls} / {account.MonthlyLimit} ce mois-ci\tcréé le {account.CreatedAt}");

                return null;

            case [_, "set-limit", var id, var limit] when Number(id) is { } account && Number(limit) is { } calls:
                return Done(accounts.SetLimit(account, calls), $"Compte {account} : {calls} appels par mois.", account, output);

            case [_, "link", var id] when Number(id) is { } account:
                if (accounts.Find(account) is not { } found)
                    return Missing(account);

                // Secours quand les e-mails ne partent pas
                output.WriteLine($"{options.PublicUrl}/compte/connexion?jeton={accounts.CreateLink(found.Email)}");
                return null;

            case [_, "delete", var id] when Number(id) is { } account:
                return Done(accounts.Delete(account), $"Compte {account} supprimé.", account, output);

            case [_, "end-sessions"]:
                accounts.EndSessions(null);
                output.WriteLine("Toutes les sessions sont fermées.");
                return null;

            default:
                return "Usage : tessera " + Usage;
        }
    }

    private static string? Done(bool isDone, string message, long id, TextWriter output)
    {
        if (!isDone)
            return Missing(id);

        output.WriteLine(message);
        return null;
    }

    private static string Missing(long id) => $"Aucun compte ne porte le numéro {id}.";

    private static long? Number(string text) => long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
