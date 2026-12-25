namespace Kalyxo.Tessera.Web;

/// <summary>
/// Réglages du service, lus dans l'environnement. Le seul secret, la clé d'envoi des e-mails, n'est pas public : il ne
/// peut pas sortir dans un journal avec le reste.
/// </summary>
/// <param name="DataDirectory">Dossier de la base (TESSERA_DATA).</param>
/// <param name="Url">Adresse d'écoute (TESSERA_URL) : toujours locale, Caddy est devant.</param>
public sealed record TesseraOptions(string DataDirectory, string Url)
{
    /// <summary>Adresse vue des clients (TESSERA_PUBLIC_URL), sans barre finale : liens des e-mails et origine des formulaires.</summary>
    public string PublicUrl { get; init; } = Layout.Api;

    /// <summary>Vrai si n'importe qui peut créer un compte (TESSERA_INSCRIPTIONS=ouvertes).</summary>
    public bool SignupsOpen { get; init; }

    /// <summary>Expéditeur des e-mails (TESSERA_MAIL_FROM).</summary>
    public string MailFrom { get; init; } = $"Tessera <{Layout.Mail}>";

    /// <summary>Adresse du service d'envoi (TESSERA_MAIL_URL) : remplacée par une doublure dans les essais.</summary>
    public string MailUrl { get; init; } = "https://api.resend.com/emails";

    internal string? MailKey { get; init; }

    public static TesseraOptions FromEnvironment()
    {
        var defaults = new TesseraOptions(Read("TESSERA_DATA") ?? "/var/lib/tessera", Read("TESSERA_URL") ?? "http://127.0.0.1:8800");
        return defaults with
        {
            PublicUrl = Read("TESSERA_PUBLIC_URL")?.TrimEnd('/') ?? defaults.PublicUrl,
            SignupsOpen = Read("TESSERA_INSCRIPTIONS") == "ouvertes",
            MailFrom = Read("TESSERA_MAIL_FROM") ?? defaults.MailFrom,
            MailUrl = Read("TESSERA_MAIL_URL") ?? defaults.MailUrl,
            MailKey = Read("RESEND_API_KEY")
        };
    }

    private static string? Read(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
