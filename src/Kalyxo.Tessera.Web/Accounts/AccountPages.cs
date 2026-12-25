using System.Globalization;
using System.Text;

namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>Écrans de l'espace client, en français et en anglais, sans script.</summary>
public sealed class AccountPages(bool french)
{
    public const string Root = "/compte";

    private string Lang => french ? "?lang=fr" : "?lang=en";

    private string T(string inFrench, string inEnglish) => french ? inFrench : inEnglish;

    private static string E(string text) => Layout.Encode(text);

    public static bool Owns(HttpContext context) => context.Request.Path.StartsWithSegments(Root);

    public static AccountPages For(HttpContext context) => new(Layout.IsFrench(context.Request));

    public string Title(string inFrench, string inEnglish) => T(inFrench, inEnglish);

    public string Url(string path = "") => Root + path + Lang;

    public IResult Page(HttpContext context, string title, string body, int status = StatusCodes.Status200OK)
    {
        context.Response.Headers.CacheControl = "no-store";
        var path = context.Request.Path.Value!;
        // Une page née d'un formulaire n'a pas d'adresse propre : changer de langue ramène à l'accueil du compte
        var address = HttpMethods.IsGet(context.Request.Method) && path != Root + "/connexion" ? E(path) : Root;
        var head = new PageHead(french, Section.Account, title + " · Tessera", address + "?lang=fr", address + "?lang=en");
        return Layout.Html(context, head, body, status, hasForms: true);
    }

    private static string State(string title, string lead, string rest)
    {
        return $"<main class=\"w\" id=\"content\"><div class=\"state\"><h1>{title}</h1><p class=\"lead\">{lead}</p>{rest}</div></main>";
    }

    private static string Button(string label, string style = "main") => $"<button class=\"btn {style}\">{label}</button>";

    private static string LinkButton(string url, string label, string style = "") => $"<a class=\"btn{style}\" href=\"{url}\">{label}</a>";

