using System.Text.Json;
using SambarreyDart.Cloud.Firestore;

namespace SambarreyDart.Cloud.Tests.Firestore;

public class FirestoreValueTests
{
    [Fact]
    public void Une_chaine_devient_stringValue()
    {
        Assert.Equal("""{"stringValue":"Capucine"}""", FirestoreValue.ToJson("Capucine"));
        Assert.Equal("Capucine", FirestoreValue.FromJson("""{"stringValue":"Capucine"}"""));
    }

    [Fact]
    public void Un_entier_devient_integerValue_en_chaine()
    {
        Assert.Equal("""{"integerValue":"12"}""", FirestoreValue.ToJson(12));
        Assert.Equal("""{"integerValue":"12"}""", FirestoreValue.ToJson(12L));
        Assert.Equal("""{"integerValue":"-3"}""", FirestoreValue.ToJson((short)-3));
        Assert.Equal("""{"integerValue":"9223372036854775807"}""", FirestoreValue.ToJson(long.MaxValue));
    }

    [Fact]
    public void Un_integerValue_se_relit_en_long()
    {
        var value = FirestoreValue.FromJson("""{"integerValue":"9223372036854775807"}""");

        Assert.Equal(long.MaxValue, Assert.IsType<long>(value));
    }

    [Fact]
    public void Un_integerValue_ecrit_en_nombre_est_tolere_a_la_lecture()
    {
        Assert.Equal(42L, FirestoreValue.FromJson("""{"integerValue":42}"""));
    }

    [Fact]
    public void Un_double_devient_doubleValue()
    {
        Assert.Equal("""{"doubleValue":13.25}""", FirestoreValue.ToJson(13.25));
        Assert.Equal(13.25, Assert.IsType<double>(FirestoreValue.FromJson("""{"doubleValue":13.25}""")));
    }

    [Fact]
    public void Un_double_entier_reste_un_double_a_l_aller_et_au_retour()
    {
        var json = FirestoreValue.ToJson(100.0);

        // C'est la clé doubleValue qui porte le type : "100" sans décimale, comme Firestore le renvoie.
        Assert.Equal("""{"doubleValue":100}""", json);
        Assert.Equal(100.0, Assert.IsType<double>(FirestoreValue.FromJson(json)));
        Assert.Equal(0.0, Assert.IsType<double>(FirestoreValue.FromJson("""{"doubleValue":0}""")));
    }

    [Fact]
    public void Un_float_est_elargi_en_double_comme_dans_l_ancienne_app()
    {
        var value = FirestoreValue.FromJson(FirestoreValue.ToJson(67.30769f));

        Assert.Equal((double)67.30769f, Assert.IsType<double>(value));
    }

    [Theory]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    [InlineData(double.NegativeInfinity, "-Infinity")]
    public void Les_doubles_sans_litteral_JSON_passent_en_chaine(double number, string text)
    {
        var json = FirestoreValue.ToJson(number);

        Assert.Equal($$"""{"doubleValue":"{{text}}"}""", json);
        Assert.Equal(number, Assert.IsType<double>(FirestoreValue.FromJson(json)));
    }

    [Fact]
    public void Un_booleen_devient_booleanValue()
    {
        Assert.Equal("""{"booleanValue":true}""", FirestoreValue.ToJson(true));
        Assert.Equal("""{"booleanValue":false}""", FirestoreValue.ToJson(false));
        Assert.Equal(true, FirestoreValue.FromJson("""{"booleanValue":true}"""));
        Assert.Equal(false, FirestoreValue.FromJson("""{"booleanValue":false}"""));
    }

    [Fact]
    public void Null_devient_nullValue()
    {
        Assert.Equal("""{"nullValue":null}""", FirestoreValue.ToJson(null));
        Assert.Null(FirestoreValue.FromJson("""{"nullValue":null}"""));
    }

    [Fact]
    public void Une_liste_devient_arrayValue()
    {
        IReadOnlyList<object?> list = ["a", 2, 3.5, true, null];

        var json = FirestoreValue.ToJson(list);

        Assert.Equal(
            """{"arrayValue":{"values":[{"stringValue":"a"},{"integerValue":"2"},{"doubleValue":3.5},{"booleanValue":true},{"nullValue":null}]}}""",
            json);
        var back = Assert.IsAssignableFrom<IReadOnlyList<object?>>(FirestoreValue.FromJson(json));
        Assert.Equal(new object?[] { "a", 2L, 3.5, true, null }, back);
    }

    [Fact]
    public void Une_liste_vide_revient_de_Firestore_sans_values()
    {
        Assert.Equal("""{"arrayValue":{"values":[]}}""", FirestoreValue.ToJson(Array.Empty<object?>()));

        var back = Assert.IsAssignableFrom<IReadOnlyList<object?>>(FirestoreValue.FromJson("""{"arrayValue":{}}"""));
        Assert.Empty(back);
    }

    [Fact]
    public void Un_dictionnaire_devient_mapValue_dans_l_ordre_des_cles()
    {
        IReadOnlyDictionary<string, object?> map = new Dictionary<string, object?>
        {
            ["name"] = "Capucine",
            ["gamesPlayed"] = 12,
            ["winRatio"] = 58.5,
        };

        var json = FirestoreValue.ToJson(map);

        Assert.Equal(
            """{"mapValue":{"fields":{"name":{"stringValue":"Capucine"},"gamesPlayed":{"integerValue":"12"},"winRatio":{"doubleValue":58.5}}}}""",
            json);
        var back = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(FirestoreValue.FromJson(json));
        Assert.Equal(["name", "gamesPlayed", "winRatio"], back.Keys);
        Assert.Equal("Capucine", back["name"]);
        Assert.Equal(12L, back["gamesPlayed"]);
        Assert.Equal(58.5, back["winRatio"]);
    }

