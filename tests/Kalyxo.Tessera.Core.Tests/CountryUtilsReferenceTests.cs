using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

/// <summary>
/// Contrôle la table des pays contre des listes de référence écrites en dur ici.
/// Elles ne sont jamais lues depuis le code testé ni depuis le système.
/// </summary>
public class CountryUtilsReferenceTests
{
    // Les 193 États membres des Nations unies, puis le Vatican et la Palestine (observateurs).
    // Format : ISO2:ISO3:devise ISO 4217 en vigueur au 2026-12-25.
    private const string EtatsDeReference =
        "AF:AFG:AFN AL:ALB:ALL DZ:DZA:DZD AD:AND:EUR AO:AGO:AOA AG:ATG:XCD AR:ARG:ARS AM:ARM:AMD AU:AUS:AUD AT:AUT:EUR " +
        "AZ:AZE:AZN BS:BHS:BSD BH:BHR:BHD BD:BGD:BDT BB:BRB:BBD BY:BLR:BYN BE:BEL:EUR BZ:BLZ:BZD BJ:BEN:XOF BT:BTN:BTN " +
        "BO:BOL:BOB BA:BIH:BAM BW:BWA:BWP BR:BRA:BRL BN:BRN:BND BG:BGR:EUR BF:BFA:XOF BI:BDI:BIF CV:CPV:CVE KH:KHM:KHR " +
        "CM:CMR:XAF CA:CAN:CAD CF:CAF:XAF TD:TCD:XAF CL:CHL:CLP CN:CHN:CNY CO:COL:COP KM:COM:KMF CG:COG:XAF CD:COD:CDF " +
        "CR:CRI:CRC CI:CIV:XOF HR:HRV:EUR CU:CUB:CUP CY:CYP:EUR CZ:CZE:CZK DK:DNK:DKK DJ:DJI:DJF DM:DMA:XCD DO:DOM:DOP " +
        "EC:ECU:USD EG:EGY:EGP SV:SLV:USD GQ:GNQ:XAF ER:ERI:ERN EE:EST:EUR SZ:SWZ:SZL ET:ETH:ETB FJ:FJI:FJD FI:FIN:EUR " +
        "FR:FRA:EUR GA:GAB:XAF GM:GMB:GMD GE:GEO:GEL DE:DEU:EUR GH:GHA:GHS GR:GRC:EUR GD:GRD:XCD GT:GTM:GTQ GN:GIN:GNF " +
        "GW:GNB:XOF GY:GUY:GYD HT:HTI:HTG HN:HND:HNL HU:HUN:HUF IS:ISL:ISK IN:IND:INR ID:IDN:IDR IR:IRN:IRR IQ:IRQ:IQD " +
        "IE:IRL:EUR IL:ISR:ILS IT:ITA:EUR JM:JAM:JMD JP:JPN:JPY JO:JOR:JOD KZ:KAZ:KZT KE:KEN:KES KI:KIR:AUD KP:PRK:KPW " +
        "KR:KOR:KRW KW:KWT:KWD KG:KGZ:KGS LA:LAO:LAK LV:LVA:EUR LB:LBN:LBP LS:LSO:LSL LR:LBR:LRD LY:LBY:LYD LI:LIE:CHF " +
        "LT:LTU:EUR LU:LUX:EUR MG:MDG:MGA MW:MWI:MWK MY:MYS:MYR MV:MDV:MVR ML:MLI:XOF MT:MLT:EUR MH:MHL:USD MR:MRT:MRU " +
        "MU:MUS:MUR MX:MEX:MXN FM:FSM:USD MD:MDA:MDL MC:MCO:EUR MN:MNG:MNT ME:MNE:EUR MA:MAR:MAD MZ:MOZ:MZN MM:MMR:MMK " +
        "NA:NAM:NAD NR:NRU:AUD NP:NPL:NPR NL:NLD:EUR NZ:NZL:NZD NI:NIC:NIO NE:NER:XOF NG:NGA:NGN MK:MKD:MKD NO:NOR:NOK " +
        "OM:OMN:OMR PK:PAK:PKR PW:PLW:USD PA:PAN:PAB PG:PNG:PGK PY:PRY:PYG PE:PER:PEN PH:PHL:PHP PL:POL:PLN PT:PRT:EUR " +
        "QA:QAT:QAR RO:ROU:RON RU:RUS:RUB RW:RWA:RWF KN:KNA:XCD LC:LCA:XCD VC:VCT:XCD WS:WSM:WST SM:SMR:EUR ST:STP:STN " +
        "SA:SAU:SAR SN:SEN:XOF RS:SRB:RSD SC:SYC:SCR SL:SLE:SLE SG:SGP:SGD SK:SVK:EUR SI:SVN:EUR SB:SLB:SBD SO:SOM:SOS " +
        "ZA:ZAF:ZAR SS:SSD:SSP ES:ESP:EUR LK:LKA:LKR SD:SDN:SDG SR:SUR:SRD SE:SWE:SEK CH:CHE:CHF SY:SYR:SYP TJ:TJK:TJS " +
        "TZ:TZA:TZS TH:THA:THB TL:TLS:USD TG:TGO:XOF TO:TON:TOP TT:TTO:TTD TN:TUN:TND TR:TUR:TRY TM:TKM:TMT TV:TUV:AUD " +
        "UG:UGA:UGX UA:UKR:UAH AE:ARE:AED GB:GBR:GBP US:USA:USD UY:URY:UYU UZ:UZB:UZS VU:VUT:VUV VE:VEN:VES VN:VNM:VND " +
        "YE:YEM:YER ZM:ZMB:ZMW ZW:ZWE:ZWG " +
        "VA:VAT:EUR PS:PSE:ILS";