    public string Login(bool signupsOpen, string email = "", string error = "")
    {
        var lead = signupsOpen
            ? T("Donnez votre adresse : vous recevrez un lien de connexion. Il n’y a pas de mot de passe.", "Give your address: you will receive a sign-in link. There is no password.")
            : T("Les nouvelles inscriptions ne sont pas ouvertes. Si vous avez déjà un compte, donnez votre adresse.", "New sign-ups are not open. If you already have an account, give your address.");
        var hint = signupsOpen
            ? T($"Première visite ? Le même lien crée votre compte, avec {Number(AccountStore.DefaultMonthlyLimit)} appels par mois.", $"First visit? The same link creates your account, with {Number(AccountStore.DefaultMonthlyLimit)} calls a month.")
              + $" <a href=\"{Url("/donnees")}\">" + T("Ce que nous gardons", "What we keep") + "</a>."
            : T("Vous voulez essayer l’API ? Écrivez à ", "Would you like to try the API? Write to ") + $"<a href=\"mailto:{Layout.Mail}\">{Layout.Mail}</a>.";
        var isWrong = error.Length > 0;
        return State(T("Se connecter", "Sign in"), lead,
            $"<form class=\"form\" method=\"post\" action=\"{Url("/lien")}\" novalidate><label for=\"email\">{T("Adresse e-mail", "Email address")}</label>"
            + $"<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"email\" maxlength=\"254\" required value=\"{E(email)}\"{(isWrong ? " aria-invalid=\"true\" aria-describedby=\"error\"" : "")}>"
            + (isWrong ? $"<p class=\"err\" id=\"error\">{error}</p>" : "")
            + $"<div class=\"actions\">{Button(T("Recevoir un lien", "Send me a link"))}</div></form><p class=\"hint\">{hint}</p>");
    }

    public string WrongEmail => T("Cette adresse n’est pas complète. Exemple : awa@exemple.com", "This address is not complete. Example: awa@example.com");

    public string LinkSent(string email)
    {
        return State(T("Regardez vos e-mails", "Check your email"),
            T($"Si <strong>{E(email)}</strong> peut se connecter, un lien vient de partir. Il est valable 15 minutes et ne sert qu’une fois.",
              $"If <strong>{E(email)}</strong> can sign in, a link is on its way. It is valid for 15 minutes and works once."),
            "<p class=\"hint\">" + T("Rien après 5 minutes ? Regardez dans les indésirables, puis ", "Nothing after 5 minutes? Look in your spam folder, then ")
            + $"<a href=\"{Url()}\">" + T("demandez un autre lien", "ask for another link") + "</a>. " + T("Toujours rien ? ", "Still nothing? ") + $"<a href=\"mailto:{Layout.Mail}\">" + T("Écrivez-nous", "Write to us") + "</a>.</p>");
    }

    public string TooManyRequests() => State(T("Trop de demandes", "Too many requests"),
        T("Si vous avez reçu un lien, utilisez-le. Sinon, réessayez plus tard, ou écrivez-nous.", "If you received a link, use it. Otherwise, try again later, or write to us."),
        "<div class=\"actions\">" + LinkButton("mailto:" + Layout.Mail, T("Nous écrire", "Write to us")) + "</div>");

    public string Unavailable() => State(T("La connexion est indisponible", "Sign-in is unavailable"),
        T("Nous ne pouvons pas envoyer d’e-mails en ce moment. Vos clés continuent de fonctionner.", "We cannot send emails right now. Your keys still work."),
        "<div class=\"actions\">" + LinkButton(Url(), T("Réessayer", "Try again"), " main") + LinkButton("mailto:" + Layout.Mail, T("Nous écrire", "Write to us")) + "</div>");

    public string Confirm(string email, string token) => State(T("Se connecter à Tessera", "Sign in to Tessera"),
        T($"Vous allez ouvrir le compte de <strong>{E(email)}</strong>.", $"You are about to open the account of <strong>{E(email)}</strong>."),
        $"<form method=\"post\" action=\"{Url("/connexion")}\"><input type=\"hidden\" name=\"jeton\" value=\"{E(token)}\"><div class=\"actions\">{Button(T("Me connecter", "Sign in"))}</div></form>"
        + "<p class=\"hint\">" + T("Ce n’est pas votre adresse ? Fermez cette page.", "Not your address? Close this page.") + "</p>");

    public string LinkOver() => State(T("Ce lien ne marche plus", "This link no longer works"),
        T("Il a plus de 15 minutes, ou il a déjà servi.", "It is more than 15 minutes old, or it has already been used."),
        "<div class=\"actions\">" + LinkButton(Url(), T("Demander un autre lien", "Ask for another link"), " main") + "</div>");

    public string Home(Account account, long calls, IReadOnlyList<ApiKey> keys, DateTimeOffset now, string error = "", string typed = "")
    {
        var active = keys.Count(key => key.RevokedAt == null);
        var html = new StringBuilder("<main class=\"w\" id=\"content\"><div class=\"account\"><h1>").Append(T("Mon compte", "My account"))
            .Append("</h1><p class=\"who\">").Append(E(account.Email)).Append("</p><section class=\"block\"><h2>").Append(T("Ce mois-ci", "This month"))
            .Append("</h2>").Append(Usage(account, calls, now)).Append("</section><section class=\"block\"><h2>").Append(T("Clés d’accès", "Access keys")).Append("</h2>");
        if (keys.Count == 0)
        {
            html.Append("<p>").Append(T("Vous n’avez pas encore de clé. Créez-en une pour faire votre premier appel.", "You have no key yet. Create one to make your first call.")).Append("</p>");
        }
        else
        {
            html.Append("<ul class=\"keys\">");
            foreach (var key in keys.OrderBy(key => key.RevokedAt != null).ThenByDescending(key => key.Id).Take(20))
                html.Append(KeyLine(key));
            html.Append("</ul>");
        }

        var isWrong = error.Length > 0;
        if (isWrong)
            html.Append("<p class=\"err\" id=\"error\">").Append(error).Append("</p>");

        if (active < ApiKeys.MaxActive)
        {
            html.Append($"<form class=\"new\" method=\"post\" action=\"{Url("/cles")}\"><input type=\"hidden\" name=\"formulaire\" value=\"{AccountStore.NewToken()}\"><div><label for=\"nom\">")
                .Append(T("Nom de la nouvelle clé", "Name of the new key"))
                .Append($"</label><input id=\"nom\" name=\"nom\" type=\"text\" maxlength=\"{AccountEndpoints.MaxKeyName}\" required value=\"{E(typed)}\"{(isWrong ? " aria-invalid=\"true\" aria-describedby=\"error\"" : "")} placeholder=\"{T("Site de test", "Test site")}\"></div>")
                .Append(Button(T("Créer une clé", "Create a key"))).Append("</form>");
        }

        html.Append("<p class=\"hint\">").Append(active < ApiKeys.MaxActive
            ? T("Cinq clés actives au plus.", "Five active keys at most.")
            : T("Vous avez cinq clés actives, le maximum. Révoquez-en une pour en créer une autre.", "You have five active keys, the maximum. Revoke one to create another."))
            .Append("</p></section><section class=\"block\"><h2>").Append(T("Session et compte", "Session and account")).Append("</h2><div class=\"actions\">")
            .Append($"<form method=\"post\" action=\"{Url("/deconnexion")}\">{Button(T("Me déconnecter", "Sign out"), "")}</form>")
            .Append($"<form method=\"post\" action=\"{Url("/deconnexion")}\"><input type=\"hidden\" name=\"partout\" value=\"1\">{Button(T("Déconnecter tous mes appareils", "Sign out all my devices"), "")}</form>")
            .Append($"<a class=\"quiet\" href=\"{Url("/supprimer")}\">").Append(T("Supprimer mon compte", "Delete my account")).Append("</a></div></section></div></main>");
        return html.ToString();
    }

    private string Usage(Account account, long calls, DateTimeOffset now)
    {
        if (account.MonthlyLimit == 0)
            return "<p class=\"err\">" + T("Votre compte est suspendu : l’API refuse ses clés. Écrivez-nous.", "Your account is suspended: the API refuses its keys. Write to us.") + "</p>";

        var reset = Date(Quota.NextMonth(now));
        var left = Math.Max(0, account.MonthlyLimit - calls);
        var words = left > 0
            ? T($"Il reste {Number(left)} {Calls(left)}. Le compteur repart à zéro le {reset}.", $"{Number(left)} {Calls(left)} left. The counter starts again on {reset}.")
            : "<strong class=\"err\">" + T("Vous avez utilisé tous vos appels du mois.", "You have used all your calls for this month.") + "</strong> "
              + T($"L’API refuse les suivants jusqu’au {reset}.", $"The API refuses any more until {reset}.");
        var total = T($"{Calls(calls)} sur {Number(account.MonthlyLimit)}", $"{Calls(calls)} out of {Number(account.MonthlyLimit)}");
        return $"<p class=\"count\"><strong>{Number(calls)}</strong> {total}</p><progress class=\"meter{(left == 0 ? " full" : "")}\" max=\"{account.MonthlyLimit}\" value=\"{Math.Min(calls, account.MonthlyLimit)}\" aria-label=\"{total}\"></progress><p>{words}</p>";
    }

    private string KeyLine(ApiKey key)
    {
        var name = E(key.Name);
        var state = key.RevokedAt == null
            ? $"<a href=\"{Root}/cles/{key.Id}/revoquer{Lang}\" aria-label=\"{T("Révoquer", "Revoke")} {name}\">{T("Révoquer", "Revoke")}</a>"
            : $"<span class=\"off\">{T("révoquée le", "revoked on")} {Date(key.RevokedAt)}</span>";
        return $"<li><strong>{name}</strong><code>{E(key.Prefix)}…</code><span>{T("créée le", "created on")} {Date(key.CreatedAt)}</span>{state}</li>";
    }

    public string NewKey(string name, string key) =>
        $"<main class=\"w\" id=\"content\"><div class=\"account\"><h1>{T($"Votre clé « {E(name)} »", $"Your key “{E(name)}”")}</h1>"
        + $"<p class=\"who\">{T("Copiez-la maintenant : elle ne sera plus jamais affichée.", "Copy it now: it will never be shown again.")}</p><p class=\"secret mono\">{key}</p>"
        + $"<p class=\"hint\">{T("Gardez-la sur votre serveur, jamais dans une application mobile ou une page web.", "Keep it on your server, never in a mobile application or a web page.")}</p>"
        + $"<section class=\"block\"><h2>{T("Premier appel", "First call")}</h2><pre class=\"panel\" tabindex=\"0\">{E(DocsPage.FirstCall)}</pre></section>"
        + $"<div class=\"actions\">{LinkButton(Url(), T("J’ai copié la clé", "I have copied the key"), " main")}</div></div></main>";

    public string KeyAlreadyCreated() => State(T("Cette clé est déjà créée", "This key is already created"),
        T("Elle ne peut plus être affichée. Si vous ne l’avez pas copiée, révoquez-la et créez-en une autre.", "It can no longer be shown. If you did not copy it, revoke it and create another."),
        "<div class=\"actions\">" + LinkButton(Url(), T("Voir mes clés", "See my keys"), " main") + "</div>");

    public string Problem(KeyCreation result) => result == KeyCreation.TooManyActive
        ? T("Vous avez déjà cinq clés actives. Révoquez-en une d’abord.", "You already have five active keys. Revoke one first.")
        : T("Vous avez créé vingt clés aujourd’hui, le maximum. Revenez demain.", "You have created twenty keys today, the maximum. Come back tomorrow.");

    public string WrongKeyName => T("Donnez un nom à la clé, de 80 caractères au plus.", "Give the key a name, 80 characters at most.");

    public string Revoke(ApiKey key) => State(T($"Révoquer « {E(key.Name)} » ?", $"Revoke “{E(key.Name)}”?"),
        T("Les applications qui utilisent cette clé recevront une erreur aussitôt. C’est définitif.", "Applications using this key will get an error at once. This cannot be undone."),
        $"<form method=\"post\" action=\"{Root}/cles/{key.Id}/revoquer{Lang}\"><div class=\"actions\">{Button(T("Révoquer la clé", "Revoke the key"), "stop")}{LinkButton(Url(), T("Garder la clé", "Keep the key"))}</div></form>");

    public string Delete(int activeKeys, string error = "")
    {
        var keys = activeKeys switch
        {
            0 => "",
            1 => T("Votre clé s’arrête aussitôt. ", "Your key stops at once. "),
            _ => T($"Vos {activeKeys} clés s’arrêtent aussitôt. ", $"Your {activeKeys} keys stop at once. ")
        };
        var isWrong = error.Length > 0;
        return State(T("Supprimer votre compte ?", "Delete your account?"),
            keys + T("Votre adresse est effacée. C’est définitif. Les copies de sauvegarde s’effacent en 30 jours.", "Your address is erased. This cannot be undone. Backup copies are erased within 30 days."),
            $"<form class=\"form\" method=\"post\" action=\"{Url("/supprimer")}\" novalidate><label for=\"email\">{T("Pour confirmer, écrivez votre adresse e-mail", "To confirm, type your email address")}</label>"
            + $"<input id=\"email\" name=\"email\" type=\"email\" autocomplete=\"off\" maxlength=\"254\" required{(isWrong ? " aria-invalid=\"true\" aria-describedby=\"error\"" : "")}>"
            + (isWrong ? $"<p class=\"err\" id=\"error\">{error}</p>" : "")
            + $"<div class=\"actions\">{Button(T("Supprimer mon compte", "Delete my account"), "stop")}{LinkButton(Url(), T("Garder mon compte", "Keep my account"))}</div></form>");
    }

    public string WrongConfirmation => T("Ce n’est pas l’adresse de ce compte. Rien n’a été supprimé.", "This is not the address of this account. Nothing was deleted.");

    public string Deleted() => State(T("Votre compte est supprimé", "Your account is deleted"),
        T("Vos clés sont arrêtées et votre adresse est effacée. Merci d’avoir essayé Tessera.", "Your keys are stopped and your address is erased. Thank you for trying Tessera."), "");

    public string Privacy()
    {
        (string Title, string Text)[] parts = french
            ? [
                ("Ce que nous gardons", "Votre adresse e-mail, le nom et l’empreinte de vos clés, et le nombre d’appels de chaque mois, pendant 13 mois. Le journal du serveur garde l’heure de chaque appel et les premiers caractères de la clé, jamais les valeurs que vous envoyez. Une adresse qui demande un lien sans ouvrir de compte est effacée dans l’heure qui suit l’expiration du lien."),
                ("Pourquoi", "Pour vous connecter et compter vos appels. Rien n’est vendu, ni utilisé pour de la publicité."),
                ("Qui y a accès", "Kalyxo, sur un serveur loué chez OVH, en France. Resend envoie nos e-mails et reçoit donc votre adresse. Des sauvegardes chiffrées sont gardées chez Google, qui ne peut pas les lire."),
                ("Combien de temps", "Tant que votre compte existe. Quand vous le supprimez, votre adresse est effacée aussitôt, et dans les 30 jours des sauvegardes. Une empreinte illisible garde le nombre d’appels jusqu’à la fin du mois, et la trace d’une suspension s’il y en a une. Resend garde la trace de ses envois selon ses propres règles."),
                ("Cookies", "Deux. L’un vous garde connecté pendant 30 jours. L’autre, pendant un an, reconnaît cet appareil quand vous demandez un lien. Aucun suivi."),
              ]
            : [
                ("What we keep", "Your email address, the name and fingerprint of your keys, and the number of calls of each month, for 13 months. The server log keeps the time of each call and the first characters of the key, never the values you send. An address that asks for a link without opening an account is erased within an hour after the link expires."),
                ("Why", "To sign you in and to count your calls. Nothing is sold, or used for advertising."),
                ("Who has access", "Kalyxo, on a server rented from OVH, in France. Resend sends our emails and therefore receives your address. Encrypted backups are kept at Google, which cannot read them."),
                ("For how long", "As long as your account exists. When you delete it, your address is erased at once, and within 30 days from the backups. An unreadable fingerprint keeps the number of calls until the end of the month, and the record of a suspension if there is one. Resend keeps a record of what it sends under its own rules."),
                ("Cookies", "Two. One keeps you signed in for 30 days. The other, for a year, recognises this device when you ask for a link. No tracking."),
              ];
        var html = new StringBuilder("<main class=\"w\" id=\"content\"><div class=\"account text\"><h1>").Append(T("Vos données", "Your data")).Append("</h1>");
        foreach (var (title, text) in parts)
            html.Append("<h2>").Append(title).Append("</h2><p>").Append(text).Append("</p>");

        return html.Append("<h2>").Append(T("Vos droits", "Your rights")).Append("</h2><p>")
            .Append(T("Supprimez votre compte vous-même depuis ", "Delete your account yourself from ")).Append($"<a href=\"{Url()}\">").Append(T("Mon compte", "My account")).Append("</a>. ")
            .Append(T("Pour toute autre demande : ", "For anything else: ")).Append($"<a href=\"mailto:{Layout.Mail}\">{Layout.Mail}</a>.</p></div></main>").ToString();
    }

    /// <summary>Page d'une erreur : sous /compte, personne ne doit recevoir du JSON.</summary>
    public static IResult Error(HttpContext context, int status)
    {
        var pages = For(context);
        var (title, lead) = status switch
        {
            StatusCodes.Status404NotFound => (pages.T("Cette page n’existe pas", "This page does not exist"), pages.T("L’adresse est peut-être incomplète.", "The address may be incomplete.")),
            StatusCodes.Status403Forbidden => (pages.T("Demande refusée", "Request refused"), pages.T("Ce formulaire ne vient pas de cette page. Recommencez depuis votre compte.", "This form did not come from this page. Start again from your account.")),
            >= 500 => (pages.T("Quelque chose a échoué", "Something failed"), pages.T("Rien n’a été changé. Réessayez dans un instant.", "Nothing was changed. Try again in a moment.")),
            _ => (pages.T("Demande incomplète", "Incomplete request"), pages.T("Recommencez depuis votre compte.", "Start again from your account."))
        };
        return pages.Page(context, title, State(title, lead, "<div class=\"actions\">" + LinkButton(pages.Url(), pages.T("Aller à mon compte", "Go to my account"), " main") + "</div>"), status);
    }

    // Zéro est au singulier en français, au pluriel en anglais
    private string Calls(long count)
    {
        if (french)
            return count < 2 ? "appel" : "appels";

        return count == 1 ? "call" : "calls";
    }

    private string Number(long number)
    {
        // Espace insécable en français ; la langue du serveur ne compte pas
        return number.ToString("N0", new NumberFormatInfo { NumberGroupSeparator = french ? "\u00A0" : "," });
    }

    private string Date(string text) => Date(DateTimeOffset.Parse(text, CultureInfo.InvariantCulture));

    private string Date(DateTimeOffset date)
    {
        var day = french && date.UtcDateTime.Day == 1 ? "1er" : date.UtcDateTime.Day.ToString(CultureInfo.InvariantCulture);
        return day + date.UtcDateTime.ToString(" MMMM yyyy", CultureInfo.GetCultureInfo(french ? "fr-FR" : "en-GB"));
    }
}
