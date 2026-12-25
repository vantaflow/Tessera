using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Core.Tests;

/// <summary>
/// Sortie exacte du JSON et du XML d'un objet avec date, décimal, texte accentué, liste, énumération
/// et valeur absente : elle doit rester identique quand la version de .NET change.
/// </summary>
public class SerializationKnownValuesTests
{
    private const string JsonAttendu =
        "{\"reference\":\"CMD-001\",\"client\":\"Soci\\u00E9t\\u00E9 G\\u00E9n\\u00E9rale d\\u0027\\u00C9t\\u00E9\"," +
        "\"montant\":1234.56,\"date\":\"2024-10-27T14:30:00Z\",\"payee\":true,\"etat\":\"Livree\"," +
        "\"articles\":[\"caf\\u00E9\",\"th\\u00E9\"]}";

    private const string XmlAttendu =
        "<?xml version=\"1.0\" encoding=\"utf-16\"?>\n" +
        "<Commande xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\n" +
        "  <Reference>CMD-001</Reference>\n" +
        "  <Client>Société Générale d'Été</Client>\n" +
        "  <Montant>1234.56</Montant>\n" +
        "  <Date>2024-10-27T14:30:00Z</Date>\n" +
        "  <Payee>true</Payee>\n" +
        "  <Etat>Livree</Etat>\n" +
        "  <Articles>\n" +
        "    <string>café</string>\n" +
        "    <string>thé</string>\n" +
        "  </Articles>\n" +
        "</Commande>";

    private static Commande Exemple()
    {
        return new Commande
        {
            Reference = "CMD-001",
            Client = "Société Générale d'Été",
            Montant = 1234.56m,
            Date = new DateTime(2024, 10, 27, 14, 30, 0, DateTimeKind.Utc),
            Payee = true,
            Etat = EtatCommande.Livree,
            Articles = new List<string> { "café", "thé" },
            Note = null,
        };
    }

    private static void AssertEgale(Commande attendue, Commande? relue)
    {
        Assert.NotNull(relue);
        Assert.Equal(attendue.Reference, relue.Reference);
        Assert.Equal(attendue.Client, relue.Client);
        Assert.Equal(attendue.Montant, relue.Montant);
        Assert.Equal(attendue.Date, relue.Date.ToUniversalTime());
        Assert.Equal(attendue.Payee, relue.Payee);
        Assert.Equal(attendue.Etat, relue.Etat);
        Assert.Equal(attendue.Articles, relue.Articles);
        Assert.Null(relue.Note);
    }

    [Fact]
    public void ToCompactJson_rend_la_chaine_attendue()
    {
        Assert.Equal(JsonAttendu, SerializationUtils.ToCompactJson(Exemple()));
    }

    [Fact]
    public void ToJson_puis_FromJson_rend_un_objet_egal()
    {
        var json = SerializationUtils.ToJson(Exemple());

        Assert.Equal(JsonAttendu, SerializationUtils.MinifyJson(json));
        AssertEgale(Exemple(), SerializationUtils.FromJson<Commande>(json));
    }

    [Fact]
    public void ToXml_rend_la_chaine_attendue()
    {
        var xml = SerializationUtils.ToXml(Exemple()).Replace("\r\n", "\n");

        Assert.Equal(XmlAttendu, xml);
    }

    [Fact]
    public void ToXml_puis_FromXml_rend_un_objet_egal()
    {
        AssertEgale(Exemple(), SerializationUtils.FromXml<Commande>(SerializationUtils.ToXml(Exemple())));
    }

    [Fact]
    public void DeepClone_copie_les_valeurs_et_la_liste()
    {
        var original = Exemple();

        var copie = SerializationUtils.DeepClone(original);

        AssertEgale(original, copie);
        Assert.NotSame(original.Articles, copie.Articles);
    }

    public enum EtatCommande
    {
        EnAttente,
        Livree,
    }

    public sealed class Commande
    {
        public string Reference { get; set; } = "";
        public string Client { get; set; } = "";
        public decimal Montant { get; set; }
        public DateTime Date { get; set; }
        public bool Payee { get; set; }
        public EtatCommande Etat { get; set; }
        public List<string> Articles { get; set; } = new();
        public string? Note { get; set; }
    }
}
