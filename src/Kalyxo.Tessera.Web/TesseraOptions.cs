namespace Kalyxo.Tessera.Web;

/// <summary>
/// Réglages du service, lus dans l'environnement : aucun secret, aucun fichier de configuration.
/// </summary>
/// <param name="DataDirectory">Dossier de la base (TESSERA_DATA).</param>
/// <param name="Url">Adresse d'écoute (TESSERA_URL) : toujours locale, Caddy est devant.</param>
public sealed record TesseraOptions(string DataDirectory, string Url)
{
    public static TesseraOptions FromEnvironment()
    {
        return new TesseraOptions(
            Environment.GetEnvironmentVariable("TESSERA_DATA") ?? "/var/lib/tessera",
            Environment.GetEnvironmentVariable("TESSERA_URL") ?? "http://127.0.0.1:8800");
    }
}
