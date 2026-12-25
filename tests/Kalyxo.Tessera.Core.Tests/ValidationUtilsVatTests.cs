using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

/// <summary>
/// TVA des 27 États de l'Union européenne et du Royaume-Uni.
/// Les numéros « réels » sont des numéros d'entreprises ou d'administrations publiquement connus,
/// ou l'exemple publié par l'administration du pays.
/// </summary>
public class ValidationUtilsVatTests
{
    // Pays, numéro réel sans préfixe, position du caractère à modifier pour fausser la clé.
    public static TheoryData<string, string, int> NumerosReelsACle => new()
    {
        { "AT", "U13585627", 8 }, { "AT", "U33864707", 8 },
        { "BE", "0203201340", 9 }, { "BE", "0417497106", 9 },
        { "DE", "136695976", 8 }, { "DE", "129274202", 8 }, { "DE", "811907980", 8 },
        { "DK", "22756214", 7 }, { "DK", "24256790", 7 }, { "DK", "54562519", 7 },
        { "EL", "094019245", 8 }, { "EL", "094014201", 8 },
        { "ES", "A28015865", 7 }, { "ES", "A48265169", 7 }, { "ES", "B84818442", 7 },
        { "FI", "01120389", 7 }, { "FI", "19274001", 7 },
        { "FR", "40303265045", 10 }, { "FR", "59542051180", 10 }, { "FR", "03552081317", 10 },
        { "GB", "220430231", 8 }, { "GB", "232177091", 8 }, { "GB", "117223643", 8 },
        { "HR", "81793146560", 10 }, { "HR", "33392005961", 10 },
        { "HU", "10773381", 7 }, { "HU", "12892312", 7 },
        { "IE", "6388047V", 6 }, { "IE", "9692928F", 6 }, { "IE", "3668997OH", 6 },
        { "IT", "00905811006", 10 }, { "IT", "00488410010", 10 }, { "IT", "00159560366", 10 },
        { "LU", "26375245", 7 }, { "LU", "20260743", 7 },
        { "NL", "004495445B01", 8 }, { "NL", "009291477B01", 8 },
        { "PL", "7740001454", 9 }, { "PL", "7342867148", 9 },
        { "PT", "500697256", 8 }, { "PT", "503504564", 8 }, { "PT", "500100144", 8 },
        { "SE", "556012579001", 9 }, { "SE", "556016068001", 9 }, { "SE", "556703748501", 9 },
        { "SK", "2020317068", 9 }, { "SK", "2021853504", 9 },
    };

    // Pays en contrôle de format seul : un numéro au bon format, puis un numéro au mauvais format.
    public static TheoryData<string, string, string> FormatsSeuls => new()
    {
        { "BG", "123456789", "12345678" }, { "BG", "1234567890", "12345678901" },
        { "CY", "12345678X", "123456789" },
        { "CZ", "12345678", "1234567" }, { "CZ", "1234567890", "12345678901" },
        { "EE", "123456789", "12345678" },
        { "LT", "123456789", "1234567890" }, { "LT", "123456789012", "12345678901" },
        { "LV", "12345678901", "1234567890" },
        { "MT", "12345678", "123456789" },
        { "RO", "12", "1" }, { "RO", "1234567890", "12345678901" },
        { "SI", "12345678", "1234567" },
    };

    private static string AvecUnChiffreModifie(string numero, int position)
    {
        var caracteres = numero.ToCharArray();
        caracteres[position] = caracteres[position] == '9' ? '0' : (char)(caracteres[position] + 1);
        return new string(caracteres);
    }

    [Theory]
    [MemberData(nameof(NumerosReelsACle))]
    public void IsValidVatNumber_accepte_un_numero_reel_avec_ou_sans_code_pays(string pays, string numero, int position)
    {
        Assert.InRange(position, 0, numero.Length - 1);
        Assert.True(ValidationUtils.IsValidVatNumber(pays + numero), pays + numero);
        Assert.True(ValidationUtils.IsValidVatNumber(pays + numero, pays), $"{pays}{numero} / {pays}");
        Assert.True(ValidationUtils.IsValidVatNumber(numero, pays), $"{numero} / {pays}");
    }

    [Theory]
    [MemberData(nameof(NumerosReelsACle))]
    public void IsValidVatNumber_refuse_le_meme_numero_avec_un_chiffre_modifie(string pays, string numero, int position)
    {
        var fausse = AvecUnChiffreModifie(numero, position);

        Assert.False(ValidationUtils.IsValidVatNumber(pays + fausse), pays + fausse);
        Assert.False(ValidationUtils.IsValidVatNumber(pays + fausse, pays), $"{pays}{fausse} / {pays}");
        Assert.False(ValidationUtils.IsValidVatNumber(fausse, pays), $"{fausse} / {pays}");
    }

