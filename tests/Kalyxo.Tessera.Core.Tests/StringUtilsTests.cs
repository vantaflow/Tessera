using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class StringUtilsTests
{
    [Fact]
    public void SanitizeForFileName_retire_chaque_caractere_de_la_liste_fixe()
    {
        foreach (var caractere in CaracteresDeReference.InterditsEtControles())
        {
            Assert.Equal("a_b", StringUtils.SanitizeForFileName("a" + caractere + "b"));
        }
    }

    [Fact]
    public void SanitizeForPath_retire_les_interdits_et_garde_les_separateurs()
    {
        foreach (var caractere in CaracteresDeReference.InterditsEtControles())
        {
            var attendu = caractere is '/' or '\\' ? "a" + caractere + "b" : "a_b";
            Assert.Equal(attendu, StringUtils.SanitizeForPath("a" + caractere + "b"));
        }

        Assert.Equal("dossier/sous_dossier\\fichier_.txt", StringUtils.SanitizeForPath("dossier/sous*dossier\\fichier?.txt"));
    }

    [Fact]
    public void SanitizeForFileName_et_SanitizeForPath_rendent_un_nom_sain_inchange()
    {
        Assert.Equal("rapport-2024_v2 (final).txt", StringUtils.SanitizeForFileName("rapport-2024_v2 (final).txt"));
        Assert.Equal("été.txt", StringUtils.SanitizeForFileName("été.txt"));
        Assert.Equal("archives/2024/été.txt", StringUtils.SanitizeForPath("archives/2024/été.txt"));
    }

    [Fact]
    public void Sanitize_null_vide_et_espaces_rendent_une_chaine_vide()
    {
        Assert.Equal("", StringUtils.SanitizeForFileName(null!));
        Assert.Equal("", StringUtils.SanitizeForFileName(""));
        Assert.Equal("", StringUtils.SanitizeForFileName("   "));
        Assert.Equal("", StringUtils.SanitizeForPath(null!));
        Assert.Equal("", StringUtils.SanitizeForPath("   "));
    }

    [Fact]
    public void Sanitize_utilise_le_caractere_de_remplacement_demande()
    {
        Assert.Equal("a-b-c", StringUtils.SanitizeForFileName("a*b?c", "-"));
        Assert.Equal("a/b-c", StringUtils.SanitizeForPath("a/b?c", "-"));
    }

    [Fact]
    public void SanitizeForPath_garde_la_lettre_de_lecteur_d_un_chemin_Windows()
    {
        Assert.Equal("C:\\data\\rapport.txt", StringUtils.SanitizeForPath("C:\\data\\rapport.txt"));
        Assert.Equal("d:/data/rapport_.txt", StringUtils.SanitizeForPath("d:/data/rapport?.txt"));
        // Ailleurs qu'après la lettre de lecteur, les deux-points sont remplacés.
        Assert.Equal("C:\\data\\a_b.txt", StringUtils.SanitizeForPath("C:\\data\\a:b.txt"));
        Assert.Equal("a_b", StringUtils.SanitizeForPath("a:b"));
        Assert.Equal("12_30", StringUtils.SanitizeForPath("12:30"));
    }

    [Fact]
    public void SanitizeForFileName_ne_rend_jamais_un_nom_fait_seulement_de_points()
    {
        Assert.Equal("_", StringUtils.SanitizeForFileName("."));
        Assert.Equal("__", StringUtils.SanitizeForFileName(".."));
        Assert.Equal("___", StringUtils.SanitizeForFileName("..."));
        Assert.Equal(".gitignore", StringUtils.SanitizeForFileName(".gitignore"));
        Assert.Equal("a..b", StringUtils.SanitizeForFileName("a..b"));
    }

    [Fact]
    public void SanitizeForFileName_n_accepte_pas_le_point_comme_remplacement_d_un_nom_fait_de_points()
    {
        Assert.Equal("__", StringUtils.SanitizeForFileName("..", "."));
        Assert.Equal("___", StringUtils.SanitizeForFileName(".. ", "."));
    }

    [Theory]
    [InlineData(true, false, false, "0123456789")]
    [InlineData(false, true, false, "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz")]
    [InlineData(false, false, true, "!@#$%^&*()_+-=[]{}|;:,.<>?")]
    public void GenerateRandomString_tire_exactement_dans_le_jeu_de_caracteres_demande(
        bool chiffres, bool lettres, bool symboles, string attendus)
    {
        const int grandNombre = 20_000;

        var texte = StringUtils.GenerateRandomString(grandNombre, chiffres, lettres, symboles);

        Assert.Equal(grandNombre, texte.Length);
        Assert.Equal(attendus.OrderBy(c => c), texte.Distinct().OrderBy(c => c));
    }

    [Fact]
    public void GenerateRandomString_refuse_un_jeu_de_caracteres_vide()
    {
        Assert.Throws<ArgumentException>(() => StringUtils.GenerateRandomString(8, false, false, false));
    }

    [Fact]
    public void SanitizeForFileName_garde_le_remplacement_demande_pour_un_nom_fait_de_points()
    {
        Assert.Equal("--", StringUtils.SanitizeForFileName("..", "-"));
        Assert.Equal("__", StringUtils.SanitizeForFileName("..", " "));
    }
}