    // Région attendue de chaque pays de la table (États et territoires).
    private static readonly Dictionary<string, string> RegionsDeReference = new()
    {
        ["UEMOA"] = "BF BJ CI GW ML NE SN TG",
        ["CEMAC"] = "CM CF TD CG GA GQ",
        ["Maghreb"] = "MA DZ TN LY",
        ["Afrique du Nord"] = "EG SD",
        ["Afrique de l'Est"] = "KE UG TZ RW BI ET SO DJ ER SS",
        ["Afrique Australe"] = "ZA ZW ZM MW BW NA SZ LS MZ",
        ["Afrique Centrale"] = "CD AO",
        ["Afrique de l'Ouest"] = "NG GH LR SL GM GN CV ST MR",
        ["Océan Indien"] = "MU SC KM MG",
        ["Europe"] = "FR BE CH DE IT ES PT NL LU GB IE AT SE NO DK FI PL CZ SK HU RO BG HR SI EE LV LT GR CY MT IS " +
                     "AL MK ME RS BA AD MC LI VA SM RU UA BY MD XK",
        ["Amérique du Nord"] = "US CA MX GL",
        ["Amérique du Sud"] = "BR AR CL CO PE VE EC BO PY UY GY SR GF",
        ["Amérique centrale et Caraïbes"] = "CR PA GT SV HN NI BZ CU JM HT DO BB TT BS VI AG DM GD KN LC VC PR",
        ["Asie"] = "CN JP IN KR KP TH VN PH MY SG ID BN KH LA MM BD LK MV NP BT PK AF MN AZ GE AM TL HK MO TW",
        ["Asie centrale"] = "KZ KG UZ TM TJ",
        ["Moyen-Orient"] = "SA AE TR IR IQ SY LB JO PS IL QA KW BH OM YE",
        ["Océanie"] = "AU NZ FJ PG VU WS TO SB KI TV NR PW FM MH NC PF AS GU MP CK NU TK WF PN",
    };

    private static readonly string[] RegionsAfricaines =
    {
        "UEMOA", "CEMAC", "Maghreb", "Afrique du Nord", "Afrique de l'Est", "Afrique Australe",
        "Afrique Centrale", "Afrique de l'Ouest", "Océan Indien",
    };

    private static List<(string Iso2, string Iso3, string Devise)> Reference()
    {
        return EtatsDeReference
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(ligne => ligne.Split(':'))
            .Select(champs => (champs[0], champs[1], champs[2]))
            .ToList();
    }