    [Theory]
    [MemberData(nameof(FormatsSeuls))]
    public void IsValidVatNumber_controle_le_format_des_pays_sans_cle(string pays, string bonFormat, string mauvaisFormat)
    {
        Assert.True(ValidationUtils.IsValidVatNumber(pays + bonFormat), pays + bonFormat);
        Assert.True(ValidationUtils.IsValidVatNumber(bonFormat, pays), $"{bonFormat} / {pays}");
        Assert.False(ValidationUtils.IsValidVatNumber(pays + mauvaisFormat), pays + mauvaisFormat);
        Assert.False(ValidationUtils.IsValidVatNumber(mauvaisFormat, pays), $"{mauvaisFormat} / {pays}");
        Assert.False(ValidationUtils.IsValidVatNumber(pays + "ABCDEFGH"), pays + "ABCDEFGH");
    }

    [Fact]
    public void IsValidVatNumber_NL_accepte_l_exemple_officiel_des_entrepreneurs_individuels()
    {
        // Exemple publié par l'administration fiscale néerlandaise pour les numéros émis depuis 2020 (modulo 97).
        Assert.True(ValidationUtils.IsValidVatNumber("NL000099998B57"));
        Assert.True(ValidationUtils.IsValidVatNumber("NL000099998B57", "NL"));
        Assert.False(ValidationUtils.IsValidVatNumber("NL000099998B58"));
    }

    [Fact]
    public void IsValidVatNumber_GB_accepte_un_numero_de_succursale_a_douze_chiffres()
    {
        Assert.True(ValidationUtils.IsValidVatNumber("GB220430231001"));
        Assert.False(ValidationUtils.IsValidVatNumber("GB220430232001"));
        Assert.False(ValidationUtils.IsValidVatNumber("GB2204302310"));
    }

    [Fact]
    public void IsValidVatNumber_accepte_GR_comme_EL()
    {
        Assert.True(ValidationUtils.IsValidVatNumber("EL094019245"));
        Assert.True(ValidationUtils.IsValidVatNumber("GR094019245"));
        Assert.True(ValidationUtils.IsValidVatNumber("EL094019245", "GR"));
        Assert.True(ValidationUtils.IsValidVatNumber("GR094019245", "EL"));
        Assert.True(ValidationUtils.IsValidVatNumber("094019245", "GR"));
        Assert.False(ValidationUtils.IsValidVatNumber("GR094019246"));
    }

    [Fact]
    public void IsValidVatNumber_refuse_un_code_pays_hors_des_28()
    {
        foreach (var pays in new[] { "US", "MA", "ZZ", "XI", "CH", "NO" })
        {
            Assert.False(ValidationUtils.IsValidVatNumber(pays + "123456789"), pays + "123456789");
            Assert.False(ValidationUtils.IsValidVatNumber("123456789", pays), $"123456789 / {pays}");
        }

        Assert.False(ValidationUtils.IsValidVatNumber("123456789", "FRA"));
    }

    [Fact]
    public void IsValidVatNumber_refuse_les_chiffres_non_ASCII()
    {
        // Chiffres arabes-indiens : ce sont des « chiffres » pour .NET, pas pour un numéro de TVA.
        Assert.False(ValidationUtils.IsValidVatNumber("DE١٣٦٦٩٥٩٧٦"));
        Assert.False(ValidationUtils.IsValidVatNumber("EE١٢٣٤٥٦٧٨٩"));
    }

    [Fact]
    public void IsValidVatNumber_ES_controle_les_numeros_de_personnes()
    {
        // DNI : la lettre est celle du nombre modulo 23 ; NIE : X, Y ou Z compte pour 0, 1 ou 2.
        Assert.True(ValidationUtils.IsValidVatNumber("ES12345678Z"));
        Assert.False(ValidationUtils.IsValidVatNumber("ES12345678A"));
        Assert.True(ValidationUtils.IsValidVatNumber("ESX1234567L"));
        Assert.False(ValidationUtils.IsValidVatNumber("ESX1234567T"));
        // Organisme public : le contrôle est une lettre.
        Assert.True(ValidationUtils.IsValidVatNumber("ESQ2826000H"));
    }

