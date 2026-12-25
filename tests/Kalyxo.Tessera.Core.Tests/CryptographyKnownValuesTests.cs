using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

/// <summary>
/// Valeurs connues : elles doivent rester identiques quand la version de .NET change.
/// Les empreintes sont les vecteurs publiés (FIPS 180, RFC 1321, RFC 2104) ;
/// le texte chiffré et le mot de passe haché ont été produits par la version 1.3.3 sur .NET 8.
/// </summary>
public class CryptographyKnownValuesTests
{
    private const string TexteClair = "Texte secret : 1 234,56 €";
    private const string CleDeTest = "cle-de-test-tessera";
    private const string ChiffreProduitSousNet8 = "vdI/FO6yjKrU9AfW1sZKG2pqC2vfQQdRSaiGhkFUQcWF6gA+U9y+0+3mpPGffLSq";

    private const string MotDePasseDeTest = "MotDePasse-Tessera-2026";
    private const string HacheProduitSousNet8 =
        "4fEg7xpMDafWaJx6J1iOZa2G7tAE/rROmhKBNdhnqG7ve4W03UNDTpykO4Bt3+LO71hNKaq7qQHfDSAE/b3QGQ==";

    [Fact]
    public void HashSHA256_rend_le_vecteur_publie_pour_abc()
    {
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            CryptographyUtils.HashSHA256("abc"));
    }

    [Fact]
    public void HashSHA512_rend_le_vecteur_publie_pour_abc()
    {
        Assert.Equal(
            "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a" +
            "2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f",
            CryptographyUtils.HashSHA512("abc"));
    }

    [Fact]
    public void HashMD5_rend_le_vecteur_publie_pour_abc()
    {
        Assert.Equal("900150983cd24fb0d6963f7d28e17f72", CryptographyUtils.HashMD5("abc"));
    }

    [Fact]
    public void GenerateHMAC_rend_le_HMAC_SHA256_de_reference_en_base64()
    {
        // HMAC-SHA256("key", "The quick brown fox jumps over the lazy dog") = f7bc83f4…2d1a3cd8
        Assert.Equal(
            "97yD9DBThCSxMpjmqm+xQ+9NWaFJRhdZl0edvC0aPNg=",
            CryptographyUtils.GenerateHMAC("The quick brown fox jumps over the lazy dog", "key"));
    }

    [Fact]
    public void DecryptAES_relit_un_texte_chiffre_par_une_version_anterieure()
    {
        Assert.Equal(TexteClair, CryptographyUtils.DecryptAES(ChiffreProduitSousNet8, CleDeTest));
    }

    [Fact]
    public void EncryptAES_puis_DecryptAES_rend_le_texte_et_change_a_chaque_chiffrement()
    {
        var premier = CryptographyUtils.EncryptAES(TexteClair, CleDeTest);
        var second = CryptographyUtils.EncryptAES(TexteClair, CleDeTest);

        Assert.NotEqual(premier, second);
        Assert.Equal(TexteClair, CryptographyUtils.DecryptAES(premier, CleDeTest));
        Assert.Equal(TexteClair, CryptographyUtils.DecryptAES(second, CleDeTest));
    }

    // Vrai pour ce texte chiffré et cette clé. Ce n'est pas une garantie générale : sans authentification
    // du message, environ une mauvaise clé sur 256 est déchiffrée sans erreur, en texte faux.
    [Fact]
    public void DecryptAES_de_ce_texte_avec_cette_mauvaise_cle_leve_une_erreur()
    {
        Assert.Throws<System.Security.Cryptography.CryptographicException>(
            () => CryptographyUtils.DecryptAES(ChiffreProduitSousNet8, "autre-cle"));
    }

    [Fact]
    public void VerifyPassword_reconnait_un_mot_de_passe_hache_par_une_version_anterieure()
    {
        Assert.True(CryptographyUtils.VerifyPassword(MotDePasseDeTest, HacheProduitSousNet8));
        Assert.False(CryptographyUtils.VerifyPassword(MotDePasseDeTest + "x", HacheProduitSousNet8));
    }

    [Fact]
    public void EncryptRSA_puis_DecryptRSA_rend_le_texte_et_refuse_une_autre_cle()
    {
        var (clePublique, clePrivee) = CryptographyUtils.GenerateRSAKeyPair(2048);
        var (_, autreClePrivee) = CryptographyUtils.GenerateRSAKeyPair(2048);

        var chiffre = CryptographyUtils.EncryptRSA(TexteClair, clePublique);

        Assert.Equal(TexteClair, CryptographyUtils.DecryptRSA(chiffre, clePrivee));
        Assert.ThrowsAny<Exception>(() => CryptographyUtils.DecryptRSA(chiffre, autreClePrivee));
    }

    [Fact]
    public void SignData_est_verifie_par_VerifySignature_pour_le_texte_signe_seulement()
    {
        var (clePublique, clePrivee) = CryptographyUtils.GenerateRSAKeyPair(2048);

        var signature = CryptographyUtils.SignData(TexteClair, clePrivee);

        Assert.True(CryptographyUtils.VerifySignature(TexteClair, signature, clePublique));
        Assert.False(CryptographyUtils.VerifySignature(TexteClair + "!", signature, clePublique));
    }
}
