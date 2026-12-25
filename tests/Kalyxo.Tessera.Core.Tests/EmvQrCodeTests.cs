using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class EmvQrCodeTests
{
    // Exemple publié dans la spécification EMVCo « Merchant-Presented Mode ».
    private const string ExempleEmvco =
        "00020101021229300012D156000000000510A93FO3230Q31280012D15600000001030812345678520441115802CN5914BEST TRANSPORT" +
        "6007BEIJING64200002ZH0104最佳运输0202北京540523.7253031565502016233030412340603***0708A60086670902ME" +
        "91320016A0112233449988770708123456786304A13A";

    // Exemple publié par la banque centrale du Brésil pour Pix (sans montant).
    private const string ExemplePix =
        "00020126580014br.gov.bcb.pix0136123e4567-e12b-12d1-a456-4266554400005204000053039865802BR" +
        "5913Fulano de Tal6008BRASILIA62070503***63041D3D";

    private static EmvPaymentData Paiement(decimal montant, string devise = "952", string nom = "Boutique", string ville = "Dakar")
    {
        return EmvPaymentData.CreateForCountry(nom, ville, montant, "SN", devise);
    }

    [Theory]
    [InlineData("1000", "952", "54041000")]        // XOF : aucune décimale
    [InlineData("1000.00", "952", "54041000")]
    [InlineData("12.5", "978", "540512.50")]       // EUR : deux décimales
    [InlineData("100", "978", "5403100")]
    [InlineData("1.25", "788", "54051.250")]       // TND : trois décimales
    [InlineData("9999999999.99", "978", "54139999999999.99")]
    public void Le_montant_est_ecrit_avec_son_point_et_relu_a_l_identique(string montant, string devise, string champ)
    {
        var valeur = decimal.Parse(montant, System.Globalization.CultureInfo.InvariantCulture);

        var qr = QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(valeur, devise));

        Assert.Contains("5303" + devise + champ + "5802SN", qr);
        Assert.Equal(valeur, QrCodeUtils.ParseEmvPaymentQrCode(qr).Amount);
    }

    [Theory]
    [InlineData("10.5", "952")]
    [InlineData("10.005", "978")]
    [InlineData("1.2505", "788")]
    [InlineData("-1", "952")]
    [InlineData("10000000000.99", "978")]          // 14 caractères
    public void Un_montant_trop_precis_negatif_ou_trop_long_est_refuse_sans_arrondi(string montant, string devise)
    {
        var valeur = decimal.Parse(montant, System.Globalization.CultureInfo.InvariantCulture);

        var erreur = Assert.Throws<ArgumentException>(() => QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(valeur, devise)));

        Assert.Equal("Amount", erreur.ParamName);
    }

    [Fact]
    public void Sans_montant_le_champ_est_absent_et_le_QR_est_statique()
    {
        var qr = QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(0m));

        Assert.StartsWith("000201010211", qr);
        Assert.Contains("53039525802SN", qr);
        Assert.Equal(0m, QrCodeUtils.ParseEmvPaymentQrCode(qr).Amount);
    }

    [Fact]
    public void L_indicateur_vaut_12_avec_un_montant_sauf_choix_de_l_appelant()
    {
        var statique = Paiement(500m);
        statique.PointOfInitiationMethod = "11";
        var faux = Paiement(500m);
        faux.PointOfInitiationMethod = "13";

        Assert.StartsWith("000201010212", QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(500m)));
        Assert.StartsWith("000201010211", QrCodeUtils.GenerateEmvPaymentQrCode(statique));
        Assert.Equal("PointOfInitiationMethod", Assert.Throws<ArgumentException>(() => QrCodeUtils.GenerateEmvPaymentQrCode(faux)).ParamName);
    }

    [Fact]
    public void Le_nom_et_la_ville_sont_translitteres_en_ASCII()
    {
        var qr = QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(500m, nom: "L’Œuvre  Élégante", ville: "Thiès"));

        Assert.Contains("5917L'OEuvre Elegante6005Thies", qr);
        Assert.All(qr, c => Assert.InRange(c, ' ', '~'));
    }

    [Theory]
    [InlineData("MerchantName", "Un nom de boutique bien trop long", "Dakar")]   // plus de 25
    [InlineData("MerchantName", "متجر", "Dakar")]
    [InlineData("MerchantName", "Café 北京", "Dakar")]
    [InlineData("MerchantName", "   ", "Dakar")]
    [InlineData("MerchantCity", "Boutique", "Saint-Louis du Sénégal")]           // plus de 15
    [InlineData("MerchantCity", "Boutique", "")]
    public void Un_texte_trop_long_vide_ou_intraduisible_est_refuse(string champ, string nom, string ville)
    {
        var erreur = Assert.Throws<ArgumentException>(() => QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(500m, nom: nom, ville: ville)));

        Assert.Equal(champ, erreur.ParamName);
    }

    [Fact]
    public void Les_longueurs_limites_sont_acceptees()
    {
        var nom = new string('N', 25);
        var ville = new string('V', 15);

        var lu = QrCodeUtils.ParseEmvPaymentQrCode(QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(500m, nom: nom, ville: ville)));

        Assert.Equal(nom, lu.MerchantName);
        Assert.Equal(ville, lu.MerchantCity);
    }

    [Theory]
    [InlineData("CurrencyCode", "XOF")]
    [InlineData("CountryCode", "S1")]
    [InlineData("MerchantCategoryCode", "59A9")]
    [InlineData("MerchantGuid", "")]
    [InlineData("MerchantIdentifier", "1234567890123456789012345678901234567890123456789012345678901234567890123456")]
    [InlineData("AdditionalData", "1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890")]
    public void Un_champ_hors_format_est_refuse_et_nomme(string champ, string valeur)
    {
        var paiement = Paiement(500m);
        typeof(EmvPaymentData).GetProperty(champ)!.SetValue(paiement, valeur);

        Assert.Equal(champ, Assert.Throws<ArgumentException>(() => QrCodeUtils.GenerateEmvPaymentQrCode(paiement)).ParamName);
    }

    [Fact]
    public void L_exemple_de_la_norme_EMVCo_est_lu()
    {
        var lu = QrCodeUtils.ParseEmvPaymentQrCode(ExempleEmvco);

        Assert.True(QrCodeUtils.ValidateEmvQrCode(ExempleEmvco));
        Assert.Equal(23.72m, lu.Amount);
        Assert.Equal("156", lu.CurrencyCode);
        Assert.Equal("CN", lu.CountryCode);
        Assert.Equal("BEST TRANSPORT", lu.MerchantName);
        Assert.Equal("BEIJING", lu.MerchantCity);
        Assert.Equal("4111", lu.MerchantCategoryCode);
        Assert.Equal("12", lu.PointOfInitiationMethod);
        Assert.Equal("D15600000000", lu.MerchantGuid);
    }

    [Fact]
    public void L_exemple_Pix_sans_montant_est_lu()
    {
        var lu = QrCodeUtils.ParseEmvPaymentQrCode(ExemplePix);

        Assert.True(QrCodeUtils.ValidateEmvQrCode(ExemplePix));
        Assert.Equal(0m, lu.Amount);
        Assert.Equal("br.gov.bcb.pix", lu.MerchantGuid);
        Assert.Equal("123e4567-e12b-12d1-a456-426655440000", lu.MerchantIdentifier);
        Assert.Equal("Fulano de Tal", lu.MerchantName);
    }

    [Fact]
    public void Un_QR_au_CRC_faux_est_refuse()
    {
        var qr = ExemplePix.Replace("Fulano", "Fulana");

        Assert.Equal(EmvQrCodeError.Checksum, EmvQrCode.Read(qr).Error);
        Assert.False(QrCodeUtils.ValidateEmvQrCode(qr));
        Assert.Throws<FormatException>(() => QrCodeUtils.ParseEmvPaymentQrCode(qr));
    }

    [Fact]
    public void Un_QR_coupe_a_n_importe_quel_endroit_est_refuse()
    {
        for (var longueur = 0; longueur < ExemplePix.Length; longueur++)
        {
            Assert.NotEqual(EmvQrCodeError.None, EmvQrCode.Read(ExemplePix.Substring(0, longueur)).Error);
        }

        Assert.Equal(EmvQrCodeError.Truncated, EmvQrCode.Read(ExemplePix.Substring(0, 60)).Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bonjour")]
    [InlineData("000202")]
    [InlineData("0002010X02125802SN6304ABCD")]
    [InlineData("000201-1021263041234")]
    public void Un_texte_qui_n_est_pas_un_QR_de_paiement_est_refuse(string texte)
    {
        Assert.Equal(EmvQrCodeError.Format, EmvQrCode.Read(texte).Error);
        Assert.False(QrCodeUtils.ValidateEmvQrCode(texte));
    }

    [Theory]
    [InlineData("5404-100")]
    [InlineData("54041,50")]
    [InlineData("5404 100")]
    [InlineData("5400")]
    [InlineData("54031005403200")]                 // montant donné deux fois
    public void Un_montant_illisible_ou_double_est_refuse_meme_avec_un_CRC_juste(string champ)
    {
        Assert.Equal(EmvQrCodeError.None, Lire(champ: "5403100").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(champ: champ).Error);
    }

    // QR au CRC juste, dont on remplace ou ajoute des champs.
    private static (EmvPaymentData? Data, EmvQrCodeError Error) Lire(
        string champ = "", string compte = "29080004ABCD", string categorie = "52045999", string devise = "5303952",
        string pays = "5802SN", string nom = "5908Boutique", string ville = "6005Dakar")
    {
        var debut = "000201010212" + compte + categorie + devise + champ + pays + nom + ville + "6304";
        return EmvQrCode.Read(debut + EmvQrCode.Checksum(debut));
    }

    [Fact]
    public void Un_QR_sans_devise_sans_beneficiaire_ou_sans_champ_obligatoire_est_refuse()
    {
        Assert.Equal(EmvQrCodeError.None, Lire().Error);
        Assert.Equal(EmvQrCodeError.Format, Lire("54041000", devise: "").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire("54041000", devise: "5303ABC").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire("54041000", devise: "530295").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire("54041000", devise: "530395A").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire("5402.5", devise: "5303978").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire("541412345678901.50", devise: "5303978").Error);     // 14 caractères
        Assert.Equal(1234567890.50m, Lire("54131234567890.50", devise: "5303978").Data!.Amount);     // 13, le maximum
        Assert.Equal(EmvQrCodeError.Format, Lire(compte: "").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(compte: "2904ABCD").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(compte: "2609010512345").Error);                    // compte sans réseau (sous-champ 00)
        Assert.Equal(EmvQrCodeError.Format, Lire(compte: "2609010512345" + "27080004ABCD").Error);   // le second ne le remplace pas
        Assert.Equal(EmvQrCodeError.Format, Lire(compte: "26080004ABCD" + "2703XYZ").Error);         // second compte illisible
        Assert.Equal("ABCD", Lire(compte: "26080004ABCD" + "27080004EFGH").Data!.MerchantGuid);
        Assert.Equal(10m, Lire("540310.").Data!.Amount);                                             // EMVCo admet « 10. »
        Assert.Equal(EmvQrCodeError.Format, Lire(categorie: "").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(categorie: "520459A9").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(pays: "").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(pays: "5802S1").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(nom: "").Error);
        Assert.Equal(EmvQrCodeError.Format, Lire(ville: "").Error);
    }

    [Theory]
    [InlineData("540410.5")]                       // XOF n'a pas de décimales
    [InlineData("54010")]                          // un montant nul n'est pas « au choix du payeur »
    [InlineData("54040.00")]
    public void Un_montant_nul_ou_plus_precis_que_sa_devise_est_refuse_a_la_lecture(string champ)
    {
        Assert.Equal(EmvQrCodeError.Format, Lire(champ).Error);
    }

    [Fact]
    public void Un_pourboire_ou_des_frais_sont_signales_a_l_appelant()
    {
        var pourboire = Lire("54041000550201").Data!;
        var fixes = Lire("540410005502025602" + "50").Data!;
        var pourcentage = Lire("5404100055020357043.25").Data!;

        Assert.Equal(("01", (decimal?)null, (decimal?)null), (pourboire.TipOrFeeIndicator, pourboire.FixedFee, pourboire.PercentageFee));
        Assert.Equal((1000m, "02", (decimal?)50m), (fixes.Amount, fixes.TipOrFeeIndicator, fixes.FixedFee));
        Assert.Equal(("03", (decimal?)3.25m), (pourcentage.TipOrFeeIndicator, pourcentage.PercentageFee));
        Assert.Equal("", Lire("54041000").Data!.TipOrFeeIndicator);
        Assert.Equal("01", QrCodeUtils.ParseEmvPaymentQrCode(ExempleEmvco).TipOrFeeIndicator);
    }

    [Theory]
    [InlineData("550202")]                         // frais fixes annoncés, absents
    [InlineData("550203")]
    [InlineData("560250")]                         // frais sans annonce
    [InlineData("57013")]
    [InlineData("550201560250")]
    [InlineData("55020256010")]                    // frais nuls
    [InlineData("550202560410.5")]                 // trop précis pour la devise
    [InlineData("5502035703100")]
    [InlineData("550204")]
    public void Des_frais_incoherents_sont_refuses(string champs)
    {
        Assert.Equal(EmvQrCodeError.Format, Lire("54041000" + champs).Error);
    }

    [Fact]
    public void Ecrire_un_QR_avec_des_frais_est_refuse_plutot_que_de_les_perdre()
    {
        var paiement = Paiement(1000m);
        paiement.TipOrFeeIndicator = "02";
        paiement.FixedFee = 50m;

        Assert.Throws<ArgumentException>(() => QrCodeUtils.GenerateEmvPaymentQrCode(paiement));
    }

    [Fact]
    public void Les_decimales_des_devises_suivent_ISO_4217()
    {
        string[] zero = { "108", "152", "174", "262", "324", "352", "392", "410", "548", "600", "646", "704", "800", "940", "950", "952", "953" };
        string[] trois = { "048", "368", "400", "414", "434", "512", "788" };

        Assert.All(zero, code => Assert.Equal(0, EmvQrCode.CurrencyDecimals(code)));
        Assert.All(trois, code => Assert.Equal(3, EmvQrCode.CurrencyDecimals(code)));
        Assert.Equal(4, EmvQrCode.CurrencyDecimals("990"));
        Assert.Equal(4, EmvQrCode.CurrencyDecimals("927"));
        Assert.Equal(2, EmvQrCode.CurrencyDecimals("978"));
        Assert.Equal(2, EmvQrCode.CurrencyDecimals("840"));
    }

    [Fact]
    public void Les_fabriques_donnent_un_QR_a_usage_unique_quand_il_y_a_un_montant()
    {
        Func<decimal, EmvPaymentData>[] fabriques =
        {
            montant => EmvPaymentData.CreateRetail("Boutique", "Dakar", montant, "SN", "952"),
            montant => EmvPaymentData.CreateRestaurant("Boutique", "Dakar", montant, "SN", "952"),
            montant => EmvPaymentData.CreateTransportation("Boutique", "Dakar", montant, "SN", "952"),
            montant => EmvPaymentData.CreateMobileMoney("Boutique", "Dakar", montant, "771234567", "Wave"),
        };

        foreach (var creer in fabriques)
        {
            Assert.StartsWith("000201010212", QrCodeUtils.GenerateEmvPaymentQrCode(creer(5000m)));
            Assert.StartsWith("000201010211", QrCodeUtils.GenerateEmvPaymentQrCode(creer(0m)));
        }
    }

    [Fact]
    public void Generer_une_image_ne_modifie_pas_le_paiement_recu()
    {
        var paiement = Paiement(500m);

        QrCodeUtils.GenerateStaticEmvQrCode(paiement);
        QrCodeUtils.GenerateDynamicEmvQrCode(paiement);

        Assert.Equal("", paiement.PointOfInitiationMethod);
        Assert.False(Paiement(10.5m).IsValid());
    }

    [Fact]
    public void La_cle_CRC_suit_le_vecteur_de_reference()
    {
        Assert.Equal("29B1", EmvQrCode.Checksum("123456789"));
    }

    [Fact]
    public void L_image_se_decode_en_un_QR_statique_ou_dynamique_selon_la_methode()
    {
        // Les deux méthodes ignoraient auparavant le type demandé.
        Assert.NotEqual(
            QrCodeUtils.GenerateStaticEmvQrCode(Paiement(500m)),
            QrCodeUtils.GenerateDynamicEmvQrCode(Paiement(500m)));
    }

    [Theory]
    [InlineData("5909Bout\u202Eique")]       // renverse le sens d'affichage
    [InlineData("5909Bout\nique")]
    [InlineData("5909Bout\u2028ique")]
    [InlineData("5909Bout\u0000ique")]
    [InlineData("5909Bout\uD800ique")]       // moitié de caractère
    public void Un_nom_qui_peut_tromper_a_l_affichage_est_refuse(string nom)
    {
        Assert.Equal(EmvQrCodeError.Format, Lire(nom: nom).Error);
    }

    [Fact]
    public void Un_nom_non_latin_reste_accepte_a_la_lecture()
    {
        Assert.Equal("متجر دكار", Lire(nom: "5909متجر دكار").Data!.MerchantName);
        Assert.Equal("کتاب\u200Cخانه", Lire(nom: "5909کتاب\u200Cخانه").Data!.MerchantName);
    }

    [Theory]
    [InlineData("Bout\uFFFEique")]
    [InlineData("Bout\uD800ique")]
    public void Un_caractere_invalide_est_refuse_en_nommant_le_champ(string nom)
    {
        Assert.Equal("MerchantName", Assert.Throws<ArgumentException>(() => QrCodeUtils.GenerateEmvPaymentQrCode(Paiement(500m, nom: nom))).ParamName);
    }

    [Fact]
    public void Chaque_pays_a_une_devise_active_et_les_codes_sont_uniques()
    {
        Assert.Equal(165, Currencies.All.Count);
        Assert.Equal(165, Currencies.All.Select(devise => devise.NumericCode).Distinct().Count());
        Assert.All(CountryUtils.GetAllCountries(), pays => Assert.Equal(pays.CurrencyCode, Currencies.Find(pays.CurrencyCode)?.Code));
        Assert.Equal(new Currency("XOF", "952", 0), Currencies.Find("952"));
        Assert.Null(Currencies.Find("xof"));
        Assert.Null(Currencies.Find(null!));
    }

    [Fact]
    public void La_reference_de_facture_ecrite_est_relue()
    {
        var texte = EmvQrCode.Write(new EmvPaymentData
        {
            MerchantName = "Boutique", MerchantCity = "Dakar", CountryCode = "SN", CurrencyCode = "952", MerchantCategoryCode = "5999",
            MerchantGuid = "com.example", MerchantIdentifier = "M-001", Amount = 1000, AdditionalData = "0104F-42"
        });

        Assert.Equal("0104F-42", EmvQrCode.Read(texte).Data!.AdditionalData);
    }
}