    [Theory]
    [InlineData("DK00000000")]
    [InlineData("FI00000000")]
    [InlineData("HU00000000")]
    [InlineData("LU00000000")]
    [InlineData("PL0000000000")]
    [InlineData("PT000000000")]
    [InlineData("EL000000000")]
    [InlineData("GB000000000")]
    [InlineData("IT00000000000")]
    [InlineData("SE000000000000")]
    [InlineData("SK0000000000")]
    [InlineData("NL000000000B00")]
    [InlineData("IE0000000W")]
    [InlineData("ES00000000T")]
    [InlineData("EE000000000")]
    [InlineData("RO00")]
    public void IsValidVatNumber_refuse_un_numero_tout_a_zero(string numero)
    {
        Assert.False(ValidationUtils.IsValidVatNumber(numero), numero);
    }

    [Theory]
    [InlineData("ESK1234567L")]       // Espagne : personnes sans DNI (K, L, M)
    [InlineData("ESL1234567A")]
    [InlineData("ESM1234567Z")]
    [InlineData("IE1A23456B")]        // Irlande : ancienne forme
    [InlineData("IE8Z49289F")]
    [InlineData("FR0J123456789")]     // France : clé contenant une lettre
    [InlineData("FRK7399859412")]
    [InlineData("GBGD001")]           // Royaume-Uni : administrations
    [InlineData("GBHA599")]
    public void IsValidVatNumber_accepte_sur_leur_format_les_familles_sans_cle_prouvee(string numero)
    {
        Assert.True(ValidationUtils.IsValidVatNumber(numero), numero);
        Assert.True(ValidationUtils.IsValidVatNumber(numero, numero.Substring(0, 2)), numero + " avec pays");
    }

    [Theory]
    [InlineData("ESK123456L")]        // sept chiffres attendus
    [InlineData("IE1A2345B")]
    [InlineData("FRI0123456789")]     // I et O ne sont pas admis dans la clé
    [InlineData("FRO0123456789")]
    [InlineData("FRAB12345678")]
    [InlineData("GBGD500")]           // GD : 000 à 499
    [InlineData("GBHA499")]           // HA : 500 à 999
    [InlineData("GBGD01")]
    public void IsValidVatNumber_refuse_ces_familles_hors_format(string numero)
    {
        Assert.False(ValidationUtils.IsValidVatNumber(numero), numero);
    }

    [Fact]
    public void IsValidVatNumber_ignore_tous_les_blancs_y_compris_insecables()
    {
        Assert.True(ValidationUtils.IsValidVatNumber("FR\u00A040\u202F303\u00A0265\u00A0045"));
        Assert.True(ValidationUtils.IsValidVatNumber("FR 40\t303 265 045", "FR"));
    }

    [Fact]
    public void IsValidVatNumber_sans_prefixe_ni_code_pays_rend_faux()
    {
        // Sans préfixe, le pays ne peut pas être deviné : il faut le donner.
        Assert.False(ValidationUtils.IsValidVatNumber("40303265045"));
        Assert.True(ValidationUtils.IsValidVatNumber("40303265045", "FR"));
        Assert.False(ValidationUtils.IsValidVatNumber("A28015865"));
        Assert.True(ValidationUtils.IsValidVatNumber("A28015865", "ES"));
    }

    [Fact]
    public void IsValidVatNumber_FR_cle_a_deux_lettres_egale_a_un_code_pays_exige_le_prefixe_FR()
    {
        // « DE » est une clé française possible, et aussi le préfixe allemand : sans le préfixe FR,
        // le numéro est lu comme allemand et refusé pour la France.
        Assert.True(ValidationUtils.IsValidVatNumber("FRDE123456789"));
        Assert.True(ValidationUtils.IsValidVatNumber("FRDE123456789", "FR"));
        Assert.False(ValidationUtils.IsValidVatNumber("DE123456789", "FR"));
    }

    [Fact]
    public void IsValidVatNumber_GB_refuse_GD000_comme_tout_numero_a_zero()
    {
        Assert.False(ValidationUtils.IsValidVatNumber("GBGD000"));
        Assert.True(ValidationUtils.IsValidVatNumber("GBGD499"));
        Assert.True(ValidationUtils.IsValidVatNumber("GBHA500"));
        Assert.True(ValidationUtils.IsValidVatNumber("GBHA999"));
    }

