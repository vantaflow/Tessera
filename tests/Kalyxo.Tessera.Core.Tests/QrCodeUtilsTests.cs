using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class QrCodeUtilsTests
{
    private static readonly byte[] SignaturePng = { 0x89, 0x50, 0x4E, 0x47 };

    [Fact]
    public void GenerateQrCode_rend_une_image_png()
    {
        var image = QrCodeUtils.GenerateQrCode("Test QR Code", 300, 300);

        Assert.Equal(SignaturePng, image.Take(4).ToArray());
    }

    [Fact]
    public void GetCurrencyDescription_XOF()
    {
        Assert.Equal("West African CFA Franc (XOF)", QrCodeUtils.GetCurrencyDescription("952"));
    }

    [Fact]
    public void GetCurrencyDescription_USD()
    {
        Assert.Equal("US Dollar (USD)", QrCodeUtils.GetCurrencyDescription("840"));
    }

    [Fact]
    public void GetCurrencyDescription_EUR()
    {
        Assert.Equal("Euro (EUR)", QrCodeUtils.GetCurrencyDescription("978"));
    }

    [Fact]
    public void GetCurrencyDescription_NGN()
    {
        Assert.Equal("Nigerian Naira (NGN)", QrCodeUtils.GetCurrencyDescription("566"));
    }

    [Fact]
    public void CreateEmvPaymentData_rend_un_paiement_valide_en_francs_CFA()
    {
        var paiement = EmvPaymentData.CreateDefault("Test Shop", "Dakar", 5000m);

        Assert.True(paiement.IsValid());
        Assert.Equal("952", paiement.CurrencyCode);
        Assert.Equal("SN", paiement.CountryCode);
        Assert.Equal(5000m, paiement.Amount);
    }

    [Fact]
    public void GenerateEmvPaymentQrCode_rend_une_chaine_EMV_au_CRC_valide()
    {
        var paiement = EmvPaymentData.CreateDefault("Test", "Dakar", 1000m);

        var donnees = QrCodeUtils.GenerateEmvPaymentQrCode(paiement);

        Assert.StartsWith("000201", donnees);
        Assert.Contains("5802SN5904Test6005Dakar", donnees);
        Assert.Matches("6304[0-9A-F]{4}$", donnees);
        Assert.True(QrCodeUtils.ValidateEmvQrCode(donnees));
    }

    [Theory]
    [InlineData("924", "Zimbabwe Gold (ZWG)")]
    [InlineData("925", "Sierra Leonean Leone (SLE)")]
    [InlineData("926", "Venezuelan Bolívar Digital (VED)")]
    [InlineData("975", "Bulgarian Lev (BGN)")]
    [InlineData("977", "Bosnian Convertible Mark (BAM)")]
    [InlineData("928", "Venezuelan Bolívar (VES)")]
    [InlineData("929", "Mauritanian Ouguiya (MRU)")]
    [InlineData("934", "Turkmenistani Manat (TMT)")]
    [InlineData("937", "Venezuelan Bolívar Fuerte (VEF)")]
    public void GetCurrencyDescription_suit_les_codes_numeriques_ISO_4217(string code, string description)
    {
        Assert.Equal(description, QrCodeUtils.GetCurrencyDescription(code));
    }
}
