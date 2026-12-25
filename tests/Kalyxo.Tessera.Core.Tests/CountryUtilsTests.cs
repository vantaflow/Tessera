using System.Text.RegularExpressions;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class CountryUtilsTests
{
    // Listes de référence écrites en dur : elles ne sont jamais lues depuis le code testé.
    private static readonly string[] MembresUemoa = { "BF", "BJ", "CI", "GW", "ML", "NE", "SN", "TG" };
    private static readonly string[] MembresCemac = { "CF", "CG", "CM", "GA", "GQ", "TD" };

    [Fact]
    public void GetCountryByIso2_rend_le_Senegal()
    {
        var erreur = Record.Exception(() => CountryUtils.GetCountryByIso2("SN"));
        Assert.Null(erreur);

        var pays = CountryUtils.GetCountryByIso2("SN");
        Assert.NotNull(pays);
        Assert.Equal("Sénégal", pays.Name);
        Assert.Equal("SEN", pays.Iso3);
        Assert.Equal("XOF", pays.CurrencyCode);
    }

    [Fact]
    public void GetCountryByIso3_rend_les_Etats_Unis()
    {
        var pays = CountryUtils.GetCountryByIso3("USA");

        Assert.NotNull(pays);
        Assert.Equal("États-Unis", pays.Name);
        Assert.Equal("US", pays.Iso2);
    }

    [Fact]
    public void GetCountriesByCurrency_XOF_rend_les_huit_pays_de_l_UEMOA()
    {
        var codes = CountryUtils.GetCountriesByCurrency("XOF").Select(p => p.Iso2).OrderBy(c => c, StringComparer.Ordinal);

        Assert.Equal(MembresUemoa, codes);
    }

    [Fact]
    public void IsInUEMOA_vrai_pour_le_Senegal()
    {
        Assert.True(CountryUtils.IsInUEMOA("SN"));
    }

    [Fact]
    public void GetCurrencyFromIso2_rend_EUR_pour_la_France()
    {
        Assert.Equal("EUR", CountryUtils.GetCurrencyFromIso2("FR"));
    }

    [Fact]
    public void Chaque_cle_est_le_code_ISO2_de_son_entree()
    {
        var tous = CountryUtils.GetAllCountries().ToList();

        Assert.True(tous.Count >= 190, $"table trop courte : {tous.Count} pays");
        foreach (var pays in tous)
        {
            Assert.Matches(new Regex("^[A-Z]{2}$"), pays.Iso2);
            Assert.Same(pays, CountryUtils.GetCountryByIso2(pays.Iso2));
        }
    }

    [Fact]
    public void Les_codes_ISO2_sont_uniques()
    {
        var tous = CountryUtils.GetAllCountries().ToList();

        Assert.Equal(tous.Count, tous.Select(p => p.Iso2).Distinct().Count());
    }

    [Fact]
    public void Les_codes_ISO3_sont_uniques()
    {
        var tous = CountryUtils.GetAllCountries().ToList();

        Assert.Equal(tous.Count, tous.Select(p => p.Iso3).Distinct().Count());
        foreach (var pays in tous)
        {
            Assert.Matches(new Regex("^[A-Z]{3}$"), pays.Iso3);
            Assert.Same(pays, CountryUtils.GetCountryByIso3(pays.Iso3));
            Assert.Equal(pays.Iso2, CountryUtils.GetIso2FromIso3(pays.Iso3));
        }
    }

    [Fact]
    public void Les_huit_membres_de_l_UEMOA_sont_en_XOF()
    {
        foreach (var code in MembresUemoa)
        {
            Assert.Equal("XOF", CountryUtils.GetCurrencyFromIso2(code));
        }

        Assert.Equal(MembresUemoa, RegionInfo.UEMOA_Countries.OrderBy(c => c, StringComparer.Ordinal));
    }

    [Fact]
    public void Les_six_membres_de_la_CEMAC_sont_en_XAF()
    {
        foreach (var code in MembresCemac)
        {
            Assert.Equal("XAF", CountryUtils.GetCurrencyFromIso2(code));
            Assert.True(CountryUtils.IsInCEMAC(code), code);
        }

        Assert.Equal(MembresCemac, RegionInfo.CEMAC_Countries.OrderBy(c => c, StringComparer.Ordinal));
    }

    [Fact]
    public void IsInUEMOA_suit_la_liste_reelle()
    {
        foreach (var code in MembresUemoa)
        {
            Assert.True(CountryUtils.IsInUEMOA(code), code);
        }

        // La Guinée (franc guinéen) n'est pas membre ; la Guinée-Bissau l'est.
        Assert.False(CountryUtils.IsInUEMOA("GN"));
        foreach (var code in MembresCemac)
        {
            Assert.False(CountryUtils.IsInUEMOA(code), code);
        }
    }

    [Fact]
    public void GetRegion_distingue_Guinee_Bissau_et_Guinee()
    {
        Assert.Equal("UEMOA", CountryUtils.GetRegion("GW"));
        Assert.Equal("Afrique de l'Ouest", CountryUtils.GetRegion("GN"));
    }

    [Fact]
    public void La_Mauritanie_est_un_pays_d_Afrique_de_l_Ouest()
    {
        Assert.Equal("Mauritanie", CountryUtils.GetCountryByIso2("MR")?.Name);
        Assert.Equal("Afrique de l'Ouest", CountryUtils.GetRegion("MR"));
        Assert.True(CountryUtils.IsInAfrica("MR"));
        Assert.False(CountryUtils.IsInUEMOA("MR"));
    }

    [Fact]
    public void Les_pays_connus_sont_presents()
    {
        var attendus = new Dictionary<string, string>
        {
            ["FR"] = "FRA", ["US"] = "USA", ["MA"] = "MAR", ["NG"] = "NGA", ["CN"] = "CHN",
            ["GB"] = "GBR", ["BR"] = "BRA", ["AU"] = "AUS", ["MR"] = "MRT",
        };

        foreach (var (iso2, iso3) in attendus)
        {
            Assert.Equal(iso3, CountryUtils.GetCountryByIso2(iso2)?.Iso3);
        }
    }
}
