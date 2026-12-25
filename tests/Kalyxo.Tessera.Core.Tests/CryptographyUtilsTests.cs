using System.Security.Cryptography;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class CryptographyUtilsTests
{
    [Fact]
    public void HashSHA256_rend_64_caracteres_stables()
    {
        var empreinte = CryptographyUtils.HashSHA256("Hello World");

        Assert.Matches("^[0-9a-fA-F]{64}$", empreinte);
        Assert.Equal(empreinte, CryptographyUtils.HashSHA256("Hello World"));
        Assert.NotEqual(empreinte, CryptographyUtils.HashSHA256("Hello World!"));
    }

    [Fact]
    public void HashPassword_et_VerifyPassword_reconnaissent_le_bon_mot_de_passe_seulement()
    {
        var hache = CryptographyUtils.HashPassword("TestPassword123");

        Assert.True(CryptographyUtils.VerifyPassword("TestPassword123", hache));
        Assert.False(CryptographyUtils.VerifyPassword("AutreMotDePasse", hache));
    }

    [Fact]
    public void EncryptAES_et_DecryptAES_font_un_aller_retour()
    {
        var chiffre = CryptographyUtils.EncryptAES("Secret message", "MyEncryptionKey123");

        Assert.NotEqual("Secret message", chiffre);
        Assert.Equal("Secret message", CryptographyUtils.DecryptAES(chiffre, "MyEncryptionKey123"));
    }

    [Fact]
    public void GenerateRSAKeyPair_rend_deux_cles_differentes_de_2048_bits()
    {
        var (clePublique, clePrivee) = CryptographyUtils.GenerateRSAKeyPair(2048);

        Assert.NotEqual(clePublique, clePrivee);
        using var rsa = RSA.Create();
        rsa.ImportRSAPrivateKey(Convert.FromBase64String(clePrivee), out _);
        Assert.Equal(2048, rsa.KeySize);
    }

    [Fact]
    public void GenerateSecureToken_rend_des_jetons_differents_a_chaque_appel()
    {
        var jeton = CryptographyUtils.GenerateSecureToken(32);

        Assert.True(jeton.Length >= 32);
        Assert.NotEqual(jeton, CryptographyUtils.GenerateSecureToken(32));
    }

    [Fact]
    public void GenerateOTP_rend_six_chiffres()
    {
        Assert.Matches("^[0-9]{6}$", CryptographyUtils.GenerateOTP(6));
    }

    [Fact]
    public void GenerateHMAC_est_verifie_par_VerifyHMAC_avec_le_bon_secret_seulement()
    {
        var hmac = CryptographyUtils.GenerateHMAC("message", "secret");

        Assert.True(CryptographyUtils.VerifyHMAC("message", hmac, "secret"));
        Assert.False(CryptographyUtils.VerifyHMAC("message", hmac, "autre"));
    }

    [Fact]
    public void VerifyHMAC_rend_faux_pour_une_signature_tronquee_vide_ou_absente()
    {
        var hmac = CryptographyUtils.GenerateHMAC("message", "secret");

        Assert.False(CryptographyUtils.VerifyHMAC("message", hmac.Substring(0, hmac.Length - 1), "secret"));
        Assert.False(CryptographyUtils.VerifyHMAC("message", hmac + "A", "secret"));
        Assert.False(CryptographyUtils.VerifyHMAC("message", "", "secret"));
        Assert.False(CryptographyUtils.VerifyHMAC("message", null!, "secret"));
    }

    [Fact]
    public void VerifyPassword_rend_faux_pour_un_hache_tronque_ou_illisible()
    {
        var hache = CryptographyUtils.HashPassword("TestPassword123");
        var tronque = Convert.ToBase64String(Convert.FromBase64String(hache).Take(40).ToArray());

        Assert.False(CryptographyUtils.VerifyPassword("TestPassword123", tronque));
        Assert.False(CryptographyUtils.VerifyPassword("TestPassword123", "pas du base64 !"));
        Assert.False(CryptographyUtils.VerifyPassword("TestPassword123", ""));
    }

    [Fact]
    public void GenerateOTP_tire_tous_les_chiffres_sur_un_grand_nombre_de_codes()
    {
        var chiffres = new HashSet<char>();
        for (var i = 0; i < 200; i++)
        {
            foreach (var chiffre in CryptographyUtils.GenerateOTP(8))
            {
                chiffres.Add(chiffre);
            }
        }

        Assert.Equal("0123456789", new string(chiffres.OrderBy(c => c).ToArray()));
    }

    private const string LettresEtChiffres = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    private const string Symboles = "!@#$%^&*()_+-=[]{}|;:,.<>?";

    // 20 000 tirages : la chance qu'un caractère possible n'apparaisse pas est négligeable (moins de 10^-90).
    private const int GrandNombre = 20_000;

    private static string CaracteresDistincts(string texte)
    {
        return new string(texte.Distinct().OrderBy(c => c).ToArray());
    }

    [Fact]
    public void GenerateRandomString_tire_exactement_dans_le_jeu_de_caracteres_demande()
    {
        var simple = CryptographyUtils.GenerateRandomString(GrandNombre);
        var avecSymboles = CryptographyUtils.GenerateRandomString(GrandNombre, includeSpecialChars: true);

        Assert.Equal(GrandNombre, simple.Length);
        Assert.Equal(CaracteresDistincts(LettresEtChiffres), CaracteresDistincts(simple));
        Assert.Equal(GrandNombre, avecSymboles.Length);
        Assert.Equal(CaracteresDistincts(LettresEtChiffres + Symboles), CaracteresDistincts(avecSymboles));
    }

    [Fact]
    public void HashPassword_refuse_un_mot_de_passe_vide()
    {
        var erreur = Assert.Throws<ArgumentException>(() => CryptographyUtils.HashPassword(""));

        Assert.Equal("password", erreur.ParamName);
    }

    [Fact]
    public void VerifyPassword_et_VerifyHMAC_rendent_faux_sans_mot_de_passe_sans_message_ou_sans_cle()
    {
        var hache = CryptographyUtils.HashPassword("TestPassword123");
        var hmac = CryptographyUtils.GenerateHMAC("message", "secret");

        Assert.False(CryptographyUtils.VerifyPassword("", hache));
        Assert.False(CryptographyUtils.VerifyHMAC("", hmac, "secret"));
        Assert.False(CryptographyUtils.VerifyHMAC("message", hmac, ""));
    }
}