    private static Dictionary<string, string> RegionParPays()
    {
        var carte = new Dictionary<string, string>();
        foreach (var (region, codes) in RegionsDeReference)
        {
            foreach (var code in codes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                carte.Add(code, region); // lève une exception si un code est cité deux fois
            }
        }

        return carte;
    }

    [Fact]
    public void La_reference_compte_195_Etats_distincts()
    {
        var reference = Reference();

        Assert.Equal(195, reference.Count);
        Assert.Equal(195, reference.Select(etat => etat.Iso2).Distinct().Count());
        Assert.Equal(195, reference.Select(etat => etat.Iso3).Distinct().Count());
    }

    [Fact]
    public void Les_195_Etats_de_reference_sont_dans_la_table_avec_leur_ISO3()
    {
        var ecarts = new List<string>();
        foreach (var (iso2, iso3, _) in Reference())
        {
            var pays = CountryUtils.GetCountryByIso2(iso2);
            if (pays == null)
            {
                ecarts.Add($"{iso2} absent");
            }
            else if (pays.Iso3 != iso3)
            {
                ecarts.Add($"{iso2} : ISO3 {pays.Iso3} au lieu de {iso3}");
            }
        }

        Assert.True(ecarts.Count == 0, string.Join(" ; ", ecarts));
    }

    [Fact]
    public void Les_Etats_absents_au_depart_sont_presents()
    {
        var attendus = new Dictionary<string, string>
        {
            ["RU"] = "Russie", ["UA"] = "Ukraine", ["TR"] = "Turquie", ["BY"] = "Bélarus", ["MD"] = "Moldavie",
            ["TL"] = "Timor oriental", ["AG"] = "Antigua-et-Barbuda", ["DM"] = "Dominique", ["GD"] = "Grenade",
            ["KN"] = "Saint-Christophe-et-Niévès", ["LC"] = "Sainte-Lucie", ["VC"] = "Saint-Vincent-et-les-Grenadines",
        };

        foreach (var (iso2, nom) in attendus)
        {
            Assert.Equal(nom, CountryUtils.GetCountryByIso2(iso2)?.Name);
        }
    }

    [Fact]
    public void Les_territoires_courants_sont_presents()
    {
        var attendus = new Dictionary<string, string>
        {
            ["HK"] = "HKG:HKD", ["MO"] = "MAC:MOP", ["TW"] = "TWN:TWD", ["PR"] = "PRI:USD", ["XK"] = "XKX:EUR",
        };

        foreach (var (iso2, iso3EtDevise) in attendus)
        {
            var pays = CountryUtils.GetCountryByIso2(iso2);
            Assert.Equal(iso3EtDevise, $"{pays?.Iso3}:{pays?.CurrencyCode}");
        }
    }

    [Fact]
    public void Chaque_devise_est_celle_de_la_reference()
    {
        var ecarts = new List<string>();
        foreach (var (iso2, _, devise) in Reference())
        {
            var actuelle = CountryUtils.GetCurrencyFromIso2(iso2);
            if (actuelle != devise)
            {
                ecarts.Add($"{iso2} : {actuelle} au lieu de {devise}");
            }
        }

        Assert.True(ecarts.Count == 0, string.Join(" ; ", ecarts));
    }

    [Fact]
    public void Les_devises_corrigees_sont_en_vigueur()
    {
        Assert.Equal("EUR", CountryUtils.GetCurrencyFromIso2("BG"));
        Assert.Equal("EUR", CountryUtils.GetCurrencyFromIso2("HR"));
        Assert.Equal("AUD", CountryUtils.GetCurrencyFromIso2("KI"));
        Assert.Equal("AUD", CountryUtils.GetCurrencyFromIso2("TV"));
        Assert.Equal("SLE", CountryUtils.GetCurrencyFromIso2("SL"));
        Assert.Equal("ZWG", CountryUtils.GetCurrencyFromIso2("ZW"));
        // Deux devises ont cours légal : la devise nationale est gardée.
        Assert.Equal("LSL", CountryUtils.GetCurrencyFromIso2("LS"));
        Assert.Equal("VES", CountryUtils.GetCurrencyFromIso2("VE"));
    }

