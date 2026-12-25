using System.Text.Json;
using KBA.CoreUtilities.Utilities;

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
        Assert.Equal("Test", copie!.Name);
        Assert.Equal(123, copie.Value);
    }

    private sealed class Article
    {
        public string Name { get; set; } = "";
        public int Value { get; set; }
    }
}
