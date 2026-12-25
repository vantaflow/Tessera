using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class ValidationUtilsTests
{
    private const string IbanValide = "FR7630006000011234567890189";
    private const string CarteValide = "4532015112830366";

    [Fact]
    public void IsValidIban_accepte_un_IBAN_juste_et_refuse_une_cle_fausse()
    {
        Assert.True(ValidationUtils.IsValidIban(IbanValide));
        Assert.False(ValidationUtils.IsValidIban("FR7630006000011234567890188"));
    }

    [Fact]
    public void FormatIban_groupe_par_quatre()
    {
        Assert.Equal("FR76 3000 6000 0112 3456 7890 189", ValidationUtils.FormatIban(IbanValide));
    }

    [Fact]
    public void IsValidCreditCard_applique_la_cle_de_Luhn()
    {
        Assert.True(ValidationUtils.IsValidCreditCard(CarteValide));
        Assert.False(ValidationUtils.IsValidCreditCard("4532015112830367"));
    }

    [Fact]
    public void GetCreditCardType_reconnait_Visa()
    {
        Assert.Equal("Visa", ValidationUtils.GetCreditCardType(CarteValide));
    }

    [Fact]
    public void MaskCreditCard_ne_laisse_que_les_quatre_derniers_chiffres()
    {
        Assert.Equal("************0366", ValidationUtils.MaskCreditCard(CarteValide));
    }

    [Fact]
    public void IsValidBic_accepte_onze_caracteres_et_refuse_quatre()
    {
        Assert.True(ValidationUtils.IsValidBic("BNPAFRPPXXX"));
        Assert.False(ValidationUtils.IsValidBic("BNPA"));
    }

    [Fact]
    public void IsValidIPv4_refuse_un_octet_superieur_a_255()
    {
        Assert.True(ValidationUtils.IsValidIPv4("192.168.1.1"));
        Assert.False(ValidationUtils.IsValidIPv4("256.1.1.1"));
    }

    [Fact]
    public void IsValidMacAddress_exige_six_octets()
    {
        Assert.True(ValidationUtils.IsValidMacAddress("00:1B:63:84:45:E6"));
        Assert.False(ValidationUtils.IsValidMacAddress("00:1B:63:84:45"));
    }

    // Clé de TVA française = (12 + 3 × (SIREN mod 97)) mod 97, sur deux chiffres.
    private static readonly string[] TvaFrancaisesJustes = { "FR32123456789", "FR15345678901", "FR03123456844" };
    private static readonly string[] TvaFrancaisesFausses = { "FR12345678901", "FR33123456789", "FR31123456789" };
    private static readonly string?[] CodesPaysFrance = { null, "FR", "fr" };

    [Fact]
    public void IsValidVatNumber_FR_cle_juste_vrai_avec_ou_sans_code_pays()
    {
        foreach (var numero in TvaFrancaisesJustes)
        {
            foreach (var pays in CodesPaysFrance)
            {
                Assert.True(ValidationUtils.IsValidVatNumber(numero, pays), $"{numero} / {pays ?? "sans pays"}");
            }
        }
    }

    [Fact]
    public void IsValidVatNumber_FR_cle_fausse_faux_avec_ou_sans_code_pays()
    {
        foreach (var numero in TvaFrancaisesFausses)
        {
            foreach (var pays in CodesPaysFrance)
            {
                Assert.False(ValidationUtils.IsValidVatNumber(numero, pays), $"{numero} / {pays ?? "sans pays"}");
            }
        }
    }

    [Fact]
    public void IsValidVatNumber_FR_ignore_espaces_points_tirets_et_casse()
    {
        Assert.True(ValidationUtils.IsValidVatNumber("fr 32 123.456-789"));
        Assert.True(ValidationUtils.IsValidVatNumber("fr 32 123.456-789", "FR"));
    }

    [Fact]
    public void IsValidVatNumber_FR_refuse_les_formes_incompletes()
    {
        var incompletes = new[] { "FR123456789", "FR3212345678", "FR321234567890", "FRIO123456789" };

        foreach (var numero in incompletes)
        {
            Assert.False(ValidationUtils.IsValidVatNumber(numero), numero);
            Assert.False(ValidationUtils.IsValidVatNumber(numero, "FR"), numero + " / FR");
        }
    }

    [Fact]
    public void IsValidVatNumber_refuse_un_prefixe_qui_contredit_le_code_pays()
    {
        Assert.False(ValidationUtils.IsValidVatNumber("DE123456789", "FR"));
        Assert.False(ValidationUtils.IsValidVatNumber("FR32123456789", "DE"));
    }

    [Fact]
    public void IsValidVatNumber_meme_resultat_avec_ou_sans_code_pays_hors_France()
    {
        Assert.True(ValidationUtils.IsValidVatNumber("DE136695976"));
        Assert.True(ValidationUtils.IsValidVatNumber("DE136695976", "DE"));
        Assert.True(ValidationUtils.IsValidVatNumber("ATU13585627"));
        Assert.True(ValidationUtils.IsValidVatNumber("ATU13585627", "AT"));
        Assert.True(ValidationUtils.IsValidVatNumber("NL004495445B01"));
        Assert.True(ValidationUtils.IsValidVatNumber("NL004495445B01", "NL"));
        Assert.False(ValidationUtils.IsValidVatNumber("DE12345678"));
        Assert.False(ValidationUtils.IsValidVatNumber("DE12345678", "DE"));
    }

    [Fact]
    public void IsValidCreditCard_refuse_les_chiffres_non_ASCII()
    {
        // Les mêmes chiffres en pleine chasse : des « chiffres » pour .NET, pas pour un numéro de carte.
        Assert.False(ValidationUtils.IsValidCreditCard("４５３２０１５１１２８３０３６６"));
        Assert.False(ValidationUtils.IsValidCreditCard("٤٥٣٢٠١٥١١٢٨٣٠٣٦٦"));
    }

    [Theory]
    [InlineData("4532 0151 1283 0366")]
    [InlineData("4532-0151-1283-0366")]
    [InlineData("4111111111119")]              // 13 chiffres, le minimum
    [InlineData("4111111111111111110")]        // 19 chiffres, le maximum
    public void IsValidCreditCard_accepte_les_separateurs_et_les_longueurs_limites(string numero)
    {
        Assert.True(ValidationUtils.IsValidCreditCard(numero));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("411111111117")]               // clé juste, 12 chiffres
    [InlineData("41111111111111111115")]       // clé juste, 20 chiffres
    [InlineData("453201511283036@")]           // « @ » vaudrait 16 dans le calcul de la clé
    public void IsValidCreditCard_refuse_le_vide_les_longueurs_hors_limites_et_les_autres_caracteres(string numero)
    {
        Assert.False(ValidationUtils.IsValidCreditCard(numero));
    }
}