    [Fact]
    public void Aucun_pays_n_est_sans_region()
    {
        var sansRegion = CountryUtils.GetAllCountries()
            .Where(pays => !RegionsDeReference.ContainsKey(CountryUtils.GetRegion(pays.Iso2)))
            .Select(pays => $"{pays.Iso2} ({CountryUtils.GetRegion(pays.Iso2)})")
            .ToList();

        Assert.True(sansRegion.Count == 0, $"{sansRegion.Count} pays sans région : {string.Join(" ", sansRegion)}");
    }

    [Fact]
    public void GetRegion_suit_la_carte_de_reference()
    {
        var carte = RegionParPays();
        var tous = CountryUtils.GetAllCountries().ToList();

        var horsCarte = tous.Where(pays => !carte.ContainsKey(pays.Iso2)).Select(pays => pays.Iso2).ToList();
        Assert.True(horsCarte.Count == 0, "pays de la table absents de la carte : " + string.Join(" ", horsCarte));
        Assert.Equal(carte.Count, tous.Count);

        var ecarts = carte
            .Where(ligne => CountryUtils.GetRegion(ligne.Key) != ligne.Value)
            .Select(ligne => $"{ligne.Key} : {CountryUtils.GetRegion(ligne.Key)} au lieu de {ligne.Value}")
            .ToList();
        Assert.True(ecarts.Count == 0, string.Join(" ; ", ecarts));
    }

    [Fact]
    public void GetRegion_cas_nommes()
    {
        Assert.Equal("Europe", CountryUtils.GetRegion("PL"));
        Assert.Equal("Europe", CountryUtils.GetRegion("SE"));
        Assert.Equal("Asie", CountryUtils.GetRegion("JP"));
        Assert.Equal("Afrique du Nord", CountryUtils.GetRegion("SD"));
        Assert.Equal("Afrique de l'Est", CountryUtils.GetRegion("SS"));
        Assert.Equal("Unknown", CountryUtils.GetRegion("ZZ"));
    }

    [Fact]
    public void IsInAfrica_vrai_pour_les_54_pays_d_Afrique_et_eux_seuls()
    {
        var carte = RegionParPays();
        var africains = carte.Where(ligne => RegionsAfricaines.Contains(ligne.Value)).Select(ligne => ligne.Key).ToList();
        Assert.Equal(54, africains.Count);

        foreach (var (iso2, region) in carte)
        {
            Assert.True(CountryUtils.IsInAfrica(iso2) == RegionsAfricaines.Contains(region), $"{iso2} ({region})");
        }

        Assert.True(CountryUtils.IsInAfrica("SD"));
        Assert.True(CountryUtils.IsInAfrica("SS"));
        // Un code inconnu n'est pas un pays d'Afrique.
        Assert.False(CountryUtils.IsInAfrica("ZZ"));
    }

    [Fact]
    public void Les_recherches_par_indicatif_devise_et_nom_rendent_le_pays_attendu()
    {
        Assert.Equal("US", CountryUtils.GetCountryByPhoneCode("1")?.Iso2);
        Assert.Equal("RU", CountryUtils.GetCountryByPhoneCode("7")?.Iso2);
        Assert.Equal("FR", CountryUtils.GetCountryByCurrency("EUR")?.Iso2);
        Assert.Equal("US", CountryUtils.GetCountryByCurrency("USD")?.Iso2);
        Assert.Equal("AU", CountryUtils.GetCountryByCurrency("AUD")?.Iso2);
        Assert.Equal("SN", CountryUtils.GetCountryByName("Sénégal")?.Iso2);
        Assert.Equal("RU", CountryUtils.GetCountryByName("Russie")?.Iso2);
        Assert.Equal("BY", CountryUtils.GetCountryByName("Bélarus")?.Iso2);
    }

