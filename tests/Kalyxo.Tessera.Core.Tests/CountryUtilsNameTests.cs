using System.Globalization;
using System.Text;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class CountryUtilsNameTests
{
    private static string SansAccents(string texte)
    {
        var lettres = texte.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(lettres.ToArray()).Normalize(NormalizationForm.FormC);
    }

    [Fact]
    public void GetCountryByName_rend_chaque_pays_par_son_nom_exact()
    {
        foreach (var pays in CountryUtils.GetAllCountries())
        {
            Assert.Equal(pays.Iso2, CountryUtils.GetCountryByName(pays.Name)?.Iso2);
            Assert.Equal(pays.Iso2, CountryUtils.GetCountryByName(pays.Name.ToUpperInvariant())?.Iso2);
            Assert.Equal(pays.Iso2, CountryUtils.GetCountryByName(SansAccents(pays.Name).ToLowerInvariant())?.Iso2);
        }
    }

    [Theory]
    [InlineData("Nigeria", "NG")]
    [InlineData("Niger", "NE")]
    [InlineData("Somalie", "SO")]
    [InlineData("Mali", "ML")]
    [InlineData("Guinée", "GN")]
    [InlineData("senegal", "SN")]
    [InlineData("  Sénégal  ", "SN")]
    public void GetCountryByName_ne_confond_pas_les_noms_voisins(string nom, string iso2)
    {
        Assert.Equal(iso2, CountryUtils.GetCountryByName(nom)?.Iso2);
    }

    [Fact]
    public void GetCountryByName_sans_nom_exact_cherche_le_debut_puis_le_contenu()
    {
        Assert.Equal("SN", CountryUtils.GetCountryByName("Séné")?.Iso2);
        Assert.Equal("ML", CountryUtils.GetCountryByName("République du Mali")?.Iso2);
        // « Guinée-Bissau (ancienne Guinée portugaise) » contient deux noms : le plus long l'emporte.
        Assert.Equal("GW", CountryUtils.GetCountryByName("Guinée-Bissau (ancienne Guinée portugaise)")?.Iso2);
    }

    [Fact]
    public void GetCountryByName_rend_null_sans_correspondance()
    {
        Assert.Null(CountryUtils.GetCountryByName(null!));
        Assert.Null(CountryUtils.GetCountryByName("   "));
        Assert.Null(CountryUtils.GetCountryByName("Atlantide"));
        // Un texte trop long pour être un nom de pays n'est pas cherché.
        Assert.Null(CountryUtils.GetCountryByName(string.Concat(Enumerable.Repeat("Mali ", 50))));
        Assert.Equal("ML", CountryUtils.GetCountryByName("Mali" + new string(' ', 300))?.Iso2);
    }

    [Fact]
    public void Les_capitales_du_Kazakhstan_et_du_Burundi_sont_a_jour()
    {
        Assert.Equal("Astana", CountryUtils.GetCountryByIso2("KZ")?.Capital);
        Assert.Equal("Gitega", CountryUtils.GetCountryByIso2("BI")?.Capital);
    }

    [Theory]
    [InlineData("Guinée Bissau", "GW")]
    [InlineData("guinee-bissau", "GW")]
    [InlineData("Papouasie Nouvelle Guinée", "PG")]
    [InlineData("Burkina  Faso", "BF")]
    public void GetCountryByName_traite_tiret_et_espace_comme_equivalents(string nom, string iso2)
    {
        Assert.Equal(iso2, CountryUtils.GetCountryByName(nom)?.Iso2);
    }

    [Theory]
    [InlineData("Romania")]      // contient « oman » au milieu d'un mot
    [InlineData("Somalia")]      // contient « mali » au milieu d'un mot
    [InlineData("Somaliland")]
    [InlineData("\u200B")]       // caractère invisible seul
    [InlineData("\u200B\uFEFF")]
    [InlineData("\u0301")]      // accent combinant seul
    [InlineData("\uFE0F")]
    [InlineData("---")]
    public void GetCountryByName_ne_rend_pas_un_pays_pour_un_morceau_de_mot(string nom)
    {
        Assert.Null(CountryUtils.GetCountryByName(nom));
    }

    [Fact]
    public void GetCountryByName_trouve_un_nom_entoure_d_autres_mots()
    {
        Assert.Equal("ML", CountryUtils.GetCountryByName("la République du Mali, en Afrique")?.Iso2);
        Assert.Equal("OM", CountryUtils.GetCountryByName("Sultanat d'Oman")?.Iso2);
    }

    [Theory]
    [InlineData("Burkina\tFaso", "BF")]
    [InlineData("Guinée\nBissau", "GW")]
    [InlineData("Côte d’Ivoire", "CI")]       // apostrophe typographique
    [InlineData("Guinée‑Bissau", "GW")]       // tiret insécable
    [InlineData("Guinée–Bissau", "GW")]       // tiret demi-cadratin
    public void GetCountryByName_accepte_les_variantes_de_blancs_de_tirets_et_d_apostrophes(string nom, string iso2)
    {
        Assert.Equal(iso2, CountryUtils.GetCountryByName(nom)?.Iso2);
    }

    [Theory]
    // La table est parcourue dans son ordre d'écriture : ces textes figurent plus tôt au milieu d'un autre nom.
    [InlineData("Ita", "IT")]        // « Italie », et non « Mauritanie »
    [InlineData("Équa", "EC")]       // « Équateur », et non « Guinée Équatoriale »
    [InlineData("Bissau", "GW")]     // aucun nom ne commence ainsi : le contenu suffit
    public void GetCountryByName_prefere_le_debut_d_un_nom_puis_son_contenu(string texte, string iso2)
    {
        Assert.Equal(iso2, CountryUtils.GetCountryByName(texte)?.Iso2);
    }

    [Theory]
    [InlineData("Malia", null)]              // « Mali » suivi d'une lettre : pas un mot entier
    [InlineData("Malia et Mali", "ML")]      // la première occurrence est écartée, la seconde est bonne
    [InlineData("le Somali et le Mali", "ML")]
    public void GetCountryByName_cherche_un_mot_entier_dans_un_texte_plus_long(string texte, string? iso2)
    {
        Assert.Equal(iso2, CountryUtils.GetCountryByName(texte)?.Iso2);
    }

    [Fact]
    public void GetCountryByName_cherche_un_texte_de_100_caracteres_mais_pas_de_101()
    {
        var cent = "Mali " + new string('x', 95);

        Assert.Equal("ML", CountryUtils.GetCountryByName(cent)?.Iso2);
        Assert.Null(CountryUtils.GetCountryByName(cent + "x"));
    }
}
