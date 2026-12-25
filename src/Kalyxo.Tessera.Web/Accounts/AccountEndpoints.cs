namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>
/// Espace client. Ouvrir une adresse ne change jamais rien : tout changement vient d'un formulaire de ces pages.
/// </summary>
public static class AccountEndpoints
{
    public const int MaxKeyName = 80;

    private const string Cookie = "__Host-tessera";
    private const string DeviceCookie = "__Host-tessera-appareil";
    private const long MaxFormSize = 4096;
    private static readonly TimeSpan DeviceLifetime = TimeSpan.FromDays(365);

    public static void AddAccounts(this IServiceCollection services)
    {
        services.AddSingleton<AccountStore>();
        services.AddSingleton<RequestLimits>();
        services.AddSingleton<IMailSender, ResendSender>();
        services.AddSingleton<LinkMailer>();
        services.AddHostedService(provider => provider.GetRequiredService<LinkMailer>());
        services.AddHostedService<AccountCleaner>();
    }

    /// <summary>
    /// Refuse un formulaire venu d'un autre site. Le navigateur dit lui-même d'où il vient ; l'API, appelée par des
    /// serveurs, n'est pas concernée.
    /// </summary>
    public static void UseAccountForms(this WebApplication app)
    {
        var origin = app.Services.GetRequiredService<TesseraOptions>().PublicUrl;
        app.Use(async (context, next) =>
        {
            if (AccountPages.Owns(context) && HttpMethods.IsPost(context.Request.Method))
            {
                var status = Check(context.Request, origin);
                if (status != StatusCodes.Status200OK)
                {
                    await AccountPages.Error(context, status).ExecuteAsync(context);
                    return;
                }
            }

            await next(context);
        });
    }

