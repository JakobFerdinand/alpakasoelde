using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DashboardApi.Shared;
using Microsoft.Extensions.Configuration;

namespace DashboardApi.Features.Abrechnung;

/// <summary>Fragt Microsoft-Decision-1.1 nach genau einer von höchstens <see cref="MaxOptionen"/> Optionen.</summary>
public sealed class DecisionClient(HttpClient http, IConfiguration configuration)
{
	public const int MaxOptionen = 255;

	private const string Frage = "kategorie";

	/// <summary>Null, wenn das Modell nicht eingerichtet ist; Fehler der Anfrage werfen.</summary>
	public async Task<(string Wahl, double Wahrscheinlichkeit)?> WaehleAsync(
		string zustand,
		string anweisung,
		IReadOnlyDictionary<string, string> optionen,
		CancellationToken cancellationToken)
	{
		string? endpoint = configuration[EnvironmentVariables.DecisionEndpoint];
		string? apiKey = configuration[EnvironmentVariables.DecisionApiKey];
		string? deployment = configuration[EnvironmentVariables.DecisionDeployment];
		if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(deployment))
		{
			return null;
		}

		using HttpRequestMessage request = new(HttpMethod.Post, $"{endpoint.TrimEnd('/')}/providers/microsoft/v1/systemone")
		{
			Content = JsonBody(new
			{
				model = deployment,
				state = zustand,
				questions = new Dictionary<string, object>
				{
					[Frage] = new { type = "choice", instructions = anweisung, criteria = optionen },
				},
			}),
		};
		request.Headers.Add("api-key", apiKey);

		using HttpResponseMessage response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
		response.EnsureSuccessStatusCode();
		JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
		JsonElement antwort = body.GetProperty("answers").GetProperty(Frage);
		string wahl = antwort.GetProperty("choice").GetString()!;
		return (wahl, antwort.GetProperty("probabilities").GetProperty(wahl).GetDouble());
	}

	// JsonContent sendet ohne Content-Length (chunked), das lehnt Foundry mit 400 ab.
	private static StringContent JsonBody<T>(T wert) =>
		new(JsonSerializer.Serialize(wert, JsonSerializerOptions.Web), Encoding.UTF8, "application/json");
}
