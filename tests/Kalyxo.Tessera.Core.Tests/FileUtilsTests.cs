using System.Globalization;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class FileUtilsTests
{
    [Fact]
    public void FormatFileSize_rend_un_mega_octet()
    {
        var cultureAvant = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Assert.Equal("1 MB", FileUtils.FormatFileSize(1024 * 1024));
        }
        finally
        {
            CultureInfo.CurrentCulture = cultureAvant;
        }
    }

    [Fact]
    public void GetMimeType_image()
    {
        Assert.Equal("image/jpeg", FileUtils.GetMimeType("test.jpg"));
    }

    [Fact]
    public void GetMimeType_pdf()
    {
        Assert.Equal("application/pdf", FileUtils.GetMimeType("document.pdf"));
    }

    [Fact]
    public void IsImageFile_vrai_pour_png_faux_pour_pdf()
    {
        Assert.True(FileUtils.IsImageFile("photo.png"));
        Assert.False(FileUtils.IsImageFile("report.pdf"));
    }

    [Fact]
    public void IsDocumentFile_vrai_pour_pdf_faux_pour_png()
    {
        Assert.True(FileUtils.IsDocumentFile("report.pdf"));
        Assert.False(FileUtils.IsDocumentFile("photo.png"));
    }

    [Fact]
    public void CreateTempFile_cree_un_fichier_avec_l_extension_demandee()
    {
        var chemin = FileUtils.CreateTempFile(".txt");
        try
        {
            Assert.True(File.Exists(chemin));
            Assert.EndsWith(".txt", chemin);
        }
        finally
        {
            File.Delete(chemin);
        }
    }

    [Fact]
    public void CreateTempDirectory_cree_un_dossier_vide()
    {
        var chemin = FileUtils.CreateTempDirectory();
        try
        {
            Assert.True(Directory.Exists(chemin));
            Assert.Empty(Directory.GetFileSystemEntries(chemin));
        }
        finally
        {
            Directory.Delete(chemin);
        }
    }

    [Fact]
    public void SanitizeFileName_remplace_etoile_et_point_d_interrogation()
    {
        Assert.Equal("my_file_name.txt", FileUtils.SanitizeFileName("my*file?name.txt"));
    }

    [Fact]
    public void SanitizeFileName_retire_chaque_caractere_de_la_liste_fixe()
    {
        foreach (var caractere in CaracteresDeReference.InterditsEtControles())
        {
            Assert.Equal("a_b", FileUtils.SanitizeFileName("a" + caractere + "b"));
        }
    }

    [Fact]
    public void SanitizeFileName_rend_un_nom_sain_inchange()
    {
        Assert.Equal("rapport-2024_v2 (final).txt", FileUtils.SanitizeFileName("rapport-2024_v2 (final).txt"));
        Assert.Equal("été.txt", FileUtils.SanitizeFileName("été.txt"));
    }

    [Fact]
    public void SanitizeFileName_null_et_vide_rendus_tels_quels_controle_remplace()
    {
        Assert.Null(FileUtils.SanitizeFileName(null!));
        Assert.Equal("", FileUtils.SanitizeFileName(""));
        Assert.Equal("__", FileUtils.SanitizeFileName("\t\n"));
    }

    [Fact]
    public void SanitizeFileName_ne_rend_jamais_un_nom_fait_seulement_de_points()
    {
        Assert.Equal("_", FileUtils.SanitizeFileName("."));
        Assert.Equal("__", FileUtils.SanitizeFileName(".."));
        Assert.Equal(".env", FileUtils.SanitizeFileName(".env"));
        // Windows retire les points et les espaces de fin : « .. » suivi d'un espace désignerait le dossier parent.
        Assert.Equal("___", FileUtils.SanitizeFileName(".. "));
        Assert.Equal("___", FileUtils.SanitizeFileName(" .."));
        Assert.Equal("___", FileUtils.SanitizeFileName(". ."));
        Assert.Equal("a .b", FileUtils.SanitizeFileName("a .b"));
    }
}