    [Theory]
    [InlineData("AT", "X13585627")]            // la lettre U est obligatoire
    [InlineData("AT", "U135856271")]
    [InlineData("AT", "U1358562A")]
    [InlineData("BE", "2032013408")]           // clé juste, mais premier chiffre ni 0 ni 1
    [InlineData("BE", "020320134")]
    [InlineData("CY", "1BCDEFGHX")]
    [InlineData("CY", "123456789X")]
    [InlineData("EE", "12345678A")]
    [InlineData("ES", "A2801586")]
    [InlineData("ES", "A2801X865")]
    [InlineData("ES", "T28015865")]            // T n'est pas une lettre de société
    [InlineData("ES", "K123456XL")]            // personnes sans DNI : sept chiffres puis une lettre
    [InlineData("ES", "K12345671")]
    [InlineData("IE", "638804V")]
    [InlineData("IE", "AA23456B")]             // ancienne forme : un chiffre, une lettre, cinq chiffres, une lettre
    [InlineData("IE", "1A2345XB")]
    [InlineData("IE", "1A234567")]
    [InlineData("IE", "1A23456BC")]
    [InlineData("IE", "63880X7V")]
    [InlineData("IE", "3668997O1")]            // la seconde lettre ne peut pas être un chiffre
    [InlineData("NL", "004495445A01")]
    [InlineData("NL", "004495445B011")]
    [InlineData("NL", "004495445B0X")]
    [InlineData("NL", "00449544XB01")]
    [InlineData("PT", "50069725")]
    [InlineData("PT", "50069725A")]
    public void IsValidVatNumber_refuse_une_forme_fausse_meme_proche_d_un_numero_juste(string pays, string numero)
    {
        Assert.False(ValidationUtils.IsValidVatNumber(pays + numero), pays + numero);
        Assert.False(ValidationUtils.IsValidVatNumber(numero, pays), $"{numero} / {pays}");
    }

    [Theory]
    [InlineData("ES01234567L")]                // numéros de personne commençant par 0 et par 9
    [InlineData("ES98765432M")]
    [InlineData("IE6388047VW")]                // W compte pour zéro dans la clé
    [InlineData("PT500100080")]                // clé calculée égale à 10, écrite 0
    public void IsValidVatNumber_accepte_les_valeurs_limites_des_cles(string numero)
    {
        Assert.True(ValidationUtils.IsValidVatNumber(numero), numero);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-.-")]                        // plus rien une fois les séparateurs retirés
    [InlineData("F")]
    [InlineData("FR")]
    public void IsValidVatNumber_refuse_un_texte_vide_ou_reduit_au_prefixe(string numero)
    {
        Assert.False(ValidationUtils.IsValidVatNumber(numero));
        Assert.False(ValidationUtils.IsValidVatNumber(numero, "FR"));
    }

    [Theory]
    [MemberData(nameof(NumerosReelsACle))]
    public void CheckVatNumber_dit_la_cle_verifiee_pour_chaque_pays_a_cle(string pays, string numero, int position)
    {
        Assert.Equal(new VatNumberCheck(true, pays, true), ValidationUtils.CheckVatNumber(pays + numero));
        Assert.Equal(new VatNumberCheck(false, pays, false), ValidationUtils.CheckVatNumber(pays + AvecUnChiffreModifie(numero, position)));
    }

    [Theory]
    [MemberData(nameof(FormatsSeuls))]
    public void CheckVatNumber_ne_dit_pas_la_cle_verifiee_quand_seul_le_format_l_est(string pays, string bonFormat, string mauvaisFormat)
    {
        Assert.Equal(new VatNumberCheck(true, pays, false), ValidationUtils.CheckVatNumber(pays + bonFormat));
        Assert.Equal(new VatNumberCheck(false, pays, false), ValidationUtils.CheckVatNumber(pays + mauvaisFormat));
    }

    [Theory]
    [InlineData("ES", "K1234567L")]
    [InlineData("ES", "L1234567A")]
    [InlineData("ES", "M1234567Z")]
    [InlineData("IE", "1A23456B")]
    [InlineData("FR", "0J123456789")]
    [InlineData("FR", "K7399859412")]
    [InlineData("GB", "GD001")]
    [InlineData("GB", "HA599")]
    public void CheckVatNumber_signale_les_familles_sans_cle_des_pays_a_cle(string pays, string numero)
    {
        Assert.Equal(new VatNumberCheck(true, pays, false), ValidationUtils.CheckVatNumber(numero, pays));
    }

    [Fact]
    public void CheckVatNumber_ne_nomme_un_pays_que_s_il_est_connu()
    {
        Assert.Equal(new VatNumberCheck(false, null, false), ValidationUtils.CheckVatNumber("FR40303265045", "US"));
        Assert.Equal(new VatNumberCheck(false, null, false), ValidationUtils.CheckVatNumber("US123456789"));
        Assert.Equal(new VatNumberCheck(false, null, false), ValidationUtils.CheckVatNumber("123456789"));
        Assert.Equal(new VatNumberCheck(false, null, false), ValidationUtils.CheckVatNumber(" "));
        Assert.Equal(new VatNumberCheck(false, "FR", false), ValidationUtils.CheckVatNumber(" ", "FR"));
        Assert.Equal(new VatNumberCheck(false, "FR", false), ValidationUtils.CheckVatNumber("DE136695976", "FR"));
    }
}
