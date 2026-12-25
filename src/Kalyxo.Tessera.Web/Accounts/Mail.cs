using System.Net.Http.Headers;

namespace Kalyxo.Tessera.Web.Accounts;

public sealed record MailMessage(string To, string Subject, string Html, string Text);

public interface IMailSender
{
    bool IsConfigured { get; }

    /// <returns>Code HTTP du fournisseur : 2xx si le message est accepté.</returns>
    Task<int> Send(MailMessage message, string id, CancellationToken stop);
}

/// <summary>Envoi par Resend. Seul le code de sa réponse sort d'ici : son texte peut citer l'adresse.</summary>
public sealed class ResendSender(TesseraOptions options) : IMailSender, IDisposable
{
    private readonly HttpClient _client = new() { Timeout = TimeSpan.FromSeconds(15) };

    public bool IsConfigured => !string.IsNullOrEmpty(options.MailKey);

    public async Task<int> Send(MailMessage message, string id, CancellationToken stop)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, options.MailUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.MailKey);
        request.Headers.Add("Idempotency-Key", id);          // un nouvel essai n'envoie pas deux messages
        request.Content = JsonContent.Create(new { from = options.MailFrom, to = new[] { message.To }, subject = message.Subject, html = message.Html, text = message.Text });
        using var response = await _client.SendAsync(request, stop);
        return (int)response.StatusCode;
    }

    public void Dispose() => _client.Dispose();
}

/// <summary>
/// Envoie les liens après la réponse à la page : ni le texte, ni la durée de cette réponse ne disent si l'adresse a un compte.
/// </summary>
public sealed partial class LinkMailer(AccountStore accounts, IMailSender sender, TesseraOptions options, ILogger<LinkMailer> logger) : BackgroundService
{
    public const int PerDay = 100;
    public const int ReservedForAccounts = 30;

    /// <summary>En plus, pour les appareils déjà connectés : des inconnus ne peuvent pas les priver de lien.</summary>
    public const int ReservedForDevices = 50;

    private readonly System.Threading.Channels.Channel<(string Email, bool French, bool IsKnownDevice)> _queue =
        System.Threading.Channels.Channel.CreateBounded<(string, bool, bool)>(200);

    /// <summary>
    /// Faux si l'envoi n'est pas réglé. Un envoi raté ou la limite du jour ne se disent pas : inscriptions fermées, seul un compte existant
    /// en déclenche un, et l'écran révélerait donc ce compte. Il va au journal, que la surveillance lit.
    /// </summary>
    public bool IsAvailable => sender.IsConfigured;

    /// <summary>Faux aussi quand la part du jour des nouveaux est épuisée : autant le dire avant.</summary>
    public bool AcceptsSignups => options.SignupsOpen && accounts.MailsToday() < PerDay - ReservedForAccounts;

    /// <returns>Faux si la file est pleine.</returns>
    public bool Enqueue(string email, bool french, bool isKnownDevice) => _queue.Writer.TryWrite((email, french, isKnownDevice));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (email, french, isKnownDevice) in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await Handle(email, french, isKnownDevice, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                LogFailure(logger, exception.GetType().Name);
            }
        }
    }

    private async Task Handle(string email, bool french, bool isKnownDevice, CancellationToken stop)
    {
        var isKnown = accounts.Find(email) != null;
        if ((!isKnown && !options.SignupsOpen) || !HasBudget(isKnown, isKnown && isKnownDevice))
            return;

        // Le compte peut avoir été supprimé à l'instant : son adresse ne doit pas revenir dans la base
        if (accounts.CreateLink(email, options.SignupsOpen) is not { } token)
            return;

        var link = $"{options.PublicUrl}/compte/connexion?lang={(french ? "fr" : "en")}&jeton={token}";
        var message = AccountMail.Link(email, link, french);
        var id = Guid.NewGuid().ToString();
        var attempt = 0;
        while (true)
        {
            attempt++;
            var status = await TrySend(message, id, stop);
            if (status is >= 200 and < 300)
            {
                LogSent(logger);
                return;
            }

            // Une adresse refusée (4xx) n'est pas une panne, sauf clé refusée ou débit dépassé
            var isOutage = status is 401 or 403 or 429 or >= 500;
            if (!isOutage || attempt == 3)
            {
                LogFailure(logger, status.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(attempt * 2), stop);
        }
    }

    // Une coupure d'une seconde se réessaie comme une panne du fournisseur
    private async Task<int> TrySend(MailMessage message, string id, CancellationToken stop)
    {
        try
        {
            return await sender.Send(message, id, stop);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is OperationCanceledException && !stop.IsCancellationRequested))
        {
            return StatusCodes.Status503ServiceUnavailable;
        }
    }

    // Une part du jour reste aux comptes existants : des inconnus ne peuvent pas empêcher un client de se connecter
    private bool HasBudget(bool isKnown, bool isKnownDevice)
    {
        var limit = isKnown ? PerDay : PerDay - ReservedForAccounts;
        if (accounts.TakeMail(isKnownDevice ? PerDay + ReservedForDevices : limit))
            return true;

        LogBudget(logger);
        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Lien de connexion envoyé")]
    private static partial void LogSent(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Lien de connexion non envoyé : {Reason}")]
    private static partial void LogFailure(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Limite d'envois du jour atteinte")]
    private static partial void LogBudget(ILogger logger);
}

public static class AccountMail
{
    public static MailMessage Link(string to, string link, bool french)
    {
        var (subject, text, button, warning) = french
            ? ("Votre lien de connexion à Tessera", "Il est valable 15 minutes et ne sert qu’une fois.", "Se connecter à Tessera",
                "Vous n’avez rien demandé ? Ignorez ce message : personne ne peut se connecter sans ce lien.")
            : ("Your Tessera sign-in link", "It is valid for 15 minutes and works once.", "Sign in to Tessera",
                "You did not ask for it? Ignore this message: no one can sign in without this link.");
        var by = french ? "par Kalyxo" : "by Kalyxo";
        var html = $"""
            <!doctype html><html lang="{(french ? "fr" : "en")}"><body style="margin:0;padding:32px 16px;background:#F1EEE6;font:16px/1.6 Arial,Helvetica,sans-serif;color:#3A3D47">
            <div style="max-width:34rem;margin:0 auto;padding:36px;background:#ffffff;border-radius:6px">
            <p style="margin:0 0 20px;font-size:18px;font-weight:bold;color:#131419">Tessera <span style="font-size:14px;font-weight:normal;color:#8A6516">{by}</span></p>
            <h1 style="margin:0 0 12px;font-size:25px;line-height:1.2;color:#131419">{subject}</h1>
            <p style="margin:0 0 24px">{text}</p>
            <p style="margin:0 0 24px"><a href="{Layout.Encode(link)}" style="display:inline-block;padding:13px 22px;background:#131419;border-radius:4px;color:#ffffff;font-weight:bold;text-decoration:none">{button}</a></p>
            <p style="margin:0;font-size:15px;color:#5B5D68">{warning}</p>
            </div></body></html>
            """;
        return new MailMessage(to, subject, html, $"{subject}\n\n{text}\n\n{link}\n\n{warning}\n");
    }
}
