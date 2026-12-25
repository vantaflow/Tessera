using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class PhoneUtilsTests
{
    [Fact]
    public void IsValidPhoneNumber_accepte_un_mobile_senegalais()
    {
        Assert.True(PhoneUtils.IsValidPhoneNumber("+221771234567", "SN"));
    }

    [Fact]
    public void FormatPhoneNumber_rend_le_numero_au_format_international()
    {
        Assert.Equal("+221 77 123 45 67", PhoneUtils.FormatPhoneNumber("771234567", "SN"));
    }

    [Fact]
    public void FormatPhoneNumberInternational_ajoute_l_indicatif()
    {
        Assert.Equal("+221 77 123 45 67", PhoneUtils.FormatPhoneNumberInternational("771234567", "SN"));
    }

    [Fact]
    public void GetPhonePatternsByRegion_Asie_ne_contient_pas_l_Asie_centrale()
    {
        var asie = PhoneUtils.GetPhonePatternsByRegion("Asie").Select(motif => motif.CountryCode).ToList();
        var asieCentrale = PhoneUtils.GetPhonePatternsByRegion("Asie centrale").Select(motif => motif.CountryCode).ToList();

        Assert.Contains("JP", asie);
        Assert.DoesNotContain("KZ", asie);
        Assert.Contains("KZ", asieCentrale);
    }
}
