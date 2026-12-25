using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class DateTimeUtilsTests
{
    [Fact]
    public void ToIso8601_rend_la_date_UTC_avec_Z()
    {
        var date = new DateTime(2024, 10, 27, 14, 30, 0, DateTimeKind.Utc);

        Assert.Equal("2024-10-27T14:30:00Z", DateTimeUtils.ToIso8601(date));
    }

    [Fact]
    public void ToUnixTimestamp_du_premier_janvier_2024()
    {
        var date = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.Equal(1704067200L, DateTimeUtils.ToUnixTimestamp(date));
    }

    [Fact]
    public void ToRelativeTime_deux_heures_avant_la_reference()
    {
        var reference = new DateTime(2024, 10, 27, 14, 0, 0, DateTimeKind.Utc);

        Assert.Equal("2 hours ago", DateTimeUtils.ToRelativeTime(reference.AddHours(-2), reference));
    }

    [Fact]
    public void AddBusinessDays_saute_le_week_end()
    {
        var vendredi = new DateTime(2024, 10, 25, 0, 0, 0, DateTimeKind.Unspecified);

        Assert.Equal(new DateTime(2024, 11, 1, 0, 0, 0, DateTimeKind.Unspecified), DateTimeUtils.AddBusinessDays(vendredi, 5));
    }

    [Fact]
    public void GetBusinessDaysDifference_compte_les_jours_ouvres()
    {
        var lundi = new DateTime(2024, 10, 21, 0, 0, 0, DateTimeKind.Unspecified);

        Assert.Equal(8, DateTimeUtils.GetBusinessDaysDifference(lundi, lundi.AddDays(10)));
    }

    [Fact]
    public void StartOfMonth_rend_le_premier_jour_a_minuit()
    {
        Assert.Equal(new DateTime(2024, 10, 1, 0, 0, 0, DateTimeKind.Unspecified), DateTimeUtils.StartOfMonth(new DateTime(2024, 10, 27, 9, 15, 0, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void EndOfMonth_rend_le_29_fevrier_en_annee_bissextile()
    {
        var fin = DateTimeUtils.EndOfMonth(new DateTime(2024, 2, 15, 0, 0, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Unspecified), fin.Date);
        Assert.Equal(new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Unspecified), fin.AddMilliseconds(1));
    }

    [Fact]
    public void IsWeekend_vrai_le_dimanche_faux_le_lundi()
    {
        Assert.True(DateTimeUtils.IsWeekend(new DateTime(2024, 10, 27, 0, 0, 0, DateTimeKind.Unspecified)));
        Assert.False(DateTimeUtils.IsWeekend(new DateTime(2024, 10, 28, 0, 0, 0, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void GetAge_a_une_date_de_reference()
    {
        Assert.Equal(34, DateTimeUtils.GetAge(new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2024, 10, 27, 0, 0, 0, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void GetThisMonthRange_couvre_le_mois_courant()
    {
        var aujourdHui = DateTime.Today;
        var (debut, fin) = DateTimeUtils.GetThisMonthRange();
        if (DateTime.Today.Month != aujourdHui.Month)
        {
            // Minuit de fin de mois franchi pendant le test : on recommence.
            aujourdHui = DateTime.Today;
            (debut, fin) = DateTimeUtils.GetThisMonthRange();
        }

        var premierJour = new DateTime(aujourdHui.Year, aujourdHui.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        Assert.Equal(premierJour, debut);
        Assert.Equal(premierJour.AddMonths(1), fin.AddMilliseconds(1));
    }
}
