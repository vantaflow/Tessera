using System.Text.Json;
using System.Xml.Linq;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

public class SerializationUtilsTests
{
    [Fact]
    public void ToJson_rend_un_JSON_indente_en_camelCase()
    {
        var json = SerializationUtils.ToJson(new { Name = "Test", Value = 123 });

        using var document = JsonDocument.Parse(json);
        Assert.Equal("Test", document.RootElement.GetProperty("name").GetString());
        Assert.Equal(123, document.RootElement.GetProperty("value").GetInt32());
        Assert.Contains("\n", json);
    }

    [Fact]
    public void ToCompactJson_rend_un_JSON_sur_une_ligne()
    {
        Assert.Equal("{\"name\":\"Test\"}", SerializationUtils.ToCompactJson(new { Name = "Test" }));
    }

    [Fact]
    public void IsValidJson_accepte_un_objet_et_refuse_un_texte_tronque()
    {
        Assert.True(SerializationUtils.IsValidJson("{\"test\":true}"));
        Assert.False(SerializationUtils.IsValidJson("{test"));
    }

    [Fact]
    public void MinifyJson_retire_les_blancs()
    {
        Assert.Equal("{\"test\":true}", SerializationUtils.MinifyJson("{\n  \"test\": true\n}"));
    }

    [Fact]
    public void FormatJson_indente_sans_changer_le_contenu()
    {
        var indente = SerializationUtils.FormatJson("{\"test\":true}");

        Assert.Contains("\n", indente);
        Assert.Equal("{\"test\":true}", SerializationUtils.MinifyJson(indente));
    }

    [Fact]
    public void IsValidXml_accepte_un_document_et_refuse_une_balise_ouverte()
    {
        Assert.True(SerializationUtils.IsValidXml("<root><test>true</test></root>"));
        Assert.False(SerializationUtils.IsValidXml("<root>"));
    }

    [Fact]
    public void DeepClone_rend_une_copie_distincte_et_egale()
    {
        var original = new Article { Name = "Test", Value = 123 };

        var copie = SerializationUtils.DeepClone(original);

        Assert.NotNull(copie);
        Assert.NotSame(original, copie);
        Assert.Equal("Test", copie.Name);
        Assert.Equal(123, copie.Value);
    }

    public sealed class Article
    {
        public string Name { get; set; } = "";
        public int Value { get; set; }
    }

    [Fact]
    public void FromJson_rend_un_objet_type_avec_ses_valeurs()
    {
        var article = SerializationUtils.FromJson<Article>("{\"name\":\"Test\",\"value\":123}");

        Assert.NotNull(article);
        Assert.Equal("Test", article.Name);
        Assert.Equal(123, article.Value);
    }

    [Fact]
    public void FromJson_vers_object_rend_un_JsonElement_lisible()
    {
        var resultat = SerializationUtils.FromJson<object>("{\"Name\":\"Test\",\"Value\":123}");

        var element = Assert.IsType<JsonElement>(resultat);
        Assert.Equal(JsonValueKind.Object, element.ValueKind);
        Assert.Equal("Test", element.GetProperty("Name").GetString());
        Assert.Equal(123, element.GetProperty("Value").GetInt32());
    }

    [Fact]
    public void FromJson_lit_les_cles_sans_tenir_compte_de_la_casse()
    {
        var article = SerializationUtils.FromJson<Article>("{\"Name\":\"Test\",\"VALUE\":123}");

        Assert.NotNull(article);
        Assert.Equal("Test", article.Name);
        Assert.Equal(123, article.Value);
    }

    [Fact]
    public void ToXml_serialise_un_type_nomme()
    {
        var xml = SerializationUtils.ToXml(new Article { Name = "Test", Value = 123 });

        var racine = XDocument.Parse(xml).Root;
        Assert.NotNull(racine);
        Assert.Equal("Article", racine.Name.LocalName);
        Assert.Equal("Test", racine.Element("Name")?.Value);
        Assert.Equal("123", racine.Element("Value")?.Value);

        var relu = SerializationUtils.FromXml<Article>(xml);
        Assert.NotNull(relu);
        Assert.Equal("Test", relu.Name);
        Assert.Equal(123, relu.Value);
    }

    [Fact]
    public void ToXml_refuse_un_type_anonyme()
    {
        Assert.Throws<InvalidOperationException>(() => SerializationUtils.ToXml(new { Name = "Test", Value = 123 }));
    }

    [Fact]
    public void FromJson_avec_CreateJsonOptions_lit_comme_FromJson_sans_options()
    {
        const string json = "{\"Name\":\"Test\",\"VALUE\":123}";

        var parDefaut = SerializationUtils.FromJson<Article>(json);
        var avecOptions = SerializationUtils.FromJson<Article>(json, SerializationUtils.CreateJsonOptions());

        Assert.Equal("Test", avecOptions.Name);
        Assert.Equal(parDefaut.Name, avecOptions.Name);
        Assert.Equal(parDefaut.Value, avecOptions.Value);
    }

    [Fact]
    public void FromJson_refuse_deux_cles_qui_ne_different_que_par_la_casse()
    {
        const string json = "{\"name\":\"utilisateur\",\"Name\":\"administrateur\"}";

        Assert.Throws<JsonException>(() => SerializationUtils.FromJson<Article>(json));
        Assert.Throws<JsonException>(() => SerializationUtils.FromJson<Article>(json, SerializationUtils.CreateJsonOptions()));
    }

    [Fact]
    public void IsValidJson_refuse_une_propriete_donnee_deux_fois_comme_FromJson()
    {
        const string json = "{\"name\":\"a\",\"name\":\"b\"}";

        Assert.False(SerializationUtils.IsValidJson(json));
        Assert.Throws<JsonException>(() => SerializationUtils.FromJson<Article>(json));
    }

    [Fact]
    public void CreateJsonOptions_applique_chaque_option_d_ecriture()
    {
        var valeur = new { MonNom = "Test", Absent = (string?)null, Jour = DayOfWeek.Monday };

        var parDefaut = SerializationUtils.ToJson(valeur, SerializationUtils.CreateJsonOptions());
        var sansRien = SerializationUtils.ToJson(valeur, SerializationUtils.CreateJsonOptions(
            writeIndented: false, camelCase: false, ignoreNullValues: false, includeEnumStringConverter: false));

        Assert.Equal(
            "{\n  \"monNom\": \"Test\",\n  \"jour\": \"Monday\"\n}",
            parDefaut.Replace("\r\n", "\n"));
        Assert.Equal("{\"MonNom\":\"Test\",\"Absent\":null,\"Jour\":1}", sansRien);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidJson_refuse_un_texte_vide(string json)
    {
        Assert.False(SerializationUtils.IsValidJson(json));
    }
}
