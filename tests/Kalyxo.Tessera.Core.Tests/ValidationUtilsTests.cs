using KBA.CoreUtilities.Utilities;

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
}
