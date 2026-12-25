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
public sealed partial class LinkMailer(AccountStore accounts, IMailSender sender, TesseraOptions options, TimeProvider clock, ILogger<LinkMailer> logger) : BackgroundService
{
    public const int PerDay = 100;
    public const int ReservedForAccounts = 30;

    private static readonly TimeSpan OutageMemory = TimeSpan.FromMinutes(5);

    private readonly System.Threading.Channels.Channel<(string Email, bool French)> _queue =
        System.Threading.Channels.Channel.CreateBounded<(string, bool)>(200);
    private DateOnly _day;
    private int _sentToday;
    private DateTimeOffset? _failedAt;

    /// <summary>Faux si personne ne peut recevoir de lien : le dire à tous ne révèle rien.</summary>
    public bool IsAvailable => sender.IsConfigured && !(_failedAt is { } failed && clock.GetUtcNow() - failed < OutageMemory);

    /// <returns>Faux si la file est pleine.</returns>
    public bool Enqueue(string email, bool french) => _queue.Writer.TryWrite((email, french));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (email, french) in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await Handle(email, french, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                _failedAt = clock.GetUtcNow();
                LogFailure(logger, exception.GetType().Name);
            }
        }
    }

    private async Task Handle(string email, bool french, CancellationToken stop)
    {
        var isKnown = accounts.Find(email) != null;
        if ((!isKnown && !options.SignupsOpen) || !HasBudget(isKnown))
            return;

        var link = $"{options.PublicUrl}/compte/connexion?lang={(french ? "fr" : "en")}&jeton={accounts.CreateLink(email)}";
        var message = AccountMail.Link(email, link, french);
        var id = Guid.NewGuid().ToString();
        var attempt = 0;
        while (true)
        {
            attempt++;
            var status = await sender.Send(message, id, stop);
            if (status is >= 200 and < 300)
            {
                _failedAt = null;
                LogSent(logger);
                return;
            }

            // Une adresse refusée (4xx) n'est pas une panne, sauf clé refusée ou débit dépassé
            var isOutage = status is 401 or 403 or 429 or >= 500;
            if (!isOutage || attempt == 3)
            {
                if (isOutage)
                    _failedAt = clock.GetUtcNow();
                LogFailure(logger, status.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(attempt * 2), stop);
        }
    }

    // Une part du jour reste aux comptes existants : des inconnus ne peuvent pas empêcher un client de se connecter
    private bool HasBudget(bool isKnown)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (today != _day)
            (_day, _sentToday) = (today, 0);

        if (_sentToday >= (isKnown ? PerDay : PerDay - ReservedForAccounts))
        {
            LogBudget(logger);
            return false;
        }

        _sentToday++;
        return true;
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
