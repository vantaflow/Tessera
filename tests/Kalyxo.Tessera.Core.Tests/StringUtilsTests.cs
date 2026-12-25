using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class StringUtilsTests
{
    // Liste de référence écrite en dur : la même sur tout système.
    private const string CaracteresInterdits = "<>:\"/\\|?*";

    private static List<char> InterditsEtControles()
    {
        var caracteres = CaracteresInterdits.ToList();
        caracteres.AddRange(Enumerable.Range(0, 32).Select(code => (char)code));
        caracteres.Add((char)127);
        return caracteres;
    }

    [Fact]
    public void SanitizeForFileName_retire_chaque_caractere_de_la_liste_fixe()
    {
        foreach (var caractere in InterditsEtControles())
        {
            Assert.Equal("a_b", StringUtils.SanitizeForFileName("a" + caractere + "b"));
        }
    }

    [Fact]
    public void SanitizeForPath_retire_les_interdits_et_garde_les_separateurs()
    {
        foreach (var caractere in InterditsEtControles())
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
}
