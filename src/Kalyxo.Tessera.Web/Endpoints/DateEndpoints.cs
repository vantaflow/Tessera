using System.Globalization;

namespace Kalyxo.Tessera.Web.Endpoints;

public sealed record AddDaysRequest(string Date, int Days, IReadOnlyList<string>? RestDays = null, IReadOnlyList<string>? Holidays = null);

public sealed record AddDaysResponse(string Date);

public sealed record CountDaysRequest(string Start, string End, IReadOnlyList<string>? RestDays = null, IReadOnlyList<string>? Holidays = null);

public sealed record CountDaysResponse(int Days);

public sealed record ConvertTimeRequest(string DateTime, string From, string To);

public sealed record ConvertTimeResponse(string DateTime, string Offset, string Utc, bool Ambiguous);

/// <summary>Jours ouvrés et fuseaux horaires.</summary>
internal static class DateEndpoints
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";
    private const int MaxDays = 10_000;
    private const int MaxHolidays = 366;

    private static readonly DateOnly FirstDate = new(1900, 1, 1);
    private static readonly DateOnly LastDate = new(2200, 12, 31);

    public static void MapDates(this RouteGroupBuilder api)
    {
        api.MapPost("/business-days/add", Add).Documented<AddDaysResponse>(new RouteDoc(
            "Add business days",
            "`days` goes from -10000 to 10000. Rest days are Saturday and Sunday unless `restDays` is given. Tessera does not know public `holidays`: give them in `holidays` (366 at most).",
            "Ajouter des jours ouvrés",
            "`days` va de -10000 à 10000. Les jours de repos sont samedi et dimanche, sauf si `restDays` est donné. Tessera ne connaît pas les jours fériés : donnez-les dans `holidays` (366 au plus).",
            "/v1/business-days/add",
            """{"date":"2026-12-24","days":1,"holidays":["2026-12-25"]}""",
            """{"date":"2026-12-28"}"""));

        api.MapPost("/business-days/count", Count).Documented<CountDaysResponse>(new RouteDoc(
            "Count business days",
            "From `start`, included, to `end`, excluded. Negative when `end` is before `start`. `restDays` and `holidays` work as above.",
            "Compter des jours ouvrés",
            "De `start`, compris, à `end`, non compris. Négatif si `end` est avant `start`. `restDays` et `holidays` s’utilisent comme ci-dessus.",
            "/v1/business-days/count",
            """{"start":"2026-12-21","end":"2026-12-28","holidays":["2026-12-25"]}""",
            """{"days":4}"""));

        api.MapPost("/time/convert", ConvertTime).Documented<ConvertTimeResponse>(new RouteDoc(
            "Convert a time to another zone",
            "Zones are IANA names. A time skipped when clocks move forward is refused. When clocks move back, a time exists twice: the first one is used and `ambiguous` is `true`.",
            "Changer une heure de fuseau",
            "Les fuseaux portent leur nom IANA. Une heure sautée par le changement d’heure est refusée. Quand l’heure recule, elle existe deux fois : la première est prise, et `ambiguous` vaut `true`.",
            "/v1/time/convert",
            """{"dateTime":"2026-12-25T14:30:00","from":"Europe/Paris","to":"Asia/Kolkata"}""",
            """{"dateTime":"2026-12-25T19:00:00","offset":"+05:30","utc":"2026-12-25T13:30:00Z","ambiguous":false}"""));
    }

    private static AddDaysResponse Add(AddDaysRequest request)
    {
        var date = ReadDate(request.Date, "date");
        var remaining = Math.Abs((long)request.Days);
        if (remaining > MaxDays)
            throw new InvalidInputException("days", $"At most {MaxDays} days are accepted, in either direction.");

        var isClosed = ClosedDays(request.RestDays, request.Holidays);
        var step = Math.Sign(request.Days);
        while (remaining > 0)
        {
            date = date.AddDays(step);
            if (date < FirstDate || date > LastDate)
                throw new InvalidInputException("days", "The result is out of range.");

            if (!isClosed(date))
                remaining--;
        }

        return new AddDaysResponse(Write(date));
    }

    // Début inclus, fin exclue
    private static CountDaysResponse Count(CountDaysRequest request)
    {
        var start = ReadDate(request.Start, "start");
        var end = ReadDate(request.End, "end");
        var isClosed = ClosedDays(request.RestDays, request.Holidays);

        var (first, last, sign) = start <= end ? (start, end, 1) : (end, start, -1);
        var days = 0;
        for (var date = first; date < last; date = date.AddDays(1))
        {
            if (!isClosed(date))
                days++;
        }

        return new CountDaysResponse(sign * days);
    }

    private static ConvertTimeResponse ConvertTime(ConvertTimeRequest request)
    {
        if (!DateTime.TryParseExact(request.DateTime, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            || DateOnly.FromDateTime(local) < FirstDate || DateOnly.FromDateTime(local) > LastDate)
            throw new InvalidInputException("dateTime", "A local time from 1900 to 2200 is expected, such as \"2026-12-25T14:30:00\".");

        var from = ReadZone(request.From, "from");
        var to = ReadZone(request.To, "to");
        var offsets = OffsetsOf(local, from);
        if (offsets.Count == 0)
            throw new InvalidInputException("dateTime", "This time does not exist in the zone: clocks moved forward.");

        // Quand l'heure recule, elle existe deux fois : la première occurrence est celle du plus grand décalage
        var ambiguous = offsets.Count > 1;
        var instant = new DateTimeOffset(local, offsets.Max());
        var converted = TimeZoneInfo.ConvertTime(instant, to);

        return new ConvertTimeResponse(
            converted.ToString(TimeFormat, CultureInfo.InvariantCulture),
            converted.ToString("zzz", CultureInfo.InvariantCulture),
            instant.UtcDateTime.ToString(TimeFormat + "'Z'", CultureInfo.InvariantCulture),
            ambiguous);
    }

    /// <summary>
    /// Décalages pour lesquels cette heure locale existe : aucun, un ou deux. IsInvalidTime et IsAmbiguousTime ne voient
    /// que l'heure d'été : elles ignorent un pays qui change de fuseau (Samoa a sauté le 30 décembre 2011).
    /// </summary>
    private static List<TimeSpan> OffsetsOf(DateTime local, TimeZoneInfo zone)
    {
        // L'heure UTC cherchée est à moins de 16 heures de l'heure locale : tout décalage possible est en vigueur dans cet intervalle
        var asUtc = DateTime.SpecifyKind(local, DateTimeKind.Utc);
        return Enumerable.Range(-16, 33)
            .Select(hours => zone.GetUtcOffset(asUtc.AddHours(hours)))
            .Distinct()
            .Where(offset => zone.GetUtcOffset(asUtc - offset) == offset)
            .ToList();
    }

    private static Func<DateOnly, bool> ClosedDays(IReadOnlyList<string>? restDays, IReadOnlyList<string>? holidays)
    {
        var rest = (restDays ?? ["saturday", "sunday"]).Select(ReadDay).ToHashSet();
        if (rest.Count == 7)
            throw new InvalidInputException("restDays", "At least one day of the week must be worked.");

        if (holidays?.Count > MaxHolidays)
            throw new InvalidInputException("holidays", $"At most {MaxHolidays} dates are accepted.");

        var closed = (holidays ?? []).Select(date => ReadDate(date, "holidays")).ToHashSet();
        return date => rest.Contains(date.DayOfWeek) || closed.Contains(date);
    }

    private static DayOfWeek ReadDay(string name)
    {
        // Nullable : sans cela, un nom inconnu deviendrait dimanche, la première valeur
        return Enum.GetValues<DayOfWeek>()
            .Where(day => string.Equals(day.ToString().ToLowerInvariant(), name, StringComparison.Ordinal))
            .Select(day => (DayOfWeek?)day)
            .FirstOrDefault()
            ?? throw new InvalidInputException("restDays", "Days are written \"monday\" to \"sunday\".");
    }

    private static DateOnly ReadDate(string text, string field)
    {
        return DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date >= FirstDate && date <= LastDate
                ? date
                : throw new InvalidInputException(field, "A date from 1900-01-01 to 2200-12-31 is expected.");
    }

    // Le nom sert à lire un fichier du système, et .NET garde chaque nom trouvé en mémoire : une seule écriture par fuseau
    // est donc acceptée (ni « Europe//Paris », ni « posix/Europe/Paris »), et aucun « . » ne passe
    private static TimeZoneInfo ReadZone(string id, string field)
    {
        var parts = id.Split('/');
        var isSafe = id.Length is > 0 and <= 64 && char.IsAsciiLetter(id[0])
            && parts.All(part => part.Length > 0 && part.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '+'))
            && parts[0] is not ("posix" or "right" or "localtime" or "posixrules");

        // .NET retrouve un fuseau déjà lu sans tenir compte de la casse : « asia/tokyo » dépendrait des appels précédents
        return isSafe && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) && zone.HasIanaId && zone.Id == id
            ? zone
            : throw new InvalidInputException(field, "An IANA time zone is expected, such as \"Africa/Dakar\".");
    }

    private static string Write(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);
}