    private static int Check(HttpRequest request, string origin)
    {
        if (request.Headers.Origin.ToString() != origin)
            return StatusCodes.Status403Forbidden;

        // Pas de « multipart » : aucun de ces formulaires n'envoie de fichier
        if (request.ContentType?.Split(';')[0].Trim().Equals("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) != true)
            return StatusCodes.Status415UnsupportedMediaType;

        return request.ContentLength is null or > MaxFormSize ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status200OK;
    }

    public static void MapAccounts(this WebApplication app)
    {
        var pages = app.MapGroup(AccountPages.Root).ExcludeFromDescription();
        pages.MapGet("", Home);
        pages.MapGet("/donnees", (HttpContext context) => Show(context, view => (view.Title("Vos données", "Your data"), view.Privacy())));
        pages.MapPost("/lien", AskLink);
        pages.MapGet("/connexion", OpenLink);
        pages.MapPost("/connexion", SignIn);
        pages.MapPost("/deconnexion", SignOut);
        pages.MapPost("/cles", CreateKey);
        pages.MapGet("/cles/{id:long}/revoquer", AskRevoke);
        pages.MapPost("/cles/{id:long}/revoquer", Revoke);
        pages.MapGet("/supprimer", AskDelete);
        pages.MapPost("/supprimer", Delete);
    }

    private static IResult Show(HttpContext context, Func<AccountPages, (string Title, string Body)> write, int status = StatusCodes.Status200OK)
    {
        var view = AccountPages.For(context);
        var (title, body) = write(view);
        return view.Page(context, title, body, status);
    }

    private static Account? Current(HttpContext context, AccountStore accounts) => accounts.FindBySession(context.Request.Cookies[Cookie]);

    private static IResult ToHome(HttpContext context)
    {
        // 303 : recharger la page suivante ne renvoie pas le formulaire
        context.Response.Headers.Location = AccountPages.For(context).Url();
        return Results.StatusCode(StatusCodes.Status303SeeOther);
    }

    private static IResult Home(HttpContext context, AccountStore accounts, ApiKeys keys, LinkMailer mailer, TimeProvider clock)
    {
        var account = Current(context, accounts);
        return account == null
            ? Show(context, view => (view.Title("Se connecter", "Sign in"), view.Login(mailer.AcceptsSignups)))
            : Account(context, account, accounts, keys, clock);
    }

    private static IResult Account(HttpContext context, Account account, AccountStore accounts, ApiKeys keys, TimeProvider clock,
        Func<AccountPages, string>? error = null, string typed = "")
    {
        return Show(context, view => (view.Title("Mon compte", "My account"),
                view.Home(account, accounts.Calls(account.Id), keys.List(account.Id), clock.GetUtcNow(), error?.Invoke(view) ?? "", typed)),
            error == null ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> AskLink(HttpContext context, AccountStore accounts, LinkMailer mailer, RequestLimits limits)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var typed = form["email"].ToString();
        var email = EmailAddress.Normalize(typed);
        if (email == null)
            return Show(context, view => (view.Title("Se connecter", "Sign in"), view.Login(mailer.AcceptsSignups, typed, view.WrongEmail)), StatusCodes.Status400BadRequest);

        if (!mailer.IsAvailable)
            return Show(context, view => (view.Title("Connexion indisponible", "Sign-in unavailable"), view.Unavailable()), StatusCodes.Status503ServiceUnavailable);

        var isKnownDevice = accounts.IsKnownDevice(context.Request.Cookies[DeviceCookie], email);
        if (!limits.Allow(email, RequestLimits.OriginOf(context), isKnownDevice))
            return Show(context, view => (view.Title("Trop de demandes", "Too many requests"), view.TooManyRequests()), StatusCodes.Status429TooManyRequests);

        // Rien ici ne dépend de l'existence du compte : la suite se passe dans la file
        return mailer.Enqueue(email, Layout.IsFrench(context.Request), isKnownDevice)
            ? Show(context, view => (view.Title("Lien envoyé", "Link sent"), view.LinkSent(email)))
            : Show(context, view => (view.Title("Connexion indisponible", "Sign-in unavailable"), view.Unavailable()), StatusCodes.Status503ServiceUnavailable);
    }

    // Lien envoyé avant la fermeture des inscriptions, à une adresse sans compte
    private static bool IsClosedFor(string? email, AccountStore accounts, TesseraOptions options)
    {
        return email != null && !options.SignupsOpen && accounts.Find(email) == null;
    }

    private static IResult Closed(HttpContext context)
    {
        return Show(context, view => (view.Title("Inscriptions fermées", "Sign-ups closed"), view.Login(false)), StatusCodes.Status403Forbidden);
    }

    private static IResult OpenLink(HttpContext context, AccountStore accounts, TesseraOptions options)
    {
        var token = context.Request.Query["jeton"].ToString();
        var email = accounts.PeekLink(token);
        if (IsClosedFor(email, accounts, options))
            return Closed(context);

        return email == null
            ? Show(context, view => (view.Title("Lien expiré", "Link expired"), view.LinkOver()), StatusCodes.Status410Gone)
            : Show(context, view => (view.Title("Se connecter", "Sign in"), view.Confirm(email, token)));
    }

    private static async Task<IResult> SignIn(HttpContext context, AccountStore accounts, TesseraOptions options)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        if (IsClosedFor(accounts.PeekLink(form["jeton"]), accounts, options))
            return Closed(context);

        var session = accounts.UseLink(form["jeton"], options.SignupsOpen);
        if (session == null)
            return Show(context, view => (view.Title("Lien expiré", "Link expired"), view.LinkOver()), StatusCodes.Status410Gone);

        context.Response.Cookies.Append(Cookie, session, CookieOptions(AccountStore.SessionLifetime));
        context.Response.Cookies.Append(DeviceCookie, accounts.DeviceProof(accounts.FindBySession(session)!.Email), CookieOptions(DeviceLifetime));
        return ToHome(context);
    }

    private static async Task<IResult> SignOut(HttpContext context, AccountStore accounts)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        if (Current(context, accounts) is { } account)
        {
            if (form["partout"] == "1")
                accounts.EndSessions(account.Id);
            else
                accounts.EndSession(context.Request.Cookies[Cookie]!);
        }

        context.Response.Cookies.Delete(Cookie, CookieOptions(null));
        return ToHome(context);
    }

    private static async Task<IResult> CreateKey(HttpContext context, AccountStore accounts, ApiKeys keys, TimeProvider clock)
    {
        if (Current(context, accounts) is not { } account)
            return ToHome(context);

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var name = form["nom"].ToString().Trim();
        if (name.Length is 0 or > MaxKeyName || name.Any(char.IsControl) || form["formulaire"].ToString().Length != AccountStore.NewToken().Length)
            return Account(context, account, accounts, keys, clock, view => view.WrongKeyName, name);

        // Le numéro du formulaire est lié au compte : celui d'un autre n'y change rien
        var (result, key) = keys.CreateFor(account.Id, name, account.Id + ":" + form["formulaire"], clock.GetUtcNow());
        return result switch
        {
            KeyCreation.Created => Show(context, view => (view.Title("Clé créée", "Key created"), view.NewKey(name, key!))),
            KeyCreation.AlreadyCreated => Show(context, view => (view.Title("Clé déjà créée", "Key already created"), view.KeyAlreadyCreated()), StatusCodes.Status409Conflict),
            _ => Account(context, account, accounts, keys, clock, view => view.Problem(result), name)
        };
    }

    private static IResult AskRevoke(HttpContext context, long id, AccountStore accounts, ApiKeys keys)
    {
        if (Current(context, accounts) is not { } account)
            return ToHome(context);

        var key = keys.List(account.Id).FirstOrDefault(key => key.Id == id && key.RevokedAt == null);
        return key == null
            ? AccountPages.Error(context, StatusCodes.Status404NotFound)
            : Show(context, view => (view.Title("Révoquer une clé", "Revoke a key"), view.Revoke(key)));
    }

    private static IResult Revoke(HttpContext context, long id, AccountStore accounts, ApiKeys keys)
    {
        if (Current(context, accounts) is { } account && !keys.Revoke(id, account.Id))
            return AccountPages.Error(context, StatusCodes.Status404NotFound);

        return ToHome(context);
    }

    private static IResult AskDelete(HttpContext context, AccountStore accounts, ApiKeys keys)
    {
        return Current(context, accounts) is { } account
            ? Show(context, view => (view.Title("Supprimer mon compte", "Delete my account"), view.Delete(ActiveKeys(keys, account))))
            : ToHome(context);
    }

    private static async Task<IResult> Delete(HttpContext context, AccountStore accounts, ApiKeys keys)
    {
        if (Current(context, accounts) is not { } account)
            return ToHome(context);

        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        if (EmailAddress.Normalize(form["email"]) != account.Email)
            return Show(context, view => (view.Title("Supprimer mon compte", "Delete my account"), view.Delete(ActiveKeys(keys, account), view.WrongConfirmation)), StatusCodes.Status400BadRequest);

        accounts.Delete(account.Id);
        context.Response.Cookies.Delete(Cookie, CookieOptions(null));
        context.Response.Cookies.Delete(DeviceCookie, CookieOptions(null));
        return Show(context, view => (view.Title("Compte supprimé", "Account deleted"), view.Deleted()));
    }

    private static int ActiveKeys(ApiKeys keys, Account account) => keys.List(account.Id).Count(key => key.RevokedAt == null);

    private static CookieOptions CookieOptions(TimeSpan? lifetime) => new()
    {
        Path = "/", Secure = true, HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true, MaxAge = lifetime
    };
}
