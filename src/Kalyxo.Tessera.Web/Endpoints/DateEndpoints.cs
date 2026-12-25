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
        api.MapPost("/business-days/add", Add);
        api.MapPost("/business-days/count", Count);
        api.MapPost("/time/convert", ConvertTime);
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
        if (from.IsInvalidTime(local))
            throw new InvalidInputException("dateTime", "This time does not exist in the zone: clocks moved forward.");

        // Quand l'heure recule, elle existe deux fois : la première occurrence est celle du plus grand décalage
        var ambiguous = from.IsAmbiguousTime(local);
        var offset = ambiguous ? from.GetAmbiguousTimeOffsets(local).Max() : from.GetUtcOffset(local);
        var instant = new DateTimeOffset(local, offset);
        var converted = TimeZoneInfo.ConvertTime(instant, to);

        return new ConvertTimeResponse(
            converted.ToString(TimeFormat, CultureInfo.InvariantCulture),
            converted.ToString("zzz", CultureInfo.InvariantCulture),
            instant.UtcDateTime.ToString(TimeFormat + "'Z'", CultureInfo.InvariantCulture),
            ambiguous);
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
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            if (string.Equals(day.ToString().ToLowerInvariant(), name, StringComparison.Ordinal))
                return day;
        }

        throw new InvalidInputException("restDays", "Days are written \"monday\" to \"sunday\".");
    }

    private static DateOnly ReadDate(string text, string field)
    {
        return DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date >= FirstDate && date <= LastDate
                ? date
                : throw new InvalidInputException(field, "A date from 1900-01-01 to 2200-12-31 is expected.");
    }

    // Le nom sert à lire un fichier du système : seuls les caractères des identifiants IANA passent, et ni « .. » ni « / » en tête
    private static TimeZoneInfo ReadZone(string id, string field)
    {
        var isSafe = id.Length is > 0 and <= 64 && char.IsAsciiLetter(id[0])
            && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '/' or '_' or '-' or '+');
        return isSafe && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) && zone.HasIanaId
            ? zone
            : throw new InvalidInputException(field, "An IANA time zone is expected, such as \"Africa/Dakar\".");
    }

    private static string Write(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);
}
