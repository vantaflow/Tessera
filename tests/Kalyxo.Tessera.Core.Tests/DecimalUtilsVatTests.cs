using System.Globalization;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class DecimalUtilsVatTests
{
    private static decimal D(string texte) => decimal.Parse(texte, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("1000", "19.25", 0, "193")]        // 192,50 arrondi au plus loin de zéro
    [InlineData("1000", "19.25", 2, "192.50")]
    [InlineData("100", "5.5", 0, "6")]
    [InlineData("99.99", "20", 2, "20.00")]        // 19,998
    [InlineData("0", "20", 2, "0")]
    [InlineData("1000", "0", 0, "0")]
    [InlineData("-1000", "19.25", 0, "-193")]
    public void CalculateVatAmount_applique_le_taux_exact(string ht, string taux, int decimales, string tva)
    {
        Assert.Equal(D(tva), DecimalUtils.CalculateVatAmount(D(ht), D(taux), decimales));
    }

    [Theory]
    [InlineData("1193", "19.25", 0, "1000")]       // 1000,42
    [InlineData("119.25", "19.25", 2, "100.00")]
    [InlineData("105.50", "5.5", 2, "100.00")]
    [InlineData("1180", "18", 0, "1000")]
    public void RemoveVat_applique_le_taux_exact(string ttc, string taux, int decimales, string ht)
    {
        Assert.Equal(D(ht), DecimalUtils.RemoveVat(D(ttc), D(taux), decimales));
    }

    [Fact]
    public void ApplyVat_n_arrondit_qu_une_fois()
    {
        // 0,10 à 4,99996 % : 0,104999960. Un premier arrondi à quatre décimales (0,1050) donnerait 0,11.
        Assert.Equal(0.10m, DecimalUtils.ApplyVat(0.10m, 4.99996m, 2));
        Assert.Equal(1193m, DecimalUtils.ApplyVat(1000m, 19.25m, 0));
    }

    [Theory]
    [InlineData("1000", "19.25", 0, "1192.5", "1193")]
    [InlineData("1000", "2.125", 1, "1063.75", "1063.8")]
    public void CalculateSimpleInterest_applique_le_taux_exact(string capital, string taux, int decimales, string exact, string attendu)
    {
        var annees = taux == "19.25" ? 1 : 3;

        Assert.Equal(D(exact), D(capital) * (1 + D(taux) * annees / 100));
        Assert.Equal(D(attendu), DecimalUtils.CalculateSimpleInterest(D(capital), D(taux), annees, decimales));
    }

    [Theory]
    [InlineData("1000", "19.25", 0, false, "1000", "193", "1193")]
    [InlineData("1193", "19.25", 0, true, "1000", "193", "1193")]
    [InlineData("1000.50", "20", 2, false, "1000.50", "200.10", "1200.60")]
    [InlineData("0.01", "20", 2, true, "0.01", "0.00", "0.01")]
    [InlineData("-119.25", "19.25", 2, true, "-100.00", "-19.25", "-119.25")]     // avoir
    [InlineData("1.234", "19", 3, false, "1.234", "0.234", "1.468")]              // dinar tunisien
    public void BreakDownVat_rend_HT_TVA_et_TTC(string montant, string taux, int decimales, bool ttc, string net, string tva, string brut)
    {
        var detail = DecimalUtils.BreakDownVat(D(montant), D(taux), decimales, ttc);

        Assert.Equal(new VatBreakdown(D(net), D(tva), D(brut)), detail);
    }

    [Fact]
    public void BreakDownVat_verifie_toujours_HT_plus_TVA_egale_TTC()
    {
        string[] taux = { "0", "2.1", "5.5", "7", "18", "19", "19.25", "20", "33.3333", "100" };

        for (var decimales = 0; decimales <= 4; decimales++)
        {
            var unite = new decimal(1, 0, 0, false, (byte)decimales);
            for (var n = -300; n <= 300; n += 7)
            {
                var montant = n * unite * 13;
                foreach (var t in taux.Select(D))
                {
                    var depuisHt = DecimalUtils.BreakDownVat(montant, t, decimales, amountIncludesVat: false);
                    var depuisTtc = DecimalUtils.BreakDownVat(montant, t, decimales, amountIncludesVat: true);

                    Assert.Equal(montant, depuisHt.Net);
                    Assert.Equal(depuisHt.Gross, depuisHt.Net + depuisHt.Vat);
                    Assert.Equal(montant, depuisTtc.Gross);
                    Assert.Equal(depuisTtc.Gross, depuisTtc.Net + depuisTtc.Vat);
                    // La TVA rendue est à moins d'une demi-unité de la TVA exacte.
                    Assert.True(Math.Abs(depuisHt.Vat - montant * t / 100) <= unite / 2, $"{montant} à {t} %");
                }
            }
        }
    }

    [Theory]
    [InlineData("1000.555", "20", 2, "amount")]
    [InlineData("1000.5", "20", 0, "amount")]
    [InlineData("1000000000000000", "20", 2, "amount")]
    [InlineData("-1000000000000000", "20", 2, "amount")]
    [InlineData("-79228162514264337593543950335", "20", 2, "amount")]
    [InlineData("1000", "-0.01", 2, "rate")]
    [InlineData("1000", "100.01", 2, "rate")]
    [InlineData("1000", "19.25001", 2, "rate")]
    [InlineData("1000", "20", -1, "decimals")]
    [InlineData("1000", "20", 5, "decimals")]
    public void BreakDownVat_refuse_un_montant_trop_precis_ou_hors_bornes(string montant, string taux, int decimales, string champ)
    {
        var erreur = Assert.ThrowsAny<ArgumentException>(() => DecimalUtils.BreakDownVat(D(montant), D(taux), decimales, false));

        Assert.Equal(champ, erreur.ParamName);
    }

    [Fact]
    public void BreakDownVat_accepte_les_plus_grandes_valeurs()
    {
        var detail = DecimalUtils.BreakDownVat(999_999_999_999_999.9999m, 100m, 4, false);

        Assert.Equal(1_999_999_999_999_999.9998m, detail.Gross);
    }
}
