using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Core.Serialization;
using DashboardApi.Shared;

namespace DashboardApi.Tests;

public sealed class JsonSerializationTests
{
	private sealed record Beispiel(string Bezeichnung, int Anzahl, string? Kategorie);

	[Fact]
	public void Die_Optionen_schreiben_jede_Antwort_in_camelCase()
	{
		// Die Serialize-Optionen sind die eine Schreibweise aller Funktionen; der JsonObjectSerializer
		// in Program.cs ist exakt so konfiguriert.
		var serializer = new JsonObjectSerializer(JsonSerialization.Options);

		string json = serializer
			.Serialize(new Beispiel("Heu", 2, null), cancellationToken: TestContext.Current.CancellationToken)
			.ToString();

		Assert.Equal("""{"bezeichnung":"Heu","anzahl":2,"kategorie":null}""", json);
	}

	[Fact]
	public void Die_Optionen_sind_case_insensitiv_fuer_Anfragekoerper()
	{
		Beispiel? payload = JsonSerializer.Deserialize<Beispiel>("""{"Bezeichnung":"Heu","ANZAHL":3}""", JsonSerialization.Options);

		Assert.Equal(new Beispiel("Heu", 3, null), payload);
	}

	[Fact]
	public void Die_Optionen_ignorieren_JsonPropertyName_nicht()
	{
		// Die Problemdetails-Antworten pinnen ihre Namen und bleiben so lesbar.
		string json = JsonSerializer.Serialize(new ProblemDetailBeispiel(), JsonSerialization.Options);

		Assert.Equal("""{"title":"Titel","status":400,"detail":"Detail"}""", json);
	}

	private sealed record ProblemDetailBeispiel(
		[property: JsonPropertyName("title")] string Title = "Titel",
		[property: JsonPropertyName("status")] int Status = 400,
		[property: JsonPropertyName("detail")] string Detail = "Detail");
}
