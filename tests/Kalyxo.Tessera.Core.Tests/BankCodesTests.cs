using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class BankCodesTests
{
    // Un exemple par pays (registre IBAN et php-iban), sauf l'Algérie dont aucun exemple publié à clé juste n'a été trouvé.
    private static readonly string[] Exemples =
    {
        "AD1200012030200359100100", "AE070331234567890123456", "AL47212110090000000235698741",
        "AO06005100001432784710124", "AT611904300234573201", "AZ21NABZ00000000137010001944",
        "BA391290079401028494", "BE68539007547034", "BF42BF0840101300463574000390",
        "BG80BNBG96611020345678", "BH67BMAG00001299123456", "BI4210000100010000332045181",
        "BJ66BJ0610100100144390000769", "BR1800000000141455123924100C2", "BY13NBRB3600900000002Z00AB00",
        "CF4220001000010120069700160", "CG3930013020003710721836132", "CH9300762011623852957",
        "CI93CI0080111301134291200589", "CM2110001068609756866000128", "CR05015202001026284066",
        "CV64000200000054146910118", "CY17002001280000001200527600", "CZ6508000000192000145399",
        "DE89370400440532013000", "DJ2100010000000154000100186", "DK5000400440116243",
        "DO28BAGR00000001212453611324", "EE382200221020145685", "EG380019000500000000263180002",
        "ES9121000418450200051332", "FI2112345600000785", "FK88SC123456789012",
        "FO6264600001631634", "FR1420041010050500013M02606", "GA2142001007341520000106963",
        "GB29NWBK60161331926819", "GE29NB0000000101904917", "GI75NWBK000000007099453",
        "GL8964710001000206", "GQ7050002001003715228190196", "GR1601101250000000012300695",
        "GT82TRAJ01020000001210029690", "GW68GW1430100118000768700666", "HN88CABF00000000000250005469",
        "HR1210010051863000160", "HU42117730161111101800000000", "IE29AIBK93115212345678",
        "IL620108000000099999999", "IQ98NBIQ850123456789012", "IR081234123412341234123412",
        "IS140159260076545510730339", "IT60X0542811101000000123456", "JO94CBJO0010000000000131000302",
        "KM4600005000010010904400137", "KW81CBKU0000000000001234560101", "KZ86125KZT5004100100",
        "LB62099900000001001901229114", "LC55HEMM000100010012001200023015", "LI21088100002324013AA",
        "LT121000011101001000", "LU280019400644750000", "LV80BANK0000435195001",
        "LY83002048000020100120361", "MA64011519000001205000534921", "MC5811222000010123456789030",
        "MD24AG000225100013104168", "ME25505000012345678951", "MG4600004000010720870117432",
        "MK07250120000058984", "ML13ML0160120102600100668497", "MN121234123456789123",
        "MR1300020001010000123456753", "MT84MALT011000012345MTLCAST001S", "MU17BOMM0101101030300200000MUR",
        "MZ59000100000000077076357", "NE58NE0380100100130305000268", "NI45BAPR00000013000003558124",
        "NL91ABNA0417164300", "NO9386011117947", "OM810180000001299123456",
        "PK36SCBL0000001123456702", "PL61109010140000071219812874", "PS92PALS000000000400123456702",
        "PT50000201231234567890154", "QA58DOHB00001234567890ABCDEFG", "RO49AAAA1B31007593840000",
        "RS35260005601001611379", "RU0304452522540817810538091310419", "SA0380000000608010167519",
        "SC18SSCB11010000000000001497USD", "SD2129010501234001", "SE4550000000058398257466",
        "SI56263300012039086", "SK3112000000198742637541", "SM86U0322509800000000270100",
        "SN08SN0100152000048500003035", "SO211000001001000100141", "ST23000100010051845310146",
        "SV62CENR00000000000000700025", "TD8960003000203710253860174", "TG53TG0090604310346500400070",
        "TL380080012345678910157", "TN5910006035183598478831", "TR330006100519786457841326",
        "UA213223130000026007233566001", "VA59001123000012345678", "VG96VPVG0000012345678901",
        "XK051212012345678906", "YE15CBYE0001018861234567891234",
    };

    private const string PaysHorsRegistre = "AO BF BJ CF CG CI CM CV DZ GA GQ GW IR KM MA MG ML MZ NE SN TD TG";

    // Donne sa clé juste à un compte : le défaut testé est alors le seul.
    private static string AvecCle(string pays, string compte)
    {
        var chiffres = string.Concat((compte + pays + "00").Select(c => char.IsAsciiLetterUpper(c) ? (c - 'A' + 10).ToString() : c.ToString()));
        var reste = chiffres.Aggregate(0, (r, c) => (r * 10 + (c - '0')) % 97);
        return pays + (98 - reste).ToString("D2") + compte;
    }

    [Fact]
    public void Un_exemple_de_chaque_pays_est_accepte()
    {
        Assert.Equal(110, Exemples.Select(iban => iban.Substring(0, 2)).Distinct().Count());
        Assert.All(Exemples, iban => Assert.Equal(BankCodeError.None, BankCodes.CheckIban(iban)));
        Assert.All(Exemples, iban => Assert.True(ValidationUtils.IsValidIban(iban), iban));
    }

    [Fact]
    public void Une_cle_changee_un_caractere_de_trop_ou_de_moins_est_refuse()
    {
        foreach (var iban in Exemples)
        {
            var cle = iban[3] == '1' ? '2' : '1';

            Assert.Equal(BankCodeError.Checksum, BankCodes.CheckIban(iban.Substring(0, 3) + cle + iban.Substring(4)));
            Assert.Equal(BankCodeError.Length, BankCodes.CheckIban(iban + "0"));
            Assert.NotEqual(BankCodeError.None, BankCodes.CheckIban(iban.Substring(0, iban.Length - 1)));
        }
    }

    [Fact]
    public void Les_pays_hors_registre_sont_acceptes_et_signales()
    {
        var hors = Exemples.Select(iban => iban.Substring(0, 2)).Append("DZ").Where(pays => !BankCodes.IsInIbanRegistry(pays));

        Assert.Equal(PaysHorsRegistre.Split(' '), hors.OrderBy(pays => pays, StringComparer.Ordinal));
        Assert.True(BankCodes.IsInIbanRegistry("FR"));
        Assert.True(BankCodes.IsInIbanRegistry("TN"));
        Assert.Equal(BankCodeError.None, BankCodes.CheckIban(AvecCle("DZ", "0010065003000005863000")));
        // Guinée-Bissau : deux longueurs selon les sources.
        Assert.Equal(BankCodeError.None, BankCodes.CheckIban(AvecCle("GW", "GW1430010101181800637")));
        Assert.Equal(BankCodeError.None, BankCodes.CheckIban(AvecCle("GW", "GW1430100118000768700666")));
    }

    [Theory]
    [InlineData("ZZ", "12345678901234", BankCodeError.Country)]
    [InlineData("US", "12345678901234", BankCodeError.Country)]
    [InlineData("FR", "2004101005050001", BankCodeError.Length)]
    [InlineData("DE", "3704004405320130000", BankCodeError.Length)]
    [InlineData("DE", "37040044053201300A", BankCodeError.Structure)]
    [InlineData("GB", "123412345698765432", BankCodeError.Structure)]
    [InlineData("MA", "01151900000120500053492A", BankCodeError.Structure)]
    public void Une_cle_juste_ne_suffit_pas(string pays, string compte, BankCodeError attendu)
    {
        var iban = AvecCle(pays, compte);

        Assert.Equal(attendu, BankCodes.CheckIban(iban));
        Assert.False(ValidationUtils.IsValidIban(iban));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("FR14")]
    [InlineData("1R1420041010050500013M02606")]
    [InlineData("FRA420041010050500013M02606")]
    [InlineData("FR14-2004-1010-0505-0001-3M02-606")]
    [InlineData("DE٨٩370400440532013000")]
    public void Un_texte_qui_n_est_pas_un_IBAN_est_refuse(string? iban)
    {
        Assert.Equal(BankCodeError.Format, BankCodes.CheckIban(iban!));
    }

    [Fact]
    public void Les_blancs_et_la_casse_sont_ignores()
    {
        Assert.Equal(BankCodeError.None, BankCodes.CheckIban(" gb82 west\u00A01234 5698\t7654 32 "));
        Assert.Equal(BankCodeError.None, BankCodes.CheckBic(" deut de ff "));
    }

    [Theory]
    [InlineData("DEUTDEFF", BankCodeError.None)]
    [InlineData("DEUTDEFF500", BankCodeError.None)]
    [InlineData("BCMAMAMC", BankCodeError.None)]
    [InlineData("SGBLJESH", BankCodeError.None)]          // Jersey, absent de la table des pays
    [InlineData("NCBVXKPR", BankCodeError.None)]          // Kosovo
    [InlineData("DEUTZZFF", BankCodeError.Country)]
    [InlineData("DEUTDEF", BankCodeError.Format)]
    [InlineData("DEUTDEFF50", BankCodeError.Format)]
    [InlineData("1EUTDEFF", BankCodeError.None)]          // ISO 9362:2014 : chiffres admis avant le pays
    [InlineData("1822DEFF", BankCodeError.None)]
    [InlineData("DEUTD1FF", BankCodeError.Format)]
    [InlineData("DEUT1EFF", BankCodeError.Format)]
    [InlineData("DEUTDEF-", BankCodeError.Format)]
    [InlineData("ДEUTDEFF", BankCodeError.Format)]
    [InlineData("", BankCodeError.Format)]
    public void Un_BIC_doit_avoir_la_bonne_forme_et_un_pays_qui_existe(string bic, BankCodeError attendu)
    {
        Assert.Equal(attendu, BankCodes.CheckBic(bic));
        Assert.Equal(attendu == BankCodeError.None, ValidationUtils.IsValidBic(bic));
    }

    [Fact]
    public void Chaque_pays_de_la_table_existe_pour_un_BIC()
    {
        Assert.All(CountryUtils.GetAllCountries(), pays => Assert.Equal(BankCodeError.None, BankCodes.CheckBic("ABCD" + pays.Iso2 + "XX")));
    }

    [Fact]
    public void Le_pays_et_la_mise_en_forme_portent_sur_le_texte_qui_a_ete_valide()
    {
        // Positions 5 et 6 du texte brut : « FR » ; du texte validé : « RU ».
        const string bic = "\tAAAFRUCC";

        Assert.Equal(BankCodeError.None, BankCodes.CheckBic(bic));
        Assert.Equal("RU", ValidationUtils.GetBicCountryCode(bic));

        const string iban = "\tFR14 2004\n1010\u00A00505 0001 3M02 606 ";
        Assert.Equal(BankCodeError.None, BankCodes.CheckIban(iban));
        Assert.Equal("FR", ValidationUtils.GetIbanCountryCode(iban));
        Assert.Equal("FR14 2004 1010 0505 0001 3M02 606", ValidationUtils.FormatIban(iban));
    }

    [Theory]
    [InlineData("AAAſFRPP")]          // s long (U+017F), dont la capitale est « S »
    [InlineData("AAAıFRPP")]          // i sans point
    public void Une_lettre_non_latine_n_est_pas_convertie_en_lettre_latine(string bic)
    {
        Assert.Equal(BankCodeError.Format, BankCodes.CheckBic(bic));
    }

    [Theory]
    [InlineData("DE01370400440532013032")]
    [InlineData("DE00370400440532013050")]
    [InlineData("DE99370400440532013014")]
    public void Une_cle_IBAN_jamais_emise_est_refusee_meme_si_la_division_tombe_juste(string iban)
    {
        Assert.Equal(BankCodeError.Checksum, BankCodes.CheckIban(iban));
    }

    [Fact]
    public void IsCountry_connait_les_codes_ISO_en_capitales()
    {
        Assert.True(BankCodes.IsCountry("SN"));
        Assert.True(BankCodes.IsCountry("XK"));
        Assert.False(BankCodes.IsCountry("ZZ"));
        Assert.False(BankCodes.IsCountry("sn"));
        Assert.False(BankCodes.IsCountry(null!));
    }
}