    [Fact]
    public void Une_map_vide_revient_de_Firestore_sans_fields()
    {
        var back = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(FirestoreValue.FromJson("""{"mapValue":{}}"""));

        Assert.Empty(back);
    }

    [Fact]
    public void Une_liste_de_maps_imbriquees_fait_l_aller_retour()
    {
        // La forme d'une fiche joueur : des scalaires et un palmarès, liste d'objets ordonnée.
        IReadOnlyList<IReadOnlyDictionary<string, object?>> players =
        [
            new Dictionary<string, object?>
            {
                ["name"] = "Capucine",
                ["gamesPlayed"] = 12,
                ["winRatio"] = 100.0,
                ["favoriteNumber"] = null,
                ["topNumbers"] = new List<Dictionary<string, object?>>
                {
                    new() { ["value"] = 20, ["hits"] = 31 },
                    new() { ["value"] = 19, ["hits"] = 12 },
                },
            },
            new Dictionary<string, object?>
            {
                ["name"] = "Barnabé",
                ["gamesPlayed"] = 9,
                ["winRatio"] = 33.25,
                ["favoriteNumber"] = 5,
                ["topNumbers"] = new List<Dictionary<string, object?>>(),
            },
        ];

        var back = Assert.IsAssignableFrom<IReadOnlyList<object?>>(FirestoreValue.FromJson(FirestoreValue.ToJson(players)));

        Assert.Equal(2, back.Count);
        var first = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(back[0]);
        Assert.Equal("Capucine", first["name"]);
        Assert.Equal(12L, first["gamesPlayed"]);
        Assert.Equal(100.0, Assert.IsType<double>(first["winRatio"]));
        Assert.Null(first["favoriteNumber"]);
        var top = Assert.IsAssignableFrom<IReadOnlyList<object?>>(first["topNumbers"]);
        Assert.Equal(2, top.Count);
        var best = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(top[0]);
        Assert.Equal(20L, best["value"]);
        Assert.Equal(31L, best["hits"]);
        var second = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(back[1]);
        Assert.Equal("Barnabé", second["name"]);
        Assert.Equal(5L, second["favoriteNumber"]);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<object?>>(second["topNumbers"]));
    }

    [Fact]
    public void Les_collections_de_types_valeur_sont_acceptees()
    {
        Assert.Equal(
            """{"arrayValue":{"values":[{"integerValue":"20"},{"integerValue":"19"}]}}""",
            FirestoreValue.ToJson(new List<int> { 20, 19 }));
        Assert.Equal(
            """{"mapValue":{"fields":{"hits":{"integerValue":"7"}}}}""",
            FirestoreValue.ToJson(new Dictionary<string, long> { ["hits"] = 7 }));
    }

    [Fact]
    public void Un_horodatage_devient_timestampValue_en_UTC()
    {
        var instant = new DateTimeOffset(2026, 9, 5, 23, 55, 45, 205, TimeSpan.FromHours(2));

        var json = FirestoreValue.ToJson(instant);

        Assert.Equal("""{"timestampValue":"2026-09-05T21:55:45.205Z"}""", json);
        Assert.Equal(instant, Assert.IsType<DateTimeOffset>(FirestoreValue.FromJson(json)));
    }

    [Theory]
    [InlineData("2026-09-05T21:55:45Z", 0)]
    [InlineData("2026-09-05T21:55:45.205Z", 205)]
    [InlineData("2026-09-05T21:55:45.205123Z", 205)]
    [InlineData("2026-09-05T21:55:45.205123456Z", 205)]
    public void Un_timestampValue_se_relit_quelle_que_soit_sa_precision(string text, int milliseconds)
    {
        var value = Assert.IsType<DateTimeOffset>(FirestoreValue.FromJson($$"""{"timestampValue":"{{text}}"}"""));

        Assert.Equal(TimeSpan.Zero, value.Offset);
        Assert.Equal(new DateTimeOffset(2026, 9, 5, 21, 55, 45, TimeSpan.Zero).ToUnixTimeMilliseconds() + milliseconds,
            value.ToUnixTimeMilliseconds());
    }

    [Fact]
    public void Un_type_non_convertible_est_refuse_a_l_ecriture()
    {
        Assert.Throws<NotSupportedException>(() => FirestoreValue.ToJson(new object()));
        Assert.Throws<NotSupportedException>(() => FirestoreValue.ToJson(Guid.NewGuid()));
        Assert.Throws<NotSupportedException>(() => FirestoreValue.ToJson(new Dictionary<int, string> { [1] = "a" }));
    }

    [Theory]
    [InlineData("""{"typeInconnuValue":"x"}""")]
    [InlineData("""{}""")]
    [InlineData("""[1,2]""")]
    [InlineData("""{"integerValue":"douze"}""")]
    [InlineData("""{"doubleValue":"beaucoup"}""")]
    [InlineData("""{"booleanValue":"oui"}""")]
    public void Une_valeur_inattendue_se_lit_null_sans_exception(string json)
    {
        Assert.Null(FirestoreValue.FromJson(json));
    }

    [Fact]
    public void WriteFields_ecrit_l_objet_fields_d_un_document()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            FirestoreValue.WriteFields(writer, new Dictionary<string, object?> { ["a"] = 1, ["b"] = "x" });
        }

        var json = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        Assert.Equal("""{"fields":{"a":{"integerValue":"1"},"b":{"stringValue":"x"}}}""", json);

        using var document = JsonDocument.Parse(json);
        var back = FirestoreValue.ReadFields(document.RootElement.GetProperty("fields"));
        Assert.Equal(1L, back["a"]);
        Assert.Equal("x", back["b"]);
    }
}