    [Fact]
    public void GetCountriesByRegion_rend_la_region_exacte_avant_toute_recherche_partielle()
    {
        var asie = CountryUtils.GetCountriesByRegion("Asie").Select(pays => pays.Iso2).ToList();
        Assert.Contains("JP", asie);
        Assert.DoesNotContain("KZ", asie);

        var asieCentrale = CountryUtils.GetCountriesByRegion("asie centrale").Select(pays => pays.Iso2).OrderBy(c => c, StringComparer.Ordinal);
        Assert.Equal(new[] { "KG", "KZ", "TJ", "TM", "UZ" }, asieCentrale);

        // Sans libellé exact, la recherche partielle reste possible.
        var afrique = CountryUtils.GetCountriesByRegion("Afrique").Select(pays => pays.Iso2).ToList();
        Assert.Contains("ZA", afrique);
        Assert.Contains("KE", afrique);
        Assert.DoesNotContain("FR", afrique);

        Assert.Empty(CountryUtils.GetCountriesByRegion("Atlantide"));
    }

    [Fact]
    public void Les_tableaux_de_RegionInfo_suivent_GetRegion()
    {
        static string[] Pays(params string[] regions)
        {
            return CountryUtils.GetAllCountries()
                .Where(pays => regions.Contains(CountryUtils.GetRegion(pays.Iso2)))
                .Select(pays => pays.Iso2)
                .OrderBy(code => code, StringComparer.Ordinal)
                .ToArray();
        }

        static string[] Tries(string[] codes) => codes.OrderBy(code => code, StringComparer.Ordinal).ToArray();

        Assert.Equal(Pays("UEMOA"), Tries(RegionInfo.UEMOA_Countries));
        Assert.Equal(Pays("CEMAC"), Tries(RegionInfo.CEMAC_Countries));
        Assert.Equal(Pays("Maghreb"), Tries(RegionInfo.Maghreb_Countries));
        Assert.Equal(Pays("UEMOA", "Afrique de l'Ouest"), Tries(RegionInfo.WestAfrica_Countries));
        Assert.Equal(Pays("CEMAC", "Afrique Centrale"), Tries(RegionInfo.CentralAfrica_Countries));
        Assert.Equal(Pays("Afrique de l'Est"), Tries(RegionInfo.EastAfrica_Countries));
        Assert.Equal(Pays("Afrique Australe"), Tries(RegionInfo.SouthernAfrica_Countries));
    }

    [Fact]
    public void La_Libye_est_au_Maghreb_et_le_Mozambique_en_Afrique_australe()
    {
        Assert.Equal("Maghreb", CountryUtils.GetRegion("LY"));
        Assert.Equal("Afrique Australe", CountryUtils.GetRegion("MZ"));
        Assert.False(CountryUtils.IsInCentralAfrica("MZ"));
    }

    [Fact]
    public void Chaque_pays_a_un_nom_une_capitale_un_indicatif_et_une_langue_bien_formes()
    {
        // Contrôle la forme de chaque donnée, pas son exactitude.
        var ecarts = CountryUtils.GetAllCountries()
            .Where(pays => string.IsNullOrWhiteSpace(pays.Name)
                || string.IsNullOrWhiteSpace(pays.Capital)
                || pays.PhoneCode.Length is < 1 or > 4
                || !pays.PhoneCode.All(char.IsAsciiDigit)
                || pays.LanguageCode.Length != 2
                || !pays.LanguageCode.All(char.IsAsciiLetterLower))
            .Select(pays => $"{pays.Iso2} [{pays.Name}] [{pays.Capital}] [{pays.PhoneCode}] [{pays.LanguageCode}]")
            .ToList();

        Assert.True(ecarts.Count == 0, string.Join(" ; ", ecarts));
    }

    [Fact]
    public void GetCountriesByRegion_rend_les_pays_par_ordre_de_nom()
    {
        var noms = CountryUtils.GetCountriesByRegion("Asie centrale").Select(pays => pays.Name);

        Assert.Equal(new[] { "Kazakhstan", "Kirghizistan", "Ouzbékistan", "Tadjikistan", "Turkménistan" }, noms);
    }
}
