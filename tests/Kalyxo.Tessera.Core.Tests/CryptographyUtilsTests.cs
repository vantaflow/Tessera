using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class CryptographyUtilsTests
{
    [Fact]
    public void HashSHA256_rend_64_caracteres_stables()
    {
        var empreinte = CryptographyUtils.HashSHA256("Hello World");

        Assert.Matches(new Regex("^[0-9a-fA-F]{64}$"), empreinte);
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
        Assert.Matches(new Regex("^[0-9]{6}$"), CryptographyUtils.GenerateOTP(6));
    }

    [Fact]
    public void GenerateHMAC_est_verifie_par_VerifyHMAC_avec_le_bon_secret_seulement()
    {
        var hmac = CryptographyUtils.GenerateHMAC("message", "secret");

        Assert.True(CryptographyUtils.VerifyHMAC("message", hmac, "secret"));
        Assert.False(CryptographyUtils.VerifyHMAC("message", hmac, "autre"));
    }
}
